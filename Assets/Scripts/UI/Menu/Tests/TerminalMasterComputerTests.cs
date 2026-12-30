#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SilentSuns.Menu.Tests
{
    public partial class TerminalMenuTests
    {
        private MasterComputerDisplay master;
        private Component station;
        private CursorLockMode masterPreviousLock;
        private Vector3 masterStartPosition;
        private Quaternion masterStartRotation;

        [UnityTest, Category("Menu")]
        public IEnumerator FirstClickOnNavArrowFocusesWithoutSteering()
        {
            yield return SceneManager.LoadSceneAsync(TerminalShipIntro.ShipScene);
            yield return null;
            var player = SurfacePlayer();
            HoldPlayer(player);
            ((Behaviour)player).enabled = false;
            var cam = Camera.main;
            var nav = (Component)Object.FindFirstObjectByType(GameplayType("NavScreen"));
            var console = Object.FindObjectsByType(GameplayType("ShipInstrumentStation"), FindObjectsSortMode.None)
                .Cast<Component>().Single(s => s.GetComponent<Renderer>().sharedMaterial.name == "NavRenderTexture");
            var key = (Component)ReadMember(nav, "leftButton");
            Vector3 forward = -console.transform.up;
            Vector3 target = key.GetComponent<Collider>().bounds.center;
            Vector3 position = target - forward * 1.35f;
            player.transform.position += position - cam.transform.position;
            cam.transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward, Vector3.up));
            Physics.SyncTransforms();
            yield return null;
            yield return null;
            Assert.That(Physics.Raycast(position, forward, out var hit, 3), Is.True);
            Assert.That(hit.collider.gameObject, Is.SameAs(key.gameObject));
            yield return new WaitForSecondsRealtime(.13f);
            var glow = GameObject.Find("Interaction reticle").GetComponent<Canvas>();
            Assert.That(glow.enabled, Is.True);
            Assert.That(GameObject.Find("Screen interaction hint"), Is.Null);
            if (!string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("SILENT_SUNS_MENU_CAPTURES")))
            {
                Assert.That(glow.GetComponentInChildren<UnityEngine.UI.RawImage>().texture, Is.Not.Null);
                var lit = CaptureGameplay("aim-at-nav-arrow");
                glow.enabled = false;
                var plain = CaptureGameplay(null);
                glow.enabled = true;
                var center = new Vector2Int(lit.width / 2, lit.height / 2);
                float blueGain = 0f;
                for (int y = -10; y <= 10; y++)
                    for (int x = -10; x <= 10; x++)
                        blueGain = Mathf.Max(blueGain, lit.GetPixel(center.x + x, center.y + y).b - plain.GetPixel(center.x + x, center.y + y).b);
                Object.Destroy(lit);
                Object.Destroy(plain);
                Assert.That(blueGain, Is.GreaterThan(.10f), "An actionable target should tint the center of the rendered view blue.");
            }
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
            yield return null;
            yield return null;
            Assert.That(TerminalToolInput.CurrentTool, Is.SameAs(console));
            Assert.That(ReadMember(key, "activated"), Is.EqualTo(false));
            Assert.That(glow.enabled, Is.False);
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return new WaitForSecondsRealtime(.7f);
            Vector2 pointer = cam.WorldToScreenPoint(target);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = pointer }.WithButton(MouseButton.Left));
            yield return null;
            yield return null;
            yield return WaitForControl(key);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = pointer });
            yield return null;
            yield return null;
            Assert.That(ReadMember(key, "activated"), Is.EqualTo(false));
            Assert.That(TerminalToolInput.TryExitOnEscape(), Is.True);
            yield return new WaitForSecondsRealtime(.7f);
            Assert.That(TerminalToolInput.CurrentTool, Is.Null);
            cam.transform.rotation = Quaternion.LookRotation(-forward, Vector3.up);
            yield return new WaitForSecondsRealtime(.18f);
            Assert.That(glow.enabled, Is.False);
        }

        [UnityTest, Category("Menu")]
        public IEnumerator ShipInstrumentsFocusAndReleaseTheirRealControls()
        {
            yield return SceneManager.LoadSceneAsync(TerminalShipIntro.ShipScene);
            yield return null;
            var camera = Camera.main;
            var player = (Component)Object.FindFirstObjectByType(GameplayType("PlayerMovement"));
            HoldPlayer(player);
            var consoles = Object.FindObjectsByType(GameplayType("ShipInstrumentStation"), FindObjectsSortMode.None).Cast<Component>().ToArray();
            Assert.That(consoles.Length, Is.EqualTo(7));
            var tubes = Object.FindObjectsByType<TubeGlass>(FindObjectsSortMode.None);
            Assert.That(tubes.Length, Is.GreaterThanOrEqualTo(10));
            foreach (var tube in tubes)
            {
                var frameCenter = (tube.WorldPoint(Vector2.zero) + tube.WorldPoint(Vector2.one)) * .5f;
                var relief = tube.WorldPoint(Vector2.one * .5f) - frameCenter;
                Assert.That(relief.magnitude / Mathf.Min(tube.Right.magnitude, tube.Up.magnitude),
                    Is.EqualTo(.065f).Within(.001f), tube.name);
                // Service panels use physical controls. A collider on the readout would intercept them.
                if(tube.GetComponentInParent<ServiceReadout>())
                {
                    Assert.IsNull(tube.GetComponent<Collider>(),tube.name);
                    Assert.IsFalse(tube.TryGetUV(new Ray(frameCenter+relief.normalized,-relief.normalized),2,out _));
                    continue;
                }
                Assert.That(tube.GetComponent<MeshCollider>().sharedMesh,
                    Is.SameAs(tube.GetComponent<MeshFilter>().sharedMesh), tube.name);
                var uv = new Vector2(.22f, .74f);
                var direction = (relief.normalized + tube.Right.normalized * .45f).normalized;
                var ray = new Ray(tube.WorldPoint(uv) + direction, -direction);
                Assert.That(tube.TryGetUV(ray, 2, out var hit), Is.True, tube.name);
                Assert.That(Vector2.Distance(hit, uv), Is.LessThan(.002f), tube.name);
            }
            Assert.That(consoles.Any(c => c.GetComponent<Renderer>().sharedMaterial.name == "SpectrogramRenderTexture"), Is.False);
            foreach (var console in consoles)
            {
                var renderer = console.GetComponent<MeshRenderer>();
                string feed = renderer.sharedMaterial.name;
                Assert.That(console.CompareTag("Interactable"), Is.True);
                bool nativeFace = feed == "ObjectiveTrackerTexture" || feed == "TelescopeTexture"
                    || feed == "ProbeScreenTexture" || feed == "CompScannerTexture" || feed == "TheSamplerMat";
                Assert.That(renderer.sharedMaterial.GetFloat("_LegendRow") < 0, Is.EqualTo(nativeFace), console.name + " / " + feed);
                Assert.That(renderer.sharedMaterial.GetTexture("_LegendAtlas"), Is.Not.Null);
                var savedPosition = camera.transform.localPosition;
                Call(console, "Interact", player.gameObject);
                Assert.That(TerminalToolInput.CurrentTool, Is.SameAs(console), feed);
                yield return new WaitForSecondsRealtime(.65f);
                var center = camera.WorldToViewportPoint(renderer.bounds.center);
                Assert.That(center.y, Is.InRange(.10f,.9f), feed);
                Assert.That(center.z, Is.GreaterThan(0));
                Assert.That(GameObject.Find("Station controls"), Is.Null, "Physical buttons are the only controls on screen.");
                var controls = new SerializedObject(console).FindProperty("commands");
                for (int i = 0; i < controls.arraySize; i++)
                {
                    var key = (Component)controls.GetArrayElementAtIndex(i).FindPropertyRelative("button").objectReferenceValue;
                    var point = camera.WorldToViewportPoint(key.GetComponent<Collider>().bounds.center);
                    Assert.That(point.x, Is.InRange(.01f,.99f), key.name);
                    Assert.That(point.y, Is.InRange(.01f,.99f), key.name);
                    Assert.That(UnityEditor.EditorUtility.IsPersistent(key.GetComponent<MeshFilter>().sharedMesh), Is.True, key.name);
                    Assert.That(key.transform.Find("Key collar"), Is.Null, key.name);
                    var ray = camera.ViewportPointToRay(point);
                    Assert.That(Physics.Raycast(ray, out var hit, 4.5f), Is.True, feed + " / " + key.name);
                    Assert.That(hit.collider.gameObject, Is.SameAs(key.gameObject), feed + " / " + key.name);
                }
                if (feed == "NavRenderTexture")
                {
                    var nav = (Component)Object.FindFirstObjectByType(GameplayType("NavScreen"));
                    var port = (Component)ReadMember(nav, "leftButton");
                    var pointer = camera.WorldToScreenPoint(port.GetComponent<Collider>().bounds.center);
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = pointer }.WithButton(MouseButton.Left));
                    yield return null;
                    yield return null;
                    yield return WaitForControl(port);
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = pointer });
                    yield return null;
                    yield return null;
                    Assert.That(ReadMember(port, "activated"), Is.EqualTo(false));
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Enter));
                    yield return null;
                    yield return null;
                    yield return WaitForControl(port);
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    yield return null;
                    yield return null;
                    Assert.That(ReadMember(port, "activated"), Is.EqualTo(false));
                    var scanner = ScreenPart("WideFieldScanner");
                    var target = (GameObject)ReadMember(scanner, "currentPlanet");
                    var vertical = (Transform)ReadMember(nav, "verticalLine");
                    var horizontal = (Transform)ReadMember(nav, "horizontalLine");
                    vertical.position += Vector3.right * (target.transform.position.x - vertical.position.x);
                    horizontal.position += Vector3.up * (target.transform.position.y - horizontal.position.y);
                    yield return null;
                    yield return null;
                    var confirm = (Component)ReadMember(scanner, "confirmButton");
                    Assert.That(ReadMember(confirm, "FocusStation"), Is.SameAs(console));
                    Assert.That(ReadMember(confirm, "CanPressOnScreen"), Is.True);
                    var clickPoint = camera.WorldToScreenPoint(confirm.GetComponent<Collider>().bounds.center);
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = clickPoint }.WithButton(MouseButton.Left));
                    yield return null;
                    yield return null;
                    yield return WaitForControl(confirm, "pressed");
                    Assert.That(target.activeSelf, Is.True, "File the contact from the navigation controls.");
                    Assert.That(TerminalToolInput.CurrentTool, Is.SameAs(console));
                    Object.Destroy(CaptureGameplay("Navigation-confirm"));
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = clickPoint });
                    yield return null;
                    Vector2 rightEdge = new Vector2(Screen.width - 1, Screen.height * .5f);
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = rightEdge });
                    yield return new WaitForSecondsRealtime(1.4f);
                    var scannerGlass = GameObject.Find("WideFieldReadout");
                    Assert.That(scannerGlass.CompareTag("Untagged") && !scannerGlass.GetComponent(GameplayType("ShipInstrumentStation")));
                    var scannerMesh = scannerGlass.GetComponent<MeshFilter>().sharedMesh;
                    foreach (var vertex in scannerMesh.vertices)
                    {
                        var point = camera.WorldToViewportPoint(scannerGlass.transform.TransformPoint(vertex));
                        Assert.That(point.z, Is.GreaterThan(0));
                        Assert.That(point.x, Is.InRange(.015f, .985f), "Both ends of the luminosity display should fit.");
                        Assert.That(point.y, Is.InRange(.015f, .985f));
                    }
                }
                if (feed == "WaveformRenderTexture")
                {
                    var spectrum = ScreenPart("Spectrogram");
                    var manager = ReadMember(spectrum, "planetManager");
                    var planet = ((IList)ReadMember(manager, "planets")).Cast<Component>().First(p => (Sprite)ReadMember(p, "spectrogramImage"));
                    ((Behaviour)ScreenPart("ShipPlanetDetector")).enabled = false;
                    planet.gameObject.SetActive(true);
                    Call(manager, "SetCurrentPlanet", planet);
                    var sine = ReadMember(spectrum, "sineUI");
                    var input = ReadMember(sine, "playerSine");
                    foreach (var dial in new[] { "magnitude", "frequency", "offset" })
                        input.GetType().GetField(dial).SetValue(input, ReadMember(ReadMember(sine, "targetSine"), dial));
                    yield return null;
                    yield return null;
                    var key = (Component)ReadMember(spectrum, "confirmButton");
                    var pointOnKey = camera.WorldToScreenPoint(key.GetComponent<Collider>().bounds.center);
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = pointOnKey }.WithButton(MouseButton.Left));
                    yield return null;
                    yield return null;
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = new Vector2(1, Screen.height * .5f) });
                    yield return new WaitForSecondsRealtime(1.7f);
                    var recording = (UnityEngine.UI.Image)ReadMember(spectrum, "spectrogramImage");
                    Assert.That(recording.fillAmount, Is.GreaterThan(0));
                    var glass = GameObject.Find("SpectrogramScreen").GetComponent<MeshFilter>();
                    foreach (var vertex in glass.sharedMesh.vertices)
                    {
                        var point = camera.WorldToViewportPoint(glass.transform.TransformPoint(vertex));
                        Assert.That(point.x, Is.InRange(.005f,.995f), "The generated image must fit when looking left.");
                        Assert.That(point.y, Is.InRange(.005f,.995f));
                        Assert.That(point.z, Is.Positive);
                    }
                }
                if (!string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("SILENT_SUNS_MENU_CAPTURES")))
                    Object.Destroy(CaptureGameplay("console-" + feed));
                Assert.That(TerminalToolInput.TryExitOnEscape(), Is.True);
                yield return new WaitForSecondsRealtime(.65f);
                Assert.That(TerminalToolInput.CurrentTool, Is.Null);
                Assert.That(Vector3.Distance(camera.transform.localPosition, savedPosition), Is.LessThan(.02f));
            }
        }

        [UnityTest, Category("MasterComputer")]
        public IEnumerator HullDisplaySeparatesLocatedAndUnknownDamage()
        {
            yield return OpenMaster();
            var resources = TerminalGameSession.Manager.Resources;
            resources.ApplyHullDamageAtSection(ResourceManager.HullSection.Reactor);
            yield return null;
            var labels = master.UI.GetComponentsInChildren<TMP_Text>();
            Assert.That(labels.Any(t => t.text == "REACTOR / HIT"), Is.True);
            Assert.That(labels.Any(t => t.text == "NAV / HIT"), Is.False);
            yield return new WaitForSecondsRealtime(.15f);
            CaptureMaster("hull-reactor-hit");
            var schematic = master.UI.GetComponentInChildren<HullSchematic>();
            Assert.That(ReadMember(schematic, "damage"), Is.EqualTo(1 << 4));
            var target = (RenderTexture)ReadMember(schematic, "display");
            var previousTarget = RenderTexture.active;
            var frame = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
            try
            {
                RenderTexture.active = target;
                frame.ReadPixels(new Rect(0, 0, frame.width, frame.height), 0, 0);
                frame.Apply();
                var pixels = frame.GetPixels32();
                Assert.That(pixels.Count(p => p.a == 0), Is.GreaterThan(pixels.Length / 5), "Transparent area around the silhouette.");
                Assert.That(pixels.Count(p => p.a > 200 && p.b > p.r), Is.GreaterThan(500), "Visible healthy section edges.");
                Assert.That(pixels.Count(p => p.a > 200 && p.r > p.b), Is.GreaterThan(50), "Visible reactor damage.");
            }
            finally { RenderTexture.active = previousTarget; Object.Destroy(frame); }
            bool wasReduced = GamePreferences.ReducedMotion;
            try
            {
                GamePreferences.SetReducedMotion(false);
                float before = (float)ReadMember(schematic, "angle");
                yield return new WaitForSecondsRealtime(1.1f);
                Assert.That((float)ReadMember(schematic, "angle") - before, Is.InRange(6f, 12f));
                GamePreferences.SetReducedMotion(true);
                yield return null;
                before = (float)ReadMember(schematic, "angle");
                yield return new WaitForSecondsRealtime(.2f);
                Assert.That(ReadMember(schematic, "angle"), Is.EqualTo(before));
                CaptureMaster("hull-rotated");
            }
            finally { GamePreferences.SetReducedMotion(wasReduced); }
            resources.ApplyHullDamage();
            yield return null;
            Assert.That(labels.Any(t => t.text == "DAMAGE / LOCATION UNKNOWN"), Is.True);
            Assert.That(resources.TryRepairHullPip(), Is.True);
            yield return null;
            Assert.That(labels.Any(t => t.text == "REACTOR / HIT"), Is.False);
            resources.ResetForNewRun();
            Assert.That(resources.SectionDamaged(ResourceManager.HullSection.Unlocated), Is.False);
        }

        [UnityTest, Category("Menu")]
        public IEnumerator ScannerShowsReversibleTransitDip()
        {
            yield return SceneManager.LoadSceneAsync(TerminalShipIntro.ShipScene);
            yield return null;
            var scanner = (Component)Object.FindFirstObjectByType(GameplayType("WideFieldScanner"));
            var marker = (GameObject)ReadMember(scanner, "shipMarker");
            var planets = (List<GameObject>)ReadMember(scanner, "planets");
            var manager = ReadMember(scanner, "planetManager");
            var target = planets.First(p => Equals(ReadMember(p.GetComponent(GameplayType("Planet")), "system"), ReadMember(manager, "currentSystem")));
            planets.Clear(); planets.Add(target);
            float ReadAt(float distance)
            {
                marker.transform.position = target.transform.position + Vector3.left * distance;
                scanner.SendMessage("Calculate");
                return (float)ReadMember(scanner, "luminosity");
            }
            Assert.That(ReadAt(12), Is.EqualTo(1).Within(.001f));
            float middle = ReadAt(3.5f);
            Assert.That(middle, Is.InRange(.75f,.9f));
            Assert.That(ReadAt(.01f), Is.EqualTo(.64f).Within(.001f));
            Assert.That(ReadAt(3.5f), Is.EqualTo(middle).Within(.001f));
            Assert.That(target.activeSelf, Is.False);

            var cursor = (Transform)ReadMember(scanner, "scanCursor");
            var button = (Component)ReadMember(scanner, "confirmButton");
            var text = (TMP_Text)ReadMember(scanner, "wfsText");
            void CheckLock(float distance, bool ready, int percent)
            {
                var aim = target.transform.position + Vector3.right * distance;
                cursor.position = aim;
                scanner.SendMessage("Calculate");
                Assert.That(cursor.position, Is.EqualTo(aim));
                Assert.That(ReadMember(button, "CanPressOnScreen"), Is.EqualTo(ready));
                StringAssert.Contains("CURSOR LOCK: " + percent + "%", text.text);
            }
            CheckLock(.36f, false, 99);
            CheckLock(.34f, true, 100);
            CheckLock(.36f, false, 99);
            CheckLock(.30f, true, 100);
            button.SendMessage("Interact", scanner.gameObject);
            scanner.SendMessage("Update");
            Assert.That(target.activeSelf, Is.True);
        }

        private IEnumerator WaitForMasterPage()
        {
            float deadline = Time.realtimeSinceStartup + 2;
            while (master.UI.Transitioning && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(master.UI.Transitioning, Is.False, "The page change must finish promptly.");
            yield return null;
        }

        private IEnumerator OpenMaster()
        {
            yield return SceneManager.LoadSceneAsync(TerminalShipIntro.ShipScene);
            yield return null;
            var camera = Camera.main;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Ship/MasterComputer/MasterComputer.prefab");
            Assert.That(prefab, Is.Not.Null);
            // The actual ship player and pause system remain in use. Only the bench is isolated.
            var player = (Component)Object.FindFirstObjectByType(GameplayType("PlayerMovement"));
            player.transform.position += Vector3.right * 1000;
            HoldPlayer(player);
            var rotation = Quaternion.LookRotation(-camera.transform.forward, camera.transform.up);
            var root = Object.Instantiate(prefab, camera.transform.position + camera.transform.forward * 3 - rotation * Vector3.up * .63f, rotation);
            master = root.GetComponent<MasterComputerDisplay>();
            station = root.GetComponentInChildren(GameplayType("MasterComputerStation"));
            yield return null;
            while (!master.UI.Initialized) yield return null;
            master.UI.ConfigureStartup(AssetDatabase.LoadAssetAtPath<Texture>("Assets/Art/Textures/Screens/ScreenIntrusion.png"), 0);
            Assert.That(master.UI.Ready, Is.False);
            Assert.That(master.UI.Power, Is.Zero, "The unused computer stays dark.");
            CaptureMaster("master-00-idle");
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            masterStartPosition = camera.transform.localPosition;
            masterStartRotation = camera.transform.localRotation;
            Call(station, "Interact", camera.gameObject);
            // The unfocused test editor can refuse locking; check the state we actually borrowed.
            masterPreviousLock = (CursorLockMode)typeof(TerminalToolInput).GetField("previousLock",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).GetValue(null);
            yield return new WaitForSecondsRealtime(1.4f);
            CaptureMaster("master-01-login");
            float deadline = Time.realtimeSinceStartup + 12;
            while (!master.UI.Ready && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(master.UI.Ready, Is.True);
            Assert.That(master.UI.GetComponentsInChildren<TMP_Text>().Any(t => t.text.Contains("100% / STABLE")), Is.True,
                "The ship readings must be filled before the login reveals the status page.");
        }

        [UnityTest, Category("Menu"), Category("MasterComputer")]
        public IEnumerator MasterComputerUsesShipResourcesAndRequiresAlertReview()
        {
            yield return OpenMaster();
            var game = TerminalGameSession.Manager;
            Assert.That(master.UI.Data.Game, Is.SameAs(game));
            CaptureMaster("master-02-status");
            game.Resources.ApplyHullDamage(4);
            yield return null;
            Assert.That(master.UI.AlertBlocking, Is.True);
            Assert.That(master.UI.Data.UnreadCount, Is.EqualTo(1));
            master.UI.SelectPage(1);
            Assert.That(master.UI.Page, Is.EqualTo(MasterComputerUI.ScreenPage.Status));
            CaptureMaster("master-03-caution");
            master.UI.SelectPage(3);
            yield return WaitForMasterPage();
            master.UI.SelectRecord(0);
            yield return null;
            Assert.That(master.UI.Data.UnreadCount, Is.Zero);
            CaptureMaster("master-04-alert");
            game.MarkCatalogReady();
            yield return null;
            master.UI.SelectRecord(0);
            master.UI.SelectPage(0);
            yield return WaitForMasterPage();
            var submit = master.UI.GetComponentsInChildren<TerminalButton>().Single(b => b.name == "SUBMIT CATALOG  >");
            Assert.That(submit.interactable, Is.True);
            submit.onClick.Invoke();
            yield return null;
            Assert.That(game.CatalogSubmitted, Is.True);
            Assert.That(game.Resources.NitrogenCanisters, Is.EqualTo(3), "Submission must not consume cryosleep resources.");
            Assert.That(master.UI.AlertBlocking, Is.True);
            Assert.That(master.UI.Data.Alerts[0].title, Is.EqualTo("CRYOCHAMBER AVAILABLE"));
        }

        [UnityTest, Category("Menu"), Category("MasterComputer")]
        public IEnumerator MasterComputerReadsRecordsWithoutChangingSourceAssets()
        {
            yield return OpenMaster();
            // This bench tests disk scrolling. Random corruption can insert short records ahead of the test disk.
            var archiveRoll = typeof(MasterComputerUI).GetField("nextArchiveRoll",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.That(archiveRoll, Is.Not.Null);
            archiveRoll.SetValue(master.UI, float.PositiveInfinity);
            var data = master.UI.Data;
            var disk = ScriptableObject.CreateInstance<MasterComputerRecord>();
            var tool = ScriptableObject.CreateInstance<MasterComputerRecord>();
            try
            {
                disk.id = "test-disk"; disk.title = "Engineering log"; disk.author = "Engineering"; disk.recordedAt = "LOCAL RECORD / 001";
                disk.body = "Pressure check complete. The forward seal is holding.\n\n" + string.Join("\n\n", Enumerable.Repeat("Inspection record. Check the seal before departure.", 18));
                tool.type = MasterComputerRecord.RecordType.Tool;
                tool.id = "test-tool"; tool.title = "Field instrument"; tool.useType = "Passive"; tool.foundOn = "Survey site"; tool.body = "Instrument report stored in local memory.";
                Assert.That(data.Logs, Is.Empty);
                master.UI.SelectPage(1);
                yield return WaitForMasterPage();
                CaptureMaster("master-13-empty-log");
                master.UI.SelectPage(2);
                yield return WaitForMasterPage();
                CaptureMaster("master-14-empty-tools");
                master.UI.SelectPage(3);
                yield return WaitForMasterPage();
                CaptureMaster("master-15-empty-alerts");
                Assert.That(data.InsertDisk(tool), Is.False);
                Assert.That(data.InsertDisk(disk), Is.True);
                Assert.That(data.InsertDisk(disk), Is.False);
                Assert.That(data.RegisterTool(tool), Is.True);
                master.UI.SelectPage(1);
                yield return WaitForMasterPage();
                master.UI.SelectRecord(0);
                yield return null;
                CaptureMaster("master-05-log");
                var scroll = master.UI.GetComponentInChildren<UnityEngine.UI.ScrollRect>();
                Assert.That(scroll.content.rect.height, Is.GreaterThan(scroll.viewport.rect.height));
                // Drag the real handle through the monitor's texture, not just the wheel or an API call.
                var bar = scroll.verticalScrollbar;
                var barRect = (RectTransform)bar.transform;
                Vector2 start = MasterPointer(bar.handleRect.position);
                Vector2 end = MasterPointer(barRect.TransformPoint(new Vector3(0, barRect.rect.yMin + barRect.rect.height * .15f, 0)));
                InputSystem.QueueStateEvent(mouse, new MouseState { position = start });
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = start }.WithButton(MouseButton.Left));
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = end }.WithButton(MouseButton.Left));
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = end });
                yield return new WaitForSecondsRealtime(.2f);
                Assert.That(scroll.verticalNormalizedPosition, Is.LessThan(.8f), "The log scrollbar must respond to a physical-screen drag.");
                Assert.That(disk.title, Is.EqualTo("Engineering log"), "Uppercase display must not rewrite the content asset.");
                Assert.That(data.MarkLogRead(disk), Is.True);
                Assert.That(data.Logs, Is.Empty);
                Assert.That(data.ArchivedLogs.Single(), Is.SameAs(disk));
                Assert.That(data.MarkLogRead(disk), Is.False);
                Assert.That(data.InsertDisk(disk), Is.False);
                master.UI.SelectPage(2);
                yield return WaitForMasterPage();
                master.UI.SelectRecord(0);
                CaptureMaster("master-06-tool");
                Assert.That(master.UI.GetComponentsInChildren<TMP_Text>().Any(t => t.text.Contains("PASSIVE") && t.text.Contains("SURVEY SITE")), Is.True);
                foreach (var label in master.UI.GetComponentsInChildren<TMP_Text>())
                {
                    Assert.That(label.font, Is.SameAs(TerminalUIAssets.Current.font));
                    Assert.That(label.text, Is.EqualTo(label.text.ToUpperInvariant()));
                }
            }
            finally { Object.Destroy(disk); Object.Destroy(tool); }
        }

        [UnityTest, Category("Menu"), Category("MasterComputer")]
        public IEnumerator MasterComputerPhysicalClicksAndPauseKeepTheirOwnInput()
        {
            yield return OpenMaster();
            Assert.That(TerminalToolInput.BlocksInput, Is.True);
            master.transform.localScale = Vector3.one * .75f;
            Assert.That(master.UI.transform.lossyScale.x, Is.EqualTo(.01f).Within(.0001f), "Resizing the model must not resize its hidden UI canvas.");
            var button = master.UI.GetComponentsInChildren<TerminalButton>().Single(b => b.name == "EXIT COMPUTER");
            Canvas.ForceUpdateCanvases();
            Vector3 contentPoint = master.SourceCamera.WorldToViewportPoint(button.transform.position);
            Vector3 glassPoint = master.Screen.GetComponent<TubeGlass>().WorldPoint(contentPoint);
            Vector2 pointer = Camera.main.WorldToScreenPoint(glassPoint);
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = pointer }, hits);
            Assert.That(hits.Any(h => h.gameObject.GetComponentInParent<TerminalButton>() == button), Is.True, "The visible glass button must receive pointer input.");
            Assert.That(master.EffectMaterial.GetFloat("_ScanStrength"), Is.EqualTo(TerminalUIAssets.Current.crtSettings.scanlines * .6f * GamePreferences.CRTIntensity).Within(.001f));
            Assert.That(TerminalUIAssets.Current.crtSettings.scanlines, Is.EqualTo(.62f).Within(.001f));
            var pause = Object.FindFirstObjectByType<TerminalPause>();
            pause.Pause();
            yield return null;
            Assert.That(master.UI.InUse, Is.False);
            hits.Clear();
            master.UI.GetComponent<MasterComputerRaycaster>().Raycast(new PointerEventData(EventSystem.current) { position = pointer }, hits);
            Assert.That(hits, Is.Empty);
            pause.Resume();
            yield return new WaitForSecondsRealtime(.5f);
            Assert.That(TerminalToolInput.BlocksInput, Is.False);
            Assert.That(Cursor.visible, Is.False);
            Assert.That(Cursor.lockState, Is.EqualTo(masterPreviousLock));
        }

        [UnityTest, Category("Menu"), Category("MasterComputer")]
        public IEnumerator EscapeExitsComputerBeforeOpeningPause()
        {
            yield return OpenMaster();
            master.UI.SelectPage(1);
            yield return WaitForMasterPage();
            yield return Press(Key.Escape);
            Assert.That(master.UI.InUse, Is.False);
            Assert.That(master.UI.Page, Is.EqualTo(MasterComputerUI.ScreenPage.Status));
            Assert.That(master.UI.Power, Is.Zero);
            Assert.That(TerminalPause.Paused, Is.False, "Escape exits the computer without pausing the run.");
            Assert.That(Time.timeScale, Is.EqualTo(1));
            Assert.That(TerminalToolInput.BlocksInput, Is.True, "The return animation keeps player input held.");
            yield return Press(Key.Escape);
            Assert.That(TerminalPause.Paused, Is.False, "Escape during the return must not open pause underneath it.");
            yield return new WaitForSecondsRealtime(.7f);
            Assert.That(TerminalToolInput.BlocksInput, Is.False);
            Assert.That(Cursor.visible, Is.False);
            Assert.That(Cursor.lockState, Is.EqualTo(masterPreviousLock));
            Assert.That(Vector3.Distance(Camera.main.transform.localPosition, masterStartPosition), Is.LessThan(.001f));
            yield return Press(Key.Escape);
            Assert.That(TerminalPause.Paused, Is.True, "Once outside the computer, Escape pauses normally.");
            Object.FindFirstObjectByType<TerminalPause>().Resume();
            yield return new WaitForSecondsRealtime(.5f);

            // Escape must also cancel a login that has only just started.
            Call(station, "Interact", Camera.main.gameObject);
            yield return null;
            Assert.That(master.UI.Ready, Is.False);
            yield return Press(Key.Escape);
            yield return new WaitForSecondsRealtime(.7f);
            Assert.That(master.UI.InUse, Is.False);
            Assert.That(master.UI.Ready, Is.False);
            Assert.That(master.UI.Power, Is.Zero);
            Assert.That(TerminalPause.Paused, Is.False);
            Assert.That(TerminalToolInput.BlocksInput, Is.False);
        }

        private Vector2 MasterPointer(Vector3 contentPosition)
        {
            Vector3 point = master.SourceCamera.WorldToViewportPoint(contentPosition);
            return Camera.main.WorldToScreenPoint(master.Screen.GetComponent<TubeGlass>().WorldPoint(point));
        }

        [UnityTest, Category("Menu"), Category("MasterComputer")]
        public IEnumerator MasterComputerReviewOpensThroughPlayerInteraction()
        {
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                "Assets/Scenes/Tests/MasterComputerReview.unity", new LoadSceneParameters(LoadSceneMode.Single));
            float deadline = Time.realtimeSinceStartup + 15;
            while (!GameplayType("MasterComputerReview").GetProperty("Ready").GetValue(null).Equals(true) && Time.realtimeSinceStartup < deadline)
                yield return null;
            master = Object.FindFirstObjectByType<MasterComputerDisplay>();
            Assert.That(master, Is.Not.Null);
            while (!master.UI.Initialized && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(master.UI.Initialized, Is.True);
            Assert.That(master.UI.Ready, Is.False);
            Assert.That(master.UI.InUse, Is.False);
            master.UI.ConfigureStartup(AssetDatabase.LoadAssetAtPath<Texture>("Assets/Art/Textures/Screens/ScreenIntrusion.png"), 0);
            // Exercise the physical raycast and the remapped input without a direct station call.
            SetTestBinding("Interact", "<Mouse>/leftButton", "<Keyboard>/h");
            Physics.SyncTransforms();
            Assert.That(Physics.Raycast(Camera.main.transform.position, Camera.main.transform.forward, out var hit, 3), Is.True);
            Assert.That(hit.collider.gameObject.GetComponent(GameplayType("MasterComputerStation")), Is.Not.Null);
            yield return Press(Key.H);
            Assert.That(master.UI.InUse, Is.True);
            while (!master.UI.Ready && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(master.UI.Ready, Is.True);
            var logs = master.UI.GetComponentsInChildren<TerminalButton>().Single(b => b.name == "EXIT COMPUTER");
            Vector3 point = master.SourceCamera.WorldToViewportPoint(logs.transform.position);
            Vector2 pointer = Camera.main.WorldToScreenPoint(master.Screen.GetComponent<TubeGlass>().WorldPoint(point));
            InputSystem.QueueStateEvent(mouse, new MouseState { position = pointer });
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = pointer }.WithButton(MouseButton.Left));
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = pointer });
            yield return new WaitForSecondsRealtime(.2f);
            Assert.That(master.UI.InUse, Is.False, "The exit button must work through the physical glass.");
            Assert.That(TerminalInteractionAudio.Instance.LastClip, Is.SameAs(
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/Menu/Interaction/MouseClick.wav")));
            yield return new WaitForSecondsRealtime(.6f);
            CaptureMaster("master-07-review-scene");
        }

        [UnityTest, Category("MasterComputer")]
        public IEnumerator MasterComputerZoomDialAndExitPreservePlayerCamera()
        {
            yield return OpenMaster();
            var camera = Camera.main;
            Assert.That(Vector3.Distance(camera.transform.localPosition, masterStartPosition), Is.GreaterThan(.1f));
            CaptureMaster("master-08-focused");
            InputSystem.QueueStateEvent(mouse, new MouseState { position = new Vector2(Screen.width * .5f, Screen.height * .5f) });
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = new Vector2(Screen.width * .5f, 2) });
            yield return new WaitForSecondsRealtime(.75f);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = new Vector2(Screen.width * .5f, Screen.height * .5f) });
            yield return new WaitForSecondsRealtime(.25f);
            CaptureMaster("master-09-console-dial");
            var selector = master.GetComponentInChildren(GameplayType("MasterComputerSelector"));
            Assert.That(selector, Is.Not.Null);
            var dial = selector.transform.Find("Dial");
            Quaternion firstPosition = dial.localRotation;
            var rotary = dial.GetComponent(GameplayType("RotarySwitch"));
            Assert.That(rotary, Is.Not.Null);
            var angles = (Vector3[])ReadMember(rotary, "stateRotations");
            Assert.That(angles.Length, Is.EqualTo(4));
            Assert.That(AssetDatabase.AssetPathToGUID("Assets/Scripts/Ship/RotarySwitch.cs"), Is.EqualTo("8b390ee9dae3e1048b6fbc1a88bfd9fe"));
            Assert.IsNotNull(master.transform.Find("MasterComputer_Console"));
            var sections = master.GetComponentsInChildren<Light>(true).Select(l => l.transform.parent.name);
            CollectionAssert.AreEquivalent(new[] { "STATUS", "LOGS", "R&D", "ALERTS" }, sections);
            var switchAudio = selector.GetComponent<AudioSource>();
            Assert.That(switchAudio.clip, Is.SameAs(AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/Click2.mp3")));
            Assert.That(switchAudio.outputAudioMixerGroup.name, Is.EqualTo("FX"));
            Vector3 point = camera.WorldToScreenPoint(selector.GetComponent<Collider>().bounds.center);
            Assert.That(point.z, Is.GreaterThan(0));
            Assert.That(point.y, Is.InRange(0, Screen.height));
            Assert.That(Physics.Raycast(camera.ScreenPointToRay(point), out var hit, 5), Is.True);
            Assert.That(hit.collider.GetComponent(GameplayType("MasterComputerSelector")), Is.SameAs(selector));
            InputSystem.QueueStateEvent(mouse, new MouseState { position = point });
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = point }.WithButton(MouseButton.Left));
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = point });
            float turnDeadline = Time.realtimeSinceStartup + 2f;
            while (master.UI.Page == MasterComputerUI.ScreenPage.Status && Time.realtimeSinceStartup < turnDeadline)
                yield return null;
            Assert.That(master.UI.Page, Is.EqualTo(MasterComputerUI.ScreenPage.Logs));
            Call(selector, "Interact", camera.gameObject);
            Assert.That(master.UI.Page, Is.EqualTo(MasterComputerUI.ScreenPage.Tools));
            Assert.That(switchAudio.isPlaying, Is.True, "Turning the dial plays the existing ship-switch sound.");
            yield return null;
            Call(selector, "Interact", camera.gameObject);
            Assert.That(master.UI.Page, Is.EqualTo(MasterComputerUI.ScreenPage.Alerts));
            yield return null;
            Call(selector, "Interact", camera.gameObject);
            Assert.That(master.UI.Page, Is.EqualTo(MasterComputerUI.ScreenPage.Status));
            Assert.That(master.UI.GetComponentsInChildren<TerminalButton>().Any(b => new[] { "STATUS", "LOGS", "R&D / TOOLS", "ALERTS" }.Contains(b.name)), Is.False);
            var page = master.UI.transform.Find("Screen contents/Controls/Page").GetComponent<CanvasGroup>();
            for (int i = 0; i < 5; i++)
            {
                Assert.That(page.alpha, Is.EqualTo(1), "Changing pages must not dim or flash the screen.");
                yield return null;
            }
            for (int i = 0; i < 4; i++)
            {
                master.UI.SelectPage(i);
                yield return WaitForMasterPage();
                yield return new WaitForSecondsRealtime(.3f);
                Assert.That(ReadMember(rotary, "currentState"), Is.EqualTo(i));
                Assert.That(Quaternion.Angle(dial.localRotation, Quaternion.Euler(angles[i])), Is.LessThan(.1f));
                string title = new[] { "00 / STATUS", "01 / LOGS", "02 / R&D", "03 / ALERTS" }[i];
                Assert.That(master.UI.GetComponentsInChildren<TMP_Text>().Any(t => t.text == title), Is.True);
                CaptureMaster("master-dial-position-" + i);
            }
            master.UI.SelectPage(2);
            yield return WaitForMasterPage();
            Assert.That(Quaternion.Angle(dial.localRotation, firstPosition), Is.GreaterThan(20));
            switchAudio.Stop();
            master.UI.GetComponentsInChildren<TerminalButton>().Single(b => b.name == "EXIT COMPUTER").onClick.Invoke();
            Assert.That(master.UI.Page, Is.EqualTo(MasterComputerUI.ScreenPage.Status));
            Assert.That(TerminalToolInput.BlocksInput, Is.True, "Controls stay held during the return transition.");
            yield return null;
            yield return null;
            Assert.That(switchAudio.isPlaying, Is.True, "The automatic return to Status clicks when leaving.");
            switchAudio.Stop();
            yield return new WaitForSecondsRealtime(.75f);
            Assert.That(switchAudio.isPlaying, Is.False, "The return click must not repeat while the dial settles.");
            Assert.That(Vector3.Distance(camera.transform.localPosition, masterStartPosition), Is.LessThan(.001f));
            Assert.That(Quaternion.Angle(camera.transform.localRotation, masterStartRotation), Is.LessThan(.01f));
            Assert.That(TerminalToolInput.BlocksInput, Is.False);
            Assert.That(Quaternion.Angle(dial.localRotation, firstPosition), Is.LessThan(.1f), "Leaving returns the physical dial to 0 / Status.");
        }

        [UnityTest, Category("MasterComputer")]
        public IEnumerator SceneRotarySwitchesKeepTheirAssignedPages()
        {
            // The old development scenes have an unassigned objective system. This check
            // exercises their switches; SampleScene still runs its connected objectives.
            void IsolateUnconfiguredObjectives(Scene loadedScene, LoadSceneMode mode)
            {
                foreach (var root in loadedScene.GetRootGameObjects())
                    foreach (Component tracker in root.GetComponentsInChildren(GameplayType("ObjectiveTracker"), true))
                        if (ReadMember(tracker, "objectiveSystem") == null)
                            ((Behaviour)tracker).enabled = false;
            }
            SceneManager.sceneLoaded += IsolateUnconfiguredObjectives;
            try
            {
                foreach (string scenePath in new[] { "Assets/Scenes/Gameplay/SampleScene.unity", "Assets/Scenes/Tests/EventsTesting.unity", "Assets/Scenes/Tests/JackMergeScene.unity" })
                {
                    string scene = System.IO.Path.GetFileNameWithoutExtension(scenePath);
                    yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                        scenePath, new LoadSceneParameters(LoadSceneMode.Single));
                    yield return null;
                    var switches = Object.FindObjectsByType(GameplayType("RotarySwitch"), FindObjectsInactive.Include, FindObjectsSortMode.None);
                    Assert.That(switches.Length, Is.GreaterThan(0), scene + " must retain its rotary switch.");
                    foreach (Component rotary in switches)
                    {
                        var pages = (GameObject[])ReadMember(rotary, "stateObjects");
                        var angles = (Vector3[])ReadMember(rotary, "stateRotations");
                        var dial = (Transform)ReadMember(rotary, "dial");
                        Assert.That(pages.Length, Is.EqualTo(3));
                        Assert.That(angles.Length, Is.EqualTo(3));
                        if (scene != "EventsTesting") Assert.That(pages.All(p => p != null), Is.True);
                        Assert.That(dial, Is.Not.Null);
                        Assert.That(dial.GetComponent<MeshFilter>().sharedMesh, Is.Not.Null, scene + " dial model must be connected.");
                        Call(rotary, "SetState", 1);
                        yield return new WaitForSecondsRealtime(.3f);
                        // EventsTesting has unassigned placeholder outputs; the ship scenes have real pages.
                        for (int i = 0; i < pages.Length; i++)
                            if (pages[i] != null) Assert.That(pages[i].activeSelf, Is.EqualTo(i == 1));
                        Assert.That(Quaternion.Angle(dial.localRotation, Quaternion.Euler(angles[1])), Is.LessThan(.1f));
                        Call(rotary, "SetState", 0);
                    }
                }
            }
            finally { SceneManager.sceneLoaded -= IsolateUnconfiguredObjectives; }
        }

        [UnityTest, Category("MasterComputer")]
        public IEnumerator MasterComputerBootTypesCommandsWithSharedInterfaceAudio()
        {
            yield return OpenMaster();
            Call(station, "EndUse");
            var sound = TerminalInteractionAudio.Instance;
            Assert.That(sound, Is.Not.Null);
            Assert.That(sound.GetComponent<AudioSource>().outputAudioMixerGroup, Is.SameAs(GameAudio.InterfaceGroup));
            int beforeSounds = sound.AcceptedSounds;
            Call(station, "Interact", Camera.main.gameObject);
            var text = master.UI.GetComponentsInChildren<TMP_Text>(true).Single(t => t.name == "Credentials");
            float deadline = Time.realtimeSinceStartup + 12;
            while (!text.text.Contains("MC:\\> L") && Time.realtimeSinceStartup < deadline) yield return null;
            string firstText = text.text;
            yield return new WaitForSecondsRealtime(.2f);
            Assert.That(text.text, Is.Not.EqualTo(firstText), "The command must appear as typing, not a whole line at once.");
            Assert.That(master.UI.Ready, Is.False);
            Assert.That(sound.AcceptedSounds, Is.GreaterThan(beforeSounds));
            Assert.That(sound.LastClip, Is.SameAs(AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/Menu/Interaction/KeyboardPress.wav")));
            while (!text.text.Contains("SESSION READY") && Time.realtimeSinceStartup < deadline) yield return null;
            CaptureMaster("master-12-typed-startup");
            Assert.That(text.text, Does.Contain("LOG ARCHIVE"));
            Assert.That(text.text, Does.Contain("RESEARCH RECORDS"));
            Assert.That(text.text, Does.Contain("TELEMETRY / CATALOG / ALERTS"));
            Assert.That(text.isTextOverflowing, Is.False, "The boot transcript must fit on the monitor.");
            while (!master.UI.Transitioning && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(master.UI.Ready, Is.False, "Login hands over before the page accepts input.");
            yield return new WaitForSecondsRealtime(.15f);
            CaptureMaster("master-16-boot-handoff");
            while (!master.UI.Ready && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(master.UI.Ready, Is.True);
        }

        [UnityTest, Category("MasterComputer")]
        public IEnumerator MasterComputerPageSettlingKeepsLatestDialChoiceAndCancelsCleanly()
        {
            yield return OpenMaster();
            var page = master.UI.transform.Find("Screen contents/Controls/Page").GetComponent<CanvasGroup>();
            master.UI.SelectPage(1);
            Assert.That(master.UI.Transitioning, Is.True);
            Assert.That(page.interactable, Is.False);
            Assert.That(master.UI.GetComponentsInChildren<TMP_Text>().Any(t => t.text.Contains("100% / STABLE")), Is.True,
                "The old page should hold instead of going blank.");
            yield return new WaitForSecondsRealtime(.1f);
            CaptureMaster("master-17-page-access");
            master.UI.SelectPage(3);
            master.UI.SelectPage(2);
            yield return WaitForMasterPage();
            Assert.That(master.UI.Page, Is.EqualTo(MasterComputerUI.ScreenPage.Tools));
            Assert.That(master.UI.GetComponentsInChildren<TMP_Text>().Any(t => t.text == "02 / R&D"), Is.True);
            Assert.That(page.interactable, Is.True);
            Assert.That(master.EffectMaterial.GetFloat("_SyncRipple"), Is.EqualTo(0).Within(.001f));

            // Ambient disturbances should be brief, then return to an undistorted reading view.
            float deadline = Time.realtimeSinceStartup + 12;
            while (master.EffectMaterial.GetFloat("_SyncRipple") < .1f && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(master.EffectMaterial.GetFloat("_SyncRipple"), Is.GreaterThan(.1f));
            CaptureMaster("master-18-ambient-ripple");
            yield return new WaitForSecondsRealtime(1.2f);
            Assert.That(master.EffectMaterial.GetFloat("_SyncRipple"), Is.EqualTo(0).Within(.001f));
            GamePreferences.SetReducedMotion(true);
            master.UI.SelectPage(3);
            yield return null;
            yield return null;
            Assert.That(master.EffectMaterial.GetFloat("_SyncRipple"), Is.Zero);
            Assert.That(master.EffectMaterial.GetFloat("_Disturbance"), Is.Zero);
            yield return WaitForMasterPage();
            CaptureMaster("master-19-clear-symbols");
            GamePreferences.SetReducedMotion(false);

            master.UI.SelectPage(1);
            yield return null;
            yield return null;
            var switchAudio = master.GetComponentInChildren(GameplayType("MasterComputerSelector")).GetComponent<AudioSource>();
            switchAudio.Stop();
            Object.FindFirstObjectByType<TerminalPause>().Pause();
            yield return null;
            yield return null;
            Assert.That(AudioListener.pause, Is.True);
            Assert.That(switchAudio.ignoreListenerPause, Is.True);
            Assert.That(switchAudio.isPlaying, Is.True, "The return click must play while gameplay audio is paused.");
            Assert.That(master.UI.InUse, Is.False);
            Assert.That(master.UI.Page, Is.EqualTo(MasterComputerUI.ScreenPage.Status));
            Assert.That(master.UI.Transitioning, Is.False);
            Assert.That(master.UI.Power, Is.Zero);
            Assert.That(master.EffectMaterial.GetFloat("_SyncRipple"), Is.Zero);
            Object.FindFirstObjectByType<TerminalPause>().Resume();
            yield return new WaitForSecondsRealtime(.5f);
            Call(station, "Interact", Camera.main.gameObject);
            deadline = Time.realtimeSinceStartup + 12;
            while (!master.UI.Ready && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(master.UI.Ready, Is.True, "An interrupted page change must not leave the next login stuck.");
            Assert.That(master.UI.Page, Is.EqualTo(MasterComputerUI.ScreenPage.Status));
            Assert.That(page.interactable, Is.True);
            switchAudio.Stop();
            Call(station, "EndUse");
            yield return null;
            yield return null;
            Assert.That(switchAudio.isPlaying, Is.False, "Leaving from Status does not click again.");
        }

        [UnityTest, Category("MasterComputer")]
        public IEnumerator MasterComputerIntrusionCancelsOnPauseWithoutATestingKey()
        {
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                "Assets/Scenes/Tests/MasterComputerReview.unity", new LoadSceneParameters(LoadSceneMode.Single));
            float deadline = Time.realtimeSinceStartup + 15;
            while (!GameplayType("MasterComputerReview").GetProperty("Ready").GetValue(null).Equals(true) && Time.realtimeSinceStartup < deadline) yield return null;
            master = Object.FindFirstObjectByType<MasterComputerDisplay>();
            station = master.GetComponentInChildren(GameplayType("MasterComputerStation"));
            while (!master.UI.Initialized && Time.realtimeSinceStartup < deadline) yield return null;
            master.UI.ConfigureStartup(AssetDatabase.LoadAssetAtPath<Texture>("Assets/Art/Textures/Screens/ScreenIntrusion.png"), 0);
            var light = new GameObject("Startup light test", typeof(Light)).GetComponent<Light>();
            light.transform.position = master.transform.position + Vector3.up * 2;
            light.type = LightType.Point; light.intensity = 2.4f;
            yield return Press(Key.J);
            Assert.That(master.UI.InUse, Is.False);
            Assert.That(master.UI.Intrusion, Is.False);
            Assert.That(master.UI.Power, Is.Zero, "J has no shortcut in the review scene.");
            Call(station, "Interact", Camera.main.gameObject);
            while (!master.UI.Ready && Time.realtimeSinceStartup < deadline)
            {
                Assert.That(master.UI.Intrusion, Is.False, "J must not arm a later startup either.");
                yield return null;
            }
            Assert.That(master.UI.Ready, Is.True);
            Call(station, "EndUse");
            yield return null;
            deadline = Time.realtimeSinceStartup + 15;
            // Force the event through the editor-only test hook, never a gameplay key.
            master.UI.ArmStartupIntrusion();
            SetTestBinding("Interact", "<Mouse>/leftButton", "<Keyboard>/h");
            yield return Press(Key.H);
            while (!master.UI.Intrusion && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(master.UI.Intrusion, Is.True);
            Assert.That(master.UI.Ready, Is.False);
            yield return new WaitForSecondsRealtime(.5f);
            CaptureMaster("master-10-intrusion");
            var sound = master.GetComponent<AudioSource>();
            Assert.That(sound, Is.Not.Null);
            Assert.That(sound.clip, Is.Not.Null);
            Assert.That(sound.clip.length, Is.InRange(2, 4));
            Assert.That(sound.outputAudioMixerGroup.name, Is.EqualTo("FX"));
            Assert.That(sound.volume, Is.LessThanOrEqualTo(.18f));
            Assert.That(light.intensity, Is.LessThan(2.4f));
            Assert.That(master.EffectMaterial.GetFloat("_HandoffFault"), Is.GreaterThan(0));
            Object.FindFirstObjectByType<TerminalPause>().Pause();
            yield return null;
            Assert.That(master.UI.Intrusion, Is.False);
            Assert.That(master.UI.Power, Is.Zero);
            Assert.That(sound.isPlaying, Is.False);
            Assert.That(light.intensity, Is.EqualTo(2.4f));
            Object.FindFirstObjectByType<TerminalPause>().Resume();
            yield return new WaitForSecondsRealtime(.5f);
            Call(station, "Interact", Camera.main.gameObject);
            deadline = Time.realtimeSinceStartup + 12;
            while (!master.UI.Ready && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(master.UI.Ready, Is.True, "The forced startup is consumed once, even when interrupted.");
            Assert.That(master.UI.Intrusion, Is.False);
            Object.Destroy(light.gameObject);
        }

        [UnityTest, Category("MasterComputer")]
        public IEnumerator MasterComputerIntrusionFinishesAndRespectsReducedMotion()
        {
            yield return OpenMaster();
            Call(station, "EndUse");
            GamePreferences.SetReducedMotion(true);
            var light = new GameObject("Comfort light test", typeof(Light)).GetComponent<Light>();
            light.transform.position = master.transform.position + Vector3.up;
            light.type = LightType.Point; light.intensity = 3.2f;
            master.UI.ArmStartupIntrusion();
            Call(station, "Interact", Camera.main.gameObject);
            float deadline = Time.realtimeSinceStartup + 16;
            while (!master.UI.Intrusion && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(master.UI.Intrusion, Is.True);
            yield return new WaitForSecondsRealtime(.5f);
            Assert.That(light.intensity, Is.EqualTo(3.2f));
            Assert.That(master.UI.FaultStrength, Is.Zero);
            Assert.That(master.EffectMaterial.GetFloat("_HandoffFault"), Is.Zero);
            while (!master.UI.Ready && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(master.UI.Ready, Is.True);
            Assert.That(master.UI.Intrusion, Is.False);
            Assert.That(master.UI.Power, Is.EqualTo(1));
            Assert.That(master.GetComponent<AudioSource>().isPlaying, Is.False);
            Assert.That(light.intensity, Is.EqualTo(3.2f));
            CaptureMaster("master-11-recovered");
            Object.Destroy(light.gameObject);
        }

        [Test, Category("MasterComputer")]
        public void MasterComputerRareRollDoesNotRepeatWithinTheRun()
        {
            var owner = new GameObject("Startup roll", typeof(ResourceManager), typeof(GameManager));
            try
            {
                var game = owner.GetComponent<GameManager>();
                var data = MasterComputerData.For(game);
                game.StartNewRun();
                Assert.That(data.TryStartupIntrusion(.5f, .001f), Is.False);
                Assert.That(data.TryStartupIntrusion(0, .001f), Is.False, "Repeated opening cannot reroll during the cooldown.");
                game.ReturnToBoot(); game.StartNewRun();
                Assert.That(data.TryStartupIntrusion(0, .001f), Is.True);
                Assert.That(data.TryStartupIntrusion(0, 1), Is.False, "Only one random interruption is allowed per run.");
            }
            finally { Object.DestroyImmediate(owner); }
        }

        [Test, Category("MasterComputer")]
        public void MasterComputerRecordsResetOnlyForANewRun()
        {
            var owner = new GameObject("Test run", typeof(ResourceManager), typeof(GameManager));
            var game = owner.GetComponent<GameManager>();
            var data = MasterComputerData.For(game);
            var disk = ScriptableObject.CreateInstance<MasterComputerRecord>();
            try
            {
                game.StartNewRun(); game.NotifySystemLoaded();
                disk.id = "retained-log";
                data.InsertDisk(disk);
                game.MarkCatalogReady(); game.SubmitCatalog(); game.EnterCryosleep(); game.FinishCryosleepTransition(); game.NotifySystemLoaded();
                Assert.That(data.Logs.Count, Is.EqualTo(1));
                game.ReturnToBoot(); game.StartNewRun();
                Assert.That(data.Logs, Is.Empty);
                Assert.That(data.Alerts, Is.Empty);
            }
            finally { Object.DestroyImmediate(owner); Object.DestroyImmediate(disk); }
        }

        private void CaptureMaster(string name)
        {
            string folder = System.Environment.GetEnvironmentVariable("SILENT_SUNS_MENU_CAPTURES");
            if (string.IsNullOrEmpty(folder)) return;
            Canvas.ForceUpdateCanvases();
            RenderPipeline.SubmitRenderRequest(master.SourceCamera, new UniversalRenderPipeline.SingleCameraRequest { destination = master.Texture });
            var target = new RenderTexture(1600, 1000, 24);
            target.Create();
            RenderPipeline.SubmitRenderRequest(Camera.main, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            image.Apply();
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), image.EncodeToPNG());
            RenderTexture.active = previous;
            Object.Destroy(image); target.Release(); Object.Destroy(target);
        }
    }
}
#endif
