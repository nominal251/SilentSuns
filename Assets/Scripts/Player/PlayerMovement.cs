using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SocialPlatforms.Impl;

public class PlayerMovement : MonoBehaviour
{
    [SerializeField] private bool isGravityOn = false;
    public bool movementLocked = false;
    internal bool InServiceBay { get; set; }
    internal bool ReadingLander { get; set; }

    [Header("First-person station and minigame views")]
    [Tooltip("Hide the capsule when close to the camera or between the camera and the active console.")]
    [SerializeField] private bool hideBodyNearConsoleCamera = true;
    [Tooltip("Distance in meters from the outside of the body mesh. Inside the mesh counts as zero.")]
    [SerializeField, Min(0f)] private float bodyHideDistance = .8f;
    [Tooltip("Optional override. Defaults to the Player Body mesh on the capsule.")]
    [SerializeField] private Renderer playerBodyRenderer;
    private Camera playerView;
    private bool hiddenForCamera, previousForceOff;

    [Header("General Parameters")]
    [SerializeField] private float mouseSens = 1f;

    [Header("Zero G Movement Parameters")]
    [SerializeField] private float floatingMoveForce = 10f;
    [SerializeField] private float rollSpeed = 60f;
    [SerializeField] private float reorientSpeed = 2;

    [Header("Gravity Movement Paramenters")]
    [SerializeField] private float groundedMoveForce = 25f;
    [SerializeField] private float sprintMultiplier = 2f;
    [SerializeField] private float maxCameraAngle = 85f;
    public bool inMinigame = false;

    [Header("Jump Parameters (gravity mode only)")]
    [SerializeField] private float jumpHeight = 1.2f;
    [SerializeField] private float jumpCooldown = 0.2f;
    [SerializeField] private float groundCheckDistance = 0.15f;
    [SerializeField] private LayerMask groundMask = ~0;

    [SerializeField] private CapsuleCollider playerCollider;
    private Rigidbody rBody;
    private Collider bodyCollider;
    private GameObject camera;
    private InputHandler inputHandler;
    private PhysicsInteractor physicsInteractor;

    private float yRotation = 0f;
    private float cameraXRotation = 0f;

    private float jumpPressedTime = -10f;
    private float lastJumpTime = -10f;

    private bool debugDeteced = false;
    [Header("Oxygen Parameters")]
    public const float CriticalOxygenFraction = .15f;
    [SerializeField, Min(.01f)] private float secondsPerOxygenPercent = 1f;
    [SerializeField, Min(1)] private float maxTotalDistance = 900f;
    private Transform currentOxygenStation;
    private Vector3 previousPosition;
    private float totalDistanceTraveled;
    private PlayerHealth suitHealth;
    private SurveyLegs legs;
    [SerializeField] private SuitEndurance endurance;
    [Tooltip("Prototype only. Spend oxygen by distance and take gradual damage on an empty tank.")]
    [SerializeField] private bool legacyDistanceOxygen;
    private float emptySeconds, untilDamage = 2.5f;
    private double lastRefill = double.NegativeInfinity;
    public float Exhaustion { get; private set; }
    public float Blackout => legacyDistanceOxygen || !endurance ? 0 :
        Mathf.SmoothStep(0, 1, emptySeconds / Mathf.Max(.5f, endurance.blackoutSeconds));
    private UnityEngine.UI.Image oxygenFade;
    internal bool RunningInSuit => inputHandler && inputHandler.sprintInput && !movementLocked && !inMinigame &&
        !SilentSuns.Menu.TerminalToolInput.BlocksInput && inputHandler.moveInput.sqrMagnitude > .01f &&
        Vector3.ProjectOnPlane(rBody.linearVelocity, Vector3.up).sqrMagnitude > .64f;
    private bool wasInsideCircle = true;
    private GameManager game;
    private ResourceManager resources;
    public float distanceMoved;


