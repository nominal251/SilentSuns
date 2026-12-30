using System;
using SilentSuns.Menu;
using UnityEngine;
using UnityEngine.Rendering;

public sealed class FlightVisor : MonoBehaviour
{
    private Transform rim;
    private Bounds rimBounds;
    private Material[] finishes;
    private Vector2 lastSize;
    private Light[] lights = Array.Empty<Light>();
    private float refreshLights;
    private Vector3 keyWorld, fillWorld;
    private Color keyColor, fillColor;
    private float resampleAt;
    private Canvas print;
    private VitalsMeter meter;
    private int previousOrder;
    private bool foregroundActive;

    private void Awake()
    {
        print = GetComponent<Canvas>();
        print.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1;
        meter = GetComponentInChildren<VitalsMeter>(true);
        previousOrder = print.sortingOrder;
        var model = Resources.Load<GameObject>("FlightVisor");
        var shader = Resources.Load<Shader>("HelmetInterior");
        if (!model || !shader) return;
        rim = Instantiate(model, transform, false).transform;
        finishes = new[] {
            Finish(shader, new Color32(143,170,183,2)), Finish(shader, new Color32(31,35,39,255)),
            Finish(shader, new Color32(74,79,84,255)), Finish(shader, new Color32(115,115,110,255)),
            Finish(shader, new Color32(48,54,58,255)), Finish(shader, new Color32(94,99,99,255)),
            Finish(shader, new Color32(20,24,29,255)), Finish(shader, new Color32(28,34,46,255))
        };
        // The two seal sections use the same contour in visor-local X/Y.
        // The exported pane has a radius of .950 and overlaps the .938 inner edge.
        var pane = rim.Find("Visor lens").GetComponent<MeshFilter>();
        Bounds lens = Measure(pane, rim);
        const float cut = .9455f / .950f;
        var normalizeAperture = Matrix4x4.Scale(new Vector3(
            1f / (lens.extents.x * cut), 1f / (lens.extents.y * cut), 1f)) *
            Matrix4x4.Translate(-lens.center);
        bool first = true;
        foreach (var mesh in rim.GetComponentsInChildren<MeshFilter>())
        {
            // The player view fits the CRT and its seat to the safe area. The
            // FBX also contains their physical counterparts for exterior views.
            if (mesh.name.StartsWith("Chin - ", StringComparison.Ordinal))
            {
                mesh.gameObject.SetActive(false);
                continue;
            }
            if (mesh.name != "Helmet return")
            {
                var bounds = Measure(mesh, rim);
                if (first) { rimBounds = bounds; first = false; }
                else rimBounds.Encapsulate(bounds);
            }
            var renderer = mesh.GetComponent<MeshRenderer>();
            int finish = FinishIndex(mesh.name);
            if (finish == 1 || finish == 2)
            {
                finishes[finish].EnableKeyword("VISOR_RIM");
                finishes[finish].SetMatrix("_MeshToAperture", normalizeAperture *
                    rim.worldToLocalMatrix * mesh.transform.localToWorldMatrix);
            }
            renderer.sharedMaterial = finishes[finish];
            renderer.sortingOrder = mesh.name == "Helmet return" ? -15 :
                finish == 0 ? -16 : finish == 3 ? -10 : finish == 2 ? -11 : -12;
            renderer.sortingOrder += 30030;
            mesh.gameObject.layer = gameObject.layer;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }
        finishes[0].EnableKeyword("VISOR_GLASS");
        finishes[4].EnableKeyword("VISOR_SKIRT");
        foreach (var index in new[] {1, 2, 3, 4})
            finishes[index].SetFloat("_EdgeShade", index == 2 ? .52f : .84f);
    }

    private static int FinishIndex(string part)
    {
        if (part == "Visor lens") return 0;
        if (part == "Helmet return") return 4;
        if (part == "Pressure gasket") return 1;
        if (part == "Inner compression lip") return 2;
        return 3;
    }

    private static Material Finish(Shader shader, Color32 color) => new Material(shader) { color = color };

