using UnityEngine;
using UnityEngine.Audio;

internal static class ShipPanelAudio
{
    public static AudioSource CreateEmitter(Component panel)
    {
        var source = panel.gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.dopplerLevel = 0f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 1.5f;
        source.maxDistance = 10f;
        var mixer = Resources.Load<AudioMixer>("SilentSunsAudio");
        if (mixer != null)
        {
            var groups = mixer.FindMatchingGroups("FX");
            if (groups.Length > 0)
                source.outputAudioMixerGroup = groups[0];
        }
        return source;
    }
}