    public bool IsOnFoot => isGravityOn;
    public Transform CurrentOxygenStation => currentOxygenStation;
    // Keep the distance units from Drew's system, using Danny's resource as the source of truth.
    private float SecondsPerUnit => resources != null ? resources.OxygenCapacity / maxTotalDistance : 1f;
    public float OxygenRemaining => resources != null
        ? Mathf.Clamp01(resources.OxygenSeconds / Mathf.Max(.001f, resources.OxygenCapacity)) * maxTotalDistance
        : Mathf.Max(0, maxTotalDistance - totalDistanceTraveled);
    private float AirCapacity => resources ? resources.OxygenCapacity : 300f;
    public float SafeRadius => OxygenRangeAtFull * OxygenFraction;
    // Full tank, walking at the tuned survey pace without sprinting.
    public float OxygenRangeAtFull => legacyDistanceOxygen ? Mathf.Max(1, maxTotalDistance) :
        AirCapacity * endurance.walkingPace / Mathf.Max(.01f, endurance.oxygenPerSecond);

    public float ReturnAirFraction(float metres)
    {
        if (legacyDistanceOxygen) return metres / OxygenRangeAtFull;
        float trip = metres / Mathf.Max(.1f, endurance.walkingPace * (thermalSuit ? thermalSuit.MovementScale : 1));
        // Integrate the quadratic extra drain while fatigue recovers during the walk.
        float recovery = Mathf.Max(.1f, endurance.recoverySeconds);
        float left = Mathf.Max(0, Exhaustion - trip / recovery);
        float extra = (Exhaustion * Exhaustion * Exhaustion - left * left * left) *
            recovery / 3 * (endurance.exhaustedDrainMultiplier - 1);
        return endurance.oxygenPerSecond * (trip + extra) / Mathf.Max(.01f, AirCapacity);
    }
    // Read by the navigation gauge, including scenes without the shared resource manager.
    public float OxygenFraction => Mathf.Clamp01(OxygenRemaining / Mathf.Max(1, maxTotalDistance));
    public float RefillSeconds
    {
        get
        {
            float fraction = OxygenFraction;
            float slowFraction = Mathf.Max(0, CriticalOxygenFraction - fraction);
            return (1f - fraction + slowFraction) * 100f * secondsPerOxygenPercent;
        }
    }
    public bool CanUseSuitOxygen => isGravityOn && !InServiceBay && !SilentSuns.Menu.TerminalPause.BlocksGameplayInput &&
        (game == null || game.Phase == GameManager.GamePhase.PlanetaryExploration ||
         game.Phase == GameManager.GamePhase.SystemExploration || game.Phase == GameManager.GamePhase.SystemComplete);


    private void Awake()
    {
        if(!TryGetComponent(out thermalSuit)) thermalSuit=gameObject.AddComponent<BodyTemp>();
        rBody = GetComponent<Rigidbody>();
        suitHealth = GetComponent<PlayerHealth>();
        if (!endurance) endurance = Resources.Load<SuitEndurance>("SuitEndurance");
        if (!GetComponent<SuitBreathing>()) gameObject.AddComponent<SuitBreathing>();
        if (!GetComponent<SuitFall>()) gameObject.AddComponent<SuitFall>();
        bodyCollider = playerCollider ? playerCollider : GetComponentInChildren<Collider>();
        if (!playerBodyRenderer && playerCollider) playerBodyRenderer = playerCollider.GetComponent<Renderer>();
        if (!playerBodyRenderer)
        {
            var body = transform.Find("Player Body");
            if (body) playerBodyRenderer = body.GetComponent<Renderer>();
        }
        Cursor.lockState = CursorLockMode.Locked;
        if (isGravityOn)
        {
            playerCollider.height = 2;
        }
        else
        {
            playerCollider.height = 1;
        }
    }

    private void Start()
    {
        camera = transform.Find("Player Camera").gameObject;
        playerView = camera.GetComponent<Camera>();
        if (!TryGetComponent(out legs)) legs = gameObject.AddComponent<SurveyLegs>();
        legs.Bind(this, playerView, playerCollider, suitHealth, groundMask);
        inputHandler = InputHandler.instance;
        physicsInteractor = GetComponent<PhysicsInteractor>();
        game = SilentSuns.Menu.TerminalGameSession.Manager;
        resources = game != null ? game.Resources : null;
        if (game != null) game.RunStarted += ResetOxygenForNewRun;
        previousPosition = rBody.position;

        if (isGravityOn)
        {
            SyncLookAnglesFromTransform();
            rBody.useGravity = isGravityOn;
            rBody.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        }
        else
        {
            rBody.useGravity = isGravityOn;
            rBody.constraints = RigidbodyConstraints.None;
        }
    }

