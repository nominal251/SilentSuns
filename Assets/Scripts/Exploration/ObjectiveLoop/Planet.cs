using UnityEngine;

public class Planet : MonoBehaviour
{
    [Header("What system the planet belongs to")]
    public int system = 1;

    public string name;

    [Header("Sine Parameters for Waveform Scanner")]
    public float sineMag;
    public float sineFreq;
    public float sineOffset;

    [Header("Parameters for Spectrogram")]
    public Sprite spectrogramImage;
    public AudioClip spectrogramAudio;

    [Header("Survey readings (percentage or description)")]
    public string atmoText1;
    public string atmoText2;
    public string atmoText3;
    public string compText1;
    public string compText2;
    public string compText3;

    // Top detected constituents only. Trace constituents are omitted from the plot.
    public string Atmosphere => Readings(atmoText1, atmoText2, atmoText3);
    public string Surface => Readings(compText1, compText2, compText3);

    private static string Readings(string first, string second, string third) =>
        $"{first?.Trim()}\n{second?.Trim()}\n{third?.Trim()}".Trim();

    [Header("Paramaters for On-Surface Gameplay")]
    public bool isLandable;
    public string surfaceScene;
    [Tooltip("Local name alongside this planet's orbital designation.")]
    public string surveyName;

    [Header("Water test")]
    [Tooltip("Actual pH filed in the survey. Acheron's springs are strongly acidic.")]
    [Range(0, 14)] public int waterPH = 2;
    [Tooltip("Number of divisions accepted either side of the sample on the 1–100 test strip.")]
    [Range(0, 10)] public int waterTestTolerance = 2;

    // These observations belong to this visit, never to the planet prefab.
    [System.NonSerialized] public int? measuredWaterPH;
    [System.NonSerialized] public bool airAnalyzed, terrainAnalyzed;
    public bool IsAcidSprings => isLandable && surfaceScene == "AcidSprings";

    public static Planet ForSurface(string sceneName)
    {
        var manager = FindFirstObjectByType<PlanetManager>(FindObjectsInactive.Include);
        if (!manager || string.IsNullOrEmpty(sceneName)) return null;
        var current = manager.CurrentPlanet;
        if (current) return current.isLandable && current.surfaceScene == sceneName ? current : null;

        // Standalone surface tests can enter without an orbital selection.
        Planet match = null;
        foreach (var candidate in manager.planets)
        {
            if (!candidate || !candidate.isLandable || candidate.surfaceScene != sceneName) continue;
            if (match) return null;
            match = candidate;
        }
        return match;
    }

    [Header("Objective Completion Trackers")]
    // OBJECTIVE COMPLETION TRACKERS
    public bool waveformComplete = false;
    public bool imageComplete;
    public bool compComplete = false;
    //public bool probeComplete = false;

    public bool landingReady = false;

    [Header("Anomaly Planet Settings")]
    public bool isAnomaly = false;
    public GameObject enemy;

    private void Update()
    {
        // Early contact must not establish a site before its three records are available.
        bool surveyed = imageComplete && waveformComplete && compComplete;
        landingReady = surveyed && isLandable;
        if (isAnomaly && surveyed && enemy && !enemy.activeSelf)
            enemy.SetActive(true);
    }

    public float Radius
    {
        get
        {
            SpriteRenderer spriteRenderer = GetComponent<SpriteRenderer>();

            if (spriteRenderer != null)
            {
                return spriteRenderer.bounds.extents.x;
            }

            return 0f;
        }
    }
}