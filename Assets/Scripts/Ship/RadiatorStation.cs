using UnityEngine;
using SilentSuns.Menu;
using UnityEngine.InputSystem;

using Part = RadiatorService.Part;
using Phase = RadiatorService.Phase;

public sealed class RadiatorStation : MonoBehaviour, Interactable
{
    [Tooltip("Directions displayed by the master computer when this panel leaks.")]
    public string locationHint = "RIGHT WALL PAST STASIS";
    public Transform inlet, outlet, leftClamp, rightClamp, leftBolt, rightBolt, cap, damaged, spare, bleed;
    public Material coolant;
    public AudioClip hiss, sealSpit, clack, click, latch, passed;
    public Renderer indicator, readyLamp;
    private enum LampState { Off, Fault, Ready }
    private LampState? lastLamp;
    private float blinkTime;
    public void Interact(GameObject source) { Focus(); }
    public void StopInteract() {}
    private MasterComputerView view;
    private RadiatorReadout crt;
    private ResourceManager resources;
    private RadiatorService service;
    private AudioSource fx;
    private CoolantLeak leak;
    private Light guide, workLight;
    private MaterialPropertyBlock lamp;
    private float nextSpit;
    private PanelHands hands;
    private bool tightening;
    private bool closing, solved, keyboardMode;
    private int selected;
    private readonly System.Random noise = new System.Random();
    private Vector3 coverHome, ringHome, spareHome, bleedHome;

    // Visible centres in the mounting plate's coordinates. Picking follows the panel on any wall.
    static readonly Vector3[] points = {
        new(-.249f,-.067f,-.131f), new(.249f,-.067f,-.131f), new(-.232f,-.2548f,-.1f),
        new(-.118f,-.067f,-.137f), new(.118f,-.067f,-.137f), new(0,-.067f,-.12f), new(.228f,-.2546f,-.087f)
    };
    static readonly Vector2[] extents = {
        new(.075f,.074f),new(.075f,.074f),new(.079f,.033f),new(.045f,.05f),
        new(.045f,.05f),new(.069f,.065f),new(.06f,.055f)
    };
    public Vector3 Target(Part part) => transform.TransformPoint(points[(int)part]);

    void Start()
    {
        hands = new PanelHands(transform,UsePart);
        view = gameObject.AddComponent<MasterComputerView>();
        crt = gameObject.AddComponent<RadiatorReadout>();
        crt.LocationHint = locationHint;
        crt.Initialize();
        fx = ShipPanelAudio.CreateEmitter(this);
        leak = new CoolantLeak(transform,coolant);
        coverHome = cap.localPosition;
        ringHome = damaged.localPosition;
        spareHome = spare.localPosition;
        bleedHome = bleed.localPosition;
        lamp = new MaterialPropertyBlock();
        // A small task light keeps the engraved controls readable in red emergency lighting.
        workLight = new GameObject("R04 inspection light").AddComponent<Light>();
        workLight.transform.SetParent(transform,false);
        workLight.transform.localPosition = new Vector3(-.04f,.025f,-.55f);
        workLight.type = LightType.Spot;
        workLight.range = .94f * transform.lossyScale.x;
        workLight.spotAngle = 100;
        workLight.innerSpotAngle = 75;
        workLight.color = new Color(.84f,.91f,1f);
        workLight.intensity = 0;
        workLight.enabled = false;
        guide = new GameObject("Service light").AddComponent<Light>();
        guide.transform.SetParent(transform,false);
        guide.type = LightType.Point;
        guide.range = .185f * transform.lossyScale.x;
        guide.intensity = .038f * transform.lossyScale.sqrMagnitude / 3;
        guide.color = new Color(1,.83f,.56f);
        guide.enabled = false;
    }

    public bool NeedsService => resources && resources.SectionDamaged(RadiatorService.Sector) &&
        !DerelictShipEvent.PowerInterrupted;
    private float releaseDelay;

    void Focus()
    {
        if(!NeedsService || service == null || TerminalToolInput.BlocksInput || TerminalPause.BlocksGameplayInput ||
           DerelictShipEvent.PowerInterrupted || !Camera.main) return;
        hands.Begin();
        TerminalToolInput.Begin(this,EndUse,RequestExit,confine:true);
        view.Begin(transform.TransformPoint(0,0,-.117f),transform.forward,transform.up,
            .8f*transform.lossyScale.x,.476f*transform.lossyScale.y,false);
        keyboardMode = false;
        selected = -1;
    }
    void RequestExit()
    {
        if(closing) return;
        if (closing || !view.Active) return;
        hands.Cancel();
        closing = true;
        view.Return(EndUse);
    }
    void EndUse()
    {
        hands.Cancel();
        if(view && view.Active) view.Restore();
        if(guide) guide.enabled = false;
        if(workLight) { workLight.intensity = 0; workLight.enabled = false; }
        closing = false;
        TerminalToolInput.End(this);
    }
    void OnDisable()
    {
        if(TerminalToolInput.CurrentTool == this) EndUse();
    }

