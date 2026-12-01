using System.Text;
using TMPro;
using UnityEngine;

namespace SilentSuns.Menu
{
    public sealed class MasterComputerCorruptionText : MonoBehaviour
    {
        private TMP_Text field, caption;
        private TMP_Text[] symbols, inscriptions;
        private int lastMessageFrame = -1;
        private readonly int seed = System.Guid.NewGuid().GetHashCode();
        private Vector2 originMin, originMax;
        private int lastFrame = -1;
        private const int Columns = 78, Rows = 24;
        private const string Bytes = "AEFKMNRTXZaeikmnrstxz0136789/\\|{}[]+=:*#~";

        private static TMP_Text Lettering(Transform parent, string name, float size, bool alien)
        {
            var text = TerminalUI.Text(name, parent, "", 0, 0, 1, 1, size);
            Destroy(text.GetComponent<TerminalTextScale>());
            if (alien)
            {
                var font = Resources.Load<TMP_FontAsset>("CorruptionAlienFont");
                if (font != null) text.font = font;
            }
            text.enableAutoSizing = false;
            text.richText = false;
            text.fontSize = size;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            return text;
        }

        public static MasterComputerCorruptionText Create(Transform parent)
        {
            var root = TerminalUI.Rect("Archive intrusion", parent, .04f, .30f, .92f, .62f);
            var result = root.gameObject.AddComponent<MasterComputerCorruptionText>();
            result.field = Lettering(root, "Intrusion character field", 18, false);
            result.symbols = new TMP_Text[8];
            result.inscriptions = new TMP_Text[8];
            for (int i = 0; i < result.symbols.Length; i++)
            {
                result.inscriptions[i] = Lettering(root, "Signal echo " + i, 28, true);
                result.symbols[i] = Lettering(root, "Intrusion symbol group " + i, 28, true);
            }
            result.caption = Lettering(root, "Signal status", 18, false);
            result.caption.text = "INPUT DISCONNECTED  /  SIGNAL STILL PRESENT";
            root.gameObject.SetActive(false);
            return result;
        }

        private static void Place(RectTransform rect, Vector2 point, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = point;
            rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = Vector2.zero;
        }

