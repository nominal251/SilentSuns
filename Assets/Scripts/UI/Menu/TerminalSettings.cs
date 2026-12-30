using static SilentSuns.Menu.ControlLegend;
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SilentSuns.Menu
{
    public partial class TerminalSettings : MonoBehaviour
    {
        // Retained for the scene's existing UnityEvent connections.
        [SerializeField] private Slider fxSlider, musicSlider, sensitivitySlider;
        [SerializeField] private TMP_Text fxValue, musicValue, sensitivityValue;
        [SerializeField] private Toggle motionToggle, bootToggle;
        [SerializeField] private TerminalMenu menu;
        private RectTransform content;
        private RectTransform settingsFace;
        private RectTransform scrollArea, bindingTabs;
        private TerminalButton keyboardTab, controllerTab;
        private bool controllerBindings;
        private TerminalSlider frameSlider;
        private TMP_Text frameValue;
        private CanvasGroup frameRow;
        private TerminalButton modeButton, resolutionButton;
        private TMP_Text description, heading;
        private TMP_Text resetLabel;
        private TMP_Text changesLabel;
        private TerminalButton applyButton;
        private string conflict = "";
        private readonly List<Action> refreshBindingLabels = new List<Action>();
        private float nextStatusCheck;
        public bool HasChanges => GamePreferences.HasChanges || TerminalBindings.HasChanges || TerminalDisplayOptions.HasChanges;
        public bool CanApply => !TerminalBindings.Listening && !TerminalDisplayOptions.Pending && TerminalBindings.ConflictWarning().Length == 0;
        private TMP_InputField search;
        private GameObject first;
        private string tab = "GENERAL";
        private readonly List<Row> rows = new List<Row>();
        private readonly Dictionary<string, GameObject> tabsByName = new Dictionary<string, GameObject>();
        private bool built;
        private int resolutionIndex;
        private FullScreenMode displayMode;
        private readonly List<Vector2Int> resolutions = new List<Vector2Int>();
        private struct Row { public string name, tab, help; public Action<RectTransform> draw; }
        public GameObject FirstControl { get { Build(); return tabsByName.TryGetValue(tab, out var button) ? button : first; } }
        public string CurrentTab => tab;
        private static TerminalSettings openSettings;
        // The display scripts read this without changing the player's saved effects settings.
        public static bool EffectsSuspended => openSettings != null ||
            (TerminalModal.Current != null && TerminalModal.Current.ClearDisplay);

        private void OnEnable()
        {
            openSettings = this;
            GamePreferences.BeginEdit();
            TerminalBindings.BeginEdit();
            TerminalDisplayOptions.BeginEdit();
            Build();
            ReadDisplayMode();
            ShowTab(tab);
            GamePreferences.Changed += UpdateFrameLimit;
            Application.wantsToQuit += ConfirmApplicationExit;
        }
        private void OnDisable()
        {
            GamePreferences.Changed -= UpdateFrameLimit;
            Application.wantsToQuit -= ConfirmApplicationExit;
            if (TerminalDropdown.Current != null) TerminalDropdown.Current.Close();
            TerminalBindings.Cancel();
            if (openSettings == this)
            {
                openSettings = null;
                GamePreferences.EndEdit();
                TerminalBindings.EndEdit();
                TerminalDisplayOptions.EndEdit();
            }
        }
        private void Update()
        {
            if (!built) return;
            if (Time.unscaledTime >= nextStatusCheck)
            {
                nextStatusCheck = Time.unscaledTime + .15f;
                conflict = TerminalBindings.ConflictWarning();
                foreach (var refresh in refreshBindingLabels) refresh();
                bool changed = HasChanges;
                applyButton.interactable = changed && !TerminalBindings.Listening &&
                    !TerminalDisplayOptions.Pending && conflict.Length == 0;
                description.gameObject.SetActive(conflict.Length == 0);
                changesLabel.gameObject.SetActive(conflict.Length != 0);
                if (conflict.Length != 0)
                {
                    var conflicts=conflict.Split(new[]{"\n\n"}, StringSplitOptions.RemoveEmptyEntries);
                    changesLabel.text = "Key conflict   " + conflicts[1] + (conflicts.Length>2 ? $"   (+{conflicts.Length-2})" : "");
                }
                else changesLabel.text = "";
                saveState.text = changed ? "Unsaved changes" : "";
            }
            changesLabel.color = conflict.Length > 0 ? TerminalUI.Conflict : TerminalUI.Ink;
        }
        public bool ApplyChanges()
        {
            if (!CanApply) return false;
            TerminalBindings.ApplyEdits();
            TerminalDisplayOptions.ApplyEdits();
            GamePreferences.ApplyEdits();
            if (description) description.text = "SETTINGS SAVED";
            nextStatusCheck = 0;
            return true;
        }
        public void DiscardChanges()
        {
            TerminalBindings.DiscardEdits();
            TerminalDisplayOptions.DiscardEdits();
            GamePreferences.DiscardEdits();
            if (description) description.text = "CHANGES DISCARDED";
            nextStatusCheck = 0;
        }
        public void RequestLeave(Action leave)
        {
            if (!HasChanges) { leave(); return; }
            var modal = TerminalModal.Open("UNAPPLIED SETTINGS", "APPLY SETTINGS OR DISCARD CHANGES?\nESC / X RETURNS TO SETTINGS.");
            modal.ClearDisplay = true;
            var apply = TerminalUI.Button(modal.Body, "APPLY SETTINGS", 0, .65f, .48f, .15f, () =>
            {
                if (!ApplyChanges()) return;
                modal.Close();
                leave();
            });
            TerminalUI.Button(modal.Body, "DISCARD CHANGES", .52f, .65f, .48f, .15f, () =>
            {
                DiscardChanges();
                modal.Close();
                leave();
            });
            string warning = TerminalBindings.ConflictWarning();
            apply.interactable = CanApply;
            if (warning.Length > 0)
            {
                modal.Message.text = warning;
                modal.Message.color = TerminalUI.Conflict;
            }
        }
        private bool ConfirmApplicationExit()
        {
            if (!HasChanges) return true;
            RequestLeave(() => Application.Quit());
            return false;
        }
        public void SetFX(float value) { GamePreferences.SetFX(value); }
        public void SetMusic(float value) { GamePreferences.SetMusic(value); }
        public void SetSensitivity(float value) { GamePreferences.SetMouseSensitivity(value); }
        public void SetBoot(bool value) { GamePreferences.SetPlayBoot(value); }
        public void SetMotion(bool value)
        {
            GamePreferences.SetReducedMotion(value);
            if (menu != null) menu.SetReducedMotion(value);
        }

        private void Build()
        {
            if (built || TerminalUIAssets.Current == null) return;
            built = true;
            foreach (Transform child in transform) child.gameObject.SetActive(false);
            TerminalUI.Panel("Settings border", transform, .023f, .106f, .954f, .798f, TerminalUI.Ink);
            var face = TerminalUI.Panel("Tabbed settings", transform, .025f, .11f, .95f, .79f, TerminalUI.Blue);
            settingsFace = face.rectTransform;
            var root = face.transform;
            TerminalUI.Text("Menu title", root, "TERMINAL SETTINGS", .029f,.014f,.234f,.096f,40);
            search = TerminalUI.Search(root, _ => Refresh());
            Flat("Navigation", root, .029f,.14f,.217f,.73f,TerminalUI.Dark);
            string[] tabs = { "GENERAL", "VIDEO", "AUDIO", "KEYBINDS", "ACCESSIBILITY" };
            for (int i = 0; i < tabs.Length; i++)
            {
                string item = tabs[i];
                var button = TerminalUI.Button(root, item, .029f, .164f + i*.109f, .217f, .098f, () => ShowTab(item));
                StyleButton(button, Category(item), 36, .09f,.86f);
                Flat("Current page",button.transform,0,0,.024f,1,Mint);
                tabsByName[item] = button.gameObject;
                if (i == 0) first = button.gameObject;
            }
            heading = TerminalUI.Text("Title",root,"",.28f,.128f,.685f,.086f,38);
            heading.color = Mint;
            Flat("Section rule",root,.28f,.224f,.684f,.004f,Rule);
            scrollArea = (RectTransform)TerminalUI.Scroll(root,.28f,.237f,.691f,.506f,out content).transform;
            bindingTabs = TerminalUI.Rect("Binding devices",root,.28f,.12f,.684f,.09f);
            keyboardTab = TerminalUI.Button(bindingTabs, "KEYBOARD / MOUSE", 0,0,.54f,1,()=>ShowBindingDevice(false));
            controllerTab = TerminalUI.Button(bindingTabs, "CONTROLLER", .56f,0,.44f,1,()=>ShowBindingDevice(true));
            StyleButton(keyboardTab,"Keyboard + mouse",34);
            StyleButton(controllerTab,"Controller",34);
            foreach (var button in new[]{ keyboardTab,controllerTab })
                Flat("Selected device",button.transform,0,.93f,1,.07f,Mint);
            Flat("Help strip",root,.28f,.763f,.684f,.112f,TerminalUI.Dark);
            description = TerminalUI.Text("Setting description",root,"",.293f,.763f,.661f,.112f,29);
            description.color = Mint;
            changesLabel = TerminalUI.Text("Changes status",root,"",.293f,.763f,.661f,.112f,26);
            saveState = TerminalUI.Text("Draft",root,"",.28f,.91f,.30f,.077f,26);
            saveState.color = new Color32(253,209,124,255);
            Flat("Footer rule",root,.029f,.897f,.935f,.003f,Rule);
            backButton = TerminalUI.Button(root,"BACK [ESC]",.029f,.913f,.217f,.074f,Back);
            StyleButton(backButton,"Back",30,.33f,.65f);
            var backCap = Mark(backButton.transform, .03f,.064f,.25f,.87f);
            backCap.kind = SettingsGlyph.Kind.Key;
            var escape=TerminalUI.Text("Escape",backButton.transform,"Esc",.03f,.045f,.25f,.86f,24);
            escape.alignment=TextAlignmentOptions.Midline;
            backButton.FocusChanged = lit => backCap.color = escape.color = lit ? TerminalUI.Dark : TerminalUI.Ink;
            applyButton = TerminalUI.Button(root,"APPLY SETTINGS",.788f,.913f,.176f,.074f,()=>ApplyChanges());
            StyleButton(applyButton,"Apply",31).alignment=TextAlignmentOptions.Midline;
            var applyColors = applyButton.colors;
            applyColors.disabledColor = new Color32(34,43,96,255);
            applyButton.colors = applyColors;
            resetButton = TerminalUI.Button(root,"RESET TAB",.579f,.913f,.19f,.074f,AskReset);
            resetLabel=StyleButton(resetButton,"Reset page",29);
            resetLabel.alignment=TextAlignmentOptions.Midline;
            DefineRows();
        }

        private void Back()
        {
            if (menu != null) menu.BackToMenu();
            else GetComponentInParent<TerminalPause>().CloseSettings();
        }

        public void ShowTab(string name)
        {
            tab = name;
            if (!built) return;
            search.SetTextWithoutNotify("");
            Refresh();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(FirstControl);
        }

        public void ShowBindingDevice(bool controller)
        {
            controllerBindings = controller;
            Refresh();
            EventSystem.current?.SetSelectedGameObject(controller ? controllerTab.gameObject : keyboardTab.gameObject);
        }

        private void Add(string area, string name, string help, Action<RectTransform> draw)
        {
            rows.Add(new Row { tab = area, name = name, help = help, draw = draw });
        }
        private void Option(string area, string name, string help, string key, float fallback, float min, float max, string suffix = "")
        {
            Add(area, name, help, row => MakeSlider(row, name, GamePreferences.Read(key, fallback, min, max), min, max,
                value => GamePreferences.SetOption(key, value), suffix));
        }
        private void Flag(string area, string name, string help, Func<bool> read, Action<bool> save)
        {
            Add(area, name, help, row =>
            {
                TMP_Text value=null;
                var button=TerminalUI.Button(row,name+" toggle",0,.035f,1,.93f,()=>{
                    save(!read());
                    value.text=read()?"On":"Off";
                });
                value = ActionValue(button, Caption(name),read()?"On":"Off");
            });
        }
        private void ActionRow(string area, string name, string help, UnityEngine.Events.UnityAction action)
        {
            Add(area, name, help, row => ActionValue(TerminalUI.Button(row,name+" >",0,.035f,1,.93f,action),Caption(name),">"));
        }

        private void DefineRows()
        {
            Flag("ACCESSIBILITY","SOUND CAPTIONS","Show ship sounds, suit alarms and nearby hazards as text, even when muted.",
                () => GamePreferences.SoundCaptions, v => GamePreferences.SetOption("SoundCaptions", v ? 1 : 0));
            Option("ACCESSIBILITY","CAPTION SIZE","Adjust sound captions independently of menu text.","CaptionScale",1,1,1.6f,"x");
            Flag("ACCESSIBILITY","REDUCE FLASHES","Steady warning lamps and smooth power cuts without disabling normal movement. Reduced effects also enables this.",
                () => GamePreferences.Read("SteadyLights",0,0,1)>0, v => GamePreferences.SetOption("SteadyLights", v ? 1 : 0));
            Flag("ACCESSIBILITY","USE SYMBOLS","Number samples and slots, mark pH matches and add repair symbols.",
                () => GamePreferences.PatternCues, v => GamePreferences.SetOption("PatternCues", v ? 1 : 0));

            Flag("GENERAL", "PLAY DIAGNOSTICS ON START", "Show the ship diagnostic log on the next startup. SPACE skips the current log.", () => GamePreferences.PlayBoot, SetBoot);
            Add("GENERAL", "MOUSE SENSITIVITY", "Changes mouse look speed during gameplay.", row => MakeSlider(row, "MOUSE SENSITIVITY", GamePreferences.MouseSensitivity, .1f, 3, SetSensitivity, "x"));
            Option("GENERAL", "CONTROLLER SENSITIVITY", "Changes right-stick look speed during gameplay.", "ControllerSensitivity", 1, .1f, 3, "x");
            Flag("GENERAL", "INVERT LOOK X", "Reverse left and right when looking around with the mouse or right stick.", () => GamePreferences.InvertHorizontal, v => GamePreferences.SetOption("InvertHorizontal", v ? 1 : 0));
            Flag("GENERAL", "INVERT LOOK Y", "Reverse up and down when looking around with the mouse or right stick.", () => GamePreferences.InvertLook, v => GamePreferences.SetOption("InvertLook", v ? 1 : 0));
            Option("GENERAL", "CONTROLLER DEAD ZONE", "Ignore small stick movements near the center. Increase this if your controller drifts.", "DeadZone", .15f, .05f, .45f);
            ActionRow("GENERAL", "CONTROLLER CALIBRATION", "Watch both sticks and adjust the dead zone. Stick centers should remain still when untouched.", () => OpenCalibration(TerminalCalibration.Controller));
            Option("GENERAL", "CURSOR SIZE", "Size of the pointer while using menus. Does not change the gameplay crosshair.", "CursorSize", 1, .75f, 2, "x");
            Flag("GENERAL", "DARK CURSOR", "Switch between a light and dark menu pointer.", () => GamePreferences.DarkCursor, v => GamePreferences.SetOption("DarkCursor", v ? 1 : 0));
            Flag("GENERAL", "CURSOR OUTLINE", "Add a contrasting edge to the menu pointer.", () => GamePreferences.CursorOutline, v => GamePreferences.SetOption("CursorOutline", v ? 1 : 0));

            Option("VIDEO", "BRIGHTNESS", "Adjust overall display exposure. Use calibration to keep dark details visible.", "Brightness", 0, -.6f, .6f);
            Option("VIDEO", "CONTRAST", "Adjust the difference between dark and light areas.", "Contrast", 1, .65f, 1.5f, "x");
            Option("VIDEO", "TEXT SIZE", "Enlarge menu text. Long settings lists scroll to keep controls accessible.", "TextScale", 1, 1, 1.25f, "x");
            Option("VIDEO", "CRT INTENSITY", "Adjust scanlines, phosphor texture, glow, and interference.", "CRTIntensity", 1, 0, 1.4f, "x");
            Flag("VIDEO", "DISABLE MOTION BLUR", "Keep the view sharp during turns in scenes that use camera blur. Reduced effects also disables blur.", () => GamePreferences.DisableBlur, v => GamePreferences.SetOption("DisableBlur", v ? 1 : 0));
            Flag("VIDEO", "REDUCED EFFECTS", "Use smooth fades and suppress animated CRT faults and light flickers.", () => GamePreferences.ReducedMotion, SetMotion);
            ActionRow("VIDEO", "COMFORT PRESET", "Larger text, gentler CRT texture, and reduced effects. You can still adjust each setting.", () => { GamePreferences.ComfortPreset(true); Refresh(); });
            ActionRow("VIDEO", "ORIGINAL PRESET", "Restore the standard text size and full CRT presentation.", () => { GamePreferences.ComfortPreset(false); Refresh(); });
            ActionRow("VIDEO", "DISPLAY CALIBRATION", "Adjust brightness and contrast against black shapes, white text, and a blue panel.", () => OpenCalibration(TerminalCalibration.Display));
            ActionRow("VIDEO", "SCREEN BOUNDARIES", "Move interface content away from the edges. Keep all four corner markers visible.", () => OpenCalibration(TerminalCalibration.Boundaries));
            Flag("VIDEO", "VSYNC", "Match screen refresh to reduce tearing. When enabled, the display controls the frame rate.", () => QualitySettings.vSyncCount > 0, v => { GamePreferences.SetOption("VSync", v ? 1 : 0); TerminalDisplayOptions.ApplyFrameRate(); });
            Add("VIDEO", "FRAME LIMIT", "Maximum frame rate when VSync is off. VSync uses the monitor's refresh rate instead.", row =>
            {
                frameSlider = MakeSlider(row, "FRAME LIMIT", GamePreferences.Read("FrameCap", 120, 30, 240), 30, 240,
                    v => { GamePreferences.SetOption("FrameCap", Mathf.RoundToInt(v)); TerminalDisplayOptions.ApplyFrameRate(); }, " FPS");
                frameSlider.wholeNumbers = true;
                frameValue = row.Find("Value").GetComponent<TMP_Text>();
                frameRow = row.gameObject.AddComponent<CanvasGroup>();
                UpdateFrameLimit();
            });
            displayMode = Screen.fullScreenMode;
            foreach (var res in Screen.resolutions)
            {
                var size = new Vector2Int(res.width, res.height);
                if (!resolutions.Contains(size) && size.x >= 800 && size.y >= 600) resolutions.Add(size);
            }
            var current = new Vector2Int(Screen.width, Screen.height);
            if (!resolutions.Contains(current)) resolutions.Add(current);
            resolutionIndex = resolutions.IndexOf(current);
            Add("VIDEO", "WINDOW MODE", "Choosing a mode applies it immediately. Confirm within 15 seconds or it reverts.", row =>
            {
                modeButton = TerminalUI.Button(row, ModeName() + " [v]", 0, .08f, 1, .84f, () =>
                {
                    FullScreenMode[] modes = { FullScreenMode.Windowed, FullScreenMode.FullScreenWindow, FullScreenMode.ExclusiveFullScreen };
                    TerminalDropdown.Open(modeButton, settingsFace, new[] { "WINDOWED", "BORDERLESS", "FULLSCREEN" },
                        Array.IndexOf(modes, displayMode), i => ApplyDisplay(resolutionIndex, modes[i]));
                });
                ActionValue(modeButton,"Window mode",ModeName().Split(':')[1].Trim()+"  v");
            });
            Add("VIDEO", "RESOLUTION", "Choose from your display's supported resolutions. Applies immediately with a 15-second confirmation.", row =>
            {
                resolutionButton = TerminalUI.Button(row, ResolutionName() + " [v]", 0, .08f, 1, .84f, () =>
                {
                    var labels = resolutions.ConvertAll(size => size.x + " x " + size.y);
                    TerminalDropdown.Open(resolutionButton, settingsFace, labels, resolutionIndex,
                        i => ApplyDisplay(i, displayMode));
                });
                ActionValue(resolutionButton,"Resolution",ResolutionName().Split(':')[1].Trim()+"  v");
            });
            Add("AUDIO", "GAMEPLAY SOUND EFFECTS", "Gameplay effects and instrument sounds. Menu sounds have their own slider.", row => MakeSlider(row, "GAMEPLAY SFX", GamePreferences.FX, 0, 1, SetFX, "%"));
            Add("AUDIO", "MUSIC", "Music volume, including the main-menu track.", row => MakeSlider(row, "MUSIC", GamePreferences.Music, 0, 1, SetMusic, "%"));
            Option("AUDIO", "INTERFACE SOUNDS", "Menu clicks, typing, terminal hum, and controller notices.", "Interface", .65f, 0, 1, "%");
            Flag("AUDIO", "MUTE WHEN UNFOCUSED", "Silence the game while you use another window.", () => GamePreferences.MuteUnfocused, v => GamePreferences.SetOption("MuteUnfocused", v ? 1 : 0));
        }
        private string ModeName() => "WINDOW MODE: " + (displayMode == FullScreenMode.Windowed ? "WINDOWED" : displayMode == FullScreenMode.FullScreenWindow ? "BORDERLESS" : "FULLSCREEN");
        private string ResolutionName() => "RESOLUTION: " + resolutions[resolutionIndex].x + " x " + resolutions[resolutionIndex].y;
        private void ReadDisplayMode()
        {
            if (!built) return;
            displayMode = Screen.fullScreenMode;
            var current = new Vector2Int(Screen.width, Screen.height);
            if (!resolutions.Contains(current)) resolutions.Add(current);
            resolutionIndex = resolutions.IndexOf(current);
        }
        private void OpenCalibration(Action open)
        {
            open();
            TerminalModal.Current.closed += () =>
            {
                if (this == null || !isActiveAndEnabled) return;
                // Calibration edits the same draft. Update the sliders behind it without jumping the list.
                Vector2 position = content.anchoredPosition;
                Refresh();
                content.anchoredPosition = position;
            };
        }
        private void ApplyDisplay(int index, FullScreenMode mode)
        {
            int previousIndex = resolutionIndex;
            FullScreenMode previousMode = displayMode;
            resolutionIndex = index;
            displayMode = mode;
            UpdateDisplayLabels();
            TerminalDisplayOptions.Apply(resolutions[index].x, resolutions[index].y, mode, accepted =>
            {
                if (!accepted) { resolutionIndex = previousIndex; displayMode = previousMode; }
                if (this != null) UpdateDisplayLabels();
            });
        }
        private void UpdateDisplayLabels()
        {
            if (modeButton != null) modeButton.transform.Find("Setting value").GetComponent<TMP_Text>().text = ModeName().Split(':')[1].Trim()+"  v";
            if (resolutionButton != null) resolutionButton.transform.Find("Setting value").GetComponent<TMP_Text>().text = ResolutionName().Split(':')[1].Trim()+"  v";
        }
        private readonly List<Selectable> currentRows = new List<Selectable>();
        private void UpdateFrameLimit()
        {
            if (frameSlider == null || !frameSlider.gameObject.activeInHierarchy) return;
            bool vsync = GamePreferences.Read("VSync", 1, 0, 1) > 0;
            bool skipChanged = frameSlider.interactable == vsync;
            frameSlider.interactable = !vsync;
            if (skipChanged && currentRows.Contains(frameSlider))
                WireNavigation(currentRows, bindingTabs.gameObject.activeSelf);
            frameRow.alpha = vsync ? .45f : 1;
            frameValue.text = vsync ? "VSYNC" : Mathf.RoundToInt(frameSlider.value) + " FPS";
        }

        private void Refresh()
        {
            if (!built) return;
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (selected != null && selected.transform.IsChildOf(content)) EventSystem.current.SetSelectedGameObject(FirstControl);
            foreach (Transform child in content) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
            refreshBindingLabels.Clear();
            modeButtons.Clear();
            var visible = new List<Row>();
            int sectionCount = 0;
            string query = search.text.Trim();
            bool keybinds = tab == "KEYBINDS";
            bool searching=query.Length>0;
            bindingTabs.gameObject.SetActive(keybinds && !searching);
            heading.gameObject.SetActive(!keybinds || searching);
            foreach(var item in tabsByName)
                SetCurrent(item.Value.GetComponent<TerminalButton>(),item.Key==tab && !searching,"Current page");
            SetCurrent(keyboardTab,!controllerBindings,"Selected device");
            SetCurrent(controllerTab,controllerBindings,"Selected device");
            resetButton.gameObject.SetActive(!searching);
            foreach (var row in rows)
                if (query.Length > 0 ? (row.name + " " + row.help + " " + row.tab + " " + Caption(row.name) + " " + Category(row.tab)).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 : row.tab == tab) visible.Add(row);
            if (tab == "KEYBINDS" || query.Length > 0)
            {
                foreach (string section in new[] { "ON FOOT", "IN SHIP", "ON FOOT + IN SHIP" })
                {
                    var sectionRows = new List<Row>();
                    foreach (var pair in TerminalBindings.Editable())
                    {
                        var action = pair.action; int index = pair.index;
                        string context = TerminalBindings.MovementContext(action, index);
                        // Controls without a movement restriction, like Interact, also work in both locations.
                        if (context.Length == 0) context = "ON FOOT + IN SHIP";
                        if (context != section) continue;
                        bool pad = TerminalBindings.IsController(action, index);
                        if (!searching && pad != controllerBindings) continue;
                        string name = (pad ? "PAD / " : "KEY / ") + TerminalBindings.Label(action, index);
                        string keywords = name + " " + action.GetBindingDisplayString(index) + " " + BindingTitle(action,index) + " " + (pad ? "controller" : "keyboard mouse");
                        if (query.Length > 0 && keywords.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0) continue;
                        sectionRows.Add(new Row
                        {
                            tab = "KEYBINDS",
                            name = name,
                            help = TerminalBindings.Description(action),
                            draw = row => DrawBinding(row,action,index,name)
                        });
                    }
                    if (sectionRows.Count == 0) continue;
                    sectionCount++;
                    visible.Add(new Row { name = section, tab = "KEYBINDS", draw = row =>
                        TerminalUI.Text("Section heading", row, section, .02f, .15f, .96f, .7f, 26) });
                    visible.AddRange(sectionRows);
                }
            }
            float height = 71 * GamePreferences.TextScale;
            float top=0;
            currentRows.Clear();
            for (int i = 0; i < visible.Count; i++)
            {
                var row = visible[i];
                var rect = TerminalUI.Rect(row.name, content, 0, 0, 1, 1);
                rect.anchorMin = new Vector2(0, 1); rect.anchorMax = Vector2.one; rect.pivot = new Vector2(.5f, 1);
                float h = row.help == null ? height*.55f : height;
                rect.sizeDelta = new Vector2(0,h);
                rect.anchoredPosition = Vector2.down * top;
                top += h;
                row.draw(rect);
                if(row.help==null) continue;
                Flat("Row rule",rect,0,.982f,1,.018f,Rule);
                foreach (var selectable in rect.GetComponentsInChildren<Selectable>())
                {
                    if (selectable.transform.parent != rect) continue;
                    currentRows.Add(selectable);
                    selectable.gameObject.AddComponent<TerminalSettingHelp>().show = () =>
                    {
                        if(!TerminalBindings.Listening) description.text = row.help;
                    };
                }
            }
            content.sizeDelta = new Vector2(0,Mathf.Max(1,top));
            content.GetComponentInParent<TerminalScroll>().ResetPosition();
            heading.text = searching ? "Search results / " + (visible.Count - sectionCount) : Category(tab);
            resetLabel.text = keybinds ? (controllerBindings ? "Reset controller" : "Reset keyboard") : "Reset page";
            description.text = visible.Count==0 ? "No matches. Try a shorter word." :
                searching ? "Select a result to change it. Choose a category to clear search." :
                keybinds ? "Select a key to rebind it. Select a boxed Tap or Hold to switch modes." :
                "Select a setting for details. Apply saves your changes.";
            WireNavigation(currentRows, keybinds && !searching);
        }

        private TerminalSlider MakeSlider(RectTransform row, string name, float value, float min, float max, Action<float> save, string suffix)
        {
            var background = Flat("Row",row,0,0,1,.982f,TerminalUI.Blue);
            var label = TerminalUI.Text("Label",row,Caption(name),.02f,0,.43f,1,34);
            var number = TerminalUI.Text("Value",row,"",.824f,0,.16f,1,31);
            number.alignment = TextAlignmentOptions.MidlineRight;
            var track = TerminalUI.Panel("Track",row,.46f,.08f,.35f,.84f,Color.clear);
            var strip = Mark(track.transform,0,.32f,1,.36f);
            strip.kind=SettingsGlyph.Kind.Rail;
            strip.color=TerminalUI.Ink;
            var slider=track.gameObject.AddComponent<TerminalSlider>();
            slider.SetDisplay(menu==null ? null : menu.GetComponentInChildren<TerminalDisplay>(true));
            var area=TerminalUI.Rect("Handle area",track.transform,0,0,1,1);
            var handle=Flat("Handle",area,0,.22f,0,.56f,TerminalUI.Ink);
            handle.rectTransform.sizeDelta=new Vector2(6,0);
            slider.handleRect=handle.rectTransform;
            slider.FocusChanged = lit => {
                background.color=lit ? TerminalUI.Ink : TerminalUI.Blue;
                number.color=label.color=lit ? TerminalUI.Dark : TerminalUI.Ink;
                handle.color=strip.color=lit ? TerminalUI.Blue : TerminalUI.Ink;
            };
            slider.minValue=min; slider.maxValue=max;
            slider.SetValueWithoutNotify(value);
            void Show(float v)
            {
                strip.share=slider.normalizedValue;
                strip.SetVerticesDirty();
                number.text = suffix=="%" || name=="TEXT SIZE" || name=="CRT INTENSITY" || name=="CONTROLLER DEAD ZONE"
                    ? Mathf.RoundToInt(v*100)+"%" : suffix==" FPS" ? Mathf.RoundToInt(v)+suffix : v.ToString("0.00")+suffix;
            }
            Show(value);
            slider.onValueChanged.AddListener(v=>{save(v);Show(v);});
            return slider;
        }

        private void AskReset()
        {
            string selectedTab = tab;
            bool selectedController = controllerBindings;
            string title = tab == "KEYBINDS" ? (selectedController ? "CONTROLLER" : "KEYBOARD") : tab;
            var modal = TerminalModal.Open("RESET " + title, "RESTORE DEFAULTS FOR THIS TAB?\nOTHER TABS WILL KEEP THEIR SETTINGS.");
            TerminalUI.Button(modal.Body, "RESET " + title, 0, .68f, .48f, .16f, () =>
            {
                if (selectedTab == "KEYBINDS") TerminalBindings.ResetDevice(selectedController);
                else ResetTab(selectedTab);
                modal.Close();
                Refresh();
                if (selectedTab == "VIDEO" && TerminalModal.Current != null)
                    TerminalModal.Current.closed += () => StartCoroutine(ReadModeAfterPreview());
            });
            TerminalUI.Button(modal.Body, "CANCEL", .52f, .68f, .48f, .16f, modal.Close);
        }
        private System.Collections.IEnumerator ReadModeAfterPreview()
        {
            yield return null; // Screen.SetResolution takes effect at the end of the frame.
            ReadDisplayMode();
            UpdateDisplayLabels();
        }
        public static void ResetTab(string area)
        {
            if (area == "KEYBINDS") { TerminalBindings.Reset(); return; }
            string[] keys = area == "ACCESSIBILITY" ? new[] { "SoundCaptions", "CaptionScale", "SteadyLights", "PatternCues" } :
                area == "GENERAL" ? new[] { "ControllerSensitivity", "DeadZone", "InvertLook", "InvertHorizontal", "CursorSize", "DarkCursor", "CursorOutline" } :
                area == "VIDEO" ? new[] { "Brightness", "Contrast", "TextScale", "CRTIntensity", "DisableBlur", "SafeArea", "VSync", "FrameCap" } : new[] { "Interface", "MuteUnfocused" };
            foreach (string key in keys) GamePreferences.SetOption(key, GamePreferences.DefaultOption(key));
            if (area == "GENERAL") { GamePreferences.SetMouseSensitivity(1); GamePreferences.SetPlayBoot(true); }
            if (area == "AUDIO") { GamePreferences.SetFX(.65f); GamePreferences.SetMusic(.65f); }
            if (area == "VIDEO")
            {
                GamePreferences.SetReducedMotion(false);
                TerminalDisplayOptions.ApplyFrameRate();
                // Close the reset question before opening the display preview.
                if (TerminalModal.Current != null) TerminalModal.Current.Close();
                TerminalDisplayOptions.ResetMode();
            }
        }
    }
}
