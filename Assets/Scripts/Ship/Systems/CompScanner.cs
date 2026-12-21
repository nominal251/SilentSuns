using TMPro;
using UnityEngine;

public class CompScanner : MonoBehaviour
{
    public PlanetManager planetManager;
    public TextMeshPro compText;
    public Button startButton;
    [SerializeField] private AudioClip completeClip;

    private AudioSource panelAudio, sweep;
    private bool pausedSweep;
    private Planet scanTarget;
    private float progress;
    public float ActiveProgress => scanTarget ? progress : 0;
    private int shownPercent = -1;
    private Planet shownPlanet;
    private bool shownFiled;
    private bool initialized, shownRejection, shownLoss;
    private Planet interruptedTarget;
    private float lostUntil;

    private void Start()
    {
        ShipSurveyReadout.MountComposition(GetComponentInChildren<Camera>(), this);
        startButton.SetConsoleAvailability(() => planetManager.CurrentPlanet &&
            !planetManager.CurrentPlanet.compComplete && !scanTarget, "SCAN UNAVAILABLE");
        startButton.ClickGain = .36f;
        startButton.onInteracted.AddListener(StartScan);
        panelAudio = ShipPanelAudio.CreateEmitter(startButton);
        sweep = ShipPanelAudio.Cue(this,"SpectrumSweep");
    }

    private void StartScan()
    {
        var target = planetManager.CurrentPlanet;
        if (!target || target.compComplete || scanTarget) return;
        if (interruptedTarget == target) interruptedTarget = null;
        scanTarget = target;
        pausedSweep = false;
        if (sweep && sweep.clip) sweep.Play();
        progress = 0;
    }

    private void Update()
    {
        var target = planetManager.CurrentPlanet;
        if (scanTarget && scanTarget != target)
        {
            interruptedTarget = scanTarget;
            lostUntil = Time.unscaledTime + 3f;
            scanTarget = null;
        }
        if (target && target.compComplete) scanTarget = null;
        if (scanTarget && !SilentSuns.Menu.TerminalPause.BlocksGameplayInput)
        {
            progress = Mathf.MoveTowards(progress, 1f, .15f * Time.deltaTime);
            if (progress >= 1)
            {
                scanTarget.compComplete = true;
                scanTarget = null;
                if (completeClip) panelAudio.PlayOneShot(completeClip);
            }
        }
        if (sweep)
        {
            if (!scanTarget && (sweep.isPlaying || pausedSweep)) { sweep.Stop(); pausedSweep=false; }
            else if (scanTarget && pausedSweep != SilentSuns.Menu.TerminalPause.BlocksGameplayInput)
            {
                pausedSweep = !pausedSweep;
                if (pausedSweep) sweep.Pause(); else sweep.UnPause();
            }
        }
        bool filed = target && target.compComplete;
        int percent = scanTarget ? Mathf.FloorToInt(progress * 100) : -1;
        bool rejected = startButton.ShowingRejection;
        bool lost = !target && interruptedTarget && Time.unscaledTime < lostUntil;
        if (initialized && shownPlanet == target && shownFiled == filed && shownPercent == percent &&
            shownLoss == lost && shownRejection == rejected) return;
        shownLoss = lost;
        shownRejection = rejected;
        initialized = true;
        shownPlanet = target;
        shownFiled = filed;
        shownPercent = percent;
        if (lost) compText.text = "SCAN INTERRUPTED\nLEFT ORBIT";
        else if (!target && rejected) compText.text = "SCAN LOCKED\nEnter orbit first.";
        else if (!target) compText.text = "NO CONTACT IN RANGE\nEnter orbit to scan.";
        else if (filed)
            compText.text = $"SCAN FILED\nATMOSPHERE  {target.Atmosphere.Replace("\n", "  ")}\nSURFACE  {target.Surface.Replace("\n", "  ")}";
        else if (scanTarget)
            compText.text = rejected ? $"SCAN IN PROGRESS   {percent}%\nStay in orbit." : $"SCANNING   {percent}%\nStay in orbit.";
        else if (target == interruptedTarget) compText.text = "SCAN INTERRUPTED\nPress SCAN to restart.";
        else compText.text = "CONTACT IN RANGE\nPress SCAN for composition.";
    }

    private void OnDisable()
    {
        if (sweep) sweep.Stop();
        pausedSweep=false;
        scanTarget = null;
        interruptedTarget = null;
        initialized = false;
    }

    private void OnDestroy()
    {
        if (startButton) startButton.onInteracted.RemoveListener(StartScan);
    }
}
