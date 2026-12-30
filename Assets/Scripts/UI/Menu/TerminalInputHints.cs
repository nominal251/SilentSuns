using TMPro;
using UnityEngine.UI;
using static SilentSuns.Menu.ControlLegend;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;
using UnityEngine.InputSystem.UI;

namespace SilentSuns.Menu
{
    public class TerminalInputHints : MonoBehaviour
    {
        [Header("Input")]
        [SerializeField] private InputSystemUIInputModule inputModule;

        [Header("Prompts")]
        [SerializeField] private TMP_Text navigationHint;
        [SerializeField] private TMP_Text skipLabel;
        [SerializeField] private TMP_Text restoreSkipLabel;
        [SerializeField] private TMP_Text[] backLabels;
        [SerializeField] private TMP_Text guideNote;

        private int currentScheme = -1;

        // A connected controller does not change prompts until it is used.
        private void OnEnable()
        {
            InputSystem.onActionChange += OnActionChange;
            SetScheme(0);
        }

        // Stop listening when the terminal scene is unloaded.
        private void OnDisable()
        {
            InputSystem.onActionChange -= OnActionChange;
        }

        // Mouse movement and keys outside the navigation bindings also count as desktop input.
        private void Update()
        {
            bool keyUsed = Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame;
            bool mouseUsed = Mouse.current != null && (Mouse.current.delta.ReadValue().sqrMagnitude >= 4f ||
                                                      Mouse.current.scroll.ReadValue().sqrMagnitude > 0f);
            if (needsRefresh && tabs != null && guide.gameObject.activeInHierarchy) ShowPage(page);
            if (keyUsed || mouseUsed)
                SetScheme(0);
        }

        // Use the UI's actual actions so disconnected devices and idle stick noise cannot take over.
        private void OnActionChange(object changed, InputActionChange change)
        {
            if (change == InputActionChange.BoundControlsChanged && changed == TerminalBindings.Controls)
                needsRefresh = true;
            if (change != InputActionChange.ActionPerformed || !(changed is InputAction action))
                return;
            if (inputModule == null || action.actionMap == null || action.actionMap.asset != inputModule.actionsAsset)
                return;

            InputDevice device = action.activeControl?.device;
            if (device is Gamepad gamepad)
            {
                if (action == inputModule.move.action && action.ReadValue<Vector2>().sqrMagnitude < 0.0625f)
                    return;
                SetScheme(gamepad is DualShockGamepad ? 2 : 1);
            }
            else if (device is Keyboard)
                SetScheme(0);
            else if (device is Mouse mouse)
            {
                if (action == inputModule.point.action && mouse.delta.ReadValue().sqrMagnitude < 4f)
                    return;
                SetScheme(0);
            }
        }

        // Keep button names consistent across the power screen, menu and subpanels.
        private void SetScheme(int scheme)
        {
            if (scheme == currentScheme || navigationHint == null)
                return;
            currentScheme = scheme;
            bool controller = scheme != 0;
            string confirm = scheme == 2 ? "CROSS" : "A";
            string back = scheme == 2 ? "CIRCLE" : "B";
            navigationHint.text = controller
                ? "D-PAD  SELECT     " + confirm + "  CONFIRM     " + back + "  BACK"
                : "ARROWS  SELECT     ENTER  CONFIRM     ESC  BACK";
            skipLabel.text = controller ? "SKIP DIAGNOSTICS  [" + confirm + "]" : "SKIP DIAGNOSTICS  [SPACE]";
            if (restoreSkipLabel != null)
                restoreSkipLabel.text = controller ? "CONTINUE  [" + confirm + "]" : "CONTINUE  [SPACE]";
            foreach (TMP_Text label in backLabels)
                if (label != null) label.text = controller ? "BACK  [" + back + "]" : "BACK  [ESC]";
            if (guide.gameObject.activeInHierarchy && tabs != null && !manualDevice)
                SelectDevice(controller, false);
        }

        private int page;
        private bool pad, manualDevice, needsRefresh;
        private TerminalButton[] tabs;
        private TerminalButton keys, controller, back, credits, handbook;
        private RectTransform records;
        private TMP_Text hint;
        private Transform guide => guideNote.transform.parent;

