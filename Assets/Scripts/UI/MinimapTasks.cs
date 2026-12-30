using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using SilentSuns.Menu;

// The receiver pins an objective, never a snapshot of its current coordinates.
// That lets a single drill selection follow pickup, stake, and return stages.
public partial class Minimap
{
    private const int VisibleRows = 8;
    private static readonly TrackerMode[] Categories = {
        TrackerMode.Objective, TrackerMode.FieldTest, TrackerMode.Sample,
        TrackerMode.Anomaly, TrackerMode.Signal, TrackerMode.Refill
    };
    private enum Choice { Auto, Category, Pin, Back, More }
    private Objective pinnedObjective;
    private Transform pinnedRefill;
    private TrackerMode browsing;
    private readonly List<Objective> availableTasks = new List<Objective>();
    private readonly List<Transform> availableSupplies = new List<Transform>();
    private readonly TaskRow[] taskRows = new TaskRow[VisibleRows];
    private int page;
    private float nextMenuUpdate;
    private TMP_Text taskOxygen, menuTitle;

    private sealed class TaskRow
    {
        public TerminalButton button;
        public TMP_Text title, info;
        public Image icon, current, direction;
        public Transform destination;
        public Objective task;
        public TrackerMode mode;
        public Choice action;
    }

    private static string TaskLabel(Objective task) => task.TrackerLabel.ToUpperInvariant();

    private MarkerKind MarkerStyleFor(Objective task)
    {
        foreach (var style in markerStyles)
            if (style != null && style.objective == task) return style.kind;
        return MarkerKind.Objective;
    }

    private static bool Available(Objective task) => task && task.isActiveAndEnabled &&
        task.IsRunning && !task.IsComplete && task.TrackerTarget;

    private static string Singular(TrackerMode mode) => mode switch
    {
        TrackerMode.FieldTest => "FIELD TEST",
        TrackerMode.Refill => "REFILL STATION",
        _ => mode.ToString().ToUpperInvariant()
    };

    private static string CategoryName(TrackerMode mode) =>
        mode == TrackerMode.Anomaly ? "ANOMALIES" : mode == TrackerMode.Refill ? "OXYGEN" : Singular(mode) + "S";

    private static string AutoName(TrackerMode mode) => "NEAREST " + Singular(mode);

    private string TrackingSummary() => pinnedObjective ? TaskLabel(pinnedObjective) :
        pinnedRefill ? ReturnName : AutoName(SelectedTracker);

    // Keep the original marker groups. Samples and field tests are narrower filters
    // within the regular objectives. Supplies are destinations, never unfinished work.
    private bool Matches(Objective task, TrackerMode mode)
    {
        if (!Available(task) || mode == TrackerMode.Refill) return false;
        if (mode == TrackerMode.Overall) return true;
        var kind = MarkerStyleFor(task);
        if (mode == TrackerMode.Sample) return kind == MarkerKind.Objective && (task is SampleItem || task is Sampler);
        if (mode == TrackerMode.FieldTest) return kind == MarkerKind.Objective && (task is PHAnalysisMinigame || task is AirCompMinigame || task is FieldWorkstation);
        return (TrackerMode)kind == mode;
    }

    private MapMarker NearestTask(TrackerMode mode)
    {
        if (mode == TrackerMode.Refill) return null;
        Vector3 from = playerMovement.transform.position;
        MapMarker best = null;
        float distance = float.MaxValue;
        foreach (var marker in objectiveIcons)
        {
            var task = marker.objective;
            if (!Matches(task, mode)) continue;
            float metres = Vector3.Distance(from, task.TrackerTarget.position);
            if (best == null || (task.PrioritizeOnTracker == best.objective.PrioritizeOnTracker
                ? metres < distance : task.PrioritizeOnTracker))
            { best = marker; distance = metres; }
        }
        // Don't swap between two almost equidistant targets with every step.
        if (mode == SelectedTracker && !pinnedObjective && best != null && nearestMarker != null &&
            Matches(nearestMarker.objective, mode) && nearestMarker.objective.PrioritizeOnTracker == best.objective.PrioritizeOnTracker &&
            Vector3.Distance(from, nearestMarker.objective.TrackerTarget.position) <= distance + Mathf.Max(1, distance * .1f))
            return nearestMarker;
        return best;
    }

