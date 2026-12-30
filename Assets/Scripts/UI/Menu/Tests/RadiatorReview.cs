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
        [UnityTest]
        public IEnumerator R04ArrivalLeak()
        {
            yield return SceneManager.LoadSceneAsync(TerminalShipIntro.ShipScene);
            yield return null; yield return null;
            var nav = (Component)Object.FindAnyObjectByType(GameplayType("NavScreen"));
            var r = TerminalGameSession.Manager.Resources;
            TerminalGameSession.Events.SendMessage("RecordPlay",Resources.Load<GameEventDefinition>("DerelictShip"));
            var chance = typeof(ResourceManager).GetField("transitLeakChance",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
            object oldChance = chance.GetValue(r);
            try
            {
                chance.SetValue(r,1f);
                var go = ReadMember(nav,"startButton");
                var stop = ReadMember(nav,"stopButton");
                var marker = (Transform)ReadMember(nav,"shipPos");
                var target = (Transform)ReadMember(nav,"reticleCenter");
                marker.position = new Vector3(target.position.x-2,target.position.y,marker.position.z);
                Call(go,"Interact",Camera.main.gameObject); yield return null; yield return null;
                Call(go,"StopInteract");
                Call(stop,"Interact",Camera.main.gameObject); yield return null; yield return null;
                Call(stop,"StopInteract");
                Assert.IsFalse(r.SectionDamaged(RadiatorService.Sector));
                Call(go,"Interact",Camera.main.gameObject);yield return null;yield return null;
                Call(go,"StopInteract");
                float until=Time.realtimeSinceStartup+10;
                while((bool)ReadMember(nav,"isMoving") && Time.realtimeSinceStartup<until) yield return null;
                Assert.IsTrue(r.SectionDamaged(RadiatorService.Sector));
                Assert.AreEqual(r.MaxHullPips-1,r.HullPips);
            }
            finally { chance.SetValue(r,oldChance); }
        }

        [UnityTest, Category("Recording")]
        public IEnumerator FilmR04()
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
            var computer = display.GetComponentInChildren(GameplayType("MasterComputerStation"));
            var station = (Component)Object.FindAnyObjectByType(GameplayType("RadiatorStation"));
            Assert.IsNotNull(ReadMember(station,"sealSpit"));
            Assert.AreEqual("ValveBleed",((AudioClip)ReadMember(station,"hiss")).name);
            var r = TerminalGameSession.Manager.Resources;
            var parts = r.ShipParts;
            var initial = r.HullPips;
            var nav=(Component)Object.FindAnyObjectByType(GameplayType("NavScreen"));
            var start=new Vector3(.11f,display.Screen.bounds.center.y,8.22f);
            body.position=start;
            body.rotation=Quaternion.identity;
            body.linearVelocity=Vector3.zero;
            player.transform.SetPositionAndRotation(start,body.rotation);
            camera.transform.localRotation = Quaternion.identity;
            Physics.SyncTransforms();
            display.UI.ConfigureStartup(null,0);
            yield return null;
            TerminalGameSession.Events.ClearRunHistory();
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

            var service = (RadiatorService)ReadMember(station,"service");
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
                Debug.Log($"R04 turn {camera.transform.eulerAngles:F2} desired {angle} sens {sens}");
            }
            IEnumerator Tap(RadiatorService.Part k,int wait=7)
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
                Debug.Log($"R04 {k} {service.State} {dest} {frames}");
                Assert.IsTrue(service.CanUse(k),$"{k} in {service.State}");
                Point(dest,true);yield return Show(2);Point(dest);yield return Show(wait);
                var hands=ReadMember(station,"hands");
                for(int n=0;n<50 && (bool)ReadMember(hands,"Busy");n++) yield return Show(1);
            }
            IEnumerator Leave()
            {
                Point(pointer,false,true);yield return Show(2);Point(pointer);
                for(int j=0;j<160 && TerminalToolInput.BlocksInput;j++) yield return Show(1);
                yield return Show(3);
                Assert.IsFalse(TerminalToolInput.BlocksInput);
            }
            try
            {
                Point(center);
                Assert.AreEqual(r.MaxHullPips,initial);
                Call(station, "Interact", player.gameObject);
                Assert.IsFalse(TerminalToolInput.BlocksInput, "Healthy radiator accepted focus");
                var rear = station.transform.Find("R04 service glass").GetComponent<Renderer>();
                var interference = new MaterialPropertyBlock();
                bool rearHit = false;
                var goControl = ReadMember(nav,"startButton");
                Call(goControl,"Interact",player.gameObject);
                yield return Show(2);
                Call(goControl,"StopInteract");
                Assert.IsTrue(DerelictShipEvent.PowerInterrupted);
                Assert.AreEqual(initial,r.HullPips);
                yield return Show(63);
                Assert.IsFalse(r.SectionDamaged(RadiatorService.Sector));
                yield return Show(25);
                Assert.IsTrue(r.SectionDamaged(RadiatorService.Sector));
                Assert.AreEqual(initial-1,r.HullPips);
                Debug.Log($"R04 wave registered at frame {frames} hull {r.HullPips} pos {body.position}");
                for(int i=0;i<920 && DerelictShipEvent.PowerInterrupted;i++)
                {
                    rear.GetPropertyBlock(interference,0);
                    if (interference.GetTexture("_MainTex") is RenderTexture && interference.GetFloat("_Power") > 0)
                        rearHit = true;
                    yield return Show(1);
                }
                Assert.IsTrue(rearHit, "No interference on rear CRT");
                Assert.IsTrue(display.UI.StandbyWarning);
                Assert.IsFalse(DerelictShipEvent.PowerInterrupted);
                Assert.AreEqual(initial-1,r.HullPips);
                Assert.IsFalse(MasterComputerData.For(TerminalGameSession.Manager).Alerts.Any(a=>a.id.StartsWith("r04-")));
                Debug.Log($"R04 restored power {frames} pos {body.position} angle {camera.transform.eulerAngles}");
                for(int i=0;i<115;i++)
                {
                    float gap=body.position.z-display.Screen.bounds.center.z+.12f;
                    float speed=-body.linearVelocity.z;
                    if(Mathf.Abs(gap)<.13f && Mathf.Abs(speed)<.42f)break;
                    float desired=Mathf.Clamp(gap*2.5f,-1,3.05f);
                    var key = speed>desired+.24f ? Key.W : speed<desired-.18f ? Key.S : Key.None;
                    InputSystem.QueueStateEvent(keyboard,key==Key.None?new KeyboardState():new KeyboardState(key));
                    yield return Show(1);
                }
                InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                yield return Turn(90,23);
                TerminalToolInput.TryGetPhysicalHit(camera,new Ray(camera.transform.position,camera.transform.forward),4,out var masterHit);
                Debug.Log($"R04 master {frames} pos {body.position} angle {camera.transform.eulerAngles} hit {masterHit.collider}");
                yield return Show(42);
                Point(center,true);yield return Show(2);Point(center);yield return Show(3);
                Assert.IsTrue(display.UI.InUse);
                for(int i=0;i<580 && !display.UI.Ready;i++) yield return Show(1);
                Assert.IsTrue(display.UI.Ready);
                Debug.Log($"R04 readout {frames} hull {r.HullPips} parts {parts} station {station.transform.position}");
                Assert.IsFalse(display.UI.AlertBlocking);
                Assert.AreEqual(MasterComputerUI.ScreenPage.Status,display.UI.Page);
                bool RepairVisible() => display.UI.GetComponentsInChildren<TMPro.TMP_Text>().Any(t => t.text == "SHIP REPAIRS NEEDED");
                Assert.IsTrue(RepairVisible());
                yield return Show(90);
                yield return Leave();
                Assert.IsFalse(TerminalToolInput.BlocksInput);
                yield return Turn(180.42f,25);
                for(int i=0;i<210;i++)
                {
                    float gap=body.position.z-station.transform.position.z+.13f;
                    float speed=-body.linearVelocity.z;
                    if(i%15==0) Debug.Log($"R04 flight {body.position:F2} {body.linearVelocity:F2} {camera.transform.eulerAngles:F1}");
                    if(Mathf.Abs(gap)<.13f && Mathf.Abs(speed)<.42f)break;
                    float desired=Mathf.Clamp(gap*2.5f,-1,3.05f);
                    var key = speed>desired+.24f ? Key.S : speed<desired-.18f ? Key.W : Key.None;
                    InputSystem.QueueStateEvent(keyboard,key==Key.None?new KeyboardState():new KeyboardState(key));
                    yield return Show(1);
                }
                InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                yield return Turn(270,24);
                var ray=new Ray(camera.transform.position,camera.transform.forward);
                TerminalToolInput.TryGetPhysicalHit(camera,ray,5,out var hit);
                Debug.Log($"R04 arrival {body.position:F2} {camera.transform.eulerAngles:F2} hit {hit.collider} {hit.point}");
                yield return Show(10);
                Assert.AreEqual(station.gameObject,hit.collider.gameObject);
                Point(center,true);yield return Show(2);Point(center);yield return Show(29);
                for(int j=0;j<100 && TerminalToolInput.CurrentTool==station && !(bool)ReadMember(ReadMember(station,"view"),"Settled");j++) yield return Show(1);
                Assert.That(TerminalToolInput.CurrentTool,Is.SameAs(station));
                var red = (Renderer)ReadMember(station,"indicator");
                var green = (Renderer)ReadMember(station,"readyLamp");
                var block = new MaterialPropertyBlock();
                bool Lit(Renderer light)
                {
                    light.GetPropertyBlock(block);
                    return block.GetColor("_EmissionColor").maxColorComponent > .2f;
                }
                bool flash = false, dark = false;
                for (int j=0;j<30;j++)
                {
                    Assert.IsFalse(Lit(green));
                    if(Lit(red)) flash = true; else dark = true;
                    yield return Show(1);
                }
                Assert.IsTrue(flash && (dark || GamePreferences.ReducedMotion));
                yield return Tap(RadiatorService.Part.Inlet);
                yield return Tap(RadiatorService.Part.Outlet,32);
                yield return Tap(RadiatorService.Part.Bleed,32);
                yield return Tap(RadiatorService.Part.Left);
                yield return Tap(RadiatorService.Part.Right);
                yield return Tap(RadiatorService.Part.Cover,14);
                yield return Tap(RadiatorService.Part.Spare,19);
                for(int i=0;i<3;i++)
                {
                    yield return Tap(RadiatorService.Part.Left,5);
                    yield return Tap(RadiatorService.Part.Right,5);
                }
                yield return Tap(RadiatorService.Part.Inlet);
                yield return Tap(RadiatorService.Part.Outlet,78);
                Assert.AreEqual(initial,r.HullPips);
                Assert.AreEqual(parts-1,r.ShipParts);
                Assert.AreEqual(RadiatorService.Phase.Online,service.State);
                for(int j=0;j<25;j++)
                {
                    Assert.IsTrue(Lit(green));
                    Assert.IsFalse(Lit(red));
                    yield return Show(1);
                }
                for(int i=0;i<40 && TerminalToolInput.BlocksInput;i++) yield return Show(1);
                Assert.IsFalse(display.UI.StandbyWarning);
                yield return Show(10);
                Assert.IsFalse(TerminalToolInput.BlocksInput);
                Debug.Log($"R04 repair complete {frames} pos {body.position}");
                // Walk back into interaction range. The master switches off when left unattended.
                yield return Turn(360.4f,25);
                for(int i=0;i<220;i++)
                {
                    float gap=display.Screen.bounds.center.z-.12f-body.position.z;
                    float speed=body.linearVelocity.z;
                    if(Mathf.Abs(gap)<.13f && Mathf.Abs(speed)<.42f)break;
                    float desired=Mathf.Clamp(gap*2.5f,-1,3.05f);
                    var key = speed>desired+.24f ? Key.S : speed<desired-.18f ? Key.W : Key.None;
                    InputSystem.QueueStateEvent(keyboard,key==Key.None?new KeyboardState():new KeyboardState(key));
                    yield return Show(1);
                }
                InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                yield return Turn(90,23);
                Debug.Log($"R04 back at master {frames} pos {body.position}");
                Point(center,true);yield return Show(2);Point(center);yield return Show(3);
                Assert.IsTrue(display.UI.InUse);
                for(int i=0;i<580 && !display.UI.Ready;i++) yield return Show(1);
                Assert.IsTrue(display.UI.Ready);
                Assert.AreEqual(MasterComputerUI.ScreenPage.Status,display.UI.Page);
                Assert.IsFalse(display.UI.AlertBlocking);
                Assert.IsFalse(RepairVisible());
                Assert.IsTrue(display.UI.GetComponentsInChildren<TMPro.TMP_Text>().Any(t=>t.text.Contains("100% / STABLE")));
                yield return Show(60);
                Debug.Log($"R04 finished {frames} frames {r.HullPips} hull {r.ShipParts} parts");
            }
            finally
            {
                TerminalToolInput.CloseActive();
                if(sound) AudioRenderer.Stop();
                Time.captureFramerate=oldRate;
                target.Release();Object.Destroy(target);Object.Destroy(pixels);
            }
        }
    }
    public class RadiatorServiceTests
    {
        [Test]
        public void R04FlightRules()
        {
            var go=new GameObject("Leak eligibility");
            try
            {
                var r=go.AddComponent<ResourceManager>();
                Assert.IsFalse(r.TryTransitLeak(.8f,0));
                Assert.IsFalse(r.TryTransitLeak(5,.11f));
                Assert.IsTrue(r.TryTransitLeak(5,.08f));
                Assert.IsFalse(r.TryRadiatorLeak());
                Assert.AreEqual(4,r.HullPips);
                Assert.IsTrue(r.TryRepairSection(RadiatorService.Sector));
                Assert.IsFalse(r.TryTransitLeak(5,0));
                r.ResetForNewRun();
                Assert.IsTrue(r.TryTransitLeak(5,0));
                r.ResetForNewRun();
                r.TryConsumeShipParts(r.ShipParts);
                Assert.IsFalse(r.TryRadiatorLeak());
                r.ResetForNewRun();
                r.ApplyHullDamage(4);
                Assert.IsFalse(r.TryTransitLeak(5,0));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void CheckR04()
        {
            var go=new GameObject("Leak test");
            try
            {
                var r=go.AddComponent<ResourceManager>();
                r.ApplyHullDamageAtSection(ResourceManager.HullSection.Reactor);
                r.ApplyHullDamageAtSection(RadiatorService.Sector);
                var a=new RadiatorService(r);
                bool Use(RadiatorService.Part p)=>a.Use(p);
                Assert.IsFalse(Use(RadiatorService.Part.Bleed));
                Use(RadiatorService.Part.Inlet); Use(RadiatorService.Part.Outlet);
                Assert.IsTrue(Use(RadiatorService.Part.Bleed));
                a.Tick(.5f);Assert.IsFalse(Use(RadiatorService.Part.Left));a.Tick(1);
                Use(RadiatorService.Part.Left);Use(RadiatorService.Part.Right);Use(RadiatorService.Part.Cover);
                r.TryConsumeShipParts(r.ShipParts);Assert.IsFalse(Use(RadiatorService.Part.Spare));
                r.AddShipParts(2);Assert.IsTrue(Use(RadiatorService.Part.Spare));
                for(int i=0;i<3;i++){
                    Assert.IsTrue(Use(RadiatorService.Part.Right));
                    Assert.IsFalse(Use(RadiatorService.Part.Right));
                    Assert.IsTrue(Use(RadiatorService.Part.Left));
                }
                Use(RadiatorService.Part.Inlet);Use(RadiatorService.Part.Outlet);
                a.Tick(2); Assert.AreEqual(2,r.ShipParts);
                a.Tick(1);a.Tick(3);
                Assert.IsTrue(r.SectionDamaged(ResourceManager.HullSection.Reactor));
                Assert.IsFalse(r.SectionDamaged(RadiatorService.Sector));
                Assert.AreEqual(1,r.ShipParts);
                r.ApplyHullDamageAtSection(RadiatorService.Sector);a.Tick(.1f);
                Assert.AreEqual(RadiatorService.Phase.Isolate,a.State);
            }
            finally{ Object.DestroyImmediate(go); }
        }
    }
}
#endif