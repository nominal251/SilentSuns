using System.Collections;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SilentSuns.Menu.Tests
{
    public partial class TerminalMenuTests
    {
        private static Component SurfacePlayer() => (Component)Object.FindFirstObjectByType(GameplayType("PlayerMovement"));
        private static Component SurfaceMap() => (Component)Object.FindFirstObjectByType(GameplayType("Minimap"));
        private static GameObject ChartRoot(Component map) => (GameObject)ReadMember(map, "displayRoot");
        private static float SuitRange(Component player) => (float)ReadMember(player, "OxygenRemaining");
        private static void HoldPlayer(Component player)
        {
            var body = player.GetComponent<Rigidbody>();
            // These tests move to exact positions; do not let physics move them back between steps.
            if (!body.isKinematic) body.linearVelocity = Vector3.zero;
            body.isKinematic = true;
        }
        private IEnumerator LoadSurface(string scene = "ObjectiveCheck")
        {
            if (scene == "AcidSprings")
            {
                // This scene now lands alongside the ship and uses its player.
                yield return SceneManager.LoadSceneAsync(TerminalShipIntro.ShipScene);
                yield return null;
                GameplayType("SceneSwap").GetMethod("GoToSurface").Invoke(null, new object[] { scene });
                // A cold editor import can take longer than ten seconds.
                var busy = GameplayType("SceneSwap").GetProperty("IsBusy");
                float deadline = Time.realtimeSinceStartup + 60f;
                while ((bool)busy.GetValue(null) && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.IsFalse((bool)busy.GetValue(null), "Surface loading did not finish within 60 seconds");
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

        [UnityTest]
        public IEnumerator CloseConsoleHidesOnlyTheCapsuleForThePlayerCamera()
        {
            yield return LoadSurface("AcidSprings");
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

        [UnityTest, Category("Menu"), Category("Surface")]
        public IEnumerator PHStationGivesRetryFeedbackAndReturnsControlOnMatch()
        {
            yield return LoadSurface("AcidSprings");
            var station = (Component)Object.FindAnyObjectByType(GameplayType("PHAnalysisMinigame"));
            var manager = (Component)ReadMember(station, "minigameManager");
            var player = (Component)ReadMember(station, "playerMovement");
            var view = ((GameObject)ReadMember(station, "camera")).transform;
            var start = view.localPosition;
            var rotation = view.localRotation;
            Call(station, "SetPaused", false);
            Call(station, "TriggerObjectiveStart");
            Call(manager, "StartMinigame", station);
            yield return null;
            var bar = (GameObject)ReadMember(station, "phBar");
            var scale = bar.GetComponentInChildren<Slider>();
            var submit = bar.GetComponentsInChildren<UnityEngine.UI.Button>().Single(b => b.name == "Record reading");
            Assert.That(scale.minValue, Is.EqualTo(1));
            Assert.That(scale.maxValue, Is.EqualTo(100));
            Assert.That(scale.wholeNumbers, Is.True);
            Assert.That((int)ReadMember(station, "color"), Is.EqualTo(2));
            Assert.That((int)ReadMember(station, "target"), Is.EqualTo(15));
            MoveTestStrip(scale, 12, Camera.main);
            TapInstrumentKey(submit);
            Assert.That(((TMP_Text)ReadMember(station, "reading")).text, Is.EqualTo("TRY A HIGHER pH"));
            Assert.That((bool)ReadMember(station, "IsComplete"), Is.False);
            MoveTestStrip(scale, 18, Camera.main);
            TapInstrumentKey(submit);
            Assert.That(((TMP_Text)ReadMember(station, "reading")).text, Is.EqualTo("TRY A LOWER pH"));
            Assert.That((bool)ReadMember(station, "IsComplete"), Is.False);
            MoveTestStrip(scale, 17, Camera.main);
            TapInstrumentKey(submit);
            Assert.That((bool)ReadMember(station, "IsComplete"), Is.True);
            Assert.That((bool)ReadMember(player, "inMinigame"), Is.True);
            Object.Destroy(CaptureGameplay("Acidity-filed"));
            yield return new WaitForSecondsRealtime(.9f);
            Assert.That((bool)ReadMember(player, "inMinigame"), Is.False);
            Assert.That(view.localPosition, Is.EqualTo(start));
            Assert.That(Quaternion.Angle(view.localRotation, rotation), Is.LessThan(.01f));
        }

        [UnityTest, Category("Menu"), Category("Surface")]
        public IEnumerator PHStripContainsEveryPlanetSample()
        {
            yield return LoadSurface("AcidSprings");
            var station = ScreenPart("PHAnalysisMinigame");
            var manager = ReadMember(station, "minigameManager");
            Call(station, "SetPaused", false);
            Call(station, "TriggerObjectiveStart");
            Call(manager, "StartMinigame", station);
            var planet = (Component)ReadMember(station, "planet");
            var water = planet.GetType().GetField("waterPH");
            var initial = water.GetValue(planet);
            var bar = (GameObject)ReadMember(station, "phBar");
            var scale = bar.GetComponentInChildren<Slider>();
            var strip = (Texture2D)ReadMember(station, "spectrum");
            var sample = (Image)ReadMember(station, "colorImage");
            var preview = (Image)ReadMember(station, "preview");
            try
            {
                for (int ph = 0; ph <= 14; ++ph)
                {
                    Call(manager, "EndCurrentMinigame");
                    water.SetValue(planet, ph);
                    Call(manager, "StartMinigame", station);
                    var target = (int)ReadMember(station, "target");
                    Assert.That(target, Is.InRange(1,100));
                    scale.value = target;
                    yield return null;
                    Assert.AreEqual(ph, ReadMember(station, "color"));
                    Assert.AreEqual((Color32)sample.color, (Color32)strip.GetPixel(target - 1, 0), $"pH {ph}");
                    Assert.AreEqual((Color32)sample.color, (Color32)preview.color, $"Preview at pH {ph}");
                    if (ph == 2) Object.Destroy(CaptureGameplay("Acidity-match"));
                }

                // At the lower edge of Acheron's tolerance, file the reference pH,
                // just as the companion retry test does at the upper edge.
                Call(manager, "EndCurrentMinigame");
                water.SetValue(planet, 2);
                Call(manager, "StartMinigame", station);
                yield return null;
                Assert.AreEqual(100, scale.value);
                MoveTestStrip(scale, 1, Camera.main);
                MoveTestStrip(scale, 13, Camera.main);
                TapInstrumentKey(bar.GetComponentsInChildren<UnityEngine.UI.Button>().Single(b => b.name == "Record reading"));
                Assert.IsTrue((bool)ReadMember(station, "IsComplete"));
                Assert.AreEqual(2, ReadMember(planet, "measuredWaterPH"));
                yield return new WaitForSecondsRealtime(.9f);
            }
            finally
            {
                water.SetValue(planet, initial);
                Call(manager, "EndCurrentMinigame");
            }
        }

        [UnityTest, Category("Menu"), Category("Surface")]
        public IEnumerator PHStationHonorsPlanetCalibration()
        {
            yield return LoadSurface("AcidSprings");
            var station = ScreenPart("PHAnalysisMinigame");
            var manager = ReadMember(station, "minigameManager");
            Call(station, "SetPaused", false);
            Call(station, "TriggerObjectiveStart");
            Call(manager, "StartMinigame", station);
            var planet = (Component)ReadMember(station, "planet");
            Assert.That(planet, Is.Not.Null);
            Call(manager, "EndCurrentMinigame");
            planet.GetType().GetField("waterPH").SetValue(planet, 12);
            planet.GetType().GetField("waterTestTolerance").SetValue(planet, 1);
            Call(manager, "StartMinigame", station);
            yield return null;
            var bar = (GameObject)ReadMember(station, "phBar");
            var scale = bar.GetComponentInChildren<Slider>();
            var record = bar.GetComponentsInChildren<UnityEngine.UI.Button>().Single(b => b.name == "Record reading");
            Assert.That((int)ReadMember(station, "target"), Is.EqualTo(86));
            scale.value = 84;
            TapInstrumentKey(record);
            Assert.That((bool)ReadMember(station, "IsComplete"), Is.False);
            Assert.That(ReadMember(planet, "measuredWaterPH"), Is.Null);
            scale.value = 85;
            TapInstrumentKey(record);
            Assert.That((bool)ReadMember(station, "IsComplete"), Is.True);
            Assert.That(ReadMember(planet, "measuredWaterPH"), Is.EqualTo(12));
            yield return new WaitForSecondsRealtime(.9f);
        }

        [UnityTest, Category("Menu"), Category("Surface")]
        public IEnumerator MinimapStaysOutOfBootAndShipMenus()
        {
            var map = SurfaceMap();
            Assert.That(map.GetComponent<Canvas>().enabled, Is.False);
            Assert.That(map.GetComponentsInChildren<Camera>(true), Is.Empty);
            float oxygen = TerminalGameSession.Manager.Resources.OxygenSeconds;
            yield return ReadyMain();
            Click("Main Menu/Begin Survey");
            yield return WaitForTransition();
            Assert.That(map.GetComponent<Canvas>().enabled, Is.False, "Ship movement has no on-foot minimap.");
            Assert.That(TerminalGameSession.Manager.Resources.OxygenSeconds, Is.EqualTo(oxygen));
            var pause = Object.FindFirstObjectByType<TerminalPause>();
            pause.Pause();
            yield return null;
            Assert.That(map.GetComponent<Canvas>().enabled, Is.False);
        }

        [UnityTest, Category("Menu"), Category("Surface")]
        public IEnumerator SurfaceMapHidesForSettingsAndCalibration()
        {
            yield return LoadSurface();
            var map = SurfaceMap();
            Assert.That(map.GetComponent<Canvas>().enabled, Is.True);
            Assert.That(Camera.main.name, Is.EqualTo("Player Camera"));
            Assert.That(Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).Count(c => c.name == "MinimapCamera"), Is.Zero);
            Assert.That(map.GetComponentsInChildren<Graphic>(true).All(g => !g.raycastTarget ||
                g.GetComponentInParent<CanvasGroup>()?.blocksRaycasts == false), Is.True,
                "Navigation and any generated text meshes must let clicks through.");
            Assert.That(map.GetComponent<GraphicRaycaster>().enabled, Is.False);
            Assert.That(map.GetComponentInChildren<RectMask2D>(), Is.Null);
            GamePreferences.SetOption("SafeArea", .12f);
            yield return null;
            var image = (RawImage)ReadMember(map, "mapImage");
            var canvas = map.GetComponent<Canvas>();
            Assert.AreEqual(RenderMode.WorldSpace, canvas.renderMode);
            Assert.AreSame(Camera.main, canvas.worldCamera);
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                Assert.IsInstanceOf<RenderTexture>(image.texture);
                Assert.AreSame(image.texture, ((Camera)ReadMember(map, "feed")).targetTexture);
            }
            var corners = new Vector3[4];
            image.rectTransform.GetWorldCorners(corners);
            Assert.IsTrue(corners.All(c => Camera.main.WorldToViewportPoint(c).y < .22f),
                "The hand unit must sit below the sight line when looking ahead.");
            TestField(SurfacePlayer(), "cameraXRotation", 38f);
            Camera.main.transform.localRotation = Quaternion.Euler(38,0,0);
            yield return null;
            yield return null;
            image.rectTransform.GetWorldCorners(corners);
            var projected = corners.Select(c => Camera.main.WorldToViewportPoint(c));
            Assert.IsTrue(projected.All(c => c.x >= .10f && c.x < .55f && c.y >= .17f && c.y < .82f &&
                c.z > Camera.main.nearClipPlane), "The glass must clear the visor, reticle and near plane.");
            Object.Destroy(CaptureGameplay("surface-minimap"));
            var pause = Object.FindFirstObjectByType<TerminalPause>();
            pause.Pause();
            yield return new WaitForSecondsRealtime(.3f);
            Assert.That(map.GetComponent<Canvas>().enabled, Is.False);
            Assert.That(map.GetComponentsInChildren<Camera>(true), Is.Empty);
            pause.OpenSettings();
            yield return null;
            TerminalCalibration.Display();
            yield return new WaitForSecondsRealtime(.2f);
            var slider = TerminalModal.Current.GetComponentsInChildren<Slider>().First();
            yield return DragModalSlider(slider);
            Assert.That(map.GetComponent<Canvas>().enabled, Is.False);
            if (map.transform.Find("Field receiver")) Assert.IsFalse(map.transform.Find("Field receiver").gameObject.activeInHierarchy);
            Object.Destroy(CaptureGameplay("surface-calibration"));
            TerminalModal.Current.Close();
            Object.FindFirstObjectByType<TerminalSettings>().DiscardChanges();
            pause.CloseSettings();
            pause.Resume();
            yield return new WaitForSecondsRealtime(.4f);
            Assert.That(map.GetComponent<Canvas>().enabled, Is.True);
        }

        [UnityTest, Category("Menu"), Category("Surface")]
        public IEnumerator FieldMapStowsAndWakesWithoutStealingMovement()
        {
            yield return LoadSurface();
            var map = SurfaceMap();
            yield return Press(UnityEngine.InputSystem.Key.N);
            yield return new WaitForSeconds(.3f);
            Assert.IsFalse((bool)ReadMember(map, "Raised"));
            Assert.IsFalse(map.GetComponent<Canvas>().enabled);
            var feed = (Camera)ReadMember(map, "feed");
            if (feed) Assert.IsFalse(feed.enabled);
            Assert.IsFalse(TerminalToolInput.BlocksInput);
            yield return Press(UnityEngine.InputSystem.Key.M);
            Assert.IsTrue((bool)ReadMember(map, "TrackerOpen"));
            Assert.IsTrue((bool)ReadMember(map, "Raised"));
            Call(map, "SetSignalLost", true);
            yield return null;
            Assert.IsFalse((bool)ReadMember(map, "TrackerOpen"));
            Assert.IsFalse(ChartRoot(map).activeSelf);
            Call(map, "SetSignalLost", false);
            yield return null;
            Assert.IsTrue(ChartRoot(map).activeSelf);
        }

        [UnityTest, Category("Menu"), Category("Surface")]
        public IEnumerator NavigationUsesHeadingAndCircularEdgesWithoutChangingObjectives()
        {
            yield return LoadSurface();
            var player = SurfacePlayer();
            // Control the test pose without the movement script turning it back.
            ((Behaviour)player).enabled = false;
            player.transform.rotation = Quaternion.identity;
            var system = (Component)Object.FindFirstObjectByType(GameplayType("ObjectiveSystem"));
            var objectives = SurveyObjectives(system);
            foreach (var objective in objectives)
            {
                var body = objective.GetComponent<Rigidbody>();
                if (body != null) body.isKinematic = true;
                objective.transform.position = player.transform.position + Vector3.back * 80;
            }
            objectives[0].transform.position = player.transform.position + new Vector3(100, 0, 100);
            objectives[1].transform.position = player.transform.position + Vector3.forward * 12;
            var map = SurfaceMap();
            var destination = new GameObject("Test return point");
            destination.transform.position = player.transform.position + Vector3.left * 90;
            Call(map, "SetSources", player, system, destination.transform);
            yield return null;
            yield return null;
            var markers = ChartRoot(map).GetComponentsInChildren<Image>().Where(i => i.name.StartsWith("ObjectiveIcon_")).ToArray();
            Assert.That(markers.Length, Is.EqualTo(objectives.Length));
            Assert.That(markers.All(i => Vector2.Distance(i.rectTransform.anchoredPosition, new Vector2(0, 10)) <= 164.01f), Is.True);
            var far = markers.OrderByDescending(i => i.rectTransform.anchoredPosition.x).First();
            Assert.That(far.rectTransform.anchoredPosition.x, Is.GreaterThan(40));
            Assert.That(((TMP_Text)ReadMember(map, "targetDetail")).text, Is.EqualTo("12 M"));
            var returnDistance = (TMP_Text)ReadMember(map, "returnText");
            Assert.That(returnDistance.text, Is.EqualTo("REFILL 90M"));
            Assert.That(returnDistance.transform.parent, Is.SameAs(((Image)ReadMember(map, "returnImage")).transform.parent));
            var firstDistancePosition = returnDistance.rectTransform.anchoredPosition;
            foreach (var compass in ChartRoot(map).GetComponentsInChildren<TMP_Text>().Where(t => t.name.StartsWith("Compass ")))
            {
                compass.ForceMeshUpdate();
                var glyph = compass.textInfo.characterInfo[0];
                Vector3 visibleCenter = (glyph.vertex_BL.position + glyph.vertex_TR.position) * .5f;
                Assert.That(visibleCenter.magnitude, Is.LessThan(.1f), compass.name + " must center the visible letter on its bearing.");
            }
            Assert.AreEqual("HDG 000 N", ((TMP_Text)ReadMember(map,"bearingReadout")).text);
            Object.Destroy(CaptureGameplay("navigation-north-aligned"));
            player.transform.rotation = Quaternion.Euler(0, 90, 0);
            yield return new WaitForSecondsRealtime(.7f);
            Assert.That(far.rectTransform.anchoredPosition.x, Is.LessThan(-40));
            Assert.That(Vector2.Distance(returnDistance.rectTransform.anchoredPosition, firstDistancePosition), Is.GreaterThan(20),
                "The refill distance should follow its map marker when turning.");
            Assert.That(Vector2.Distance(returnDistance.rectTransform.anchoredPosition, new Vector2(0, 10)), Is.LessThan(180));
            var north = ChartRoot(map).GetComponentsInChildren<TMP_Text>().First(t => t.name == "Compass N");
            Assert.That(north.rectTransform.anchoredPosition.x, Is.LessThan(-160));
            Assert.That(objectives.All(o => !(bool)ReadMember(o, "IsComplete")), Is.True);
            Assert.AreEqual("HDG 090 E", ((TMP_Text)ReadMember(map,"bearingReadout")).text);
            Object.Destroy(CaptureGameplay("navigation-objectives"));
            Object.Destroy(destination);
        }

        [UnityTest, Category("Menu"), Category("Surface")]
        public IEnumerator NavigationMarkerStylesDoNotChangeObjectiveProgress()
        {
            yield return LoadSurface();
            var player = SurfacePlayer();
            ((Behaviour)player).enabled = false;
            player.transform.rotation = Quaternion.identity;
            var map = SurfaceMap();
            var system = (Component)Object.FindFirstObjectByType(GameplayType("ObjectiveSystem"));
            var objectives = SurveyObjectives(system);
            objectives[0].transform.position = player.transform.position + new Vector3(-20, 0, 10);
            objectives[1].transform.position = player.transform.position + new Vector3(18, 0, -15);
            var styles = (IList)ReadMember(map, "markerStyles");
            var styleType = map.GetType().GetNestedType("MarkerStyle");
            var kindType = map.GetType().GetNestedType("MarkerKind");
            for (int i = 0; i < 2; i++)
            {
                var style = System.Activator.CreateInstance(styleType);
                styleType.GetField("objective").SetValue(style, objectives[i]);
                styleType.GetField("kind").SetValue(style, System.Enum.Parse(kindType, i == 0 ? "Anomaly" : "Signal"));
                styles.Add(style);
            }
            yield return null;
            yield return null;
            var markers = ChartRoot(map).GetComponentsInChildren<Image>().Where(i => i.name.StartsWith("ObjectiveIcon_")).ToArray();
            Assert.That(markers.Any(i => i.sprite == (Sprite)ReadMember(map, "diamond") && i.color.r > .8f && i.color.g < .3f), Is.True);
            Assert.That(markers.Any(i => i.sprite == (Sprite)ReadMember(map, "signal")), Is.True);
            Assert.That(objectives.All(o => !(bool)ReadMember(o, "IsComplete")), Is.True);
            Object.Destroy(CaptureGameplay("navigation-marker-types"));
            styles.Clear();
            yield return null;
            var star = (Sprite)ReadMember(map, "star");
            Assert.That(markers.All(i => i.sprite == star && i.color.g > .6f), Is.True);
            Assert.That(ChartRoot(map).GetComponentsInChildren<Image>().Any(i => i.name.StartsWith("Legend ")), Is.False);
            Assert.That(ChartRoot(map).GetComponentsInChildren<TMP_Text>().Any(t => t.text == "OBJECTIVE"), Is.True,
                "Identify the nearest marker directly without a permanent legend.");
            Object.Destroy(CaptureGameplay("navigation-objective-stars"));
        }

        [UnityTest, Category("Menu"), Category("Surface")]
        public IEnumerator NearbyNavigationSymbolsKeepTheirWorldPositions()
        {
            yield return LoadSurface();
            var player = SurfacePlayer();
            ((Behaviour)player).enabled = false;
            player.transform.rotation = Quaternion.identity;
            var system = (Component)Object.FindFirstObjectByType(GameplayType("ObjectiveSystem"));
            var objectives = SurveyObjectives(system);
            foreach (var objective in objectives)
            {
                var body = objective.GetComponent<Rigidbody>();
                if (body != null) body.isKinematic = true;
                objective.transform.position = player.transform.position;
            }
            var destination = new GameObject("Shared objective and refill location");
            destination.transform.position = player.transform.position;
            var map = SurfaceMap();
            Call(map, "SetSources", player, system, destination.transform);
            yield return new WaitForSecondsRealtime(.7f);
            var markers = ((System.Collections.IEnumerable)ReadMember(map, "objectiveIcons")).Cast<object>().ToArray();
            Assert.That(markers.Length, Is.GreaterThanOrEqualTo(2));
            foreach (var marker in markers)
            {
                var plotted = (Vector2)ReadMember(marker, "point");
                var icon = (Image)ReadMember(marker, "icon");
                Assert.That(Vector2.Distance(icon.rectTransform.anchoredPosition, new Vector2(0, 10) + plotted),
                    Is.LessThan(.01f), icon.name + " must stay on its actual map coordinate.");
            }
            var refill = (Image)ReadMember(map, "returnImage");
            Assert.That(Vector2.Distance(refill.rectTransform.anchoredPosition, new Vector2(0, 10)), Is.LessThan(.01f));
            var text = ChartRoot(map).GetComponentsInChildren<TMP_Text>();
            Assert.That(text.Any(t => t.text == "OBJECTIVE"), Is.True);
            Assert.That(text.Any(t => t.text == "REFILL 0M"), Is.True);
            foreach (var label in text)
            {
                label.ForceMeshUpdate();
                Assert.That(label.isTextTruncated, Is.False, label.name);
                Assert.That(label.text, Is.EqualTo(label.text.ToUpperInvariant()), "Keep the BIOS display uppercase.");
            }
            Assert.That(objectives.All(o => !(bool)ReadMember(o, "IsComplete")), Is.True);
            Object.Destroy(CaptureGameplay("navigation-overlapping-locations"));
            Object.Destroy(destination);
        }

        [UnityTest, Category("Menu"), Category("Surface")]
        public IEnumerator OxygenDialShowsFullHalfLowAndCriticalSupply()
        {
            yield return LoadSurface();
            var player = SurfacePlayer();
            player.GetComponent<Rigidbody>().detectCollisions = false;
            ((Behaviour)player).enabled = false;
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            // This check is for the fixed low-supply warnings. Return warnings are tested separately.
            Call(player, "SetOxygenStation", new object[] { null });
            var map = SurfaceMap();
            var resources = TerminalGameSession.Manager.Resources;
            var supplyRing = (Image)ReadMember(map, "oxygenRing");
            foreach (float fraction in new[] { 1f, .5f, .25f, .1f })
            {
                resources.AddOxygen(resources.OxygenCapacity - resources.OxygenSeconds);
                resources.DrainOxygen(resources.OxygenCapacity * (1 - fraction));
                yield return null;
                yield return null;
                Assert.That(supplyRing.fillAmount * 360, Is.EqualTo(26 + 308 * fraction).Within(.2f));
                Assert.That(((TMP_Text)ReadMember(map, "oxygenText")).text, Is.EqualTo($"{fraction * 100:0}%"));
                Assert.That(((TMP_Text)ReadMember(map, "oxygenState")).text,
                    Is.EqualTo(fraction <= .15f ? "O2 CRITICAL\nFIND REFILL" : fraction <= .3f ? "LOW O2\nFIND REFILL" : "O2 OK"));
                Assert.That(resources.OxygenSeconds, Is.EqualTo(resources.OxygenCapacity * fraction).Within(.01f));
                Object.Destroy(CaptureGameplay("navigation-oxygen-" + Mathf.RoundToInt(fraction * 100)));
            }
        }

        [UnityTest, Category("Menu"), Category("Surface")]
        public IEnumerator ReturnOxygenMarkTracksDistanceAndWarnsBeforeRunningShort()
        {
            yield return LoadSurface();
            var player = SurfacePlayer();
            player.GetComponent<Rigidbody>().detectCollisions = false;
            ((Behaviour)player).enabled = false;
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            var map = SurfaceMap();
            var system = (Component)Object.FindFirstObjectByType(GameplayType("ObjectiveSystem"));
            var resources = TerminalGameSession.Manager.Resources;
            resources.AddOxygen(resources.OxygenCapacity - resources.OxygenSeconds);
            resources.DrainOxygen(resources.OxygenCapacity * .5f);
            float budget = (float)ReadMember(player, "OxygenRangeAtFull");
            var destination = new GameObject("Ship return test");
            Call(map, "SetSources", player, system, destination.transform);
            var mark = (RectTransform)ReadMember(map, "returnOxygenTick");
            var supplyRing = (Image)ReadMember(map, "oxygenRing");
            var state = (TMP_Text)ReadMember(map, "oxygenState");
            Assert.That(ChartRoot(map).GetComponentsInChildren<TMP_Text>(true).Any(t => t.name == "Return oxygen percent"), Is.False);
            Assert.That(ChartRoot(map).GetComponentsInChildren<TMP_Text>().Any(t => t.name == "Return oxygen needed"), Is.False,
                "Only one O2 status should be shown.");
            foreach (float distanceFraction in new[] { .25f, .47f, .6f, 1.2f, .1f })
            {
                destination.transform.position = player.transform.position + Vector3.right * budget * distanceFraction;
                yield return null;
                yield return null;
                float returnAt = Mathf.Max(.3f, distanceFraction + .05f);
                Assert.That(mark.gameObject.activeSelf, Is.EqualTo(returnAt <= 1f));
                if (returnAt <= 1)
                    Assert.That(Mathf.DeltaAngle(mark.localEulerAngles.z, 154 - returnAt * 308), Is.EqualTo(0).Within(.2f));
                Assert.That(supplyRing.fillAmount, Is.EqualTo(.5f).Within(.001f), "Moving the destination must not change the tank reading.");
                Assert.That(resources.OxygenSeconds, Is.EqualTo(resources.OxygenCapacity * .5f).Within(.01f));
                Assert.That(state.text, Is.EqualTo(distanceFraction > .5f ? "RETURN TOO FAR\nFIND REFILL" : distanceFraction >= .45f ? "RETURN NOW" : "RETURN WHEN O2\nREACHES 30%"));
                state.ForceMeshUpdate();
                Assert.That(state.isTextTruncated, Is.False, "Each status must fit the compact O2 panel.");
                Object.Destroy(CaptureGameplay("return-mark-" + Mathf.RoundToInt(distanceFraction * 100)));
            }
            // Walk through the warning levels for the same return trip, without changing its distance.
            destination.transform.position = player.transform.position + Vector3.right * budget * .38f;
            foreach (float supply in new[] { .44f, .42f, .37f, .1f })
            {
                resources.AddOxygen(resources.OxygenCapacity - resources.OxygenSeconds);
                resources.DrainOxygen(resources.OxygenCapacity * (1 - supply));
                yield return null;
                yield return null;
                string expected = supply <= .15f ? "O2 CRITICAL\nFIND REFILL" : supply < .38f ? "RETURN TOO FAR\nFIND REFILL" : supply <= .43f ? "RETURN NOW" : "RETURN WHEN O2\nREACHES 43%";
                Assert.That(state.text, Is.EqualTo(expected));
                state.ForceMeshUpdate();
                Assert.That(state.isTextTruncated, Is.False);
                Assert.That(state.textInfo.lineCount, Is.LessThanOrEqualTo(2));
                Object.Destroy(CaptureGameplay("return-status-supply-" + Mathf.RoundToInt(supply * 100)));
            }
            Object.Destroy(destination);
        }

        [UnityTest, Category("Menu"), Category("Surface")]
        public IEnumerator ReturnOxygenUsesAssignedDestinationOrLastRefillWithoutInventingAShip()
        {
            yield return LoadSurface();
            var player = SurfacePlayer();
            player.GetComponent<Rigidbody>().detectCollisions = false;
            ((Behaviour)player).enabled = false;
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            var map = SurfaceMap();
            var system = (Component)Object.FindFirstObjectByType(GameplayType("ObjectiveSystem"));
            Call(player, "SetOxygenStation", new object[] { null });
            Call(map, "SetSources", player, system, null);
            yield return null;
            yield return null;
            var mark = (RectTransform)ReadMember(map, "returnOxygenTick");
            var distance = (TMP_Text)ReadMember(map, "returnText");
            Assert.That(mark.gameObject.activeSelf, Is.False);
            Assert.That(((TMP_Text)ReadMember(map, "oxygenState")).text, Is.EqualTo("O2 OK"));
            var station = new GameObject("Known refill test");
            station.transform.position = player.transform.position + Vector3.forward * 90;
            Call(player, "SetOxygenStation", station.transform);
            yield return null;
            yield return null;
            Assert.That(mark.gameObject.activeSelf, Is.True);
            Assert.That(distance.text, Is.EqualTo("REFILL 90M"));
            var ship = new GameObject("Assigned ship test");
            ship.transform.position = player.transform.position + Vector3.forward * 180;
            Call(map, "SetSources", player, system, ship.transform);
            yield return null;
            yield return null;
            Assert.That(distance.text, Is.EqualTo("REFILL 180M"));
            Object.Destroy(ship);
            yield return null;
            yield return null;
            Assert.That(distance.text, Is.EqualTo("REFILL 90M"));
            Object.Destroy(station);
            yield return null;
            yield return null;
            Assert.That(mark.gameObject.activeSelf, Is.False);
            Assert.That(distance.text, Is.Empty);
        }

        [UnityTest, Category("Menu"), Category("Surface")]
        public IEnumerator CompactNavigationShowsObjectiveBearingAndKeepsToolCanvasPlacement()
        {
            yield return LoadSurface();
            var player = SurfacePlayer();
            ((Behaviour)player).enabled = false;
            player.transform.rotation = Quaternion.identity;
            var map = SurfaceMap();
            var system = (Component)Object.FindFirstObjectByType(GameplayType("ObjectiveSystem"));
            var objectives = SurveyObjectives(system);
            // The fixture includes a loose drill as well as the two samples. Place
            // every target so scene ordering and physics cannot change the nearest one.
            for (int i = 0; i < objectives.Length; ++i)
            {
                var target = objectives[i];
                if (target.TryGetComponent<Rigidbody>(out var body)) body.isKinematic = true;
                var offset = i == 0 ? Vector3.left * 18 : Vector3.forward * (30 + 10 * (i - 1));
                target.transform.position = player.transform.position + offset;
            }
            yield return new WaitForSecondsRealtime(.7f);
            Assert.AreEqual("18 M", ((TMP_Text)ReadMember(map, "targetDetail")).text);
            var direction = (RectTransform)ReadMember(map, "objectiveDirection");
            Assert.That(Mathf.DeltaAngle(direction.localEulerAngles.z, 90), Is.EqualTo(0).Within(.1f));
            var title = (TMP_Text)ReadMember(map, "targetText");
            var detail = (TMP_Text)ReadMember(map, "targetDetail");
            Assert.That(title.font, Is.SameAs(TerminalUIAssets.Current.font), "Use the same IBM font as the main menu.");
            var titleSlot = (RectTransform)title.transform.parent;
            var distanceSlot = (RectTransform)detail.transform.parent;
            float titleRight = titleSlot.anchoredPosition.x + titleSlot.rect.width / 2;
            float distanceLeft = distanceSlot.anchoredPosition.x - distanceSlot.rect.width / 2;
            Assert.That(distanceLeft - titleRight, Is.InRange(40, 50), "Keep the distance next to the title and direction arrow.");
            Assert.That(Mathf.Abs(distanceSlot.anchoredPosition.y - titleSlot.anchoredPosition.y), Is.LessThan(.1f));
            var image = (RawImage)ReadMember(map, "mapImage");
            var corners = new Vector3[4];
            image.rectTransform.GetWorldCorners(corners);
            Assert.That(Camera.main.WorldToViewportPoint(corners[2]).x - Camera.main.WorldToViewportPoint(corners[0]).x, Is.LessThan(.3f), "Keep navigation compact in the gameplay view.");
            foreach (var label in ChartRoot(map).GetComponentsInChildren<TMP_Text>().Where(t => t.name == "Objective heading" || t.name.StartsWith("Gauge number")))
            {
                label.ForceMeshUpdate();
                Assert.That(label.isTextTruncated, Is.False, label.name + " must fit at the compact size.");
            }
            Object.Destroy(CaptureGameplay("compact-navigation"));

            // On a future tool canvas, the screen must leave its placement to the tool.
            map.GetType().GetField("anchorToScreen", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(map, false);
            var expected = new Vector2(.4f, .6f);
            image.rectTransform.anchorMin = image.rectTransform.anchorMax = expected;
            yield return null;
            yield return null;
            Assert.That(image.rectTransform.anchorMin, Is.EqualTo(expected));
        }

        [UnityTest, Category("Menu"), Category("Surface")]
        public IEnumerator OxygenRefillCannotExceedTankCapacity()
        {
            yield return LoadSurface();
            var tank = TerminalGameSession.Manager.Resources;
            float capacity = tank.OxygenCapacity;
            Assert.Greater(capacity, 0);
            tank.DrainOxygen(capacity * .5f);
            tank.AddOxygen(capacity);
            Assert.AreEqual(capacity, tank.OxygenSeconds, "Partial fill overflow");
            tank.AddOxygen(capacity);
            Assert.AreEqual(capacity, tank.OxygenSeconds, "Repeated refill overflow");
            tank.DrainOxygen(capacity * .91f);
            Assert.That((float)ReadMember(SurfacePlayer(), "OxygenFraction"), Is.EqualTo(.09f).Within(.001f));
            tank.AddOxygen(capacity);
        }

        [UnityTest, Category("Menu"), Category("Surface")]
        public IEnumerator SurfaceAirUsesTimeEvenWhenStationary()
        {
            yield return LoadSurface();
            var player = SurfacePlayer();
            var body = player.GetComponent<Rigidbody>();
            body.detectCollisions = false;
            body.position += Vector3.up * 10;
            var supply = TerminalGameSession.Manager.Resources;
            for (int i = 0; i < 3; i++) yield return new WaitForFixedUpdate();
            float before = supply.OxygenSeconds;
            double start = Time.fixedTimeAsDouble;
            for (int i = 0; i < 12; i++) yield return new WaitForFixedUpdate();
            Assert.That(before - supply.OxygenSeconds, Is.EqualTo(Time.fixedTimeAsDouble - start).Within(.002f));
            body.position += Vector3.right * 60;
            yield return new WaitForFixedUpdate();
            Assert.That(before - supply.OxygenSeconds, Is.EqualTo(Time.fixedTimeAsDouble - start).Within(.002f));
            var pause = Object.FindFirstObjectByType<TerminalPause>();
            pause.Pause();
            before = supply.OxygenSeconds;
            yield return new WaitForSecondsRealtime(.3f);
            Assert.AreEqual(before, supply.OxygenSeconds);
            pause.Resume();
            yield return new WaitForFixedUpdate();
            Assert.That(before - supply.OxygenSeconds, Is.EqualTo(Time.fixedDeltaTime).Within(.002f));
        }

        [UnityTest, Category("Menu"), Category("Surface")]
        public IEnumerator PrototypeTravelSpendsOxygenOnceAndPauseDoesNotCatchUp()
        {
            yield return LoadSurface();
            var player = SurfacePlayer();
            var body = player.GetComponent<Rigidbody>();
            var resources = TerminalGameSession.Manager.Resources;
            TestField(player, "legacyDistanceOxygen", true);
            resources.AddOxygen(resources.OxygenCapacity - resources.OxygenSeconds);
            // Keep this exact-distance check away from collision correction and refill triggers.
            body.detectCollisions = false;
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            float range = SuitRange(player);
            float before = resources.OxygenSeconds;
            body.position += Vector3.right * 5;
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.That(SuitRange(player), Is.EqualTo(range - 5).Within(.02f));
            Assert.That(resources.OxygenSeconds, Is.EqualTo(before - before * 5 / range).Within(.05f));
            var pause = Object.FindFirstObjectByType<TerminalPause>();
            pause.Pause();
            before = resources.OxygenSeconds;
            body.position += Vector3.forward * 10;
            yield return null;
            yield return null;
            pause.Resume();
            yield return new WaitForSecondsRealtime(.4f);
            Assert.That(resources.OxygenSeconds, Is.EqualTo(before).Within(.05f));
            Call(player, "SetGravity", false);
            body.position += Vector3.right * 10;
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.That(resources.OxygenSeconds, Is.EqualTo(before).Within(.05f));
            Assert.That(SurfaceMap().GetComponent<Canvas>().enabled, Is.False);
        }

        [UnityTest, Category("Menu"), Category("Surface")]
        public IEnumerator RefillTriggersUpdateTheSameOxygenAndDial()
        {
            yield return LoadSurface();
            var player = SurfacePlayer();
            var body = player.GetComponent<Rigidbody>();
            var resources = TerminalGameSession.Manager.Resources;
            var stations = Object.FindObjectsByType(GameplayType("ResetOxygen"), FindObjectsSortMode.None).Cast<Component>().ToArray();
            Assert.That(stations.Length, Is.EqualTo(1));
            var secondStation = Object.Instantiate(stations[0].gameObject);
            secondStation.transform.position += Vector3.right * 20;
            stations = new[] { stations[0], secondStation.GetComponent(GameplayType("ResetOxygen")) };
            resources.DrainOxygen(resources.OxygenCapacity * .5f);
            float before = resources.OxygenSeconds;
            // Real trigger overlap, using the actual player collider.
            Call(player, "SetGravity", false);
            body.position = stations[0].GetComponent<Collider>().bounds.center;
            Call(player, "SetGravity", true);
            HoldPlayer(player);
            for (int i = 0; i < 8; i++) yield return new WaitForFixedUpdate();
            yield return null;
            Assert.That(resources.OxygenSeconds, Is.GreaterThan(before).And.LessThanOrEqualTo(resources.OxygenCapacity));
            Assert.That(ReadMember(player, "CurrentOxygenStation"), Is.EqualTo(stations[0].transform));
            var map = SurfaceMap();
            var supplyRing = (Image)ReadMember(map, "oxygenRing");
            float fraction = resources.OxygenSeconds / resources.OxygenCapacity;
            Assert.That(supplyRing.fillAmount * 360, Is.EqualTo(26 + 308 * fraction).Within(.2f));
            Assert.That(((Image)ReadMember(map, "returnImage")).gameObject.activeSelf, Is.True);
            Call(player, "SetGravity", false);
            body.position = stations[1].GetComponent<Collider>().bounds.center;
            Call(player, "SetGravity", true);
            HoldPlayer(player);
            for (int i = 0; i < 4; i++) yield return new WaitForFixedUpdate();
            Assert.That(ReadMember(player, "CurrentOxygenStation"), Is.EqualTo(stations[1].transform));
            resources.AddOxygen(resources.OxygenCapacity - resources.OxygenSeconds);
            for (int i = 0; i < 4; i++) yield return new WaitForFixedUpdate();
            Assert.That(resources.OxygenSeconds, Is.EqualTo(resources.OxygenCapacity).Within(.01f));
            var pause = Object.FindFirstObjectByType<TerminalPause>();
            pause.Pause();
            resources.DrainOxygen(10);
            before = resources.OxygenSeconds;
            Call(player, "ResetDistance");
            Assert.That(resources.OxygenSeconds, Is.EqualTo(before));
            var visitor = new GameObject("Player Body", typeof(BoxCollider));
            stations[0].SendMessage("OnTriggerStay", visitor.GetComponent<Collider>());
            Object.Destroy(visitor);
            Assert.That(resources.OxygenSeconds, Is.EqualTo(before));
        }

        [UnityTest, Category("Menu"), Category("Surface")]
        public IEnumerator MapMarkersFollowCompletionRemovalAndReload()
        {
            yield return LoadSurface();
            var map = SurfaceMap();
            var system = (Component)Object.FindFirstObjectByType(GameplayType("ObjectiveSystem"));
            var objectives = SurveyObjectives(system);
            Assert.That(objectives.Select(o => o.GetType().Name), Is.EquivalentTo(new[]
                { "CollectItemsObjective", "CollectItemsObjective2", "ExcavationDrillObjective" }));
            var collection = objectives.Single(o => o.GetType().Name == "CollectItemsObjective");
            var other = objectives.Single(o => o.GetType().Name == "CollectItemsObjective2");
            for (int phase = 0; phase < 10 && !(bool)ReadMember(collection, "IsComplete"); phase++)
                Call(collection, "AddProgress", 100);
            Assert.That(ReadMember(collection, "IsComplete"), Is.True);
            yield return null;
            yield return null;
            Assert.That(ChartRoot(map).GetComponentsInChildren<Image>().Count(i => i.name.StartsWith("ObjectiveIcon_") && i.gameObject.activeInHierarchy), Is.EqualTo(objectives.Length));
            Assert.That(ChartRoot(map).GetComponentsInChildren<Image>().Count(i => i.name.StartsWith("ObjectiveIcon_") && i.color.a < .8f), Is.EqualTo(1));
            Object.Destroy(other.gameObject);
            yield return null;
            yield return null;
            Assert.That(ChartRoot(map).GetComponentsInChildren<Image>(true).Count(i => i.name.StartsWith("ObjectiveIcon_")),
                Is.EqualTo(objectives.Length - 1), "The removed objective must lose its marker before replacement.");
            var replacement = new GameObject("Replacement objective");
            var objective = replacement.AddComponent(GameplayType("CollectItemsObjective"));
            Call(system, "Register", objective);
            yield return null;
            yield return null;
            Assert.That(ChartRoot(map).GetComponentsInChildren<Image>(true).Count(i => i.name.StartsWith("ObjectiveIcon_")), Is.EqualTo(objectives.Length));
            var oldFace = (Sprite)ReadMember(map, "disc");
            var oldTexture = oldFace.texture;
            Object.Destroy(SurfacePlayer().gameObject);
            yield return null;
            yield return null;
            Assert.That(map.GetComponent<Canvas>().enabled, Is.False);
            yield return LoadSurface();
            Assert.That(oldTexture == null && oldFace == null, Is.True);
            Assert.That(Object.FindObjectsByType(GameplayType("Minimap"), FindObjectsSortMode.None).Length, Is.EqualTo(1));
        }

        [UnityTest, Category("Menu"), Category("Surface")]
        public IEnumerator SurfaceOxygenFailureRestartsTheSurface()
        {
            yield return LoadSurface();
            yield return Press(UnityEngine.InputSystem.Key.M);
            Assert.That(TerminalToolInput.BlocksInput, Is.True);
            var player = SurfacePlayer();
            player.GetComponent<Rigidbody>().position += Vector3.up * 5;
            TerminalGameSession.Manager.Resources.DrainOxygen(TerminalGameSession.Manager.Resources.OxygenCapacity);
            float deadline = Time.realtimeSinceStartup + 20;
            while (SceneManager.GetActiveScene().name != "GameOverScene" && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("GameOverScene"));
            Assert.That(TerminalGameSession.Manager.Resources.OxygenSeconds, Is.Zero);
            Assert.That(Object.FindObjectsByType(GameplayType("Minimap"), FindObjectsSortMode.None).Length, Is.Zero);
            Assert.That(TerminalToolInput.BlocksInput, Is.False);
            yield return WaitForFailureChoices();
            var restart = Object.FindObjectsByType<TerminalButton>(FindObjectsSortMode.None).First(b => b.name.Contains("RESTART SURVEY"));
            restart.onClick.Invoke();
            yield return new WaitForSecondsRealtime(2.5f);
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("ObjectiveCheck"));
            Assert.That(TerminalGameSession.Manager.Phase, Is.EqualTo(GameManager.GamePhase.PlanetaryExploration));
            Assert.That(TerminalShipIntro.IsActive, Is.False);
            Assert.That(TerminalGameSession.Manager.Resources.OxygenSeconds, Is.GreaterThan(299));
            var station = (Transform)ReadMember(SurfacePlayer(), "CurrentOxygenStation");
            Assert.That(station == null || station.gameObject.scene == SceneManager.GetActiveScene(), Is.True,
                "Any refill contact after restart must belong to the new scene.");
        }

        [UnityTest, Category("Menu"), Category("Surface")]
        public IEnumerator SurfaceNewRunClearsOxygenStationAndObjectives()
        {
            yield return LoadSurface();
            var player = SurfacePlayer();
            var system = (Component)Object.FindFirstObjectByType(GameplayType("ObjectiveSystem"));
            Call(player, "SetOxygenStation", player.transform);
            Call(SurveyObjectives(system)[0], "AddProgress", 100);
            TerminalGameSession.Manager.Resources.DrainOxygen(100);
            TerminalGameSession.StartNewRun();
            Assert.That(ReadMember(player, "CurrentOxygenStation"), Is.Null);
            Assert.That(TerminalGameSession.Manager.Resources.OxygenSeconds, Is.EqualTo(300));
            Assert.That(SurveyObjectives(system).All(o => !(bool)ReadMember(o, "IsComplete")), Is.True);
            yield return null;
            Assert.That(SurfaceMap().GetComponent<Canvas>().enabled, Is.False);
            TerminalGameSession.ShipReady();
            TerminalGameSession.Manager.EnterPlanetaryExploration();
            yield return null;
            yield return null;
            Assert.That(SurfaceMap().GetComponent<Canvas>().enabled, Is.True);
        }

        [UnityTest, Category("Menu"), Category("Surface")]
        public IEnumerator NavigationWorksWithoutAnObjectiveList()
        {
            yield return LoadSurface();
            Object.Destroy(Object.FindFirstObjectByType(GameplayType("ObjectiveSystem")));
            yield return null;
            Assert.That(Object.FindFirstObjectByType(GameplayType("ObjectiveSystem")), Is.Null);
            Assert.That(SurfaceMap().GetComponent<Canvas>().enabled, Is.True);
            Assert.That(Camera.main.name, Is.EqualTo("Player Camera"));
            var pause = Object.FindFirstObjectByType<TerminalPause>();
            pause.Pause();
            yield return null;
            Assert.That(SurfaceMap().GetComponent<Canvas>().enabled, Is.False);
            Object.Destroy(CaptureGameplay("surface-terrain-pause"));
        }
        [UnityTest, Category("Menu"), Category("Surface"), Category("Landing")]
        public IEnumerator AdditiveLandingKeepsShipProgressAndSelectsSurfaceObjectives()
        {
            yield return LoadSurface("AcidSprings");
            var planets = (Component)Object.FindAnyObjectByType(GameplayType("PlanetManager"));
            var ship = planets.gameObject.scene;
            var catalog = (System.Collections.IList)ReadMember(planets, "planets");
            var firstPlanet = (Component)catalog[0];
            var waveform = firstPlanet.GetType().GetField("waveformComplete");
            waveform.SetValue(firstPlanet, true);
            var map = SurfaceMap();
            var surface = (Component)ReadMember(map, "objectiveSystem");
            Assert.That(ship.name, Is.EqualTo(TerminalShipIntro.ShipScene));
            Assert.That(surface.gameObject.scene.name, Is.EqualTo("AcidSprings"));
            Assert.That(SurveyObjectives(surface).Length, Is.GreaterThan(0));
            Assert.That(SurveyObjectives(surface).All(o => o.gameObject.scene == surface.gameObject.scene), Is.True);
            Assert.That(TerminalGameSession.RestartScene, Is.EqualTo(TerminalShipIntro.ShipScene));
            Assert.That(map.GetComponent<Canvas>().enabled, Is.True);
            yield return Press(UnityEngine.InputSystem.Key.M);
            Assert.That((bool)ReadMember(map, "TrackerOpen"), Is.True);
            var pause = Object.FindFirstObjectByType<TerminalPause>();
            pause.Pause();
            yield return null;
            Assert.That((bool)ReadMember(map, "TrackerOpen"), Is.False);
            pause.Resume();
            TerminalGameSession.Manager.Resources.DrainOxygen(10);
            float oxygen = TerminalGameSession.Manager.Resources.OxygenSeconds;
            GameplayType("SceneSwap").GetMethod("ReturnToShip").Invoke(null, null);
            float deadline = Time.realtimeSinceStartup + 10;
            while ((bool)GameplayType("SceneSwap").GetProperty("IsBusy").GetValue(null) && Time.realtimeSinceStartup < deadline)
                yield return null;
            yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(TerminalShipIntro.ShipScene));
            Assert.That(TerminalGameSession.Manager.Phase, Is.EqualTo(GameManager.GamePhase.SystemExploration));
            Assert.That(TerminalGameSession.Manager.Resources.OxygenSeconds, Is.EqualTo(oxygen).Within(.1f));
            Assert.That((bool)waveform.GetValue(firstPlanet), Is.True, "The ship must retain its survey data.");
            Assert.That(map.GetComponent<Canvas>().enabled, Is.False);
            Assert.That((bool)GameplayType("SceneSwap").GetProperty("IsIdle").GetValue(null), Is.True);
        }
    }
}
