using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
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
        [SerializeField] private GameObject hullModel;
        [SerializeField, Range(.25f, 1f)] private float windowCoverage = .60f;
        [SerializeField] private float verticalOffset = 0f;
        [SerializeField] private Material hullMaterial;
        [Tooltip("Chance of the signal resolving into an eye during the crossing.")]
        [SerializeField, Range(0,1)] private float apparitionChance = .2f;
        [SerializeField] private Material hazeMaterial, rippleMaterial, interferenceMaterial;
        [Header("Sound")]
        [SerializeField] private AudioClip powerFailure, presence, powerReturn, arrivalSound, departureSound, alienRoar, hullRumble;
        [SerializeField, Range(0, .5f)] private float volume = .22f;
        private ShipPowerInterruption power;
        private GameManager game;
        private EventManager events;
        private bool previousSuspended, ownsSuspension, started, finished, departing, returning, paused, revealed, preparingDeparture;
        private Transform hull;
        private Vector3 origin, outward, sideways, departureOrigin;
        private Quaternion rotation, heading;
        private Camera playerView;
        private Vector3 course, intercept;
        [SerializeField, Min(20f)] private float hullLength = 68f;
        private const float GlassClearance = 8.5f;
        private float PassTime => (halfLength-stern) * departureDuration / (2f*GlassClearance);
        private float halfLength, passageAge = -1;
        private Renderer echo;
        private Material echoMaterial;
        private float stern;
        private AudioSource crossing;
        private Light wakeLight;
        private AudioClip signalSound, snap;
        private bool crossed, apparition;
        private static readonly System.Random encounterRoll = new System.Random();
        private AudioSource sound, drone, roar, rumble, engine;
        private AudioLowPassFilter roarFilter, engineFilter;
        private const float EngineAndRoarLevel = .55f;
        private float roarGain = .32f, bassGain = .4f;
        private DerelictResonance resonance;
        private bool roarStarted, firstImpact;
        private int restartAttempt;
        private DerelictWindowEffects windowEffects;
        private MaterialPropertyBlock hullProperties;
        private Renderer hullRenderer;
        private float elapsed;
        public string Stage { get; private set; } = "Idle";
        public float PowerLevel => power == null ? 1 : power.Level;
        public Transform Cube => hull;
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
            // Both rims are named HatchWindow. Keep the audio source and the
            // encounter on the same rim regardless of renderer enumeration order.
            Renderer window = null;
            foreach (var renderer in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                var t = renderer.transform;
                if (renderer.gameObject.scene != scene || !renderer.name.StartsWith("HatchWindow") ||
                    !t.parent || t.parent.name != "frontwindow") continue;
                if (!window || t.GetSiblingIndex() < window.transform.GetSiblingIndex()) window = renderer;
            }
            return window;
        }

        public void Begin(GameEventContext context)
        {
            if (started || Active != null) { Destroy(gameObject); return; }
            var scene = context.Source != null ? context.Source.gameObject.scene : SceneManager.GetActiveScene();
            var window = FindWindow(scene);
            var camera = Camera.main;
            if (window == null || camera == null || hullMaterial == null || hullModel == null) { Destroy(gameObject); return; }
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
            // Frame first contact by changing distance. The vessel stays at its physical size.
            float aperture = Mathf.Max(bounds.size.x, bounds.size.z);
            float eyeDistance = Mathf.Max(1f, Vector3.Distance(bounds.center, camera.transform.position));
            float standOff = eyeDistance * (hullLength / Mathf.Max(.1f, aperture * windowCoverage) - 1);
            float nearLimit = Mathf.Max(distance/forward, hullLength*.72f);
            float farLimit = Mathf.Max(nearLimit, camera.farClipPlane-eyeDistance-hullLength*.6f);
            origin = bounds.center + sightline * Mathf.Clamp(standOff,nearLimit,farLimit) + Vector3.up * verticalOffset;
            transform.position = bounds.center;
            hull = Instantiate(hullModel, origin, Quaternion.identity, transform).transform;
            hull.name = "Derelict hull";
            hullRenderer = hull.GetComponentInChildren<MeshRenderer>();
            hull.localScale *= hullLength / Mathf.Max(.01f, hullRenderer.bounds.size.x);
            playerView = camera;
            // The model pivot is offset from the midpoint. Use the actual bow and stern.
            var limits = hullRenderer.localBounds;
            float End(float x) => hull.InverseTransformPoint(hullRenderer.transform.TransformPoint(
                new Vector3(x, limits.center.y, limits.center.z))).x * hull.lossyScale.x;
            halfLength = End(limits.max.x);
            stern = End(limits.min.x);
            // The imported bow points along local +X. Aim through the hatch once, even if the player walks away.
            // A shallow crossing angle keeps the flank moving past the bridge.
            course = Quaternion.AngleAxis(16f, Vector3.up) * (bounds.center - origin).normalized;
            // Aim local +X along the full three-dimensional path, including the slope to the hatch.
            heading = Quaternion.LookRotation(course, Vector3.up) * Quaternion.Euler(0,-90,0);
            // Let the starboard plating cut through the bridge rather than putting
            // both ships on the same centreline for the length of the flyby.
            Vector3 crossingPoint = bounds.center - (heading * Vector3.forward) * (hullLength * .090f)
                - (heading * Vector3.up) * (hullLength * .026f);
            intercept = crossingPoint - course * (halfLength + GlassClearance);
            rotation = Quaternion.LookRotation(outward) * Quaternion.Euler(-12, 24, 7);
            hull.rotation = rotation;
            hullRenderer.sharedMaterial = hullMaterial;
            hull.gameObject.SetActive(false);
            windowEffects = gameObject.AddComponent<DerelictWindowEffects>();
            windowEffects.Configure(bounds.center, outward, hazeMaterial);
            hullProperties = new MaterialPropertyBlock();
            // Switch the entire mesh at bow contact, including the portion visible through the glass.
            echoMaterial = new Material(hullMaterial) { name = "Spectral wake", renderQueue = 3001 };
            echoMaterial.SetInt("_DepthTest", (int)UnityEngine.Rendering.CompareFunction.Always);
            echoMaterial.SetInt("_DepthWrite", 0);
            echoMaterial.SetFloat("_Echo", 1);
            echoMaterial.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
            var shell = new GameObject("Transiting hull");
            shell.transform.SetParent(hullRenderer.transform, false);
            shell.AddComponent<MeshFilter>().sharedMesh = hullRenderer.GetComponent<MeshFilter>().sharedMesh;
            echo = shell.AddComponent<MeshRenderer>();
            echo.sharedMaterial = echoMaterial;
            echo.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            echo.receiveShadows = false;
            echo.enabled = false;
            outlinePass = new OutlinePass(hullRenderer, hullMaterial);
            contactPass = new ContactPass(echo, echoMaterial);
            RenderPipelineManager.beginCameraRendering += DrawContacts;
            hullProperties.SetVector("_Course", course);
            wakeLight = new GameObject("Light from passing hull").AddComponent<Light>();
            wakeLight.transform.SetParent(transform, false);
            wakeLight.type = LightType.Point;
            wakeLight.range = 7f;
            wakeLight.color = new Color(.32f,.67f,.79f);
            wakeLight.shadows = LightShadows.None;
            wakeLight.intensity = 0;
            crossing = MakeSource("Pressure inversion", 0);
            crossing.volume = volume;
            snap = Resources.Load<AudioClip>("SurfaceFX/ArcBurst");
            signalSound = Resources.Load<AudioClip>("SuitVoice/Wheeze");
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
            GetComponent<DerelictRipple>().SetHull(hullRenderer);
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
                if (hold) { sound.Pause(); drone.Pause(); roar.Pause(); rumble.Pause(); engine.Pause(); crossing.Pause(); }
                else { sound.UnPause(); drone.UnPause(); roar.UnPause(); rumble.UnPause(); engine.UnPause(); crossing.UnPause(); }
            }
            if (hold) return;
            elapsed += Time.deltaTime;
            float arrival = 1.45f, departure = arrival + holdDuration, restore = departure + departureDuration + PassTime + 1.35f;
            if (elapsed >= 2.6f && !roarStarted) { roarStarted = true; roar.Play(); rumble.Play(); EquipmentCaption.Play("A low roar builds through the hull"); resonance.BeginRoar(); }
            float level = 0;
            if (elapsed < .6f)
                level = GamePreferences.SteadyLights ? 1 - elapsed / .6f : elapsed < .18f ? Mathf.Lerp(1, .12f, elapsed / .18f) : elapsed < .31f ? .38f : Mathf.Lerp(.15f, 0, (elapsed - .31f) / .29f);
            if (elapsed >= arrival && !revealed)
            { revealed = true; hull.gameObject.SetActive(true); Stage = "Contact"; Play(arrivalSound, 1); }
            if (elapsed >= arrival && elapsed < departure)
            {
                float t = elapsed - arrival;
                float motion = GamePreferences.ReducedMotion ? .2f : 1;
                float advance = Mathf.SmoothStep(0, 1, t / holdDuration);
                float turn = Mathf.SmoothStep(0, 1, (advance - .12f) / .67f);
                float close = Mathf.SmoothStep(0, 1, (advance - .31f) / .64f);
                float drift = motion * (1 - turn);
                var cant = Quaternion.Euler(-5 * Mathf.Sin(t * .36f), -18 * Mathf.Sin(t * .26f), -5 * Mathf.Sin(t * .29f));
                var idle = rotation * Quaternion.Slerp(Quaternion.identity, cant, motion);
                hull.rotation = Quaternion.Slerp(idle, heading, turn);
                hull.position = Vector3.Lerp(origin, intercept, close) +
                    (sideways * (.18f * Mathf.Sin(t * .38f)) + Vector3.up * (.11f * Mathf.Sin(t * .55f))) * drift;
                if (!GamePreferences.ReducedMotion && departure - elapsed < 4.8f)
                    Shudder(departure - elapsed);
                hullProperties.SetFloat("_Lock",turn);
            }
            if (elapsed >= departure - 8f && !preparingDeparture)
            { preparingDeparture = true; Stage = "Pressure rising"; engine.Play(); }
            if (elapsed >= departure && !departing)
            {
                departing = true;
                departureOrigin = intercept;
                hull.rotation = heading;
                apparition = !GamePreferences.SteadyLights && encounterRoll.NextDouble() < apparitionChance;
                resonance.BeginDeparture(course, departureDuration, GlassClearance);
                Stage = "Departure";
            }
            if (departing && elapsed < restore)
                Transit(elapsed - departure);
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
            float travel = departing ? Vector3.Distance(hull.position,departureOrigin) : 0;
            float audible = Mathf.Pow(1-roarDistance,2) / (1+travel*.3f);
            // Raise each pass during its quiet onset, keeping bass locked to the recorded roar.
            float pass = Mathf.Clamp01((resonance.PeaksPlayed - 1) / 4f);
            roarGain = Mathf.MoveTowards(roarGain, Mathf.Lerp(.32f, .85f, pass), Time.deltaTime * .6f);
            bassGain = Mathf.MoveTowards(bassGain, Mathf.Lerp(.4f, 1f, pass), Time.deltaTime * .8f);
            float waveArrival = resonance.ArrivalProgress;
            roar.volume = EngineAndRoarLevel * roarGain * audible * Mathf.Lerp(.1f, 1, waveArrival);
            rumble.volume = EngineAndRoarLevel * bassGain * audible * Mathf.Lerp(.06f, 1, Mathf.Pow(waveArrival, 1.35f));
            float spool = Mathf.SmoothStep(0, 1, (elapsed - departure + 8f) / 8f);
            float engineTail = 1 - Mathf.SmoothStep(0, 1, (elapsed - departure - departureDuration - PassTime*.65f) / 1.6f);
            engine.volume = EngineAndRoarLevel * Mathf.Lerp(.025f, Mathf.Lerp(.58f, .8f, Mathf.SmoothStep(0, 1, (elapsed - departure) / .12f)), spool * spool) * engineTail * (1 - resonance.Strength * .3f);
            if (departing)
            {
                if (crossed && apparition && !GamePreferences.SteadyLights)
                    engine.volume *= Mathf.SmoothStep(.21f, 1, passageAge / .68f);
                // Keep the pressure rumble on the closest moving part of the hull.
                float near = playerView ? Vector3.Dot(playerView.transform.position - hull.position,course) : 0;
                engine.transform.position = hull.position + course * Mathf.Clamp(near,stern,halfLength);
                engine.spatialBlend = Mathf.SmoothStep(.25f, .83f, (elapsed - departure) / departureDuration);
            }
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
            hullProperties.SetFloat("_Fire", resonance.Fire);
            hullProperties.SetFloat("_Age", elapsed);
            hullProperties.SetFloat("_Ignition", Mathf.SmoothStep(0, 1, (elapsed - departure + 1.6f) / 1.6f));
            hullRenderer.SetPropertyBlock(hullProperties);
            if (echo.enabled) echo.SetPropertyBlock(hullProperties);
            drone.volume = volume * .7f * approach * (1 - Mathf.Clamp01((elapsed - departure) / 1.2f));
            drone.pitch = 1 - tension * .12f;
            if (sound.clip != null)
            {
                float fade = Mathf.Clamp01(sound.time / .07f) * Mathf.Clamp01((sound.clip.length - sound.time) / .3f);
                if (!revealed) fade *= Mathf.Clamp01((arrival - elapsed) / .3f);
                sound.volume = volume * fade;
            }
        }

        // Shake the vessel about its own centre, leaving the pilot and the flight path steady.
        private void Shudder(float remaining)
        {
            float t = 4.8f - remaining;
            float strain = Mathf.SmoothStep(0, 1, t / 4.55f) * Mathf.SmoothStep(0, 1, remaining / .115f);
            float beat = 2 * Mathf.PI * (2.6f*t + .34f*t*t);
            float yaw = Mathf.Sin(beat) + .34f*Mathf.Sin(beat*1.41f);
            float pitch = Mathf.Sin(beat*.79f + 1.1f) + .28f*Mathf.Sin(beat*1.72f);
            float roll = Mathf.Sin(beat*.57f + .4f);
            hull.position += strain * (sideways * (.074f*yaw) + Vector3.up * (.055f*pitch)
                + course * (.086f*Mathf.Sin(beat*.42f)));
            hull.rotation *= Quaternion.Euler(strain * new Vector3(2.7f*roll, 1.17f*yaw, 1.05f*pitch));
        }

        private void Transit(float age)
        {
            float t = age / departureDuration;
            // Match the velocity at glass contact, then coast through the cabin.
            float travel = GlassClearance * (t < 1 ? t*t : 2*t-1);
            hull.position = departureOrigin + course * travel;
            float inside = travel - GlassClearance;

            hullRenderer.enabled = inside <= 0;
            echo.enabled = !hullRenderer.enabled && inside < halfLength-stern+32f;
            // The band travels along the moving hull, from bow to aft engines.
            // The vapour and the cabin lighting share this world-space centre.
            float length = halfLength - stern;
            hullProperties.SetVector("_Wake", new Vector4(inside, inside - length, 0f, 0f));
            float aft = Mathf.Clamp(inside * .76f, 0, length * .97f);
            Vector3 centre = hull.position + course * (halfLength - aft);
            var band = new Vector4(centre.x, centre.y, centre.z, length * .14f);
            hullProperties.SetVector("_Band", band);
            // Follow the lit edge on the side closest to the cabin.
            wakeLight.transform.position = centre + (heading * Vector3.forward)*(length*.105f)
                + (heading * Vector3.up)*(length*.043f);
            float lightFade = Mathf.SmoothStep(0,1,inside/3f)*(1-Mathf.SmoothStep(0,1,(inside-length)/12f));
            wakeLight.intensity = lightFade * (GamePreferences.SteadyLights ? .45f : 1.65f);
            float pupil = apparition && !GamePreferences.SteadyLights && passageAge >= 0
                ? 1 - Mathf.SmoothStep(0, 1, (passageAge - .2f) / .22f) : 0;
            hullProperties.SetFloat("_Veil",pupil);
            float energy = Mathf.SmoothStep(0,1,inside/2.2f)*(1-Mathf.SmoothStep(0,1,(inside-length+7f)/15f));
            echoMaterial.SetVector("_SeamTime", new Vector4(elapsed, energy*(1-.77f*pupil),
                GamePreferences.SteadyLights ? 1 : 0, 0));
            hullProperties.SetFloat("_Calm",GamePreferences.SteadyLights ? 1 : 0);
            if (inside >= length+32f) hull.gameObject.SetActive(false);

            // Anchor the interference to the wavefront passing the listener, even when looking away.
            if (!crossed && playerView != null && Vector3.Dot(playerView.transform.position - hull.position,course) <= halfLength)
            {
                crossed = true;
                passageAge = 0;
                bool scare = apparition && !GamePreferences.SteadyLights;
                crossing.pitch = .92f;
                if (scare && snap) crossing.PlayOneShot(snap, .98f);
                if (scare && signalSound) crossing.PlayOneShot(signalSound, 1.9f);
                EquipmentCaption.Play(scare ? "A breath inside the interference" : "The engine rumble passes through the cabin");
            }
            else if (crossed) passageAge += Time.deltaTime;
            resonance.SetTransit(inside, band, passageAge, PassTime, apparition && !GamePreferences.SteadyLights);
        }

        private ContactPass contactPass;

        private OutlinePass outlinePass;

        private void DrawContacts(ScriptableRenderContext context, Camera camera)
        {
            if (camera != playerView || !echo || !echo.gameObject.activeInHierarchy ||
                !camera.TryGetComponent<UniversalAdditionalCameraData>(out var data)) return;
            if (echo.enabled) data.scriptableRenderer.EnqueuePass(contactPass);
            else if (hullRenderer.enabled && resonance.Fire > .002f)
                data.scriptableRenderer.EnqueuePass(outlinePass);
        }

        // Keep the nearest visible plating in a small depth image. The window
        // and instruments are tested separately at the refracted sample.
        private sealed class OutlinePass : ScriptableRenderPass
        {
            private static readonly int Field = Shader.PropertyToID("_DerelictProfile");
            private readonly Renderer hull;
            private readonly Material material;
            private sealed class Draw { public OutlinePass pass; }

            public OutlinePass(Renderer hull, Material material)
            {
                this.hull = hull;
                this.material = material;
                renderPassEvent = RenderPassEvent.AfterRenderingSkybox;
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var camera = frame.Get<UniversalCameraData>().cameraTargetDescriptor;
                int height = Mathf.Min(720, camera.height);
                int width = Mathf.Max(1, Mathf.RoundToInt((float)camera.width * height / camera.height));
                var profile = graph.CreateTexture(new TextureDesc(width, height)
                {
                    colorFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.R16_SFloat,
                    clearBuffer = true, clearColor = Color.clear, name = "Derelict profile"
                });
                using var pass = graph.AddRasterRenderPass<Draw>("Derelict profile", out var draw);
                draw.pass = this;
                pass.SetRenderAttachment(profile, 0);
                pass.SetGlobalTextureAfterPass(profile, Field);
                pass.SetRenderFunc(static (Draw d, RasterGraphContext ctx) =>
                    ctx.cmd.DrawRenderer(d.pass.hull, d.pass.material, 0, 4));
            }
        }

        // Only the crossing needs a distance field. Seed it from actual intersections
        // with the opaque room, then propagate the nearest seed beyond each triangle.
        private sealed class ContactPass : ScriptableRenderPass
        {
            private readonly Renderer shell;
            private readonly Material material;
            private readonly MaterialPropertyBlock properties = new MaterialPropertyBlock();
            private static readonly int Field = Shader.PropertyToID("_SeamField");
            private static readonly int Step = Shader.PropertyToID("_SeamStep");

            public ContactPass(Renderer shell, Material material)
            {
                this.shell = shell;
                this.material = material;
                renderPassEvent = RenderPassEvent.AfterRenderingTransparents;
                ConfigureInput(ScriptableRenderPassInput.Depth);
            }

            private sealed class Draw
            {
                public ContactPass effect;
                public TextureHandle input;
                public int step;
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var resources = frame.Get<UniversalResourceData>();
                if (!resources.cameraDepthTexture.IsValid()) return;
                var camera = frame.Get<UniversalCameraData>().cameraTargetDescriptor;
                int height = Mathf.Min(360, (camera.height + 2) / 3);
                int width = Mathf.Max(1, Mathf.RoundToInt((float)camera.width * height / camera.height));
                var desc = new TextureDesc(width, height)
                {
                    colorFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.R16G16B16A16_SFloat,
                    clearBuffer = true, clearColor = Color.clear, name = "Hull contact"
                };
                material.SetVector("_SeamSize", new Vector4(width, height, 1f / width, 1f / height));
                var seeds = graph.CreateTexture(desc);
                using (var pass = graph.AddRasterRenderPass<Draw>("Hull intersections", out var draw))
                {
                    draw.effect = this;
                    pass.UseTexture(resources.cameraDepthTexture);
                    pass.SetRenderAttachment(seeds, 0);
                    pass.SetRenderFunc(static (Draw d, RasterGraphContext ctx) =>
                        ctx.cmd.DrawRenderer(d.effect.shell, d.effect.material, 0, 1));
                }
                desc.clearBuffer = false;
                desc.name = "Nearest hull seam";
                for (int step = Mathf.NextPowerOfTwo(Mathf.CeilToInt(height * .12f)); step >= 0; step >>= 1)
                {
                    bool composite = step == 0;
                    var output = composite ? resources.activeColorTexture : graph.CreateTexture(desc);
                    using var pass = graph.AddRasterRenderPass<Draw>(composite ? "Cyan fire" : "Spread hull seams", out var draw);
                    draw.effect = this;
                    draw.input = seeds;
                    draw.step = step;
                    pass.UseTexture(seeds);
                    if (composite) pass.UseTexture(resources.cameraDepthTexture);
                    pass.SetRenderAttachment(output, 0, composite ? AccessFlags.ReadWrite : AccessFlags.WriteAll);
                    pass.SetRenderFunc(static (Draw d, RasterGraphContext ctx) =>
                    {
                        var props = d.effect.properties;
                        props.SetTexture(Field, (Texture)d.input);
                        props.SetFloat(Step, d.step);
                        ctx.cmd.DrawProcedural(Matrix4x4.identity, d.effect.material, d.step == 0 ? 3 : 2,
                            MeshTopology.Triangles, 3, 1, props);
                    });
                    if (composite) break;
                    seeds = output;
                }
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
            RenderPipelineManager.beginCameraRendering -= DrawContacts;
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
            if (crossing != null) crossing.Stop();
            if (echoMaterial != null) Destroy(echoMaterial);
            Destroy(gameObject);
        }
        private void OnDisable() { if (started) Finish(); }
        private void OnDestroy() { if (started) Finish(); }
    }
}
