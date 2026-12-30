using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Object=UnityEngine.Object;
using Plate=SilentSuns.Menu.ManualFigure.Plate;
using Contact=SilentSuns.Menu.SurveyReceipt.Contact;

namespace SilentSuns.Menu
{
    // Build a fresh set of leaves on opening. Never enumerate the planet prefabs.
    public sealed class FlightManual
    {
        public static Func<IEnumerable<Contact>> LiveContacts;
        public static Func<bool> DrillAvailable;
        private static readonly Color Ink=new Color32(29,48,57,255), Rust=new Color32(150,51,27,255),
            Blue=new Color32(30,83,100,255), Paper=new Color32(251,242,216,255);
        private readonly List<Action> sheets=new();
        private readonly List<Contact> records=new();
        private TerminalModal modal;
        private RectTransform book,left,right;
        private Material paper,wire,tape,stow,sky;
        private TMP_FontAsset font;
        private int spread, field=-1, opened;
        private float turn, rise;
        private int direction;
        private RectTransform previousLeft,previousRight;
        private RawImage outgoing,incoming,cast;
        private Material previousPaper,shadow;
        private bool pad;
        private string caption;
        private readonly List<(int index,Image tab)> tabs=new();

        public static void Open()=>new FlightManual().Build();

        private void Build()
        {
            if(LiveContacts!=null)
            {
                records.AddRange(LiveContacts());
                foreach(var filed in SurveyReceipt.FiledContacts)
                    if(!records.Any(c=>c.SystemNumber==filed.SystemNumber && c.Name==filed.Name))
                        records.Add(filed);
            }
            modal=TerminalModal.OpenBook();
            modal.closed+=Dispose;
            opened=Time.frameCount;
            pad=Gamepad.current!=null && (Keyboard.current==null || Gamepad.current.selectButton.isPressed ||
                Gamepad.current.buttonSouth.isPressed);
            font=Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            var mat=Resources.Load<Shader>("FlightPaper");
            paper=new Material(mat);
            previousPaper=new Material(mat);
            shadow=new Material(mat);
            shadow.SetFloat("_Binding",4);
            wire=new Material(mat);
            wire.SetFloat("_Binding",1);
            tape=new Material(mat);
            tape.SetFloat("_Binding",2);
            stow=new Material(mat);
            stow.SetFloat("_Binding",3);
            TerminalUI.Panel("Shadow",modal.Body,0,0,1,1,new Color32(4,7,8,90));
            book=Place(modal.Body,"Field binder",0,0,1312,854);
            book.anchorMin=book.anchorMax=book.pivot=new Vector2(.5f,.5f);
            book.anchoredPosition=Vector2.zero;
            InkPlate(book,"Cover and stock",paper);
            InkPlate(book,"Wire binding",wire);
            AddTab("OPS",0,83);
            sheets.Add(Survey);
            if(TerminalBindings.Controls!=null) sheets.Add(Controls);
            if(DrillAvailable?.Invoke()==true) sheets.Add(OnFoot);
            var run=TerminalGameSession.Manager;
            var systems=run?run.Resources:null;
            bool radiator=systems && systems.SectionDamaged(ResourceManager.HullSection.Radiators);
            bool breaker=systems && systems.Breaker.Fault;
            if(radiator || breaker) AddTab("FIX",sheets.Count,183);
            if(radiator) sheets.Add(Cooling);
            if(breaker) sheets.Add(Fuses);
            if (systems && (systems.ReadPlantArchive || systems.ExaminedSpring))
            {
                field = sheets.Count;
                AddTab("LOG",field,283);
                if (systems.ReadPlantArchive) sheets.Add(PlantLog);
                if (systems.ExaminedSpring) sheets.Add(SpringLog);
            }
            foreach(var c in records)
            {
                if(field<0){field=sheets.Count;AddTab("LOG",field,283);}
                sheets.Add(()=>ContactRecord(c));
                if(c.CompositionFiled) sheets.Add(()=>Chemistry(c));
                if(c.WaterPH.HasValue || c.TerrainAnalyzed || c.AirAnalyzed) sheets.Add(()=>FieldWork(c));
            }
            Hit(book,"Previous sheet",38,38,606,780,()=>Go(spread-1));
            Hit(book,"Next sheet",668,38,606,780,()=>Go(spread+1));
            var close=Place(book,"Stow book",1160,1,91,38);
            var pull=close.gameObject.AddComponent<Image>();
            pull.material=stow;
            pull.color=Rust;
            close.localRotation=Quaternion.Euler(0,0,1.5f);
            Text(close,"Close","STOW",0,-2,91,38,18,Paper,true,TextAlignmentOptions.Center);
            Hit(close,"Close book",0,0,91,38,modal.Close);
            Show();
            modal.tick=Tick;
            Position();
        }

