using TMPro;
using UnityEngine;

namespace SilentSuns.Menu
{
    // Rasterize the shared terminal font so the message goes through the monitor's signal damage.
    public sealed class DerelictSignalText : System.IDisposable
    {
        public RenderTexture Texture { get; private set; }

        public DerelictSignalText()
        {
            var font = TerminalUIAssets.Current != null ? TerminalUIAssets.Current.font : null;
            if (font == null) return;
            const int layer = 27;
            var content = new GameObject("Derelict signal text", typeof(RectTransform), typeof(Canvas));
            content.layer = layer;
            var rect = (RectTransform)content.transform;
            rect.position = new Vector3(0, 0, -40000);
            rect.localScale = Vector3.one * .01f;
            rect.sizeDelta = new Vector2(512, 256);
            var canvas = content.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var camera = new GameObject("Derelict signal camera", typeof(Camera)).GetComponent<Camera>();
            camera.enabled = false;
            camera.transform.SetParent(content.transform, false);
            camera.transform.position = rect.position + Vector3.back * 10;
            camera.orthographic = true; camera.orthographicSize = 1.28f; camera.aspect = 2;
            camera.nearClipPlane = .1f; camera.farClipPlane = 20;
            camera.cullingMask = 1 << layer;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Color.black;
            camera.allowHDR = false; camera.allowMSAA = false;
            Texture = new RenderTexture(512, 256, 24, RenderTextureFormat.ARGB32) { name = "Derelict terminal message" };
            Texture.Create(); camera.targetTexture = Texture; canvas.worldCamera = camera;
            string[] words = { "I", "SEE", "YOU" };
            Vector2[] positions = { new Vector2(-100, 66), new Vector2(12, 4), new Vector2(98, -61) };
            for (int i = 0; i < words.Length; i++)
            {
                var text = new GameObject(words[i], typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
                text.gameObject.layer = layer;
                text.transform.SetParent(content.transform, false);
                text.rectTransform.sizeDelta = new Vector2(140, 48);
                text.rectTransform.anchoredPosition = positions[i];
                text.font = font; text.fontSize = 34; text.color = Color.white;
                text.alignment = TextAlignmentOptions.Center;
                text.text = words[i]; text.raycastTarget = false;
                text.ForceMeshUpdate();
            }
            Canvas.ForceUpdateCanvases();
            var previous = RenderTexture.active;
            camera.Render(); RenderTexture.active = previous;
            camera.targetTexture = null;
            Object.Destroy(content);
        }

        public void Dispose()
        {
            if (Texture == null) return;
            Texture.Release(); Object.Destroy(Texture); Texture = null;
        }
    }
}