    void Update()
    {
        var manager = TerminalGameSession.Manager;
        if(!manager && !resources) manager = Object.FindAnyObjectByType<GameManager>();
        if(!manager && !resources) return;
        if(manager && manager.Resources && resources != manager.Resources)
        {
            resources = manager.Resources;
            service = new RadiatorService(resources);
            solved = false;
        }
        if(service == null) return;
        if(DerelictShipEvent.PowerInterrupted)
        {
            workLight.enabled = false;
            ShowLamp(LampState.Off);
            crt.Display(service,resources.HasRepairParts,solved);
        }
        if(DerelictShipEvent.PowerInterrupted || TerminalPause.BlocksGameplayInput)
        {
            if(view.Active) EndUse();
            return;
        }
        var before = service.State;
        service.Tick(Time.deltaTime);
        if(service.State != Phase.Online)
        {
            solved = false;
        }
        else if(before == Phase.Test)
        {
            solved = true;
            fx.PlayOneShot(passed,.55f);
            EquipmentCaption.Play("Pressure tone - coolant steady");
        }
        guide.enabled = false;
        float scale = transform.lossyScale.sqrMagnitude / 3;
        float level = view.Active && !closing ? .18f : service.State==Phase.Online ? .055f : .11f;
        workLight.intensity = Mathf.MoveTowards(workLight.intensity,level*scale,scale*Time.deltaTime*.52f);
        workLight.enabled = workLight.intensity > 0;
        if(view.Active && !closing)
        {
            // Leave the green result on the instrument long enough to read it.
            if (service.State != Phase.Online) releaseDelay = .95f;
            else if ((releaseDelay -= Time.deltaTime) <= 0) RequestExit();
            if (view.Settled && !closing)
            {
                Controls();
                hands.Tick(Time.deltaTime);
                if(hands.Busy) guide.enabled=false;
            }
        }
        crt.Display(service,resources.HasRepairParts,solved);
        AnimateParts(Time.deltaTime);
    }

    int Pick(Vector2 cursor)
    {
        Ray ray = Camera.main.ScreenPointToRay(cursor);
        var start = transform.InverseTransformPoint(ray.origin);
        var dir = transform.InverseTransformVector(ray.direction);
        if(dir.z <= 0) return -1;
        for(int i=0;i<points.Length;i++)
        {
            var p = points[i];
            var d = start + dir*((p.z-start.z)/dir.z) - p;
            if(Mathf.Abs(d.x)<=extents[i].x && Mathf.Abs(d.y)<=extents[i].y) return i;
        }
        return -1;
    }
    void Controls()
    {
        var m = Mouse.current;
        var kb = Keyboard.current;
        var pad = Gamepad.current;
        if(m?.rightButton.wasPressedThisFrame==true || pad?.buttonEast.wasPressedThisFrame==true)
        { RequestExit(); return; }
        bool press = m?.leftButton.wasPressedThisFrame==true;
        bool submit = kb?.enterKey.wasPressedThisFrame==true || pad?.buttonSouth.wasPressedThisFrame==true;
        bool prev = kb?.leftArrowKey.wasPressedThisFrame==true || pad?.dpad.left.wasPressedThisFrame==true;
        bool next = kb?.rightArrowKey.wasPressedThisFrame==true || pad?.dpad.right.wasPressedThisFrame==true;
        if(press || m!=null && m.delta.ReadValue().sqrMagnitude>0) keyboardMode=false;
        if(prev || next || submit) keyboardMode=true;
        if(!keyboardMode && m!=null) selected = Pick(m.position.ReadValue());
        else if(prev || next || selected<0 || !service.CanUse((Part)selected))
        {
            for(int j=0;j<points.Length;j++)
            {
                selected=(selected+points.Length+(prev?-1:1))%points.Length;
                if(service.CanUse((Part)selected)) break;
            }
        }
        if(selected<0 || !service.CanUse((Part)selected)) return;
        guide.enabled = true;
        guide.transform.localPosition = points[selected]+Vector3.back*.086f;
        if(!press && !submit) return;
        hands.Request(selected,(Part)selected switch {
            Part.Cover => .57f, Part.Spare => 1.32f, Part.Bleed => .15f,
            Part.Left or Part.Right when service.State==Phase.Tighten => .20f, _ => .34f
        });
    }

    void UsePart(int index)
    {
        var part=(Part)index;
        tightening=service.State==Phase.Tighten;
        if(!service.Use(part)) { hands.Cancel(); return; }
        fx.PlayOneShot(part switch {
            Part.Bleed=>hiss, Part.Cover=>clack, Part.Spare=>latch,
            Part.Inlet or Part.Outlet=>clack, _=>click
        },part==Part.Bleed?.68f:.7f);
    }

    private void ShowLamp(LampState state)
    {
        if (lastLamp == state) return;
        lastLamp = state;
        SetLens(indicator, state == LampState.Fault, new Color(1f,.023f,.009f));
        SetLens(readyLamp, state == LampState.Ready, new Color(.025f,.94f,.16f));
    }

