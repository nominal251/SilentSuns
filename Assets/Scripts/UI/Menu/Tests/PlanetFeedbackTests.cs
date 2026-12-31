using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace SilentSuns.Menu.Tests
{
    public partial class TerminalMenuTests
    {
        private static void TestField(Component c, string field, object value) =>
            c.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).SetValue(c, value);

        [UnityTest]
        public IEnumerator VisorStaysCrackedWhenHealthReturns()
        {
            yield return LoadSurface("AcidSprings");
            var player = SurfacePlayer();
            var hp = player.GetComponent(GameplayType("PlayerHealth"));
            var visor = (Component)Object.FindFirstObjectByType(GameplayType("HelmetVitals"));
            var wind = (AudioSource)ReadMember(player.GetComponent(GameplayType("PlanetAmbience")), "wind");
            Assert.AreEqual("DuneWind", wind.clip.name);
            var voice = player.GetComponent(GameplayType("SuitBreathing"));
            Assert.IsNotNull(ReadMember(voice, "shortBreath"));
            Assert.IsNotNull(ReadMember(voice, "recovery"));
            var enemy = (Component)Object.FindAnyObjectByType(GameplayType("WeepingEnemy"));
            enemy.gameObject.SetActive(false);
            Call(player, "SetGravity", false);
            player.transform.position += Vector3.up * 4;
            Physics.SyncTransforms();
            Call(player, "SetGravity", true);
            yield return new WaitForSeconds(1.1f);
            Assert.AreEqual(0f, ReadMember(visor,"cracks"));
            Call(hp,"TakeDamage",92f);
            yield return new WaitForSeconds(.75f);
            float initial = (float)ReadMember(visor,"cracks");
            Assert.Greater(initial,.7f);
            Object.Destroy(CaptureGameplay("Cracks"));
            Call(hp,"HealDamage",92f);
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(100f,ReadMember(hp,"health"));
            Assert.AreEqual(initial,ReadMember(visor,"cracks"));
            Assert.AreEqual(true,ReadMember(hp,"NeedsMaintenance"));
        }

        [UnityTest]
        public IEnumerator ServiceBayCompletesBeforeRelease()
        {
            yield return LoadSurface("AcidSprings");
            var player = SurfacePlayer();
            var hp = player.GetComponent(GameplayType("PlayerHealth"));
            var body = player.GetComponent<Rigidbody>();
            var bay = (Component)Object.FindFirstObjectByType(GameplayType("SuitMaintenanceStation"));
            var breaker = Object.FindFirstObjectByType<BreakerReadout>();
            StringAssert.Contains("AFT HALL", breaker.Directions);
            Call(hp,"TakeDamage",92f);
            float damage = (float)ReadMember(hp,"LensDamage");
            Assert.Greater(damage,.7f);
            var swap = GameplayType("SceneSwap");
            swap.GetMethod("ReturnToShip").Invoke(null,null);
            float deadline = Time.realtimeSinceStartup+12;
            while (!(bool)swap.GetProperty("IsIdle").GetValue(null) && Time.realtimeSinceStartup<deadline)
                yield return null;
            Call(player,"SetGravity",false);
            body.isKinematic=false;
            body.linearVelocity=Vector3.zero;
            Assert.AreEqual(damage,ReadMember(hp,"LensDamage"));
            void Place(float z)
            {
                body.position=player.transform.position=bay.transform.TransformPoint(0,.166f,z);
                body.rotation=player.transform.rotation=bay.transform.rotation;
                Camera.main.transform.localRotation=Quaternion.identity;
                Physics.SyncTransforms();
            }
            Place(-1.95f);
            yield return new WaitForSeconds(.34f);
            Assert.AreEqual(false,ReadMember(bay,"Servicing"));
            TestField(bay,"cycleSeconds",1.6f);
            var constraints=body.constraints;
            Place(-1.12f);
            yield return new WaitForSeconds(.27f);
            Assert.AreEqual(true,ReadMember(bay,"Servicing"));
            Assert.AreEqual(RigidbodyConstraints.FreezePosition,body.constraints & RigidbodyConstraints.FreezePosition);
            var start=body.position;
            body.AddForce(-bay.transform.forward*30, ForceMode.VelocityChange);
            yield return new WaitForSeconds(.48f);
            Assert.Less(Vector3.Distance(body.position,start),.01f);
            Assert.That((float)ReadMember(hp,"health"), Is.InRange(9f,99f));
            Assert.Greater((float)ReadMember(hp,"LensDamage"),0f);
            yield return new WaitForSeconds(1.1f);
            Assert.AreEqual(100f,ReadMember(hp,"health"));
            Assert.AreEqual(0f,ReadMember(hp,"LensDamage"));
            Assert.AreEqual(false,ReadMember(bay,"Servicing"));
            Assert.AreEqual(constraints,body.constraints);
            Place(-2.2f);
            yield return null;
            // Moving and rotating the entire prefab must move the service area too.
            bay.transform.SetPositionAndRotation(new Vector3(45,8,1),Quaternion.Euler(0,125,0));
            Call(hp,"TakeDamage",84f);
            Call(hp,"HealDamage",84f);
            Place(-1.1f);
            yield return new WaitForSeconds(.21f);
            Assert.AreEqual(true,ReadMember(bay,"Servicing"));
            yield return new WaitForSeconds(1.65f);
            Assert.AreEqual(false,ReadMember(bay,"Servicing"));
            Assert.AreEqual(0f,ReadMember(hp,"LensDamage"));
            swap.GetMethod("GoToSurface").Invoke(null,new object[]{"AcidSprings"});
            deadline=Time.realtimeSinceStartup+12;
            while (!(bool)swap.GetProperty("IsIdle").GetValue(null) &&
                   (bool)swap.GetProperty("IsBusy").GetValue(null) && Time.realtimeSinceStartup<deadline)
                yield return null;
            yield return null;
            var visor=(Component)Object.FindFirstObjectByType(GameplayType("HelmetVitals"));
            Assert.AreEqual(true,ReadMember(visor,"onSurface"));
            Assert.AreEqual(0f,ReadMember(visor,"cracks"));
        }

        [UnityTest]
        public IEnumerator AcidAndSteamRespectTheWarningWindow()
        {
            yield return LoadSurface("AcidSprings");
            var player = (Behaviour)SurfacePlayer();
            var body = player.GetComponent<Rigidbody>();
            var hp = player.GetComponent(GameplayType("PlayerHealth"));
            float Health() => (float)ReadMember(hp, "health");
            void Place(Vector3 point)
            {
                body.position = player.transform.position = point;
                Physics.SyncTransforms();
            }
            var pool = (Component)Object.FindAnyObjectByType(GameplayType("WaterPoolDamageZone"));
            var at = pool.GetComponent<Collider>().bounds.center + Vector3.up * .8f;
            var geysers = Object.FindObjectsByType(GameplayType("GeyserDamageZone"),FindObjectsSortMode.None).Cast<Behaviour>().ToArray();
            Assert.IsNotEmpty(geysers);
            foreach (var g in geysers) g.enabled = false;
            var auditor = (Behaviour)Object.FindAnyObjectByType(GameplayType("WeepingEnemy"));
            auditor.gameObject.SetActive(false);
            var cam = Camera.main;
            player.enabled = false;
            try
            {
                Place(at);
                yield return new WaitForSeconds(.4f);
                var etch = (Component)player.GetComponent(GameplayType("AcidExposure"));
                Assert.IsNotNull(etch);
                Assert.Greater(player.transform.Find("Suit vapour").GetComponent<ParticleSystem>().particleCount,0);
                Assert.Greater(player.transform.Find("Acid fizz").GetComponent<ParticleSystem>().particleCount,0);
                Assert.IsNotNull(((AudioSource)ReadMember(etch,"sizzle")).clip);
                Assert.AreEqual(100, Health());
                yield return new WaitForSeconds(1);
                var visor = (Component)Object.FindFirstObjectByType(GameplayType("HelmetVitals"));
                Assert.Greater((float)ReadMember(visor, "wetness"), .3f);
                Object.Destroy(CaptureGameplay("Acid-beads"));
                float first = 100 - Health();
                Assert.That(first, Is.GreaterThan(0));
                yield return new WaitForSeconds(1.4f);
                Assert.Greater(100 - Health() - first, first);
                Place(at+Vector3.up*8);
                float dry = Health();
                yield return new WaitForSeconds(.55f);
                Assert.AreEqual(dry, Health());
                Assert.Greater((float)ReadMember(visor, "residue"), (float)ReadMember(visor, "wetness"));
                Assert.AreEqual(0f, ((AudioSource)ReadMember(etch,"sizzle")).volume);
                var vent = geysers[0];
                vent.enabled = true;
                var origin = ((Transform)ReadMember(vent,"vent")).position;
                Debug.Log($"VENT count {geysers.Length} {origin} size {vent.GetComponent<Renderer>().bounds.size}");
                Place(origin + new Vector3(5,2,4));
                cam.transform.LookAt(origin + Vector3.up * 1.3f);
                TestField(vent,"elapsed",0f);
                yield return new WaitForSeconds(1.85f);
                Assert.AreEqual("Warning",ReadMember(vent,"phase").ToString());
                Assert.Greater(((ParticleSystem)ReadMember(vent,"steam")).particleCount, 0);
                Assert.IsNotNull(ReadMember(vent, "bubbles"));
                Object.Destroy(CaptureGameplay("Steam"));
                yield return new WaitForSeconds(.95f);
                Assert.AreEqual("Erupting",ReadMember(vent,"phase").ToString());
                Assert.AreEqual(dry,Health());
                Assert.Greater(((ParticleSystem)ReadMember(vent,"jet")).particleCount, 0);
                Object.Destroy(CaptureGameplay("Eruption"));
                Place(origin + Vector3.up);
                yield return new WaitForSeconds(.65f);
                Assert.AreEqual(dry-5, Health(), .01f);
                Place(origin + Vector3.up*12);
                yield return new WaitForSeconds(3.35f);
                Assert.AreEqual("Rest",ReadMember(vent,"phase").ToString());
                Assert.AreEqual(dry-5, Health(), .01f);
            }
            finally { player.enabled = true; }
        }

        [UnityTest]
        public IEnumerator LanderSuitCheckAndWalkInRepair()
        {
            yield return LoadSurface("AcidSprings");
            var player = SurfacePlayer();
            var body = player.GetComponent<Rigidbody>();
            var hp = player.GetComponent(GameplayType("PlayerHealth"));
            var lander = (Component)Object.FindFirstObjectByType(GameplayType("Lander"));
            var panel = Object.FindFirstObjectByType<LanderReadout>();
            var bay = (Component)Object.FindFirstObjectByType(GameplayType("SuitMaintenanceStation"));
            var key = (Component)ReadMember(lander,"landerButton");
            var legend = key.GetComponentInChildren<TMPro.TextMeshPro>();
            void PositionAt(Transform station, float distance)
            {
                Call(player,"SetGravity",false);
                var spot = station.TransformPoint(0,0,-distance);
                spot.y = 1.12f;
                body.position = player.transform.position = spot;
                body.rotation = player.transform.rotation = station.rotation;
                Camera.main.transform.localRotation = Quaternion.identity;
                Call(player,"SetGravity",true);
                Physics.SyncTransforms();
            }
            void TryKey()
            {
                Call(key,"Interact",player.gameObject);
                Call(key,"StopInteract");
            }
            PositionAt(panel.transform,1.54f);
            body.isKinematic = false;
            TestField(lander,"objectivesComplete",true);
            yield return new WaitForSeconds(.65f);
            Assert.AreEqual("LAUNCH",legend.text);
            Call(hp,"TakeDamage",40f);
            TryKey();
            Assert.AreEqual(false,ReadMember(lander,"launching"));
            Assert.AreEqual("LOCKED",legend.text);
            yield return new WaitForSeconds(.36f);
            Assert.AreEqual("LOW HEALTH",((TMPro.TMP_Text)ReadMember(panel,"reason")).text);
            Object.Destroy(CaptureGameplay("LowVitals"));
            Call(hp,"TakeDamage",44f);
            yield return new WaitForSeconds(.6f);
            Assert.AreEqual("LOW HEALTH + CRACKED VISOR",((TMPro.TMP_Text)ReadMember(panel,"reason")).text);
            StringAssert.Contains("Living Quarters",((TMPro.TMP_Text)ReadMember(panel,"instruction")).text);
            Object.Destroy(CaptureGameplay("Grounded"));
            Call(hp,"HealDamage",84f);
            TryKey();
            yield return new WaitForSeconds(.34f);
            Assert.AreEqual(false,ReadMember(lander,"launching"));
            Assert.AreEqual("LOCKED",legend.text);
            Assert.AreEqual("VISOR CRACKED",((TMPro.TMP_Text)ReadMember(panel,"reason")).text);
            Object.Destroy(CaptureGameplay("VisorOnly"));
            Call(hp,"TakeDamage",55f);
            PositionAt(bay.transform,2.75f);
            yield return new WaitForSeconds(.6f);
            Assert.AreEqual(false,ReadMember(bay,"Servicing"));
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.W));
            float deadline = Time.time + 2.25f;
            while (!(bool)ReadMember(bay,"Servicing") && Time.time < deadline) yield return null;
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState());
            Object.Destroy(CaptureGameplay("Access"));
            Assert.AreEqual(true,ReadMember(bay,"Servicing"));
            yield return new WaitForSeconds(3.1f);
            Object.Destroy(CaptureGameplay("Restoring"));
            Assert.AreEqual(true,ReadMember(bay,"Servicing"));
            yield return new WaitForSeconds(3.15f);
            Assert.AreEqual(0f,ReadMember(hp,"LensDamage"));
            Assert.AreEqual(100f,ReadMember(hp,"health"));
            Assert.AreEqual(false,ReadMember(bay,"Servicing"));
            PositionAt(panel.transform,1.54f);
            yield return new WaitForSeconds(.55f);
            Assert.AreEqual("LAUNCH",legend.text);
            Object.Destroy(CaptureGameplay("Cleared"));
            // Check both sides of the TDD 3.8 Good/Caution boundary after repair.
            Call(hp,"TakeDamage",34f);
            Assert.AreEqual(66f,ReadMember(hp,"health"));
            TryKey();
            Assert.AreEqual(false,ReadMember(lander,"launching"));
            Assert.AreEqual("LOCKED",legend.text);
            Call(hp,"HealDamage",1f);
            yield return new WaitForSeconds(.55f);
            Assert.AreEqual(67f,ReadMember(hp,"health"));
            Assert.AreEqual("LAUNCH",legend.text);
            TryKey();
            Assert.AreEqual(true,ReadMember(lander,"launching"));
        }

        [Test]
        public void DescentSteersNoseAndHoldsHeadingWhenReleased()
        {
            var run=new LandingCourse(13,0,123);
            foreach(var key in new[]{Vector2.right,Vector2.down,Vector2.left,Vector2.up,new Vector2(-1,1)})
            {
                run.Step(key,.21f);
                Assert.Greater(Vector2.Dot(run.Heading,key.normalized),.999f);
                var bearing=run.Heading;
                run.Step(Vector2.zero,.09f);
                Assert.AreEqual(bearing,run.Heading);
            }
        }

        [Test]
        public void DescentRoutesVaryAndBothEntrancesAreFlyable()
        {
            Assert.AreNotEqual(new LandingCourse(12,0,0).Target,new LandingCourse(12,0,1).Target);
            for(int seed=0;seed<128;seed++)
            foreach(int side in new[]{-1,1})
            {
                var run=new LandingCourse(11,0,seed);
                for(int i=0;i<450 && !run.Landed;i++)
                {
                    var aim=run.Layer==0 ? run.Target*side : run.Target;
                    run.Step((aim-run.Ship)*4,1f/30);
                }
                Assert.IsTrue(run.Landed && run.Hull==3,$"Seed {seed} entrance {side}");
            }
        }

        [Test]
        public void ConsecutiveGapsRequireNewSteering()
        {
            for(int seed=0;seed<256;seed++)
            {
                var course=new LandingCourse(13,0,seed);
                var openings=(Vector4[])ReadMember(course,"Openings");
                var rim=(Vector2[])ReadMember(course,"rim");
                int samples=rim.Length/openings.Length;
                float Radius(int index)
                {
                    float radius=0;
                    for(int j=0;j<samples;j++)
                    {
                        var vertex=rim[index*samples+j];
                        radius=Mathf.Max(radius,Vector2.Distance(vertex,(Vector2)openings[index]));
                    }
                    return radius;
                }
                for(int i=0;i<openings.Length;i++)
                {
                    int next=i==LandingCourse.Levels ? 1 : i+1;
                    float radius=Radius(i);
                    var centre=(Vector2)openings[i];
                    Assert.Less(centre.magnitude+radius,1f);
                    Assert.Greater(centre.magnitude,radius);
                    if(i!=LandingCourse.Levels-1)
                        Assert.Greater(Vector2.Distance(centre,(Vector2)openings[next]),radius+Radius(next));
                }
            }
        }

        [Test]
        public void DescentFitsTheScopeAtDifferentFrameRates()
        {
            foreach (int rate in new[]{15,30,60,120})
            foreach (int bearing in new[]{0,21,90,156,275})
            {
                var run = new LandingCourse(13,bearing,bearing+1);
                int passes=0;
                for(int i=0;i<rate*17 && !run.Landed;i++)
                {
                    Assert.Less(run.Target.magnitude+LandingCourse.ShipRadius,1);
                    if(!run.Final && !run.Passed)
                        Assert.IsTrue(run.Fits(run.Target));
                    var previous=run.Height;
                    Vector2 steering=(run.Target-run.Ship)*4;
                    if(run.Step(steering,1f/rate)==LandingCourse.Result.Clear)passes++;
                    Assert.LessOrEqual(run.Height,previous+.0001f);
                }
                Assert.AreEqual(LandingCourse.Levels,passes);
                Assert.AreEqual(3,run.Hull);
                Assert.IsTrue(run.Landed);
            }
        }

        [Test]
        public void DescentCanDodgeEitherSideAndHitsBeforeTheLayerEnds()
        {
            foreach(int side in new[]{-1,0,1})
            {
                var run = new LandingCourse(13,0);
                Assert.IsFalse(run.Fits(Vector2.zero));
                run.Step(Vector2.up,.01f);
                var aim=side*run.Target;
                for(int frame=0;frame<180 && run.Layer==0 && run.Hull==3;frame++)
                    run.Step((aim-run.Ship)*5,.02f);
                if(side==0)
                {
                    Assert.AreEqual(LandingCourse.Result.Strike,run.Last);
                    Assert.Less(run.Phase,1);
                }
                else { Assert.AreEqual(1,run.Layer); Assert.AreEqual(3,run.Hull); }
            }
        }

        [Test]
        public void DescentUsesCentreAtCrossing()
        {
            var run=new LandingCourse(13,0);
            var edges=(Vector2[])ReadMember(run,"rim");
            var vertex=edges[0];
            var toward=(run.Target-vertex).normalized;
            Assert.IsTrue(run.Fits(vertex+toward*.01f),"The centre is just inside the opening");
            Assert.IsFalse(run.Fits(vertex-toward*.01f),"The centre is outside the opening");
            var other = edges[edges.Length-128];
            Assert.IsTrue(run.Fits(Vector2.Lerp(other,-run.Target,.04f)));
            Assert.IsTrue(run.Fits(run.Target),"Both wings clear");
            run.Step(Vector2.right,.01f);
            while(!run.Passed)
            {
                Assert.AreEqual(3,run.Hull);
                run.Step(Vector2.zero,.01f);
            }
            Assert.AreEqual(2,run.Hull);
            while(run.Layer==0) run.Step(Vector2.zero,.01f);
            Assert.AreEqual(2,run.Hull,"A single shelf can only strike once");
        }

        [Test]
        public void DescentWaitsForInputAndAbortsAfterThreeStrikes()
        {
            var run = new LandingCourse(12,0);
            for (int i=0;i<300;i++) run.Step(Vector2.zero,.02f);
            Assert.AreEqual(1,run.Height,"Wait for the pilot before starting descent");
            Assert.IsFalse(run.Started);
            run.Step(Vector2.up,.02f);
            var parked = run.Ship;
            var phase = run.Phase;
            run.Step(Vector2.right,0);
            Assert.AreEqual(parked,run.Ship);
            Assert.AreEqual(phase,run.Phase);
            int hits = 0;
            for (int i=0;i<650;i++)
            {
                var result = run.Step(Vector2.zero,.02f);
                if (result == LandingCourse.Result.Strike) hits++;
                if (result == LandingCourse.Result.Aborted) break;
            }
            Assert.AreEqual(2,hits);
            Assert.AreEqual(LandingCourse.Result.Aborted,run.Last);
            Assert.AreEqual(2,run.Layer);
            Assert.Zero(run.Hull);
            Assert.IsTrue(run.Aborted);
            Assert.AreEqual(LandingCourse.Result.None,run.Step(Vector2.up,5));
            Assert.AreEqual(2,run.Layer);
            Assert.IsFalse(run.Landed);

            run = new LandingCourse(12,0);
            for(int i=0;i<600 && !run.Final;i++)
                run.Step((run.Target-run.Ship)*4,.02f);
            Assert.IsTrue(run.Final);
            for(int i=0;i<240;i++) run.Step(Vector2.right,.02f);
            Assert.IsFalse(run.Landed);
            Assert.Less(run.Ship.magnitude,1);
            for(int i=0;i<180;i++) run.Step(-run.Ship*4,.02f);
            Assert.IsTrue(run.Landed);
        }

        [UnityTest]
        public IEnumerator GearRepairRequiresThePanelAndPreservesOtherDamage()
        {
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(TerminalShipIntro.ShipScene);
            yield return null;
            var ship = TerminalGameSession.Manager.Resources;
            var lander = (Component)Object.FindAnyObjectByType(GameplayType("Lander"));
            var station = (Component)ReadMember(lander,"station");
            var button = (Component)ReadMember(lander,"landerButton");
            var press = (UnityEngine.Events.UnityEvent)ReadMember(button,"onInteracted");
            var readout = MasterComputerData.For(TerminalGameSession.Manager);
            var hull = ship.HullPips;
            ship.TryConsumeShipParts(ship.ShipParts);
            ship.ApplyHullDamageAtSection(ResourceManager.HullSection.Reactor);
            Call(station,"Damage");
            Call(station,"Damage");
            Assert.AreEqual(hull-2,ship.HullPips);
            Assert.IsTrue(readout.GearFault && readout.NeedsRepair);
            press.Invoke();
            yield return new WaitForSeconds(.75f);
            Assert.IsTrue((bool)ReadMember(station,"Busy"));
            Assert.IsFalse((bool)ReadMember(lander,"descending"));

            IEnumerator Tap(GamepadButton key)
            {
                InputSystem.QueueStateEvent(gamepad,new GamepadState().WithButton(key));
                yield return null;
                InputSystem.QueueStateEvent(gamepad,new GamepadState());
                yield return null;
            }

            var mechanism = (Component)ReadMember(station,"panel");
            yield return Tap(GamepadButton.South);
            Assert.Zero((int)ReadMember(mechanism,"Pressure"),"Wait for contact before pumping");
            yield return new WaitForSeconds(.85f);
            Assert.AreEqual(1,(int)ReadMember(mechanism,"Pressure"));
            yield return Tap(GamepadButton.East);
            yield return new WaitForSeconds(.75f);
            Assert.IsFalse((bool)ReadMember(station,"Busy"));
            Assert.IsTrue(readout.GearFault);
            press.Invoke();
            yield return new WaitForSeconds(.75f);
            yield return Tap(GamepadButton.South);
            yield return Tap(GamepadButton.South);
            yield return new WaitForSeconds(1.25f);
            Assert.AreEqual(3,(int)ReadMember(mechanism,"Pressure"));
            yield return Tap(GamepadButton.DpadRight);
            yield return Tap(GamepadButton.South);
            yield return Tap(GamepadButton.South);
            yield return new WaitForSeconds(1.65f);
            Assert.AreEqual(1,(int)ReadMember(mechanism,"Pressure"));
            yield return Tap(GamepadButton.DpadLeft);
            yield return Tap(GamepadButton.DpadLeft);
            Assert.IsTrue(readout.GearFault);
            yield return Tap(GamepadButton.South);
            yield return new WaitForSeconds(2.65f);
            Assert.IsFalse(readout.GearFault);
            Assert.IsFalse((bool)ReadMember(station,"Busy"));
            Assert.AreEqual(0,ship.ShipParts);
            Assert.AreEqual(hull-1,ship.HullPips);
            Assert.IsTrue(ship.SectionDamaged(ResourceManager.HullSection.Reactor));
        }

        [UnityTest]
        public IEnumerator WalkLanderRampsWithoutJumping()
        {
            yield return LoadSurface("AcidSprings");
            var player = SurfacePlayer();
            var body = player.GetComponent<Rigidbody>();
            var capsule = (CapsuleCollider)ReadMember(player, "playerCollider");
            IEnumerator Walk(Vector3 start, float yaw, float distance, string route)
            {
                TestField(player, "yRotation", yaw);
                TestField(player, "cameraXRotation", 5f);
                body.isKinematic = true;
                body.rotation = player.transform.rotation = Quaternion.Euler(0, yaw, 0);
                start.y += body.position.y - capsule.bounds.min.y + .03f;
                body.position = player.transform.position = start;
                Physics.SyncTransforms();
                body.isKinematic = false;
                body.detectCollisions = true;
                body.linearVelocity = Vector3.zero;
                yield return new WaitForSeconds(.28f);
                var origin = body.position;
                var forward = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
                float deadline = Time.time + distance * .65f + 1.15f;
                float travel = 0;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                while (Time.time < deadline && travel < distance)
                {
                    yield return new WaitForFixedUpdate();
                    travel = Vector3.Dot(body.position - origin, forward);
                }
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return new WaitForSeconds(.2f);
                Assert.GreaterOrEqual(travel, distance, route);
            }

            // Walk with gravity enabled, from each end of the deployed paths.
            yield return Walk(new Vector3(0, -1.26f, -22.96f), 0, 10.95f, "Console to hall");
            yield return Walk(new Vector3(0, -.67f, -20.55f), 90, 9.7f, "Exit");
            yield return Walk(new Vector3(9.35f, -2.34f, -20.55f), -90, 9.1f, "Reboard");
            yield return Walk(new Vector3(0, -1.1f, -11.55f), 180, 11.12f, "Hall to console");
            yield return Walk(new Vector3(0, -1.1f, -12.3f), -90, 4.1f, "Quarters");
        }

        [UnityTest]
        public IEnumerator LaunchButtonReachableWithoutJumping() =>
            LaunchFrom(Vector3.left * 1.45f);

        [UnityTest]
        public IEnumerator LaunchButtonReachableFromRampSide() =>
            LaunchFrom(new Vector3(-.46f, 0, .84f));

        private IEnumerator LaunchFrom(Vector3 offset)
        {
            yield return LoadSurface("AcidSprings");
            var player = SurfacePlayer();
            var body = player.GetComponent<Rigidbody>();
            var capsule = (CapsuleCollider)ReadMember(player, "playerCollider");
            var lander = (Component)Object.FindAnyObjectByType(GameplayType("Lander"));
            var button = (Component)ReadMember(lander, "landerButton");
            var start = button.transform.position + offset;
            Assert.IsTrue(Physics.Raycast(start, Vector3.down, out var floor, 3, ~0, QueryTriggerInteraction.Ignore));
            start.y = floor.point.y + player.transform.position.y - capsule.bounds.min.y + .02f;
            body.position = player.transform.position = start;
            body.detectCollisions = true;
            body.isKinematic = false;
            TestField(player, "yRotation", 90f);
            Physics.SyncTransforms();
            yield return new WaitForSeconds(1);
            TestField(lander, "objectivesComplete", true);
            var aim = button.transform.position - Camera.main.transform.position;
            TestField(player, "yRotation", Quaternion.LookRotation(aim).eulerAngles.y);
            TestField(player, "cameraXRotation", Mathf.DeltaAngle(0, Quaternion.LookRotation(aim).eulerAngles.x));
            yield return null;
            yield return null;
            yield return Press(Key.F);
            yield return new WaitForSeconds(1.6f);
            Assert.IsTrue((bool)ReadMember(lander, "launching"),
                $"Button {button.transform.position}, eye {Camera.main.transform.position}, feet {capsule.bounds.min.y}");
            float deadline = Time.realtimeSinceStartup + 25;
            var idle = GameplayType("SceneSwap").GetProperty("IsIdle");
            while (!(bool)idle.GetValue(null) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue((bool)idle.GetValue(null));
            Assert.AreEqual(TerminalShipIntro.ShipScene, UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
        }

        [UnityTest]
        public IEnumerator LanderFeedbackFollowsRealButtonAndSceneSwap()
        {
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(TerminalShipIntro.ShipScene);
            yield return null;
            var lander = (Component)Object.FindAnyObjectByType(GameplayType("Lander"));
            var feedback = lander.GetComponent(GameplayType("LanderFeedback"));
            var button = (Component)ReadMember(lander,"landerButton");
            var press = (UnityEngine.Events.UnityEvent)ReadMember(button,"onInteracted");
            var pm = (Component)ReadMember(lander,"planetManager");
            var target = Object.FindObjectsByType(GameplayType("Planet"),FindObjectsInactive.Include,FindObjectsSortMode.None)
                .Cast<Component>().First(p => (string)ReadMember(p,"surfaceScene")=="AcidSprings");
            target.gameObject.SetActive(true);
            TestField(target,"imageComplete",true);
            TestField(target,"landingReady",true);
            TestField(target,"waveformComplete",true);
            TestField(target,"compComplete",true);
            Call(pm,"SetCurrentPlanet",target);
            var cabin = ((MeshRenderer[])ReadMember(lander,"cabinSections"))[0].transform;
            var parked = cabin.position;
            var flightPanel = Object.FindFirstObjectByType<LanderReadout>();
            var glass = flightPanel.transform;
            var panelOffset = glass.position - parked;
            press.Invoke();
            string Stage() => ReadMember(feedback,"stage").ToString();
            Assert.AreEqual("Descent",Stage());
            Assert.Greater(cabin.position.y, parked.y);
            Assert.Less(Vector3.Distance(glass.position - cabin.position,panelOffset),.002f);
            yield return new WaitForSeconds(1.1f);
            Assert.Greater(((AudioSource)ReadMember(feedback,"struts")).volume,.05f);
            float deadline = Time.realtimeSinceStartup + 46;
            bool sawRadar = false;
            while (Stage()=="Descent" && Time.realtimeSinceStartup<deadline)
            {
                if (flightPanel.Course is LandingCourse path)
                {
                    var delta = path.Target - path.Ship;
                    InputSystem.QueueStateEvent(gamepad,new GamepadState {leftStick=Vector2.ClampMagnitude(delta*4,1)});
                }
                Assert.IsFalse(((UnityEngine.UI.Image)ReadMember(feedback,"shutter")).enabled);
                Assert.IsFalse((bool)GameplayType("SceneSwap").GetProperty("OnSurface").GetValue(null));
                if (!sawRadar && GameObject.Find("Ground radar") is GameObject map)
                {
                    sawRadar = true;
                    Assert.IsNotNull(map.GetComponent<UnityEngine.UI.RawImage>().texture);
                    Assert.IsFalse((bool)ReadMember(Object.FindAnyObjectByType(GameplayType("HelmetVitals")),"onSurface"));
                    Assert.IsTrue(UnityEngine.SceneManagement.SceneManager.GetSceneByName("AcidSprings").isLoaded);
                }
                yield return null;
            }
            Assert.IsTrue(sawRadar);
            InputSystem.QueueStateEvent(gamepad,new GamepadState());
            Assert.IsTrue(flightPanel.Course.Landed);
            Assert.AreEqual(3,flightPanel.Course.Hull);
            Assert.IsFalse((bool)ReadMember(SurfacePlayer(),"inMinigame"));
            Assert.Less(Vector3.Distance(parked,cabin.position),.002f);
            Assert.IsFalse(((UnityEngine.UI.Image)ReadMember(feedback,"shutter")).enabled);
            Assert.AreEqual("Touchdown",Stage());
            var suit = (Component)Object.FindAnyObjectByType(GameplayType("HelmetVitals"));
            Assert.Less((float)ReadMember(suit,"startup"),1f);
            yield return new WaitForSeconds(.48f);
            Object.Destroy(CaptureGameplay("PowerOn"));
            yield return new WaitForSeconds(.65f);
            Assert.AreEqual("Parked",Stage());
            Assert.AreEqual(1f,ReadMember(suit,"startup"));
            Assert.IsTrue((bool)ReadMember(suit,"onSurface"));
            press.Invoke();
            Assert.AreEqual("Parked",Stage(),"Do not bypass the objective gate");
            TestField(lander,"objectivesComplete",true);
            press.Invoke();
            Assert.AreEqual("Launch",Stage());
            float delay = (float)ReadMember(lander,"launchDelay");
            yield return new WaitForSeconds(delay*.75f);
            Assert.Greater((float)ReadMember(feedback,"vibration"),.6f);
            yield return new WaitForSeconds(delay*.25f + .15f);
            Assert.AreEqual("Docked",Stage());
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(TerminalShipIntro.ShipScene,UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
            Assert.IsFalse((bool)ReadMember(suit,"onSurface"));
            Assert.AreEqual("Parked",Stage());
            Assert.IsFalse(((UnityEngine.UI.Image)ReadMember(feedback,"shutter")).enabled);
        }

        [UnityTest]
        public IEnumerator CondensationClearsAndCoverBreaksTargeting()
        {
            yield return LoadSurface("AcidSprings");
            var player = (Behaviour)SurfacePlayer();
            var body = player.GetComponent<Rigidbody>();
            var bell = EnablePrototypeBell();
            var supply = TerminalGameSession.Manager.Resources;
            var cam = Camera.main;
            player.enabled = false;
            try
            {
                supply.DrainOxygen(supply.OxygenSeconds * .35f);
                body.position = player.transform.position = bell.transform.position + Vector3.up*1.53f;
                Physics.SyncTransforms();
                cam.transform.rotation = Quaternion.LookRotation(-bell.transform.forward);
                yield return new WaitForSeconds(3.95f);
                Assert.IsNotEmpty((Renderer[])ReadMember(bell,"panes"));
                Assert.Greater((float)ReadMember(bell,"condensation"),.8f);
                Assert.IsNotNull(((AudioSource)ReadMember(bell,"valve")).clip);
                Object.Destroy(CaptureGameplay("Moisture"));
                var pos = bell.transform.position - bell.transform.forward * 9 + Vector3.up * 4;
                body.position = player.transform.position = pos;
                Physics.SyncTransforms();
                yield return new WaitForSeconds(1.45f);
                Assert.AreEqual(0f, ReadMember(bell,"condensation"));
#if UNITY_EDITOR
                var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemies/Antibody.prefab");
                var enemy = Object.Instantiate(prefab, pos + Vector3.forward * 10,Quaternion.identity);
                enemy.SetActive(true);
                var brain = enemy.GetComponent(GameplayType("AntibodyEnemy"));
                yield return new WaitForSeconds(.25f);
                cam.transform.LookAt(enemy.transform);
                Debug.Log($"VENT Antibody {enemy.transform.position} target {pos}");
                yield return new WaitForSeconds(.65f);
                var voice = (AudioSource)ReadMember(brain,"roar");
                var glow = (Light)ReadMember(brain,"emitter");
                float initial = voice.volume;
                Assert.IsTrue(glow.enabled);
                yield return new WaitForSeconds(4);
                Assert.Greater(voice.volume,initial);
                Assert.IsNotNull(ReadMember(brain,"upperBone"));
                Object.Destroy(CaptureGameplay("Targeted"));
                float charge = (float)ReadMember(brain,"timer");
                var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.transform.position = Vector3.Lerp(enemy.transform.position, pos, .55f);
                wall.transform.localScale = Vector3.one * 2;
                Physics.SyncTransforms();
                yield return new WaitForSeconds(.4f);
                Assert.IsFalse(glow.enabled);
                Assert.AreEqual(0,voice.volume);
                Assert.Less((float)ReadMember(brain,"timer"),charge);
                Object.Destroy(wall);
                var deadline = Time.realtimeSinceStartup + 9f;
                var shot = (AudioSource)ReadMember(brain, "shot");
                bool heardShot = false;
                while (!TerminalFailure.Active && Time.realtimeSinceStartup < deadline)
                {
                    heardShot |= shot.isPlaying;
                    yield return null;
                }
                Assert.IsTrue(heardShot, "Electrical discharge at beam launch");
                Assert.IsTrue((bool)ReadMember(brain,"fired"));
                // Check again after navigation has had a frame to level the body.
                yield return null;
                var shaft = (LineRenderer)ReadMember(brain,"beam");
                Assert.IsTrue(shaft.useWorldSpace);
                Assert.Less(Vector3.Distance(glow.transform.position,shaft.GetPosition(0)),.001f);
                Vector3 chest = cam.transform.position - player.transform.up * .35f;
                Assert.Less(Vector3.Distance(chest,shaft.GetPosition(1)),.001f);
                Assert.Less(cam.WorldToViewportPoint(shaft.GetPosition(1)).y,0f);
                Assert.AreEqual(0f,ReadMember(player.GetComponent(GameplayType("PlayerHealth")),"health"));
                Assert.IsTrue(TerminalFailure.Active);
#endif
            }
            finally { if (player) player.enabled = true; }
            var until = Time.realtimeSinceStartup + 10f;
            while (TerminalFailure.Active && Time.realtimeSinceStartup < until) yield return null;
        }
    }
}
