using UnityEngine;
using UnityEngine.UI;

// Phosphor markings share a small texture with the plotted returns on each instrument.
[RequireComponent(typeof(RawImage))]
public sealed class SurveyScopeTrace : MonoBehaviour
{
    private const int Width = 360;
    private Color32[] pixels;
    private Texture2D plate;
    private PlanetManager planets;
    private NavScreen nav;
    private bool finder;
    private static readonly Color32 Etch = new Color32(111, 145, 207, 255);
    private static readonly Color32 Signal = new Color32(193, 214, 255, 255);

    public void ConfigureFinder(PlanetManager manager, NavScreen navigation)
    {
        planets = manager;
        nav = navigation;
        finder = true;
    }

    private void Start()
    {
        int height = finder ? 360 : 92;
        plate = new Texture2D(Width, height, TextureFormat.RGBA32, false)
        {
            name = finder ? "Finder plate" : "Receiver timebase",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        pixels = new Color32[Width * height];
        var image = GetComponent<RawImage>();
        image.raycastTarget = false;
        image.texture = plate;
        DrawEtching();
        background = (Color32[])pixels.Clone();
        RefreshReturns();
    }

    private Color32[] background;
    private Vector2[] lastReturns = new Vector2[0];
    private bool initialized;

    public void RefreshReturns()
    {
        if (!plate || background == null) return;
        int count = planets && finder ? planets.planets.Count : 0;
        bool changed = !initialized || lastReturns.Length != count;
        if (lastReturns.Length != count) lastReturns = new Vector2[count];
        var missing = new Vector2(-1000, -1000);
        for (int i = 0; i < count; i++)
        {
            var p = planets.planets[i];
            var at = missing;
            if (p && p.gameObject.activeInHierarchy && nav && nav.shipPos)
            {
                Vector2 offset = (Vector2)(p.transform.position - nav.shipPos.position) * 16f;
                if (offset.magnitude <= 151)
                    at = new Vector2(180 + Mathf.RoundToInt(offset.x), 180 + Mathf.RoundToInt(offset.y));
            }
            if (lastReturns[i] != at) changed = true;
            lastReturns[i] = at;
        }
        if (!changed) return;
        initialized = true;
        System.Array.Copy(background, pixels, pixels.Length);
        foreach (var at in lastReturns)
        {
            if (at == missing) continue;
            int x = (int)at.x, y = (int)at.y;
            Line(x - 5, y, x, y + 5, Signal); Line(x, y + 5, x + 5, y, Signal);
            Line(x + 5, y, x, y - 5, Signal); Line(x, y - 5, x - 5, y, Signal);
        }
        plate.SetPixels32(pixels);
        plate.Apply(false);
    }

    public Planet Carrier;
    private void Update(){
       if(finder || !plate || !Carrier)return;
       System.Array.Copy(background,pixels,pixels.Length);
       int prev=50;
       for(int x=4;x<342;x++){
           int y=50+Mathf.RoundToInt(Mathf.Min(33,16*Carrier.sineMag)*Mathf.Sin((x-4)*Carrier.sineFreq/34+Carrier.sineOffset-2*Time.time));
           if(x>4) Line(x-1,prev,x,y,new Color32(245,205,122,255));prev=y;
       }
       plate.SetPixels32(pixels);plate.Apply(false);
    }
    private void DrawEtching()
    {
        if (!finder)
        {
            for (int i = 0; i <= 24; i++)
            {
                int x = 4 + i * 14;
                Line(x, 8, x, i % 4 == 0 ? 22 : 14, Etch);
            }
            Line(4, 8, 341, 8, Etch);
            Line(4,50,341,50,new Color32(51,79,126,255));
            return;
        }

        int lastX = 340, lastY = 180;
        for (int i = 1; i <= 96; i++)
        {
            float angle = i * 2 * Mathf.PI / 96;
            float dx = Mathf.Cos(angle), dy = Mathf.Sin(angle);
            int x = 180 + Mathf.RoundToInt(dx * 160), y = 180 + Mathf.RoundToInt(dy * 160);
            Line(lastX, lastY, x, y, Etch);
            if (i % 6 == 0)
            {
                int inner = i % 24 == 0 ? 137 : 150;
                Line(x, y, 180 + Mathf.RoundToInt(dx * inner), 180 + Mathf.RoundToInt(dy * inner), Etch);
            }
            lastX = x; lastY = y;
        }
        Line(155,180,171,180,Signal); Line(189,180,205,180,Signal);
        Line(180,155,180,171,Signal); Line(180,189,180,205,Signal);
    }

    private void Line(int x1, int y1, int x2, int y2, Color32 ink)
    {
        int steps = Mathf.Max(1, Mathf.Max(Mathf.Abs(x1 - x2), Mathf.Abs(y1 - y2)));
        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;
            int x = Mathf.RoundToInt(Mathf.Lerp(x1, x2, t));
            int y = Mathf.RoundToInt(Mathf.Lerp(y1, y2, t));
            for (int j = -1; j <= 1; j++)
                for (int k = -1; k <= 1; k++)
                    pixels[(y + j) * Width + x + k] = ink;
        }
    }

    private void OnDestroy()
    {
        if (plate) Destroy(plate);
    }
}
