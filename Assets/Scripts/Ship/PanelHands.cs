using UnityEngine;

// One reach, contact and release per physical action. Positions are in the
// mounting plate's frame, so moving a cabinet also moves its grip targets.
internal sealed class PanelHands
{
    readonly Transform plate;
    readonly System.Action<int> contact;
    SurveyLegs.EquipmentReach gloves;
    float clock, hold;
    int queued = -1;
    float nextHold;
    const float Approach = .31f, Retreat = .26f;
    public int Active { get; private set; } = -1;
    public bool Busy => Active >= 0;
    public bool Contact => Busy && clock >= Approach;
    public float Travel => Mathf.Clamp01((clock-Approach)/hold);
    public float Reach => Mathf.Clamp01(Mathf.Min(clock/Approach,(Approach+hold+Retreat-clock)/Retreat));
    public static float Ease(float a,float b,float t) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));

    public PanelHands(Transform plate,System.Action<int> contact)
    {
        this.plate=plate;
        this.contact=contact;
    }

    public void Begin()
    {
        gloves ??= new SurveyLegs.EquipmentReach(plate,true,true);
    }

    public void Request(int control,float seconds)
    {
        if (Busy)
        {
            if (queued<0 && (control!=Active || Contact))
            {
                queued=control;
                nextHold=seconds;
            }
            return;
        }
        Active=control;
        hold=seconds;
        clock=0;
    }

    public void Tick(float dt)
    {
        if (!Busy) return;
        bool before=!Contact;
        clock+=dt;
        if (before && Contact) contact(Active);
        if (clock<Approach+hold+Retreat) return;
        gloves.Hide();
        Active=-1;
        if (queued<0) return;
        Request(queued,nextHold);
        queued=-1;
    }

    public void Grip(Vector3 point, bool left, float degrees=0, bool vertical=false, float amount=-1)
    {
        float t=amount<0 ? Reach : amount;
        if (t<=0) { gloves.Hide(); return; }
        gloves.WorkGrip(plate,plate.TransformPoint(point),degrees,vertical,left,
            Ease(0,.87f,t),Ease(.63f,1,t));
    }

    public void Press(Vector3 point)
    {
        float t=Ease(0,1,Reach);
        var offset=new Vector3(.24f,-.35f,-.29f)*(1-t);
        offset.z-=.05f*Mathf.Sin(t*Mathf.PI);
        gloves.Point(plate,plate.TransformPoint(point+offset),Contact ? 1 : 0,22,1-t,anchored:true);
    }

    public void Cancel()
    {
        queued=Active=-1;
        gloves?.Hide();
    }
}