        private static RectTransform Place(Transform root,string name,float x,float y,float w,float h)
        {
            var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(root,false);
            r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);
            r.anchoredPosition=new Vector2(x,-y);
            r.sizeDelta=new Vector2(w,h);
            return r;
        }
        private static void Panel(Transform page,float x,float y,float w,float h,Color color,Plate shape=Plate.Rule)
        {
            var mark=Place(page,"Ink",x,y,w,h).gameObject.AddComponent<ManualFigure>();
            mark.drawing=shape;
            mark.color=color;
            mark.raycastTarget=false;
        }
        private void InkPlate(Transform root,string name,Material material)
        {
            var im=Place(root,name,0,0,1312,854).gameObject.AddComponent<RawImage>();
            im.material=material; im.raycastTarget=false;
        }
        private void Text(Transform root,string name,string value,float x,float y,float w,float h,float size,
            Color ink,bool bold=false,TextAlignmentOptions alignment=TextAlignmentOptions.MidlineLeft)
        {
            if(string.IsNullOrEmpty(value)) return;
            var rect=Place(root,name,x,y,w,h);
            // Preserve non-Latin input-device names from the OS if the pen lacks the glyphs.
            if(!FieldInk.Supports(value))
            {
                var fallback=rect.gameObject.AddComponent<TextMeshProUGUI>();
                fallback.font=font; fallback.text=value; fallback.color=ink; fallback.alignment=alignment;
                fallback.enableAutoSizing=true;fallback.fontSizeMax=size;fallback.fontSizeMin=10;
                fallback.raycastTarget=false;
                return;
            }
            int seed=(int)y+17*(int)x;
            foreach(var ch in value)seed=unchecked(seed*31+ch);
            var stroke=rect.gameObject.AddComponent<FieldInk>();
            bool prose=alignment==TextAlignmentOptions.TopLeft;
            stroke.raycastTarget=false;
            stroke.seed=seed;
            stroke.color=ink;
            stroke.marker=bold;
            stroke.tracking=bold ? .55f:0;
            stroke.align=alignment==TextAlignmentOptions.Center ? .5f:alignment==TextAlignmentOptions.Right?1:0;
            stroke.Write(value,size,prose);
            if(!prose)rect.anchoredPosition+=Vector2.down*((h-size)*.46f);
            rect.localRotation=Quaternion.Euler(0,0,seed%7*(prose ? .065f:.11f));
        }
        private static void Hit(RectTransform root,string name,float x,float y,float w,float h,UnityEngine.Events.UnityAction click)
        {
            var area=Place(root,name,x,y,w,h);
            var image=area.gameObject.AddComponent<Image>();image.color=Color.clear;
            var b=area.gameObject.AddComponent<Button>();b.targetGraphic=image;
            b.transition=Selectable.Transition.None;
            b.navigation=new Navigation{mode=Navigation.Mode.None};b.onClick.AddListener(click);
        }
        private void AddTab(string name,int index,float y)
        {
            var tab=Place(book,name,1264,y,67,84);
            var paperTab=tab.gameObject.AddComponent<Image>();
            paperTab.material=tape;
            tab.localRotation=Quaternion.Euler(0,0,(index%3-1)*1.65f);
            tabs.Add((index,paperTab));
            Text(tab,"Index",name,0,7,67,70,20,Paper,true,TextAlignmentOptions.Center);
            Hit(tab,"Open "+name,0,0,67,84,()=>Go(index));
        }
        private void Go(int page)
        {
            if(page<0 || page>=sheets.Count || page==spread) return;
            FinishTurn();
            direction=page>spread?1:-1;
            spread=page;
            turn=GamePreferences.ReducedMotion?0:1;
            Show();
        }
        private void Tick()
        {
            if(Time.frameCount==opened) return;
            var key=Keyboard.current;
            var controller=Gamepad.current;
            if(key?.jKey.wasPressedThisFrame==true || controller?.selectButton.wasPressedThisFrame==true){modal.Close();return;}
            if(key?.rightArrowKey.wasPressedThisFrame==true || controller?.dpad.right.wasPressedThisFrame==true ||
                controller?.rightShoulder.wasPressedThisFrame==true || Mouse.current?.scroll.ReadValue().y<0)Go(spread+1);
            if(key?.leftArrowKey.wasPressedThisFrame==true || controller?.dpad.left.wasPressedThisFrame==true ||
                controller?.leftShoulder.wasPressedThisFrame==true || Mouse.current?.scroll.ReadValue().y>0)Go(spread-1);
            if(key?.homeKey.wasPressedThisFrame==true)Go(0);
            if(key?.endKey.wasPressedThisFrame==true)Go(sheets.Count-1);
            Position();
        }
        private void Position()
        {
            var size=modal.Body.rect.size;
            rise=GamePreferences.ReducedMotion?1:Mathf.Min(1,rise+Time.unscaledDeltaTime*5);
            float open=1-(1-rise)*(1-rise);
            float fit=Mathf.Min(size.x/1400,size.y/892);
            if(TerminalGameSession.Manager && TerminalGameSession.Manager.Phase==GameManager.GamePhase.PlanetaryExploration)
                fit*=.87f;
            book.localScale=Vector3.one*fit;
            book.localRotation=Quaternion.Euler(-3.2f,1.1f,-.7f-5*(1-open));
            book.anchoredPosition=new Vector2(0,(open-1)*size.y);
            AdvanceTurn(Time.unscaledDeltaTime);
        }
        private void AdvanceTurn(float elapsed)
        {
            if(turn<=0)return;
            turn=Mathf.Max(0,turn-elapsed/.29f);
            if(turn==0)FinishTurn();
            else TurnPage();
        }

