using SilentSuns.Menu;
using TMPro;
using UnityEngine;

[RequireComponent(typeof(Camera))]
public class ShipSurveyReadout : MonoBehaviour
{
    private enum Instrument { Catalog, Telescope, Probe, Composition }
    [SerializeField] private Instrument instrument;
    [SerializeField] private PlanetManager planets;
    private Transform face;
    private TMP_Text title, status, detail, instruction;
    private TMP_Text[,] manifestCells;
    private SurveyScopeTrace trace;
    private NavScreen nav;
    private CryoStation cryo;
    private CompScanner composition;
    private GameObject plot;
    private readonly TMP_Text[] element = new TMP_Text[4];
    private readonly RectTransform[] column = new RectTransform[4];
    private Planet plottedPlanet;

    public static void MountComposition(Camera feed, CompScanner scanner)
    {
        if (!feed || feed.GetComponent<ShipSurveyReadout>()) return;
        var glass = feed.gameObject.AddComponent<ShipSurveyReadout>();
        glass.instrument = Instrument.Composition;
        glass.planets = scanner.planetManager;
        glass.composition = scanner;
    }

    private float nextRefresh;
    private static readonly Color Paper = new Color32(216, 220, 239, 255);
    private static readonly Color Green = new Color32(164, 195, 248, 255);
    private static readonly Color Dim = new Color32(137, 159, 201, 255);

    private TMP_Text Print(string name, string text, float x, float y, float w, float h, int size, Color ink)
    {
        var label = TerminalUI.Text(name, face, text, x, y, w, h, size);
        label.color = ink;
        label.enableAutoSizing = true;
        label.fontSizeMin = size * .7f;
        label.fontSizeMax = size;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        return label;
    }

    private void Start()
    {
        var camera = GetComponent<Camera>();
        var canvas = new GameObject("Instrument readout", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
        canvas.transform.SetParent(transform, false);
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.gameObject.layer = LayerMask.NameToLayer("2DScreen");
        canvas.worldCamera = camera;
        var rect = (RectTransform)canvas.transform;
        rect.sizeDelta = new Vector2(640, 480);
        float distance = camera.nearClipPlane + .5f;
        float h = camera.orthographic ? 2 * camera.orthographicSize : 2 * distance * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * .5f);
        rect.localPosition = Vector3.forward * distance;
        rect.localScale = new Vector3(h * camera.aspect / 640, h / 480, 1);
        face = TerminalUI.Panel("Glass", rect, 0, 0, 1, 1, new Color32(14,21,67,255)).transform;
        switch (instrument)
        {
            case Instrument.Catalog:
                foreach (var station in FindObjectsByType<CryoStation>(FindObjectsSortMode.None))
                    if (station.planetManager == planets) { cryo = station; break; }
                title = Print("Register", "Survey log", .045f,.045f,.60f,.135f,55,Paper);
                status = Print("System", "", .68f,.08f,.27f,.07f,24,Dim);
                status.alignment = TextAlignmentOptions.MidlineRight;
                Print("Contact heading","CONTACT",.055f,.24f,.48f,.08f,24,Paper);
                Print("Wave heading","WAVE",.59f,.24f,.17f,.08f,24,Paper);
                Print("Comp heading","COMP",.78f,.24f,.18f,.08f,24,Paper);
                TerminalUI.Panel("Register rule",face,.05f,.324f,.90f,.004f,Dim);
                detail = Print("Empty register","No contacts entered.",.06f,.37f,.86f,.09f,30,Paper);
                instruction = Print("Register footer","",.06f,.82f,.88f,.14f,24,Dim);
                instruction.textWrappingMode = TextWrappingModes.Normal;
                break;
            case Instrument.Telescope:
                nav = FindFirstObjectByType<NavScreen>();
                Print("Finder plate","OPTICAL FINDER",.055f,.055f,.89f,.08f,30,Green);
                trace = TerminalUI.Rect("Finder graticule",face,.035f,.16f,.57f,.76f).gameObject.AddComponent<SurveyScopeTrace>();
                trace.ConfigureFinder(planets,nav);
                Print("Tracking plate","TRACK",.65f,.28f,.29f,.075f,21,Dim);
                status = Print("Tracking","",.65f,.36f,.32f,.12f,33,Green);
                detail = Print("Handwheel","",.65f,.52f,.31f,.30f,22,Dim);
                detail.textWrappingMode = TextWrappingModes.Normal;
                break;
            case Instrument.Composition:
                Print("Analyzer plate","Composition",.045f,.035f,.56f,.11f,47,Paper);
                status = Print("Sample ID","",.61f,.067f,.34f,.07f,24,Dim);
                status.alignment = TextAlignmentOptions.MidlineRight;
                TerminalUI.Panel("Rule",face,.05f,.165f,.90f,.004f,Dim);
                detail = Print("Analyzer state","",.055f,.19f,.88f,.13f,32,Paper);
                detail.textWrappingMode = TextWrappingModes.Normal;
                plot = TerminalUI.Rect("Abundance plot",face,.055f,.34f,.88f,.59f).gameObject;
                for (int i=0;i<4;i++)
                {
                    float y = (i%2)*.19f + (i/2)*.53f;
                    if (i%2==0)
                        TerminalUI.Text("Sample medium",plot.transform,i==0?"ATMOSPHERE":"SURFACE",0,y,.96f,.14f,21).color=Dim;
                    float rowY=y+.15f;
                    element[i]=TerminalUI.Text("Element and fraction",plot.transform,"",0,rowY,.34f,.15f,24);
                    var track=TerminalUI.Panel("Full scale",plot.transform,.33f,rowY+.035f,.66f,.08f,new Color32(39,52,93,255));
                    column[i]=(RectTransform)TerminalUI.Panel("Measured share",track.transform,0,0,1,1,
                        i<2 ? new Color32(127,168,226,255) : new Color32(203,179,130,255)).transform;
                }
                break;
            default:
                Print("Receiver plate","PROBE RX",.055f,.045f,.62f,.13f,47,Paper);
                Print("Carrier meter","CARRIER",.065f,.25f,.5f,.08f,22,Dim);
                trace = TerminalUI.Rect("Receiver trace",face,.065f,.34f,.87f,.28f).gameObject.AddComponent<SurveyScopeTrace>();
                Print("Receiver state","NO CARRIER",.065f,.68f,.60f,.12f,38,Paper);
                Print("Traffic","RX  000 PKT",.065f,.82f,.63f,.08f,24,Dim);
                break;
        }
        Refresh();
    }

