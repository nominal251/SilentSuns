using TMPro;
using UnityEngine.InputSystem;
using UnityEngine;

namespace SilentSuns.Menu
{
    public sealed class LanderReadout : ServiceReadout
    {
        static readonly string[] strata={"ASTEROIDS","ION STORM","CLOUD DECK","CRUST","BEDROCK"};
        private TMP_Text state, reason, instruction, legend;
        private RectTransform approach;
        private TMP_Text altitude, mode, steering, clearance;
        private readonly UnityEngine.UI.Image[] plates = new UnityEngine.UI.Image[3];
        private RectTransform tape, heightMarker;
        private TMP_Text range, status;
        private float initialHeight;
        private TMP_Text keys;
        private string bindings;
        private float clearAt;
        private LandingChart chart;
        public LandingCourse Course { get; private set; }

        private void Awake()
        {
            legend = GetComponentInChildren<TextMeshPro>();
            BuildTube("Lander",new Vector3(0,.083f,-.148f),1.106f,480);
            Label("Station","LANDER",.05f,.05f,.33f,.17f,60,TerminalUI.Ink).alignment = TextAlignmentOptions.Left;
            state = Label("Status","",.395f,.05f,.555f,.17f,60,Teal);
            state.alignment = TextAlignmentOptions.Right;
            Rule(.25f);
            reason = Label("Flight check","",.05f,.307f,.9f,.265f,80,TerminalUI.Ink);
            TerminalUI.Panel("Guidance strip",content,.044f,.651f,.912f,.266f,TerminalUI.Dark);
            instruction = Label("Next action","",.058f,.656f,.884f,.25f,60,TerminalUI.Ink);
        }

        private void Update()
        {
            RefreshGlass();
            if (approach && Time.time >= clearAt) EndApproach();
        }

        public bool BeginApproach(UnityEngine.SceneManagement.Scene scene, Vector3 site, MeshRenderer[] sections)
        {
            EndApproach();
            clearAt = float.PositiveInfinity;
            chart = LandingChart.Create(scene,site,sections);
            if (chart == null) return false;
            approach = TerminalUI.Panel("Final approach",content,0,0,1,1,TerminalUI.Blue).rectTransform;
            var map = TerminalUI.Rect("Ground radar",approach,.3f,0,.4f,1).gameObject.AddComponent<UnityEngine.UI.RawImage>();
            map.material = chart.Display;
            map.texture = chart.Heights ? chart.Heights : Texture2D.blackTexture;
            map.raycastTarget = false;
            TMP_Text Row(string text,float x,float y,float height,float size,Color ink)
            {
                var line = TerminalUI.Text(text,approach,text,x,y,.25f,height,size);
                line.color = ink;
                line.alignment = TextAlignmentOptions.Center;
                line.textWrappingMode = TextWrappingModes.NoWrap;
                line.enableAutoSizing = true;
                line.fontSizeMin = 25;
                line.fontSizeMax = size;
                return line;
            }
            foreach (float x in new[]{.035f,.715f})
            {
                TerminalUI.Panel("Header",approach,x,.075f,.25f,.126f,TerminalUI.Ink);
                TerminalUI.Panel("Divider",approach,x,.602f,.25f,.005f,Teal);
            }
            Row("ALTITUDE",.035f,.069f,.132f,48,TerminalUI.Blue);
            altitude = Row("Height",.035f,.215f,.23f,83,TerminalUI.Ink);
            initialHeight=0;
            TerminalUI.Panel("Altimeter",approach,.045f,.502f,.23f,.009f,Teal);
            for(int i=0;i<=20;i++)
                TerminalUI.Panel("Graduation",approach,.044f+i*.0115f,.506f,.002f,i%5==0?.044f:.019f,Teal);
            heightMarker=TerminalUI.Panel("Height marker",approach,.27f,.467f,.008f,.084f,Amber).rectTransform;
            status = Row("HULL",.035f,.653f,.12f,46,Teal);
            for (int i=0;i<3;i++)
            {
                float x=.047f+i*.078f;
                TerminalUI.Panel("Casing",approach,x,.788f,.07f,.104f,TerminalUI.Dark);
                plates[i]=TerminalUI.Panel("Hull section",approach,x+.004f,.798f,.062f,.084f,Teal);
            }
            mode = Row("DESCENT",.715f,.069f,.132f,48,TerminalUI.Blue);
            clearance = Row("Steering cue",.715f,.243f,.147f,52,Amber);
            range=Row("Time",.715f,.399f,.105f,38,TerminalUI.Ink);
            TerminalUI.Panel("Range",approach,.725f,.525f,.23f,.025f,TerminalUI.Dark);
            tape = TerminalUI.Panel("Layer progress",approach,.725f,.525f,.23f,.025f,Amber).rectTransform;
            steering = Row("STEER",.715f,.653f,.12f,44,Teal);
            keys=Row("Controls",.715f,.763f,.15f,54,TerminalUI.Ink);
            bindings = SteeringHint();

            return true;
        }

