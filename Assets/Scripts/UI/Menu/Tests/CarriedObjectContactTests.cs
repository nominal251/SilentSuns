using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SilentSuns.Menu.Tests
{
    public class CarriedObjectContactTests
    {
        private GameObject player, disk, wall, hand;
        private Rigidbody playerBody, diskBody;
        private BoxCollider suit, diskCollider;
        private Behaviour pickup;

        [SetUp]
        public void SetUp()
        {
            player = new GameObject("Floating player");
            player.transform.position = new Vector3(0, 800, 0);
            suit = player.AddComponent<BoxCollider>();
            playerBody = player.AddComponent<Rigidbody>();
            playerBody.useGravity = false;
            hand = new GameObject("Hand");
            hand.transform.SetParent(player.transform, false);
            disk = new GameObject("Drifting disk");
            disk.transform.position = player.transform.position;
            var shell = new GameObject("Disk shell");
            shell.transform.SetParent(disk.transform, false);
            diskCollider = shell.AddComponent<BoxCollider>();
            diskCollider.size = new Vector3(.2f, .04f, .2f);
            diskBody = disk.AddComponent<Rigidbody>();
            diskBody.useGravity = false;
            pickup = (Behaviour)disk.AddComponent(Type.GetType("PhysicsInteractable, Assembly-CSharp", true));
            Physics.SyncTransforms();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(disk);
            Object.DestroyImmediate(player);
            if (wall != null) Object.DestroyImmediate(wall);
        }

        [UnityTest]
        public IEnumerator CatchAndReleaseInsideSuitPreservesPlayerMomentum()
        {
            playerBody.linearVelocity = Vector3.forward;
            diskBody.linearVelocity = Vector3.back * 2;
            disk.SendMessage("Interact", hand);
            Assert.IsTrue(Physics.GetIgnoreCollision(suit, diskCollider));
            for (int i = 0; i < 4; i++) yield return new WaitForFixedUpdate();
            var beforeDrop = diskBody.linearVelocity;
            disk.SendMessage("StopInteract");
            Assert.That(diskBody.linearVelocity, Is.EqualTo(beforeDrop));
            Assert.IsTrue(Physics.GetIgnoreCollision(suit, diskCollider));
            disk.SendMessage("Interact", hand);
            disk.SendMessage("StopInteract");
            diskBody.linearVelocity = Vector3.right * 3;
            for (int i = 0; i < 24; i++) yield return new WaitForFixedUpdate();
            Assert.IsFalse(Physics.GetIgnoreCollision(suit, diskCollider));
            Assert.That(Vector3.Distance(playerBody.linearVelocity, Vector3.forward), Is.LessThan(.02f));
            Assert.That(diskBody.linearVelocity.x, Is.GreaterThan(2.9f));
        }

        [UnityTest]
        public IEnumerator HeldDiskHitsWallAndPreservesUnrelatedIgnorePairs()
        {
            var second = player.AddComponent<SphereCollider>();
            Physics.IgnoreCollision(second, diskCollider);
            wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position = player.transform.position + Vector3.forward * .8f;
            wall.transform.localScale = new Vector3(2, 2, .1f);
            hand.transform.localPosition = Vector3.forward * 1.2f;
            Physics.SyncTransforms();
            disk.SendMessage("Interact", hand);
            for (int i = 0; i < 24; i++) yield return new WaitForFixedUpdate();
            Assert.That(diskBody.position.z, Is.InRange(.55f, .72f));
            pickup.enabled = false;
            Assert.IsFalse(Physics.GetIgnoreCollision(suit, diskCollider));
            Assert.IsTrue(Physics.GetIgnoreCollision(second, diskCollider));
        }
    }
}
