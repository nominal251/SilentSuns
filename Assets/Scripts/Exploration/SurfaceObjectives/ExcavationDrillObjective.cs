
using System;
using System.Collections;
using UnityEngine;

public class ExcavationDrillObjective : Objective
{
    private enum DrillState
    {
        Inactive,
        Placed,
        Operating,
        Completed,
        Returning
    }

    [Header("Interaction")]
    [SerializeField] private Button button;
    [SerializeField] private FlipSwitch2 depositSwitch;

    [Header("Components")]
    [SerializeField] private Rigidbody drillBody;
    [SerializeField] private Collider drillCollider;
    [SerializeField] private Renderer drillRenderer;
    [SerializeField] private PhysicsInteractable physicsInteractable;

    [Header("Placement")]
    [SerializeField] private Collider[] placementZones;
    [SerializeField] private LayerMask groundMask;
    [SerializeField, Min(0f)] private float groundClearance = 0.2f;
    [SerializeField] private float rayStartHeight = 3f;
    [SerializeField] private float rayDistance = 10f;

    [Header("Excavation")]
    [SerializeField, Min(1f)] private float excavationSeconds = 15f;

    [Header("Return Animation")] //Makes the cube spin, remove for the real model later
    [SerializeField, Min(0.1f)] private float returnDuration = 1.25f;
    [SerializeField] private float returnRotation = 360f;
    [SerializeField] private float scalePulse = 0.15f;

    [Header("State Colors")]
    [SerializeField] private Color inactiveColor = Color.gray;
    [SerializeField] private Color placedColor = Color.blue;
    [SerializeField] private Color operatingColor = new Color(1f, 0.5f, 0f);
    [SerializeField] private Color completedColor = Color.green;
    [SerializeField] private Color returningColor = new Color(0.6f, 0.3f, 1f);

    private DrillState state = DrillState.Inactive;

    private Material drillMaterial;

    private float remainingSeconds;
    private int lastDisplayedSecond = -1;

    private Vector3 startingPosition;
    private Quaternion startingRotation;
    private Vector3 startingScale;

    private bool insideDepositZone;
    private bool sampleRetrieved;
    private bool objectiveCompleted;

    public event Action<string> ProgressTextChanged;

    private void Awake()
    {
        Debug.Log(
            $"DRILL INITIALIZED | Button assigned: {button != null} | Renderer assigned: {drillRenderer != null}"
        );

        if (drillBody == null)
            drillBody = GetComponent<Rigidbody>();

        if (drillCollider == null)
            drillCollider = GetComponent<Collider>();

        if (drillRenderer == null)
            drillRenderer = GetComponent<Renderer>();

        if (physicsInteractable == null)
            physicsInteractable = GetComponent<PhysicsInteractable>();

        if (drillRenderer != null)
            drillMaterial = drillRenderer.material;

        startingPosition = transform.position;
        startingRotation = transform.rotation;
        startingScale = transform.localScale;

        if (button != null)
            button.onInteracted.AddListener(HandleInteract);
        else
            Debug.LogWarning("Excavation drill has no Button", this);

        if (depositSwitch != null)
            depositSwitch.onInteracted.AddListener(HandleDepositSwitch);
        else
            Debug.LogWarning("Excavation drill has no deposit switch assigned", this);

        UpdatePickupAvailability();
        UpdateVisuals();
    }

    private void Start()
    {
        foreach (ObjectiveSystem system in
                 FindObjectsByType<ObjectiveSystem>(FindObjectsInactive.Include))
        {
            if (system.gameObject.scene != gameObject.scene)
                continue;

            system.Register(this);
            break;
        }

        NotifyProgress();
    }

    private void OnDestroy()
    {
        if (button != null)
            button.onInteracted.RemoveListener(HandleInteract);

        if (depositSwitch != null)
            depositSwitch.onInteracted.RemoveListener(HandleDepositSwitch);
    }

    private void Update()
    {
        if (state != DrillState.Operating || !IsRunning)
            return;

        remainingSeconds = Mathf.Max(
            0f,
            remainingSeconds - Time.deltaTime
        );

        int displayedSecond = Mathf.CeilToInt(remainingSeconds);

        if (displayedSecond != lastDisplayedSecond)
        {
            lastDisplayedSecond = displayedSecond;
            NotifyProgress();
        }

        if (remainingSeconds <= 0f)
            FinishExcavation();
    }

