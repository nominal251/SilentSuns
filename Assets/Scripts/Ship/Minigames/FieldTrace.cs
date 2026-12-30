using UnityEngine;
using UnityEngine.UI;
using static SurveyInstrumentPanel;
using Job=FieldWorkstation.Job;

// Vector display for the portable survey computer. Coordinates are in faceplate pixels.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class FieldTrace : MaskableGraphic
{
    public FieldTrace() { useLegacyMeshGeneration=false; }
    public override Texture mainTexture => Texture2D.whiteTexture;
    internal FieldWorkstation station;
    private VertexHelper buffer;
    private static readonly Color Dim = new Color32(42,76,83,255);
    private static readonly Color Red = new Color32(241,106,75,255);
    private void Stroke(float x,float y,float u,float v,float w,Color c)
    {
        var a=new Vector2(x,y);
        var b=new Vector2(u,v);
        var side=Vector2.Perpendicular((b-a).normalized)*w*.5f;
        int i=buffer.currentVertCount;
        buffer.AddVert(a+side,c,Vector2.zero);buffer.AddVert(b+side,c,Vector2.zero);
        buffer.AddVert(b-side,c,Vector2.zero);buffer.AddVert(a-side,c,Vector2.zero);
        buffer.AddTriangle(i,i+1,i+2);buffer.AddTriangle(i,i+2,i+3);
    }
    private void Ring(float x,float y,float r,float w,Color c)
    {
        for(int i=0;i<54;i++)
        {
            float a=i*2*Mathf.PI/54,b=(i+1)*2*Mathf.PI/54;
            Stroke(x+r*Mathf.Cos(a),y+r*Mathf.Sin(a),x+r*Mathf.Cos(b),y+r*Mathf.Sin(b),w,c);
        }
    }
    // Show the actual face of the tool and the direction of travel on its runners.
    private void Guide(Job tool,bool release)
    {
        float side=release?1:-1;
        float x=side*68;
        void Box(float cx,float cy,float w,float h,Color color)
        {
            float l=cx-w*.5f,r=cx+w*.5f,b=cy-h*.5f,t=cy+h*.5f;
            Stroke(l,b,l,t,4,color); Stroke(r,b,r,t,4,color);
            Stroke(l-2,t,r+2,t,4,color); Stroke(l-2,b,r+2,b,4,color);
        }
        for(int i=-1;i<=1;i+=2){
            Stroke(-214,87*i,214,87*i,3,Face);
            Stroke(-214,87*i,-214+32,87*i,5,Signal);
            Stroke(214,87*i,214-32,87*i,5,Signal);
        }
        Box(x,0,160,142,Signal);
        Box(x,-46,134,22,Signal);
        for(int k=-1;k<=1;k++) Stroke(x+k*33,-57,x+k*33,-35,4,Signal);
        if(tool==Job.Slide){
            Box(x-16,45,41,30,Ink);
            Stroke(x-16,30,x-16,12,16,Signal);
            Stroke(x-58,3,x+21,3,5,Ink);
            Stroke(x+35,43,x+35,-22,9,Signal);
            Stroke(x+35,43,x+6,43,7,Signal);
            Stroke(x-48,-22,x+50,-22,7,Ink);
            Ring(x+35,17,12,5,Amber);
        }else{
            for(int k=-1;k<=1;k+=2){
                float cx=x+k*37;
                Ring(cx,21,29,5,Ink);
                if(tool==Job.Spring&&k==1)Stroke(cx-4,17,cx+14,35,6,Amber);
                else{
                    Ring(cx,21,6,4,Amber);
                    for(int j=0;j<4;j++){
                        float a=j*Mathf.PI*.5f;
                        Stroke(cx+12*Mathf.Cos(a),21+12*Mathf.Sin(a),cx+22*Mathf.Cos(a),21+22*Mathf.Sin(a),5,Signal);
                    }
                }
            }
            Stroke(x-64,-20,x+64,-20,4,Signal);
        }
        int step=SilentSuns.Menu.GamePreferences.ReducedMotion?-1:(int)(Time.time*4)%3;
        for(int j=0;j<3;j++){
            float k=side*(-27-41*j);
            Color c=step<0||j==step?Amber:Dim;
            Stroke(k,34,k-side*28,-2,9,c);
            Stroke(k,-34,k-side*28,2,9,c);
        }
    }
    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if(!station)return;
        buffer=vh;
        var s=station;
        if(!s.Ready){
            Guide(s.Releasing?Job.Spring:s.mode,s.Releasing);
            return;
        }
        float t=Time.time;
        if(s.mode!=Job.Slide)
        {
            for(int i=-7;i<=7;i++)Stroke(32*i,-112,32*i,112,1,Face);
            for(int i=-3;i<=3;i++)Stroke(-233,32*i,233,32*i,1,Face);
        }
        switch(s.mode)
        {
            case Job.Spring:
                Stroke(-212,-50,-54,-50,93,Dim);
                for(int i=0;i<26;i++)
                {
                    float x=-212+i*6;
                    Stroke(x,Mathf.Sin(i*.63f+t*4)*3,x+6,Mathf.Sin((i+1)*.63f+t*4)*3,3,Signal);
                }
                Stroke(-209,-44,-58,-44,16,new Color(0,.9f,.64f,.35f));
                float tip=76-s.ProbeDepth*40;
                Stroke(-134,109,-134,tip,4,Ink);Stroke(-134,tip+23,-134,tip,13,Amber);
                for(int i=0;i<5;i++)Stroke(-47,76-40*i,-30,76-40*i,3,Ink);
                for(int i=0;i<50;i++)
                {
                    float x=1+i*4;
                    float Y(float n)=>18+(s.Hazard?51:6)*Mathf.Sin(t*6+n*.32f)+Mathf.Sin(t*14-n*.58f)*3;
                    Stroke(x,Y(i),x+4,Y(i+1),3,s.Hazard?Red:Signal);
                }
                Stroke(0,-77,207,-77,14,Dim);
                Stroke(0,-77,207*s.stable,-77,14,Signal);
                break;
            case Job.Slide:
                Ring(0,0,107,3,Signal);Ring(0,0,113,1,Dim);
                for(int i=-4;i<=4;i++)Stroke(i*11,-94,i*11,-88+(i%4==0?5:0),2,Ink);
                float mag=1+s.zoom*1.25f;
                float blur=Mathf.Abs(s.setting-7);
                for(int i=0;i<48;i++)
                {
                    float a=i*2.4f;
                    float radius=Mathf.Sqrt(i)*11*mag*.84f;
                    float x=Mathf.Cos(a)*radius+Mathf.Sin(t*.73f+a)*11;
                    float y=Mathf.Sin(a)*radius+Mathf.Cos(t*.62f+a)*10;
                    if(x*x+y*y>7000)continue;
                    a+=.5f*Mathf.Sin(t+i);
                    float dx=3*mag*Mathf.Cos(a),dy=3*mag*Mathf.Sin(a);
                    for(int j=3;j>=0;j--)
                    {
                        var tint=j==0?Ink:Signal;
                        tint.a=(j==0?.95f:.22f)/(1+blur*.8f);
                        Stroke(x-dx,y-dy,x+dx,y+dy,mag*(2+j*.6f)+j*blur,tint);
                    }
                }
                for(int i=-1;i<=1;i+=2)
                {
                    Stroke(i*152,-85,i*152,85,2,Dim);
                    for(int j=0;j<=10;j++)Stroke(i*151,j*16-80,i*(j==s.setting?182:162),j*16-80,4,j==s.setting?Amber:Signal);
                }
                break;
            case Job.Plant:
                if(s.stage==2)
                {
                    for(int i=0;i<43;i++)
                    {
                        float x=-210+10*i;
                        float y=76-120*Mathf.SmoothStep(0,1,(i-10)/22f);
                        Stroke(x,0,x,y,6,Amber);
                        Stroke(x,0,x,-y,4,Signal);
                    }
                    Stroke(-224,0,224,0,2,Ink);
                    break;
                }
                bool power=true;
                for(int i=0;i<3;i++)
                {
                    int pos=i==0?s.left:i==1?s.middle:s.right;
                    float x=-130+i*130;
                    Stroke(x-65,0,x-37,0,7,power?Signal:Face);
                    Ring(x,0,43,3,Dim);
                    bool connected=pos==(i%2);
                    if(connected)Stroke(x-37,0,x+37,0,7,power?Signal:Ink);
                    else Stroke(x-37,0,x+26,41,7,Amber);
                    power&=connected;
                    Stroke(x+37,0,x+65,0,7,power?Signal:Face);
                    for(int j=0;j<=i;j++)Stroke(x+(j-i*.5f)*10,-84,x+(j-i*.5f)*10,-68,4,Ink);
                }
                Ring(-210,0,14,6,Signal);Ring(210,0,14,6,power?Signal:Amber);
                break;
        }
    }
}
