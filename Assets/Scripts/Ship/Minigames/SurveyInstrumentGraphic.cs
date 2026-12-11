using UnityEngine;
using UnityEngine.UI;

// Vector artwork for the world-space instruments. Coordinates below start at the lower left.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class SurveyInstrumentGraphic : MaskableGraphic
{
    protected SurveyInstrumentGraphic() { useLegacyMeshGeneration = false; }
    public override Texture mainTexture => Texture2D.whiteTexture;
    internal enum Motif { Band, Crate, Socket, Key }
    private Motif motif;
    private VertexHelper geometry;
    private Vector2 origin;
    private static readonly Color32 Glass = new(12, 29, 39, 255);
    private static readonly Color32 Steel = new(67, 93, 104, 255);
    private static readonly Color32 Groove = new(22, 38, 47, 255);
    private static readonly Color32 Fine = new(50, 75, 85, 255);

    internal static SurveyInstrumentGraphic Fit(Transform parent, Motif style, float x, float y, float w, float h, Color tint)
    {
        var art = new GameObject(style.ToString(), typeof(RectTransform), typeof(SurveyInstrumentGraphic)).GetComponent<SurveyInstrumentGraphic>();
        SurveyInstrumentPanel.Place(art.rectTransform, parent, x, y, w, h);
        art.motif = style;
        art.color = tint;
        art.raycastTarget = false;
        return art;
    }

    internal void Stretch()
    {
        rectTransform.anchorMin = Vector2.zero;
        rectTransform.anchorMax = Vector2.one;
        rectTransform.offsetMin = rectTransform.offsetMax = Vector2.zero;
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        geometry = vh;
        var r = rectTransform.rect;
        origin = r.min;
        float w = r.width, h = r.height;
        if (w > 1 && h > 1)
        {
            switch (motif)
            {
                case Motif.Band: Band(w,h); break;
                case Motif.Crate: Crate(w,h); break;
                case Motif.Socket: Socket(w,h); break;
                case Motif.Key: Key(w,h); break;
            }
        }
        geometry = null;
    }

    private void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color bottom, Color top)
    {
        int i = geometry.currentVertCount;
        Vector2 uv = new Vector2(.5f, .5f);
        geometry.AddVert(origin + a, bottom, uv);
        geometry.AddVert(origin + b, bottom, uv);
        geometry.AddVert(origin + c, top, uv);
        geometry.AddVert(origin + d, top, uv);
        geometry.AddTriangle(i,i+2,i+1);
        geometry.AddTriangle(i,i+3,i+2);
    }

    private void Rect(float x, float y, float w, float h, Color bottom, Color top)
    {
        Quad(new(x,y),new(x+w,y),new(x+w,y+h),new(x,y+h),bottom,top);
    }

    private void Line(float x, float y, float x2, float y2, float weight, Color ink)
    {
        Vector2 a = new(x,y), b = new(x2,y2);
        Vector2 side = Vector2.Perpendicular((b-a).normalized) * (weight * .5f);
        Quad(a-side,b-side,b+side,a+side,ink,ink);
    }

    private void Band(float w, float h)
    {
        Rect(0, 0, w, h, Glass, Glass);
        float baseline = h * .36f;
        Line(0, baseline, w, baseline, 1, Fine);
        Vector2 previous = new(0, baseline);
        Color fill = Color.Lerp(Glass, color, .26f);
        Color trace = Color.Lerp(color, Color.white, .25f);
        for (int i = 1; i <= 24; i++)
        {
            float t = i / 24f;
            float sample = Mathf.Pow(Mathf.Max(0, Mathf.Sin(t * Mathf.PI)), 2.8f);
            var next = new Vector2(w * t, baseline + (h - baseline - 7) * sample);
            Quad(new(previous.x, baseline), new(next.x, baseline), next, previous, fill, fill);
            Line(previous.x, previous.y, next.x, next.y, 2, trace);
            previous = next;
        }
        Rect(0, 0, w, 2, trace, trace);
    }

    private void Crate(float w, float h)
    {
        Color edge = Color.Lerp(color, Groove, .25f);
        Rect(2, 2, w - 4, h - 4, edge, edge);
        Rect(3, 4, w - 6, h - 7, color, color);
        Line(4, h - 4, w - 4, h - 4, 1.5f, Color.Lerp(color, Color.white, .22f));
    }

    private void Socket(float w, float h)
    {
        Rect(1, 1, w - 2, h - 2, Glass, Glass);
        Line(w * .5f - 3, h * .5f, w * .5f + 3, h * .5f, 1.5f, Fine);
        Line(w * .5f, h * .5f - 3, w * .5f, h * .5f + 3, 1.5f, Fine);
    }

    private void Key(float w, float h)
    {
        // Keep the center clear so the Selectable's hover and press states read across the face.
        Line(1, h - 2, w - 1, h - 2, 2, Steel);
        Rect(1, 1, w - 2, 3, Glass, Glass);
        if (color.a > 0) Rect(9, h * .34f, 6, h * .32f, color, color);
    }
}
