using UnityEngine;
using SilentSuns.Menu;
using UnityEngine.UI;
using TMPro;

public class Spectrogram : MonoBehaviour
{
    public PlanetManager planetManager;
    public AudioSource spectrogramScreen;
    public TextMeshPro spectrogramBackgroundText;
    public Image spectrogramImage;
    public Button confirmButton;
    [InspectorName("ScreenZoneWaveform")] public SineUI sineUI;
    [Range(0, 1)] public float volume = 1f;
    [SerializeField, Min(.1f)] private float recordingSeconds = 10f;
    private TMP_Text recordingLabel;
    private UnityEngine.UI.Image captionBand;
    private Planet contact;
    private bool recording;
    private bool interrupted;
    private float speakerGain;
    private bool monitoring;
    [SerializeField, Range(0,1)] private float monitorGain = .38f;

    private void Start()
    {
        if (spectrogramScreen)
        {
            ShipPanelAudio.RouteToEffects(spectrogramScreen);
            speakerGain = spectrogramScreen.volume;
        }
        spectrogramImage.fillAmount=0;
        captionBand=SilentSuns.Menu.TerminalUI.Panel("Recording strip",spectrogramImage.transform,0,.84f,1,.16f,new Color32(12,23,38,255));
        captionBand.raycastTarget=false;
        recordingLabel=SilentSuns.Menu.TerminalUI.Text("Record state",captionBand.transform,"",.05f,0,.9f,1,6);
        recordingLabel.alignment=TextAlignmentOptions.Center;
        captionBand.gameObject.SetActive(false);
        confirmButton.SetConsoleAvailability(() => planetManager.CurrentPlanet && !planetManager.CurrentPlanet.waveformComplete && sineUI.isMatched && !recording, "AWAIT SIGNAL LOCK");
        confirmButton.onInteracted.AddListener(StartRecording);
    }

    // One speaker switches from the quiet tuning monitor to the recorded signal.
    private void Monitor(Planet planet)
    {
        if (!spectrogramScreen || recording) return;
        bool tuning = planet && !planet.waveformComplete && planet.spectrogramAudio &&
            confirmButton.FocusStation && TerminalToolInput.CurrentTool == confirmButton.FocusStation &&
            !TerminalPause.BlocksGameplayInput && !DerelictShipEvent.PowerInterrupted;
        if (!tuning) { StopMonitor(); return; }
        if (!monitoring)
        {
            spectrogramScreen.Stop();
            spectrogramScreen.clip = planet.spectrogramAudio;
            spectrogramScreen.loop = true;
            spectrogramScreen.volume = 0;
            spectrogramScreen.Play();
            monitoring = true;
        }
        spectrogramScreen.volume = Mathf.MoveTowards(spectrogramScreen.volume,
            speakerGain * volume * monitorGain, Time.deltaTime);
    }

    private void StopMonitor()
    {
        if (!monitoring || !spectrogramScreen) return;
        spectrogramScreen.Stop();
        spectrogramScreen.clip = null;
        spectrogramScreen.loop = false;
        spectrogramScreen.volume = speakerGain;
        monitoring = false;
    }

    private void StartRecording()
    {
        var planet = planetManager.CurrentPlanet;
        if (!planet || planet.waveformComplete || !sineUI.isMatched || recording) return;
        StopMonitor();
        contact = planet;
        recording = true;
        interrupted = false;
        spectrogramImage.fillAmount = 0;
        spectrogramImage.sprite = planet.spectrogramImage;
        if (spectrogramScreen && planet.spectrogramAudio) spectrogramScreen.PlayOneShot(planet.spectrogramAudio, volume);
    }

    private void CancelRecording()
    {
        StopMonitor();
        if (spectrogramScreen) spectrogramScreen.Stop();
        recording = false;
        spectrogramImage.fillAmount = 0;
    }

    private void Update()
    {
        var planet = planetManager.CurrentPlanet;
        if (contact != planet)
        {
            CancelRecording();
            interrupted = false;
            contact = planet;
        }
        Monitor(planet);
        sineUI.RejectedConfirm = confirmButton.ShowingRejection ?
            (!planet ? "ENTER ORBIT FIRST" : planet.waveformComplete ? "WAVEFORM ALREADY FILED" :
            recording ? $"RECORDING  {Mathf.FloorToInt(spectrogramImage.fillAmount * 100)}%" : "NO LOCK - MATCH BOTH TRACES") : null;
        captionBand.gameObject.SetActive(planet && (recording || planet.waveformComplete));
        if (!planet) { spectrogramBackgroundText.text = "NO PLANET IN RANGE"; return; }
        if (planet.waveformComplete)
        {
            spectrogramImage.sprite = planet.spectrogramImage;
            spectrogramImage.fillAmount = 1;
            recordingLabel.text = "WAVEFORM FILED";
            spectrogramBackgroundText.text = "";
            return;
        }
        if (recording && !sineUI.isMatched) { CancelRecording(); interrupted = true; }
        if (!recording)
        {
            spectrogramBackgroundText.text = sineUI.isMatched ? "SIGNAL LOCKED\nPRESS CONFIRM" :
                interrupted ? "LOCK LOST\nREALIGN AND CONFIRM" : "ALIGN BOTH TRACES";
            return;
        }
        if (SilentSuns.Menu.TerminalPause.BlocksGameplayInput) return;
        spectrogramImage.fillAmount = Mathf.MoveTowards(spectrogramImage.fillAmount,1,Time.deltaTime/recordingSeconds);
        spectrogramBackgroundText.text="";
        recordingLabel.SetText("RECORDING  {0}%",Mathf.Floor(spectrogramImage.fillAmount*100));
        if (spectrogramImage.fillAmount >= 1)
        {
            recording = false;
            planet.waveformComplete = true;
            recordingLabel.text = "WAVEFORM FILED";
        }
    }

    private void OnDisable() { if (spectrogramImage) CancelRecording(); }
    private void OnDestroy() { if (confirmButton) confirmButton.onInteracted.RemoveListener(StartRecording); }
}