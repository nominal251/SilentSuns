using TMPro;
using SilentSuns.Menu;
using UnityEngine.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

public class Sampler : Objective
{
    public Button analyzeButton;
    public TextMeshPro statusText;
    [SerializeField, Min(1f)] private float analysisSeconds = 20f;

    private ObjectiveSystem system;
    private int totalRequired;
    private int stored;
    private int analyzed;
    private Planet sampledPlanet;
    private bool analyzing;
    private bool pendingStart;
    private float remaining;

    private void Start()
    {
        if (analyzeButton != null)
        {
            analyzeButton.onInteracted.AddListener(HandlePress);
            analyzeButton.SetConsoleAvailability(() => this && IsRunning && !analyzing && stored > 0, "ANALYZE LOCKED");
        }
        SceneSwap.SurfaceEntered += HandleSurfaceEntered;
        if (statusText && statusText.transform.parent)
        {
            Camera feed = statusText.transform.parent.GetComponentInChildren<Camera>(true);
            if (feed && feed.targetTexture)
            {
                BuildDisplay(feed);
                statusText.enabled = false;
            }
        }

        foreach (var s in FindObjectsByType<ObjectiveSystem>(FindObjectsInactive.Include))
        {
            if (s.gameObject.scene == SceneSwap.SurfaceScene) continue;
            system = s;
            system.Register(this); // ignores duplicates
            break;
        }
    }

    private void OnDestroy()
    {
        if (analyzeButton != null) analyzeButton.onInteracted.RemoveListener(HandlePress);
        SceneSwap.SurfaceEntered -= HandleSurfaceEntered;
        if (display) Destroy(display.gameObject);
        if (core) Destroy(core);
        if (statusText && display) statusText.enabled = true;
    }

    private static int CountSamplesInSurface()
    {
        Scene surface = SceneSwap.SurfaceScene;
        if (!surface.IsValid()) return 0;

        int count = 0;
        foreach (GameObject root in surface.GetRootGameObjects())
            count += root.GetComponentsInChildren<SampleItem>(true).Length;
        return count;
    }

    private void HandleSurfaceEntered()
    {
        int count = CountSamplesInSurface();
        if (count == 0) return; // no samples on this planet
        sampledPlanet = Planet.ForSurface(SceneSwap.SurfaceScene.name);

        if (IsActive && !IsComplete)
        {
            totalRequired += count; // still working through earlier samples
            return;
        }

        ResetObjective();           // clears progress (and the pause flag)
        SetPaused(system != null && system.Suspended); // restore the system's pause state
        totalRequired = count;
        pendingStart = true;        // starts in Update once unpaused
    }

    public override Transform TrackerTarget => stored > 0 && !analyzing ? transform : null;
    public override string TrackerLabel => "Return sample to analyzer";

    public bool Collect()
    {
        if (!IsRunning) return false;
        stored++;
        return true;
    }

    private RectTransform display;
    private TMP_Text tally, state, footer;
    private RawImage image;
    private Texture2D core;
    private Color32[] pixels;
    private readonly TMP_Text[] labels = new TMP_Text[3];
    private readonly RectTransform[] fills = new RectTransform[3];
    private readonly float[] shares = new float[3];
    private readonly string[] readings = new string[3];
    private readonly string[] pending = new string[3];
    private static readonly Color Gold = new Color32(245,205,122,255);
    private static readonly Color Cyan = new Color32(125,222,222,255);
    private int lastStep = -1;
    private string surface;

    private void BuildDisplay(Camera feed)
    {
        display = ShipSurveyReadout.CreateDisplay(feed);
        var panel = TerminalUI.Panel("Analyzer", display, 0,0,1,1,new Color32(14,21,67,255)).transform;
        TerminalUI.Text("Instrument",panel,"Sample analyzer",.05f,.035f,.58f,.12f,41);
        tally = TerminalUI.Text("Sample count",panel,"",.61f,.05f,.34f,.1f,28);
        tally.alignment = TextAlignmentOptions.MidlineRight;
        TerminalUI.Panel("Rule",panel,.05f,.17f,.90f,.005f,TerminalUI.Ink);
        state = TerminalUI.Text("Scan state",panel,"",.05f,.185f,.9f,.12f,34);
        state.color = Cyan;
        image = TerminalUI.Rect("Core scan",panel,.05f,.345f,.28f,.40f).gameObject.AddComponent<RawImage>();
        pixels = new Color32[80*80];
        core = new Texture2D(80,80,TextureFormat.RGBA32,false) { filterMode = FilterMode.Point };
        image.texture = core;
        for (int i=0; i<3; i++)
        {
            float y = .32f + .155f*i;
            labels[i] = TerminalUI.Text("Reading",panel,"",.368f,y,.22f,.122f,30);
            var track = TerminalUI.Panel("Full scale",panel,.57f,y+.032f,.38f,.063f,new Color32(40,54,98,255));
            fills[i] = TerminalUI.Panel("Measured share",track.transform,0,0,0,1,Gold).rectTransform;
            for (int tick=1; tick<20; tick++)
                TerminalUI.Panel("Division",track.transform,tick/20f,0,.006f,1,new Color32(8,13,73,190));
        }
        TerminalUI.Panel("Sample prompt",panel,.044f,.826f,.912f,.123f,TerminalUI.Dark);
        footer = TerminalUI.Text("Instruction",panel,"",.06f,.826f,.88f,.123f,26);
    }

