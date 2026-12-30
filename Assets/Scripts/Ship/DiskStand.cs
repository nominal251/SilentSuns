using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class DiskStand : MonoBehaviour
{
    FloppyDisk disk;
    PhysicsInteractable carry;
    Rigidbody body;
    Transform belt;
    Vector3 seat;
    Quaternion angle;
    bool secured;
    float extension;
    sealed class Handler
    {
        public SurveyLegs.EquipmentReach hand;
        public DiskStand active;
    }
    Handler handler;
    internal bool InHand=>handler.active==this;
    Transform eye;
    float start, release;
    bool caught, clipped, fromTray;
    Vector3 holdOrigin;
    Quaternion holdAngle;
    const float GripTime=.58f;
    Vector3 letGo;
    Quaternion letGoAngle;

    public static void Install(Scene scene)
    {
        var stand=Instantiate(Resources.Load<GameObject>("StationKit/DiskStand"),new Vector3(2.154f,.109f,-2.646f),Quaternion.Euler(0,90,0));
        SceneManager.MoveGameObjectToScene(stand,scene);
        var tray=stand.transform.Find("Chassis/Sloping tray");
        var occupied=new bool[10];
        var shared=new Handler();
        foreach(var disk in FindObjectsByType<FloppyDisk>())
        {
            const string prefix="FloppyDisk ";
            if(disk.gameObject.scene!=scene || !disk.name.StartsWith(prefix) ||
                !int.TryParse(disk.name.Substring(prefix.Length),out int n) || n<1 || n>9 ||
                occupied[n] || disk.IsInserted)continue;
            occupied[n]=true;
            var dock=stand.AddComponent<DiskStand>();
            dock.disk=disk;
            disk.Stand=dock;
            dock.handler=shared;
            dock.body=disk.GetComponent<Rigidbody>();
            dock.carry=disk.GetComponent<PhysicsInteractable>();
            dock.belt=tray.Find("Retainer"+n);
            var face=Quaternion.LookRotation(-tray.forward,tray.up);
            var center=stand.transform.position+face*new Vector3(((n-1)%3-1)*.376f,((n-1)/3-1)*.391f,-.016f);
            dock.angle=face*Quaternion.Euler(0,-90,0);
            dock.seat=center-dock.angle*Vector3.Scale(disk.GetComponent<BoxCollider>().center,disk.transform.lossyScale);
            dock.Secure();
            dock.extension=1;
        }
        for(int i=1;i<=9;i++){
            var belt=tray.Find("Retainer"+i);
            if(!occupied[i])belt.localScale=new Vector3(.045f,1,1);
        }
    }
    void Secure()
    {
        body.isKinematic=true;
        disk.transform.SetPositionAndRotation(seat,angle);
        secured=true;
    }
    internal void BeginReach(Transform grip)
    {
        var camera=grip.GetComponentInParent<Camera>();
        if(!camera || grip==camera.transform)return;
        eye=camera.transform;
        handler.hand??=new SurveyLegs.EquipmentReach(transform);
        handler.active=this;
        start=Time.time;
        release=-1;
        fromTray=secured;
        clipped=caught=false;
        holdOrigin=body.position;
        holdAngle=body.rotation;
    }

    // Keep the player's wheel and rotation controls. Pull from the tray
    // only after releasing the catch and getting a grip on the label edge.
    internal bool Follow(Transform grip,ref Vector3 target,ref Quaternion rotation)
    {
        if(!InHand || !eye)return false;
        float age=Time.time-start;
        // A released retainer presents just this disk far enough for the
        // fingertips to curl behind it without crossing the next slot.
        if(fromTray && age<GripTime){
            float slide=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.31f,.45f,age));
            holdOrigin=seat-angle*Vector3.right*(.092f*slide);
            if(slide>0)body.MovePosition(holdOrigin);
            return true;
        }
        float blend=Mathf.SmoothStep(0,1,(age-GripTime)/.27f);
        var offset=grip.localPosition+new Vector3(-.172f,.045f,.115f);
        target=Vector3.Lerp(holdOrigin,eye.TransformPoint(offset),blend);
        rotation=Quaternion.Slerp(holdAngle,grip.rotation*Quaternion.Euler(14,-7,0)*Quaternion.Euler(0,-90,0),blend);
        return false;
    }
    internal void Feed()
    {
        release=Time.time;
        letGo=disk.transform.position;
        letGoAngle=disk.transform.rotation;
    }
    void ReleaseGlove()
    {
        handler.hand.Hide();
        handler.active=null;
    }
    void AnimateGrip()
    {
        if(!eye || !disk){ReleaseGlove();return;}
        float age=Time.time-start;
        if(!carry.IsCarried && !disk.IsInserted && release<0)Feed();
        float away=release<0?0:(Time.time-release)/.36f;
        if(away>=1){ReleaseGlove();return;}
        if(release>=0)age=release-start;
        float Ease(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,age));
        var face=(release<0?disk.transform.rotation:letGoAngle)*Quaternion.Euler(0,90,0);
        var point=(release<0?disk.transform.position:letGo)+face*new Vector3(.195f,.03f,-.0335f);
        float turn=1, close=1, lift=0;
        if(fromTray && age<GripTime)
        {
            if(!clipped && age>=.245f && release<0){
                clipped=true;
                ShipPanelAudio.Motion(this,"ReceiverBack",.43f);
            }
            var catchPoint=disk.transform.position+face*new Vector3(.126f,.182f,-.024f);
            float reach=Ease(0,.245f);
            var touch=Vector3.Lerp(eye.TransformPoint(.28f,-.46f,.24f),catchPoint,reach);
            touch+=eye.TransformDirection(.034f,0,-.06f)*Mathf.Sin(Mathf.PI*reach);
            turn=Ease(.282f,.505f);
            close=Ease(.307f,.515f);
            // Wrap outside the rim first. Slide in only after the fingers
            // have cleared the rear face.
            float arc=Mathf.Sin(Mathf.PI*Ease(.26f,.48f));
            float outside=Ease(.26f,.419f)*(1-Ease(.49f,GripTime));
            point=Vector3.Lerp(touch,point,turn)+face*new Vector3(.084f*outside,.016f*arc,-.053f*arc);
            lift=1-reach+arc;
        }
        if(!caught && release<0 && age>=GripTime){
            caught=true;
            ShipPanelAudio.Motion(this,"ReceiverSlide",.36f,1.16f);
        }
        if(!fromTray){
            float reach=Ease(0,GripTime);
            point=Vector3.Lerp(eye.TransformPoint(.25f,-.45f,.24f),point,reach);
            close=Ease(.10f,.36f);
            point+=face*Vector3.right*(.135f*Mathf.Sin(Mathf.PI*reach));
            lift=1-reach;
        }
        float retreat=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.23f,1,away));
        point+=face*Vector3.right*(.092f*Mathf.SmoothStep(0,1,away*3.7f));
        point=Vector3.Lerp(point,eye.TransformPoint(.34f,-.57f,.31f),retreat)+
            eye.TransformDirection(.025f,.009f,-.023f)*Mathf.Sin(Mathf.PI*away);
        // Roll clear without extending the fingers into the reader.
        face=Quaternion.Slerp(face,eye.rotation*Quaternion.Euler(-7,5,32),retreat);
        float open = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.12f,.64f,away));
        handler.hand.Pinch(eye,face,point,turn,close*(1-.65f*open),lift+retreat);
    }
    void OnDisable()
    {
        if(handler!=null && InHand)ReleaseGlove();
    }
    void LateUpdate()
    {
        if(InHand)AnimateGrip();
        if(!disk || disk.IsInserted || disk.IsHeld)secured=false;
        else if(carry.IsCarried){
            if(!InHand || clipped)secured=false;
        }
        else if(!body.isKinematic && (body.position-seat).sqrMagnitude<.045f){
            Secure();
            if(InHand && caught)ShipPanelAudio.Motion(this,"ReceiverDock",.44f);
        }
        extension=Mathf.MoveTowards(extension,secured?1:0,Time.deltaTime*8);
        belt.localScale=new Vector3(Mathf.Lerp(.045f,1,Mathf.SmoothStep(0,1,extension)),1,1);
        if(!disk && extension==0) enabled=false;
    }
}
