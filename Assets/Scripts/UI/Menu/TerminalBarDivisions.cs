using UnityEngine;
using UnityEngine.UI;

namespace SilentSuns.Menu
{
    // One fixed grid over a continuous fill. Independent thin Images round to different
    // pixel widths when the instrument is projected onto curved glass.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class TerminalBarDivisions : MaskableGraphic
    {
        private int cells;

        public static void Add(Transform track, int count, Color ink)
        {
            var grid = TerminalUI.Rect("Scale marks", track, 0, 0, 1, 1)
                .gameObject.AddComponent<TerminalBarDivisions>();
            grid.raycastTarget = false;
            grid.cells = count;
            grid.color = ink;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = rectTransform.rect;
            if (cells < 2 || rect.width <= 0) return;
            float pitch = rect.width / cells;
            // Feather the edges to distribute each gap across adjacent screen pixels.
            float half = pitch * .10f;
            Color clear = color;
            clear.a = 0;
            void Edge(float x, Color tint)
            {
                mesh.AddVert(new Vector3(x, rect.yMin), tint, Vector2.zero);
                mesh.AddVert(new Vector3(x, rect.yMax), tint, Vector2.zero);
            }
            for (int i = 1; i < cells; i++)
            {
                float x = rect.xMin + i * pitch;
                int start = mesh.currentVertCount;
                Edge(x - half * 1.6f, clear);
                Edge(x - half * .4f, color);
                Edge(x + half * .4f, color);
                Edge(x + half * 1.6f, clear);
                for (int j = start; j < start + 6; j += 2)
                {
                    mesh.AddTriangle(j, j + 1, j + 2);
                    mesh.AddTriangle(j + 1, j + 3, j + 2);
                }
            }
        }
    }
}
