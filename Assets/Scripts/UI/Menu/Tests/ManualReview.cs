using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SilentSuns.Menu.Tests
{
    public partial class TerminalMenuTests
    {
        [UnityTest]
        public IEnumerator ManualReviewRecordsLastReadings()
        {
            yield return LoadSurface("AcidSprings");
            var suit=SurfacePlayer().GetComponent(GameplayType("PlayerHealth"));
            var tank=TerminalGameSession.Manager.Resources;
            tank.DrainOxygen(tank.OxygenCapacity*.31f);
            Call(suit,"HurtBy",100f,"Acid exposure");
            float deadline = Time.realtimeSinceStartup+15;
            while (SceneManager.GetActiveScene().name!="GameOverScene" && Time.realtimeSinceStartup<deadline)
                yield return null;
            yield return WaitForFailureChoices();
            Object.Destroy(CaptureGameplay("LastReadings"));
            string Value(string key)=>GameObject.Find(key+" value").GetComponent<TMPro.TMP_Text>().text;
            Assert.AreEqual("ACID EXPOSURE",Value("LAST FAULT"));
            Assert.AreEqual("ACHERON",Value("LOCATION"));
            Assert.That(Value("OXYGEN"),Does.EndWith("%"));
        }

        [UnityTest]
        public IEnumerator ManualReviewAccessibleInstruments()
        {
            yield return LoadSurface("AcidSprings");
            GamePreferences.BeginEdit();
            try
            {
                GamePreferences.SetOption("PatternCues",1);
                GamePreferences.SetOption("SoundCaptions",1);
                GamePreferences.SetOption("CaptionScale",1.3f);
                GamePreferences.SetOption("SteadyLights",1);
                Assert.IsTrue(GamePreferences.SteadyLights);
                var station=(Component)Object.FindAnyObjectByType(GameplayType("PHAnalysisMinigame"));
                var manager=(Component)ReadMember(station,"minigameManager");
                Call(station,"SetPaused",false);
                Call(station,"TriggerObjectiveStart");
                Call(manager,"StartMinigame",station);
                yield return null;
                yield return null;
                var sample=(TMPro.TMP_Text)ReadMember(station,"sampleCode");
                Assert.IsTrue(sample.gameObject.activeInHierarchy);
                var codes=(TMPro.TMP_Text[])ReadMember(station,"scaleCodes");
                Assert.AreEqual(15,codes.Select(x=>x.text).Distinct().Count());
                Assert.AreEqual(sample.text,codes[(int)ReadMember(station,"color")].text);
                yield return new WaitForSecondsRealtime(.53f);
                Assert.IsNotNull(Object.FindAnyObjectByType<EquipmentCaption>());
                Object.Destroy(CaptureGameplay("Match"));
                GamePreferences.SetOption("PatternCues",0);
                yield return null;
                yield return null;
                Assert.IsFalse(sample.gameObject.activeInHierarchy);
            }
            finally { GamePreferences.EndEdit(); }
        }

        [UnityTest]
        public IEnumerator BookReviewSurface()
        {
            yield return LoadSurface("AcidSprings");
            var pause=Object.FindAnyObjectByType<TerminalPause>();
            yield return new WaitForSecondsRealtime(.75f);
            var open=typeof(TerminalPause).GetMethod("ReadBook",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
            open.Invoke(pause,new object[]{true});
            yield return new WaitForSecondsRealtime(.35f);
            Assert.IsTrue(pause.IsPaused);
            var modal=TerminalModal.Current;
            var mount=modal.GetComponent<Canvas>();
            Assert.AreEqual(RenderMode.WorldSpace,mount.renderMode);
            Assert.AreSame(Camera.main,mount.worldCamera);
            var next=modal.Body.Find("Field binder/Next sheet").GetComponent<UnityEngine.UI.Button>();
            next.onClick.Invoke();
            next.onClick.Invoke();
            yield return new WaitForSecondsRealtime(.35f);
            Object.Destroy(CaptureGameplay("Outside"));
            Assert.IsEmpty(modal.Body.GetComponentsInChildren<TMPro.TMP_Text>());
            modal.Close();
            yield return new WaitForSecondsRealtime(.55f);
            Assert.IsFalse(pause.IsPaused);
            Assert.IsTrue(Time.timeScale>0);
        }

        [UnityTest]
        public IEnumerator ManualReviewShowsOnlyDiscoveredContacts()
        {
            yield return SceneManager.LoadSceneAsync(TerminalShipIntro.ShipScene);
            yield return null;
            var player = SurfacePlayer();
            HoldPlayer(player);
            ((Behaviour)player).enabled=false;
            var bay=(Component)Object.FindAnyObjectByType(GameplayType("SuitMaintenanceStation"));
            var camera=Camera.main;
            camera.transform.SetPositionAndRotation(bay.transform.TransformPoint(0,.35f,-3.45f),bay.transform.rotation);
            yield return new WaitForSecondsRealtime(.45f);
            Object.Destroy(CaptureGameplay("Clock"));
            var pause=Object.FindAnyObjectByType<TerminalPause>();
            pause.Pause();
            yield return new WaitForSecondsRealtime(.45f);
            Object.Destroy(CaptureGameplay("Pause"));
            var manual=GameObject.Find("Player Manual").GetComponent<TerminalButton>();
            manual.onClick.Invoke();
            yield return new WaitForSecondsRealtime(.3f);
            var modal=TerminalModal.Current;
            Assert.That(modal,Is.Not.Null);
            Object.Destroy(CaptureGameplay("Manual"));
            void Turn(string button) => modal.Body.Find("Field binder/"+button).GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            void VerifyInk()
            {
                Assert.IsEmpty(modal.Body.GetComponentsInChildren<TMPro.TMP_Text>());
                foreach(var entry in modal.Body.GetComponentsInChildren<FieldInk>())
                {
                    var mesh=entry.canvasRenderer.GetMesh();
                    Assert.Greater(mesh.vertexCount,0,entry.words);
                    float bottom=mesh.vertices.Max(point=>-entry.rectTransform.anchoredPosition.y-(entry.rectTransform.localRotation*point).y);
                    if(entry.name!="Leaf" && entry.name!="Tab" && entry.transform.parent.name is "Verso" or "Recto")
                        Assert.Less(bottom,703f,entry.words);
                }
            }
            VerifyInk();
            Assert.IsNull(modal.Body.Find("Field binder/LOG"));
            Assert.IsNull(modal.Body.Find("Field binder/FIX"));
            if(System.Environment.GetEnvironmentVariable("BOOK_TURN_CAPTURE")=="1")
            {
                // Encoding PNGs stalls unscaled time. Step the real turn at
                // a fixed interval so the capture includes both sides of the leaf.
                var tick=modal.tick;
                var advance=typeof(FlightManual).GetMethod("AdvanceTurn",
                    System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
                try
                {
                    modal.tick=null;
                    Turn("Next sheet");
                    for(int frame=0;frame<15;frame++)
                    {
                        advance.Invoke(tick.Target,new object[]{1f/40});
                        yield return null;
                        Object.Destroy(CaptureGameplay($"Leaf{frame:00}"));
                    }
                }
                finally { modal.tick=tick; }
            }
            else Turn("Next sheet");
            yield return new WaitForSecondsRealtime(.35f);
            Object.Destroy(CaptureGameplay("Controls")); VerifyInk();
            var binder=modal.Body.Find("Field binder");
            void CheckOpenSpread(string number)
            {
                Assert.AreEqual(number,binder.Find("Verso/Leaf").GetComponent<FieldInk>().words);
                foreach(string side in new[]{"Verso","Recto"})
                {
                    var page=binder.Find(side);
                    Assert.IsTrue(page.gameObject.activeInHierarchy);
                    Assert.AreEqual(Vector3.one,page.localScale);
                    Assert.AreEqual(Quaternion.identity,page.localRotation);
                }
                Assert.IsFalse(binder.GetComponentsInChildren<Transform>().Any(t=>t.name=="Turning page" || t.name=="Page shadow"));
            }
            CheckOpenSpread("03");
            Turn("Previous sheet");
            yield return new WaitForSecondsRealtime(.4f);
            CheckOpenSpread("01");
            GamePreferences.BeginEdit();
            try
            {
                GamePreferences.SetReducedMotion(true);
                Turn("Next sheet");
                CheckOpenSpread("03");
                Turn("Previous sheet");
                CheckOpenSpread("01");
            }
            finally { GamePreferences.EndEdit(); }
            modal.Close();
            yield return null;
            var planet=Object.FindObjectsByType(GameplayType("Planet"),FindObjectsInactive.Include)
                .Cast<Component>().First(p=>(string)ReadMember(p,"surfaceScene")=="AcidSprings");
            planet.gameObject.SetActive(true);
            manual.onClick.Invoke();
            modal=TerminalModal.Current;
            Turn("LOG/Open LOG");
            yield return new WaitForSecondsRealtime(.4f);
            Assert.IsNull(modal.Body.Find("Field binder/Verso/Planet"));
            Assert.NotNull(modal.Body.Find("Field binder/Verso/Exposure"));
            Object.Destroy(CaptureGameplay("Contact"));
            VerifyInk();
            Turn("Next sheet");
            yield return null;
            Assert.NotNull(modal.Body.Find("Field binder/Verso/Contact"));
            modal.Close();
            yield return null;
            TestField(planet,"imageComplete",true);
            TestField(planet,"waveformComplete",true);
            TestField(planet,"compComplete",true);
            TestField(planet,"measuredWaterPH",3);
            manual.onClick.Invoke();
            modal=TerminalModal.Current;
            Turn("LOG/Open LOG");
            yield return new WaitForSecondsRealtime(.4f);
            Assert.NotNull(modal.Body.Find("Field binder/Verso/Planet"));
            Object.Destroy(CaptureGameplay("Signal")); VerifyInk();
            var wave=modal.Body.Find("Field binder/Recto/Illustration").GetComponent<ManualFigure>().trace;
            Assert.AreEqual(new Vector3((float)ReadMember(planet,"sineMag"),(float)ReadMember(planet,"sineFreq"),
                (float)ReadMember(planet,"sineOffset")),wave);
            Turn("Next sheet");
            yield return new WaitForSecondsRealtime(.35f);
            Object.Destroy(CaptureGameplay("Scan"));
            VerifyInk();
            Turn("Next sheet");
            yield return new WaitForSecondsRealtime(.35f);
            Object.Destroy(CaptureGameplay("Notes"));
            VerifyInk();
            Assert.That(modal.Body.Find("Field binder/Recto/WATER SAMPLE").GetComponent<FieldInk>().words,Does.Contain("pH 3"));
            modal.Close();
            yield return null;
            pause.Resume();
            yield return new WaitForSecondsRealtime(.5f);
            GamePreferences.BeginEdit();
            try
            {
                GamePreferences.SetOption("PatternCues",1);
                var systems=TerminalGameSession.Manager.Resources;
                systems.Breaker.Trip(1);
                systems.ApplyHullDamageAtSection(ResourceManager.HullSection.Radiators);
                foreach (string name in new[]{"RadiatorStation","BreakerStation"})
                {
                    var station=(Component)Object.FindAnyObjectByType(GameplayType(name));
                    camera.transform.SetPositionAndRotation(station.transform.TransformPoint(0,0,-.86f),station.transform.rotation);
                    yield return new WaitForSecondsRealtime(.45f);
                    Object.Destroy(CaptureGameplay(name));
                }
                camera.transform.SetPositionAndRotation(bay.transform.TransformPoint(0,.35f,-3.45f),bay.transform.rotation);
                pause.Pause();
                yield return new WaitForSecondsRealtime(.35f);
                manual.onClick.Invoke();
                modal=TerminalModal.Current;
                Turn("FIX/Open FIX");
                yield return new WaitForSecondsRealtime(.35f);
                Object.Destroy(CaptureGameplay("Coolant")); VerifyInk();
                Turn("Next sheet");
                yield return new WaitForSecondsRealtime(.35f);
                Object.Destroy(CaptureGameplay("Fuses")); VerifyInk();
                modal.Close();
                pause.Resume();
            }
            finally { GamePreferences.EndEdit(); }
        }
    }
}
