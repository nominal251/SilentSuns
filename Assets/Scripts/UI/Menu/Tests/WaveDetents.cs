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
        public IEnumerator WaveformKeysStepHoldAndCatchTheContact()
        {
            yield return SceneManager.LoadSceneAsync(TerminalShipIntro.ShipScene);
            yield return null;
            var player = SurfacePlayer();
            HoldPlayer(player);
            var tuner = (Component)Object.FindFirstObjectByType(GameplayType("SineUpdater"));
            var panel = (Component)Object.FindFirstObjectByType(GameplayType("SineUI"));
            var manager = ReadMember(panel, "planetManager");
            var planet = ((IList)ReadMember(manager, "planets")).Cast<Component>().First();
            ((Behaviour)Object.FindFirstObjectByType(GameplayType("ShipPlanetDetector"))).enabled = false;
            planet.gameObject.SetActive(true);
            Call(manager, "SetCurrentPlanet", planet);
            var wave = ReadMember(tuner, "sineWave");
            float Value(string field) => (float)ReadMember(wave, field);
            var console = Object.FindObjectsByType(GameplayType("ShipInstrumentStation"), FindObjectsSortMode.None)
                .Cast<Component>().Single(c => c.GetComponent<Renderer>().sharedMaterial.name == "WaveformRenderTexture");
            Call(console, "Interact", player.gameObject);
            yield return new WaitForSecondsRealtime(.8f);

            var plus = (Component)ReadMember(tuner, "magUpButton");
            var minus = (Component)ReadMember(tuner, "magDownButton");
            void PressKeyOnConsole(Component key, bool down)
            {
                var point = (Vector2)Camera.main.WorldToScreenPoint(key.GetComponent<Collider>().bounds.center);
                var state = new MouseState { position = point };
                if (down) state = state.WithButton(MouseButton.Left);
                InputSystem.QueueStateEvent(mouse, state);
            }
            // Use a known stretch of the dial, away from the chosen contact's capture point.
            wave.GetType().GetField("magnitude").SetValue(wave, 4f);
            float restingPhase = Value("offset");
            PressKeyOnConsole(plus, true);
            yield return null;
            Assert.That(Value("magnitude"), Is.EqualTo(4f), "Tuning began before contact");
            yield return WaitForControl(plus);
            Assert.That(Value("magnitude"), Is.EqualTo(4.01f).Within(.001f));
            yield return new WaitForSeconds(.16f);
            Assert.That(Value("magnitude"), Is.EqualTo(4.01f).Within(.001f));
            PressKeyOnConsole(plus, false);
            yield return null; yield return null;
            PressKeyOnConsole(minus, true);
            yield return WaitForControl(minus);
            yield return new WaitForSeconds(.86f);
            Assert.That(Value("magnitude"), Is.InRange(3.58f, 3.91f));
            PressKeyOnConsole(minus, false);
            yield return null; yield return null;
            float released = Value("magnitude");
            yield return new WaitForSeconds(.3f);
            Assert.That(Value("magnitude"), Is.EqualTo(released));
            Assert.That(Value("offset"), Is.EqualTo(restingPhase), "Drawing the trace must not change the dial.");

            var target = ReadMember(panel,"targetSine");
            foreach (var pair in new[]{("magnitude","magUpButton"), ("frequency","freqUpButton"), ("offset","offsetUpButton")})
            {
                float goal = (float)ReadMember(target,pair.Item1);
                wave.GetType().GetField(pair.Item1).SetValue(wave,goal-.07f);
                var key = (Component)ReadMember(tuner,pair.Item2);
                Call(key,"Interact",player.gameObject);
                yield return new WaitForSeconds(.68f);
                Assert.That(Value(pair.Item1), Is.EqualTo(goal).Within(.001f), "Holding past the capture point should stay on target.");
                Call(key,"StopInteract");
            }
            yield return null;
            Assert.That(ReadMember(panel,"isMatched"),Is.True);
            Assert.That(((TMP_Text)ReadMember(panel,"UITextValues")).text, Does.Contain("OFFSET"));
            Object.Destroy(CaptureGameplay("Signal-locked"));
            Assert.That(TerminalToolInput.TryExitOnEscape(),Is.True);
        }
    }
}