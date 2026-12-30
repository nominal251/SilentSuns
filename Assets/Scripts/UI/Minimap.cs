using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.AI;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using SilentSuns.Menu;

// Reads position, objectives and oxygen. This screen never changes gameplay progress.
[DefaultExecutionOrder(-90)]
public partial class Minimap : MonoBehaviour
{
    [Header("Navigation display")]
    [SerializeField] private RawImage mapImage;
    [SerializeField] private TMP_FontAsset navigationFont;
    [SerializeField] private string playerName = "Player";
    [SerializeField, Min(1)] private float viewRadius = 40f;
    [Tooltip("Follow the player camera. Disable for an externally mounted instrument.")]
    [SerializeField] private bool anchorToScreen = true;
    [Tooltip("Explicit return point for standalone survey test scenes.")]
    [SerializeField] private Transform returnPoint;
    [SerializeField] private Color backgroundColor = TerminalUI.Dark;
    [Header("Ground contours")]
    [SerializeField] private bool showTopography = true;
    [Tooltip("Ground and level geometry to sample. Triggers and Rigidbody objects are ignored.")]
    [SerializeField] private LayerMask topographyLayers = Physics.DefaultRaycastLayers;
    [SerializeField, Min(.5f)] private float contourHeight = 2f;
    [Tooltip("How far above and below the player to look for ground.")]
    [SerializeField, Min(10)] private float topographyHeightRange = 160f;
    [Header("Markers")]
    [SerializeField] private Sprite playerIcon;
    [SerializeField] private Color playerIconColor = TerminalUI.Ink;
    [SerializeField, Min(.1f)] private float playerIconScale = 1f;
    [SerializeField, Min(.1f)] private float objectiveIconScale = 1f;
    [SerializeField] private bool clampToEdge = true;

    public enum MarkerKind { Objective, Anomaly, Signal }
    public enum TrackerMode { Objective, Anomaly, Signal, Refill, Overall, FieldTest, Sample }
    public TrackerMode SelectedTracker { get; private set; } = TrackerMode.Overall;
    public bool TrackerOpen { get; private set; }
    [System.Serializable]
    public class MarkerStyle
    {
        public Objective objective;
        public MarkerKind kind;
    }
    [Tooltip("Optional display symbols. Objectives without an override use the yellow star.")]
    [SerializeField] private List<MarkerStyle> markerStyles = new List<MarkerStyle>();

