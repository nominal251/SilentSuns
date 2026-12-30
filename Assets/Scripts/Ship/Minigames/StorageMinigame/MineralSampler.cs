using System.Collections;
using SilentSuns.Menu;
using TMPro;
using UnityEngine;

using static SurveyInstrumentPanel;

// The mineral attachment has a real intake and a separate return case. Its contents
// stay at the beacon, even if the player goes to use another survey instrument.
[DisallowMultipleComponent]
public sealed class MineralSampler : MonoBehaviour
{
    public enum Phase { Stowed, Loading, Scanning, Opening, Ready, Sorting, Complete }
    public Phase State { get; private set; }
    public int InPouch => rocks.Length - Loaded;
    public int Loaded { get; private set; }
    const string Kit = "MineralBench/";
    const float Pitch = .082f, CaseX = .547f, TrackZ = -.303f;
    static readonly Vector2[] Sockets = {
        new(-1.82f,-1.45f), new(2.93f,-1.23f), new(1.45f,-1.28f),
        new(-3.00f,-1.20f), new(-1.90f,.43f)
    };
    readonly Transform[] rocks = new Transform[5];
    SurveyLegs suit;
    Vector3 loadPosition;
    Material metal, stone;
    Transform bench, tray, drawer, carriage, rails, head;
    StorageMinigame site;
    PlayerMovement player;
    Camera eye;
    MinigameManager manager;
    float duration, elapsed, extension;
    TMP_Text strip, heading, detail;
    RectTransform progress, frontMeter;
    Canvas screen;
    AudioSource motor;
    string status;

    internal void Approach(PlayerMovement pilot)
    {
        player=pilot;
        eye=player.GetComponentInChildren<Camera>();
        screen.worldCamera=strip.canvas.worldCamera=eye;
        Refresh();
    }

    internal void Install(StorageMinigame station, MinigameManager owner, float seconds)
    {
        if (bench) return;
        site=station;
        site.Started+=Restart;
        manager=owner;
        duration=Mathf.Clamp(seconds,10,20);
        bench=new GameObject("Field sampler").transform;
        bench.SetParent(transform,false);
        var shell=Instantiate(Resources.Load<GameObject>(Kit+"Field-Sampler"),bench).transform;
        shell.localRotation=Quaternion.Euler(0,180,0)*shell.localRotation;
        tray=shell.Find("Intake tray");
        drawer=shell.Find("Storage case");
        carriage=shell.Find("Case carriage");
        rails=shell.Find("Extension rails");
        head=shell.Find("Scan head");
        var finish=Resources.Load<Shader>(Kit+"FieldFinish");
        metal=new Material(finish);
        stone=new Material(finish){mainTexture=Resources.Load<Texture2D>(Kit+"Mineral-faces")};
        stone.SetFloat("_Stone",1);
        Vector4 sweep=bench.worldToLocalMatrix.GetRow(2);
        stone.SetVector("_Sweep",sweep);
        metal.SetVector("_Sweep",sweep);
        metal.SetFloat("_Ground",bench.position.y);
        foreach(var r in shell.GetComponentsInChildren<MeshRenderer>()) ApplyFinish(r,metal);
        var solid=bench.gameObject.AddComponent<BoxCollider>();
        solid.size=new Vector3(.70f,1.18f,.81f);
        solid.center=new Vector3(0,.59f,-.09f);
        var minerals=Resources.Load<GameObject>(Kit+"Mineral-Samples").transform;
        var pieces=site.Pieces;
        for(int i=0;i<rocks.Length;i++)
        {
            var original=minerals.Find(pieces[i].SpecimenName);
            rocks[i]=Instantiate(original,bench);
            rocks[i].name=original.name;
            ApplyFinish(rocks[i].GetComponent<MeshRenderer>(),stone);
        }
        BuildReadouts();
        Restart(site);
    }

    static void ApplyFinish(Renderer r,Material material)
    {
        var list=r.sharedMaterials;
        System.Array.Fill(list,material);
        r.sharedMaterials=list;
    }

    // Blender's forward axis maps to -Z in the imported mesh.
    internal static readonly Quaternion TrayPose = Quaternion.Euler(0,180,0)*Quaternion.Euler(-90,0,0);
    Vector3 Home(int i) => new(Sockets[i].x*Pitch,.978f,TrackZ+Sockets[i].y*Pitch-extension);

