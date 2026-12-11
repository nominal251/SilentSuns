using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class AirCompMinigame : Objective, IMinigame
{
    [SerializeField] private GameObject camera;
    [SerializeField] private GameObject cameraToMinigame;
    [SerializeField] private PlayerMovement playerMovement;
    [SerializeField] private Transform buttonParent;
    [SerializeField] private GameObject bar;
    [SerializeField] private List<LayoutElement> sections = new List<LayoutElement>();
    [SerializeField] private GameObject playerObjectiveHUD; //Temp

    private bool hudWasActive;

    private List<int> cuts = new List<int>();

    [SerializeField] private int numCorrect;
    private MinigameManager minigameManager;
    private List<int> percentForBar = new List<int>();
    public List<int> correctOrder = new List<int>();

    public List<Color> normalColors = new List<Color>();

    public List<UnityEngine.UI.Button> buttons = new List<UnityEngine.UI.Button>();

    private TMPro.TMP_Text status;
    private TMPro.TMP_Text[] legends;
    private RectTransform spectrum;
    private TMPro.TMP_Text[] gasMarkers;
    private Image[] rankLights;

    void Awake()
    {
        if (minigameManager == null)
        {
            GameObject tmp = GameObject.Find("Minigame Manager");
            minigameManager = tmp.GetComponent<MinigameManager>();
        }

        if (camera == null)
        {
            camera = GameObject.Find("Player Camera");
        }

        if (cameraToMinigame == null)
        {
            cameraToMinigame = GameObject.Find("AirComp Minigame Starter/AirComp Cam Spot");
        }

        if (playerMovement == null)
        {
            GameObject tmp = GameObject.Find("Player");
            playerMovement = tmp.GetComponent<PlayerMovement>();
        }
    }

    public override string Title => "Analyze atmosphere";

    public override string GetProgressText() =>
        IsComplete ? "Air composition analysis complete" : "Analyze the air composition";

    public void StartMinigame()
    {
        HideHUD();
        playerMovement.MinigameOnOff(); //turns camera rotation off

        Cursor.lockState = CursorLockMode.Confined;
        Cursor.visible = true;

        minigameManager.FrameBoard(camera, cameraToMinigame.transform, this);

        bar.SetActive(true);

        if (!status) BuildPanel();
        if (correctOrder.Count > 0) return;
        ResetColors();
        status.color = SurveyInstrumentPanel.Signal;
        status.text = "0 / " + buttons.Count + " selected";

        CreateBarValues();

        BarGenerator();
        CreateSortedList();
    }

    protected override void OnObjectiveReset()
    {
        numCorrect = 0;
        correctOrder.Clear();
    }

    void CreateBarValues()
    {
        // Keep trying until an attempt produces no duplicate cuts
        while (!TryCreateBarValues()) { }
    }

    bool TryCreateBarValues()
    {
        cuts.Clear();
        percentForBar.Clear();

        int remaining = 100;
        int currentValue = 0;

        percentForBar.Add(currentValue);

        for (int i = 0; i < 7; i++)
        {
            int cutsLeft = 8 - i;

            int min = 5;
            int max = Mathf.Min(22, remaining - (cutsLeft - 1) * 3);

            int cut = Random.Range(min, max + 1);

            if (cuts.Contains(cut))
            {
                return false; // duplicate, start over
            }

            cuts.Add(cut);

            currentValue += cut;
            remaining -= cut;

            percentForBar.Add(currentValue);
        }

        // The last section is whatever is left, so it needs the same check
        if (remaining < 3 || cuts.Contains(remaining))
        {
            return false;
        }

        cuts.Add(remaining);
        percentForBar.Add(100);

        return true;
    }

    public void EndMinigame()
    {
        RestoreHUD();
        playerMovement.MinigameOnOff(); //turns camera rotation back on

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        minigameManager.ReleaseView(this);

        bar.SetActive(false);
    }

    void CreateSortedList()
    {
        for (int i = 0; i < percentForBar.Count - 1; i++)
        {
            correctOrder.Add(i);
        }

        for (int i = 0; i < correctOrder.Count; i++)
        {
            for (int j = 0; j < correctOrder.Count - 1; j++)
            {
                int diffA = percentForBar[correctOrder[j] + 1] - percentForBar[correctOrder[j]];
                int diffB = percentForBar[correctOrder[j + 1] + 1] - percentForBar[correctOrder[j + 1]];

                if (diffA > diffB)
                {
                    int temp = correctOrder[j];
                    correctOrder[j] = correctOrder[j + 1];
                    correctOrder[j + 1] = temp;
                }
            }
        }

        correctOrder.Reverse();
    }

    private string Gas(int index) => ((char)('A' + index)).ToString();

    private void BuildPanel()
    {
        var original = sections[0].GetComponentInParent<Canvas>();
        var panel = SurveyInstrumentPanel.Mount(bar, camera.GetComponent<Camera>());
        SurveyInstrumentPanel.Header(panel, "AIR COMPOSITION", new Color32(152, 190, 248, 255), () => minigameManager.EndIfActive(this));
        SurveyInstrumentPanel.Label(panel, "Select bands from widest to narrowest.", 0, 112, 830, 40, 25, SurveyInstrumentPanel.Ink);
        spectrum = SurveyInstrumentPanel.Plate(panel, "Spectrum", 0, 51, 820, 73, SurveyInstrumentPanel.Well).rectTransform;
        legends = new TMPro.TMP_Text[buttons.Count];
        gasMarkers = new TMPro.TMP_Text[sections.Count];
        for (int i = 0; i < sections.Count; i++)
        {
            var segment = sections[i].GetComponent<Image>();
            SurveyInstrumentPanel.Place(segment.rectTransform, spectrum, 0, 0, 1, 48);
            segment.color = normalColors[i];
            segment.raycastTarget = false;
            SurveyInstrumentGraphic.Fit(segment.transform, SurveyInstrumentGraphic.Motif.Band, 0, 0, 1, 1, normalColors[i]).Stretch();
            gasMarkers[i] = SurveyInstrumentPanel.Label(spectrum, Gas(i), 0, 0, 30, 36, 23, Color.black, TMPro.TextAlignmentOptions.Center);
            legends[i] = SurveyInstrumentPanel.StyleKey(buttons[i], panel, -309 + i % 4 * 206, -21 - i / 4 * 61,
                189, 51, "GAS " + Gas(i), normalColors[i]);
        }
        SurveyInstrumentPanel.Plate(panel, "Readout rule", 0, -126, 830, 2, SurveyInstrumentPanel.Face);
        status = SurveyInstrumentPanel.Label(panel, "", -95, -164, 640, 56, 24, SurveyInstrumentPanel.Signal);
        rankLights = new Image[buttons.Count];
        for (int i = 0; i < rankLights.Length; i++)
            rankLights[i] = SurveyInstrumentPanel.Plate(panel, "Rank lamp", 286 + i * 17, -164, 10, 18, SurveyInstrumentPanel.Face);
        original.gameObject.SetActive(false);
    }

    void BarGenerator()
    {
        for (int i = 0; i < sections.Count; i++)
        {
            float width = (percentForBar[i + 1] - percentForBar[i]) * 8.2f;
            float center = -410 + percentForBar[i] * 8.2f + width * .5f;
            var rect = (RectTransform)sections[i].transform;
            rect.anchoredPosition = new Vector2(center, 0);
            rect.sizeDelta = new Vector2(Mathf.Max(1, width - 2), 73);
            gasMarkers[i].rectTransform.anchoredPosition = new Vector2(center, -24);
            gasMarkers[i].color = SurveyInstrumentPanel.Ink;
            gasMarkers[i].transform.SetAsLastSibling();
        }
    }

    public void CheckIfCorrect()
    {
        var selected = EventSystem.current?.currentSelectedGameObject;
        if (!selected || IsComplete || numCorrect >= correctOrder.Count) return;
        if (!int.TryParse(selected.name, out int choice)) return;
        int rank = correctOrder.IndexOf(choice);
        if (rank < 0 || rank < numCorrect) return;
        int next = correctOrder[numCorrect];
        if (selected.name != next.ToString())
        {
            numCorrect = 0;
            ResetColors();
            status.color = SurveyInstrumentPanel.Amber;
            status.text = "Sequence reset. Start with the widest band.";
            return;
        }
        legends[next].text = Gas(next) + "  [" + (numCorrect + 1) + "]";
        legends[next].color = SurveyInstrumentPanel.Signal;
        rankLights[numCorrect].color = normalColors[next];
        numCorrect++;
        status.color = SurveyInstrumentPanel.Signal;
        status.text = numCorrect + " / " + buttons.Count + " selected";
        if (numCorrect == buttons.Count)
        {
            Complete();
            minigameManager.EndIfActive(this);
        }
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

    void ResetColors()
    {
        for (int i = 0; i < buttons.Count; i++)
        {
            legends[i].text = "GAS " + Gas(i);
            legends[i].color = SurveyInstrumentPanel.Ink;
            rankLights[i].color = SurveyInstrumentPanel.Face;
        }
    }

    void OnTriggerEnter(Collider collider)
    {
        if (collider.name != "Player Body") return;
        if (IsComplete || !IsRunning) return;
        minigameManager.StartMinigame(this);
    }

    void OnTriggerExit(Collider collider)
    {
        if (collider.name != "Player Body") return;
        minigameManager.EndIfActive(this);
    }
}