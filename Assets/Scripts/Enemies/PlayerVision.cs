using UnityEngine;

public class PlayerVision : MonoBehaviour
{
    [Header("Variables")]
    [SerializeField] private float visionAngle = 90f;
    [SerializeField] private LayerMask visionBlockerMask;
    private float visionDistance = Mathf.Infinity;
    private Transform player;


    void Start()
    {
        player = transform;
    }
    // The Auditor freezes when any substantial part of it is in the player's view.
    // Keep the Observer's separate attention cone unchanged.
    public bool InCameraView(Camera view, Collider subject, float margin)
    {
        if (!view || !subject) return true;
        var bounds = subject.bounds;
        var centre = bounds.center;
        var side = view.transform.right * (Mathf.Min(bounds.extents.x, bounds.extents.z) * .75f);
        var height = Vector3.up * (bounds.extents.y * .74f);
        var origin = view.transform.position;
        int blockers = visionBlockerMask & ~(1 << gameObject.layer);
        if (Visible(centre) || Visible(centre + height) || Visible(centre - height)) return true;
        return Visible(centre + side) || Visible(centre - side);

        bool Visible(Vector3 point)
        {
            Vector3 p = view.WorldToViewportPoint(point);
            return p.z > view.nearClipPlane && p.z < view.farClipPlane &&
                   p.x >= -margin && p.x <= 1 + margin && p.y >= -margin && p.y <= 1 + margin &&
                   !Physics.Linecast(origin, point, blockers, QueryTriggerInteraction.Ignore);
        }
    }

    public bool CanSeeTarget(Transform target)
    {
        //reference points for raycast
        Vector3 origin = player.position;
        Vector3 targetPosition = target.position + Vector3.up;
        Vector3 direction = targetPosition - origin;

        //if you are too far away, you cannot see..probably need visionDistance to be very high, or to just shoot a ray infinitely
        if (direction.magnitude > visionDistance) { return false; }

        //determining your view angle
        float angle = Vector3.Angle(player.forward, direction.normalized);

        //player is outside of cone of vision
        if (angle > visionAngle / 2f) { return false; }

        if (Physics.Raycast(origin, direction.normalized, direction.magnitude, visionBlockerMask)) { return false; }

        return true;
    }
}