    private PlayerMovement playerMovement;
    private bool sourcesAssigned;
    private ObjectiveSystem objectiveSystem;
    private RectTransform mapRect, navigationRect, returnOxygenTick, objectiveDirection, homeDirection;
    private Canvas canvas;
    private Camera view, feed;
    private RenderTexture chart;
    private RectTransform housing;
    private GameObject receiver, glass;
    private float focusProgress, readback;
    private Material phosphor;
    private Transform cabin;
    private bool raised = true;
    private bool drawAtFeet;
    private float lastGlance;
    private float lift = 1f;
    public bool Raised => raised;
    public bool SignalLost { get; private set; }
    public void SetSignalLost(bool lost)
    {
        SignalLost = lost;
        if (lost) CloseTracker();
    }
    private Image playerImage, returnImage;
    private TMP_Text objectiveHeading, targetText, targetDetail, returnText, oxygenText, oxygenState;
    private GameObject trackerPanel;
    private CanvasGroup displayInput;
    private GraphicRaycaster pointerInput;
    private Image oxygenRing, advisory;
    private TMP_Text homeLabel, homeDistance, taskPrompt;
    private RectTransform compassRose, northTab, titleWindow, distanceWindow;
    private Image trackedPoint, playerHalo;
    private MapMarker refillTarget;
    private Transform nearestRefill;
    private ResetOxygen[] refillStations = new ResetOxygen[0];
    private float nextStationCheck;
    private Vector3 mapPosition, lastPlayerPosition, mapFollowOffset;
    private float mapHeading;
    private bool poseReady;
    private TMP_Text bearingReadout, trackerBack;
    private int previousBearing = -1;
    private static readonly string[] Directions = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
    private class MapMarker
    {
        public Objective objective;
        public Image icon, elevation, backing, labelBacking;
        public TMP_Text label;
        public Vector2 point;
        public bool wantsLabel;
        public int labelSlot = -1;
        public float labelAlpha;
        public MarkerKind kind;
    }
    private readonly List<MapMarker> objectiveIcons = new List<MapMarker>();
    private readonly List<Rect> occupiedAreas = new List<Rect>();
    private MapMarker returnMarker;
    private MapMarker nearestMarker;
    private readonly List<TMP_Text> compassLabels = new List<TMP_Text>();
    private readonly List<Sprite> artwork = new List<Sprite>();
    private Sprite disc, ring, diamond, arrow, signal, refill, star;
    private GameObject displayRoot;
    private MinimapTopography topography;
    private static readonly Color Ink = TerminalUI.Ink;
    private static readonly Color Muted = new Color32(143, 161, 195, 255);
    private static readonly Color Amber = new Color32(255, 205, 102, 255);
    private static readonly Color Red = TerminalUI.Conflict;
    private static readonly Color Green = new Color32(138, 230, 196, 255);
    private static readonly Vector2 PlotCenter = new Vector2(0, 10);
    private const float PlotRadius = 180;
    // Leave space between edge markers and the compass letters.
    private const float MarkerRadius = 164;
    private const float OxygenSweep = 308;
    private const float OxygenRadius = 174;
    private static readonly Vector2 DialCenter = new Vector2(-113, -23);
    private static readonly Color Navy = new Color32(21, 41, 101, 255);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        SceneManager.sceneLoaded -= SceneLoaded;
        SceneManager.sceneLoaded += SceneLoaded;
    }
    private static void SceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!TerminalGameSession.IsSurveyScene(scene.name) || FindFirstObjectByType<Minimap>(FindObjectsInactive.Include) != null) return;
        var prefab = Resources.Load<GameObject>("SurveyMinimap");
        if (prefab != null) Instantiate(prefab);
    }
    private void Awake()
    {
        canvas = GetComponent<Canvas>();
        if (canvas != null && anchorToScreen) canvas.enabled = false;
        if (mapImage == null) { enabled = false; return; }
        mapRect = mapImage.rectTransform;
        mapImage.texture = null;
        mapImage.color = Color.clear;
        mapImage.raycastTarget = false;
        // Old scene copies may still have the rectangular terrain mask.
        var oldMask = mapImage.GetComponent<RectMask2D>();
        if (oldMask != null) oldMask.enabled = false;
        disc = MakeSprite(false, false);
        ring = MakeSprite(true, false);
        diamond = MakeSprite(false, true);
        arrow = MakeArrow();
        signal = MakeSymbol(false);
        refill = MakeSymbol(true);
        star = MakeStar();
        BuildDisplay();
        if (anchorToScreen && canvas) BuildHandset();
    }

    private void BuildHandset()
    {
        var scaler = GetComponent<CanvasScaler>();
        if (scaler) scaler.enabled = false;
        canvas.renderMode = RenderMode.WorldSpace;
        housing = (RectTransform)transform;
        housing.pivot = Vector2.one * .5f;
        housing.sizeDelta = new Vector2(680, 528);
        mapRect.anchorMin = mapRect.anchorMax = mapRect.pivot = Vector2.one * .5f;
        mapRect.anchoredPosition = Vector2.zero;
        mapRect.localScale = Vector3.one;

        // A dedicated orthographic camera sees only the flat chart, never the planet.
        // The interactive keys remain on the handheld surface for true pointer hits.
        if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
        chart = new RenderTexture(640,480,24,RenderTextureFormat.ARGB32)
            { name = "Survey plot", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        chart.Create();
        var source = new GameObject("Survey plot optics", typeof(Camera));
        if (gameObject.scene.isLoaded && source.scene != gameObject.scene)
            SceneManager.MoveGameObjectToScene(source, gameObject.scene);
        feed = source.GetComponent<Camera>();
        feed.enabled = false;
        feed.orthographic = true;
        feed.orthographicSize = 240;
        feed.aspect = 4f/3;
        feed.nearClipPlane = 1;
        feed.farClipPlane = 6;
        feed.useOcclusionCulling = false;
        feed.clearFlags = CameraClearFlags.SolidColor;
        feed.backgroundColor = backgroundColor;
        feed.cullingMask = 1 << gameObject.layer;
        feed.depth = -20;
        feed.allowHDR = feed.allowMSAA = false;
        feed.targetTexture = chart;
        source.transform.position = Vector3.down * 8192f;
        var plane = new GameObject("Chart face", typeof(RectTransform), typeof(Canvas));
        plane.layer = gameObject.layer;
        plane.transform.SetParent(source.transform, false);
        plane.transform.localPosition = Vector3.forward * 3;
        var plot = plane.GetComponent<Canvas>();
        plot.renderMode = RenderMode.WorldSpace;
        plot.worldCamera = feed;
        ((RectTransform)plane.transform).sizeDelta = new Vector2(640,480);
        displayRoot.transform.SetParent(plane.transform, false);
        mapImage.texture = chart;
        mapImage.color = Color.white;

        var shell = Resources.Load<GameObject>("SurveyKit/FieldReceiver");
        var face = Resources.Load<Material>("SurveyKit/ReceiverCRT");
        if (!shell || !face) return;
        receiver = Instantiate(shell, housing, false);
        receiver.name = "Field receiver";
        BindGloves();
        // The Blender origin is the centre of the 200 x 150 mm opening.
        receiver.transform.localScale = Vector3.one * (640f / .2f);
        glass = GameObject.CreatePrimitive(PrimitiveType.Quad);
        glass.name = "Survey tube";
        glass.transform.SetParent(receiver.transform, false);
        glass.transform.localScale = new Vector3(.201f, .151f, 1);
        var screen = glass.GetComponent<MeshRenderer>();
        phosphor = new Material(face) { mainTexture = chart };
        screen.sharedMaterial = phosphor;
        TubeGlass.Fit(screen);
        // Aim and interaction rays must pass through the entire hand unit.
        foreach (var collider in receiver.GetComponentsInChildren<Collider>(true))
        {
            collider.enabled = false;
            Destroy(collider);
        }
        foreach (var part in receiver.GetComponentsInChildren<Renderer>(true))
        {
            part.gameObject.layer = gameObject.layer;
            part.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            part.receiveShadows = false;
        }
        mapImage.enabled = false;
    }

    private void PositionHandset()
    {
        if (!view || !view.transform.IsChildOf(playerMovement.transform))
            view = playerMovement.GetComponentInChildren<Camera>();
        if (!view) return;
        canvas.worldCamera = view;
        // Glance down at the receiver without taking control of the camera.
        // Looking all the way at the ground leaves the reticle clear for pickups.
        float down = -view.transform.forward.y;
        if (down <= .78f) drawAtFeet = false;
        float glance = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.10f, .56f, down));
        if (!drawAtFeet)
            glance *= 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.78f, .96f, down));
        // During an explicit return the lift animation owns the latch timing.
        // Multiplying by a second look-down fade would snap the case home early.
        if (raised) lastGlance = glance;
        else glance = lastGlance;
        float aspect = view.aspect;
        float safe = Mathf.Max(.10f, GamePreferences.SafeArea);
        // Include the grip and switches in the width budget, not just the plot.
        // Bring the receiver closer while choosing a target. A brief
        // readback of the live chart lets the player check their new heading.
        bool reduced = GamePreferences.ReducedMotion;
        if (TrackerOpen || !raised || SignalLost || (glance < .8f && !KeyBusy) || reduced) readback = 0;
        else readback = Mathf.Max(0, readback - Time.deltaTime);
        float target = TrackerOpen || readback > 0 ? 1 : 0;
        focusProgress = reduced ? target : Mathf.MoveTowards(focusProgress, target, Time.deltaTime * 2.5f);
        float focus = Mathf.SmoothStep(0, 1, focusProgress);
        // Carry it below the crosshair. Keep its physical size constant as
        // the player brings the screen closer, including on narrow displays.
        float height = Mathf.Min(Mathf.Lerp(.292f, .38f, focus), (.5f-safe)*aspect*.84f);
        float x = .5f;
        float y = Mathf.Lerp(Mathf.Lerp(-.18f, .338f, glance), .563f, focus);
        var drift = PoseGloves(reduced, glance);
        x += drift.x / aspect;
        y += drift.y;
        // Pull it closer for reading instead of enlarging the gloves and wrists.
        float distance = .15f / (2f * height * Mathf.Tan(view.fieldOfView * .5f * Mathf.Deg2Rad));
        float depth = Mathf.Max(Mathf.Min(distance, .46f), view.nearClipPlane * 2);
        var point = view.ViewportToWorldPoint(new Vector3(x, y, depth));
        float span = Vector3.Distance(view.ViewportToWorldPoint(new Vector3(0,0,depth)),
            view.ViewportToWorldPoint(new Vector3(0,1,depth)));
        housing.localScale = Vector3.one * (span * height / 480);
        var tilt = Quaternion.Slerp(Quaternion.Euler(Mathf.Lerp(22, 9, glance), 0, 0),
            Quaternion.identity, focus);
        // A downward glance turns the head farther than the forearms can fold.
        // Stop the carry pose ahead of the buckle instead of rotating through it.
        float pitch = Mathf.Asin(Mathf.Clamp(down, -1, 1)) * Mathf.Rad2Deg;
        var limit = Quaternion.AngleAxis(-Mathf.Max(0, pitch - 51) * (1 - focus), view.transform.right);
        point = view.transform.position + limit * (point - view.transform.position);
        housing.SetPositionAndRotation(point, limit * view.transform.rotation * tilt * Quaternion.Euler(0, 0, drift.z));
    }

    private void BuildDisplay()
    {
        var root = TerminalUI.Rect("Navigation display", mapRect, 0, 0, 1, 1);
        displayRoot = root.gameObject;
        // The normal map is passive. Only the tracker selector accepts clicks.
        displayInput = mapRect.gameObject.AddComponent<CanvasGroup>();
        displayInput.interactable = displayInput.blocksRaycasts = false;
        if (canvas != null)
        {
            pointerInput = GetComponent<GraphicRaycaster>();
            if (pointerInput == null) pointerInput = gameObject.AddComponent<GraphicRaycaster>();
            pointerInput.enabled = false;
        }
        Box("Screen", root, backgroundColor, Vector2.zero, new Vector2(640, 480));
        // Chart space is in the original 180-unit radius. Scale the entire compass as
        // one piece, so the location of every height sample and marker agrees.
        Box("Heading strip", root, Ink, new Vector2(-88,200), new Vector2(428,46));
        Box("Heading cell", root, Navy, new Vector2(214,200), new Vector2(176,46));
        bearingReadout = PanelLabel("Heading", root, "", 446, 40, 176, 30, Ink);
        bearingReadout.alignment = TextAlignmentOptions.Center;
        bearingReadout.fontStyle = FontStyles.Bold;
        navigationRect = TerminalUI.Rect("Survey chart", root, 0, 0, 1, 1);
        navigationRect.localScale = Vector3.one * .71f;
        navigationRect.anchoredPosition = DialCenter - PlotCenter * navigationRect.localScale.x;
        Draw("Chart ground", navigationRect, disc, new Color32(6, 18, 35, 255), PlotCenter, PlotRadius * 2);
        if (showTopography)
            topography = new MinimapTopography(navigationRect, PlotCenter, PlotRadius,
                viewRadius, topographyLayers, contourHeight, topographyHeightRange, disc);
        var guides = Draw("Compass rose", navigationRect, MakeGuides(), Ink, PlotCenter, 440);
        compassRose = guides.rectTransform;
        var north = Box("North tab", navigationRect, Green, PlotCenter, new Vector2(30,36));
        northTab = north.rectTransform;
        foreach (string direction in new[] { "N", "E", "S", "W" })
        {
            var label = Label("Compass " + direction, navigationRect, direction, 0, 30, 34, direction == "N" ? TerminalUI.Dark : Ink);
            label.fontStyle = FontStyles.Bold;
            label.rectTransform.sizeDelta = new Vector2(34, 40);
            // Center the visible letter, including fonts with uneven side spacing.
            label.alignment = TextAlignmentOptions.MidlineGeoAligned;
            compassLabels.Add(label);
        }
        returnMarker = CreateMarker("Return marker");
        returnImage = returnMarker.icon;
        returnImage.sprite = refill;
        returnText = returnMarker.label;
        returnText.name = "Return distance";
        refillTarget = CreateMarker("Tracked refill");
        refillTarget.icon.sprite = refill;
        ShowMarker(refillTarget, false);
        trackedPoint = Draw("Tracked point", navigationRect, ring, Amber, PlotCenter, 43);
        trackedPoint.gameObject.SetActive(false);
        playerHalo = Draw("Player contrast", navigationRect, disc, backgroundColor, PlotCenter, 40 * playerIconScale);
        playerImage = Draw("Player marker", navigationRect, playerIcon != null ? playerIcon : arrow, playerIconColor, PlotCenter, 36 * playerIconScale);
        targetText = PanelLabel("Tracked task", root, "", 30, 40, 300, 32, TerminalUI.Dark);
        targetText.fontStyle = FontStyles.Bold;
        titleWindow = ReceiverTextWindow.Fit(targetText);
        objectiveDirection = Draw("Objective direction", root, arrow, Navy, Vector2.zero, 29).rectTransform;
        targetDetail = PanelLabel("Objective distance", root, "", 320, 40, 98, 30, Navy);
        targetDetail.fontStyle = FontStyles.Bold;
        targetDetail.rectTransform.sizeDelta = new Vector2(98, 47);
        distanceWindow = ReceiverTextWindow.Fit(targetDetail);
        ReceiverTextWindow.Fit(bearingReadout);

        // The compass turns inside the tank scale. The tank scale stays fixed.
        var rim = MakeOxygenRim();
        Draw("Empty oxygen ring", root, rim, new Color32(48, 65, 96, 255), DialCenter, 384);
        oxygenRing = Draw("Remaining oxygen", root, rim, Green, DialCenter, 384);
        oxygenRing.type = Image.Type.Filled;
        oxygenRing.fillMethod = Image.FillMethod.Radial360;
        oxygenRing.fillOrigin = (int)Image.Origin360.Bottom;
        oxygenRing.fillClockwise = true;
        returnOxygenTick = Box("Return oxygen mark", root, Amber, DialCenter, new Vector2(5, 28)).rectTransform;
        Draw("Turn back marker", returnOxygenTick, arrow, Amber, Vector2.up * 12, 20);
        Label("Tank scale", root, "O2", -198, 72, 30, Ink).rectTransform.anchoredPosition = DialCenter + Vector2.down * 175;
        Box("Panel divider", root, Muted, new Vector2(88, -22), new Vector2(2, 355));
        CenterLabel("Oxygen label", root, "OXYGEN", 518, 104, 32, Ink);
        oxygenText = CenterLabel("Oxygen amount", root, "", 518, 166, 86, Green);
        advisory = Box("Return advisory", root, Navy, new Vector2(198,-7), new Vector2(208,72));
        oxygenState = CenterLabel("Oxygen state", root, "", 518, 247, 25, Ink);
        oxygenState.rectTransform.sizeDelta = new Vector2(202, 72);
        homeLabel = CenterLabel("Home", root, "", 518, 310, 28, Ink);
        homeDirection = Draw("Home direction", root, arrow, Green, new Vector2(123, -119), 38).rectTransform;
        homeDistance = CenterLabel("Home distance", root, "", 542, 358, 41, Ink);
        homeDistance.rectTransform.sizeDelta = new Vector2(155, 55);
        Box("Task hint rule", root, Muted, new Vector2(198, -162), new Vector2(204, 2));
        taskPrompt = CenterLabel("Task key", root, "M  TASKS", 518, 430, 28, Ink);
        ReceiverTextWindow.Fit(oxygenText);
        ReceiverTextWindow.Fit(oxygenState);
        ReceiverTextWindow.Fit(homeLabel);
        ReceiverTextWindow.Fit(homeDistance);
        ReceiverTextWindow.Fit(taskPrompt);
        BuildTrackerSelector(mapRect);
    }

    private TMP_Text CenterLabel(string name, RectTransform root, string value, int x, int y, int size, Color color)
    {
        var text = PanelLabel(name, root, value, x - 103, y, 206, size, color);
        text.alignment = TextAlignmentOptions.Center;
        text.fontStyle = FontStyles.Bold;
        return text;
    }

    private static Color TrackerColor(TrackerMode mode) => mode == TrackerMode.Anomaly ? Red :
        mode == TrackerMode.Signal ? Ink : mode == TrackerMode.Refill ? Green : Amber;

    private void Update()
    {
        if (TrackerOpen && (playerMovement == null || !playerMovement.CanUseSuitOxygen ||
            mapImage == null || !mapImage.gameObject.activeInHierarchy)) CloseTracker();
        if (TerminalBindings.Listening || Time.frameCount <= TerminalBindings.ConsumedFrame) return;
        if (!playerMovement || !playerMovement.CanUseSuitOxygen || playerMovement.ReadingLander ||
            playerMovement.inMinigame || (suit && (suit.Unloading || suit.AtControl)) || (TerminalToolInput.BlocksInput && !TrackerOpen)) return;
        if (Keyboard.current?.nKey.wasPressedThisFrame == true || Gamepad.current?.dpad.left.wasPressedThisFrame == true)
        {
            CloseTracker();
            // Looking straight down normally makes room for ground interactions.
            // An explicit draw at that angle should still lift the receiver.
            bool atFeet = view && -view.transform.forward.y > .78f;
            if (raised && atFeet && onBelt && !drawAtFeet)
                lift = 0;
            else
                raised = !raised;
            drawAtFeet = raised && atFeet;
        }
        else if (Keyboard.current?.mKey.wasPressedThisFrame == true || Gamepad.current?.dpad.right.wasPressedThisFrame == true)
            ToggleTracker();
        else if (TrackerOpen) CheckCaseButtons();
    }

    // The tracker can be opened directly from the stowed state.
    public void ToggleTracker()
    {
        if (TrackerOpen)
        {
            if (!trackerPanel.activeSelf) CloseTracker();
            else RequestKey(backKey, FinishTracker);
            return;
        }
        if (SignalLost || playerMovement == null || !playerMovement.CanUseSuitOxygen || playerMovement.ReadingLander ||
            playerMovement.inMinigame || TerminalToolInput.CurrentTool) return;
        raised = true;
        lift = 1;
        mapImage.gameObject.SetActive(true);
        if (EventSystem.current == null)
        {
            var events = new GameObject("Navigation input", typeof(EventSystem), typeof(InputSystemUIInputModule));
            events.transform.SetParent(transform, false);
            events.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }
        TerminalToolInput.Begin(this, CloseTracker);
        TrackerOpen = true;
        browsing = TrackerMode.Overall;
        trackerBack.text = Gamepad.current?.dpad.right.wasPressedThisFrame == true
            ? "D-PAD R CLOSE" : "M  CLOSE";
        taskPrompt.text = Gamepad.current?.dpad.right.wasPressedThisFrame == true ? "D-PAD R TASKS" : "M  TASKS";
        RequestKey(listKey, OpenList);
    }

    private void OpenList()
    {
        if (!TrackerOpen) return;
        trackerPanel.SetActive(true);
        trackerPanel.transform.SetAsLastSibling();
        displayInput.interactable = displayInput.blocksRaycasts = true;
        if (pointerInput != null) pointerInput.enabled = true;
        RefreshTasks(true);
    }

    public void CloseTracker()
    {
        // Forced exits (pause, signal loss, unequipping) cancel pending actions.
        ResetKey();
        FinishTracker();
    }

    private void FinishTracker()
    {
        if (!TrackerOpen) return;
        TrackerOpen = false;
        lastSelection = null;
        trackerPanel.SetActive(false);
        displayInput.interactable = displayInput.blocksRaycasts = false;
        if (pointerInput != null) pointerInput.enabled = false;
        TerminalToolInput.End(this);
    }

    public void SelectTracker(TrackerMode mode)
    {
        if ((uint)mode > (uint)TrackerMode.Sample) return;
        pinnedObjective = null;
        pinnedRefill = null;
        SelectedTracker = mode;
        nearestMarker = null;
        nearestRefill = null;
        nextStationCheck = 0;
        if (TrackerOpen) readback = .74f;
        FinishTracker();
    }
    private static void Frame(string name, RectTransform parent, float x, float y, float width, float height, Color color)
    {
        Vector2 center = new Vector2(x - 320 + width / 2, 240 - y - height / 2);
        Box(name + " top", parent, color, center + Vector2.up * height / 2, new Vector2(width, 2));
        Box(name + " bottom", parent, color, center + Vector2.down * height / 2, new Vector2(width, 2));
        Box(name + " left", parent, color, center + Vector2.left * width / 2, new Vector2(2, height));
        Box(name + " right", parent, color, center + Vector2.right * width / 2, new Vector2(2, height));
    }
    private static Vector2 Bearing(float degrees)
    {
        float radians = degrees * Mathf.Deg2Rad;
        return new Vector2(Mathf.Sin(radians), Mathf.Cos(radians));
    }
    private static Image Box(string name, RectTransform parent, Color color, Vector2 position, Vector2 size)
    {
        var image = Draw(name, parent, null, color, position, 1);
        image.rectTransform.sizeDelta = size;
        return image;
    }
    // Positions are measured from the top-left of the 640 by 480 screen.
    private TMP_Text PanelLabel(string name, RectTransform parent, string value, float x, float y, float width, float size, Color color)
    {
        var text = Label(name, parent, value, 240 - y, width, size, color);
        text.rectTransform.anchoredPosition = new Vector2(x - 320 + width / 2, 240 - y);
        text.alignment = TextAlignmentOptions.Left;
        return text;
    }
    private void LateUpdate()
    {
        if (mapImage == null) return;
        if (playerMovement == null || (!sourcesAssigned && !playerMovement.gameObject.activeInHierarchy))
        {
            // The parked ship and the surface can both have a player. Prefer the active area's body.
            playerMovement = null;
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                playerMovement = root.GetComponentInChildren<PlayerMovement>();
                if (playerMovement != null) break;
            }
            if (playerMovement == null)
            {
                var named = GameObject.Find(playerName);
                playerMovement = named != null ? named.GetComponent<PlayerMovement>() : null;
                if (playerMovement == null) playerMovement = FindFirstObjectByType<PlayerMovement>();
            }
            poseReady = false;
        }
        // Same gate as oxygen: hide during menus, intro and ship flight.
        bool available = playerMovement != null && playerMovement.CanUseSuitOxygen && !playerMovement.ReadingLander &&
            !playerMovement.inMinigame && (!TerminalToolInput.CurrentTool || TerminalToolInput.CurrentTool == this);
        float target = raised && !(suit && (suit.Unloading || suit.AtControl)) ? 1f : 0;
        lift = GamePreferences.ReducedMotion ? target : Mathf.MoveTowards(lift, target, Time.deltaTime * (suit && suit.AtControl ? 3.8f : 1.45f));
        bool show = available && lift > 0;
        if (canvas && anchorToScreen) canvas.enabled = show && raised;
        // The instrument powers down on the belt. Menus and cutscenes still hide it.
        if (receiver && receiver.activeSelf != available) receiver.SetActive(available);
        if (available && anchorToScreen && housing) PositionHandset();
        else if (gripState != GripState.Unknown) ResetReceiverAudio();
        bool listing = TrackerOpen && trackerPanel.activeSelf;
        bool plotVisible = show && !listing && !SignalLost;
        bool powered = plotVisible && !onBelt;
        if (glass && glass.activeSelf != powered) glass.SetActive(powered);
        if (feed) feed.enabled = powered;
        mapImage.gameObject.SetActive(show);
        if (!show)
        {
            CloseTracker();
            focusProgress = readback = 0;
            poseReady = false;
            return;
        }
        if (chart) mapImage.color = SignalLost ? Color.black : Color.white;
        displayRoot.SetActive(plotVisible);
        if (!plotVisible && !listing) return;
        if (!sourcesAssigned && (objectiveSystem == null || objectiveSystem.gameObject.scene != SceneManager.GetActiveScene()))
        {
            // Landing keeps the ship loaded. Track the active planet, not its parked ship screen.
            objectiveSystem = null;
            foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                objectiveSystem = root.GetComponentInChildren<ObjectiveSystem>();
                if (objectiveSystem != null) break;
            }
        }
        SyncIcons();
        ValidatePin();
        if (listing)
        {
            RefreshTasks(false);
            if (EventSystem.current && EventSystem.current.currentSelectedGameObject)
                lastSelection = EventSystem.current.currentSelectedGameObject;
            UpdateTaskDirections();
            return;
        }
        UpdateMapPose();
        topography?.Update(mapPosition, mapHeading);
        UpdateNavigation();
        UpdateLabelFade(returnMarker);
        UpdateLabelFade(refillTarget);
        foreach (var marker in objectiveIcons) UpdateLabelFade(marker);
        UpdateOxygen();
    }

    private void UpdateMapPose()
    {
        Vector3 position = playerMovement.transform.position;
        float heading = playerMovement.transform.eulerAngles.y;
        // Ground, symbols and compass use one smoothed pose so they stay lined up.
        // A new scene or teleport should settle immediately rather than scroll across the level.
        if (!poseReady || Vector3.Distance(mapPosition, position) > viewRadius * 2)
        {
            mapPosition = position;
            lastPlayerPosition = position;
            mapFollowOffset = Vector3.zero;
            mapHeading = heading;
            poseReady = true;
        }
        float follow = 1 - Mathf.Exp(-Time.deltaTime / .09f);
        // Keep the lag as a small offset so large world coordinates don't stall the easing.
        mapFollowOffset = (mapFollowOffset + (lastPlayerPosition - position)) * (1 - follow);
        mapPosition = position + mapFollowOffset;
        lastPlayerPosition = position;
        mapHeading = Mathf.LerpAngle(mapHeading, heading, follow);
    }

    // A separately mounted instrument can provide its own scene references.
    public void SetSources(PlayerMovement movement, ObjectiveSystem objectives, Transform destination = null)
    {
        sourcesAssigned = true;
        if (objectiveSystem != objectives || playerMovement != movement) pinnedObjective = null;
        if (playerMovement != movement) poseReady = false;
        playerMovement = movement;
        objectiveSystem = objectives;
        returnPoint = destination;
        nearestMarker = null;
        nearestRefill = null;
    }
    private Vector2 PlotPosition(Vector3 destination)
    {
        Vector3 offset = destination - mapPosition;
        float yaw = mapHeading * Mathf.Deg2Rad;
        // Player faces up. World markers turn the opposite way as the player turns.
        return new Vector2(offset.x * Mathf.Cos(yaw) - offset.z * Mathf.Sin(yaw),
            offset.x * Mathf.Sin(yaw) + offset.z * Mathf.Cos(yaw)) * (PlotRadius / Mathf.Max(1, viewRadius));
    }
    private void UpdateNavigation()
    {
        float heading = mapHeading;
        int bearing = Mathf.RoundToInt(Mathf.Repeat(heading, 360f)) % 360;
        if (previousBearing != bearing)
        {
            previousBearing = bearing;
            bearingReadout.text = $"HDG {bearing:000} {Directions[(bearing + 22) / 45 % 8]}";
        }
        compassRose.localRotation = Quaternion.Euler(0, 0, heading);
        for (int i = 0; i < compassLabels.Count; i++)
            compassLabels[i].rectTransform.anchoredPosition = PlotCenter + Bearing(i * 90 - heading) * 196;
        northTab.anchoredPosition = compassLabels[0].rectTransform.anchoredPosition;
        // Keep world positions fixed. Reserve label space for the nearest objective first.
        occupiedAreas.Clear();
        occupiedAreas.Add(new Rect(PlotCenter - Vector2.one * 16, Vector2.one * 32));
        MapMarker nearest = pinnedObjective ? objectiveIcons.Find(m => m.objective == pinnedObjective)
            : NearestTask(SelectedTracker);
        float nearestDistance = float.MaxValue;
        foreach (var marker in objectiveIcons)
        {
            var waypoint = marker.objective.TrackerTarget;
            bool available = waypoint && marker.objective.isActiveAndEnabled &&
                (marker.objective.IsRunning || marker.objective.IsComplete);
            if (available) marker.point = PlotPosition(waypoint.position);
            bool outside = marker.point.magnitude > MarkerRadius;
            ShowMarker(marker, available && (clampToEdge || !outside));
            marker.kind = MarkerStyleFor(marker.objective);
        }
        nearestMarker = nearest;
        if (nearest != null && nearest.icon.gameObject.activeSelf) PlaceObjective(nearest);

        Transform destination = ReturnDestination;
        ShowMarker(returnMarker, destination != null);
        returnText.text = "";
        homeLabel.text = homeDistance.text = "";
        homeDirection.gameObject.SetActive(destination);
        if (destination != null)
        {
            returnMarker.point = PlotPosition(destination.position);
            PlaceMarker(returnMarker, 26, Green);
            float distance = ReturnDistance(destination);
            homeLabel.text = ReturnName;
            homeDistance.text = MissingRoute ? "-- M" : $"{distance:0} M";
            homeDirection.localRotation = Quaternion.Euler(0, 0, -Mathf.Atan2(returnMarker.point.x, returnMarker.point.y) * Mathf.Rad2Deg);
            returnText.text = MissingRoute ? ReturnName : $"{ReturnName} {distance:0}M";
        }
        foreach (var marker in objectiveIcons)
            if (marker != nearest && marker.icon.gameObject.activeSelf) PlaceObjective(marker);

        // A refill tracker finds real, active refill triggers. It never changes the O2 return budget.
        Transform trackedRefill = SelectedTracker == TrackerMode.Refill
            ? (pinnedRefill ? pinnedRefill : FindNearestRefill()) : null;
        ShowMarker(refillTarget, trackedRefill != null && trackedRefill != destination);
        if (refillTarget.icon.gameObject.activeSelf)
        {
            refillTarget.point = PlotPosition(trackedRefill.position);
            PlaceMarker(refillTarget, 22, Green);
        }

        // Give operating equipment priority over generic labels, even when tracking a refill.
        static string Countdown(MapMarker marker)
        {
            if (marker.objective is ExcavationDrillObjective drill) return drill.MarkerCountdown;
            return marker.objective.TryGetComponent<SurveyScan>(out var station) ? station.MarkerCountdown : null;
        }
        foreach (var marker in objectiveIcons)
            if (marker.icon.gameObject.activeSelf && Countdown(marker) is string countdown)
                PlaceLabel(marker, countdown);

        // A selected task already has a name in the header. Leave the terrain visible on landings.
        if (nearest != null && nearest.icon.gameObject.activeSelf && Countdown(nearest) == null && (!IsLander || nearest.kind != MarkerKind.Objective))
            PlaceLabel(nearest, KindName(nearest.kind));
        if (destination != null && !IsLander) PlaceLabel(returnMarker, returnText.text);
        if (refillTarget.icon.gameObject.activeSelf)
            PlaceLabel(refillTarget, $"REFILL {Vector3.Distance(playerMovement.transform.position, trackedRefill.position):0}M");
        foreach (MarkerKind kind in System.Enum.GetValues(typeof(MarkerKind)))
        {
            if ((nearest != null && nearest.kind == kind) || (IsLander && kind == MarkerKind.Objective)) continue;
            var marker = objectiveIcons.Where(m => m.kind == kind && m.icon.gameObject.activeSelf && !m.objective.IsComplete)
                .OrderBy(m => m.point.sqrMagnitude).FirstOrDefault();
            if (marker != null && Countdown(marker) == null) PlaceLabel(marker, KindName(kind));
        }

        Transform target = trackedRefill != null ? trackedRefill : nearest != null ? nearest.objective.TrackerTarget : null;
        var targetMode = nearest != null ? (TrackerMode)nearest.kind : SelectedTracker;
        Color targetColor = TrackerColor(targetMode);
        targetText.color = targetDetail.color = targetMode == TrackerMode.Anomaly
            ? new Color32(137, 30, 35, 255) : TerminalUI.Dark;
        targetText.text = trackedRefill != null ? (IsLander ? "LANDER" : "REFILL STATION") : nearest != null ? TaskLabel(nearest.objective) :
            SelectedTracker == TrackerMode.Objective || SelectedTracker == TrackerMode.Overall
                ? "NO ACTIVE OBJECTIVES" : SelectedTracker == TrackerMode.Refill
                    ? "NO REFILL FOUND" : "NO " + Singular(SelectedTracker) + " FOUND";
        objectiveHeading.text = TrackingSummary();
        if (target != null) nearestDistance = trackedRefill && trackedRefill == destination
            ? ReturnDistance(destination) : Vector3.Distance(playerMovement.transform.position, target.position);
        // Keep the arrow and distance beside the title, including when the title changes.
        float titleWidth = Mathf.Clamp(targetText.preferredWidth + 5, 80, target ? 268 : 400);
        titleWindow.sizeDelta = new Vector2(titleWidth, 44);
        titleWindow.anchoredPosition = new Vector2(30 - 320 + titleWidth / 2, 200);
        objectiveDirection.anchoredPosition = new Vector2(30 - 320 + titleWidth + 23, 200);
        distanceWindow.anchoredPosition = new Vector2(30 - 320 + titleWidth + 46 + 49, 200);
        targetDetail.text = target == destination && MissingRoute ? "" : target != null ? $"{nearestDistance:0} M" : "";
        float targetHeight = target != null ? target.position.y - playerMovement.transform.position.y : 0;
        bool differentLevel = Mathf.Abs(targetHeight) >= 3;
        targetDetail.fontSize = differentLevel ? 19 : 30;
        if (differentLevel) targetDetail.text += $"\n{Mathf.Abs(targetHeight):0}M {(targetHeight > 0 ? "ABOVE" : "BELOW")}";
        objectiveDirection.gameObject.SetActive(target != null);
        MapMarker tracked = trackedRefill != null ? (trackedRefill == destination ? returnMarker : refillTarget) : nearest;
        trackedPoint.gameObject.SetActive(tracked != null && tracked.icon.gameObject.activeSelf);
        if (target != null)
        {
            Vector2 direction = PlotPosition(target.position);
            objectiveDirection.localRotation = Quaternion.Euler(0, 0, -Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg);
            // A cluster at a distant bearing must not obscure the selected task.
            if (tracked.icon.gameObject.activeSelf)
            {
                tracked.backing.transform.SetAsLastSibling();
                tracked.icon.transform.SetAsLastSibling();
                tracked.elevation.transform.SetAsLastSibling();
            }
            trackedPoint.rectTransform.anchoredPosition = tracked.icon.rectTransform.anchoredPosition;
            trackedPoint.color = targetColor;
            trackedPoint.transform.SetAsLastSibling();
        }
        playerHalo.rectTransform.SetAsLastSibling();
        playerImage.rectTransform.SetAsLastSibling();
    }

    private readonly List<Transform> supplies = new List<Transform>();

    private static bool HasSupply(ResetOxygen station) => station && station.isActiveAndEnabled &&
        station.TryGetComponent<Collider>(out var trigger) && trigger.enabled && trigger.isTrigger;

    private Transform FindNearestRefill()
    {
        supplies.Clear();
        Transform known = ReturnDestination;
        if (IsLander)
        {
            if (known && known.gameObject.activeInHierarchy) supplies.Add(known);
            return nearestRefill = supplies.Count > 0 ? known : null;
        }
        // Test levels can have several independent supplies. Never offer them on a lander-only world.
        if (Time.unscaledTime >= nextStationCheck)
        {
            refillStations = FindObjectsByType<ResetOxygen>(FindObjectsSortMode.None);
            nextStationCheck = Time.unscaledTime + .5f;
        }
        foreach (var station in refillStations)
            if (HasSupply(station) && station.transform != known) supplies.Add(station.transform);
        if (known && known.gameObject.activeInHierarchy &&
            (!known.TryGetComponent<ResetOxygen>(out var source) || HasSupply(source))) supplies.Add(known);

        Transform best = null;
        float distance = float.MaxValue;
        Vector3 from = playerMovement.transform.position;
        foreach (var point in supplies)
        {
            float candidate = Vector3.Distance(from, point.position);
            if (candidate < distance) { best = point; distance = candidate; }
        }
        if (nearestRefill && supplies.Contains(nearestRefill) &&
            Vector3.Distance(from, nearestRefill.position) <= distance + Mathf.Max(1, distance * .1f))
            best = nearestRefill;
        return nearestRefill = best;
    }

    private static string KindName(MarkerKind kind)
    {
        return kind == MarkerKind.Anomaly ? "ANOMALY" : kind == MarkerKind.Signal ? "SIGNAL" : "OBJECTIVE";
    }
    private void PlaceObjective(MapMarker marker)
    {
        bool done = marker.objective.IsComplete;
        marker.icon.sprite = marker.kind == MarkerKind.Anomaly ? diamond : marker.kind == MarkerKind.Signal ? signal : star;
        // Keep symbols upright and the same shape, even when clamped to the map edge.
        marker.icon.rectTransform.localRotation = Quaternion.identity;
        Color color = marker.kind == MarkerKind.Anomaly ? Red : marker.kind == MarkerKind.Signal ? Ink : Amber;
        PlaceMarker(marker, (done ? 18 : 29) * Mathf.Clamp(objectiveIconScale, .5f, 1.5f),
            done ? new Color(Muted.r, Muted.g, Muted.b, .65f) : color);
        float height = marker.objective.TrackerTarget.position.y - playerMovement.transform.position.y;
        marker.elevation.gameObject.SetActive(!done && Mathf.Abs(height) >= 3);
        marker.elevation.rectTransform.anchoredPosition = marker.icon.rectTransform.anchoredPosition + Vector2.right * 18;
        marker.elevation.rectTransform.localRotation = Quaternion.Euler(0, 0, height > 0 ? 0 : 180);
    }
    private MapMarker CreateMarker(string name)
    {
        var marker = new MapMarker();
        string decoration = name.Replace("ObjectiveIcon_", "Marker ");
        marker.backing = Draw(decoration + " backing", navigationRect, disc, backgroundColor, PlotCenter, 30);
        marker.icon = Draw(name, navigationRect, star, Amber, PlotCenter, 22);
        marker.elevation = Draw(decoration + " height", navigationRect, arrow, Ink, PlotCenter, 8);
        marker.labelBacking = Box(decoration + " label backing", navigationRect, backgroundColor, PlotCenter, Vector2.one);
        marker.label = Label(decoration + " label", navigationRect, "", 0, 128, 23, Ink);
        marker.label.fontStyle = FontStyles.Bold;
        marker.label.gameObject.SetActive(false);
        marker.labelBacking.gameObject.SetActive(false);
        return marker;
    }
    private static void ShowMarker(MapMarker marker, bool show)
    {
        marker.icon.gameObject.SetActive(show);
        marker.backing.gameObject.SetActive(show);
        marker.elevation.gameObject.SetActive(false);
        marker.wantsLabel = false;
    }
    private bool SpaceFree(Rect area)
    {
        return !occupiedAreas.Exists(other => other.Overlaps(area));
    }
    private void PlaceMarker(MapMarker marker, float size, Color color)
    {
        // The symbol belongs to the world position. Only its caption may move to avoid a collision.
        Vector2 position = PlotCenter + Vector2.ClampMagnitude(marker.point, MarkerRadius);
        Vector2 footprint = Vector2.one * (size + 10);
        marker.icon.rectTransform.anchoredPosition = position;
        marker.icon.rectTransform.sizeDelta = Vector2.one * size;
        marker.icon.color = color;
        marker.backing.rectTransform.anchoredPosition = position;
        marker.backing.rectTransform.sizeDelta = Vector2.one * (size + 8);
        occupiedAreas.Add(new Rect(position - footprint / 2, footprint));
        marker.label.color = color;
    }
    private void PlaceLabel(MapMarker marker, string text)
    {
        marker.label.text = text;
        float width = marker.label.GetPreferredValues(text).x + 8;
        Vector2 size = new Vector2(width, 28);
        Vector2 point = marker.icon.rectTransform.anchoredPosition;
        // Keep the same side while it fits. If it needs to move, fade it out first.
        for (int attempt = -1; attempt < 22; attempt++)
        {
            int i = attempt < 0 ? marker.labelSlot : attempt;
            if (i < 0) continue;
            // At the edge, a long lander caption can only extend inward. Try
            // both sides of the drill timer before dropping the distance.
            float sign = (i & 1) == 0 ? 1 : -1;
            Vector2 offset;
            if (i < 10)
            {
                int row = i / 2;
                int step = (row + 1) / 2;
                offset = new Vector2(sign * (width / 2 + 21), (row % 2 == 1 ? 34 : -34) * step);
            }
            else
            {
                int slot = i - 10;
                offset = new Vector2(slot % 4 < 2 ? 0 : sign * 36, sign * 32 * (1 + slot / 4));
            }
            Vector2 position = point + offset;
            if (i == marker.labelSlot)
            {
                marker.label.rectTransform.anchoredPosition = position;
                marker.labelBacking.rectTransform.anchoredPosition = position;
            }
            var area = new Rect(position - size / 2, size);
            // All four label corners must fit inside the plot, away from the compass letters.
            Vector2 farthest = new Vector2(Mathf.Abs(position.x - PlotCenter.x), Mathf.Abs(position.y - PlotCenter.y)) + size / 2;
            if (farthest.sqrMagnitude > (PlotRadius - 2) * (PlotRadius - 2) || !SpaceFree(area)) continue;
            if (marker.labelSlot != i && marker.labelAlpha > 0) return;
            marker.labelSlot = i;
            marker.wantsLabel = true;
            marker.label.rectTransform.anchoredPosition = position;
            marker.label.rectTransform.sizeDelta = size;
            marker.labelBacking.rectTransform.anchoredPosition = position;
            marker.labelBacking.rectTransform.sizeDelta = size;
            marker.labelBacking.transform.SetAsLastSibling();
            marker.label.transform.SetAsLastSibling();
            occupiedAreas.Add(area);
            break;
        }
    }
    private static void UpdateLabelFade(MapMarker marker)
    {
        marker.labelAlpha = Mathf.MoveTowards(marker.labelAlpha, marker.wantsLabel ? 1 : 0, Time.deltaTime / .16f);
        if (!marker.wantsLabel && marker.labelAlpha == 0 && marker.objective is ExcavationDrillObjective)
            marker.label.text = "";
        marker.label.alpha = marker.labelAlpha;
        Color color = marker.labelBacking.color;
        color.a = marker.labelAlpha;
        marker.labelBacking.color = color;
        marker.label.gameObject.SetActive(marker.labelAlpha > 0);
        marker.labelBacking.gameObject.SetActive(marker.labelAlpha > 0);
    }
    private NavMeshPath returnRoute;
    private Transform routeTarget;
    private Vector3 routeStart, routeEnd;
    private float nextRouteCheck, routeLength;
    private bool routeKnown;
    private SuitAirGauge returnBell;
    private bool MissingRoute => returnBell && !routeKnown;

    private float ReturnDistance(Transform destination)
    {
        Vector3 from = playerMovement.transform.position, to = destination.position;
        if (routeTarget == destination && (routeEnd - to).sqrMagnitude < .01f &&
            (routeStart - from).sqrMagnitude < 4f && Time.time < nextRouteCheck)
            return routeLength;

        if (routeTarget != destination)
        {
            returnBell = destination.GetComponentInParent<SuitAirGauge>();
            if (!returnBell) returnBell = destination.GetComponentInChildren<SuitAirGauge>();
        }
        routeTarget = destination;
        routeStart = from;
        routeEnd = to;
        nextRouteCheck = Time.time + .5f;
        routeKnown = false;
        routeLength = Vector3.Distance(from, to);
        // The bell is carved out for enemies. Route to its open side, then walk through the door.
        var bell = returnBell;
        var approach = bell ? bell.transform.TransformPoint(0, 0, -1.95f) : to;
        if (bell && (from - bell.transform.position).sqrMagnitude < 9f && SuitAirGauge.Shelters(from))
        {
            routeKnown = true;
            return routeLength = 0;
        }
        returnRoute ??= new NavMeshPath();
        if (!NavMesh.SamplePosition(from, out var start, 3f, NavMesh.AllAreas) ||
            !NavMesh.SamplePosition(approach, out var end, 4f, NavMesh.AllAreas) ||
            !NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, returnRoute) ||
            returnRoute.status != NavMeshPathStatus.PathComplete)
            return routeLength;

        // Don't bill for the height of the player's camera or the station marker.
        float distance = Vector3.ProjectOnPlane(from - start.position, Vector3.up).magnitude;
        Vector3 last = start.position;
        foreach (Vector3 corner in returnRoute.corners)
        {
            distance += Vector3.Distance(last, corner);
            last = corner;
        }
        routeKnown = true;
        return routeLength = distance + Vector3.ProjectOnPlane(last - to, Vector3.up).magnitude;
    }

    // The field instruments and receiver use one return calculation, even
    // when the handheld itself is switched off during an analysis.
    internal (int percent, bool warning, bool shortOfAir) ReturnReserve(float fraction)
    {
        if (!playerMovement) return (0, fraction <= .30f, false);
        Transform destination = ReturnDestination;
        float needed = destination ? playerMovement.ReturnAirFraction(ReturnDistance(destination)) : 0;
        int percent = Mathf.CeilToInt(Mathf.Max(.3f, needed + .05f) * 100 - .001f);
        // Zero means there is no reliable route to mark on the instrument scale.
        if (!destination || MissingRoute) return (0, fraction <= .3f, false);
        return (percent, fraction <= percent * .01f, fraction < needed);
    }

    private void UpdateOxygen()
    {
        // Supply and expected return cost use the same tuned endurance profile.
        float fraction = playerMovement.OxygenFraction;
        oxygenRing.fillAmount = (.5f - OxygenSweep / 720) + fraction * OxygenSweep / 360;
        oxygenText.text = OxygenPercent(fraction) + "%";
        Transform destination = ReturnDestination;
        var (returnPercent, warning, shortOfAir) = ReturnReserve(fraction);
        float returnAt = returnPercent * .01f;
        bool critical = fraction <= PlayerMovement.CriticalOxygenFraction;
        oxygenText.color = oxygenRing.color = critical || shortOfAir ? Red : warning ? Amber : Green;
        advisory.color = warning || critical || shortOfAir ? oxygenRing.color : Navy;
        returnOxygenTick.gameObject.SetActive(destination && !MissingRoute && returnPercent <= 100);
        if (returnOxygenTick.gameObject.activeSelf)
        {
            float angle = (returnAt - .5f) * OxygenSweep;
            returnOxygenTick.anchoredPosition = DialCenter + Bearing(angle) * OxygenRadius;
            returnOxygenTick.localRotation = Quaternion.Euler(0, 0, -angle);
        }

        oxygenState.color = warning || critical || shortOfAir ? TerminalUI.Dark : Ink;
        if (critical) oxygenState.text = "O2 CRITICAL\nFIND REFILL";
        else if (destination && MissingRoute) oxygenState.text = warning ? "LOW O2\nFIND REFILL" : "ROUTE UNKNOWN\nCHECK RETURN";
        else if (shortOfAir) oxygenState.text = "RETURN TOO FAR\nFIND REFILL";
        else if (warning) oxygenState.text = destination ? "RETURN NOW" : "LOW O2\nFIND REFILL";
        else oxygenState.text = destination ? $"RETURN WHEN O2\nREACHES {returnPercent}%" : "O2 OK";
    }

    internal static int OxygenPercent(float fraction) =>
        Mathf.Clamp(Mathf.RoundToInt(fraction * 100), fraction > 0 ? 1 : 0, 100);
    private static bool IsLander => SceneSwap.OnSurface || ResetOxygen.LandingSupply;
    private static string ReturnName => IsLander ? "LANDER" : "REFILL";
    private Transform ReturnDestination
    {
        get
        {
            var supply = ResetOxygen.LandingSupply;
            if (supply && supply.Connected && supply.gameObject.scene == SceneManager.GetActiveScene())
                return supply.transform;
            if (!SceneSwap.OnSurface) return returnPoint ? returnPoint : playerMovement.CurrentOxygenStation;
            if (!cabin)
            {
                var lander = FindFirstObjectByType<Lander>();
                if (lander && lander.landerButton) cabin = lander.landerButton.transform;
            }
            return cabin;
        }
    }
    private void SyncIcons()
    {
        // The ship stays loaded on a landing. Offer its analyzer only after a
        // sample is loaded, without adding it to the surface completion rules.
        if (surveySystem != objectiveSystem)
        {
            surveySystem = objectiveSystem;
            analyzer = SceneSwap.OnSurface && objectiveSystem ? FindFirstObjectByType<Sampler>() : null;
        }
        bool showAnalyzer = Available(analyzer);
        for (int i = objectiveIcons.Count - 1; i >= 0; i--)
        {
            var pair = objectiveIcons[i];
            if (pair.objective && objectiveSystem && (objectiveSystem.Objectives.Contains(pair.objective) ||
                (showAnalyzer && pair.objective == analyzer))) continue;
            if (nearestMarker == pair) nearestMarker = null;
            foreach (var graphic in new Graphic[] { pair.icon, pair.elevation, pair.backing, pair.label, pair.labelBacking })
                if (graphic != null) Destroy(graphic.gameObject);
            objectiveIcons.RemoveAt(i);
        }
        if (objectiveSystem == null) return;
        foreach (var objective in objectiveSystem.Objectives) EnsureMarker(objective);
        if (showAnalyzer) EnsureMarker(analyzer);
    }

    private ObjectiveSystem surveySystem;
    private Sampler analyzer;
    private void EnsureMarker(Objective objective)
    {
        if (!objective) return;
        foreach (var item in objectiveIcons)
            if (item.objective == objective) return;
        var marker = CreateMarker("ObjectiveIcon_" + objective.Title);
        marker.objective = objective;
        marker.elevation.name = "Objective height " + objective.Title;
        objectiveIcons.Add(marker);
    }
    public void SetPlayerIcon(Sprite sprite, Color color)
    {
        if (playerImage == null) return;
        playerImage.sprite = sprite != null ? sprite : arrow;
        playerImage.color = color;
    }
    private static Image Draw(string name, RectTransform parent, Sprite sprite, Color color, Vector2 position, float size)
    {
        var image = new GameObject(name, typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent, false);
        image.gameObject.layer = parent.gameObject.layer;
        image.rectTransform.anchorMin = image.rectTransform.anchorMax = Vector2.one * .5f;
        image.rectTransform.anchoredPosition = position;
        image.rectTransform.sizeDelta = Vector2.one * size;
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }
    private TMP_Text Label(string name, RectTransform parent, string value, float y, float width, float size, Color color)
    {
        var text = new GameObject(name, typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
        text.transform.SetParent(parent, false);
        text.gameObject.layer = parent.gameObject.layer;
        text.rectTransform.anchorMin = text.rectTransform.anchorMax = Vector2.one * .5f;
        text.rectTransform.anchoredPosition = new Vector2(0, y);
        text.rectTransform.sizeDelta = new Vector2(width, Mathf.Max(26, size * 1.4f));
        text.font = navigationFont != null ? navigationFont : TMP_Settings.defaultFontAsset;
        text.fontSize = size;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Overflow;
        text.alignment = TextAlignmentOptions.Center;
        text.color = color;
        text.text = value;
        text.raycastTarget = false;
        return text;
    }
    private Sprite MakeSprite(bool outline, bool square)
    {
        int size = square ? 32 : 384;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            Vector2 point = new Vector2(x + .5f, y + .5f) - Vector2.one * size / 2;
            // A narrow, pointed diamond stays distinct from square building footprints.
            float distance = square ? Mathf.Abs(point.x) * 1.5f + Mathf.Abs(point.y) : point.magnitude;
            float alpha = square ? (distance <= 15 ? 1 : 0) : Mathf.Clamp01(size / 2f - distance);
            if (outline) alpha *= Mathf.Clamp01(distance - (size / 2f - 23f));
            texture.SetPixel(x, y, new Color(1, 1, 1, alpha));
        }
        texture.Apply();
        var sprite = Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * .5f);
        artwork.Add(sprite);
        return sprite;
    }
    private Sprite MakeGuides()
    {
        // The moving compass is independent of the fixed, draining oxygen scale.
        return RadialArtwork(440, (radius, angle) =>
        {
            if (radius >= 214 && radius < 217) return 255;
            float offset = Mathf.Abs(Mathf.DeltaAngle(angle, Mathf.Round(angle / 11.25f) * 11.25f));
            if (radius >= 205 && radius <= 218 && offset < .48f) return 222;
            if (radius > 26 && radius < 174 && radius % 16 < 8 &&
                Mathf.Abs(Mathf.DeltaAngle(angle, Mathf.Round(angle / 90) * 90)) * Mathf.Deg2Rad * radius < 1.3f) return 95;
            return 0;
        });
    }

    private Sprite MakeOxygenRim()
    {
        return RadialArtwork(384, (radius, angle) =>
        {
            if (Mathf.Abs(radius - OxygenRadius) > 8 || Mathf.Abs(angle) > OxygenSweep / 2) return 0;
            float slot = (angle / OxygenSweep + .5f) * 20;
            int tick = Mathf.RoundToInt(slot);
            if (Mathf.Abs(slot - tick) < .038f && (tick % 2 == 0 || radius > OxygenRadius)) return 0;
            return 255;
        });
    }

    private Sprite RadialArtwork(int size, System.Func<float, float, byte> alpha)
    {
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            var v = new Vector2(x + .5f, y + .5f) - Vector2.one * (size * .5f);
            pixels[y * size + x] = new Color32(255, 255, 255, alpha(v.magnitude, Mathf.Atan2(v.x, v.y) * Mathf.Rad2Deg));
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        var sprite = Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * .5f, 100, 0, SpriteMeshType.FullRect);
        artwork.Add(sprite);
        return sprite;
    }

    private Sprite MakeSymbol(bool station)
    {
        const int size = 32;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = Mathf.Abs(x - 15.5f), dy = Mathf.Abs(y - 15.5f);
            float radius = Mathf.Sqrt(dx * dx + dy * dy);
            bool lit = station ? (radius >= 12 && radius <= 15) || radius < 5
                : Mathf.Max(dx, dy) >= 11 && Mathf.Max(dx, dy) <= 14;
            texture.SetPixel(x, y, lit ? Color.white : Color.clear);
        }
        texture.Apply();
        var sprite = Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * .5f);
        artwork.Add(sprite);
        return sprite;
    }
    private Sprite MakeStar()
    {
        const int size = 64;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        var corners = new Vector2[10];
        // Alternate the five tips and five inner corners, starting with the top tip.
        for (int i = 0; i < corners.Length; i++)
            corners[i] = Vector2.one * 32 + Bearing(i * 36) * (i % 2 == 0 ? 30 : 13);

        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            Vector2 point = new Vector2(x + .5f, y + .5f);
            bool inside = false;
            // Each edge crossing switches between the inside and outside of the star.
            for (int i = 0, j = corners.Length - 1; i < corners.Length; j = i++)
            {
                Vector2 a = corners[i], b = corners[j];
                if ((a.y > point.y) != (b.y > point.y) &&
                    point.x < (b.x - a.x) * (point.y - a.y) / (b.y - a.y) + a.x)
                    inside = !inside;
            }
            texture.SetPixel(x, y, inside ? Color.white : Color.clear);
        }
        texture.Apply();
        var sprite = Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * .5f);
        artwork.Add(sprite);
        return sprite;
    }
    private Sprite MakeArrow()
    {
        const int size = 32;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float halfWidth = (size - 1 - y) * .46f;
            bool inside = Mathf.Abs(x - 15.5f) <= halfWidth && y > 3 && (y >= 10 || Mathf.Abs(x - 15.5f) > (10 - y) * .65f);
            texture.SetPixel(x, y, inside ? Color.white : Color.clear);
        }
        texture.Apply();
        var sprite = Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * .5f);
        artwork.Add(sprite);
        return sprite;
    }

    private void OnDisable()
    {
        CloseTracker();
        ResetReceiverAudio();
        drawAtFeet = false;
        lastGlance = 0;
        focusProgress = readback = 0;
        if (canvas != null && anchorToScreen) canvas.enabled = false;
        if (mapImage != null) mapImage.gameObject.SetActive(false);
        if (receiver) receiver.SetActive(false);
        if (feed) feed.enabled = false;
    }
    private void OnDestroy()
    {
        topography?.Dispose();
        if (feed)
        {
            feed.targetTexture = null;
            Destroy(feed.gameObject);
        }
        if (phosphor) Destroy(phosphor);
        if (chart) { chart.Release(); Destroy(chart); }
        if (displayRoot != null) Destroy(displayRoot);
        foreach (var sprite in artwork)
        {
            if (sprite == null) continue;
            Destroy(sprite.texture);
            Destroy(sprite);
        }
    }
}
