using UnityEngine;
using UnityEngine.SceneManagement;

// The landing point moves with the surface scene when it loads additively.
[DisallowMultipleComponent]
public sealed class WeatherIntensityDriver : MonoBehaviour
{
    [SerializeField] private Transform landingPoint;
    [SerializeField, Min(0f)] private float clearRadius = 15f;
    [SerializeField, Min(1f)] private float fullWeatherRadius = 95f;
    [SerializeField, Range(0f, .1f)] private float outerDensity = .023f;
    [SerializeField] private Transform weatherRig;
    [SerializeField] private ParticleSystem driftingIce;
    [SerializeField] private ParticleSystem groundMist;
    public float Intensity { get; private set; }
    public event System.Action<float> IntensityChanged;
    private float landingDensity;
    private float iceRate, mistRate;
    private Vector3 rigOrigin;
    private bool applied;

    private void LateUpdate()
    {
        if (SceneManager.GetActiveScene() != gameObject.scene) return;
        var viewer = Camera.main;
        if (!viewer) return;
        if (!applied)
        {
            landingDensity = RenderSettings.fogDensity;
            if (weatherRig) rigOrigin = weatherRig.position;
            if (driftingIce) iceRate = driftingIce.emission.rateOverTimeMultiplier;
            if (groundMist) mistRate = groundMist.emission.rateOverTimeMultiplier;
        }
        var delta = viewer.transform.position - (landingPoint ? landingPoint : transform).position;
        delta.y = 0;
        // The authored emitters cover a small area. Newly emitted particles follow the route,
        // while particles already in flight stay in world space.
        if (weatherRig) weatherRig.position = rigOrigin + delta;
        float distance = Mathf.InverseLerp(clearRadius, Mathf.Max(clearRadius + 1, fullWeatherRadius), delta.magnitude);
        float intensity = Mathf.SmoothStep(0, 1, distance);
        if (applied && Mathf.Approximately(intensity, Intensity)) return;
        applied = true;
        Intensity = intensity;
        RenderSettings.fogDensity = Mathf.Lerp(landingDensity, outerDensity, intensity);
        SetRate(driftingIce, iceRate * (1 + 2 * intensity));
        SetRate(groundMist, mistRate * (1 + intensity));
        IntensityChanged?.Invoke(intensity);
    }

    private static void SetRate(ParticleSystem particles, float rate)
    {
        if (!particles) return;
        var emission = particles.emission;
        emission.rateOverTimeMultiplier = rate;
    }

    private void OnDisable()
    {
        if (!applied) return;
        if (SceneManager.GetActiveScene() == gameObject.scene)
            RenderSettings.fogDensity = landingDensity;
        if (weatherRig) weatherRig.position = rigOrigin;
        SetRate(driftingIce, iceRate);
        SetRate(groundMist, mistRate);
        Intensity = 0;
        applied = false;
    }
}
