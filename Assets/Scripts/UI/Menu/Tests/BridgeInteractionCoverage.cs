using System.Collections;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SilentSuns.Menu.Tests
{
    public partial class TerminalMenuTests
    {
        [UnityTest]
        public IEnumerator ShipScreensFollowOrbitAndCryo()
        {
            yield return OpenMaster();
            var manager = ScreenPart("PlanetManager");
            Component Feed(string type) => Object.FindObjectsByType(GameplayType("ShipSurveyReadout"), FindObjectsSortMode.None)
                .Cast<Component>().Single(c => ReadMember(c,"instrument").ToString() == type);
            var log = Feed("Catalog");
            var scope = Feed("Telescope");
            string MasterLine(string name) => ((TMP_Text)ReadMember(master.UI,name)).text;
            Assert.That(((TMP_Text[,])ReadMember(log,"manifestCells")).GetLength(0), Is.Zero);
            var acid = PrepareAcheronOrbit(manager);
            yield return new WaitForSecondsRealtime(.55f);
            Assert.That(MasterLine("catalogState"),Is.EqualTo("CRYO LOCKED"));
            Assert.That(MasterLine("nextAction"),Does.StartWith("DEPLOY LANDER"));
            Assert.That(((TMP_Text[,])ReadMember(log,"manifestCells")).GetLength(0), Is.EqualTo(2));
            var pips = (MasterComputerGraphic[])ReadMember(master.UI,"pips");
            Assert.That(pips.Count(p => p.isActiveAndEnabled && p.drawing == MasterComputerGraphic.Drawing.LitStar),Is.EqualTo(3));
            Assert.That(pips[3].drawing,Is.EqualTo(MasterComputerGraphic.Drawing.HollowStar));
            CaptureMaster("master-new");
            foreach (var feed in new[]{scope,log})
            {
                Assert.That(ReadMember(feed,"illustrated"),Is.SameAs(acid));
                var art = (Material)ReadMember(feed,"planetMaterial");
                Assert.That(art.GetFloat("_PlanetOnly"), Is.EqualTo(1f));
                Assert.That(art.GetFloat("_Springs"), Is.EqualTo(1f));
            }
            Call(manager,"DebugCompleteSystem");
            yield return new WaitForSecondsRealtime(.45f);
            Assert.That(MasterLine("catalogState"),Is.EqualTo("CRYO READY"));
            Assert.That(pips[3].drawing,Is.EqualTo(MasterComputerGraphic.Drawing.LitStar));
            CaptureMaster("master-ready");
            Call(manager,"AdvanceToNextSystem");
            yield return new WaitForSecondsRealtime(.45f);
            Assert.That(MasterLine("catalogState"),Is.EqualTo("CRYO LOCKED"));
            Assert.That(MasterLine("currentSystem"),Is.EqualTo("SYS 02"));
            Assert.That(((TMP_Text[,])ReadMember(log,"manifestCells")).GetLength(0), Is.Zero);
            Assert.That(((UnityEngine.UI.RawImage)ReadMember(scope,"globe")).enabled, Is.False);
            CaptureMaster("master-next");
        }

        [UnityTest]
        public IEnumerator SurveyReportsRepairsAndWaitsForFieldwork()
        {
            yield return OpenMaster();
            var manager = ScreenPart("PlanetManager");
            var acid = PrepareAcheronOrbit(manager);
            var feeds = Object.FindObjectsByType(GameplayType("ShipSurveyReadout")).Cast<Component>().ToArray();
            Component Feed(string type) => feeds.Single(c => ReadMember(c,"instrument").ToString() == type);
            string Line(object source, string name) => ((TMP_Text)ReadMember(source,name)).text;
            var probe = Feed("Probe");
            var ship = TerminalGameSession.Manager.Resources;
            yield return new WaitForSecondsRealtime(.5f);
            Assert.That(Line(probe,"instruction"), Does.Contain("Deploy lander"));
            var checklist = (TerminalButton)ReadMember(master.UI,"catalogButton");
            checklist.onClick.Invoke();
            yield return null;
            Assert.That(Line(master.UI,"surveyNote"), Does.Contain("21% O2"));
            Assert.That(((TMP_Text)ReadMember(master.UI,"surveyNote")).isTextOverflowing, Is.False);
            CaptureMaster("master-checklist");
            checklist.onClick.Invoke();
            ship.ApplyHullDamageAtSection(ResourceManager.HullSection.LandingGear);
            yield return new WaitForSecondsRealtime(.5f);
            Assert.That(Line(master.UI,"nextAction"), Does.StartWith("REPAIR LANDING GEAR"));
            Assert.AreEqual("GEAR FAULT",Line(Feed("Telescope"),"access"));
            Assert.AreEqual("GEAR FAULT",Line(Feed("Catalog"),"access"));
            Assert.That(Line(probe,"instruction"), Does.Contain("Repair landing gear"));
            CaptureMaster("master-gear");
            Assert.IsTrue(ship.RestoreLandingGear());
            yield return new WaitForSecondsRealtime(.5f);
            Assert.That(Line(probe,"instruction"), Does.Contain("Deploy lander"));
            Call(manager,"ClearCurrentPlanet");
            yield return new WaitForSecondsRealtime(.5f);
            Assert.AreEqual("SURVEYS FILED   01/04",Line(master.UI,"surfaceState"));
            Assert.That(Line(master.UI,"surveyNote"), Does.Not.Contain("O2"));
            Assert.AreEqual("NO CARRIER",Line(probe,"title"));
            Assert.IsEmpty(Line(probe,"status"));
            CaptureMaster("master-due");
            TestField(manager,"currentSystemLanderComplete",true);
            yield return new WaitForSecondsRealtime(.5f);
            Assert.AreEqual("SURVEYS FILED   02/04",Line(master.UI,"surfaceState"));
            Call(manager,"SetCurrentPlanet",acid);
            yield return new WaitForSecondsRealtime(.5f);
            Assert.AreEqual("Surface survey filed.", Line(probe,"instruction"));
            Assert.That(Line(probe,"status"),Does.EndWith("FILED"));
            Assert.That(Line(master.UI,"nextAction"),Does.Not.Contain("DEPLOY"));
            var other = ((IList)ReadMember(manager,"planets")).Cast<Component>().Single(p => (string)ReadMember(p,"name") == "41 Magos a");
            Call(manager,"SetCurrentPlanet",other);
            yield return new WaitForSecondsRealtime(.5f);
            Assert.That(Line(master.UI,"surveyNote"), Does.Contain("94% CO2"));
            Assert.AreEqual("41 MAGOS A", Line(probe,"title"));
            Assert.That(Line(probe,"status"), Does.EndWith("ORBIT ONLY"));
        }

        [UnityTest]
        public IEnumerator OptionalAlarmCaptionsStayReadable()
        {
            yield return LoadSurface("AcidSprings");
            var player = SurfacePlayer();
            var breathing = player.GetComponent(GameplayType("SuitBreathing"));
            var resources = TerminalGameSession.Manager.Resources;
            GamePreferences.BeginEdit();
            try
            {
                GamePreferences.SetOption("SoundCaptions",0);
                EquipmentCaption.Warn("Silent");
                Assert.IsNull(Object.FindAnyObjectByType<EquipmentCaption>());
                GamePreferences.SetOption("SoundCaptions",1);
                var alarm = (AudioSource)ReadMember(breathing,"alarm");
                alarm.mute = true;
                resources.DrainOxygen(resources.OxygenCapacity * .94f);
                yield return new WaitForSeconds(.25f);
                var caption = Object.FindAnyObjectByType<EquipmentCaption>();
                Assert.IsNotNull(caption);
                var line = (TMP_Text)ReadMember(caption,"line");
                Assert.AreEqual("[Low oxygen alarm]",line.text);
                EquipmentCaption.Play("Routine click");
                Assert.AreEqual("[Low oxygen alarm]",line.text);
                GamePreferences.SetOption("SoundCaptions",0);
                yield return null;
                yield return null;
                Assert.IsFalse(caption.GetComponent<Canvas>().enabled);
            }
            finally { GamePreferences.EndEdit(); }
        }

        private Component PrepareAcheronOrbit(Component manager)
        {
            ((Behaviour)ScreenPart("ShipPlanetDetector")).enabled = false;
            var planets = ((IList)ReadMember(manager,"planets")).Cast<Component>().ToArray();
            var acid = planets.Single(p => (bool)ReadMember(p,"IsAcidSprings"));
            var other = planets.Single(p => (string)ReadMember(p,"name") == "41 Magos a");
            foreach (var p in new[]{acid,other})
            {
                p.gameObject.SetActive(true);
                foreach (string field in new[]{"compComplete","waveformComplete","imageComplete"})
                    p.GetType().GetField(field).SetValue(p,true);
            }
            Call(manager,"SetCurrentPlanet",acid);
            return acid;
        }

        [UnityTest]
        public IEnumerator ShipTelescopeFilesOnlyInOrbit()
        {
            yield return SceneManager.LoadSceneAsync(TerminalShipIntro.ShipScene);
            yield return null;
            var manager = ScreenPart("PlanetManager");
            ((Behaviour)ScreenPart("ShipPlanetDetector")).enabled = false;
            var contacts = ((IList)ReadMember(manager,"planets")).Cast<Component>().Take(2).ToArray();
            foreach (var p in contacts) p.gameObject.SetActive(true);
            TestField(manager,"_exposureSeconds",2f);
            Call(manager,"SetCurrentPlanet",contacts[0]);
            yield return new WaitForSeconds(.45f);
            Assert.That((float)ReadMember(manager,"ImageProgress"),Is.InRange(.01f,.99f));
            Assert.That((bool)ReadMember(contacts[0],"imageComplete"),Is.False);
            Call(manager,"SetCurrentPlanet",contacts[1]);
            Assert.That((float)ReadMember(manager,"ImageProgress"),Is.Zero);
            yield return new WaitForSeconds(2.25f);
            Assert.That((bool)ReadMember(contacts[1],"imageComplete"),Is.True);
            Assert.That((bool)ReadMember(contacts[0],"imageComplete"),Is.False);
            Call(manager,"ClearCurrentPlanet");
            Assert.That((float)ReadMember(manager,"ImageProgress"),Is.Zero);
            Call(manager,"SetCurrentPlanet",contacts[1]);
            Assert.That((float)ReadMember(manager,"ImageProgress"),Is.EqualTo(1f));
        }

        [UnityTest]
        public IEnumerator ShipGlobeMatchesArchive()
        {
            yield return SceneManager.LoadSceneAsync(TerminalShipIntro.ShipScene);
            yield return null;
            var player = SurfacePlayer();
            HoldPlayer(player);
            var manager = ScreenPart("PlanetManager");
            var acid = PrepareAcheronOrbit(manager);
            var record = new SurveyReceipt.Contact {
                Name = (string)ReadMember(acid,"name"), SystemNumber = 1, AcidSprings = true
            };
            var feeds = Object.FindObjectsByType(GameplayType("ShipSurveyReadout"), FindObjectsSortMode.None)
                .Cast<Component>().Where(c => ReadMember(c,"instrument").ToString() is "Catalog" or "Telescope").ToArray();
            Assert.That(feeds.Length, Is.EqualTo(2));
            yield return new WaitForSecondsRealtime(.4f);
            foreach (var feed in feeds)
            {
                var material = (Material)ReadMember(feed,"planetMaterial");
                Assert.That(material.GetFloat("_Record"),Is.EqualTo((float)record.IllustrationSeed));
            }
            foreach (string screen in new[]{"TelescopeTexture","ObjectiveTrackerTexture"})
            {
                var console = Object.FindObjectsByType(GameplayType("ShipInstrumentStation"),FindObjectsSortMode.None)
                    .Cast<Component>().Single(c => c.GetComponent<Renderer>().sharedMaterial.name == screen);
                Call(console,"Interact",player.gameObject);
                yield return new WaitForSecondsRealtime(.9f);
                if (!string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("SILENT_SUNS_MENU_CAPTURES")))
                    Object.Destroy(CaptureGameplay(screen == "TelescopeTexture" ? "scope-new" : "log-new"));
                TerminalToolInput.CloseActive();
                yield return null;
            }
            var other = ((IList)ReadMember(manager,"planets")).Cast<Component>()
                .Single(p => (string)ReadMember(p,"name") == "41 Magos a");
            Call(manager,"SetCurrentPlanet",other);
            yield return new WaitForSecondsRealtime(.4f);
            foreach (var feed in feeds)
            {
                Assert.That(ReadMember(feed,"illustrated"), Is.SameAs(other));
                Assert.That(((Material)ReadMember(feed,"planetMaterial")).GetFloat("_Springs"), Is.Zero);
            }
        }

        [UnityTest]
        public IEnumerator BridgeInteractionCoverage()
        {
            yield return SceneManager.LoadSceneAsync(TerminalShipIntro.ShipScene);
            yield return null;
            var player = SurfacePlayer();
            HoldPlayer(player);
            var stations = Object.FindObjectsByType(GameplayType("ShipInstrumentStation"), FindObjectsSortMode.None).Cast<Component>();
            Component Station(string feed) => stations.Single(c => c.GetComponent<Renderer>().sharedMaterial.name == feed);
            var wave = Station("WaveformRenderTexture");
            Call(wave,"Interact",player.gameObject);
            yield return new WaitForSecondsRealtime(.85f);
            var tuner = ScreenPart("SineUpdater");
            var magUp = (Component)ReadMember(tuner,"magUpButton");
            var key = (Component)ReadMember(tuner,"magDownButton");
            IEnumerator Pad(GamepadButton input)
            {
                InputSystem.QueueStateEvent(gamepad,new GamepadState().WithButton(input));
                yield return null; yield return null;
                InputSystem.QueueStateEvent(gamepad,new GamepadState());
                yield return null; yield return null;
            }
            yield return Pad(GamepadButton.DpadRight);
            Assert.That(ReadMember(wave,"selected"),Is.SameAs(magUp));
            yield return Pad(GamepadButton.DpadDown);
            Assert.That(ReadMember(wave,"selected"),Is.SameAs(key));
            var collider = key.GetComponent<Collider>();
            var cap = key.GetComponent<MeshRenderer>();
            var legend = key.GetComponentInChildren<TMP_Text>();
            var rest = legend.transform.position;
            var hit = collider.bounds;
            Assert.That((legend.fontStyle & FontStyles.Underline) != 0);
            InputSystem.QueueStateEvent(gamepad,new GamepadState().WithButton(GamepadButton.South));
            yield return null; yield return null;
            Assert.That(cap.additionalVertexStreams,Is.Not.Null);
            Assert.That(Vector3.Distance(rest,legend.transform.position),Is.InRange(.002f,.0045f));
            Assert.That(collider.bounds,Is.EqualTo(hit));
            InputSystem.QueueStateEvent(gamepad,new GamepadState());
            yield return null; yield return null;
            Assert.That(cap.additionalVertexStreams,Is.Null);
            Assert.That(Vector3.Distance(rest,legend.transform.position),Is.LessThan(.0001f));
            yield return Pad(GamepadButton.DpadRight);
            Assert.That(ReadMember(wave,"selected"),Is.SameAs(ReadMember(tuner,"freqDownButton")));
            TerminalToolInput.CloseActive();
            yield return null;
            Call(Station("CompScannerTexture"),"Interact",player.gameObject);
            yield return new WaitForSecondsRealtime(.8f);
            var scanner=ScreenPart("CompScanner");
            var manager=ReadMember(scanner,"planetManager");
            ((Behaviour)ScreenPart("ShipPlanetDetector")).enabled=false;
            var contacts=((IList)ReadMember(manager,"planets")).Cast<Component>().ToArray();
            var manifest = Object.FindObjectsByType(GameplayType("ShipSurveyReadout"), FindObjectsSortMode.None).Cast<Component>()
                .Single(c=>ReadMember(c,"instrument").ToString()=="Catalog");
            Assert.That(((TMP_Text[,])ReadMember(manifest,"manifestCells")).GetLength(0),Is.Zero);
            var contact=contacts[0]; contact.gameObject.SetActive(true);
            Call(manager,"SetCurrentPlanet",contact);
            var scanKey=(Component)ReadMember(scanner,"startButton");
            var screen=(TMP_Text)ReadMember(scanner,"compText");
            Call(scanKey,"Interact",player.gameObject); Call(scanKey,"StopInteract");
            yield return new WaitForSeconds(.25f);
            Call(scanKey,"Interact",player.gameObject); Call(scanKey,"StopInteract");
            yield return null; yield return null;
            Assert.That(screen.text,Does.Contain("IN PROGRESS"));
            Call(manager,"ClearCurrentPlanet"); yield return null; yield return null;
            Assert.That(screen.text,Does.Contain("LEFT ORBIT"));
            Object.Destroy(CaptureGameplay("Scan-interrupted"));
            Call(manager,"SetCurrentPlanet",contact); yield return null; yield return null;
            Assert.That(screen.text,Does.Contain("restart"));
            Object.Destroy(CaptureGameplay("Scan-restart"));
            Call(scanKey,"Interact",player.gameObject); Call(scanKey,"StopInteract");
            yield return new WaitForSeconds(7f);
            Assert.That(screen.text,Does.Contain("SCAN FILED"));
            var catalog=Object.FindObjectsByType(GameplayType("ShipSurveyReadout"),FindObjectsSortMode.None).Cast<Component>()
                .Single(c=>ReadMember(c,"instrument").ToString()=="Catalog");
            yield return new WaitForSecondsRealtime(.38f);
            var cells=(TMP_Text[,])ReadMember(catalog,"manifestCells");
            Assert.That(cells[0,0].text,Does.Not.Contain("UNLOCATED"));
            Assert.That(cells[0,1].text,Is.EqualTo("OPEN"));
            Assert.That(cells[0,2].text,Is.EqualTo("FILED"));
            Assert.That(cells.GetLength(0),Is.EqualTo(1));
            TerminalToolInput.CloseActive();
            yield return null;
            Call(Station("ObjectiveTrackerTexture"),"Interact",player.gameObject);
            yield return new WaitForSecondsRealtime(.85f);
            Object.Destroy(CaptureGameplay("Contact-manifest"));
        }
    }
}
