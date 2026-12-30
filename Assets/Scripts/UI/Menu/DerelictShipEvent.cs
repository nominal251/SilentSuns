using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

namespace SilentSuns.Menu
{
    public sealed class DerelictShipEvent : MonoBehaviour, IGameEventSequence
    {
        public const string TriggerId = "Ship_Navigation";
        public static DerelictShipEvent Active { get; private set; }
        public static bool PowerInterrupted => Active != null;
        [Header("Encounter")]
        [SerializeField, Min(2)] private float holdDuration = 33.5f;
        [SerializeField, Min(.5f)] private float departureDuration = .65f;
        [SerializeField, Min(5)] private float distance = 12;
        [SerializeField, Min(1)] private float cubeSize = 1.6f;
        [SerializeField] private float verticalOffset = 0f;
        [SerializeField] private Material hullMaterial;
        [SerializeField] private Material trailMaterial;
        [SerializeField] private Material hazeMaterial, rippleMaterial, interferenceMaterial;
        [Header("Sound")]
        [SerializeField] private AudioClip powerFailure, presence, powerReturn, arrivalSound, departureSound, alienRoar, hullRumble;
        [SerializeField, Range(0, .5f)] private float volume = .22f;
        private ShipPowerInterruption power;
        private GameManager game;
        private EventManager events;
        private bool previousSuspended, ownsSuspension, started, finished, departing, returning, paused, revealed, preparingDeparture;
        private Transform cube;
        private Vector3 origin, outward, sideways, departureOrigin;
        private Quaternion rotation;
        private AudioSource sound, drone, roar, rumble, engine;
        private AudioLowPassFilter roarFilter, engineFilter;
        private const float EngineAndRoarLevel = .55f;
        private float roarGain = .32f, bassGain = .4f;
        private float pressureLoad, counterThrust, braceOffset, braceVelocity;
        private DerelictResonance resonance;
        private bool roarStarted, firstImpact;
        private int restartAttempt;
        private DerelictWindowEffects windowEffects;
        private MaterialPropertyBlock hullProperties;
        private Renderer hullRenderer;
        private float elapsed;
        public string Stage { get; private set; } = "Idle";
        public float PowerLevel => power == null ? 1 : power.Level;
        public Transform Cube => cube;
        public float VisorResponse(Vector2 viewport) => resonance == null ? 0 : resonance.VisorResponse(viewport);

        public static bool TryStartNavigation(Transform source)
        {
            if (PowerInterrupted || source == null || source.gameObject.scene.name != TerminalShipIntro.ShipScene ||
                TerminalShipIntro.BlocksInput || TerminalPause.BlocksGameplayInput || Time.timeScale <= 0) return false;
            var manager = FindFirstObjectByType<EventManager>();
            var run = manager == null ? null : manager.GetComponent<GameManager>();
            if (run == null || (run.Phase != GameManager.GamePhase.SystemExploration && run.Phase != GameManager.GamePhase.SystemComplete)) return false;
            if (manager.Suspended || FindWindow(source.gameObject.scene) == null || Camera.main == null) return false;
            var definition = Resources.Load<GameEventDefinition>("DerelictShip");
            return definition != null && manager.TryPlaySpecific(definition, TriggerId, source);
        }

