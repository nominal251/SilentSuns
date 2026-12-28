using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace SilentSuns.Menu.Tests
{
    public partial class TerminalMenuTests
    {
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
        public IEnumerator AuditorStopsAtBellUntilPlayerLeaves()
        {
            yield return LoadSurface("AcidSprings");
            var player = (Behaviour)SurfacePlayer();
            var body = player.GetComponent<Rigidbody>();
            var bell = (Component)Object.FindFirstObjectByType(GameplayType("SuitAirGauge"));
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
            var bell = (Component)Object.FindFirstObjectByType(GameplayType("SuitAirGauge"));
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
