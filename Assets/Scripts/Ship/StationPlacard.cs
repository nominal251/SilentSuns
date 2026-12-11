using TMPro;
using UnityEngine;
using SilentSuns.Menu;

// Small world-space readout beside a control. It inherits position, not the control's scale.
public sealed class StationPlacard : MonoBehaviour
{
    private Transform mount;
    private TMP_Text legend;
    private Vector3 offset;
    private Camera view;
    private const float Range = 3.2f;

    public static StationPlacard Install(Transform mount, float rise)
    {
        var panel = new GameObject("Local instruction",typeof(RectTransform),typeof(Canvas)).AddComponent<StationPlacard>();
        panel.transform.SetParent(mount,false);
        // Keep the typography at a physical size even on non-uniformly scaled imported meshes.
        panel.transform.SetParent(null,true);
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(panel.gameObject,mount.gameObject.scene);
        panel.mount=mount;
        panel.offset=Vector3.up*rise;
        var canvas=panel.GetComponent<Canvas>();
        canvas.renderMode=RenderMode.WorldSpace;
        var rect=(RectTransform)panel.transform;
        rect.sizeDelta=new Vector2(360,72);
        rect.localScale=Vector3.one*.00105f;
        TerminalUI.Panel("Bezel",rect,0,0,1,1,new Color32(11,26,34,255));
        TerminalUI.Panel("Pilot strip",rect,0,0,.016f,1,new Color32(121,202,178,255));
        panel.legend=TerminalUI.Text("Action",rect,"",.055f,.045f,.91f,.91f,22);
        panel.legend.enableAutoSizing=true;
        panel.legend.fontSizeMin=17;
        panel.legend.fontSizeMax=23;
        return panel;
    }

    public void Show(string text) { if(legend.text!=text) legend.text=text; }
    private void LateUpdate()
    {
        if (!mount) { Destroy(gameObject); return; }
        if (!view || !view.isActiveAndEnabled) view=Camera.main;
        transform.position=mount.position+offset;
        GetComponent<Canvas>().enabled=mount.gameObject.activeInHierarchy && view && legend.text.Length>0 && (view.transform.position-transform.position).sqrMagnitude<Range*Range;
        if(view) transform.rotation=view.transform.rotation;
    }
}