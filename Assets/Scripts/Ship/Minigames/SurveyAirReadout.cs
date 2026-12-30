using TMPro;
using UnityEngine;
using static SurveyInstrumentPanel;

// The same bottom line is reserved on all three portable instruments.
public sealed class SurveyAirReadout : MonoBehaviour
{
    private PlayerMovement pilot;
    private Minimap receiver;
    private TMP_Text amount, warning;
    private SurveyInstrumentGraphic dial;
    private int shown = -1, shownReserve = -1;
    private bool wasLow, wasLander;

    internal void Bind(RectTransform panel, PlayerMovement wearer, float plateDepth)
    {
        pilot = wearer;
        receiver = FindFirstObjectByType<Minimap>(FindObjectsInactive.Include);
        // The controls stand proud of the backing. Seat the gauge just above
        // the backing so perspective doesn't push its ends past the plate.
        const float overlap = 2;
        float y = -(WorkHeight + AirHeight - overlap) * .5f;
        var strip = Plate(panel, "Suit telemetry", 0, y, PanelWidth, AirHeight + overlap, Well).rectTransform;
        strip.anchoredPosition3D += Vector3.forward * (plateDepth * .97f);
        dial = SurveyInstrumentGraphic.Fit(strip, SurveyInstrumentGraphic.Motif.AirMeter, 0, 0, 830, 64, Signal);
        Label(strip, "SUIT O2", -321, 0, 116, 42, 28, Ink);
        amount = Label(strip, "", -239, 0, 94, 44, 35, Signal, TextAlignmentOptions.Right);
        warning = Label(strip, "", 290, 0, 250, 44, 28, Ink, TextAlignmentOptions.Right);
        Update();
    }

    private void Update()
    {
        if (!pilot) return;
        float fraction = pilot.OxygenFraction;
        int percent = Minimap.OxygenPercent(fraction);
        int reserve = 0;
        bool low = fraction <= .3f, shortOfAir = false;
        if (receiver)
            (reserve, low, shortOfAir) = receiver.ReturnReserve(fraction);

        bool critical = fraction <= PlayerMovement.CriticalOxygenFraction || shortOfAir;
        Color tint = critical ? new Color32(255, 127, 102, 255) : low ? Amber : Signal;
        dial.SetAir(fraction, reserve, low, tint);
        amount.color = tint;
        warning.color = low ? tint : Ink;
        if (percent != shown)
        {
            shown = percent;
            amount.text = $"{percent}%";
        }
        bool lander = SceneSwap.OnSurface || ResetOxygen.LandingSupply;
        if (low != wasLow || reserve != shownReserve || wasLander != lander)
        {
            wasLow = low;
            wasLander = lander;
            shownReserve = reserve;
            if (low) warning.text = lander ? "RETURN TO LANDER" : "RETURN TO REFILL";
            else if (reserve > 0) warning.text = $"RETURN AT <color=#{ColorUtility.ToHtmlStringRGB(Amber)}>{reserve}%</color>";
            else warning.text = "CHECK RETURN";
        }
    }
}
