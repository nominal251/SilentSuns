using UnityEngine;

public class GeyserDamageZone : MonoBehaviour
{
    [SerializeField] private ParticleSystem waterPrefab;
    [SerializeField, Min(.5f)] private float warningSeconds = 2.5f;
    [SerializeField, Min(.1f)] private float radius = 2.4f;
    [SerializeField, Min(0)] private float numDamageOverTime = 5f;
    private enum Phase { Rest, Warning, Erupting }
    private Phase phase;
    public bool Venting => phase == Phase.Erupting;
    public bool BuildingPressure => phase == Phase.Warning;
    private float elapsed, nextHit;
    private Transform vent;
    private ParticleSystem steam, jet;
    private Material vapour;
    private SurfacePuffs bubbles;
    private float nextBurst;
    private readonly System.Random random = new();
    private AudioSource rumble, spray;
    private bool warned;
    private readonly Collider[] hits = new Collider[8];
    private int playerMask;

    private void Start()
    {
        // Imported mounds have different rotations and scales. Work in world metres.
        var bounds = GetComponent<Renderer>().bounds;
        vent = new GameObject("Steam vent").transform;
        vent.position = new Vector3(bounds.center.x, bounds.max.y - .1f, bounds.center.z);
        vent.SetParent(transform, true);
        vent.rotation = Quaternion.LookRotation(Vector3.up,Vector3.forward);
        playerMask = LayerMask.GetMask("Player");
        rumble = SurfaceSound.Add(vent.gameObject, "Boil", 21);
        spray = SurfaceSound.Add(vent.gameObject, "Discharge", 25);
        steam = vent.gameObject.AddComponent<ParticleSystem>();
        steam.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = steam.main;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Shape;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1f,1.85f);
        main.startSize = new ParticleSystem.MinMaxCurve(.6f,1.7f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(.7f,1.75f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0,6.28f);
        main.maxParticles = 100;
        var shape = steam.shape;
        shape.angle = 19;
        shape.radius = .28f;
        var fade = steam.colorOverLifetime;
        fade.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(new Color(.63f,.83f,.78f),0), new GradientColorKey(Color.white,1) },
            new[] { new GradientAlphaKey(0,0), new GradientAlphaKey(.65f,.14f), new GradientAlphaKey(.26f,.6f), new GradientAlphaKey(0,1) });
        fade.color = g;
        var size = steam.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1,AnimationCurve.EaseInOut(0,.4f,1,1.85f));
        vapour = new Material(Resources.Load<Shader>("SurfaceFX/Steam"));
        steam.GetComponent<ParticleSystemRenderer>().sharedMaterial = vapour;
        StartRest();
    }

    private void StartRest()
    {
        phase = Phase.Rest;
        elapsed = -Random.Range(5f,19f);
        if (jet) jet.Stop(true,ParticleSystemStopBehavior.StopEmitting);
        steam.Stop(false,ParticleSystemStopBehavior.StopEmitting);
        rumble.Stop();
        spray.Stop();
    }

    private void Update()
    {
        if (Time.deltaTime <= 0) return;
        elapsed += Time.deltaTime;
        if (phase == Phase.Rest)
        {
            if (elapsed < 0) return;
            phase = Phase.Warning;
            warned = false;
            elapsed = 0;
            nextBurst = 0;
            steam.Play(false);
        }
        if (phase == Phase.Warning)
        {
            float build = Mathf.Clamp01(elapsed / warningSeconds);
            if (elapsed >= nextBurst && Camera.main is Camera view &&
                (vent.position - view.transform.position).sqrMagnitude < 42*42)
            {
                if (!warned && (vent.position - view.transform.position).sqrMagnitude <= rumble.maxDistance * rumble.maxDistance)
                {
                    SilentSuns.Menu.EquipmentCaption.Warn("Geyser rumbling nearby");
                    warned = true;
                }
                bubbles ??= new SurfacePuffs(vent, "Boiling vent", true);
                float angle = (float)random.NextDouble() * Mathf.PI * 2;
                Vector3 offset = new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle)) * .19f;
                for (int i = 0; i < 2 + build * 5; i++)
                {
                    float r = (float)random.NextDouble();
                    bubbles.Emit(vent.position + offset * (1+r) + Vector3.up*.12f,
                        offset*r + Vector3.up*(.18f+.54f*build*r),
                        new Color(.64f,.94f,.92f,.94f), .09f+r*.14f, .23f+r*.32f);
                }
                nextBurst = elapsed + Mathf.Lerp(.41f,.084f,build) * (.62f+(float)random.NextDouble());
            }
            var emission = steam.emission;
            emission.rateOverTime = 6 + build * 38;
            SurfaceSound.Loop(rumble, .14f + .62f * build, .63f + .42f * build);
            if (elapsed < warningSeconds) return;
            phase = Phase.Erupting;
            elapsed = 0;
            nextHit = .75f;
            rumble.Stop();
            SurfaceSound.Loop(spray,.66f,1);
            if (!jet && waterPrefab)
            {
                jet = Instantiate(waterPrefab, vent.position, vent.rotation, vent);
                jet.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = jet.main;
                // Use the existing jet motion, with streaks instead of solid mesh chunks.
                var splash = jet.subEmitters;
                splash.enabled = false;
                var renderer = jet.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.lengthScale = 1.45f;
                renderer.velocityScale = .035f;
                renderer.sharedMaterial = vapour;
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(.39f,.76f,.88f), Color.white);
                main.scalingMode = ParticleSystemScalingMode.Shape;
                main.startLifetime = new ParticleSystem.MinMaxCurve(.8f,1.5f);
                main.startSize = new ParticleSystem.MinMaxCurve(.045f,.13f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(6f,10f);
                var cone = jet.shape;
                cone.radius = .17f;
                cone.angle = 11;
                var flow = jet.emission;
                flow.rateOverTime = 240;
            }
            if (jet) jet.Play(false);
        }
        if (elapsed >= 4f) { StartRest(); return; }
        if (elapsed < nextHit) return;
        nextHit += .75f;
        int count = Physics.OverlapCapsuleNonAlloc(vent.position - Vector3.up, vent.position + Vector3.up * 3,
            radius, hits, playerMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            if (hits[i] is not CapsuleCollider) continue;
            var suit = hits[i].GetComponentInParent<PlayerHealth>();
            if (!suit || Lander.Shelters(suit.transform.position)) continue;
            suit.SplashLens(1f);
            ((IDamageable)suit).TakeDamage(numDamageOverTime, "Geyser eruption");
            break;
        }
    }

    private void OnDisable()
    {
        if (!steam) return;
        StartRest();
        steam.Clear(true);
        bubbles?.Clear();
    }

    private void OnDestroy()
    {
        bubbles?.Dispose();
        if (vapour) Destroy(vapour);
    }
}
