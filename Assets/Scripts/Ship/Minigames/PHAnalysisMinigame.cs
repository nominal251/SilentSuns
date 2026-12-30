using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class PHAnalysisMinigame : Objective, IMinigame
{
    [SerializeField] private PlayerMovement playerMovement;
    [SerializeField] private GameObject phBar;
    [SerializeField] private Image colorImage;
    [SerializeField] private GameObject camera;
    [SerializeField] private GameObject cameraToMinigame;
    [SerializeField] private GameObject playerObjectiveHUD; //Temp
    private MinigameManager minigameManager;
    private bool hudWasActive;

    private Planet planet;
    private int color = -1;
    private Slider scale;
    private UnityEngine.UI.Button record;
    private TMPro.TMP_Text positionLabel;
    private Image preview;
    private Texture2D spectrum;
    private int target;
    private int tolerance;
    protected override void OnObjectiveReset()
    {
        color = -1;
        if (scale) scale.SetValueWithoutNotify(50);
    }
    private TMPro.TMP_Text reading;
    private static readonly int WavePhase = Shader.PropertyToID("_Phase");
    private Material liquidSurface;
    private TMPro.TMP_Text sampleCode;
    private readonly TMPro.TMP_Text[] scaleCodes = new TMPro.TMP_Text[15];
    private static readonly string[] Codes = { "+", "X", "=", "O", "H", "#", "V", "%", "T", "*", "Z", "!", "L", "?", "Y" };
    private bool coded;

    private void RefreshCodes()
    {
        coded = SilentSuns.Menu.GamePreferences.PatternCues;
        sampleCode.transform.parent.gameObject.SetActive(coded);
        sampleCode.text = Codes[color];
        foreach (var code in scaleCodes) if (code) code.gameObject.SetActive(coded);
        if (!IsComplete) reading.text = coded ? "Line up the matching symbol, then record." : "Match the sample color, then record.";
    }

    private void OnDestroy()
    {
        if (liquidSurface) Destroy(liquidSurface);
        if (spectrum) Destroy(spectrum);
    }

    private void Update()
    {
        if (reading && phBar.activeInHierarchy && color >= 0 && coded != SilentSuns.Menu.GamePreferences.PatternCues)
            RefreshCodes();
        if (!liquidSurface || !phBar.activeInHierarchy) return;
        const float sloshPeriod = 4.5f;
        float phase = SilentSuns.Menu.GamePreferences.ReducedMotion ? 0f :
            Mathf.Repeat(Time.time, sloshPeriod) * (2f * Mathf.PI / sloshPeriod);
        liquidSurface.SetFloat(WavePhase, phase);
    }

    void Awake()
    {
        minigameManager = GetComponentInParent<MinigameManager>();
        if (minigameManager == null)
            foreach (var root in gameObject.scene.GetRootGameObjects())
                if ((minigameManager = root.GetComponentInChildren<MinigameManager>()) != null) break;

        if (camera == null)
        {
            camera = GameObject.Find("Player Camera");
        }

        if (cameraToMinigame == null)
        {
            cameraToMinigame = GameObject.Find("pH Analysis Minigame Starter/pH Cam Spot");
        }

        if (playerMovement == null)
        {
            GameObject tmp = GameObject.Find("Player");
            if (tmp != null) playerMovement = tmp.GetComponent<PlayerMovement>();
        }
    }

    public override string GetProgressText() =>
        IsComplete ? "pH analysis complete" : "Analyze the pH sample";

    public override string TrackerLabel => "Water acidity";
    public override string Title => "Test sample acidity";

    public void StartMinigame()
    {
        HideHUD();
        playerMovement.SetInstrumentFocus(true);
        minigameManager.FrameBoard(camera, cameraToMinigame.transform, this, phBar);
        Cursor.lockState = CursorLockMode.Confined;
        Cursor.visible = true;

        phBar.SetActive(true);
        planet = Planet.ForSurface(gameObject.scene.name);
        // The dial has 100 positions. Only the calibrated 0–14 pH goes in the field notes.
        color = planet ? Mathf.Clamp(planet.waterPH, 0, 14) : 2;
        tolerance = planet ? Mathf.Clamp(planet.waterTestTolerance, 0, 10) : 2;
        target = Division(color);
        if (reading == null) BuildPanel();
        reading.color = SurveyInstrumentPanel.Signal;
        RefreshCodes();
        colorImage.color = ScaleColor(color);
        scale.interactable = record.interactable = true;
        ShowPosition(scale.value);
        scale.Select();
        SurveyFeedback.Tone(this,"cal");StartCoroutine(SurveyFeedback.Meter(reading.transform.parent));
    }

    public void EndMinigame()
    {
        RestoreHUD();
        playerMovement.SetInstrumentFocus(false);
        minigameManager.ReleaseView(this);
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        var events = EventSystem.current;
        if (events && events.currentSelectedGameObject && events.currentSelectedGameObject.transform.IsChildOf(phBar.transform))
            events.SetSelectedGameObject(null);
        phBar.SetActive(false);
    }

    //Searches every loaded scene
    private static GameObject FindInLoadedScenes(string objectName)
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded) continue;

            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == objectName) return t.gameObject;
        }
        return null;
    }

    private void HideHUD()
    {
        if (playerObjectiveHUD == null)
            playerObjectiveHUD = FindInLoadedScenes("SurveyMinimap(Clone)");

        if (playerObjectiveHUD == null) return;

        hudWasActive = playerObjectiveHUD.activeSelf;
        playerObjectiveHUD.SetActive(false);
    }

    private void RestoreHUD()
    {
        if (playerObjectiveHUD != null && hudWasActive)
            playerObjectiveHUD.SetActive(true);
        hudWasActive = false;
    }

    public void CheckIfCorrect()
    {
        if (!scale || !scale.isActiveAndEnabled || IsComplete) return;
        int pick = (int)scale.value;
        if (Mathf.Abs(pick - target) <= tolerance)
        {
            if (planet) planet.measuredWaterPH = color;
            reading.color = SurveyInstrumentPanel.Signal;
            reading.text = "pH " + color + "   /   READING FILED";
            scale.interactable = record.interactable = false;
            SurveyFeedback.Tone(this, "right");
            StartCoroutine(SurveyFeedback.Sweep(record.transform, true));
            Complete();
            minigameManager.StartCoroutine(SurveyFeedback.Done(minigameManager, this, phBar));
            return;
        }

        SurveyFeedback.Tone(this, "wrong");
        StartCoroutine(SurveyFeedback.Sweep(record.transform, false));
        reading.color = SurveyInstrumentPanel.Amber;
        reading.text = pick < target ? "TRY A HIGHER pH" : "TRY A LOWER pH";
        scale.Select();
    }

    private static int Division(int ph) => 1 + Mathf.RoundToInt(ph * 99f / 14);

    private void ShowPosition(float value)
    {
        positionLabel.text = "INDEX   " + ((int)value).ToString("D3");
        preview.color = spectrum.GetPixel((int)value - 1, 0);
    }

    private static readonly string[] ScaleColors =
    {
        "#C21006", "#EE2C23", "#F54D40", "#FC6023", "#FFD10F", "#FAE704", "#74CC22", "#41A044",
        "#11E47B", "#48C1F8", "#0285D7", "#0854A8", "#4904CF", "#790AA7", "#400579"
    };

    private static Color ScaleColor(int index)
    {
        ColorUtility.TryParseHtmlString(ScaleColors[index], out var tint);
        return tint;
    }

    private void BuildPanel()
    {
        var original = colorImage.canvas;
        var panel = SurveyInstrumentPanel.Mount(phBar, camera.GetComponent<Camera>());
        GetComponent<SurveyScan>()?.FitLens(panel);
        SurveyInstrumentPanel.Header(panel, "SAMPLE ACIDITY", SurveyInstrumentPanel.Signal, () => minigameManager.EndIfActive(this));
        SurveyInstrumentPanel.Label(panel, "SAMPLE", -289, 100, 252, 38, 20, SurveyInstrumentPanel.Signal);
        SurveyInstrumentPanel.Label(panel, "TEST STRIP", 135, 100, 550, 38, 20, SurveyInstrumentPanel.Signal, TMPro.TextAlignmentOptions.Center);
        SurveyInstrumentPanel.Label(panel, "1", -125, 100, 44, 38, 20, SurveyInstrumentPanel.Ink, TMPro.TextAlignmentOptions.Center);
        SurveyInstrumentPanel.Label(panel, "100", 395, 100, 44, 38, 20, SurveyInstrumentPanel.Ink, TMPro.TextAlignmentOptions.Center);
        var rim = SurveyInstrumentPanel.Plate(panel, "Sample frame", -289, -10, 252, 175, new Color32(67, 93, 104, 255));
        colorImage = SurveyInstrumentPanel.Plate(rim.transform, "Sample swatch", 0, 0, 246, 169, Color.white);
        var shader = Resources.Load<Shader>("AcidityWaterline");
        if (shader && shader.isSupported)
        {
            var air = new GameObject("Sample surface", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            SurveyInstrumentPanel.Place(air.rectTransform, colorImage.transform, 0, 0, 246, 169);
            air.raycastTarget = false;
            air.maskable = false;
            liquidSurface = new Material(shader);
            air.material = liquidSurface;
        }
        var patch = SurveyInstrumentPanel.Plate(rim.transform, "Sample code", 0, -16, 52, 52, new Color32(4,7,32,240));
        sampleCode = SurveyInstrumentPanel.Label(patch.transform,"",0,0,52,52,35,Color.white,TMPro.TextAlignmentOptions.Center);
        BuildScale(panel);
        SurveyInstrumentPanel.Plate(panel, "Readout rule", 0, -126, 830, 2, SurveyInstrumentPanel.Face);
        reading = SurveyInstrumentPanel.Label(panel, "", 0, -164, 830, 50, 27, SurveyInstrumentPanel.Signal);
        original.gameObject.SetActive(false);
    }

    private void BuildScale(RectTransform panel)
    {
        const float width = 520;
        const float center = 135;
        const float top = 30;
        // Preserve all fifteen original liquid colors exactly at their calibration marks.
        spectrum = new Texture2D(100, 1, TextureFormat.RGBA32, false)
        {
            name = "Water test strip", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
        };
        for (int ph = 0; ph < ScaleColors.Length; ph++)
        {
            int mark = Division(ph);
            if (ph > 0)
            {
                int left = Division(ph - 1);
                Color a = ScaleColor(ph - 1), b = ScaleColor(ph);
                for (int n = left; n <= mark; n++)
                    spectrum.SetPixel(n - 1, 0, Color.Lerp(a, b, (n - left) / (float)(mark - left)));
            }
            float x = center + width * ((mark - 1f) / 99f - .5f);
            SurveyInstrumentPanel.Plate(panel, "Calibration mark", x, -8, 2, 9, SurveyInstrumentPanel.Ink);
            scaleCodes[ph] = SurveyInstrumentPanel.Label(panel, Codes[ph], x, -29, 30, 28, 24,
                SurveyInstrumentPanel.Ink, TMPro.TextAlignmentOptions.Center);
        }
        spectrum.Apply(false);

        SurveyInstrumentPanel.Plate(panel, "Scale rim", center, top, width + 6, 66, SurveyInstrumentPanel.Face);
        var strip = new GameObject("Color scale", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        SurveyInstrumentPanel.Place(strip.rectTransform, panel, center, top, width, 60);
        strip.texture = spectrum;
        // At either end the cursor straddles the edge. Give the whole handle
        // a hit area without changing the stops or stretching the colors.
        strip.raycastPadding = new Vector4(-8, -5, -8, -5);
        // Put the centers of texels 1 and 100 at the ends of the slider travel.
        strip.uvRect = new Rect(.005f, 0, .99f, 1);
        scale = strip.gameObject.AddComponent<Slider>();
        scale.minValue = 1;
        scale.maxValue = 100;
        scale.wholeNumbers = true;
        scale.value = 50;
        var handle = SurveyInstrumentPanel.Plate(strip.transform, "Cursor", 0, 0, 9, 12, SurveyInstrumentPanel.Well);
        var line = SurveyInstrumentPanel.Plate(handle.transform, "Indicator", 0, 0, 3, 68, Color.white);
        scale.handleRect = handle.rectTransform;
        scale.targetGraphic = line;

        preview = SurveyInstrumentPanel.Plate(panel, "Selected color", -100, -75, 52, 40, Color.white);
        positionLabel = SurveyInstrumentPanel.Label(panel, "", 60, -75, 230, 48, 27, SurveyInstrumentPanel.Ink);
        var face = SurveyInstrumentPanel.Plate(panel, "Record reading", 302, -75, 190, 48, Color.white);
        record = face.gameObject.AddComponent<UnityEngine.UI.Button>();
        record.targetGraphic = face;
        SurveyInstrumentPanel.StyleKey(record, panel, 302, -75, 190, 48, "RECORD", SurveyInstrumentPanel.Signal);
        record.onClick.AddListener(CheckIfCorrect);
        scale.onValueChanged.AddListener(ShowPosition);
    }

    void OnTriggerEnter(Collider collider)
    {
        if (collider.name != "Player Body") return;
        if (IsComplete || !IsRunning || minigameManager == null) return;
        var enteringPlayer = collider.GetComponentInParent<PlayerMovement>();
        if (enteringPlayer != null)
        {
            playerMovement = enteringPlayer;
            var view = enteringPlayer.GetComponentInChildren<Camera>();
            if (view != null) camera = view.gameObject;
        }
        if (playerMovement != null && camera != null && cameraToMinigame != null)
            minigameManager.EnterSite(this, collider);
    }

    void OnTriggerExit(Collider collider)
    {
        if (collider.name != "Player Body" || minigameManager == null) return;
        minigameManager.ExitSite(this);
    }
}
