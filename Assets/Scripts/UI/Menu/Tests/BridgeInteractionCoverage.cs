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
