using UnityEngine;

// Each paint strip is projected onto the same terrain as the drill feet.
// No solid geometry, triggers or separate positions for the map to keep in sync.
public sealed class DrillSiteMarkers : MonoBehaviour
{
    private Material material;
    private TerrainCollider terrain;

    public static void Mark(Collider zone, TerrainCollider ground, Color? stripe = null)
    {
        var markers = zone.gameObject.AddComponent<DrillSiteMarkers>();
        markers.terrain = ground;
        markers.Build(zone.bounds, stripe ?? new Color32(255, 185, 37, 255));
    }

    private Vector3 Floor(Vector3 point)
    {
        var cast = new Ray(point + Vector3.up * 4, Vector3.down);
        return terrain.Raycast(cast, out var hit, 10) ? hit.point : point;
    }

    private void Build(Bounds bounds, Color stripe)
    {
        material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        Color dark = new Color32(37, 34, 29, 255);
        Color white = new Color32(245, 235, 196, 255);
        for (int i = 0; i < 4; i++)
        {
            var side = Quaternion.Euler(0, 90*i, 0);
            var a = bounds.center + Vector3.Scale(bounds.extents, side * new Vector3(-1, 0, 1));
            var b = bounds.center + Vector3.Scale(bounds.extents, side * new Vector3(1, 0, 1));
            var foot = Floor(a);
            Block(foot + Vector3.up*.8f, new Vector3(.105f,1.67f,.105f), dark);
            Block(foot + Vector3.up*1.19f, new Vector3(.11f,.46f,.11f), stripe);
            Block(foot + Vector3.up*1.49f, new Vector3(.11f,.08f,.11f), white);
            Block(foot + Vector3.up*1.68f, new Vector3(.15f,.11f,.15f), stripe);
            const int count = 16;
            for (int j = 0; j < count; j++)
            {
                if (j % 2 == 1 && j != count - 1) continue;
                Vector3 from = Floor(Vector3.Lerp(a,b,j/(float)count));
                Vector3 to = Floor(Vector3.Lerp(a,b,(j+1)/(float)count));
                var paint = Block((from+to)*.5f + Vector3.up*.018f,
                    new Vector3(.09f, .012f, Vector3.Distance(from,to)),
                    stripe);
                paint.rotation = Quaternion.LookRotation(to-from);
            }
        }
    }

    private Transform Block(Vector3 point, Vector3 size, Color color)
    {
        var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var col = part.GetComponent<Collider>();
        col.enabled = false;
        Destroy(col);
        part.name = "Survey marking";
        part.transform.position = point;
        part.transform.localScale = size;
        part.transform.SetParent(transform, true);
        var renderer = part.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        var properties = new MaterialPropertyBlock();
        properties.SetColor("_BaseColor", color);
        renderer.SetPropertyBlock(properties);
        return part.transform;
    }

    private void OnDestroy()
    {
        if (material) Destroy(material);
    }
}