    private void Update()
    {
        //Mouse look uses raw input, so it also needs to stop while the menu is open.
        if (SilentSuns.Menu.TerminalPause.BlocksGameplayInput)
        {
            previousPosition = rBody.position;
            return;
        }
        // Choosing a tracker stops controls, but travel and oxygen still belong to the world.
        if (SilentSuns.Menu.TerminalToolInput.BlocksInput) return;

        if (inMinigame) return;

        if (inputHandler.debugPressed)
        {
            debugDeteced = true;
        }

        if (inputHandler.jumpPressed)
        {
            jumpPressedTime = Time.time;
        }

        //While turning a held object, look input belongs to the hand instead of the camera.
        if (physicsInteractor != null && physicsInteractor.IsRotatingObject) return;

        if (isGravityOn)
        {
            HandleRotationGravity();
        }
        else
        {
            HandleRotationNoGravity();
        }
    }

    private void FixedUpdate()
    {
        TrackDistance();
        CheckSafeCircle();
        if (CanUseSuitOxygen && HelmetVitals.IsPlanetScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene()))
            TickEmptyTank(Time.fixedDeltaTime);
        else if (!isGravityOn)
            ResetSuffocation();
        if (SilentSuns.Menu.TerminalPause.BlocksGameplayInput || SilentSuns.Menu.TerminalToolInput.BlocksInput)
            return;

        if (movementLocked || InServiceBay || inMinigame)
        {
            jumpPressedTime = -10f; // Do not buffer a jump across a control handoff.
            return;
        }

        if (debugDeteced)
        {
            SetGravity(!isGravityOn);
            debugDeteced = false;
        }

