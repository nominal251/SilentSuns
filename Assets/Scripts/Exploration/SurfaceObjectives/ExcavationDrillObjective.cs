using System;
using SilentSuns.Menu;
using UnityEngine;
using UnityEngine.InputSystem;

public class ExcavationDrillObjective : Objective
{
    private enum DrillState { Inactive, Operating, Completed }

    [Header("Interaction")]
    [SerializeField] private Button button;
    [SerializeField] private FlipSwitch2 depositSwitch;
    [SerializeField] private Collider depositBay;
    [SerializeField] private Rigidbody drillBody;
    [SerializeField] private Collider drillCollider;
    [SerializeField] private Renderer drillRenderer;
    [SerializeField] private PhysicsInteractable physicsInteractable;

    [Header("Placement")]
    [SerializeField] private Collider[] placementZones;
    [SerializeField] private TerrainCollider terrain;
    [SerializeField] private LayerMask groundMask;
    [SerializeField] private float rayStartHeight = 3f;
    [SerializeField] private float rayDistance = 10f;
    [SerializeField, Min(1f)] private float excavationSeconds = 30f;

    private DrillState state;
    private float remainingSeconds, nextHint, spin;
    private Vector3 startingPosition, bitOrigin, bitScale;
    private Quaternion startingRotation, bitRotation;
    private bool siteReady, docked, sampleRetrieved;
    private CoreReturnStation station;
    private float transfer;
    private bool unloading;
    private int lastDisplayedSecond;
    public event Action<string> ProgressTextChanged;

    private void Awake()
    {
        if (!drillBody) drillBody = GetComponent<Rigidbody>();
        if (!drillCollider) drillCollider = GetComponent<Collider>();
        if (!physicsInteractable) physicsInteractable = GetComponent<PhysicsInteractable>();
        if (drillRenderer && drillRenderer.gameObject == gameObject && GetComponentsInChildren<Renderer>().Length > 1)
            drillRenderer.enabled = false;

        startingPosition = transform.position;
        startingRotation = transform.rotation;
        drillBody.constraints |= RigidbodyConstraints.FreezeRotation;
        if (depositBay) station = depositBay.GetComponentInChildren<CoreReturnStation>();
        if (station) depositSwitch = station.handle;
        if (button) button.onInteracted.AddListener(HandleInteract);
        if (depositSwitch)
        {
            depositSwitch.AcceptsCollect = true;
            depositSwitch.onInteracted.AddListener(HandleDepositSwitch);
        }
    }

    private void Start()
    {
        MountClock();

        if (terrain)
        {
            foreach (var zone in placementZones)
                if (zone) DrillSiteMarkers.Mark(zone, terrain);
            if (station) ParkDrill();
            else Seat(startingPosition, startingRotation, false);
        }
        foreach (var system in FindObjectsByType<ObjectiveSystem>(FindObjectsInactive.Include))
        {
            if (system.gameObject.scene != gameObject.scene) continue;
            system.Register(this);
            break;
        }
        NotifyProgress();
    }

    private void OnDestroy()
    {
        if (grit) Destroy(grit);
        if (clockCase) Destroy(clockCase);

        if (button) button.onInteracted.RemoveListener(HandleInteract);
        if (depositSwitch)
        {
            depositSwitch.AcceptsCollect = false;
            depositSwitch.onInteracted.RemoveListener(HandleDepositSwitch);
        }
    }

    private bool Carried => physicsInteractable && physicsInteractable.IsCarried;
    private bool inLegacyBay;
    public void SetInsideDepositZone(bool inside) => inLegacyBay = inside;
    private bool AtBay => depositBay ? InFootprint(depositBay, transform.position, .25f) : inLegacyBay;
    public override bool PrioritizeOnTracker => Carried || docked || state != DrillState.Inactive || sampleRetrieved;
    public override string TrackerLabel => "Excavation";
    public string MarkerCountdown { get; private set; }
    public override Transform TrackerTarget
    {
        get
        {
            if (IsComplete) return null;
            if (docked && depositSwitch) return depositSwitch.transform;
            if (!Carried) return transform;
            if (sampleRetrieved) return depositBay ? depositBay.transform : depositSwitch.transform;
            Collider closest = null;
            float best = float.PositiveInfinity;
            foreach (var zone in placementZones)
            {
                if (!zone || !zone.enabled || !zone.gameObject.activeInHierarchy) continue;
                float distance = (zone.bounds.center - transform.position).sqrMagnitude;
                if (distance < best) { best = distance; closest = zone; }
            }
            return closest ? closest.transform : null;
        }
    }

