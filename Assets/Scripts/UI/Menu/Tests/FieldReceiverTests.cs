using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace SilentSuns.Menu.Tests
{
    public partial class TerminalMenuTests
    {
        [UnityTest, Category("Surface"), Category("Tracker")]
        public IEnumerator ReceiverReturnAt35PercentFitsWithoutScrolling()
        {
            yield return LoadSurface();
            var map = SurfaceMap();
            var player = SurfacePlayer();
            var system = (Component)Object.FindFirstObjectByType(GameplayType("ObjectiveSystem"));
            var destination = new GameObject("Oxygen return point");
            var state = (TMPro.TMP_Text)ReadMember(map, "oxygenState");
            var window = state.rectTransform.parent.GetComponent(GameplayType("ReceiverTextWindow"));
            float normalSize = state.fontSize;
            try
            {
                // The receiver adds a 5% reserve to the 30% walk back.
                destination.transform.position = player.transform.position +
                    Vector3.right * (.3f * (float)ReadMember(player, "OxygenRangeAtFull"));
                Call(map, "SetSources", player, system, destination.transform);
                yield return null;
                yield return null;
                state.ForceMeshUpdate();
                Assert.AreEqual("RETURN WHEN O2\nREACHES 35%", state.text);
                Assert.AreEqual(2, state.textInfo.lineCount);
                Assert.LessOrEqual(state.preferredWidth, ((RectTransform)window.transform).rect.width);
                Assert.AreEqual(0f, (float)ReadMember(window, "travel"));
                Assert.AreEqual(0f, state.rectTransform.anchoredPosition.x);

                state.fontSize = normalSize * 1.25f;
                yield return null;
                Assert.Greater((float)ReadMember(window, "travel"), 0f, "Larger text still needs to pan.");
            }
            finally
            {
                state.fontSize = normalSize;
                Object.Destroy(destination);
            }
        }

        [UnityTest, Category("Surface"), Category("Tracker")]
        public IEnumerator ReceiverPinsRealAcidSpringsTasksOverLocalTerrain()
        {
            yield return LoadSurface("AcidSprings");
            var map = SurfaceMap();
            var player = (Behaviour)SurfacePlayer();
            var camera = Camera.main;
            var system = (Component)ReadMember(map, "objectiveSystem");
            var tasks = SurveyObjectives(system);
            var drill = tasks.First(o => o.GetType().Name == "ExcavationDrillObjective");
            var ph = tasks.First(o => o.GetType().Name == "PHAnalysisMinigame");
            var terrain = Object.FindFirstObjectByType<Terrain>();
            var resources = TerminalGameSession.Manager.Resources;
            var panel = (GameObject)ReadMember(map, "trackerPanel");
            var chart = ChartRoot(map);
            var topo = ReadMember(map, "topography");
            var plot = (UnityEngine.UI.RawImage)ReadMember(topo, "image");
            var body = player.GetComponent<Rigidbody>();
            player.enabled = false;
            body.interpolation = RigidbodyInterpolation.None;
            camera.aspect = 16f/9;
            void Position(Vector3 point, float yaw)
            {
                point.y = terrain.transform.position.y + terrain.SampleHeight(point) + 1.3f;
                body.position = player.transform.position = point;
                player.transform.rotation = Quaternion.Euler(0, yaw, 0);
                camera.transform.rotation = Quaternion.Euler(38, yaw, 0);
                Physics.SyncTransforms();
            }
            void CheckLabels(GameObject root)
            {
                foreach (var label in root.GetComponentsInChildren<TMPro.TMP_Text>())
                {
                    label.ForceMeshUpdate();
                    Assert.IsFalse(label.isTextTruncated, label.name + "  " + label.text);
                }
            }
            // Use the actual station positions, ground mesh and oxygen return route.
            Position(drill.transform.position + new Vector3(13,0,-16), 0);
            resources.AddOxygen(resources.OxygenCapacity - resources.OxygenSeconds);
            resources.DrainOxygen(resources.OxygenCapacity * .32f);
            for (int i = 0; i < 38; i++) yield return null;
            Assert.IsTrue(plot.isActiveAndEnabled);
            Object.Destroy(CaptureGameplay("Field-dive"));
            CheckLabels(chart);
            yield return Press(Key.M);
            yield return new WaitForSecondsRealtime(.22f);
            void Focus(string name) => UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(
                panel.GetComponentsInChildren<UnityEngine.UI.Button>().Single(b=>b.name == name).gameObject);
            Focus("Track Objective");
            yield return null;
            Object.Destroy(CaptureGameplay("Field-categories"));
            CheckLabels(panel);
            yield return Press(Key.Enter);
            var button = panel.GetComponentsInChildren<UnityEngine.UI.Button>().Single(b=>b.name == TaskRowName(ph));
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(button.gameObject);
            yield return null;
            Object.Destroy(CaptureGameplay("Field-tasks"));
            var rows = panel.GetComponentsInChildren<UnityEngine.UI.Button>();
            var labels = rows.Select(b=>b.GetComponentInChildren<TMPro.TMP_Text>().text).ToList();
            Focus("More tasks");
            yield return Press(Key.Enter);
            yield return null;
            CheckLabels(panel);
            Object.Destroy(CaptureGameplay("Field-tasks-more"));
            labels.AddRange(panel.GetComponentsInChildren<UnityEngine.UI.Button>()
                .Select(b=>b.GetComponentInChildren<TMPro.TMP_Text>().text));
            CollectionAssert.IsSubsetOf(new[] { "EXCAVATION", "WATER ACIDITY", "SAMPLE STORAGE",
                "AIR COMPOSITION", "PLANET SAMPLE", "SPRING TEMPERATURE", "GEOTHERMAL PLANT" }, labels);
            Focus("More tasks");
            yield return Press(Key.Enter);
            Focus(TaskRowName(ph));
            yield return null;
            rows = panel.GetComponentsInChildren<UnityEngine.UI.Button>();
            button = rows.Single(b=>b.name == TaskRowName(ph));
            Assert.IsFalse(rows.Single(b=>b.name=="Back to categories").transform.Find("Direction")
                .GetComponent<UnityEngine.UI.Image>().enabled);
            void CheckPointer()
            {
                var pointer = button.transform.Find("Direction");
                Vector3 toTask = player.transform.InverseTransformDirection(ph.transform.position - player.transform.position);
                Vector3 expected = new Vector3(toTask.x, toTask.z, 0).normalized;
                Assert.Greater(Vector3.Dot(pointer.localRotation * Vector3.up, expected), .9999f);
            }
            CheckPointer();
            player.transform.rotation = Quaternion.Euler(0, 120, 0);
            yield return null;
            yield return null;
            CheckPointer();
            Object.Destroy(CaptureGameplay("Field-tasks-turned"));
            player.transform.rotation = Quaternion.identity;
            yield return null;
            CheckLabels(panel);
            yield return Press(Key.Enter);
            yield return new WaitForSecondsRealtime(.24f);
            Assert.AreSame(ph,ReadMember(map,"pinnedObjective"));
            Object.Destroy(CaptureGameplay("Field-acidity"));
            CheckLabels(chart);
            Position(ph.transform.position + new Vector3(-14,0,13), 97);
            for(int i=0;i<38;i++) yield return null;
            Object.Destroy(CaptureGameplay("Field-ridges"));
            CheckLabels(chart);
            var marker = chart.GetComponentsInChildren<UnityEngine.UI.Image>().Single(
                i=>i.name=="ObjectiveIcon_"+ReadMember(ph,"Title"));
            var center = (Vector3)ReadMember(topo,"drawnCenter");
            float width = (float)ReadMember(topo,"halfWidth") * 2;
            Vector3 offset = ph.transform.position - center;
            var pixel = new Vector3(offset.x,offset.z,0) * (plot.rectTransform.rect.width/width);
            var expected = plot.rectTransform.TransformPoint(pixel);
            Assert.That(Vector3.Distance(marker.transform.position, expected),Is.LessThan(.01f),
                "The actual station should line up with its coordinates on the turned terrain.");
            yield return Press(Key.M);
            Focus("Track Sample");
            yield return Press(Key.Enter);
            yield return null;
            Object.Destroy(CaptureGameplay("Field-samples"));
            Focus("Choose category nearest");
            yield return Press(Key.Enter);
            yield return null;
            Assert.AreEqual("PLANET SAMPLE",((TMPro.TMP_Text)ReadMember(map,"targetText")).text);
            Assert.IsNull(ReadMember(map,"pinnedObjective"));
            var samples = tasks.Where(o=>o.GetType().Name == "SampleItem").ToArray();
            Assert.AreEqual(2, samples.Length);
            var other = samples.OrderByDescending(o=>(o.transform.position - player.transform.position).sqrMagnitude).First();
            Position(other.transform.position + Vector3.right*2, 0);
            yield return null;
            yield return null;
            Assert.AreSame(other,ReadMember(ReadMember(map,"nearestMarker"),"objective"));
            yield return Press(Key.M);
            Focus("Track Refill");
            yield return Press(Key.Enter);
            var home = panel.GetComponentsInChildren<UnityEngine.UI.Button>().Single(b=>b.name.StartsWith("Choose supply "));
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(home.gameObject);
            yield return Press(Key.Enter);
            yield return null;
            Assert.AreEqual("LANDER",((TMPro.TMP_Text)ReadMember(map,"targetText")).text);
            Assert.IsNull(ReadMember(map, "pinnedObjective"));
        }

        [UnityTest, Category("Surface")]
        public IEnumerator HandheldReceiverOnAcidSprings()
        {
            yield return LoadSurface("AcidSprings");
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                Assert.Ignore("Receiver optics require a graphics device.");
            var map = SurfaceMap();
            var player = SurfacePlayer();
            var cam = Camera.main;
            cam.aspect = 16f / 9;
            var receiver = map.transform.Find("Field receiver");
            Assert.IsNotNull(receiver);
            var screen = receiver.GetComponentInChildren<TubeGlass>(true);
            Assert.IsNotNull(screen);
            Assert.AreSame(ReadMember(map, "chart"), screen.GetComponent<Renderer>().sharedMaterial.mainTexture);
            Assert.IsFalse(receiver.GetComponentsInChildren<Collider>(true).Any(c => c.enabled));
            void Look(float pitch)
            {
                TestField(player, "cameraXRotation", pitch);
                cam.transform.localRotation = Quaternion.Euler(pitch,0,0);
            }
            var tank = TerminalGameSession.Manager.Resources;
            tank.DrainOxygen(tank.OxygenCapacity * .32f);
            Look(0);
            yield return new WaitForSeconds(.4f);
            Object.Destroy(CaptureGameplay("Receiver-forward"));
            Look(38);
            yield return new WaitForSeconds(.4f);
            Object.Destroy(CaptureGameplay("Receiver-down"));
            Assert.IsFalse(TerminalToolInput.BlocksInput);
            Assert.IsTrue(screen.isActiveAndEnabled);
            var controls = new[] {"TaskKey", "BackKey", "ModeKey"}.Select(id => receiver.Find(id)).ToArray();
            foreach (float aspect in new[] { 4f / 3, 16f / 9, 21f / 9 })
            {
                cam.aspect = aspect;
                yield return null;
                yield return null;
                foreach (var control in controls)
                {
                    var pos = cam.WorldToViewportPoint(control.position);
                    Assert.That(pos.x, Is.InRange(.08f,.92f));
                    Assert.That(pos.y, Is.InRange(.1f,.5f));
                }
                Assert.That(cam.WorldToViewportPoint(screen.transform.position).x, Is.EqualTo(.5f).Within(.01f));
                foreach (var uv in new[] { Vector2.zero, Vector2.up, Vector2.right, Vector2.one })
                {
                    Vector3 p = cam.WorldToViewportPoint(screen.WorldPoint(uv));
                    Assert.That(p.x, Is.InRange(.24f, .76f));
                    Assert.That(p.y, Is.InRange(.16f, .5f));
                    Assert.Greater(p.z, cam.nearClipPlane);
                }
            }
            cam.aspect = 16f / 9;
            yield return Press(Key.M);
            yield return new WaitForSeconds(.3f);
            Object.Destroy(CaptureGameplay("Receiver-tracker"));
            Assert.IsTrue((bool)ReadMember(map, "TrackerOpen"));
            Assert.IsTrue(receiver.gameObject.activeInHierarchy);
            yield return Press(Key.M);
            Look(82);
            yield return new WaitForSeconds(.35f);
            Object.Destroy(CaptureGameplay("Receiver-belt"));
            // The case is now mounted at the waist. Keep the sight line
            // clear for ground interactions and turn off the display.
            Assert.IsFalse(screen.gameObject.activeInHierarchy);
            Assert.Less(cam.WorldToViewportPoint(screen.transform.position).y,.4f);
            yield return Press(Key.N);
            yield return new WaitForSeconds(.75f);
            // Looking at the ground parks the receiver automatically.
            // The first explicit press draws it there, the second stows it.
            Assert.IsTrue((bool)ReadMember(map, "Raised"));
            Assert.IsTrue(screen.gameObject.activeInHierarchy);
            yield return Press(Key.N);
            yield return new WaitForSeconds(.75f);
            Assert.IsFalse((bool)ReadMember(map, "Raised"));
            Assert.IsFalse(receiver.Find("Survey tube").gameObject.activeInHierarchy);
            Assert.IsFalse(map.GetComponent<Canvas>().enabled);
            Assert.IsFalse(TerminalToolInput.BlocksInput);
        }
    }
}