        public GameObject OpenGuide()
        {
            if (tabs == null) BuildGuide();
            page = 0;
            SelectDevice(currentScheme != 0, false);
            return tabs[0].gameObject;
        }

        private void BuildGuide()
        {
            back = guide.Find("Guide Back").GetComponent<TerminalButton>();
            credits = guide.Find("Credits").GetComponent<TerminalButton>();
            foreach (Transform child in guide)
                if (child != back.transform && child != credits.transform) child.gameObject.SetActive(false);

            Flat("Guide border", guide, .023f,.106f,.954f,.798f,TerminalUI.Ink);
            var face = Flat("Guide face",guide,.025f,.11f,.95f,.79f,TerminalUI.Blue).transform;
            TerminalUI.Text("Guide title",face,"OPERATOR GUIDE",.029f,.014f,.234f,.096f,40);
            Flat("Navigation",face,.029f,.14f,.217f,.73f,TerminalUI.Dark);
            var names = new[] { "Movement", "Zero gravity", "Objects", "Field work", "Stations" };
            tabs = new TerminalButton[names.Length];
            for (int i = 0; i < tabs.Length; i++)
            {
                int index = i;
                var button = TerminalUI.Button(face,names[i].ToUpperInvariant(),.029f,.164f+.109f*i,.217f,.098f,
                    () => ShowPage(index));
                StyleButton(button,names[i],36,.09f,.88f);
                Flat("Current page",button.transform,0,0,.024f,1,Mint);
                tabs[i] = button;
            }
            handbook = TerminalUI.Button(face,"PLAYER MANUAL",.029f,.709f,.217f,.098f,FlightManual.Open);
            StyleButton(handbook,"Player manual",34,.09f,.88f);
            keys = TerminalUI.Button(face,"Keyboard",.28f,.023f,.369f,.087f,()=>SelectDevice(false,true));
            controller = TerminalUI.Button(face,"Controller",.663f,.023f,.301f,.087f,()=>SelectDevice(true,true));
            StyleButton(keys,"Keyboard + mouse",34);
            StyleButton(controller,"Controller",34);
            foreach (var device in new[]{keys,controller})
                Flat("Selected device",device.transform,0,.93f,1,.07f,Mint);
            TerminalUI.Text("Task",face,"ACTION",.294f,.135f,.27f,.067f,26).color=Mint;
            TerminalUI.Text("Mode",face,"INPUT",.644f,.135f,.13f,.067f,26).color=Mint;
            var control = TerminalUI.Text("Control",face,"CONTROL",.776f,.135f,.188f,.067f,26);
            control.alignment = TextAlignmentOptions.Midline;
            control.color=Mint;
            Flat("Top rule",face,.28f,.211f,.684f,.004f,Rule);
            records = TerminalUI.Rect("Bindings",face,.28f,.216f,.684f,.533f);
            Flat("Help strip",face,.28f,.763f,.684f,.112f,TerminalUI.Dark);
            hint = TerminalUI.Text("Tip",face,"",.293f,.763f,.661f,.112f,29);
            hint.color = Mint;
            Flat("Footer rule",face,.029f,.897f,.935f,.003f,Rule);
            void Footer(TerminalButton button, float x,float width)
            {
                var rect = (RectTransform)button.transform;
                rect.SetAsLastSibling();
                rect.anchorMin = new Vector2(.025f+.95f*x,.11f+.79f*.013f);
                rect.anchorMax = new Vector2(.025f+.95f*(x+width),.11f+.79f*.087f);
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                var label = StyleButton(button,button == back ? "Back" : "Credits",30);
                if (button == back)
                {
                    // Reuse the existing Back listener while matching the Settings footer.
                    foreach (Transform child in rect) if (child != label.transform) child.gameObject.SetActive(false);
                    button.colors = credits.colors;
                    var faceImage = button.GetComponent<Image>();
                    faceImage.sprite=null;
                    faceImage.color=Color.white;
                }
                label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
                label.alignment = TextAlignmentOptions.Midline;
            }
            Footer(back,.029f,.217f);
            Footer(credits,.788f,.176f);
            TerminalUI.Text("Settings path",face,"Terminal Settings > Controls",.28f,.91f,.49f,.077f,27).color=Mint;
        }

