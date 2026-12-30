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
        public IEnumerator SuitAirFollowsTheRegulator()
        {
            yield return LoadSurface("AcidSprings");
            var player = (Behaviour)SurfacePlayer();
            var view = Camera.main;
            var body = player.GetComponent<Rigidbody>();
            var rack = EnablePrototypeBell();
            Assert.IsNotNull(rack);
            var station = rack.transform.parent;
            var needle = (Transform)ReadMember(rack,"spindle");
            var lamp = (Renderer)ReadMember(rack,"pilot");
            var resources = TerminalGameSession.Manager.Resources;
            var pos = station.position;
            var idle = needle.localRotation;
            var door = (Renderer)ReadMember(rack,"door");
            var capsule = player.GetComponentInChildren<CapsuleCollider>();
            var savedRate = Time.captureFramerate;
            string recording = System.Environment.GetEnvironmentVariable("SUIT_AIR_CLIP");
            int frame = 0;
            var flow = (AudioSource)ReadMember(rack,"airflow");
            var port = (Transform)ReadMember(rack,"port");
            var starboard = (Transform)ReadMember(rack,"starboard");
            var open = port.localRotation;
            System.IO.BinaryWriter audio = null;
            void Frame()
            {
                if (string.IsNullOrEmpty(recording)) return;
                if (audio != null)
                {
                    using var buffer = new Unity.Collections.NativeArray<float>(AudioRenderer.GetSampleCountForCaptureFrame()*2,Unity.Collections.Allocator.Temp);
                    Assert.IsTrue(AudioRenderer.Render(buffer));
                    foreach (float sample in buffer) audio.Write(sample);
                }
                var shot = CaptureGameplay(null);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(recording,$"bell-{frame++:D3}.jpg"),shot.EncodeToJPG(95));
                Object.Destroy(shot);
            }
            void Aim(Vector3 eye, Vector3 at)
            {
                body.position = player.transform.position += eye - view.transform.position;
                view.transform.LookAt(at);
                Physics.SyncTransforms();
            }
            void Photo(string name)
            {
                if (!string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("SILENT_SUNS_MENU_CAPTURES")))
                    Object.Destroy(CaptureGameplay(name));
            }
            player.enabled = false;
            body.interpolation = RigidbodyInterpolation.None;
            try
            {
                if (!string.IsNullOrEmpty(recording)) Time.captureFramerate = 24;
                resources.DrainOxygen(resources.OxygenSeconds * .073f);
                var start = resources.OxygenSeconds;
                Aim(pos + new Vector3(5.95f,1.75f,-3.21f),pos + new Vector3(0,1.56f,-1.53f));
                yield return new WaitForSeconds(.22f);
                Assert.AreEqual(start,resources.OxygenSeconds);
                Photo("Equipment");
                Aim(pos + new Vector3(4.69f,1.55f,0),pos + new Vector3(0,1.734f,0));
                yield return null;
                Photo("Supply");
                Debug.Log($"BELL player {body.position} cap {capsule.bounds} station {pos} up {door.transform.position}");
                body.position = player.transform.position = pos + new Vector3(4.69f,1.55f,0);
                body.isKinematic = false;
                body.useGravity = true;
                Physics.SyncTransforms();
                if (!string.IsNullOrEmpty(recording) && AudioSettings.outputSampleRate>0 && AudioRenderer.Start())
                {
                    Debug.Log("BELL sample rate " + AudioSettings.outputSampleRate);
                    audio = new System.IO.BinaryWriter(System.IO.File.Create(System.IO.Path.Combine(recording,"stereo.f32")));
                }
                float deadline = Time.time+4;
                while (body.position.x > pos.x+.225f && Time.time < deadline)
                {
                    body.linearVelocity = new Vector3(-1.91f, body.linearVelocity.y, 0);
                    view.transform.LookAt(pos+new Vector3(-.78f,Mathf.Lerp(1.23f,1.86f,Mathf.InverseLerp(.5f,4,body.position.x-pos.x)),0));
                    float yaw = Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.92f,.35f,body.position.x-pos.x));
                    view.transform.rotation = Quaternion.Slerp(view.transform.rotation,Quaternion.Euler(1,89,0),yaw);
                    if(body.position.x>pos.x+1.28f) Assert.AreEqual(start,resources.OxygenSeconds,"Refilling outside the glass");
                    Frame();
                    yield return null;
                }
                Debug.Log($"BELL entered {body.position} {view.transform.position} pressure {resources.OxygenSeconds}");
                HoldPlayer(player);
                Assert.Less(body.position.x, pos.x+.35f,"Unable to cross the sill");
                // Keep the same settling time with or without a 24 fps capture.
                float settleUntil = Time.time + .75f;
                while (Time.time < settleUntil) { Frame(); yield return null; }
                Assert.Greater(resources.OxygenSeconds,start);
                Assert.AreEqual(station,ReadMember(player,"CurrentOxygenStation"));
                Assert.AreEqual(ReadMember(rack,"filling"),lamp.sharedMaterial);
                Assert.That(Quaternion.Angle(idle,needle.localRotation), Is.GreaterThan(50));
                Assert.AreEqual(lamp.sharedMaterial,door.sharedMaterial);
                Assert.That(Quaternion.Angle(port.localRotation,Quaternion.identity), Is.LessThan(.1f));
                Assert.That(Quaternion.Angle(starboard.localRotation,Quaternion.identity), Is.LessThan(.1f));
                Assert.AreEqual(Mathf.CeilToInt((float)ReadMember(player,"RefillSeconds")),ReadMember(rack,"DisplaySeconds"));
                Assert.Greater(flow.volume,.1f);
                Assert.IsNotNull(flow.outputAudioMixerGroup);
                Photo("Closed");
                float limit = Time.time + 9;
                var entry = view.transform.rotation;
                var target = Quaternion.LookRotation(needle.position + Vector3.forward*.13f - view.transform.position);
                float approach = 0;
                while (resources.OxygenSeconds < resources.OxygenCapacity-.001f && Time.time < limit)
                {
                    approach += Time.deltaTime;
                    float left = (float)ReadMember(player,"RefillSeconds");
                    view.transform.rotation = Quaternion.Slerp(entry,target,Mathf.SmoothStep(0,1,Mathf.Min(approach-.14f,left*1.2f)));
                    if (approach < 2.1f && approach+Time.deltaTime >= 2.1f) Photo("Filling");
                    Frame();
                    yield return null;
                }
                settleUntil = Time.time + 2f / 3f;
                while (Time.time < settleUntil) { Frame(); yield return null; }
                Assert.That(resources.OxygenSeconds,Is.EqualTo(resources.OxygenCapacity).Within(.01f));
                Assert.AreEqual(ReadMember(rack,"ready"),lamp.sharedMaterial);
                Assert.That(Quaternion.Angle(needle.localRotation,Quaternion.Euler(0,0,130.5f)),Is.LessThan(1));
                Assert.AreEqual(0,ReadMember(rack,"DisplaySeconds"));
                Assert.That(Quaternion.Angle(port.localRotation,open), Is.LessThan(.1f));
                Assert.AreEqual(0,flow.volume);
                Photo("Full");
                body.isKinematic = false;
                deadline = Time.time + 2.5f;
                while (body.position.x < pos.x+2.4f && Time.time < deadline)
                {
                    body.linearVelocity = new Vector3(1.9f,body.linearVelocity.y,0);
                    Frame();
                    yield return null;
                }
                Assert.Greater(body.position.x,pos.x+2.25f,"Cannot leave through the door");
                HoldPlayer(player);
                yield return new WaitForSeconds(.9f);
                Assert.That(Quaternion.Angle(idle,needle.localRotation), Is.LessThan(.1f));
                Assert.AreEqual(-1,ReadMember(rack,"DisplaySeconds"));
                // Re-enter with a half-empty cylinder and turn back before full.
                resources.DrainOxygen(resources.OxygenCapacity*.5f);
                Aim(pos+new Vector3(.12f,1.51f,0),pos+Vector3.right*2+Vector3.up*1.51f);
                yield return new WaitForSeconds(.8f);
                Assert.AreEqual(1f,ReadMember(rack,"Closure"));
                Assert.IsTrue((int)ReadMember(rack,"DisplaySeconds")>30);
                body.isKinematic = false;
                deadline = Time.time + 1.5f;
                while (body.position.x < pos.x+1.8f && Time.time < deadline)
                {
                    body.linearVelocity = new Vector3(2.9f,body.linearVelocity.y,0);
                    yield return null;
                }
                HoldPlayer(player);
                Assert.Greater(body.position.x,pos.x+1.7f);
                Assert.AreEqual(0f,ReadMember(rack,"Closure"));
                // Aim and the scripted walk bypass the controller. Hand back to its
                // real physics loop before checking air use after disconnecting.
                player.enabled = true;
                yield return new WaitForFixedUpdate();
                float partial = resources.OxygenSeconds;
                double disconnectedAt = Time.fixedTimeAsDouble;
                yield return new WaitForSeconds(.35f);
                yield return new WaitForFixedUpdate();
                double elapsed = Time.fixedTimeAsDouble - disconnectedAt;
                Assert.Greater(elapsed, .3);
                Assert.That(partial - resources.OxygenSeconds, Is.EqualTo(elapsed).Within(.01),
                    "Leaving the oxygen bell should resume timed drain.");
                Assert.Less(partial,resources.OxygenCapacity);
                Assert.AreEqual(0,flow.volume);
            }
            finally {
                if (audio != null) { AudioRenderer.Stop(); audio.Dispose(); }
                HoldPlayer(player); Time.captureFramerate=savedRate; player.enabled = true; }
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
                // Look down at the handheld and compare the live plot caption to the physical drill clock.
                var drillView = view.transform.rotation;
                var glanceFolder = System.Environment.GetEnvironmentVariable("SILENT_SUNS_RECEIVER_CLIP");
                if (!string.IsNullOrEmpty(glanceFolder))
                {
                    Time.captureFramerate = 24;
                    for (int frameIndex=0; frameIndex<120; frameIndex++)
                    {
                        float pitch = Mathf.SmoothStep(2f,40f,Mathf.InverseLerp(12,40,frameIndex)) -
                            Mathf.SmoothStep(0f,38f,Mathf.InverseLerp(85,111,frameIndex));
                        view.transform.rotation = Quaternion.Euler(pitch, drillView.eulerAngles.y, 0);
                        yield return null;
                        var glance = CaptureGameplay(null);
                        System.IO.File.WriteAllBytes(System.IO.Path.Combine(glanceFolder,$"look-{frameIndex:D3}.jpg"),glance.EncodeToJPG(96));
                        Object.Destroy(glance);
                    }
                    Time.captureFramerate = savedRate;
                }
                view.transform.rotation = Quaternion.Euler(40, drillView.eulerAngles.y, 0);
                yield return new WaitForSeconds(.65f);
                var map = SurfaceMap();
                var marker = ((IEnumerable)ReadMember(map,"objectiveIcons")).Cast<object>()
                    .Single(m => (Component)ReadMember(m,"objective") == drill);
                var caption = (TMPro.TMP_Text)ReadMember(marker,"label");
                var header = (TMPro.TMP_Text)ReadMember(map,"targetText");
                var clock = (TMPro.TMP_Text)ReadMember(drill,"timer");
                IEnumerator CheckCountdown()
                {
                    // The drill ticks in Update and the handset renders in LateUpdate.
                    if (caption.text != clock.text) yield return null;
                    Assert.IsTrue(caption.isActiveAndEnabled, "The drill marker needs a visible timer.");
                    StringAssert.IsMatch(@"^\d\d:\d\d$", caption.text);
                    Assert.AreEqual(clock.text, caption.text);
                    Assert.AreEqual("EXCAVATION", header.text, "The task name stays fixed while the clock runs on the map.");
                }
                yield return CheckCountdown();
                string firstReading = caption.text;
                Shot("DrillHandsetCountdown");
                yield return new WaitForSeconds(1.1f);
                yield return CheckCountdown();
                Assert.AreNotEqual(firstReading, caption.text);
                drill.GetType().GetField("remainingSeconds",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(drill,.35f);
                yield return new WaitForSeconds(.7f);
                Assert.AreEqual("Completed",ReadMember(drill,"state").ToString());
                Assert.IsFalse(caption.isActiveAndEnabled, "Clear the countdown once the core is ready.");
                Assert.AreEqual("EXCAVATION", header.text);
                view.transform.rotation = drillView;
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
                if (string.IsNullOrEmpty(recording)) Time.captureFramerate = 30;
                var handleGrip = lever.transform.parent.GetComponentsInChildren<Transform>().First(part=>part.name == "Pull handle");
                float raised = handleGrip.position.y;
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.E));
                yield return null;
                RecordDock();
                InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                yield return null;
                RecordDock();
                Assert.IsFalse((bool)ReadMember(drill,"unloading"), "The lever fired before contact.");
                yield return Observe(.32f);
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

