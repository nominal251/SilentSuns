using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SilentSuns.Menu.Tests
{
    public partial class TerminalMenuTests
    {
        private static bool PriorScreenCapture => System.Environment.GetEnvironmentVariable("SS_SCREEN_BASELINE") == "1";
        private static Component ScreenPart(string type) => (Component)Object.FindAnyObjectByType(GameplayType(type));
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

    }
}
