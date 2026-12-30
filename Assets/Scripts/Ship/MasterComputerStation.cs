using SilentSuns.Menu;
using SurveyTask = SilentSuns.Menu.MasterComputerUI.SurveyTask;
using UnityEngine;
using UnityEngine.InputSystem;

// The prefab uses Danny's monitor/console models. This connects their UI to the running ship.
public class MasterComputerStation : MonoBehaviour, Interactable
{
    [SerializeField] private MasterComputerDisplay display;
    [System.Serializable]
    private struct SectionIndicator
    {
        public MasterComputerUI.ScreenPage page;
        public Light light;
        [System.NonSerialized] public Color originalColor;
        public Renderer lens;
    }
    [SerializeField] private SectionIndicator[] indicators = new SectionIndicator[0];
    private MaterialPropertyBlock lensProperties;
    private MasterComputerData data;
    private PlanetManager planets;
    private GameManager manager;
    private static void Readings(Planet planet, bool landed, out SurveyTask required, out SurveyTask done)
    {
        required=SurveyTask.Image | SurveyTask.Signal | SurveyTask.Composition;
        done=SurveyTask.None;
        if (planet.imageComplete) done |= SurveyTask.Image;
        if (planet.waveformComplete) done |= SurveyTask.Signal;
        if (planet.compComplete) done |= SurveyTask.Composition;
        if (!planet.isLandable || done != required) return;
        required |= SurveyTask.Surface;
        if (landed) done |= SurveyTask.Surface;
    }

    private static string Assessment(Planet planet)
    {
        if (!planet || SurveyGuidance.MissingScan(planet) != null) return null;
        string site = planet.isLandable ? "SITE MAPPED" : "NO MAPPED SITE";
        if (string.IsNullOrWhiteSpace(planet.atmoText1)) return site;
        string air = planet.atmoText1.Trim();
        if (!string.IsNullOrWhiteSpace(planet.atmoText2)) air += "   " + planet.atmoText2.Trim();
        return $"{site}   /   AIR   {air}";
    }

    private bool connected;
    private float nextSurveyRefresh;
    private int openedFrame;
    private MasterComputerView view;
    private readonly ControlReach selectorHand = new();
    private int queuedTurns;
    private void LateUpdate()
    {
        selectorHand.Draw(queuedTurns > 0);
        if (!selectorHand.Active) queuedTurns = 0;
    }
    private bool closing;
    public MasterComputerUI UI => display == null ? null : display.UI;

    private void Awake()
    {
        lensProperties = new MaterialPropertyBlock();
        for (int i = 0; i < indicators.Length; i++)
        {
            indicators[i].originalColor = indicators[i].light.color;
            SetIndicator(indicators[i], false, 0);
        }
    }

    private void SetIndicator(SectionIndicator indicator, bool pending, float brightness)
    {
        indicator.light.enabled = pending;
        indicator.light.intensity = pending ? brightness : 0;
        indicator.lens.GetPropertyBlock(lensProperties, 0);
        lensProperties.SetColor("_EmissionColor", pending ? indicator.light.color.linear * brightness * 1.6f : Color.black);
        indicator.lens.SetPropertyBlock(lensProperties, 0);
    }

    public void Configure(MasterComputerDisplay screen, Transform strip)
    {
        display = screen;
        var pages = (MasterComputerUI.ScreenPage[])System.Enum.GetValues(typeof(MasterComputerUI.ScreenPage));
        indicators = new SectionIndicator[pages.Length];
        for (int i = 0; i < pages.Length; i++)
        {
            var module = strip.Find(MasterComputerUI.SectionName(pages[i]));
            indicators[i] = new SectionIndicator { page = pages[i], light = module.GetComponentInChildren<Light>(),
                lens = module.Find("Lens").GetComponent<Renderer>() };
        }
    }