        public static Renderer FindWindow(Scene scene)
        {
            foreach (var renderer in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                if (renderer.gameObject.scene == scene && renderer.name.StartsWith("HatchWindow") &&
                    renderer.transform.parent != null && renderer.transform.parent.name == "frontwindow") return renderer;
            return null;
        }

        public void Begin(GameEventContext context)
        {
            if (started || Active != null) { Destroy(gameObject); return; }
            var scene = context.Source != null ? context.Source.gameObject.scene : SceneManager.GetActiveScene();
            var window = FindWindow(scene);
            var camera = Camera.main;
            if (window == null || camera == null || hullMaterial == null) { Destroy(gameObject); return; }
            SceneManager.MoveGameObjectToScene(gameObject, scene);
            game = FindFirstObjectByType<GameManager>();
            events = game == null ? null : game.GetComponent<EventManager>();
            if (events != null) { previousSuspended = events.Suspended; events.Suspended = true; ownsSuspension = true; }
            if (game != null) { game.RunStarted += Finish; game.PhaseChanged += PhaseChanged; }
            started = true;
            Active = this;
            power = new ShipPowerInterruption(window, camera, interferenceMaterial);
            var bounds = window.bounds;
            outward = bounds.size.x < bounds.size.z ? Vector3.right : Vector3.forward;
            if (Vector3.Dot(outward, bounds.center - camera.transform.position) < 0) outward = -outward;
            sideways = Vector3.Cross(Vector3.up, outward).normalized;
            // Place the encounter in the window from the navigation player's initial viewpoint.
            // The position stays in world space after arrival; it does not follow the camera.
            Vector3 sightline = (bounds.center - camera.transform.position).normalized;
            float forward = Mathf.Max(.5f, Vector3.Dot(sightline, outward));
            origin = bounds.center + sightline * (distance / forward) + Vector3.up * verticalOffset;
            transform.position = bounds.center;
            cube = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
            cube.name = "Derelict hull";
            cube.SetParent(transform, true);
            Destroy(cube.GetComponent<Collider>());
            cube.position = origin;
            cube.localScale = Vector3.one * cubeSize;
            rotation = Quaternion.LookRotation(outward) * Quaternion.Euler(14, 29, 7);
            cube.rotation = rotation;
            cube.GetComponent<Renderer>().sharedMaterial = hullMaterial;
            cube.gameObject.SetActive(false);
            windowEffects = gameObject.AddComponent<DerelictWindowEffects>();
            windowEffects.Configure(bounds.center, outward, hazeMaterial);
            hullProperties = new MaterialPropertyBlock();
            hullRenderer = cube.GetComponent<Renderer>();
            var trail = cube.gameObject.AddComponent<TrailRenderer>();
            trail.sharedMaterial = trailMaterial;
            trail.time = .65f;
            trail.startWidth = .08f;
            trail.endWidth = 0;
            trail.minVertexDistance = .25f;
            trail.startColor = new Color(.32f, .42f, .48f, .22f);
            trail.endColor = new Color(.08f, .12f, .18f, 0);
            trail.emitting = false;
            sound = MakeSource("Power relay", 0);
            drone = MakeSource("Derelict resonance", .7f);
            drone.clip = presence;
            drone.loop = true;
            drone.pitch = 1f;
            drone.volume = 0;
            drone.Play();
            rumble=MakeSource("Hull vibration",.1f);
            rumble.clip=hullRumble;
            rumble.volume = EngineAndRoarLevel * bassGain;
            rumble.pitch=.78f;
            roar = MakeSource("Hull resonance", .25f);
            roar.clip = alienRoar;
            roar.volume = EngineAndRoarLevel * roarGain;
            roar.pitch = .78f;
            roarFilter=roar.gameObject.AddComponent<AudioLowPassFilter>();
            roarFilter.cutoffFrequency=5000;
            var reverb = roar.gameObject.AddComponent<AudioReverbFilter>();
            reverb.reverbPreset = AudioReverbPreset.User;
            reverb.dryLevel = 0; reverb.room = -1400; reverb.roomHF = -2200;
            reverb.decayTime = 2.8f; reverb.decayHFRatio = .45f;
            reverb.reflectionsLevel = -1600; reverb.reverbLevel = -1400;
            engine = MakeSource("Departure engine", .25f);
            engine.clip = departureSound;
            engine.volume = 0;
            engineFilter = engine.gameObject.AddComponent<AudioLowPassFilter>();
            engineFilter.cutoffFrequency = 700;
            var engineReverb = engine.gameObject.AddComponent<AudioReverbFilter>();
            engineReverb.reverbPreset = AudioReverbPreset.User;
            engineReverb.dryLevel = 0; engineReverb.room = -1800; engineReverb.roomHF = -2600;
            engineReverb.decayTime = 2.4f; engineReverb.decayHFRatio = .35f;
            engineReverb.reflectionsLevel = -2000; engineReverb.reverbLevel = -1800;
            resonance = gameObject.AddComponent<DerelictResonance>();
            resonance.Configure(roar, rippleMaterial, camera, bounds.center);
            Play(powerFailure, .75f);
            Stage = "Power failure";
        }

        private AudioSource MakeSource(string label, float spatial)
        {
            var source = new GameObject(label).AddComponent<AudioSource>();
            source.transform.SetParent(transform, false);
            source.playOnAwake = false;
            source.spatialBlend = spatial;
            source.dopplerLevel = 0;
            source.minDistance = 5;
            source.maxDistance = 35;
            var mixer = Resources.Load<AudioMixer>("SilentSunsAudio");
            var groups = mixer == null ? null : mixer.FindMatchingGroups("FX");
            if (groups != null && groups.Length > 0) source.outputAudioMixerGroup = groups[0];
            return source;
        }

        private void Play(AudioClip clip, float pitch)
        {
            sound.clip = clip;
            sound.pitch = pitch;
            sound.volume = volume;
            if (clip != null) sound.Play();
        }

        private void Update()
        {
            if (!started || finished) return;
            bool hold = Time.timeScale <= 0 || TerminalPause.BlocksGameplayInput;
            if (hold != paused)
            {
                paused = hold;
                windowEffects.SetPaused(hold);
                if (hold) { sound.Pause(); drone.Pause(); roar.Pause(); rumble.Pause(); engine.Pause(); }
                else { sound.UnPause(); drone.UnPause(); roar.UnPause(); rumble.UnPause(); engine.UnPause(); }
            }
            if (hold) return;
            elapsed += Time.deltaTime;
            float arrival = 1.45f, departure = arrival + holdDuration, restore = departure + departureDuration + 2.2f;
            if (elapsed >= 2.6f && !roarStarted) { roarStarted = true; roar.Play(); rumble.Play(); EquipmentCaption.Play("A low roar builds through the hull"); resonance.BeginRoar(); }
            float level = 0;
            if (elapsed < .6f)
                level = GamePreferences.SteadyLights ? 1 - elapsed / .6f : elapsed < .18f ? Mathf.Lerp(1, .12f, elapsed / .18f) : elapsed < .31f ? .38f : Mathf.Lerp(.15f, 0, (elapsed - .31f) / .29f);
            if (elapsed >= arrival && !revealed)
            { revealed = true; cube.gameObject.SetActive(true); Stage = "Contact"; Play(arrivalSound, 1); }
            if (elapsed >= arrival && elapsed < departure)
            {
                float t = Mathf.Min(elapsed - arrival, holdDuration - 2.7f);
                float notice = Mathf.SmoothStep(0, 1, t / 5.5f);
                float reconsider = Mathf.SmoothStep(0, 1, (t - 6.2f) / 4.2f);
                float motion = GamePreferences.ReducedMotion ? .25f : 1;
                float inspect = Mathf.SmoothStep(0, 1, (t - 12f) / 5f);
                float withdraw = Mathf.SmoothStep(0, 1, (t - 23f) / 3f);
                float strain = resonance.PeaksPlayed >= 5 ? Mathf.SmoothStep(0, 1, resonance.WaveAge / .45f) : 0;
                float vibration = resonance.Strength * motion * (1 - strain);
                Vector3 tremor = (sideways * Mathf.Sin(elapsed * 43) + Vector3.up * Mathf.Sin(elapsed * 31)) * (.035f * vibration);
                float charge = Mathf.SmoothStep(0, 1, (elapsed - departure + 2.7f) / 2.7f);
                // Pressure pushes toward escape; delayed counterthrust tries to recover the hold.
                pressureLoad = Mathf.Lerp(pressureLoad, resonance.Strength * strain, 1 - Mathf.Exp(-Time.deltaTime * 9));
                counterThrust = Mathf.Lerp(counterThrust, pressureLoad, 1 - Mathf.Exp(-Time.deltaTime * 2.8f));
                float displacement = .52f * pressureLoad - .38f * counterThrust + .16f * charge * strain;
                braceOffset = Mathf.SmoothDamp(braceOffset, displacement, ref braceVelocity, .12f, 2f, Time.deltaTime);
                Vector3 forceDirection = (sideways + outward * .35f + Vector3.up * .12f).normalized;
                cube.position = origin + (Vector3.up * Mathf.Sin(t * .55f) * .12f +
                    sideways * (.22f * Mathf.Sin(t * .38f)) - outward * (notice * .6f - reconsider * .25f + inspect * .9f - withdraw * .35f)) * motion +
                    tremor + forceDirection * (braceOffset * motion);
                float lean = (-10f * pressureLoad + 7f * counterThrust - 5f * charge * strain) * motion;
                cube.rotation = rotation * Quaternion.Euler(
                    (-12 * notice + 20 * reconsider - 19 * inspect + 7 * withdraw) * motion,
                    (-35 * notice + 52 * reconsider - 35 * inspect + 13 * withdraw + 4*Mathf.Sin(t*.24f)*reconsider) * motion,
                    (-8 * notice + 12 * reconsider - 11 * inspect) * motion) * Quaternion.Euler(
                    Mathf.Sin(elapsed * 37) * vibration + lean * .3f,
                    -lean * .25f,
                    .7f * Mathf.Sin(elapsed * 29) * vibration + lean);
            }
            if (elapsed >= departure - 8f && !preparingDeparture)
            { preparingDeparture = true; Stage = "Pressure rising"; engine.Play(); }
            if (elapsed >= departure && !departing)
            { departing = true; departureOrigin = cube.position; resonance.BeginDeparture(departureOrigin,sideways*95+outward*120+Vector3.up*16); Stage = "Departure"; cube.GetComponent<TrailRenderer>().emitting = true; }
            if (departing && elapsed < restore)
            {
                float t = Mathf.Clamp01((elapsed - departure) / departureDuration);
                cube.position = departureOrigin + sideways * (t * t * 95) + outward * (t * t * 120) + Vector3.up * (t * t * 16);
                if (t >= 1) cube.gameObject.SetActive(false);
            }
            if (elapsed >= restore)
            {
                float recovery = elapsed - restore;
                if (!returning) { returning = true; Stage = "Power restart attempts"; }
                int attempt = recovery >= 2.1f ? 3 : recovery >= 1.05f ? 2 : 1;
                if (attempt > restartAttempt)
                {
                    restartAttempt = attempt;
                    Play(attempt == 3 ? powerReturn : powerFailure, attempt == 3 ? .85f : .6f);
                }
                if (GamePreferences.SteadyLights) level = Mathf.SmoothStep(0, 1, recovery / 4.8f);
                else if (recovery < 2.1f)
                {
                    float local = recovery - (attempt == 2 ? 1.05f : 0);
                    level = Mathf.Sin(Mathf.Clamp01(local / .65f) * Mathf.PI) * (attempt == 2 ? .28f : .14f);
                }
                else { Stage = "Power recovery"; level = Mathf.SmoothStep(0, 1, (recovery - 2.1f) / 2.7f); }
                if (recovery >= 4.8f) { Finish(); return; }
            }
            power.SetLevel(level);
            float approach = Mathf.SmoothStep(0, 1, (elapsed - .8f) / 1.15f);
            float breathe = GamePreferences.ReducedMotion ? 1 : 1 + .07f * Mathf.Sin((elapsed - arrival) * 1.4f);
            float tension = Mathf.SmoothStep(0, 1, (elapsed - departure + 1.3f) / 1.3f);
            float leaving = Mathf.Clamp01((elapsed - departure) / .85f);
            float arrivalPush = Mathf.Exp(-Mathf.Pow((elapsed - arrival - .35f) / .4f, 2));
            float illumination = approach * (breathe + arrivalPush * .55f + tension * .85f) * (1 - Mathf.SmoothStep(0, 1, leaving));
            if(departing) illumination=Mathf.Max(illumination,.55f*(1-Mathf.SmoothStep(0,1,(elapsed-departure-1.8f)/1.3f)));
            windowEffects.SetStrength(illumination, preparingDeparture ? Mathf.Clamp01((elapsed - departure + 1.3f) / 2) : 0);
            float roarDistance = Mathf.Clamp01((elapsed - departure) / .85f);
            float travel = departing ? Vector3.Distance(cube.position,departureOrigin) : 0;
            float audible = Mathf.Pow(1-roarDistance,2) / (1+travel*.3f);
            // Raise each pass during its quiet onset, keeping bass locked to the recorded roar.
            float pass = Mathf.Clamp01((resonance.PeaksPlayed - 1) / 4f);
            roarGain = Mathf.MoveTowards(roarGain, Mathf.Lerp(.32f, .85f, pass), Time.deltaTime * .6f);
            bassGain = Mathf.MoveTowards(bassGain, Mathf.Lerp(.4f, 1f, pass), Time.deltaTime * .8f);
            float waveArrival = resonance.ArrivalProgress;
            roar.volume = EngineAndRoarLevel * roarGain * audible * Mathf.Lerp(.1f, 1, waveArrival);
            rumble.volume = EngineAndRoarLevel * bassGain * audible * Mathf.Lerp(.06f, 1, Mathf.Pow(waveArrival, 1.35f));
            float spool = Mathf.SmoothStep(0, 1, (elapsed - departure + 8f) / 8f);
            float engineTail = 1 - Mathf.SmoothStep(0, 1, (elapsed - departure) / 2.1f);
            engine.volume = EngineAndRoarLevel * Mathf.Lerp(.025f, Mathf.Lerp(.58f, .8f, Mathf.SmoothStep(0, 1, (elapsed - departure) / .12f)), spool * spool) * engineTail * (1 - resonance.Strength * .3f);
            engine.panStereo = departing ? Mathf.SmoothStep(0, .65f, (elapsed - departure) / .7f) : 0;
            engineFilter.cutoffFrequency = Mathf.Lerp(700, 4200, spool) * Mathf.Lerp(1, .25f, 1 - engineTail);
            roarFilter.cutoffFrequency = Mathf.Lerp(5000,350,roarDistance);
            resonance.Tick(Time.deltaTime,audible,!departing);
            // The pressure front crosses the cabin 1.45 s after the roar begins.
            // Use simulation time so muted audio and reduced motion have identical consequences.
            if (roarStarted && !firstImpact && !departing && elapsed >= 2.6f + 1.45f)
            {
                firstImpact = true;
                if (game && game.Resources) game.Resources.TryRadiatorLeak();
            }
            power.SetInterference(resonance,audible);
            windowEffects.SetResonance(resonance.RedPulse, elapsed, pass);
            hullProperties.SetFloat("_Presence", Mathf.SmoothStep(0, 1, (elapsed - arrival) / .65f));
            hullProperties.SetFloat("_Signal", resonance.Strength);
            hullProperties.SetFloat("_Age", elapsed);
            hullRenderer.SetPropertyBlock(hullProperties);
            drone.volume = volume * .7f * approach * (1 - Mathf.Clamp01((elapsed - departure) / 1.2f));
            drone.pitch = 1 - tension * .12f;
            if (sound.clip != null)
            {
                float fade = Mathf.Clamp01(sound.time / .07f) * Mathf.Clamp01((sound.clip.length - sound.time) / .3f);
                if (!revealed) fade *= Mathf.Clamp01((arrival - elapsed) / .3f);
                sound.volume = volume * fade;
            }
        }

        private void PhaseChanged(GameManager.GamePhase phase)
        {
            if (phase != GameManager.GamePhase.SystemExploration && phase != GameManager.GamePhase.SystemComplete) Finish();
        }
        public void Finish()
        {
            if (finished) return;
            finished = true;
            Stage = "Complete";
            power?.Dispose();
            power = null;
            if (game != null) { game.RunStarted -= Finish; game.PhaseChanged -= PhaseChanged; }
            if (events != null && ownsSuspension) events.Suspended = previousSuspended;
            if (Active == this) Active = null;
            if (sound != null) sound.Stop();
            if (drone != null) drone.Stop();
            if (roar != null) roar.Stop();
            if (rumble != null) rumble.Stop();
            if (engine != null) engine.Stop();
            Destroy(gameObject);
        }
        private void OnDisable() { if (started) Finish(); }
        private void OnDestroy() { if (started) Finish(); }
    }
}
