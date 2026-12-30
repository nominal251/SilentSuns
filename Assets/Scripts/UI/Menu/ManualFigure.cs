using UnityEngine;
using UnityEngine.UI;

namespace SilentSuns.Menu
{
    // Drafting coordinates in a 480 by 248 point figure.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ManualFigure : MaskableGraphic
    {
        public enum Plate { Console, Coolant, Fuses, Water, Orbit, Spectrum, Rule, Circle, Bar, Frame, Tick }
        public Plate drawing;
        [System.NonSerialized] public Vector3? trace;
        private VertexHelper pen;
        private static readonly Color32 Ink=new(32,56,77,245), Red=new(155,53,29,248);
        private System.Random random;
        private float Jitter(float v)=>(float)(random.NextDouble()*2-1)*v;
        private Vector2 Warp(float x,float y)
        {
            return new Vector2(x+1.55f*Mathf.Sin(.039f*y+.022f*x)+.83f*Mathf.Cos(.092f*y),
                               y+1.42f*Mathf.Sin(.035f*x+.019f*y)+.63f*Mathf.Sin(.092f*x));
        }
        // Arc length controls the spacing of pressure samples. Short strokes join up
        // exactly so waves and circular edges are still continuous on the paper.
        private void Line(float x,float y,float a,float b,float w=2,Color? tint=null)
        {
            var r=rectTransform.rect;
            float length=Vector2.Distance(new Vector2(x,y),new Vector2(a,b));
            if(length<.01f)return;
            var dir=new Vector2(a-x,b-y)/length;
            var normal=new Vector2(dir.y,-dir.x);
            float extension=length>22?Jitter(2)+1:0;
            int count=Mathf.Max(1,Mathf.CeilToInt(length/6));
            var shade=tint??Ink;
            for(int k=0;k<=count;k++)
            {
                float t=k/(float)count;
                var p=Warp(Mathf.Lerp(x,a,t),Mathf.Lerp(y,b,t));
                p+=dir*((2*t-1)*extension)+normal*(k==0 || k==count?0:Jitter(.48f));
                float weight=(w*.54f)*(1+Jitter(.17f));
                if(count>4 && (k==0 || k==count))weight*=.66f;
                int start=pen.currentVertCount;
                void Point(float width,float alpha)
                {
                    var q=p+width*normal;
                    var ink=shade; ink.a*=alpha;
                    pen.AddVert(new Vector3(r.x+q.x*r.width/480,r.yMax-q.y*r.height/248),ink,Vector2.zero);
                }
                Point(-weight-.67f,0);Point(-weight,1);Point(weight,1);Point(weight+.67f,0);
                if(k==0)continue;
                for(int i=start;i<start+3;i++){
                    pen.AddTriangle(i-4,i,i+1);pen.AddTriangle(i-4,i+1,i-3);
                }
            }
        }

        private void Mark()
        {
            var r=rectTransform.rect;
            float w=r.width,h=r.height;
            void Dash(float x,float y,float a,float b,float weight,Color ink)
            {
                var normal=new Vector2(b-y,a-x).normalized*.5f*weight;
                int n=pen.currentVertCount;
                void V(float u,float v)=>pen.AddVert(new Vector3(r.x+u,r.yMax-v),ink,Vector2.zero);
                V(x-normal.x,y-normal.y);V(x+normal.x,y+normal.y);
                V(a+normal.x,b+normal.y);V(a-normal.x,b-normal.y);
                pen.AddTriangle(n,n+1,n+2);pen.AddTriangle(n,n+2,n+3);
            }
            if(drawing==Plate.Circle)
            {
                Vector2 p=default;
                for(int i=0;i<=62;i++){
                    float angle=i*.116f+.55f;
                    var q=new Vector2(w*(.5f+.49f*Mathf.Cos(angle)+Jitter(.008f)),h*(.50f+.47f*Mathf.Sin(angle)+Jitter(.012f)));
                    if(i>0)Dash(p.x,p.y,q.x,q.y,i>53?1.2f:2.7f+Jitter(.44f),color);
                    p=q;
                }
                return;
            }
            if(drawing==Plate.Tick){
                Dash(.45f*w,0,.51f*w,h,2,color);return;
            }
            if(drawing==Plate.Bar){
                for(float x=0;x<w;x+=3.4f)Dash(x,h+Jitter(2),Mathf.Min(x+6+Jitter(2),w),Jitter(1.5f),2.3f+Jitter(.51f),color);
                return;
            }
            void Rule(float y,float thickness){
                float last=y,bend=Jitter(1.25f);
                for(float x=0;x<w;x+=12){
                    float end=Mathf.Min(x+12,w);
                    float next=y+bend*Mathf.Sin(end*.016f)+Jitter(.43f);
                    Dash(x,last,end,next,thickness+Jitter(.34f),color);last=next;
                }
            }
            if(drawing==Plate.Frame){
                Rule(0,1.5f);Rule(h,1.5f);
                Dash(0,-2,1,h+1,1.5f,color);Dash(w,0,w-1,h+1,1.5f,color);
            }
            else Rule(h*.5f,h);
        }
        private void Box(float x,float y,float w,float h,float stroke=2,Color? ink=null)
        {
            Line(x,y,x+w,y,stroke,ink);Line(x+w,y,x+w,y+h,stroke,ink);
            Line(x+w,y+h,x,y+h,stroke,ink);Line(x,y+h,x,y,stroke,ink);
        }
        private void Ring(float x,float y,float r,float stroke=2,Color? ink=null)
        {
            for(int i=0;i<64;i++)
            {
                float t=Mathf.PI*i/32,s=Mathf.PI*(i+1)/32;
                Line(x+r*Mathf.Cos(t),y+r*Mathf.Sin(t),x+r*Mathf.Cos(s),y+r*Mathf.Sin(s),stroke,ink);
            }
        }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();pen=vh;
            random=new System.Random((int)drawing*821+(int)rectTransform.anchoredPosition.y);
            if((int)drawing>=(int)Plate.Rule){Mark();return;}
            if(drawing==Plate.Orbit)
            {
                Ring(240,124,89,2.3f);Ring(239,123,91,1,new Color32(46,60,78,133));
                Line(55,201,143,178,1.7f,Red);Line(143,178,166,157,1.7f,Red);
                Line(166,157,151,160,2,Red);Line(166,157,162,171,2,Red);
                Line(305,52,345,27,1.55f);Line(345,27,431,27,1.55f);
                for(int j=0;j<14;j++)Line(202+8*j,217-j*1.6f,214+8*j,225-j*2,1,new Color32(56,68,78,97));
                return;
            }
            if(drawing==Plate.Water)
            {
                for(int n=0;n<3;n++){
                    int x=94+n*146;
                    Box(x-35,49,70,10);Box(x-29,59,58,143,3);
                    Box(x-34,202,68,7);Ring(x,28,9,2,Red);
                    for(int j=0;j<11;j++)Line(x+12,191-j*11,x+26,178-j*11,1.15f,new Color32(35,53,77,172));
                    for(int j=0;j<8;j++)Line(x-29,78+j*15,x-18,78+j*15,1);
                    for(int j=0;j<12;j++)Line(x+15-j*3,54,x+15-j*3,59,1);
                    for(int j=0;j<8+n*4;j++)Line(x-23,194-j*5,x+23,183-j*5,1.6f,Red);
                    Line(x-28,143-n*20,x+28,143-n*20,3,Red);
                }
                return;
            }
            if(drawing==Plate.Spectrum){
                float Sample(float x)
                {
                    // Use the NAV ship's 20-unit waveform span at the start of a sweep.
                    if(trace is Vector3 wave)
                    {
                        float phase=(x/432f-.5f)*20*wave.y+wave.z;
                        return 124-Mathf.Clamp(wave.x*42,-99,99)*Mathf.Sin(phase);
                    }
                    return 124+64*Mathf.Sin(x*Mathf.PI/72);
                }
                for(int i=0;i<432;i+=2)
                {
                    float a=Sample(i),b=Sample(i+2);
                    Line(24+i,a,26+i,b,2.9f);
                    if(!trace.HasValue && i%10<6)Line(24+i,a-24,26+i,b-24,2,Red);
                }
                Line(18,124,462,124,1);Line(24,20,24,211,1.7f);
                for(int i=0;i<15;i++)Line(24+i*30,120,24+i*30,128,1.35f);
                if(!trace.HasValue)
                {
                    Line(143,168,143,196,2,Red);Line(143,196,136,188,2,Red);Line(143,196,150,188,2,Red);
                }
                else
                {
                    for(int i=0;i<19;i++)Line(240,12+i*12,240,18+i*12,1.5f,Red);
                    Ring(240,Sample(216),8,2,Red);
                }
                return;
            }
            if(drawing==Plate.Console)
            {
                for(int i=0;i<14;i++)Line(20+i*18,174,29+i*18,167,1.25f);
                for(int i=0;i<7;i++)Line(305+i*23,177,317+i*23,168,1.15f);
                Line(279,20,288,14);Line(288,14,288,172);
                Line(279,180,288,172);Line(287,171,304,216);Line(295,225,304,216);
                for(int i=0;i<13;i++)Line(280,30+11*i,286,23+11*i,1.2f);
                Line(147,95,184,55,1.8f,Red);Line(184,55,226,55,1.7f,Red);
                Box(18,18,260,161,3);Box(33,30,230,136);Box(39,36,218,124,1);
                Line(147,37,147,160);Line(41,97,256,97);
                Ring(147,97,10,3,Red);Box(81,121,12,9);
                Line(18,179,2,225);Line(278,179,295,225);Line(2,225,295,225,3);
                for(int i=0;i<5;i++)Box(30+46*i,192,35,18,2,i==4?Red:Ink);
                Box(298,72,173,106,3);Box(341,86,118,78);
                Box(306,102,26,16,3,Red);
                for(int i=0;i<10;i++)Line(356+i*9,121,356+i*9,137,6,Red);
                Line(319,95,319,42,2,Red);Line(319,42,418,42,2,Red);Ring(424,42,3,2,Red);
                return;
            }
            for(int j=0;j<20;j++)Line(397,23+10*j,409,11+10*j,1.5f);
            Line(395,11,408,3);Line(408,3,408,226);Line(408,226,396,238);
            for(int j=0;j<16;j++)Line(143+11*j,28,144+11*j,35,1f);
            Box(84,10,312,228,3);Box(95,18,290,81);
            Box(139,25,202,67);Box(143,29,194,59,1);
            for(int i=0;i<6;i++){
                Line(104,30+i*7,126,30+i*7);Line(354,30+i*7,376,30+i*7);
            }
            Line(155,46,272,46,4);Line(155,59,195,59);Line(155,73,302,73,2,Red);
            if(drawing==Plate.Coolant)
            {
                Ring(240,152,44,3);Ring(240,152,35);Ring(240,152,24,1);
                foreach(int x in new[]{142,338}){
                    Ring(x,151,24);Ring(x,151,19);Box(x-34,144,68,14,3,Red);
                    Line(x-31,151,x+31,151,5,Red);Ring(x==142?192:288,152,8,3);
                }
                Box(95,202,290,27);Box(112,209,64,13,2,Red);Ring(333,215,9,3,Red);
                Line(333,215,420,215,1,Red);Line(420,215,445,190,1,Red);
            }
            else
            {
                for(int j=0;j<4;j++){
                    int x=128+j*74;
                    Box(x-30,111,60,73);Box(x-24,116,48,62);
                    if(j==0){ Box(x-22,130,44,18,3,Red);Line(x-20,139,x+20,139,6,Red); }
                    else{Box(x-10,121,20,51);Box(x-12,121,24,10);Box(x-12,163,24,10);Line(x,131,x,163,2,Red);}
                    if(j>0)Box(x-24,205,48,14);
                }
            }
            float target=drawing==Plate.Fuses?120:107;
            Line(38,96,38,139,1.65f,Red);Line(38,139,target,139,1.65f,Red);
            Line(target-10,132,target,139,2,Red);Line(target-10,145,target,139,2,Red);
        }
    }
}