    private void Update()
    {
        if (!connected && UI != null)
        {
            manager = TerminalGameSession.Manager;
            if (manager == null) manager = FindFirstObjectByType<GameManager>();
            if (manager != null)
            {
                data = MasterComputerData.For(manager);
                UI.Bind(data);
                UI.ExitRequested += RequestExit;
                connected = true;
            }
        }
        if (!connected) return;
        if (planets == null) planets = FindFirstObjectByType<PlanetManager>();
        if (planets != null && Time.unscaledTime >= nextSurveyRefresh)
        {
            nextSurveyRefresh = Time.unscaledTime + .2f;
            int found = 0, filed = 0;
            foreach (var p in planets.planets)
            {
                if (!p || !p.gameObject.activeInHierarchy) continue;
                // Only the active contacts are known. Do not leak a surface site until all three scans are filed.
                Readings(p, planets.currentSystemLanderComplete, out var tasks, out var done);
                UI.SetContact(found,SurveyReceiptData.ContactName(p).ToUpperInvariant(),tasks,done);
                found++;
                if (SurveyGuidance.Filed(p, planets.currentSystemLanderComplete)) filed++;
            }
            for (int row=found;row<4;row++)
                UI.SetContact(row,row<planets.planets.Count ? null : "-",SurveyTask.None,SurveyTask.None);
            var orbit = SurveyGuidance.Orbit(planets);
            var requiredTasks = MasterComputerUI.SurveyTask.None;
            var completed = MasterComputerUI.SurveyTask.None;
            string progress = $"CONTACTS LOGGED  {found:00}/{planets.planets.Count:00}";
            string state = found == 0 ? "" : $"SURVEYS FILED   {filed:00}/{planets.planets.Count:00}";
            if (orbit)
            {
                bool scanned = SurveyGuidance.MissingScan(orbit) == null;
                Readings(orbit, planets.currentSystemLanderComplete, out requiredTasks, out completed);
                state = scanned ? "NO MAPPED LANDING SITE" : "SITE CHECK PENDING";
                if (orbit.isLandable && scanned)
                {
                    state = planets.currentSystemLanderComplete ? "SURFACE TESTS FILED" : "SITE FOUND / TESTS DUE";
                }
            }
            UI.SetSurvey(SurveyGuidance.SystemLabel(planets), orbit ? SurveyReceiptData.DisplayName(orbit) : "SURVEY LOG",
                progress, state, SurveyGuidance.SystemComplete(planets) && SurveyGuidance.HasCryoCharge,
                SurveyGuidance.NextStep(planets), requiredTasks, completed, Assessment(orbit));
        }
        // Startup and power interruptions own the room lighting until gameplay resumes.
        if (!TerminalShipIntro.IsActive && !DerelictShipEvent.PowerInterrupted)
        {
            float pulse = .5f + .5f * Mathf.Cos(Time.time * 3.4f);
            float brightness = GamePreferences.SteadyLights ? .75f : Mathf.Lerp(.30f, .95f, pulse * pulse);
            foreach (var indicator in indicators)
            {
                bool fault = indicator.page == MasterComputerUI.ScreenPage.Alerts && data.NeedsRepair;
                if (indicator.page == MasterComputerUI.ScreenPage.Alerts)
                    indicator.light.color = fault ? new Color(1,.055f,.025f) : indicator.originalColor;
                bool lit = fault ? GamePreferences.SteadyLights || Mathf.Repeat(Time.time,1.2f)<.67f :
                    data.NeedsAttention(indicator.page);
                SetIndicator(indicator, lit, fault ? 1.25f : brightness);
            }
        }
        if (UI.InUse && (TerminalPause.BlocksGameplayInput || Camera.main == null ||
            Vector3.Distance(Camera.main.transform.position, display.Screen.bounds.center) > 4.5f)) EndUse();
        // Pause sends Escape to RequestExit. B/right click uses that same exit.
        if (UI.InUse && Time.frameCount > openedFrame &&
            ((Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame) ||
             (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame))) RequestExit();
        if (UI.InUse && !closing && view != null && view.Settled && Time.frameCount > openedFrame)
        {
            // The screen uses its raycaster; only the physical console dial uses this world ray.
            bool click = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
            bool confirm = Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame;
            Vector2 pointer = !confirm && Mouse.current != null ? Mouse.current.position.ReadValue() :
                new Vector2(Screen.width * .5f, Screen.height * .5f);
            MasterComputerSelector selector = null;
            if (UI.Ready && TerminalToolInput.TryGetPhysicalHit(Camera.main, Camera.main.ScreenPointToRay(pointer), 5f, out var hit)
                && hit.collider.transform.IsChildOf(display.transform))
                selector = hit.collider.GetComponent<MasterComputerSelector>();
            selectorHand.Aim(Camera.main, selector, click || confirm);
            // Keep quick taps in order. Start each page change on the first
            // physical movement after contact, never on the initial reach.
            if (selector && (click || confirm)) queuedTurns++;
            if (queuedTurns > 0 && UI.Ready && selectorHand.HeldSelector is { } held && held)
            {
                queuedTurns--;
                held.Interact(Camera.main.gameObject);
            }
        }
    }

    public void Interact(GameObject interactionSource)
    {
        if (!connected || !UI.Initialized || UI.InUse || closing || TerminalPause.BlocksGameplayInput) return;
        TerminalToolInput.Begin(this, EndUse, RequestExit, confine: true);
        if (view == null) view = gameObject.AddComponent<MasterComputerView>();
        view.Begin(display.Screen);
        openedFrame = Time.frameCount;
        UI.SetInUse(true);
    }

    // Releasing the interact key leaves the computer open; the player uses its EXIT button.
    public void StopInteract() { }
    private void RequestExit()
    {
        queuedTurns = 0;
        selectorHand.Hide();
        if (closing || !UI.InUse) return;
        closing = true;
        UI.SetInUse(false);
        view.Return(EndUse);
    }
    public void EndUse()
    {
        queuedTurns = 0;
        selectorHand.Hide();
        if (view != null && view.Active) view.Restore();
        closing = false;
        if (UI != null) UI.SetInUse(false);
        TerminalToolInput.End(this);
    }

    public void SetScreen(int position) => UI?.SelectPage(position);
    public bool InsertDisk(MasterComputerRecord record) => data != null && data.InsertDisk(record);
    public bool DiskReaderOnline => data != null;
    public bool RegisterTool(MasterComputerRecord record) => data != null && data.RegisterTool(record);

    private void OnDisable() => EndUse();
    private void OnDestroy()
    {
        selectorHand.Dispose();
        if (UI != null) UI.ExitRequested -= RequestExit;
    }
}
