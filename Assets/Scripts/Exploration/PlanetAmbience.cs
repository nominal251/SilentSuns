using SilentSuns.Menu;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public sealed class PlanetAmbience : MonoBehaviour
{
    internal const string SnowScene = "Brian_Level_Design_Blockout";
    internal const string IceScene = "IceScene";

    [SerializeField] private AudioClip arcticHowl, iceWind, lakeIce;
    private AudioSource wind, resonance;
    private readonly System.Random random = new System.Random();
    private float iceDelay;

    private void Awake()
    {
        var fx = Resources.Load<AudioMixer>("SilentSunsAudio").FindMatchingGroups("FX")[0];
        wind = CreateSource("Surface ambience", fx);
        wind.loop = true;
        resonance = CreateSource("Lake ice resonance", fx);
    }

    private AudioSource CreateSource(string label, AudioMixerGroup group)
    {
        var child = new GameObject(label);
        child.transform.SetParent(transform, false);
        var source = child.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.outputAudioMixerGroup = group;
        return source;
    }

    private void OnEnable()
    {
        SceneManager.activeSceneChanged += SetArea;
        SetArea(default, SceneManager.GetActiveScene());
    }

    private void OnDisable()
    {
        SceneManager.activeSceneChanged -= SetArea;
        wind.Stop();
        resonance.Stop();
    }

    private void SetArea(Scene previous, Scene scene)
    {
        wind.Stop();
        resonance.Stop();
        wind.volume = 0;
        wind.clip = null;
        // Additive landings keep the ship player; some surface scenes also contain a preview player.
        if (gameObject.scene.name != TerminalShipIntro.ShipScene &&
            SceneManager.GetSceneByName(TerminalShipIntro.ShipScene).isLoaded) return;
        switch (scene.name)
        {
            case SnowScene:
                wind.clip = arcticHowl;
                break;
            case IceScene:
            case "PlanetSurfaceTest":
                wind.clip = iceWind;
                iceDelay = 6f + (float)random.NextDouble() * 4f;
                break;
        }
        if (wind.clip != null) wind.Play();
    }

    private void Update()
    {
        if (wind.clip == null) return;
        float target = TerminalPause.BlocksGameplayInput || Time.timeScale <= 0 ? 0 : .44f;
        wind.volume = Mathf.MoveTowards(wind.volume, target, Time.unscaledDeltaTime * .65f);
        resonance.volume = wind.volume * .78f;
        if (wind.clip != iceWind || target == 0) return;
        iceDelay -= Time.deltaTime;
        if (iceDelay > 0 || resonance.isPlaying) return;
        resonance.panStereo = (float)random.NextDouble() * .8f - .4f;
        resonance.clip = lakeIce;
        resonance.Play();
        iceDelay = 25f + (float)random.NextDouble() * 30f;
    }
}
