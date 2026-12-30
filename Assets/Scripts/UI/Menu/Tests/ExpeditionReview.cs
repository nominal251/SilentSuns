using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.InputSystem;
using NUnit.Framework;
using Switch=UnityEngine.UI.Button;

namespace SilentSuns.Menu.Tests
{
    public partial class TerminalMenuTests
    {
        [UnityTest]
        public IEnumerator ExpeditionStationsAndArchive()
        {
            yield return LoadSurface("AcidSprings");
            var sites=Object.FindObjectsByType(GameplayType("FieldWorkstation")).Cast<Component>().ToArray();
            Assert.AreEqual(2,sites.Length);
            Assert.IsNull(GameObject.Find("PhysicsObjectTest"));
            Assert.IsNull(GameObject.Find("PhysicsObjectTest (1)"));
            var player=SurfacePlayer();
            var body=player.GetComponent<Rigidbody>();
            body.detectCollisions=true;
            var state=TerminalGameSession.Manager.Resources;
            Assert.IsFalse(state.ReadPlantArchive || state.ExaminedSpring);
            void Shot(string id)=>Object.Destroy(CaptureGameplay(id));
            foreach(var site in sites.OrderBy(x=>x.name))
            {
                bool plant=site.name=="Plant switchboard";
                var loc=site.transform.position;
                Debug.Log("Expedition site "+site.name+" "+loc);
                var eye=loc+(plant?Vector3.forward:Vector3.back)*1.7f+Vector3.up*1.15f;
                body.position=player.transform.position=eye;
                Physics.SyncTransforms();
                yield return new WaitForSeconds(.55f);
                var cycle=site.GetComponent(GameplayType("SurveyScan"));
                Assert.IsNotNull(cycle,site.name);
                var manager=ReadMember(site,"manager");
                var tripod=(Transform)ReadMember(manager,"tripod");
                var cam=Camera.main;
                var old=cam.transform.position;
                cam.transform.position=loc+(plant?Vector3.forward:Vector3.back)*6+Vector3.up*3;
                cam.transform.LookAt(loc+Vector3.up);
                Shot(plant?"Plant-wide":"Spring-wide");
                cam.transform.position=old;
                Camera.main.transform.LookAt(tripod.Find("Monitor/Screen").GetComponent<Renderer>().bounds.center);
                Shot(plant?"Plant-site":"Spring-site");
                yield return Press(Key.F);
                Assert.AreEqual("Scanning",ReadMember(cycle,"State").ToString());
                yield return new WaitForSeconds(.45f);
                if(plant)
                {
                    body.position=player.transform.position=eye+Vector3.forward*5;
                    cam.transform.rotation=Quaternion.Euler(38,180,0);
                    Physics.SyncTransforms();
                    yield return new WaitForSeconds(.8f);
                    yield return Press(Key.M);
                    yield return new WaitForSecondsRealtime(.75f);
                    var panel=(GameObject)ReadMember(SurfaceMap(),"trackerPanel");
                    Shot("Timer-menu");
                    Assert.IsTrue(panel.activeInHierarchy,"Receiver should be available while away from plant");
                    var category=panel.GetComponentsInChildren<Switch>().Single(b=>b.name=="Track Objective");
                    UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(category.gameObject);
                    yield return Press(Key.Enter);
                    yield return new WaitForSecondsRealtime(.35f);
                    Shot("Timer");
                    var row=panel.GetComponentsInChildren<Switch>().Single(b=>b.name==TaskRowName(site));
                    Assert.IsTrue(row.GetComponentsInChildren<TMPro.TMP_Text>().Any(t=>t.text.StartsWith("00:")));
                    UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(row.gameObject);
                    yield return Press(Key.Enter);
                    body.position=player.transform.position=eye;
                    Physics.SyncTransforms();
                    yield return new WaitForSecondsRealtime(.4f);
                    cam.transform.LookAt(tripod.Find("Monitor/Screen").GetComponent<Renderer>().bounds.center);
                }
                TestField(cycle,"elapsed",(float)ReadMember(cycle,"duration")-.1f);
                yield return new WaitForSeconds(.22f);
                yield return Press(Key.F);
                yield return new WaitForSeconds(.55f);
                Assert.AreEqual("Analyzing",ReadMember(cycle,"State").ToString());
                var buttons=(Switch[])ReadMember(site,"keys");
                var socket=(Component)ReadMember(site,"socket");
                IEnumerator Settled()
                {
                    float timeout=Time.realtimeSinceStartup+6;
                    while((bool)ReadMember(socket,"Operating") || (bool)ReadMember(socket,"Busy")){
                        Assert.Less(Time.realtimeSinceStartup,timeout,"Hand did not release the control");
                        yield return null;
                    }
                    // Allow the panel to re-enable its buttons and rebuild the
                    // world-space raycast targets after the rail stops.
                    yield return null;
                    yield return null;
                    Canvas.ForceUpdateCanvases();
                }
                IEnumerator Operate(string part){
                    Physics.SyncTransforms();
                    var handle=socket.GetComponentsInChildren<BoxCollider>().Single(c=>c.name==part);
                    var ray=cam.ScreenPointToRay(cam.WorldToScreenPoint(handle.bounds.center));
                    Assert.AreEqual(part,Call(socket,"Hit",ray));
                    Call(site,"ControlRay",ray,false);
                    Assert.IsTrue((bool)ReadMember(socket,part=="Latch"?"Busy":"Operating"),part);
                    yield return Settled();
                }
                Shot(plant?"Plant-socket":"Spring-socket");
                yield return Operate("Latch");
                Assert.AreEqual(plant?"Recorder":"Winch",ReadMember(socket,"Tool"));
                IEnumerator KeyAt(int k)
                {
                    Assert.IsTrue(buttons[k].gameObject.activeInHierarchy,buttons[k].name);
                    ClickInstrumentKey(buttons[k],Camera.main);
                    Assert.IsTrue((bool)ReadMember(socket,"Operating"));
                    yield return Settled();
                }
                if(plant)
                {
                    Shot("Plant");
                    yield return KeyAt(3);Assert.AreEqual(0,ReadMember(site,"stage"));
                    yield return Operate("Link0");yield return Operate("Link1");yield return Operate("Link2");yield return Operate("Power");
                    Assert.AreEqual(1,ReadMember(site,"stage"));
                    yield return KeyAt(3);
                    yield return null; yield return null;
                    Shot("Archive");
                    Assert.IsFalse(state.ReadPlantArchive);
                    yield return KeyAt(3);
                    Assert.IsTrue(state.ReadPlantArchive);
                }
                else
                {
                    var geyser=(Component)ReadMember(site,"vent");
                    float until=Time.time+11;
                    while((bool)ReadMember(site,"Hazard") && Time.time<until)yield return null;
                    yield return KeyAt(0);
                    TestField(geyser,"elapsed",.01f);
                    yield return new WaitForSeconds(.45f);
                    Assert.IsTrue((bool)ReadMember(site,"Hazard"));
                    Shot("Warning");
                    yield return new WaitForSeconds(2.5f);
                    Assert.AreEqual(0,ReadMember(site,"setting"));
                    yield return new WaitForSeconds(4.1f);
                    TestField(geyser,"elapsed",-12f);
                    var key=(Transform)Call(socket,"Part","Lower");
                    var rest=key.localPosition;
                    var ray=cam.ScreenPointToRay(cam.WorldToScreenPoint(key.GetComponent<BoxCollider>().bounds.center));
                    Call(site,"ControlRay",ray,false);
                    Assert.AreEqual(0,ReadMember(site,"setting"),"Wait for fingertip contact");
                    float limit=Time.time+2;
                    while((int)ReadMember(site,"setting")==0 && Time.time<limit)yield return null;
                    Assert.AreEqual(1,ReadMember(site,"setting"));
                    Assert.AreNotEqual(rest,key.localPosition,"Key travels at contact");
                    yield return Settled();
                    Assert.AreEqual(rest,key.localPosition,"Key returns after release");
                    yield return Operate("Lower");
                    yield return Operate("Lower");
                    yield return new WaitForSeconds(4.55f);
                    Shot("Spring");
                    var tip=((Transform)Call(socket,"Part","Thermocouple")).position;
                    Assert.IsTrue(Physics.OverlapSphere(tip,.04f,~0,QueryTriggerInteraction.Collide)
                        .Any(c=>c.GetComponent(GameplayType("WaterPoolDamageZone"))));
                    Assert.IsTrue((float)ReadMember(site,"stable")>=1);
                    yield return KeyAt(3);
                    Assert.AreEqual("Slide",ReadMember(site,"mode").ToString());
                    yield return Operate("Latch");
                    Assert.IsNull(ReadMember(socket,"Tool"));
                    yield return Operate("Latch");
                    Assert.AreEqual("Optics",ReadMember(socket,"Tool"));
                    yield return Operate("Lens");yield return Operate("Lens");
                    for(int i=0;i<5;i++)yield return Operate("Focus");
                    yield return null;yield return null;
                    Shot("Slide");
                    yield return KeyAt(3);yield return KeyAt(0);
                    Assert.IsFalse(state.ExaminedSpring);
                    yield return KeyAt(1);
                    Assert.IsTrue(state.ExaminedSpring);
                }
                yield return new WaitForSeconds(1.4f);
                Assert.IsTrue((bool)ReadMember(site,"IsComplete"));
                Assert.IsFalse((bool)ReadMember(player,"inMinigame"));
            }
            var pause=Object.FindAnyObjectByType<TerminalPause>();
            pause.Pause();
            yield return new WaitForSecondsRealtime(.45f);
            GameObject.Find("Player Manual").GetComponent<TerminalButton>().onClick.Invoke();
            yield return new WaitForSecondsRealtime(.4f);
            var modal=TerminalModal.Current;
            void Turn(string button)=>modal.Body.Find("Field binder/"+button).GetComponent<Switch>().onClick.Invoke();
            Turn("LOG/Open LOG");
            yield return new WaitForSecondsRealtime(.55f);
            Shot("Plant-notes");
            Turn("Next sheet");
            yield return new WaitForSecondsRealtime(.55f);
            Shot("Spring-notes");
            modal.Close(); pause.Resume();
            state.ResetForNewRun();
            Assert.IsFalse(state.ReadPlantArchive || state.ExaminedSpring);
            foreach (var site in sites) Call(site,"ResetObjective");
            Assert.AreEqual("Spring temperature",ReadMember(sites.Single(x=>x.name=="Spring sampler"),"Title"));
            Assert.IsFalse(((Light)ReadMember(sites.Single(x=>x.name=="Plant switchboard"),"relay")).enabled);
        }
    }
}
