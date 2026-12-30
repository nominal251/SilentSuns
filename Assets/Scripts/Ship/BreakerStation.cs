using UnityEngine;
using UnityEngine.InputSystem;
using SilentSuns.Menu;
using Phase = CabinBreaker.Phase;

// The prefab origin is the mounting plate. Local -Z faces the operator.
public sealed class BreakerStation : MonoBehaviour, Interactable
{
    [Header("Panel location")]
    public string room = "Living Quarters";
    public string directionHint = "Right wall";
    [Tooltip("Optional local fixture served by the Lights circuit.")]
    public Light cabinLight;
    [Header("Cabinet")]
    public Transform main;
    public Transform[] cartridges, spares;
    public Renderer[] lamps, links;
    public GameObject voltage;
    public AudioClip trip, click, seat, pass;
    private BreakerReadout crt;
    private MasterComputerView view;
    private AudioSource fx;
    private Light guide, work;
    private CabinBreaker panel;
    private bool closing, keyboard, previousLight, ownsLight;
    private int cursor;
    private float exitDelay;
    private PanelHands hands;
    private Phase grabbed;
    private readonly Vector3[] reserves = new Vector3[2];
    private readonly Quaternion[] reserveAngles = new Quaternion[2];
    private MaterialPropertyBlock block;
    private readonly Vector3[] home = new Vector3[3];
    private Phase last = (Phase)(-1);