    void Restart(Objective _)
    {
        StopPacking();
        if(suit) suit.ClosePouch();
        suit=null;
        StopAllCoroutines();
        if(motor) Destroy(motor.gameObject);
        stone.SetFloat("_Scan",-2);
        metal.SetFloat("_Scan",-2);
        if(drawer.TryGetComponent<BoxCollider>(out var stop))stop.enabled=false;
        State=Phase.Stowed;
        Loaded=0;
        elapsed=0;
        extension=0;
        SetIntake(0);
        SetDrawer(0);
        for (int i=0;i<rocks.Length;i++)
        {
            var rock=rocks[i];
            rock.SetParent(bench,false);
            rock.gameObject.SetActive(false);
            // Every mineral is authored on the same 60 mm grid, including the corner piece.
            rock.localScale=Vector3.one*(Pitch/.06f);
        }
        Refresh();
    }

    RectTransform Panel(string title,Vector3 position,Quaternion rotation,float scale,Vector2 size)
    {
        var root=new GameObject(title,typeof(RectTransform),typeof(Canvas)).GetComponent<RectTransform>();
        root.SetParent(bench,false);
        root.SetLocalPositionAndRotation(position,rotation);
        root.localScale=Vector3.one*scale;
        root.sizeDelta=size;
        var canvas=root.GetComponent<Canvas>();
        canvas.renderMode=RenderMode.WorldSpace;
        canvas.worldCamera=eye;
        return root;
    }

    void BuildReadouts()
    {
        var rect=Panel("Intake window",new(0,1.155f,-.138f),Quaternion.identity,.000414f,new(890,90));
        var amber=new Color32(237,183,99,255);
        strip=Label(rect,"",0,0,885,84,78,amber,TextAlignmentOptions.Center);
        strip.enableAutoSizing=true;
        strip.fontSizeMin=42;
        strip.fontSizeMax=78;
        frontMeter=Plate(rect,"Analysis",-425,-39,850,6,amber).rectTransform;
        frontMeter.pivot=new Vector2(0,.5f);
        var top=Panel("Mineral analyzer",new(0,1.201f,.004f),Quaternion.Euler(90,0,0),.0006f,new(900,292));
        screen=top.GetComponent<Canvas>();
        SurveyGlass.Fit(top,top.sizeDelta,0,ShipGlassWear.PatternFor(bench));
        Plate(top,"Display",0,0,900,292,Well);
        Plate(top,"Heading",0,106,895,70,TerminalUI.Blue);
        Label(top,"SAMPLE STORAGE",0,106,870,70,49,Ink,TextAlignmentOptions.Center);
        heading=Label(top,"",0,14,860,82,61,Signal,TextAlignmentOptions.Center);
        detail=Label(top,"",0,-53,860,60,41,Ink,TextAlignmentOptions.Center);
        Plate(top,"Track",0,-109,820,18,Face);
        progress=Plate(top,"Scan",-410,-109,820,18,Signal).rectTransform;
        progress.pivot=new Vector2(0,.5f);
    }

    public void Depart()
    {
        CancelTransfer();
        ClearTarget();
        player=null;
        if(State!=Phase.Sorting)Refresh();
    }
    void ClearTarget()
    {
        if (strip) strip.text=status;
    }

    void Update()
    {
        if(State==Phase.Loading && !CanContinueLoading()) CancelTransfer();
        if(!site || !site.IsRunning || Time.timeScale<=0 || TerminalPause.BlocksGameplayInput ||
           TerminalToolInput.BlocksInput || TerminalModal.BlocksInput || TerminalBindings.Listening ||
           !player || !player.IsOnFoot || player.inMinigame || player.InServiceBay || !InputHandler.instance)
        {
            ClearTarget();
            return;
        }
        if(State!=Phase.Stowed && State!=Phase.Ready) return;
        Vector3 origin=eye.transform.position;
        Vector3 direction=eye.transform.forward;
        Vector3 intake=bench.TransformPoint(0,1.06f,-.24f);
        // Keep the slot readout on instrument status, independent of the input device.
        if(Vector3.Dot(direction,(intake-origin).normalized)<=.78f || (intake-origin).sqrMagnitude>=10)
        {
            ClearTarget();
            return;
        }
        bool ready=State==Phase.Ready;
        var stance=bench.InverseTransformPoint(player.transform.position);
        if(!ready && (Mathf.Abs(stance.x)>.38f || stance.z>-.62f))
        {
            strip.text="STAND IN FRONT";
            return;
        }
        if(!ready && stance.z < -1.21f)
        {
            strip.text="STEP CLOSER";
            return;
        }
        strip.text=status;
        if(!InputHandler.instance.interactPressed && !InputHandler.instance.collectPressed)return;
        if(ready)manager.StartMinigame(site);
        else if(player.TryGetComponent(out SurveyLegs wearer) && wearer.Visible && !wearer.Unloading)
            StartCoroutine(Feed(wearer));
    }

