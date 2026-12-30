using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace SilentSuns.Menu.Tests
{
    public partial class TerminalMenuTests
    {
        private static Component EnablePrototypeBell()
        {
            var bell = (Component)Object.FindFirstObjectByType(GameplayType("SuitAirGauge"), FindObjectsInactive.Include);
            var zone = bell.transform.parent.GetComponent(GameplayType("ResetOxygen"));
            TestField(zone, "prototypeSupply", true);
            zone.gameObject.SetActive(true);
            return bell;
        }

        [UnityTest]
        public IEnumerator OnlyTheLandedShipSuppliesAir()
        {
            yield return LoadSurface("AcidSprings");
            var map = SurfaceMap();
            var player = SurfacePlayer();
            var lander = (Component)Object.FindFirstObjectByType(GameplayType("Lander"));
            var launcher = (Component)ReadMember(lander, "landerButton");
            var connector = (Component)Object.FindFirstObjectByType(GameplayType("ResetOxygen"), FindObjectsInactive.Include);
            Assert.IsFalse(connector.gameObject.activeSelf, "The old blockout is too far from the lander.");
            Assert.AreEqual(launcher.transform, ReadMember(map, "routeTarget"));
            var supply = TerminalGameSession.Manager.Resources;
            supply.DrainOxygen(30f);
            float initial = supply.OxygenSeconds;
            var zone = Object.Instantiate(connector.gameObject, player.transform.position, Quaternion.identity);
            zone.SetActive(true);
            yield return new WaitForSeconds(.2f);
            Assert.IsFalse(zone.activeSelf);
            Assert.LessOrEqual(supply.OxygenSeconds, initial);
            var sections = (MeshRenderer[])ReadMember(lander, "cabinSections");
            var body = player.GetComponent<Rigidbody>();
            body.position = player.transform.position = sections[0].bounds.center;
            Physics.SyncTransforms();
            initial = supply.OxygenSeconds;
            yield return new WaitForSeconds(.2f);
            Assert.Greater(supply.OxygenSeconds, initial);
            Object.Destroy(zone);
        }

        [UnityTest]
        public IEnumerator CriticalPressureAndBellReturnRoute()
        {
            yield return LoadSurface("AcidSprings");
            var player = SurfacePlayer();
            var bell = EnablePrototypeBell();
            var enemy = (Component)Object.FindAnyObjectByType(GameplayType("WeepingEnemy"));
            enemy.gameObject.SetActive(false);
            var body = player.GetComponent<Rigidbody>();
            var supply = TerminalGameSession.Manager.Resources;
            var breathing = player.GetComponent(GameplayType("SuitBreathing"));
            var alarm = (AudioSource)ReadMember(breathing, "alarm");
            var valve = (AudioSource)ReadMember(breathing, "regulator");
            var map = SurfaceMap();
            var station = bell.transform.parent;
            var behind = bell.transform.position + bell.transform.forward * 7;
            Assert.IsTrue(UnityEngine.AI.NavMesh.SamplePosition(behind, out var floor, 5f, UnityEngine.AI.NavMesh.AllAreas));
            body.position = player.transform.position = floor.position + Vector3.up * 1.53f;
            Physics.SyncTransforms();
            Call(player, "SetOxygenStation", station);
            // AddOxygen takes a delta. Filling an already full tank twice keeps 9% above the red line.
            supply.AddOxygen(supply.OxygenCapacity - supply.OxygenSeconds);
            yield return new WaitForSeconds(.65f);
            Assert.IsFalse(alarm.isPlaying);
            float trip = (float)ReadMember(map, "routeLength");
            Debug.Log($"BELL return route {trip:F1} from {player.transform.position} to {station.position}");
            // The patch directly behind this bell can be a disconnected navigation island.
            // Never show a ready-to-return tick on a partial path.
            if (!(bool)ReadMember(map, "routeKnown"))
            {
                Assert.IsFalse(((RectTransform)ReadMember(map, "returnOxygenTick")).gameObject.activeSelf);
                StringAssert.Contains("ROUTE UNKNOWN", ((TMPro.TMP_Text)ReadMember(map,"oxygenState")).text);
                var side = bell.transform.position + bell.transform.right * 5f;
                Assert.IsTrue(UnityEngine.AI.NavMesh.SamplePosition(side, out floor, 4f, UnityEngine.AI.NavMesh.AllAreas));
                body.position = player.transform.position = floor.position + Vector3.up * 1.53f;
                Physics.SyncTransforms();
                yield return new WaitForSeconds(.6f);
                trip = (float)ReadMember(map, "routeLength");
                Debug.Log($"BELL side route {trip:F1} from {player.transform.position} to {station.position}");
            }
            Assert.AreEqual(true, ReadMember(map, "routeKnown"));
            Assert.Greater(trip, Vector3.Distance(station.position, body.position) + .5f);
            supply.DrainOxygen(supply.OxygenSeconds - supply.OxygenCapacity * .09f);
            Assert.That((float)ReadMember(player, "OxygenFraction"), Is.EqualTo(.09f).Within(.001f));
            yield return new WaitForSeconds(.14f);
            Assert.IsTrue(alarm.isPlaying);
            Assert.AreEqual("LowPressure", alarm.clip.name);
            Assert.AreEqual("FX", alarm.outputAudioMixerGroup.name);
            yield return new WaitForSeconds(1f);
            Assert.IsTrue(valve.isPlaying);
            Assert.AreEqual("AirStutter", valve.clip.name);
            body.position = player.transform.position = bell.transform.position + Vector3.up * 1.53f;
            Physics.SyncTransforms();
            yield return new WaitForSeconds(.2f);
            Assert.IsFalse(alarm.isPlaying || valve.isPlaying);
        }

        [UnityTest]
        public IEnumerator AuditorContactRampsAndResets()
        {
            yield return LoadSurface("AcidSprings");
            var player = (Behaviour)SurfacePlayer();
            var body = player.GetComponent<Rigidbody>();
            var health = player.GetComponent(GameplayType("PlayerHealth"));
            var auditor = (Component)Object.FindAnyObjectByType(GameplayType("WeepingEnemy"));
            var capsule = player.GetComponentInChildren<CapsuleCollider>();
            var physical = auditor.GetComponent<CapsuleCollider>();
            Assert.IsFalse(physical.isTrigger);
            float Hp() => (float)ReadMember(health, "health");
            void Place(float gap)
            {
                var offset = body.position - capsule.bounds.center;
                var separation = physical.bounds.extents.x + capsule.bounds.extents.x + gap;
                body.position = player.transform.position = physical.bounds.center + offset + Vector3.forward * separation;
                Camera.main.transform.LookAt(physical.bounds.center);
                Physics.SyncTransforms();
            }
            var step = new WaitForFixedUpdate();
            player.enabled = false;
            try
            {
                float initial = Hp();
                Place(.15f);
                for (int i = 0; i < 20; i++) yield return step;
                Assert.AreEqual(initial, Hp(), "Proximity alone should be safe");
                Place(0);
                for (int i = 0; i < 50; i++) yield return step;
                float first = initial - Hp();
                Assert.That(first, Is.InRange(4f, 7f));
                for (int i = 0; i < 50; i++) yield return step;
                float second = initial - first - Hp();
                Assert.Greater(second, first);
                Place(.5f);
                float separated = Hp();
                for (int i = 0; i < 25; i++) yield return step;
                Assert.AreEqual(separated, Hp());
                Place(0);
                for (int i = 0; i < 5; i++) yield return step;
                Assert.AreEqual(1f, separated - Hp(), .01f);
                Debug.Log($"AUDITOR first {first} second {second} recontact {separated-Hp()}");
            }
            finally { player.enabled = true; }
        }

        [UnityTest]
        public IEnumerator AuditorPursuitCanEndTheRun()
        {
            yield return LoadSurface("AcidSprings");
            var player = (Behaviour)SurfacePlayer();
            var body = player.GetComponent<Rigidbody>();
            var health = player.GetComponent(GameplayType("PlayerHealth"));
            var auditor = (Component)Object.FindAnyObjectByType(GameplayType("WeepingEnemy"));
            var view = Camera.main;
            var saved = Time.captureDeltaTime;
            player.enabled = false;
            try
            {
                Time.captureDeltaTime = .05f;
                body.position = player.transform.position = auditor.transform.position + Vector3.forward * 4;
                Physics.SyncTransforms();
                float firstHit = -1;
                float deadline = Time.time + 13;
                while (!TerminalFailure.Active && Time.time < deadline)
                {
                    view.transform.rotation = Quaternion.LookRotation(Vector3.forward);
                    yield return null;
                    if (firstHit < 0 && (float)ReadMember(health, "health") < 100)
                    {
                        firstHit = Time.time;
                        Assert.Less(Vector3.Distance(auditor.transform.position, body.position), 1.5f);
                    }
                }
                Assert.Greater(firstHit, 0, "Auditor failed to make contact");
                Assert.IsTrue(TerminalFailure.Active);
                Assert.AreEqual(0f, (float)ReadMember(health, "health"));
                Debug.Log($"AUDITOR lethal contact after {Time.time-firstHit:F2}s");
                Assert.That(Time.time - firstHit, Is.InRange(6.9f, 7.3f));
            }
            finally
            {
                Time.captureDeltaTime = saved;
                if (player) player.enabled = true;
            }
            var until = Time.realtimeSinceStartup + 10f;
            while (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "GameOverScene" &&
                   Time.realtimeSinceStartup < until) yield return null;
            Assert.AreEqual("GameOverScene", UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
            StringAssert.Contains("AUDITOR CONTACT", GameObject.Find("Last fault").GetComponent<TMPro.TMP_Text>().text);
            yield return WaitForFailureChoices();
            Object.Destroy(CaptureGameplay("Suit-report"));
        }

        [UnityTest]
        public IEnumerator AuditorStopsAtBellUntilPlayerLeaves()
        {
            yield return LoadSurface("AcidSprings");
            var player = (Behaviour)SurfacePlayer();
            var body = player.GetComponent<Rigidbody>();
            var bell = EnablePrototypeBell();
            var enemy = (Component)Object.FindAnyObjectByType(GameplayType("WeepingEnemy"));
            var agent = enemy.GetComponent<UnityEngine.AI.NavMeshAgent>();
            var supply = TerminalGameSession.Manager.Resources;
            var start = enemy.transform.position;
            var view = Camera.main;
            void Place(Vector3 position)
            {
                body.position = player.transform.position = position;
                view.transform.rotation = Quaternion.LookRotation(position - enemy.transform.position);
                Physics.SyncTransforms();
            }

            player.enabled = false;
            try
            {
                Place(start + Vector3.forward * 7);
                yield return new WaitForSeconds(.85f);
                Assert.IsFalse(agent.isStopped, "Pursuit before entry");
                AudioSource Layer(string clip) => System.Array.Find(enemy.GetComponents<AudioSource>(),
                    source => source.clip && source.clip.name == clip);
                foreach (string clip in new[] { "SandShift", "SandSettle", "LooseFittings" })
                {
                    var layer = Layer(clip);
                    Assert.IsNotNull(layer, clip);
                    Assert.AreEqual(1f, layer.spatialBlend);
                    Assert.AreEqual("FX", layer.outputAudioMixerGroup.name);
                    Assert.AreEqual(clip != "SandSettle", layer.isPlaying);
                }
                Assert.IsTrue(agent.hasPath || agent.pathPending);
                supply.DrainOxygen(supply.OxygenSeconds * .2f);
                Place(bell.transform.position + Vector3.up * 1.53f);
                yield return null;
                yield return null;
                Assert.IsTrue(agent.isStopped);
                Assert.IsFalse(agent.hasPath || agent.pathPending);
                var stoppedAt = enemy.transform.position;
                yield return new WaitForSeconds(.85f);
                Assert.AreEqual(1f, ReadMember(bell, "Closure"));
                Assert.IsFalse((bool)ReadMember(enemy, "enemySight"));
                Assert.IsFalse(Layer("SandShift").isPlaying || Layer("SandSettle").isPlaying ||
                    Layer("LooseFittings").isPlaying, "The stationary Auditor should be silent.");
                Assert.IsFalse(UnityEngine.AI.NavMesh.SamplePosition(bell.transform.position, out _, 1.25f,
                    UnityEngine.AI.NavMesh.AllAreas), "Walking paths must exclude the bell interior");

                supply.AddOxygen(supply.OxygenCapacity - supply.OxygenSeconds);
                yield return new WaitForSeconds(.9f);
                Assert.AreEqual(0f, ReadMember(bell, "Closure"));
                Assert.IsTrue(agent.isStopped);
                Assert.IsFalse(agent.hasPath || agent.pathPending);
                Assert.Less(Vector3.Distance(stoppedAt, enemy.transform.position), .02f);
                Place(bell.transform.position + Vector3.up * 1.53f - bell.transform.forward * 1.14f);
                yield return new WaitForSeconds(.7f);
                Assert.IsTrue(agent.isStopped, "Still behind the sill");
                Place(start + Vector3.forward * 7);
                double exit = Time.timeAsDouble;
                while (agent.isStopped && Time.timeAsDouble - exit < 4) yield return null;
                double elapsed = Time.timeAsDouble - exit;
                Debug.Log($"AUDITOR pursuit resumed {elapsed:F3}s after full refill exit");
                Assert.That(elapsed, Is.InRange(2.999, 3.3), "The look-away delay should run concurrently");

                // Leave early into contact. Re-enter before the timer expires and leave again.
                var hp = player.GetComponent(GameplayType("PlayerHealth"));
                float before = (float)ReadMember(hp, "health");
                supply.DrainOxygen(supply.OxygenSeconds * .5f);
                for (int visit = 0; visit < 2; visit++)
                {
                    Place(bell.transform.position + Vector3.up * 1.53f);
                    yield return new WaitForSeconds(.8f);
                    Assert.AreEqual(1f, ReadMember(bell, "Closure"));
                    Assert.Greater((int)ReadMember(bell, "DisplaySeconds"), 0);
                    Place(enemy.transform.position + Vector3.forward * .95f + Vector3.up * .5f);
                    exit = Time.timeAsDouble;
                    yield return new WaitForSeconds(visit == 0 ? 1f : 2.85f);
                    Assert.AreEqual(before, (float)ReadMember(hp, "health"), "Contact during grace");
                    Assert.IsTrue(agent.isStopped);
                }
                while ((float)ReadMember(hp, "health") == before && Time.timeAsDouble - exit < 4)
                    yield return null;
                elapsed = Time.timeAsDouble - exit;
                Debug.Log($"AUDITOR contact resumed {elapsed:F3}s after early exit");
                Assert.That(elapsed, Is.InRange(2.999, 3.3));
                Assert.AreEqual(before - 1, (float)ReadMember(hp, "health"), .01f, "First hit starts at minimum damage");
            }
            finally { player.enabled = true; }
        }

        [UnityTest]
        public IEnumerator BellCrossesRedLineAtHalfFlow()
        {
            yield return LoadSurface("AcidSprings");
            var player = (Behaviour)SurfacePlayer();
            var body = player.GetComponent<Rigidbody>();
            var bell = EnablePrototypeBell();
            var supply = TerminalGameSession.Manager.Resources;
            var saved = Time.captureDeltaTime;
            try
            {
                var health = player.GetComponent(GameplayType("PlayerHealth"));
                var auditor = (Component)Object.FindAnyObjectByType(GameplayType("WeepingEnemy"));
                var shell = bell.GetComponent<UnityEngine.AI.NavMeshObstacle>();
                Assert.IsTrue(shell && shell.carving);
                // Finish the landing handoff before timing the regulator.
                float deadline = Time.realtimeSinceStartup + 5f;
                while (!(bool)ReadMember(player, "CanUseSuitOxygen") && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.IsTrue((bool)ReadMember(player, "CanUseSuitOxygen"));
                body.position = player.transform.position = bell.transform.parent.position + new Vector3(.1f,1.53f,0);
                Physics.SyncTransforms();
                supply.DrainOxygen(supply.OxygenSeconds * .5f);
                for (int i = 0; i < 4; i++) yield return new WaitForFixedUpdate();
                Assert.AreEqual(bell.transform.parent, ReadMember(player, "CurrentOxygenStation"));
                Assert.Greater((int)ReadMember(bell, "DisplaySeconds"), 0);
                Time.captureDeltaTime = .2f;
                supply.DrainOxygen(supply.OxygenSeconds);
                float Remaining() => (float)ReadMember(player, "RefillSeconds");
                Assert.AreEqual(115f, Remaining(), .01f);
                var began = Time.fixedTimeAsDouble;
                float initialHealth = (float)ReadMember(health, "health");
                var step = new WaitForFixedUpdate();
                foreach (var (percent, elapsed) in new[] { (10,20), (15,30), (20,35), (60,75), (100,115) })
                {
                    while (supply.OxygenSeconds < supply.OxygenCapacity * percent / 100f &&
                           Time.fixedTimeAsDouble - began < elapsed + 1)
                        yield return step;
                    double seconds = Time.fixedTimeAsDouble - began;
                    Debug.Log($"REFILL {percent}% at {seconds:F3}s remaining {Remaining():F3}");
                    Assert.IsFalse(TerminalFailure.Active);
                    Assert.AreEqual(initialHealth, (float)ReadMember(health, "health"), "Damage through the bell");
                    Debug.Log($"BELL Auditor distance {Vector3.Distance(auditor.transform.position, body.position)}");
                    Assert.AreEqual(elapsed, seconds, .06);
                    Assert.AreEqual(115 - elapsed, Remaining(), .04f);
                    Assert.AreEqual(115 - elapsed, (int)ReadMember(bell, "DisplaySeconds"));
                }
                Assert.AreEqual(supply.OxygenCapacity, supply.OxygenSeconds);
            }
            finally { Time.captureDeltaTime = saved; }
        }
    }
}