    private static string CollectKey()
    {
        var key = TerminalBindings.Controls?.FindAction("Collect");
        var label = key != null && key.bindings.Count > 0 ? key.GetBindingDisplayString(0) : "E";
        return (TerminalBindings.UsesTap("Collect", false) ? "" : "Hold ") + label;
    }

    public override string GetProgressText()
    {
        if (IsComplete) return "Core deposited";
        if (unloading) return "Unloading core";
        if (docked) return CollectKey() + (station ? " - Pull lever" : " - Flip switch");
        if (state == DrillState.Operating) return "Drilling " + MarkerCountdown;
        if (state == DrillState.Completed || sampleRetrieved && !Carried) return CollectKey() + " - Take drill";
        if (!Carried) return CollectKey() + " - Pick up drill";
        if (sampleRetrieved) return AtBay ? CollectKey() + " - Dock drill" : "Return to bay";
        return siteReady ? CollectKey() + " - Set and drill" : "Find yellow stakes";
    }

    private void Update()
    {
        if (!IsRunning) return;
        if (unloading)
        {
            transfer = Mathf.MoveTowards(transfer, 1, Time.deltaTime / 1.45f);
            station.Unload(transfer);
            if (transfer >= 1)
            {
                unloading = false;
                if (button) button.enabled = false;
                Complete();
            }
            return;
        }
        if (Time.unscaledTime >= nextHint)
        {
            nextHint = Time.unscaledTime + .1f;
            siteReady = Carried && !sampleRetrieved && InSite() && Ground(transform.position, out _);

            RefreshClock();
        }
        if (state != DrillState.Operating) return;
        remainingSeconds = Mathf.Max(0f, remainingSeconds - Time.deltaTime);
        float fraction = 1 - remainingSeconds / excavationSeconds;
        spin = (spin + (140 + 230 * fraction) * Time.deltaTime) % 360;
        // Feed the shaft down, then withdraw the core just before the motor stops.
        float plunge = Mathf.SmoothStep(0, .42f, fraction / .065f);
        float feed = Mathf.SmoothStep(0, .58f, (fraction - .065f) / .74f);
        float stroke = (plunge + feed) * Mathf.SmoothStep(0, 1, (1 - fraction) / .14f);
        SetBit(stroke, spin);
        if (cuttings)
        {
            var emission = cuttings.emission;
            emission.enabled = stroke > .22f;
        }
        RefreshClock();
        int second = Mathf.CeilToInt(remainingSeconds);
        if (remainingSeconds <= 0)
        {
            if (driveLoop) Destroy(driveLoop.gameObject);
            if (cuttings) cuttings.Stop();
            state = DrillState.Completed;
            physicsInteractable.SetPickupAllowed(true);
            SurveyFeedback.Tone(this, "right");
            NotifyProgress();
        }
        else if (lastDisplayedSecond != second)
        {
            lastDisplayedSecond = second;
            NotifyProgress();
        }
    }

    private ParticleSystem cuttings;
    private Material grit;

    private void StartCuttings()
    {
        if (!cuttings)
        {
            var chips = new GameObject("Core cuttings");
            chips.transform.SetParent(transform, false);
            chips.transform.localRotation = Quaternion.Euler(-90, 0, 0);
            cuttings = chips.AddComponent<ParticleSystem>();
            cuttings.Stop();
            var main = cuttings.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = new ParticleSystem.MinMaxCurve(.65f, 1.55f);
            main.startLifetime = .33f;
            main.startSize = new ParticleSystem.MinMaxCurve(.008f, .025f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI);
            main.gravityModifier = 1;
            main.maxParticles = 24;
            var cone = cuttings.shape;
            cone.shapeType = ParticleSystemShapeType.Cone;
            cone.radius = .022f;
            cone.angle = 52;
            var renderer = chips.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            grit = new Material(clockCase.shader);
            grit.color = new Color32(101, 74, 41, 255);
            renderer.sharedMaterial = grit;
        }
        var emission = cuttings.emission;
        emission.rateOverTime = 48;
        emission.enabled = false;
        cuttings.transform.position = Vector3.ProjectOnPlane(spindle.bounds.center - transform.position, transform.up)
            + transform.position + transform.up * .012f;
        cuttings.Play();
    }

    private void SetBit(float stroke, float turn)
    {
        if (!spindle) return;
        var bit = spindle.transform;
        bit.localRotation = bitRotation * Quaternion.AngleAxis(turn, Vector3.up);
        // Telescope from the fixed chuck, not the mesh pivot halfway down the shaft.
        float travel = bitScale.y * Mathf.Lerp(-.16f, .22f, stroke);
        bit.localScale = bitScale + Vector3.up * travel;
        bit.localPosition = bitOrigin - bitRotation * Vector3.up * (spindle.localBounds.max.y * travel);
    }