    bool CanContinueLoading()
    {
        if(!suit || !suit.Visible || !site || !site.IsRunning || !player || !player.IsOnFoot ||
           player.inMinigame || player.InServiceBay) return false;
        if(Loaded==rocks.Length) return true;
        // Stow the loose rock before the walk cycle swings the arm away.
        if(InputHandler.instance && InputHandler.instance.moveInput.sqrMagnitude>.09f) return false;
        Vector3 front=Vector3.ProjectOnPlane(bench.position-player.transform.position,Vector3.up);
        return (loadPosition-player.transform.position).sqrMagnitude<=.16f &&
               Vector3.Dot(player.transform.forward,front.normalized)>.36f;
    }

    // Leaving during a reach returns only the loose specimen to the pouch.
    // A full tray always continues scanning unattended.
    void CancelTransfer()
    {
        if(State!=Phase.Loading)return;
        StopAllCoroutines();
        if(suit) suit.ClosePouch();
        suit=null;
        for (int i=Loaded;i<rocks.Length;i++) rocks[i].gameObject.SetActive(false);
        extension=0;
        SetIntake(0);
        if(Loaded==rocks.Length) StartCoroutine(Analyze());
        else { State=Phase.Stowed; Refresh(); }
    }

    void SetIntake(float t)
    {
        tray.position=bench.TransformPoint(0,.975f,TrackZ+.383f*t-extension);
        for(int i=0;i<Loaded;i++) rocks[i].localPosition=Home(i)+Vector3.forward*(.383f*t);
    }
    void SetDrawer(float t)
    {
        float dx=(CaseX-.129f)*t;
        drawer.position=bench.TransformPoint(.129f+dx,.910f,TrackZ);
        carriage.position=bench.TransformPoint(.129f+dx,.876f,TrackZ);
        rails.position=bench.TransformPoint(.089f+dx*.52f,.863f,TrackZ);
    }

    IEnumerator Feed(SurveyLegs wearer)
    {
        suit=wearer;
        loadPosition=player.transform.position;
        float travel=Mathf.Clamp(-bench.InverseTransformPoint(loadPosition).z-.822f,0,.325f);
        State=Phase.Loading;
        ClearTarget();
        Refresh();
        bool holdingMap = suit.OpenPouch(tray);
        float Ease(float a,float b,float t) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        // Swing the arm outside the pocket before folding the flap back.
        var firstStone=rocks[Loaded];
        for (float t=0;t<1;t+=Time.deltaTime/.92f)
        {
            extension=travel*Ease(.05f,.94f,t);
            SetIntake(0);
            suit.Reach(Ease(.47f,.87f,t),Ease(.39f,.98f,t),Ease(holdingMap ? 0 : .27f,.99f,t));
            if(t>=.47f && !firstStone.gameObject.activeSelf)
            {
                suit.DrawStone(firstStone,bench.TransformPoint(Home(Loaded)),bench.rotation*TrayPose,0,0);
                firstStone.gameObject.SetActive(true);
            }
            yield return null;
        }
        SurveyFeedback.Tone(this,"snap",1.1f);
        bool first=true;
        while(Loaded < rocks.Length)
        {
            int i=Loaded;
            var item=rocks[i];
            var seat=bench.TransformPoint(Home(i));
            var orientation=bench.rotation*TrayPose;
            item.gameObject.SetActive(true);
            // Reserve a longer return stroke without delaying tray contact.
            for(float t=0;t<1.1f;t+=Time.deltaTime/(first?1.86f:1.77f))
            {
                // Use the time after opening to reach for the first stone.
                // The rock still lifts at the same instant and seats on the same beat.
                float touch=Mathf.Lerp(first ? .21f : .045f, .72f, .23f);
                float pull=t<touch ? .23f*t/touch : Mathf.Lerp(.23f,1,Mathf.InverseLerp(touch,.72f,t));
                suit.Reach(1,first ? 1-Ease(.35f,.72f,t) : 0,1,
                    first ? Ease(.37f,.67f,t) : 1);
                suit.DrawStone(item,seat,orientation,pull,Mathf.InverseLerp(.765f,1.1f,t));
                if(t>=.72f && Loaded==i) Seat();
                yield return null;
            }
            if(Loaded==i) Seat(); // Also settle when a long frame skips the contact time.
            void Seat()
            {
                Loaded++;
                SurveyFeedback.Tone(this,"snap",.87f+i*.04f);
                Refresh();
            }
            suit.ReleaseStone();
            item.SetPositionAndRotation(seat,orientation);
            first=false;
        }
        for(float t=0;t<1;t+=Time.deltaTime/.49f)
        {
            extension=travel*(1-Ease(0,1,t));
            SetIntake(0);
            suit.Reach(1-Ease(.11f,.69f,t),0,1-Ease(0,1,t),1-Ease(0,1,t));
            yield return null;
        }
        suit.ClosePouch();
        suit=null;
        yield return Analyze();
    }

