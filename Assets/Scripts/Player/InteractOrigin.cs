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
    private Canvas glowCanvas;
    private RawImage glow;

    private float glowAmount;

    private void ShowGlow(bool visible)
    {
        if (!visible && glowAmount <= 0f) return;
        if (!glowCanvas)
        {
            var overlay = new GameObject("Interaction reticle", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            glowCanvas = overlay.GetComponent<Canvas>();
            glowCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            glowCanvas.sortingOrder = 100;
            var scaler = overlay.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = .5f;
            var halo = new GameObject("Blue halo", typeof(RectTransform), typeof(CanvasRenderer));
            halo.layer = overlay.layer = LayerMask.NameToLayer("UI");
            halo.transform.SetParent(overlay.transform, false);
            glow = halo.AddComponent<RawImage>();
            glow.texture = Resources.Load<Texture2D>("InteractionHalo");
            glow.raycastTarget = false;
            glow.rectTransform.sizeDelta = new Vector2(30f, 30f);
        }
        glow.rectTransform.anchorMin = glow.rectTransform.anchorMax = cam.rect.center;
        glow.rectTransform.anchoredPosition = Vector2.zero;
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

    private void OnDisable() => HideGlow();
    private void OnDestroy() { if (glowCanvas) Destroy(glowCanvas.gameObject); }

    void Start()
    {
        inputHandler = InputHandler.instance;
        cam = Camera.main;
        carrier = GetComponentInParent<PhysicsInteractor>();
    }

    void Update()
    {
        // Release held controls before pausing; menu clicks must not reach instruments.
        if (SilentSuns.Menu.TerminalPause.BlocksGameplayInput || SilentSuns.Menu.TerminalToolInput.BlocksInput)
        {
            if (heldInteractable != null)
                heldInteractable.StopInteract();
            heldInteractable = null;
            currentInteractable = null;
            HideGlow();
            return;
        }

        // Camera.main can change (scene loads, camera swaps), so refresh if needed
        if (cam == null || !cam.isActiveAndEnabled) cam = Camera.main;
        if (cam == null || TerminalShipIntro.IsActive) { HideGlow(); return; }

        Ray ray = new Ray(cam.transform.position, cam.transform.forward);

        currentInteractable = null;

        if (TerminalToolInput.TryGetPhysicalHit(cam, ray, interactDistance, out var hit))
        {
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

        ShowGlow(currentInteractable != null);

        // start interaction
        // Use the same remappable action as the settings screen.
        if (inputHandler == null) inputHandler = InputHandler.instance;
        if (inputHandler == null) return;
        bool collect = inputHandler.collectPressed && !(carrier && carrier.UsedCollectThisFrame) &&
            (currentInteractable is Button pickup &&
                (pickup.GetComponentInParent<SampleItem>() || pickup.GetComponentInParent<ExcavationDrillObjective>()) ||
             currentInteractable is FlipSwitch2 lever && lever.AcceptsCollect);
        if (inputHandler.interactPressed || collect)
        {
            if (currentInteractable != null)
            {
                currentInteractable.Interact(gameObject);
                if (collect) currentInteractable.StopInteract();
                else heldInteractable = currentInteractable;
                if (TerminalToolInput.BlocksInput) HideGlow();
                // Controls with an EventTrigger roll once when pressed, not every held frame.
                var eventTrigger = ((MonoBehaviour)currentInteractable).GetComponent<EventTrigger>();
                if (eventTrigger != null) eventTrigger.Fire(transform);
            }
        }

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

        // on release interact
        if (inputHandler.interactReleased)
        {
            if (heldInteractable != null)
            {
                heldInteractable.StopInteract();
                heldInteractable = null;
            }
        }
    }
}