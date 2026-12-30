#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SilentSuns.Menu.Tests
{
    public class SurfaceMovementAudioTests
    {
        [UnityTest]
        public IEnumerator SuitTakesOneHitOnAHardLanding()
        {
            yield return SceneManager.LoadSceneAsync(TerminalShipIntro.ShipScene);
            yield return null;
            var body = Camera.main.GetComponentInParent<Rigidbody>();
            var mover = body.GetComponent("PlayerMovement");
            mover.GetType().GetMethod("SetGravity").Invoke(mover, new object[] { true });
            var health = body.GetComponent("PlayerHealth");
            var reading = health.GetType().GetField("health");
            float Health() => (float)reading.GetValue(health);
            var voice = body.GetComponents<AudioSource>().Single(a => a.clip && a.clip.name == "SuitImpactGrunt");
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = body.position + Vector3.up * 70;
            floor.transform.localScale = new Vector3(15, 1, 15);
            try
            {
                float start = Health();
                foreach (float height in new[] { 2.5f, 8f })
                {
                    body.position = floor.transform.position + Vector3.up * height;
                    body.linearVelocity = Vector3.zero;
                    Physics.SyncTransforms();
                    bool grunted = false;
                    float speed = 0;
                    for (int i = 0; i < 100; i++)
                    {
                        yield return new WaitForFixedUpdate();
                        speed = Mathf.Max(speed, -body.linearVelocity.y);
                        grunted |= voice.isPlaying;
                    }
                    if (height < 3) Assert.That(Health(), Is.EqualTo(start));
                    else
                    {
                        Assert.That(speed, Is.GreaterThan(10f));
                        Assert.That(Health(), Is.InRange(start - 35f, start - 3f));
                        Assert.That(grunted, Is.True);
                        float landed = Health();
                        yield return new WaitForSeconds(.3f);
                        Assert.That(Health(), Is.EqualTo(landed));
                    }
                }
            }
            finally { Object.Destroy(floor); }
        }

        [UnityTest]
        public IEnumerator MovementAudioFollowsGroundAndStopsInZeroGravity()
        {
            bool ignore = LogAssert.ignoreFailingMessages;
            var settings = InputSystem.settings;
            var background = settings.backgroundBehavior;
            var editorInput = settings.editorInputBehaviorInPlayMode;
            Keyboard keyboard = null;
            try
            {
                // The existing gameplay scenes contain missing scripts unrelated to movement.
                LogAssert.ignoreFailingMessages = true;
                settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                yield return SceneManager.LoadSceneAsync(TerminalShipIntro.ShipScene);
                yield return null;
                var ship = SceneManager.GetActiveScene();
                var player = Camera.main.GetComponentInParent<Rigidbody>();
                keyboard = InputSystem.AddDevice<Keyboard>();
                keyboard.MakeCurrent();
                yield return null;
                var mover = player.GetComponent("PlayerMovement");
                var gravity = mover.GetType().GetMethod("SetGravity");
                var voices = player.GetComponentsInChildren<AudioSource>().Where(a => a.name.StartsWith("Boot contact")).ToArray();
                var release = player.transform.Find("Boot release").GetComponent<AudioSource>();
                var landing = player.transform.Find("Boot landing").GetComponent<AudioSource>();
                Assert.That(voices.Length, Is.EqualTo(3));
                Vector3 testPosition = player.position + Vector3.up * 80;
                string[] scenes = { "Brian_Level_Design_Blockout", "IceScene", "AcidSprings", ship.name };
                string[] surfaces = { "Snow", "Ice", "Sand", "Deck" };
                for (int i = 0; i < scenes.Length; i++)
                {
                    Scene area = ship;
                    if (scenes[i] != ship.name)
                    {
                        yield return SceneManager.LoadSceneAsync(scenes[i], LoadSceneMode.Additive);
                        area = SceneManager.GetSceneByName(scenes[i]);
                        SceneManager.SetActiveScene(area);
                    }
                    if (i == 0 || i == 2)
                    {
                        var all = area.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Collider>(true));
                        var tagged = all.First(c => c.GetComponentsInParent<MonoBehaviour>(true)
                            .Any(m => m != null && m.GetType().Name == "FootstepSurface" &&
                                m.GetType().GetProperty("Material").GetValue(m).ToString() == "Metal"));
                        var boots = mover.GetComponent("PlayerSurfaceAudio");
                        var resolve = boots.GetType().GetMethod("StepsFor",
                            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                        var clips = (AudioClip[])resolve.Invoke(boots, new object[] { tagged });
                        Assert.That(clips.All(clip => clip.name.StartsWith("Deck")), Is.True, tagged.name);
                        if (i == 2)
                        {
                            var stone = all.First(c => c.GetComponentsInParent<MonoBehaviour>(true)
                                .Any(m => m != null && m.GetType().Name == "FootstepSurface" &&
                                    m.GetType().GetProperty("Material").GetValue(m).ToString() == "Stone"));
                            var stoneClips = (AudioClip[])resolve.Invoke(boots, new object[] { stone });
                            Assert.That(stoneClips.Length, Is.EqualTo(4));
                            Assert.That(stoneClips.All(clip => clip.name.StartsWith("Stone")), Is.True);
                        }
                    }
                    // Use a level floor in each actual scene so art placement cannot change the test.
                    var pad = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    SceneManager.MoveGameObjectToScene(pad, area);
                    pad.transform.position = testPosition;
                    pad.transform.localScale = new Vector3(200, 1, 200);
                    gravity.Invoke(mover, new object[] { false });
                    player.position = player.transform.position = pad.transform.position + Vector3.up * 2;
                    player.linearVelocity = Vector3.zero;
                    Physics.SyncTransforms();
                    gravity.Invoke(mover, new object[] { true });
                    yield return new WaitForSeconds(1);
                    keyboard.MakeCurrent();
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
                    float end = Time.realtimeSinceStartup + 2;
                    while (!release.isPlaying && Time.realtimeSinceStartup < end) yield return null;
                    Assert.That(release.clip?.name, Is.EqualTo(surfaces[i] + "Release"),
                        $"{scenes[i]} at {player.position}, floor {pad.transform.position}, gravity {player.useGravity}, " +
                        $"paused {TerminalPause.BlocksGameplayInput}, tool {TerminalToolInput.BlocksInput}");
                    Assert.That(release.isPlaying, Is.True);
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    end = Time.realtimeSinceStartup + 2;
                    while (!landing.isPlaying && Time.realtimeSinceStartup < end)
                    {
                        Assert.That(voices.Any(a => a.isPlaying), Is.False);
                        yield return null;
                    }
                    Assert.That(landing.isPlaying && landing.clip.name == surfaces[i] + "Landing", Is.True, scenes[i]);
                    foreach (var keys in new[] { new KeyboardState(Key.W), new KeyboardState(Key.W, Key.LeftShift) })
                    {
                        InputSystem.QueueStateEvent(keyboard, keys);
                        end = Time.realtimeSinceStartup + 5;
                        while (!voices.Any(a => a.isPlaying) && Time.realtimeSinceStartup < end) yield return null;
                        var voice = voices.FirstOrDefault(a => a.isPlaying);
                        Assert.That(voice, Is.Not.Null, scenes[i]);
                        Assert.That(voice.clip.name, Does.StartWith(surfaces[i]));
                        Assert.That(voice.pitch, Is.EqualTo(1));
                        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                        yield return new WaitForSeconds(1);
                    }
                    if (area != ship)
                    {
                        SceneManager.SetActiveScene(ship);
                        yield return SceneManager.UnloadSceneAsync(area);
                    }
                    else Object.Destroy(pad);
                }
                gravity.Invoke(mover, new object[] { false });
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                float until = Time.realtimeSinceStartup + 1.5f;
                while (Time.realtimeSinceStartup < until)
                {
                    Assert.That(voices.Any(a => a.isPlaying) || release.isPlaying || landing.isPlaying, Is.False);
                    yield return null;
                }
            }
            finally
            {
                if (keyboard != null) InputSystem.RemoveDevice(keyboard);
                settings.backgroundBehavior = background;
                settings.editorInputBehaviorInPlayMode = editorInput;
                LogAssert.ignoreFailingMessages = ignore;
            }
        }
    }
}
#endif
