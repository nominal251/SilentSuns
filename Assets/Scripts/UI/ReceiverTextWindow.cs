using TMPro;
using UnityEngine;
using UnityEngine.UI;

// A single line of CRT type can travel under the bezel, but must never
// overwrite a neighbouring distance, arrow or instrument.
[DefaultExecutionOrder(100)]
public sealed class ReceiverTextWindow : MonoBehaviour
{
    private const float EndPause = 1.05f;
    private const float Speed = 44f; // pixels per second on the 640 x 480 tube
    private TMP_Text label;
    private RectTransform window;
    private string previousText;
    private float previousWidth, previousSize, travel, started;

    public static RectTransform Fit(TMP_Text label)
    {
        var text = label.rectTransform;
        var holder = new GameObject(label.name, typeof(RectTransform), typeof(RectMask2D));
        holder.layer = label.gameObject.layer;
        var rect = (RectTransform)holder.transform;
        rect.SetParent(text.parent, false);
        rect.SetSiblingIndex(text.GetSiblingIndex());
        rect.anchorMin = text.anchorMin;
        rect.anchorMax = text.anchorMax;
        rect.sizeDelta = text.sizeDelta;
        rect.anchoredPosition = text.anchoredPosition;
        text.SetParent(rect, false);
        text.anchorMin = Vector2.zero;
        text.anchorMax = Vector2.one;
        text.sizeDelta = text.anchoredPosition = Vector2.zero;
        // Menu buttons inherit auto-fit from TerminalTextScale when created.
        label.enableAutoSizing = false;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Overflow;
        var scroll = holder.AddComponent<ReceiverTextWindow>();
        scroll.window = rect;
        scroll.label = label;
        return rect;
    }

    private void OnEnable() => previousText = null;

    private void LateUpdate()
    {
        float width = window.rect.width;
        if (previousText != label.text || previousWidth != width || previousSize != label.fontSize)
        {
            previousText = label.text;
            previousWidth = width;
            previousSize = label.fontSize;
            travel = Mathf.Max(0, Mathf.Ceil(label.preferredWidth) - width);
            label.rectTransform.sizeDelta = Vector2.right * travel;
            label.rectTransform.anchoredPosition = Vector2.right * (travel * .5f);
            started = Time.unscaledTime;
        }
        if (travel <= 0) return;
        // Read from the start, hold on the last character, then reverse in place.
        float leg = EndPause + travel / Speed;
        float elapsed = Mathf.PingPong(Time.unscaledTime - started - EndPause * .5f, leg);
        float offset = Mathf.Clamp((elapsed - EndPause * .5f) * Speed, 0, travel);
        label.rectTransform.anchoredPosition = Vector2.right * (travel * .5f - offset);
    }
}
