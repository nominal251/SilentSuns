#if UNITY_EDITOR
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SilentSuns.Menu.Tests
{
    public partial class TerminalMenuTests
    {
        [UnityTest]
        public IEnumerator StationaryBearingFollowsDistance()
        {
            yield return SceneManager.LoadSceneAsync(TerminalShipIntro.ShipScene);
            yield return null; yield return null;
            var nav = Object.FindFirstObjectByType(GameplayType("NavScreen"));
            var scanner = Object.FindFirstObjectByType(GameplayType("WideFieldScanner"));
            var console = (Component)ReadMember(ReadMember(nav,"upButton"),"FocusStation");
            var vertical = (Transform)ReadMember(nav,"verticalLine");
            var horizontal = (Transform)ReadMember(nav,"horizontalLine");
            var oldRate = Time.captureDeltaTime;
            try
            {
                Time.captureDeltaTime = .05f;
                Call(console,"Interact",Camera.main.gameObject);
                yield return null; yield return null;
                Assert.IsTrue((bool)ReadMember(nav,"PlottingCourse"));
                var target = (GameObject)ReadMember(scanner,"currentPlanet");
                int far = 0;
                for (int k=0; k<2; k++)
                {
                    var aim = target.transform.position + Vector3.right *
                        (k==0 ? 30f : .25f + (float)ReadMember(scanner,"fullConfidenceMargin"));
                    vertical.position = new Vector3(aim.x,vertical.position.y,vertical.position.z);
                    horizontal.position = new Vector3(horizontal.position.x,aim.y,horizontal.position.z);
                    yield return null; yield return null;
                    float phase = (float)ReadMember(scanner,"toneProgress");
                    int pulses = 0;
                    for (int i=0; i<70; ++i)
                    {
                        yield return null;
                        float next = (float)ReadMember(scanner,"toneProgress");
                        if (next < phase) pulses++;
                        phase = next;
                    }
                    Debug.Log($"Stationary scanner pass {k}: {pulses} pulses");
                    if (k==0) { far = pulses; Assert.That(far,Is.InRange(2,3)); }
                    else Assert.Greater(pulses,far*2);
                }
                TerminalToolInput.CloseActive();
                yield return null; yield return null;
                Assert.AreEqual(0f,ReadMember(scanner,"toneProgress"));
            }
            finally { Time.captureDeltaTime = oldRate; TerminalToolInput.CloseActive(); }
        }

        [UnityTest]
        public IEnumerator DriveLampFollowsOpenFloppyLog()
        {
            yield return SceneManager.LoadSceneAsync(TerminalShipIntro.ShipScene);
            yield return null; yield return null;
            var reader = (Component)Object.FindFirstObjectByType(GameplayType("FloppyReader"));
            var disk = Object.FindFirstObjectByType(GameplayType("FloppyDisk"));
            var ui = (MasterComputerUI)ReadMember(ReadMember(reader,"station"),"UI");
            var lens = (MeshRenderer)ReadMember(reader,"lens");
            Assert.IsNotNull(lens);
            var idle = lens.sharedMaterial;
            var reduced = GamePreferences.ReducedMotion;
            GamePreferences.SetReducedMotion(false);
            var steady = GamePreferences.SteadyLights;
            try
            {
                GamePreferences.SetOption("SteadyLights",0);
                Assert.IsTrue((bool)Call(reader,"TryInsert",disk));
                int index = ui.Data.Logs.Count - 1;
                Assert.IsTrue(ui.Data.Logs[index].FromFloppy);
                ui.ConfigureStartup(null,0);
                ui.SetInUse(true);
                float deadline = Time.realtimeSinceStartup + 15;
                while (!ui.Ready && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.IsTrue(ui.Ready);
                Assert.AreSame(idle,lens.sharedMaterial);
                const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
                typeof(MasterComputerUI).GetField("nextArchiveRoll",flags).SetValue(ui,float.PositiveInfinity);
                ui.SelectPage(1);
                while (ui.Transitioning) yield return null;
                ui.SelectRecord(index);
                bool lit = false, dark = false, relit = false;
                for (float end = Time.time + 1.65f; Time.time < end;)
                {
                    yield return null;
                    if (lens.sharedMaterial == idle) dark |= lit;
                    else { lit = true; relit |= dark; }
                }
                Assert.IsTrue(relit,"Expected a full blink cycle while reading.");
                ui.SendMessage("ChangeSelectedLogReadState");
                yield return null;
                Assert.AreSame(idle,lens.sharedMaterial);
                ui.SendMessage("OpenLogFolder",true);
                ui.SelectRecord(ui.Data.ArchivedLogs.Count - 1);
                GamePreferences.SetOption("SteadyLights",1);
                yield return null;
                for (float end = Time.time + .85f; Time.time < end; )
                {
                    Assert.AreNotSame(idle,lens.sharedMaterial);
                    yield return null;
                }
                ui.SelectPage(0);
                yield return null;
                Assert.AreSame(idle,lens.sharedMaterial);
                ui.SetInUse(false);
            }
            finally
            {
                GamePreferences.SetOption("SteadyLights",steady ? 1 : 0);
                GamePreferences.SetReducedMotion(reduced);
            }
        }

        [UnityTest]
        public IEnumerator OffsetDiskTransfersFromHand()
        {
            yield return SceneManager.LoadSceneAsync(TerminalShipIntro.ShipScene);
            yield return null; yield return null;
            var reader = (Component)Object.FindFirstObjectByType(GameplayType("FloppyReader"));
            var disk = (Component)Object.FindFirstObjectByType(GameplayType("FloppyDisk"));
            var carry = disk.GetComponent(GameplayType("PhysicsInteractable"));
            var slot = (Transform)ReadMember(reader,"slotPoint");
            var holder = (Component)ReadMember(reader,"interactor");
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            var released = carry.GetType().GetEvent("Released");
            holder.GetType().GetField("heldObject",flags).SetValue(holder,carry);
            released.AddEventHandler(carry,System.Delegate.CreateDelegate(released.EventHandlerType,holder,
                holder.GetType().GetMethod("HandleReleased",flags)));
            Call(carry,"Interact",Camera.main.gameObject);
            Assert.IsTrue((bool)ReadMember(carry,"IsCarried"));
            var body = disk.GetComponent<Rigidbody>();
            body.position = slot.TransformPoint(new Vector3(.15f,.08f,-.17f));
            reader.SendMessage("FixedUpdate");
            Assert.IsTrue((bool)ReadMember(disk,"IsInserted"));
            Assert.IsNull(ReadMember(holder,"HeldObject"));
            Assert.IsFalse((bool)ReadMember(carry,"IsCarried"));
            Assert.IsTrue(slot.Find("Slot backing").GetComponent<BoxCollider>().enabled);
        }
    }
}
#endif
