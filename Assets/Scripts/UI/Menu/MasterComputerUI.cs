using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SilentSuns.Menu
{
    // Builds only the computer's screen. MasterComputerStation handles the ship and interaction.
    public class MasterComputerUI : MonoBehaviour
    {
        public enum ScreenPage { Status, Logs, Tools, Alerts }
        public MasterComputerData Data { get; private set; }
        public ScreenPage Page { get; private set; }
        public bool Ready { get; private set; }
        public bool Initialized { get; private set; }
        public bool InUse { get; private set; }
        public bool AlertBlocking => Data != null && Data.UnreadCount > 0 && Page != ScreenPage.Alerts;
        private GameObject idleCaution;
        public bool StandbyWarning => !InUse && Data && Data.NeedsRepair && !DerelictShipEvent.PowerInterrupted;
        public float Power { get; private set; }
        public float Warmup { get; private set; } = 1;
        public bool Intrusion { get; private set; }
        public const float IntrusionDuration = 2.2f;
        public float FaultStrength { get; private set; }
        public float TransitionProgress { get; private set; } = -1;
        public bool Transitioning => TransitionProgress >= 0;
        public bool ReadingCorruptedLog => deniedRecord;
        public MasterComputerRecord OpenLog =>
            isActiveAndEnabled && InUse && Ready && !Transitioning && Page == ScreenPage.Logs &&
            !AlertBlocking && !deniedRecord && selected >= 0 && selected < Count ? VisibleLogs[selected] : null;
        public int CorruptionVariant => deniedRecord ? corruptionVariant : -1;
        public bool ArchivePossessed => deniedRecord && corruptionVariant == 3 && Data != null && Data.CorruptionActive;
        public Color PossessionTint => new Color(.95f, .12f, .10f);
        public event System.Action<bool> IntrusionChanged;
        public event System.Action ExitRequested;

        private readonly Color muted = new Color32(147, 171, 210, 255);
        private readonly Color warning = new Color32(255, 202, 88, 255);
        private readonly Color good = new Color32(131, 218, 166, 255);
        private readonly Color cyan = new Color32(132, 207, 236, 255);
        private readonly Color panel = new Color32(10, 18, 38, 255);
        private TMP_Text completion, currentSystem, recordCount;
        private Transform resourceStrip, repairStrip;
        private TMP_Text repairRoute, repairFault, standbyLabel;
        private readonly TMP_Text[] compactValues = new TMP_Text[3];
        private TMP_Text hullCaption, catalogState, recordStamp, recordSection;
        private readonly TMP_Text[] resourceValues = new TMP_Text[3];
        private Image recordAccent;
        private MasterComputerGraphic recordSymbol;
        private Image hullFill;
        private HullSchematic hullSchematic;
        private static readonly string[] SectionLabels = { "NAV", "HAB", "CRYO", "RAD", "REACTOR", "FRAME" };
        private readonly TMP_Text[] sectionLabels = new TMP_Text[6];
        private Transform pageRoot, warningRoot, bootRoot;
        private TMP_Text pageTitle, shipStatus, survey, bootText, alertText, details, detailTitle, detailMeta, pageNumber;
        private TMP_Text bootStatus;
        private readonly Image[] bootSteps = new Image[4];
        private string bootHistory;
        private CanvasGroup controls, pageFade, screenContents;
        private TerminalButton submit, reviewAlert, exit, previous, next;
        private TerminalButton markRead, pendingLogs, activeFolder, archiveFolder;
        private bool showingArchive;
        private RawImage intrusionImage;
        private Texture face;
        private float intrusionChance;
        private Coroutine startup, pageChange;
        private bool armedIntrusion;
        private Image[] recordMarks = new Image[6];
        private ScrollRect detailScroll;
        private RectTransform detailContent;
        private int listPage, selected = -1, listCount = -1, unread = -1;
        private TMP_Text surfaceState, nextAction, surveyNote;
        private bool dirty = true;
        private TMP_Text archiveSignal;
        private GameObject corruptionExitMessage;
        private readonly TMP_Text[] redactions = new TMP_Text[10];
        private readonly int[] redactionSteps = new int[10];
        private float redactionFlow, readKick, nextReadKick;
        private MasterComputerRecord lastReadableLog;
        private int corruptionVariant;
        private TMP_FontAsset alienFont;
        private MasterComputerCorruptionText corruptionText;
        private float possessionAge;
        private string corruptedTitleText;
        private readonly TMP_Text[] recordLabels = new TMP_Text[6];
        private readonly string[] recordLabelText = new string[6];
        private readonly bool[] redactedLabels = new bool[6];
        private sealed class AlienInterference
        {
            public string original, text;
            public float remaining, cooldown;
        }
        private readonly AlienInterference[] alienInterruptions = new AlienInterference[9];
        private System.Random interferenceRandom = new System.Random(System.Guid.NewGuid().GetHashCode());
        private static readonly float[,] CorruptionWidths = {
            { .85f, .71f, .57f, .85f, .71f },
            { .72f, .91f, .72f, .91f, .72f },
            { .93f, .63f, .81f, .55f, .93f },
            { .58f, .76f, .94f, .76f, .58f }
        };
        private static readonly string[] CorruptionHeaders = {
            "CARRIER / UNREGISTERED", "BUFFER / DUPLICATED", "ENCODING / UNKNOWN", "DISPLAY / OVERRIDDEN"
        };
        private static readonly string[] CorruptionFailures = {
            "FILE DAMAGED\nSOME TEXT COULD NOT BE RECOVERED.",
            "ARCHIVE LOOP DETECTED\nREAD POINTER RETURNED TO PREVIOUS BLOCK.",
            "UNRECOGNIZED CHARACTER SET\nTRANSLATION TABLE UNAVAILABLE.",
            "VIDEO SIGNAL OVERRIDDEN\nUNAUTHORIZED OUTPUT / SOURCE UNKNOWN."
        };
        private Transform redactionRoot;
        private bool deniedRecord;
        private float nextArchiveRoll;

        public void Bind(MasterComputerData data)
        {
            if (Data != null) Data.Changed -= OnDataChanged;
            Data = data;
            if (Data != null) Data.Changed += OnDataChanged;
            dirty = true;
        }

        private string systemLabel, contactName, progress, fieldState, nextStep;
        private bool cryoReady;
        [System.Flags]
        public enum SurveyTask { None = 0, Image = 1, Signal = 2, Composition = 4, Surface = 8 }
        private SurveyTask requiredTasks, filedTasks;
        private const int SystemSize = 4;
        private readonly string[] contactNames = new string[SystemSize];
        private readonly SurveyTask[] contactRequirements = new SurveyTask[SystemSize], contactResults = new SurveyTask[SystemSize];
        private readonly TMP_Text[] rowNames = new TMP_Text[SystemSize];
        private readonly TMP_Text[,] rowCells = new TMP_Text[SystemSize,4];
        private TerminalButton catalogButton;
        private Transform checklist;
        private bool checklistOpen;

        public void SetContact(int row, string name, SurveyTask required, SurveyTask completed)
        {
            if (row < 0 || row >= SystemSize) return;
            contactNames[row]=name;
            contactRequirements[row]=required;
            contactResults[row]=completed;
            if (checklistOpen) RefreshContact(row);
        }

        private void RefreshContact(int row)
        {
            if (!rowNames[row]) return;
            bool known = !string.IsNullOrEmpty(contactNames[row]);
            rowNames[row].text = known ? contactNames[row] : "UNLOCATED";
            rowNames[row].color = known ? TerminalUI.Ink : muted;
            for (int column=0; column<4; ++column)
            {
                var task=(SurveyTask)(1 << column);
                var cell=rowCells[row,column];
                bool needed = known && (contactRequirements[row] & task) != 0;
                bool done = (contactResults[row] & task) != 0;
                cell.text = !needed ? "-" : done ? "OK" : "DUE";
                cell.color = !needed ? muted : done ? good : warning;
            }
        }

        private void ShowChecklist(bool show)
        {
            checklistOpen=show;
            if (checklist) checklist.parent.gameObject.SetActive(show);
            if (catalogButton) catalogButton.transform.Find("Label").GetComponent<TMP_Text>().text = show ? "<  SHIP STATUS" : "SURVEY CHECKLIST  >";
            if (show) for(int i=0; i<SystemSize; ++i) RefreshContact(i);
        }

        private void BuildChecklist()
        {
            checklist=Frame("Survey checklist",pageRoot,0,0,.59f,.70f);
            Section(checklist,"SURVEY CHECKLIST",cyan);
            string[] headers={"IMG","WAV","CMP","EVA"};
            Label(checklist,"Contact header","CONTACT",.035f,.164f,.42f,.09f,23).color=muted;
            for (int i=0;i<4;i++)
            {
                var head=Label(checklist,headers[i],headers[i],.454f+.13f*i,.164f,.125f,.09f,23);
                head.alignment=TextAlignmentOptions.Center;
                head.color=muted;
            }
            for(int row=0; row<SystemSize; ++row)
            {
                float y=.27f+.144f*row;
                TerminalUI.Panel("Row rule",checklist,.03f,y,.94f,.004f,muted);
                rowNames[row]=Label(checklist,"Contact "+row,"",.035f,y+.012f,.41f,.115f,25);
                for(int column=0;column<4;++column)
                {
                    var cell=Label(checklist,"Reading","",.454f+.13f*column,y+.012f,.125f,.115f,24);
                    cell.alignment=TextAlignmentOptions.Center;
                    rowCells[row,column]=cell;
                }
            }
            surveyNote = Label(checklist,"Surface legend","",.035f,.876f,.93f,.09f,19);
            surveyNote.color = muted;
            ShowChecklist(false);
        }
        private readonly MasterComputerGraphic[] pips = new MasterComputerGraphic[4];
        private readonly TMP_Text[] pipNames = new TMP_Text[4];

        public void SetSurvey(string system, string contact, string scans, string field, bool ready, string next,
            SurveyTask objectives = SurveyTask.None, SurveyTask completed = SurveyTask.None, string assessment = null)
        {
            systemLabel = system;
            contactName = contact;
            progress = scans;
            fieldState = field;
            cryoReady = ready;
            nextStep = next;
            requiredTasks = objectives;
            filedTasks = completed;
            if (surveyNote)
                surveyNote.text = assessment ?? "IMG photo   WAV signal   CMP chemistry   EVA surface";
        }

        private void Start()
        {
            Build();
            Initialized = true;
        }

        public void ConfigureStartup(Texture image, float chance) { face = image; intrusionChance = chance; }
#if UNITY_EDITOR
        // Tests can trigger the rare event directly. Player builds have no testing shortcut.
        public void ArmStartupIntrusion() => armedIntrusion = true;
#endif

        private TMP_Text Label(Transform parent, string name, string text, float x, float y, float w, float h, float size = 26)
        {
            var label = TerminalUI.Text(name, parent, text, x, y, w, h, size);
            label.richText = false;
            return label;
        }

        private TerminalButton Button(Transform parent, string text, float x, float y, float w, float h, UnityEngine.Events.UnityAction action)
        {
            var button = TerminalUI.Button(parent, text, x, y, w, h, action);
            // Unavailable controls stay dark, so they cannot look like the selected page.
            var colors = button.colors;
            colors.disabledColor = new Color32(24, 29, 71, 255);
            button.colors = colors;
            return button;
        }

        private Transform Frame(string name, Transform parent, float x, float y, float w, float h)
        {
            var edge = TerminalUI.Panel(name, parent, x, y, w, h, TerminalUI.Ink);
            var inside = TerminalUI.Panel("Inside", edge.transform, 0, 0, 1, 1, TerminalUI.Dark).rectTransform;
            // Keep the same line weight on tall panels and short resource strips.
            inside.offsetMin = new Vector2(1.5f, 1.5f);
            inside.offsetMax = new Vector2(-1.5f, -1.5f);
            return inside;
        }

        private Color PageColor => Page == ScreenPage.Tools ? cyan : Page == ScreenPage.Alerts ? warning : Page == ScreenPage.Logs ? new Color32(225, 207, 160, 255) : good;

        private void Section(Transform parent, string text, Color tint)
        {
            TerminalUI.Panel("Section band", parent, 0, 0, 1, .13f, panel);
            TerminalUI.Panel("Section accent", parent, 0, 0, .008f, .13f, tint);
            Label(parent, "Section", text, .035f, .025f, .93f, .08f, 26).color = tint;
        }

        private MasterComputerGraphic Drawing(Transform parent, string name, MasterComputerGraphic.Drawing kind, float x, float y, float w, float h, Color tint)
        {
            var graphic = TerminalUI.Rect(name, parent, x, y, w, h).gameObject.AddComponent<MasterComputerGraphic>();
            graphic.drawing = kind; graphic.color = tint; graphic.raycastTarget = false;
            return graphic;
        }

        private void Build()
        {
            TerminalUI.Panel("Idle glass", transform, 0, 0, 1, 1, Color.black);
            var idle = TerminalUI.Rect("Standby warning", transform, 0, 0, 1, 1);
            idleCaution = idle.gameObject;
            Drawing(idle, "Leak beacon", MasterComputerGraphic.Drawing.LeakWarning,
                .364f, .185f, .272f, .425f, new Color32(255, 184, 82, 255));
            var red = new Color32(255, 63, 35, 255);
            TerminalUI.Panel("Fault strip", idle, .361f, .66f, .278f, .093f, red);
            var fault = standbyLabel = Label(idle, "Fault name", "COOLANT LEAK", .361f, .66f, .278f, .093f, 51);
            fault.alignment = TextAlignmentOptions.Center;
            fault.color = Color.black;
            for (int i = 0; i < 4; i++)
            {
                var ink = Color.Lerp(red, Color.black, i * .21f);
                float offset = .150f + i * .016f;
                TerminalUI.Panel("Left block", idle, .49f-offset, .66f, .010f, .093f, ink);
                TerminalUI.Panel("Right block", idle, .5f+offset, .66f, .010f, .093f, ink);
            }
            idleCaution.SetActive(false);
            var screen = TerminalUI.Rect("Screen contents", transform, 0, 0, 1, 1);
            screenContents = screen.gameObject.AddComponent<CanvasGroup>();
            TerminalUI.Panel("Background", screen, 0, 0, 1, 1, TerminalUI.Dark);
            TerminalUI.Panel("Title band", screen, .02f, .02f, .96f, .08f, TerminalUI.Blue);
            Label(screen, "Computer title", "SYS-CTRL/ARCA", .035f, .025f, .67f, .065f, 32);
            pageTitle = Label(screen, "Page title", "00 / STATUS", .71f, .025f, .255f, .065f, 28);
            pageTitle.alignment = TextAlignmentOptions.Right;
            TerminalUI.Panel("Header rule", screen, .035f, .108f, .93f, .003f, muted);
            var main = TerminalUI.Rect("Controls", screen, 0, 0, 1, 1);
            controls = main.gameObject.AddComponent<CanvasGroup>();
            pageRoot = TerminalUI.Rect("Page", main, .035f, .15f, .93f, .73f);
            pageFade = pageRoot.gameObject.AddComponent<CanvasGroup>();
            exit = Button(main, "EXIT COMPUTER", .76f, .906f, .205f, .065f, () => ExitRequested?.Invoke());
            pendingLogs = Button(main, "OPEN PENDING LOGS  >", .035f, .906f, .33f, .065f, () => SelectPage(1));
            catalogButton = Button(main,"SURVEY CHECKLIST  >",.39f,.906f,.33f,.065f,()=>ShowChecklist(!checklistOpen));
            catalogButton.gameObject.SetActive(false);
            archiveSignal = Label(main, "Archive signal", "", .035f, .917f, .70f, .045f, 23);
            archiveSignal.raycastTarget = false;
            var finalSignal = TerminalUI.Rect("Final archive signal", screen, 0, 0, 1, 1);
            var finalWords = Label(finalSignal.transform, "Final archive message", "I SEE YOU", .37f, .49f, .56f, .12f, 52);
            Destroy(finalWords.GetComponent<TerminalTextScale>());
            finalWords.enableAutoSizing = false;
            finalWords.alignment = TextAlignmentOptions.Center;
            finalWords.color = new Color(.85f, .87f, .90f, .95f);
            finalWords.raycastTarget = false;
            corruptionExitMessage = finalSignal.gameObject;
            corruptionExitMessage.SetActive(false);


            warningRoot = Frame("Incoming alert", screen, .10f, .23f, .80f, .64f);
            warningRoot.gameObject.AddComponent<RectMask2D>();
            Drawing(warningRoot, "Top caution tape", MasterComputerGraphic.Drawing.Tape, 0, .025f, 1, .055f, warning);
            Drawing(warningRoot, "Caution symbol", MasterComputerGraphic.Drawing.Caution, .07f, .20f, .24f, .45f, warning);
            Label(warningRoot, "Caution", "CAUTION", .37f, .19f, .59f, .15f, 50).color = warning;
            alertText = Label(warningRoot, "Alert summary", "NEW SHIP ALERT", .37f, .36f, .59f, .26f, 30);
            reviewAlert = Button(warningRoot, "REVIEW ALERTS  >", .07f, .75f, .86f, .13f, () => SelectPage(3));
            Drawing(warningRoot, "Bottom caution tape", MasterComputerGraphic.Drawing.Tape, 0, .93f, 1, .055f, warning);
            warningRoot.parent.gameObject.SetActive(false);

            bootRoot = TerminalUI.Panel("Startup", transform, 0, 0, 1, 1, TerminalUI.Dark).transform;
            TerminalUI.Panel("Startup title band", bootRoot, .035f, .035f, .93f, .105f, TerminalUI.Blue);
            Label(bootRoot, "Login heading", "ARCA / MASTER COMPUTER", .055f, .045f, .68f, .08f, 36);
            var identity = Label(bootRoot, "Terminal identity", "MC-01", .76f, .045f, .185f, .08f, 27);
            identity.alignment = TextAlignmentOptions.Right;
            Label(bootRoot, "Computer purpose", "SURVEY CONTROL", .055f, .165f, .89f, .045f, 26).color = cyan;
            var console = Frame("Access console", bootRoot, .035f, .25f, .93f, .61f);
            bootText = Label(console, "Credentials", "", .025f, .03f, .95f, .94f, 27);
            bootText.alignment = TextAlignmentOptions.TopLeft;
            bootStatus = Label(bootRoot, "Startup status", "", .055f, .90f, .67f, .055f, 25);
            bootStatus.color = muted;
            for (int i = 0; i < bootSteps.Length; i++)
                bootSteps[i] = TerminalUI.Panel("Startup step " + i, bootRoot, .785f + i * .043f, .918f, .033f, .018f, TerminalUI.Blue);
            intrusionImage = TerminalUI.Rect("Signal intrusion", transform, 0, 0, 1, 1).gameObject.AddComponent<RawImage>();
            intrusionImage.texture = face;
            intrusionImage.color = new Color(.65f, .65f, .65f, 1);
            intrusionImage.raycastTarget = false;
            intrusionImage.gameObject.SetActive(false);
            BuildPage();
            PowerOff();
        }

        private IEnumerator Boot(bool showIntrusion)
        {
            Ready = false;
            screenContents.alpha = 0;
            bootRoot.gameObject.SetActive(true);
            bootHistory = "ARCA/OS 4.2  /  LOCAL MASTER TERMINAL\n\n";
            bootText.text = bootHistory + "_";
            SetBootStep(0, "ESTABLISHING LOCAL SESSION");
            // The CRT warms first. The typed commands then open the computer's actual functions.
            for (float t = 0; t < 1.25f; t += Time.unscaledDeltaTime)
            {
                Power = Mathf.SmoothStep(0, 1, t / 1.25f);
                Warmup = 1 - Mathf.SmoothStep(0, 1, t / 1.25f);
                yield return null;
            }
            Power = 1; Warmup = 0;
            yield return TypeCommand("LOGIN CREW");
            yield return BootResponse("ACCESS GRANTED", .22f);
            SetBootStep(1, "MOUNTING DOCUMENT ARCHIVE");
            yield return TypeCommand("MOUNT RECORDS");
            yield return BootResponse("LOG ARCHIVE ............. ONLINE\nRESEARCH RECORDS ........ ONLINE", .28f);
            SetBootStep(2, "CONNECTING SHIP SYSTEMS");
            yield return TypeCommand("CONNECT SHIP");
            if (showIntrusion)
            {
                // A held prompt and one short signal cut make the face arrive unexpectedly.
                yield return new WaitForSecondsRealtime(.35f);
                Power = 0;
                yield return new WaitForSecondsRealtime(.16f);
                bootRoot.gameObject.SetActive(false);
                Intrusion = true;
                intrusionImage.gameObject.SetActive(true);
                SetIntrusionFrame(0);
                IntrusionChanged?.Invoke(true);
                for (float t = 0; t < IntrusionDuration; t += Time.unscaledDeltaTime)
                {
                    SetIntrusionFrame(t);
                    yield return null;
                }
                EndIntrusion();
                Power = 0;
                yield return new WaitForSecondsRealtime(.22f);
                bootRoot.gameObject.SetActive(true);
                bootStatus.text = "RESTORING DISPLAY LINK";
                for (float t = 0; t < .35f; t += Time.unscaledDeltaTime)
                {
                    Power = Mathf.SmoothStep(0, 1, t / .35f);
                    yield return null;
                }
                Power = 1;
            }
            yield return BootResponse("TELEMETRY / CATALOG / ALERTS ... ONLINE", .22f);
            SetBootStep(3, "OPENING MASTER CONTROL");
            yield return TypeCommand("OPEN MASTER CONTROL");
            SetBootStep(4, "SESSION READY");
            yield return BootResponse("SESSION READY", .4f);
            bootStatus.text = "LOADING " + PageName;
            yield return SettleScreen(true);
            Ready = true;
            startup = null;
            dirty = true;
            RefreshGate();
        }

        private IEnumerator TypeCommand(string command)
        {
            bootHistory += "MC:\\> ";
            for (int i = 0; i < command.Length; i++)
            {
                bootHistory += command[i];
                bootText.text = bootHistory + "_";
                // Use the main-menu key sound and its UI mixer, without stacking a sound per frame.
                if (i % 2 == 0) TerminalInteractionAudio.Instance?.Keyboard();
                yield return new WaitForSecondsRealtime(command[i] == ' ' ? .09f : .038f);
            }
            yield return new WaitForSecondsRealtime(.10f);
            bootHistory += "\n";
        }

        private IEnumerator BootResponse(string text, float hold)
        {
            bootHistory += text + "\n";
            bootText.text = bootHistory + "_";
            yield return new WaitForSecondsRealtime(hold);
        }

        private void SetBootStep(int completed, string status)
        {
            bootStatus.text = status;
            for (int i = 0; i < bootSteps.Length; i++) bootSteps[i].color = i < completed ? cyan : TerminalUI.Blue;
        }

        private void SetIntrusionFrame(float time)
        {
            if (GamePreferences.ReducedMotion)
            {
                intrusionImage.uvRect = new Rect(0, 0, 1, 1);
                intrusionImage.color = new Color(.85f, .85f, .85f, 1);
                FaultStrength = 0; Power = .85f;
                return;
            }
            // Start readable, then push closer and tear the signal. No white-screen flashes.
            float size = time < .14f ? Mathf.Lerp(.80f, .62f, time / .14f) : Mathf.Lerp(.62f, .68f, time / IntrusionDuration);
            float shake = time > .14f && time < .45f ? Mathf.Sin(time * 71) * .008f : 0;
            intrusionImage.uvRect = new Rect((1 - size) * .5f + shake, (1 - size) * .5f, size, size);
            intrusionImage.color = new Color(.95f, .95f, .95f, 1);
            FaultStrength = time < .14f ? .08f : Mathf.Lerp(1, .42f, time / IntrusionDuration);
            Power = time > .54f && time < .63f ? .08f : .88f;
        }

        public void SetInUse(bool value)
        {
            if (InUse == value) return;
            InUse = value;
            if (!Initialized) return;
            if (!value) { PowerOff(); return; }
            bool scare = face != null && (armedIntrusion || (Data != null && Data.TryStartupIntrusion(Random.value, intrusionChance)));
            armedIntrusion = false;
            startup = StartCoroutine(Boot(scare));
            exit.gameObject.SetActive(true);
            RefreshGate();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        private void PowerOff()
        {
            if (startup != null) { StopCoroutine(startup); startup = null; }
            if (pageChange != null) { StopCoroutine(pageChange); pageChange = null; }
            TransitionProgress = -1;
            EndIntrusion();
            Ready = false; Power = 0; Warmup = 1;
            // The physical dial follows Page, so every way out returns it to 0 / Status.
            Page = ScreenPage.Status;
            showingArchive = false;
            listPage = 0; selected = -1;
            screenContents.alpha = 0;
            bootRoot.gameObject.SetActive(false);
            exit.gameObject.SetActive(false);
            RefreshGate();
        }

        private void EndIntrusion()
        {
            bool wasActive = Intrusion;
            Intrusion = false; FaultStrength = 0;
            if (intrusionImage != null) intrusionImage.gameObject.SetActive(false);
            if (wasActive) IntrusionChanged?.Invoke(false);
        }

        // Also accepts a 0-3 index from the console's rotary selector.
        public void SelectPage(int page)
        {
            if (!Ready || page < 0 || page > 3 || (AlertBlocking && page != 3)) return;
            if (page == (int)Page) return;
            if (pageChange != null) StopCoroutine(pageChange);
            Page = (ScreenPage)page;
            showingArchive = false;
            listPage = 0; selected = -1;
            pageChange = StartCoroutine(SettleScreen(false));
        }

        public static string SectionName(ScreenPage page) => page == ScreenPage.Tools ? "R&D" : page.ToString().ToUpperInvariant();
        private string PageName => SectionName(Page);

        private IEnumerator SettleScreen(bool fromBoot)
        {
            // Hold the old picture briefly, then load the latest dial position. No blank frame.
            TransitionProgress = 0;
            float hold = GamePreferences.ReducedMotion ? .12f : fromBoot ? .30f : Random.Range(.18f, .28f);
            float settle = GamePreferences.ReducedMotion ? .10f : fromBoot ? .40f : Random.Range(.24f, .34f);
            if (!fromBoot) pageTitle.text = $"{(int)Page:00} / ACCESSING";
            RefreshGate();
            for (float t = 0; t < hold; t += Time.unscaledDeltaTime)
            {
                TransitionProgress = .4f * t / hold;
                yield return null;
            }
            // BuildPage fills the real readings before the picture is handed over.
            BuildPage();
            bootRoot.gameObject.SetActive(false);
            screenContents.alpha = 1;
            for (float t = 0; t < settle; t += Time.unscaledDeltaTime)
            {
                TransitionProgress = Mathf.Lerp(.4f, 1, t / settle);
                yield return null;
            }
            TransitionProgress = -1;
            pageChange = null;
            RefreshGate();
            if (!fromBoot && Page == ScreenPage.Logs && InUse && !AlertBlocking &&
                Data != null && !Data.CorruptionActive && Time.time >= nextArchiveRoll)
            {
                nextArchiveRoll = Time.time + 45;
                TerminalGameSession.Events?.TryTriggerSpook(MasterComputerCorruption.TriggerId);
            }
        }

        private void BuildPage()
        {
            if (corruptionText != null)
            {
                corruptionText.gameObject.SetActive(false);
                Destroy(corruptionText.gameObject);
                corruptionText = null;
            }
            deniedRecord = false;
            foreach (Transform child in pageRoot) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
            pageTitle.text = $"{(int)Page:00} / " + PageName;
            pageTitle.color = PageColor;
            if (Page == ScreenPage.Status) { BuildStatus(); RefreshStatus(); } else BuildList();
            dirty = true;
        }

        private void BuildStatus()
        {
            var left = Frame("Ship status", pageRoot, 0, 0, .59f, .70f);
            Section(left, "SHIP INTEGRITY", good);
            Drawing(left, "Diagram grid", MasterComputerGraphic.Drawing.Grid, .03f, .16f, .94f, .59f, new Color32(30, 56, 65, 255));
            var diagram = TerminalUI.Rect("Arcadia hull", left, .012f, .125f, .976f, .52f);
            var fitted = TerminalUI.Rect("Projected hull", diagram, 0, 0, 1, 1);
            var fit = fitted.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 640f / 260f;
            hullSchematic = fitted.gameObject.AddComponent<HullSchematic>();
            for (int i = 0; i < SectionLabels.Length; i++)
            {
                sectionLabels[i] = Label(left, SectionLabels[i], SectionLabels[i], .035f + (i % 3) * .31f, .65f + (i / 3) * .062f, .31f, .06f, 18);
                sectionLabels[i].alignment = TextAlignmentOptions.Center;
            }
            Label(left, "Diagram caption", "ARCADIA / HULL", .045f, .785f, .40f, .068f, 22).color = muted;
            shipStatus = Label(left, "Hull", "AWAITING TELEMETRY", .44f, .762f, .515f, .107f, 33);
            shipStatus.alignment = TextAlignmentOptions.Right;
            var hullTrack = TerminalUI.Panel("Hull track", left, .045f, .878f, .91f, .03f, panel);
            hullFill = TerminalUI.Panel("Hull fill", hullTrack.transform, 0, 0, 1, 1, good);
            // These are divisions of total hull health, not separate damage readings for each module.
            TerminalBarDivisions.Add(hullTrack.transform, 24, TerminalUI.Dark);
            hullCaption = Label(left, "Hull condition", "", .045f, .91f, .91f, .065f, 20);
            hullCaption.color = muted;

            BuildChecklist();
            var middle = Frame("Survey status", pageRoot, .61f, 0, .39f, .70f);
            Section(middle, "SYSTEM SURVEY", cyan);
            var pad = TerminalUI.Panel("System readout", middle,.033f,.162f,.934f,.80f,new Color32(8,13,73,255));
            var plate = pad.transform;
            currentSystem = Label(plate, "Current system", "",.025f,0,.95f,.15f,25);
            completion = Label(plate, "Completion", "",.025f,.15f,.94f,.21f,40);
            completion.color = new Color32(125,222,222,255);
            survey = Label(plate, "Survey counts", "",.025f,.38f,.95f,.13f,23);
            string[] tasks = { "IMG", "WAV", "CMP", "EVA" };
            for (int i = 0; i < tasks.Length; ++i)
            {
                float x = .025f + .24f*i;
                pips[i] = Drawing(plate, tasks[i] + " lamp", MasterComputerGraphic.Drawing.HollowStar,
                    x, .38f, .074f, .105f, TerminalUI.Ink);
                pipNames[i] = Label(plate, tasks[i] + " objective", tasks[i], x + .085f, .37f, .148f, .13f, 21);
            }
            surfaceState = Label(plate, "Field state", "",.025f,.51f,.95f,.13f,23);
            TerminalUI.Panel("Section rule",plate,.025f,.69f,.95f,.006f,muted);
            catalogState = Label(plate, "Catalog state", "",.025f,.71f,.95f,.12f,22);
            nextAction = Label(plate, "Next station", "",.025f,.83f,.96f,.16f,27);
            nextAction.color = completion.color;
            submit = Button(middle, "SUBMIT CATALOG  >", .055f, .82f, .89f, .13f, SubmitCatalog);

            var resources = Frame("Resources", pageRoot, 0, .74f, 1, .26f);
            resourceStrip = resources.parent;
            var repair = Frame("Radiator repair", pageRoot, 0, .74f, 1, .26f);
            repairStrip = repair.parent;
            repairStrip.gameObject.SetActive(false);
            repairStrip.GetComponent<Image>().color = warning;
            Drawing(repair, "Caution", MasterComputerGraphic.Drawing.Caution, .021f, .18f, .084f, .61f, warning);
            Label(repair, "Repair heading", "SHIP REPAIRS NEEDED", .126f, .05f, .515f, .35f, 37).color = warning;
            Drawing(repair, "Warning stripes", MasterComputerGraphic.Drawing.Tape, .493f, .12f, .122f, .21f, warning);
            repairFault = Label(repair, "Fault", "Radiator leaking coolant", .126f, .415f, .52f, .25f, 29);
            repairRoute = Label(repair, "Repair location", "", .126f, .69f, .52f, .235f, 24);
            repairRoute.color = cyan;
            TerminalUI.Panel("Supplies divider", repair, .655f, .09f, .002f, .82f, warning);
            string[] names = { "CRYO CHARGES", "SHIP PARTS", "OXYGEN" };
            Color[] colors = { cyan, good, warning };
            float width = 1f / names.Length;
            for (int i = 0; i < names.Length; i++)
            {
                float x = i * width;
                if (i > 0) TerminalUI.Panel("Resource divider", resources, x, .16f, .001f, .68f, muted * .4f);
                Label(resources, "Resource label " + i, names[i], x + .025f, .13f, width - .05f, .23f, 23).color = muted;
                resourceValues[i] = Label(resources, "Resource value " + i, "--", x + .025f, .39f, width - .05f, .46f, 43);
                resourceValues[i].color = colors[i];
                float row = .065f + .298f * i;
                Label(repair, "Supply " + i, names[i], .68f, row, .24f, .267f, 22).color = muted;
                compactValues[i] = Label(repair, "Stock " + i, "", .918f, row, .059f, .267f, 26);
                compactValues[i].alignment = TextAlignmentOptions.Right;
                compactValues[i].color = colors[i];
            }
        }

        private void SubmitCatalog()
        {
            if (Ready && InUse && !Transitioning && !AlertBlocking && Data != null) Data.Game?.SubmitCatalog();
        }

        private IReadOnlyList<MasterComputerRecord> VisibleLogs => showingArchive ? Data.ArchivedLogs : Data.Logs;
        private int Count => Data == null ? 0 : Page == ScreenPage.Logs ? VisibleLogs.Count : Page == ScreenPage.Tools ? Data.Tools.Count : Data.Alerts.Count;

        private void OpenLogFolder(bool archive)
        {
            if (showingArchive == archive) return;
            showingArchive = archive;
            listPage = 0;
            selected = -1;
            BuildPage();
            (archive ? archiveFolder : activeFolder).Select();
        }

        private void ChangeSelectedLogReadState()
        {
            if (Page != ScreenPage.Logs || selected < 0 || selected >= Count) return;
            var record = Record(selected);
            bool moved = showingArchive ? Data.MarkLogUnread(record) : Data.MarkLogRead(record);
            if (!moved) return;
            selected = -1;
            BuildPage();
            (showingArchive ? archiveFolder : activeFolder).Select();
        }

        private void BuildList()
        {
            var list = Frame("Record list", pageRoot, 0, 0, .30f, 1);
            int count = Count;
            listCount = count;
            listPage = Mathf.Clamp(listPage, 0, Mathf.Max(0, (count - 1) / 6));
            if (Page == ScreenPage.Logs)
            {
                activeFolder = Button(list, "ACTIVE", .025f, .018f, .46f, .10f, () => OpenLogFolder(false));
                archiveFolder = Button(list, "ARCHIVED", .515f, .018f, .46f, .10f, () => OpenLogFolder(true));
                TerminalUI.Panel("Current folder", list, showingArchive ? .515f : .025f, .117f, .46f, .006f, PageColor).raycastTarget = false;
            }
            else Section(list, Page == ScreenPage.Tools ? "R&D / EQUIPMENT" : "SHIP MESSAGES", PageColor);
            string countText = Page == ScreenPage.Alerts ? $"{count:00} FILED / {Data?.UnreadCount ?? 0:00} UNREAD" :
                $"{count:00} {(count == 1 ? "RECORD" : "RECORDS")}";
            recordCount = Label(list, "Count", countText, .055f, .14f, .89f, .06f, 21);
            recordCount.color = muted;
            System.Array.Clear(recordMarks, 0, recordMarks.Length);
            System.Array.Clear(recordLabels, 0, recordLabels.Length);
            for (int i = listPage * 6; i < Mathf.Min(count, listPage * 6 + 6); i++)
            {
                int index = i;
                string title = Page == ScreenPage.Alerts ? (Data.Alerts[i].read ? "  " : "! ") + Data.Alerts[i].title : Record(i).title;
                if (Page == ScreenPage.Tools && Data.IsNewReport(Record(i))) title = "* " + title;
                float y = .23f + (i % 6) * .103f;
                var button = Button(list, $"{i + 1:00}  " + Upper(title), .045f, y, .91f, .093f, () => SelectRecord(index));
                var colors = button.colors;
                colors.normalColor = panel;
                button.colors = colors;
                recordMarks[i % 6] = TerminalUI.Panel("Selected record", button.transform, 0, 0, .014f, 1, PageColor);
                recordMarks[i % 6].raycastTarget = false;
                recordMarks[i % 6].enabled = i == selected;
                var label = button.transform.Find("Label").GetComponent<TMP_Text>();
                label.overflowMode = TextOverflowModes.Ellipsis;
                label.maxVisibleLines = 2;
                recordLabels[i % 6] = label;
                recordLabelText[i % 6] = label.text;
                redactedLabels[i % 6] = Page == ScreenPage.Logs && Data.IsCorrupted(Record(i));

            }
            if (count == 0)
            {
                Drawing(list, "Empty archive symbol", Page == ScreenPage.Logs ? MasterComputerGraphic.Drawing.Disk : Page == ScreenPage.Tools ? MasterComputerGraphic.Drawing.Report : MasterComputerGraphic.Drawing.Clear, .33f, .38f, .34f, .21f, PageColor);
            }
            previous = Button(list, "<", .045f, .875f, .16f, .09f, () => TurnList(-1));
            next = Button(list, ">", .795f, .875f, .16f, .09f, () => TurnList(1));
            pageNumber = Label(list, "List page", $"{listPage + 1}/{Mathf.Max(1, Mathf.CeilToInt(count / 6f))}", .25f, .875f, .50f, .09f, 23);
            pageNumber.alignment = TextAlignmentOptions.Center;
            previous.interactable = listPage > 0;
            next.interactable = (listPage + 1) * 6 < count;

            BuildRecordPanel();
            details = Label(detailContent, "Record body", "", .01f, 0, .97f, 1, 27);
            details.alignment = TextAlignmentOptions.TopLeft;
            if (selected >= 0 && selected < count) ShowRecord(selected);
            else
            {
                detailTitle.text = count == 0 ? (Page == ScreenPage.Alerts ? "ALL CLEAR" : Page == ScreenPage.Logs ? (showingArchive ? "ARCHIVE EMPTY" : "NO UNREAD LOGS") : "NO REPORTS FILED") : "SELECT A RECORD";
                detailMeta.text = "";
                details.text = count == 0 && Page == ScreenPage.Logs && showingArchive
                    ? "Read logs are filed here." : "";
                if (Page == ScreenPage.Alerts && count == 0)
                {
                    bool repair = Data && Data.NeedsRepair;
                    if (repair)
                    {
                        detailTitle.text = Data.GearFault ? "LANDING GEAR" : Data.RadiatorFault ? "RADIATOR LEAK" : "CABIN POWER";
                        detailMeta.text = Data.GearFault ? "LANDER CONSOLE" : RepairLocation(Data.RadiatorFault);
                        details.text = Data.GearFault ? "Balance the three struts." : Data.RadiatorFault ? "Replace the coolant seal." : "Replace the blown fuse.";
                    }
                    recordSymbol.drawing = repair ? MasterComputerGraphic.Drawing.Caution : MasterComputerGraphic.Drawing.Clear;
                    recordSymbol.color = repair ? warning : good;
                    recordSymbol.SetVerticesDirty();
                }
                FitDetails();
            }
        }

        private static string RepairLocation(bool radiator)
        {
            if (radiator)
            {
                var station = UnityEngine.Object.FindAnyObjectByType<RadiatorReadout>();
                return station && !string.IsNullOrWhiteSpace(station.LocationHint)
                    ? station.LocationHint : "RADIATOR";
            }
            var panel = UnityEngine.Object.FindAnyObjectByType<BreakerReadout>();
            return panel && !string.IsNullOrWhiteSpace(panel.Directions) ? panel.Directions : "CABIN BREAKER";
        }

        private void BuildRecordPanel()
        {
            var right = Frame("Record details", pageRoot, .32f, 0, .68f, 1);
            Color accent = PageColor;
            recordAccent = TerminalUI.Panel("Record accent", right, 0, 0, 1, .008f, accent);
            recordStamp = Label(right, "Record stamp", "--", Page == ScreenPage.Logs ? .616f : .74f, .04f, .22f, .065f, 23);
            recordStamp.alignment = TextAlignmentOptions.Right;
            recordStamp.color = accent;
            float bodyY;
            if (Page == ScreenPage.Logs)
            {
                // A document layout gives logs more reading room than the other pages.
                recordSection = Label(right, "Record section", "SHIP LOG", .04f, .04f, .56f, .065f, 24);
                detailTitle = Label(right, "Record title", "", .04f, .14f, .92f, .14f, 38);
                TerminalUI.Panel("Document metadata", right, .04f, .31f, .92f, .14f, panel);
                detailMeta = Label(right, "Record details", "", .055f, .315f, .89f, .13f, 23);
                bodyY = .50f;
                string action = showingArchive ? "MARK AS UNREAD" : "MARK AS READ";
                markRead = Button(right, action, .858f, .021f, .108f, .107f, ChangeSelectedLogReadState);
                markRead.transform.Find("Label").gameObject.SetActive(false);
                var envelope = Drawing(markRead.transform, "Mail", showingArchive ?
                    MasterComputerGraphic.Drawing.OpenEnvelope : MasterComputerGraphic.Drawing.Envelope,
                    .175f, .093f, .65f, .79f, accent);
                var hint = Label(right, "Mail action", action, .538f, .04f, .30f, .065f, 21);
                hint.alignment = TextAlignmentOptions.Right;
                hint.color = accent;
                hint.gameObject.SetActive(false);
                var stamp = recordStamp;
                markRead.FocusChanged = focused =>
                {
                    if (!hint || !stamp) return;
                    envelope.color = focused ? TerminalUI.Dark : accent;
                    hint.gameObject.SetActive(focused);
                    stamp.gameObject.SetActive(!focused);
                };
                markRead.gameObject.SetActive(false);
                if (showingArchive) Label(right, "Document footer", "FILED / READ", .04f, .94f, .49f, .045f, 18).color = muted;
            }
            else if (Page == ScreenPage.Tools)
            {
                recordSection = Label(right, "Record section", "FIELD EQUIPMENT", .04f, .04f, .69f, .065f, 24);
                detailTitle = Label(right, "Record title", "", .04f, .14f, .92f, .14f, 38);
                var meta = TerminalUI.Panel("Equipment classification", right, .04f, .31f, .92f, .20f, panel);
                TerminalUI.Panel("Classification edge", meta.transform, 0, 0, .006f, 1, cyan);
                detailMeta = Label(meta.transform, "Record details", "", .025f, .12f, .95f, .76f, 25);
                Label(right, "Report heading", "OPERATING NOTES", .04f, .55f, .92f, .06f, 22).color = cyan;
                bodyY = .64f;
            }
            else
            {
                recordSection = Label(right, "Record section", "SHIP ALERTS", .04f, .04f, .69f, .065f, 24);
                recordSymbol = Drawing(right, "Priority symbol", MasterComputerGraphic.Drawing.Caution, .045f, .16f, .085f, .13f, warning);
                detailTitle = Label(right, "Record title", "", .16f, .135f, .80f, .18f, 36);
                TerminalUI.Panel("Message priority", right, .04f, .35f, .92f, .10f, panel);
                detailMeta = Label(right, "Record details", "", .055f, .36f, .89f, .08f, 24);
                bodyY = .51f;
            }
            recordSection.color = accent;
            detailTitle.color = accent;
            detailTitle.overflowMode = TextOverflowModes.Ellipsis;
            detailTitle.maxVisibleLines = 2;
            detailMeta.color = muted;
            float bodyEnd = Page == ScreenPage.Logs ? .88f : .91f;
            detailScroll = TerminalUI.Scroll(right, .04f, bodyY, .92f, bodyEnd - bodyY, out detailContent);
            redactionRoot = TerminalUI.Rect("Unreadable sectors", right, .04f, bodyY + .16f, .92f, .22f);
            for (int row = 0; row < 5; row++)
            {
                var band = TerminalUI.Panel("Damaged sector " + row, redactionRoot,
                    0, row * .195f, .85f - (row % 3) * .14f, .13f, new Color(.36f, .46f, .64f, .12f)).rectTransform;
                band.gameObject.AddComponent<RectMask2D>();
                for (int layer = 0; layer < 2; layer++)
                {
                    int index = row * 2 + layer;
                    var text = Label(band, "Unreadable bytes " + layer, "", -.025f, -.4f, 1.08f, 1.8f, 20);
                    // These are texture-like bytes, not readable copy. Keep their cell pitch fixed.
                    Destroy(text.GetComponent<TerminalTextScale>());
                    text.enableAutoSizing = false;
                    text.fontSize = 20;
                    text.textWrappingMode = TextWrappingModes.NoWrap;
                    text.overflowMode = TextOverflowModes.Overflow;
                    text.characterSpacing = -2;
                    redactions[index] = text;
                    redactionSteps[index] = int.MinValue;
                }
            }
            redactionRoot.gameObject.SetActive(false);
            corruptionText = MasterComputerCorruptionText.Create(right);
            corruptionText.AttachToScreen(controls.transform);
        }

        private MasterComputerRecord Record(int index) => Page == ScreenPage.Logs ? VisibleLogs[index] : Data.Tools[index];
        private void TurnList(int direction) { listPage += direction; BuildPage(); }

        public void SelectRecord(int index)
        {
            if (!Ready || Transitioning || index < 0 || index >= Count || Page == ScreenPage.Status) return;
            selected = index;
            ShowRecord(index);
            if (Page == ScreenPage.Logs)
            {
                if (Data.IsCorrupted(Record(index)))
                {
                    if (Time.time >= nextReadKick) { readKick = 1; nextReadKick = Time.time + .5f; }
                    Data.AttemptCorruptedRead(Record(index));
                }
                else lastReadableLog = Record(index);
            }
            for (int i = 0; i < recordMarks.Length; i++)
                if (recordMarks[i] != null) recordMarks[i].enabled = listPage * 6 + i == selected;
            if (Page == ScreenPage.Alerts) Data.ReadAlert(index);
            if (Page == ScreenPage.Tools)
            {
                Data.ReadReport(index);
                if (index / 6 == listPage)
                    recordLabels[index % 6].text = $"{index + 1:00}  " + Upper(Record(index).title);
            }
        }

        private void ShowRecord(int index)
        {
            recordStamp.color = PageColor;
            detailTitle.maxVisibleCharacters = int.MaxValue;
            deniedRecord = Page == ScreenPage.Logs && Data.IsCorrupted(Record(index));
            if (Page == ScreenPage.Logs)
                markRead.gameObject.SetActive(!deniedRecord);
            if (corruptionText != null) corruptionText.gameObject.SetActive(false);
            if (redactionRoot != null) redactionRoot.gameObject.SetActive(deniedRecord);
            if (deniedRecord)
            {
                int variant = Mathf.Clamp(Data.CorruptionVariant(Record(index)), 0, 3);
                if (corruptionVariant != variant) { redactionFlow = 0; possessionAge = 0; }
                corruptionVariant = variant;
                if (variant == 3)
                {
                    redactionRoot.gameObject.SetActive(false);
                    corruptionText.gameObject.SetActive(true);
                    corruptionText.Render(0, 0, 0, GamePreferences.ReducedMotion);
                }
                if (alienFont == null)
                {
                    alienFont = Resources.Load<TMP_FontAsset>("CorruptionAlienFont");
                    if (alienFont != null) MaterialReferenceManager.AddFontAsset(alienFont);
                }
                foreach (var text in redactions)
                {
                    bool alien = variant == 2 && alienFont != null;
                    text.font = alien ? alienFont : TerminalUIAssets.Current.font;
                    text.fontSharedMaterial = text.font.material;
                    text.fontSize = alien ? 30 : 20;
                    text.characterSpacing = alien ? 2 : -2;
                }
                var message = (RectTransform)redactionRoot;
                message.anchorMin = new Vector2(.04f, variant == 2 ? .09f : .12f);
                message.anchorMax = new Vector2(.96f, variant == 2 ? .33f : .34f);
                for (int row = 0; row < 5; row++)
                {
                    var band = (RectTransform)redactions[row * 2].transform.parent;
                    band.gameObject.SetActive(variant != 2 || row < 3);
                    float top = 1 - row * (variant == 2 ? .34f : .195f);
                    band.anchorMax = new Vector2(variant == 2 ? .94f - row * .09f : CorruptionWidths[variant, row], top);
                    band.anchorMin = new Vector2(0, top - (variant == 2 ? .29f : .13f));
                    redactionSteps[row * 2] = redactionSteps[row * 2 + 1] = int.MinValue;
                }
                detailTitle.text = corruptedTitleText = Record(index).title;
                detailMeta.text = variant == 3 ? "" : CorruptionHeaders[variant] + $" / {variant + 1:00}\nRECORDED: --:--:--";
                recordStamp.text = "READ ERROR";
                recordStamp.color = warning;
                details.text = variant == 3 ? "" : CorruptionFailures[variant];
                FitDetails();
                return;
            }
            if (Page == ScreenPage.Alerts)
            {
                var alert = Data.Alerts[index];
                detailTitle.text = Upper(alert.title);
                detailTitle.color = alert.critical ? TerminalUI.Conflict : warning;
                detailMeta.text = alert.critical ? "CRITICAL" : "NOTICE";
                detailMeta.text += "    /    READ";
                detailMeta.color = detailTitle.color;
                recordAccent.color = recordSymbol.color = detailTitle.color;
                recordSymbol.drawing = alert.critical ? MasterComputerGraphic.Drawing.Caution : MasterComputerGraphic.Drawing.Report;
                recordSymbol.SetVerticesDirty();
                recordStamp.text = $"MSG {index + 1:000}";
                details.text = Upper(alert.body);
            }
            else
            {
                var record = Record(index);
                detailTitle.text = Upper(record.title);
                detailMeta.text = Upper(Page == ScreenPage.Logs ? "PERSONNEL: " + record.author + "\nRECORDED: " + record.recordedAt : "USE: " + record.useType + "\nFOUND ON: " + record.foundOn);
                recordStamp.text = (Page == ScreenPage.Logs ? "LOG " : "FILE ") + $"{index + 1:000}";
                details.text = Upper(record.body);
            }
            FitDetails();
        }

        private void FitDetails()
        {
            Canvas.ForceUpdateCanvases();
            float height = details.GetPreferredValues(details.text, Mathf.Max(1, detailScroll.viewport.rect.width - 12), 0).y + 30;
            detailContent.sizeDelta = new Vector2(0, Mathf.Max(height, detailScroll.viewport.rect.height));
            detailScroll.verticalNormalizedPosition = 1;
            // Hide an unneeded handle immediately, before the next ScrollRect layout update.
            detailScroll.verticalScrollbar.gameObject.SetActive(height > detailScroll.viewport.rect.height + .5f);
        }

        private static string Upper(string value) => (value ?? "").ToUpperInvariant();
        private void OnDataChanged() => dirty = true;

        private void Update()
        {
            if (idleCaution && idleCaution.activeSelf != StandbyWarning) idleCaution.SetActive(StandbyWarning);
            if (idleCaution && idleCaution.activeSelf)
                standbyLabel.text = Data.GearFault ? "LANDING GEAR" : Data.RadiatorFault ? "COOLANT LEAK" : "CABIN POWER";
            if (controls == null || !Ready || Transitioning) return;
            if (Data != null && Data.CorruptionEnding && Page == ScreenPage.Logs && !showingArchive && selected >= Count)
            {
                selected = Count - 1;
                if (selected >= 0 && !Data.IsCorrupted(Record(selected)))
                    for (int i = 0; i < Data.Logs.Count; i++)
                        if (Data.Logs[i] == lastReadableLog) { selected = i; break; }
                listPage = Mathf.Max(0, selected / 6);
            }
            if (deniedRecord && Data != null && !Data.CorruptionActive && Page == ScreenPage.Logs)
            {
                selected = Data.Logs.Count > 0 ? 0 : -1;
                for (int i = 0; i < Data.Logs.Count; i++)
                    if (Data.Logs[i] == lastReadableLog) { selected = i; break; }
                listPage = Mathf.Max(0, selected / 6);
            }
            UpdateCorruption();
            if (dirty)
            {
                dirty = false;
                int currentUnread = Data == null ? 0 : Data.UnreadCount;
                if (Page != ScreenPage.Status && (Count != listCount || currentUnread != unread)) BuildPage();
                unread = currentUnread;
                RefreshGate();
            }
            if (Page == ScreenPage.Status) RefreshStatus();
        }

        private void UpdateCorruption()
        {
            bool active = Data != null && Data.CorruptionActive;
            float signal = active ? Data.CorruptionSignal : 0;
            corruptionExitMessage.SetActive(active && Data.CorruptionExitMessage);
            bool still = GamePreferences.ReducedMotion || TerminalPause.BlocksGameplayInput ||
                TerminalSettings.EffectsSuspended || Time.timeScale <= 0 || Intrusion || !InUse;
            archiveSignal.text = active && !Data.CorruptionEnding ? "ARCHIVE / UNREGISTERED RECORDS" : "";
            archiveSignal.color = Color.Lerp(muted, warning, still ? .3f : signal * .6f);
            UpdateAlienInterference(active && !Data.CorruptionEnding && !still ? signal : 0);
            if (ArchivePossessed && corruptionText != null)
            {
                if (!still) possessionAge += Time.deltaTime;
                corruptionText.Render(possessionAge, still ? 0 : signal, Data.CorruptionPosition, GamePreferences.ReducedMotion, Data.CorruptionExitMessage);
            }
            if (!deniedRecord || redactionRoot == null) return;
            // A quiet carrier keeps each strip alive; audible peaks add speed and local tearing.
            if (active && !still)
            {
                redactionFlow += Time.deltaTime * (.7f + signal * (.8f + readKick * .4f));
                readKick = Mathf.MoveTowards(readKick, 0, Time.deltaTime * 1.8f);
            }
            float flow = GamePreferences.ReducedMotion ? 0 : redactionFlow;
            float motion = still ? 0 : signal * (1 + readKick * .35f);
            for (int i = 0; i < redactions.Length; i++)
            {
                var text = redactions[i];
                if (text == null || !text.gameObject.activeInHierarchy) continue;
                bool echo = (i & 1) != 0;
                int row = i / 2;
                float travel = flow * (3.2f + row * .27f) * (row % 2 == 0 ? 1 : -1);
                if (corruptionVariant == 1) travel = flow * (2.2f + row * .16f);
                else if (corruptionVariant == 3) travel = -flow * (1.8f + row * .38f);
                else if (corruptionVariant == 2) travel = flow * (.38f + row * .03f);
                int cell = Mathf.FloorToInt(travel);
                int mutation = Mathf.FloorToInt(flow * (corruptionVariant == 2 ? 1.2f : 4));
                int key = cell * 397 ^ mutation;
                if (redactionSteps[i] != key)
                {
                    text.text = DamagedBytes(corruptionVariant == 2 ? row * 2 : i, cell, mutation, corruptionVariant);
                    redactionSteps[i] = key;
                }
                text.color = TerminalUI.Ink;
                float echoOffset = echo ? (corruptionVariant == 1 ? 13 : 2) : 0;
                text.rectTransform.anchoredPosition = new Vector2(-Mathf.Repeat(travel, 1) * 8 + echoOffset, echo ? 1 : 0);
                text.ForceMeshUpdate();
                var info = text.textInfo;
                for (int c = 0; c < info.characterCount; c++)
                {
                    var character = info.characterInfo[c];
                    if (!character.isVisible) continue;
                    var vertices = info.meshInfo[character.materialReferenceIndex].vertices;
                    var colors = info.meshInfo[character.materialReferenceIndex].colors32;
                    int first = character.vertexIndex;
                    // Heads and long fading tails travel through the letters, inside fixed bar edges.
                    float trail = Mathf.Repeat(c * .045f - flow * .36f + row * .23f, 1);
                    if (corruptionVariant == 1) trail = Mathf.Repeat((c % 12) / 12f - flow * .22f, 1);
                    else if (corruptionVariant == 3) trail = Mathf.Repeat(c * .07f + flow * .28f + row * .3f, 1);
                    else if (corruptionVariant == 2) trail = Mathf.Repeat(Mathf.Abs(c - 34) * .055f + flow * .42f, 1);
                    float glow = Mathf.Pow(1 - trail, 3);
                    float level = .32f + .64f * glow;
                    var ink = Color.Lerp(muted, TerminalUI.Ink, glow);
                    if (corruptionVariant == 2)
                    {
                        level = .78f + .20f * glow;
                        ink = Color.Lerp(muted, TerminalUI.Ink, .65f + glow * .35f);
                    }
                    ink.a = echo ? (corruptionVariant == 2 ? .06f : .18f) + glow * .14f : level;
                    float tear = Mathf.Sin(c * .47f + flow * 4 + row) * motion;
                    float offset = echo ? tear * 1.2f : tear * .6f;
                    for (int v = 0; v < 4; v++)
                    {
                        vertices[first + v] += new Vector3(tear * (echo ? 5 : 2), offset, 0);
                        colors[first + v] = ink;
                    }
                }
                text.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices | TMP_VertexDataUpdateFlags.Colors32);
            }
        }

        private void UpdateAlienInterference(float signal)
        {
            if (Page != ScreenPage.Logs) return;
            for (int i = 0; i < recordLabels.Length; i++)
                if (recordLabels[i] != null)
                    SetAlienInterference(recordLabels[i], recordLabelText[i], redactedLabels[i] ? signal : 0, i, Time.deltaTime);
            if (recordSection != null)
                SetAlienInterference(recordSection, "SHIP LOG", signal, 6, Time.deltaTime);
            if (!deniedRecord) return;
            SetAlienInterference(detailTitle, corruptedTitleText, signal, 7, Time.deltaTime);
            SetAlienInterference(detailMeta, corruptionVariant == 3 ? "" : CorruptionHeaders[corruptionVariant] + $" / {corruptionVariant + 1:00}\nRECORDED: --:--:--", signal, 8, Time.deltaTime);
        }

        private void SetAlienInterference(TMP_Text label, string original, float signal, int slot, float elapsed)
        {
            var burst = alienInterruptions[slot];
            if (burst == null || burst.original != original)
            {
                burst = new AlienInterference { original = original, cooldown = .1f + (float)interferenceRandom.NextDouble() * .8f };
                alienInterruptions[slot] = burst;
            }
            // Each label has its own irregular bursts. Only audible peaks advance them;
            // quiet gaps restore the text, and this random stream never changes gameplay rolls.
            if (alienFont == null || signal < .12f)
            {
                burst.remaining = 0;
                if (label.text != original) label.text = original;
                return;
            }
            burst.remaining = Mathf.Max(0, burst.remaining - elapsed);
            burst.cooldown = Mathf.Max(0, burst.cooldown - elapsed);
            if (burst.cooldown <= 0)
            {
                var letters = new System.Collections.Generic.List<int>();
                for (int i = 0; i < original.Length; i++)
                    if (original[i] >= 'A' && original[i] <= 'Z') letters.Add(i);
                var replacements = new char[original.Length];
                int count = letters.Count == 0 ? 0 : interferenceRandom.Next(1, Mathf.Min(4, letters.Count) + 1);
                for (int i = 0; i < count; i++)
                {
                    int pick = interferenceRandom.Next(letters.Count);
                    int index = letters[pick];
                    letters.RemoveAt(pick);
                    int glyph = interferenceRandom.Next(25);
                    if (glyph >= original[index] - 'A') glyph++;
                    replacements[index] = (char)('A' + glyph);
                }
                var text = new System.Text.StringBuilder();
                for (int i = 0; i < original.Length; i++)
                    if (replacements[i] == 0) text.Append(original[i]);
                    else text.Append("<size=70%><font=\"CorruptionAlienFont\">").Append(replacements[i]).Append("</font></size>");
                burst.text = text.ToString();
                burst.remaining = .10f + (float)interferenceRandom.NextDouble() * .20f;
                burst.cooldown = burst.remaining + .35f + (float)interferenceRandom.NextDouble() * 1.25f;
            }
            string value = burst.remaining > 0 ? burst.text : original;
            label.richText = true;
            if (label.text != value) label.text = value;
        }

        private static string DamagedBytes(int row, int cell, int mutation, int variant)
        {
            string glyphs = variant == 0 ? "0011HMWXZ#%/=+_[]|" : variant == 1 ? "A0F3C9E7B2D4[]=" :
                variant == 3 ? "_:-/|#01X" : "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
            var chars = new char[92];
            for (int i = 0; i < chars.Length; i++)
            {
                int column = i + cell;
                if (variant == 1) column = ((column % 12) + 12) % 12;
                // Stagger mutations across cells instead of replacing an entire bright row at once.
                int revision = (mutation + (column & 7)) / 8;
                uint seed = unchecked((uint)(row * 197 + column * 7919 + revision * 71 + variant * 1543 + 19));
                seed = unchecked(seed * 1664525 + 1013904223);
                if (variant == 2)
                {
                    seed ^= seed >> 16;
                    seed = unchecked(seed * 0x7feb352d);
                    seed ^= seed >> 15;
                }
                chars[i] = glyphs[(int)((seed >> 8) % glyphs.Length)];
                if (variant == 3 && ((i + cell + row * 3) & 15) >= 10) chars[i] = ' ';
                if (variant == 2 && ((i + cell + row * 2) & 7) >= 6) chars[i] = ' ';
            }
            return new string(chars);
        }

        private void RefreshStatus()
        {
            var game = Data == null ? null : Data.Game;
            if (game == null || game.Resources == null) return;
            var r = game.Resources;
            int hull = Mathf.RoundToInt(100f * r.HullPips / Mathf.Max(1, r.MaxHullPips));
            bool critical = r.HullPips <= Mathf.Max(1, r.MaxHullPips / 3);
            shipStatus.text = $"{hull}% / " + (critical ? "CRITICAL" : hull < 100 ? "DAMAGED" : "STABLE");
            shipStatus.color = critical ? TerminalUI.Conflict : hull < 100 ? warning : good;
            hullFill.color = shipStatus.color;
            bool gear = r.SectionDamaged(ResourceManager.HullSection.LandingGear);
            int damageMask = 0;
            for (int i = 0; i < SectionLabels.Length; i++)
            {
                bool electrical = i == 1 && r.Breaker.Fault;
                bool damaged = electrical || (gear && i == 5) || r.SectionDamaged((ResourceManager.HullSection)(i + 1));
                if (damaged) damageMask |= 1 << i;
                sectionLabels[i].text = SectionLabels[i] + (gear && i == 5 ? " / GEAR" : electrical ? " / FUSE" : damaged ? " / HIT" : "");
                sectionLabels[i].color = damaged ? TerminalUI.Conflict : muted;
            }
            hullSchematic.SetDamage(damageMask);
            hullFill.rectTransform.anchorMax = new Vector2(hull / 100f, 1);
            hullCaption.text = r.SectionDamaged(ResourceManager.HullSection.Unlocated) ? "DAMAGE / LOCATION UNKNOWN" : critical ? "REPAIR REQUIRED" : hull < 100 ? "HULL DAMAGE" : "HULL INTACT";
            bool leak = r.SectionDamaged(ResourceManager.HullSection.Radiators);
            bool repair = gear || leak || r.Breaker.Fault;
            if (repairStrip.gameObject.activeSelf != repair)
            {
                resourceStrip.gameObject.SetActive(!repair);
                repairStrip.gameObject.SetActive(repair);
            }
            if (gear)
            {
                repairFault.text = "Landing gear damaged";
                repairRoute.text = "LANDER CONSOLE";
                shipStatus.text = $"{hull}% / GEAR FAULT";
                shipStatus.color = warning;
                hullCaption.text = "BALANCE THE STRUTS";
            }
            else if (repair)
            {
                repairFault.text = leak ? "Radiator leaking coolant" : "Cabin power / " + r.Breaker.Name + " fuse";
                repairRoute.text = RepairLocation(leak);
                if (r.Breaker.Fault)
                {
                    shipStatus.text = $"{hull}% / CHECK POWER";
                    shipStatus.color = warning;
                    hullCaption.text = leak ? "CABIN POWER / COOLANT LEAK" : "CHECK THE CABIN BREAKER";
                }
            }
            if (!gear && leak && !r.Breaker.Fault && !r.SectionDamaged(ResourceManager.HullSection.Unlocated))
                hullCaption.text = r.HasRepairParts ? "REPLACE THE RADIATOR SEAL" : "RESTOCK SHIP PARTS FIRST";
            hullCaption.color = repair ? warning : muted;
            resourceValues[0].text = $"{r.NitrogenCanisters:00}";
            resourceValues[1].text = $"{r.ShipParts:00}";
            resourceValues[2].text = $"{Mathf.Clamp(Mathf.RoundToInt(100f*r.OxygenSeconds/Mathf.Max(.01f,r.OxygenCapacity)),0,100)}%";
            if (repair)
                for (int i = 0; i < compactValues.Length; i++) compactValues[i].text = resourceValues[i].text;
            // The legacy objective tracker explicitly requests a manual submission.
            // On the live ship the cryo station files the catalog itself.
            bool manual = systemLabel == null || Data.CatalogReady || game.CatalogSubmitted;
            submit.gameObject.SetActive(manual);
            submit.interactable = manual && InUse && !AlertBlocking && Data.CatalogReady;
            currentSystem.text = systemLabel ?? $"SYS {game.CurrentSystemNumber:00}";
            completion.text = manual ? (game.CatalogSubmitted ? "SUBMITTED" : "LOG OPEN") : contactName;
            survey.text = progress ?? "AWAITING FIRST CONTACT";
            survey.gameObject.SetActive(manual || requiredTasks == SurveyTask.None);
            var lamps = TerminalUIAssets.Current;
            for (int i = 0; i < pips.Length; ++i)
            {
                var task = (SurveyTask)(1 << i);
                bool show = !manual && (requiredTasks & task) != 0;
                pips[i].gameObject.SetActive(show);
                pipNames[i].gameObject.SetActive(show);
                if (!show) continue;
                bool lit = (filedTasks & task) != 0;
                var style = lit ? MasterComputerGraphic.Drawing.LitStar : MasterComputerGraphic.Drawing.HollowStar;
                if (pips[i].drawing != style)
                {
                    pips[i].drawing = style;
                    pips[i].SetVerticesDirty();
                }
                pips[i].color = !lit ? TerminalUI.Ink : i == 0 ? lamps.telescopeLamp :
                    i == 1 ? lamps.waveformLamp : i == 2 ? lamps.compositionLamp : lamps.surfaceLamp;
            }
            surfaceState.text = fieldState ?? "";
            surfaceState.color = fieldState == "SITE FOUND / TESTS DUE" ? warning : TerminalUI.Ink;
            catalogState.color = !manual && cryoReady ? good : muted;
            catalogState.text = manual ? (game.CatalogSubmitted ? "CATALOG ACCEPTED" :
                Data.CatalogReady ? "READY FOR SUBMISSION" : "COMPLETE REQUIRED SCANS") :
                cryoReady ? "CRYO READY" : "CRYO LOCKED";
            nextAction.text = manual ? "" : nextStep + "  >";
        }

        private void RefreshGate()
        {
            bool alert = Ready && !Transitioning && AlertBlocking;
            pendingLogs.gameObject.SetActive(Ready && Page == ScreenPage.Status && Data != null &&
                Data.PendingLogCount > 0 && !Data.CorruptionActive && !alert);
            bool allowCatalog = Ready && Page == ScreenPage.Status && Data != null && systemLabel != null &&
                !Data.CorruptionActive && !alert && !Transitioning;
            if (!allowCatalog && checklistOpen) ShowChecklist(false);
            catalogButton.gameObject.SetActive(allowCatalog);
            controls.interactable = controls.blocksRaycasts = Ready && InUse && !alert;
            // Exit stays available while page controls wait for their new content.
            pageFade.interactable = pageFade.blocksRaycasts = Ready && InUse && !Transitioning && !alert;
            warningRoot.parent.gameObject.SetActive(alert);
            reviewAlert.interactable = InUse;
            if (alert)
            {
                foreach (var message in Data.Alerts)
                    if (!message.read) { alertText.text = message.title; break; }
            }
            if (alert && InUse && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(reviewAlert.gameObject);
        }

        private void OnDestroy()
        {
            EndIntrusion();
            if (Data != null) Data.Changed -= OnDataChanged;
        }
    }
}
