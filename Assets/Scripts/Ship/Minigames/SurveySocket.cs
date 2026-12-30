using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed class SurveySocket : MonoBehaviour
{
    readonly Dictionary<string,Transform> parts=new();
    readonly Dictionary<string,Pose> rest=new();
    Transform module;
    SurveyLegs.EquipmentReach hands;
    public float Clearance {get; private set;}
    public bool AtControls {get;set;}
    public bool Busy {get;private set;}
    public string Tool {get;private set;}
    public Transform Part(string id)=>parts.TryGetValue(id,out var t)?t:null;

    public static SurveySocket Deploy(Transform tripod,string id,bool instant)
    {
        var socket=tripod.GetComponentInChildren<SurveySocket>(true);
        if(!socket){
            var receiver=Instantiate(Resources.Load<GameObject>("StationKit/Receiver"),tripod,false);
            socket=receiver.AddComponent<SurveySocket>();
            receiver.transform.localScale=Vector3.one/tripod.lossyScale.y;
            receiver.transform.localRotation=Quaternion.Euler(0,180,0);
            receiver.transform.localPosition=Vector3.left*.582f/tripod.lossyScale.y;
        }
        socket.ResetMount();
        if(id!=null) {
            if(instant) socket.Fit(id);
            else socket.Swap(id);
        }
        return socket;
    }

    void Remember(Transform root)
    {
        foreach(var t in root.Find("Chassis").GetComponentsInChildren<Transform>(true))
        {
            parts[t.name]=t;
            rest[t.name]=new Pose(t.localPosition,t.localRotation);
        }
    }
    void ResetMount()
    {
        StopAllCoroutines();
        ClearHand();
        Clearance=0;
        Busy=false;
        if(module){module.gameObject.SetActive(false);module.SetParent(null,true);Destroy(module.gameObject);}
        module=null;
        Tool=null;
        var latch=Part("Latch");
        if(latch)latch.localRotation=rest["Latch"].rotation;
        parts.Clear();rest.Clear();
        Remember(transform);
        Turn("Latch",Vector3.forward,-82);
    }
    void Fit(string id)
    {
        module=Instantiate(Resources.Load<GameObject>("StationKit/"+id),transform,false).transform;
        Tool=id;
        dial=62;
        switchAngle[0]=switchAngle[1]=switchAngle[2]=-43;
        Remember(module);
        Turn("Latch",Vector3.forward,0);
    }
    public void Turn(string name,Vector3 axis,float angle)
    {
        var t=Part(name);
        if(!t)return;
        var local=t.parent.InverseTransformDirection(transform.TransformDirection(axis));
        t.localRotation=Quaternion.AngleAxis(angle,local)*rest[name].rotation;
    }
    public void Shift(string name,Vector3 delta)
    {
        var t=Part(name);
        if(t)t.localPosition=rest[name].position+t.parent.InverseTransformVector(transform.TransformDirection(delta));
    }
    public void Swap(string id)
    {
        if(!Busy && (Tool!=null || id!=null))StartCoroutine(Slide(id));
    }
    void PoseHands(float phase)
    {
        float Ease(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,phase));
        float pull=Ease(.48f,.81f);
        float lower=Ease(.76f,1);
        module.localPosition=new Vector3(-.097f*lower,-.66f*lower,-.29f*pull-.024f*lower);
        module.localRotation=Quaternion.Euler(-11*lower,-6*lower,5*lower);
        float leverTurn=Ease(.155f,.305f);
        Turn("Latch",Vector3.forward,-82*leverTurn);
        Clearance=Ease(0,.25f)*(1-Ease(.81f,1));
        if(!AtControls){hands.Hide();return;}
        hands.Handle(module,Ease(.12f,.35f),Ease(.015f,.26f));
        var latch=Part("Latch");
        var lever=transform.InverseTransformPoint(latch.position+latch.up*.08f);
        float grab=Ease(.31f,.47f);
        float arc=Mathf.Sin(Mathf.PI*grab);
        float reach=Ease(0,.152f);
        var grip=SurveyLocker.SideGrip(Tool);
        var side=module.localPosition+module.localRotation*grip;
        var point=Vector3.Lerp(new Vector3(.32f,-.51f,-.31f),lever,reach);
        point+=new Vector3(.025f,0,-.045f)*Mathf.Sin(Mathf.PI*reach);
        point=Vector3.Lerp(point,side,grab)+new Vector3(.028f,.024f,-.058f)*arc;
        hands.TurnControl(transform,point,69-82*leverTurn,1,1,0,module,grab);
    }
    IEnumerator Slide(string id)
    {
        ClearHand();
        Busy=true;
        bool attach=Tool==null;
        if(attach) Fit(id);
        hands??=new SurveyLegs.EquipmentReach(transform,true);
        bool clicked=false,sliding=false;
        for(float t=0;t<1;t+=Time.deltaTime/1.44f)
        {
            float phase=attach?1-t:t;
            PoseHands(phase);
            if(!clicked && (attach?phase<=.16f:phase>=.28f)){
                ShipPanelAudio.Motion(this,"ReceiverDock",.53f,attach?1.07f:.87f);
                clicked=true;
            }
            if(!sliding && (attach?phase<=.79f:phase>=.48f)){
                ShipPanelAudio.Motion(this,"ReceiverSlide",.6f,attach?.97f:.83f);
                sliding=true;
            }
            yield return null;
        }
        if(!attach) ResetMount();
        else{
            module.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
            Turn("Latch",Vector3.forward,0);
        }
        hands.Hide();
        Clearance=0;
        Busy=false;
    }
    public string Hit(Ray ray)
    {
        float range=3;
        string nameHit=null;
        foreach(var entry in parts)
            if(entry.Value.TryGetComponent<BoxCollider>(out var c) && c.Raycast(ray,out var hit,range)){
                range=hit.distance; nameHit=entry.Key;
            }
        return nameHit;
    }
    // Keep the glove at the panel between adjacent presses. A second input
    // can wait through the rebound, but never crosses into the next task.
    string key, queued, hovering;
    int action, nextAction;
    bool pressed, showing;
    float dwell, stroke, roll, grasp, twist, jaw, startAngle;
    Vector3 pad, velocity;
    readonly float[] switchAngle={-43,-43,-43};
    float dial;
    static readonly Vector3 restHand=new(.27f,-.54f,-.33f);
    public bool Operating=>key!=null;

    public void SelectControl(string id,int k)
    {
        if(!AtControls || Busy || !Part(id))return;
        if(key!=null){queued=id;nextAction=k;return;}
        key=id;
        action=k;
    }
    public void Hover(string id)=>hovering=id;
    public void ClearHand()
    {
        if(key!=null)Shift(key,Vector3.zero);
        key=queued=hovering=null;
        pressed=showing=false;
        stroke=dwell=grasp=twist=jaw=0;
        velocity=Vector3.zero;
        hands?.Hide();
    }
    Vector3 TouchPoint(string id)
    {
        var t=Part(id);
        var at=transform.InverseTransformPoint(t.position);
        if(id=="Focus")return at;
        if(id.StartsWith("Link"))
            return transform.InverseTransformPoint(t.position+t.up*.041f)-Vector3.forward*.008f;
        return at+Vector3.back*.018f;
    }
    public void AnimateControl(FieldWorkstation site)
    {
        if(Busy || !AtControls)return;
        float dt=Time.deltaTime;
        if(dt<=0)return;
        var id=key??hovering;
        if(id!=null) dwell=.52f;
        else if(!showing)return;
        else dwell-=dt;
        if(!showing){
            showing=true;
            pad=restHand;
            roll=46;
            hands??=new SurveyLegs.EquipmentReach(transform,true);
        }
        var target=pad;
        bool dialKey=id=="Focus";
        bool toggle=id!=null && id.StartsWith("Link");
        bool turn=dialKey || toggle;
        // Open across the last few centimetres before taking a pinch grip.
        float closing=turn ? 1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.07f,.21f,
            Vector3.Distance(pad,TouchPoint(id)))) : 0;
        grasp=Mathf.MoveTowards(grasp,closing,dt*7.6f);
        jaw=Mathf.MoveTowards(jaw,toggle?1:0,dt*9);
        if(id!=null){
            var contact=TouchPoint(id);
            float gap=key==null?.048f:0;
            if(key==null)contact+=new Vector3(.023f,-.027f,0);
            target=contact+Vector3.back*gap;
            float across=Vector2.Distance(pad,target);
            target.z-=Mathf.Min(.078f,across*.68f);
            if(key!=null){
                if(!pressed && (!turn || closing==1) && grasp==closing && (contact-pad).sqrMagnitude<.00013f){
                    pressed=true;
                    int stage=site.stage;
                    startAngle=dial;
                    site.Contact(action);
                    if(!site.Ready || site.stage!=stage || site.IsComplete)queued=null;
                    if(!dialKey)ShipPanelAudio.Motion(this,"ReceiverDock",.22f,turn?.95f:1.24f);
                }
                if(pressed){
                    stroke=Mathf.Min(1,stroke+dt/(dialKey?.206f:turn?.17f:.113f));
                    float depth=Mathf.Sin(stroke*Mathf.PI);
                    if(dialKey){
                        // Roll the wrist on the same spindle as the knob.
                        dial=Mathf.SmoothStep(startAngle,site.setting*31,stroke);
                        twist=dial-startAngle;
                    }
                    else if(!toggle)Shift(id,Vector3.forward*(depth*.008f));
                    target=TouchPoint(id);
                    pad=target;
                    velocity=Vector3.zero;
                    if(stroke>=1){
                        if(!turn)Shift(id,Vector3.zero);
                        pressed=false;
                        stroke=0;
                        key=queued;
                        action=nextAction;
                        queued=null;
                        pad+=Vector3.back*(turn?.027f:.018f);
                        target=pad+Vector3.back*.014f;
                    }
                }
            }
        }
        else if(dwell<0)target=restHand;
        else target=Vector3.Lerp(pad,new Vector3(pad.x+.027f,-.185f,-.283f),Mathf.Clamp01(dt*4));
        if(!pressed)twist=Mathf.MoveTowards(twist,0,dt*300);
        pad=Vector3.SmoothDamp(pad,target,ref velocity,.057f,3.75f,dt);
        if(id==null && pad.y<-.465f){ClearHand();return;}
        float lift=Mathf.InverseLerp(-.11f,-.5f,pad.y);
        roll=Mathf.MoveTowards(roll,Mathf.Lerp(72,58,Mathf.InverseLerp(-.13f,.17f,pad.x)),dt*215);
        if(grasp>0)hands.TurnControl(transform,pad,twist-12+12*jaw,jaw,Mathf.SmoothStep(0,1,grasp),roll);
        else hands.Point(transform,transform.TransformPoint(pad),Mathf.Sin(Mathf.PI*stroke),roll,lift);
    }

    public void Drive(FieldWorkstation site)
    {
        if(Busy)return;
        if(Tool=="Winch"){
            Turn("Reel",Vector3.forward,site.ProbeDepth*181);
            Turn("HeatNeedle",Vector3.forward,120-site.value*2.4f);
            Shift("DepthTab",Vector3.right*(site.setting*.0247f));
        }
        if(Tool=="Optics"){
            if(!pressed || key!="Focus")dial=site.setting*31;
            Turn("Focus",Vector3.forward,dial);
            Turn("Turret",Vector3.up,120*site.zoom);
            Shift("Specimen",Vector3.up*(site.setting*.0017f));
        }
        if(Tool=="Recorder"){
            for(int i=0;i<3;i++){
                bool connected=(i==0?site.left:i==1?site.middle:site.right)==i%2;
                switchAngle[i]=Mathf.MoveTowards(switchAngle[i],connected?0:-43,Time.deltaTime*385);
                Turn("Link"+i,Vector3.right,switchAngle[i]);
                Part("Pilot"+i).gameObject.SetActive(connected);
            }
            if(site.stage>0){
                Turn("TakeSpool",Vector3.forward,Time.time*122);
                Turn("FeedSpool",Vector3.forward,Time.time*97);
            }
        }
    }
}
