using System.Collections;
using UnityEngine;

namespace SilentSuns.Menu
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(AudioSource))]
    public class TerminalMenuMusic : MonoBehaviour
    {
        [Header("Playback")]
        [SerializeField, Range(0f, 1f)] private float musicLevel = 0.55f;
        [SerializeField, Min(0.1f)] private float fadeInDuration = 0.35f;
        [SerializeField, Min(0.1f)] private float fadeOutDuration = 0.9f;
        private AudioSource source;
        private Coroutine fadeRoutine;
        private static TerminalMenuMusic active;

        public float FadeOutDuration => fadeOutDuration;

        public bool IsFading => fadeRoutine != null;

        private void OnDisable()
        {
            if (active == this) Stop();
        }

        private void Awake()
        {
            source = GetComponent<AudioSource>();
            source.volume = 0f;
        }

        public void Play()
        {
            if (active && active != this) active.Stop();
            Stop();
            active = this;
            GameAudio.ApplyVolumes();
            source.Play();
            fadeRoutine = StartCoroutine(Fade(musicLevel, fadeInDuration));
        }

        public void Stop()
        {
            if (fadeRoutine != null) StopCoroutine(fadeRoutine);
            fadeRoutine = null;
            if (active == this) active = null;
            source.volume = 0f;
            source.Stop();
        }

        public void FadeOut()
        {
            if (fadeRoutine != null)
                StopCoroutine(fadeRoutine);
            fadeRoutine = StartCoroutine(Fade(0f, fadeOutDuration));
        }

        // Fade the source; the Music mixer slider remains independent of this envelope.
        private IEnumerator Fade(float target, float duration)
        {
            float initial = source.volume;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                source.volume = Mathf.SmoothStep(initial, target, elapsed / duration);
                yield return null;
                // A synchronous scene load can put the whole loading stall in the first frame.
                elapsed += Mathf.Min(Time.unscaledDeltaTime, .1f);
            }
            source.volume = target;
            if (target == 0f)
                source.Stop();
            fadeRoutine = null;
        }
    }
}