        private void SelectDevice(bool usePad, bool manual)
        {
            pad = usePad;
            manualDevice = manual;
            SetCurrent(keys,!pad,"Selected device");
            SetCurrent(controller,pad,"Selected device");
            ShowPage(page);
        }

        private void ShowPage(int index)
        {
            needsRefresh = false;
            page = index;
            void Link(Selectable target,Selectable up,Selectable down,Selectable left,Selectable right)
            {
                target.navigation = new Navigation { mode=Navigation.Mode.Explicit,selectOnUp=up,
                    selectOnDown=down,selectOnLeft=left,selectOnRight=right };
            }
            for (int i=0; i<tabs.Length; i++)
            {
                SetCurrent(tabs[i],i==page,"Current page");
                Link(tabs[i],i==0?keys:tabs[i-1],i+1==tabs.Length?handbook:tabs[i+1],null,pad?controller:keys);
            }
            Link(keys,null,tabs[page],tabs[page],controller);
            Link(controller,null,tabs[page],keys,null);
            Link(handbook,tabs[tabs.Length-1],back,null,pad?controller:keys);
            Link(back,handbook,null,null,credits);
            Link(credits,controller,null,back,null);
            foreach (Transform child in records)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
            int count=0;
            const int rowCount = 6;
            RectTransform Row(string action, string mode)
            {
                var row=TerminalUI.Rect(action,records,0,count++/(float)rowCount,1,1f/rowCount);
                TerminalUI.Text("Action",row,action,.02f,0,.50f,1,33);
                TerminalUI.Text("Mode",row,mode,.532f,0,.156f,1,28).color=Mint;
                Flat("Rule",row,0,.98f,1,.02f,Rule);
                return row;
            }
            void Cap(RectTransform row,string key,bool gamepad=false,string path="",float x=.863f,float limit=.25f)
            {
                var mark=Mark(row,0,0,1,1);
                var label=TerminalUI.Text("Key",mark.transform,"",.04f,.07f,.92f,.88f,28);
                label.alignment=TextAlignmentOptions.Midline;
                DrawKey(mark,label,path,key,gamepad,x,limit);
                mark.color=TerminalUI.Ink;
            }
            var map=TerminalBindings.Controls?.FindActionMap("Player");
            int Binding(InputAction a,string part,bool usePad)
            {
                if (a != null)
                    for (int i=0; i<a.bindings.Count; i++)
                        if (!a.bindings[i].isComposite && !string.IsNullOrEmpty(a.bindings[i].effectivePath) && TerminalBindings.IsController(a,i)==usePad &&
                            (part=="" || a.bindings[i].name==part)) return i;
                return -1;
            }
            void Bound(string title,string action,string part="")
            {
                var a=map?.FindAction(action);
                int i=Binding(a,part,pad);
                bool fallback=pad && i<0;
                if (fallback) { i=Binding(a,part,false); }
                if (i<0) { Row(title,"--"); return; }
                string path=(a.bindings[i].effectivePath??"").ToLowerInvariant();
                var row=Row(title,Gesture(a,i,path));
                if (fallback) row.Find("Action").GetComponent<TMP_Text>().text=title+" (keyboard)";
                Cap(row,KeyName(a,i,path),pad && !fallback,path);
            }
            void Movement()
            {
                var a=map?.FindAction("Move");
                var parts=new[]{"forward","left","backward","right"};
                bool stick=pad && System.Array.TrueForAll(parts,part=>{
                    int i=Binding(a,part,true);
                    return i>=0 && a.bindings[i].effectivePath==a.bindings[i].path;
                });
                if (stick) { Cap(Row("Move","Tilt"),"Left stick"); return; }
                var row=Row("Move",pad?"Tilt":"Hold");
                // Allow wider names (for example Left Shift) when movement was rebound.
                var controls=new (string path,string key,float width)[4];
                float span=0;
                for(int k=0;k<parts.Length;k++)
                {
                    int i=Binding(a,parts[k],pad);
                    if(i<0) continue;
                    string path=(a.bindings[i].effectivePath??"").ToLowerInvariant();
                    string key=KeyName(a,i,path);
                    float width=Mathf.Clamp(.038f+.018f*key.Length,.063f,.148f);
                    controls[k]=(path,key,width);
                    span+=width+.012f;
                }
                float cursor=.995f-span;
                if(cursor<.67f)
                    row.Find("Mode").GetComponent<TMP_Text>().text="";
                foreach(var control in controls)
                {
                    if (control.width==0) continue;
                    Cap(row,control.key,pad,control.path,cursor+control.width*.5f,control.width);
                    cursor+=control.width+.012f;
                }
            }
            bool ps = Gamepad.current is DualShockGamepad;
            switch(page)
            {
                case 0:
                    Movement();
                    Cap(Row("Look around",pad?"Tilt":"Move"),pad?"Right stick":"Mouse");
                    Bound("Sprint on foot","Sprint");
                    Bound("Jump","Jump");
                    Bound("Crouch","Crouch");
                    Cap(Row("Pause","Press"),pad?(ps?"Options":"Start"):"Esc");
                    hint.text=TerminalBindings.UsesTap("Sprint",pad)
                        ? "Tap Sprint once to run. Tap again to walk."
                        : "Hold Sprint to run. Release it to walk.";
                    break;
                case 1:
                    Bound("Ascend","Move","up");
                    Bound("Descend","Move","down");
                    Bound("Roll left","Roll","positive");
                    Bound("Roll right","Roll","negative");
                    Bound("Return upright","Reorient");
                    Bound("Use a station","Interact");
                    hint.text="In zero gravity, hold Return upright to level your view after a roll.";
                    break;
                case 2:
                    Bound("Use a switch","Interact");
                    Bound("Carry object","Physics Interact");
                    Bound("Rotate object","Physics Rotate");
                    Bound("Pull closer","Physics Extend","negative");
                    Bound("Push farther","Physics Extend","positive");
                    if (map?.FindAction("Tool") != null) Bound("Use tool","Tool");
                    hint.text=TerminalBindings.UsesTap("Physics Interact",pad)?
                        "Tap to pick up a disk. Line it up with the drive and tap again to release it.":
                        "Hold to carry a disk. Line it up with the drive and release it at the slot.";
                    break;
                case 3:
                    Bound("Collect sample","Collect");
                    Bound("Use analyzer","Interact");
                    Bound("Carry or place drill","Collect");
                    Bound("Pull return lever","Collect");
                    Cap(Row("Raise / stow map","Press"),pad?"D-pad left":"N");
                    Cap(Row("Choose map task","Press"),pad?"D-pad right":"M");
                    hint.text=TerminalBindings.UsesTap("Collect",pad)
                        ? "Set the drill inside the yellow stakes. When ready, dock it on the round pad and pull the red lever."
                        : "Hold Collect for 0.35 seconds to take a sample or pick up the drill.";
                    break;
                default:
                    Bound("Enter a station","Interact");
                    Cap(Row("Select a button",pad?"Press":"Move"),pad?"D-pad":"Mouse");
                    void PressKey(string title,string gesture)
                    {
                        var row=Row(title,gesture);
                        if(pad) Cap(row,ps?"Cross":"A",true);
                        else { Cap(row,"",false,"<mouse>/leftbutton",.79f); Cap(row,"Enter",false,"",.91f); }
                    }
                    PressKey("Activate button","Press");
                    PressKey("Tune by 0.01","Tap");
                    PressKey("Tune faster","Hold");
                    Cap(Row("Leave station","Press"),pad?(ps?"Circle":"B"):"",pad,pad?"":"<mouse>/rightbutton");
                    hint.text=pad?"Use the D-pad to choose a control. Confirm the contact at 100% lock.":
                        "Use the mouse or arrow keys to select a control. Confirm at 100% lock.";
                    break;
            }
        }
    }
}
