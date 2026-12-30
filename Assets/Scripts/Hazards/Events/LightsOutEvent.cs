using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class LightsOutEvent : MonoBehaviour, IGameEventSequence
{
    [Header("Lights")]
    [SerializeField] private List<Light> lightsToRemove = new();
    [SerializeField] private List<GameObject> screens = new();
    [SerializeField] private GameObject playerFlashlight;
    [SerializeField] private Material empMaterial;
    [SerializeField] private Material screenOffMaterial;
    [Range(0f, 100f)][SerializeField] private float eventChance = 100f;
    [Header("Cooldown")]
    [SerializeField] private float lightsOutTime = 20f;
    [SerializeField] private float eventCooldown = 20f;
    [Header("Random Settings")]
    [SerializeField] private float flickerDuration = 0.8f;
    [SerializeField] private float minFlickerInterval = 0.03f;
    [SerializeField] private float maxFlickerInterval = 0.12f;
    [Range(0f, 1f)][SerializeField] private float threat = 0.3f;
    private bool hasStarted;
    private bool onCooldown;
    private bool glitchActive;
    private float currentStrength;
    private float currentSeed;
    private float glitchStartTime;
    private readonly List<Renderer> screenRenderers = new List<Renderer>();
    private readonly List<Material> originalMaterials = new List<Material>();
    private readonly List<Material> empMaterials = new List<Material>();
    private static readonly int AgeId = Shader.PropertyToID("_Age");
    private static readonly int StrengthId = Shader.PropertyToID("_Strength");
    private static readonly int SeedId = Shader.PropertyToID("_Seed");
    private static readonly int ThreatId = Shader.PropertyToID("_Threat");
    private static readonly int MainTexId = Shader.PropertyToID("_MainTex");

    private static LightsOutEvent active;
    public static bool Interfering => active && active.isActiveAndEnabled;
    private void RegisterScreen(Renderer renderer)
    {
        if (!renderer || screenRenderers.Contains(renderer) || !empMaterial) return;
        Material original = renderer.sharedMaterial;
        Material emp = new Material(empMaterial);
        if (original && original.mainTexture) emp.SetTexture(MainTexId, original.mainTexture);
        SilentSuns.Menu.ShipPowerInterruption.CopyInstrumentFrame(original, emp);
        // This event replaces the physical glass material. The derelict event
        // renders into the existing glass instead, so its intermediate feed stays clean.
        if (original && original.HasProperty("_GlassWear") && emp.HasProperty("_GlassWear"))
        {
            emp.SetTexture("_GlassWear", original.GetTexture("_GlassWear"));
            emp.SetFloat("_GlassTile", original.GetFloat("_GlassTile"));
        }
        screenRenderers.Add(renderer);
        originalMaterials.Add(original);
        empMaterials.Add(emp);
    }

    private void OnDisable()
    {
        if (active != this) return;
        StopAllCoroutines();
        ShowOriginal();
        SetLights(true);
        if (playerFlashlight) playerFlashlight.SetActive(false);
        active = null;
    }

    private Material darkScreen;
    private Button[] consoleKeys;
    private void OnDestroy()
    {
        foreach (Material mat in empMaterials) if (mat) Destroy(mat);
        if (darkScreen) Destroy(darkScreen);
    }

    private void Update()
    {
        if (!glitchActive) return;

        float age = Time.time - glitchStartTime;
        foreach (Material mat in empMaterials)
        {
            mat.SetFloat(AgeId, age);
            mat.SetFloat(StrengthId, currentStrength);
            mat.SetFloat(SeedId, currentSeed);
            mat.SetFloat(ThreatId, threat);
        }
    }
    //Turn lights on or off
    private void SetLights(bool on)
    {
        foreach (Light light in lightsToRemove) if (light) light.enabled = on;
        if (consoleKeys == null) return;
        foreach (var key in consoleKeys)
            if (key && key.gameObject.scene == gameObject.scene) key.SetConsoleLampPower(on);
    }
    //Go back to original screen materials
    private void ShowOriginal()
    {
        glitchActive = false;
        for (int i = 0; i < screenRenderers.Count; i++)
            if (screenRenderers[i]) screenRenderers[i].sharedMaterial = originalMaterials[i];
    }
    //Show glitch effect from Dans shader
    private void ShowEmp(float strength)
    {
        currentSeed = Random.Range(0f, 100f);
        currentStrength = strength;
        glitchActive = true;
        for (int i = 0; i < screenRenderers.Count; i++)
            if (screenRenderers[i]) screenRenderers[i].sharedMaterial = empMaterials[i];
    }
    //Turn show screen off material
    private void ShowScreenOff()
    {
        glitchActive = false;
        for (int i = 0; i < screenRenderers.Count; i++)
            if (screenRenderers[i]) screenRenderers[i].sharedMaterial = screenOffMaterial ? screenOffMaterial : darkScreen;
    }
    //Sequence for lights out
    private IEnumerator BlackoutSequence()
    {
        if (active) yield break;
        active = this;
        consoleKeys = FindObjectsByType<Button>(FindObjectsSortMode.None);
        if (!screenOffMaterial && empMaterial && !darkScreen)
        {
            darkScreen = new Material(empMaterial);
            darkScreen.SetFloat(StrengthId, 0f);
        }
        foreach (var screen in screens)
            if (screen) RegisterScreen(screen.GetComponent<Renderer>());
        foreach (var instrument in FindObjectsByType<ShipInstrumentStation>(FindObjectsSortMode.None))
            if (instrument.gameObject.scene == gameObject.scene) RegisterScreen(instrument.GetComponent<Renderer>());
        foreach (var computer in FindObjectsByType<SilentSuns.Menu.MasterComputerDisplay>(FindObjectsSortMode.None))
            if (computer.gameObject.scene == gameObject.scene) RegisterScreen(computer.Screen);
        glitchStartTime = Time.time;
        yield return GlitchTransition(false);
        SetLights(false);
        ShowScreenOff();
        if (playerFlashlight) playerFlashlight.SetActive(true);
        yield return new WaitForSeconds(lightsOutTime);
        if (playerFlashlight) playerFlashlight.SetActive(false);
        yield return GlitchTransition(true);
        SetLights(true);
        ShowOriginal();
        active = null;
    }
    //Glitch transition effect for event
    private IEnumerator GlitchTransition(bool endingLightsOn)
    {
        float duration = Mathf.Max(0.01f, flickerDuration);
        float startTime = Time.time;
        bool first = true;

        while (Time.time - startTime < duration)
        {
            float time = (Time.time - startTime) / duration;
            float lightsOnChance = endingLightsOn ? Mathf.Lerp(0.2f, 0.85f, time) : Mathf.Lerp(0.85f, 0.15f, time);
            bool lightsOn = Random.value < lightsOnChance;
            SetLights(lightsOn);
            float cleanChance = endingLightsOn ? time * 0.7f : (1f - time) * 0.7f;
            bool showClean = !first && lightsOn && Random.value < cleanChance;
            if (showClean){ShowOriginal();}
            else{ShowEmp(lightsOn ? Random.Range(0.3f, 0.6f) : Random.Range(0.7f, 1f));}
            first = false;
            yield return new WaitForSeconds(Random.Range(minFlickerInterval, maxFlickerInterval));
        }
        ShowEmp(Random.Range(0.7f, 1f));
        yield return new WaitForSeconds(minFlickerInterval);
    }
    public void StartTimedevent(){StartCoroutine(BlackoutSequence());}
    //Begins the event
    public void Begin(GameEventContext context)
    {
        if (hasStarted){return;}
        hasStarted = true;
        StartCoroutine(BlackoutSequence());
        StartCooldown();
    }
    //Cooldown for event
    private void StartCooldown(){onCooldown = true; StartCoroutine(CooldownTimer());}
    private IEnumerator CooldownTimer(){yield return new WaitForSeconds(eventCooldown); onCooldown = false;}
}