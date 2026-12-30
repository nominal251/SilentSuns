using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Key = UnityEngine.UI.Button;
using Object = UnityEngine.Object;

namespace SilentSuns.Menu.Tests
{
    public partial class TerminalMenuTests
    {
        private static bool PriorScreenCapture => System.Environment.GetEnvironmentVariable("SS_SCREEN_BASELINE") == "1";
        private static Component ScreenPart(string type) => (Component)Object.FindAnyObjectByType(GameplayType(type));
        private static void TapInstrumentKey(Key key)
        {
            Canvas.ForceUpdateCanvases();
            var pointer = new PointerEventData(EventSystem.current) { position = Camera.main.WorldToScreenPoint(key.transform.position) };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Assert.That(hits.Count, Is.Positive, key.name);
            var hit = hits[0].gameObject;
            Assert.That(ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit), Is.SameAs(key.gameObject), key.name);
            ExecuteEvents.ExecuteHierarchy(hit, pointer, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.ExecuteHierarchy(hit, pointer, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.ExecuteHierarchy(hit, pointer, ExecuteEvents.pointerClickHandler);
        }

        [UnityTest]
        public IEnumerator InstrumentsKeepTheirOwnSurveyReadings()
        {
            yield return SceneManager.LoadSceneAsync(TerminalShipIntro.ShipScene);
            yield return null;
            var scanner = ScreenPart("CompScanner");
            var manager = ReadMember(scanner, "planetManager");
            // This scenario supplies orbit transitions directly while the player stays at the console.
            ((Behaviour)ScreenPart("ShipPlanetDetector")).enabled = false;
            var planets = ((IList)ReadMember(manager, "planets")).Cast<Component>().Take(2).ToArray();
            foreach (var p in planets) p.gameObject.SetActive(true);
            var player = SurfacePlayer();
            HoldPlayer(player);
            var station = Object.FindObjectsByType(GameplayType("ShipInstrumentStation"),FindObjectsSortMode.None).Cast<Component>()
                .First(c=>c.GetComponent<Renderer>().sharedMaterial.name.Contains("CompScanner"));
            Call(station,"Interact",player.gameObject);
            yield return new WaitForSecondsRealtime(.8f);
            var scanKey = (Component)ReadMember(scanner,"startButton");
            var text = (TMP_Text)ReadMember(scanner,"compText");
            Call(manager, "SetCurrentPlanet", planets[0]);
            yield return null;
            Object.Destroy(CaptureGameplay("Composition-ready"));
            Call(scanKey, "Interact", player.gameObject);
            yield return null;
            Call(scanKey, "StopInteract");
            yield return new WaitForSeconds(.7f);
            Object.Destroy(CaptureGameplay("Composition-scanning"));
            if (PriorScreenCapture) yield break;
            Assert.That(GameObject.Find("ButtonDebug"), Is.Null, "The disconnected spawn key should be parked.");
            Assert.That(GameObject.Find("SaveButton"), Is.Null, "The old lights-out test key must not offer to save the survey.");
            Assert.That(text.text, Does.Contain("%"));
            Call(manager, "SetCurrentPlanet", planets[1]); yield return null; yield return null;
            Assert.That(text.text,Does.Contain("Press SCAN"));
            Assert.That(ReadMember(planets[1],"compComplete"),Is.False);
            Call(scanKey,"Interact",player.gameObject); yield return null; Call(scanKey,"StopInteract");
            yield return new WaitForSeconds(7);
            Assert.That(ReadMember(planets[1],"compComplete"),Is.True);
            Assert.That(ReadMember(planets[0],"compComplete"),Is.False);
            Object.Destroy(CaptureGameplay("Composition-filed"));
            Call(manager,"ClearCurrentPlanet"); yield return null; yield return null;
            Assert.That(text.text,Does.Contain("Enter orbit"));
            Assert.That(((TMP_Text)ReadMember(ScreenPart("SineUI"),"UITextValues")).text,Is.EqualTo("TARGET  --"));
            Call(manager,"SetCurrentPlanet", planets[1]); yield return null; yield return null;
            Assert.That(text.text, Does.Contain("SCAN FILED"));
            Assert.That(ReadMember(scanKey,"CanPressOnScreen"), Is.False);
        }

        [UnityTest]
        public IEnumerator FieldInstrumentsCanBeLeftAndResumed()
        {
            yield return LoadSurface("AcidSprings");
            var player = SurfacePlayer(); HoldPlayer(player); ((Behaviour)player).enabled=false;
            foreach(var spec in new[]{("PHAnalysisMinigame","phBar","Acidity"),("AirCompMinigame","bar","Air"),("StorageMinigame","plane","Cargo")})
            {
                var station = ScreenPart(spec.Item1);
                var manager = ReadMember(station, "minigameManager");
                var cam = Camera.main;
                var pos = cam.transform.localPosition;
                var rot = cam.transform.localRotation;
                Call(station,"SetPaused",false); Call(station,"TriggerObjectiveStart");
                Call(manager,"StartMinigame",station);
                yield return null; yield return null;
                var field = (GameObject)ReadMember(station,spec.Item2);
                var keys=field.GetComponentsInChildren<Key>();
                Object.Destroy(CaptureGameplay(spec.Item3));
                if (PriorScreenCapture) { Call(manager,"EndCurrentMinigame"); continue; }
                int sample = spec.Item3 == "Acidity" ? (int)ReadMember(station,"color") : -1;
                if(spec.Item3=="Air")
                {
                    int first=((List<int>)ReadMember(station,"correctOrder"))[0];
                    var key=keys.First(k=>k.name==first.ToString());
                    TapInstrumentKey(key); TapInstrumentKey(key);
                    Assert.That(ReadMember(station,"numCorrect"),Is.EqualTo(1));
                }
                TapInstrumentKey(keys.Single(k=>k.name=="Leave instrument")); yield return null;
                Assert.That(field.activeSelf,Is.False);
                Assert.That(ReadMember(player,"inMinigame"),Is.False);
                Assert.That(cam.transform.localPosition,Is.EqualTo(pos));
                Assert.That(Quaternion.Angle(cam.transform.localRotation,rot),Is.LessThan(.01f));
                Call(manager,"StartMinigame",station); yield return null;
                if(spec.Item3=="Acidity") Assert.That(ReadMember(station,"color"),Is.EqualTo(sample));
                if(spec.Item3=="Air") Assert.That(ReadMember(station,"numCorrect"),Is.EqualTo(1));
                Call(manager,"EndCurrentMinigame"); yield return null;
            }
        }
    }
}
