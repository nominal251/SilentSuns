using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SilentSuns.Menu.Tests
{
    public partial class TerminalMenuTests
    {
        [UnityTest]
        public IEnumerator ActiveShipMissingScanLocksCryo()
        {
            yield return SceneManager.LoadSceneAsync(TerminalShipIntro.ShipScene);
            yield return null;
            var station = ScreenPart("CryoStation");
            var manager = ReadMember(station, "planetManager");
            Call(manager, "DebugCompleteSystem");
            Assert.That(Call(station, "SystemComplete"), Is.True);
            var contact = ((IList)ReadMember(manager, "planets"))[0];
            contact.GetType().GetField("compComplete").SetValue(contact, false);
            Assert.That(Call(station, "SystemComplete"), Is.False);
        }

        [UnityTest]
        public IEnumerator NewFlightClearsArchivedContacts()
        {
            yield return SceneManager.LoadSceneAsync(TerminalShipIntro.ShipScene);
            yield return null;
            SurveyReceipt.Record(1, new[]{new SurveyReceipt.Contact {Name="Test contact"}});
            var archive = (IList)typeof(SurveyReceipt).GetField("archive",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null);
            Assert.That(archive.Count, Is.Positive);
            TerminalGameSession.StartNewRun();
            Assert.That(archive.Count, Is.Zero);
        }

        [UnityTest]
        public IEnumerator FiledSurveyArchiveOnPhysicalMonitor()
        {
            SurveyReceipt.Clear();
            var type = GameplayType("Planet");
            var contacts = Object.FindObjectsByType(type,FindObjectsInactive.Include,FindObjectsSortMode.None)
                .Cast<Component>().Where(p => (int)type.GetField("system").GetValue(p)==1)
                .OrderBy(p => (string)type.GetField("name").GetValue(p)).Take(3).ToArray();
            Assert.That(contacts.Length,Is.GreaterThan(1));
            var planets = Array.CreateInstance(type,contacts.Length);
            for(int i=0;i<contacts.Length;i++)
            {
                contacts[i].gameObject.SetActive(true);
                type.GetField("imageComplete").SetValue(contacts[i],i==0);
                type.GetField("waveformComplete").SetValue(contacts[i],true);
                type.GetField("compComplete").SetValue(contacts[i],i==0);
                planets.SetValue(contacts[i],i);
            }
            var firstName = (string)type.GetField("name").GetValue(contacts[0]);
            GameplayType("SurveyReceiptData").GetMethod("File").Invoke(null,new object[]{1,planets});
            yield return SceneManager.LoadSceneAsync("VictoryScene");
            yield return new WaitForSecondsRealtime(1.1f);
            var display=Object.FindFirstObjectByType<MasterComputerDisplay>();
            Assert.That(display.Screen,Is.Not.Null);
            var lens=Camera.main;
            var bounds=display.Screen.bounds;
            var upper=lens.WorldToViewportPoint(bounds.center+Vector3.up*bounds.extents.y);
            var lower=lens.WorldToViewportPoint(bounds.center-Vector3.up*bounds.extents.y);
            Assert.That(upper.y-lower.y, Is.GreaterThan(.65f), "The archive must fill the player's view.");
            var receipt=Object.FindFirstObjectByType<SurveyReceipt>();
            bool Has(string text) => receipt.GetComponentsInChildren<TMP_Text>().Any(t=>t.text.Contains(text));
            void PressGlass(string label)
            {
                var button=receipt.GetComponentsInChildren<TerminalButton>().First(b=>b.name==label);
                Canvas.ForceUpdateCanvases();
                var uv=display.SourceCamera.WorldToViewportPoint(button.transform.position);
                var world=display.Screen.GetComponent<TubeGlass>().WorldPoint(uv);
                var pointer=new PointerEventData(EventSystem.current){position=Camera.main.WorldToScreenPoint(world)};
                var hits=new List<RaycastResult>();
                EventSystem.current.RaycastAll(pointer,hits);
                Assert.That(hits.Count,Is.Positive,label);
                Assert.That(ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject),Is.EqualTo(button.gameObject),label);
                ExecuteEvents.ExecuteHierarchy(hits[0].gameObject,pointer,ExecuteEvents.pointerClickHandler);
            }
            Assert.That(Has("MISSION COMPLETE"));
            Assert.That(Has($"{contacts.Length} contacts logged on this flight."), Is.True);
            var art = receipt.GetComponentsInChildren<UnityEngine.UI.RawImage>();
            foreach (var name in new[] { "ArcadiaFlyby", "ArcadiaFirstLight" })
                Assert.That(art.Any(a => a.name == name && a.texture && !a.raycastTarget), Is.True, name);
            var flight = art.Single(a => a.name == "ArcadiaFlyby");
            Assert.That(flight.uvRect.width, Is.EqualTo(1f/6).Within(.001f));
            Assert.That(art.Single(a => a.name == "ArcadiaFirstLight").material.shader.isSupported, Is.True);
            Assert.That(EventSystem.current.currentSelectedGameObject.name, Is.EqualTo("Open survey log"));
            Object.Destroy(CaptureGameplay("01-Survey-complete"));
            PressGlass("Open survey log"); yield return null;
            Assert.That(Has(firstName), Is.True);
            Assert.That(Has("ORBITAL MODEL"), Is.True);
            var trace = receipt.GetComponentsInChildren<UnityEngine.UI.Image>().FirstOrDefault(image => image.name == "Recorded spectrogram");
            if (trace) Assert.That(trace.preserveAspect, Is.False, "Recording fills the playhead's time axis.");
            Object.Destroy(CaptureGameplay("02-Contact-record"));
            if(Has("Play recording"))
            {
                PressGlass("Play recording"); yield return null;
                Assert.That(Has("Stop recording")); PressGlass("Play recording"); yield return null;
            }
            PressGlass("View composition"); yield return null;
            Assert.That(Has("SURFACE COMPOSITION"));
            Assert.That(receipt.GetComponentsInChildren<UnityEngine.UI.Image>().Count(im => im.name == "Reading"), Is.EqualTo(4));
            Object.Destroy(CaptureGameplay("03-Composition"));
            PressGlass("Next contact >"); yield return null;
            Assert.That(Has("No reading filed"));
            Assert.That(Has("NO PHOTOGRAPH FILED"));
            Assert.IsFalse(receipt.GetComponentsInChildren<UnityEngine.UI.RawImage>().Any(a=>a.name=="ArcadiaFirstLight"));
            PressGlass("< Prev contact"); yield return null;
            PressGlass("Close log"); yield return null;
            Assert.That(Has("you can sleep now."));
            PressGlass("Log off");
            Assert.That(Has("goodnight."));
            yield return new WaitForSecondsRealtime(.8f);
            Object.Destroy(CaptureGameplay("04-Goodnight"));
            float deadline=Time.realtimeSinceStartup+45;
            while ((TerminalTransition.IsActive || !TerminalMenu.Active || TerminalMenu.Active.State!=TerminalMenu.PowerState.MainMenu) && Time.realtimeSinceStartup<deadline) yield return null;
            Assert.That(TerminalMenu.Active.State,Is.EqualTo(TerminalMenu.PowerState.MainMenu));
            Assert.That(TerminalTransition.IsActive,Is.False);
            while (!TerminalMenu.Active.IdleAllowed && Time.realtimeSinceStartup<deadline) yield return null;
            Assert.That(TerminalMenu.Active.IdleAllowed, Is.True, "Logoff must return to an interactive menu.");
            yield return new WaitForSecondsRealtime(.2f);
            Object.Destroy(CaptureGameplay("05-Main-menu"));
        }

        [UnityTest]
        public IEnumerator FinalCryoHandsOffToArchive()
        {
            yield return SceneManager.LoadSceneAsync(TerminalShipIntro.ShipScene);
            yield return null;
            var cryo=(Component)Object.FindFirstObjectByType(GameplayType("CryoStation"));
            var manager=ReadMember(cryo,"planetManager");
            SurveyReceipt.Clear();
            int total = 0;
            while ((bool)ReadMember(manager,"HasNextSystem"))
            {
                Call(manager,"DebugCompleteSystem");
                total += ((IList)ReadMember(manager,"planets")).Count;
                int before = (int)ReadMember(manager,"currentSystem");
                int charges = TerminalGameSession.Manager.Resources.NitrogenCanisters;
                var advance = ReadMember(cryo,"cryoButton");
                advance.GetType().GetField("activated").SetValue(advance,true);
                yield return null;
                advance.GetType().GetField("activated").SetValue(advance,false);
                var limit = Time.realtimeSinceStartup + 12;
                while ((bool)ReadMember(cryo,"transferring") && Time.realtimeSinceStartup < limit)
                    yield return null;
                Assert.That((int)ReadMember(manager,"currentSystem"), Is.EqualTo(before+1));
                Assert.That(TerminalGameSession.Manager.CurrentSystemNumber, Is.EqualTo(before+1));
                Assert.That(TerminalGameSession.Manager.Resources.NitrogenCanisters, Is.EqualTo(charges-1));
            }
            total += ((IList)ReadMember(manager,"planets")).Count;
            Call(manager,"DebugCompleteSystem");
            var key=ReadMember(cryo,"cryoButton");
            key.GetType().GetField("activated").SetValue(key,true);
            yield return null;
            Assert.That(TerminalTransition.EnteringVictory, Is.True);
            var cover = Object.FindFirstObjectByType<TerminalTransition>().GetComponent<CanvasGroup>();
            var deadline = Time.realtimeSinceStartup + 12;
            while (SceneManager.GetActiveScene().name != "VictoryScene" && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(cover.alpha, Is.EqualTo(1f), "Hide the first archive frame");
            Assert.That(SceneManager.GetActiveScene().name,Is.EqualTo("VictoryScene"));
            yield return null;
            var victory = Object.FindFirstObjectByType<TerminalMenuMusic>().GetComponent<AudioSource>();
            Assert.That(victory.isPlaying);
            Assert.That(victory.volume, Is.LessThan(.1f), "Loading time must not skip the start of the fade");
            var labels = Object.FindFirstObjectByType<SurveyReceipt>().GetComponentsInChildren<TMP_Text>();
            Assert.That(labels.Any(t=>t.text=="MISSION COMPLETE"));
            Assert.That(labels.Any(t=>t.text==$"{total} contacts logged on this flight."));
            yield return WaitForTransition();
            Assert.That(TerminalTransition.EnteringVictory, Is.False);
            Assert.That(victory.isPlaying);
        }

        [UnityTest]
        public IEnumerator AcheronSurveyMatchesLanding()
        {
            yield return LoadSurface("AcidSprings");
            var player = SurfacePlayer();
            HoldPlayer(player);
            ((Behaviour)player).enabled = false;
            var manager = ScreenPart("PlanetManager");
            var bodies = ((IList)ReadMember(manager, "planets")).Cast<Component>().ToArray();
            var acid = bodies.Single(p => (bool)ReadMember(p, "isLandable") &&
                (string)ReadMember(p, "surfaceScene") == SceneManager.GetActiveScene().name);
            Assert.That(ReadMember(acid, "surveyName"), Is.EqualTo("Acheron"));
            Assert.That(ReadMember(acid, "name"), Is.EqualTo("41 Magos c"));
            foreach (var planet in bodies)
            {
                planet.gameObject.SetActive(true);
                planet.GetType().GetField("waveformComplete").SetValue(planet,true);
                planet.GetType().GetField("compComplete").SetValue(planet,true);
                planet.GetType().GetField("imageComplete").SetValue(planet,true);
            }
            ((Behaviour)ScreenPart("ShipPlanetDetector")).enabled = false;
            Call(manager,"SetCurrentPlanet",acid);
            int ph = -1;
            foreach (var spec in new[] {("PHAnalysisMinigame","phBar"),("AirCompMinigame","bar")})
            {
                var station = ScreenPart(spec.Item1);
                Call(station,"SetPaused",false);
                Call(station,"TriggerObjectiveStart");
                Call(ReadMember(station,"minigameManager"),"StartMinigame",station);
                yield return null; yield return null;
                var panel = (GameObject)ReadMember(station,spec.Item2);
                var keys = panel.GetComponentsInChildren<UnityEngine.UI.Button>();
                if (spec.Item2 == "phBar")
                {
                    ph = (int)ReadMember(station,"color");
                    Assert.That(ph, Is.InRange(1,3));
                    panel.GetComponentInChildren<UnityEngine.UI.Slider>().value = (int)ReadMember(station,"target");
                    TapInstrumentKey(keys.Single(k=>k.name=="Record reading"));
                    Assert.That(ReadMember(acid,"measuredWaterPH"),Is.EqualTo(ph));
                }
                else
                {
                    var levels=(float[])ReadMember(station,"abundance");
                    var order=(List<int>)ReadMember(station,"correctOrder");
                    CollectionAssert.AreEqual(new[]{77.8f,21f,.2f},order.Select(i=>levels[i]));
                    Object.Destroy(CaptureGameplay("Acheron-air-test"));
                    foreach (int n in ((List<int>)ReadMember(station,"correctOrder")).ToArray())
                        TapInstrumentKey(keys.Single(k=>k.name==n.ToString()));
                    Assert.That(ReadMember(acid,"airAnalyzed"),Is.True);
                }
                yield return null;
            }
            var sampler = ScreenPart("Sampler");
            Assert.That(ReadMember(sampler,"sampledPlanet"), Is.SameAs(acid));
            int required = (int)ReadMember(sampler,"totalRequired");
            Assert.That(required, Is.Positive);
            Call(sampler,"SetPaused",false);
            yield return null;
            var analyze = (UnityEngine.Events.UnityEvent)ReadMember(ReadMember(sampler,"analyzeButton"),"onInteracted");
            sampler.GetType().GetField("analysisSeconds", System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic).SetValue(sampler, .01f);
            for (int sample = 0; sample < required; sample++)
            {
                Call(sampler,"Collect");
                analyze.Invoke();
                Assert.That(ReadMember(sampler,"analyzing"), Is.True);
                yield return new WaitForSeconds(.06f);
            }
            yield return null;
            Assert.That(ReadMember(acid,"terrainAnalyzed"), Is.True);
            Assert.That(((TMP_Text)ReadMember(sampler,"statusText")).text, Does.Contain("24% S / 12% Fe / 3% Pb"));
            var ids = bodies.Select(body=>(string)ReadMember(body,"name")).ToArray();
            var file = GameplayType("SurveyReceiptData").GetMethod("File");
            file.Invoke(null,new object[]{1,ReadMember(manager,"planets")});
            yield return SceneManager.LoadSceneAsync("VictoryScene");
            yield return new WaitForSecondsRealtime(1.2f);
            var receipt = Object.FindFirstObjectByType<SurveyReceipt>();
            void Press(string key) => receipt.GetComponentsInChildren<TerminalButton>().Single(k=>k.name==key).onClick.Invoke();
            bool Has(string value) => receipt.GetComponentsInChildren<TMP_Text>().Any(t=>t.text.Contains(value));
            Press("Open survey log"); yield return null;
            Press("View composition"); yield return null;
            var models = new HashSet<float>();
            foreach (var id in ids)
            {
                var map = receipt.GetComponentsInChildren<UnityEngine.UI.RawImage>().Single(im=>im.name=="ArcadiaFirstLight");
                Assert.That(models.Add(map.material.GetFloat("_Record")),Is.True);
                Assert.That(Has(id), Is.True, id);
                if (id == "41 Magos c")
                {
                    Assert.That(Has("41 Magos c / Acheron"));
                    Assert.That(Has("77.8% N2") && Has("21% O2") && Has("0.2% CO2"));
                    Assert.That(Has("24% S") && Has("12% Fe") && Has("3% Pb"));
                    Assert.That(Has("SURFACE COMPOSITION / SAMPLE"));
                    var widths = receipt.GetComponentsInChildren<UnityEngine.UI.Image>()
                        .Where(image => image.name == "Reading").Select(image => image.rectTransform.anchorMax.x).ToArray();
                    Assert.That(widths, Is.EqualTo(new[] { .778f, .21f, .002f, .24f, .12f, .03f }).Within(.0001f));
                    Assert.That(Has($"Water sample: pH {ph}"));
                    Assert.That(map.material.GetFloat("_Springs"),Is.EqualTo(1));
                }
                else
                {
                    Assert.That(Has("Water sample:"),Is.False);
                    Assert.That(map.material.GetFloat("_Springs"),Is.Zero);
                }
                Object.Destroy(CaptureGameplay("System1-" + models.Count));
                Press("Next contact >"); yield return null;
            }
            Assert.That(Has(ids[0]),Is.True);
            Press("Log off");
            Assert.That(Has("goodnight."));
        }

        [UnityTest]
        public IEnumerator StarlightLoopsAndSignsOffWhilePaused()
        {
            SurveyReceipt.Clear();
            yield return SceneManager.LoadSceneAsync("VictoryScene");
            yield return null;
            var first = Object.FindFirstObjectByType<TerminalMenuMusic>();
            Assert.That(first.GetComponent<AudioSource>().isPlaying);
            yield return SceneManager.LoadSceneAsync("VictoryScene");
            yield return null;
            Assert.That(!first);
            var music = Object.FindObjectsByType<TerminalMenuMusic>(FindObjectsSortMode.None).Single();
            var source = music.GetComponent<AudioSource>();
            Assert.That(source.clip.name, Is.EqualTo("Silent-Suns-Starlight-Victory-Loop"));
            Assert.That(source.clip.samples, Is.EqualTo(2469600));
            Assert.That(source.clip.frequency, Is.EqualTo(44100));
            Assert.That(source.clip.channels, Is.EqualTo(2));
            Assert.That(source.loop && source.isPlaying && !source.playOnAwake);
            Assert.That(source.spatialBlend, Is.Zero);
            Assert.That(source.outputAudioMixerGroup.name, Is.EqualTo("Music"));
            Assert.That(source.volume, Is.LessThan(.1f));
            Assert.That(music.FadeOutDuration, Is.EqualTo(1.5f));
            float rate = Time.timeScale;
            try
            {
                Time.timeScale = 0;
                yield return new WaitForSecondsRealtime(.9f);
                Assert.That(source.volume, Is.InRange(.15f, .53f));
                yield return new WaitForSecondsRealtime(1.3f);
                Assert.That(source.volume, Is.EqualTo(.65f).Within(.001f));
                GamePreferences.SetMusic(0);
                AssertMixer("MusicVolume", 0);
                GamePreferences.SetMusic(.4f);
                AssertMixer("MusicVolume", .4f);
                source.timeSamples = source.clip.samples - source.clip.frequency / 3;
                yield return new WaitForSecondsRealtime(.8f);
                Assert.That(source.isPlaying);
                Assert.That(source.timeSamples, Is.InRange(1, source.clip.frequency * 2));
                EventSystem.current.currentSelectedGameObject.GetComponent<TerminalButton>().onClick.Invoke();
                yield return new WaitForSecondsRealtime(.75f);
                Assert.That(source.volume, Is.InRange(.15f, .5f));
                Assert.That(TerminalTransition.IsActive, Is.False);
                yield return new WaitForSecondsRealtime(.85f);
                Assert.That(source.volume, Is.Zero);
                Assert.That(source.isPlaying, Is.False);
            }
            finally { Time.timeScale = rate; }
            yield return WaitForTransition();
            // The title screen runs over the ship scene once the terminal has booted.
            float deadline = Time.realtimeSinceStartup + 12;
            while ((!TerminalMenu.Active || TerminalMenu.Active.State != TerminalMenu.PowerState.MainMenu)
                && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(TerminalMenu.Active.State, Is.EqualTo(TerminalMenu.PowerState.MainMenu));
            Assert.That(!source);
            var menu = Object.FindObjectsByType<TerminalMenuMusic>(FindObjectsSortMode.None).Single();
            Assert.That(menu.GetComponent<AudioSource>().clip.name, Is.EqualTo("ARCA Standby"));
        }

        [UnityTest]
        public IEnumerator StarlightCreditsInOperatorGuide()
        {
            Click("Standby/Wake screen");
            yield return WaitForState(TerminalMenu.PowerState.Booting);
            Click("Boot/Skip Boot");
            yield return new WaitForSecondsRealtime(3f);
            Click("Main Menu/Operator Guide");
            yield return new WaitForSecondsRealtime(.4f);
            Object.Destroy(CaptureGameplay("OperatorGuide"));
            Click("Operator Guide/Credits");
            yield return new WaitForSecondsRealtime(.4f);
            var modal = Object.FindFirstObjectByType<TerminalModal>();
            var scroll = modal.Body.GetComponentInChildren<UnityEngine.UI.ScrollRect>();
            var text = scroll.content.GetComponentInChildren<TMP_Text>();
            foreach (var value in new[] { "TEAM", "Victory Screen Music", "Starlight: Victory", "SRG774",
                "Zane Little Music", "yd", "isaiah658", "OpenGameArt.org", "CC0 1.0 Universal", "INTERFACE AUDIO" })
                Assert.That(text.text, Does.Contain(value));
            Assert.That(scroll.content.rect.height, Is.GreaterThan(scroll.viewport.rect.height));
            Object.Destroy(CaptureGameplay("VictoryCredits"));
            modal.Close();
        }

        [UnityTest]
        public IEnumerator EmptyArchiveCanLogOff()
        {
            SurveyReceipt.Clear();
            yield return SceneManager.LoadSceneAsync("VictoryScene");
            yield return null;
            var receipt=Object.FindFirstObjectByType<SurveyReceipt>();
            Assert.That(receipt.GetComponentsInChildren<TerminalButton>().Length,Is.EqualTo(1));
            Assert.That(EventSystem.current.currentSelectedGameObject.name,Is.EqualTo("Log off"));
        }
    }
}
