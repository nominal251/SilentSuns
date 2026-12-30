using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SilentSuns.Menu.Tests
{
    public partial class TerminalMenuTests
    {
        private static void ChooseTracker(Component map, string mode) => Call(map, "SelectTracker",
            System.Enum.Parse(map.GetType().GetNestedType("TrackerMode"), mode));

        [UnityTest, Category("Menu"), Category("Surface"), Category("Tracker")]
        public IEnumerator ReceiverReadoutsPanToBothEndsWithoutWrapping()
        {
            yield return LoadSurface();
            var map = SurfaceMap();
            var panel = (GameObject)ReadMember(map, "trackerPanel");
            void Check(TMP_Text label)
            {
                var slot = label.transform.parent;
                Assert.IsNotNull(slot.GetComponent<RectMask2D>());
                var scroll = slot.GetComponent(GameplayType("ReceiverTextWindow"));
                var update = scroll.GetType().GetMethod("LateUpdate", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                label.text = "EASTERN BASIN ATMOSPHERIC COMPOSITION TEST";
                update.Invoke(scroll, null);
                float travel = (float)ReadMember(scroll, "travel");
                Assert.Greater(travel, 100f);
                float Sample(float seconds)
                {
                    TestField(scroll, "started", Time.unscaledTime - seconds);
                    update.Invoke(scroll, null);
                    return label.rectTransform.anchoredPosition.x;
                }
                float leg = 1.05f + travel / 44f;
                Assert.AreEqual(travel/2, Sample(.85f), .1f);
                Assert.AreEqual(-travel/2, Sample(leg), .1f);
                Assert.AreEqual(-travel/2, Sample(leg+.9f), .1f);
                Assert.AreEqual(0, Sample(leg + 1.05f + travel/88f), .1f);
                Assert.AreEqual(travel/2, Sample(2*leg), .1f);
                label.text = "O2";
                Assert.AreEqual(0, Sample(2f), .1f);
                Assert.IsFalse(label.enableAutoSizing);
            }
            Check((TMP_Text)ReadMember(map,"oxygenState"));
            Check((TMP_Text)ReadMember(map,"targetText"));
            yield return Press(Key.M);
            yield return WaitForReceiver(map);
            Check(panel.GetComponentInChildren<Button>().GetComponentInChildren<TMP_Text>());
        }

        [UnityTest, Category("Surface"), Category("Tracker")]
        public IEnumerator ReceiverKeysSelectGoBackAndCancelCleanly()
        {
            yield return LoadSurface("AcidSprings");
            var map = SurfaceMap();
            var panel = (GameObject)ReadMember(map, "trackerPanel");
            var receiver = map.transform.Find("Field receiver");
            var view = Camera.main;
            var mode = receiver.Find("ModeKey");
            var rest = mode.localPosition;
            IEnumerator ClickKey(string id)
            {
                Vector2 pos = view.WorldToScreenPoint(receiver.Find(id).position);
                InputSystem.QueueStateEvent(mouse, new MouseState { position = pos });
                yield return null;
                var target = receiver.Find(id);
                var selected = EventSystem.current.currentSelectedGameObject;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = pos }.WithButton(MouseButton.Left));
                yield return null;
                Assert.IsTrue(ReadMember(map, "movingKey") != null || ReadMember(map, "waitingKey") != null,
                    $"{id} at {view.WorldToScreenPoint(target.position)} missed by {Mouse.current.position.ReadValue()} on {selected} at {pos}");
                InputSystem.QueueStateEvent(mouse, new MouseState { position = pos });
                yield return null;
                yield return WaitForReceiver(map);
            }

            yield return Press(Key.M);
            yield return WaitForReceiver(map);
            EventSystem.current.SetSelectedGameObject(TrackerRow(panel, "Track Objective").gameObject);
            yield return ClickKey("ModeKey");
            Assert.That(TaskRows(panel), Is.Not.Empty, $"Expected tasks, open={panel.activeSelf}, category={ReadMember(map, "browsing")}");
            yield return ClickKey("BackKey");
            Assert.That(TaskRows(panel), Is.Empty);
            Assert.That(panel.activeInHierarchy, Is.True);
            yield return ClickKey("TaskKey");
            Assert.IsFalse((bool)ReadMember(map, "TrackerOpen"));

            // A second click on the outgoing page must not select a different item.
            yield return Press(Key.M);
            yield return WaitForReceiver(map);
            var enter = TrackerRow(panel, "Track Objective");
            enter.onClick.Invoke();
            TrackerRow(panel, "Choose nearest").onClick.Invoke();
            Assert.That(TaskRows(panel), Is.Empty);
            yield return WaitForReceiver(map);
            Assert.That(TaskRows(panel), Is.Not.Empty);
            var previous = ReadMember(map, "SelectedTracker");
            TrackerRow(panel, "Choose category nearest").onClick.Invoke();
            TerminalToolInput.CloseActive();
            yield return new WaitForSeconds(.45f);
            Assert.That(ReadMember(map, "SelectedTracker"), Is.EqualTo(previous));
            Assert.AreEqual(rest, mode.localPosition);
            Assert.IsFalse(TerminalToolInput.BlocksInput);

            GamePreferences.SetReducedMotion(true);
            yield return Press(Key.M);
            Assert.IsTrue(panel.activeInHierarchy);
            TrackerRow(panel, "Track Objective").onClick.Invoke();
            Assert.That(TaskRows(panel), Is.Not.Empty);
            Assert.IsNull(ReadMember(map, "waitingKey"));
            TerminalToolInput.CloseActive();
        }

        private static IEnumerator WaitForReceiver(object map)
        {
            float limit = Time.realtimeSinceStartup + 2f;
            while (ReadMember(map, "movingKey") != null || ReadMember(map, "waitingKey") != null)
            {
                Assert.Less(Time.realtimeSinceStartup, limit, "Receiver did not release the key.");
                yield return null;
            }
        }

        private static string TaskRowName(Component objective) => "Choose task " + objective.GetEntityId();

        private static Button TrackerRow(GameObject panel, string name) =>
            panel.GetComponentsInChildren<Button>().Single(b => b.name == name);

        private static string[] TaskRows(GameObject panel) => panel.GetComponentsInChildren<Button>()
            .Where(b => b.name.StartsWith("Choose task ")).Select(b => b.name).ToArray();

        private static void StyleTracker(Component map, Component objective, string kind)
        {
            var styleType = map.GetType().GetNestedType("MarkerStyle");
            var style = System.Activator.CreateInstance(styleType);
            styleType.GetField("objective").SetValue(style, objective);
            styleType.GetField("kind").SetValue(style, System.Enum.Parse(map.GetType().GetNestedType("MarkerKind"), kind));
            ((IList)ReadMember(map, "markerStyles")).Add(style);
        }

        [UnityTest, Category("Menu"), Category("Surface"), Category("Tracker")]
        public IEnumerator TrackerRowsReceiveClicksAndPauseRestoresGameplayInput()
        {
            yield return LoadSurface();
            var map = SurfaceMap();
            var player = SurfacePlayer();
            var system = (Component)Object.FindFirstObjectByType(GameplayType("ObjectiveSystem"));
            var objectives = SurveyObjectives(system);
            var anomaly = objectives.Single(o => o.GetType().Name == "CollectItemsObjective");
            StyleTracker(map, anomaly, "Anomaly");
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            yield return Press(Key.M);
            yield return WaitForReceiver(map);
            // An unfocused batch editor may refuse cursor locking. Restore what it actually had.
            var savedLock = (CursorLockMode)typeof(TerminalToolInput).GetField("previousLock",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).GetValue(null);
            yield return new WaitForSecondsRealtime(.2f);
            Assert.That((bool)ReadMember(map, "TrackerOpen"), Is.True);
            Assert.That(Cursor.lockState, Is.EqualTo(CursorLockMode.None));
            Assert.That(Cursor.visible, Is.True);
            Assert.That(Time.timeScale, Is.EqualTo(1));
            Assert.That(map.GetComponent<Canvas>().enabled, Is.True);
            Assert.That(TerminalToolInput.BlocksInput, Is.True);
            player.GetComponent<Rigidbody>().detectCollisions = false;
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            float oxygenBefore = TerminalGameSession.Manager.Resources.OxygenSeconds;
            double airStart = Time.fixedTimeAsDouble;
            player.GetComponent<Rigidbody>().position += Vector3.forward * 2;
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.That(oxygenBefore - TerminalGameSession.Manager.Resources.OxygenSeconds,
                Is.EqualTo(Time.fixedTimeAsDouble - airStart).Within(.002f),
                "The selector holds controls, not world movement or its oxygen cost.");
            var panel = (GameObject)ReadMember(map, "trackerPanel");
            var buttons = panel.GetComponentsInChildren<Button>();
            Assert.That(buttons.Count(b => b.name == "Choose nearest"), Is.EqualTo(1));
            Assert.That(TaskRows(panel), Is.Empty, "The first screen lists categories.");
            Assert.That(buttons.Any(b => b.name == "Track Objective"), Is.True);
            Assert.That(panel.GetComponent<RectTransform>().rect.size, Is.EqualTo(new Vector2(640, 480)));
            foreach (var label in panel.GetComponentsInChildren<TMP_Text>())
            {
                label.ForceMeshUpdate();
                Assert.That(label.isTextTruncated, Is.False, label.name);
                Assert.That(label.font, Is.SameAs(TerminalUIAssets.Current.font));
                Assert.That(label.text, Is.EqualTo(label.text.ToUpperInvariant()));
            }
            Object.Destroy(CaptureGameplay("tracker-selector"));
            Quaternion before = player.transform.rotation;
            InputSystem.QueueStateEvent(mouse, new MouseState { delta = new Vector2(100, 30) });
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
            yield return null;
            yield return null;
            Assert.That(Quaternion.Angle(before, player.transform.rotation), Is.LessThan(.01f));
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            TrackerRow(panel, "Track Anomaly").onClick.Invoke();
            yield return WaitForReceiver(map);
            Assert.That((bool)ReadMember(map, "TrackerOpen"), Is.True);
            CollectionAssert.AreEqual(new[] { TaskRowName(anomaly) }, TaskRows(panel));
            // Click near the right edge, away from the label and icon: the whole row works.
            var button = TrackerRow(panel, TaskRowName(anomaly));
            var rect = (RectTransform)button.transform;
            Canvas.ForceUpdateCanvases();
            Vector2 point = RectTransformUtility.WorldToScreenPoint(map.GetComponent<Canvas>().worldCamera, rect.TransformPoint(new Vector3(240, 0, 0)));
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = point }, hits);
            Assert.That(hits.Count, Is.GreaterThan(0));
            Assert.That(hits[0].gameObject.GetComponentInParent<Button>(), Is.SameAs(button));
            InputSystem.QueueStateEvent(mouse, new MouseState { position = point });
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = point }.WithButton(MouseButton.Left));
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = point });
            yield return null;
            yield return null;
            yield return WaitForReceiver(map);
            Assert.That((bool)ReadMember(map, "TrackerOpen"), Is.False);
            Assert.That(ReadMember(map, "SelectedTracker").ToString(), Is.EqualTo("Anomaly"));
            Assert.That(ReadMember(map, "pinnedObjective"), Is.SameAs(anomaly));
            Assert.That(Cursor.lockState, Is.EqualTo(savedLock));
            Assert.That(Cursor.visible, Is.False);
            Assert.That(map.GetComponent<GraphicRaycaster>().enabled, Is.False);
            Assert.That(TerminalToolInput.BlocksInput, Is.False);
            Object.Destroy(CaptureGameplay("tracker-anomaly"));
            yield return Press(Key.M);
            yield return WaitForReceiver(map);
            TrackerRow(panel, "Track Objective").onClick.Invoke();
            yield return WaitForReceiver(map);
            CollectionAssert.AreEquivalent(objectives.Where(o => o != anomaly).Select(TaskRowName), TaskRows(panel));
            yield return Press(Key.M);
            yield return WaitForReceiver(map);
            Assert.That((bool)ReadMember(map, "TrackerOpen"), Is.False);
            Assert.That(ReadMember(map, "SelectedTracker").ToString(), Is.EqualTo("Anomaly"));
            Assert.That(ReadMember(map, "pinnedObjective"), Is.SameAs(anomaly), "M closes without changing the destination.");
            yield return Press(Key.M);
            yield return WaitForReceiver(map);
            Assert.That(TaskRows(panel), Is.Empty, "M reopens at the category list.");
            Assert.That(TrackerRow(panel, "Choose nearest"), Is.Not.Null);
            yield return Press(Key.Escape);
            var pause = Object.FindFirstObjectByType<TerminalPause>();
            Assert.That(pause.IsPaused, Is.True);
            Assert.That((bool)ReadMember(map, "TrackerOpen"), Is.False);
            Assert.That(map.GetComponent<Canvas>().enabled, Is.False);
            yield return Press(Key.M);
            yield return WaitForReceiver(map);
            Assert.That((bool)ReadMember(map, "TrackerOpen"), Is.False, "M cannot open behind pause/settings.");
            pause.Resume();
            yield return new WaitForSecondsRealtime(.4f);
            Assert.That(Cursor.lockState, Is.EqualTo(savedLock));
            Assert.That(Cursor.visible, Is.False);
            Assert.That(map.GetComponent<Canvas>().enabled, Is.True);
        }

        [UnityTest, Category("Menu"), Category("Surface"), Category("Tracker")]
        public IEnumerator TrackerNearestOverallIncludesAnomaliesWhileObjectiveAutoExcludesThem()
        {
            yield return LoadSurface();
            var map = SurfaceMap();
            var player = SurfacePlayer();
            ((Behaviour)player).enabled = false;
            var system = (Component)Object.FindFirstObjectByType(GameplayType("ObjectiveSystem"));
            var objectives = SurveyObjectives(system);
            var anomaly = objectives.Single(o => o.GetType().Name == "CollectItemsObjective");
            var signal = objectives.Single(o => o.GetType().Name == "CollectItemsObjective2");
            var drill = objectives.Single(o => o.GetType().Name == "ExcavationDrillObjective");
            StyleTracker(map, anomaly, "Anomaly");
            StyleTracker(map, signal, "Signal");
            drill.GetComponent<Rigidbody>().isKinematic = true;
            anomaly.transform.position = player.transform.position + Vector3.left * 7;
            signal.transform.position = player.transform.position + Vector3.right * 16;
            drill.transform.position = player.transform.position + Vector3.forward * 30;
            var panel = (GameObject)ReadMember(map, "trackerPanel");
            var title = (TMP_Text)ReadMember(map, "targetText");
            void Click(string name) => TrackerRow(panel, name).onClick.Invoke();
            void CheckNearest(string mode, Component task)
            {
                Assert.That((bool)ReadMember(map, "TrackerOpen"), Is.False);
                Assert.That(ReadMember(map, "SelectedTracker").ToString(), Is.EqualTo(mode));
                Assert.That(ReadMember(map, "pinnedObjective"), Is.Null);
                Assert.That(title.text, Is.EqualTo(((string)ReadMember(task, "TrackerLabel")).ToUpperInvariant()));
            }

            yield return Press(Key.M);
            yield return WaitForReceiver(map);
            Click("Choose nearest");
            yield return null;
            CheckNearest("Overall", anomaly);
            yield return Press(Key.M);
            yield return WaitForReceiver(map);
            Click("Track Signal");
            yield return null;
            CollectionAssert.AreEqual(new[] { TaskRowName(signal) }, TaskRows(panel));
            Click("Back to categories");
            yield return null;
            Assert.That(ReadMember(map, "SelectedTracker").ToString(), Is.EqualTo("Overall"));
            Assert.That(TaskRows(panel), Is.Empty);
            Click("Track Objective");
            yield return null;
            CollectionAssert.AreEqual(new[] { TaskRowName(drill) }, TaskRows(panel));
            Click("Choose category nearest");
            yield return null;
            CheckNearest("Objective", drill);

            yield return Press(Key.M);
            yield return WaitForReceiver(map);
            Click("Track Anomaly");
            yield return null;
            Click(TaskRowName(anomaly));
            Assert.That(ReadMember(map, "pinnedObjective"), Is.SameAs(anomaly));
            anomaly.gameObject.SetActive(false);
            yield return null;
            yield return null;
            CheckNearest("Overall", signal);
        }

        [UnityTest, Category("Menu"), Category("Surface"), Category("Tracker")]
        public IEnumerator TrackerPinsSpecificTaskUntilAutomaticOrUnavailable()
        {
            yield return LoadSurface();
            var map = SurfaceMap();
            var player = SurfacePlayer();
            ((Behaviour)player).enabled = false;
            var system = (Component)Object.FindFirstObjectByType(GameplayType("ObjectiveSystem"));
            var objectives = SurveyObjectives(system);
            var near = objectives.Single(o => o.GetType().Name == "CollectItemsObjective");
            var far = objectives.Single(o => o.GetType().Name == "CollectItemsObjective2");
            var drill = objectives.Single(o => o.GetType().Name == "ExcavationDrillObjective");
            drill.GetComponent<Rigidbody>().isKinematic = true;
            drill.transform.position = player.transform.position + Vector3.right * 45;
            near.transform.position = player.transform.position + Vector3.forward * 9;
            far.transform.position = player.transform.position + Vector3.back * 28;
            var title = (TMP_Text)ReadMember(map, "targetText");
            var distance = (TMP_Text)ReadMember(map, "targetDetail");
            var panel = (GameObject)ReadMember(map, "trackerPanel");
            string Label(Component task) => ((string)ReadMember(task, "TrackerLabel")).ToUpperInvariant();
            Button Row(string name) => TrackerRow(panel, name);
            yield return null;
            Assert.That(title.text, Is.EqualTo(Label(near)));
            yield return Press(Key.M);
            yield return WaitForReceiver(map);
            EventSystem.current.SetSelectedGameObject(Row("Track Objective").gameObject);
            yield return Press(Key.Enter);
            CollectionAssert.AreEqual(new[] { TaskRowName(near), TaskRowName(far), TaskRowName(drill) },
                TaskRows(panel),
                "Tasks should appear in order of distance when opened.");
            EventSystem.current.SetSelectedGameObject(Row(TaskRowName(far)).gameObject);
            yield return Press(Key.Enter);
            Assert.That((bool)ReadMember(map, "TrackerOpen"), Is.False);
            Assert.That(ReadMember(map, "pinnedObjective"), Is.SameAs(far));
            Assert.That(title.text, Is.EqualTo(Label(far)));
            Assert.That(distance.text, Is.EqualTo("28 M"));

            player.transform.position = near.transform.position - Vector3.forward * 3;
            yield return new WaitForSecondsRealtime(.3f);
            Assert.That(title.text, Is.EqualTo(Label(far)), "Passing another task must not steal a pin.");
            Assert.That(distance.text, Is.EqualTo("34 M"));
            yield return Press(Key.M);
            yield return WaitForReceiver(map);
            EventSystem.current.SetSelectedGameObject(Row("Choose nearest").gameObject);
            yield return Press(Key.Enter);
            Assert.That(ReadMember(map, "pinnedObjective"), Is.Null);
            Assert.That(ReadMember(map, "SelectedTracker").ToString(), Is.EqualTo("Overall"));
            Assert.That(title.text, Is.EqualTo(Label(near)));
            Assert.That(distance.text, Is.EqualTo("3 M"));

            yield return Press(Key.M);
            yield return WaitForReceiver(map);
            Row("Track Objective").onClick.Invoke();
            yield return null;
            Row(TaskRowName(far)).onClick.Invoke();
            Assert.That(ReadMember(map, "pinnedObjective"), Is.SameAs(far));
            far.gameObject.SetActive(false);
            yield return null;
            yield return null;
            Assert.That(ReadMember(map, "pinnedObjective"), Is.Null);
            Assert.That(ReadMember(map, "SelectedTracker").ToString(), Is.EqualTo("Objective"));
            Assert.That(title.text, Is.EqualTo(Label(near)));
            yield return Press(Key.M);
            yield return WaitForReceiver(map);
            Row("Track Objective").onClick.Invoke();
            yield return null;
            Assert.That(panel.GetComponentsInChildren<Button>().Any(b => b.name == TaskRowName(far)), Is.False);
            Row(TaskRowName(near)).onClick.Invoke();
            Assert.That(ReadMember(map, "pinnedObjective"), Is.SameAs(near));
            for (int phase = 0; phase < (int)ReadMember(near, "Phases"); ++phase) Call(near, "AddProgress", 100);
            yield return null;
            yield return null;
            Assert.That(ReadMember(near, "IsComplete"), Is.True);
            Assert.That(ReadMember(map, "pinnedObjective"), Is.Null);
            Assert.That(ReadMember(map, "SelectedTracker").ToString(), Is.EqualTo("Objective"));
            Assert.That(title.text, Is.EqualTo(Label(drill)));
        }

        [UnityTest, Category("Menu"), Category("Surface"), Category("Tracker")]
        public IEnumerator TrackerChangesCategoryAndNearestWithoutHidingOtherMarkers()
        {
            yield return LoadSurface();
            var map = SurfaceMap();
            var player = SurfacePlayer();
            ((Behaviour)player).enabled = false;
            var system = (Component)Object.FindFirstObjectByType(GameplayType("ObjectiveSystem"));
            var objectives = SurveyObjectives(system).OrderBy(o => o.GetType().Name).ToArray();
            Assert.AreEqual(3, objectives.Length);
            var drill = objectives.Single(o => o.GetType().Name == "ExcavationDrillObjective");
            objectives[0].transform.position = player.transform.position + Vector3.left * 12;
            objectives[1].transform.position = player.transform.position + Vector3.right * 30;
            StyleTracker(map, objectives[0], "Anomaly");
            StyleTracker(map, objectives[1], "Signal");
            foreach (string mode in new[] { "Anomaly", "Signal", "Objective" })
            {
                ChooseTracker(map, mode);
                yield return null;
                yield return null;
                Assert.That(((TMP_Text)ReadMember(map, "objectiveHeading")).text, Is.EqualTo("NEAREST " + mode.ToUpperInvariant()));
                var title = (TMP_Text)ReadMember(map, "targetText");
                var detail = (TMP_Text)ReadMember(map, "targetDetail");
                Assert.That(ChartRoot(map).GetComponentsInChildren<Image>().Count(i => i.name.StartsWith("ObjectiveIcon_")),
                    Is.EqualTo(objectives.Length));
                if (mode == "Objective")
                {
                    Assert.That(title.text, Is.EqualTo(((string)ReadMember(drill, "TrackerLabel")).ToUpperInvariant()));
                    drill.gameObject.SetActive(false);
                    yield return null;
                    yield return null;
                    Assert.That(title.text, Is.EqualTo("NO ACTIVE OBJECTIVES"));
                    Assert.That(detail.text, Is.Empty);
                    Assert.That(((RectTransform)ReadMember(map, "objectiveDirection")).gameObject.activeSelf, Is.False);
                }
                else
                {
                    int index = mode == "Anomaly" ? 0 : 1;
                    Assert.That(title.text, Is.EqualTo(((string)ReadMember(objectives[index], "Title")).ToUpperInvariant()));
                    Assert.That(detail.text, Is.EqualTo(index == 0 ? "12 M" : "30 M"));
                    Assert.That(detail.color, Is.EqualTo(title.color));
                    if (index == 0) Assert.That(title.color.r, Is.GreaterThan(title.color.g * 2));
                }
                Object.Destroy(CaptureGameplay("tracker-mode-" + mode.ToLowerInvariant()));
            }
            ((IList)ReadMember(map, "markerStyles")).Clear();
            StyleTracker(map, objectives[0], "Anomaly");
            StyleTracker(map, objectives[1], "Anomaly");
            ChooseTracker(map, "Anomaly");
            yield return null;
            yield return null;
            Assert.That(((TMP_Text)ReadMember(map, "targetDetail")).text, Is.EqualTo("12 M"));
            player.transform.position = objectives[1].transform.position - Vector3.right * 3;
            yield return new WaitForSecondsRealtime(.3f);
            Assert.That(((TMP_Text)ReadMember(map, "targetDetail")).text, Is.EqualTo("3 M"));
            objectives[1].gameObject.SetActive(false);
            yield return null;
            yield return null;
            Assert.That(((TMP_Text)ReadMember(map, "targetDetail")).text, Is.EqualTo("39 M"));
            objectives[0].gameObject.SetActive(false);
            yield return null;
            yield return null;
            Assert.That(((TMP_Text)ReadMember(map, "targetText")).text, Is.EqualTo("NO ANOMALY FOUND"));
        }

        [UnityTest, Category("Menu"), Category("Surface"), Category("Tracker")]
        public IEnumerator RefillTrackerUsesRealStationsWithoutChangingReturnThreshold()
        {
            yield return LoadSurface();
            var map = SurfaceMap();
            var player = SurfacePlayer();
            ((Behaviour)player).enabled = false;
            player.GetComponent<Rigidbody>().detectCollisions = false;
            var system = (Component)Object.FindFirstObjectByType(GameplayType("ObjectiveSystem"));
            var station = (Component)Object.FindFirstObjectByType(GameplayType("ResetOxygen"));
            station.transform.position = player.transform.position + Vector3.forward * 20;
            var second = Object.Instantiate(station.gameObject);
            second.transform.position = player.transform.position + Vector3.left * 7;
            var ship = new GameObject("Assigned return point");
            ship.transform.position = player.transform.position + Vector3.back * 25;
            Call(map, "SetSources", player, system, ship.transform);
            yield return null;
            string oldStatus = ((TMP_Text)ReadMember(map, "oxygenState")).text;
            ChooseTracker(map, "Refill");
            yield return new WaitForSecondsRealtime(.1f);
            Assert.That(((TMP_Text)ReadMember(map, "objectiveHeading")).text, Is.EqualTo("NEAREST REFILL STATION"));
            Assert.That(((TMP_Text)ReadMember(map, "targetDetail")).text, Is.EqualTo("7 M"));
            Assert.That(((TMP_Text)ReadMember(map, "oxygenState")).text, Is.EqualTo(oldStatus));
            Assert.That(((TMP_Text)ReadMember(map, "returnText")).text, Is.EqualTo("REFILL 25M"));
            Object.Destroy(CaptureGameplay("tracker-refill"));
            var panel = (GameObject)ReadMember(map, "trackerPanel");
            yield return Press(Key.M);
            yield return WaitForReceiver(map);
            TrackerRow(panel, "Track Refill").onClick.Invoke();
            yield return null;
            CollectionAssert.AreEquivalent(new[] { station.transform, second.transform, ship.transform }
                .Select(point => "Choose supply " + point.GetEntityId()),
                panel.GetComponentsInChildren<Button>().Where(b => b.name.StartsWith("Choose supply ")).Select(b => b.name));
            TrackerRow(panel, "Choose supply " + station.transform.GetEntityId()).onClick.Invoke();
            yield return null;
            Assert.That(ReadMember(map, "pinnedRefill"), Is.SameAs(station.transform));
            Assert.That(((TMP_Text)ReadMember(map, "targetDetail")).text, Is.EqualTo("20 M"));
            Assert.That(((TMP_Text)ReadMember(map, "returnText")).text, Is.EqualTo("REFILL 25M"));
            yield return Press(Key.M);
            yield return WaitForReceiver(map);
            TrackerRow(panel, "Track Refill").onClick.Invoke();
            yield return null;
            TrackerRow(panel, "Choose category nearest").onClick.Invoke();
            yield return null;
            Assert.That(ReadMember(map, "pinnedRefill"), Is.Null);
            Assert.That(ReadMember(map, "SelectedTracker").ToString(), Is.EqualTo("Refill"));
            Assert.That(((TMP_Text)ReadMember(map, "targetDetail")).text, Is.EqualTo("7 M"));
            second.SetActive(false);
            yield return null;
            Assert.That(((TMP_Text)ReadMember(map, "targetDetail")).text, Is.EqualTo("20 M"));
            station.GetComponent<Collider>().enabled = false;
            yield return null;
            Assert.That(((TMP_Text)ReadMember(map, "targetDetail")).text, Is.EqualTo("25 M"));
            Call(player, "SetOxygenStation", new object[] { null });
            Call(map, "SetSources", player, system, null);
            yield return null;
            Assert.That(((TMP_Text)ReadMember(map, "targetText")).text, Is.EqualTo("NO REFILL FOUND"));
            Assert.That(((TMP_Text)ReadMember(map, "targetDetail")).text, Is.Empty);
            Object.Destroy(second);
            Object.Destroy(ship);
        }
    }
}
