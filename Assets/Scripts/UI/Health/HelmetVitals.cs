using System.Globalization;
using SilentSuns.Menu;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(400)]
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
    private FlightVisor visor;
    private bool onSurface;
    private readonly Vector3[] frustum = new Vector3[4];
    private Rect fittedViewport;
    private float fittedAspect, fittedFov;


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
        display.renderMode = RenderMode.WorldSpace;
        if (mount)
        {
            display.worldCamera = mount;
            if (transform.parent != mount.transform)
                transform.SetParent(mount.transform,false);
        }
        if (source)
        {
            source.OnHealthChanged += Refresh;
            Refresh();
        }
        SceneManager.activeSceneChanged += ChangeLocation;
        RenderPipelineManager.beginCameraRendering += CheckProjection;
        ChangeLocation(default,SceneManager.GetActiveScene());
    }

    private void ChangeLocation(Scene previous, Scene current)
    {
        onSurface = IsPlanetScene(current);
        meter.ProjectOnLens(onSurface);
        if (onSurface && mount && !visor) visor = gameObject.AddComponent<FlightVisor>();
        PositionReadout();
    }

    public static bool IsPlanetScene(Scene current)
    {
        string scene = current.name;
        return current == SceneSwap.SurfaceScene || scene == PlayerSurfaceAudio.SnowScene ||
            scene == PlayerSurfaceAudio.IceScene || (scene != TerminalShipIntro.ShipScene && TerminalGameSession.IsSurveyScene(scene));
    }

    private void CheckProjection(ScriptableRenderContext context, Camera camera)
    {
        if (camera == mount && (camera.pixelRect != fittedViewport || camera.aspect != fittedAspect ||
            camera.fieldOfView != fittedFov))
        {
            PositionReadout();
            Canvas.ForceUpdateCanvases();
        }
    }

    private void OnDisable()
    {
        SceneManager.activeSceneChanged -= ChangeLocation;
        RenderPipelineManager.beginCameraRendering -= CheckProjection;
        if (display) display.enabled = false;
        if (visor) visor.SetVisible(false);
        if (source) source.OnHealthChanged -= Refresh;
    }

    private void LateUpdate()
    {
        if (!source) return;
        Color digits = meter.SignalColor;
        if (percent.color != digits) percent.color = digits;
        PositionReadout();
    }

    private void PositionReadout()
    {
        display.enabled = source && !TerminalFailure.Active && (!mount || mount.isActiveAndEnabled) &&
            !TerminalShipIntro.IsActive && (onSurface || !TerminalToolInput.CurrentTool);
        if (visor) visor.SetVisible(onSurface && display.enabled);
        if (!display.enabled) return;
        var derelict = DerelictShipEvent.Active;
        float waveAtVisor = 0f;
        RectTransform panel = meter.rectTransform;
        Vector2 position = onSurface ? meterOrigin : meterOrigin + meter.ReadoutOffset;
        if (mount)
        {
            Rect viewport = mount.pixelRect;
            if (viewport.width <= 0 || viewport.height <= 0) return;
            fittedViewport = viewport; fittedFov = mount.fieldOfView; fittedAspect = mount.aspect;
            float depth = mount.nearClipPlane + .065f;
            mount.CalculateFrustumCorners(new Rect(0,0,1,1), depth, Camera.MonoOrStereoscopicEye.Mono, frustum);
            Vector3 lowerLeft = frustum[0], upperLeft = frustum[1];
            float unitsPerPixel = Vector3.Distance(lowerLeft,upperLeft) / viewport.height;
            var glass = (RectTransform)display.transform;
            Vector3 parentScale = mount.transform.lossyScale;
            glass.SetLocalPositionAndRotation(new Vector3(lowerLeft.x/parentScale.x, lowerLeft.y/parentScale.y,
                lowerLeft.z/parentScale.z),Quaternion.identity);
            glass.localScale = new Vector3(unitsPerPixel/parentScale.x,unitsPerPixel/parentScale.y,unitsPerPixel/parentScale.z);
            glass.sizeDelta = viewport.size;
            float scale = Mathf.Min(viewport.height * (onSurface ? Mathf.Min(.094f, viewportHeight * 1.08f) : viewportHeight) / panel.rect.height,
                viewport.width * .48f / panel.rect.width);
            float inset = Mathf.Max(.018f, GamePreferences.SafeArea) * Mathf.Min(viewport.width, viewport.height);
            // A render texture has its own pixel space, independent of the desktop safe area.
            Rect safe = mount.targetTexture ? viewport : Screen.safeArea;
            Vector2 corner = Vector2.Max(viewport.min, safe.min) + Vector2.one * Mathf.Round(inset);
            if (onSurface && visor)
            {
                float left = Mathf.Max(viewport.xMin, safe.xMin);
                float right = Mathf.Min(viewport.xMax, safe.xMax);
                corner.x = (left + right - panel.rect.width * scale) * .5f;
                meter.FitRim((corner.y - viewport.yMin) / scale);
                visor.Fit(viewport.size);
                visor.LightLens(mount);
            }
            position = corner - viewport.min + position * scale;
            Vector3 stretch = Vector3.one;
            var encounter = onSurface ? null : derelict;
            if (encounter != null)
            {
                // Sample both ends so the readout bends as the pressure wave crosses it.
                Vector2 left = new Vector2((corner.x - viewport.xMin) / viewport.width,
                    (corner.y - viewport.yMin + .5f * panel.rect.height * scale) / viewport.height);
                Vector2 right = left + Vector2.right * (panel.rect.width * scale / viewport.width);
                float near = encounter.VisorResponse(left);
                float far = encounter.VisorResponse(right);
                waveAtVisor = Mathf.Max(near, far);
                if (GamePreferences.ReducedMotion) near = far = 0;
                float bend = far - near;
                position += scale * new Vector2(5f * near, -2f * near);
                stretch.x += .045f * bend;
                stretch.y -= .10f * Mathf.Max(near, far);
                panel.localRotation = Quaternion.Euler(0, 0, 1.4f * bend);
            }
            else panel.localRotation = Quaternion.identity;
            panel.localScale = stretch * scale;
        }
        meter.SetSignalPressure(LightsOutEvent.Interfering ? 1f : waveAtVisor);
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