    private void BuildManifest(int count)
    {
        if (manifestCells != null)
            foreach (var label in manifestCells) { label.gameObject.SetActive(false); Destroy(label.gameObject); }
        manifestCells = new TMP_Text[count,3];
        float height = Mathf.Min(.105f,.46f / Mathf.Max(1,count));
        for (int i=0; i<count; i++)
        {
            float y=.35f+i*height;
            manifestCells[i,0]=Print("Contact","",.055f,y,.51f,height,31,Paper);
            manifestCells[i,1]=Print("Wave record","",.59f,y,.17f,height,24,Paper);
            manifestCells[i,2]=Print("Comp record","",.78f,y,.19f,height,24,Paper);
        }
    }

    private void Update()
    {
        if (Time.unscaledTime < nextRefresh) return;
        nextRefresh=Time.unscaledTime+.25f;
        Refresh();
    }

    private void Refresh()
    {
        if (!planets || instrument == Instrument.Probe) return;
        if (instrument == Instrument.Composition)
        {
            var target = planets.CurrentPlanet;
            bool filed = target && target.compComplete;
            status.text = target ? ContactName(target) : "";
            detail.text = filed ? "SCAN FILED" : composition.compText.text;
            plot.SetActive(filed);
            if (filed && plottedPlanet != target)
            {
                SetElement(0,target.atmoText1); SetElement(1,target.atmoText2);
                SetElement(2,target.compText1); SetElement(3,target.compText2);
            }
            plottedPlanet = filed ? target : null;
            return;
        }
        if (instrument == Instrument.Telescope)
        {
            var p = planets.CurrentPlanet;
            bool tracking = p && p.gameObject.activeInHierarchy;
            status.text = tracking ? ContactName(p) : "FREE";
            detail.text = tracking ? "Orbital contact acquired." : "Charted contacts only. Acquire new fixes at the wide-field scanner.";
            trace.RefreshReturns();
            return;
        }
        int found=0;
        foreach (var p in planets.planets) if (p && p.gameObject.activeInHierarchy) found++;
        if (manifestCells == null || manifestCells.GetLength(0)!=found) BuildManifest(found);
        status.SetText("SYS {0:00}",planets.currentSystem);
        detail.gameObject.SetActive(found == 0);
        int row=0;
        foreach (var p in planets.planets)
        {
            if (!p || !p.gameObject.activeInHierarchy) continue;
            manifestCells[row,0].text=ContactName(p);
            manifestCells[row,1].text=p.waveformComplete ? "FILED" : "OPEN";
            manifestCells[row,2].text=p.compComplete ? "FILED" : "OPEN";
            row++;
        }
        instruction.text = found == 0 ? "Confirm a contact at the wide-field scanner to open its record." : SurveyGuidance.NextStep(planets);
        if (cryo && cryo.cryoButton && cryo.cryoButton.ShowingRejection) instruction.text = "CRYO LOCKED. " + instruction.text;
    }

    private void SetElement(int i, string reading)
    {
        string value = (reading ?? "").Trim();
        int split = value.IndexOf('%');
        float fraction = 0;
        if (split > 0 && float.TryParse(value.Substring(0,split),System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture,out var percent))
        {
            fraction = Mathf.Clamp01(percent / 100f);
            element[i].text = value.Substring(split+1).Trim() + "  " + value.Substring(0,split+1);
        }
        else element[i].text = value.Length > 0 ? value : "--";
        column[i].anchorMax = new Vector2(fraction,1);
    }

    private static string ContactName(Planet p) =>
        (string.IsNullOrWhiteSpace(p.name) ? p.gameObject.name : p.name).ToUpperInvariant();
}


