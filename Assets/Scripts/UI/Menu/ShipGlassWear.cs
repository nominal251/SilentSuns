using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SilentSuns.Menu
{
    internal static class ShipGlassWear
    {
        private static readonly int Pattern = Shader.PropertyToID("_GlassTile");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            SceneManager.sceneLoaded -= ApplyToInstruments;
            SceneManager.sceneLoaded += ApplyToInstruments;
        }

        // Sibling indices distinguish duplicate consoles. Moving the ship or re-entering
        // a station cannot move its scuffs, and this does not advance gameplay random state.
        internal static float PatternFor(Transform glass)
        {
            unchecked
            {
                uint hash = 2166136261u;
                foreach (char c in glass.gameObject.scene.path)
                    hash = (hash ^ c) * 16777619u;
                for (var part = glass; part; part = part.parent)
                {
                    foreach (char c in part.name)
                        hash = (hash ^ c) * 16777619u;
                    hash = (hash ^ (uint)part.GetSiblingIndex()) * 16777619u;
                }
                hash ^= hash >> 16;
                return (hash & 65535u) / 1024f;
            }
        }

        private static void ApplyToInstruments(Scene scene, LoadSceneMode mode)
        {
            var meshes = new List<MeshRenderer>();
            var block = new MaterialPropertyBlock();
            var assigned = new HashSet<int>();
            foreach (var root in scene.GetRootGameObjects())
            {
                root.GetComponentsInChildren(true, meshes);
                foreach (var mesh in meshes)
                {
                    var material = mesh.sharedMaterial;
                    if (!material || !material.HasProperty(Pattern)) continue;
                    bool physicalTerminal = material.HasProperty("_ShipOverlay") && material.GetFloat("_ShipOverlay") > .5f;
                    if (!physicalTerminal && material.shader.name != "Silent Suns/Instrument CRT") continue;

                    TubeGlass.Fit(mesh);
                    float seed = PatternFor(mesh.transform);
                    int layout = Mathf.FloorToInt(seed);
                    if (assigned.Count < 64)
                        while (!assigned.Add(layout)) layout = (layout + 1) % 64;
                    mesh.GetPropertyBlock(block, 0);
                    if (block.isEmpty) mesh.GetPropertyBlock(block);
                    block.SetFloat(Pattern, layout + (seed - Mathf.Floor(seed)));
                    mesh.SetPropertyBlock(block, 0);
                }
            }
        }
    }
}
