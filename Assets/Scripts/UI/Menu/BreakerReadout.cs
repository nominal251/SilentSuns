using UnityEngine;
using TMPro;
using Phase = CabinBreaker.Phase;

namespace SilentSuns.Menu
{
    public sealed class BreakerReadout : ServiceReadout
    {
        public string Directions { get; private set; }
        private TMP_Text state, prompt;
        private bool commissioned;
        private Phase previous = (Phase)(-1);
        private string hint;
        public void Initialize(string room,string directions)
        {
            Directions = string.IsNullOrWhiteSpace(directions) ? room.ToUpperInvariant() : room.ToUpperInvariant()+" / "+directions.ToUpperInvariant();
            BuildTube("Cabin",new Vector3(0,.225f,-.0701f),.534f);
            var title=Label("Supply","CABIN POWER",.052f,.065f,.45f,.167f,54,TerminalUI.Ink);
            title.alignment=TextAlignmentOptions.Left;
            ConditionHeader(title);
            Label("Location",room,.46f,.065f,.49f,.167f,48,Teal).alignment=TextAlignmentOptions.Right;
            Rule(.28f);
            state=Label("Circuit","",.053f,.344f,.9f,.223f,66,Amber);
            prompt=Label("Next step","",.053f,.644f,.9f,.224f,54,TerminalUI.Ink);
            state.alignment=prompt.alignment=TextAlignmentOptions.Left;
        }

        public void Display(CabinBreaker panel)
        {
            RefreshGlass();
            ShowCondition(panel.Fault);
            if (previous==panel.State && hint==panel.Hint) return;
            commissioned |= panel.Fault;
            previous=panel.State;
            hint=panel.Hint;
            state.color=panel.Fault ? Amber : Teal;
            string circuit=panel.Name.ToUpperInvariant()+"  "+panel.Rating+" A";
            (state.text,prompt.text)=panel.State switch
            {
                Phase.Tripped=>(circuit+"   FUSE BLOWN","Switch MAIN off to isolate power."),
                Phase.Isolated=>(circuit+"   POWER OFF","Pull the burnt fuse from "+panel.Name+"."),
                Phase.Empty=>(circuit+"   FUSE MISSING","Take the "+panel.Rating+" A spare."),
                Phase.Holding=>(circuit+"   SPARE READY","Fit the spare in the empty socket."),
                Phase.Fitted=>("New fuse seated","Switch MAIN back on."),
                Phase.Testing=>("Testing connections...","Checking all three circuits."),
                _=>(commissioned?"Power restored":"Power online","All three circuits are working.")
            };
            if (hint!=null) prompt.text=hint;
        }
    }
}
