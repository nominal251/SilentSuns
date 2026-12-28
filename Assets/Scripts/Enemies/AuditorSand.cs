using UnityEngine;

// World-space plumes trail the base, even when the Auditor pivots or freezes.
internal sealed class AuditorSand
{
    private readonly ParticleSystem dust;
    private readonly Material material;
    private readonly System.Random random = new();
    private Vector3 travel;
    private float remaining;
    private Vector3 lastMark = Vector3.positiveInfinity;

    public AuditorSand(Transform owner)
    {
        var root = new GameObject("Displaced sand");
        root.transform.SetParent(owner, false);
        dust = root.AddComponent<ParticleSystem>();
        dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = dust.main;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Shape;
        main.maxParticles = 170;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        var emission = dust.emission;
        emission.enabled = false;
        var shape = dust.shape;
        shape.enabled = false;
        var color = dust.colorOverLifetime;
        color.enabled = true;
        var fade = new Gradient();
        fade.SetKeys(new[] { new GradientColorKey(Color.white,0), new GradientColorKey(Color.white,1) },
            new[] { new GradientAlphaKey(.28f,0), new GradientAlphaKey(1,.11f), new GradientAlphaKey(0,1) });
        color.color = fade;
        var size = dust.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0,.52f,1,1.6f));
        var gravity = dust.forceOverLifetime;
        gravity.enabled = true;
        gravity.space = ParticleSystemSimulationSpace.World;
        gravity.y = -.97f;
        material = new Material(Resources.Load<Shader>("SurfaceFX/Steam"));
        dust.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
        dust.Play();
    }

    private float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

    public void Move(Vector3 center, Vector3 velocity, float motion, bool braking)
    {
        if (motion <= 0 && !braking) { remaining = 0; return; }
        if (!braking) travel = Vector3.ProjectOnPlane(velocity, Vector3.up).normalized;
        remaining += motion * Time.deltaTime * 46f;
        int puffs = braking ? 13 : Mathf.Min(6, Mathf.FloorToInt(remaining));
        if (puffs == 0) return;
        remaining = braking ? 0 : Mathf.Repeat(remaining, 1);
        if (!Physics.Raycast(center, Vector3.down, out var ground, 1.55f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
            ground.collider is not TerrainCollider) return;

        if ((ground.point - lastMark).sqrMagnitude > .34f * .34f || braking)
        {
            SandTracks.Stamp(ground, travel, 0);
            lastMark = ground.point;
        }
        Vector3 side = Vector3.Cross(ground.normal, travel).normalized;
        Vector3 back = Vector3.Cross(ground.normal, side);
        for (int i = 0; i < puffs; i++)
        {
            float sign = random.Next(2) == 0 ? 1 : -1;
            Vector3 outward = side * sign;
            var start = ground.point + ground.normal * .11f + outward * Range(.28f,.48f)
                + back * (braking ? Range(-.27f,.18f) : Range(.1f,.41f));
            // The final fan of displaced grains spills forward when pursuit stops.
            var drift = outward * Range(.25f,.58f) + back * (braking ? -.38f : Range(.17f,.7f));
            var tint = Color.Lerp(new Color(.46f,.31f,.16f,.93f),new Color(.86f,.7f,.41f,.78f),Range(0,1));
            var puff = new ParticleSystem.EmitParams
            {
                position = start, velocity = drift + ground.normal * Range(.52f,.98f),
                startSize = Range(.42f,.77f), startColor = tint, rotation = Range(0,360),
                startLifetime = Range(.71f,1.31f)
            };
            if (braking)
            {
                puff.velocity = drift * .57f + ground.normal * Range(.18f,.42f);
                puff.startLifetime = Range(.72f,1.06f);
                puff.startSize *= 1.23f;
            }
            dust.Emit(puff,1);
            // The heavier spray stays low and settles before the finer dust.
            for (int j = 0; j < 3; j++)
            {
                puff.velocity = drift * Range(1.4f,2.7f) + ground.normal * Range(.14f,.55f);
                puff.startSize = Range(.032f,.081f);
                puff.startColor = new Color(.37f,.25f,.14f,1);
                puff.startLifetime = Range(.21f,.48f);
                dust.Emit(puff,1);
            }
        }
    }

    public void Clear() { if (dust) dust.Clear(); }
    public void Dispose() => Object.Destroy(material);
}

