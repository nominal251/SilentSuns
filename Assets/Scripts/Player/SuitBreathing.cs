using SilentSuns.Menu;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public sealed class SuitBreathing : MonoBehaviour
{
    private PlayerMovement movement;
    private AudioSource voice;
    private AudioClip rest, secondBreath, running, wheeze;
    private float exertion, restTime;
    private bool lastWasRasp;
    private int consecutivePants;
    private AudioClip[] pants;
    private int lastPant = -1;
    private bool paused, onSurface;

    private void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        var mouth = new GameObject("Inside helmet");
        mouth.transform.SetParent(transform, false);
        voice = mouth.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        voice.spatialBlend = 0;
        var mixer = Resources.Load<AudioMixer>("SilentSunsAudio");
        if (mixer && mixer.FindMatchingGroups("FX") is {Length: >0} groups)
            voice.outputAudioMixerGroup = groups[0];
        rest = Resources.Load<AudioClip>("SuitVoice/Quiet");
        secondBreath = Resources.Load<AudioClip>("SuitVoice/Quiet2");
        running = Resources.Load<AudioClip>("SuitVoice/Running");
        pants = new[] { running, Resources.Load<AudioClip>("SuitVoice/Pant2"),
            Resources.Load<AudioClip>("SuitVoice/Pant3"), Resources.Load<AudioClip>("SuitVoice/Pant4") };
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
        paused = false;
        restTime = .25f;
        exertion = 0;
        consecutivePants = 0;
        lastWasRasp = false;
    }

    private void Update()
    {
        if (!onSurface || !movement || !movement.enabled || !movement.IsOnFoot)
        {
            if (voice.isPlaying || paused) StopBreathing();
            return;
        }
        if (!movement.CanUseSuitOxygen || Time.timeScale == 0)
        {
            if (!paused) { voice.Pause(); paused = true; }
            return;
        }
        if (paused) { voice.UnPause(); paused = false; }

        float dt = Time.deltaTime;
        exertion = Mathf.MoveTowards(exertion, movement.RunningInSuit ? 1 : 0,
            dt / (movement.RunningInSuit ? 7f : 12f));
        if (voice.isPlaying) return;
        restTime -= dt;
        if (restTime > 0) return;

        PlayNextBreath(movement.OxygenFraction);
    }

    private void PlayNextBreath(float oxygenFraction)
    {
        float strain = 1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.04f,.28f,oxygenFraction));
        bool critical = oxygenFraction <= .075f;
        bool rasp = critical && (!lastWasRasp || Random.value < .35f);
        float pantChance = Mathf.InverseLerp(.3f,.85f,exertion) * (1-strain);
        bool pant = !rasp && consecutivePants < 2 && Random.value < pantChance;
        var recovery = voice.clip == rest ? secondBreath : voice.clip == secondBreath ? rest :
            (Random.value < .5f ? rest : secondBreath);
        if (pant)
        {
            lastPant = (lastPant + Random.Range(1,pants.Length)) % pants.Length;
            voice.clip = pants[lastPant];
        }
        else voice.clip = rasp ? wheeze : recovery;
        consecutivePants = pant ? consecutivePants + 1 : 0;
        lastWasRasp = rasp;
        voice.volume = Mathf.Lerp(.105f,.20f,Mathf.Max(strain,exertion)) * Random.Range(.83f,1.06f);
        voice.pitch = Mathf.Lerp(Mathf.Lerp(.96f,1.16f,exertion),.84f,strain) * Random.Range(.94f,1.055f);
        restTime = Mathf.Lerp(Mathf.Lerp(1.12f,.26f,exertion),1.25f,strain) * Random.Range(.72f,1.30f);
        if (voice.clip) voice.Play();
    }

    private void OnDisable()
    {
        SceneManager.activeSceneChanged -= LocationChanged;
        StopBreathing();
    }
}
