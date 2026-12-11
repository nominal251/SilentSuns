using System;
using System.Reflection;
using System.Collections;
using UnityEngine.TestTools;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SilentSuns.Menu.Tests
{
    public class FloppySlotFeedbackTests
    {
        private static Type Runtime(string name) => Type.GetType(name + ", Assembly-CSharp", true);

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).SetValue(target, value);

        [UnityTest]
        public IEnumerator ReaderBlinksOnlyForAnAcceptedDisk()
        {
            var rig = new GameObject("Reader test");
            var diskData = ScriptableObject.CreateInstance(Runtime("FloppyData"));
            diskData.name = "Flight recorder";
            try
            {
                var reader = rig.AddComponent(Runtime("FloppyReader"));
                var station = rig.AddComponent(Runtime("MasterComputerStation"));
                var data = rig.AddComponent<MasterComputerData>();
                Set(station, "data", data);
                Set(reader, "station", station);
                Set(reader, "slotPoint", rig.transform);
                var hand = rig.AddComponent(Runtime("PhysicsInteractor"));
                var housing = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                housing.name = "InUseLight";
                housing.transform.SetParent(rig.transform);
                var face = housing.GetComponent<MeshRenderer>();
                var original = face.sharedMaterial;
                ((Behaviour)hand).enabled = false;
                ((Behaviour)station).enabled = false;
                yield return null;
                Set(reader, "interactor", hand);
                Set(reader, "alignTime", 0f);
                Set(reader, "slideTime", .7f);
                var disk = new GameObject("Floppy");
                disk.transform.SetParent(rig.transform);
                var collider = disk.AddComponent<BoxCollider>();
                var carry = disk.AddComponent(Runtime("PhysicsInteractable"));
                Set(disk.AddComponent(Runtime("FloppyDisk")), "floppyData", diskData);
                Set(hand, "heldObject", carry);
                void Touch(Collider c) => reader.GetType().GetMethod("OnTriggerStay", BindingFlags.NonPublic | BindingFlags.Instance)
                    .Invoke(reader, new object[] { c });
                Touch(collider);
                Assert.That(data.Logs, Is.Empty);
                Assert.That(face.sharedMaterial, Is.SameAs(original));
                Assert.That(face.sharedMaterial.GetColor("_EmissionColor").r, Is.Zero);
                Assert.That(rig.GetComponentInChildren<Light>(), Is.Null);
                Assert.That(rig.GetComponentInChildren<TextMeshPro>(), Is.Null);
                Set(hand, "heldObject", null);
                Touch(collider);
                Assert.That(data.Logs.Count, Is.EqualTo(1));
                Assert.That(face.sharedMaterial.GetColor("_EmissionColor").r, Is.GreaterThan(1));
                yield return new WaitForSeconds(.8f);
                Assert.That(face.sharedMaterial.GetColor("_EmissionColor").r, Is.Zero);
                Assert.That(data.MarkLogRead(data.Logs[0]), Is.True);
                var copy = new GameObject("Second copy");
                copy.transform.SetParent(rig.transform);
                var copyCollider = copy.AddComponent<BoxCollider>();
                var second = copy.AddComponent(Runtime("FloppyDisk"));
                Set(second, "floppyData", diskData);
                Touch(copyCollider);
                Assert.That(data.ArchivedLogs.Count, Is.EqualTo(1));
                Assert.That((bool)second.GetType().GetProperty("IsInserted").GetValue(second), Is.False);
                Assert.That(face.sharedMaterial.GetColor("_EmissionColor").r, Is.Zero);
            }
            finally
            {
                Object.DestroyImmediate(rig);
                Object.DestroyImmediate(diskData);
            }
        }
    }
}
