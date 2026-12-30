using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.LowLevel;
using UnityEngine.PlayerLoop;
using UnityEngine.TestTools;

namespace SilentSuns.Menu.Tests
{
    public partial class TerminalMenuTests
    {
        // Manual renders in LateUpdate see the current receiver but last frame's
        // skin deformation. Wait for the same skinning pass as the game camera.
        private sealed class AfterSkinCapture : System.IDisposable
        {
            private readonly System.Func<string, Texture2D> capture;
            private System.Action next;
            private System.Exception error;

            public AfterSkinCapture(System.Func<string, Texture2D> capture)
            {
                this.capture = capture;
                var loop = PlayerLoop.GetCurrentPlayerLoop();
                int phase = System.Array.FindIndex(loop.subSystemList, s => s.type == typeof(PostLateUpdate));
                Assert.GreaterOrEqual(phase, 0);
                var passes = loop.subSystemList[phase].subSystemList.ToList();
                int skin = passes.FindIndex(s => s.type == typeof(PostLateUpdate.UpdateAllSkinnedMeshes));
                Assert.GreaterOrEqual(skin, 0, "The walkthrough requires the skinned mesh pass.");
                passes.Insert(skin + 1, new PlayerLoopSystem { type = typeof(AfterSkinCapture), updateDelegate = Run });
                loop.subSystemList[phase].subSystemList = passes.ToArray();
                PlayerLoop.SetPlayerLoop(loop);
            }

            public void Queue(string still, string folder, int frame, System.Action verify = null)
            {
                next = () =>
                {
                    verify?.Invoke();
                    if (still == null && string.IsNullOrWhiteSpace(folder)) return;
                    var image = capture(still);
                    try
                    {
                        if (!string.IsNullOrWhiteSpace(folder))
                            File.WriteAllBytes(Path.Combine(folder, $"frame-{frame:D4}.jpg"), image.EncodeToJPG(97));
                    }
                    finally { Object.Destroy(image); }
                };
            }

            private void Run()
            {
                var action = next;
                next = null;
                try { action?.Invoke(); }
                catch (System.Exception failure) { error = failure; }
            }

            public void CheckFrame()
            {
                if (error != null) throw error;
                Assert.IsNull(next, "The post-skinning capture was skipped.");
            }

            public void Dispose()
            {
                next = null;
                // Keep any other loop changes made by Unity while the scene was running.
                var loop = PlayerLoop.GetCurrentPlayerLoop();
                int phase = System.Array.FindIndex(loop.subSystemList, s => s.type == typeof(PostLateUpdate));
                if (phase < 0) return;
                var passes = loop.subSystemList[phase].subSystemList;
                loop.subSystemList[phase].subSystemList = passes.Where(s => s.type != typeof(AfterSkinCapture)).ToArray();
                PlayerLoop.SetPlayerLoop(loop);
            }
        }

        [UnityTest, Category("Surface"), Category("Tracker")]
        public IEnumerator ReceiverWalkthrough()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                Assert.Ignore("The receiver walkthrough needs a graphics device.");
            yield return LoadSurface("AcidSprings");
            var player = SurfacePlayer();
            var body = player.GetComponent<Rigidbody>();
            var capsule = (CapsuleCollider)ReadMember(player, "playerCollider");
            var view = Camera.main;
            var map = SurfaceMap();
            var receiver = map.transform.Find("Field receiver");
            var screen = receiver.GetComponentInChildren<TubeGlass>(true);
            var panel = (GameObject)ReadMember(map, "trackerPanel");
            var oxygen = TerminalGameSession.Manager.Resources;
            var folder = System.Environment.GetEnvironmentVariable("SILENT_SUNS_RECEIVER_MOVIE");
            bool record = !string.IsNullOrWhiteSpace(folder);
            if (record) Directory.CreateDirectory(folder);

            // Start on the same stretch of dry sand as the boot walkthrough.
            var start = new Vector3(-145, 0, 114);
            var terrain = Terrain.activeTerrains.Single(t =>
                t.terrainData.bounds.Contains(t.transform.InverseTransformPoint(start)));
            start.y = terrain.transform.position.y + terrain.SampleHeight(start) +
                player.transform.position.y - capsule.bounds.min.y + .04f;
            float sensitivity = .05f * (float)ReadMember(player, "mouseSens") * GamePreferences.MouseSensitivity;

            void Look(int frame)
            {
                float Ease(int from, int to) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(from, to, frame));
                float yaw = 72 + 21 * Ease(0, 93) - 25 * Ease(171, 236) + 19 * Ease(251, 452);
                float pitch = 4 + 32 * Ease(8, 40) + 48 * Ease(229, 255)
                    - 48 * Ease(396, 423) - 32 * Ease(433, 459);
                float dx = Mathf.DeltaAngle(player.transform.eulerAngles.y, yaw);
                float dy = Mathf.DeltaAngle(view.transform.localEulerAngles.x, pitch);
                var delta = new Vector2(dx, GamePreferences.InvertLook ? dy : -dy) / sensitivity;
                InputSystem.QueueStateEvent(mouse, new MouseState { delta = delta });
            }

