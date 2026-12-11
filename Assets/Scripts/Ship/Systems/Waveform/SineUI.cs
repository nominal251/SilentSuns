using UnityEngine;
using TMPro;

public class SineUI : MonoBehaviour
{
    public PlanetManager planetManager;

    public SineWave playerSine;
    public SineWave targetSine;

    public TMP_Text UITextValues;
    public TMP_Text UITextMatch;

    [HideInInspector]
    public bool isMatched = false;

    public string RejectedConfirm { get; set; }

    void Start()
    {
        // Leave room for all three rows within the instrument camera's overscan.
        UITextValues.rectTransform.anchoredPosition += new Vector2(0, .35f);
        UpdateTargetSineState();
        UpdateText();
    }

    void Update()
    {
        // Both pens use the same vertical range. Keep the trace clear of the status and dial readings.
        float span = Mathf.Max(2.8f, Mathf.Abs(playerSine.magnitude));
        if (targetSine.gameObject.activeSelf) span = Mathf.Max(span, Mathf.Abs(targetSine.magnitude));
        playerSine.DisplayGain = targetSine.DisplayGain = 1.85f / span;
        CheckMatch();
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

    void UpdateText()
    {
        if (!planetManager.CurrentPlanet)
        {
            UITextValues.text = "TARGET  --";
            UITextMatch.text = "ENTER ORBIT TO TUNE";
            return;
        }

        UITextValues.text = $"        MAG   FREQ  OFFSET\n" +
            $"INPUT   {playerSine.magnitude:F2}  {playerSine.frequency:F2}  {playerSine.offset:F2}\n" +
            $"TARGET  {targetSine.magnitude:F2}  {targetSine.frequency:F2}  {targetSine.offset:F2}";

        if (isMatched)
            UITextMatch.text = "! SIGNAL ISOLATED !";
        else
            UITextMatch.text = Mathf.Abs(playerSine.magnitude-targetSine.magnitude) > .15f
                ? "MAG  /  MATCH PEAK HEIGHT"
                : Mathf.Abs(playerSine.frequency-targetSine.frequency) > .15f
                    ? "FREQ  /  MATCH PEAK SPACING" : "OFFSET  /  LINE UP PEAKS";
    }

    void CheckMatch()
    {
        bool magnitudeMatch = Mathf.Abs(
            playerSine.magnitude - targetSine.magnitude
        ) <= 0.15f;

        bool frequencyMatch = Mathf.Abs(
            playerSine.frequency - targetSine.frequency
        ) <= 0.15f;

        bool offsetMatch = OffsetMatches();

        if (planetManager.CurrentPlanet != null)
            isMatched = magnitudeMatch && frequencyMatch && offsetMatch;
        else
            isMatched = false;
    }

    bool OffsetMatches()
    {
        float period = 2f * Mathf.PI;

        float offsetDifference = Mathf.Repeat(
            playerSine.offset - targetSine.offset,
            period
        );

        offsetDifference = Mathf.Min(
            offsetDifference,
            period - offsetDifference
        );

        return offsetDifference <= 0.2f;
    }
}