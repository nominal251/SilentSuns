using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

namespace SilentSuns.Menu
{
    [DisallowMultipleComponent]
    public sealed class ShipAmbience : MonoBehaviour
    {
        [SerializeField] private AudioClip ventilation, machinery;
        [SerializeField] private AudioClip driveIdle, fieldResonance, orbitalDrift;
        [SerializeField] private AudioClip[] hullSounds;
        private const float VentGain = .27f, MachineGain = .18f, HullGain = .36f;
        private const float DriveGain = .24f, FieldGain = .23f, DriftGain = .24f;
        private readonly System.Random random = new System.Random();
        private AudioSource vent, machine, hull, drive, field, drift;
        private AudioSource[] loops;
        private MasterComputerDisplay computer;
        private bool running;
        private float nextHullSound;
        private int lastHull = -1;

        // The event handles other ship sounds. These loops have individual power responses.
        internal bool ControlsPower(AudioSource source) => loops != null && System.Array.IndexOf(loops, source) >= 0;

        private void Awake()
        {
            if (gameObject.scene.name != TerminalShipIntro.ShipScene)
            {
                enabled = false;
                return;
            }
            computer = GetComponent<MasterComputerDisplay>();
            var mixer = Resources.Load<AudioMixer>("SilentSunsAudio");
            var groups = mixer.FindMatchingGroups("FX");
            var fx = groups[0];
            vent = CreateSource("Cabin ventilation", ventilation, fx);
            machine = CreateSource("Console machinery", machinery, fx);
            machine.spatialBlend = 1;
            machine.rolloffMode = AudioRolloffMode.Linear;
            machine.minDistance = 1;
            machine.maxDistance = 8;
            if (computer.Screen != null) machine.transform.position = computer.Screen.bounds.center;
            drive = CreateSource("Drive vibration", driveIdle, fx);
            field = CreateSource("Orbital resonance", fieldResonance, fx);
            drift = CreateSource("Window signal", orbitalDrift, fx);
            var window = DerelictShipEvent.FindWindow(gameObject.scene);
            if (window != null)
            {
                drift.transform.position = window.bounds.center;
                drift.spatialBlend = .5f;
                drift.rolloffMode = AudioRolloffMode.Linear;
                drift.minDistance = 2;
                drift.maxDistance = 13;
                drift.spread = 75;
            }
            loops = new[] { vent, machine, drive, field, drift };
            hull = CreateSource("Distant hull", null, fx);
        }

        private AudioSource CreateSource(string label, AudioClip clip, AudioMixerGroup group)
        {
            var emitter = new GameObject(label);
            emitter.transform.SetParent(transform, false);
            var source = emitter.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.clip = clip;
            source.loop = clip != null;
            source.volume = 0;
            source.dopplerLevel = 0;
            source.outputAudioMixerGroup = group;
            return source;
        }

        private void Update()
        {
            var game = TerminalGameSession.Manager;
            bool aboard = game != null && SceneManager.GetActiveScene() == gameObject.scene &&
                (game.Phase == GameManager.GamePhase.SystemExploration || game.Phase == GameManager.GamePhase.SystemComplete) &&
                !TerminalShipIntro.BlocksInput && !TerminalPause.Paused && Time.timeScale > 0;
            if (aboard && !running)
            {
                foreach (var loop in loops) loop.Play();
                ScheduleHullSound();
                running = true;
            }
            if (!running) return;

            float dt = Time.unscaledDeltaTime;
            var encounter = DerelictShipEvent.Active;
            float power = !aboard ? 0 : encounter != null ? encounter.PowerLevel : 1;
            vent.volume = Mathf.MoveTowards(vent.volume, VentGain * power, dt * VentGain / (power > 0 ? 1.4f : .65f));
            machine.volume = Mathf.MoveTowards(machine.volume, MachineGain * power, dt * MachineGain / (power > 0 ? .65f : .15f));
            drive.volume = Mathf.MoveTowards(drive.volume, DriveGain * power, dt * DriveGain / (aboard ? 1.5f : .65f));
            // The signal is still there when the ship loses power. Leave room for the roar.
            float spaceLevel = aboard ? Mathf.Lerp(.55f, 1f, power) : 0f;
            field.volume = Mathf.MoveTowards(field.volume, FieldGain * spaceLevel, dt * FieldGain / .8f);
            drift.volume = Mathf.MoveTowards(drift.volume, DriftGain * spaceLevel, dt * DriftGain / .8f);

            bool quiet = !aboard || encounter != null || (computer.UI != null && computer.UI.Data != null && computer.UI.Data.CorruptionActive);
            if (quiet)
            {
                hull.volume = Mathf.MoveTowards(hull.volume, 0, dt * HullGain / .3f);
                if (hull.volume == 0 && hull.isPlaying) hull.Stop();
                if (!aboard && vent.volume == 0 && machine.volume == 0 && hull.volume == 0 &&
                    drive.volume == 0 && field.volume == 0 && drift.volume == 0) StopAmbience();
                return;
            }

            nextHullSound -= dt;
            if (nextHullSound > 0 || hull.isPlaying || hullSounds.Length == 0) return;
            int index = lastHull < 0 || hullSounds.Length < 2 ? random.Next(hullSounds.Length) :
                (lastHull + 1 + random.Next(hullSounds.Length - 1)) % hullSounds.Length;
            lastHull = index;
            hull.clip = hullSounds[index];
            hull.panStereo = (float)random.NextDouble() * .8f - .4f;
            hull.volume = HullGain;
            hull.Play();
            ScheduleHullSound();
        }

        private void ScheduleHullSound() => nextHullSound = 45f + (float)random.NextDouble() * 50f;

        private void OnDisable()
        {
            if (running) StopAmbience();
        }

        private void StopAmbience()
        {
            foreach (var loop in loops)
            {
                loop.Stop();
                loop.volume = 0;
            }
            hull.Stop();
            hull.volume = 0;
            running = false;
        }

#if UNITY_EDITOR
        public void Configure(AudioClip fan, AudioClip console, AudioClip engine, AudioClip resonance, AudioClip signal, AudioClip[] hullClips)
        {
            ventilation = fan;
            machinery = console;
            driveIdle = engine;
            fieldResonance = resonance;
            orbitalDrift = signal;
            hullSounds = hullClips;
        }
#endif
    }
}