        private static string SteeringHint()
        {
            var move=TerminalBindings.Controls?.FindAction("Player/Move");
            if (move == null) return "MOVE";
            var names = new System.Collections.Generic.List<string>();
            foreach (var part in new[]{"forward","left","backward","right"})
                for (int i=0;i<move.bindings.Count;i++)
                    if (move.bindings[i].name==part && !TerminalBindings.IsController(move,i))
                    {
                        names.Add(move.GetBindingDisplayString(i));
                        break;
                    }
            return names.Count==4 ? string.Join(" ",names) : "MOVE";
        }

        public void UpdateApproach(LandingCourse course, Vector3 offset, bool pad)
        {
            if (!approach) return;
            Course = course;
            chart.Track(course,offset);
            altitude.SetText("{0:1} M",offset.y);
            if (initialHeight<=0) initialHeight=Mathf.Max(offset.y,1);
            float x=.041f+.23f*Mathf.Clamp01(offset.y/initialHeight);
            heightMarker.anchorMin=new Vector2(x,heightMarker.anchorMin.y);
            heightMarker.anchorMax=new Vector2(x+.008f,heightMarker.anchorMax.y);
            bool hit=course.Flash>0 && course.Last!=LandingCourse.Result.Clear;
            var alarm=(Color)new Color32(255,112,75,255);
            status.text=course.Aborted ? "ABORT" : hit ? "HULL HIT" : "HULL";
            status.color=hit ? alarm : Teal;
            if(course.Final)mode.text="LANDING";
            else mode.text=strata[course.Layer];
            clearance.color=(course.Final ? course.LinedUp : !course.Threat) ? Teal : Amber;
            clearance.text=course.Final ? course.LinedUp ? "HOLD STEADY" : "CENTER SHIP" :
                !course.Started ? "FIND A GAP" : course.Passed ? "CLEAR" : course.Threat ? "OFF COURSE" : "ALIGNED";
            if(hit) { clearance.text="IMPACT"; clearance.color=alarm; }
            if(course.Landed) {
                clearance.text="ON TARGET";
                range.text="FINAL FLARE";
            }
            else if(course.Final) range.text=course.LinedUp ? "STABILIZING" : "LANDING SITE";
            else if(!course.Started)range.text="AWAITING INPUT";
            else range.SetText("RATE {0:1} M/S",course.DropRate*initialHeight);
            tape.anchorMax = new Vector2(.725f+.23f*(course.Final ? course.Hold : course.Phase),tape.anchorMax.y);
            keys.text = pad ? "LEFT STICK" : bindings;
            steering.text = course.Started ? "STEER" : "MOVE TO START";
            if(course.Aborted)
            {
                mode.text="PULL UP";
                clearance.text="GEAR FAULT";
                range.text="RETURNING";
            }
            if(course.Landed || course.Aborted) keys.text=steering.text="";
            int visibleHull=course.Hull;
            for(int i=0;i<3;i++)
                plates[i].color = i < visibleHull ? Teal : new Color32(125,54,54,255);
        }

        public void ConfirmLanding()
        {
            if (!approach) return;
            altitude.text = "0.0 M";
            mode.text = "TOUCHDOWN";
            clearance.text = "LANDED";
            keys.text = steering.text = range.text = "";
            clearAt = Time.time + 1.25f;
        }
        public void EndApproach()
        {
            if (approach) { approach.gameObject.SetActive(false); Destroy(approach.gameObject); }
            chart?.Dispose();
            chart = null;
            Course = null;
        }

        private new void OnDestroy()
        {
            EndApproach();
            base.OnDestroy();
        }

        public void Show(string status, string check, string action, string key, bool caution)
        {
            state.text = status;
            state.color = caution ? Amber : Teal;
            reason.text = check;
            instruction.text = action;
            legend.text = key;
        }
    }
}


