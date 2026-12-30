using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public enum HealthCondition { Good, Caution, Danger }

public class PlayerHealth : MonoBehaviour, IDamageable
{
    public float health = 100f;
    public event Action OnHealthChanged;
    public event Action<string> OnDeath;
    private float spray, dryAt;
    internal float LensSpray => Time.time < dryAt ? spray : 0;
    internal void SplashLens(float intensity)
    {
        spray = Mathf.Max(LensSpray, intensity);
        dryAt = Time.time + .35f;
    }

    [SerializeField] private Volume globalVolume;
    [SerializeField] private Material damageVignetteMaterial;
    private Vignette volumeVignette;
    private SuitDamageVignette suitVignette;

    // TDD 3.8. Thresholds apply to the actual suit reading.
    private const int MinimumGood = 67;
    private const int MinimumCaution = 34;

    [Header("Vignette intensity at breakpoints.")]
    [SerializeField, Range(0, 1)] private float goodIntensity = .1f;
    [SerializeField, Range(0, 1)] private float cautionIntensity = .4f;
    [SerializeField, Range(0, 1)] private float dangerIntensity = .7f;

    // The same player travels between the ship and additive surface scenes.
    // Recovery can restore vitals, but only a complete service cycle reseals the lens.
    public float LensDamage { get; private set; }
    public bool NeedsMaintenance => health > 0 && (health < 100f || LensDamage > 0);

    internal void ServiceSuit(float amount)
    {
        if (!NeedsMaintenance) return;
        LensDamage = Mathf.Lerp(LensDamage, 0, amount);
        if (health < 100f) HealDamage((100f - health) * amount);
    }

    public HealthCondition Condition
    {
        get
        {
            if (health >= MinimumGood) return HealthCondition.Good;
            if (health >= MinimumCaution) return HealthCondition.Caution;
            return HealthCondition.Danger;
        }
    }

    private AudioSource damageSpeaker;
    private AudioClip damageTick, signalLoss;
    private float nextTick;

    private float lastHealth = float.NaN;
    private HealthCondition lastCondition;
    private float lastIntensity = float.NaN;

    private void Awake()
    {
        if (globalVolume && globalVolume.profile) globalVolume.profile.TryGet(out volumeVignette);
        var playerCamera = GetComponentInChildren<Camera>(true);
        if (damageVignetteMaterial && playerCamera)
        {
            suitVignette = SuitDamageVignette.Create(playerCamera, damageVignetteMaterial);
            if (volumeVignette != null) volumeVignette.intensity.value = 0;
        }

        damageTick = Resources.Load<AudioClip>("SuitVoice/DamageTick");
        signalLoss = Resources.Load<AudioClip>("SuitVoice/SuitSignalLoss");
        damageSpeaker = gameObject.AddComponent<AudioSource>();
        damageSpeaker.playOnAwake = false;
        var mixer = Resources.Load<UnityEngine.Audio.AudioMixer>("SilentSunsAudio");
        if (mixer && mixer.FindMatchingGroups("FX") is { Length: > 0 } groups)
            damageSpeaker.outputAudioMixerGroup = groups[0];
        RefreshFeedback();
    }

    private void OnDestroy()
    {
        if (suitVignette) Destroy(suitVignette.gameObject);
    }

    public void TakeDamage(float damageTaken) => HurtBy(damageTaken, "Suit failure");

    void IDamageable.TakeDamage(float amount, string source) => HurtBy(amount, source);

    public void HurtBy(float damageTaken, string cause)
    {
        if (health <= 0 || damageTaken <= 0) return;
        if (damageTaken >= health) { Kill(cause); return; }
        health -= damageTaken;
        RefreshFeedback();
    }

    public void Kill(string cause)
    {
        if (health <= 0) return;
        health = 0;
        RefreshFeedback();
        OnDeath?.Invoke(cause);
        if (HelmetVitals.IsPlanetScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene()))
            SilentSuns.Menu.TerminalFailure.Report("GameOverScene", cause);
    }

    public void HealDamage(float damageHealed)
    {
        health = Mathf.Min(100f, health + damageHealed);
        RefreshFeedback();
    }

    // Inspector edits and legacy callers can write the public health field directly.
    private void LateUpdate() => RefreshFeedback();

    private void RefreshFeedback()
    {
        if (health < lastHealth || float.IsNaN(lastHealth))
            LensDamage = Mathf.Max(LensDamage, Mathf.InverseLerp(MinimumCaution, 0, health));
        var condition = Condition;
        float intensity = condition switch
        {
            HealthCondition.Good => goodIntensity,
            HealthCondition.Caution => cautionIntensity,
            _ => dangerIntensity
        };
        if (health == lastHealth && condition == lastCondition && intensity == lastIntensity) return;
        if (health <= 0 && lastHealth > 0)
        {
            // A final damage tick may arrive inside the normal hit cooldown.
            damageSpeaker.Stop();
            if (signalLoss) damageSpeaker.PlayOneShot(signalLoss, .32f);
        }
        else if (health > 0 && health < lastHealth && Time.unscaledTime >= nextTick && damageTick)
        {
            damageSpeaker.PlayOneShot(damageTick, Mathf.Lerp(.26f,.49f,Mathf.Clamp01((lastHealth-health)/20f)));
            nextTick = Time.unscaledTime + .22f;
        }
        if (suitVignette)
        {
            float critical = condition == HealthCondition.Danger
                ? Mathf.Lerp(.28f, 1f, 1f - Mathf.Clamp01(health / MinimumCaution)) : 0f;
            suitVignette.SetReading(intensity, float.IsNaN(lastHealth) ? 0 : lastHealth - health, critical);
        }
        else if (volumeVignette != null)
            volumeVignette.intensity.value = intensity;
        lastIntensity = intensity;
        lastHealth = health;
        lastCondition = condition;
        OnHealthChanged?.Invoke();
    }
}
