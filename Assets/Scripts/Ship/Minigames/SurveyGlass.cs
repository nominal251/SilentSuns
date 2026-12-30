using UnityEngine;
using SilentSuns.Menu;

// A separate lens lets the existing world-space controls keep their hit areas.
// It adds no capture cameras, render textures or physics surfaces.
public sealed class SurveyGlass : MonoBehaviour
{
    Canvas panel;
    MeshRenderer lens;
    Material coating;

    public static void Fit(RectTransform display,Vector2 size,float centerY,float pattern,bool colorTest=false)
    {
        if(display.TryGetComponent<SurveyGlass>(out _))return;
        var glass=display.gameObject.AddComponent<SurveyGlass>();
        glass.panel=display.GetComponent<Canvas>();
        var quad=GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name="Instrument glass";
        quad.layer=2;
        var shape=quad.GetComponent<Collider>();
        shape.enabled=false;
        Destroy(shape);
        quad.transform.SetParent(display,false);
        quad.transform.localPosition=new Vector3(0,centerY,-1.5f);
        quad.transform.localScale=new Vector3(size.x,size.y,1);
        glass.lens=quad.GetComponent<MeshRenderer>();
        glass.lens.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        glass.lens.receiveShadows=false;
        glass.lens.sortingOrder=glass.panel.sortingOrder+1;
        TubeGlass.Fit(glass.lens,false);
        glass.coating=new Material(Resources.Load<Shader>("SurveyGlass"));
        glass.coating.SetTexture("_GlassWear",TerminalUIAssets.Current.crtMaterial.GetTexture("_GlassWear"));
        glass.coating.SetFloat("_GlassTile",pattern);
        glass.coating.SetFloat("_Lines",size.y<350 && size.x>600?88:108);
        glass.coating.SetFloat("_ColorTest",colorTest?1:0);
        glass.lens.sharedMaterial=glass.coating;
        glass.lens.enabled=glass.panel.enabled;
    }

    void LateUpdate()
    {
        if(lens && lens.enabled!=panel.enabled) lens.enabled=panel.enabled;
    }
    void OnDestroy()
    {
        if(coating)Destroy(coating);
    }
}
