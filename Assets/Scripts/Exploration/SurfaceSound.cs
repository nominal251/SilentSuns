using UnityEngine;
using UnityEngine.Audio;

internal static class SurfaceSound
{
    private static AudioMixerGroup effects;

    internal static AudioClip Clip(string name) => Resources.Load<AudioClip>("SurfaceFX/" + name);

    internal static AudioSource Add(GameObject owner, string clip, float range = 0f)
    {
        if (!effects)
        {
            var mixer = Resources.Load<AudioMixer>("SilentSunsAudio");
            if (mixer && mixer.FindMatchingGroups("FX") is { Length: > 0 } groups) effects = groups[0];
        }
        var source = owner.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.outputAudioMixerGroup = effects;
        source.clip = Clip(clip);
        source.dopplerLevel = 0;
        if (range > 0)
        {
            source.spatialBlend = 1f;
            source.minDistance = 2;
            source.maxDistance = range;
            source.rolloffMode = AudioRolloffMode.Linear;
        }
        return source;
    }

    internal static void Loop(AudioSource source, float gain, float pitch)
    {
        source.volume = gain;
        source.pitch = pitch;
        if (gain > .001f)
        {
            if (!source.isPlaying && !AudioListener.pause && source.clip)
            {
                source.loop = true;
                source.Play();
            }
        }
        else if (source.isPlaying) source.Stop();
    }
}
