using System.Globalization;
using SilentSuns.Menu;
using TMPro;
using UnityEngine;

[RequireComponent(typeof(Canvas))]
public sealed class HelmetVitals : MonoBehaviour
{
    [SerializeField] private PlayerHealth source;
    [SerializeField] private VitalsMeter meter;
    [SerializeField] private TMP_Text percent;
    [SerializeField] private TMP_Text status;

    [Header("Direct camera mount")]
    [SerializeField, Range(.04f, .12f)] private float viewportHeight = .089f;
    private Camera mount;
    private Canvas display;
    private float numberSize;
    private float shownHealth = float.NaN;

    private Vector2 meterOrigin;

    private void Awake()
    {
        numberSize = percent.fontSize;
        meterOrigin = meter.rectTransform.anchoredPosition;
    }

    private void OnEnable()
    {
        display = GetComponent<Canvas>();
        if (!source) source = GetComponentInParent<PlayerHealth>();
        mount = transform.parent ? transform.parent.GetComponent<Camera>() : null;
        // The ship player mounts the HUD on the player root beside its camera.
        if (!mount && source && transform.parent == source.transform)
            mount = source.GetComponentInChildren<Camera>(true);
        // A camera-mounted suit display is drawn after the scene's damage vignette.
        display.renderMode = mount ? RenderMode.ScreenSpaceOverlay : RenderMode.WorldSpace;
        if (mount) display.targetDisplay = mount.targetDisplay;
        if (source)
        {
            source.OnHealthChanged += Refresh;
            Refresh();
        }
        PositionReadout();
    }

    private void OnDisable()
    {
        if (display) display.enabled = false;
        if (source) source.OnHealthChanged -= Refresh;
    }

    private void LateUpdate()
    {
        if (!source) return;
        if (percent.color != meter.SignalColor) percent.color = meter.SignalColor;
        PositionReadout();
    }

    private void PositionReadout()
    {
        display.enabled = source && (!mount || mount.isActiveAndEnabled) &&
            !TerminalShipIntro.IsActive && !(TerminalToolInput.CurrentTool is MasterComputerStation);
        if (!display.enabled) return;
        RectTransform panel = meter.rectTransform;
        Vector2 position = meterOrigin + meter.ReadoutOffset;
        if (mount)
        {
            Rect viewport = mount.pixelRect;
            if (viewport.width <= 0 || viewport.height <= 0) return;
            float scale = Mathf.Min(viewport.height * viewportHeight / panel.rect.height,
                viewport.width * .48f / panel.rect.width);
            float inset = Mathf.Max(.018f, GamePreferences.SafeArea) * Mathf.Min(viewport.width, viewport.height);
            Vector2 corner = Vector2.Max(viewport.min, Screen.safeArea.min) + Vector2.one * Mathf.Round(inset);
            position = corner + position * scale;
            Vector3 stretch = Vector3.one;
            var encounter = DerelictShipEvent.Active;
            if (encounter != null && !GamePreferences.ReducedMotion)
            {
                // Sample both ends so the readout bends as the pressure wave crosses it.
                Vector2 left = new Vector2((corner.x - viewport.xMin) / viewport.width,
                    (corner.y - viewport.yMin + .5f * panel.rect.height * scale) / viewport.height);
                Vector2 right = left + Vector2.right * (panel.rect.width * scale / viewport.width);
                float near = encounter.VisorResponse(left);
                float far = encounter.VisorResponse(right);
                float bend = far - near;
                position += scale * new Vector2(5f * near, -2f * near);
                stretch.x += .045f * bend;
                stretch.y -= .10f * Mathf.Max(near, far);
                panel.localRotation = Quaternion.Euler(0, 0, 1.4f * bend);
            }
            else panel.localRotation = Quaternion.identity;
            panel.localScale = stretch * scale;
        }
        panel.anchoredPosition = position;
    }

    private void Refresh()
    {
        var state = source.Condition;
        if (status) status.text = state.ToString().ToUpperInvariant();
        float value = Mathf.Clamp(source.health, 0, 100);
        meter.SetReading(value, state);
        if (value == shownHealth) return;
        shownHealth = value;
        string digits = value.ToString("0.#", CultureInfo.InvariantCulture);
        if (value > 0 && digits == "0") digits = "<0.1";
        if (value < 100 && digits == "100") digits = ">99.9";
        percent.fontSize = digits.Length > 3 ? numberSize * 4f / (digits.Length + 1) : numberSize;
        percent.text = "<noparse>" + digits + "</noparse>%";
    }
}