    private void ValidatePin()
    {
        if (!ReferenceEquals(pinnedRefill, null))
        {
            FindNearestRefill();
            if (pinnedRefill && supplies.Contains(pinnedRefill)) return;
            pinnedRefill = null;
            if (supplies.Count == 0) SelectedTracker = TrackerMode.Overall;
        }
        if (ReferenceEquals(pinnedObjective, null)) return;
        if (Matches(pinnedObjective, SelectedTracker) && objectiveIcons.Exists(m => m.objective == pinnedObjective)) return;
        pinnedObjective = null;
        nearestMarker = null;
        if (NearestTask(SelectedTracker) == null) SelectedTracker = TrackerMode.Overall;
    }

    private void BuildTrackerSelector(RectTransform root)
    {
        var panel = TerminalUI.Rect("Tracker selector", root, 0, 0, 1, 1);
        trackerPanel = panel.gameObject;
        Box("Selector screen", panel, backgroundColor, Vector2.zero, new Vector2(640,480)).raycastTarget = true;
        Box("Selector strip", panel, Ink, new Vector2(0,202), new Vector2(600,44));
        menuTitle = PanelLabel("Title", panel, "", 36, 38, 380, 32, TerminalUI.Dark);
        menuTitle.fontStyle = FontStyles.Bold;
        taskOxygen = PanelLabel("Oxygen", panel, "", 432, 38, 174, 28, TerminalUI.Dark);
        taskOxygen.alignment = TextAlignmentOptions.Right;
        taskOxygen.fontStyle = FontStyles.Bold;
        ReceiverTextWindow.Fit(taskOxygen);
        for (int i = 0; i < VisibleRows; i++)
        {
            var row = taskRows[i] = new TaskRow();
            row.button = TerminalUI.Button(panel, "Task", 20f/640, (70 + 44*i)/480f, 600f/640, 40f/480, () => Pin(row));
            row.button.UseMenuSounds = false; // The switch makes the sound on contact.
            row.button.colors = new ColorBlock {
                normalColor = Navy, disabledColor = Navy, highlightedColor = Ink,
                selectedColor = Ink, pressedColor = Color.white, colorMultiplier = 1, fadeDuration = 0
            };
            var tr = (RectTransform)row.button.transform;
            row.title = tr.Find("Label").GetComponent<TMP_Text>();
            row.title.GetComponent<TerminalTextScale>().enabled = false;
            row.title.rectTransform.anchorMin = row.title.rectTransform.anchorMax = Vector2.one * .5f;
            row.title.rectTransform.sizeDelta = new Vector2(309,39);
            row.title.rectTransform.anchoredPosition = new Vector2(-80,0);
            row.title.font = navigationFont;
            row.title.fontStyle = FontStyles.Bold;
            row.title.fontSize = 28;
            ReceiverTextWindow.Fit(row.title);
            Box("Mark", tr, backgroundColor, new Vector2(-270,0), new Vector2(52,40));
            row.icon = Draw("Symbol", tr, star, Amber, new Vector2(-270,0), 26);
            row.current = Box("Tracking", tr, Green, new Vector2(-295,0), new Vector2(6,38));
            row.direction = Draw("Direction", tr, arrow, Ink, new Vector2(100,0), 27);
            // The terminal inverts both Label and Arrow on keyboard or mouse focus.
            row.info = Label("Arrow", tr, "", 0, 160, 26, Ink);
            row.info.alignment = TextAlignmentOptions.Right;
            row.info.fontStyle = FontStyles.Bold;
            row.info.rectTransform.anchoredPosition = new Vector2(207,0);
            ReceiverTextWindow.Fit(row.info);
        }
        Box("Key rule", panel, Muted, new Vector2(0,-188), new Vector2(600,2));
        trackerBack = PanelLabel("Selector back", panel, "", 28, 448, 225, 24, Ink);
        objectiveHeading = PanelLabel("Objective heading", panel, "", 255, 448, 356, 24, Green);
        objectiveHeading.alignment = TextAlignmentOptions.Right;
        ReceiverTextWindow.Fit(trackerBack);
        ReceiverTextWindow.Fit(objectiveHeading);
        trackerPanel.SetActive(false);
    }

    private void Pin(TaskRow row)
    {
        if (!TrackerOpen) return;
        // The scrolling list reuses row objects. Capture the actual choice
        // while it is under the cursor, and revalidate it on key contact.
        var key = row.action == Choice.Back ? backKey : row.action == Choice.More ? listKey : confirmKey;
        var choice = row.action;
        var mode = row.mode;
        var point = row.destination;
        var task = row.task;
        RequestKey(key, () => CommitChoice(choice, mode, point, task));
    }