    IEnumerator Analyze()
    {
        extension=0;
        SetIntake(0);
        State=Phase.Scanning;
        Refresh();
        SurveyFeedback.Tone(this,"reader",.87f);
        for(float t=0;t<1;t+=Time.deltaTime/.9f){SetIntake(Mathf.SmoothStep(0,1,t));yield return null;}
        SetIntake(1);
        motor=SurveyFeedback.Tone(this,"scan",.85f,true);
        if(motor){motor.spatialBlend=1;motor.minDistance=1;motor.volume=.28f;}
        int pass=0;
        while(elapsed<duration)
        {
            if(site.IsRunning && !TerminalPause.BlocksGameplayInput)elapsed+=Time.deltaTime;
            float u=Mathf.Clamp01(elapsed/duration);
            float z=-.098f+.18f*(1-Mathf.Cos(u*10*Mathf.PI));
            head.position=bench.TransformPoint(0,1.110f,z);
            stone.SetFloat("_Scan",z);
            metal.SetFloat("_Scan",z);
            if((int)(u*5)>pass)
            {
                pass++;
                if(player)SurveyFeedback.Tone(this,"band",.83f+pass*.06f);
            }
            Refresh();
            yield return null;
        }
        if(motor)Destroy(motor.gameObject);
        stone.SetFloat("_Scan",-2);
        metal.SetFloat("_Scan",-2);
        State=Phase.Opening;
        Refresh();
        if(player)SurveyFeedback.Tone(this,"reader");
        for(float t=0;t<1;t+=Time.deltaTime/.92f){SetIntake(Mathf.SmoothStep(1,0,t));yield return null;}
        SetIntake(0);
        yield return new WaitForSeconds(.23f);
        if(player)SurveyFeedback.Tone(this,"reader",.78f);
        for(float t=0;t<1;t+=Time.deltaTime/.86f){SetDrawer(Mathf.SmoothStep(0,1,t));yield return null;}
        SetDrawer(1);
        if(!drawer.TryGetComponent<BoxCollider>(out var stop))stop=drawer.gameObject.AddComponent<BoxCollider>();
        stop.center=Vector3.zero;
        stop.size=new(.39f,.37f,.075f);
        stop.enabled=true;
        State=Phase.Ready;
        if(player)SurveyFeedback.Tone(this,"lock");
        Refresh();
    }

