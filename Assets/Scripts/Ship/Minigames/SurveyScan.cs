using SilentSuns.Menu;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static SurveyInstrumentPanel;

// Small status display on a field instrument. The clock belongs to its site,
// so leaving, opening the map or returning to a ready sample loses no data.
[DisallowMultipleComponent]
public sealed class SurveyScan : MonoBehaviour
{
    public enum Phase { Idle, Scanning, Ready, Analyzing, Complete }
    public Phase State { get; private set; }
    public string MarkerCountdown => packed ? null : State switch
    {
        Phase.Scanning => Remaining,
        Phase.Ready => "READY",
        _ => null
    };
    private string Remaining => $"00:{Mathf.Max(0,Mathf.CeilToInt(duration-elapsed)):00}";
    private MinigameManager manager;
    private Objective station;
    private PlayerMovement nearby;
    private float duration, elapsed;
    private Canvas face;
    private bool packed;
    private const float GlassWidth=.405f; // 1.3248 m screen, .32 scale, minus bezel
    private Renderer beacon;
    private Transform instrument;
    internal SurveySocket Socket {get;private set;}
    private float glassPattern;
    private float handlingSpace;
    private string Attachment => station switch {
        AirCompMinigame => "Intake", PHAnalysisMinigame => "Reagent",
        FieldWorkstation field => field.RequiredTool, _=>null };
    private TMP_Text prompt;
    private RectTransform fill;
    private string key;
    private int displayed=-1;
    private bool busy => TerminalPause.BlocksGameplayInput || TerminalToolInput.BlocksInput ||
                         TerminalBindings.Listening || TerminalModal.BlocksInput;

    public void Approach(MinigameManager owner,Objective objective,PlayerMovement pilot,float seconds)
    {
        nearby=pilot;
        duration=Mathf.Clamp(seconds,10,20);
        manager=owner;
        if (!station)
        {
            station=objective;
            station.Started+=ResetScan;
            station.Completed+=Finish;
            var rect=new GameObject("Survey timer",typeof(RectTransform),typeof(Canvas)).GetComponent<RectTransform>();
            rect.SetParent(transform,false);
            rect.sizeDelta=new Vector2(520,327);
            rect.localScale=Vector3.one*.0025f;
            face=rect.GetComponent<Canvas>();
            face.renderMode=RenderMode.WorldSpace;
            Plate(rect,"Housing",0,0,520,327,Well);
            Plate(rect,"Header",0,111,484,58,TerminalUI.Blue);
            Plate(rect,"Rule",0,80,484,2,Signal);
            Label(rect,station.Title.ToUpperInvariant(),0,111,470,60,40,Ink,TextAlignmentOptions.Center);
            prompt=Label(rect,"",0,-10,486,150,66,Ink,TextAlignmentOptions.Center);
            prompt.enableAutoSizing=true;
            prompt.fontSizeMin=26;
            prompt.fontSizeMax=66;
            Plate(rect,"Track",0,-116,464,21,Face);
            fill=Plate(rect,"Readout",-232,-116,464,21,Signal).rectTransform;
            fill.pivot=new Vector2(0,.5f);
        }
        var lens=pilot.GetComponentInChildren<Camera>();
        if(!lens) return;
        face.worldCamera=lens;
        packed=false;
        var direction=Vector3.ProjectOnPlane(lens.transform.position-transform.position,Vector3.up);
        if(direction.sqrMagnitude<.001f) direction=-transform.forward;
        instrument=manager.Unpack(this);
        if(instrument)
        {
            beacon=transform.Find("Sphere")?.GetComponent<Renderer>();
            if(beacon) beacon.forceRenderingOff=true;
            // The manager has already grounded the station and its trigger.
            Vector3 ground=transform.position;
            instrument.SetPositionAndRotation(ground+Vector3.up*4.182f*instrument.localScale.y,Quaternion.LookRotation(direction));
            bool ready=SurveyLocker.Prepared(Attachment) || (State!=Phase.Idle && station is not FieldWorkstation);
            Socket=SurveySocket.Deploy(instrument,ready?Attachment:null,true);
            face.transform.rotation=Quaternion.LookRotation(-direction);
            face.transform.localScale=Vector3.one*(GlassWidth/520);
            glassPattern=ShipGlassWear.PatternFor(instrument);
            SurveyGlass.Fit((RectTransform)face.transform,new Vector2(520,327),0,glassPattern);
        }
        else
            face.transform.SetPositionAndRotation(transform.position+Vector3.up*1.19f,Quaternion.LookRotation(-direction));
        var input=TerminalBindings.Controls?.FindActionMap("Player")?.FindAction("Interact");
        bool pad=Gamepad.current!=null && (Keyboard.current==null || Gamepad.current.lastUpdateTime>Keyboard.current.lastUpdateTime);
        key="";
        if(input!=null)
            for(int i=0;i<input.bindings.Count;i++)
                if(TerminalBindings.IsController(input,i)==pad && !string.IsNullOrEmpty(input.bindings[i].effectivePath))
                {
                    key=input.GetBindingDisplayString(i).ToUpperInvariant()+"   ";
                    break;
                }
        Repaint();
    }

    public void Mount(Transform plate)
    {
        var size = plate.GetComponent<MeshFilter>().sharedMesh.bounds.size;
        var width = plate.TransformVector(Vector3.right * size.x).magnitude;
        plate.localScale *= GlassWidth / width;
        // Centre the work area and the oxygen scale together under the glass.
        float height = plate.TransformVector(Vector3.forward * size.z).magnitude;
        var center = face.transform.position + face.transform.up * (height * AirHeight / (2 * WorkHeight));
        plate.SetPositionAndRotation(center,face.transform.rotation*Quaternion.Euler(-90,0,0));
    }

