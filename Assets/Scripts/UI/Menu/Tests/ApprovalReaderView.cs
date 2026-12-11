using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
namespace SilentSuns.Menu.Tests
{
    public partial class TerminalMenuTests
    {
        [UnityTest]
        public IEnumerator CaptureReaderForApproval()
        {
            yield return ReadyMain();
            Click("Main Menu/Begin Survey");
            yield return AwaitStation(() => !TerminalShipIntro.IsActive, "Enter ship");
            yield return null;
            var reader = (Component)Object.FindFirstObjectByType(GameplayType("FloppyReader"));
            var slot = (Transform)ReadMember(reader,"slotPoint");
            var station = ReadMember(reader,"station");
            yield return AwaitStation(()=>(bool)ReadMember(station,"DiskReaderOnline"), "Drive online");
            var lens = (Renderer)ReadMember(reader,"lens");
            Assert.That(lens, Is.Not.Null, "Authored console lens");
            Assert.That(lens.name, Is.EqualTo("InUseLight"));
            var cam = Camera.main;
            void Capture(string name)
            {
                if (string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("SILENT_SUNS_MENU_CAPTURES"))) return;
                var target=slot.position+Vector3.up*.016f;
                cam.transform.position=target-slot.forward*.42f+Vector3.up*.095f;
                cam.transform.LookAt(target,Vector3.up);
                Object.Destroy(CaptureGameplay(name));
            }
            float Emission() => lens.sharedMaterial.GetColor("_EmissionColor").r;
            var disk = (Component)Object.FindFirstObjectByType(GameplayType("FloppyDisk"));
            Assert.That(disk, Is.Not.Null);
            var oldMotion = GamePreferences.ReducedMotion;
            GamePreferences.SetReducedMotion(false);
            try
            {
                Capture("drive-idle");
                disk.transform.position = slot.position - slot.forward * .12f;
                Assert.That((bool)reader.GetType().GetMethod("TryInsert").Invoke(reader, new object[]{disk}), Is.True);
                yield return AwaitStation(()=>Emission()>1, "Read lamp on");
                Capture("drive-reading");
                yield return AwaitStation(()=>Emission()==0 && disk!=null, "Read lamp off between pulses");
                Capture("drive-between-pulses");
                yield return AwaitStation(()=>Emission()>1, "Read lamp on again");
                yield return AwaitStation(()=>disk==null, "Read complete");
                Assert.That(Emission(), Is.Zero);
                Capture("drive-finished");
            }
            finally { GamePreferences.SetReducedMotion(oldMotion); }
        }
    }
}
