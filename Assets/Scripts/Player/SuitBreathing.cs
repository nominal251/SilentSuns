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
    private int cycle;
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
        cycle = 0;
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

        float strain = 1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.04f,.28f,movement.OxygenFraction));
        bool critical = movement.OxygenFraction <= .075f;
        bool rasp = critical && (movement.OxygenFraction <= .025f || cycle % 2 == 0);
        bool pant = exertion > .68f && strain < .4f;
        voice.clip = rasp ? wheeze : pant ? running : cycle % 2 == 0 ? rest : secondBreath;
        voice.volume = Mathf.Lerp(.11f,.25f,Mathf.Max(strain,exertion));
        voice.pitch = Mathf.Lerp(Mathf.Lerp(.95f,1.12f,exertion),.80f,strain);
        restTime = Mathf.Lerp(Mathf.Lerp(1.15f,.16f,exertion),1.35f,strain);
        if (voice.clip) voice.Play();
        cycle++;
    }

    private void OnDisable()
    {
        SceneManager.activeSceneChanged -= LocationChanged;
        StopBreathing();
    }
}
