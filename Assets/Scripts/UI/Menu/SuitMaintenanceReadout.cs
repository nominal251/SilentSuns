using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SilentSuns.Menu
{
    public sealed class SuitMaintenanceReadout : ServiceReadout
    {
        private TMP_Text health, lens, prompt;
        private Image progress;
        private int lastHealth = -1, lastGlass = -1;
        private string lastPrompt;

        public void Initialize()
        {
            BuildTube("Suit", new Vector3(0,.1662f,-.372f), .794f);
            Label("Header","SUIT STATUS",.052f,.047f,.55f,.17f,54,TerminalUI.Ink).alignment=TextAlignmentOptions.Left;
            Rule(.252f);
            health=Label("Health","",.052f,.31f,.36f,.187f,57,TerminalUI.Ink);
            lens=Label("Visor","",.415f,.31f,.53f,.187f,57,TerminalUI.Ink);
            health.alignment=TextAlignmentOptions.Left;
            lens.alignment=TextAlignmentOptions.Right;
            var rail=TerminalUI.Panel("Cycle",content,.052f,.568f,.896f,.054f,TerminalUI.Dark);
            progress=TerminalUI.Panel("Progress",rail.transform,0,0,1,1,Teal);
            progress.rectTransform.pivot=new Vector2(0,.5f);
            progress.rectTransform.anchoredPosition=Vector2.zero;
            prompt=Label("Action","",.052f,.681f,.896f,.215f,57,TerminalUI.Ink);
            prompt.alignment=TextAlignmentOptions.Left;
        }

        public void Display(float hp, float damage, float fraction, string message)
        {
            RefreshGlass();
            int value = Mathf.FloorToInt(hp);
            int glass = damage > 0 ? 1 : 0;
            if (value != lastHealth)
            {
                lastHealth = value;
                health.text = "HEALTH  " + value + "%";
                health.color = value < 100 ? Amber : Teal;
            }
            if (glass != lastGlass)
            {
                lastGlass = glass;
                lens.text = glass > 0 ? "VISOR  CRACKED" : "VISOR  SEALED";
                lens.color = glass > 0 ? Amber : Teal;
            }
            if (message != lastPrompt) prompt.text = lastPrompt = message;
            progress.rectTransform.localScale = new Vector3(fraction,1,1);
        }
    }
}
