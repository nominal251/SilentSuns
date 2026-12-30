using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;

namespace SilentSuns.Menu.Tests
{
    public partial class TerminalMenuTests
    {
        private static Component StationComponent(string type) =>
            (Component)Object.FindAnyObjectByType(GameplayType(type));

        private static IEnumerator AwaitStation(Func<bool> predicate, string step, float seconds = 30)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (!predicate() && Time.realtimeSinceStartup < until) yield return null;
            Assert.That(predicate(), Is.True, step);
        }

        private static IEnumerator TapPanel(object station, string field)
        {
            object button = ReadMember(station, field);
            Call(button, "Interact", Camera.main.gameObject);
            yield return null;
            yield return null;
            Call(button, "StopInteract");
            yield return null;
        }

        // Drive the same press/release handlers as the physical arrows and tuning controls.
        private static IEnumerator AimControl(object station, string up, string down,
            Func<float> reading, float target, float tolerance)
        {
            float delta = target - reading();
            if (Mathf.Abs(delta) <= tolerance) yield break;
            object button = ReadMember(station, delta > 0 ? up : down);
            Call(button, "Interact", Camera.main.gameObject);
            try
            {
                yield return AwaitStation(() => (target - reading()) * Mathf.Sign(delta) <= tolerance,
                    $"Held {up}/{down} toward {target}", 75);
            }
            finally { Call(button, "StopInteract"); }
        }

