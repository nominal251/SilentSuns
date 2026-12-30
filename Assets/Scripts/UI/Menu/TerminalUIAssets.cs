using TMPro;
using UnityEngine;

namespace SilentSuns.Menu
{
    // The editor puts the shared font, artwork, and sound here for builds.
    public class TerminalUIAssets : ScriptableObject
    {
        public TMP_FontAsset font;
        public Sprite shuttle;
        public GameObject shipModel;
        public Shader hullShader;
        public AudioClip disconnected;
        public TextAsset credits;
        public Material crtMaterial;
        public TerminalCRTSettings crtSettings;
        public string version;
        public string build;
        public string updated;
        [Header("Master computer survey lamps")]
        public Color telescopeLamp = new Color32(139,205,255,255);
        public Color waveformLamp = new Color32(112,229,198,255);
        public Color compositionLamp = new Color32(255,200,97,255);
        public Color surfaceLamp = new Color32(184,232,134,255);

        private static TerminalUIAssets cached;
        public static TerminalUIAssets Current => cached != null ? cached : cached = Resources.Load<TerminalUIAssets>("TerminalUIAssets");
    }
}
