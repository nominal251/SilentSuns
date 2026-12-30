using UnityEngine;
using UnityEngine.UI;

// Vector artwork for the world-space instruments. Coordinates below start at the lower left.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class SurveyInstrumentGraphic : MaskableGraphic
{
    protected SurveyInstrumentGraphic() { useLegacyMeshGeneration = false; }
    public override Texture mainTexture => Texture2D.whiteTexture;
    internal enum Motif { Band, SpecimenTag, Socket, Key, AirMeter }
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
                case Motif.AirMeter: AirMeter(w,h); break;
                case Motif.Band: Band(w,h); break;
                case Motif.SpecimenTag: SpecimenTag(w,h); break;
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

    private float supply;
    private int reserve;
    private bool alert;

    internal void SetAir(float fraction, int returnAt, bool low, Color tint)
    {
        if (Mathf.Approximately(supply, fraction) && reserve == returnAt && alert == low && color == tint) return;
        supply = fraction;
        reserve = returnAt;
        alert = low;
        color = tint;
        SetVerticesDirty();
    }

    // A continuous fill under a fixed scale avoids uneven segment spacing on
    // the world-space canvas. The wedge follows the receiver's return mark.
    private void AirMeter(float w, float h)
    {
        var ink = SurveyInstrumentPanel.Ink;
        float y = h * .5f;
        Rect(0, h - 2, w, 2, Steel, Steel);

        // Stencilled bottle and valve, the suit supply rather than a gas sample.
        Rect(6, y + 13, 12, 4, ink, ink);
        Rect(10, y + 9, 4, 4, ink, ink);
        Rect(5, y + 7, 14, 3, ink, ink);
        Rect(2, y - 15, 20, 22, ink, ink);
        Rect(5, y - 12, 14, 19, Glass, Glass);
        Rect(7, y - 10, 10, 15 * supply, color, color);

        const float left = 244, width = 282;
        Rect(left, y - 5, width, 13, Fine, Fine);
        Rect(left, y - 5, width * supply, 13, Color.Lerp(color, Glass, .16f), color);
        for (int i = 0; i <= 20; i++)
        {
            float height = i % 5 == 0 ? 8 : 4;
            Color tick = i % 5 == 0 ? ink : Steel;
            Rect(left + i * (width - 2) / 20, y - 8 - height, 2, height, tick, tick);
        }
        if (reserve > 0 && reserve <= 100)
        {
            float x = left + width * reserve * .01f;
            var amber = SurveyInstrumentPanel.Amber;
            Quad(new(x - 1, y + 7), new(x + 1, y + 7), new(x + 9, y + 18), new(x - 9, y + 18), amber, amber);
            Rect(x - 1.5f, y - 6, 3, 15, Glass, Glass);
        }

        if (alert)
        {
            // The warning is identifiable without colour or a flashing lamp.
            const float x = 561;
            Quad(new(x - 17, y - 14), new(x + 17, y - 14), new(x + 2, y + 15), new(x - 2, y + 15), color, color);
            Rect(x - 2, y - 4, 4, 12, Glass, Glass);
            Rect(x - 2, y - 10, 4, 4, Glass, Glass);
        }
    }

    private void SpecimenTag(float w, float h)
    {
        float cut = w * .21f;
        Rect(0, cut, w, h - 2 * cut, color, color);
        Quad(new(cut, 0), new(w - cut, 0), new(w, cut), new(0, cut), color, color);
        Quad(new(0, h - cut), new(w, h - cut), new(w - cut, h), new(cut, h), color, color);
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
