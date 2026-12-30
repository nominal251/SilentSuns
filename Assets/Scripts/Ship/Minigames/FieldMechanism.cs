using System.Collections.Generic;
using UnityEngine;

// Local axes of the mounting frame: +Y up, -Z toward the operator.
public sealed class FieldMechanism : MonoBehaviour
{
    public enum Assembly { IceBorer, ProbeBay, LandingGear }
    public Assembly kind;
    public Material readyLamp;
    public AudioClip click, latch;
    public bool Complete { get; private set; }
    public float Progress { get; private set; }
    public int Pressure { get; private set; }
    public float Overload { get; private set; }
    public int Failures { get; private set; }
    public bool Released { get; private set; }
    public int Target => Progress < .35f ? 3 : Progress < .7f ? 2 : 4;
    readonly int[] level = new int[3];
    readonly float[] travel = new float[3];
    static readonly string[] Struts = {"Port","Nose","Starboard"};
    readonly Dictionary<string,Transform> parts = new();
    readonly Dictionary<string,Pose> rest = new();
    AudioSource sound;
    Material original;
    Renderer pilot;
    int slot;
    float dial, lever, spin, height, slider, extension, strike, blink;
    string pressed;
    int valveDirection;

    void Awake()
    {
        foreach(var t in GetComponentsInChildren<Transform>(true))
        {
            parts[t.name]=t;
            rest[t.name]=new Pose(t.localPosition,t.localRotation);
        }
        sound=GetComponent<AudioSource>();
        foreach(var r in GetComponentsInChildren<MeshRenderer>())
        {
            var materials=r.sharedMaterials;
            for(int i=0;i<materials.Length;i++)
                if(materials[i].name=="Warning indicator")
                {
                    pilot=r; slot=i; original=materials[i]; break;
                }
        }
        ResetMachine();
    }

    public void SetGearReady()
    {
        if (kind != Assembly.LandingGear) return;
        for (int i=0;i<3;i++) { level[i]=3; travel[i]=3; }
        Complete=true;
        Display(0);
    }

    public void ResetMachine()
    {
        Complete=Released=false;
        Progress=Overload=spin=lever=height=extension=strike=blink=0;
        Pressure=Failures=0;
        dial=0;
        slider=3;
        pressed="";
        level[0]=1;
        level[1]=3;
        level[2]=2;
        for(int i=0;i<3;i++) travel[i]=level[i];
        if(kind==Assembly.IceBorer)parts["IcePlug"].gameObject.SetActive(false);
        Display(0);
    }

    void Lamp(bool lit)
    {
        if(!pilot)return;
        var mats=pilot.sharedMaterials;
        mats[slot]=lit ? readyLamp : original;
        pilot.sharedMaterials=mats;
    }

    void Reject()
    {
        Failures++;
        blink=.45f;
        if(sound && click) { sound.pitch=.58f; sound.PlayOneShot(click); }
    }

    // Right click reverses a wheel or bleeds down a strut.
    public bool Operate(string control, int direction=1)
    {
        if(Complete || !parts.ContainsKey(control))return false;
        int delta=direction<0 ? -1 : 1;
        switch(kind)
        {
            case Assembly.IceBorer:
                if(control=="Regulator")Pressure=Mathf.Clamp(Pressure+delta,0,6);
                else if(control=="Brake")Pressure=0;
                else if(control=="Eject" && Progress>=1) { Pressure=0;Complete=true; }
                else {Reject();return false;}
                break;
            case Assembly.ProbeBay:
                if(control=="Clutch")Released=!Released;
                else if(!Released) {Reject();return false;}
                else if(control=="LeftTrim" || control=="RightTrim")
                {
                    int i=control=="LeftTrim"?0:1;
                    level[i]=Mathf.Clamp(level[i]+delta,0,4);
                }
                else if(control=="Cycle" && level[0]==2 && level[1]==2)Complete=true;
                else {Reject();return false;}
                break;
            case Assembly.LandingGear:
                if(control=="HandPump")Pressure=Mathf.Min(4,Pressure+1);
                else
                {
                    int i=System.Array.FindIndex(Struts,s=>s+"Valve"==control);
                    if(i<0 || (delta>0 && Pressure==0) || level[i]+delta is <0 or >4)
                    { Reject(); return false; }
                    if(delta>0) Pressure--;
                    level[i]+=delta;
                    Complete=level[0]==3 && level[1]==3 && level[2]==3;
                }
                break;
        }
        strike=1;
        pressed=control;
        valveDirection=delta;
        if(sound && click) { sound.pitch=1; sound.PlayOneShot(Complete && latch ? latch : click); }
        return true;
    }

