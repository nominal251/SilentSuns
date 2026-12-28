using UnityEngine;

// Small manually emitted world-space particles. Each emitter owns its material.
internal sealed class SurfacePuffs
{
    private readonly ParticleSystem particles;
    private readonly Material material;

    internal SurfacePuffs(Transform parent, string name, bool bubbles = false)
    {
        var root = new GameObject(name);
        root.transform.SetParent(parent, false);
        particles = root.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = particles.main;
        main.playOnAwake = false;
        main.scalingMode = ParticleSystemScalingMode.Shape;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 90;
        var shape = particles.shape;
        shape.enabled = false;
        var emission = particles.emission;
        emission.enabled = false;
        var opacity = particles.colorOverLifetime;
        opacity.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white,0), new GradientColorKey(Color.white,1) },
            new[] { new GradientAlphaKey(0,0), new GradientAlphaKey(1,.18f),
                new GradientAlphaKey(.78f,bubbles ? .88f : .47f), new GradientAlphaKey(0,1) });
        opacity.color = gradient;
        var growth = particles.sizeOverLifetime;
        growth.enabled = true;
        growth.size = new ParticleSystem.MinMaxCurve(1,AnimationCurve.EaseInOut(0,.47f,1,1.38f));
        material = new Material(Resources.Load<Shader>("SurfaceFX/Steam"));
        if (bubbles) material.EnableKeyword("BUBBLE");
        particles.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
        particles.Play();
    }

    internal void Emit(Vector3 point, Vector3 velocity, Color color, float size, float seconds)
    {
        particles.Emit(new ParticleSystem.EmitParams { position = point, velocity = velocity,
            startSize = size, startLifetime = seconds, startColor = color }, 1);
    }

    internal void Clear() => particles.Clear();
    internal void Dispose()
    {
        if (particles) Object.Destroy(particles.gameObject);
        Object.Destroy(material);
    }
}
