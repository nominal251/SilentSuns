using System;
using System.Collections.Generic;
using UnityEngine;

namespace SilentSuns.Menu
{
    // Lives on the run manager, so changing systems does not lose the computer's records.
    // A new run clears them. This is run memory, not a save/load system.
    public class MasterComputerData : MonoBehaviour
    {
        public class Alert
        {
            public string id, title, body;
            public bool critical, read;
        }

        private readonly List<MasterComputerRecord> logs = new List<MasterComputerRecord>();
        private readonly List<MasterComputerRecord> archivedLogs = new List<MasterComputerRecord>();
        private MasterComputerRecord surveyOrders;
        private readonly List<MasterComputerRecord> tools = new List<MasterComputerRecord>();
        private readonly HashSet<MasterComputerRecord> viewedReports = new HashSet<MasterComputerRecord>();
        private readonly List<Alert> alerts = new List<Alert>();
        private readonly List<MasterComputerRecord> corruptedLogs = new List<MasterComputerRecord>();
        private object corruptionOwner;
        public bool CorruptionActive => corruptionOwner != null;
        public float CorruptionSignal { get; private set; }
        public float CorruptionPosition { get; private set; }
        public bool CorruptionEnding { get; private set; }
        public bool CorruptionExitMessage { get; private set; }
        public float CorruptionBlackout { get; private set; }
        public float CorruptionExitGlitch { get; private set; }
        public float CorruptionExitCollapse { get; private set; }
        public event Action CorruptedReadAttempted;
        private GameManager game;
        private bool hullWarning;
        private bool intrusionShown;
        private float nextStartupRoll;
        public GameManager Game => game;
        public IReadOnlyList<MasterComputerRecord> Logs => logs;
        public IReadOnlyList<MasterComputerRecord> ArchivedLogs => archivedLogs;
        public int PendingLogCount => logs.Count - corruptedLogs.Count;
        public IReadOnlyList<MasterComputerRecord> Tools => tools;
        public bool CatalogReady => game != null && game.Phase == GameManager.GamePhase.SystemComplete && !game.CatalogSubmitted;
        public bool GearFault => game && game.Resources && game.Resources.SectionDamaged(ResourceManager.HullSection.LandingGear);
        public bool NeedsRepair => GearFault || RadiatorFault || (game && game.Resources && game.Resources.Breaker.Fault);
        public bool RadiatorFault => game && game.Resources && game.Resources.SectionDamaged(ResourceManager.HullSection.Radiators);
        public bool NeedsAttention(MasterComputerUI.ScreenPage page)
        {
            switch (page)
            {
                case MasterComputerUI.ScreenPage.Status: return CatalogReady;
                case MasterComputerUI.ScreenPage.Logs: return PendingLogCount > 0;
                case MasterComputerUI.ScreenPage.Tools: return tools.Count > viewedReports.Count;
                case MasterComputerUI.ScreenPage.Alerts: return NeedsRepair || UnreadCount > 0;
                default: return false;
            }
        }

        public bool IsNewReport(MasterComputerRecord report) => !viewedReports.Contains(report);
        public void ReadReport(int index)
        {
            if (index >= 0 && index < tools.Count && viewedReports.Add(tools[index])) Changed?.Invoke();
        }
        public IReadOnlyList<Alert> Alerts => alerts;
        public int UnreadCount
        {
            get
            {
                int count = 0;
                foreach (var alert in alerts) if (!alert.read) count++;
                return count;
            }
        }
        public event Action Changed;

        public bool BeginCorruption(object owner)
        {
            if (owner == null || CorruptionActive) return false;
            corruptionOwner = owner;
            Changed?.Invoke();
            return true;
        }

        public void RevealCorruptedLog(object owner)
        {
            if (owner == null || corruptionOwner != owner || CorruptionEnding || corruptedLogs.Count >= 4) return;
            var record = ScriptableObject.CreateInstance<MasterComputerRecord>();
            record.hideFlags = HideFlags.DontSave;
            record.type = MasterComputerRecord.RecordType.Log;
            record.id = "corrupted-" + Guid.NewGuid().ToString("N");
            record.title = "[REDACTED]";
            corruptedLogs.Add(record);
            logs.Add(record);
            Changed?.Invoke();
        }

