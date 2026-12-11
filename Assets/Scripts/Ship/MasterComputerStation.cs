using System.Linq;
using SilentSuns.Menu;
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
        public Renderer lens;
    }
    [SerializeField] private SectionIndicator[] indicators = new SectionIndicator[0];
    private MaterialPropertyBlock lensProperties;
    private MasterComputerData data;
    private PlanetManager planets;
    private GameManager manager;
    private bool connected;
    private float nextSurveyRefresh;
    private int openedFrame;
    private MasterComputerView view;
    private bool closing;
    public MasterComputerUI UI => display == null ? null : display.UI;

    private void Awake()
    {
        lensProperties = new MaterialPropertyBlock();
        foreach (var indicator in indicators) SetIndicator(indicator, false, 0);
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
            var list = planets.planets.Where(p => p != null && !p.isAnomaly && p.gameObject.activeInHierarchy).ToArray();
            UI.SetSurvey(list.Length, list.Count(p => p.waveformComplete && p.compComplete), SurveyGuidance.NextStep(planets).ToUpperInvariant());
        }
        // Startup and power interruptions own the room lighting until gameplay resumes.
        if (!TerminalShipIntro.IsActive && !DerelictShipEvent.PowerInterrupted)
        {
            float pulse = .5f + .5f * Mathf.Cos(Time.time * 3.4f);
            float brightness = GamePreferences.ReducedMotion ? .75f : Mathf.Lerp(.30f, .95f, pulse * pulse);
            foreach (var indicator in indicators)
                SetIndicator(indicator, data.NeedsAttention(indicator.page), brightness);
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
            if (click || confirm)
            {
                Vector2 pointer = click ? Mouse.current.position.ReadValue() : new Vector2(Screen.width * .5f, Screen.height * .5f);
                if (TerminalToolInput.TryGetPhysicalHit(Camera.main, Camera.main.ScreenPointToRay(pointer), 5f, out var hit))
                {
                    var selector = hit.collider.GetComponent<MasterComputerSelector>();
                    if (selector != null && selector.transform.IsChildOf(display.transform)) selector.Interact(Camera.main.gameObject);
                }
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
        if (closing || !UI.InUse) return;
        closing = true;
        UI.SetInUse(false);
        view.Return(EndUse);
    }
    public void EndUse()
    {
        if (view != null && view.Active) view.Restore();
        closing = false;
        if (UI != null) UI.SetInUse(false);
        TerminalToolInput.End(this);
    }

    public void SetScreen(int position) => UI?.SelectPage(position);
    public bool DiskReaderOnline => data != null;

    public bool InsertDisk(MasterComputerRecord record) => data != null && data.InsertDisk(record);
    public bool RegisterTool(MasterComputerRecord record) => data != null && data.RegisterTool(record);

    private void OnDisable() => EndUse();
    private void OnDestroy()
    {
        if (UI != null) UI.ExitRequested -= RequestExit;
    }
}
