using TMPro;
using UnityEngine;

public class CompScanner : MonoBehaviour
{
    public PlanetManager planetManager;
    public TextMeshPro compText;
    public Button startButton;
    [SerializeField] private AudioClip completeClip;

    private AudioSource panelAudio;
    private Planet scanTarget;
    private float progress;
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
        startButton.onInteracted.AddListener(StartScan);
        panelAudio = ShipPanelAudio.CreateEmitter(startButton);
    }

    private void StartScan()
    {
        var target = planetManager.CurrentPlanet;
        if (!target || target.compComplete || scanTarget) return;
        if (interruptedTarget == target) interruptedTarget = null;
        scanTarget = target;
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
            compText.text = $"SCAN FILED\nATMOSPHERE  {target.atmoText1}  {target.atmoText2}\nSURFACE  {target.compText1}  {target.compText2}";
        else if (scanTarget)
            compText.text = rejected ? $"SCAN IN PROGRESS   {percent}%\nStay in orbit." : $"SCANNING   {percent}%\nStay in orbit.";
        else if (target == interruptedTarget) compText.text = "SCAN INTERRUPTED\nPress SCAN to restart.";
        else compText.text = "CONTACT IN RANGE\nPress SCAN for composition.";
    }

    private void OnDisable()
    {
        scanTarget = null;
        interruptedTarget = null;
        initialized = false;
    }

    private void OnDestroy()
    {
        if (startButton) startButton.onInteracted.RemoveListener(StartScan);
    }
}