        public void AttachToScreen(Transform screen)
        {
            Canvas.ForceUpdateCanvases();
            var bounds = ((RectTransform)screen).rect;
            var corners = new Vector3[4];
            var rect = (RectTransform)transform;
            rect.GetWorldCorners(corners);
            Vector3 lower = screen.InverseTransformPoint(corners[0]), upper = screen.InverseTransformPoint(corners[2]);
            originMin = new Vector2((lower.x - bounds.xMin) / bounds.width, (lower.y - bounds.yMin) / bounds.height);
            originMax = new Vector2((upper.x - bounds.xMin) / bounds.width, (upper.y - bounds.yMin) / bounds.height);
            rect.SetParent(screen, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            Vector2 extent = originMax - originMin;
            for (int i = 0; i < symbols.Length; i++)
            {
                Vector2 point = new Vector2((originMin.x + originMax.x) * .5f,
                    originMax.y - extent.y * (.08f + i * .105f));
                Vector2 lineSize = new Vector2(bounds.width * extent.x, 36);
                Place(symbols[i].rectTransform, point, lineSize);
                Place(inscriptions[i].rectTransform, point, lineSize);
                inscriptions[i].rectTransform.anchoredPosition = new Vector2(7, -4);
            }
            Place(caption.rectTransform, new Vector2((originMin.x + originMax.x) * .5f,
                originMin.y + extent.y * .035f), new Vector2(bounds.width * extent.x, 26));
        }

        private static float Hash(int value)
        {
            uint n = unchecked((uint)value * 747796405u + 2891336453u);
            n = (n ^ (n >> 16)) * 2246822519u;
            return (n & 65535) / 65535f;
        }

        public void Render(float age, float signal, float cursor, bool reducedMotion, bool finalMessage = false)
        {
            float time = reducedMotion ? 0 : age;
            int frame = Mathf.FloorToInt(time * 2);
            if (frame != lastFrame)
            {
                var buffer = new StringBuilder((Columns + 1) * Rows);
                for (int y = 0; y < Rows; y++)
                {
                    for (int x = 0; x < Columns; x++)
                    {
                        int key = seed + x * 397 + y * 739 + frame * 103;
                        buffer.Append(Hash(x * 197 + y * 31) < .58f ? ' ' : Bytes[(int)(Hash(key) * (Bytes.Length - 1))]);
                    }
                    if (y < Rows - 1) buffer.Append('\n');
                }
                field.text = buffer.ToString();
                lastFrame = frame;
            }
            field.ForceMeshUpdate();
            var rect = field.rectTransform.rect;
            var info = field.textInfo;
            Vector2 size = originMax - originMin;
            float w = rect.width * size.x / Columns, h = rect.height * size.y / Rows;
            for (int c = 0; c < info.characterCount; c++)
            {
                var ch = info.characterInfo[c];
                if (!ch.isVisible) continue;
                int x = ch.index % (Columns + 1), y = ch.index / (Columns + 1);
                var mesh = info.meshInfo[ch.materialReferenceIndex];
                int first = ch.vertexIndex;
                Vector3 center = (mesh.vertices[first] + mesh.vertices[first + 2]) * .5f;
                float sx = w / Mathf.Max(.01f, mesh.vertices[first + 2].x - mesh.vertices[first].x);
                float sy = h / Mathf.Max(.01f, mesh.vertices[first + 2].y - mesh.vertices[first].y);
                Vector3 target = new Vector3(rect.xMin + originMin.x * rect.width + (x + .5f) * w,
                    rect.yMin + originMax.y * rect.height - (y + .5f) * h, 0);
                for (int v = 0; v < 4; v++)
                {
                    var offset = mesh.vertices[first + v] - center;
                    mesh.vertices[first + v] = new Vector3(offset.x * sx, offset.y * sy, 0) + target;
                    mesh.colors32[first + v] = new Color(.5f, .5f, .5f, .055f);
                }
            }
            field.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices | TMP_VertexDataUpdateFlags.Colors32);
            // The same broken packet persists while individual fragments fail to decode.
            int messageFrame = Mathf.FloorToInt(time * 3);
            bool rewrite = messageFrame != lastMessageFrame;
            float strength = reducedMotion ? 0 : signal;
            for (int i = 0; i < symbols.Length; i++)
            {
                if (rewrite)
                {
                    var text = new StringBuilder();
                    int damagedBlock = (messageFrame + i * 3) % 3;
                    for (int block = 0; block < 3; block++)
                    {
                        for (int c = 0; c < 5; c++)
                        {
                            int key = seed + c * 719 + (i % 3) * 113;
                            if (block == damagedBlock && c == (messageFrame + i) % 5)
                                key += messageFrame * 197;
                            bool gap = block == (i + 1) % 3 && c > 2;
                            text.Append(gap ? ' ' : (char)('A' + Mathf.Min(25, (int)(Hash(key) * 26))));
                        }
                        text.Append("  ");
                    }
                    symbols[i].text = text.ToString();
                    inscriptions[i].text = text.ToString();
                }
                symbols[i].enabled = inscriptions[i].enabled = !(finalMessage && i == 3);
                float ink = (i % 3 == 1 ? .80f : .58f) + strength * .09f;
                symbols[i].color = new Color(ink, ink, ink, .94f);
                inscriptions[i].color = new Color(.64f, .64f, .64f, .08f + strength * .18f);
                symbols[i].ForceMeshUpdate();
                var glyphs = symbols[i].textInfo;
                for (int c = 0; c < glyphs.characterCount; c++)
                {
                    var glyph = glyphs.characterInfo[c];
                    if (!glyph.isVisible) continue;
                    var mesh = glyphs.meshInfo[glyph.materialReferenceIndex];
                    float tear = Mathf.Sin(cursor * 13 + i * 2.7f) * strength * 5;
                    if ((c / 7 + i) % 3 != 0) tear = 0;
                    for (int v = 0; v < 4; v++) mesh.vertices[glyph.vertexIndex + v].x += tear;
                }
                symbols[i].UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices);
            }
            lastMessageFrame = messageFrame;
            caption.color = new Color(.65f, .65f, .65f, .65f);
        }
    }
}
