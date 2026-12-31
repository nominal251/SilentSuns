using UnityEngine;
using UnityEngine.UI;
using SilentSuns.Menu;

public class InteractOrigin : MonoBehaviour
{
    public float interactDistance = 3f;

    private Interactable currentInteractable;
    private Interactable heldInteractable;
    private InputHandler inputHandler;
    private Camera cam;
    private PhysicsInteractor carrier;
    private PlayerMovement pilot;
    private Canvas glowCanvas;
    private RawImage glow;

    private float glowAmount;
    private readonly ControlReach reach = new();
    private readonly ControlApproach approach = new();
    private bool queuedCollect;
    private void FixedUpdate() => approach.Step();
    private Behaviour pending;
    private bool pendingTap, releaseAfterTap;
    private void LateUpdate() => reach.Draw(pending);

    private void ReleaseHeld()
    {
        if (heldInteractable is Component component && component) heldInteractable.StopInteract();
        heldInteractable = null;
        releaseAfterTap = false;
    }

    private void CancelReach()
    {
        pending = null;
        pendingTap = false;
        approach.Stop();
        reach.Hide();
    }

    private void Activate(Interactable control, bool tap)
    {
        var component = (Component)control;
        control.Interact(gameObject);
        if (tap) control.StopInteract();
        else heldInteractable = control;
        if (TerminalToolInput.BlocksInput) HideGlow();
        if (component && component.TryGetComponent<EventTrigger>(out var trigger)) trigger.Fire(transform);
    }

