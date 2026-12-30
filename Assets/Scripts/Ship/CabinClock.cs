using System;
using SilentSuns.Menu;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Small instruments are fixed to the equipment, including when a station is moved.
public sealed class CabinClock : MonoBehaviour
{
    private static readonly int[] Figures = { 63,6,91,79,102,109,125,7,127,111 };
    private static readonly Color Amber = new Color32(255,166,70,255);
    private static readonly Color Off = new Color32(41,29,24,255);
    private readonly Image[,] segments = new Image[6,7];
    private readonly int[] masks = new int[6];
    private Canvas face;
    private Light exam;
    private SuitMaintenanceStation bay;
    private int second = -1;

    private static Canvas Plate(Transform parent,string name,Vector3 position,float width,float height)
    {
        var root = new GameObject(name,typeof(RectTransform),typeof(Canvas));
        var rect = (RectTransform)root.transform;
        rect.SetParent(parent,false);
        rect.localPosition = position;
        rect.localScale = Vector3.one * .001f;
        rect.sizeDelta = new Vector2(width,height);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        return canvas;
    }

    private static void Legend(Transform plate,string text,float x,float width,float size,Color ink)
    {
        var label = TerminalUI.Text(text,plate,text,x,0,width,1,size);
        // These are printed markings, independent of the menu type scale.
        label.GetComponent<TerminalTextScale>().enabled=false;
        label.enableAutoSizing=false;
        label.fontSize=size;
        label.alignment=TextAlignmentOptions.Center;
        label.color=ink;
    }

    private void Awake()
    {
        bay = GetComponent<SuitMaintenanceStation>();
        face = Plate(transform,"Cabin time",new Vector3(0,.70f,-.161f),790,214);
        var frame=face.transform;
        void Panel(string name,float x,float y,float w,float h,Color color) =>
            TerminalUI.Panel(name,frame,x,y,w,h,color).raycastTarget=false;
        Panel("Case",0,0,1,1,new Color32(43,44,45,255));
        Panel("Lip",.007f,.022f,.986f,.94f,new Color32(120,118,108,255));
        Panel("Enamel",.01f,.04f,.98f,.91f,new Color32(89,87,80,255));
        Panel("Recess",.153f,.085f,.82f,.812f,new Color32(22,21,20,255));
        Panel("Filter",.165f,.133f,.795f,.72f,new Color32(12,9,8,255));
        Legend(frame,"UTC",.014f,.134f,54,new Color32(219,211,182,255));
        for(int i=0;i<6;i++)
        {
            float x=.193f+i*.114f+(i/2)*.042f;
            void Bar(int bit,float a,float b,float w,float h)
            {
                var strip=TerminalUI.Panel("Segment",frame,x+a,b,w,h,Off);
                strip.raycastTarget=false;
                segments[i,bit]=strip;
            }
            Bar(0,.014f,.223f,.055f,.044f);
            Bar(1,.070f,.260f,.013f,.208f);
            Bar(2,.070f,.511f,.013f,.208f);
            Bar(3,.014f,.717f,.055f,.044f);
            Bar(4,0,.511f,.013f,.208f);
            Bar(5,0,.260f,.013f,.208f);
            Bar(6,.014f,.470f,.055f,.044f);
            if(i==1||i==3)
            {
                Panel("Separator",x+.113f,.36f,.013f,.048f,Amber);
                Panel("Separator",x+.113f,.58f,.013f,.048f,Amber);
            }
        }
        exam = new GameObject("Canopy task lamp").AddComponent<Light>();
        exam.transform.SetParent(transform,false);
        exam.transform.localPosition=new Vector3(0,.983f,-.76f);
        exam.transform.localRotation=Quaternion.Euler(67,0,0);
        exam.type=LightType.Spot;
        exam.spotAngle=105;
        exam.innerSpotAngle=57;
        exam.range=2.35f*transform.lossyScale.x;
        exam.intensity=0;
    }

    private void Digit(int i,int number)
    {
        int mask=Figures[number];
        int dirty=mask^masks[i];
        for(int k=0;k<7;k++)
            if((dirty & (1<<k))!=0) segments[i,k].color=(mask & (1<<k))!=0?Amber:Off;
        masks[i]=mask;
    }

    private void Update()
    {
        var game=TerminalGameSession.Manager;
        var panel=game && game.Resources ? game.Resources.Breaker : null;
        bool cut=panel!=null && panel.Fault && (panel.Isolated || panel.Circuit==0);
        float supply=DerelictShipEvent.Active?.PowerLevel ?? 1;
        face.enabled=supply>.05f && !(panel!=null && panel.Isolated);
        exam.color=bay.Servicing ? new Color(.72f,.87f,1) : new Color(1,.82f,.59f);
        float target=cut?0:supply*(bay.Servicing?1.25f:.42f);
        exam.intensity=Mathf.MoveTowards(exam.intensity,target,Time.deltaTime*2);
        exam.enabled=exam.intensity>.001f;
        var now=DateTime.UtcNow;
        int stamp=now.Hour*3600+now.Minute*60+now.Second;
        if(stamp==second) return;
        second=stamp;
        Digit(0,now.Hour/10); Digit(1,now.Hour%10);
        Digit(2,now.Minute/10); Digit(3,now.Minute%10);
        Digit(4,now.Second/10); Digit(5,now.Second%10);
    }
}
