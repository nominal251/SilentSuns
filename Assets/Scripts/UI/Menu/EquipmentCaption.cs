using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SilentSuns.Menu
{
    // Event driven. No continuously running HUD or audio polling when captions are off.
    public sealed class EquipmentCaption : MonoBehaviour
    {
        private static EquipmentCaption current;
        private TMP_Text line;
        private Canvas layer;
        private float until;

        private bool warning;

        public static void Play(string cue) => Show(cue, false);
        public static void Warn(string cue) => Show(cue, true);

        private static void Show(string cue, bool warning)
        {
            if (!GamePreferences.SoundCaptions || TerminalFailure.Active || TerminalPause.BlocksGameplayInput) return;
            if (!current)
            {
                var root = new GameObject("Equipment captions",typeof(Canvas),typeof(CanvasScaler));
                var caption = current = root.AddComponent<EquipmentCaption>();
                caption.layer = root.GetComponent<Canvas>();
                caption.layer.renderMode = RenderMode.ScreenSpaceOverlay;
                caption.layer.sortingOrder = 360;
                var scaler = root.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1600,900);
                scaler.matchWidthOrHeight = .5f;
                var bg = TerminalUI.Panel("Backing",root.transform,.255f,.783f,.49f,.075f,new Color32(2,8,19,236));
                bg.raycastTarget = false;
                caption.line = TerminalUI.Text("Sound",bg.transform,"",.025f,.035f,.95f,.93f,30);
                caption.line.alignment = TextAlignmentOptions.Center;
            }
            // A routine confirmation must not erase an alarm before it can be read.
            if (current.warning && !warning && current.enabled && Time.time < current.until) return;
            current.warning = warning;
            current.line.text = "[" + cue + "]";
            current.line.fontSizeMax = 30 * GamePreferences.CaptionScale;
            current.line.fontSizeMin = 18;
            current.until = Time.time + 2.45f;
            current.enabled = current.layer.enabled = true;
        }

        private void Update()
        {
            bool live = Time.time < until && GamePreferences.SoundCaptions && !TerminalFailure.Active;
            layer.enabled = live && !TerminalPause.BlocksGameplayInput;
            if (!live) enabled = false;
        }

        private void OnDestroy() { if (current == this) current = null; }
    }
}