        public bool IsCorrupted(MasterComputerRecord record) => record != null && corruptedLogs.Contains(record);
        public int CorruptionVariant(MasterComputerRecord record) => record == null ? -1 : corruptedLogs.IndexOf(record);

        public void AttemptCorruptedRead(MasterComputerRecord record)
        {
            if (!CorruptionEnding && IsCorrupted(record)) CorruptedReadAttempted?.Invoke();
        }

        public void SetCorruptionEnding(object owner, float blackout, float glitch, float collapse = 0, bool message = false)
        {
            if (owner == null || corruptionOwner != owner) return;
            CorruptionEnding = true;
            CorruptionExitMessage = message;
            CorruptionBlackout = Mathf.Clamp01(blackout);
            CorruptionExitGlitch = Mathf.Clamp01(glitch);
            CorruptionExitCollapse = Mathf.Clamp01(collapse);
        }

        public void ClearCorruptedRecords(object owner)
        {
            if (owner == null || corruptionOwner != owner) return;
            foreach (var record in corruptedLogs)
            {
                logs.Remove(record);
                Destroy(record);
            }
            corruptedLogs.Clear();
            Changed?.Invoke();
        }

        public void SetCorruptionSignal(object owner, float strength, float position)
        {
            if (owner == null || corruptionOwner != owner) return;
            CorruptionSignal = Mathf.Clamp01(strength);
            CorruptionPosition = position;
        }

        public void EndCorruption(object owner)
        {
            if (owner == null || corruptionOwner != owner) return;
            foreach (var record in corruptedLogs)
            {
                logs.Remove(record);
                Destroy(record);
            }
            corruptedLogs.Clear();
            corruptionOwner = null;
            CorruptionEnding = false;
            CorruptionExitMessage = false;
            CorruptionBlackout = CorruptionExitGlitch = CorruptionExitCollapse = 0;
            CorruptionSignal = CorruptionPosition = 0;
            Changed?.Invoke();
        }

        // One in 1,000 eligible starts by default. Reopening quickly cannot reroll it.
        // Once it happens, it cannot happen again until a new run.
        public bool TryStartupIntrusion(float roll, float chance)
        {
            if (chance <= 0 || intrusionShown || Time.unscaledTime < nextStartupRoll) return false;
            nextStartupRoll = Time.unscaledTime + 300;
            if (roll >= Mathf.Clamp01(chance)) return false;
            intrusionShown = true;
            return true;
        }

        public static MasterComputerData For(GameManager manager)
        {
            if (manager == null) return null;
            var data = manager.GetComponent<MasterComputerData>();
            if (data == null) data = manager.gameObject.AddComponent<MasterComputerData>();
            data.Connect(manager);
            return data;
        }

        private void Connect(GameManager manager)
        {
            if (game == manager) return;
            Disconnect();
            game = manager;
            game.RunStarted += ResetRun;
            game.PhaseChanged += PhaseChanged;
            game.SystemSubmitted += CatalogSubmitted;
            game.CryosleepEntered += ResolveTravelAlerts;
            game.Resources.ResourcesChanged += ResourcesChanged;
            game.Resources.HullChanged += HullChanged;
            HullChanged(game.Resources.HullPips, game.Resources.MaxHullPips);
            if (game.CatalogSubmitted) CatalogSubmitted(game.CurrentSystemNumber);
            else PhaseChanged(game.Phase);
        }

        // Call after the player places a disk in the reader, not when walking near the disk.
        public bool InsertDisk(MasterComputerRecord record) => record != null &&
            !archivedLogs.Exists(r => r.id == record.id) && AddRecord(record, MasterComputerRecord.RecordType.Log, logs);

        public void DeliverSurveyOrders()
        {
            var state = GameProgress.Orders;
            if (state == GameProgress.SurveyOrders.Undelivered && GameProgress.HasCompletedGame) return;
            surveyOrders = Resources.Load<MasterComputerRecord>("FirstSurvey");
            if (state == GameProgress.SurveyOrders.Archived)
            {
                AddRecord(surveyOrders, MasterComputerRecord.RecordType.Log, archivedLogs);
                return;
            }
            if (InsertDisk(surveyOrders) && state == GameProgress.SurveyOrders.Undelivered)
                GameProgress.SetOrders(GameProgress.SurveyOrders.Pending);
        }

