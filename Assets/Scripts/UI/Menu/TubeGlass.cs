using UnityEngine;

namespace SilentSuns.Menu
{
    // A replacement for the rectangular plane or quad seated in each CRT bezel.
    [DisallowMultipleComponent]
    public sealed class TubeGlass : MonoBehaviour
    {
        private const int Columns = 24, Rows = 20;
        private Vector3 origin, right, up, rise;
        private Mesh face;
        private MeshCollider contact;
        private Matrix4x4 lastPickTransform;
        public Vector3 Right => transform.TransformVector(right);
        public Vector3 Up => transform.TransformVector(up);

        public static TubeGlass Fit(Renderer screen,bool interactive=true)
        {
            if (screen.TryGetComponent<TubeGlass>(out var glass)) return glass;
            glass = screen.gameObject.AddComponent<TubeGlass>();
            glass.Build(screen.GetComponent<MeshFilter>(),interactive);
            return glass;
        }

        private void Build(MeshFilter filter,bool interactive)
        {
            var source = filter.sharedMesh;
            var uv = source.uv;
            var corners = source.vertices;
            // Preserve the actual UV axes: the survey instruments use XZ planes,
            // while the master computer and archive use XY quads.
            Vector3 Corner(Vector2 target)
            {
                int closest = 0;
                for (int i = 1; i < uv.Length; i++)
                    if ((uv[i] - target).sqrMagnitude < (uv[closest] - target).sqrMagnitude) closest = i;
                return corners[closest];
            }
            origin = Corner(Vector2.zero);
            right = Corner(Vector2.right) - origin;
            up = Corner(Vector2.up) - origin;
            Vector3 normal = source.normals[0];
            Vector3 outward = transform.worldToLocalMatrix.transpose.MultiplyVector(normal).normalized;
            rise = transform.InverseTransformVector(outward * (.065f * Mathf.Min(Right.magnitude, Up.magnitude)));

            int stride = Columns + 1;
            var positions = new Vector3[stride * (Rows + 1)];
            var coords = new Vector2[positions.Length];
            var indices = new int[Rows * Columns * 6];
            bool reverse = Vector3.Dot(Vector3.Cross(right, up), normal) < 0;
            int cursor = 0;
            for (int y = 0; y <= Rows; y++)
            for (int x = 0; x <= Columns; x++)
            {
                int i = y * stride + x;
                coords[i] = new Vector2((float)x / Columns, (float)y / Rows);
                positions[i] = LocalPoint(coords[i]);
                if (x == Columns || y == Rows) continue;
                int b = i + (reverse ? stride : 1);
                int c = i + (reverse ? 1 : stride);
                indices[cursor++] = i; indices[cursor++] = b; indices[cursor++] = c;
                indices[cursor++] = b; indices[cursor++] = i + stride + 1; indices[cursor++] = c;
            }
            face = new Mesh { name = "Convex CRT glass", vertices = positions, uv = coords, triangles = indices };
            face.RecalculateNormals();
            face.RecalculateBounds();
            filter.sharedMesh = face;
            if(!interactive)return;
            if (!TryGetComponent(out contact)) contact = gameObject.AddComponent<MeshCollider>();
            contact.sharedMesh = face;
        }

        private Vector3 LocalPoint(Vector2 uv)
        {
            Vector2 p = uv * 2 - Vector2.one;
            float crown = (1 - p.x * p.x) * (1 - p.y * p.y);
            return origin + right * uv.x + up * uv.y + rise * crown;
        }

        public Vector3 WorldPoint(Vector2 uv) => transform.TransformPoint(LocalPoint(uv));

        public bool TryGetUV(Ray ray, float range, out Vector2 uv)
        {
            if(!contact){uv=default;return false;}
            // Screen input can run while paused or before the next physics step.
            var pose = transform.localToWorldMatrix;
            if (pose != lastPickTransform)
            {
                Physics.SyncTransforms();
                lastPickTransform = pose;
            }
            if (contact.Raycast(ray, out var hit, range))
            {
                uv = hit.textureCoord;
                return true;
            }
            uv = default;
            return false;
        }

        private void OnDestroy()
        {
            if (face) Destroy(face);
        }
    }
}