        private RectTransform Page(bool verso)
        {
            var side=Place(book,verso?"Verso":"Recto",656,427,616,780);
            side.pivot=new Vector2(verso?1:0,.5f);
            side.SetSiblingIndex(1);
            return side;
        }

        private RawImage Backing(RectTransform page,bool verso,Material stock)
        {
            var im=Place(page,"Turning page",verso?4:0,0,612,780).gameObject.AddComponent<RawImage>();
            im.transform.SetAsFirstSibling();
            im.material=stock;
            im.raycastTarget=false;
            im.uvRect=new Rect(verso?44f/1312:.5f,37f/854,612f/1312,780f/854);
            return im;
        }

        // Keep both faces until the moving sheet crosses the wire. The stationary
        // page underneath is already drawn, even on an interrupted turn.
        private void TurnPage()
        {
            float phase=Mathf.SmoothStep(0,1,1-turn)*Mathf.PI;
            float width=Mathf.Cos(phase);
            float lift=Mathf.Sin(phase);
            var from=direction>0?previousRight:previousLeft;
            var to=direction>0?left:right;
            from.gameObject.SetActive(width>0);
            to.gameObject.SetActive(width<=0);
            var face=width>0?from:to;
            var leaf=width>0?outgoing:incoming;
            int sign=direction*(width>0?1:-1);
            face.localScale=new Vector3(Mathf.Max(.001f,Mathf.Abs(width)),1+.023f*lift,1);
            face.localRotation=Quaternion.Euler(0,0,sign*lift*1.5f);
            leaf.color=Color.Lerp(Color.white,new Color(.63f,.59f,.54f),lift);
            cast.rectTransform.anchoredPosition=new Vector2(656+614*direction*width,-38);
            cast.rectTransform.localScale=new Vector3(sign,1,1);
            cast.color=new Color(0,0,0,.49f*lift);
        }

