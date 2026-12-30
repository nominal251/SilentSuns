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
    private Rect fittedViewport;
    private float fittedAspect, fittedFov, fittedNear;
    private readonly Vector3[] frustum = new Vector3[4];


    private float numberSize;
    private float shownHealth = float.NaN;

    private Vector2 meterOrigin;
    private BodyTemp thermal;
    private float wetness, residue, impact, cracks;
    private SuitBreathing breathing;
    private TMP_Text thermalLabel;
    private UnityEngine.UI.Image thermalTab;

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
            thermal=source.GetComponent<BodyTemp>();
            if (!thermalLabel)
            {
                thermalTab = TerminalUI.Panel("Thermal tab", meter.transform, 0, -.38f, .51f, .36f, TerminalUI.Dark);
                thermalTab.raycastTarget = false;
                thermalLabel=TerminalUI.Text("Suit thermal state",thermalTab.transform,"",.06f,0,.91f,1,14);
                thermalLabel.alignment=TextAlignmentOptions.MidlineLeft;
                thermalLabel.color=new Color32(211,230,242,255);
                thermalLabel.enableAutoSizing=true;
                thermalLabel.fontSizeMin=10; thermalLabel.fontSizeMax=20;
            }
            source.OnHealthChanged += Refresh;
            Refresh();
        }
        SceneManager.activeSceneChanged += ChangeLocation;
        SceneSwap.SurfaceEntered += FinishLanding;
        RenderPipelineManager.beginCameraRendering += CheckProjection;
        ChangeLocation(default,SceneManager.GetActiveScene());
    }

    private float startup = 1f;
    private CanvasGroup startupDisplay;
    private Scene departure;

    private void FinishLanding()
    {
        if (departure.IsValid()) ChangeLocation(departure,SceneManager.GetActiveScene());
    }

    private void ChangeLocation(Scene previous, Scene current)
    {
        if (SceneSwap.Approaching && current == SceneSwap.SurfaceScene)
        {
            departure = previous;
            return;
        }
        departure = default;
        onSurface = IsPlanetScene(current);
        wetness = residue = impact = 0;
        cracks = source ? source.LensDamage : 0;
        startup = onSurface && previous.name == TerminalShipIntro.ShipScene ? 0 : 1;
        if (!startupDisplay && !meter.TryGetComponent(out startupDisplay))
            startupDisplay = meter.gameObject.AddComponent<CanvasGroup>();
        startupDisplay.alpha = startup;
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
            camera.fieldOfView != fittedFov || camera.nearClipPlane != fittedNear))
        {
            PositionReadout();
            Canvas.ForceUpdateCanvases();
        }
    }

    private void OnDisable()
    {
        SceneManager.activeSceneChanged -= ChangeLocation;
        SceneSwap.SurfaceEntered -= FinishLanding;
        RenderPipelineManager.beginCameraRendering -= CheckProjection;
        if (display) display.enabled = false;
        if (visor) visor.SetVisible(false);
        if (source) source.OnHealthChanged -= Refresh;
    }

    private void LateUpdate()
    {
        if (!source) return;
        if (visor && startup < 1f)
        {
            // A sweep frozen across text obscures the book or a station on quick entry.
            bool reading = TerminalPause.BlocksGameplayInput || (source.TryGetComponent<PlayerMovement>(out var pilot) && pilot.inMinigame);
            startup = reading || GamePreferences.ReducedMotion ? 1f : Mathf.MoveTowards(startup,1,Time.deltaTime / .95f);
            visor.SetBoot(GamePreferences.ReducedMotion ? 1 : startup);
            startupDisplay.alpha = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.26f,.84f,startup));
        }
        if (visor && onSurface)
        {
            float spray = source.LensSpray;
            wetness = Mathf.MoveTowards(wetness, spray, Time.deltaTime * (spray > 0 ? 2f : .24f));
            residue = Mathf.Max(wetness, residue - Time.deltaTime * .055f);
            impact = Mathf.MoveTowards(impact, 0, Time.deltaTime * 1.7f);
            if (!breathing) breathing = source.GetComponent<SuitBreathing>();
            float target = source.LensDamage;
            cracks = Mathf.MoveTowards(cracks, target, Time.deltaTime * (target > cracks ? 6f : .42f));
            visor.SetExposure(wetness, residue, impact, spray > 0, breathing ? breathing.Mist : 0, cracks);
        }
        if (!thermal) thermal=source.GetComponent<BodyTemp>();
        if (thermalLabel && thermalLabel.text!=(thermal ? thermal.ThermalStatus : "")) thermalLabel.text=thermal ? thermal.ThermalStatus : "";
        if (thermalTab) thermalTab.gameObject.SetActive(thermalLabel.text.Length > 0);
        Color digits = meter.SignalColor;
        if (percent.color != digits) percent.color = digits;
        PositionReadout();
    }

    private void PositionReadout()
    {
        display.enabled = onSurface && source && (!mount || mount.isActiveAndEnabled) && !TerminalShipIntro.IsActive;
        if (visor) visor.SetVisible(onSurface && display.enabled);
        if (!display.enabled) return;
        var derelict = DerelictShipEvent.Active;
        float waveAtVisor = 0f;
        RectTransform panel = meter.rectTransform;
        Vector2 position = onSurface ? Vector2.zero : meterOrigin + meter.ReadoutOffset;
        if (mount)
        {
            Rect viewport = mount.pixelRect;
            if (viewport.width <= 0 || viewport.height <= 0) return;
            fittedViewport = viewport; fittedFov = mount.fieldOfView; fittedAspect = mount.aspect;
            // The helmet is a camera child. Compute an absolute local mount instead of
            // accumulating world-space rounding errors when far from the scene origin.
            fittedNear = mount.nearClipPlane;
            mount.CalculateFrustumCorners(new Rect(0,0,1,1), fittedNear + .065f,
                Camera.MonoOrStereoscopicEye.Mono, frustum);
            float unitsPerPixel = (frustum[1].y - frustum[0].y) / viewport.height;
            if (unitsPerPixel <= 0f) return;
            // A camera can have a different aspect from the preview window.
            float lensWidth = (frustum[3].x - frustum[0].x) / unitsPerPixel;
            var glass = (RectTransform)display.transform;
            var parentScale = mount.transform.lossyScale;
            var inverse = new Vector3(1f/parentScale.x,1f/parentScale.y,1f/parentScale.z);
            glass.SetLocalPositionAndRotation(Vector3.Scale(frustum[0],inverse),Quaternion.identity);
            glass.localScale = inverse * unitsPerPixel;
            glass.sizeDelta = new Vector2(lensWidth,viewport.height);
            float scale = Mathf.Min(viewport.height * (onSurface ? Mathf.Min(.094f, viewportHeight * 1.08f) : viewportHeight) / panel.rect.height,
                lensWidth * .48f / panel.rect.width);
            float inset = Mathf.Max(.018f, GamePreferences.SafeArea) * Mathf.Min(viewport.width, viewport.height);
            // A render texture has its own pixel space, independent of the desktop safe area.
            Rect safe = mount.targetTexture ? viewport : Screen.safeArea;
            Vector2 corner = Vector2.Max(viewport.min, safe.min) + Vector2.one * Mathf.Round(inset);
            if (onSurface && visor)
            {
                // The visor frame spans the camera, even in a letterboxed view.
                corner.x = viewport.xMin + (lensWidth - panel.rect.width * scale) * .5f;
                meter.FitRim((corner.y - viewport.yMin) / scale);
                visor.Fit(glass.sizeDelta);
                visor.LightLens(mount);
            }
            position = corner - viewport.min + position * scale;
            Vector3 stretch = Vector3.one;
            var encounter = derelict;
            if (encounter != null)
            {
                // Sample both ends so the readout bends as the pressure wave crosses it.
                Vector2 left = new Vector2((corner.x - viewport.xMin) / lensWidth,
                    (corner.y - viewport.yMin + .5f * panel.rect.height * scale) / viewport.height);
                Vector2 right = left + Vector2.right * (panel.rect.width * scale / lensWidth);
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
        // Reset depth as well as X/Y on every fit, including render texture swaps.
        panel.anchoredPosition3D = new Vector3(position.x,position.y,0f);
    }

    private void Refresh()
    {
        var state = source.Condition;
        if (status) status.text = state.ToString().ToUpperInvariant();
        float value = Mathf.Clamp(source.health, 0, 100);
        meter.SetReading(value, state);
        if (value == shownHealth) return;
        if (onSurface && value < shownHealth) impact = Mathf.Clamp01(.23f + (shownHealth - value) * .07f);
        shownHealth = value;
        string digits = value.ToString("0.#", CultureInfo.InvariantCulture);
        if (value > 0 && digits == "0") digits = "<0.1";
        if (value < 100 && digits == "100") digits = ">99.9";
        percent.fontSize = digits.Length > 3 ? numberSize * 4f / (digits.Length + 1) : numberSize;
        percent.text = "<noparse>" + digits + "</noparse>%";
    }
}
