using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Phase = RadiatorService.Phase;

namespace SilentSuns.Menu
{
    public sealed class RadiatorReadout : ServiceReadout
    {
        public string LocationHint { get; set; }
        private TMP_Text status, prompt, value, scale, inlet, outlet;
        private Image fill, inLamp, outLamp;
        private int oldReading = -1;
        private Phase lastPhase = (Phase)(-1);

        public void Initialize()
        {
            BuildTube("R04",new Vector3(0,.19f,-.0873f),.546f);
            var title=Label("Title","RADIATOR",.048f,.061f,.48f,.161f,56,TerminalUI.Ink);
            title.alignment=TextAlignmentOptions.Left;
            ConditionHeader(title);
            Label("Rating","Normal pressure  2.4 bar",.445f,.06f,.506f,.161f,40,Teal).alignment=TextAlignmentOptions.Right;
            Rule(.25f);Rule(.714f);
            inLamp=TerminalUI.Panel("Inlet",content,.05f,.316f,.17f,.14f,Teal);
            outLamp=TerminalUI.Panel("Outlet",content,.235f,.316f,.17f,.14f,Teal);
            inlet=Label("IN","",.05f,.316f,.17f,.14f,36,TerminalUI.Dark);
            outlet=Label("OUT","",.235f,.316f,.17f,.14f,36,TerminalUI.Dark);
            scale=Label("Reading","PRESSURE",.04f,.461f,.366f,.18f,41,Teal);
            status=Label("Condition","",.41f,.296f,.54f,.162f,53,Amber);
            var track=TerminalUI.Panel("Gauge",content,.4375f,.52f,.30f,.08f,new Color32(47,67,131,255));
            fill=TerminalUI.Panel("Load",track.transform,0,0,1,1,Amber);
            // 432 feed pixels, 36 per cell. Each cell is 0.2 bar or one Nm.
            TerminalBarDivisions.Add(track.transform,12,TerminalUI.Blue);
            value=Label("Value","",.754f,.457f,.204f,.194f,44,TerminalUI.Ink);
            prompt=Label("Action","",.044f,.744f,.912f,.184f,48,TerminalUI.Ink);
        }

        public void Display(RadiatorService r,bool hasSpare,bool solved)
        {
            RefreshGlass();
            ShowCondition(r.State!=Phase.Online);
            if (DerelictShipEvent.PowerInterrupted) { lastPhase=(Phase)(-1);return; }
            int reading=Mathf.RoundToInt(r.Pressure*10)+100*r.L+1000*r.R+(r.InClosed?10000:0)+(r.OutClosed?20000:0)+(hasSpare?40000:0);
            if(lastPhase==r.State&&reading==oldReading)return;
            lastPhase=r.State;oldReading=reading;
            bool torque=r.State==Phase.Tighten;
            inlet.text=r.InClosed?"IN SHUT":"IN OPEN";
            outlet.text=r.OutClosed?"OUT SHUT":"OUT OPEN";
            scale.text=torque?"BOLTS":"PRESSURE";
            value.text=torque?$"L {r.L*2}  R {r.R*2}":$"{r.Pressure:0.0} bar";
            fill.rectTransform.anchorMax=new Vector2(torque?(r.L+r.R)/6f:r.Pressure/2.4f,1);
            inLamp.color=r.InClosed?Amber:Teal;
            outLamp.color=r.OutClosed?Amber:Teal;
            status.color=fill.color=r.State==Phase.Online||r.State==Phase.Test?Teal:Amber;
            (status.text,prompt.text)=r.State switch
            {
                Phase.Isolate=>("COOLANT LEAK",r.InClosed?"Close the right valve.":r.OutClosed?"Close the left valve.":"Close both red valves."),
                Phase.Vent=>("VALVES CLOSED","Press RELEASE to lower pressure."),
                Phase.Draining=>("VENTING","Wait for pressure to reach zero."),
                Phase.Release=>("SAFE TO OPEN",r.L==0?"Loosen the right bolt.":r.R==0?"Loosen the left bolt.":"Loosen both bolts."),
                Phase.Remove=>("BOLTS LOOSE","Lift off the round cover."),
                Phase.Replace=>("SEAL REMOVED",hasSpare?"Fit the orange seal at bottom right.":"Get a ship part for the new seal."),
                Phase.Tighten=>("TIGHTEN TO 6 Nm",r.L==r.R?"Tighten one bolt, then the other.":r.L<r.R?"Turn the left bolt.":"Turn the right bolt."),
                Phase.Reopen=>("COVER SECURE",r.InClosed&&r.OutClosed?"Open both red valves.":r.InClosed?"Open the left valve.":"Open the right valve."),
                Phase.Test=>("TESTING SEAL","Checking for leaks..."),
                Phase.NoSpare=>("NO SHIP PARTS","Restock ship parts to finish."),
                _=>(solved?"LEAK FIXED":"ONLINE","Coolant pressure steady.")
            };
        }
    }
}