    private static bool InFootprint(Collider zone, Vector3 at, float margin)
    {
        if (!zone || !zone.enabled || !zone.gameObject.activeInHierarchy) return false;
        at.y = zone.bounds.center.y;
        return (zone.ClosestPoint(at) - at).sqrMagnitude <= margin * margin;
    }

    private bool InSite()
    {
        foreach (var zone in placementZones)
            if (InFootprint(zone, transform.position, .05f)) return true;
        return false;
    }

    private bool Ground(Vector3 at, out RaycastHit floor)
    {
        var ray = new Ray(at + Vector3.up * rayStartHeight, Vector3.down);
        if (terrain) return terrain.Raycast(ray, out floor, rayDistance);
        return Physics.Raycast(ray, out floor, rayDistance, groundMask, QueryTriggerInteraction.Ignore);
    }

    private bool Seat(Vector3 at, Quaternion facing, bool anchor)
    {
        if (!Ground(at, out var floor) || floor.normal.y < .88f) return false;
        var normal = floor.normal;
        Vector3 position = floor.point;
        // Fit a plane to the four feet, which are 54 cm from the central shaft.
        if (terrain)
        {
            var right = facing * Vector3.right * .54f;
            var front = facing * Vector3.forward * .54f;
            if (!Ground(at + right, out var r) || !Ground(at - right, out var l) ||
                !Ground(at + front, out var f) || !Ground(at - front, out var b)) return false;
            normal = Vector3.Cross(f.point - b.point, r.point - l.point).normalized;
            if (normal.y < .88f) return false;
            position.y = (f.point.y + b.point.y + l.point.y + r.point.y) * .25f;
        }
        else position += Vector3.up * drillCollider.bounds.extents.y;

        Quaternion rotation = Quaternion.FromToRotation(Vector3.up, normal) * facing;
        if (!drillBody.isKinematic)
        {
            drillBody.linearVelocity = Vector3.zero;
            drillBody.angularVelocity = Vector3.zero;
        }
        drillBody.useGravity = !anchor;
        drillBody.isKinematic = anchor;
        drillBody.position = position;
        drillBody.rotation = rotation;
        transform.SetPositionAndRotation(position, rotation);
        return true;
    }

    private void ParkDrill()
    {
        var seat = station.socket;
        drillBody.isKinematic = true;
        drillBody.useGravity = false;
        drillBody.position = seat.position;
        drillBody.rotation = seat.rotation;
        transform.SetPositionAndRotation(seat.position, seat.rotation);
    }

    public void OnPickedUp()
    {
        if (station) station.Open();
        if (state == DrillState.Completed)
        {
            sampleRetrieved = true;
            state = DrillState.Inactive;
        }
        NotifyProgress();
    }

    public void PlaceIfAtSite()
    {
        if (!IsRunning || state != DrillState.Inactive || Carried || docked) return;
        var view = Camera.main;
        var forward = view ? Vector3.ProjectOnPlane(transform.position - view.transform.position, Vector3.up) : Vector3.forward;
        var facing = forward.sqrMagnitude < .01f ? Quaternion.identity :
            Quaternion.LookRotation(forward) * Quaternion.AngleAxis(21, Vector3.up);
        bool dock = sampleRetrieved && AtBay;
        bool start = !sampleRetrieved && InSite();
        if (station && AtBay)
        {
            ParkDrill();
            if (dock) station.Latch();
            else station.ResetDock();
        }
        else if (dock && !depositBay)
        {
            drillBody.isKinematic = true;
            drillBody.useGravity = false;
        }
        else if (!Seat(dock ? depositBay.bounds.center : transform.position, facing, start || dock)) return;
        docked = dock;
        siteReady = false;
        if (start)
        {
            state = DrillState.Operating;
            remainingSeconds = excavationSeconds;
            lastDisplayedSecond = Mathf.CeilToInt(remainingSeconds);
            driveLoop = SurveyFeedback.Tone(this, "motor", .84f, true);
            if (spindle) StartCuttings();
        }
        physicsInteractable.SetPickupAllowed(!(start || dock));
        NotifyProgress();
    }

    private void HandleInteract()
    {
        if (!Carried && (InSite() || sampleRetrieved && AtBay)) PlaceIfAtSite();
    }

    private void NotifyProgress()
    {
        MarkerCountdown = state == DrillState.Operating ? FormatTime(remainingSeconds) : null;
        RefreshClock();
        ProgressTextChanged?.Invoke(GetProgressText());
    }

