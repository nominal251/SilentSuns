using System.Collections;
using SilentSuns.Menu;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static SurveyInstrumentPanel;
using Key = UnityEngine.UI.Button;

public sealed class FieldWorkstation : Objective, IMinigame
{
    internal enum Job { Spring, Slide, Plant }
    internal Job mode;
    private Job mission;
    private MinigameManager manager;
    private PlayerMovement player;
    private GeyserDamageZone vent;
    private Vector3 waterLine;
    private float depth;
    internal float ProbeDepth => depth;
    private Light relay;
    private GameObject plate;
    private TMP_Text nameplate, reading, message, hint;
    private readonly TMP_Text[] labels=new TMP_Text[4];
    private readonly Key[] keys=new Key[4];
    private FieldTrace plot;
    private LineRenderer tether;
    private SurveySocket socket;
    private Key fit;
    private TMP_Text instruction;
    private bool waitingForSlide;
    internal string RequiredTool => mission switch {Job.Spring=>"Winch", Job.Slide=>"Optics", _=>"Recorder"};
    internal bool Ready => !socket || (!socket.Busy && socket.Tool==RequiredTool);
    internal bool Releasing => socket && socket.Tool!=null && socket.Tool!=RequiredTool;
    private Material finish;
    private bool playing, filed;
    private float noteUntil;
    private int lastValue;
    private string note;
    internal int setting, zoom, stage, left, right, middle;
    internal float value, stable;
    public bool Hazard => vent && (vent.BuildingPressure || vent.Venting);
    public override string Title => mission==Job.Plant ? "Geothermal plant" : mission==Job.Slide ? "Water sample" : "Spring temperature";
    public override string GetProgressText() => IsComplete ? "Reading filed" : Title;

    protected override void OnObjectiveReset()
    {
        if (playing) manager.EndIfActive(this);
        if (mission == Job.Slide) mission = Job.Spring;
        if (relay) relay.enabled = false;
    }