    void Refresh()
    {
        screen.enabled=State!=Phase.Sorting;
        status=State switch {
            Phase.Scanning=>$"ANALYZING  00:{Mathf.CeilToInt(Mathf.Max(0,duration-elapsed)):00}",
            Phase.Ready=>"CASE OPEN", Phase.Sorting=>"CASE OPEN",
            Phase.Complete=>"SAMPLES SECURED", Phase.Opening=>"SCAN COMPLETE",
            _=>$"TRAY   {Loaded} / 5"
        };
        strip.text=status;
        heading.text=State==Phase.Stowed ? "LOAD TRAY" : status;
        detail.text=State switch {
            Phase.Scanning=>rocks[Mathf.Min(4,(int)(elapsed/duration*5))].name.ToUpperInvariant(),
            Phase.Ready=>"FILL THE CASE",
            Phase.Complete=>"CASE LOCKED", Phase.Opening=>"OPENING CASE",
            _=>$"{InPouch} IN POUCH     {Loaded} IN TRAY"
        };
        progress.localScale=new(State==Phase.Scanning ? Mathf.Clamp01(elapsed/duration): Loaded/5f,1,1);
        frontMeter.localScale=State==Phase.Scanning ? progress.localScale : Vector3.zero;
    }

    // The position of the hand drives the chosen grip from pickup to release.
    // Leave a straight vertical path at both ends to clear the other samples.
    internal IEnumerator Pack(StoragePiece piece, System.Func<bool> holding,
        System.Func<Vector3?> aim, System.Func<Vector3?> destination, System.Action putDown)
    {
        var stone=piece.Model;
        var start=stone.position;
        var grip=SurveyLegs.GripFor(stone.name);
        var initial=bench.rotation;
        var arm=player.GetComponent<SurveyLegs>();
        workingArm=arm;
        float Smooth(float a,float b,float t)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        // Move the grasp point, not the numbered corner of the puzzle piece.
        // Rotating a long specimen about that corner used to whip the wrist sideways.
        Vector3 pivot=stone.name switch
        {
            "Dioptase" => Vector3.right*Pitch,
            "Pink quartz" => Vector3.forward*Pitch,
            _ => Vector3.zero
        };
        var handOffset=grip.Offset-pivot;
        Vector3 Above(Vector3 cell,Quaternion orientation) =>
            cell+orientation*pivot+initial*handOffset+bench.up*.165f;
        // Come in diagonally from the right on the long, narrow samples.
        var approach=stone.name switch { "Pink quartz"=>22f, "Dioptase"=>14f, "Sulfur"=>10f, _=>0f };
        bool fromCase=piece.isPlaced;
        float startYaw=fromCase ? 90*piece.PlacedTurns : 0;
        var source=initial*Quaternion.Euler(0,startYaw,0);
        var from=start+source*pivot+initial*handOffset;
        // Lift clear before drawing the glove back over the tray for inspection.
        var rest=Vector3.Lerp(from,bench.TransformPoint(.12f,1.07f,-.285f),.76f)+bench.up*.133f;
        // Already packed samples rise vertically without visiting the tray.
        if(fromCase) rest=from+bench.up*.165f;
        // Roll along the glove's long axis so the wrist stays straight.
        var roll=arm.SampleRoll(grip,-44f);
        var tilt=fromCase ? initial : initial*roll;
        Vector3 Away(Vector3 wrist)=>bench.TransformPoint(bench.InverseTransformPoint(wrist).x+.10f,1.145f,-.92f);
        var relaxed=initial*Quaternion.Euler(-5,14,90);
        bool picked=false;
        float t=0;
        while(t<(fromCase ? .8f : 1f))
        {
            if(TerminalPause.BlocksGameplayInput || Time.timeScale<=0) { yield return null; continue; }
            var frame=Quaternion.Slerp(initial,tilt,Smooth(.64f,1f,t));
            var grasp=fromCase ? Vector3.Lerp(from,rest,Smooth(.46f,.78f,t)) :
                Vector3.Lerp(from,rest-bench.up*.133f,Smooth(.62f,.94f,t))+bench.up*(.133f*Smooth(.46f,.75f,t));
            var palm=fromCase ? initial*Quaternion.Euler(0,approach,0) : frame;
            var contactPoint=grasp-frame*handOffset;
            grasp=contactPoint+palm*handOffset;
            float enter=Smooth(0,.32f,t);
            var wrist=Vector3.Lerp(Away(grasp),grasp+bench.up*(.092f*(1-Smooth(.25f,.43f,t))),enter);
            arm.PackWithRightHand(bench,wrist,Quaternion.Slerp(relaxed,palm*grip.Palm,enter),
                Smooth(.25f,.425f,t),grip);
            if(!picked && t>=.43f)
            {
                picked=true;
                SurveyFeedback.Tone(this,"snap",.75f);
            }
            if(picked)
            {
                var orientation=fromCase ? source : frame;
                stone.SetPositionAndRotation(contactPoint-orientation*pivot,orientation*TrayPose);
            }
            yield return null;
            t+=Time.deltaTime;
        }

        // Turn around the cell held between the fingertips. The preview can
        // rotate freely while the actual mineral stays steady until set-down.
        var carried=rest;
        var velocity=Vector3.zero;
        float overCase=fromCase ? 1 : 0;
        while(holding())
        {
            if(TerminalPause.BlocksGameplayInput || Time.timeScale<=0) { yield return null; continue; }
            var cell=aim();
            var target=cell.HasValue ? Above(cell.Value,initial*Quaternion.Euler(0,90*piece.QuarterTurns,0)) : rest;
            carried=Vector3.SmoothDamp(carried,target,ref velocity,.105f,1.45f);
            overCase=Mathf.MoveTowards(overCase,fromCase || cell.HasValue ? 1 : 0,Time.deltaTime*3);
            var frame=Quaternion.Slerp(tilt,initial,overCase);
            var handFrame=frame*Quaternion.Euler(0,overCase*approach,0);
            var wrist=carried+(handFrame*handOffset-frame*handOffset);
            arm.PackWithRightHand(bench,wrist,handFrame*grip.Palm,1,grip);
            var stoneFrame=fromCase ? source : frame;
            stone.SetPositionAndRotation(carried-frame*handOffset-stoneFrame*pivot,stoneFrame*TrayPose);
            yield return null;
        }

        var socket=destination();
        float yaw=socket.HasValue ? Mathf.DeltaAngle(startYaw,90*piece.QuarterTurns) : 0;
        var final=initial*Quaternion.Euler(0,startYaw+yaw,0);
        var to=(socket ?? start)+final*pivot+initial*handOffset;
        var above=to+bench.up*.165f;
        float arrive=Mathf.Clamp(Vector3.Distance(carried,above)/1.15f,.09f,.72f);
        // Cancelling near the tray can mean a very short path but a full
        // inspection roll. Give the forearm time to level the load first.
        var levelFrom=Quaternion.Slerp(tilt,initial,overCase);
        arrive=Mathf.Max(arrive,Quaternion.Angle(levelFrom,initial)/165f);
        float lower=.23f+Mathf.Abs(yaw)/510f;
        float contact=arrive+lower;
        bool seated=false;
        for(t=0; t<contact+.49f || !seated;)
        {
            if(TerminalPause.BlocksGameplayInput || Time.timeScale<=0) { yield return null; continue; }
            float travel=Smooth(0,arrive,t);
            float turn=Smooth(arrive,contact-.09f,t);
            float adjust=Mathf.Sin(Mathf.PI*turn)*Mathf.Clamp(yaw/90,-1,1);
            // The fingers roll the stone, with only a small follow-through
            // from the forearm even for a half turn.
            var level=Quaternion.Slerp(levelFrom,initial,travel);
            var frame=level*Quaternion.Euler(0,startYaw+yaw*turn,0);
            float approachYaw=Mathf.Lerp(overCase*approach,socket.HasValue ? (socket.Value==piece.TraySocket ? 0 : approach) : (fromCase ? approach : 0),travel);
            var handFrame=level*Quaternion.Euler(0,approachYaw+14*adjust,0);
            var center=Vector3.Lerp(carried-levelFrom*handOffset,above-initial*handOffset,travel)
                -bench.up*(.165f*Smooth(arrive+.04f,contact,t));
            var grasp=center+handFrame*handOffset;
            float exit=Smooth(contact+.13f,contact+.49f,t);
            var wrist=Vector3.Lerp(grasp+bench.up*(.092f*Smooth(contact+.035f,contact+.18f,t)),Away(grasp),exit);
            arm.PackWithRightHand(bench,wrist,Quaternion.Slerp(handFrame*grip.Palm,relaxed,exit),
                1-.21f*Mathf.Abs(adjust)-Smooth(contact+.035f,contact+.16f,t),grip);
            if(!seated)
            {
                stone.SetPositionAndRotation(center-frame*pivot,frame*TrayPose);
                if(t>=contact)
                {
                    seated=true;
                    if(socket.HasValue) putDown();
                    else SurveyFeedback.Tone(this,"snap",.5f);
                }
            }
            yield return null;
            t+=Time.deltaTime;
        }
        StopPacking();
    }

