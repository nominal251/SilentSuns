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
    private WeatherIntensityDriver weather;
    private SurfacePuffs grit;
    private bool onSand;
    private float gustClock, gustSeconds, nextPlume;
    private Vector3 heading;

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
        grit?.Clear();
        onSand = false;
        wind.volume = 0;
        wind.panStereo = 0;
        wind.pitch = 1;
        wind.clip = null;
        weather = null;
        // Additive landings keep the ship player; some surface scenes also contain a preview player.
        if (gameObject.scene.name != TerminalShipIntro.ShipScene &&
            SceneManager.GetSceneByName(TerminalShipIntro.ShipScene).isLoaded) return;
        switch (scene.name)
        {
            case PlayerSurfaceAudio.SpringsScene:
                onSand = true;
                grit ??= new SurfacePuffs(transform,"Windblown sand");
                wind.clip = SurfaceSound.Clip("DuneWind");
                gustClock = gustSeconds = 0;
                break;
            case SnowScene:
                wind.clip = arcticHowl;
                break;
            case IceScene:
            case "PlanetSurfaceTest":
                weather = FindAnyObjectByType<WeatherIntensityDriver>();
                if (weather && weather.gameObject.scene != scene) weather = null;
                wind.clip = iceWind;
                iceDelay = 6f + (float)random.NextDouble() * 4f;
                break;
        }
        if (wind.clip != null) wind.Play();
    }

    private void Update()
    {
        if (wind.clip == null) return;
        float target = TerminalPause.BlocksGameplayInput || Time.timeScale <= 0 ? 0 : .28f;
        if (onSand)
            target = target > 0 ? SandGust() : 0;
        else if (weather && weather.isActiveAndEnabled && target > 0)
            target = Mathf.Lerp(.18f, .44f, weather.Intensity);
        wind.volume = Mathf.MoveTowards(wind.volume, target * .5f, Time.unscaledDeltaTime * .325f);
        resonance.volume = wind.volume * .78f;
        if (wind.clip != iceWind || target == 0) return;
        iceDelay -= Time.deltaTime;
        if (iceDelay > 0 || resonance.isPlaying) return;
        resonance.panStereo = (float)random.NextDouble() * .8f - .4f;
        resonance.clip = lakeIce;
        resonance.Play();
        iceDelay = 25f + (float)random.NextDouble() * 30f;
    }

    private float SandGust()
    {
        gustClock += Time.deltaTime;
        if (gustClock >= gustSeconds)
        {
            gustSeconds = 3.7f + (float)random.NextDouble()*3.6f;
            gustClock = -1.5f - (float)random.NextDouble()*4;
            nextPlume = 0;
            heading = Quaternion.Euler(0, random.Next(360), 0) * Vector3.forward;
        }
        float strength = Mathf.SmoothStep(0, 1, 1 - Mathf.Abs(2*gustClock/gustSeconds-1));
        Vector3 center = transform.position;
        if (SuitAirGauge.Shelters(center) || Lander.Shelters(center)) return .009f;
        wind.panStereo = Vector3.Dot(transform.right, heading)*strength*.47f;
        wind.pitch = .82f+.26f*strength;
        if (strength > .035f && gustClock >= nextPlume)
        {
            nextPlume = gustClock + .087f;
            Vector3 side = Vector3.Cross(Vector3.up, heading);
            Vector3 at = center + transform.forward * 5f + side * ((float)random.NextDouble()-.5f)*16
                - heading * (1+(float)random.NextDouble()*4);
            if (Physics.Raycast(at + Vector3.up*6, Vector3.down, out var hit, 14, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore) && hit.collider is TerrainCollider && hit.normal.y > .76f &&
                !SuitAirGauge.Shelters(hit.point+Vector3.up) && !Lander.Shelters(hit.point+Vector3.up))
            {
                Vector3 drift = Vector3.ProjectOnPlane(heading, hit.normal) * (1.8f + 3.4f*strength);
                var tint = new Color(.79f,.58f,.31f, strength*(GamePreferences.ReducedMotion ? .13f : .34f));
                for (int i=0; i<4; i++)
                    grit.Emit(hit.point + Vector3.up*.19f - drift*(i*.14f), drift+Vector3.up*(.08f*i),
                        tint, .88f+i*.24f, 1.17f);
            }
        }
        return .034f+.176f*strength;
    }

    private void OnDestroy() => grit?.Dispose();
}