            void CheckMap()
            {
                Assert.IsTrue(receiver.gameObject.activeInHierarchy && screen.isActiveAndEnabled);
                Assert.IsTrue(ChartRoot(map).activeInHierarchy);
                Assert.IsFalse(TerminalToolInput.BlocksInput);
                foreach (var uv in new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right })
                {
                    var point = view.WorldToViewportPoint(screen.WorldPoint(uv));
                    Assert.Greater(point.z, view.nearClipPlane);
                    Assert.That(point.x, Is.InRange(.05f, .95f));
                    Assert.That(point.y, Is.InRange(.12f, .86f), $"Pitch {view.transform.localEulerAngles.x}, chart corner {uv} at {point}");
                }
            }

            int oldRate = Time.captureFramerate;
            float oldAspect = view.aspect;
            var recorder = new AfterSkinCapture(CaptureGameplay);
            try
            {
                Time.captureFramerate = 30;
                view.aspect = 16f / 9f;
                body.position = player.transform.position = start;
                Physics.SyncTransforms();
                body.isKinematic = false;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                for (int i = 0; i < 36; i++) { Look(0); yield return null; }
                oxygen.AddOxygen(oxygen.OxygenCapacity - oxygen.OxygenSeconds);
                oxygen.DrainOxygen(oxygen.OxygenCapacity * .32f);
                var bodyRig = player.transform.Find("SurveyBody");
                var nodes = bodyRig.GetComponentsInChildren<Transform>();
                var leftSocket = nodes.Single(t => t.name == "Rail_L");
                var rightSocket = nodes.Single(t => t.name == "Rail_R");
                var grip = receiver.Find("GlovedGrip");
                var second = receiver.Find("SupportGrip");
                var worstGap = 0f;
                var worstRotation = 0f;
                void CheckGrip(Transform hand, Transform rail)
                {
                    worstGap = Mathf.Max(worstGap, Vector3.Distance(hand.position, rail.position));
                    worstRotation = Mathf.Max(worstRotation, Quaternion.Angle(hand.rotation, rail.rotation));
                }
                Vector3 walkStart = body.position;
                for (int frame = 0; frame < 462; ++frame)
                {
                    // Inspect the chart in both hands, then stop to choose a destination.
                    switch (frame)
                    {
                        case 13:
                        case 162:
                            walkStart = body.position;
                            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                            break;
                        case 95:
                        case 105:
                        case 127:
                        case 157:
                        case 376:
                            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                            break;
                        case 103:
                            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.M));
                            break;
                        case 112:
                            EventSystem.current.SetSelectedGameObject(TrackerRow(panel, "Track Objective").gameObject);
                            break;
                        case 125:
                        case 155:
                            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Enter));
                            break;
                        case 136:
                            EventSystem.current.SetSelectedGameObject(TrackerRow(panel, "Choose category nearest").gameObject);
                            break;
                    }
                    if (frame == 82 || frame == 220)
                    {
                        Assert.Greater(Vector3.ProjectOnPlane(body.position - walkStart, Vector3.up).magnitude,
                            1f, "Walking with the map should cover ground before and after using the tracker.");
                    }
                    if (frame == 145)
                    {
                        Assert.IsTrue(panel.activeInHierarchy);
                        var support = receiver.Find("SupportGrip");
                        Assert.IsTrue(support.gameObject.activeInHierarchy);
                        var suit = player.transform.Find("SurveyBody");
                        var skins = suit.GetComponentsInChildren<SkinnedMeshRenderer>();
                        Assert.AreEqual(26, skins.Length);
                        foreach (var skin in skins)
                        {
                            Assert.IsTrue(skin.updateWhenOffscreen && skin.enabled && !skin.forceRenderingOff);
                            if (skin.name == "Right cuff")
                            {
                                float distance = Vector3.Distance(skin.bounds.center, support.position);
                                Assert.Less(distance, .08f, "Right cuff should sit on the wrist.");
                            }
                        }
                    }
                    if (frame == 172)
                    {
                        Assert.AreEqual("Objective", ReadMember(map, "SelectedTracker").ToString());
                    }
                    if (frame == 273)
                    {
                        Assert.Less(Mathf.Abs(Mathf.DeltaAngle(view.transform.localEulerAngles.x, 84)), 2f);
                        Assert.IsTrue(player.transform.Find("SurveyBody").gameObject.activeInHierarchy);
                    }

                    string still = frame switch
                    {
                        82 => "Receiver-walking",
                        119 => "Receiver-categories",
                        145 => "Receiver-tasks",
                        172 => "Receiver-readback",
                        220 => "Receiver-turning",
                        273 => "Receiver-boots",
                        321 => "Suit-stride",
                        394 => "Suit-standing",
                        _ => null
                    };
                    recorder.Queue(still, folder, frame, () =>
                    {
                        // The world-space receiver follows the walking camera in LateUpdate.
                        // Check the same pose the player sees, after both have moved.
                        if (frame == 82 || frame == 172 || frame == 220) CheckMap();
                        if (frame >= 45 && frame <= 225)
                        {
                            CheckGrip(leftSocket, grip);
                            CheckGrip(rightSocket, second);
                        }
                    });
                    Look(frame + 1);
                    yield return null;
                    recorder.CheckFrame();
                }
                Debug.Log($"Moving receiver wrist error: {worstGap*1000:F3} mm / {worstRotation:F3} degrees");
                Assert.Less(worstGap, .002f);
                Assert.Less(worstRotation, .25f);
            }
            finally
            {
                recorder.Dispose();
                TerminalToolInput.CloseActive();
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                InputSystem.QueueStateEvent(mouse, new MouseState());
                HoldPlayer(player);
                Time.captureFramerate = oldRate;
                view.aspect = oldAspect;
            }
        }
    }
}
