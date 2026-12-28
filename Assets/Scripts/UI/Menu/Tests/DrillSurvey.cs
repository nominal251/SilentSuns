using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace SilentSuns.Menu.Tests
{
    public partial class TerminalMenuTests
    {
        [UnityTest]
        public IEnumerator AuditorWaitsAtScreenEdges()
        {
            yield return LoadSurface("AcidSprings");
            var player = (Behaviour)SurfacePlayer();
            player.enabled = false;
            var cam = Camera.main;
            var enemy = (Component)Object.FindAnyObjectByType(GameplayType("WeepingEnemy"));
            var agent = enemy.GetComponent<UnityEngine.AI.NavMeshAgent>();
            var body = player.GetComponent<Rigidbody>();
            Assert.AreEqual(player.gameObject, ReadMember(enemy,"player"));
            var at = enemy.transform.position + Vector3.forward * 7;
            body.position = player.transform.position = at;
            Physics.SyncTransforms();
            try
            {
                foreach (float aspect in new[] { 4f/3, 16f/9, 21f/9 })
                {
                    cam.aspect = aspect;
                    var target = enemy.transform.position - cam.transform.position;
                    var half = Camera.VerticalToHorizontalFieldOfView(cam.fieldOfView, aspect) * .5f;
                    foreach (float sign in new[] {-1f,1f})
                    {
                        cam.transform.rotation = Quaternion.LookRotation(target) * Quaternion.Euler(0,sign*(half-.75f),0);
                        yield return null;
                        yield return null;
                        Debug.Log($"PERIPHERAL {aspect} enemy {cam.WorldToViewportPoint(enemy.transform.position)} sight {ReadMember(enemy,"playerSight")} stops {agent.isStopped}");
                        Assert.IsTrue((bool)ReadMember(enemy,"playerSight"));
                        Assert.IsTrue(agent.isStopped);
                    }
                }
                cam.transform.rotation = Quaternion.LookRotation(cam.transform.position - enemy.transform.position);
                yield return null;
                Assert.IsTrue(agent.isStopped);
                float end = Time.time + .8f;
                while (Time.time < end)
                {
                    cam.transform.rotation = Quaternion.LookRotation(cam.transform.position - enemy.transform.position);
                    yield return null;
                }


                Assert.IsFalse((bool)ReadMember(enemy,"playerSight"));
                Assert.IsFalse(agent.isStopped,"Pursuit resumes after the grace period");
                cam.transform.LookAt(enemy.transform);
                yield return null;
                yield return null;
                Assert.IsTrue(agent.isStopped);
            }
            finally { cam.ResetAspect(); player.enabled = true; }
        }

        [UnityTest]
        public IEnumerator AcidDrillFullCycle()
        {
            yield return LoadSurface("AcidSprings");
            var player = (Behaviour)SurfacePlayer();
            var view = Camera.main;
            view.aspect = 16f / 9;
            var body = player.GetComponent<Rigidbody>();
            var drill = (Component)Object.FindAnyObjectByType(GameplayType("ExcavationDrillObjective"));
            var rb = drill.GetComponent<Rigidbody>();
            var col = drill.GetComponent<Collider>();
            var zone = ((Collider[])ReadMember(drill,"placementZones"))[0];
            var bay = (Collider)ReadMember(drill,"depositBay");
            var lever = ((Component)ReadMember(drill,"depositSwitch")).GetComponent<Collider>();
            var ground = (Collider)ReadMember(drill,"terrain");
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var carrier = player.GetComponent(GameplayType("PhysicsInteractor"));
            player.enabled = false;
            body.interpolation = RigidbodyInterpolation.None;
            void Aim(Vector3 eye, Vector3 point)
            {
                body.position = player.transform.position += eye - view.transform.position;
                view.transform.rotation = Quaternion.LookRotation(point-eye);
                Physics.SyncTransforms();
            }
            void Shot(string name)
            {
                if (!string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("SILENT_SUNS_MENU_CAPTURES")))
                    Object.Destroy(CaptureGameplay(name));
            }
            string recording = System.Environment.GetEnvironmentVariable("CORE_DOCK_CLIP");
            int frame = 0, savedRate = Time.captureFramerate;
            void RecordDock()
            {
                if (string.IsNullOrEmpty(recording)) return;
                var shot = CaptureGameplay(null);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(recording,$"frame-{frame++:D3}.jpg"),shot.EncodeToJPG(96));
                Object.Destroy(shot);
            }
            IEnumerator Observe(float seconds)
            {
                if (string.IsNullOrEmpty(recording)) { yield return new WaitForSeconds(seconds); yield break; }
                for (int i=0; i<Mathf.RoundToInt(seconds*24); i++)
                {
                    yield return null;
                    RecordDock();
                }
            }
            IEnumerator Collect()
            {
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.E));
                yield return null;
                yield return null;
                InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                yield return null;
                Debug.Log($"CORE {drill.transform.position} {ReadMember(drill,"TrackerLabel")} held {ReadMember(carrier,"HeldObject")}");
            }
            void MoveTo(Vector3 point)
            {
                // Skip the walk between locations. Keep the same grip, body and active objective.
                Vector3 shift = point - view.transform.position;
                body.position = player.transform.position += shift;
                rb.position = drill.transform.position += shift;
                Physics.SyncTransforms();
            }
            try
            {
                var start = drill.transform.position;
                var station = (Component)ReadMember(drill,"station");
                Assert.IsFalse(lever.enabled);
                var intake = (Transform)ReadMember(station,"receiver");
                float stowed = intake.position.y;
                var lamps = (Renderer[])ReadMember(station,"lamps");
                var legends = (GameObject[])ReadMember(station,"legends");
                Assert.IsTrue(legends[0].activeSelf);
                void Overview()
                {
                    Aim(start + new Vector3(2.47f,1.46f,-.16f),start + new Vector3(0,.61f,-.64f));
                }
                Overview();
                yield return new WaitForSeconds(.35f);
                Shot("Machine");
                Aim(start + new Vector3(1.27f,1.56f,-.73f), start + Vector3.up*1.06f);
                yield return null;
                yield return Collect();
                Assert.IsTrue((Object)ReadMember(carrier,"HeldObject") != null,"take at housing");
                yield return new WaitForSeconds(.32f);
                // Look steeply down while carrying. Dropping outside the field must not start a dig.
                view.transform.rotation = Quaternion.Euler(67,0,0);
                yield return new WaitForSeconds(.28f);
                Assert.That(Vector3.Dot(drill.transform.up,Vector3.up),Is.GreaterThan(.98f));
                yield return Collect();
                yield return new WaitForSeconds(.35f);
                Assert.AreEqual("Inactive",ReadMember(drill,"state").ToString());
                Assert.IsFalse(rb.isKinematic);
                Assert.That(Vector3.Dot(drill.transform.up,Vector3.up),Is.GreaterThan(.98f));
                Assert.IsTrue(ground.Raycast(new Ray(drill.transform.position + Vector3.up,Vector3.down),out var groundHit,2));
                Assert.That(Mathf.Abs(drill.transform.position.y - groundHit.point.y),Is.LessThan(.055f));
                view.transform.LookAt(col.bounds.center);
                yield return null;
                yield return Collect();
                Assert.IsNotNull(ReadMember(carrier,"HeldObject"));
                var site = zone.bounds.center;
                view.transform.rotation = Quaternion.Euler(8,0,0);
                MoveTo(site + new Vector3(0,1.6f,-10));
                yield return new WaitForSeconds(.45f);
                Shot("Approach");
                MoveTo(site + new Vector3(-.42f,1.6f,-1));
                yield return new WaitForSeconds(.4f);
                Assert.IsTrue((bool)ReadMember(drill,"siteReady"),"ready");
                Shot("Inside");
                yield return Collect();
                Assert.AreEqual("Operating",ReadMember(drill,"state").ToString());
                Assert.IsTrue(rb.isKinematic);
                var origin = drill.transform.position;
                var up = drill.transform.up;
                foreach (var side in new[] { Vector3.forward,Vector3.back,Vector3.right,Vector3.left })
                {
                    var foot = origin + drill.transform.rotation * side * .54f;
                    Assert.IsTrue(ground.Raycast(new Ray(foot + Vector3.up,Vector3.down),out var floor,2));
                    Assert.That(Mathf.Abs(foot.y - floor.point.y), Is.LessThan(.025f));
                }
                var bit = (Renderer)ReadMember(drill,"spindle");
                float tip = bit.bounds.min.y;
                Aim(origin + new Vector3(-.58f,1.55f,-1.35f),origin + up*.6f);
                yield return null;
                drill.GetType().GetField("remainingSeconds",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(drill,10f);
                yield return new WaitForSeconds(.25f);
                Assert.That(bit.bounds.min.y, Is.LessThan(tip-.20f));
                var grit = (ParticleSystem)ReadMember(drill,"cuttings");
                Assert.Greater(grit.particleCount,0);
                Shot("Drilling");
                var clock = (TMPro.TMP_Text)ReadMember(drill,"timer");
                string Countdown() => (string)ReadMember(drill,"MarkerCountdown");
                StringAssert.IsMatch(@"^\d\d:\d\d$", clock.text);
                Assert.AreEqual(clock.text, Countdown());
                string firstReading = clock.text;
                yield return new WaitForSeconds(1.1f);
                Assert.AreNotEqual(firstReading, clock.text);
                Assert.AreEqual(clock.text, Countdown());
                drill.GetType().GetField("remainingSeconds",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(drill,.35f);
                yield return new WaitForSeconds(.7f);
                Assert.AreEqual("Completed",ReadMember(drill,"state").ToString());
                Assert.IsNull(Countdown());
                yield return null;
                Assert.That(Vector3.Distance(origin,drill.transform.position),Is.LessThan(.001f));
                Assert.IsFalse(grit.isEmitting);
                Assert.Greater(bit.bounds.min.y,origin.y+.025f);
                Shot("Ready");
                yield return Collect();
                Assert.IsTrue((Object)ReadMember(carrier,"HeldObject") != null,"take loaded drill");
                Assert.AreEqual(bay.transform,ReadMember(drill,"TrackerTarget"));
                view.transform.rotation = Quaternion.Euler(19,-90,0);
                MoveTo(start + new Vector3(1.02f,1.6f,-.42f));
                yield return new WaitForSeconds(.45f);
                Shot("Return");
                if (!string.IsNullOrEmpty(recording)) Time.captureFramerate = 24;
                yield return Collect();
                Assert.IsTrue((bool)ReadMember(drill,"docked"));
                Assert.AreEqual(lever.transform,ReadMember(drill,"TrackerTarget"));
                Aim(start + new Vector3(1.59f,1.37f,-1.16f),lever.bounds.center);
                yield return Observe(.9f);
                Assert.IsTrue(lever.enabled);
                Assert.IsTrue(legends[2].activeSelf);
                Assert.That(intake.position.y-stowed, Is.EqualTo(.057f).Within(.001f));
                Assert.That(Vector3.Distance(drill.transform.position,((Transform)ReadMember(station,"socket")).position),Is.LessThan(.005f));
                Shot("Bay");
                var handleGrip = lever.transform.parent.GetComponentsInChildren<Transform>().First(part=>part.name == "Pull handle");
                float raised = handleGrip.position.y;
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.E));
                yield return null;
                RecordDock();
                InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                yield return null;
                RecordDock();
                Assert.IsTrue((bool)ReadMember(drill,"unloading"));
                Assert.IsFalse(lever.enabled);
                yield return Observe(.62f);
                Assert.Less(handleGrip.position.y,raised-.1f);
                Shot("Transfer");
                Assert.IsTrue(legends[3].activeSelf);
                yield return Observe(1.94f);
                Assert.IsTrue((bool)ReadMember(drill,"IsComplete"));
                Assert.IsTrue(legends[4].activeSelf);
                foreach (var lamp in lamps) Assert.AreEqual(ReadMember(station,"green"),lamp.sharedMaterial);
                Shot("Stored");
                Overview();
                yield return null;
                Shot("Docked");
                Call(drill,"ResetObjective");
                Assert.IsTrue(legends[0].activeSelf);
                Assert.IsFalse(lever.enabled);
                Assert.IsTrue(col.enabled);
            }
            finally { Time.captureFramerate = savedRate; player.enabled = true; InputSystem.RemoveDevice(keyboard); }
        }
    }
}