    private void CommitChoice(Choice choice, TrackerMode mode, Transform point, Objective task)
    {
        if (!TrackerOpen) return;
        switch (choice)
        {
            case Choice.Category:
            case Choice.Back:
                browsing = choice == Choice.Back ? TrackerMode.Overall : mode;
                RefreshTasks(true);
                return;
            case Choice.More:
                page = (page + 1) % PageCount;
                ShowTasks(true);
                return;
            case Choice.Auto:
                SelectTracker(mode);
                return;
        }
        if (mode == TrackerMode.Refill)
        {
            FindNearestRefill();
            if (!point || !supplies.Contains(point)) { RefreshTasks(true); return; }
            pinnedRefill = point;
            pinnedObjective = null;
        }
        else
        {
            if (!Matches(task, mode) || !objectiveIcons.Exists(m => m.objective == task))
            { RefreshTasks(true); return; }
            pinnedObjective = task;
            pinnedRefill = null;
        }
        SelectedTracker = mode;
        nearestMarker = null;
        readback = .74f;
        FinishTracker();
    }

    private int ChoiceCount => browsing == TrackerMode.Refill ? availableSupplies.Count : availableTasks.Count;
    private int PageSize => ChoiceCount > VisibleRows - 2 ? VisibleRows - 3 : VisibleRows - 2;
    private int PageCount => Mathf.Max(1, Mathf.CeilToInt((float)ChoiceCount / PageSize));

    private void RefreshTasks(bool opening)
    {
        if (!opening && Time.unscaledTime < nextMenuUpdate) return;
        nextMenuUpdate = Time.unscaledTime + .2f;
        taskOxygen.text = $"O2  {OxygenPercent(playerMovement.OxygenFraction)}%";
        FindNearestRefill();
        if (opening) { availableTasks.Clear(); availableSupplies.Clear(); page = 0; }
        int oldCount = ChoiceCount;
        if (browsing == TrackerMode.Refill)
        {
            availableSupplies.RemoveAll(t => !t || !supplies.Contains(t));
            foreach (var supply in supplies)
                if (!availableSupplies.Contains(supply)) availableSupplies.Add(supply);
        }
        else if (browsing != TrackerMode.Overall)
        {
            // Refresh distances without moving rows under the pointer.
            availableTasks.RemoveAll(t => !Matches(t, browsing) || !objectiveIcons.Exists(m => m.objective == t));
            foreach (var marker in objectiveIcons)
                if (Matches(marker.objective, browsing) && !availableTasks.Contains(marker.objective))
                    availableTasks.Add(marker.objective);
        }
        if (opening && browsing != TrackerMode.Overall)
        {
            Vector3 from = playerMovement.transform.position;
            int Compare(Transform a, Transform b) => (a.position - from).sqrMagnitude.CompareTo((b.position - from).sqrMagnitude);
            availableSupplies.Sort(Compare);
            availableTasks.Sort((a,b) => Compare(a.TrackerTarget, b.TrackerTarget));
            int pin = pinnedObjective ? availableTasks.IndexOf(pinnedObjective) : availableSupplies.IndexOf(pinnedRefill);
            if (pin >= 0) page = pin / PageSize;
        }
        if (browsing != TrackerMode.Overall && ChoiceCount == 0) browsing = TrackerMode.Overall;
        ShowTasks(opening || oldCount != ChoiceCount);
    }

