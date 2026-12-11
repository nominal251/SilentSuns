using System.Collections;
using System.Linq;
using NUnit.Framework;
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
        private static void PutPlayerBetweenCameraAndControl(Component player, Ray ray, Vector3 target)
        {
            var capsule = player.GetComponentInChildren<CapsuleCollider>();
            var camera = Camera.main.transform;
            Vector3 eye = camera.position;
            Physics.SyncTransforms();
            // Place the near skin on the ray, even at a console closer than one capsule diameter.
            var approach = new Ray(capsule.bounds.center - ray.direction * 10f, ray.direction);
            Assert.That(capsule.Raycast(approach, out var skin, 20f), Is.True);
            player.transform.position += Vector3.Lerp(ray.origin, target, .35f) - skin.point;
            camera.position = eye;
            Physics.SyncTransforms();
            Assert.That(capsule.Raycast(ray, out _, Vector3.Distance(eye, target)), Is.True,
                "The player capsule must actually cross this pointer ray.");
        }

        [UnityTest]
        public IEnumerator LanderButtonUsesTheSameWalkUpPointer()
        {
            yield return SceneManager.LoadSceneAsync(TerminalShipIntro.ShipScene);
            yield return null;
            var player = SurfacePlayer();
            HoldPlayer(player);
            ((Behaviour)player).enabled = false;
            var key = (Component)ReadMember(ScreenPart("Lander"), "landerButton");
            var label = key.GetComponentInChildren<TMPro.TMP_Text>();
            var center = key.GetComponent<Renderer>().bounds.center;
            var camera = Camera.main;
            var forward = label.transform.forward;
            if (Vector3.Dot(forward, center - label.transform.position) < 0) forward = -forward;
            camera.transform.SetPositionAndRotation(center - forward * 1.6f, Quaternion.LookRotation(forward, label.transform.up));
            var ray = new Ray(camera.transform.position, camera.transform.forward);
            PutPlayerBetweenCameraAndControl(player, ray, center);
            yield return null; yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
            yield return null; yield return null;
            Assert.That(ReadMember(key, "activated"), Is.True);
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return null; yield return null;
            Assert.That(ReadMember(key, "activated"), Is.False);

            var blocker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                blocker.transform.position = Vector3.Lerp(ray.origin, center, .85f);
                blocker.transform.localScale = Vector3.one * .1f;
                Physics.SyncTransforms();
                Assert.That(TerminalToolInput.TryGetPhysicalHit(camera, ray, 3f, out var hit), Is.True);
                Assert.That(hit.collider.gameObject, Is.SameAs(blocker), "Solid objects still block the control.");
            }
            finally { Object.Destroy(blocker); }
        }

        [UnityTest]
        public IEnumerator MasterDialAcceptsClickPastPlayerCapsule()
        {
            yield return OpenMaster();
            var camera = Camera.main;
            var selector = master.GetComponentInChildren(GameplayType("MasterComputerSelector"));
            var center = selector.GetComponent<Collider>().bounds.center;
            Vector2 point = camera.WorldToScreenPoint(center);
            PutPlayerBetweenCameraAndControl(SurfacePlayer(), camera.ScreenPointToRay(point), center);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = point }.WithButton(MouseButton.Left));
            yield return null; yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = point });
            yield return null;
            Assert.That(master.UI.Page, Is.EqualTo(MasterComputerUI.ScreenPage.Logs));
        }


        [UnityTest]
        public IEnumerator EveryBridgeKeyAcceptsItsOwnPointer()
        {
            yield return SceneManager.LoadSceneAsync(TerminalShipIntro.ShipScene);
            yield return null;
            var player = SurfacePlayer();
            HoldPlayer(player);
            var stations = Object.FindObjectsByType(GameplayType("ShipInstrumentStation"), FindObjectsSortMode.None).Cast<Component>().ToArray();
            // GO normally starts the derelict encounter and intentionally closes this console.
            var session = Object.FindFirstObjectByType<TerminalGameSession>();
            var events = Object.FindFirstObjectByType<EventManager>();
            bool wasSuspended = events.Suspended;
            bool sessionEnabled = session.enabled;
            session.enabled = false;
            events.Suspended = true;
            try
            {
                var buttons = Object.FindObjectsByType(GameplayType("Button"), FindObjectsSortMode.None).Cast<Component>().ToArray();
                Debug.Log("Independent ship keys: " + string.Join(", ", buttons.Where(b => (Object)ReadMember(b, "FocusStation") == null).Select(b => b.name)));
                int checkedKeys = 0;
                foreach (var station in stations)
                {
                    var camera = Camera.main;
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = new Vector2(Screen.width, Screen.height) * .5f });
                    yield return null;
                    Call(station, "Interact", player.gameObject);
                    yield return new WaitForSecondsRealtime(.75f);
                    Assert.That(TerminalToolInput.CurrentTool, Is.SameAs(station));
                    foreach (var command in (System.Array)ReadMember(station, "commands"))
                    {
                        var key = (Component)ReadMember(command, "button");
                        var center = key.GetComponent<Renderer>().bounds.center;
                        var pixel = (Vector2)camera.WorldToScreenPoint(center);
                        var ray = camera.ScreenPointToRay(pixel);
                        PutPlayerBetweenCameraAndControl(player, ray, center);
                        var legend = key.GetComponentsInChildren<TMPro.TMP_Text>().FirstOrDefault(t => t.enabled);
                        if (legend != null)
                        {
                            legend.ForceMeshUpdate();
                            var ink = legend.textBounds;
                            foreach (float side in new[] { -.75f, 0f, .75f })
                            {
                                Vector3 letter = legend.transform.TransformPoint(ink.center + Vector3.right * (side * ink.extents.x));
                                Vector2 onLetter = camera.WorldToScreenPoint(letter);
                                Assert.That(TerminalToolInput.TryGetPhysicalHit(camera, camera.ScreenPointToRay(onLetter), 4.5f, out var hit), Is.True);
                                Assert.That(hit.collider.gameObject, Is.SameAs(key.gameObject), key.name + " printed legend");
                            }
                        }
                        InputSystem.QueueStateEvent(mouse, new MouseState { position = pixel, delta = Vector2.one });
                        yield return null; yield return null;
                        string label = station.name + "/" + key.name;
                        Assert.That(ReadMember(station, "selected"), Is.SameAs(key), label + " hover");
                        InputSystem.QueueStateEvent(mouse, new MouseState { position = pixel }.WithButton(MouseButton.Left));
                        yield return null; yield return null;
                        Assert.That(ReadMember(station, "held"), Is.SameAs(key), label + " press");
                        InputSystem.QueueStateEvent(mouse, new MouseState { position = pixel });
                        yield return null; yield return null;
                        Assert.That(ReadMember(station, "held"), Is.Null, label + " release");
                        checkedKeys++;
                    }
                    // The screen glass and the spaces between keys are passive.
                    var empty = (Vector2)camera.WorldToScreenPoint(station.GetComponent<Renderer>().bounds.center);
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = empty, delta = Vector2.one }.WithButton(MouseButton.Left));
                    yield return null; yield return null;
                    Assert.That(ReadMember(station, "held"), Is.Null);
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = empty });
                    TerminalToolInput.CloseActive();
                    yield return null; yield return null;
                }
                Assert.That(checkedKeys, Is.GreaterThanOrEqualTo(17));
                Debug.Log("Bridge keys checked: " + checkedKeys);
            }
            finally
            {
                events.Suspended = wasSuspended;
                session.enabled = sessionEnabled;
            }
        }

        [UnityTest]
        public IEnumerator NavigationKeysRespondUnderThePointer()
        {
            yield return SceneManager.LoadSceneAsync(TerminalShipIntro.ShipScene);
            yield return null;
            var player = SurfacePlayer();
            HoldPlayer(player);
            var nav = ScreenPart("NavScreen");
            var station = Object.FindObjectsByType(GameplayType("ShipInstrumentStation"), FindObjectsSortMode.None)
                .Cast<Component>().Single(s => s.GetComponent<Renderer>().sharedMaterial.name == "NavRenderTexture");
            Call(station, "Interact", player.gameObject);
            yield return new WaitForSecondsRealtime(.85f);
            var camera = Camera.main;
            var reticle = (Transform)ReadMember(nav, "reticleCenter");
            foreach (var field in new[] { "rightButton", "leftButton", "upButton", "downButton" })
            {
                var key = (Component)ReadMember(nav, field);
                var cap = key.GetComponent<MeshFilter>();
                var center = cap.transform.TransformPoint(cap.sharedMesh.bounds.center);
                var pixel = (Vector2)camera.WorldToScreenPoint(center);
                var ray = camera.ScreenPointToRay(pixel);
                if (field == "rightButton")
                    PutPlayerBetweenCameraAndControl(player, ray, center);
                Debug.Log("Key ray " + field + ": " + string.Join(", ", Physics.RaycastAll(ray, 4.5f)
                    .OrderBy(h => h.distance).Select(h => h.collider.name + "@" + h.distance.ToString("F3"))));
                InputSystem.QueueStateEvent(mouse, new MouseState { position = pixel, delta = Vector2.one });
                yield return null; yield return null;
                Assert.That(ReadMember(station, "selected"), Is.SameAs(key), field + " hover");
                bool captureRight = field == "rightButton" && !string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("SILENT_SUNS_MENU_CAPTURES"));
                if (captureRight) Object.Destroy(CaptureGameplay("right-arrow-hover"));
                var start = reticle.position;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = pixel }.WithButton(MouseButton.Left));
                yield return null; yield return null;
                Assert.That(ReadMember(key, "activated"), Is.True, field + " press");
                Vector3 direction = field == "rightButton" ? Vector3.right : field == "leftButton" ? Vector3.left :
                    field == "upButton" ? Vector3.up : Vector3.down;
                float first = Vector3.Dot(reticle.position - start, direction);
                Assert.That(first, Is.GreaterThan(0f), field + " tap moves reticle");
                yield return new WaitForSeconds(.12f);
                Assert.That(Vector3.Dot(reticle.position - start, direction), Is.GreaterThan(first), field + " hold");
                if (captureRight) Object.Destroy(CaptureGameplay("right-arrow-held"));
                InputSystem.QueueStateEvent(mouse, new MouseState { position = pixel });
                yield return null; yield return null;
                Assert.That(ReadMember(key, "activated"), Is.False, field + " release");
                var stop = reticle.position;
                yield return null;
                Assert.That(reticle.position, Is.EqualTo(stop));
            }
            TerminalToolInput.CloseActive();
        }


        [UnityTest]
        public IEnumerator ConsoleKeyfacesFromOperatingPosition()
        {
            yield return SceneManager.LoadSceneAsync(TerminalShipIntro.ShipScene);
            yield return null;
            var player = SurfacePlayer();
            HoldPlayer(player);
            var consoles = Object.FindObjectsByType(GameplayType("ShipInstrumentStation"), FindObjectsSortMode.None).Cast<Component>().ToArray();
            var center = new Vector2(Screen.width * .5f, Screen.height * .5f);
            foreach (var feed in new[] { "NavRenderTexture", "WaveformRenderTexture", "CompScannerTexture" })
            {
                var console = consoles.Single(c => c.GetComponent<Renderer>().sharedMaterial.name == feed);
                InputSystem.QueueStateEvent(mouse, new MouseState { position = center });
                yield return null;
                Call(console, "Interact", player.gameObject);
                yield return new WaitForSecondsRealtime(.9f);
                Assert.That(TerminalToolInput.CurrentTool, Is.SameAs(console));
                Object.Destroy(CaptureGameplay("Seated-" + feed));
                if (feed == "WaveformRenderTexture")
                {
                    var tuner = (Component)Object.FindFirstObjectByType(GameplayType("SineUpdater"));
                    var key = (Component)ReadMember(tuner,"magUpButton");
                    var point = (Vector2)Camera.main.WorldToScreenPoint(key.GetComponent<Collider>().bounds.center);
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = point }.WithButton(MouseButton.Left));
                    yield return null; yield return null;
                    var lit = CaptureGameplay("Waveform-pressed");
                    Call(key, "SetConsoleLampPower", false);
                    var unlit = CaptureGameplay(null);
                    int litPixels = 0;
                    for (int y = 160; y < 365; y += 2)
                        for (int x = 600; x < 1250; x += 2)
                            if (lit.GetPixel(x,y).grayscale - unlit.GetPixel(x,y).grayscale > .025f)
                                litPixels++;
                    Call(key, "SetConsoleLampPower", true);
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = point });
                    yield return null; yield return null;
                    Object.Destroy(lit);
                    Object.Destroy(unlit);
                    Assert.That(litPixels, Is.GreaterThan(25), "The casing light must be visible in the rendered player view.");
                }
                if (feed == "NavRenderTexture")
                {
                    var nav = (Component)Object.FindFirstObjectByType(GameplayType("NavScreen"));
                    var key = (Component)ReadMember(nav,"leftButton");
                    var collider = key.GetComponent<Collider>();
                    var print = key.GetComponentInChildren<TMPro.TMP_Text>();
                    Assert.That(print.font, Is.SameAs(TerminalUIAssets.Current.font));
                    Assert.That(print.fontSharedMaterial.mainTexture, Is.SameAs(print.font.atlasTexture));
                    Assert.That(print.fontSharedMaterial.GetTexture("_FaceTex"), Is.SameAs(Resources.Load<Texture2D>("ConsolePrintedInk")));
                    Assert.That(print.fontSharedMaterial.IsKeywordEnabled("UNDERLAY_ON"), Is.False);
                    var surface = new MaterialPropertyBlock();
                    key.GetComponent<Renderer>().GetPropertyBlock(surface);
                    Assert.That(surface.GetTexture("_BaseMap"), Is.Not.Null);
                    Assert.That(surface.GetTexture("_EmissionMap"), Is.SameAs(Resources.Load<Texture2D>("ConsoleKeySeam")));
                    Assert.That(surface.GetColor("_EmissionColor").maxColorComponent, Is.Zero);
                    var previousBounds = collider.bounds;
                    var point = (Vector2)Camera.main.WorldToScreenPoint(collider.bounds.center);
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = point }.WithButton(MouseButton.Left));
                    yield return null; yield return null;
                    Assert.That(ReadMember(key,"activated"), Is.True);
                    key.GetComponent<Renderer>().GetPropertyBlock(surface);
                    Assert.That(surface.GetColor("_EmissionColor").maxColorComponent, Is.Positive);
                    Assert.That(collider.bounds, Is.EqualTo(previousBounds));
                    Object.Destroy(CaptureGameplay("Seated-steering"));
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = point });
                    yield return null; yield return null;
                    Assert.That(ReadMember(key,"activated"), Is.False);
                    key.GetComponent<Renderer>().GetPropertyBlock(surface);
                    Assert.That(surface.GetColor("_EmissionColor").maxColorComponent, Is.Zero);
                }
                Assert.That(TerminalToolInput.TryExitOnEscape(), Is.True);
                yield return new WaitForSecondsRealtime(.7f);
            }
        }
    }
}