    private static string FormatTime(float seconds)
    {
        int total = Mathf.CeilToInt(seconds);
        return $"{total / 60:00}:{total % 60:00}";
    }

    protected override void OnObjectiveComplete() => NotifyProgress();

    protected override void OnObjectiveReset()
    {
        if (driveLoop) Destroy(driveLoop.gameObject);
        if (cuttings) cuttings.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        state = DrillState.Inactive;
        inLegacyBay = sampleRetrieved = docked = siteReady = false;
        remainingSeconds = spin = 0;
        SetBit(0, 0);
        physicsInteractable.SetPickupAllowed(true);
        unloading = false;
        transfer = 0;
        if (button) button.enabled = true;
        if (station)
        {
            station.ResetDock();
            ParkDrill();
        }
        else if (!Seat(startingPosition, startingRotation, false))
        {
            transform.SetPositionAndRotation(startingPosition, startingRotation);
            drillBody.isKinematic = false;
            drillBody.useGravity = true;
        }
        NotifyProgress();
    }

    private void HandleDepositSwitch()
    {
        if (!IsRunning || !docked || !sampleRetrieved) return;
        if (station)
        {
            unloading = true;
            station.Unload(0);
            NotifyProgress();
            return;
        }
        Complete();
        gameObject.SetActive(false);
    }
    private AudioSource driveLoop;
    private MeshRenderer spindle;
    private TMPro.TMP_Text timer;
    private UnityEngine.UI.Image lamp;
    private Material clockCase;
    private int previousSecond = -1;
    private DrillState previousState;
    private bool wasAligned, wasCollected, wasDocked;

    private void MountClock()
    {
        MeshRenderer head = null;
        foreach (var part in GetComponentsInChildren<MeshRenderer>(true))
        {
            if (part.name == "Housing2") head = part;
            if (part.name == "Drill" && part.gameObject != gameObject) spindle = part;
        }
        if (!head) return;
        if (spindle)
        {
            bitRotation = spindle.transform.localRotation;
            bitScale = spindle.transform.localScale;
            bitOrigin = spindle.transform.localPosition;
            SetBit(0, 0);
        }
        var normal = transform.rotation * Quaternion.AngleAxis(-21,Vector3.up)*Vector3.back;
        var rotation = Quaternion.LookRotation(-normal,transform.up);
        var center = head.bounds.center;
        var shell = GameObject.CreatePrimitive(PrimitiveType.Cube);
        shell.name = "Excavator timer bezel";
        var collider = shell.GetComponent<Collider>();
        collider.enabled = false;
        Destroy(collider);
        shell.transform.SetPositionAndRotation(center+normal*.065f,rotation);
        shell.transform.localScale = new Vector3(.123f,.084f,.055f);
        shell.transform.SetParent(head.transform,true);
        clockCase = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
        clockCase.color = new Color(.15f,.16f,.17f);
        shell.GetComponent<MeshRenderer>().sharedMaterial = clockCase;
        var plate = new GameObject("Countdown",typeof(RectTransform),typeof(Canvas)).GetComponent<RectTransform>();
        plate.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        plate.sizeDelta = new Vector2(236,150);
        plate.localScale = Vector3.one*.00047f;
        plate.SetPositionAndRotation(center+normal*.095f,rotation);
        plate.SetParent(head.transform,true);
        SurveyInstrumentPanel.Plate(plate,"Glass",0,0,236,150,new Color(.034f,.042f,.043f));
        timer = SurveyInstrumentPanel.Label(plate,"00:00",0,0,232,124,84,SurveyInstrumentPanel.Amber,TMPro.TextAlignmentOptions.Center);
        lamp = SurveyInstrumentPanel.Plate(plate,"Run light",0,-53,156,5,SurveyInstrumentPanel.Amber);
        RefreshClock();
    }

    private void RefreshClock()
    {
        if (!timer) return;
        int second = Mathf.CeilToInt(remainingSeconds);
        if (second==previousSecond && previousState==state && siteReady==wasAligned && wasCollected==sampleRetrieved && wasDocked==docked) return;
        previousSecond=second; previousState=state; wasAligned=siteReady; wasCollected=sampleRetrieved; wasDocked=docked;
        bool ready = state == DrillState.Completed || sampleRetrieved;
        timer.text = sampleRetrieved ? (docked ? "BAY" : "CORE") : ready ? "READY" : state==DrillState.Operating
            ? FormatTime(remainingSeconds) : siteReady ? "SET" : "--:--";
        timer.color = lamp.color = ready || siteReady && state==DrillState.Inactive ? SurveyInstrumentPanel.Signal : SurveyInstrumentPanel.Amber;
    }

}