        [UnityTest, Category("SurveyRoute")]
        public IEnumerator FreshSurveyFromLogsToFirstSurfaceObjective()
        {
            yield return ReadyMain();
            Click("Main Menu/Begin Survey");
            yield return AwaitStation(() => !TerminalShipIntro.IsActive, "Wake handoff");
            yield return null;
            var computer = Object.FindAnyObjectByType<MasterComputerDisplay>();
            var orders = computer.UI.Data.Logs.Single(r => r.id == "arcadia-first-survey");
            var lamp = computer.transform.Find("Panel Indicator/LOGS").GetComponentInChildren<Light>();
            Assert.That(lamp.enabled, Is.True);
            Object.Destroy(CaptureGameplay("01-logs-lamp"));
            yield return AwaitStation(() => !TerminalPause.BlocksGameplayInput, "World controls restored");
            // The operator starts at the telescope. Move within reach before opening the master.
            var operatorBody = Camera.main.GetComponentInParent<Rigidbody>();
            var screen = computer.Screen.transform;
            operatorBody.position += screen.position - screen.forward * 2.35f - Camera.main.transform.position;
            Physics.SyncTransforms();
            yield return new WaitForFixedUpdate();
            Call(StationComponent("MasterComputerStation"), "Interact", Camera.main.gameObject);
            yield return AwaitStation(() => computer.UI.Ready && computer.UI.InUse, "Master computer startup");
            TerminalButton FindButton(string name) =>
                computer.UI.GetComponentsInChildren<TerminalButton>().Single(b => b.name == name);
            Object.Destroy(CaptureGameplay("02-status"));
            FindButton("OPEN PENDING LOGS  >").onClick.Invoke();
            yield return new WaitForSecondsRealtime(1);
            Object.Destroy(CaptureGameplay("03-open-pending"));
            computer.UI.SelectRecord(computer.UI.Data.Logs.ToList().IndexOf(orders));
            FindButton("MARK AS READ").onClick.Invoke();
            yield return null;
            Assert.That(lamp.enabled, Is.False);
            FindButton("ARCHIVED").onClick.Invoke();
            computer.UI.SelectRecord(0);
            Assert.That(computer.UI.Data.ArchivedLogs, Does.Contain(orders));
            Assert.That(TerminalToolInput.TryExitOnEscape(), Is.True);
            yield return new WaitForSecondsRealtime(.8f);

            var nav = StationComponent("NavScreen");
            var scanner = StationComponent("WideFieldScanner");
            var manager = ReadMember(scanner, "planetManager");
            var target = ((IEnumerable)ReadMember(manager, "planets")).Cast<Component>()
                .First(p => (bool)ReadMember(p, "isLandable") && !p.gameObject.activeSelf);
            var reticle = (Transform)ReadMember(nav, "reticleCenter");
            var destination = target.transform.position;
            var oldFrameTime = Time.captureDeltaTime;
            Time.captureDeltaTime = 1f / 60f;
            try
            {
                // Align the nav cursor while stationary, then confirm before engaging the drive.
                yield return AimControl(nav, "rightButton", "leftButton", () => reticle.position.x, destination.x, .045f);
                yield return AimControl(nav, "upButton", "downButton", () => reticle.position.y, destination.y, .045f);
                yield return AwaitStation(() => ReadMember(scanner, "lockedPlanet") as GameObject == target.gameObject,
                    "Cursor lock before GO");
                var camera = Camera.main.transform;
                var oldPosition = camera.position;
                var oldRotation = camera.rotation;
                try
                {
                    var go = (Component)ReadMember(nav, "startButton");
                    var confirm = (Component)ReadMember(scanner, "confirmButton");
                    Vector3 center = (go.transform.position + confirm.transform.position) * .5f + Vector3.up * .25f;
                    camera.position = center + new Vector3(0, .35f, -2.25f);
                    camera.LookAt(center);
                    Object.Destroy(CaptureGameplay("04-scanner-lock"));
                }
                finally { camera.SetPositionAndRotation(oldPosition, oldRotation); }
                yield return TapPanel(scanner, "confirmButton");
                Assert.That(target.gameObject.activeSelf, Is.True, "CONFIRM reveals the contact");
                yield return AimControl(nav, "upButton", "downButton", () => reticle.position.y, destination.y, .045f);
                yield return TapPanel(nav, "startButton");
                yield return AwaitStation(() => ReferenceEquals(ReadMember(manager, "CurrentPlanet"), target), "Orbit", 150);

                var tuning = StationComponent("SineUpdater");
                var wave = ReadMember(tuning, "sineWave");
                var signal = ReadMember(manager, "targetSine");
                foreach (var axis in new[] { ("mag", "magnitude"), ("freq", "frequency") })
                    yield return AimControl(tuning, axis.Item1 + "UpButton", axis.Item1 + "DownButton",
                        () => (float)ReadMember(wave, axis.Item2), (float)ReadMember(signal, axis.Item2), .06f);
                // Advance the phase dial until the instrument reports a match.
                var sineUI = ReadMember(manager, "sineUI");
                var phaseButton = ReadMember(tuning, "offsetUpButton");
                Call(phaseButton, "Interact", Camera.main.gameObject);
                try { yield return AwaitStation(() => (bool)ReadMember(sineUI, "isMatched"), "Waveform isolated"); }
                finally { Call(phaseButton, "StopInteract"); }
                yield return TapPanel(StationComponent("Spectrogram"), "confirmButton");
                yield return TapPanel(StationComponent("CompScanner"), "startButton");
                yield return AwaitStation(() => (bool)ReadMember(target, "landingReady"), "Both scans accepted");
            }
            finally { Time.captureDeltaTime = oldFrameTime; }
            var lander = StationComponent("Lander");
            yield return null;
            var panel = (LanderReadout)ReadMember(lander, "console");
            Assert.That(panel, Is.Not.Null, "The lander should have a working flight display");
            Debug.Log("Survey destination: " + ReadMember(target, "surfaceScene") + ", " +
                ((TMP_Text)ReadMember(panel, "state")).text);
            // Move the fixture's player to the lander console before activating it from within reach.
            var playerBody = Camera.main.GetComponentInParent<Rigidbody>();
            Assert.That(playerBody, Is.Not.Null);
            var launch = (Component)ReadMember(lander, "landerButton");
            Vector3 station = launch.transform.position;
            playerBody.position += station + new Vector3(0, .25f, -.8f) - Camera.main.transform.position;
            playerBody.linearVelocity = Vector3.zero;
            Physics.SyncTransforms();
            yield return new WaitForFixedUpdate();
            yield return TapPanel(lander, "landerButton");
            string sceneName = (string)ReadMember(target, "surfaceScene");
            var stop = Time.realtimeSinceStartup + 65;
            try
            {
                while (!(bool)GameplayType("SceneSwap").GetProperty("OnSurface").GetValue(null)
                       && Time.realtimeSinceStartup < stop)
                {
                    if (panel.Course is LandingCourse path)
                    {
                        Assert.That(path.Aborted, Is.False, "Descent aborted");
                        InputSystem.QueueStateEvent(gamepad, new GamepadState {
                            leftStick = Vector2.ClampMagnitude((path.Target - path.Ship) * 4, 1)
                        });
                    }
                    yield return null;
                }
            }
            finally { InputSystem.QueueStateEvent(gamepad, new GamepadState()); }
            Assert.That((bool)GameplayType("SceneSwap").GetProperty("OnSurface").GetValue(null), Is.True, "Touchdown");
            Assert.That(SceneManager.GetSceneByName(sceneName).isLoaded, Is.True, sceneName);
            var scene = SceneManager.GetSceneByName(sceneName);
            var objectives = scene.GetRootGameObjects().SelectMany(root =>
                root.GetComponentsInChildren(GameplayType("Objective"), true)).ToArray();
            yield return AwaitStation(() => objectives.Any(o => (bool)ReadMember(o,"IsRunning")), "First surface objective active");
            yield return new WaitForSecondsRealtime(1);
            Debug.Log("Landing camera: " + Camera.main.name + " at " + Camera.main.transform.position
                + ", lander control at " + station);
            Debug.Log("Surface objectives now running: " + string.Join(", ",objectives
                .Where(o => (bool)ReadMember(o,"IsRunning")).Select(o => ReadMember(o,"Title"))));
            Object.Destroy(CaptureGameplay("05-first-surface-task"));
            var sample = objectives.Where(o => o.GetType().Name == "SampleItem" &&
                    (bool)ReadMember(o, "IsRunning"))
                .OrderBy(o => Vector3.Distance(o.transform.position, Camera.main.transform.position)).First();
            var sampleButton = (Component)ReadMember(sample, "button");
            Vector3 pickup = sampleButton.transform.position;
            var surfaceCamera = Camera.main.transform;
            var surfaceBody = surfaceCamera.GetComponentInParent<Rigidbody>();
            Vector3 approach = (surfaceCamera.position - pickup);
            approach.y = 0;
            surfaceBody.position += pickup + approach.normalized * 1.3f + Vector3.up * .9f - surfaceCamera.position;
            surfaceBody.linearVelocity = Vector3.zero;
            Physics.SyncTransforms();
            yield return new WaitForFixedUpdate();
            surfaceCamera.LookAt(pickup);
            Object.Destroy(CaptureGameplay("06-sample-before"));
            Call(sampleButton, "Interact", surfaceCamera.gameObject);
            Assert.That((bool)ReadMember(sample, "IsComplete"), Is.True, "Collect an actual surface sample");
            surfaceCamera.LookAt(pickup);
            Object.Destroy(CaptureGameplay("07-sample-after"));
        }
    }
}
