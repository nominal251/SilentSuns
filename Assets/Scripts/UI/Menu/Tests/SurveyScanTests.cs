using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace SilentSuns.Menu.Tests
{
    public partial class TerminalMenuTests
    {
        [UnityTest]
        public IEnumerator SurveyCycleAllowsWalkingAwayAndReturning()
        {
            yield return LoadSurface("AcidSprings");
            var player=SurfacePlayer();
            var site=(Component)Object.FindFirstObjectByType(GameplayType("AirCompMinigame"));
            Call(site,"SetPaused",false);
            Call(site,"TriggerObjectiveStart");
            var manager=(Component)ReadMember(site,"minigameManager");
            var tripod=(GameObject)ReadMember(manager,"researchStation");
            Assert.IsNotNull(tripod);
            Assert.IsNotNull(tripod.transform.Find("Monitor/Screen"));
            var body=player.GetComponent<Rigidbody>();
            body.detectCollisions=true;
            var start=site.transform.TransformPoint(0,0,-1.85f);
            // Verify against the collision surface, independently of site placement.
            float FloorAt(Vector3 point)
            {
                var hit = Physics.RaycastAll(point + Vector3.up * 100, Vector3.down, 220, ~0,
                    QueryTriggerInteraction.Ignore).Single(h => h.collider is TerrainCollider);
                return hit.point.y;
            }
            var capsule=(CapsuleCollider)ReadMember(player,"playerCollider");
            start.y=FloorAt(start)+player.transform.position.y-capsule.bounds.min.y;
            void Walk(Vector3 position)
            {
                player.transform.SetPositionAndRotation(position,site.transform.rotation);
                body.position=position;
                body.rotation=player.transform.rotation;
                Physics.SyncTransforms();
            }
            Assert.AreEqual(FloorAt(site.transform.position), site.transform.position.y, .03f);
            Walk(start);
            yield return new WaitForSeconds(1.15f);
            var cycle=site.GetComponent(GameplayType("SurveyScan"));
            Assert.IsNotNull(cycle,"Entering the actual site volume must present a scan, not open the puzzle.");
            void LeavePanel()
            {
                var key=site.GetComponentsInChildren<UnityEngine.UI.Button>().Single(button=>button.name=="Leave instrument");
                var point=Camera.main.WorldToViewportPoint(key.transform.position);
                Assert.That(point.x,Is.InRange(.04f,.96f));
                Assert.That(point.y,Is.InRange(.10f,.93f));
                ClickInstrumentKey(key,Camera.main);
            }
            IEnumerator CheckFocus()
            {
                Assert.IsNotNull(site.GetComponentInChildren(GameplayType("SurveyAirReadout")));
                Assert.IsFalse(body.isKinematic);
                Assert.IsTrue((bool)ReadMember(player,"inMinigame"));
                var at=body.position;
                InputSystem.QueueStateEvent(keyboard, new UnityEngine.InputSystem.LowLevel.KeyboardState(Key.S, Key.Space));
                yield return new WaitForSeconds(.36f);
                Assert.Less(Mathf.Abs(body.position.y-at.y),.10f,"Jump while analyzing");
                yield return new WaitForSeconds(1.1f);
                InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState());
                yield return null;
                Assert.Less(Vector3.ProjectOnPlane(body.position-at,Vector3.up).magnitude,.10f,site.name);
                Assert.IsTrue((bool)ReadMember(player,"inMinigame"));
            }
            IEnumerator CheckSupply()
            {
                var readout=site.GetComponentInChildren(GameplayType("SurveyAirReadout"));
                var amount=(TMPro.TMP_Text)ReadMember(readout,"amount");
                var message=(TMPro.TMP_Text)ReadMember(readout,"warning");
                var meter=(Component)ReadMember(readout,"dial");
                var reserve=(int)ReadMember(meter,"reserve");
                Assert.That(reserve,Is.InRange(30,100));
                Assert.AreEqual($"RETURN AT {reserve}%",message.GetParsedText());
                Assert.IsTrue(amount.transform.parent.GetComponentsInChildren<UnityEngine.UI.Graphic>()
                    .All(graphic=>!graphic.raycastTarget),"Suit telemetry must never steal input.");
                var air=TerminalGameSession.Manager.Resources;
                float before=air.OxygenSeconds;
                air.DrainOxygen(before-air.OxygenCapacity*.12f);
                yield return null;
                yield return null;
                Assert.AreEqual("12%",amount.text);
                Assert.AreEqual("RETURN TO LANDER",message.text);
                Assert.IsTrue((bool)ReadMember(meter,"alert"));
                Assert.LessOrEqual(message.preferredWidth,message.rectTransform.rect.width);
                Object.Destroy(CaptureGameplay("Reserve-"+site.GetType().Name));
                air.AddOxygen(before-air.OxygenSeconds);
                yield return null;
                yield return null;
                Assert.IsFalse((bool)ReadMember(meter,"alert"));
            }
            string Phase()=>ReadMember(cycle,"State").ToString();
            Assert.AreEqual("Idle",Phase());
            var model=(Transform)ReadMember(manager,"tripod");
            Assert.IsNotNull(model);
            Assert.IsTrue(model.gameObject.activeInHierarchy);
            Assert.Less(Vector3.Angle(model.forward,model.Find("Keyboard").forward),1);
            var display=model.Find("Monitor/Screen");
            Camera.main.transform.LookAt(display.GetComponent<Renderer>().bounds.center);
            Object.Destroy(CaptureGameplay("Tripod-folded"));
            Assert.IsFalse((bool)ReadMember(player,"inMinigame"));
            yield return Press(Key.F);
            Assert.AreEqual("Scanning",Phase());
            yield return new WaitForSeconds(.55f);
            Assert.Greater(Vector3.Angle(model.forward,model.Find("Keyboard").forward),85);
            Camera.main.transform.LookAt(display.GetComponent<Renderer>().bounds.center);
            Object.Destroy(CaptureGameplay("Sample-timer"));
            Walk(start-site.transform.forward*5);
            yield return new WaitForSeconds(.25f);
            Assert.IsNull(ReadMember(cycle,"nearby"));
            Assert.IsFalse((bool)ReadMember(player,"inMinigame"));
            float remaining=(float)ReadMember(cycle,"duration")-(float)ReadMember(cycle,"elapsed");
            Assert.That(remaining,Is.InRange(8,20));
            Assert.AreEqual($"00:{Mathf.CeilToInt(remaining):00}",ReadMember(cycle,"MarkerCountdown"));
            yield return new WaitForSeconds(remaining+.15f);
            Assert.AreEqual("Ready",Phase());
            Assert.AreEqual("READY",ReadMember(cycle,"MarkerCountdown"));
            Walk(start);
            // Start physics before interacting. Switching collider modes during
            // analysis sends a trigger exit even when the capsule is stationary.
            body.isKinematic=false;
            yield return new WaitForSeconds(.50f);
            Camera.main.transform.LookAt(display.GetComponent<Renderer>().bounds.center);
            Object.Destroy(CaptureGameplay("Sample-ready"));
            yield return Press(Key.F);
            Assert.AreEqual("Analyzing",Phase());
            Assert.IsTrue((bool)ReadMember(player,"inMinigame"));
            yield return new WaitForSeconds(.4f);
            yield return CheckFocus();
            Object.Destroy(CaptureGameplay("Tripod-reading"));
            var lens=site.GetComponentsInChildren<TubeGlass>().Single(t=>t.GetComponent<Renderer>().enabled);
            Assert.IsFalse(lens.TryGetComponent<Collider>(out var _));
            var glass=lens.GetComponent<Renderer>().sharedMaterial;
            Assert.IsNotNull(glass.GetTexture("_GlassWear"));
            var middle=lens.WorldPoint(Vector2.one*.5f);
            float crown=(middle-(lens.WorldPoint(Vector2.zero)+lens.WorldPoint(Vector2.one))*.5f).magnitude;
            Assert.That(crown,Is.EqualTo(.065f*lens.Up.magnitude).Within(.001f));
            var eye=Camera.main.transform;
            var rest=new Pose(eye.position,eye.rotation);
            eye.position=middle-lens.transform.forward*.334f-lens.transform.right*.29f+lens.transform.up*.082f;
            eye.LookAt(middle);
            Object.Destroy(CaptureGameplay("Tripod-angle"));
            eye.SetPositionAndRotation(rest.position,rest.rotation);
            yield return CheckSupply();
            LeavePanel();
            Assert.AreEqual("Ready",Phase());
            Assert.IsFalse((bool)ReadMember(player,"inMinigame"));
            // Acidity and air share the folding tripod. Mineral loading uses the bench in CargoPadTests.
            const string type="PHAnalysisMinigame";
            {
                site.GetType().BaseType.GetMethod("Complete",System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic).Invoke(site,null);
                HoldPlayer(player);
                Walk(start-site.transform.forward*5);
                yield return new WaitForSeconds(.2f);
                Assert.IsFalse(model.gameObject.activeSelf,"Finished scans pack on departure.");
                site=(Component)Object.FindFirstObjectByType(GameplayType(type));
                Call(site,"SetPaused",false);
                Call(site,"TriggerObjectiveStart");
                start=site.transform.TransformPoint(0,0,-1.85f);
                start.y=FloorAt(start)+player.transform.position.y-capsule.bounds.min.y;
                Assert.AreEqual(FloorAt(site.transform.position), site.transform.position.y, .03f);
                Walk(start);
                body.isKinematic=false;
                yield return new WaitForSeconds(.55f);
                cycle=site.GetComponent(GameplayType("SurveyScan"));
                Assert.IsNotNull(cycle,$"{type} must be reachable from ground level. Site {site.transform.position} floor {start} collider {capsule.bounds} trigger {site.GetComponent<BoxCollider>().bounds} running {ReadMember(site,"IsRunning")}");
                Assert.AreSame(model,ReadMember(manager,"tripod"));
                yield return Press(Key.F);
                Assert.AreEqual("Scanning",Phase());
                TestField(cycle,"elapsed",(float)ReadMember(cycle,"duration")-.1f);
                yield return new WaitForSeconds(.6f);
                Assert.AreEqual("Ready",Phase());
                yield return Press(Key.F);
                Assert.AreEqual("Analyzing",Phase());
                yield return new WaitForSeconds(.4f);
                yield return CheckFocus();
                Object.Destroy(CaptureGameplay("Tripod-"+type));
                var second=site.GetComponentsInChildren<TubeGlass>().Single(t=>t.GetComponent<Renderer>().enabled);
                Assert.AreEqual(glass.GetFloat("_GlassTile"),second.GetComponent<Renderer>().sharedMaterial.GetFloat("_GlassTile"));
                yield return CheckSupply();
                LeavePanel();
                Assert.IsFalse((bool)ReadMember(player,"inMinigame"));
            }
            HoldPlayer(player);
        }
    }
}
