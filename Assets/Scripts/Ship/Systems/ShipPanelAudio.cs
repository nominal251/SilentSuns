using UnityEngine;
using UnityEngine.Audio;

internal static class ShipPanelAudio
{
    public static void Motion(Component host,string name,float volume,float pitch=1)
    {
        var clip=Resources.Load<AudioClip>("SurfaceFX/"+name);
        if(!clip)return;
        var source=CreateEmitter(host);
        source.spatialBlend=0;
        source.pitch=pitch;
        source.volume=volume;
        source.clip=clip;
        source.Play();
        Object.Destroy(source,clip.length/pitch+.1f);
    }
    public static AudioSource Cue(Component panel,string name)
    {
        var source=CreateEmitter(panel);
        source.spatialBlend=0;
        source.volume=1;
        source.clip=Resources.Load<AudioClip>("Trial/"+name);
        return source;
    }

    public static AudioSource CreateEmitter(Component panel)
    {
        var source = panel.gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.volume = .56f;
        source.spatialBlend = 1f;
        source.dopplerLevel = 0f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 1.5f;
        source.maxDistance = 10f;
        RouteToEffects(source);
        return source;
    }

    public static void RouteToEffects(AudioSource source)
    {
        if (source.outputAudioMixerGroup) return;
        var mixer = Resources.Load<AudioMixer>("SilentSunsAudio");
        if (mixer != null)
        {
            var groups = mixer.FindMatchingGroups("FX");
            if (groups.Length > 0)
                source.outputAudioMixerGroup = groups[0];
        }
    }
}
