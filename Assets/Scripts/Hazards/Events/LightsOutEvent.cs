using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class LightsOutEvent : MonoBehaviour, IGameEventSequence
{
    [Header("Lights")]
    [SerializeField] private List<Light> lightsToRemove;
    [SerializeField] private List<GameObject> screens;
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
    private static LightsOutEvent current;
    public static bool Interfering => current && current.isActiveAndEnabled && current.glitchActive;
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

    private void Awake()
    {
        foreach (GameObject screen in screens)
        {
            Renderer renderer = screen != null ? screen.GetComponent<Renderer>() : null;
            if (renderer == null) continue;
            Material original = renderer.sharedMaterial;
            Material emp = new Material(empMaterial);
            if (original != null && original.mainTexture != null){emp.SetTexture(MainTexId, original.mainTexture);}
            screenRenderers.Add(renderer);
            originalMaterials.Add(original);
            empMaterials.Add(emp);
        }
    }

    private void OnDestroy(){foreach (Material mat in empMaterials){if (mat != null) Destroy(mat);}}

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
    private void SetLights(bool on){foreach (Light light in lightsToRemove){if (light != null) light.enabled = on;}}
    //Go back to original screen materials
    private void ShowOriginal()
    {
        glitchActive = false;
        for (int i = 0; i < screenRenderers.Count; i++)
            screenRenderers[i].sharedMaterial = originalMaterials[i];
    }
    //Show glitch effect from Dans shader
    private void ShowEmp(float strength)
    {
        currentSeed = Random.Range(0f, 100f);
        currentStrength = strength;
        glitchActive = true;
        for (int i = 0; i < screenRenderers.Count; i++)
            screenRenderers[i].sharedMaterial = empMaterials[i];
    }
    //Turn show screen off material
    private void ShowScreenOff()
    {
        glitchActive = false;
        for (int i = 0; i < screenRenderers.Count; i++)
            screenRenderers[i].sharedMaterial = screenOffMaterial;
    }
    //Sequence for lights out
    private IEnumerator BlackoutSequence()
    {
        current = this;
        glitchStartTime = Time.time;
        yield return GlitchTransition(false);
        SetLights(false);
        ShowScreenOff();
        playerFlashlight.SetActive(true);
        yield return new WaitForSeconds(lightsOutTime);
        playerFlashlight.SetActive(false);
        yield return GlitchTransition(true);
        SetLights(true);
        ShowOriginal();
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