    private static Bounds Measure(MeshFilter filter, Transform root)
    {
        var box = filter.sharedMesh.bounds;
        var bounds = new Bounds(root.InverseTransformPoint(filter.transform.TransformPoint(box.center)),Vector3.zero);
        for (int i=0;i<8;i++)
        {
            var signs = new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1);
            var p = box.center + Vector3.Scale(signs,box.extents);
            bounds.Encapsulate(root.InverseTransformPoint(filter.transform.TransformPoint(p)));
        }
        return bounds;
    }

    public void Fit(Vector2 size)
    {
        if (!rim || lastSize == size || rimBounds.size.x <= 0) return;
        lastSize = size;
        var scale = new Vector3(size.x * 1.055f / rimBounds.size.x,
            size.y * 1.055f / rimBounds.size.y, size.y * .10f / rimBounds.size.y);
        rim.localScale = scale;
        rim.localPosition = new Vector3(size.x*.5f,size.y*.5f,4f) - Vector3.Scale(rimBounds.center,scale);
    }

    private float runoffTime, lastSplash, splashSeed;

    public void SetExposure(float wetness, float residue, float impact, bool spraying, float mist, float cracks)
    {
        if (finishes == null) return;
        if (residue <= 0 || (spraying && runoffTime - lastSplash > 1.8f))
            runoffTime = lastSplash = 0;
        if (residue > 0)
        {
            if (runoffTime == 0) splashSeed = Mathf.Repeat(Time.time * 1.71f, 37f);
            runoffTime += Time.deltaTime;
            if (spraying) lastSplash = runoffTime;
        }
        finishes[0].SetVector("_Runoff", new Vector4(runoffTime, lastSplash,
            GamePreferences.ReducedMotion ? 0 : 1, splashSeed));
        finishes[0].SetVector("_ExposureFX", new Vector4(wetness, residue, impact, mist));
        finishes[0].SetFloat("_Fracture", cracks);
    }

    public void SetBoot(float progress)
    {
        if (finishes != null) finishes[0].SetFloat("_Boot",progress);
    }

    public void LightLens(Camera camera)
    {
        if (finishes == null) return;
        if (Time.unscaledTime >= resampleAt)
        {
            SampleIncomingLight(camera);
            resampleAt = Time.unscaledTime + .08f;
        }
        Vector3 key = camera.transform.InverseTransformDirection(keyWorld);
        Vector3 fill = camera.transform.InverseTransformDirection(fillWorld);
        Color ambient = RenderSettings.ambientLight * Mathf.Clamp(RenderSettings.ambientIntensity,0,2);
        foreach (var finish in finishes)
        {
            finish.SetVector("_LightBearing",key);
            finish.SetVector("_FillBearing",fill);
            finish.SetColor("_Incident",keyColor);
            finish.SetColor("_FillIncident",fillColor);
            finish.SetColor("_RoomLight",ambient);
        }
        if (meter) meter.IlluminateInk(key,keyColor,fill,fillColor);
        finishes[0].SetFloat("_Reflection", GamePreferences.ReducedMotion ? .25f : 1f);
    }

    private void SampleIncomingLight(Camera camera)
    {
        if (Time.unscaledTime >= refreshLights)
        {
            lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
            refreshLights = Time.unscaledTime + 1f;
        }
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        float first = 0, second = 0;
        keyColor = fillColor = Color.black;
        keyWorld = fillWorld = Vector3.zero;
        int blockers = Physics.DefaultRaycastLayers & ~(1<<LayerMask.NameToLayer("Player"));
        foreach (var light in lights)
        {
            if (!light || !light.isActiveAndEnabled || light.intensity <= 0 ||
                (light.gameObject.scene != scene && light != RenderSettings.sun)) continue;
            bool sky = light.type == LightType.Directional;
            if (!sky && light.type != LightType.Point && light.type != LightType.Spot) continue;
            Vector3 ray = sky ? -light.transform.forward : light.transform.position-camera.transform.position;
            float distance = sky ? 350f : ray.magnitude;
            if (!sky && (distance >= light.range || distance < .001f)) continue;
            Vector3 dir = ray.normalized;
            float power = light.intensity;
            if (!sky)
            {
                float range = 1-distance/light.range;
                power *= range*range;
                if (light.type == LightType.Spot)
                {
                    float cosine=Vector3.Dot(-dir,light.transform.forward);
                    power *= Mathf.InverseLerp(Mathf.Cos(light.spotAngle*.5f*Mathf.Deg2Rad),
                        Mathf.Cos(light.innerSpotAngle*.5f*Mathf.Deg2Rad),cosine);
                }
            }
            float score=power*light.color.maxColorComponent;
            if (score <= second || Physics.Raycast(camera.transform.position,dir,Mathf.Max(.01f,distance-.03f),blockers,QueryTriggerInteraction.Ignore)) continue;
            var radiance=light.color * Mathf.Min(power,3);
            if (score>first)
            {
                second=first; fillWorld=keyWorld; fillColor=keyColor;
                first=score; keyWorld=dir; keyColor=radiance;
            }
            else { second=score; fillWorld=dir; fillColor=radiance; }
        }
    }

    public void SetVisible(bool visible)
    {
        if (rim && rim.gameObject.activeSelf != visible) rim.gameObject.SetActive(visible);
        if (!visible && foregroundActive) refreshLights = resampleAt = 0;
        foregroundActive = visible;
        if (print) print.sortingOrder = visible ? 30026 : previousOrder;
    }

    private void OnDestroy()
    {
        if (print) print.sortingOrder = previousOrder;
        if (finishes != null) foreach (var material in finishes) if (material) Destroy(material);
        if (rim) Destroy(rim.gameObject);

    }
}