        private static void Discard(Component item)
        {
            if(!item)return;
            item.gameObject.SetActive(false);
            Object.Destroy(item.gameObject);
        }

        private void FinishTurn()
        {
            if(!incoming)return;
            var side=direction>0?left:right;
            side.localScale=Vector3.one;
            side.localRotation=Quaternion.identity;
            side.gameObject.SetActive(true);
            Discard(previousLeft); Discard(previousRight);
            Discard(incoming); Discard(cast);
            incoming=outgoing=cast=null;
            previousLeft=previousRight=null;
        }

        private void Show()
        {
            previousLeft=left; previousRight=right;
            left=Page(true); right=Page(false);
            if(turn>0)
            {
                previousLeft.name="Old left";
                previousRight.name="Old right";
                previousPaper.CopyPropertiesFromMaterial(paper);
                outgoing=Backing(direction>0?previousRight:previousLeft,direction<0,previousPaper);
                incoming=Backing(direction>0?left:right,direction>0,paper);
                var to=direction>0?left:right;
                to.SetSiblingIndex(4);
                cast=Place(book,"Page shadow",656,38,105,776).gameObject.AddComponent<RawImage>();
                cast.material=shadow;
                cast.raycastTarget=false;
                cast.transform.SetSiblingIndex(5);
                TurnPage();
            }
            else
            {
                Discard(previousLeft); Discard(previousRight);
            }
            paper.SetFloat("_Spread",spread);
            paper.SetFloat("_Progress",spread/(float)Mathf.Max(1,sheets.Count-1));
            foreach(var t in tabs)t.tab.color=t.index==tabs.Last(x=>x.index<=spread).index?Rust:Blue;
            caption=field>=0 && spread>=field?"FIELD RECORD":"OPERATOR GUIDE";
            sheets[spread]();
            for(int i=0;i<2;i++)
            {
                var side=i==0?left:right;
                Panel(side,62,702,491,2,Ink);
                string turnHint=i==0?(spread>0?"PREVIOUS":""):(spread<sheets.Count-1?"NEXT":"");
                string hint=i==0?(pad?"BACK  /  STOW":"J  /  STOW") :turnHint;
                if(i==0 && turnHint!="") hint=turnHint+"      "+hint;
                Text(side,"Leaf",$"{spread*2+i+1:00}",i==0?62:492,714,61,35,26,Ink,true,i==0?TextAlignmentOptions.Left:TextAlignmentOptions.Right);
                Text(side,"Tab",hint,i==0?143:62,714,411,35,16,Blue,true,i==0?TextAlignmentOptions.Right:TextAlignmentOptions.Left);
            }
        }
        private void Header(Transform side,string title,string section)
        {
            Text(side,"Section mark","//",61,31,40,45,26,Rust,true);
            Text(side,"Section",caption,105,35,257,39,19,Ink,true);
            Text(side,"Index",section,342,35,211,39,18,Blue,true,TextAlignmentOptions.Right);
            Panel(side,62,80,491,2,Rust);
            Text(side,"Headline",title,60,90,496,72,44,Ink,true);
        }
        private void Figure(RectTransform side,Plate drawing,string note,Vector3? trace=null)
        {
            var diagram=Place(side,"Illustration",67,184,480,248).gameObject.AddComponent<ManualFigure>();
            diagram.drawing=drawing;diagram.trace=trace;diagram.raycastTarget=false;
            Text(side,"Caption",note,63,444,491,44,21,Blue,true);
            if(drawing==Plate.Console)
            {
                Text(side,"Callout","confirm",389,187,122,36,20,Rust,true);
                Text(side,"Callout","aim",254,211,57,32,17,Rust,true);
            }
            if(drawing==Plate.Coolant)Text(side,"Callout","seal",485,332,68,37,19,Rust,true);
            if(drawing==Plate.Coolant || drawing==Plate.Fuses)
                Text(side,"Callout",drawing==Plate.Coolant?"inlet":"main",70,239,75,36,20,Rust,true);
            if(drawing==Plate.Orbit)
            {
                Text(side,"Callout","day side",75,339,113,37,21,Rust,true);
                Text(side,"Callout","night side",402,169,145,37,20,Ink,true);
            }
            if(drawing==Plate.Spectrum && !trace.HasValue)Text(side,"Callout","offset",226,371,126,37,22,Rust,true);
            Panel(side,63,493,490,1,Blue);
        }
        private void Body(Transform side,string text,float y,float height)
        {
            Text(side,"Copy",text,63,y,488,height,27*GamePreferences.TextScale,new Color32(29,58,91,255),false,TextAlignmentOptions.TopLeft);
        }
        private void Step(int i,string label,string text)
        {
            float y=180+i*170;
            Panel(right,63,y+1,43,40,Rust,Plate.Circle);
            Text(right,"Number",$"{i+1}",63,y,43,39,23,Rust,true,TextAlignmentOptions.Center);
            Text(right,"Step",label,121,y-3,432,46,27,Ink,true);
            Body(right,text,y+50,110);
        }
        private void Survey()
        {
            Header(left,"Getting a lock","FLIGHT DECK");
            Figure(left,Plate.Console,"Watch the little screen on the right.");
            Body(left,"Use the arrows under NAV. Faster beeps mean I'm getting close. If they slow down again I've gone past it. Back up a tap or two.",517,166);
            Header(right,"Setting a course","FLIGHT DECK");
            Step(0,"At 100%","Leave the arrows alone. Hit CONFIRM on the right.");
            Step(1,"Back to NAV","Look for the new mark. Move the crosshair onto it.");
            Step(2,"Now hit GO","The tuner won't pick up a thing till I'm in orbit.");
        }
        private void Controls()
        {
            Header(left,"Getting around",pad?"CONTROLLER":"KEYBOARD");
            Header(right,"Picking things up","EQUIPMENT");
            var map=TerminalBindings.Controls.FindActionMap("Player");
            void Binding(RectTransform side,int row,string text,string action,string part="")
            {
                var a=map?.FindAction(action);
                if(a==null)return;
                for(int i=0;i<a.bindings.Count;i++)
                {
                    var b=a.bindings[i];
                    if(b.isComposite || string.IsNullOrEmpty(b.effectivePath) || TerminalBindings.IsController(a,i)!=pad || part!="" && part!=b.name)continue;
                    var key=a.GetBindingDisplayString(i);
                    if(TerminalBindings.CanChangeMode(action))key=(TerminalBindings.UsesTap(action,pad)?"Tap ":"Hold ")+key;
                    float y=180+row*62;
                    Text(side,"Action",text,63,y,253,51,23,Ink);
                    Text(side,"Key",key,314,y,237,51,23,Blue,true,TextAlignmentOptions.Right);
                    Panel(side,63,y+56,490,1,Blue);
                    return;
                }
            }
            Binding(left,0,"Move forward","Move","forward");
            Binding(left,1,"Move back","Move","backward");
            Binding(left,2,"Roll left","Roll","positive");
            Binding(left,3,"Roll right","Roll","negative");
            Binding(left,4,"Return upright","Reorient");
            Binding(left,5,"Use a station","Interact");
            Binding(left,6,"Move up","Move","up");
            Binding(left,7,"Move down","Move","down");
            Binding(right,0,"Carry","Physics Interact");
            Binding(right,1,"Rotate","Physics Rotate");
            Binding(right,2,"Pull closer","Physics Extend","negative");
            Binding(right,3,"Push farther","Physics Extend","positive");
            Body(right,"Just get the edge of the disk in the slot. The drive does the rest. Red light means it's still reading.",457,208);
        }
        private void OnFoot()
        {
            Header(left,"On the surface","FIELD KIT");
            Header(right,"Taking a core","FIELD KIT");
            string key="Collect";
            var collect=TerminalBindings.Controls?.FindActionMap("Player")?.FindAction("Collect");
            if(collect!=null)
                for(int i=0;i<collect.bindings.Count;i++)
                    if(!collect.bindings[i].isComposite && TerminalBindings.IsController(collect,i)==pad)
                    {
                        key=(TerminalBindings.UsesTap("Collect",pad)?"Tap ":"Hold ")+collect.GetBindingDisplayString(i);
                        break;
                    }
            Figure(left,Plate.Water,pad?"Look down. Left: map. Right: tracker.":"Look down. N stows the map. M picks a target.");
            Body(left,key+" for samples and the drill. Blue-green posts for the tripod. I can leave it scanning. Come back when it says READY.",516,164);
            Step(0,"Look for yellow stakes","Set the drill down between them. It starts on its own.");
            Step(1,"Timer's on top","Once it hits zero, carry the whole drill back to the bay.");
            Step(2,"Dock the drill","When it says CLAMPED, pull the lever. Wait for CORE STORED.");
        }

