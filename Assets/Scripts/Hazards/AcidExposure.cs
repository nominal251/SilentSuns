using UnityEngine;

// The terraces overlap. One suit has one exposure clock and one hiss.
[RequireComponent(typeof(PlayerHealth))]
public sealed class AcidExposure : MonoBehaviour
{
    private PlayerHealth suit;
    private AudioSource sizzle;
    private double lastContact = double.NegativeInfinity, began, nextTick;
    private const float Tick = .25f;
    private float intensity, surfaceY, nextFizz;
    private SurfacePuffs vapour, fizz;
    private readonly System.Random random = new();

    private void Awake()
    {
        suit = GetComponent<PlayerHealth>();
        sizzle = SurfaceSound.Add(gameObject, "Etch");
        sizzle.volume = 0;
    }

    public void Contact(float baseRate, float surfaceHeight)
    {
        enabled = true;
        double now = Time.fixedTimeAsDouble;
        if (now == lastContact || SilentSuns.Menu.TerminalPause.BlocksGameplayInput) return;
        if (now - lastContact > Time.fixedDeltaTime * 1.5)
        {
            began = now;
            nextTick = now + .75;
        }
        surfaceY = surfaceHeight;
        lastContact = now;
        intensity = Mathf.Clamp01((float)(now - began) / 6f);
        suit.SplashLens(.55f + .45f * intensity);
        if (now < nextTick) return;
        nextTick += Tick;
        ((IDamageable)suit).TakeDamage(baseRate * (1 + 4 * intensity) * Tick, "Acid exposure");
    }

    private void Update()
    {
        bool wet = suit.health > 0 && Time.fixedTimeAsDouble - lastContact <= Time.fixedDeltaTime * 1.5;
        float volume = Mathf.MoveTowards(sizzle.volume, wet ? .26f + intensity * .33f : 0, Time.deltaTime * 3f);
        if (wet && Time.time >= nextFizz && Time.deltaTime > 0)
        {
            vapour ??= new SurfacePuffs(transform,"Suit vapour");
            fizz ??= new SurfacePuffs(transform,"Acid fizz",true);
            float angle = (float)random.NextDouble() * Mathf.PI * 2;
            var outward = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
            Vector3 point = transform.position + outward * .48f;
            point.y = surfaceY + .025f;
            var lift = Vector3.up * (.48f + intensity * .47f);
            vapour.Emit(point, lift + outward*.16f, new Color(.83f,.91f,.63f,.62f), .41f, .94f);
            for (int i=0; i<3; i++)
            {
                float r = (float)random.NextDouble();
                fizz.Emit(point + outward*r*.21f, lift*.19f, new Color(.7f,1,.74f,.93f), .035f+.069f*r, .29f+r*.19f);
            }
            nextFizz = Time.time + Mathf.Lerp(.065f,.25f,(float)random.NextDouble()) * (1-.58f*intensity);
        }
        SurfaceSound.Loop(sizzle, volume, .88f + .32f * intensity + .06f * Mathf.Sin(Time.time*6.1f));
        if (!wet && volume == 0) enabled = false;
    }

    private void OnDestroy()
    {
        vapour?.Dispose();
        fizz?.Dispose();
    }

    private void OnDisable()
    {
        lastContact = double.NegativeInfinity;
        if (sizzle) sizzle.Stop();
    }
}
