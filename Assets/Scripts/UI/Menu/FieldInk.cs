using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SilentSuns.Menu
{
    // Pen paths in notebook coordinates. Spaces separate points, / lifts the pen.
    // The ruled baseline is at 14, x-height about 8 and descenders end near 20.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class FieldInk : MaskableGraphic
    {
        private static readonly Dictionary<char,string> Paths = new()
        {
            ['a']="6,7 3,5 0,9 0,14 3,14 6,7 6,6 5,14 8,13",
            ['b']="1,14 2,4 1,0 0,7 0,13 3,7 7,6 7,10 4,14 1,13",
            ['c']="6,8 5,5 1,7 0,13 2,15 7,12",
            ['d']="6,8 4,5 0,8 0,15 3,13 6,9 8,0 6,2 5,14 8,13",
            ['e']="0,11 4,10 6,7 4,6 1,8 0,13 3,15 8,12",
            ['f']="0,18 1,8 3,1 6,0 6,3 /-1,8 6,7",
            ['g']="6,8 5,5 1,7 0,13 2,14 6,8 7,6 5,17 3,21 -2,20 0,17 9,12",
            ['h']="0,14 1,3 0,0 0,13 4,7 6,6 6,14 8,13",
            ['i']="1,7 0,12 1,14 3,13 /1,3 1.5,2",
            ['j']="3,7 2,17 0,21 -3,19 -1,16 5,13 /3,3 3.5,2",
            ['k']="0,14 1,0 /7,6 1,11 3,10 7,14",
            ['l']="1,14 0,6 2,0 3,3 0,12 2,14 4,13",
            ['m']="0,7 0,14 2,7 5,6 5,14 7,7 10,6 10,14 12,13",
            ['n']="0,6 0,14 2,8 6,5 6,13 8,13",
            ['o']="6,8 4,5 1,7 0,11 1,15 5,13 7,8 4,7 8,9",
            ['p']="0,7 0,19 0,10 4,6 7,7 6,12 2,14 1,12",
            ['q']="6,6 2,6 0,10 0,15 4,12 7,6 5,12 5,20 8,17",
            ['r']="0,7 0,14 1,9 4,6 6,7",
            ['s']="6,7 4,5 0,8 1,10 6,12 4,14 0,14",
            ['t']="2,2 1,12 2,15 6,12 /-1,7 6,6",
            ['u']="0,7 0,15 4,13 6,6 6,14 8,13",
            ['v']="0,7 2,14 3,14 7,6",
            ['w']="0,6 1,14 2,14 5,7 6,15 9,12 11,6",
            ['x']="0,7 7,14 /6,6 0,14",
            ['y']="0,7 0,14 4,13 7,6 5,16 3,21 -2,20 1,16 9,12",
            ['z']="0,7 7,6 0,14 7,13",
            ['A']="0,14 5,1 6,1 10,14 /1,10 10,8",
            ['B']="1,15 1,1 /0,2 9,0 9,5 2,8 9,7 10,12 1,14",
            ['C']="10,3 7,0 2,3 0,12 4,15 10,11",
            ['D']="1,14 1,1 /0,1 7,1 11,7 8,12 1,14",
            ['E']="10,1 1,2 1,14 10,13 /1,8 8,7",
            ['F']="1,14 1,2 5,1 10,1 /0,8 7,7",
            ['G']="10,3 7,0 1,4 0,14 6,14 10,9 6,9 10,9 10,14",
            ['H']="1,1 0,14 /9,0 9,14 /0,8 10,7",
            ['I']="1,2 7,1 /4,2 3,14 /0,14 7,13",
            ['J']="1,2 9,1 /7,2 6,12 3,15 0,11",
            ['K']="1,14 1,1 /10,1 1,9 3,7 8,13 11,14",
            ['L']="1,1 1,14 10,13",
            ['M']="0,14 1,0 5,10 10,0 10,12 11,14",
            ['N']="0,14 1,0 9,15 10,4 11,0",
            ['O']="7,1 3,1 0,6 1,14 7,14 11,7 9,1 6,2",
            ['P']="1,14 1,1 8,1 10,5 6,8 1,8",
            ['Q']="7,1 3,1 0,6 1,14 7,14 11,7 9,1 6,2 /6,10 11,16",
            ['R']="1,14 1,1 8,1 9,5 5,8 1,8 6,12 11,14",
            ['S']="9,3 6,0 0,4 2,7 10,10 7,14 0,13",
            ['T']="0,2 11,1 /6,1 5,14",
            ['U']="0,1 0,13 4,15 9,12 10,1",
            ['V']="0,1 4,14 5,14 10,1",
            ['W']="0,1 2,14 6,4 8,14 13,0",
            ['X']="0,1 10,14 /9,1 0,14",
            ['Y']="0,1 5,8 10,1 /5,8 4,14",
            ['Z']="0,2 10,1 0,14 10,13",
            ['0']="5,1 1,2 0,13 4,15 8,11 8,2 4,1",
            ['1']="0,5 4,1 4,14",
            ['2']="0,5 2,1 7,1 8,5 0,14 9,13",
            ['3']="0,3 8,1 7,4 3,7 7,7 9,10 6,14 0,13",
            ['4']="6,1 0,10 10,9 /7,5 7,14",
            ['5']="9,1 2,2 1,8 5,6 9,8 7,14 1,13",
            ['6']="7,1 2,4 0,11 2,15 8,13 8,8 4,7 1,10",
            ['7']="0,2 9,1 4,14 /3,8 9,7",
            ['8']="5,7 0,10 1,14 7,14 9,10 1,5 2,1 7,1 8,4 5,7",
            ['9']="7,3 5,0 0,3 0,8 5,8 8,2 7,10 4,14",
            ['.']="1.6,12.55 1.7,14.3", [',']="2,13 0,16", ['-']="0,10 6,9", ['/']="0,16 6,0",
            ['?']="0,4 3,0 8,1 7,5 4,7 3,10 /3,13 3,14",
            ['!']="2,0 1,10 /1,13 1,14", ['%']="0,15 10,1 /2,2 0,3 0,6 3,5 2,2 /8,10 6,12 8,14 10,12 8,10",
            [':']="1,6 1,7 /1,13 1,14", [';']="1,6 1,7 /2,13 0,16",
            ['(']="5,0 0,8 4,17", [')']="0,0 5,7 1,17", ['=']="1,7 8,7 /1,11 8,11",
            ['[']="5,1 0,1 0,16 5,16", [']']="1,1 6,1 6,16 1,16", ['_']="0,15 8,15",
            ['<']="8,4 0,9 8,14", ['>']="0,4 8,9 0,14", ['#']="3,2 2,15 /7,1 6,15 /0,7 10,6 /0,11 10,10",
            ['*']="1,4 8,10 /0,9 8,4 /4,1 4,12", ['&']="10,14 1,6 3,1 7,2 7,5 0,10 2,15 7,13 10,8",
            ['@']="10,13 3,16 0,9 3,2 10,1 12,9 7,12 8,5 4,6 4,12 7,10", ['|']="3,0 3,16",
            ['\\']="0,1 7,14", ['"']="1,1 0,4 /5,1 4,4", ['~']="0,9 2,6 6,10 9,7",
            ['^']="0,7 4,1 8,7", ['$']="9,4 5,1 1,5 9,10 6,14 0,12 /5,0 4,16",
            ['{']="6,0 2,2 3,7 0,9 3,10 2,15 6,17", ['}']="0,0 4,2 3,7 6,9 3,10 4,15 0,17",
            ['`']="1,1 3,4", ['+']="0,9 9,8 /4,4 4,13", ['\'']="1,1 0,4"
        };
        // Quicker forms of the same letters. The first stroke carries the word,
        // with crossbars and dots on separate pen lifts.
        private static readonly Dictionary<char,string> Running = new()
        {
            ['a']="6,8 5,6 1,8 0,12 1,15 5,11 6,6 5,13 6,14 8,12",
            ['b']="0,11 3,6 3,0 1,1 0,7 0,14 3,8 6,7 7,9 5,13 1,15 2,11 5,12 8,10",
            ['c']="6,9 6,6 2,7 0,11 1,14 4,14 8,11",
            ['d']="6,9 5,6 1,8 0,12 1,15 5,11 8,0 6,1 5,8 5,14 8,12",
            ['e']="0,11 3,11 6,8 5,6 2,7 0,11 1,14 4,14 8,11",
            ['f']="0,10 4,4 4,0 2,0 1,5 2,19 4,17 2,13 1,12 6,10 /-1,8 6,7",
            ['g']="6,8 4,6 1,8 0,14 3,13 6,7 6,14 5,19 2,21 -1,20 0,17 8,12",
            ['h']="0,10 3,5 3,0 1,0 0,6 0,14 3,8 6,6 6,10 5,14 8,12",
            ['i']="1,7 0,13 1,14 4,12 /1,3 1.3,1.9",
            ['j']="2,7 2,17 0,21 -3,20 -2,17 6,12 /2,3 2.6,2",
            ['k']="0,10 3,4 2,0 0,2 0,15 1,10 5,6 7,7 5,10 1,10 4,10 6,15 9,12",
            ['l']="0,10 3,5 3,0 1,0 0,5 0,12 1,15 5,12",
            ['m']="0,8 0,14 3,6 5,7 4,14 8,7 10,7 9,14 12,12",
            ['n']="0,7 0,14 2,9 6,6 6,10 5,14 8,12",
            ['o']="5,7 2,7 0,11 1,14 4,14 7,10 6,7 4,6 4,9 8,9",
            ['p']="0,7 1,19 0,19 0,12 3,7 6,7 7,10 4,14 1,13 5,14 8,12",
            ['r']="0,10 1,7 1,14 2,9 5,6 7,8",
            ['s']="0,10 5,6 4,8 7,12 4,15 0,13 2,12",
            ['t']="2,2 1,8 1,14 3,14 6,11 /-2,7 3,6 7,6",
            ['u']="0,7 0,14 3,14 6,7 5,14 8,12",
            ['v']="0,7 2,15 5,12 7,6 5,7 6,9 9,9",
            ['w']="0,7 1,15 4,12 5,7 5,14 8,14 11,7 10,7 11,9 13,9",
            ['y']="0,7 0,14 3,14 6,7 6,15 4,20 1,21 -1,19 1,16 9,12",
            ['z']="0,8 6,6 2,11 7,10 6,15 2,20 -1,20 0,17 8,12",
            ['A']="0,14 6,0 7,0 8,12 10,14 /-1,10 5,9 11,9",
            ['B']="1,13 2,1 /-1,4 3,1 9,0 9,4 3,8 8,6 11,9 9,13 3,15 0,13 4,11",
            ['C']="9,5 10,1 7,0 2,4 0,11 2,15 7,13 11,9",
            ['E']="10,2 7,0 2,2 1,5 6,7 1,8 0,13 4,15 10,12",
            ['G']="9,4 10,1 6,0 1,5 0,12 2,15 7,13 10,8 5,10 9,8 9,15",
            ['I']="0,3 4,1 9,1 /4,2 3,13 /-1,14 4,13 8,14",
            ['L']="0,10 5,4 4,0 2,1 2,10 0,14 2,12 8,14 11,12",
            ['S']="8,5 10,1 7,0 2,2 1,5 9,9 10,12 5,15 0,14 1,11",
            ['T']="0,4 1,1 8,2 12,1 /6,2 5,12 6,15",
            ['1']="0,5 3,1 3,14 /0,14 5,14",
            ['2']="0,6 1,2 6,0 8,4 5,9 0,14 2,12 7,14 10,13",
            ['7']="0,4 0,1 9,1 5,9 4,15"
        };
        private static readonly Dictionary<(char,bool),Vector2[][]> Glyphs=new();
        public string words;
        public float em;
        public int seed;
        public bool underline;
        public bool marker;
        public float align;
        public float tracking;
        private float Advance(char c)=>Width(c)+tracking+(c=='%'?1.6f:0);
        private float Measure(string s)
        {
            float width=0;
            foreach(var c in s)width+=Advance(c);
            return width;
        }

        // Wrap at word boundaries using the same letter advances that move the pen.
        public void Write(string text,float size,bool paragraph=false)
        {
            var box=rectTransform.rect;
            words=text; em=size;
            if(!paragraph) return;
            var tokens=text.Split(' ',StringSplitOptions.RemoveEmptyEntries);
            var lines=new List<string>();
            for(;em>8;em-=.5f)
            {
                lines.Clear();
                string row="";
                float limit=box.width*14/em-8;
                foreach(var token in tokens)
                {
                    string proposed=row=="" ? token : row+" "+token;
                    if(row.Length>0 && Measure(proposed)>limit){lines.Add(row);row=token;}
                    else row=proposed;
                }
                if(row.Length>0)lines.Add(row);
                if(lines.Count*1.54f*em<=box.height+1)break;
            }
            words=string.Join("\n",lines);
        }
        private System.Random rng;
        private float Vary(float amount)=>amount*(float)(2*rng.NextDouble()-1);

        private static Vector2[][] Glyph(char letter,bool running)
        {
            if(Glyphs.TryGetValue((letter,running),out var strokes))return strokes;
            var raw=(running ? Running : Paths)[letter].Split('/');
            strokes=new Vector2[raw.Length][];
            for(int n=0;n<raw.Length;n++)
            {
                var points=raw[n].Trim().Split(' ');
                strokes[n]=Array.ConvertAll(points,p=>{
                    var pair=p.Split(',');
                    return new Vector2(float.Parse(pair[0],System.Globalization.CultureInfo.InvariantCulture),
                        float.Parse(pair[1],System.Globalization.CultureInfo.InvariantCulture));
                });
            }
            return Glyphs[(letter,running)]=strokes;
        }
        private static float Width(char c)=>c==' '?7.8f:c=='r'?6.9f:c=='1'?7.6f:c=='.'?5.8f:"iltfj,'!".Contains(c)?5:
            "mwMW".Contains(c)?12:char.IsUpper(c)?11:char.IsDigit(c)?10.1f:8.15f;
        public static bool Supports(string words)
        {
            foreach(char c in words) if(c!=' ' && c!='\n' && !Paths.ContainsKey(c))return false;
            return true;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if(string.IsNullOrEmpty(words))return;
            var rect=rectTransform.rect;
            var lines=words.Split('\n');
            float longest=1;
            foreach(var line in lines)longest=Mathf.Max(longest,Measure(line));
            float unit=Mathf.Min(em/14,rect.width/(longest+6));
            rng=new System.Random(seed);
            int row=0;
            float Start(int n)=>2+align*(rect.width/unit-Measure(lines[n])-6);
            float origin=Start(0),x=origin,y=0,drift=0;
            float angle=0, rise=0, weight=1, baseline=0, rhythm=0;
            var pts=new List<Vector2>(18);
            Vector2 exit=default;
            char last=' ';
            bool numeric=false;
            for(int k=0;k<words.Length;k++)
            {
                char c=words[k];
                if(c=='\n'){y+=em*1.54f/unit;origin=Start(++row);x=origin+Vary(1.5f);last=' ';continue;}
                if(c==' '){x+=Advance(c)+Vary(1.6f);last=' ';continue;}
                // Reset the hand at word breaks. Keep a common rhythm within a
                // word and restrain the variations in instrument readings.
                if(last==' ')
                {
                    numeric=char.IsDigit(c);
                    angle=numeric ? .15f : marker ? .14f+Vary(.09f) : .215f+Vary(.108f);
                    rise=1+Vary(numeric ? .025f:.075f);
                    weight=(marker ? 1.52f : 1.09f)+Vary(.12f);
                    baseline=Vary(.8f);
                    drift=Vary(.021f);
                    rhythm=x;
                }
                float lean=angle+Vary(numeric ? .045f : .081f);
                float height=rise+Vary(numeric ? .036f:.076f);
                float width=1+Vary(numeric ? .032f:.098f);
                float baseY=y+baseline+Mathf.Clamp((x-rhythm)*drift,-1,1)+Vary(.51f)+.65f*Mathf.Sin(.064f*x+row);
                float chance=char.IsUpper(c) ? (em>=26 ? .67f:.12f) :
                    c=='s' || c=='f' || c=='z' ? .29f : marker ? .53f:.75f;
                bool running=Running.ContainsKey(c) && rng.NextDouble()<chance;
                var strokes=Glyph(c,running);
                float pressure=c=='.' ? 1.92f : weight+Vary(.105f);
                foreach(var line in strokes)
                {
                    pts.Clear();
                    foreach(var p in line)
                        pts.Add(new Vector2(x+p.x*width+lean*(14-p.y)+Vary(.29f),baseY+14+(p.y-14)*height+Vary(.28f)));
                    if(line==strokes[0])
                    {
                        // Carry a fine upstroke into the next letter when its entry is
                        // on the left. Lift before round letters drawn from the right.
                        var gap=pts[0]-exit;
                        if("acdeghijlmntuy".Contains(last) && ("eimnuvwy".Contains(c) || running && "bhklsr".Contains(c)))
                        {
                            if(gap.x>-.4f && gap.x<6.5f && gap.y<1.2f && rng.NextDouble()<(marker ? .58f : .88f))
                            {
                                pts.Insert(0,Vector2.Lerp(exit,pts[0],.45f)+new Vector2(.35f,.38f));
                                pts.Insert(0,exit);
                            }
                        }
                        exit=pts[^1];
                        if(k+1==words.Length || !char.IsLetter(words[k+1]))
                        {
                            if("acdehilmntuy".Contains(c))
                                pts[^1]+=new Vector2(1.35f+Vary(1.2f),Vary(1.05f)-.55f);
                        }
                    }
                    Stroke(mesh,pts,unit,pressure);
                }
                x+=Advance(c)+Vary(.45f);
                last=c;
            }
            if(underline)Stroke(mesh,new List<Vector2>{new(-1,18),new(x*.35f,17),new(x+4,17+drift*x),new(2,19)},unit,.73f);
        }

        private void Stroke(VertexHelper mesh,List<Vector2> points,float unit,float weight)
        {
            var rect=rectTransform.rect;
            var ink=color;
            var fade=ink;fade.a=0;
            int start=mesh.currentVertCount;
            void Sample(Vector2 pos,Vector2 slope,float pressure)
            {
                Vector2 normal=new Vector2(-slope.y,slope.x).normalized;
                int first=mesh.currentVertCount;
                void Edge(float width,Color shade)
                {
                    Vector2 p=pos*unit+normal*width;
                    mesh.AddVert(new Vector3(rect.x+p.x,rect.yMax-p.y),shade,Vector2.zero);
                }
                // Faster rising strokes leave a finer line than the downstroke.
                float size=unit*weight*pressure*(.49f-.079f*normal.x);
                ink.a=color.a*Mathf.Clamp01(.963f-.079f*normal.x);
                Edge(-size-.65f,fade);Edge(-size,ink);Edge(size,ink);Edge(size+.65f,fade);
                if(first==start)return;
                for(int j=first;j<first+3;j++){
                    mesh.AddTriangle(j-4,j,j+1);mesh.AddTriangle(j-4,j+1,j-3);
                }
            }
            var lead=points[1]-points[0];
            float startPressure=.74f+Vary(.17f);
            Sample(points[0]-lead.normalized*.26f,lead,.19f);
            Sample(points[0],lead,startPressure);
            if(points.Count==2)
            {
                // A long stem or a t-bar bends a little under the pen.
                var bend=new Vector2(-lead.y,lead.x)*Vary(.035f);
                Sample(Vector2.Lerp(points[0],points[1],.38f)+bend,lead,1.06f);
                Sample(Vector2.Lerp(points[0],points[1],.69f)+bend*.7f,lead,.94f);
            }
            for(int i=1;i<points.Count-1;i++)
            {
                Vector2 p=points[i],a=Vector2.Lerp(p,points[i-1],.41f),b=Vector2.Lerp(p,points[i+1],.41f);
                float force=1.02f+Vary(.13f);
                for(int s=0;s<=4;s++){
                    float t=s*.25f;
                    var u=Vector2.Lerp(a,p,t);var v=Vector2.Lerp(p,b,t);
                    Sample(Vector2.Lerp(u,v,t),v-u,force);
                }
            }
            var tail=points[^1]-points[^2];
            Sample(points[^1],tail,points.Count==2 ? .76f : .49f);
            Sample(points[^1]+tail.normalized*.41f,tail,.1f);
        }
    }
}
