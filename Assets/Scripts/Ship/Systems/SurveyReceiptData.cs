using System.Collections.Generic;
using SilentSuns.Menu;

public static class SurveyReceiptData
{
    public static string ContactName(Planet p) =>
        string.IsNullOrWhiteSpace(p.name) ? p.gameObject.name : p.name;

    public static string DisplayName(Planet p) =>
        (p.isLandable && !string.IsNullOrWhiteSpace(p.surveyName) ? p.surveyName : ContactName(p)).ToUpperInvariant();

    public static void File(int system, IEnumerable<Planet> planets)
    {
        var contacts = new List<SurveyReceipt.Contact>();
        foreach (var planet in planets)
        {
            if (!planet || !planet.gameObject.activeInHierarchy) continue;
            contacts.Add(new SurveyReceipt.Contact
            {
                Name = ContactName(planet),
                LocalName = planet.isLandable ? planet.surveyName : null,
                AcidSprings = planet.IsAcidSprings,
                WaterPH = planet.measuredWaterPH,
                AirAnalyzed = planet.airAnalyzed,
                TerrainAnalyzed = planet.terrainAnalyzed,
                WaveformFiled = planet.waveformComplete,
                CompositionFiled = planet.compComplete,
                Atmosphere = planet.Atmosphere,
                Surface = planet.Surface,
                Spectrogram = planet.spectrogramImage,
                Signal = planet.spectrogramAudio
            });
        }
        SurveyReceipt.Record(system, contacts);
    }
}
