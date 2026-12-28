using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SilentSuns.Menu.Tests
{
    public partial class TerminalMenuTests
    {
        [UnityTest]
        public IEnumerator SurfaceAudioFollowsPlayerThroughLandings()
        {
            yield return SceneManager.LoadSceneAsync(TerminalShipIntro.ShipScene);
            yield return null;
            var camera = Camera.main;
            var listener = camera.GetComponent<AudioListener>();
            var swap = GameplayType("SceneSwap");
            void CheckView()
            {
                Assert.AreSame(camera, Camera.main);
                var active = System.Array.FindAll(Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None),
                    item => item.isActiveAndEnabled);
                Assert.AreEqual(1, active.Length);
                Assert.AreSame(listener, active[0]);
            }
            CheckView();
            foreach (var scene in new[] { "AcidSprings", "IceScene", "Brian_Level_Design_Blockout" })
            {
                swap.GetMethod("GoToSurface").Invoke(null, new object[] { scene });
                float deadline = Time.realtimeSinceStartup + 30;
                while ((bool)swap.GetProperty("IsBusy").GetValue(null) && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.AreEqual(scene, SceneManager.GetActiveScene().name);
                yield return null;
                CheckView();
                swap.GetMethod("ReturnToShip").Invoke(null, null);
                deadline = Time.realtimeSinceStartup + 30;
                while ((bool)swap.GetProperty("IsBusy").GetValue(null) && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.IsFalse(SceneManager.GetSceneByName(scene).isLoaded);
                CheckView();
            }
        }

        private IEnumerator LoadSuitSurface(string scene)
        {
            if (scene == "AcidSprings")
            {
                // This scene now lands alongside the ship and uses its player.
                yield return SceneManager.LoadSceneAsync(TerminalShipIntro.ShipScene);
                yield return null;
                GameplayType("SceneSwap").GetMethod("GoToSurface").Invoke(null, new object[] { scene });
                float deadline = Time.realtimeSinceStartup + 10;
                while ((bool)GameplayType("SceneSwap").GetProperty("IsBusy").GetValue(null) && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(scene));
                var player = SurfacePlayer();
                HoldPlayer(player);
                Call(player, "SetGravity", false);
                var terrain = Object.FindFirstObjectByType<Terrain>();
                Vector3 point = terrain.transform.position + terrain.terrainData.size * .5f;
                point.y = terrain.SampleHeight(point) + terrain.transform.position.y + 2;
                player.transform.position = player.GetComponent<Rigidbody>().position = point;
                Call(player, "SetGravity", true);
                Physics.SyncTransforms();
            }
            else yield return SceneManager.LoadSceneAsync(scene);
            yield return null;
            yield return null;
            Assert.That(TerminalGameSession.Manager.Phase, Is.EqualTo(GameManager.GamePhase.PlanetaryExploration));
            Assert.That(SurfacePlayer(), Is.Not.Null);
            Assert.That(SurfaceMap(), Is.Not.Null);
            HoldPlayer(SurfacePlayer());
        }

        // Accelerate the same damage ticks the physics loop supplies in play.
        private static void RunEmptyTankToFailure(Component player)
        {
            var tick = player.GetType().GetMethod("TickEmptyTank",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            for (int i = 0; i < 900 && !TerminalFailure.Active; i++)
                tick.Invoke(player, new object[] { .1f });
            Assert.That(TerminalFailure.Active, Is.True);
        }

        [UnityTest]
        public IEnumerator CloseConsoleHidesOnlyTheCapsuleForThePlayerCamera()
        {
            yield return LoadSuitSurface("AcidSprings");
            var station=(Component)Object.FindAnyObjectByType(GameplayType("PHAnalysisMinigame"));
            var manager=(Component)ReadMember(station,"minigameManager");
            var player=(Component)ReadMember(station,"playerMovement");
            var cam=Camera.main;
            var capsule=(Renderer)ReadMember(player,"playerBodyRenderer");
            Assert.That(capsule,Is.Not.Null);
            Call(station,"SetPaused",false);
            Call(station,"TriggerObjectiveStart");
            Call(manager,"StartMinigame",station);
            Assert.That((bool)ReadMember(player,"inMinigame"),Is.True);
            var config=player.GetType().GetField("hideBodyNearConsoleCamera",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
            var before=player.GetType().GetMethod("BeforeView",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
            var after=player.GetType().GetMethod("AfterView",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
            void Draw(bool hidden)
            {
                object[] args={default(UnityEngine.Rendering.ScriptableRenderContext),cam};
                before.Invoke(player,args);
                Assert.That(capsule.forceRenderingOff,Is.EqualTo(hidden));
                Assert.That(GameObject.Find("Visor lens").GetComponent<Renderer>().forceRenderingOff,Is.False);
                Assert.That(capsule.GetComponent<Collider>().enabled,Is.True);
                after.Invoke(player,args);
                Assert.That(capsule.forceRenderingOff,Is.False);
            }
            var rigidbody=player.GetComponent<Rigidbody>();
            Vector3 seated=cam.transform.position;
            Quaternion facing=cam.transform.rotation;
            // Reproduce parking the suit beside the station before its camera takes over.
            Vector3 nextCenter=seated + cam.transform.forward*.59f + cam.transform.right*.36f;
            rigidbody.position += nextCenter-capsule.bounds.center;
            player.transform.position=rigidbody.position;
            cam.transform.SetPositionAndRotation(seated,facing);
            Physics.SyncTransforms();
            var nativeTarget=cam.targetTexture;
            var target=RenderTexture.GetTemporary(1920,1080,24);
            float nativeAspect=cam.aspect;
            cam.targetTexture=target; cam.aspect=16f/9f;
            yield return null;
            yield return null;
            config.SetValue(player,false);
            Object.Destroy(CaptureGameplay("PH-with-capsule"));
            config.SetValue(player,true);
            Object.Destroy(CaptureGameplay("PH-clear-view"));
            cam.targetTexture=nativeTarget; cam.aspect=nativeAspect;
            RenderTexture.ReleaseTemporary(target);
            cam.transform.position=capsule.bounds.center;
            Draw(true);
            config.SetValue(player,false);
            Draw(false);
            config.SetValue(player,true);
            cam.transform.position+=Vector3.right*4;
            Draw(false);
            Call(station,"EndMinigame");
            Draw(false);
        }

        [UnityTest]
        public IEnumerator EmptyTankCostsHealthGraduallyAndARefillStopsIt()
        {
            yield return LoadSuitSurface("AcidSprings");
            var player = SurfacePlayer();
            var tank = TerminalGameSession.Manager.Resources;
            var health = player.GetComponent(GameplayType("PlayerHealth"));
            float HP() => (float)ReadMember(health,"health");
            var tick = player.GetType().GetMethod("TickEmptyTank", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            void Simulate(int tenths) { for (int i=0; i<tenths; i++) tick.Invoke(player,new object[]{ .1f }); }
            float start = HP();
            tank.DrainOxygen(tank.OxygenCapacity);
            yield return null;
            Assert.That(TerminalFailure.Active,Is.False);
            Simulate(15);
            Assert.That(HP(),Is.EqualTo(start));
            Simulate(15);
            Assert.That(start-HP(),Is.InRange(.49f,1f));
            float before = HP();
            Simulate(100);
            float earlyLoss = before-HP();
            before = HP();
            Simulate(100);
            Assert.That(before-HP(),Is.GreaterThan(earlyLoss*1.5f));
            Call(player,"ResetDistance");
            Assert.That(tank.OxygenSeconds,Is.GreaterThan(0));
            before=HP();
            Simulate(60);
            Assert.That(HP(),Is.EqualTo(before));
            tank.DrainOxygen(tank.OxygenCapacity);
            Simulate(15);
            Assert.That(HP(),Is.EqualTo(before));
            Simulate(900);
            Assert.That(HP(),Is.EqualTo(0));
            Assert.That(TerminalFailure.Active,Is.True);
        }

        [UnityTest]
        public IEnumerator HelmetFitsSurfaceAndComesOffBackAboard()
        {
            yield return SceneManager.LoadSceneAsync(TerminalShipIntro.ShipScene);
            yield return null;
            Assert.That(GameObject.Find("Left cheek housing"), Is.Null);
            yield return LoadSuitSurface("AcidSprings");
            var meter = (Component)Object.FindFirstObjectByType(GameplayType("VitalsMeter"));
            var display = meter.GetComponentInParent<Canvas>();
            Assert.That(display.enabled && display.renderMode == RenderMode.WorldSpace, Is.True);
            Assert.That(GameObject.Find("Cassette - display seat"),Is.Null);
            Assert.That(GameObject.Find("Pressure gasket"),Is.Not.Null);
            Assert.That(GameObject.Find("Visor lens"),Is.Not.Null);
            Assert.That((bool)ReadMember(meter,"projected"),Is.True);
            var cam = Camera.main;
            var panel = (RectTransform)meter.transform;
            Vector3[] corners = new Vector3[4];
            panel.GetWorldCorners(corners);
            Vector2 panelCenter = cam.WorldToViewportPoint((corners[0]+corners[2])*.5f);
            Assert.That(panelCenter.x,Is.EqualTo(.5f).Within(.025f));
            Assert.That(panelCenter.y,Is.InRange(.04f,.16f));
            yield return new WaitForSecondsRealtime(.3f);
            var surfaceTarget = RenderTexture.GetTemporary(1920,1080,24);
            var oldTarget = cam.targetTexture;
            float oldAspect = cam.aspect;
            cam.targetTexture = surfaceTarget;
            cam.aspect = 16f/9f;
            yield return null;
            yield return null;
            panel.GetWorldCorners(corners);
            Vector3 capturedCenter = cam.WorldToViewportPoint((corners[0] + corners[2]) * .5f);
            Assert.That(capturedCenter.x, Is.EqualTo(.5f).Within(.025f), "Vitals must follow the active render target.");
            Object.Destroy(CaptureGameplay("Helmet-on-Acid-Springs"));
            // Fixed player pose, move a real light across the helmet to expose directional response.
            var lampGo = new GameObject("Review inspection light");
            var lamp=lampGo.AddComponent<Light>();
            lamp.type=LightType.Point; lamp.range=5f; lamp.intensity=3;
            lampGo.transform.position=cam.transform.TransformPoint(new Vector3(-.9f,.4f,.65f));
            yield return new WaitForSecondsRealtime(1.15f);
            var litLeft = CaptureGameplay("Rim-light-left");
            lampGo.transform.position=cam.transform.TransformPoint(new Vector3(.9f,.4f,.65f));
            yield return new WaitForSecondsRealtime(.18f);
            var litRight = CaptureGameplay("Rim-light-right");
            // Sample fixed phosphor away from the animated face while a real light crosses the helmet.
            float screenDifference = 0;
            int samples = 0;
            for (int x = 82; x < 265; x += 5)
            for (int y = 60; y < 69; y += 2)
            {
                Vector3 uv = cam.WorldToViewportPoint(panel.TransformPoint(new Vector3(x,y,0)));
                Color delta = litLeft.GetPixelBilinear(uv.x,uv.y)-litRight.GetPixelBilinear(uv.x,uv.y);
                screenDifference += Mathf.Abs(delta.r) + Mathf.Abs(delta.g) + Mathf.Abs(delta.b);
                samples++;
            }
            Assert.That(screenDifference / (3*samples), Is.LessThan(.01f), "The CRT should supply its own illumination.");
            Object.Destroy(litLeft);
            Object.Destroy(litRight);
            Object.Destroy(lampGo);
            // Stand close enough to the real analyzer to fill the edge of the viewing port.
            var analyzer = (Component)Object.FindFirstObjectByType(GameplayType("Sampler"));
            var key = (Component)ReadMember(analyzer,"analyzeButton");
            var body = SurfacePlayer().GetComponent<Rigidbody>();
            ((Behaviour)SurfacePlayer()).enabled=false;
            Vector3 approach = key.transform.position + key.transform.forward * 1.25f + Vector3.up * .48f;
            body.position += approach-cam.transform.position;
            body.transform.position = body.position;
            cam.transform.LookAt(key.transform.position);
            yield return null;
            Assert.That(display.sortingOrder,Is.GreaterThan(30000));
            // Settle world-space canvas batching and the Rigidbody interpolation after the test teleport.
            Physics.SyncTransforms();
            yield return null;
            yield return null;
            Canvas.ForceUpdateCanvases();
            var clean = CaptureGameplay("Visor-at-sampler");
            // Put a bright foreground prop closer than the vitals. Pixels covered by
            // the opaque seal and the blue readout must remain the same.
            var obstruction = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obstruction.transform.SetPositionAndRotation(cam.transform.position+cam.transform.forward*(cam.nearClipPlane+.035f),cam.transform.rotation);
            obstruction.transform.localScale = new Vector3(2,2,.003f);
            var obstructionMat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            obstructionMat.color = Color.magenta;
            obstruction.GetComponent<Renderer>().sharedMaterial = obstructionMat;
            var blocked = CaptureGameplay("Occlusion-check");
            foreach (Vector2 uv in new[]{new Vector2(.004f,.008f),new Vector2(.994f,.014f),new Vector2(.995f,.992f)})
            {
                Color delta = clean.GetPixelBilinear(uv.x,uv.y)-blocked.GetPixelBilinear(uv.x,uv.y);
                Assert.That(Mathf.Abs(delta.r)+Mathf.Abs(delta.g)+Mathf.Abs(delta.b),Is.LessThan(.035f));
            }
            Assert.That(Vector3.Distance((Vector4)clean.GetPixelBilinear(.5f,.55f),(Vector4)blocked.GetPixelBilinear(.5f,.55f)),Is.GreaterThan(.04f));
            // Check the center of the blue print. Its feathered edges intentionally transmit the prop.
            int bluePixels=0;
            for(int localX=90;localX<240;localX+=4) for(int localY=32;localY<=62;localY+=3)
            {
                Vector3 world=panel.TransformPoint(new Vector3(localX,localY,0));
                Vector3 uv=cam.WorldToViewportPoint(world);
                Color a=clean.GetPixelBilinear(uv.x,uv.y), b=blocked.GetPixelBilinear(uv.x,uv.y);
                if (a.b<.18f || a.b<a.r*1.6f || a.b<a.g*1.25f) continue;
                Assert.That(Mathf.Abs(a.g-b.g)+Mathf.Abs(a.b-b.b),Is.LessThan(.16f));
                bluePixels++;
            }
            Assert.That(bluePixels,Is.GreaterThan(45));
            Object.Destroy(obstructionMat); Object.Destroy(obstruction); Object.Destroy(clean); Object.Destroy(blocked);
            cam.targetTexture = oldTarget;
            cam.aspect = oldAspect;
            RenderTexture.ReleaseTemporary(surfaceTarget);

            ((Behaviour)SurfacePlayer()).enabled=true;
            GameplayType("SceneSwap").GetMethod("ReturnToShip").Invoke(null,null);
            float deadline = Time.realtimeSinceStartup+12;
            while ((bool)GameplayType("SceneSwap").GetProperty("IsBusy").GetValue(null) && Time.realtimeSinceStartup<deadline) yield return null;
            Assert.That(SceneManager.GetActiveScene().name,Is.EqualTo(TerminalShipIntro.ShipScene));
            Assert.That(GameObject.Find("Left cheek housing"),Is.Null);
            Assert.That(GameObject.Find("FlightVisor(Clone)"),Is.Null);
        }
    }
}
