using SilentSuns.Menu;
using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(-50)]
public class InputHandler : MonoBehaviour
{
    [SerializeField] private InputActionAsset playerControls;

    private InputAction moveAction;
    private InputAction lookAction;
    private InputAction rollAction;
    private InputAction reorientAction;
    private InputAction debugAction;
    private InputAction sprintAction;
    private InputAction jumpAction;
    private InputAction crouchAction;
    private InputAction toolAction;
    private InputAction collectAction;
    private InputAction interactAction;
    private InputAction physicsInteractAction;
    private InputAction physicsRotateAction;
    private InputAction physicsExtendAction;

    public Vector3 moveInput { get; private set; }
    public Vector2 lookInput { get; private set; }
    private bool controllerLook;
    public float lookSensitivity => controllerLook ? SilentSuns.Menu.GamePreferences.ControllerSensitivity : SilentSuns.Menu.GamePreferences.MouseSensitivity;
    public float rollInput { get; private set; }
    public bool reorientInput { get; private set; }
    public bool sprintInput { get; private set; }
    public bool jumpPressed { get; private set; }
    public bool crouchInput { get; private set; }
    public bool toolInput { get; private set; }
    // Rebinding can re-enable the entire action map. Gate both consumers here.
    public bool debugInput => Debug.isDebugBuild && debugAction.IsPressed();
    public bool debugPressed => Debug.isDebugBuild && debugAction.WasPerformedThisFrame();
    // Both interaction scripts read these actions from the same copy that Settings edits.
    public bool collectPressed { get; private set; }
    public bool interactInput => interactAction.IsPressed();
    public bool interactPressed => interactAction.WasPressedThisFrame();
    public bool interactReleased => interactAction.WasReleasedThisFrame();
    public bool physicsInteractInput => physicsInteractAction.IsPressed();
    public bool physicsInteractPressed => physicsInteractAction.WasPressedThisFrame();
    public bool tapToCarry => TerminalBindings.UsesTap("Physics Interact", carryPad);
    public bool physicsRotateInput => !TerminalBindings.UsesTap("Physics Rotate", rotatePad) && physicsRotateAction.IsPressed();
    public bool toggleRotation => TerminalBindings.UsesTap("Physics Rotate", rotatePad) && physicsRotateAction.WasPressedThisFrame();
    private bool carryPad, rotatePad, sprintPad, jumpPad, collectPad;
    private float jumpDue = -1, collectDue = -1;
    private bool sprintToggle, crouchToggle;
    public bool InstrumentFocused { get; private set; }
    public void SetInstrumentFocus(bool focused)
    {
        InstrumentFocused = focused;
        ResetPresses();
    }

    private UnityEngine.SceneManagement.Scene lastScene;

    private static bool Sustained(InputAction action, bool pad, ref bool latch)
    {
        if (!TerminalBindings.UsesTap(action.name, pad))
        {
            latch = false;
            return action.IsPressed();
        }
        if (action.WasPressedThisFrame()) latch = !latch;
        return latch;
    }

    private static bool Triggered(InputAction action, bool pad, ref float due)
    {
        if (action == null) return false;
        if (action.WasPressedThisFrame())
        {
            if (TerminalBindings.UsesTap(action.name, pad)) { due = -1; return true; }
            due = Time.unscaledTime + TerminalBindings.HoldSeconds;
        }
        if (!action.IsPressed()) due = -1;
        if (due < 0 || Time.unscaledTime < due) return false;
        due = -1;
        return true;
    }

    private void ResetPresses()
    {
        sprintToggle = crouchToggle = sprintInput = crouchInput = jumpPressed = collectPressed = false;
        jumpDue = collectDue = -1;
    }
    public float physicsExtendInput => physicsExtendAction.ReadValue<float>();
    public bool physicsExtendIsScroll => physicsExtendAction.activeControl?.path.Contains("/scroll/") == true;

    public static InputHandler instance { get; private set; }

    private void Awake()
    {
        if (instance == null)
        {
            instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
            return;
        }

        // Settings edits this runtime copy and saves its binding overrides.
        playerControls = SilentSuns.Menu.TerminalBindings.Initialize(playerControls);
        moveAction = playerControls.FindActionMap("Player").FindAction("Move");
        lookAction = playerControls.FindActionMap("Player").FindAction("Look");
        rollAction = playerControls.FindActionMap("Player").FindAction("Roll");
        reorientAction = playerControls.FindActionMap("Player").FindAction("Reorient");
        sprintAction = playerControls.FindActionMap("Player").FindAction("Sprint");
        jumpAction = playerControls.FindAction("Jump", true); // throws a clear error if the action is missing
        crouchAction = playerControls.FindAction("Crouch");
        debugAction = playerControls.FindActionMap("Player").FindAction("Debug");
        toolAction = playerControls.FindActionMap("Player").FindAction("Tool");
        collectAction = playerControls.FindAction("Collect");
        interactAction = playerControls.FindAction("Interact");
        physicsInteractAction = playerControls.FindAction("Physics Interact");
        physicsRotateAction = playerControls.FindAction("Physics Rotate");
        physicsExtendAction = playerControls.FindAction("Physics Extend");
        RegisterInputActions();
    }

