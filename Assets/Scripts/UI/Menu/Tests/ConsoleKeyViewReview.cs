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
        private static IEnumerator WaitForControl(Component key, string field = "activated")
        {
            float deadline = Time.realtimeSinceStartup + 3f;
            while (!(bool)ReadMember(key, field) && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(ReadMember(key, field), Is.True, key.name + " never reached contact");
        }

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
            Assert.That(ReadMember(key, "activated"), Is.False, "The cold tap fired before the reach.");
            yield return WaitForControl(key);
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
        public IEnumerator WalkUpReachKeepsWristAlignedAndRestoresCamera()
        {
            yield return SceneManager.LoadSceneAsync(TerminalShipIntro.ShipScene);
            yield return null;
            var player = SurfacePlayer();
            HoldPlayer(player);
            ((Behaviour)player).enabled = false;
            var key = (Component)ReadMember(ScreenPart("Lander"), "landerButton");
            var label = key.GetComponentInChildren<TMPro.TMP_Text>().transform;
            var center = key.GetComponent<Renderer>().bounds.center;
            var inward = label.forward;
            if (Vector3.Dot(inward, center - label.position) < 0) inward = -inward;
            var face = Quaternion.LookRotation(inward, label.up);
            var camera = Camera.main;
            var eye = camera.transform;
            float near = camera.nearClipPlane;
            foreach (var offset in new[] {
                new Vector3(-.38f,.13f,-.39f), new Vector3(.38f,.15f,-.34f),
                new Vector3(.025f,.23f,-.26f), new Vector3(.15f,.04f,-1.52f),
                new Vector3(-.16f,-.25f,-.51f), new Vector3(0,0,-.24f) })
            {
                var from = center + face * offset;
                eye.SetPositionAndRotation(from, Quaternion.LookRotation(center - from, label.up));
                yield return new WaitForSeconds(.48f);
                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
                yield return null;
                yield return null;
                yield return WaitForControl(key);
                var rig = eye.Find("Control reach");
                Assert.That(rig && rig.gameObject.activeInHierarchy, Is.True);
                var wrist = rig.GetComponentsInChildren<Transform>().Single(t => t.name == "hand_R");
                var elbow = wrist.parent;
                var fore = wrist.position - elbow.position;
                var palm = wrist.Find("middle_01_R").position - wrist.position;
                Assert.That(Vector3.Angle(fore, palm), Is.LessThan(20f), offset.ToString());
                Assert.That(Vector3.Angle(elbow.position - elbow.parent.position, fore), Is.LessThan(125f));
                Assert.That(camera.WorldToViewportPoint(wrist.position).z, Is.GreaterThan(camera.nearClipPlane));
                InputSystem.QueueStateEvent(mouse, new MouseState());
                eye.rotation *= Quaternion.Euler(0, 85, 0);
                yield return new WaitForSeconds(.42f);
                Assert.That(camera.nearClipPlane, Is.EqualTo(near).Within(.0001f));
            }
        }

        [UnityTest]
        public IEnumerator ExitCancelsPendingDialTurn()
        {
            yield return OpenMaster();
            var selector = master.GetComponentInChildren(GameplayType("MasterComputerSelector"));
            Vector2 point = Camera.main.WorldToScreenPoint(selector.GetComponent<Collider>().bounds.center);
            int previousRate = Time.captureFramerate;
            try
            {
                Time.captureFramerate = 30;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = point }.WithButton(MouseButton.Left));
                yield return null;
                yield return null;
                Assert.That((int)ReadMember(station, "queuedTurns"), Is.EqualTo(1));
                InputSystem.QueueStateEvent(mouse, new MouseState { position = point }.WithButton(MouseButton.Right));
                for (int i = 0; i < 12; i++) yield return null;
                Assert.IsFalse(master.UI.InUse);
                Assert.That((int)ReadMember(station, "queuedTurns"), Is.Zero);
                Assert.That(master.UI.Page, Is.EqualTo(MasterComputerUI.ScreenPage.Status));
            }
            finally { Time.captureFramerate = previousRate; }
        }

        [UnityTest]
        public IEnumerator QuickDialTapsTurnOneStopAtATime()
        {
            yield return OpenMaster();
            var selector = master.GetComponentInChildren(GameplayType("MasterComputerSelector"));
            Vector2 point = Camera.main.WorldToScreenPoint(selector.GetComponent<Collider>().bounds.center);
            int previousRate = Time.captureFramerate;
            try
            {
                Time.captureFramerate = 30;
                for (int i = 0; i < 2; i++)
                {
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = point }.WithButton(MouseButton.Left));
                    yield return null;
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = point });
                    yield return null;
                }
                Assert.That(master.UI.Page, Is.EqualTo(MasterComputerUI.ScreenPage.Status));
                int logsFrames = 0;
                for (int i = 0; i < 45; i++)
                {
                    yield return null;
                    if (master.UI.Page == MasterComputerUI.ScreenPage.Logs) logsFrames++;
                }
                Assert.That(logsFrames, Is.GreaterThan(5));
                Assert.That(master.UI.Page, Is.EqualTo(MasterComputerUI.ScreenPage.Tools));
            }
            finally { Time.captureFramerate = previousRate; }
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
            var blade = (Transform)ReadMember(ReadMember(selector, "rotarySwitch"), "dial");
            var start = blade.localRotation;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = point }.WithButton(MouseButton.Left));
            yield return null; yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = point });
            yield return null;
            Assert.That(master.UI.Page, Is.EqualTo(MasterComputerUI.ScreenPage.Status),
                "The display changed while the hand was still reaching.");
            var rig = camera.transform.Find("Control reach");
            Assert.IsNotNull(rig);
            var hand = rig.GetComponentsInChildren<Transform>(true).Single(t => t.name == "hand_R");
            var finger = hand.Find("index_01_R/index_02_R/index_03_R");
            var thumb = hand.Find("thumb_01_R/thumb_02_R/thumb_03_R");
            var middle = hand.Find("middle_01_R");
            float closest = 180;
            var eye = camera.transform;
            for (float elapsed = 0; elapsed < 1.4f && rig.gameObject.activeSelf; elapsed += Time.deltaTime)
            {
                var pinch = (finger.position + thumb.position) * .5f;
                closest = Mathf.Min(closest, Vector3.Angle(pinch - eye.position, blade.position - eye.position));
                if (Quaternion.Angle(start, blade.localRotation) < .1f)
                    Assert.That(master.UI.Page, Is.EqualTo(MasterComputerUI.ScreenPage.Status));
                else
                {
                    Assert.That(closest, Is.LessThan(3f), "The dial moved before contact.");
                    Assert.That(master.UI.Page, Is.EqualTo(MasterComputerUI.ScreenPage.Logs));
                }
                Assert.That(Vector3.Angle(hand.position - hand.parent.position, middle.position - hand.position),
                    Is.LessThan(20f));
                yield return null;
            }
            Assert.That(master.UI.Page, Is.EqualTo(MasterComputerUI.ScreenPage.Logs));
            Assert.That(closest, Is.LessThan(3f), "The pinch missed the dial in the terminal view.");
            Assert.IsFalse(rig.gameObject.activeSelf, "The glove should clear the number after turning.");
        }


        [UnityTest]
        public IEnumerator DistantDialMovesPlayerOnlyOnRequestAndKeepsSleeveLength()
        {
            yield return SceneManager.LoadSceneAsync(TerminalShipIntro.ShipScene);
            yield return null;
            yield return null;
            var player = SurfacePlayer();
            var body = player.GetComponent<Rigidbody>();
            var eye = Camera.main.transform;
            var control = Object.FindObjectsByType(GameplayType("RotarySwitch"), FindObjectsSortMode.None)
                .Cast<Component>().Where(c => c.CompareTag("Interactable") && c.GetComponent<Collider>())
                .OrderBy(c => c.transform.position.z).Last();
            var dial = (Transform)ReadMember(control, "dial");
            var initial = ReadMember(control, "currentState");
            var center = control.GetComponent<Collider>().bounds.center;
            var from = center + new Vector3(1.55f,.31f,.16f);
            var heading = Quaternion.LookRotation(center - from);
            var offset = player.transform.InverseTransformPoint(eye.position);
            int saved = Time.captureFramerate;
            GameObject obstacle = null;
            try
            {
                Time.captureFramerate = 30;
                body.isKinematic = true;
                player.transform.SetPositionAndRotation(from - heading * offset, heading);
                eye.SetLocalPositionAndRotation(offset,Quaternion.identity);
                Physics.SyncTransforms();
                body.isKinematic = false;
                body.linearVelocity = body.angularVelocity = Vector3.zero;
                for(int i=0;i<10;i++) yield return null;
                Assert.Less(Vector3.Distance(from,eye.position),.03f, "Aiming moved the player");

                // Block the capsule while leaving the reticle ray clear.
                obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube);
                obstacle.transform.localScale = new Vector3(.15f,1,.15f);
                obstacle.transform.SetPositionAndRotation(from+eye.forward*.69f+eye.right*.23f,heading);
                Physics.SyncTransforms();
                InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(MouseButton.Left));
                yield return null;
                InputSystem.QueueStateEvent(mouse,new MouseState());
                for(int i=0;i<39;i++) yield return null;
                Assert.Greater(Vector3.Distance(eye.position,center),1.1f);
                Assert.AreEqual(initial, ReadMember(control,"currentState"), "Reached through an obstacle");
                Object.Destroy(obstacle);
                yield return null;

                InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(MouseButton.Left));
                yield return null;
                InputSystem.QueueStateEvent(mouse,new MouseState());
                for(int i=0;i<4;i++) yield return null;
                player.transform.rotation = heading * Quaternion.Euler(0,85,0);
                yield return null;
                yield return null;
                var stopped = body.position;
                for(int i=0;i<15;i++) yield return null;
                Assert.Less(Vector3.Distance(stopped,body.position),.02f);
                Assert.AreEqual(initial, ReadMember(control,"currentState"), "Looking away left a queued turn");

                player.transform.rotation = heading;
                yield return null;
                InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(MouseButton.Left));
                yield return null;
                InputSystem.QueueStateEvent(mouse,new MouseState());
                float shortest = float.MaxValue, longest = 0;
                int samples = 0;
                for(int i=0;i<55;i++)
                {
                    yield return null;
                    var rig = eye.Find("Control reach");
                    if (!rig || !rig.gameObject.activeInHierarchy) continue;
                    // The reach root is created in Update. The skinned arm becomes
                    // visible in LateUpdate, after this coroutine first sees the root.
                    var elbow = rig.GetComponentsInChildren<Transform>(true).Single(t => t.name == "forearm_R");
                    if (!elbow.gameObject.activeInHierarchy) continue;
                    samples++;
                    float length = Vector3.Distance(elbow.position,elbow.parent.position);
                    shortest = Mathf.Min(shortest,length);
                    longest = Mathf.Max(longest,length);
                    Assert.Less(Vector3.Distance(eye.position,dial.position),.85f);
                }
                Assert.Greater(samples,15);
                Assert.Greater(longest,.1f);
                Assert.Less(longest-shortest,.001f);
                Assert.AreNotEqual(initial,ReadMember(control,"currentState"));
                Assert.Less(Vector3.Distance(eye.position,dial.position),.8f);
            }
            finally
            {
                Time.captureFramerate = saved;
                if(obstacle) Object.Destroy(obstacle);
                InputSystem.QueueStateEvent(mouse,new MouseState());
            }
        }

        [UnityTest]
        public IEnumerator WalkUpSwitchesWaitForTheGrip()
        {
            yield return SceneManager.LoadSceneAsync(TerminalShipIntro.ShipScene);
            yield return null;
            var player = SurfacePlayer();
            HoldPlayer(player);
            ((Behaviour)player).enabled = false;
            var eye = Camera.main.transform;
            int saved = Time.captureFramerate;
            try
            {
                Time.captureFramerate = 30;
                foreach (var type in new[] { "FlipSwitch", "FlipSwitch2", "RotarySwitch" })
                {
                    var controls = Object.FindObjectsByType(GameplayType(type), FindObjectsSortMode.None)
                        .Cast<Component>().Where(c => c.CompareTag("Interactable") && c.GetComponent<Collider>()).ToArray();
                    Assert.IsNotEmpty(controls, type);
                    foreach (var control in controls)
                    {
                        bool rotary = type == "RotarySwitch";
                        string field = rotary ? "currentState" : "isOn";
                        var initial = ReadMember(control, field);
                        var center = control.GetComponent<Collider>().bounds.center;
                        var from = center + new Vector3(.72f, rotary ? .45f : .12f, 0);
                        eye.SetPositionAndRotation(from, Quaternion.LookRotation(center - from));
                        Physics.SyncTransforms();
                        InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
                        yield return null;
                        InputSystem.QueueStateEvent(mouse, new MouseState());
                        yield return null;
                        Assert.That(ReadMember(control, field), Is.EqualTo(initial), control.name + " moved before contact");
                        for (int i = 0; i < 14 && Equals(initial, ReadMember(control, field)); i++) yield return null;
                        Assert.That(ReadMember(control, field), Is.Not.EqualTo(initial), control.name + " missed the tap");
                        eye.rotation *= Quaternion.Euler(0, 110, 0);
                        yield return null;
                        yield return null;
                    }
                }
            }
            finally { Time.captureFramerate = saved; }
        }

        [UnityTest]
        public IEnumerator BridgeTapsWaitForContactAndCancelOnExit()
        {
            yield return SceneManager.LoadSceneAsync(TerminalShipIntro.ShipScene);
            yield return null;
            var player = SurfacePlayer();
            HoldPlayer(player);
            var nav = ScreenPart("NavScreen");
            var right = (Component)ReadMember(nav, "rightButton");
            var left = (Component)ReadMember(nav, "leftButton");
            var panel = (Component)ReadMember(right, "FocusStation");
            var hits = new System.Collections.Generic.List<Component>();
            foreach (var key in new[] { right, left })
                ((UnityEngine.Events.UnityEvent)ReadMember(key, "onInteracted")).AddListener(() => hits.Add(key));
            Call(panel, "Interact", player.gameObject);
            yield return new WaitForSecondsRealtime(.85f);
            int saved = Time.captureFramerate;
            try
            {
                Time.captureFramerate = 60;
                IEnumerator Tap(Component key)
                {
                    Vector2 point = Camera.main.WorldToScreenPoint(key.GetComponent<Collider>().bounds.center);
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = point }.WithButton(MouseButton.Left));
                    yield return null;
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = point });
                    yield return null;
                }
                yield return Tap(right);
                Assert.That(hits, Is.Empty);
                yield return Tap(left);
                for (int i = 0; i < 60 && hits.Count < 2; i++) yield return null;
                CollectionAssert.AreEqual(new[] { right, left }, hits);
                yield return null;
                Assert.That(ReadMember(left, "activated"), Is.False);
                yield return Tap(right);
                TerminalToolInput.CloseActive();
                yield return new WaitForSeconds(.35f);
                Assert.That(hits.Count, Is.EqualTo(2), "Leaving the screen must cancel the last tap.");
                Assert.That(ReadMember(right, "pressed"), Is.False);
            }
            finally { Time.captureFramerate = saved; }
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
                        Assert.That(ReadMember(key, "pressed"), Is.False, label + " fired before contact");
                        InputSystem.QueueStateEvent(mouse, new MouseState { position = pixel });
                        yield return WaitForControl(key, "pressed");
                        Assert.That(ReadMember(station, "pressed"), Is.SameAs(key), label + " pressed a different key");
                        yield return null; yield return null;
                        Assert.That(ReadMember(key, "pressed"), Is.False, label + " release");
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
                if (captureRight)
                {
                    var body = (Renderer)ReadMember(player, "playerBodyRenderer");
                    bool hiddenInView = false;
                    void CheckView(UnityEngine.Rendering.ScriptableRenderContext context, Camera view)
                    {
                        if (view == camera) hiddenInView = body.forceRenderingOff;
                    }
                    UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += CheckView;
                    try { Object.Destroy(CaptureGameplay("right-arrow-hover")); }
                    finally { UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= CheckView; }
                    Assert.That(hiddenInView, Is.True, "Body must not obscure the navigation keys");
                    Assert.That(body.forceRenderingOff, Is.False, "Body must be restored for other cameras");
                }
                var start = reticle.position;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = pixel }.WithButton(MouseButton.Left));
                yield return null; yield return null;
                yield return WaitForControl(key);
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
                    yield return WaitForControl(key, "pressed");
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
                    yield return WaitForControl(key);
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