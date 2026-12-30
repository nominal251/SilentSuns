using UnityEngine;
using UnityEngine.UI;

namespace SilentSuns.Menu
{
    // One mesh per symbol. A bar or a mouse silhouette adds no raycast targets.
    [RequireComponent(typeof(CanvasRenderer))]
    public class SettingsGlyph : MaskableGraphic
    {
        public enum Kind { Key, Left, Right, Middle, Pad, Rail }
        internal Kind kind;
        internal float share;
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r=rectTransform.rect;
            float w=r.width,h=r.height;
            if(w<1||h<1)return;
            void Box(float x,float y,float width,float height,Color ink)
            {
                int i=vh.currentVertCount;
                Vector3 p=new Vector3(r.x+x,r.y+y,0);
                vh.AddVert(p,ink,Vector2.zero);
                vh.AddVert(p+Vector3.up*height,ink,Vector2.zero);
                vh.AddVert(p+new Vector3(width,height,0),ink,Vector2.zero);
                vh.AddVert(p+Vector3.right*width,ink,Vector2.zero);
                vh.AddTriangle(i,i+1,i+2);
                vh.AddTriangle(i+2,i+3,i);
            }
            if(kind==Kind.Rail)
            {
                // Fractional edges crawl when the terminal texture is projected onto CRT glass.
                // Use equal pitch and a narrow coverage ramp at both edges of every cell.
                float pitch = w / 20f;
                float gap = Mathf.Min(4f, pitch * .22f);
                float feather = Mathf.Min(1.5f, gap * .5f);
                // Only the unused portion has ticks. One uninterrupted quad reaches the thumb.
                float end = Mathf.Clamp01(share) * w;
                Color ink = new Color32(76,99,175,255);
                for (int i = Mathf.FloorToInt(Mathf.Clamp01(share)*20); i < 20; i++)
                {
                    Color clear = new Color(ink.r,ink.g,ink.b,0);
                    float left = r.x + i * pitch + gap * .5f, right = left + pitch - gap;
                    int first = vh.currentVertCount;
                    void Edge(float x, Color c)
                    {
                        vh.AddVert(new Vector3(x,r.y,0), c, Vector2.zero);
                        vh.AddVert(new Vector3(x,r.yMax,0), c, Vector2.zero);
                    }
                    Edge(left-feather,clear);
                    Edge(left+feather,ink);
                    Edge(right-feather,ink);
                    Edge(right+feather,clear);
                    for (int k = first; k < first+6; k += 2)
                    {
                        vh.AddTriangle(k,k+1,k+2);
                        vh.AddTriangle(k+1,k+3,k+2);
                    }
                }
                if (end > 0) Box(0,0,end,h,color);
                return;
            }
            if(kind==Kind.Key)
            {
                Box(0,0,w,5,color);Box(0,h-3,w,3,color);
                Box(0,0,3,h,color);Box(w-3,0,3,h,color);
                return;
            }
            if(kind==Kind.Pad)
            {
                float radius=Mathf.Min(w,h)*.5f;
                for(int i=0;i<24;i++){
                    float a=i*Mathf.PI/12;
                    var v=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                    vh.AddVert(r.center+v*radius,color,Vector2.zero);
                    vh.AddVert(r.center+v*(radius-3),color,Vector2.zero);
                    int k=2*i,next=(k+2)%48;
                    vh.AddTriangle(k,k+1,next);vh.AddTriangle(next,k+1,next+1);
                }
                return;
            }
            // Share the outline's exact edges so the lit button stays solid under CRT scaling.
            float mx=w*.5f, split=h*.41f;
            const float rim=3, half=19, wheel=5;
            Box(mx-half+rim,0,2*(half-rim),rim,color);
            Box(mx-half+rim,h-rim,2*(half-rim),rim,color);
            Box(mx-half,rim,rim,h-2*rim,color);
            Box(mx+half-rim,rim,rim,h-2*rim,color);
            Box(mx-half+rim,split,2*(half-rim),rim,color);
            float bottom=split+rim, height=h-rim-bottom;
            if(kind==Kind.Middle)
                Box(mx-wheel,bottom,2*wheel,height,color);
            else if(kind==Kind.Left)
            {
                Box(mx-half+rim,bottom,half-wheel,height,color);
                Box(mx+wheel-rim,bottom,rim,height,color);
            }
            else
            {
                Box(mx-wheel,bottom,rim,height,color);
                Box(mx+wheel-rim,bottom,half-wheel,height,color);
            }
        }
    }
}
