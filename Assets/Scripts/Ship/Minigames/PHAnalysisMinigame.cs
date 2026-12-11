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

    private int color = -1;
    protected override void OnObjectiveReset() => color = -1;
    private TMPro.TMP_Text reading;
    private static readonly int WavePhase = Shader.PropertyToID("_Phase");
    private Material liquidSurface;

    private void OnDestroy()
    {
        if (liquidSurface) Destroy(liquidSurface);
    }

    private void Update()
    {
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

    public override string Title => "Test sample acidity";

    public override string GetProgressText() =>
        IsComplete ? "pH analysis complete" : "Analyze the pH sample";

    public void StartMinigame()
    {
        HideHUD();
        playerMovement.MinigameOnOff(); //turns camera rotation off
        minigameManager.FrameBoard(camera, cameraToMinigame.transform, this);
        Cursor.lockState = CursorLockMode.Confined;
        Cursor.visible = true;

        phBar.SetActive(true);
        if (color < 0) color = Random.Range(0, ScaleColors.Length);
        if (reading == null) BuildPanel();
        reading.color = SurveyInstrumentPanel.Signal;
        reading.text = "Match the color to the acidity level.";
        colorImage.color = ScaleColor(color);
    }

    public void EndMinigame()
    {
        RestoreHUD();
        playerMovement.MinigameOnOff(); //turns camera rotation back on
        minigameManager.ReleaseView(this);
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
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
        var selected = EventSystem.current?.currentSelectedGameObject;
        if (selected == null || !int.TryParse(selected.name, out int value) || IsComplete) return;
        if (value == color)
        {
            Complete();
            minigameManager.EndIfActive(this);
            return;
        }
        reading.color = SurveyInstrumentPanel.Amber;
        reading.text = value < color ? "TRY A HIGHER pH" : "TRY A LOWER pH";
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
        var keys = phBar.GetComponentsInChildren<UnityEngine.UI.Button>(true);
        var panel = SurveyInstrumentPanel.Mount(phBar, camera.GetComponent<Camera>());
        SurveyInstrumentPanel.Header(panel, "SAMPLE ACIDITY", SurveyInstrumentPanel.Signal, () => minigameManager.EndIfActive(this));
        SurveyInstrumentPanel.Label(panel, "SAMPLE", -289, 100, 252, 38, 20, SurveyInstrumentPanel.Signal);
        SurveyInstrumentPanel.Label(panel, "pH SCALE", 135, 100, 550, 38, 20, SurveyInstrumentPanel.Signal);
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
        foreach (var key in keys)
        {
            if (!int.TryParse(key.name, out var n) || n < 0 || n >= ScaleColors.Length) continue;
            var tint = ScaleColor(n);
            SurveyInstrumentPanel.StyleKey(key, panel, -90 + n % 5 * 113, 44 - n / 5 * 59, 100, 49, n.ToString(), Color.clear);
            SurveyInstrumentPanel.Plate(key.transform, "Reference swatch", -29, 0, 21, 25, tint);
        }
        SurveyInstrumentPanel.Plate(panel, "Readout rule", 0, -126, 830, 2, SurveyInstrumentPanel.Face);
        reading = SurveyInstrumentPanel.Label(panel, "", 0, -164, 830, 50, 27, SurveyInstrumentPanel.Signal);
        original.gameObject.SetActive(false);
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
            minigameManager.StartMinigame(this);
    }

    void OnTriggerExit(Collider collider)
    {
        if (collider.name != "Player Body" || minigameManager == null) return;
        minigameManager.EndIfActive(this);
    }
}