    private void ShowGlow(bool visible, Vector3 hitPoint)
    {
        if (!visible && glowAmount <= 0f) return;
        if (!glowCanvas)
        {
            var overlay = new GameObject("Interaction reticle", typeof(RectTransform), typeof(Canvas));
            glowCanvas = overlay.GetComponent<Canvas>();
            glowCanvas.renderMode = RenderMode.WorldSpace;
            ((RectTransform)overlay.transform).sizeDelta = new Vector2(30,30);
            var halo = new GameObject("Blue halo", typeof(RectTransform), typeof(CanvasRenderer));
            halo.layer = overlay.layer = LayerMask.NameToLayer("UI");
            halo.transform.SetParent(overlay.transform, false);
            glow = halo.AddComponent<RawImage>();
            glow.texture = Resources.Load<Texture2D>("InteractionHalo");
            glow.raycastTarget = false;
            glow.rectTransform.sizeDelta = new Vector2(30f, 30f);
        }
        if (visible)
        {
            // Keep the cue just in front of the actual interaction point. Geometry
            // between it and the player occludes it, including during fade-out.
            glowCanvas.worldCamera = cam;
            var lens = cam.transform;
            float depth = Vector3.Dot(hitPoint - lens.position,lens.forward);
            float offset = Mathf.Min(.012f, Mathf.Max(0, depth-cam.nearClipPlane-.003f));
            glowCanvas.transform.SetPositionAndRotation(hitPoint - lens.forward*offset, lens.rotation);
            float height = 2 * depth * Mathf.Tan(cam.fieldOfView*Mathf.Deg2Rad*.5f);
            glowCanvas.transform.localScale = Vector3.one * height/1080f;
        }
        float duration = visible ? .11f : .14f;
        glowAmount = Mathf.MoveTowards(glowAmount, visible ? 1f : 0f, Time.unscaledDeltaTime / duration);
        glow.color = new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, glowAmount));
        glowCanvas.enabled = glowAmount > 0f;
    }

    private void HideGlow()
    {
        glowAmount = 0f;
        if (glowCanvas) glowCanvas.enabled = false;
    }

    private void OnDisable()
    {
        ReleaseHeld();
        CancelReach();
        if (pilot) pilot.ReadingLander = false;
        HideGlow();
    }
    private void OnDestroy() { reach.Dispose(); if (glowCanvas) Destroy(glowCanvas.gameObject); }

    void Start()
    {
        inputHandler = InputHandler.instance;
        cam = Camera.main;
        carrier = GetComponentInParent<PhysicsInteractor>();
        pilot = GetComponentInParent<PlayerMovement>();
    }

    void Update()
    {
        if (pilot) pilot.ReadingLander = false;
        // Release held controls before pausing; menu clicks must not reach instruments.
        if ((pilot && (pilot.InServiceBay || pilot.inMinigame)) || SilentSuns.Menu.TerminalPause.BlocksGameplayInput || SilentSuns.Menu.TerminalToolInput.BlocksInput)
        {
            ReleaseHeld();
            CancelReach();
            currentInteractable = null;
            HideGlow();
            return;
        }

        // Camera.main can change (scene loads, camera swaps), so refresh if needed
        if (cam == null || !cam.isActiveAndEnabled) cam = Camera.main;
        if (cam == null || TerminalShipIntro.IsActive) { CancelReach(); HideGlow(); return; }

        Ray ray = new Ray(cam.transform.position, cam.transform.forward);

        currentInteractable = null;

        if (TerminalToolInput.TryGetPhysicalHit(cam, ray, interactDistance, out var hit))
        {
            if (pilot && pilot.IsOnFoot && hit.distance < 2.25f)
                pilot.ReadingLander = hit.collider.GetComponentInParent<LanderReadout>() != null;
            if (hit.collider.CompareTag("Interactable"))
            {
                Button button = hit.collider.GetComponent<Button>();

                if (button != null)
                    currentInteractable = button.FocusStation && button.FocusStation.isActiveAndEnabled
                        ? (Interactable)button.FocusStation : button;
                else
                    currentInteractable = hit.collider.GetComponent<Interactable>();
            }
        }

        if (currentInteractable is Behaviour target && !target.isActiveAndEnabled ||
            currentInteractable is BreakerStation breaker && !breaker.NeedsService ||
            currentInteractable is RadiatorStation radiator && !radiator.NeedsService ||
            currentInteractable is ShipInstrumentStation && DerelictShipEvent.PowerInterrupted ||
            currentInteractable is Button standalone && !standalone.CanPressOnScreen)
            currentInteractable = null;


        // start interaction
        // Use the same remappable action as the settings screen.
        if (inputHandler == null) inputHandler = InputHandler.instance;
        if (inputHandler == null) return;
        bool collect = inputHandler.collectPressed && !(carrier && carrier.UsedCollectThisFrame) &&
            (currentInteractable is Button pickup &&
                (pickup.GetComponentInParent<SampleItem>() || pickup.GetComponentInParent<ExcavationDrillObjective>()) ||
             currentInteractable is FlipSwitch2 lever && lever.AcceptsCollect);
        bool use = inputHandler.interactPressed || collect;
        if (releaseAfterTap || inputHandler.interactReleased) ReleaseHeld();
        // Keep the original target through a short tap. Looking away, losing
        // the line of sight or entering another tool cancels a pending reach.
        if (pending && (pending != currentInteractable as Behaviour || !reach.ReachingFor(pending)))
            CancelReach();
        if (!pending)
        {
            var item = currentInteractable as Behaviour;
            if (approach.Target && approach.Target != item) approach.Stop();
            bool loose = item is RotarySwitch or FlipSwitch or FlipSwitch2 or SurveyLocker ||
                (item is Button looseKey && !looseKey.GetComponentInParent<SampleItem>() &&
                 !looseKey.GetComponentInParent<ExcavationDrillObjective>());
            if (loose)
            {
                var contact = item switch
                {
                    RotarySwitch knob when knob.dial => knob.dial.position,
                    Button button => button.FingerContact(cam.transform.forward),
                    _ => hit.collider.bounds.center
                };
                float range = item is SurveyLocker ? .84f : item is Button ? .64f : .70f;
                // Leave room for the suit beside the ramp, still within glove reach.
                if (item is Button && pilot && pilot.ReadingLander) range = .94f;
                if (use) queuedCollect = collect;
                use = approach.Ready(pilot,cam.transform,item,contact,range,use);
                collect = use && queuedCollect;
                if (approach.Target || (!use && pilot && pilot.isActiveAndEnabled && (contact-cam.transform.position).sqrMagnitude > .86f*.86f))
                {
                    reach.Hide();
                    ShowGlow(true,hit.point);
                    return;
                }
            }
            reach.Aim(cam, currentInteractable as Component, use);
            if (use && currentInteractable != null)
            {
                var physical = currentInteractable as Behaviour;
                if (reach.ReachingFor(physical))
                {
                    pending = physical;
                    pendingTap = collect;
                }
                else Activate(currentInteractable, collect);
            }
        }
        ShowGlow(currentInteractable != null && !reach.Working && !TerminalToolInput.BlocksInput, hit.point);

        // while holding interact
        if (inputHandler.interactInput && heldInteractable != null)
        {
            // check if the object is still within range
            float distance = Vector3.Distance(
                cam.transform.position,
                ((MonoBehaviour)heldInteractable).transform.position
            );

            if (distance > interactDistance)
            {
                heldInteractable.StopInteract();
                heldInteractable = null;
            }
        }

        // A released tap still gets one gameplay update at full contact.
        if (pending)
        {
            pendingTap |= inputHandler.interactReleased || !inputHandler.interactInput;
            if (reach.AtContact)
            {
                var control = (Interactable)pending;
                pending = null;
                reach.BeginStroke();
                releaseAfterTap = pendingTap;
                Activate(control, false);
            }
        }
    }
}