    public override bool PrioritizeOnTracker => physicsInteractable && physicsInteractable.IsCarried;
    public override string TrackerLabel => PrioritizeOnTracker
        ? (sampleRetrieved ? "Return drill to deposit" : "Carry drill to dig site") : GetProgressText();
    public override Transform TrackerTarget
    {
        get
        {
            if (!PrioritizeOnTracker) return transform;
            if (sampleRetrieved) return depositSwitch ? depositSwitch.transform : transform;
            Collider closest = null;
            float best = float.PositiveInfinity;
            if (placementZones == null) return null;
            foreach (var zone in placementZones)
            {
                if (!zone || !zone.enabled || !zone.gameObject.activeInHierarchy) continue;
                float distance = (zone.bounds.center - transform.position).sqrMagnitude;
                if (distance < best) { best = distance; closest = zone; }
            }
            return closest ? closest.transform : null;
        }
    }

    public void PlaceIfAtSite()
    {
        if (IsRunning && state == DrillState.Inactive && !sampleRetrieved && IsInsidePlacementZone())
            PlaceDrill();
    }

    public override string GetProgressText()
    {
        if (IsComplete)
            return "Sample retrieved";

        switch (state)
        {
            case DrillState.Inactive:
                return "Carry drill to excavation site";

            case DrillState.Placed:
                return "Activate excavation drill";

            case DrillState.Operating:
                return $"Excavating - {FormatTime(remainingSeconds)}";

            case DrillState.Completed:
                return "Sample ready - return to drill";

            case DrillState.Returning:
                return "Retrieving sample";

            default:
                return "Excavation pending";
        }
    }

    private void HandleInteract()
    {
        Debug.Log(
            $"DRILL INTERACTION RECEIVED | State: {state} | Running: {IsRunning}"
        );

        if (objectiveCompleted || !IsRunning || IsComplete)
        {
            Debug.LogWarning(
                $"Drill interaction rejected | Running: {IsRunning} | Complete: {IsComplete}"
            );
            return;
        }

        switch (state)
        {
            case DrillState.Inactive:

                if (!IsInsidePlacementZone())
                {
                    Debug.LogWarning("Drill is not inside a valid placement zone");
                    return;
                }

                PlaceDrill();
                break;

            case DrillState.Placed:

                StartExcavation();
                break;

            case DrillState.Operating:

                Debug.Log("Drill is currently operating");
                break;

            case DrillState.Completed:

                StartCoroutine(ReturnToInactive());
                break;
        }
    }

    private void UpdatePickupAvailability()
    {
        if (physicsInteractable == null)
            return;

        // The drill can only be picked up while inactive and before objective completion.
        bool canPickup = !objectiveCompleted && state == DrillState.Inactive;

        physicsInteractable.SetPickupAllowed(canPickup);
    }

    private bool IsInsidePlacementZone()
    {
        if (drillCollider == null || placementZones == null)
            return false;

        foreach (Collider zone in placementZones)
        {
            if (zone == null || !zone.enabled)
                continue;

            if (zone.bounds.Intersects(drillCollider.bounds))
                return true;
        }

        return false;
    }

    private bool GetGroundPosition(out Vector3 position)
    {
        position = transform.position;

        Vector3 origin = transform.position + Vector3.up * rayStartHeight;

        if (!Physics.Raycast(
                origin,
                Vector3.down,
                out RaycastHit hit,
                rayDistance,
                groundMask,
                QueryTriggerInteraction.Ignore))
        {
            return false;
        }

        float halfHeight = drillCollider.bounds.extents.y;

        position.y = hit.point.y + halfHeight + groundClearance;

        return true;
    }

    private void PlaceDrill()
    {
        if (!GetGroundPosition(out Vector3 placementPosition))
        {
            Debug.LogWarning("Unable to find ground beneath the drill", this);
            return;
        }

        if (drillBody != null)
        {
            drillBody.linearVelocity = Vector3.zero;
            drillBody.angularVelocity = Vector3.zero;
            drillBody.useGravity = false;
            drillBody.isKinematic = true;
        }

        transform.position = placementPosition;

        state = DrillState.Placed;
        UpdatePickupAvailability();

        UpdateVisuals();
        NotifyProgress();
    }

    private void StartExcavation()
    {
        state = DrillState.Operating;
        UpdatePickupAvailability();

        remainingSeconds = excavationSeconds;
        lastDisplayedSecond = Mathf.CeilToInt(remainingSeconds);

        UpdateVisuals();
        NotifyProgress();
    }

