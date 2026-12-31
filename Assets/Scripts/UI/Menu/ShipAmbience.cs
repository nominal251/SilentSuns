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
        private const float VentGain = .15f, MachineGain = .10f, HullGain = .17f;
        private const float DriveGain = .13f, FieldGain = .11f, DriftGain = .12f;
        private readonly System.Random random = new System.Random();
        private AudioSource vent, machine, hull, drive, field, drift;
        public AudioClip DriveLoop => driveIdle;
        private AudioSource[] loops;
        private AudioSource quarters, pump;
        private Transform cabinet, radiator;
        private readonly System.Collections.Generic.List<(Transform pipe, Vector3 rest)> pipes = new();
        private Material fanBlades;
        private float spin, phase;
        private bool located;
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
            quarters = LocalSource("Quarters fans", machinery, fx, 6);
            pump = LocalSource("Return pump", driveIdle, fx, 7);
            loops = new[] { vent, machine, drive, field, drift, quarters, pump };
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

        private AudioSource LocalSource(string label, AudioClip clip, AudioMixerGroup fx, float range)
        {
            var source = CreateSource(label, clip, fx);
            source.spatialBlend = 1;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.maxDistance = range;
            source.spread = 38;
            return source;
        }

        // Stations create their displays at Start. Follow the equipment when a panel is relocated.
        private void LocateStations()
        {
            located = true;
            var breaker = FindFirstObjectByType<BreakerReadout>();
            var cooling = FindFirstObjectByType<RadiatorReadout>();
            if (breaker)
            {
                cabinet = breaker.transform;
                var shader = Resources.Load<Shader>("CabinetFan");
                if (shader)
                {
                    fanBlades = new Material(shader);
                    foreach (var part in cabinet.GetComponentsInChildren<MeshRenderer>())
                        if (part.name.StartsWith("Vent louver")) part.sharedMaterial = fanBlades;
                }
            }
            if (cooling)
            {
                radiator = cooling.transform;
                foreach (var part in radiator.GetComponentsInChildren<MeshRenderer>())
                    if (part.name.StartsWith("Stainless return pipe"))
                        pipes.Add((part.transform, part.transform.localPosition));
            }
        }

        private void RunEquipment(ResourceManager resources, float power, float dt)
        {
            if (!located) LocateStations();
            var breaker = resources ? resources.Breaker : null;
            bool fansOff = breaker != null && (breaker.Isolated || breaker.Fault && breaker.Circuit == 1);
            float fanPower = fansOff ? 0 : power;
            spin = Mathf.MoveTowards(spin, fanPower, dt * 1.2f);
            phase = Mathf.Repeat(phase + spin * dt * 15f, 2 * Mathf.PI);
            if (cabinet)
            {
                quarters.transform.position = cabinet.position;
                if (fanBlades)
                {
                    fanBlades.SetMatrix("_ToCabinet", cabinet.worldToLocalMatrix);
                    fanBlades.SetFloat("_Light", power);
                    fanBlades.SetFloat("_Phase", GamePreferences.ReducedMotion ? 0 : phase);
                }
            }
            quarters.pitch = .48f + .37f * spin;
            quarters.volume = cabinet ? .14f * spin : 0;
            vent.pitch = .68f + .32f * spin;
            vent.volume = Mathf.MoveTowards(vent.volume, VentGain * fanPower, dt * VentGain / (fanPower > 0 ? 2.1f : .65f));

            bool leak = resources && resources.SectionDamaged(ResourceManager.HullSection.Radiators);
            if (radiator) pump.transform.position = radiator.position;
            float rumble = Mathf.Sin(Time.time * 38f) * .7f + Mathf.Sin(Time.time * 53f) * .3f;
            pump.volume = Mathf.MoveTowards(pump.volume, radiator && !leak ? .13f * power : 0, dt * .32f);
            pump.pitch = .79f + rumble * .02f;
            float shift = GamePreferences.ReducedMotion ? 0 : rumble * pump.volume * .00032f;
            foreach (var (pipe, rest) in pipes)
                if (pipe) pipe.localPosition = rest + Vector3.right * shift;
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
            RunEquipment(game ? game.Resources : null, power, dt);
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

        private void OnDestroy()
        {
            if (fanBlades) Destroy(fanBlades);
        }

        private void OnDisable()
        {
            if (running) StopAmbience();
        }

        private void StopAmbience()
        {
            foreach (var (pipe, rest) in pipes)
                if (pipe) pipe.localPosition = rest;
            spin = 0;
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
