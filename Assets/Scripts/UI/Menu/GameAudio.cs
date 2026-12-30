using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

namespace SilentSuns.Menu
{
    public class GameAudio : MonoBehaviour
    {
        private static AudioMixer mixer;
        private static AudioMixerGroup effects;
        public static AudioMixerGroup EffectsGroup
        {
            get
            {
                if (effects) return effects;
                if (!mixer) mixer=Resources.Load<AudioMixer>("SilentSunsAudio");
                if (!mixer) return null;
                var groups=mixer.FindMatchingGroups("FX");
                return effects=groups.Length>0 ? groups[0] : null;
            }
        }
        public static AudioMixerGroup InterfaceGroup
        {
            get
            {
                if (mixer == null) mixer = Resources.Load<AudioMixer>("SilentSunsAudio");
                var groups = mixer.FindMatchingGroups("Interface");
                return groups.Length > 0 ? groups[0] : null;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Initialize()
        {
            mixer = Resources.Load<AudioMixer>("SilentSunsAudio");
            GameObject root = new GameObject("Game Audio", typeof(GameAudio));
            DontDestroyOnLoad(root);
        }

        private void Awake() { SceneManager.sceneLoaded += OnSceneLoaded; }
        private void Start() { ApplyVolumes(); }
        private void OnDestroy() { SceneManager.sceneLoaded -= OnSceneLoaded; }

        // Existing survey sounds are effects. Explicit Music assignments are left alone.
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mixer == null)
                return;
            AudioMixerGroup[] groups = mixer.FindMatchingGroups("FX");
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (AudioSource source in root.GetComponentsInChildren<AudioSource>(true))
                    if (source.outputAudioMixerGroup == null && groups.Length > 0)
                        source.outputAudioMixerGroup = groups[0];
            ApplyVolumes();
        }

        public static void ApplyVolumes()
        {
            if (mixer == null)
                mixer = Resources.Load<AudioMixer>("SilentSunsAudio");
            if (mixer == null)
                return;
            mixer.SetFloat("FXVolume", Decibels(GamePreferences.FX));
            mixer.SetFloat("MusicVolume", Decibels(GamePreferences.Music));
            mixer.SetFloat("InterfaceVolume", Decibels(GamePreferences.InterfaceVolume));
        }

        // A zero slider value is silence; the remaining range follows perceived loudness.
        public static float Decibels(float value) { return value <= 0f ? -80f : 20f * Mathf.Log10(value); }
    }
}
