using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Key = UnityEngine.UI.Button;

internal static class SurveyInstrumentPanel
{
    internal const float PanelWidth = 900, WorkHeight = 440, AirHeight = 62;

    internal static readonly Color Face = new Color32(32, 48, 100, 255);
    internal static readonly Color Ink = SilentSuns.Menu.TerminalUI.Ink;
    internal static readonly Color Signal = new Color32(117, 204, 182, 255);
    internal static readonly Color Amber = new Color32(246, 190, 114, 255);
    internal static readonly Color Well = new Color32(6, 12, 58, 255);

    // Keep the plate and its station camera in charge of the instrument's size and orientation.
    internal static RectTransform Mount(GameObject plate, Camera view)
    {
        var mesh = plate.GetComponent<MeshFilter>();
        var bounds = mesh.sharedMesh.bounds;
        var width = plate.transform.TransformVector(Vector3.right * bounds.size.x).magnitude;
        var height = plate.transform.TransformVector(Vector3.forward * bounds.size.z).magnitude;
        var panel = new GameObject("Instrument face", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
        panel.layer = plate.layer;
        var rect = (RectTransform)panel.transform;
        var center = plate.transform.TransformPoint(bounds.center);
        rect.SetPositionAndRotation(center - view.transform.forward * width * .009f, view.transform.rotation);
        rect.sizeDelta = new Vector2(PanelWidth, WorkHeight);
        rect.localScale = new Vector3(width / PanelWidth, height / WorkHeight, width / PanelWidth);
        rect.SetParent(plate.transform, true);
        var canvas = panel.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = view;
        var block = new MaterialPropertyBlock();
        var renderer = plate.GetComponent<Renderer>();
        renderer.GetPropertyBlock(block);
        block.SetColor("_BaseColor", Well);
        block.SetColor("_Color", Well);
        renderer.SetPropertyBlock(block);
        if (view.GetComponentInParent<PlayerMovement>() is PlayerMovement pilot)
            panel.AddComponent<SurveyAirReadout>().Bind(rect, pilot, rect.InverseTransformPoint(center).z);
        return rect;
    }

    internal static void Place(RectTransform rect, Transform parent, float x, float y, float w, float h)
    {
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
        rect.localRotation = Quaternion.identity;
        rect.localScale = Vector3.one;
        rect.sizeDelta = new Vector2(w, h);
        rect.anchoredPosition3D = new Vector3(x, y, 0);
    }

    internal static Image Plate(Transform parent, string name, float x, float y, float w, float h, Color color)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        Place(image.rectTransform, parent, x, y, w, h);
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    internal static TMP_Text Label(Transform parent, string value, float x, float y, float w, float h,
        float size, Color color, TextAlignmentOptions align = TextAlignmentOptions.Left)
    {
        var text = new GameObject("Legend", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        Place(text.rectTransform, parent, x, y, w, h);
        var font = SilentSuns.Menu.TerminalUIAssets.Current?.font;
        if (font) text.font = font;
        text.text = value;
        text.fontSize = size;
        text.color = color;
        text.alignment = align;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        return text;
    }

    internal static void Header(RectTransform panel, string title, Color accent, UnityEngine.Events.UnityAction leave)
    {
        Plate(panel, "Title band", 0, 175, 830, 49, SilentSuns.Menu.TerminalUI.Blue);
        Label(panel, title, -116, 175, 570, 47, 34, Ink);
        LeaveKey(panel, 342, 175, leave);
        Plate(panel, "Header rule", 0, 142, 830, 2, accent);
    }

    internal static TMP_Text LeaveKey(RectTransform panel, float x, float y, UnityEngine.Events.UnityAction leave)
    {
        var face = Plate(panel, "Leave instrument", x, y, 140, 40, Face);
        var key = face.gameObject.AddComponent<Key>();
        key.targetGraphic = face;
        var label = StyleKey(key, panel, x, y, 140, 40, "LEAVE", Signal);
        key.onClick.AddListener(leave);
        return label;
    }

    internal static TMP_Text StyleKey(Key key, Transform panel, float x, float y, float w, float h,
        string legend, Color accent)
    {
        Place((RectTransform)key.transform, panel, x, y, w, h);
        var face = key.image;
        face.sprite = null;
        face.type = Image.Type.Simple;
        face.color = Color.white;
        face.raycastTarget = true;
        key.targetGraphic = face;
        key.transition = Selectable.Transition.ColorTint;
        var colors = ColorBlock.defaultColorBlock;
        colors.normalColor = Face;
        colors.highlightedColor = new Color32(55, 79, 154, 255);
        colors.selectedColor = colors.highlightedColor;
        colors.pressedColor = new Color32(18, 31, 40, 255);
        // Apply the current state immediately on mount, then fade subsequent pointer transitions.
        colors.fadeDuration = 0f;
        key.colors = colors;
        colors.fadeDuration = .065f;
        key.colors = colors;
        SurveyInstrumentGraphic.Fit(face.transform, SurveyInstrumentGraphic.Motif.Key, 0, 0, w, h, accent);
        return Label(face.transform, legend, 6, 0, w - 23, h - 4, Mathf.Min(28, h * .64f), Ink, TextAlignmentOptions.Center);
    }
}
