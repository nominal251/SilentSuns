using SilentSuns.Menu;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerMovement))]
public sealed class PlayerSurfaceAudio : MonoBehaviour
{
    internal const string SnowScene = PlanetAmbience.SnowScene;
    internal const string IceScene = PlanetAmbience.IceScene;
    internal const string SpringsScene = "AcidSprings";

    [SerializeField] private AudioClip[] snowSteps, iceSteps, sandSteps, deckSteps;
    [SerializeField] private AudioClip snowRelease, snowLanding, iceRelease, iceLanding;
    [SerializeField] private AudioClip sandRelease, sandLanding, deckRelease, deckLanding;
    private AudioSource release, landing;
    private readonly AudioSource[] footfalls = new AudioSource[3];
    private PlayerMovement player;
    private Rigidbody body;
    private readonly System.Random random = new System.Random();
    private float stride, airborne;
    private Vector3 previous;
    private int lastStep = -1;
    private bool jumpInProgress;
    private float jumpStarted;
    private float nextStepTime;
    private AudioClip[] terrainSteps;

    private void Awake()
    {
        player = GetComponent<PlayerMovement>();
        body = GetComponent<Rigidbody>();
        var fx = Resources.Load<AudioMixer>("SilentSunsAudio").FindMatchingGroups("FX")[0];
        for (int i = 0; i < footfalls.Length; i++)
            footfalls[i] = MakeSource(i == 0 ? "Boot contact" : "Boot contact " + (i + 1), fx);
        release = MakeSource("Boot release", fx);
        landing = MakeSource("Boot landing", fx);
    }

    private AudioSource MakeSource(string label, AudioMixerGroup group)
    {
        var child = new GameObject(label);
        child.transform.SetParent(transform, false);
        var sound = child.AddComponent<AudioSource>();
        sound.playOnAwake = false;
        sound.outputAudioMixerGroup = group;
        return sound;
    }

    private void OnEnable()
    {
        player.Jumped += OnJump;
        SceneManager.activeSceneChanged += SetArea;
        SetArea(default, SceneManager.GetActiveScene());
    }

    private void OnDisable()
    {
        player.Jumped -= OnJump;
        SceneManager.activeSceneChanged -= SetArea;
        StopContacts();
    }

    private void SetArea(Scene previousScene, Scene scene)
    {
        StopContacts();
        terrainSteps = null;
        switch (scene.name)
        {
            case SnowScene: terrainSteps = snowSteps; break;
            case "PlanetSurfaceTest":
            case IceScene: terrainSteps = iceSteps; break;
            case SpringsScene: terrainSteps = sandSteps; break;
            case TerminalShipIntro.ShipScene: terrainSteps = deckSteps; break;
        }
        ResetStride();
    }

    private void ResetStride()
    {
        previous = body.position;
        stride = airborne = 0;
        lastStep = -1;
        jumpInProgress = false;
        nextStepTime = Time.fixedTime + .16f;
    }

    private void StopContacts()
    {
        foreach (var voice in footfalls) voice.Stop();
        release.Stop();
        landing.Stop();
    }

    private void OnJump(Collider floor)
    {
        if (floor == null || terrainSteps == null) return;
        jumpInProgress = true;
        jumpStarted = Time.fixedTime;
        stride = 0;
        PlayJumpContact(floor, false);
    }

    private void PlayJumpContact(Collider floor, bool touchdown)
    {
        var steps = StepsFor(floor);
        var source = touchdown ? landing : release;
        if (steps == iceSteps) source.clip = touchdown ? iceLanding : iceRelease;
        else if (steps == snowSteps) source.clip = touchdown ? snowLanding : snowRelease;
        else if (steps == sandSteps) source.clip = touchdown ? sandLanding : sandRelease;
        else source.clip = touchdown ? deckLanding : deckRelease;
        source.volume = touchdown ? .94f : .76f;
        source.Play();
    }

    private void OnCollisionEnter(Collision hit) => CheckLanding(hit);
    private void OnCollisionStay(Collision hit) => CheckLanding(hit);

    private void CheckLanding(Collision hit)
    {
        if (terrainSteps == null || !player.IsOnFoot || airborne <= 0 ||
            (!jumpInProgress && airborne < .18f)) return;
        for (int i = 0; i < hit.contactCount; i++)
        {
            var contact = hit.GetContact(i);
            if (contact.normal.y < .55f || contact.separation > .025f) continue;
            PlayJumpContact(hit.collider, true);
            jumpInProgress = false;
            stride = airborne = 0;
            nextStepTime = Time.fixedTime + .23f;
            break;
        }
    }

    private AudioClip[] StepsFor(Collider floor) =>
        floor.gameObject.scene.name == TerminalShipIntro.ShipScene ? deckSteps : terrainSteps;

    private void FixedUpdate()
    {
        Vector3 delta = body.position - previous;
        previous = body.position;
        if (terrainSteps == null || !player.enabled || !player.IsOnFoot || player.movementLocked || player.inMinigame ||
            TerminalPause.BlocksGameplayInput || TerminalToolInput.BlocksInput || delta.sqrMagnitude > 4f)
        {
            stride = airborne = 0;
            jumpInProgress = false;
            return;
        }
        if (!player.TryGetGround(out var ground))
        {
            airborne += Time.fixedDeltaTime;
            stride = 0;
            return;
        }
        var clips = StepsFor(ground.collider);
        if (jumpInProgress && airborne == 0)
        {
            if (Time.fixedTime - jumpStarted < .15f) return;
            jumpInProgress = false;
        }
        // The ground probe reaches below the sole. Wait for physical contact before playing the impact.
        if (jumpInProgress || airborne >= .18f) return;
        airborne = 0;
        var input = InputHandler.instance;
        if (input == null || input.moveInput.sqrMagnitude < .01f) { stride = 0; return; }
        delta.y = 0;
        stride += delta.magnitude;
        float speed = delta.magnitude / Time.fixedDeltaTime;
        float strideLength = Mathf.Lerp(1.32f, 1.93f, Mathf.InverseLerp(2f, 6f, speed));
        if (stride < strideLength || Time.fixedTime < nextStepTime) return;
        stride %= strideLength;
        nextStepTime = Time.fixedTime + .25f;
        PlayContact(clips, input.sprintInput ? .82f : .70f);
    }

    private void PlayContact(AudioClip[] clips, float gain)
    {
        int index = random.Next(clips.Length);
        if (index == lastStep && clips.Length > 1) index = (index + 1) % clips.Length;
        lastStep = index;
        foreach (var voice in footfalls)
        {
            if (voice.isPlaying) continue;
            voice.clip = clips[index];
            voice.volume = gain;
            voice.Play();
            break;
        }
    }
}