        private void Cooling()
        {
            Header(left,"Coolant leak","RADIATOR");
            Figure(left,Plate.Coolant,"Spare seal at bottom right. Orange one.");
            Body(left,"There's still pressure behind the cover with both valves shut. Leave the bolts alone till the gauge reads zero. Bring one ship part.",518,168);
            Header(right,"Changing the seal","RADIATOR");
            Step(0,"Both red valves","Shut IN and OUT. Press RELEASE and wait for zero.");
            Step(1,"Lift the cover","Undo both bolts. Lift the cover and fit the orange seal.");
            Step(2,"6 Nm on each bolt","Go left, right, left, right. Open both valves and let it settle at 2.4 bar.");
        }
        private void Fuses()
        {
            Header(left,"Cabin power","BREAKER");
            Figure(left,Plate.Fuses,"Spares along the bottom.");
            var fault=TerminalGameSession.Manager.Resources.Breaker;
            Body(left,$"{fault.Name} went out. Need a {fault.Rating} A fuse. Check the number on the spare. They look alike.",517,166);
            Header(right,"Blown fuse","BREAKER");
            Step(0,"MAIN off","Wait for POWER OFF on the little screen.");
            Step(1,"Pull the burnt one",$"Take a {fault.Rating} A spare from below. Push it into the empty socket.");
            Step(2,"MAIN back on","Give it a second. It checks all three circuits, even if only one blew.");
        }
        private string SystemId(Contact c)=> $"SYSTEM  {c.SystemNumber:00}";
        private void Hand(RectTransform side,string name,string words,float y,float size,bool underline=false)
        {
            int lines=words.Count(c=>c=='\n')+1;
            float height=lines*size*1.54f;
            if(!FieldInk.Supports(words))
            {
                Text(side,name,words,67,y,487,height,size,Blue);
                return;
            }
            int seed=(int)y;
            foreach(char ch in words)seed=unchecked(31*seed+ch);
            var p=Place(side,name,68,y,476,height);
            p.localRotation=Quaternion.Euler(0,0,.75f+seed%8*.19f);
            var ink=p.gameObject.AddComponent<FieldInk>();
            ink.color=new Color32(30,63,107,248);
            ink.seed=seed; ink.words=words; ink.em=size; ink.underline=underline; ink.raycastTarget=false;
        }
        private void Ruled(RectTransform side,float y,int count,float spacing)
        {
            for(int j=0;j<count;j++)Panel(side,61,y+j*spacing,490,1.3f,new Color32(57,86,109,84));
        }
        private void ContactRecord(Contact c)
        {
            Header(left,c.Name,SystemId(c));
            if(c.ImageFiled)
            {
                Figure(left,Plate.Orbit,"From the scope");
                if(!sky){sky=new Material(Resources.Load<Shader>("ArcadiaSky"));sky.SetFloat("_PlanetOnly",1);sky.SetFloat("_FieldSketch",1);}
                SurveyReceipt.SetPlanetArt(sky,c);
                var sphere=Place(left,"Planet",195,196,224,224).gameObject.AddComponent<RawImage>();
                sphere.material=sky;sphere.raycastTarget=false;sphere.uvRect=new Rect(45f/640,90f/360,210f/640,210f/360);
            }
            else
            {
                Ruled(left,251,4,53);
                Hand(left,"Exposure","No picture yet.\nStay in orbit till the scope\nfinishes the exposure.",205,32);
            }
            string title=string.IsNullOrWhiteSpace(c.LocalName)?c.Name:c.LocalName;
            Ruled(left,565,3,53);
            Hand(left,"Contact",title,513,39,true);
            Hand(left,"Log",c.WaveformFiled?"Finally got the two lines to\nsit on top of each other.":"Marked it on NAV.\nStill need to tune in.",582,32);
            Header(right,"Tuning notes",SystemId(c));
            if(c.WaveformFiled)
            {
                if(c.RecordedWave is Vector3 wave)
                {
                    Figure(right,Plate.Spectrum,"Got it. These were the settings.",wave);
                    Ruled(right,559,3,51);
                    Hand(right,"Filed note",FormattableString.Invariant($"Height   {wave.x:0.##}\nFrequency   {wave.y:0.##}\nOffset   {wave.z:0.##}"),517,31);
                }
                else Text(right,"Filed","SIGNAL FILED",64,203,485,55,29,Rust,true);
            }
            else
            {
                Figure(right,Plate.Spectrum,"Same shape, still a little off.");
                Ruled(right,554,3,51);
                Hand(right,"Tuning notes","If the peaks drift apart,\nfix the spacing first. Save\noffset for last. Hit CONFIRM.",515,32);
            }
        }
        private static string ReadingNote(string[] rows)
        {
            bool Has(string reading)=>rows.Any(row=>row.Trim()==reading);
            if(Has("21% O2"))return "Same oxygen as home. Still\nkeeping the helmet on.";
            if(Has("24% S") && Has("12% Fe"))return "Twice as much sulfur as iron.\n"+(Has("3% Pb")?"And lead, of all things.":"");
            if(Has("8% SO2"))return "Eight percent sulfur dioxide.\nGlad I'm up here.";
            if(Has("22% Me") && Has("21% Fe"))return "Had to look twice. Only one\npoint between Me and Fe.";
            if(Has("92% N"))return "Almost all nitrogen.";
            if(Has("29% H2O"))return "Water. Can't tell from here\nif it's frozen.";
            if(Has("94% CO2"))return "Nearly all CO2. What's in\nthe last few percent?";
            if(Has("11% Si") && Has("9% Fe"))return "A bit more silicon than iron.";
            return null;
        }
        private void Chemistry(Contact c)
        {
            Header(left,"Atmosphere",c.Name);
            Header(right,"Surface",c.Name);
            void Plot(RectTransform side,string data,string source)
            {
                Text(side,"Source",source,63,182,482,40,21,Blue,true);
                var rows=(data??"").Split(new[]{'\n','\r'},StringSplitOptions.RemoveEmptyEntries);
                int n=0;
                foreach(var row in rows.Take(4))
                {
                    float y=246+n++*91;
                    Hand(side,"Result",row,y,32);
                    var end=row.IndexOf('%');
                    if(end<1 || !float.TryParse(row.Substring(0,end).Trim(),System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture,out var amount)) continue;
                    Panel(side,64,y+49,480,14,new Color32(38,66,68,153),Plate.Frame);
                    Panel(side,64,y+49,Mathf.Max(2,480*Mathf.Clamp01(amount*.01f)),13,side==left?Blue:Rust,Plate.Bar);
                }
                if(n<=3 && n>0)
                {
                    Ruled(side,577,3,49);
                    string note=ReadingNote(rows);
                    if(note!=null)Hand(side,"Reading note",note,538,30);
                }
            }
            Plot(left,c.Atmosphere,c.AirAnalyzed?"FIELD TEST":"ORBITAL SCAN");
            Plot(right,c.Surface,c.TerrainAnalyzed?"CORE SAMPLE":"ORBITAL SCAN");
        }
        private void PlantLog()
        {
            Header(left,"Pump house","ACHERON");
            Ruled(left,232,10,49);
            Hand(left,"Cabinet","Had to feed the board\nfrom the spare line.\nThought I had it wrong\ntill I heard the relay.",190,31);
            Hand(left,"Records","Found a stack of meter\nreadings. Same gap every\ntime a ship went over.",440,31);
            Header(right,"Power log","ACHERON");
            Ruled(right,232,10,49);
            Hand(right,"Transfer","Ship never landed.\nThe meter here went down\nby exactly what the ship\npicked up.",190,31);
            Hand(right,"Margin","Where did the power go\nwhen they stopped coming?",476,30,true);
        }
        private void SpringLog()
        {
            Header(left,"Spring water","ACHERON");
            Figure(left,Plate.Water,"Sample from the rim of the spring.");
            Hand(left,"Probe","Probe settled at 94 C.\nNearly cooked the lead.",546,32);
            Header(right,"Slide 1","ACHERON");
            Ruled(right,232,10,49);
            Hand(right,"Lens","At first I thought it was\ndirt on the lens.\nMoved the slide and the\nlittle rods went with it.",190,31);
            Hand(right,"Life","One of them turned round\nand swam back.",461,32,true);
        }
        private void FieldWork(Contact c)
        {
            Header(left,"Field samples",c.Name);
            Figure(left,Plate.Water,"Tubes from "+c.Name);
            Ruled(left,557,3,50);
            Hand(left,"Source",string.IsNullOrWhiteSpace(c.LocalName)?c.Name:c.LocalName,515,35,true);
            string reminder=c.WaterPH switch
            {
                null=>"Mark the tubes before I\nmix them up again.",
                <7=>"Need a longer tube if I go\nback for more water.",
                _=>"Keep the water separate."
            };
            Hand(left,"Sample note",reminder,576,31);
            Header(right,"Test results",c.Name);
            int y=194;
            void Observation(string name,string reading,string note)
            {
                Text(right,"Test",name,63,y,483,34,21,Blue,true);
                Ruled(right,y+86,2,56);
                Hand(right,name,reading,y+39,35,true);
                Hand(right,name+" notes",note,y+103,28);
                y+=164;
            }
            if(c.WaterPH is int ph)Observation("WATER SAMPLE","pH "+ph,ph<7?"Acid. Check my boots.":ph==7?"Dead on neutral.":"Alkaline. Above 7.");
            if(c.WaterPH.HasValue && !c.AirAnalyzed && !c.TerrainAnalyzed)
            {
                for(int i=0;i<15;i++)
                {
                    int x=63+i*33;
                    if(i==0)Panel(right,63,470,489,2,Blue);
                    if(i==c.WaterPH)Panel(right,x-2,428,34,38,Rust,Plate.Circle);
                    Panel(right,x,469,29,i%7==0?14:8,Blue,Plate.Tick);
                    if(i==0 || i==7 || i==14 || i==c.WaterPH)
                        Text(right,"Index",i.ToString(),x,428,29,38,18,i==c.WaterPH?Rust:Ink,true,TextAlignmentOptions.Center);
                }
                Text(right,"Range","acidic",63,487,150,33,20,Blue,true);
                Text(right,"Range","neutral",232,487,150,33,20,Blue,true,TextAlignmentOptions.Center);
                Text(right,"Range","alkaline",401,487,150,33,20,Blue,true,TextAlignmentOptions.Right);
                Ruled(right,596,2,52);
                Hand(right,"Field note","Wonder if I'd get the same\nreading a few metres over.",552,31);
            }
            if(c.AirAnalyzed)Observation("AIR SAMPLE","Air checked","See my notes on the air.");
            if(c.TerrainAnalyzed)Observation("TERRAIN SAMPLE","Core checked","See the surface readings.");
        }
        private void Dispose()
        {
            Object.Destroy(paper);Object.Destroy(wire);
            Object.Destroy(tape);Object.Destroy(stow);
            Object.Destroy(previousPaper);Object.Destroy(shadow);
            if(sky)Object.Destroy(sky);
        }
    }
}