        if (isGravityOn)
        {
            HandleJump();
            HandleMovementGravity();
        }
        else
        {
            jumpPressedTime = -10f; // no jumping in zero G, and don't carry a press into gravity mode
            HandleMovementNoGravity();
        }
    }

    private void HandleRotationGravity()
    {
        yRotation += inputHandler.lookInput.x * mouseSens * inputHandler.lookSensitivity;
        cameraXRotation -= inputHandler.lookInput.y * mouseSens * inputHandler.lookSensitivity;
        cameraXRotation = Mathf.Clamp(cameraXRotation, -maxCameraAngle, maxCameraAngle);

        transform.rotation = Quaternion.Euler(0, yRotation, 0);
        camera.transform.localRotation = Quaternion.Euler(cameraXRotation, 0, 0);
    }

    private BodyTemp thermalSuit;

    private void HandleMovementGravity()
    {
        Vector3 inputDirection = new Vector3(inputHandler.moveInput.x, 0, inputHandler.moveInput.z);
        inputDirection.Normalize();

        if (thermalSuit) inputDirection *= thermalSuit.MovementScale;
        // A smooth boarding ramp should support a stationary suit while the operator reaches.
        if (inputDirection.sqrMagnitude < .001f && rBody.linearVelocity.y < .1f &&
            TryGetGround(out var support) && support.normal.y >= .72f && support.normal.y < .9999f &&
            Lander.IsWalkway(support.collider))
        {
            Vector3 slide = Vector3.ProjectOnPlane(Physics.gravity, support.normal);
            rBody.AddForce(-slide, ForceMode.Acceleration);
        }
        if (inputHandler.sprintInput)
        {
            float bonus = Mathf.Lerp(1f, endurance.remainingSprintBonus, Exhaustion);
            rBody.AddRelativeForce(groundedMoveForce * (1 + (sprintMultiplier - 1) * bonus) * inputDirection, ForceMode.Force);
        }
        else
        {
            rBody.AddRelativeForce(inputDirection * groundedMoveForce, ForceMode.Force);
        }
    }

    internal event System.Action<Collider> Jumped;

    private void HandleJump()
    {
        if (Time.time - jumpPressedTime > 0.15f) return;
        if (Time.time - lastJumpTime < jumpCooldown) return;
        RaycastHit ground = default;
        if (bodyCollider != null && !TryGetGround(out ground)) return;

        float jumpSpeed = Mathf.Sqrt(2f * Mathf.Abs(Physics.gravity.y) * jumpHeight);
        rBody.AddForce(Vector3.up * jumpSpeed, ForceMode.VelocityChange);
        Jumped?.Invoke(ground.collider);

        lastJumpTime = Time.time;
        jumpPressedTime = -10f;
    }

    internal bool HasFootingAhead(Vector3 ahead)
    {
        // The rigidbody origin sits above the capsule centre on the survey suit.
        var bounds = bodyCollider.bounds;
        return Physics.Raycast(bounds.center + ahead, Vector3.down, bounds.extents.y + .36f,
            groundMask, QueryTriggerInteraction.Ignore);
    }

    internal bool TryGetGround(out RaycastHit hit)
    {
        Bounds bounds = bodyCollider.bounds;
        float radius = Mathf.Min(bounds.extents.x, bounds.extents.z) * 0.9f;
        float distance = bounds.extents.y - radius + groundCheckDistance;
        return Physics.SphereCast(bounds.center, radius, Vector3.down, out hit, distance,
            groundMask, QueryTriggerInteraction.Ignore);
    }

    private void HandleRotationNoGravity()
    {
        if (inputHandler.reorientInput)
        {
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(transform.forward), Time.deltaTime * reorientSpeed);
        }

        transform.rotation = Quaternion.AngleAxis(-inputHandler.lookInput.y * mouseSens * inputHandler.lookSensitivity, transform.right) * transform.rotation;
        transform.rotation = Quaternion.AngleAxis(inputHandler.lookInput.x * mouseSens * inputHandler.lookSensitivity, transform.up) * transform.rotation;
        transform.rotation = Quaternion.AngleAxis(inputHandler.rollInput * rollSpeed * Time.deltaTime, transform.forward) * transform.rotation;
    }

    private void HandleMovementNoGravity()
    {
        Vector3 inputDirection = new Vector3(inputHandler.moveInput.x, inputHandler.moveInput.y, inputHandler.moveInput.z);
        inputDirection.Normalize();

        rBody.AddRelativeForce(inputDirection * floatingMoveForce, ForceMode.Force);
    }

    public void SetGravity(bool incomingState) //to do: smooth transition between states
    {
        if (isGravityOn != incomingState)
        {
            isGravityOn = incomingState;
            previousPosition = rBody.position;
            if (!isGravityOn) currentOxygenStation = null;
            if (isGravityOn)
            {
                SyncLookAnglesFromTransform();
                rBody.useGravity = isGravityOn;
                rBody.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
                playerCollider.height = 2;
            }
            else
            {
                BakeCameraPitchIntoBody();
                rBody.useGravity = isGravityOn;
                rBody.constraints = RigidbodyConstraints.None;
                playerCollider.height = 1;
            }
        }
    }
    //Switches between gravity and zero G
    private void SyncLookAnglesFromTransform()
    {
        Vector3 forward = transform.forward;
        Vector3 flat = Vector3.ProjectOnPlane(forward, Vector3.up);
        yRotation = flat.sqrMagnitude > 0.0001f
            ? Quaternion.LookRotation(flat).eulerAngles.y
            : transform.eulerAngles.y;
        cameraXRotation = Mathf.Clamp(
            -Mathf.Asin(Mathf.Clamp(forward.y, -1f, 1f)) * Mathf.Rad2Deg,
            -maxCameraAngle, maxCameraAngle);

        transform.rotation = Quaternion.Euler(0f, yRotation, 0f);
        if (camera != null)
            camera.transform.localRotation = Quaternion.Euler(cameraXRotation, 0f, 0f);
    }

    private void BakeCameraPitchIntoBody()
    {
        transform.rotation = Quaternion.Euler(cameraXRotation, yRotation, 0f);
        if (camera != null)
            camera.transform.localRotation = Quaternion.identity;
        cameraXRotation = 0f;
    }

    private void TrackDistance()
    {
        distanceMoved = Vector3.Distance(previousPosition, rBody.position);
        previousPosition = rBody.position;
        if (!isGravityOn) Exhaustion = 0;
        if (!CanUseSuitOxygen) return;
        if (legacyDistanceOxygen)
        {
            if (resources != null) resources.DrainOxygen(distanceMoved * SecondsPerUnit);
            else totalDistanceTraveled = Mathf.Min(maxTotalDistance, totalDistanceTraveled + distanceMoved);
            return;
        }

        if (!HelmetVitals.IsPlanetScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene())) return;
        bool inCabin = Lander.Shelters(rBody.position);
        bool sprinting = !inCabin && RunningInSuit;
        float duration = sprinting ? endurance.sprintSeconds : endurance.recoverySeconds;
        Exhaustion = Mathf.MoveTowards(Exhaustion, sprinting ? 1 : 0, Time.fixedDeltaTime / Mathf.Max(.1f, duration));
        if (inCabin)
        {
            if (OxygenFraction < 1f) ResetDistance();
            return;
        }
        // TriggerStay runs after FixedUpdate. A connected refill hose replaces the
        // previous step's air use, even when the player stands perfectly still.
        if (Time.fixedTimeAsDouble - lastRefill <= 1.5 * Time.fixedDeltaTime) return;
        float seconds = Time.fixedDeltaTime * endurance.DrainRate(Exhaustion);
        if (resources != null) resources.DrainOxygen(seconds);
        else totalDistanceTraveled = Mathf.Min(maxTotalDistance, totalDistanceTraveled + seconds * maxTotalDistance / 300f);
    }

    // The station calls this once per physics step while the player is inside its trigger.
    public void ResetDistance()
    {
        if (!CanUseSuitOxygen) return;
        if (!legacyDistanceOxygen && lastRefill == Time.fixedTimeAsDouble) return;
        lastRefill = Time.fixedTimeAsDouble;
        // Spend the slow part of this step below the red line, then use full flow.
        float budget = Time.fixedDeltaTime / (100f * secondsPerOxygenPercent);
        float slow = Mathf.Min(budget * .5f, Mathf.Max(0, CriticalOxygenFraction - OxygenFraction));
        float amount = (budget - slow) * maxTotalDistance;
        if (resources != null)
            resources.AddOxygen(amount * SecondsPerUnit);
        else
            totalDistanceTraveled = Mathf.Max(0, totalDistanceTraveled - amount);
        if (OxygenRemaining > 0) ResetSuffocation();
    }

    private void ResetSuffocation()
    {
        untilDamage = 2.5f;
        emptySeconds = 0;
        if (oxygenFade && oxygenFade.enabled) oxygenFade.enabled = false;
    }

    private void TickEmptyTank(float seconds)
    {
        if (OxygenRemaining > 0) { ResetSuffocation(); return; }
        if (SilentSuns.Menu.TerminalFailure.Active || (suitHealth && suitHealth.health <= 0)) return;
        emptySeconds += seconds;
        if (!legacyDistanceOxygen)
        {
            // This is a full-frame loss of vision effect, independent of the helmet meter.
            if (!oxygenFade)
            {
                var fade = new GameObject("Oxygen blackout", typeof(Canvas));
                fade.transform.SetParent(transform, false);
                var layer = fade.GetComponent<Canvas>();
                layer.renderMode = RenderMode.ScreenSpaceOverlay;
                layer.sortingOrder = 32759;
                oxygenFade = SilentSuns.Menu.TerminalUI.Panel("Loss of vision", fade.transform, 0, 0, 1, 1, Color.clear);
                oxygenFade.raycastTarget = false;
            }
            oxygenFade.enabled = true;
            oxygenFade.color = new Color(0, 0, 0, Blackout);
            if (emptySeconds >= endurance.blackoutSeconds)
                SilentSuns.Menu.TerminalFailure.Report("GameOverScene", "Oxygen depleted");
            return;
        }
        if (!suitHealth) return;
        untilDamage -= seconds;
        if (untilDamage > 0) return;
        float severity = Mathf.SmoothStep(0, 1, emptySeconds / 35f);
        untilDamage += Mathf.Lerp(2.5f, .85f, severity);
        float damage = Mathf.Min(suitHealth.health, Mathf.Lerp(.5f, 7f, severity));
        suitHealth.HurtBy(damage, "Oxygen depleted");
        if (suitHealth.health <= 0) SilentSuns.Menu.TerminalFailure.Begin("GameOverScene");
    }

    public void SetOxygenStation(Transform station)
    {
        if (!CanUseSuitOxygen || currentOxygenStation == station) return;
        currentOxygenStation = station;
        wasInsideCircle = true;
    }

    private void CheckSafeCircle()
    {
        if (!CanUseSuitOxygen || currentOxygenStation == null) return;
        Vector3 offset = rBody.position - currentOxygenStation.position;
        bool inside = new Vector2(offset.x, offset.z).magnitude <= SafeRadius;
        if (!inside && wasInsideCircle) Debug.LogWarning("Outside oxygen return range.");
        wasInsideCircle = inside;
    }

    private void ResetOxygenForNewRun()
    {
        ResetSuffocation();
        totalDistanceTraveled = 0;
        Exhaustion = 0;
        lastRefill = double.NegativeInfinity;
        currentOxygenStation = null;
        wasInsideCircle = true;
        previousPosition = rBody.position;
    }

    private void OnEnable()
    {
        RenderPipelineManager.beginCameraRendering += BeforeView;
        RenderPipelineManager.endCameraRendering += AfterView;
    }

    private void BeforeView(ScriptableRenderContext context, Camera view)
    {
        if (view != playerView || !playerBodyRenderer || hiddenForCamera) return;
        if (!(legs && legs.Visible) && !ShouldHideAtStation(view)) return;
        previousForceOff = playerBodyRenderer.forceRenderingOff;
        playerBodyRenderer.forceRenderingOff = true;
        hiddenForCamera = true;
    }

    private bool ShouldHideAtStation(Camera view)
    {
        if (!hideBodyNearConsoleCamera) return false;
        var tool = SilentSuns.Menu.TerminalToolInput.CurrentTool;
        // Every station that takes over the eye can cross the body on pullback.
        var station = tool as Component;
        if (station && !station.TryGetComponent<MasterComputerView>(out _)) station = null;
        if (!inMinigame && !station) return false;
        // A pulled-back station camera can put the body between the eye and the keys
        // even when the camera itself is outside the normal close-up distance.
        Vector3 eye = view.transform.position;
        float hideRangeSq = bodyHideDistance * bodyHideDistance;
        if (station)
            hideRangeSq = Mathf.Max(hideRangeSq, (station.transform.position - eye).sqrMagnitude);
        return playerBodyRenderer.bounds.SqrDistance(eye) <= hideRangeSq;
    }

    private void AfterView(ScriptableRenderContext context, Camera view)
    {
        if (view == playerView) RestoreBody();
    }

    private void RestoreBody()
    {
        if (hiddenForCamera && playerBodyRenderer) playerBodyRenderer.forceRenderingOff = previousForceOff;
        hiddenForCamera = false;
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= BeforeView;
        RenderPipelineManager.endCameraRendering -= AfterView;
        RestoreBody();
    }

    private void OnDestroy()
    {
        if (game != null) game.RunStarted -= ResetOxygenForNewRun;
    }

    public void SetInstrumentFocus(bool focused)
    {
        inMinigame = focused;
        if (inputHandler) inputHandler.SetInstrumentFocus(focused);
        jumpPressedTime = -10f;
        debugDeteced = false;
        // Brake on entry, without freezing gravity, damage or suit simulation.
        if (focused && !rBody.isKinematic)
            rBody.linearVelocity = Vector3.Project(rBody.linearVelocity, Vector3.up);
    }
}
