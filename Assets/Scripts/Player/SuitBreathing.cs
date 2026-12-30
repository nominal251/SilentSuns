using SilentSuns.Menu;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public sealed class SuitBreathing : MonoBehaviour
{
    private PlayerMovement movement;
    private AudioSource voice, alarm, regulator;
    private float nextAlarm, nextStutter;
    private bool criticalPressure;
    private AudioClip rest, secondBreath, running, wheeze;
    private float exertion, restTime;
    private readonly System.Random variation = new();
    private AudioClip shortBreath, recovery;
    internal float Mist { get; private set; }
    private float breathDepth;

    private float Vary(float min, float max) => Mathf.Lerp(min, max, (float)variation.NextDouble());
    private bool paused, onSurface;

    private void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        var mouth = new GameObject("Inside helmet");
        mouth.transform.SetParent(transform, false);
        voice = mouth.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        alarm = SurfaceSound.Add(mouth, "LowPressure");
        regulator = SurfaceSound.Add(mouth, "AirStutter");
        voice.spatialBlend = 0;
        var mixer = Resources.Load<AudioMixer>("SilentSunsAudio");
        if (mixer && mixer.FindMatchingGroups("FX") is {Length: >0} groups)
            voice.outputAudioMixerGroup = groups[0];
        rest = Resources.Load<AudioClip>("SuitVoice/Quiet");
        secondBreath = Resources.Load<AudioClip>("SuitVoice/Quiet2");
        running = Resources.Load<AudioClip>("SuitVoice/Running");
        shortBreath = Resources.Load<AudioClip>("SuitVoice/Short");
        recovery = Resources.Load<AudioClip>("SuitVoice/Recovery");
        wheeze = Resources.Load<AudioClip>("SuitVoice/Wheeze");
    }

    private void OnEnable()
    {
        SceneManager.activeSceneChanged += LocationChanged;
        LocationChanged(default, SceneManager.GetActiveScene());
    }

    private void LocationChanged(Scene previous, Scene current)
    {
        onSurface = HelmetVitals.IsPlanetScene(current);
        StopBreathing();
    }

    private void StopBreathing()
    {
        if (voice) voice.Stop();
        ResetPressure();
        paused = false;
        restTime = .25f;
        exertion = 0;
        Mist = 0;
    }

    private void Update()
    {
        if (!onSurface || !movement || !movement.enabled || !movement.IsOnFoot)
        {
            if (voice.isPlaying || paused || criticalPressure || Mist > 0) StopBreathing();
            return;
        }
        if (!movement.CanUseSuitOxygen || Time.timeScale == 0)
        {
            if (!paused) { voice.Pause(); alarm.Pause(); regulator.Pause(); paused = true; }
            return;
        }
        if (paused) { voice.UnPause(); alarm.UnPause(); regulator.UnPause(); paused = false; }
        UpdatePressure();

        float dt = Time.deltaTime;
        exertion = movement.Exhaustion;
        // Use the actual playback head so fog follows exhalation even at variable pitch.
        float moisture = 0;
        if (voice.isPlaying && voice.clip)
        {
            float phase = voice.time / voice.clip.length;
            float puff = voice.clip == running ? Mathf.Max(Puff(phase, .32f, .12f), Puff(phase, .78f, .14f))
                : voice.clip == wheeze ? Puff(phase, .79f, .22f) : Puff(phase, .61f, .22f);
            moisture = puff * breathDepth;
        }
        Mist = Mathf.MoveTowards(Mist, moisture, dt * (moisture > Mist ? 4.4f : .74f));
        if (voice.isPlaying) return;
        restTime -= dt;
        if (restTime > 0) return;

        float strain = 1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.04f,.28f,movement.OxygenFraction));
        float depth = Mathf.Max(strain, exertion);
        bool critical = movement.OxygenFraction <= .075f;
        var previous = voice.clip;
        if (critical && (movement.OxygenFraction <= .025f || previous != wheeze))
            voice.clip = wheeze;
        else if (exertion > .52f && strain < .4f)
        {
            // Break up the double pant with a quick single breath or a deeper recovery.
            if (previous != running && Vary(0, 1) < exertion * .84f) voice.clip = running;
            else voice.clip = previous == shortBreath || (previous != recovery && Vary(0, 1) > exertion * .72f)
                ? recovery : shortBreath;
        }
        else voice.clip = previous == rest ? secondBreath : rest;
        breathDepth = Mathf.Lerp(.09f, 1f, depth) * Vary(.84f, 1);
        // Keep the suit quiet during normal movement, but let oxygen distress cut through.
        float breathGain = Mathf.Lerp(.55f, 1f, strain);
        voice.volume = Mathf.Lerp(.105f, .24f, depth) * breathGain * Vary(.88f, 1.09f);
        voice.pitch = Mathf.Lerp(Mathf.Lerp(.96f, 1.08f, exertion), .83f, strain) * Vary(.944f, 1.05f);
        restTime = Mathf.Lerp(Mathf.Lerp(1.1f, .14f, exertion), 1.23f, strain) * Vary(.66f, 1.31f);
        if (voice.clip) voice.Play();
    }

    private static float Puff(float phase, float peak, float width) =>
        Mathf.SmoothStep(0, 1, 1 - Mathf.Abs(phase - peak) / width);

    private void ResetPressure()
    {
        if (alarm) alarm.Stop();
        if (regulator) regulator.Stop();
        criticalPressure = false;
    }

    private void UpdatePressure()
    {
        float oxygen = movement.OxygenFraction;
        if (oxygen > PlayerMovement.CriticalOxygenFraction || SuitAirGauge.Shelters(transform.position) ||
            Lander.Shelters(transform.position))
        {
            if (criticalPressure) ResetPressure();
            return;
        }

        float urgency = 1f - oxygen / PlayerMovement.CriticalOxygenFraction;
        if (!criticalPressure || Time.time >= nextAlarm)
        {
            alarm.volume = Mathf.Lerp(.055f, .10f, urgency);
            alarm.Play();
            EquipmentCaption.Warn("Low oxygen alarm");
            nextAlarm = Time.time + Mathf.Lerp(11f, 4.5f, urgency);
            if (!criticalPressure) nextStutter = Time.time + .92f;
        }
        criticalPressure = true;
        if (Time.time >= nextStutter)
        {
            regulator.volume = Mathf.Lerp(.16f, .35f, urgency);
            regulator.pitch = .78f + .16f * Mathf.PerlinNoise(Time.time, .55f);
            regulator.Play();
            nextStutter = Time.time + Mathf.Lerp(5.6f, 1.8f, urgency) + .34f * Mathf.Sin(Time.time);
        }
    }

    private void OnDisable()
    {
        SceneManager.activeSceneChanged -= LocationChanged;
        StopBreathing();
    }
}
