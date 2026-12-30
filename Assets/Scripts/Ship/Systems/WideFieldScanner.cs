using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class WideFieldScanner : MonoBehaviour
{
    public PlanetManager planetManager;

    public TMP_Text wfsText;

    public Button confirmButton;

    [SerializeField] private AudioClip lockClip;
    [SerializeField] private AudioClip confirmClip;
    private AudioSource panelAudio;
    private GameObject lockedPlanet;
    private bool confirmHeld;

    public GameObject shipMarker;
    private Transform scanCursor;

    // Filled automatically with the current system's undiscovered planets
    public List<GameObject> planets = new List<GameObject>();

    public float confidenceRange = 0.3f;
    public float fullConfidenceMargin = 0.35f;

    [SerializeField, Min(.01f)] private float transitRange = 7f;
    [SerializeField, Range(0f, .6f)] private float maximumLightDrop = .36f;
    private float luminosity = 1f;
    private float confidence = 0.1f;

    // Use the terminal font's dash as the pen so the trace inherits the CRT pass.
    private const int TraceSegments = 24;
    private static readonly string TraceRow = "|" + new string('-', TraceSegments) + "|";
    private readonly float[] trace = new float[TraceSegments + 1];
    private int traceCount, nextSample;
    private float sampleTime;

    private string readyText, filedContact;
    private float filedUntil;

    private GameObject currentPlanet;

    private bool scanComplete = false;

    private string MakeProgressBar(int percent, int length = 20)
    {
        int filled = percent * length / 100;
        int empty = length - filled;

        return "[" + new string('▒', filled) + new string(' ', empty) + "]";
    }

    void Awake()
    {
        if (planetManager == null)
        {
            PlanetManager[] managers = FindObjectsByType<PlanetManager>();
            if (managers.Length > 0)
                planetManager = managers[0];
        }
    }

    void Start()
    {
        if (planetManager == null)
        {
            Debug.LogError("WideFieldScanner: no PlanetManager found in the scene.", this);
            return;
        }

        foreach (var nav in FindObjectsByType<NavScreen>(FindObjectsSortMode.None))
            if (nav.shipPos && nav.shipPos.gameObject == shipMarker) { steeringPanel=nav; scanCursor = nav.reticleCenter; break; }
        confirmButton.SetConsoleAvailability(() => this && NeedsLocating(lockedPlanet), "NO LOCK");
        panelAudio = ShipPanelAudio.CreateEmitter(confirmButton);
        bearing = ShipPanelAudio.Cue(this,"Bearing");
        wfsText.OnPreRenderText += DrawTransitTrace;
        planetManager.SystemChanged += RebuildPlanetList;
        RebuildPlanetList();
    }

    void OnDestroy()
    {
        if (wfsText != null)
            wfsText.OnPreRenderText -= DrawTransitTrace;
        if (planetManager != null)
            planetManager.SystemChanged -= RebuildPlanetList;
    }

    // Fill the scanner with the current system's undiscovered planets
    void RebuildPlanetList()
    {
        planets.Clear();
        traceCount = nextSample = 0;
        sampleTime = 0f;

        foreach (Planet planet in planetManager.planets)
        {
            if (!planet.gameObject.activeInHierarchy)
                planets.Add(planet.gameObject);
        }

        filedUntil = 0;
        scanComplete = false;
        currentPlanet = null;
        lockedPlanet = null;
        confirmHeld = confirmButton.activated;
        confidence = 0.1f;

        Calculate();
    }

    void Update()
    {
        // stop doing anything once the scan is complete
        if (scanComplete)
            return;

        bool pressed = confirmButton.activated && !confirmHeld;
        confirmHeld = confirmButton.activated;
        if (pressed && NeedsLocating(lockedPlanet))
        {
            var planet = currentPlanet.GetComponent<Planet>();
            filedContact = string.IsNullOrWhiteSpace(planet.name) ? currentPlanet.name : planet.name;
            filedUntil = Time.unscaledTime + 2.25f;
            currentPlanet.SetActive(true);
            planets.Remove(currentPlanet);
            if (confirmClip != null)
                panelAudio.PlayOneShot(confirmClip);
        }

        Calculate();
    }

    // True if the planet is in the current system and hasn't been located yet
    private bool NeedsLocating(GameObject planetObject)
    {
        if (planetManager == null || planetObject == null)
            return false;

        // Already located (normally or via the debug key), so the scanner no longer needs it
        if (planetObject.activeInHierarchy)
            return false;

        return planetObject.TryGetComponent(out Planet planet) &&
               planet.system == planetManager.currentSystem;
    }

    private float toneProgress;

    private void SilenceBearing()
    {
        toneProgress = 0;
        if (bearing && bearing.isPlaying) bearing.Stop();
    }

    private void OnDisable() => SilenceBearing();

    private void UpdateBearing()
    {
        if (!steeringPanel || !steeringPanel.PlottingCourse || !bearing || !bearing.clip || confidence >= 1f)
        {
            SilenceBearing();
            return;
        }

        // Accumulate phase so a fast approach immediately shortens the current interval.
        float period = Mathf.Lerp(1.65f, .33f, Mathf.Pow(confidence, 1.25f));
        toneProgress += Time.deltaTime / period;
        if (toneProgress < 1) return;
        toneProgress %= 1;
        bearing.Play();
    }
    private NavScreen steeringPanel;
    private AudioSource bearing;
    void Calculate()
    {
        float closestDistance = Mathf.Infinity;
        float nearestRange = Mathf.Infinity;
        currentPlanet = null;
        int remaining = 0;

        // The finder points at the plotted cursor. The photometer rides aboard the ship.
        Vector2 aim = scanCursor ? scanCursor.position : shipMarker.transform.position;
        foreach (GameObject planet in planets)
        {
            if (!NeedsLocating(planet))
                continue;

            remaining++;
            Vector2 offset = (Vector2)(planet.transform.position - shipMarker.transform.position);
            nearestRange = Mathf.Min(nearestRange, offset.magnitude);

            float distance = Vector2.Distance(aim, planet.transform.position);
            if (distance < closestDistance)
            {
                closestDistance = distance;
                currentPlanet = planet;
            }
        }

        // all planets in this system have been found
        if (remaining == 0)
        {
            confidence = 0f;
            scanComplete = true;
            SilenceBearing();
            lockedPlanet = null;

            wfsText.text = "SWEEP CLEAR\nSet course at navigation.";

            return;
        }

        // within the margin = 100% confidence
        if (closestDistance <= fullConfidenceMargin)
        {
            confidence = 1f;
        }
        else
        {
            // decrease confidence as distance increases
            confidence = 1f - (
                (closestDistance - fullConfidenceMargin) /
                Mathf.Max(.001f, Mathf.Max(confidenceRange, transitRange) - fullConfidenceMargin)
            );

            confidence = Mathf.Clamp01(confidence);
        }

        UpdateBearing();
        var contact = closestDistance <= fullConfidenceMargin ? currentPlanet : null;
        if (contact != null && contact != lockedPlanet && lockClip != null)
        {
            panelAudio.PlayOneShot(lockClip);
            SilentSuns.Menu.EquipmentCaption.Play("Scanner tone - contact locked");
        }
        lockedPlanet = contact;
        readyText = contact ? "LOCKED - PRESS CONFIRM" : confidence > 0f
            ? "ALIGN THE NAV CURSOR" : "SWEEP WITH NAV ARROWS";

        // A broad transit dip gives the player a trail to follow before the narrow alignment lock.
        float proximity = 1f - Mathf.Clamp01(nearestRange / Mathf.Max(.01f, transitRange));
        luminosity = 1f - maximumLightDrop * Mathf.SmoothStep(0f, 1f, proximity);

        if (Time.time >= sampleTime)
        {
            trace[nextSample] = Mathf.InverseLerp(1f - maximumLightDrop, 1f, luminosity);
            nextSample = (nextSample + 1) % trace.Length;
            traceCount = Mathf.Min(traceCount + 1, trace.Length);
            sampleTime = Time.time + .18f;
            wfsText.SetVerticesDirty();
        }
        RefreshText();
    }

    private void DrawTransitTrace(TMP_TextInfo info)
    {
        if (info.lineCount < 3) return;
        var line = info.lineInfo[1];
        int start = line.firstCharacterIndex;
        if (line.lastCharacterIndex < start + TraceSegments + 1 || info.characterInfo[start].character != '|') return;

        float height = line.ascender - line.descender;
        float low = line.descender + height * .04f;
        float range = height * .93f;
        int oldest = (nextSample - traceCount + trace.Length) % trace.Length;
        for (int i = 0; i < TraceSegments; i++)
        {
            var glyph = info.characterInfo[start + 1 + i];
            if (!glyph.isVisible || glyph.character != '-') continue;
            var mesh = info.meshInfo[glyph.materialReferenceIndex];
            int v = glyph.vertexIndex;
            int sample = i - (trace.Length - traceCount);
            if (sample < 0)
            {
                for (int j = 0; j < 4; j++) mesh.colors32[v + j].a = 0;
                continue;
            }

            float left = low + range * trace[(oldest + sample) % trace.Length];
            float right = low + range * trace[(oldest + sample + 1) % trace.Length];
            // Preserve glyph height for legibility after the ship camera downsamples the feed.
            float offset = (mesh.vertices[v].y + mesh.vertices[v + 1].y) * .5f;
            for (int j = 0; j < 4; j++)
            {
                bool atLeft = j < 2;
                var point = mesh.vertices[v + j];
                point.x = atLeft ? glyph.origin : glyph.xAdvance;
                point.y += (atLeft ? left : right) - offset;
                mesh.vertices[v + j] = point;
            }
        }
    }

    void RefreshText()
    {
        int lockPercent = confirmButton.CanPressOnScreen ? 100 : Mathf.Min(99, Mathf.RoundToInt(confidence * 100f));
        wfsText.text = (
            "STARLIGHT AT SHIP: " + (luminosity * 100f).ToString("F0") + "%\n" +
            TraceRow +
            "\n\nCURSOR LOCK: " + lockPercent + "%\n" +
            MakeProgressBar(lockPercent) +
            "\n\n" + (confirmButton.ShowingRejection && confidence < 1f ? "NO LOCK - STEER THE CURSOR" :
                Time.unscaledTime < filedUntil ? "CONTACT FILED: " + filedContact.ToUpperInvariant() : readyText)
        );
    }
}
