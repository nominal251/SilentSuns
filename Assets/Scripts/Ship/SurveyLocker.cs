using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using SilentSuns.Menu;

public sealed class SurveyLocker : MonoBehaviour, Interactable
{
    internal static readonly string[] Tools = {"Intake","Reagent","Winch","Optics","Recorder"};
    private Transform module, band;
    private sealed class Rack
    {
        public SurveyLegs.EquipmentReach hand;
        public SurveyLocker active;
    }
    private Rack owner;
    private static readonly HashSet<string> prepared=new();
    // Contact on the outer corner of the casting. The microscope
    // has a shallower side wall than the encased cartridges.
    internal static Vector3 SideGrip(string id) => id switch
    {
        "Optics" => new Vector3(.184f, -.005f, -.069f),
        "Winch" => new Vector3(.193f, -.005f, -.109f),
        "Recorder" => new Vector3(.198f, -.005f, -.112f),
        _ => new Vector3(.195f, -.005f, -.104f)
    };

    private static Transform rack;
    private static Pose cabinMount;
    internal static void Deploy(GameObject walkways)
    {
        if (!rack) return;
        rack.SetPositionAndRotation(cabinMount.position,cabinMount.rotation);
        if (!walkways) return;
        // The rail rides the outside edge of the extended ramp. Leave the entire lane clear.
        foreach (var ramp in walkways.GetComponentsInChildren<Collider>())
        {
            if (ramp.name != "Boarding ramp") continue;
            var center = ramp.bounds.center;
            rack.SetPositionAndRotation(new Vector3(center.x, ramp.bounds.center.y+1.57f,
                ramp.bounds.min.z-.06f), Quaternion.Euler(0,180,0));
            // Bolt the case to the rail at both ends, allowing for the deck slope.
            var mesh = ramp.GetComponent<MeshFilter>();
            var finish = ramp.GetComponent<Renderer>();
            if (mesh && finish && !walkways.transform.Find("Locker support"))
                foreach (float x in new[] {-.95f,.95f})
                {
                    var post = new GameObject("Locker support");
                    post.transform.SetParent(walkways.transform,false);
                    float length = 1.59f+x*.256f;
                    post.transform.position = rack.position + new Vector3(x,-length*.5f,.065f);
                    post.transform.localScale = new Vector3(.079f,length,.082f);
                    post.AddComponent<MeshFilter>().sharedMesh = mesh.sharedMesh;
                    post.AddComponent<MeshRenderer>().sharedMaterial = finish.sharedMaterial;
                }
            break;
        }
    }
    public static bool Prepared(string id) => prepared.Contains(id);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register()
    {
        SceneManager.sceneLoaded-=Place;
        SceneManager.sceneLoaded+=Place;
    }

    static void Place(Scene scene,LoadSceneMode mode)
    {
        if(scene.name!=TerminalShipIntro.ShipScene)return;
        prepared.Clear();
        var wall=Instantiate(Resources.Load<GameObject>("StationKit/Locker"),new Vector3(3.006f,1.26f,-5.53f),Quaternion.Euler(0,90,0));
        SceneManager.MoveGameObjectToScene(wall,scene);
        rack=wall.transform;
        cabinMount=new Pose(rack.position,rack.rotation);
        var shared=new Rack();
        var web=Resources.Load<GameObject>("StationKit/DiskStand").transform.Find("Chassis/Sloping tray/Retainer1");
        for(int i=0;i<Tools.Length;i++)
        {
            var slot=new GameObject(Tools[i]);
            slot.transform.SetParent(wall.transform,false);
            slot.transform.localPosition=Vector3.right*((i-2)*.48f);
            slot.tag="Interactable";
            var hit=slot.AddComponent<BoxCollider>();
            hit.size=new Vector3(.414f,.45f,.372f);
            hit.center=new Vector3(0,.048f,-.024f);
            var clip=slot.AddComponent<SurveyLocker>();
            clip.owner=shared;
            clip.module=Instantiate(Resources.Load<GameObject>("StationKit/"+slot.name),slot.transform,false).transform;
            clip.band=Instantiate(web,slot.transform,false);
            clip.band.name="Safety strap";
            clip.Tension(1);
            // The same webbing runs back to the rails at each side.
            for(int side=-1;side<=1;side+=2)
            {
                var anchor=Instantiate(web,slot.transform,false);
                anchor.name=side<0?"Take-up reel":"Catch anchor";
                anchor.localPosition=new Vector3(.212f*side,.026f,-.217f);
                anchor.localRotation=Quaternion.Euler(0,90,0);
                anchor.localScale=new Vector3(95,126,104);
            }
        }
        DiskStand.Install(scene);
    }

