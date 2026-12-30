using UnityEngine;

[DefaultExecutionOrder(-10)]
public class PhysicsInteractor : MonoBehaviour
{
    [SerializeField] private float interactDistance = 2f;
    [SerializeField] private float scrollSens = .05f;
    [SerializeField] private float handMin = .5f;
    [SerializeField] private float handMax = 2f;

    private InputHandler inputHandler;
    private GameObject camera;

    private PhysicsInteractable observedObject;
    private PhysicsInteractable heldObject;
    private GameObject hand;
    private float handPosition;
    public bool IsRotatingObject => heldObject != null && !heldObject.TryGetComponent<ExcavationDrillObjective>(out _) && inputHandler != null && (rotationLatched || inputHandler.physicsRotateInput);
    private bool rotationLatched, toggleCarry;
    private bool tapCarry;
    public bool UsedCollectThisFrame { get; private set; }
    public PhysicsInteractable HeldObject => heldObject;

    private PlayerMovement pilot;
    private readonly ControlApproach approach = new();
    private void FixedUpdate() => approach.Step();

    private void Start()
    {
        pilot = GetComponentInParent<PlayerMovement>();
        inputHandler = InputHandler.instance;
        camera = transform.Find("Player Camera").gameObject;
        // The current player keeps the hand under its camera; older test scenes use the player root.
        hand = (camera.transform.Find("Hand") ?? transform.Find("Hand")).gameObject;
        handPosition = hand.transform.localPosition.z;
    }

    private void Update()
    {
        UsedCollectThisFrame = false;
        // Pause, settings, and the telescope intro must not pick up or move objects.
        if (SilentSuns.Menu.TerminalPause.BlocksGameplayInput || inputHandler == null)
        {
            approach.Stop();
            DropObject();
            return;
        }
        if (inputHandler.InstrumentFocused) { approach.Stop(); return; }
        if (SilentSuns.Menu.TerminalToolInput.BlocksInput)
        {
            approach.Stop();
            // The map borrows the controls, including the frame after it releases
            // the pointer. Keep the drill in hand so its waypoint stays on the site.
            var tool = SilentSuns.Menu.TerminalToolInput.CurrentTool;
            if ((!tool || tool is Minimap) && heldObject && heldObject.TryGetComponent<ExcavationDrillObjective>(out _))
                return;
            DropObject();
            return;
        }

        Ray ray = new Ray(camera.transform.position, camera.transform.forward);

        //raycast logic
        observedObject = null;
        if (SilentSuns.Menu.TerminalToolInput.TryGetPhysicalHit(camera.GetComponent<Camera>(), ray, interactDistance, out RaycastHit hit))
        {
            if (hit.collider.TryGetComponent<PhysicsInteractable>(out PhysicsInteractable script))
                observedObject = script;
        }

        // The drill uses Collect separately from the general carry control.
        if (heldObject == null)
        {
            bool takeDrill = inputHandler.collectPressed && observedObject && observedObject.pickupAllowed &&
                observedObject.GetComponent<ExcavationDrillObjective>();
            bool take = inputHandler.physicsInteractPressed;
            if (approach.Target && (approach.Target != observedObject || !observedObject.pickupAllowed ||
                (!inputHandler.tapToCarry && !inputHandler.physicsInteractInput))) approach.Stop();
            if (observedObject && observedObject.TryGetComponent<FloppyDisk>(out var disk) && disk.Stand)
            {
                if (!observedObject.pickupAllowed || disk.IsInserted) { approach.Stop(); return; }
                take = approach.Ready(pilot,camera.transform,observedObject,hit.collider.bounds.center,.76f,take);
            }
            if ((takeDrill || take) && observedObject != null)
            {
                tapCarry = UsedCollectThisFrame = takeDrill;
                toggleCarry = !takeDrill && inputHandler.tapToCarry;
                heldObject = observedObject;
                heldObject.Released += HandleReleased;
                heldObject.Interact(hand);
            }
        }
        else if (tapCarry && inputHandler.collectPressed)
        {
            UsedCollectThisFrame = true;
            DropObject(true);
        }
        else if (!tapCarry && (toggleCarry ? inputHandler.physicsInteractPressed : !inputHandler.physicsInteractInput))
        {
            DropObject(true);
        }

        //manipulation logic
        if (heldObject == null) return;

        // The wheel moves in steps. A held key or controller button moves smoothly over time.
        float reachStep = inputHandler.physicsExtendIsScroll ? scrollSens : scrollSens * 30f * Time.deltaTime;
        handPosition += inputHandler.physicsExtendInput * reachStep;
        handPosition = Mathf.Clamp(handPosition, handMin, handMax);
        hand.transform.localPosition = new Vector3(hand.transform.localPosition.x, hand.transform.localPosition.y, handPosition);

        if (heldObject.TryGetComponent<ExcavationDrillObjective>(out _)) return;
        if (inputHandler.toggleRotation) rotationLatched = !rotationLatched;
        if (IsRotatingObject)
        {
            // Use the same sensitivity and invert setting as player look.
            Vector2 look = inputHandler.lookInput * inputHandler.lookSensitivity;
            hand.transform.Rotate(camera.transform.up, -look.x, Space.World);
            hand.transform.Rotate(camera.transform.right, look.y, Space.World);
        }
    }

    // The object let go by itself (it got stuck behind a wall)
    private void HandleReleased(PhysicsInteractable obj)
    {
        rotationLatched = false;
        obj.Released -= HandleReleased;
        if (heldObject == obj) heldObject = null;
        if (hand != null) hand.transform.localRotation = Quaternion.identity;
    }

    private void DropObject(bool deliberate = false)
    {
        rotationLatched = false;
        if (heldObject != null)
        {
            PhysicsInteractable obj = heldObject;
            obj.Released -= HandleReleased;
            heldObject = null;
            obj.StopInteract();
            if (deliberate && obj.TryGetComponent<ExcavationDrillObjective>(out var drill))
                drill.PlaceIfAtSite();
        }
        if (hand != null) hand.transform.localRotation = Quaternion.identity;
    }

    private void OnDisable()
    {
        approach.Stop();
        DropObject();
    }
}
