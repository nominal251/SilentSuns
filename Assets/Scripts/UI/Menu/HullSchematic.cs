using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace SilentSuns.Menu
{
    [RequireComponent(typeof(RawImage))]
    public sealed class HullSchematic : MonoBehaviour
    {
        private readonly List<MeshFilter> parts = new List<MeshFilter>();
        private readonly MaterialPropertyBlock[] regions = new MaterialPropertyBlock[6];
        private Transform model;
        private Bounds bounds;
        private RenderTexture surface, display;
        private Material material;
        private CommandBuffer draw;
        private MasterComputerUI computer;
        private float angle, nextFrame;
        private int damage = -1;
        private bool dirty = true;
        private const int Width = 640, Height = 260;

        private static int Section(string name)
        {
            switch (name)
            {
                case "Navigation": return 0;
                case "Habitation_Module_Temp": return 1;
                case "Cryo_Chamber": return 2;
                case "Radiators1": return 3;
                case "Reactor": case "Coils": return 4;
                default: return 5;
            }
        }

        private void Awake()
        {
            var assets = TerminalUIAssets.Current;
            if (!assets || !assets.shipModel || !assets.hullShader) return;
            computer = GetComponentInParent<MasterComputerUI>();
            model = assets.shipModel.transform;
            bool first = true;
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!filter.sharedMesh || filter.name.StartsWith("SignPost")) continue;
                parts.Add(filter);
                var b = filter.sharedMesh.bounds;
                var local = model.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var corner = local.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents,
                        new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                    if (first) { bounds = new Bounds(corner, Vector3.zero); first = false; }
                    else bounds.Encapsulate(corner);
                }
            }
            for (int i = 0; i < regions.Length; i++)
            {
                regions[i] = new MaterialPropertyBlock();
                regions[i].SetFloat("_Region", (i + 1) / 8f);
            }
            material = new Material(assets.hullShader);
            surface = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            surface.filterMode = FilterMode.Point;
            display = new RenderTexture(Width, Height, 0, RenderTextureFormat.ARGB32);
            var image = GetComponent<RawImage>();
            image.texture = display;
            image.raycastTarget = false;
            draw = new CommandBuffer { name = "Arcadia hull schematic" };
        }

        public void SetDamage(int mask)
        {
            if (mask == damage) return;
            damage = mask;
            dirty = true;
        }

        private void LateUpdate()
        {
            if (draw == null) return;
            bool moving = (!computer || computer.InUse) && !GamePreferences.ReducedMotion && !TerminalPause.BlocksGameplayInput;
            if (moving) angle = Mathf.Repeat(angle + Time.unscaledDeltaTime * 7, 360);
            if (!dirty && (!moving || Time.unscaledTime < nextFrame)) return;
            nextFrame = Time.unscaledTime + 1f / 24;
            dirty = false;
            var eye = new Vector3(.92f, .36f, -.32f).normalized;
            var right = Vector3.Cross(Vector3.up, eye).normalized;
            var up = Vector3.Cross(eye, right);
            var basis = Matrix4x4.identity;
            basis.SetRow(0, right); basis.SetRow(1, up); basis.SetRow(2, eye);
            var orient = basis * Matrix4x4.Rotate(Quaternion.AngleAxis(angle, Vector3.forward)) *
                Matrix4x4.Translate(-bounds.center) * model.worldToLocalMatrix;
            float halfWidth = Mathf.Max(.01f, bounds.extents.z * 1.055f);
            material.SetVector("_ProjectionScale", new Vector4(1 / halfWidth, ((float)Width / Height) / halfWidth, .45f / bounds.extents.magnitude, 0));
            material.SetInteger("_Damage", Mathf.Max(0, damage));
            draw.Clear();
            draw.SetRenderTarget(surface);
            draw.ClearRenderTarget(true, true, Color.clear);
            foreach (var part in parts)
            {
                var matrix = orient * part.transform.localToWorldMatrix;
                for (int i = 0; i < part.sharedMesh.subMeshCount; i++)
                    draw.DrawMesh(part.sharedMesh, matrix, material, i, 0, regions[Section(part.name)]);
            }
            draw.Blit(surface, display, material, 1);
            Graphics.ExecuteCommandBuffer(draw);
        }

        private void OnDestroy()
        {
            draw?.Release();
            if (surface) { surface.Release(); Destroy(surface); }
            if (display) { display.Release(); Destroy(display); }
            if (material) Destroy(material);
        }
    }
}