    private void RegisterInputActions()
    {
        moveAction.performed += context => moveInput = context.ReadValue<Vector3>();
        moveAction.canceled += context => moveInput = Vector3.zero;

        lookAction.performed += context => lookInput = context.ReadValue<Vector2>();
        lookAction.canceled += context => lookInput = Vector2.zero;

        rollAction.performed += context => rollInput = context.ReadValue<float>();
        rollAction.canceled += context => rollInput = 0;

        reorientAction.performed += context => reorientInput = true;
        reorientAction.canceled += context => reorientInput = false;

        // Remember the triggering device even if a fast tap ends inside one frame.
        sprintAction.started += c => sprintPad = c.control.device is Gamepad;
        jumpAction.started += c => jumpPad = c.control.device is Gamepad;
        if (collectAction != null) collectAction.started += c => collectPad = c.control.device is Gamepad;
        physicsInteractAction.started += c => carryPad = c.control.device is Gamepad;
        physicsRotateAction.started += c => rotatePad = c.control.device is Gamepad;

        toolAction.performed += context => toolInput = true;
        toolAction.canceled += context => toolInput = false;
    }

    private void Update()
    {
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (lastScene != scene) { SetInstrumentFocus(false); lastScene = scene; }
        if (InstrumentFocused || TerminalPause.BlocksGameplayInput || TerminalToolInput.BlocksInput || TerminalBindings.Listening || !moveAction.enabled)
            ResetPresses();
        else
        {
            sprintInput = Sustained(sprintAction, sprintPad, ref sprintToggle);
            crouchInput = Sustained(crouchAction, false, ref crouchToggle);
            jumpPressed = Triggered(jumpAction, jumpPad, ref jumpDue);
            collectPressed = Triggered(collectAction, collectPad, ref collectDue);
        }
        // Apply controller settings here; mouse delta keeps its existing action scaling.
        Vector2 controller = Gamepad.current != null ? Gamepad.current.rightStick.ReadUnprocessedValue() : Vector2.zero;
        float deadZone = SilentSuns.Menu.GamePreferences.DeadZone;
        // Reads zero while the move action is disabled (see DisableMovement).
        moveInput = moveAction.ReadValue<Vector3>();
        if (moveAction.activeControl?.device is Gamepad movePad &&
            moveAction.activeControl.path.Contains("/leftStick/") && movePad.leftStick.ReadUnprocessedValue().magnitude <= deadZone)
            moveInput = new Vector3(0, moveInput.y, 0);
        if (controller.magnitude > deadZone)
        {
            controllerLook = true;
            controller = controller.normalized * Mathf.InverseLerp(deadZone, 1, controller.magnitude);
            lookInput = controller * (100f * Time.deltaTime);
        }
        else { controllerLook = false; lookInput = lookAction.ReadValue<Vector2>(); }
        if (SilentSuns.Menu.GamePreferences.InvertHorizontal) lookInput = new Vector2(-lookInput.x, lookInput.y);
        if (SilentSuns.Menu.GamePreferences.InvertLook) lookInput = new Vector2(lookInput.x, -lookInput.y);
    }

    private void OnEnable()
    {
        if (instance != this)
            return; //is this redundant to the if else in awake?

        moveAction.Enable();
        lookAction.Enable();
        rollAction.Enable();
        reorientAction.Enable();
        sprintAction.Enable();
        jumpAction.Enable();
        crouchAction.Enable();
        debugAction.Enable();
        toolAction.Enable();
        playerControls.FindAction("ControllerLook").Enable();
        collectAction?.Enable();
        interactAction.Enable();
        physicsInteractAction.Enable();
        physicsRotateAction.Enable();
        physicsExtendAction.Enable();
    }

    private void OnDisable()
    {
        ResetPresses();
        // A duplicate is destroyed before its actions are assigned.
            //do we even need all the individual disables if we have the playerControls.Disable()?
        moveAction?.Disable();
        lookAction?.Disable();
        rollAction?.Disable();
        reorientAction?.Disable();
        sprintAction?.Disable();
        jumpAction?.Disable();
        crouchAction?.Disable();
        debugAction?.Disable();
        toolAction?.Disable();
        playerControls?.FindAction("ControllerLook").Disable();
        collectAction?.Disable();
        interactAction?.Disable();
        physicsInteractAction?.Disable();
        physicsRotateAction?.Disable();
        physicsExtendAction?.Disable();
        if (instance == this) playerControls?.Disable();
    }

    public void EnableMovement()
    {
        moveAction?.Enable();
    }

    public void DisableMovement()
    {
        moveAction?.Disable();
    }
}