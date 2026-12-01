using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace SilentSuns.Menu
{
    // Danny's event manager creates this sequence. The archive owns only its temporary records.
    public class MasterComputerCorruption : MonoBehaviour, IGameEventSequence
    {
        public const string TriggerId = "MasterComputer_Logs";
        [SerializeField] private AudioClip[] sounds;
        [SerializeField, Min(8)] private float duration = 34;
        [SerializeField, Range(.7f, 4f)] private float dropoutDuration = 2.6f;
        [SerializeField, Range(0, .5f)] private float volume = .32f;
        [SerializeField, Range(1, 4)] private int recordCount = 4;
        [SerializeField] private Vector2 quietInterval = new Vector2(2.5f, 4.5f);
        private readonly Dictionary<AudioClip, float[]> envelopes = new Dictionary<AudioClip, float[]>();
        private MasterComputerDisplay display;
        private MasterComputerData data;
        private AudioSource source;
        private float elapsed, nextSound, signal, soundLength, nextReveal, nextRead;
        private int previousSound = -1, revealed;
        private bool started, paused;
        private float dropoutElapsed;
        private bool ending, recordsCleared;
        private float Remaining => ending ? dropoutDuration - dropoutElapsed : duration - elapsed;
        private const int EnvelopeRate = 60;
        public bool Active => started && data != null && data.CorruptionActive;

        public void Begin(GameEventContext context)
        {
            if (started) return;
            display = context.Source == null ? null : context.Source.GetComponent<MasterComputerDisplay>();
            if (display == null)
            {
                foreach (var candidate in FindObjectsByType<MasterComputerDisplay>(FindObjectsSortMode.None))
                {
                    if (candidate.UI != null && candidate.UI.Ready && candidate.UI.InUse && candidate.UI.Data != null)
                    { display = candidate; break; }
                }
            }
            if (display == null || display.UI == null || display.UI.Data == null || sounds == null || sounds.Length == 0)
            { Destroy(gameObject); return; }
            data = display.UI.Data;
            if (!data.BeginCorruption(this)) { data = null; Destroy(gameObject); return; }
            started = true;
            data.CorruptedReadAttempted += ReadDenied;
            data.Game.RunStarted += Finish;
            data.Game.PhaseChanged += PhaseChanged;
            transform.position = display.Screen.bounds.center;
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = .85f;
            source.dopplerLevel = 0;
            source.minDistance = 1.5f;
            source.maxDistance = 12;
            source.rolloffMode = AudioRolloffMode.Linear;
            var mixer = Resources.Load<AudioMixer>("SilentSunsAudio");
            var groups = mixer == null ? null : mixer.FindMatchingGroups("FX");
            if (groups != null && groups.Length > 0) source.outputAudioMixerGroup = groups[0];
            foreach (var clip in sounds)
                if (clip != null && !envelopes.ContainsKey(clip)) envelopes.Add(clip, Analyze(clip));
            PlaySound();
        }

        private void PhaseChanged(GameManager.GamePhase phase)
        {
            if (phase == GameManager.GamePhase.Boot || phase == GameManager.GamePhase.Ending ||
                phase == GameManager.GamePhase.LoadingScreen) Finish();
        }

        private void ReadDenied()
        {
            // Repeated clicks never layer clips or reset a sound that is already playing.
            if (!Active || paused || ending || elapsed >= duration - 1 || elapsed < nextRead || source.isPlaying) return;
            nextRead = elapsed + 2;
            PlaySound();
        }

        private void PlaySound()
        {
            var valid = new List<int>();
            for (int i = 0; i < sounds.Length; i++)
                if (sounds[i] != null && (i != previousSound || sounds.Length == 1)) valid.Add(i);
            if (valid.Count == 0) return;
            previousSound = valid[Random.Range(0, valid.Count)];
            if (ending)
                for (int i = 0; i < sounds.Length; i++)
                    if (sounds[i] != null && sounds[i].name == "ShortTechFailure") { previousSound = i; break; }
            source.clip = sounds[previousSound];
            source.volume = 0;
            soundLength = Mathf.Min(source.clip.length, Remaining);
            source.Play();
            nextSound = elapsed + soundLength + Random.Range(quietInterval.x, quietInterval.y);
        }

        private void Update()
        {
            if (!started) return;
            if (display == null || display.UI == null || data == null || !data.CorruptionActive)
            { Finish(); return; }
            bool hold = Time.timeScale <= 0 || TerminalPause.BlocksGameplayInput || display.UI.Intrusion;
            if (hold != paused)
            {
                paused = hold;
                if (paused) source.Pause(); else source.UnPause();
            }
            if (paused) { data.SetCorruptionSignal(this, 0, 0); return; }
            elapsed += Time.deltaTime;
            if (!ending && elapsed >= duration)
            {
                ending = true;
                data.SetCorruptionEnding(this, 0, 0);
                source.Stop();
                PlaySound();
            }
            if (ending)
            {
                dropoutElapsed += Time.deltaTime;
                if (dropoutElapsed >= dropoutDuration) { Finish(); return; }
                float phase = dropoutElapsed / dropoutDuration;
                float dark = Mathf.SmoothStep(0, 1, (phase - .50f) / .16f) *
                    (1 - Mathf.SmoothStep(0, 1, (phase - .80f) / .10f));
                float glitch = Mathf.SmoothStep(0, 1, phase / .58f) *
                    (1 - Mathf.SmoothStep(0, 1, (phase - .60f) / .08f));
                float collapse = Mathf.SmoothStep(0, 1, (phase - .55f) / .075f) *
                    (1 - Mathf.SmoothStep(0, 1, (phase - .79f) / .16f));
                data.SetCorruptionEnding(this, dark, glitch, collapse, phase >= .50f && phase < .66f);
                if (!recordsCleared && phase >= .73f)
                {
                    recordsCleared = true;
                    data.ClearCorruptedRecords(this);
                }
            }
            else if (!source.isPlaying && elapsed >= nextSound && elapsed < duration - 1) PlaySound();
            float target = 0, position = 0;
            if (source.isPlaying)
            {
                // The same sample cursor drives the fades, redaction pulses, and monitor distortion.
                position = (float)source.timeSamples / source.clip.frequency;
                float fadeIn = Mathf.SmoothStep(0, 1, position / .18f);
                float fadeOut = Mathf.SmoothStep(0, 1, Mathf.Min(soundLength - position, Remaining) / .75f);
                float fade = fadeIn * fadeOut;
                source.volume = Mathf.Clamp(volume, 0, .5f) * fade * (ending ? .7f : 1);
                var envelope = envelopes[source.clip];
                int frame = Mathf.Clamp(Mathf.FloorToInt(position * EnvelopeRate), 0, envelope.Length - 1);
                target = envelope[frame] * fade;
                if (position >= soundLength) source.Stop();
            }
            signal = Mathf.Lerp(signal, target, 1 - Mathf.Exp(-Time.deltaTime * (target > signal ? 22 : 7)));
            data.SetCorruptionSignal(this, signal, position);
            if (!ending && revealed < recordCount && elapsed >= nextReveal && target > .12f)
            {
                data.RevealCorruptedLog(this);
                revealed++;
                nextReveal = elapsed + .7f;
            }
        }

        private static float[] Analyze(AudioClip clip)
        {
            var samples = new float[clip.samples * clip.channels];
            var result = new float[Mathf.Max(1, Mathf.CeilToInt(clip.length * EnvelopeRate))];
            if (!clip.GetData(samples, 0)) return result;
            int width = Mathf.Max(1, clip.frequency / EnvelopeRate) * clip.channels;
            float peak = .001f;
            for (int i = 0; i < result.Length; i++)
            {
                int start = i * width, end = Mathf.Min(samples.Length, start + width);
                double sum = 0;
                for (int j = start; j < end; j++) sum += samples[j] * samples[j];
                result[i] = Mathf.Sqrt((float)(sum / Mathf.Max(1, end - start)));
                peak = Mathf.Max(peak, result[i]);
            }
            for (int i = 0; i < result.Length; i++) result[i] = Mathf.Clamp01(result[i] / peak);
            return result;
        }

        public void Finish()
        {
            if (source != null) source.Stop();
            if (data != null)
            {
                data.CorruptedReadAttempted -= ReadDenied;
                if (data.Game != null)
                {
                    data.Game.RunStarted -= Finish;
                    data.Game.PhaseChanged -= PhaseChanged;
                }
                data.EndCorruption(this);
            }
            data = null;
            started = false;
            Destroy(gameObject);
        }

        private void OnDisable() { if (started) Finish(); }
        private void OnDestroy() { if (started) Finish(); }
    }
}
