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

    private readonly string[] gases = { "O2", "Ar", "H2", "CO2", "He", "CH4", "N2", "SO2" };
    private readonly float[] abundance = new float[8];
    private bool measured;

    [SerializeField] private int numCorrect;
    private Planet planet;
    private MinigameManager minigameManager;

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

    public override string GetProgressText() =>
        IsComplete ? "Air composition analysis complete" : "Analyze the air composition";

    public override string TrackerLabel => "Air composition";
    public override string Title => "Analyze atmosphere";

    public void StartMinigame()
    {
        HideHUD();
        playerMovement.SetInstrumentFocus(true);

        Cursor.lockState = CursorLockMode.Confined;
        Cursor.visible = true;

        minigameManager.FrameBoard(camera, cameraToMinigame.transform, this, bar);

        bar.SetActive(true);

        planet = Planet.ForSurface(gameObject.scene.name);
        if (correctOrder.Count > 0) return;
        ReadSample();
        if (!status) BuildPanel();
        ResetColors();
        status.color = SurveyInstrumentPanel.Signal;
        status.text = "0 / " + correctOrder.Count + " selected";
        BarGenerator();
    }

    protected override void OnObjectiveReset()
    {
        numCorrect = 0;
        correctOrder.Clear();
    }

    // Rank the same measurements that the ship and field record will file.
    // Missing constituents are not invented to fill the rest of the spectrum.
    private void ReadSample()
    {
        System.Array.Clear(abundance,0,abundance.Length);
        if (planet)
        {
            foreach (string row in planet.Atmosphere.Split('\n'))
            {
                int split=row.IndexOf('%');
                if (split<=0 || !float.TryParse(row.Substring(0,split),
                    System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,
                    out float amount) || !(amount>0 && amount<=100)) continue;
                string symbol=row.Substring(split+1).Trim();
                if (symbol.Length==0) continue;
                int slot=System.Array.IndexOf(gases,symbol);
                if(slot<0)
                {
                    slot=System.Array.FindLastIndex(abundance,value=>value==0);
                    if(slot<0) continue;
                    gases[slot]=symbol;
                }
                abundance[slot]=amount;
            }
        }
        measured=System.Array.Exists(abundance,v=>v>0);
        // The standalone calibration bench has no planet. Use distinct reference
        // bands there without writing synthetic values into a survey.
        if(!measured)
        {
            float[] reference={11,18,5,16,9,22,6,13};
            reference.CopyTo(abundance,0);
        }
        for(int i=0;i<abundance.Length;i++) if(abundance[i]>0) correctOrder.Add(i);
        correctOrder.Sort((a,b)=>abundance[b].CompareTo(abundance[a]));
    }

    public void EndMinigame()
    {
        RestoreHUD();
        playerMovement.SetInstrumentFocus(false);

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        minigameManager.ReleaseView(this);

        bar.SetActive(false);
    }

    private string Gas(int index) => measured ? gases[index] : ((char)('A'+index)).ToString();
    private string KeyLabel(int index) => measured ? gases[index] : "BAND "+Gas(index);

    private void BuildPanel()
    {
        var original = sections[0].GetComponentInParent<Canvas>();
        var panel = SurveyInstrumentPanel.Mount(bar, camera.GetComponent<Camera>());
        GetComponent<SurveyScan>()?.FitLens(panel);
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
                189, 51, KeyLabel(i), normalColors[i]);
        }
        SurveyInstrumentPanel.Plate(panel, "Readout rule", 0, -126, 830, 2, SurveyInstrumentPanel.Face);
        status = SurveyInstrumentPanel.Label(panel, "", -95, -164, 640, 56, 24, SurveyInstrumentPanel.Signal);
        rankLights = new Image[buttons.Count];
        for (int i = 0; i < correctOrder.Count; i++)
            rankLights[i] = SurveyInstrumentPanel.Plate(panel, "Rank lamp", 286 + i * 17, -164, 10, 18, SurveyInstrumentPanel.Face);
        original.gameObject.SetActive(false);
    }

    void BarGenerator()
    {
        float start=-410;
        for(int i=0;i<sections.Count;i++)
        {
            var rect=(RectTransform)sections[i].transform;
            bool present=abundance[i]>0;
            sections[i].gameObject.SetActive(present);
            gasMarkers[i].gameObject.SetActive(present);
            if(!present) continue;
            float width=abundance[i]*8.2f;
            float center=start+width*.5f;
            start+=width;
            rect.anchoredPosition=new Vector2(center,0);
            rect.sizeDelta=new Vector2(Mathf.Max(1,width-2),73);
            // Keep trace bands to scale, identifying them on the matching key.
            gasMarkers[i].text=Gas(i);
            gasMarkers[i].rectTransform.anchoredPosition=new Vector2(center,-22);
            gasMarkers[i].gameObject.SetActive(width>=55);
            gasMarkers[i].color=SurveyInstrumentPanel.Ink;
            gasMarkers[i].transform.SetAsLastSibling();
        }
    }

    public void CheckIfCorrect()
    {
        var selected = EventSystem.current?.currentSelectedGameObject;
        if (!selected || IsComplete || numCorrect >= correctOrder.Count) return;
        if (!int.TryParse(selected.name, out int choice)) return;
        int rank = correctOrder.IndexOf(choice);
        if (rank >= 0 && rank < numCorrect) return;
        int next = correctOrder[numCorrect];
        if (choice<0 || choice>=abundance.Length) return;
        if (abundance[choice]!=abundance[next])
        {
            numCorrect = 0;
            ResetColors();
            status.color = SurveyInstrumentPanel.Amber;
            status.text = rank<0 ? Gas(choice)+" not detected. Try again." : Gas(choice)+" is too low. Start again.";
            SurveyFeedback.Tone(this,"wrong");
            if (rank >= 0) StartCoroutine(SurveyFeedback.Sweep(sections[choice].transform,false));
            StartCoroutine(SurveyFeedback.Sweep(selected.transform,false));
            return;
        }
        if (choice!=next) // Equal measured concentrations may be selected in either order.
        {
            correctOrder[rank]=next;
            correctOrder[numCorrect]=next=choice;
        }
        StartCoroutine(SurveyFeedback.Sweep(sections[next].transform,true));
        SurveyFeedback.Tone(this,numCorrect+1==correctOrder.Count?"right":"band",1+numCorrect*.055f);
        legends[next].text = Gas(next) + "  [" + (numCorrect + 1) + "]";
        legends[next].color = SurveyInstrumentPanel.Signal;
        rankLights[numCorrect].color = normalColors[next];
        numCorrect++;
        status.color = SurveyInstrumentPanel.Signal;
        status.text = numCorrect + " / " + correctOrder.Count + " selected";
        if (numCorrect == correctOrder.Count)
        {
            if (planet && measured) planet.airAnalyzed = true;
            status.text="AIR READING FILED";
            Complete(); minigameManager.StartCoroutine(SurveyFeedback.Done(minigameManager,this,bar));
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
            legends[i].text = KeyLabel(i) + (measured && abundance[i]>0 && abundance[i]*8.2f<55 ? "  TRACE" : "");
            legends[i].color = SurveyInstrumentPanel.Ink;
            if (rankLights[i]) rankLights[i].color = SurveyInstrumentPanel.Face;
        }
    }

    void OnTriggerEnter(Collider collider)
    {
        if (collider.name != "Player Body") return;
        if (IsComplete || !IsRunning) return;
        playerMovement=collider.GetComponentInParent<PlayerMovement>();
        if (!playerMovement) return;
        camera=playerMovement.GetComponentInChildren<Camera>().gameObject;
        minigameManager.EnterSite(this, collider);
    }

    void OnTriggerExit(Collider collider)
    {
        if (collider.name != "Player Body") return;
        minigameManager.ExitSite(this);
    }
}