    private void SetLens(Renderer lens, bool lit, Color tint)
    {
        lamp.SetColor("_BaseColor", lit ? tint : Color.Lerp(Color.black, tint, .07f));
        lamp.SetColor("_EmissionColor", lit ? tint * 1.6f : Color.black);
        lens.SetPropertyBlock(lamp);
    }

    private void AnimateService()
    {
        var part=(Part)hands.Active;
        float t=hands.Busy ? hands.Travel : 0;
        bool removing=part==Part.Cover && hands.Contact;
        bool fitting=part==Part.Spare && hands.Contact;
        bool fitted=service.State>=Phase.Tighten || solved;
        bool clear=service.Empty && !removing;
        float fit=fitting ? PanelHands.Ease(.04f,.48f,t) : fitted ? 1 : 0;
        float lift=removing ? PanelHands.Ease(0,.97f,t) : fitting ? 1-PanelHands.Ease(.56f,1,t) : clear ? 1 : 0;
        var away=new Vector3(-.105f,-.43f,0)*PanelHands.Ease(.28f,1,lift);
        away.z=-.115f*PanelHands.Ease(0,.43f,lift);
        cap.gameObject.SetActive(!clear);
        damaged.gameObject.SetActive(!fitted && !clear);
        var shift=cap.parent.InverseTransformVector(transform.TransformVector(away));
        cap.localPosition=coverHome+shift;
        damaged.localPosition=ringHome+shift;
        var ring=Vector3.Lerp(spare.parent.TransformPoint(spareHome),damaged.parent.TransformPoint(ringHome),fit);
        spare.position=ring-transform.TransformVector(Vector3.forward*.112f*Mathf.Sin(fit*Mathf.PI));
        spare.localScale=Vector3.one*(1+.54f*PanelHands.Ease(.55f,1,fit));
        float press=part==Part.Bleed && hands.Contact ? 1-PanelHands.Ease(.58f,1,t) : 0;
        bleed.localPosition=bleedHome-Vector3.forward*(press*.0006f);

        if (!hands.Busy) return;
        bool left=part==Part.Inlet || part==Part.Left;
        var point=points[hands.Active];
        switch(part)
        {
            case Part.Inlet:
            case Part.Outlet:
                float angle=-Mathf.DeltaAngle(0,(left ? inlet : outlet).localEulerAngles.z);
                point+=Quaternion.AngleAxis(angle,Vector3.forward)*new Vector3(left ? -.047f : .047f,0,.004f);
                hands.Grip(point,left,angle+40);
                break;
            case Part.Left:
            case Part.Right:
                float twist=hands.Contact ? PanelHands.Ease(0,tightening ? .74f : .86f,t) : 0;
                hands.Grip(point,left,(left ? 1 : -1)*(tightening ? 42 : -64)*(twist-.5f));
                break;
            case Part.Bleed:
                hands.Press(transform.InverseTransformPoint(bleed.position)+Vector3.back*.010f);
                break;
            case Part.Cover:
                hands.Grip(points[(int)Part.Cover]+away+Vector3.left*.028f,true,0,false,hands.Contact ? 1 : hands.Reach);
                break;
            case Part.Spare:
                if (t<.54f)
                {
                    point=transform.InverseTransformPoint(spare.position)+new Vector3(.039f+.022f*fit,0,-.008f);
                    hands.Grip(point,false,-15,true,hands.Contact ? 1-PanelHands.Ease(.44f,.54f,t) : hands.Reach);
                }
                else hands.Grip(points[(int)Part.Cover]+away+Vector3.left*.028f,true);
                break;
        }
    }

    private void AnimateParts(float dt)
    {
        void Rotate(Transform part,float angle) =>
            part.localRotation = Quaternion.RotateTowards(part.localRotation,Quaternion.Euler(0,0,angle),310*dt);
        Rotate(inlet,service.InClosed?90:0);
        Rotate(outlet,service.OutClosed?90:0);
        Rotate(leftClamp,service.L==0?85:0);
        Rotate(rightClamp,service.R==0?-85:0);
        Rotate(leftBolt,(3-service.L)*44);
        Rotate(rightBolt,(service.R-3)*44);
        AnimateService();
        if (service.State == Phase.Online)
        {
            blinkTime = 0;
            ShowLamp(LampState.Ready);
        }
        else
        {
            // Keep the fault visible until the pressure test actually passes.
            blinkTime = Mathf.Repeat(blinkTime + dt, 1.2f);
            ShowLamp(GamePreferences.SteadyLights || blinkTime < .67f ? LampState.Fault : LampState.Off);
        }
        bool burst = leak.Tick(dt, service.Broken ? service.Pressure : 0);
        if(burst && sealSpit && Time.time >= nextSpit && service.State == Phase.Isolate)
        {
            fx.PlayOneShot(sealSpit,.12f);
            nextSpit = Time.time + noise.Next(52,148)*.01f;
        }
    }

#if UNITY_EDITOR
    [ContextMenu("Simulate coolant leak in Play Mode")]
    void Leak()
    {
        if(Application.isPlaying && resources && !resources.SectionDamaged(RadiatorService.Sector))
            resources.ApplyHullDamageAtSection(RadiatorService.Sector);
    }
#endif
}