    public static void Install(MinigameManager parent)
    {
        var scene=parent.gameObject.scene;
        ObjectiveSystem objectives=null;
        Transform ruins=null;
        GeyserDamageZone geyser=null;
        float best=float.MaxValue;
        foreach(var root in scene.GetRootGameObjects())
        {
            if(!objectives) objectives=root.GetComponentInChildren<ObjectiveSystem>();
            foreach(var t in root.GetComponentsInChildren<Transform>())
                if(t.name=="power plant") ruins=t;
            foreach(var source in root.GetComponentsInChildren<GeyserDamageZone>())
            {
                float d=(source.transform.position-new Vector3(-263,5,-35)).sqrMagnitude;
                if(d<best) {best=d; geyser=source;}
            }
        }
        if(!objectives || parent.GetComponentInChildren<FieldWorkstation>()) return;
        FieldWorkstation Place(Job id,Vector3 at)
        {
            var instrument=new GameObject(id==Job.Plant?"Plant switchboard":"Spring sampler");
            instrument.transform.SetParent(parent.transform,false);
            instrument.transform.position=at;
            var trigger=instrument.AddComponent<BoxCollider>();
            trigger.size=new Vector3(4.6f,4,4.6f);
            trigger.center=Vector3.up;
            trigger.isTrigger=true;
            var site=instrument.AddComponent<FieldWorkstation>();
            site.manager=parent;
            site.mode=site.mission=id;
            if(id==Job.Spring) site.vent=geyser;
            objectives.Register(site);
            return site;
        }
        if(geyser)
        {
            // The vent and water are separate. The cable runs over the rim and
            // the probe lowers through the surface used for acid exposure.
            var source=geyser.transform.position;
            Collider pool=null;
            float distance=35;
            foreach(var root in scene.GetRootGameObjects())
                foreach(var water in root.GetComponentsInChildren<WaterPoolDamageZone>())
                {
                    var shape=water.GetComponent<Collider>();
                    if(!shape || !shape.name.StartsWith("springwater"))continue;
                    float d=Vector3.Distance(source,shape.bounds.center);
                    if(d<distance){pool=shape;distance=d;}
                }
            if(pool)
            {
                var inlet=Vector3.Lerp(pool.ClosestPoint(source),pool.bounds.center,.27f);
                if(pool.Raycast(new Ray(inlet+Vector3.up*20,Vector3.down),out var hit,40))
                    Place(Job.Spring,source+Vector3.left*5).waterLine=hit.point;
            }
        }
        if(ruins)
        {
            var board=Place(Job.Plant,ruins.TransformPoint(-9.7f,0,34));
            var lamp=new GameObject("Recorder supply").AddComponent<Light>();
            lamp.transform.SetParent(ruins,false);
            lamp.transform.localPosition=new Vector3(-9.7f,-5.2f,30.4f);
            lamp.range=5;
            lamp.color=Signal;
            lamp.intensity=3;
            lamp.enabled=false;
            board.relay=lamp;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if(other.name!="Player Body" || !IsRunning) return;
        player=other.GetComponentInParent<PlayerMovement>();
        if(player) manager.EnterSite(this,other);
    }
    private void OnTriggerExit(Collider other)
    {
        if(other.name=="Player Body" && player) manager.ExitSite(this);
    }

    public void StartMinigame()
    {
        if (!player || !IsRunning || playing) return;
        var cam=player.GetComponentInChildren<Camera>();
        if(!cam) return;
        playing=true;
        player.SetInstrumentFocus(true);
        Cursor.lockState=CursorLockMode.Confined;
        Cursor.visible=true;
        if (!plate)
        {
            plate=GameObject.CreatePrimitive(PrimitiveType.Plane);
            plate.name="Field terminal";
            plate.GetComponent<Collider>().enabled=false;
            plate.transform.SetParent(transform,false);
            plate.transform.localScale=new Vector3(.09f,1,.044f);
            finish=new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            plate.GetComponent<Renderer>().sharedMaterial=finish;
        }
        plate.SetActive(true);
        socket=GetComponent<SurveyScan>()?.Socket;
        if(socket)socket.AtControls=true;
        manager.FrameBoard(cam.gameObject,transform,this,plate);
        if(!plot) Build(cam);
        ResetPanel(mission);
        SetControls();
    }

    private void Build(Camera cam)
    {
        var rect=Mount(plate,cam);
        GetComponent<SurveyScan>()?.FitLens(rect);
        var bg=Plate(rect,"Backing",0,0,900,440,Well);
        bg.transform.SetAsFirstSibling();
        Plate(rect,"Title band",0,175,830,49,TerminalUI.Blue);
        nameplate=Label(rect,"", -116,175,570,47,41,Ink);
        Plate(rect,"Header rule",0,143,830,2,Signal);
        LeaveKey(rect,342,175,()=>manager.EndIfActive(this));
        Plate(rect,"Scope rim",-168,14,496,249,Face);
        var tube=Plate(rect,"Trace", -168,14,492,245,new Color32(4,8,38,255));
        var go=new GameObject("Instrument plot",typeof(RectTransform));
        Place(go.GetComponent<RectTransform>(),tube.transform,0,0,492,245);
        plot=go.AddComponent<FieldTrace>(); plot.station=this; plot.raycastTarget=false;
        reading=Label(rect,"",253,86,320,77,53,Signal,TextAlignmentOptions.Center);
        Plate(rect,"Rule",255,43,306,2,Face);
        hint=Label(rect,"",254,0,323,81,34,Ink,TextAlignmentOptions.Center);
        message=Label(rect,"",254,-76,322,55,32,Amber,TextAlignmentOptions.Center);
        fit=Plate(rect,"Tool catch",0,0,1,1,Face).gameObject.AddComponent<Key>();
        fit.GetComponent<Image>().raycastTarget=true;
        fit.onClick.AddListener(Latch);
        instruction=StyleKey(fit,rect,0,-165,810,55,"",Amber);
        instruction.fontSize=36;
        for(int i=0;i<keys.Length;i++)
        {
            int k=i;
            var face=Plate(rect,"Switch "+i,0,0,1,1,Face);
            face.raycastTarget=true;
            keys[i]=face.gameObject.AddComponent<Key>();
            labels[i]=StyleKey(keys[i],rect,-311+i*207,-165,197,55,"",Signal);
            labels[i].fontSize=32;
            keys[i].onClick.AddListener(()=>Press(k));
        }
    }

    private void ResetPanel(Job next)
    {
        mode=next;
        depth=0;
        noteUntil=stable=value=0;
        lastValue=-1;
        stage=left=middle=right=setting=zoom=0;
        if(mode==Job.Plant){ left=1; right=1; if(relay)relay.enabled=false; }
        if(mode==Job.Slide) setting=2;
        SetProbe(mode==Job.Spring && Ready);
        nameplate.text=mode switch { Job.Spring=>"SPRING TEMPERATURE", Job.Slide=>"WATER SAMPLE", _=>"GEOTHERMAL PLANT" };
        switch(mode)
        {
            case Job.Spring: Keys("LOWER","RAISE","RETRACT","SAMPLE");break;
            case Job.Slide: Keys("FOCUS -","FOCUS +","LENS","IDENTIFY");break;
            case Job.Plant: Keys("LINK 1","LINK 2","LINK 3","POWER");break;
        }
        keys[0].Select();
        Refresh();
    }
    private void Keys(string a,string b,string c,string d)
    {
        labels[0].text=a; labels[1].text=b; labels[2].text=c; labels[3].text=d;
        for(int i=0;i<4;i++)keys[i].gameObject.SetActive(labels[i].text.Length!=0);
        if(a=="")keys[3].Select();
    }
    private void Alert(string text)
    {
        note=text; noteUntil=Time.time+1.25f;
        SurveyFeedback.Tone(this,"wrong");
    }
    private bool CanOperate => playing && !filed && !TerminalPause.BlocksGameplayInput && !TerminalToolInput.BlocksInput;
    string Control(int k)
    {
        if(mode==Job.Spring)return k switch {0=>"Lower",1=>"Raise",2=>"Retract",_=>"Collect"};
        if(mode==Job.Plant)return k==3 ? (stage==0?"Power":"Read") : "Link"+k;
        if(stage==1 || k==3)return "Key"+k;
        return k==2?"Lens":"Focus";
    }
    private void Press(int k)
    {
        if(!CanOperate || !Ready)return;
        if(socket)socket.SelectControl(Control(k),k);
        else Contact(k);
    }
    internal void Contact(int k)
    {
        if(!CanOperate || !Ready) return;
        noteUntil=0;
        SurveyFeedback.Tone(this,"cal",.92f+k*.055f);
        switch(mode)
        {
            case Job.Spring:
                if(k==3)
                {
                    if(stable<1 || Hazard || setting!=3){Alert("WAIT FOR STEADY");break;}
                    mission=Job.Slide;
                    ResetPanel(mission);
                    SetControls();
                }
                else {setting=Mathf.Clamp(setting+(k==0?1:k==1?-1:-setting),0,4);stable=0;}
                break;
            case Job.Slide:
                if(stage==1)
                {
                    if(k==1) Finish("RODS   /   MOTILE");
                    else if(k==3){stage=0;Keys("FOCUS -","FOCUS +","LENS","IDENTIFY");}
                    else Alert("CHECK SHAPE");
                }
                else if(k<2)setting=Mathf.Clamp(setting+(k==1?1:-1),0,10);
                else if(k==2)zoom=(zoom+1)%3;
                else if(setting==7 && zoom==2){stage=1;Keys("SPHERES","RODS","SPIRALS","BACK");}
                else Alert(zoom!=2?"USE HIGH POWER":"ADJUST FOCUS");
                break;
            case Job.Plant:
                if(stage==2){if(k==3) Finish("LOG COPIED");break;}
                if(stage==1)
                {
                    if(k==3){stage=2;Keys("","","","COPY LOG");}
                    break;
                }
                if(k==0){left^=1;middle^=1;}
                else if(k==1)middle^=1;
                else if(k==2){right^=1;middle^=1;}
                else if(left==0 && middle==1 && right==0)
                {
                    stage=1; if(relay)relay.enabled=true;
                    Keys("","","","READ LOG"); SurveyFeedback.Tone(this,"lock");
                }
                else Alert("OPEN CIRCUIT");
                break;
        }
        Refresh();
    }

    private void SetControls()
    {
        waitingForSlide=socket && socket.Busy;
        fit.gameObject.SetActive(!Ready);
        if(Ready) return;
        foreach(var key in keys)key.gameObject.SetActive(false);
        var id=socket.Tool??RequiredTool;
        string label=id=="Winch"?"PROBE":id=="Optics"?"MICROSCOPE":"RECORDER";
        instruction.text=socket.Busy?"PLEASE WAIT":(socket.Tool==null?"FIT ":"RELEASE ")+label+"   >";
        fit.Select();
    }
    private void Latch()
    {
        if(!CanOperate || !socket || socket.Busy || socket.Operating)return;
        SetProbe(false);
        bool exchange=Releasing && SurveyLocker.Prepared(RequiredTool);
        socket.Swap(socket.Tool==null?RequiredTool:null);
        if(exchange) StartCoroutine(FitPackedTool(socket,RequiredTool));
        SetControls();
    }
    private IEnumerator FitPackedTool(SurveySocket rail,string id)
    {
        while(rail && rail.Busy) yield return null;
        if(!playing || !rail || rail!=socket || rail.Tool!=null || id!=RequiredTool)yield break;
        rail.Swap(id);
        SetControls();
    }
    public void ControlRay(Ray ray,bool reverse)
    {
        if(!CanOperate || !socket || socket.Busy)return;
        var part=socket.Hit(ray);
        if(part=="Latch"){Latch();return;}
        int k=ActionFor(part,reverse);
        if(k>=0 && Ready)Press(k);
    }
    int ActionFor(string part,bool reverse)
    {
        return part switch {
            "Reel" => reverse?1:0, "Focus"=>reverse?0:1, "Turret" or "Lens"=>2,
            "Lower" or "Link0"=>0, "Raise" or "Link1"=>1, "Retract" or "Link2"=>2,
            "Collect"=>3,"Power" when stage==0=>3,"Read" when stage>0=>3,
            "Key0" when stage==1=>0,"Key1" when stage==1=>1,"Key2" when stage==1=>2,
            "Key3"=>3,_=>-1};
    }
    private void Update()
    {
        if(!playing || TerminalPause.BlocksGameplayInput || TerminalToolInput.BlocksInput)return;
        if(socket){
            var mouse=Mouse.current;
            string hover=null;
            if(!filed && !socket.Busy && mouse!=null){
                var ray=Camera.main.ScreenPointToRay(mouse.position.ReadValue());
                if(mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)
                    ControlRay(ray,mouse.rightButton.wasPressedThisFrame);
                if(Ready && (Gamepad.current==null || mouse.lastUpdateTime>=Gamepad.current.lastUpdateTime)){
                    int k=ActionFor(socket.Hit(ray),mouse.rightButton.isPressed);
                    if(k>=0)hover=Control(k);
                }
            }
            socket.Hover(hover);
            Cursor.visible=hover==null && !socket.Busy && !socket.Operating;
            socket.AnimateControl(this);
        }
        if(filed)return;
        if(waitingForSlide && socket && !socket.Busy && !Ready)SetControls();
        if(!Ready){Refresh();return;}
        if(fit.gameObject.activeSelf){
            ResetPanel(mission);
            SetControls();
        }
        if(mode==Job.Spring)
        {
            if(vent && vent.Venting && setting>0){setting=0; Alert("PROBE TRIPPED");}
            depth=Mathf.MoveTowards(depth,setting,Time.deltaTime*3.5f);
            float target=setting==0 ? 29 : setting==1 ? 51 : setting==2 ? 83 : setting==3 ? 94 : 99;
            value=Mathf.MoveTowards(value,target,Time.deltaTime*38);
            stable=depth==3 && !Hazard && value==94?Mathf.Clamp01(stable+Time.deltaTime*.58f):0;
            LowerProbe();
        }
        if(socket)socket.Drive(this);
        Refresh();
    }

    private void Refresh()
    {
        if(filed) return;
        plot.SetVerticesDirty();
        if(!Ready){
            reading.text=socket.Busy?"...":Releasing?"SAMPLE":"NO TOOL";
            hint.text=socket.Busy?"":Releasing?"Water drawn":"Slide onto\nthe rails";
            message.text=socket.Busy?"":"YELLOW LATCH";
            return;
        }
        int n=Mathf.RoundToInt(value);
        if(mode==Job.Spring)
        {
            if(n!=lastValue) reading.SetText("{0} C",n);
            hint.text=Hazard?"VENT PRESSURE\nRetract probe":"Set tip inside\nthe green band";
            message.text=Hazard?"RETRACT":stable==1?"STEADY":setting==0?"PROBE UP":setting==3?"SETTLING":"ADJUST DEPTH";
        }
        if(mode==Job.Slide)
        {
            reading.text=zoom==0?"40 x":zoom==1?"100 x":"400 x";
            hint.text=stage==1?"Cell shape?":"Bring cells\ninto focus";
            message.text=setting==7?"IN FOCUS":"FOCUS";
        }
        if(mode==Job.Plant)
        {
            reading.text=stage==0?"0 V":stage==1?"24 V":"SHIP  06";
            hint.text=stage==0?"Connect supply\nto recorder":stage==1?"Recorder online":"Power received\nin orbit";
            message.text=stage==0?"AUXILIARY":stage==1?"1 RECORD":"NO DOCKING";
        }
        if(Time.time<noteUntil)message.text=note;
        lastValue=n;
    }

    private void Finish(string result)
    {
        filed=true;
        message.text=result;
        SurveyFeedback.Tone(this,"right");
        var run=TerminalGameSession.Manager;
        if(run && run.Resources)
        {
            if(mode==Job.Plant)run.Resources.FilePlantArchive();
            if(mode==Job.Slide)run.Resources.FileSpringSample();
        }
        Complete();
        StartCoroutine(Release());
    }
    private IEnumerator Release()
    {
        yield return new WaitForSeconds(1.15f);
        if(playing) manager.EndIfActive(this);
    }
    public void EndMinigame()
    {
        if(socket){socket.AtControls=false;socket.ClearHand();}
        StopAllCoroutines();
        playing=filed=false;
        if(player)player.SetInstrumentFocus(false);
        manager.ReleaseView(this);
        SetProbe(false);
        Cursor.lockState=CursorLockMode.Locked;
        Cursor.visible=false;
        if(EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
        if(plate)plate.SetActive(false);
    }
    private void SetProbe(bool active)
    {
        if(!vent) return;
        if(active && !tether)
        {
            LineRenderer Wire(string id,float width,Color tint)
            {
                var line=new GameObject(id).AddComponent<LineRenderer>();
                line.transform.SetParent(transform,false);
                line.sharedMaterial=finish;
                var block=new MaterialPropertyBlock();
                block.SetColor("_BaseColor",tint);
                line.SetPropertyBlock(block);
                line.startWidth=line.endWidth=width;
                line.startColor=line.endColor=tint;
                line.numCapVertices=4;
                return line;
            }
            tether=Wire("Probe cable",.018f,Color.black);
            LowerProbe();
        }
        if(tether)tether.enabled=active;
        if(!active && socket)socket.Shift("Thermocouple",Vector3.zero);
    }
    private void LowerProbe()
    {
        if(!socket || !vent || !socket.Part("Thermocouple"))return;
        var tip=waterLine+Vector3.up*(.68f-depth*.34f);
        socket.Part("Thermocouple").position=tip;
        tether.positionCount=3;
        tether.SetPosition(0,socket.transform.TransformPoint(-.08f,.216f,-.071f));
        tether.SetPosition(1,waterLine+Vector3.up*1.6f);
        tether.SetPosition(2,tip+Vector3.up*.2f);
    }
    private void OnDestroy()
    {
        if(finish)Destroy(finish);
    }
}