    SurveyLegs workingArm;
    internal void StopPacking()
    {
        if(workingArm) workingArm.EndPacking();
        workingArm=null;
    }

    public void Leave()
    {
        StopPacking();
        State=site.IsComplete ? Phase.Complete : Phase.Ready;
        Refresh();
    }
    void OnDisable()
    {
        StopPacking();
        if(!suit) return;
        suit.ClosePouch();
        suit=null;
        StopAllCoroutines();
        extension=0;
        SetIntake(0);
        if(Loaded<rocks.Length && rocks[Loaded]) rocks[Loaded].gameObject.SetActive(false);
        State=Phase.Stowed;
    }

    void OnEnable()
    {
        if(!bench || State!=Phase.Stowed) return;
        if(Loaded==rocks.Length) StartCoroutine(Analyze());
        else Refresh();
    }

    void OnDestroy()
    {
        if(site)site.Started-=Restart;
        if(metal)Destroy(metal);
        if(stone)Destroy(stone);
    }

    // The hit plane sits on the foam in the case. Its origin is the centre
    // of the 4x4 grid. The instrument display lives on the housing above it.
    public RectTransform Mount(GameObject plate,StoragePiece[] pieces)
    {
        State=Phase.Sorting;
        ClearTarget();
        Refresh();
        plate.GetComponent<Renderer>().enabled=false;
        if(plate.TryGetComponent<Collider>(out var collider))collider.enabled=false;
        plate.transform.localScale=Vector3.one;
        plate.transform.SetPositionAndRotation(bench.position,bench.rotation);
        var canvas=plate.GetComponentInChildren<Canvas>();
        var plane=(RectTransform)canvas.transform;
        plane.SetLocalPositionAndRotation(new(CaseX,.916f,TrackZ),Quaternion.Euler(90,0,0));
        const float unit=Pitch/89;
        plane.localScale=Vector3.one*unit;
        plane.sizeDelta=new Vector2(1800,700);
        canvas.worldCamera=eye;
        var grid=plate.GetComponentInChildren<GridManager>();
        ((RectTransform)grid.transform).anchoredPosition3D=Vector3.zero;
        for(int i=0;i<5;i++)
        {
            Vector3 rest=plane.InverseTransformPoint(bench.TransformPoint(Home(i)+Vector3.up*.094f));
            pieces[i].BindModel(rocks[i],rest,bench.TransformPoint(Home(i)),bench.rotation*TrayPose);
        }
        var panel=Panel("Packing display",new(0,1.201f,.004f),Quaternion.Euler(90,0,0),.0006f,new(900,292));
        panel.SetParent(plate.transform,true);
        SurveyGlass.Fit(panel,panel.sizeDelta,0,ShipGlassWear.PatternFor(bench));
        panel.gameObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();
        var telemetry=panel.gameObject.AddComponent<SurveyAirReadout>();
        telemetry.Bind(panel,player,0);
        panel.Find("Suit telemetry").GetComponent<RectTransform>().anchoredPosition=new(0,-112);
        Plate(panel,"Display",0,32,900,226,Well);
        Plate(panel,"Header",0,112,892,60,TerminalUI.Blue);
        Label(panel,"SAMPLE STORAGE",-423,112,430,57,39,Ink).rectTransform.pivot=new Vector2(0,.5f);
        return panel;
    }

    public void Resume()
    {
        State=Phase.Sorting;
        ClearTarget();
        Refresh();
    }

    public void Frame(Camera lens)
    {
        var pitch=Quaternion.Euler(84,0,0);
        float tangent=Mathf.Tan(lens.fieldOfView*.5f*Mathf.Deg2Rad);
        float distance=Mathf.Max(.72f/lens.aspect,.407f)/tangent+.15f;
        Vector3 target=new(.184f,1.03f,-.177f);
        lens.transform.SetPositionAndRotation(bench.TransformPoint(target-pitch*Vector3.forward*distance),bench.rotation*pitch);
    }
}
