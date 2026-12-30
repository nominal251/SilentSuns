using static SilentSuns.Menu.ControlLegend;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

namespace SilentSuns.Menu
{
    public partial class TerminalSettings
    {
        private TMP_Text saveState;
        private TerminalButton backButton, resetButton;

        private static string Caption(string value)
        {
            switch(value)
            {
                case "PLAY DIAGNOSTICS ON START": return "Startup diagnostics";
                case "VSYNC": return "VSync";
                case "CRT INTENSITY": return "CRT intensity";
                case "GAMEPLAY SFX": return "Gameplay sounds";
                case "MUTE WHEN UNFOCUSED": return "Mute in background";
            }
            return value.Substring(0,1).ToUpperInvariant()+value.Substring(1).ToLowerInvariant();
        }

        private static string Category(string name) =>
            name=="KEYBINDS" ? "Controls" : name=="VIDEO" ? "Display" : Caption(name);

        private static void RowStyle(TerminalButton button)
        {
            var colors=button.colors;
            colors.fadeDuration=.045f;
            colors.normalColor=TerminalUI.Blue;
            button.colors=colors;
        }

        private static TMP_Text ActionValue(TerminalButton button,string name,string value)
        {
            RowStyle(button);
            StyleButton(button,name,34,.02f,.57f);
            var field = TerminalUI.Text("Setting value",button.transform,value,.6f,0,.383f,1,31);
            field.alignment=TextAlignmentOptions.MidlineRight;
            field.color=Mint;
            button.FocusChanged=lit=>field.color=lit?TerminalUI.Dark:Mint;
            return field;
        }

        private static string BindingTitle(InputAction a,int i)
        {
            switch(a.name)
            {
                case "Collect": return "Collect sample / carry drill";
                case "Physics Interact": return "Carry object";
                case "Physics Rotate": return "Rotate object";
                case "Physics Extend": return a.bindings[i].name=="positive"?"Push farther":"Pull closer";
                case "Interact": return a.bindings[i].path=="<Mouse>/leftButton" ? "Use station (alternate)" : "Use station or switch";
                case "Reorient": return "Return upright";
                case "Roll": return a.bindings[i].name=="positive"?"Roll left":"Roll right";
                case "Move": return "Move "+a.bindings[i].name;
                default: return a.name;
            }
        }

        private readonly Dictionary<Selectable,TerminalButton> modeButtons = new();

        private void DrawBinding(RectTransform row,InputAction a,int index,string id)
        {
            var button=TerminalUI.Button(row,id+" : "+a.GetBindingDisplayString(index),0,.035f,1,.93f,()=>{
                description.text="Press a new control. Esc cancels.";
                TerminalBindings.Rebind(a,index,message=>{
                    Vector2 offset=content.anchoredPosition;
                    Refresh();
                    if (search.text.Length==0) content.anchoredPosition=offset;
                    description.text=message;
                });
            });
            RowStyle(button);
            StyleButton(button,BindingTitle(a,index),34,.02f,.5f);
            bool pad = TerminalBindings.IsController(a,index);
            TMP_Text gesture;
            bool editable = TerminalBindings.CanChangeMode(a.name);
            if (editable)
            {
                string hint = TerminalBindings.OneShot(a.name)
                    ? "Tap acts immediately. Hold for 0.35 seconds to act once."
                    : "Tap once to start and again to stop. Hold stops when you release.";
                var mode = TerminalUI.Button(button.transform, (pad ? "PAD / " : "KEY / ")+"Mode "+a.name,
                    .534f,.13f,.156f,.74f, () => {
                        TerminalBindings.ChangeMode(a.name,pad);
                        description.text = hint;
                        nextStatusCheck = 0;
                    });
                modeButtons[button] = mode;
                gesture = StyleButton(mode,"",29,0,1);
                gesture.alignment = TextAlignmentOptions.Midline;
                mode.gameObject.AddComponent<TerminalSettingHelp>().show = () => description.text = hint;
            }
            else gesture=TerminalUI.Text("Gesture",button.transform,"",.55f,0,.15f,1,29);
            var mark=Mark(button.transform,.723f,.14f,.26f,.72f);
            var label=TerminalUI.Text("Key",mark.transform,"",.04f,.07f,.92f,.88f,28);
            label.alignment=TextAlignmentOptions.Midline;
            bool conflictHere=false;
            bool selected=false;
            void Paint()
            {
                if (!editable) gesture.color=selected?TerminalUI.Dark:Mint;
                label.color=mark.color=conflictHere?TerminalUI.Conflict:selected?TerminalUI.Dark:TerminalUI.Ink;
            }
            button.FocusChanged=lit=>{selected=lit;Paint();};
            string previous=null;
            void RefreshKey()
            {
                string path=a.bindings[index].effectivePath??"";
                bool clashes=TerminalBindings.Conflicts(a,index,path);
                gesture.text=Gesture(a,index,path.ToLowerInvariant());
                if(previous==path && conflictHere==clashes)return;
                previous=path;
                conflictHere=clashes;
                path=path.ToLowerInvariant();
                DrawKey(mark,label,path,KeyName(a,index,path),pad,.864f);
                Paint();
            }
            refreshBindingLabels.Add(RefreshKey);
            RefreshKey();
        }

        // Keep the sidebar reachable from long lists. Horizontal input adjusts a focused slider.
        private void WireNavigation(List<Selectable> rows,bool deviceTabs)
        {
            rows=rows.FindAll(item=>item.IsInteractable());
            var nav=FirstControl.GetComponent<Selectable>();
            var buttons=new List<Selectable>();
            foreach (var item in new[]{"GENERAL","VIDEO","AUDIO","KEYBINDS","ACCESSIBILITY"})
                buttons.Add(tabsByName[item].GetComponent<Selectable>());
            var device=controllerBindings?controllerTab:keyboardTab;
            Selectable footer=resetButton.gameObject.activeSelf?resetButton:backButton;
            Selectable firstRow=rows.Count==0?footer:rows[0];
            Selectable last=rows.Count==0?search:rows[rows.Count-1];
            void Link(Selectable target,Selectable up,Selectable down,Selectable left,Selectable right)
            {
                target.navigation=new Navigation{mode=Navigation.Mode.Explicit,selectOnUp=up,selectOnDown=down,
                    selectOnLeft=left,selectOnRight=right};
            }
            Link(search,null,deviceTabs?device:firstRow,nav,null);
            for(int i=0;i<buttons.Count;i++)
                Link(buttons[i],i>0?buttons[i-1]:search,i<3?buttons[i+1]:backButton,null,deviceTabs?device:firstRow);
            Link(keyboardTab,search,firstRow,nav,controllerTab);
            Link(controllerTab,search,firstRow,keyboardTab,null);
            for(int i=0;i<rows.Count;i++)
            {
                var item=rows[i];
                Selectable prev=i>0?rows[i-1]:deviceTabs?device:search;
                Selectable next=i+1<rows.Count?rows[i+1]:footer;
                modeButtons.TryGetValue(item,out var mode);
                Link(item,prev,next,item is Slider?null:nav,mode);
                if (mode != null) Link(mode,prev,next,item,null);
            }
            Link(backButton,buttons[3],null,null,footer==backButton?applyButton:footer);
            Link(resetButton,last,null,backButton,applyButton);
            Link(applyButton,last,null,footer,null);
        }
    }
}
