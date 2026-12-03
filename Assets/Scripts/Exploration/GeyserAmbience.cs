using UnityEngine;
using UnityEngine.Audio;

[DisallowMultipleComponent]
public sealed class GeyserAmbience : MonoBehaviour
{
    [SerializeField] private AudioClip steam;
    [SerializeField] private AudioMixerGroup effects;
    internal const float HearingDistance = 16f;
    private AudioSource source;

    private void Awake()
    {
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.clip = steam;
        source.outputAudioMixerGroup = effects;
        source.loop = true;
        source.spatialBlend = 1f;
        source.dopplerLevel = 0f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 2.5f;
        source.maxDistance = HearingDistance;
        source.volume = .48f;
    }

    private void OnEnable()
    {
        // Keep neighboring vents from repeating the same bubbles in unison.
        source.time = Mathf.Repeat(transform.position.x + transform.position.z, steam.length);
        source.Play();
    }

    private void OnDisable() => source.Stop();
}