    private void DrawSample(float progress, bool loaded)
    {
        // Cache the grid and the final sample image when the instrument is idle.
        int step = !loaded ? -2 : !analyzing ? 401 : Mathf.FloorToInt(progress*400);
        if (step == lastStep) return;
        lastStep = step;
        float front = analyzing ? 40 - 33*Mathf.Cos(5*progress*Mathf.PI) : 80;
        for (int i=0; i<pixels.Length; i++)
        {
            int x=i%80, y=i/80;
            float px=(x-40)/29f, py=(y-40)/23f;
            float grain=Mathf.PerlinNoise(x*.14f,y*.14f);
            pixels[i] = x%10==0 || y%10==0 ? new Color32(36,59,108,255) : new Color32(7,15,44,255);
            if (loaded && px*px+py*py < .63f+.57f*grain)
                pixels[i] = Color.Lerp(TerminalUI.Dark,Cyan,(.21f+grain*.8f)*(x>front?.4f:1f));
            if (analyzing && Mathf.Abs(x-front)<1) pixels[i]=Color.white;
            if (y<2 && x<80*progress) pixels[i]=Cyan;
        }
        core.SetPixels32(pixels);
        core.Apply(false);
    }

    private void PrepareReadings()
    {
        surface = sampledPlanet ? sampledPlanet.Surface : "";
        var lines = surface.Split('\n');
        for (int i=0; i<3; i++)
        {
            bool measured = ShipSurveyReadout.ParseReading(i<lines.Length ? lines[i] : "",
                out string value, out string symbol, out shares[i]);
            pending[i] = measured ? symbol + "  ..." : "--";
            readings[i] = measured ? symbol + "  " + value.Substring(0,value.IndexOf('%')+1)
                : value.Length > 0 ? value : "--";
        }
    }

    private void HandlePress()
    {
        if (!IsRunning || analyzing || stored <= 0) return;
        PrepareReadings();
        stored--;
        analyzing = true;
        remaining = analysisSeconds;
        SurveyFeedback.Tone(this,"scan");
    }

    private void Update()
    {
        if (pendingStart && !IsPaused)
        {
            pendingStart = false;
            TriggerObjectiveStart();
        }

        if (analyzing && IsRunning) // frozen while paused
        {
            remaining -= Time.deltaTime;
            if (remaining <= 0f) FinishAnalysis();
        }
        RefreshText();
    }

    private void FinishAnalysis()
    {
        analyzing = false;
        analyzed++;
        SurveyFeedback.Tone(this,"file");
        if (analyzed >= totalRequired)
        {
            if (sampledPlanet) sampledPlanet.terrainAnalyzed = true;
            CompletePhase();
        }
    }

    public override string GetProgressText() => $"{Title}: {analyzed}/{totalRequired}";

    protected override void OnObjectiveReset()
    {
        initialized = false;
        surface = null;
        analyzed = 0; stored = 0; totalRequired = 0; analyzing = false; pendingStart = false;
    }

    private (int count, int total, int tray, int seconds, bool active, bool done, bool rejected) lastState;
    private bool initialized;
    private void RefreshText()
    {
        if (!statusText) return;
        bool result = !analyzing && analyzed > 0;
        bool rejected = analyzeButton && analyzeButton.ShowingRejection && stored == 0 && !analyzing && !IsComplete;
        int seconds = analyzing ? Mathf.CeilToInt(remaining) : 0;
        var current = (analyzed,totalRequired,stored,seconds,IsActive,IsComplete,rejected);
        bool unchanged = initialized && lastState == current;
        if (unchanged && !analyzing) return;
        if (display)
        {
            float progress = analyzing ? Mathf.Clamp01(1 - remaining / analysisSeconds) : result ? 1 : 0;
            DrawSample(progress, analyzing || result || stored > 0);
            for (int i=0; i<3; i++)
            {
                float u = Mathf.SmoothStep(0,1,(progress - i*.26f)/.48f);
                labels[i].text = result || (analyzing && u >= 1) ? readings[i] : analyzing ? pending[i] : "--";
                fills[i].anchorMax = new Vector2(shares[i]*u,1);
            }
        }
        if (unchanged) return;
        initialized = true;
        lastState = current;
        string message = analyzing ? $"ANALYZING   {seconds/60:00}:{seconds%60:00}" :
            IsComplete ? "ALL SAMPLES FILED" : result ? "SAMPLE FILED" :
            stored > 0 ? "SAMPLE READY" : "TRAY EMPTY";
        string hint = analyzing ? "Reading surface composition..." :
            IsComplete ? "Analysis complete. Survey log updated." :
            stored > 0 ? $"{stored} ready. Press ANALYZE." :
            rejected ? "Tray empty. Collect a sample." :
            IsActive ? "Collect a surface sample." : "No samples to analyze.";
        statusText.text = $"SAMPLES ANALYZED: {analyzed}/{totalRequired}\n{message}\n" +
            (result && !string.IsNullOrEmpty(surface) ? surface.Replace("\n"," / ") + "\n" : "") + hint;
        if (!display) return;
        tally.text = totalRequired == 0 ? "STANDBY" : $"FILED  {analyzed}/{totalRequired}";
        state.text = message;
        footer.text = hint;
    }
}
