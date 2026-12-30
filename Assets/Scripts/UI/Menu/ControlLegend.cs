using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

namespace SilentSuns.Menu
{
    internal static class ControlLegend
    {
        internal static readonly Color Mint = new Color32(144,235,225,255);
        internal static readonly Color Rule = new Color32(77,106,180,255);
        internal static Image Flat(string name, Transform root, float x,float y,float w,float h, Color color)
        {
            var face=TerminalUI.Panel(name,root,x,y,w,h,color);
            face.raycastTarget=false;
            return face;
        }

        internal static SettingsGlyph Mark(Transform root,float x,float y,float w,float h)
        {
            var mark=TerminalUI.Rect("Symbol",root,x,y,w,h).gameObject.AddComponent<SettingsGlyph>();
            mark.raycastTarget=false;
            return mark;
        }

        internal static TMP_Text StyleButton(TerminalButton button,string caption,float size,float x=.04f,float w=.92f)
        {
            var rect=button.transform.Find("Label").GetComponent<RectTransform>();
            rect.anchorMin=new Vector2(x,0);
            rect.anchorMax=new Vector2(x+w,1);
            var text=rect.GetComponent<TMP_Text>();
            text.text=caption;
            text.fontSize=size;
            text.textWrappingMode=TextWrappingModes.NoWrap;
            text.GetComponent<TerminalTextScale>().SetBaseSize(size);
            return text;
        }

        internal static void SetCurrent(TerminalButton button,bool active,string indicator)
        {
            button.transform.Find(indicator).gameObject.SetActive(active);
            var colors=button.colors;
            colors.normalColor=active ? new Color32(29,52,139,255) : TerminalUI.Dark;
            button.colors=colors;
        }

        internal static string Gesture(InputAction action,int index,string path)
        {
            if (TerminalBindings.CanChangeMode(action.name))
                return TerminalBindings.UsesTap(action.name,TerminalBindings.IsController(action,index)) ? "Tap" : "Hold";
            if(path.Contains("/scroll/")) return "Scroll";
            if(path.Contains("/leftstick/") || path.Contains("/rightstick/")) return "Tilt";
            switch(action.name)
            {
                case "Interact": return "Press";
                default: return "Hold";
            }
        }

        internal static string KeyName(InputAction a,int index,string path)
        {
            bool ps=Gamepad.current is UnityEngine.InputSystem.DualShock.DualShockGamepad;
            switch(path)
            {
                case "": return "Unbound";
                case "<keyboard>/ctrl": return "Ctrl";
                case "<mouse>/leftbutton": case "<mouse>/rightbutton": case "<mouse>/middlebutton": return "";
                case "<mouse>/scroll/down": return "Wheel down";
                case "<mouse>/scroll/up": return "Wheel up";
                case "<gamepad>/buttonwest": return ps?"Square":"X";
                case "<gamepad>/buttonnorth": return ps?"Triangle":"Y";
                case "<gamepad>/buttonsouth": return ps?"Cross":"A";
                case "<gamepad>/buttoneast": return ps?"Circle":"B";
                case "<gamepad>/lefttrigger": return ps?"L2":"LT";
                case "<gamepad>/righttrigger": return ps?"R2":"RT";
                case "<gamepad>/leftshoulder": return ps?"L1":"LB";
                case "<gamepad>/rightshoulder": return ps?"R1":"RB";
                case "<gamepad>/leftstickpress": return ps?"L3":"LS";
                case "<gamepad>/rightstickpress": return ps?"R3":"RS";
            }
            return a.GetBindingDisplayString(index).Replace("Left Stick","LS").Replace("Right Stick","RS");
        }

        internal static void DrawKey(SettingsGlyph mark, TMP_Text label, string path, string key, bool pad, float center, float extent = .255f)
        {
            label.text = key;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            float width = Mathf.Clamp(.038f + key.Length*.018f, .063f, extent);
            mark.rectTransform.anchorMin = new Vector2(center-width*.5f,.14f);
            mark.rectTransform.anchorMax = new Vector2(center+width*.5f,.86f);
            mark.kind = path=="<mouse>/leftbutton" ? SettingsGlyph.Kind.Left :
                path=="<mouse>/rightbutton" ? SettingsGlyph.Kind.Right :
                path=="<mouse>/middlebutton" ? SettingsGlyph.Kind.Middle :
                pad && key.Length<=2 ? SettingsGlyph.Kind.Pad : SettingsGlyph.Kind.Key;
            mark.SetVerticesDirty();
        }
    }
}