    internal void FitLens(RectTransform panel)
    {
        if(instrument)SurveyGlass.Fit(panel,new Vector2(PanelWidth,WorkHeight+AirHeight),-AirHeight*.5f,
            glassPattern,station is PHAnalysisMinigame);
    }

    public void Frame(Camera camera,Renderer plate)
    {
        float tangent=Mathf.Tan(camera.fieldOfView*.5f*Mathf.Deg2Rad);
        float height=plate.transform.TransformVector(Vector3.forward*plate.localBounds.size.z).magnitude;
        if(station is FieldWorkstation && Socket)
        {
            var aim=face.transform.position+face.transform.right*.237f-face.transform.up*.015f;
            float distance=Mathf.Max(.51f,Mathf.Max(1.145f/camera.aspect,.613f)/(2*tangent));
            // Hold the extra room between releasing and fitting instead of
            // cutting to the close camera for a single frame.
            handlingSpace=Mathf.MoveTowards(handlingSpace,Socket.Clearance,Time.deltaTime*3.2f);
            float space=GamePreferences.ReducedMotion?1:Mathf.SmoothStep(0,1,handlingSpace);
            distance+=.21f*space;
            aim+=face.transform.right*(.127f*space);
            camera.transform.SetPositionAndRotation(aim-face.transform.forward*distance,face.transform.rotation);
            return;
        }
        if (station is StorageMinigame || station is FieldWorkstation)
        {
            // Fit the entire instrument including suit air. Leave the chin display clear.
            float fullHeight = height * (WorkHeight + AirHeight) / WorkHeight;
            float span = Mathf.Max(GlassWidth / (.85f * camera.aspect), fullHeight / .765f);
            Vector3 focus = face.transform.position - face.transform.up * (.032f * span);
            camera.transform.SetPositionAndRotation(focus - face.transform.forward * (span / (2 * tangent)), face.transform.rotation);
            return;
        }
        float depth=Mathf.Max(GlassWidth/camera.aspect,height)/(.70f*2*tangent);
        depth=Mathf.Max(depth,camera.nearClipPlane+.035f);
        camera.transform.SetPositionAndRotation(face.transform.position-face.transform.forward*depth,face.transform.rotation);
    }

    public void Stow()
    {
        packed=true;
        Socket=null;
        instrument=null;
        face.enabled=false;
        if(beacon) beacon.forceRenderingOff=station.IsComplete;
        manager.Pack(this);
    }

    public void Depart()
    {
        nearby=null;
        if(State==Phase.Complete || State==Phase.Idle) Stow();
        else Repaint();
    }
    public void Analyze() { State=Phase.Analyzing; Repaint(); }
    public void LeaveAnalysis() { State=station.IsComplete ? Phase.Complete : Phase.Ready; Repaint(); }
    private void Finish(Objective _) { State=Phase.Complete; if(!nearby) Stow(); else Repaint(); }
    private void ResetScan(Objective _) { elapsed=0; State=Phase.Idle; Repaint(); }

    private void Update()
    {
        if(!station || !station.IsRunning || TerminalPause.BlocksGameplayInput) return;
        if(State==Phase.Scanning)
        {
            if(packed) return;
            elapsed+=Time.deltaTime;
            if(elapsed>=duration)
            {
                State=Phase.Ready;
                if(nearby) SurveyFeedback.Tone(this,"right");
                Repaint();
            }
            else
            {
                fill.localScale=new Vector3(elapsed/duration,1,1);
                int seconds=Mathf.CeilToInt(duration-elapsed);
                if(displayed!=seconds) { displayed=seconds; prompt.text=ScanTime(); }
            }
            return;
        }
        if (!nearby || nearby.inMinigame || busy || !InputHandler.instance || !InputHandler.instance.interactPressed) return;
        if(State==Phase.Ready) manager.StartMinigame((IMinigame)station);
        else if(State==Phase.Idle)
        {
            elapsed=0; displayed=-1; State=Phase.Scanning;
            if(Socket && Socket.Tool==null && station is not FieldWorkstation && Attachment!=null)Socket.Swap(Attachment);
            SurveyFeedback.Tone(this,"cal");
            Repaint();
        }
    }

    private string ScanTime() =>
        (station is FieldWorkstation ? "CALIBRATING" : station is StorageMinigame ? "SCANNING" : "SAMPLING") + "\n" + Remaining;

    private void Repaint()
    {
        if(instrument)
            face.transform.position=instrument.TransformPoint(0,.09622f,State==Phase.Idle ? .79f : .578f);
        face.enabled=!packed && State!=Phase.Analyzing && !(nearby && nearby.inMinigame) &&
            (State==Phase.Scanning || State==Phase.Ready || nearby);
        prompt.color=State==Phase.Ready || State==Phase.Complete ? Signal : Ink;
        prompt.text=State switch
        {
            Phase.Idle => key+"DEPLOY",
            Phase.Scanning => ScanTime(),
            Phase.Ready => nearby ? "READY\n"+key+(station is StorageMinigame ? "SORT" : station is FieldWorkstation ? "CONNECT" : "ANALYZE") : station is FieldWorkstation ? "READY" : "SAMPLE READY",
            Phase.Complete => station is StorageMinigame ? "SAMPLES STORED" : "READING FILED",
            _ => ""
        };
        fill.localScale=new Vector3(State==Phase.Idle ? 0 : State==Phase.Scanning ? elapsed/duration : 1,1,1);
    }

    private void OnDestroy()
    {
        if(manager) manager.Pack(this);
        if(!station) return;
        station.Started-=ResetScan;
        station.Completed-=Finish;
    }
}