        public bool MarkLogRead(MasterComputerRecord record)
        {
            if (record == null || IsCorrupted(record) || !logs.Remove(record)) return false;
            archivedLogs.Add(record);
            if (record == surveyOrders) GameProgress.SetOrders(GameProgress.SurveyOrders.Archived);
            Changed?.Invoke();
            return true;
        }
        public bool MarkLogUnread(MasterComputerRecord record)
        {
            if (record == null || !archivedLogs.Remove(record)) return false;
            logs.Insert(0, record);
            if (record == surveyOrders) GameProgress.SetOrders(GameProgress.SurveyOrders.Pending);
            Changed?.Invoke();
            return true;
        }
        public bool RegisterTool(MasterComputerRecord record) => AddRecord(record, MasterComputerRecord.RecordType.Tool, tools);

        private bool AddRecord(MasterComputerRecord record, MasterComputerRecord.RecordType type, List<MasterComputerRecord> list)
        {
            if (record == null || record.type != type || string.IsNullOrWhiteSpace(record.id) || list.Exists(r => r.id == record.id)) return false;
            list.Add(record);
            Changed?.Invoke();
            return true;
        }

        // Other ship systems can call this when they have an actual event to report.
        public void RaiseAlert(string id, string title, string body, bool critical = false)
        {
            if (string.IsNullOrWhiteSpace(id)) return;
            var existing = alerts.Find(a => a.id == id);
            if (existing != null) return;
            alerts.Insert(0, new Alert { id = id, title = title, body = body, critical = critical });
            Changed?.Invoke();
        }

        public void ReadAlert(int index)
        {
            if (index < 0 || index >= alerts.Count || alerts[index].read) return;
            alerts[index].read = true;
            Changed?.Invoke();
        }

        private void ResourcesChanged() => Changed?.Invoke();
        private void HullChanged(int remaining, int maximum)
        {
            bool critical = remaining > 0 && remaining <= Mathf.Max(1, maximum / 3);
            if (critical && !hullWarning)
                RaiseAlert("hull-" + Time.frameCount, "SHIP INTEGRITY CRITICAL", "HULL INTEGRITY IS BELOW OPERATING LIMITS. REPAIR THE SHIP BEFORE CONTINUING THE SURVEY.", true);
            hullWarning = critical;
            Changed?.Invoke();
        }

        private void PhaseChanged(GameManager.GamePhase phase)
        {
            if (phase == GameManager.GamePhase.SystemComplete)
                RaiseAlert("survey-" + game.CurrentSystemNumber, "SURVEY COMPLETE", "ALL REQUIRED SCANS ARE COMPLETE. SUBMIT THE CATALOG FROM STATUS TO PREPARE FOR CRYOSLEEP.");
            Changed?.Invoke();
        }

        private void CatalogSubmitted(int system)
        {
            RaiseAlert("cryo-" + system, "CRYOCHAMBER AVAILABLE", "CATALOG ACCEPTED. USE THE CRYOCHAMBER TO CONTINUE TO THE NEXT SYSTEM. ONE NITROGEN CANISTER IS REQUIRED.");
        }

        private void ResolveTravelAlerts(int system)
        {
            // These two prompts were actionable only before the chamber closed.
            alerts.RemoveAll(a => a.id == "survey-" + system || a.id == "cryo-" + system);
            Changed?.Invoke();
        }

        private void ResetRun()
        {
            EndCorruption(corruptionOwner);
            viewedReports.Clear();
            logs.Clear(); archivedLogs.Clear(); tools.Clear(); alerts.Clear(); hullWarning = intrusionShown = false; nextStartupRoll = 0;
            Changed?.Invoke();
        }

        private void Disconnect()
        {
            if (game == null) return;
            game.RunStarted -= ResetRun;
            game.PhaseChanged -= PhaseChanged;
            game.SystemSubmitted -= CatalogSubmitted;
            game.CryosleepEntered -= ResolveTravelAlerts;
            if (game.Resources != null)
            {
                game.Resources.ResourcesChanged -= ResourcesChanged;
                game.Resources.HullChanged -= HullChanged;
            }
        }
        private void OnDestroy() { EndCorruption(corruptionOwner); Disconnect(); }
    }
}
