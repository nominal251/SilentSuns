using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Arcadia's equipment and loose objects are separate roots. Keep the authored
// landing pose for fixed equipment, and preserve relative motion for loose bodies.
internal sealed class LandingApproach
{
    private readonly List<(Transform root, Vector3 home)> fittings = new();
    private readonly List<Rigidbody> bodies = new();
    private Vector3 previous;
    public Vector3 Site { get; }
    private readonly SphericalHarmonicsL2 cabinLight = RenderSettings.ambientProbe;
    private readonly float cabinReflections = RenderSettings.reflectionIntensity;
    private SphericalHarmonicsL2 daylight;
    private float reflections;
    private readonly List<(Light sun,float intensity)> suns = new();
    private Scene destination;

    public LandingApproach(Scene ship, MeshRenderer[] hull)
    {
        Bounds envelope = default;
        bool first = true;
        foreach (var section in hull)
        {
            if (!section) continue;
            if (first) envelope = section.bounds;
            else envelope.Encapsulate(section.bounds);
            first = false;
        }
        Site = envelope.center;
        // Include the equipment outside the shell, excluding the off-stage CRT sets.
        if (first) return;
        envelope.Expand(8);
        foreach (var root in ship.GetRootGameObjects())
        {
            var tr = root.transform;
            if (tr is RectTransform || !envelope.Contains(tr.position)) continue;
            if (root.TryGetComponent<Rigidbody>(out var body)) bodies.Add(body);
            else fittings.Add((tr,tr.position));
        }
    }

    public void BeginDaylight(Scene scene)
    {
        destination = scene;
        daylight = RenderSettings.ambientProbe;
        reflections = RenderSettings.reflectionIntensity;
        foreach (var root in scene.GetRootGameObjects())
            foreach (var lamp in root.GetComponentsInChildren<Light>())
                if (lamp.type == LightType.Directional) suns.Add((lamp,lamp.intensity));
        BlendDaylight(0);
    }

    public void BlendDaylight(float elapsed)
    {
        if (!destination.IsValid() || SceneManager.GetActiveScene() != destination) return;
        float t = Mathf.SmoothStep(0,1,elapsed / 1.6f);
        RenderSettings.ambientProbe = cabinLight * (1-t) + daylight * t;
        RenderSettings.reflectionIntensity = Mathf.Lerp(cabinReflections,reflections,t);
        foreach (var (sun,intensity) in suns) if (sun) sun.intensity = intensity*t;
        if (t >= 1) destination = default;
    }

    public void Move(Vector3 offset)
    {
        foreach (var (root, home) in fittings)
            if (root) root.position = home + offset;
        var shift = offset - previous;
        foreach (var body in bodies)
        {
            if (!body || body.transform.parent) continue;
            // A physics-only teleport can leave an interpolated camera one frame behind.
            Vector3 position = body.position + shift;
            body.transform.position = position;
            body.position = position;
        }
        previous = offset;
        Physics.SyncTransforms();
    }
}
