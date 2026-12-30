#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Unity.Collections;
using UnityEditor;
using UnityEditor.Media;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SilentSuns.Menu.Tests
{
    public partial class TerminalMenuTests
    {
        [UnityTest, Category("Recording")]
        public IEnumerator FilmCabinBreaker()
        {
            string folder = System.Environment.GetEnvironmentVariable("R04_REVIEW");
            if (string.IsNullOrEmpty(folder)) Assert.Ignore("Set R04_REVIEW to a local output directory.");
            yield return SceneManager.LoadSceneAsync(TerminalShipIntro.ShipScene);
            yield return null;
            yield return null;
            var player = SurfacePlayer();
            var camera = Camera.main;
            var body = player.GetComponent<Rigidbody>();
            var display = Object.FindAnyObjectByType<MasterComputerDisplay>();
            var fixture = (Light)ReadMember(Object.FindAnyObjectByType(GameplayType("BreakerStation")),"cabinLight");
            var station = (Component)Object.FindAnyObjectByType(GameplayType("BreakerStation"));
            Assert.IsNotNull(ReadMember(station,"trip"));
            var r = TerminalGameSession.Manager.Resources;
            var parts = r.ShipParts;
            var initial = r.HullPips;
            var nav=(Component)Object.FindAnyObjectByType(GameplayType("NavScreen"));
            var start=new Vector3(.78f,display.Screen.bounds.center.y, .15f);
            body.position=start;
            body.rotation=Quaternion.LookRotation(display.Screen.bounds.center-start);
            body.linearVelocity=Vector3.zero;
            player.transform.SetPositionAndRotation(start,body.rotation);
            camera.transform.localRotation = Quaternion.identity;
            Physics.SyncTransforms();
            display.UI.ConfigureStartup(null,0);
            yield return null;
            TerminalGameSession.Events.SendMessage("RecordPlay",Resources.Load<GameEventDefinition>("DerelictShip"));
            var flags=System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var chance=typeof(ResourceManager).GetField("breakerChance",flags);
            var leak=typeof(ResourceManager).GetField("transitLeakChance",flags);
            object oldTrip=chance.GetValue(r),oldLeak=leak.GetValue(r);
            var oldRate = Time.captureFramerate;
            const int fps = 20, width = 1280, height = 720;
            Time.captureFramerate = fps;
            var target = new RenderTexture(width, height, 24);
            target.Create();
            var pixels = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var video = new VideoTrackAttributes { frameRate = new MediaRational(fps), width = width, height = height,
                includeAlpha = false, bitRateMode = VideoBitrateMode.High };
            bool sound = AudioSettings.outputSampleRate > 0 && AudioRenderer.Start();
            var audio = new AudioTrackAttributes { sampleRate = new MediaRational(AudioSettings.outputSampleRate), channelCount = 2, language = "" };
            var destPath = Path.Combine(folder, "test.mp4");
            using var encoder = sound ? new MediaEncoder(destPath, video, audio) : new MediaEncoder(destPath, video);
            int frames = 0;
            Vector2 center = new Vector2(Screen.width, Screen.height) * .5f;
            Vector2 pointer = center;
            bool pressed = false;

            void Point(Vector2 position, bool left = false, bool right = false)
            {
                var state = new MouseState { position = position, delta = position - pointer };
                if (left) state = state.WithButton(MouseButton.Left);
                if (right) state = state.WithButton(MouseButton.Right);
                InputSystem.QueueStateEvent(mouse, state);
                pointer = position;
                pressed = left;
            }

            void Record()
            {
                var overlays = Object.FindObjectsByType<Canvas>()
                    .Where(c => c.enabled && c.renderMode == RenderMode.ScreenSpaceOverlay).ToArray();
                var oldAspect = camera.aspect;
                var oldTarget = camera.targetTexture;
                var active = RenderTexture.active;
                try
                {
                    camera.aspect = 16f / 9f;
                    camera.targetTexture = target;
                    foreach (var canvas in overlays)
                    {
                        canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera;
                        canvas.planeDistance = camera.nearClipPlane + .05f;
                    }
                    Canvas.ForceUpdateCanvases();
                    foreach (var feed in Object.FindObjectsByType<Camera>())
                        if (feed != camera && feed.enabled && feed.targetTexture)
                            RenderPipeline.SubmitRenderRequest(feed, new UniversalRenderPipeline.SingleCameraRequest { destination = feed.targetTexture });
                    RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                    RenderTexture.active = target;
                    pixels.ReadPixels(new Rect(0,0,width,height),0,0,false);
                    // Hardware cursors are absent from render textures. Show the actual input coordinates.
                    if (TerminalToolInput.CurrentTool)
                    {
                        int x = Mathf.RoundToInt(width*(.5f+(pointer.x/Screen.width-.5f)*oldAspect/(16f/9f)));
                        int y = Mathf.RoundToInt(pointer.y * height / Screen.height);
                        for (int row = 0; row < 16; row++)
                            for (int col = 0; col <= row/2; col++)
                                if (x+col >= 0 && x+col < width && y-row >= 0 && y-row < height)
                                    pixels.SetPixel(x+col,y-row, col == 0 || col == row/2 || row == 15 ? Color.black : pressed ? Color.cyan : Color.white);
                    }
                    pixels.Apply(false);
                    Assert.That(encoder.AddFrame(pixels), Is.True);
                    if(sound)
                    {
                        using var samples = new NativeArray<float>(AudioRenderer.GetSampleCountForCaptureFrame()*2,Allocator.Temp);
                        Assert.IsTrue(AudioRenderer.Render(samples) && encoder.AddSamples(samples));
                    }
                    frames++;
                }
                finally
                {
                    camera.targetTexture = oldTarget; camera.aspect = oldAspect; RenderTexture.active = active;
                    foreach (var canvas in overlays) canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                }
            }
            IEnumerator Show(int count) { for (int i=0;i<count;i++) { yield return null; Record(); } }

            var service = r.Breaker;
            float sens=(float)ReadMember(player,"mouseSens")*GamePreferences.MouseSensitivity;
            IEnumerator Turn(float angle,int steps)
            {
                float from = body.rotation.eulerAngles.y;
                for(int j=1;j<=steps+8;j++)
                {
                    float desired = Mathf.SmoothStep(from,angle,j/(float)steps);
                    float delta = Mathf.DeltaAngle(player.transform.eulerAngles.y,desired);
                    InputSystem.QueueStateEvent(mouse,new MouseState{position=center,delta=Vector2.right*(delta*.4f/(.05f*sens))});
                    yield return Show(1);
                }
                yield return Show(3);
                Debug.Log($"BREAKER turn {camera.transform.eulerAngles:F2} desired {angle} sens {sens}");
            }
            IEnumerator Tap(int k,int wait=13)
            {
                var target=(Vector3)Call(station,"Target",k);
                Vector2 dest=camera.WorldToScreenPoint(target);
                Vector2 origin=pointer;
                int count=Mathf.Clamp(Mathf.RoundToInt(Vector2.Distance(dest,origin)/Screen.width*26),7,13);
                for(int i=1;i<=count;i++)
                {
                    Point(Vector2.Lerp(origin,dest,Mathf.SmoothStep(0,1,i/(float)count)));
                    yield return Show(1);
                }
                Debug.Log($"BREAKER {k} {service.State} {dest} {frames}");
                var before=service.State;
                Point(dest,true);yield return Show(2);Point(dest);yield return Show(wait);
                var hands=ReadMember(station,"hands");
                for(int n=0;n<50 && (bool)ReadMember(hands,"Busy");n++) yield return Show(1);
                Assert.AreNotEqual(before,service.State,service.Hint);
            }
            IEnumerator Leave()
            {
                Point(pointer,false,true);yield return Show(2);Point(pointer);
                for(int j=0;j<160 && TerminalToolInput.BlocksInput;j++) yield return Show(1);
                yield return Show(3);
                Assert.IsFalse(TerminalToolInput.BlocksInput);
            }
            IEnumerator Walk(float x,float z,int limit)
            {
                for(int i=0;i<limit;i++)
                {
                    var d=body.transform.InverseTransformVector(new Vector3(x-body.position.x,0,z-body.position.z));
                    var speed=body.transform.InverseTransformVector(body.linearVelocity);
                    if(d.magnitude<.1f && speed.magnitude<.33f)break;
                    var targetSpeed=Vector3.ClampMagnitude(d*2.6f,3f);
                    var keys=new List<Key>();
                    if(speed.z<targetSpeed.z-.24f)keys.Add(Key.W);
                    else if(speed.z>targetSpeed.z+.24f)keys.Add(Key.S);
                    if(speed.x<targetSpeed.x-.24f)keys.Add(Key.D);
                    else if(speed.x>targetSpeed.x+.24f)keys.Add(Key.A);
                    InputSystem.QueueStateEvent(keyboard,new KeyboardState(keys.ToArray()));
                    yield return Show(1);
                }
                InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                yield return Show(3);
                Debug.Log($"BREAKER walk {frames} {body.position:F2} to {x},{z}");
                Assert.Less(Vector2.Distance(new Vector2(body.position.x,body.position.z),new Vector2(x,z)),.36f);
            }
            try
            {
                Point(center);
                Assert.IsFalse((bool)ReadMember(station,"NeedsService"));
                chance.SetValue(r,1f);leak.SetValue(r,0f);
                var marker=(Transform)ReadMember(nav,"shipPos");
                var aim=(Transform)ReadMember(nav,"reticleCenter");
                marker.position=new Vector3(aim.position.x-1.35f,aim.position.y,marker.position.z);
                var go=ReadMember(nav,"startButton");
                Call(go,"Interact",player.gameObject);yield return Show(2);Call(go,"StopInteract");
                for(int i=0;i<90 && !service.Fault;i++)yield return Show(1);
                Assert.IsTrue(service.Fault);
                Debug.Log($"BREAKER trip {frames} {service.Name} {camera.transform.eulerAngles:F2}");
                yield return Show(58);
                Assert.IsTrue(display.UI.StandbyWarning);
                var arrival=camera.transform.rotation;
                Point(center,true);yield return Show(2);Point(center);yield return Show(3);
                Assert.IsTrue(display.UI.InUse);
                for(int i=0;i<580 && !display.UI.Ready;i++) yield return Show(1);
                Assert.IsTrue(display.UI.Ready);
                Assert.IsTrue(display.UI.GetComponentsInChildren<TMPro.TMP_Text>().Any(t=>t.text.Contains("AFT HALL")));
                Debug.Log($"BREAKER diagnosis {frames}");
                yield return Show(72);
                var focused=camera.transform.rotation;
                var eye=camera.transform.position;
                yield return Leave();
                Debug.Log($"BREAKER exit {frames} {body.position:F2} rot {camera.transform.eulerAngles:F2} focused {focused.eulerAngles:F2} entry {arrival.eulerAngles:F2}");
                Assert.Less(Quaternion.Angle(camera.transform.rotation,focused),2);
                Assert.Greater(Quaternion.Angle(arrival,focused),8);
                Assert.Greater(Vector3.Distance(eye,camera.transform.position),.25f);
                yield return Show(18);
                yield return Turn(180,21);
                yield return Walk(.04f,station.transform.position.z,245);
                yield return Turn(270,21);
                var ray=new Ray(camera.transform.position,camera.transform.forward);
                TerminalToolInput.TryGetPhysicalHit(camera,ray,5,out var hit);
                Debug.Log($"BREAKER cabinet {frames} hit {hit.collider} {hit.point:F2}");
                Assert.AreEqual(station.gameObject,hit.collider.gameObject);
                yield return Show(18);
                Point(center,true);yield return Show(2);Point(center);yield return Show(44);
                Assert.That(TerminalToolInput.CurrentTool,Is.SameAs(station));
                yield return Tap(0);
                Assert.IsFalse(fixture.enabled);
                yield return Tap(service.Circuit+1);
                yield return Tap(service.Rating==5?4:5);
                yield return Tap(service.Circuit+1);
                yield return Tap(0,26);
                Assert.IsFalse(service.Fault);
                yield return Show(50);
                Assert.IsFalse(TerminalToolInput.BlocksInput);
                Assert.IsFalse(display.UI.StandbyWarning);
                Assert.IsTrue(fixture.enabled);
                Assert.IsFalse((bool)ReadMember(station,"NeedsService"));
                Assert.AreEqual(parts,r.ShipParts);
                Assert.AreEqual(initial,r.HullPips);
                Debug.Log($"BREAKER done {frames} {body.position:F2}");
            }
            finally
            {
                chance.SetValue(r,oldTrip);leak.SetValue(r,oldLeak);
                TerminalToolInput.CloseActive();
                if(sound) AudioRenderer.Stop();
                Time.captureFramerate=oldRate;
                target.Release();Object.Destroy(target);Object.Destroy(pixels);
            }
        }
    }
}
#endif
