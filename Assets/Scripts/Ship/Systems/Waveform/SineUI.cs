using UnityEngine;
using TMPro;

public class SineUI : MonoBehaviour
{
    public PlanetManager planetManager;

    public SineWave playerSine;
    public SineWave targetSine;

    public TMP_Text UITextValues;
    public TMP_Text UITextMatch;

    // Limit frequency error at both ends of the trace. A small dial error
    // accumulates as phase across the scope, unlike a height adjustment.
    private bool HeightAligned => Mathf.Abs(playerSine.magnitude - targetSine.magnitude) <= .035f;
    private bool SpacingAligned => Mathf.Abs(playerSine.frequency - targetSine.frequency)
        * playerSine.xLength * .5f <= .051f;
    private bool PhaseAligned => Mathf.Abs(Mathf.DeltaAngle(playerSine.offset * Mathf.Rad2Deg,
        targetSine.offset * Mathf.Rad2Deg)) <= .025f * Mathf.Rad2Deg;

    // Confirm and the recording routine must see the current dials even between UI updates.
    public bool isMatched => planetManager && planetManager.CurrentPlanet &&
        HeightAligned && SpacingAligned && PhaseAligned;

    public string RejectedConfirm { get; set; }

    void Start()
    {
        // Leave room for all three rows within the instrument camera's overscan.
        UITextValues.rectTransform.anchoredPosition += new Vector2(0, .35f);
        targetSine.SetReferencePen();
        UpdateTargetSineState();
        UpdateText();
    }

    void Update()
    {
        // Both pens use the same vertical range. Keep the trace clear of the status and dial readings.
        float span = Mathf.Max(2.8f, Mathf.Abs(playerSine.magnitude));
        if (targetSine.gameObject.activeSelf) span = Mathf.Max(span, Mathf.Abs(targetSine.magnitude));
        playerSine.DisplayGain = targetSine.DisplayGain = 1.85f / span;

        UpdateText();
        if (RejectedConfirm != null) UITextMatch.text = RejectedConfirm;
    }

    public void UpdateTargetSineState()
    {
        if (planetManager.CurrentPlanet != null)
            targetSine.gameObject.SetActive(true);
        else
            targetSine.gameObject.SetActive(false);
    }

    string Dial(float x,bool valid)=>valid?"<color=#89ffcb>"+x.ToString("F2")+"</color>":x.ToString("F2");
    void UpdateText()
    {
        if (!planetManager.CurrentPlanet)
        {
            UITextValues.text = "TARGET  --";
            UITextMatch.text = "ENTER ORBIT TO TUNE";
            return;
        }

        UITextValues.text = $"        MAG   FREQ  OFFSET\n" +
            $"INPUT   {Dial(playerSine.magnitude,HeightAligned)}  {Dial(playerSine.frequency,SpacingAligned)}  {Dial(playerSine.offset,PhaseAligned)}\n" +
            $"TARGET  {targetSine.magnitude:F2}  {targetSine.frequency:F2}  {targetSine.offset:F2}";

        if (isMatched)
            UITextMatch.text = "! SIGNAL ISOLATED !";
        else
            UITextMatch.text = !HeightAligned
                ? "MAG  /  MATCH PEAK HEIGHT"
                : !SpacingAligned
                    ? "FREQ  /  MATCH PEAK SPACING" : "OFFSET  /  LINE UP PEAKS";
    }
}