    private void FinishExcavation()
    {
        state = DrillState.Completed;
        UpdatePickupAvailability();

        remainingSeconds = 0f;

        UpdateVisuals();
        NotifyProgress();

        Debug.Log("Excavation completed. Sample ready for retrieval.");
    }

    private IEnumerator ReturnToInactive()
    {
        state = DrillState.Returning;
        UpdatePickupAvailability();

        UpdateVisuals();
        NotifyProgress();

        float elapsed = 0f;

        Vector3 originalScale = transform.localScale;
        Quaternion originalRotation = transform.rotation;

        while (elapsed < returnDuration)
        {
            float progress = elapsed / returnDuration;
            float pulse = 1f + Mathf.Sin(progress * Mathf.PI) * scalePulse;

            transform.localScale = originalScale * pulse;

            transform.rotation = originalRotation *
                Quaternion.Euler(0f, returnRotation * progress, 0f);

            elapsed += Time.deltaTime;
            yield return null;
        }

        transform.localScale = originalScale;
        transform.rotation = originalRotation;

        state = DrillState.Inactive;
        sampleRetrieved = true;

        UpdatePickupAvailability();
        UpdateVisuals();

        // Allow the drill to fall naturally after returning to inactive.
        if (drillBody != null)
        {
            drillBody.useGravity = true;
            drillBody.isKinematic = false;
            drillBody.linearVelocity = Vector3.zero;
            drillBody.angularVelocity = Vector3.zero;
            drillBody.WakeUp();
        }

        NotifyProgress();
    }

    private void UpdateVisuals()
    {
        if (drillMaterial == null)
            return;

        switch (state)
        {
            case DrillState.Inactive:
                drillMaterial.color = inactiveColor;
                break;

            case DrillState.Placed:
                drillMaterial.color = placedColor;
                break;

            case DrillState.Operating:
                drillMaterial.color = operatingColor;
                break;

            case DrillState.Completed:
                drillMaterial.color = completedColor;
                break;

            case DrillState.Returning:
                drillMaterial.color = returningColor;
                break;
        }
    }

    private void NotifyProgress()
    {
        ProgressTextChanged?.Invoke(GetProgressText());
    }

    private static string FormatTime(float seconds)
    {
        int totalSeconds = Mathf.CeilToInt(seconds);

        return $"{totalSeconds / 60:00}:{totalSeconds % 60:00}";
    }

    protected override void OnObjectiveComplete()
    {
        // Completion is terminal: the drill cannot be used or reset for another cycle.
        objectiveCompleted = true;
        UpdatePickupAvailability();
        NotifyProgress();
    }

    protected override void OnObjectiveReset()
    {
        // Do not allow an objective reset to reactivate a completed drill.
        if (objectiveCompleted)
            return;

        StopAllCoroutines();

        state = DrillState.Inactive;
        UpdatePickupAvailability();

        remainingSeconds = 0f;
        lastDisplayedSecond = -1;

        transform.SetPositionAndRotation(
            startingPosition,
            startingRotation
        );

        transform.localScale = startingScale;

        if (drillBody != null)
        {
            drillBody.linearVelocity = Vector3.zero;
            drillBody.angularVelocity = Vector3.zero;
            drillBody.isKinematic = false;
            drillBody.useGravity = true;
            drillBody.WakeUp();
        }

        sampleRetrieved = false;
        insideDepositZone = false;

        UpdateVisuals();
        NotifyProgress();
    }

    public void SetInsideDepositZone(bool inside)
    {
        insideDepositZone = inside;
    }

    private void HandleDepositSwitch()
    {
        if (objectiveCompleted || depositSwitch == null || !depositSwitch.isOn)
            return;

        if (state != DrillState.Inactive || IsComplete)
            return;

        if (!insideDepositZone)
        {
            Debug.Log("Cannot deposit drill: drill is not in the deposit zone.");
            return;
        }

        if (!sampleRetrieved)
        {
            Debug.Log("Cannot deposit drill: excavation sample has not been retrieved.");
            return;
        }

        DepositDrill();
    }

    private void DepositDrill()
    {
        if (objectiveCompleted)
            return;

        Debug.Log("Drill successfully deposited!");

        Complete();

        gameObject.SetActive(false);
    }
}