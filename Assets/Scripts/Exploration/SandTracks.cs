using UnityEngine;

// One bounded set of ground-conforming impressions per terrain. No objects per step.
public sealed class SandTracks : MonoBehaviour
{
    private const int Capacity = 96, Grid = 5, Count = Grid * Grid;
    private readonly Vector3[] points = new Vector3[Capacity * Count];
    private readonly Vector4[] marks = new Vector4[Capacity * Count];
    private readonly Vector3[] patch = new Vector3[Count];
    private Mesh mesh;
    private Material material;
    private int cursor;
    private bool dirty;
    private float lastStamp;
    private MeshRenderer surface;

    private void Awake()
    {
        var child = new GameObject("Sand impressions");
        child.transform.SetParent(transform, false);
        mesh = new Mesh { name = "Sand impressions" };
        mesh.MarkDynamic();
        mesh.vertices = points;
        var triangles = new int[6*(Grid-1)*(Grid-1)*Capacity];
        int k = 0;
        for (int n = 0; n < Capacity; n++)
        for (int j = 0; j < Grid-1; j++)
        for (int i = 0; i < Grid-1; i++)
        {
            int a = n*Count + j*Grid + i;
            triangles[k++] = a; triangles[k++] = a+Grid; triangles[k++] = a+1;
            triangles[k++] = a+1; triangles[k++] = a+Grid; triangles[k++] = a+Grid+1;
        }
        mesh.triangles = triangles;
        child.AddComponent<MeshFilter>().sharedMesh = mesh;
        surface = child.AddComponent<MeshRenderer>();
        surface.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        surface.sharedMaterial = material = new Material(Resources.Load<Shader>("SurfaceFX/Tracks"));
    }

    internal static void Stamp(RaycastHit ground, Vector3 heading, int foot)
    {
        if (ground.collider is not TerrainCollider terrain || terrain.gameObject.scene.name != PlayerSurfaceAudio.SpringsScene ||
            ground.normal.y < .65f || Lander.Shelters(ground.point + Vector3.up) ||
            SuitAirGauge.Shelters(ground.point + Vector3.up)) return;
        if (!terrain.TryGetComponent<SandTracks>(out var tracks))
            tracks = terrain.gameObject.AddComponent<SandTracks>();
        tracks.Impress(terrain, ground.point, heading, foot);
    }

    private void Impress(TerrainCollider terrain, Vector3 center, Vector3 heading, int foot)
    {
        Vector3 forward = Vector3.ProjectOnPlane(heading, Vector3.up).normalized;
        if (forward.sqrMagnitude < .9f) return;
        Vector3 across = Vector3.Cross(Vector3.up, forward);
        bool skid = foot == 0;
        for (int i = 0; i < Count; i++)
        {
            float x = i % Grid * .5f - 1, y = i / Grid * .5f - 1;
            Vector3 sample = center + across * (x * (skid ? .56f : .13f)) + forward * (y * (skid ? .46f : .239f));
            if (!terrain.Raycast(new Ray(sample + Vector3.up, Vector3.down), out var hit, 2f)) return;
            patch[i] = transform.InverseTransformPoint(hit.point + Vector3.up * .009f);
        }
        int start = cursor * Count;
        lastStamp = Time.time;
        for (int i = 0; i < Count; i++)
        {
            points[start+i] = patch[i];
            marks[start+i] = new Vector4(i % Grid * .5f - 1, i / Grid * .5f - 1, lastStamp, foot);
        }
        cursor = (cursor + 1) % Capacity;
        dirty = enabled = true;
    }

    private void LateUpdate()
    {
        if (Time.time - lastStamp > 13f) { surface.enabled = enabled = false; return; }
        if (!dirty) return;
        mesh.SetVertices(points);
        mesh.SetUVs(0, marks);
        mesh.RecalculateBounds();
        surface.enabled = true;
        dirty = false;
    }

    private void OnDestroy()
    {
        if (mesh) Destroy(mesh);
        if (material) Destroy(material);
    }
}
