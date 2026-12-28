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
    }
}
