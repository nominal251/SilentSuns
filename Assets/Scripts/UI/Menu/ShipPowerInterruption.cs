using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SilentSuns.Menu
{
    // Restores the existing ship state rather than assuming every lamp was on.
    public sealed class ShipPowerInterruption : System.IDisposable
    {
        private readonly TerminalRoomLighting lighting;
        private readonly List<(Renderer renderer, int slot, MaterialPropertyBlock saved, MaterialPropertyBlock off)> screens = new();
        private readonly List<(AudioSource source, float volume)> hums = new();
        private readonly MasterComputerDisplay[] computers;
        private readonly List<(TMPro.TMP_Text label, Color color)> labels = new();
        private readonly List<(Renderer renderer, Material[] saved, Material[] temporary)> refractedLabels = new();
        private readonly List<(Material material, RenderTexture texture, Texture source)> interference = new();
        private readonly List<(Renderer renderer, int slot, MaterialPropertyBlock saved, MaterialPropertyBlock effect)> controls = new();
        private readonly Texture2D lampMask = Resources.Load<Texture2D>("ConsoleKeySeam");
        private readonly Camera view;
        private readonly Vector3 windowPosition;
        private bool disposed;
        private float interferenceTime;
        private DerelictSignalText signalText;
        private int signalScreen = -1;
        private readonly List<float> screenDecay = new();
        public float Level { get; private set; } = 1;

        public ShipPowerInterruption(Renderer window, Camera camera, Material interferenceTemplate = null)
        {
            var scene = window.gameObject.scene;
            view=camera; windowPosition=window.bounds.center;
            foreach (var renderer in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (renderer.gameObject.scene != scene) continue;
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    var material = materials[i];
                    // Untextured fittings (e.g. the fan grilles) aren't display surfaces.
                    if (material == null || (!material.HasProperty("_MainTex") && !material.HasProperty("_BaseMap")) ||
                        !(material.mainTexture is RenderTexture)) continue;
                    var saved = new MaterialPropertyBlock();
                    renderer.GetPropertyBlock(saved, i);
                    var off = new MaterialPropertyBlock();
                    renderer.GetPropertyBlock(off, i);
                    off.SetTexture("_BaseMap", Texture2D.blackTexture);
                    off.SetTexture("_MainTex", Texture2D.blackTexture);
                    off.SetTexture("_EmissionMap", Texture2D.blackTexture);
                    off.SetColor("_EmissionColor", Color.black);
                    if (material.HasProperty("_LegendRow")) off.SetFloat("_LegendRow",-1);
                    screens.Add((renderer, i, saved, off));
                    if(interferenceTemplate!=null)
                    {
                        var pulse=new Material(interferenceTemplate);
                        CopyInstrumentFrame(material, pulse);
                        pulse.name="Derelict monitor interference";
                        pulse.SetFloat("_Seed",screens.Count*3.7f);
                        var texture=new RenderTexture(512,256,0,RenderTextureFormat.ARGB32);
                        texture.name="Temporary monitor interference"; texture.Create();
                        interference.Add((pulse,texture,material.mainTexture));
                        screenDecay.Add(0);
                    }
                }
            }
            var controlRenderers=new HashSet<Renderer>();
            foreach(var component in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                if(component.gameObject.scene!=scene || component.GetType().Name!="Button") continue;
                var renderer=component.GetComponentInChildren<Renderer>();
                if(renderer==null || !controlRenderers.Add(renderer)) continue;
                for(int i=0;i<renderer.sharedMaterials.Length;i++)
                {
                    var saved=new MaterialPropertyBlock(); var effect=new MaterialPropertyBlock();
                    renderer.GetPropertyBlock(saved,i);
                    if (saved.isEmpty) renderer.GetPropertyBlock(effect); else renderer.GetPropertyBlock(effect,i);
                    controls.Add((renderer,i,saved,effect));
                }
            }
            foreach (var audio in Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
            {
                if (audio.gameObject.scene != scene || !audio.loop || !audio.isPlaying) continue;
                var cabin = audio.GetComponentInParent<ShipAmbience>();
                if (cabin != null && cabin.ControlsPower(audio)) continue;
                hums.Add((audio, audio.volume));
            }
            foreach (var label in Object.FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None))
            {
                if (label.gameObject.scene != scene) continue;
                var canvas = label.GetComponentInParent<Canvas>();
                // A camera-mounted world-space canvas is suit electronics, independent of cabin lighting.
                if (canvas && canvas.worldCamera == view && canvas.gameObject.layer == LayerMask.NameToLayer("UI")) continue;
                if (canvas == null || canvas.renderMode == RenderMode.WorldSpace)
                {
                    labels.Add((label,label.color));
                    if(label is TMPro.TextMeshPro && System.Array.Exists(label.GetComponentsInParent<MonoBehaviour>(),c=>c!=null && c.GetType().Name=="Button"))
                    {
                        foreach(var renderer in label.GetComponentsInChildren<Renderer>())
                        {
                            var saved=renderer.sharedMaterials;
                            var temporary=new Material[saved.Length];
                            for(int i=0;i<saved.Length;i++)
                                if(saved[i]!=null) { temporary[i]=new Material(saved[i]); temporary[i].renderQueue=2450; }
                            refractedLabels.Add((renderer,saved,temporary));
                        }
                    }
                }
            }
            computers = Object.FindObjectsByType<MasterComputerDisplay>(FindObjectsSortMode.None);
            lighting = new TerminalRoomLighting(window, camera, false);
            SetLevel(1);
            float largest = 0;
            for (int i = 0; i < screens.Count; i++)
            {
                var bounds = screens[i].renderer.bounds;
                Vector3 center = view.WorldToViewportPoint(bounds.center);
                if (center.z <= 0 || center.x < 0 || center.x > 1 || center.y < 0 || center.y > 1) continue;
                float size = bounds.extents.sqrMagnitude / (center.z * center.z);
                if (size > largest) { largest = size; signalScreen = i; }
            }
            if (signalScreen >= 0 && signalScreen < interference.Count)
            {
                signalText = new DerelictSignalText();
                if (signalText.Texture != null) interference[signalScreen].material.SetTexture("_MessageTex", signalText.Texture);
            }
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering+=BeginCamera;
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering+=EndCamera;
        }

        public static void CopyInstrumentFrame(Material source, Material destination)
        {
            if (!source || !source.HasProperty("_LegendRow") || !destination.HasProperty("_LegendRow")) return;
            destination.SetFloat("_LegendRow", source.GetFloat("_LegendRow"));
            destination.SetTexture("_LegendAtlas", source.GetTexture("_LegendAtlas"));
        }

        private void BeginCamera(UnityEngine.Rendering.ScriptableRenderContext context,Camera camera)
        {
            if(disposed || camera!=view) return;
            // Draw lettering into the same scene copy as the buttons without changing TMP's font ownership.
            foreach(var entry in refractedLabels)
                if(entry.renderer!=null) entry.renderer.sharedMaterials=entry.temporary;
        }
        private void EndCamera(UnityEngine.Rendering.ScriptableRenderContext context,Camera camera)
        {
            if(camera!=view) return;
            foreach(var entry in refractedLabels)
                if(entry.renderer!=null) entry.renderer.sharedMaterials=entry.saved;
        }

        public void SetLevel(float value)
        {
            if (disposed) return;
            Level = Mathf.Clamp01(value);
            lighting.SetLevel(Level);
            foreach (var screen in screens)
                if (screen.renderer != null) screen.renderer.SetPropertyBlock(Level < .65f ? screen.off : screen.saved, screen.slot);
            foreach(var control in controls)
                SetControl(control,0);
            foreach (var label in labels)
                if (label.label != null)
                {
                    Color color = label.color * Level;
                    color.a = label.color.a;
                    label.label.color = color;
                }
            foreach (var computer in computers)
                if (computer != null) computer.ShipPower = Level;
            foreach (var hum in hums)
                if (hum.source != null) hum.source.volume = hum.volume * Level;
        }

        private void SetControl((Renderer renderer,int slot,MaterialPropertyBlock saved,MaterialPropertyBlock effect) control,float strength)
        {
            if(control.renderer==null) return;
            if(Level>=.65f) { control.renderer.SetPropertyBlock(control.saved.isEmpty?null:control.saved,control.slot); return; }
            var materials=control.renderer.sharedMaterials;
            if(control.slot>=materials.Length || materials[control.slot]==null) return;
            var material=materials[control.slot];
            Color original=material.HasProperty("_BaseColor")?material.GetColor("_BaseColor"):Color.white;
            Color color=Color.Lerp(original,Color.white,strength*.35f)*(.3f+strength*1.7f);
            color.a=original.a;
            control.effect.SetColor("_BaseColor",color);
            control.effect.SetColor("_Color",color);
            if (lampMask && material.HasProperty("_EmissionMap"))
                control.effect.SetTexture("_EmissionMap", lampMask);
            float backlight = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(strength * 1.65f));
            control.effect.SetColor("_EmissionColor", Color.Lerp(original, Color.white, .16f) * (2.2f * backlight));
            control.renderer.SetPropertyBlock(control.effect,control.slot);
        }

        public void SetInterference(DerelictResonance resonance,float audible)
        {
            if(disposed || Level>=.65f || view==null) return;
            interferenceTime += Time.deltaTime;
            foreach(var control in controls)
            {
                if(control.renderer==null) continue;
                float strength=resonance.ScreenResponse(control.renderer.bounds,audible);
                SetControl(control,strength*(GamePreferences.ReducedMotion?.45f:1));
            }
            for(int i=0;i<interference.Count;i++)
            {
                var screen=screens[i]; var effect=interference[i];
                if(screen.renderer==null) continue;
                float strength=resonance.ScreenResponse(screen.renderer.bounds,audible);
                screenDecay[i]=Mathf.Max(strength,screenDecay[i]*Mathf.Exp(-Time.deltaTime*3.4f));
                strength=Mathf.Max(strength,screenDecay[i]*.52f);
                if(resonance.PeaksPlayed>0) strength=Mathf.Max(strength,.018f*audible);
                float messageAge = resonance.WaveAge - 1.05f;
                bool message = i == signalScreen && resonance.PeaksPlayed == 4 && messageAge >= 0 && messageAge < 1.25f && audible > .5f;
                effect.material.SetFloat("_Message", message ? 1 : 0);
                effect.material.SetFloat("_MessageAge", messageAge);
                if (message) strength = Mathf.Max(strength, .42f);
                if(GamePreferences.ReducedMotion) strength*=.45f;
                if(strength>.005f)
                {
                    effect.material.SetFloat("_Age",interferenceTime);
                    effect.material.SetFloat("_Threat",Mathf.Clamp01((resonance.PeaksPlayed-1)/4f));
                    effect.material.SetFloat("_Strength",strength);
                    var previous=RenderTexture.active;
                    Graphics.Blit(effect.source,effect.texture,effect.material);
                    RenderTexture.active=previous;
                    screen.off.SetTexture("_BaseMap",effect.texture);
                    screen.off.SetTexture("_MainTex",effect.texture);
                    // An emergency pattern must drive even a powered-down terminal.
                    screen.off.SetFloat("_Power",1f);
                    screen.off.SetFloat("_Warmup",0f);
                    screen.off.SetFloat("_SignalLevel",1f);
                    screen.off.SetTexture("_EmissionMap",effect.texture);
                    screen.off.SetColor("_EmissionColor",new Color(.6f,.8f,.85f));
                }
                else
                {
                    screen.off.SetTexture("_BaseMap",Texture2D.blackTexture);
                    screen.off.SetTexture("_MainTex",Texture2D.blackTexture);
                    screen.off.SetTexture("_EmissionMap",Texture2D.blackTexture);
                    screen.off.SetColor("_EmissionColor",Color.black);
                }
                screen.renderer.SetPropertyBlock(screen.off,screen.slot);
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            SetLevel(1);
            disposed = true;
            lighting.Dispose();
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering-=BeginCamera;
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering-=EndCamera;
            foreach(var entry in refractedLabels)
            {
                if(entry.renderer!=null) entry.renderer.sharedMaterials=entry.saved;
                foreach(var material in entry.temporary) if(material!=null) Object.Destroy(material);
            }
            signalText?.Dispose();
            foreach(var effect in interference)
            {
                effect.texture.Release(); Object.Destroy(effect.texture); Object.Destroy(effect.material);
            }
            // The room lighting snapshot was taken before the screen overrides.
            foreach (var screen in screens)
                if (screen.renderer != null) screen.renderer.SetPropertyBlock(screen.saved.isEmpty ? null : screen.saved, screen.slot);
        }
    }
}
