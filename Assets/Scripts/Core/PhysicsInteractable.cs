using System;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class PhysicsInteractable : MonoBehaviour, Interactable
{
    [SerializeField] private float followStrength = 15f;
    [SerializeField] private float rotateStrength = 15f;
    [SerializeField] private float maxSpeed = 15f;
    [SerializeField] private float breakDistance = 1.5f;

    public event Action<PhysicsInteractable> Released;

    private Rigidbody rBody;
    private Transform hand;
    private ExcavationDrillObjective drill;
    private FloppyDisk floppy;
    private bool gravityBefore;
    private CollisionDetectionMode modeBefore;
    private RigidbodyInterpolation interpBefore;
    public bool IsCarried => hand != null;
    public bool pickupAllowed = true;
    private readonly List<(Collider item, Collider carrier)> ignoredContacts = new();

    private void Awake()
    {
        rBody = GetComponent<Rigidbody>();
        drill = GetComponent<ExcavationDrillObjective>();
        floppy = GetComponent<FloppyDisk>();
    }

    public void Interact(GameObject interactionSource)
    {
        if (!pickupAllowed) { Released?.Invoke(this); return; }
        if (hand != null) return;
        hand = interactionSource.transform;
        if(floppy && floppy.Stand) floppy.Stand.BeginReach(hand);
        if (drill) drill.OnPickedUp();

        gravityBefore = rBody.useGravity;
        modeBefore = rBody.collisionDetectionMode;
        interpBefore = rBody.interpolation;

        rBody.isKinematic = false;
        rBody.detectCollisions = true;
        rBody.useGravity = false;
        rBody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rBody.interpolation = RigidbodyInterpolation.Interpolate;
        var carrier = hand.GetComponentInParent<Rigidbody>();
        if (carrier != null && carrier != rBody)
            IgnoreCarrierContacts(carrier);
    }

    private void IgnoreCarrierContacts(Rigidbody carrier)
    {
        var carrierColliders = carrier.GetComponentsInChildren<Collider>();
        foreach (var item in rBody.GetComponentsInChildren<Collider>())
        {
            if (!item.enabled || item.isTrigger || item.attachedRigidbody != rBody) continue;
            foreach (var body in carrierColliders)
            {
                if (!body.enabled || body.isTrigger || body.attachedRigidbody != carrier) continue;
                if (Physics.GetIgnoreCollision(item, body)) continue;
                Physics.IgnoreCollision(item, body);
                ignoredContacts.Add((item, body));
            }
        }
    }

    private void RestoreCarrierContacts(bool immediately)
    {
        for (int i = ignoredContacts.Count - 1; i >= 0; i--)
        {
            var (item, carrier) = ignoredContacts[i];
            if (item != null && carrier != null)
            {
                // Releasing inside the suit must not give the player a separation impulse.
                if (!immediately && item.enabled && carrier.enabled && item.bounds.Intersects(carrier.bounds))
                    continue;
                Physics.IgnoreCollision(item, carrier, false);
            }
            ignoredContacts.RemoveAt(i);
        }
    }

    public void StopInteract()
    {
        if (hand == null) return;
        hand = null;

        rBody.useGravity = drill || gravityBefore;
        rBody.collisionDetectionMode = modeBefore;
        rBody.interpolation = interpBefore;
        rBody.angularVelocity = Vector3.zero;

        RestoreCarrierContacts(false);
        Released?.Invoke(this);
    }

    private void FixedUpdate()
    {
        if (hand == null)
        {
            if (ignoredContacts.Count > 0) RestoreCarrierContacts(false);
            return;
        }

        Vector3 target = hand.position;
        var rotation=hand.rotation;
        if(floppy && floppy.Stand && floppy.Stand.Follow(hand,ref target,ref rotation))
        {
            rBody.linearVelocity=Vector3.zero;
            rBody.angularVelocity=Vector3.zero;
            return;
        }
        if (drill)
        {
            // Support the shaft below the hand. Pitching the camera must not tip the legs.
            var ahead = Vector3.ProjectOnPlane(hand.forward, Vector3.up);
            if (ahead.sqrMagnitude < .001f) ahead = Vector3.Cross(hand.right, Vector3.up);
            ahead.Normalize();
            var grip = hand.parent;
            target = grip.position + ahead * Mathf.Max(.95f, hand.localPosition.z)
                + Vector3.Cross(Vector3.up, ahead) * .42f - Vector3.up * 1.12f;
            rBody.MoveRotation(Quaternion.LookRotation(ahead) * Quaternion.AngleAxis(21, Vector3.up));
        }
        Vector3 toTarget = target - rBody.position;
        if (toTarget.magnitude > (drill ? Mathf.Max(breakDistance, 2.4f) : breakDistance))
        {
            StopInteract(); //stuck behind a wall, let go
            return;
        }

        float follow = drill ? Mathf.Max(14f, followStrength) : followStrength;
        rBody.linearVelocity = Vector3.ClampMagnitude(toTarget * follow, maxSpeed);
        if (drill) return;

        Quaternion delta = rotation * Quaternion.Inverse(rBody.rotation);
        delta.ToAngleAxis(out float angle, out Vector3 axis);
        if (angle > 180f) angle -= 360f;

        if (Mathf.Abs(angle) > 0.01f && !float.IsInfinity(axis.x))
            rBody.angularVelocity = axis * (angle * Mathf.Deg2Rad * rotateStrength);
        else
            rBody.angularVelocity = Vector3.zero;
    }

    public void SetPickupAllowed(bool allowed)
    {
        pickupAllowed = allowed;
        
        if (!pickupAllowed && hand != null)
            StopInteract();
    }

    private void OnDisable()
    {
        StopInteract();
        RestoreCarrierContacts(true);
    }
}