    void Shift(string id,float x,float y,float z)
    {
        var t=parts[id];
        var v=transform.TransformVector(x,y,z);
        t.localPosition=rest[id].position+t.parent.InverseTransformVector(v);
    }
    void Turn(string id,float angle,bool vertical=false)
    {
        var t=parts[id];
        var axis=t.parent.InverseTransformDirection(vertical ? transform.up : transform.forward);
        t.localRotation=Quaternion.AngleAxis(angle,axis)*rest[id].rotation;
    }
    bool lastLit;
    bool first=true;
    public void Tick(float dt)
    {
        blink=Mathf.Max(0,blink-dt);
        if(kind==Assembly.IceBorer && Progress<1)
        {
            spin+=Pressure*dt*155;
            if(Pressure==Target) Progress=Mathf.Min(1,Progress+dt*.17f);
            Overload=Mathf.Clamp01(Overload+(Pressure>Target?.83f:-.44f)*dt);
            if(Overload>=1)
            {
                Pressure=0; Progress=Overload=0;
                Reject();
            }
            if(Progress==1)Pressure=0;
        }
        Display(dt);
    }
    void Display(float dt)
    {
        for(int i=0;i<3;i++) travel[i]=Mathf.MoveTowards(travel[i],level[i],dt*5);
        strike=Mathf.Max(0,strike-dt*2.6f);
        float push=Mathf.Sin(strike*Mathf.PI);
        if (kind==Assembly.LandingGear) push*=push;
        dial=Mathf.MoveTowards(dial,Pressure,dt*9);
        bool lit=Complete;
        switch(kind)
        {
            case Assembly.IceBorer:
                slider=Mathf.MoveTowards(slider,Target,dt*5);
                Turn("FeedNeedle",120-40*dial);
                Turn("FeedBand",120-40*slider);
                Turn("Regulator",-55*dial);
                Turn("Auger",spin,true);
                height=Mathf.MoveTowards(height,Complete ? 0 : Progress,dt*.86f);
                Shift("Carriage",0,-height*.127f,0);
                Shift("Brake",0,0,pressed=="Brake"?.009f*push:0);
                Shift("Eject",0,0,pressed=="Eject"?.009f*push:0);
                var plug=parts["IcePlug"].gameObject;
                if(Complete && !plug.activeSelf)plug.SetActive(true);
                Shift("IcePlug",0,-height*.127f,0);
                lit=Progress>=1;
                break;
            case Assembly.ProbeBay:
                lever=Mathf.MoveTowards(lever,Released?1:0,dt*3);
                Turn("Clutch",lever*96);
                if(Complete && travel[0]==2 && travel[1]==2)extension=Mathf.Min(1,extension+dt*.59f);
                float slide=Mathf.SmoothStep(0,.201f,Mathf.InverseLerp(.25f,1,extension));
                float outwards=-Mathf.SmoothStep(0,.078f,Mathf.InverseLerp(0,.25f,extension));
                for(int i=0;i<2;i++)
                {
                    var side=i==0?"Left":"Right";
                    Shift(side+"Track",0,(travel[i]-2)*.024f,0);
                    Shift(side+"Door",i==0?-slide:slide,0,outwards);
                    Turn(side+"Trim",(2-travel[i])*95);
                }
                Shift("Cycle",0,0,pressed=="Cycle"?push*.008f:0);
                lit=Released && travel[0]==2 && travel[1]==2;
                break;
            case Assembly.LandingGear:
                Turn("OilNeedle",120-dial*60);
                Turn("HandPump",pressed=="HandPump"?push*41:0);
                for(int i=0;i<3;i++)
                {
                    Shift(Struts[i]+"Ram",0,(3-travel[i])*.0274f,0);
                    string key=Struts[i]+"Valve";
                    Turn(key,pressed==key?push*valveDirection*36:0);
                }
                break;
        }
        if(blink>0 || Overload>.1f) lit=Mathf.Repeat(blink+Overload,.22f)>.11f;
        if(first || lastLit!=lit){Lamp(lit);first=false;lastLit=lit;}
    }
}
