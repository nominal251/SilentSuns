using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace SilentSuns.Menu
{
    // One independent CRT feed per physical service panel.
    public abstract class ServiceReadout : MonoBehaviour
    {
        protected RectTransform content;
        private Material glass;
        private RenderTexture feed;
        private Camera source;
        protected static readonly Color Teal = new Color32(133,226,212,255);
        protected static readonly Color Amber = new Color32(255,198,98,255);
        private static int nextFeed;

        protected void BuildTube(string id, Vector3 position, float width, int canvasHeight = 405)
        {
            var face = GameObject.CreatePrimitive(PrimitiveType.Quad);
            face.name=id+" service glass";
            face.GetComponent<Collider>().enabled=false;
            Destroy(face.GetComponent<Collider>());
            face.transform.SetParent(transform,false);
            face.transform.localPosition=position;
            face.transform.localScale=new Vector3(width,width*canvasHeight/1200f,1);
            var screen=face.GetComponent<Renderer>();
            TubeGlass.Fit(screen,interactive:false);
            glass=new Material(TerminalUIAssets.Current.crtMaterial);
            screen.sharedMaterial=glass;
            feed=new RenderTexture(1440,Mathf.RoundToInt(canvasHeight*1.2f),16,RenderTextureFormat.ARGB32){ name=id+" telemetry" };
            feed.Create();
            glass.mainTexture=feed;
            glass.SetFloat("_ShipOverlay",1);
            glass.SetFloat("_GameplayBlend",0);
            glass.SetFloat("_Power",1);
            glass.SetFloat("_SignalLevel",1);
            glass.SetFloat("_Persistence",0);
            glass.SetFloat("_Dormant",0);
            glass.SetFloat("_ContentFit",1);
            glass.SetFloat("_Curvature",0);
            glass.SetFloat("_GlassTile",ShipGlassWear.PatternFor(face.transform));
            glass.SetFloat("_ScanLines",148);
            content=(RectTransform)new GameObject(id+" service feed",typeof(RectTransform),typeof(Canvas)).transform;
            content.gameObject.layer=26;
            content.position=new Vector3(0,0,-24000-30*nextFeed++);
            content.localScale=Vector3.one*.01f;
            content.sizeDelta=new Vector2(1200,canvasHeight);
            var canvas=content.GetComponent<Canvas>();
            canvas.renderMode=RenderMode.WorldSpace;
            source=new GameObject(id+" raster",typeof(Camera)).GetComponent<Camera>();
            source.transform.SetParent(content,false);
            source.transform.position=content.position+Vector3.back*10;
            source.orthographic=true;
            source.orthographicSize=canvasHeight * .005f;
            source.aspect=1200f/canvasHeight;
            source.nearClipPlane=.1f;
            source.farClipPlane=18;
            source.backgroundColor=TerminalUI.Blue;
            source.clearFlags=CameraClearFlags.SolidColor;
            source.cullingMask=1<<26;
            source.allowHDR=false;
            source.depth=-32;
            canvas.worldCamera=source;
            source.targetTexture=feed;
        }

        protected TMP_Text Label(string id,string text,float x,float y,float w,float h,float size,Color color)
        {
            var l=TerminalUI.Text(id,content,text,x,y,w,h,size);
            l.alignment=TextAlignmentOptions.Center;
            l.textWrappingMode=TextWrappingModes.NoWrap;
            l.enableAutoSizing=true;l.fontSizeMin=26;l.fontSizeMax=size;
            l.color=color;
            return l;
        }
        private RectTransform conditionTitle;
        private GameObject check, caution;
        private Vector2 normalMin;

        protected void ConditionHeader(TMP_Text title)
        {
            conditionTitle=title.rectTransform;
            normalMin=conditionTitle.anchorMin;
            // Pixel strokes stay on the CRT so the faceplate and its lamps stay clear.
            check=TerminalUI.Rect("System ready",content,.048f,.074f,.05f,.145f).gameObject;
            caution=TerminalUI.Rect("Needs service",content,.048f,.074f,.05f,.145f).gameObject;
            void Stroke(GameObject icon,float x,float y,float w,float h,float angle,Color ink)
            {
                var bar=TerminalUI.Panel("Stroke",icon.transform,x,y,w,h,ink);
                bar.raycastTarget=false;
                bar.rectTransform.localRotation=Quaternion.Euler(0,0,angle);
            }
            Stroke(check,.07f,.54f,.43f,.16f,-44,Teal);
            Stroke(check,.207f,.385f,.81f,.16f,50,Teal);
            Stroke(caution,.08f,.846f,.84f,.106f,0,Amber);
            Stroke(caution,-.175f,.44f,.94f,.11f,63,Amber);
            Stroke(caution,.235f,.44f,.94f,.11f,-63,Amber);
            Stroke(caution,.44f,.346f,.12f,.248f,0,Amber);
            Stroke(caution,.44f,.657f,.12f,.12f,0,Amber);
            ShowCondition(false);
        }

        protected void ShowCondition(bool fault)
        {
            bool show=GamePreferences.PatternCues;
            check.SetActive(show && !fault);
            caution.SetActive(show && fault);
            conditionTitle.anchorMin=normalMin+(show?new Vector2(.065f,0):Vector2.zero);
        }

        protected void Rule(float y)=>TerminalUI.Panel("Rule",content,.044f,y,.912f,.007f,Teal);

        protected void RefreshGlass()
        {
            var profile=TerminalUIAssets.Current.crtSettings;
            float gain=.6f*GamePreferences.CRTIntensity;
            glass.SetFloat("_ScanStrength",profile.scanlines*gain);
            glass.SetFloat("_Glow",profile.glow*gain);
            glass.SetFloat("_Vignette",profile.vignette*gain);
            glass.SetFloat("_DisplayTime",GamePreferences.ReducedMotion?0:Time.unscaledTime);
            glass.SetFloat("_Power",DerelictShipEvent.PowerInterrupted?0:1);
        }
        protected void OnDisable(){if(content)content.gameObject.SetActive(false);}
        protected void OnEnable(){if(content)content.gameObject.SetActive(true);}
        protected void OnDestroy()
        {
            if(content)Destroy(content.gameObject);
            if(glass)Destroy(glass);
            if(feed){if(source)source.targetTexture=null;feed.Release();Destroy(feed);}
        }
    }
}