    private static readonly Vector3[] points = {
        new(-.267f,-.0715f,-.107f), new(-.089f,-.0715f,-.102f),new(.089f,-.0715f,-.102f),
        new(.267f,-.0715f,-.102f),new(-.0885f,-.298f,-.094f),new(.164f,-.298f,-.094f)
    };
    public Vector3 Target(int part) => transform.TransformPoint(points[part]);
    public bool NeedsService => panel != null && panel.Fault && panel.State != Phase.Testing &&
        !DerelictShipEvent.PowerInterrupted;
    private void Start()
    {
        hands=new PanelHands(transform,Operate);
        for(int i=0;i<2;i++)
        {
            reserves[i]=spares[i].localPosition;
            reserveAngles[i]=spares[i].localRotation;
        }
        block=new MaterialPropertyBlock();
        view=gameObject.AddComponent<MasterComputerView>();
        crt=gameObject.AddComponent<BreakerReadout>();
        crt.Initialize(room,directionHint);
        fx=ShipPanelAudio.CreateEmitter(this);
        fx.maxDistance=24;
        for (int i=0;i<3;i++) home[i]=cartridges[i].localPosition;
        Light Fixture(string title,Vector3 pos,Color tint,float range,float power)
        {
            var l=new GameObject(title).AddComponent<Light>();
            l.transform.SetParent(transform,false);
            l.transform.localPosition=pos;
            l.type=LightType.Point;
            l.range=range*transform.lossyScale.x;
            l.intensity=power*transform.lossyScale.x*transform.lossyScale.x;
            l.color=tint;
            l.enabled=false;
            return l;
        }
        work=Fixture("Cabinet light",new Vector3(.07f,.22f,-.54f),new Color(.84f,.91f,1),1.1f,.18f);
        guide=Fixture("Contact light",Vector3.zero,new Color(1,.79f,.5f),.17f,.04f);
    }
    public void Interact(GameObject source)
    {
        if(!NeedsService || TerminalToolInput.BlocksInput || TerminalPause.BlocksGameplayInput || !Camera.main)return;
        hands.Begin();
        TerminalToolInput.Begin(this,EndUse,Leave,confine:true);
        view.Begin(transform.TransformPoint(0,0,-.075f),transform.forward,transform.up,
            .8f*transform.lossyScale.x,.568f*transform.lossyScale.y,false);
        keyboard=false; cursor=-1;
    }
    public void StopInteract() {}
    private void Leave()
    {
        if(closing || !view.Active)return;
        hands.Cancel();
        closing=true;
        view.Return(EndUse);
    }
    private void EndUse()
    {
        hands.Cancel();
        if(view && view.Active)view.Restore();
        if(guide)guide.enabled=false;
        if(work)work.enabled=false;
        closing=false;
        TerminalToolInput.End(this);
    }
    private void OnDisable()
    {
        if(TerminalToolInput.CurrentTool==this)EndUse();
        if(cabinLight && ownsLight)cabinLight.enabled=previousLight;
        ownsLight=false;
    }
    private int Pick(Vector2 position)
    {
        var ray=Camera.main.ScreenPointToRay(position);
        var start=transform.InverseTransformPoint(ray.origin);
        var dir=transform.InverseTransformVector(ray.direction);
        if(dir.z<=0)return -1;
        for(int i=0;i<points.Length;i++)
        {
            var d=start+dir*((points[i].z-start.z)/dir.z)-points[i];
            if(Mathf.Abs(d.x)<(i<4?.079f:.096f) && Mathf.Abs(d.y)<(i<4?.11f:.042f))return i;
        }
        return -1;
    }
    private void Controls()
    {
        var m=Mouse.current;
        var kb=Keyboard.current;
        var pad=Gamepad.current;
        if(m?.rightButton.wasPressedThisFrame==true || pad?.buttonEast.wasPressedThisFrame==true){Leave();return;}
        bool press=m?.leftButton.wasPressedThisFrame==true;
        bool submit=kb?.enterKey.wasPressedThisFrame==true || pad?.buttonSouth.wasPressedThisFrame==true;
        bool prev=kb?.leftArrowKey.wasPressedThisFrame==true || pad?.dpad.left.wasPressedThisFrame==true;
        bool next=kb?.rightArrowKey.wasPressedThisFrame==true || pad?.dpad.right.wasPressedThisFrame==true;
        if(press || m!=null && m.delta.ReadValue().sqrMagnitude>0)keyboard=false;
        if(prev || next || submit)keyboard=true;
        if(!keyboard && m!=null)cursor=Pick(m.position.ReadValue());
        else if(prev || next || cursor<0)cursor=cursor<0 ? (prev?5:0) : (cursor+(prev?5:1))%6;
        if(cursor<0)return;
        guide.enabled=true;
        guide.transform.localPosition=points[cursor]+Vector3.back*.08f;
        if(!press && !submit)return;
        hands.Request(cursor,cursor==0 ? .24f : panel.State==Phase.Holding ? .17f : .53f);
    }
    private void Operate(int cursor)
    {
        grabbed=panel.State;
        bool valid=panel.Use(cursor);
        fx.pitch=valid?1f:.6f;
        fx.PlayOneShot(valid?(cursor==0?trip:seat):click,valid?.75f:.46f);
    }
    private void Lamp(int index,bool lit,bool red)
    {
        Color tint=red?new Color(1,.03f,.01f):new Color(.04f,.99f,.23f);
        block.SetColor("_BaseColor",lit?tint:tint*.044f);
        block.SetColor("_EmissionColor",lit?tint*1.7f:Color.black);
        lamps[index].SetPropertyBlock(block);
    }
    private void Update()
    {
        var game=TerminalGameSession.Manager;
        if(!game || !game.Resources)return;
        panel=game.Resources.Breaker;
        if(DerelictShipEvent.PowerInterrupted) work.enabled=false;
        if(DerelictShipEvent.PowerInterrupted || TerminalPause.BlocksGameplayInput)
        {
            if(view.Active)EndUse();
            crt.Display(panel);
            return;
        }
        guide.enabled=false;
        // The service lamp has an independent feed when the cabin circuit trips.
        bool servicing=view.Active && !closing;
        float level=servicing ? .18f : panel.Fault ? .11f : .055f;
        float scale=transform.lossyScale.sqrMagnitude/3;
        work.color=servicing ? new Color(.84f,.91f,1) : new Color(1,.86f,.67f);
        work.intensity=Mathf.MoveTowards(work.intensity,level*scale,scale*Time.deltaTime*.52f);
        work.enabled=true;
        if(panel.Tick(Time.deltaTime)){fx.PlayOneShot(pass,.54f); EquipmentCaption.Play("Relay clicks - power restored");exitDelay=1.15f;}
        if(view.Active && !closing && view.Settled)
        {
            if(!panel.Fault){if((exitDelay-=Time.deltaTime)<=0)Leave();}
            else if(NeedsService)Controls();
            hands.Tick(Time.deltaTime);
            if(hands.Busy) guide.enabled=false;
        }
        var state=panel.State;
        bool failed=panel.Fault;
        if(last!=state)
        {
            if(state==Phase.Tripped){fx.pitch=.84f;fx.PlayOneShot(trip,1f); EquipmentCaption.Play("Breaker trips");}
            last=state;
        }
        if(cabinLight)
        {
            bool cut=failed && (panel.Isolated || panel.Circuit==0);
            if(cut && !ownsLight)previousLight=cabinLight.enabled;
            if(cut)cabinLight.enabled=false;
            else if(ownsLight)cabinLight.enabled=previousLight;
            ownsLight=cut;
        }
        voltage.SetActive(!panel.Isolated);
        crt.Display(panel);
        bool blink=GamePreferences.SteadyLights || Mathf.Repeat(Time.time,1.2f)<.67f;
        Lamp(0,!failed,false); Lamp(1,failed && blink,true);
        main.localRotation=Quaternion.RotateTowards(main.localRotation,Quaternion.Euler(panel.Isolated?11:-11,0,0),145*Time.deltaTime);
        bool removed=state==Phase.Empty || state==Phase.Holding;
        int part=hands.Active;
        bool extracting=hands.Contact && grabbed==Phase.Isolated && state==Phase.Empty;
        bool carrying=state==Phase.Holding && servicing && view.Settled;
        bool seating=carrying && part==panel.Circuit+1;
        int rack=panel.Rating==5 ? 0 : 1;
        float t=hands.Busy ? hands.Travel : 0;
        for(int i=0;i<3;i++)
        {
            bool bad=failed && panel.Circuit==i;
            Lamp(2+i,bad?blink:!panel.Isolated,bad);
            links[i].enabled=!bad || state>=Phase.Fitted;
            var tube=cartridges[i];
            tube.gameObject.SetActive(!bad || !removed || extracting);
            tube.localPosition=home[i];
            if(!bad || !extracting) continue;
            float draw=PanelHands.Ease(.21f,1,t);
            var offset=new Vector3((i==0 ? -.12f : .12f)*draw,-.54f*draw,-.132f*PanelHands.Ease(0,.52f,t));
            tube.position+=transform.TransformVector(offset);
        }
        for(int i=0;i<2;i++)
        {
            spares[i].localPosition=reserves[i];
            spares[i].localRotation=reserveAngles[i];
            spares[i].gameObject.SetActive(i!=rack || !panel.UsedSpare || carrying);
        }

        if(carrying)
        {
            // Lift the horizontal spare clear of its clips before turning it upright.
            var tube=spares[rack];
            var start=transform.InverseTransformPoint(tube.position);
            var socket=transform.InverseTransformPoint(cartridges[panel.Circuit].position);
            float side=rack==0 ? -1 : 1;
            var ready=new Vector3(side*.218f,-.196f,-.222f);
            float take=hands.Contact && grabbed==Phase.Empty && part==rack+4 ? t : 1;
            float place=seating ? hands.Reach : 0;
            var grip=Vector3.Lerp(start,ready,PanelHands.Ease(.19f,1,take));
            grip.z=Mathf.Lerp(start.z,ready.z,PanelHands.Ease(0,.65f,take));
            grip=Vector3.Lerp(grip,socket,PanelHands.Ease(0,.81f,place));
            grip.z=Mathf.Lerp(Mathf.Lerp(start.z,ready.z,PanelHands.Ease(0,.65f,take)),socket.z,PanelHands.Ease(.5f,1,place));
            tube.position=transform.TransformPoint(grip);
            float turn=side*90*(1-PanelHands.Ease(.2f,.94f,take));
            tube.rotation=transform.rotation*Quaternion.AngleAxis(turn,Vector3.forward)*Quaternion.Euler(0,180,0);
            hands.Grip(grip+Vector3.back*.009f,rack==0,turn,true,1);
        }
        else if(hands.Busy)
        {
            if(part==0)
            {
                var grip=transform.InverseTransformPoint(main.position)+
                    Quaternion.AngleAxis(main.localEulerAngles.x,Vector3.right)*new Vector3(-.027f,0,-.042f);
                hands.Grip(grip,true);
            }
            else if(part<=3)
            {
                var grip=transform.InverseTransformPoint(cartridges[part-1].position);
                hands.Grip(grip+Vector3.back*.009f,part==1,0,true,extracting ? 1 : hands.Reach);
            }
            else
            {
                var grip=transform.InverseTransformPoint(spares[part-4].position);
                hands.Grip(grip+Vector3.back*.009f,part==4,part==4 ? -90 : 90,true);
            }
        }
    }
}