    private void ShowTasks(bool rebuild)
    {
        int count = 0, focus = 0;
        void Row(Choice action, TrackerMode mode, string name, string text, string info,
            Transform point = null, Objective task = null)
        {
            var row = taskRows[count];
            row.button.gameObject.SetActive(true);
            row.action = action;
            row.mode = mode;
            row.task = task;
            row.destination = point;
            row.button.name = name;
            row.title.text = text;
            row.info.text = info;
            bool current = mode == SelectedTracker && (action == Choice.Category ||
                (action == Choice.Auto && !pinnedObjective && !pinnedRefill) ||
                (action == Choice.Pin && (task ? task == pinnedObjective : point == pinnedRefill)));
            if (current) focus = count;
            row.current.gameObject.SetActive(current);
            bool link = action == Choice.Back || action == Choice.More;
            row.icon.sprite = link ? arrow : action == Choice.Auto ? ring : mode == TrackerMode.Anomaly ? diamond :
                mode == TrackerMode.Signal ? signal : mode == TrackerMode.Refill ? refill : star;
            row.icon.rectTransform.localRotation = Quaternion.Euler(0, 0, link ? (action == Choice.Back ? 90 : -90) : 0);
            row.icon.color = link || action == Choice.Auto ? Ink : TrackerColor(mode);
            count++;
        }

        objectiveHeading.text = TrackingSummary();
        if (browsing == TrackerMode.Overall)
        {
            menuTitle.text = "SELECT TRACKER";
            Row(Choice.Auto, browsing, "Choose nearest", AutoName(browsing), "AUTO",
                NearestTask(browsing)?.objective.TrackerTarget);
            foreach (var mode in Categories)
            {
                int n = mode == TrackerMode.Refill ? supplies.Count : objectiveIcons.Count(m => Matches(m.objective, mode));
                if (n == 0) continue;
                var point = mode == TrackerMode.Refill ? nearestRefill : NearestTask(mode)?.objective.TrackerTarget;
                Row(Choice.Category, mode, "Track " + mode, CategoryName(mode), $"{n}  >", point);
            }
        }
        else
        {
            menuTitle.text = CategoryName(browsing);
            var closest = browsing == TrackerMode.Refill ? nearestRefill : NearestTask(browsing)?.objective.TrackerTarget;
            Row(Choice.Auto, browsing, "Choose category nearest", AutoName(browsing), "AUTO", closest);
            page = Mathf.Clamp(page, 0, PageCount - 1);
            for (int i = page * PageSize; i < Mathf.Min(ChoiceCount, (page + 1) * PageSize); i++)
            {
                var task = browsing == TrackerMode.Refill ? null : availableTasks[i];
                var point = task ? task.TrackerTarget : availableSupplies[i];
                Row(Choice.Pin, browsing, task ? "Choose task " + task.GetEntityId() : "Choose supply " + point.GetEntityId(),
                    task ? TaskLabel(task) : IsLander ? "LANDER" : "REFILL STATION",
                    task && task.TryGetComponent<SurveyScan>(out var scan) && scan.MarkerCountdown is string timer
                        ? timer : TaskDistance(point), point, task);
            }
            if (PageCount > 1) Row(Choice.More, browsing, "More tasks", "MORE TASKS", $"{page+1}/{PageCount}");
            Row(Choice.Back, browsing, "Back to categories", "CATEGORIES", "");
        }

        for (int i = count; i < taskRows.Length; i++) taskRows[i].button.gameObject.SetActive(false);
        for (int i = 0; i < count; i++)
            taskRows[i].button.navigation = new Navigation { mode = Navigation.Mode.Explicit,
                selectOnUp = taskRows[(i+count-1)%count].button, selectOnDown = taskRows[(i+1)%count].button };
        if (EventSystem.current && (rebuild || !EventSystem.current.currentSelectedGameObject ||
            !EventSystem.current.currentSelectedGameObject.activeInHierarchy))
            EventSystem.current.SetSelectedGameObject(taskRows[focus].button.gameObject);
    }

    private void UpdateTaskDirections()
    {
        // Bearing letters stay geographic. The pointer is relative to the player's heading.
        var player = playerMovement.transform;
        float facing = player.eulerAngles.y;
        foreach (var row in taskRows)
        {
            if (!row.button.gameObject.activeSelf) continue;
            Vector3 delta = row.destination ? row.destination.position - player.position : Vector3.zero;
            delta.y = 0;
            row.direction.enabled = delta.sqrMagnitude > .01f;
            if (!row.direction.enabled) continue;
            float bearing = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
            row.direction.rectTransform.localRotation = Quaternion.Euler(0, 0, facing - bearing);
            row.direction.color = row.info.color;
        }
    }

    private string TaskDistance(Transform point)
    {
        var delta = point.position - playerMovement.transform.position;
        float bearing = Mathf.Repeat(Mathf.Atan2(delta.x, delta.z)*Mathf.Rad2Deg,360f);
        string direction = Directions[Mathf.RoundToInt(bearing/45) % 8];
        if (point == ReturnDestination)
        {
            float metres = ReturnDistance(point);
            return MissingRoute ? direction : $"{direction}  {metres:0} M";
        }
        return $"{direction}  {delta.magnitude:0} M";
    }
}