    public void Interact(GameObject source)
    {
        if(owner.active || TerminalPause.BlocksGameplayInput || SceneSwap.IsBusy)return;
        owner.active=this;
        bool take=prepared.Add(name);
        if(!take)prepared.Remove(name);
        StartCoroutine(Slide(take));
    }
    public void StopInteract() {}
    void OnEnable()=>SceneSwap.ReturnedToShip+=Return;
    void OnDisable()=>SceneSwap.ReturnedToShip-=Return;
    void Return()
    {
        prepared.Remove(name);
        StopAllCoroutines();
        owner.active=null;
        owner.hand?.Hide();
        Tension(1);
        module.localPosition=Vector3.zero;
        module.localRotation=Quaternion.identity;
        module.gameObject.SetActive(true);
    }
    void Tension(float amount)
    {
        band.localPosition=new Vector3(-.212f,.026f,-.217f);
        band.localRotation=Quaternion.Euler(0,180,0);
        band.localScale=new Vector3(136.6f*Mathf.Lerp(.04f,1,amount),126,104);
    }
    void Sound(string clip,float volume)
    {
        var speaker=gameObject.AddComponent<AudioSource>();
        speaker.playOnAwake=false;
        speaker.outputAudioMixerGroup=GameAudio.EffectsGroup;
        speaker.clip=Resources.Load<AudioClip>("SurfaceFX/"+clip);
        speaker.volume=volume;
        speaker.Play();
        Destroy(speaker,speaker.clip.length+.1f);
    }
    private IEnumerator Slide(bool take)
    {
        var eye=Camera.main.transform;
        owner.hand??=new SurveyLegs.EquipmentReach(transform.parent,true);
        module.gameObject.SetActive(true);
        bool released=false,slid=false;
        for(float t=0;t<1;t+=Time.deltaTime/1.55f)
        {
            float u=take?t:1-t;
            float Ramp(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,u));
            float grip=Ramp(.30f,.508f);
            float drop=Ramp(.76f,1);
            if(!released && (take?u>=.245f:u<=.245f))
            {
                released=true;
                Sound(take?"ReceiverBack":"ReceiverDock",.42f);
            }
            if(!slid && (take?u>=.52f:u<=.76f))
            {
                slid=true;
                Sound(take?"ReceiverDraw":"ReceiverSlide",.48f);
            }
            Tension(1-Ramp(.27f,.48f));
            module.localPosition=Vector3.back*Ramp(.53f,.81f)*.342f+Vector3.down*drop*1.38f;
            module.localRotation=Quaternion.Euler(-12*drop,0,-8*drop);
            var press=Vector3.Lerp(new Vector3(.35f,-.54f,-.55f),new Vector3(.175f,.026f,-.227f),Ramp(0,.24f));
            press+=Vector3.back*(.05f*Ramp(.265f,.33f));
            var point=Vector3.Lerp(press,module.localPosition+module.localRotation*SideGrip(name),grip);
            float arc=Mathf.Sin(Mathf.PI*grip);
            point+=new Vector3(.073f,.021f,-.056f)*arc+Vector3.back*(.06f*Mathf.Sin(Mathf.PI*Ramp(0,.24f)));
            if((eye.position-transform.position).sqrMagnitude<1f)
            {
                owner.hand.Handle(module,Ramp(.34f,.51f),Ramp(.21f,.44f));
                owner.hand.PoseAt(transform,module,point,grip,Ramp(.353f,.525f),1-Ramp(0,.23f)+arc);
            }
            else owner.hand.Hide();
            yield return null;
        }
        owner.hand.Hide();
        Tension(take?0:1);
        module.gameObject.SetActive(!take);
        module.localPosition=Vector3.zero;
        module.localRotation=Quaternion.identity;
        owner.active=null;
    }
}
