using SilentSuns.Menu;
using TMPro;
using UnityEngine.UI;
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
    private TMP_Text systemLabel, planetName, access, accessLabel, pauseHint;
    private RawImage globe;
    private Material planetMaterial;
    private Planet illustrated;
    private float imageHeight;
    private Transform selectedRow;
    private static readonly Color Cyan = new Color32(125,222,222,255);
    private static readonly Color Gold = new Color32(245,205,122,255);
    private static readonly Color Navy = new Color32(8,13,73,255);
    private CryoStation cryo;
    private CompScanner composition;
    private GameObject plot;
    private readonly TMP_Text[] element = new TMP_Text[6];
    private readonly RectTransform[] column = new RectTransform[6];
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

    internal static RectTransform CreateDisplay(Camera camera)
    {
        var canvas = new GameObject("Instrument readout", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
        canvas.transform.SetParent(camera.transform, false);
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.gameObject.layer = LayerMask.NameToLayer("2DScreen");
        canvas.worldCamera = camera;
        var rect = (RectTransform)canvas.transform;
        rect.sizeDelta = new Vector2(640, 480);
        float distance = camera.nearClipPlane + .5f;
        float h = camera.orthographic ? 2 * camera.orthographicSize : 2 * distance * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * .5f);
        rect.localPosition = Vector3.forward * distance;
        rect.localScale = new Vector3(h * camera.aspect / 640, h / 480, 1);
        return rect;
    }

    private void Start()
    {
        var camera = GetComponent<Camera>();
        var rect = CreateDisplay(camera);
        face = TerminalUI.Panel("Glass", rect, 0, 0, 1, 1, new Color32(14,21,67,255)).transform;
        switch (instrument)
        {
            case Instrument.Catalog:
                foreach (var station in FindObjectsByType<CryoStation>(FindObjectsSortMode.None))
                    if (station.planetManager == planets) { cryo = station; break; }
                BuildInstrument("SURVEY LOG", .035f,.215f,.48f);
                planetName = Print("Local name","",.035f,.707f,.36f,.084f,30,Paper);
                planetName.alignment = TextAlignmentOptions.Center;
                Print("Contact heading","CONTACT",.43f,.197f,.26f,.06f,23,Dim);
                Print("Wave heading","WAVE",.70f,.197f,.13f,.06f,23,Dim);
                Print("Comp heading","COMP",.83f,.197f,.13f,.06f,23,Dim);
                TerminalUI.Panel("Register rule",face,.43f,.282f,.53f,.003f,Dim);
                selectedRow = TerminalUI.Panel("In orbit",face,.414f,.3f,.55f,.09f,new Color32(24,49,114,255)).transform;
                detail = Print("Empty register","NO CONTACTS ENTERED",.43f,.34f,.55f,.09f,24,Paper);
                status = Print("Survey state","",.43f,.63f,.55f,.08f,24,Gold);
                access = Print("Lander state","",.43f,.72f,.55f,.07f,22,Cyan);
                TerminalUI.Panel("Command strip",face,.035f,.837f,.93f,.11f,Paper);
                instruction = Print("Register footer","",.053f,.837f,.89f,.11f,24,Navy);
                break;
            case Instrument.Telescope:
                BuildInstrument("TELESCOPE",.034f,.187f,.754f);
                pauseHint = Print("Operator keys","ESC / MENU    PAUSE",.622f,.85f,.34f,.082f,23,Paper);
                pauseHint.alpha = 0;
                trace = TerminalUI.Rect("Finder graticule",face,.035f,.16f,.57f,.76f).gameObject.AddComponent<SurveyScopeTrace>();
                trace.ConfigureFinder(planets, FindFirstObjectByType<NavScreen>());
                title = Print("Tracking plate","",.622f,.279f,.35f,.08f,24,Cyan);
                status = Print("Tracking","",.622f,.37f,.36f,.10f,31,Paper);
                planetName = Print("Local name","",.622f,.475f,.36f,.08f,27,Paper);
                TerminalUI.Panel("Rule",face,.622f,.596f,.311f,.004f,Dim);
                accessLabel = Print("Access","",.622f,.652f,.36f,.072f,22,Dim);
                access = Print("Availability","",.622f,.733f,.36f,.084f,25,Gold);
                break;
            case Instrument.Composition:
                Print("Analyzer plate","Composition",.045f,.035f,.56f,.11f,47,Paper);
                status = Print("Sample ID","",.61f,.067f,.34f,.07f,24,Dim);
                status.alignment = TextAlignmentOptions.MidlineRight;
                TerminalUI.Panel("Rule",face,.05f,.165f,.90f,.004f,Dim);
                detail = Print("Analyzer state","",.055f,.19f,.88f,.13f,32,Paper);
                detail.textWrappingMode = TextWrappingModes.Normal;
                plot = TerminalUI.Rect("Abundance plot",face,.055f,.34f,.88f,.59f).gameObject;
                for (int i = 0; i < element.Length; i++)
                {
                    float top = i < 3 ? 0 : .52f;
                    if (i % 3 == 0)
                        TerminalUI.Text("Sample medium",plot.transform,i==0?"ATMOSPHERE":"SURFACE",0,top,.96f,.105f,21).color=Dim;
                    element[i]=TerminalUI.Text("Element and fraction",plot.transform,"",0,0,.33f,.12f,24);
                    var track=TerminalUI.Panel("Full scale",plot.transform,.33f,0,.66f,.067f,new Color32(39,52,93,255));
                    column[i]=(RectTransform)TerminalUI.Panel("Measured share",track.transform,0,0,1,1,
                        i<3 ? new Color32(127,168,226,255) : new Color32(203,179,130,255)).transform;
                }
                break;
            default:
                Print("Receiver plate","PROBE RX",.055f,.045f,.62f,.13f,47,Paper);
                title=Print("Carrier meter","",.065f,.19f,.87f,.08f,29,Cyan);
                trace = TerminalUI.Rect("Receiver trace",face,.065f,.295f,.87f,.22f).gameObject.AddComponent<SurveyScopeTrace>();
                status=Print("Receiver state","",.065f,.525f,.88f,.32f,27,Paper);
                if(!planets)planets=FindFirstObjectByType<PlanetManager>();
                composition=FindFirstObjectByType<CompScanner>();
                instruction=Print("Traffic","",.065f,.86f,.91f,.08f,23,Gold);
                break;
        }
        Refresh();
    }

    private void BuildInstrument(string heading, float x, float y, float size)
    {
        face.GetComponent<Image>().color = Navy;
        TerminalUI.Panel("Nameplate",face,.035f,.045f,.93f,.102f,Paper);
        Print("Instrument",heading,.058f,.045f,.46f,.102f,34,Navy);
        systemLabel = Print("System","",.51f,.045f,.43f,.102f,23,Navy);
        systemLabel.alignment = TextAlignmentOptions.MidlineRight;
        globe = TerminalUI.Rect("Orbital image",face,x,y,size*.75f,size).gameObject.AddComponent<RawImage>();
        imageHeight = size;
        globe.raycastTarget = false;
        planetMaterial = new Material(Resources.Load<Shader>("ArcadiaSky"));
        planetMaterial.SetFloat("_PlanetOnly",1);
        globe.material = planetMaterial;
        // Sample the same 210 pixel globe region used by the final survey archive.
        globe.uvRect = new Rect(45f/640,90f/360,210f/640,210f/360);
        globe.enabled = false;
    }

    private void OnDestroy()
    {
        if (planetMaterial) Destroy(planetMaterial);
    }

    private void ShowPlanet(Planet target)
    {
        bool telescope = instrument == Instrument.Telescope;
        float revealed = !target ? 0f : target.imageComplete ? 1f : telescope ? planets.ImageProgress : 0f;
        globe.enabled = revealed > 0;
        if (telescope)
        {
            // Uncover rows of the same orbital image, keeping the disc at its full scale.
            var rect = globe.rectTransform;
            rect.anchorMin = new Vector2(rect.anchorMin.x, rect.anchorMax.y - imageHeight * revealed);
            globe.uvRect = new Rect(45f/640, (90f + 210f*(1f-revealed))/360, 210f/640, 210f*revealed/360);
        }
        planetName.text = !target ? "" : target.imageComplete ? SurveyReceiptData.DisplayName(target) :
            telescope ? "" : "IMAGE PENDING";
        // The catalog must not even bind unfiled planet art.
        if (!telescope && revealed == 0) target = null;
        if (illustrated == target) return;
        illustrated = target;
        if (!target) return;
        SurveyReceipt.SetPlanetArt(planetMaterial, new SurveyReceipt.Contact {
            Name = SurveyReceiptData.ContactName(target), SystemNumber = planets.currentSystem,
            AcidSprings = target.IsAcidSprings
        });
    }

    private static float RowHeight(int count) => Mathf.Min(.101f,.31f / Mathf.Max(1,count));

    private void BuildManifest(int count)
    {
        if (manifestCells != null)
            foreach (var label in manifestCells) { label.gameObject.SetActive(false); Destroy(label.gameObject); }
        manifestCells = new TMP_Text[count,3];
        float height = RowHeight(count);
        for (int i=0; i<count; i++)
        {
            float y=.30f+i*height;
            manifestCells[i,0]=Print("Contact","",.426f,y,.26f,height,22,Paper);
            manifestCells[i,1]=Print("Wave record","",.70f,y,.127f,height,22,Cyan);
            manifestCells[i,2]=Print("Comp record","",.83f,y,.133f,height,22,Cyan);
        }
    }

    private void Update()
    {
        if (planetMaterial && globe.enabled)
            planetMaterial.SetFloat("_Seconds", GamePreferences.ReducedMotion ? 3.5f : Time.time);
        if (Time.unscaledTime < nextRefresh) return;
        nextRefresh=Time.unscaledTime+(instrument==Instrument.Composition || instrument==Instrument.Telescope ? .04f : .20f);
        Refresh();
    }

    private void Refresh()
    {
        if (!planets)return;
        var current = SurveyGuidance.Orbit(planets);
        if (instrument == Instrument.Probe)
        {
            ShowProbe(current);
            return;
        }
        if (instrument == Instrument.Composition)
        {
            var target = current;
            bool filed = target && target.compComplete;
            status.text = target ? ContactName(target) : "";
            detail.text = !target ? "ENTER ORBIT" : filed ? "SCAN FILED" : composition.compText.text;
            plot.SetActive(filed || (target&&composition.ActiveProgress>0));
            if(!filed && target && composition.ActiveProgress>0){
               SetMedium(0,target.Atmosphere);SetMedium(3,target.Surface);
               for(int i=0;i<column.Length;i++){
                  var a=column[i].anchorMax;
                  float u=Mathf.Clamp01(composition.ActiveProgress*4-i*.58f);
                  column[i].anchorMax=new Vector2(a.x*Mathf.SmoothStep(0,1,u),1);
                  if(u<1 && element[i].text.Contains("  "))element[i].text=element[i].text.Split("  ")[0]+"  ...";
               }
            }
            if (filed && plottedPlanet != target)
            {
                SetMedium(0, target.Atmosphere);
                SetMedium(3, target.Surface);
            }
            plottedPlanet = filed ? target : null;
            return;
        }
        systemLabel.text = SurveyGuidance.SystemLabel(planets);
        if (instrument == Instrument.Telescope)
        {
            pauseHint.alpha = !current && TerminalShipIntro.HintVisible ? TerminalShipIntro.HintOpacity : 0;
            ShowPlanet(current);
            trace.gameObject.SetActive(!current);
            if (!current) trace.RefreshReturns();
            title.text = !current ? "FINDER" : current.imageComplete ? "IMAGE FILED" :
                $"IMAGING  {Mathf.FloorToInt(planets.ImageProgress * 100)}%";
            status.text = current ? ContactName(current) : "FREE";
            if (current && !current.imageComplete) planetName.text = "HOLD ORBIT";
            accessLabel.text = current ? "SURFACE ACCESS" : "CHARTED CONTACTS";
            access.text = !current ? "USE NAV" : SurveyGuidance.MissingScan(current) != null ? "SCANS REQUIRED" :
                !current.isLandable ? "ORBIT ONLY" :
                planets.currentSystemLanderComplete ? "SURVEY FILED" : SurveyGuidance.GearDamaged ? "GEAR FAULT" :
                current.landingReady ? "LANDER READY" : "STANDBY";
            return;
        }

        int found = 0;
        Planet focus = current;
        foreach (var p in planets.planets)
            if (p && p.gameObject.activeInHierarchy)
            {
                if (!focus) focus = p;
                found++;
            }
        ShowPlanet(focus);
        if (manifestCells == null || manifestCells.GetLength(0)!=found) BuildManifest(found);
        detail.gameObject.SetActive(found == 0);
        selectedRow.gameObject.SetActive(focus != null);
        int row=0;
        foreach (var p in planets.planets)
        {
            if (!p || !p.gameObject.activeInHierarchy) continue;
            if (p == focus)
            {
                var rect = (RectTransform)selectedRow;
                float height = RowHeight(found), top = .30f + row*height;
                rect.anchorMin = new Vector2(.414f,1-top-height);
                rect.anchorMax = new Vector2(.964f,1-top);
            }
            manifestCells[row,0].text=(p==focus ? "> " : "") + ContactName(p);
            manifestCells[row,1].text=p.waveformComplete ? "FILED" : "OPEN";
            manifestCells[row,2].text=p.compComplete ? "FILED" : "OPEN";
            row++;
        }
        bool ready = SurveyGuidance.SystemComplete(planets);
        bool surfaceDue = focus && focus.isLandable && !planets.currentSystemLanderComplete;
        status.text = !focus ? "" : ready ? "SURVEY COMPLETE" : SurveyGuidance.MissingScan(focus) != null ?
            "ORBITAL SCANS DUE" : surfaceDue ? "SURFACE TESTS DUE" : "ORBITAL SCANS FILED";
        access.text = ready ? (SurveyGuidance.HasCryoCharge ? "CRYO READY" : "NO CRYO CHARGE") : surfaceDue && focus == current && current.landingReady ?
            (SurveyGuidance.GearDamaged ? "GEAR FAULT" : "LANDER READY") : "";
        string next = SurveyGuidance.NextStep(planets);
        if (next == "DEPLOY LANDER") next += " AT " + SurveyReceiptData.DisplayName(current);
        instruction.text = (cryo && cryo.cryoButton && cryo.cryoButton.ShowingRejection ? "CRYO LOCKED   >  " : "NEXT   >  ") + next;
    }

    private void ShowProbe(Planet target)
    {
        trace.Carrier = target;
        if (!target)
        {
            title.text = "NO CARRIER";
            status.text = "";
            instruction.text = "Enter orbit to receive telemetry.";
            return;
        }

        string id = ContactName(target);
        string alias = SurveyReceiptData.DisplayName(target);
        title.text = target.imageComplete && alias != id ? id + "  /  " + alias : id;
        string wave = target.waveformComplete ? "FILED" : "OPEN";
        string sample = target.compComplete ? "FILED" :
            composition && composition.ActiveProgress > 0 ? "SCANNING" : "OPEN";
        string site = "STANDBY";
        if (SurveyGuidance.MissingScan(target) != null)
            instruction.text = !target.waveformComplete ? "Isolate the waveform." :
                !target.compComplete ? "Run the composition scan." : "Hold orbit for telescope.";
        else if (!target.isLandable)
        {
            site = "ORBIT ONLY";
            instruction.text = "Orbital survey filed.";
        }
        else if (planets.currentSystemLanderComplete)
        {
            site = "FILED";
            instruction.text = "Surface survey filed.";
        }
        else if (SurveyGuidance.GearDamaged)
        {
            site = "LOCKED";
            instruction.text = "Repair landing gear.";
        }
        else if (target.landingReady)
        {
            site = "READY";
            instruction.text = "Site confirmed. Deploy lander.";
        }
        else instruction.text = "Awaiting landing clearance.";
        status.text = $"WAVEFORM .......... {wave}\nCOMPOSITION ....... {sample}\nLANDING SITE ...... {site}";
    }

    private void SetMedium(int first, string readings)
    {
        var lines = readings.Split('\n');
        float pitch = lines.Length > 2 ? .125f : .185f;
        for (int row = 0; row < 3; row++)
        {
            int i = first + row;
            var label = element[i].rectTransform;
            var track = (RectTransform)column[i].parent;
            label.gameObject.SetActive(row < lines.Length);
            track.gameObject.SetActive(row < lines.Length);
            if (row >= lines.Length) continue;
            float top = (first == 0 ? 0 : .52f) + .11f + row * pitch;
            label.anchorMin = new Vector2(0, 1 - top - .12f);
            label.anchorMax = new Vector2(.33f, 1 - top);
            track.anchorMin = new Vector2(.33f, 1 - top - .094f);
            track.anchorMax = new Vector2(.99f, 1 - top - .027f);
            SetElement(i, lines[row]);
        }
    }

    internal static bool ParseReading(string reading, out string value, out string symbol, out float share)
    {
        value = (reading ?? "").Trim();
        int split = value.IndexOf('%');
        symbol = split < 0 ? value : value.Substring(split+1).Trim();
        share = 0;
        if (split <= 0 || !float.TryParse(value.Substring(0, split), System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out float percent)) return false;
        share = Mathf.Clamp01(percent / 100f);
        return true;
    }

    private void SetElement(int i, string reading)
    {
        bool numeric = ParseReading(reading, out string value, out string symbol, out float fraction);
        column[i].parent.gameObject.SetActive(numeric);
        element[i].rectTransform.anchorMax = new Vector2(numeric ? .33f : .99f, element[i].rectTransform.anchorMax.y);
        if (numeric)
        {
            element[i].text = symbol + "  " + value.Substring(0,value.IndexOf('%')+1);
        }
        else element[i].text = value.Length > 0 ? value : "--";
        column[i].anchorMax = new Vector2(fraction,1);
    }

    private static string ContactName(Planet p) =>
        SurveyReceiptData.ContactName(p).ToUpperInvariant();
}


