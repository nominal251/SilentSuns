using System.Collections.Generic;
using SilentSuns.Menu;

public static class SurveyReceiptData
{
    public static string ContactName(Planet p) =>
        string.IsNullOrWhiteSpace(p.name) ? p.gameObject.name : p.name;

    public static string DisplayName(Planet p) =>
        (p.isLandable && !string.IsNullOrWhiteSpace(p.surveyName) ? p.surveyName : ContactName(p)).ToUpperInvariant();

    public static void File(int system, IEnumerable<Planet> planets)
        => SurveyReceipt.Record(system, Read(system, planets));

    public static IEnumerable<SurveyReceipt.Contact> Read(int system, IEnumerable<Planet> planets)
    {
        foreach (var planet in planets)
        {
            if (!planet || !planet.gameObject.activeInHierarchy) continue;
            yield return new SurveyReceipt.Contact
            {
                SystemNumber = system,
                Name = ContactName(planet),
                LocalName = planet.isLandable ? planet.surveyName : null,
                AcidSprings = planet.IsAcidSprings,
                WaterPH = planet.measuredWaterPH,
                AirAnalyzed = planet.airAnalyzed,
                TerrainAnalyzed = planet.terrainAnalyzed,
                ImageFiled = planet.imageComplete,
                WaveformFiled = planet.waveformComplete,
                RecordedWave = planet.waveformComplete
                    ? new UnityEngine.Vector3(planet.sineMag,planet.sineFreq,planet.sineOffset)
                    : null,
                CompositionFiled = planet.compComplete,
                Atmosphere = planet.Atmosphere,
                Surface = planet.Surface,
                Spectrogram = planet.spectrogramImage,
                Signal = planet.spectrogramAudio
            };
        }
    }
}
