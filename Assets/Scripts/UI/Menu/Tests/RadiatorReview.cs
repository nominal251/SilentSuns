#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

using UnityEditor;

using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SilentSuns.Menu.Tests
{
    public partial class TerminalMenuTests
    {
        [UnityTest]
        public IEnumerator R04ArrivalLeak()
        {
            yield return SceneManager.LoadSceneAsync(TerminalShipIntro.ShipScene);
            yield return null; yield return null;
            var nav = (Component)Object.FindAnyObjectByType(GameplayType("NavScreen"));
            var r = TerminalGameSession.Manager.Resources;
            TerminalGameSession.Events.SendMessage("RecordPlay",Resources.Load<GameEventDefinition>("DerelictShip"));
            var chance = typeof(ResourceManager).GetField("transitLeakChance",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
            object oldChance = chance.GetValue(r);
            try
            {
                chance.SetValue(r,1f);
                var go = ReadMember(nav,"startButton");
                var stop = ReadMember(nav,"stopButton");
                var marker = (Transform)ReadMember(nav,"shipPos");
                var target = (Transform)ReadMember(nav,"reticleCenter");
                marker.position = new Vector3(target.position.x-2,target.position.y,marker.position.z);
                Call(go,"Interact",Camera.main.gameObject); yield return null; yield return null;
                Call(go,"StopInteract");
                Call(stop,"Interact",Camera.main.gameObject); yield return null; yield return null;
                Call(stop,"StopInteract");
                Assert.IsFalse(r.SectionDamaged(RadiatorService.Sector));
                Call(go,"Interact",Camera.main.gameObject);yield return null;yield return null;
                Call(go,"StopInteract");
                float until=Time.realtimeSinceStartup+10;
                while((bool)ReadMember(nav,"isMoving") && Time.realtimeSinceStartup<until) yield return null;
                Assert.IsTrue(r.SectionDamaged(RadiatorService.Sector));
                Assert.AreEqual(r.MaxHullPips-1,r.HullPips);
            }
            finally { chance.SetValue(r,oldChance); }
        }

    }
    public class RadiatorServiceTests
    {
        [Test]
        public void R04FlightRules()
        {
            var go=new GameObject("Leak eligibility");
            try
            {
                var r=go.AddComponent<ResourceManager>();
                Assert.IsFalse(r.TryTransitLeak(.8f,0));
                Assert.IsFalse(r.TryTransitLeak(5,.11f));
                Assert.IsTrue(r.TryTransitLeak(5,.08f));
                Assert.IsFalse(r.TryRadiatorLeak());
                Assert.AreEqual(4,r.HullPips);
                Assert.IsTrue(r.TryRepairSection(RadiatorService.Sector));
                Assert.IsFalse(r.TryTransitLeak(5,0));
                r.ResetForNewRun();
                Assert.IsTrue(r.TryTransitLeak(5,0));
                r.ResetForNewRun();
                r.TryConsumeShipParts(r.ShipParts);
                Assert.IsFalse(r.TryRadiatorLeak());
                r.ResetForNewRun();
                r.ApplyHullDamage(4);
                Assert.IsFalse(r.TryTransitLeak(5,0));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void CheckR04()
        {
            var go=new GameObject("Leak test");
            try
            {
                var r=go.AddComponent<ResourceManager>();
                r.ApplyHullDamageAtSection(ResourceManager.HullSection.Reactor);
                r.ApplyHullDamageAtSection(RadiatorService.Sector);
                var a=new RadiatorService(r);
                bool Use(RadiatorService.Part p)=>a.Use(p);
                Assert.IsFalse(Use(RadiatorService.Part.Bleed));
                Use(RadiatorService.Part.Inlet); Use(RadiatorService.Part.Outlet);
                Assert.IsTrue(Use(RadiatorService.Part.Bleed));
                a.Tick(.5f);Assert.IsFalse(Use(RadiatorService.Part.Left));a.Tick(1);
                Use(RadiatorService.Part.Left);Use(RadiatorService.Part.Right);Use(RadiatorService.Part.Cover);
                r.TryConsumeShipParts(r.ShipParts);Assert.IsFalse(Use(RadiatorService.Part.Spare));
                r.AddShipParts(2);Assert.IsTrue(Use(RadiatorService.Part.Spare));
                for(int i=0;i<3;i++){
                    Assert.IsTrue(Use(RadiatorService.Part.Right));
                    Assert.IsFalse(Use(RadiatorService.Part.Right));
                    Assert.IsTrue(Use(RadiatorService.Part.Left));
                }
                Use(RadiatorService.Part.Inlet);Use(RadiatorService.Part.Outlet);
                a.Tick(2); Assert.AreEqual(2,r.ShipParts);
                a.Tick(1);a.Tick(3);
                Assert.IsTrue(r.SectionDamaged(ResourceManager.HullSection.Reactor));
                Assert.IsFalse(r.SectionDamaged(RadiatorService.Sector));
                Assert.AreEqual(1,r.ShipParts);
                r.ApplyHullDamageAtSection(RadiatorService.Sector);a.Tick(.1f);
                Assert.AreEqual(RadiatorService.Phase.Isolate,a.State);
            }
            finally{ Object.DestroyImmediate(go); }
        }
    }
}
#endif