using System.Collections;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using TMPro;
using SilentSuns.Menu;
using UnityEngine.InputSystem;

public class Lander : MonoBehaviour
{
    public Button landerButton;
    [SerializeField] private FieldMechanism landingGear;
    private LandingGearStation station;
    public PlanetManager planetManager;
    public TextMeshPro statusText;
    public LanderSurface surfaceLander;

    [SerializeField] private MeshRenderer[] cabinSections = {};
    [SerializeField] private GameObject landingWalkways;
    private GameObject deployedWalkways;
    private static Lander landedCabin;

    internal static bool IsWalkway(Collider surface) =>
        landedCabin && landedCabin.deployedWalkways && surface &&
        surface.transform.IsChildOf(landedCabin.deployedWalkways.transform);

    public static bool Shelters(Vector3 point)
    {
        if (!landedCabin) return false;
        foreach (var section in landedCabin.cabinSections)
            if (section && section.gameObject.activeInHierarchy &&
                section.localBounds.Contains(section.transform.InverseTransformPoint(point))) return true;
        return false;
    }

    private void SetCabinLanded(bool landed)
    {
        if (landed && landingWalkways && !deployedWalkways)
            deployedWalkways = Instantiate(landingWalkways, transform, false);
        if (deployedWalkways) deployedWalkways.SetActive(landed);
        SurveyLocker.Deploy(landed ? deployedWalkways : null);
        if (landed) landedCabin = this;
        else if (landedCabin == this) landedCabin = null;
        foreach (var section in cabinSections)
        {
            if (!section) continue;
            var obstacle = section.GetComponent<UnityEngine.AI.NavMeshObstacle>();
            if (!obstacle && landed)
            {
                obstacle = section.gameObject.AddComponent<UnityEngine.AI.NavMeshObstacle>();
                obstacle.shape = UnityEngine.AI.NavMeshObstacleShape.Box;
                obstacle.center = section.localBounds.center;
                obstacle.size = section.localBounds.size;
                obstacle.carving = true;
                obstacle.carveOnlyStationary = false;
            }
            if (obstacle) obstacle.enabled = landed;
        }
    }

    [Header("Launch")]
    [SerializeField] private bool requireObjectivesToReturn = true;
    [SerializeField] private string serviceDirections = "Use Suit Maintenance in Living Quarters";
    [SerializeField, Min(0f)] private float launchDelay = 3f;

    [Header("Lander sounds")]
    [SerializeField] private AudioMixerGroup effectsGroup;
    [SerializeField] private AudioClip touchdownSound;
    [SerializeField] private AudioClip launchSound;
    [SerializeField] private AudioClip dockingSound;
    private AudioSource landerAudio;
    [SerializeField, Min(1f)] private float descentSeconds = 13f;
    [SerializeField, Min(5f)] private float approachHeight = 110f;
    [SerializeField] private Vector2 approachOffset = new Vector2(-14, -36);
    private bool descending;
    private LanderFeedback feedback;

    [Header("Events")]
    public UnityEvent onLanderLand;
    public UnityEvent onObjectivesComplete;
    public UnityEvent onLaunchStarted;
    public UnityEvent onLanderReturn;

    private ObjectiveSystem surfaceObjectives;
    private bool objectivesComplete;
    private bool launching;
    private SilentSuns.Menu.LanderReadout console;
    private PlayerHealth pilot;

    private bool ServiceRequired
    {
        get
        {
            if (!pilot)
            {
                var view = Camera.main;
                if (view) pilot = view.GetComponentInParent<PlayerHealth>();
                if (!pilot) pilot = FindFirstObjectByType<PlayerHealth>();
            }
            return pilot && (pilot.LensDamage > 0 || pilot.Condition != HealthCondition.Good);
        }
    }
    private float nextStatusRefresh;

    private void Awake()
    {
        if (statusText != null)
        {
            statusText.font = SilentSuns.Menu.TerminalUIAssets.Current.font;
            statusText.color = SilentSuns.Menu.TerminalUI.Ink;
            statusText.fontSizeMin = statusText.fontSize * .7f;
            statusText.fontSizeMax = statusText.fontSize;
            statusText.enableAutoSizing = true;
        }
        feedback = gameObject.AddComponent<LanderFeedback>();
        landerAudio = gameObject.AddComponent<AudioSource>();
        landerAudio.playOnAwake = false;
        landerAudio.volume = .55f;
        landerAudio.outputAudioMixerGroup = effectsGroup;
        SceneSwap.SurfaceEntered += HandleSurfaceEntered;
        SceneSwap.ReturnedToShip += HandleReturnedToShip;

        if (landerButton != null)
        {
            console = landerButton.GetComponentInParent<SilentSuns.Menu.LanderReadout>();
            if (console && landingGear)
            {
                var panel = Instantiate(landingGear, console.transform, false);
                panel.transform.localPosition = new Vector3(0,-1.10f,-.085f);
                panel.transform.localScale = Vector3.one * .86f;
                panel.GetComponent<AudioSource>().outputAudioMixerGroup = effectsGroup;
                station = panel.gameObject.AddComponent<LandingGearStation>();
            }
            landerButton.FinishConsoleKey();
            landerButton.onInteracted.AddListener(HandleButtonPress);
        }
    }

    private void OnDestroy()
    {
        SceneSwap.SurfaceEntered -= HandleSurfaceEntered;
        SceneSwap.ReturnedToShip -= HandleReturnedToShip;
        if (landerButton != null)
            landerButton.onInteracted.RemoveListener(HandleButtonPress);
        UnhookObjectives();
    }

    void Update()
    {
        if (Time.unscaledTime >= nextStatusRefresh)
        {
            nextStatusRefresh = Time.unscaledTime + .2f;
            RefreshText();
        }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        CheckDebugKey();
#endif
    }

    private void HandleButtonPress()
    {
        Debug.Log($"Lander: button pressed (idle={SceneSwap.IsIdle}, onSurface={SceneSwap.OnSurface}, " +
                  $"objectivesComplete={objectivesComplete}, launching={launching})", this);

        if (descending || launching) return;
        if (SceneSwap.IsIdle)
            TryLand();
        else if (SceneSwap.OnSurface)
            TryLaunch();
    }

    private void TryLand()
    {
        if (station && (station.Busy || station.Damaged))
        {
            ReleaseButton();
            station.BeginRepair();
            RefreshText();
            return;
        }
        Planet planet = planetManager.CurrentPlanet;
        if (planet == null || !planet.isLandable || !planet.landingReady || SurveyGuidance.MissingScan(planet) != null)
            return;

        objectivesComplete = false;
        StartCoroutine(Descend(planet.surfaceScene));
    }

    private IEnumerator Descend(string scene)
    {
        var load = SceneSwap.PrepareLanding(scene);
        if (load == null) { ReleaseButton(); yield break; }
        descending = true;
        feedback.Begin(false, descentSeconds);
        RefreshText();
        var flight = new LandingApproach(gameObject.scene, cabinSections);
        var start = new Vector3(approachOffset.x, approachHeight, approachOffset.y);
        try
        {
            flight.Move(start);
            yield return load;
            if (!SceneSwap.SurfaceScene.isLoaded) yield break;
            flight.BeginDaylight(SceneSwap.SurfaceScene);
            var view = Camera.main;
            var player = view ? view.GetComponentInParent<PlayerMovement>() : null;
            if (console && player && console.BeginApproach(SceneSwap.SurfaceScene,flight.Site,cabinSections))
            {
                yield return Steer(flight,view,player,start);
                if (console.Course?.Aborted == true)
                {
                    var unload = SceneSwap.AbortLanding();
                    flight.Move(Vector3.zero);
                    if (station) station.Damage();
                    yield return unload;
                    feedback.Arrive(true);
                    PlaySound(dockingSound);
                    yield break;
                }
            }
            else
            {
                // Legacy landers without a scope must still be able to land.
                for (float t = 0; t < descentSeconds; t += Time.deltaTime)
                {
                    float remaining = 1 - t/descentSeconds;
                    flight.Move(start * (remaining * remaining));
                    flight.BlendDaylight(t);
                    yield return null;
                }
            }
        }
        finally
        {
            flight.Move(Vector3.zero);
            flight.BlendDaylight(2);
            descending = false;
            if (!SceneSwap.SurfaceScene.isLoaded)
            {
                if (!console || console.Course?.Aborted != true) feedback.StopFlight();
                if (console) console.EndApproach();
                ReleaseButton();
            }
        }
        SceneSwap.TouchDown();
        if (console) console.ConfirmLanding();
    }

    private IEnumerator Steer(LandingApproach flight, Camera view, PlayerMovement player, Vector3 start)
    {
        var course = new LandingCourse(descentSeconds,Mathf.Atan2(-start.x,-start.z)*Mathf.Rad2Deg);
        var move = TerminalBindings.Controls?.FindAction("Player/Move");
        var body = player.GetComponent<Rigidbody>();
        var lens = view.transform;
        var home = lens.localPosition;
        var aim = lens.localRotation;
        var face = console.transform;
        var clear = Resources.Load<AudioClip>("Trial/band");
        var impact = Resources.Load<AudioClip>("Trial/wrong");
        float elapsed = 0;
        float flare = 0;
        bool pad = false;
        player.SetInstrumentFocus(true);
        if (!body.isKinematic) body.linearVelocity = body.angularVelocity = Vector3.zero;

        void Frame(float weight)
        {
            var centre = face.TransformPoint(0,.083f,-.148f);
            float width = face.TransformVector(Vector3.right*1.106f).magnitude;
            float distance = width / (2*Mathf.Tan(view.fieldOfView*Mathf.Deg2Rad*.5f)*Mathf.Min(view.aspect*.78f,1.66f));
            var eye = centre - face.forward*Mathf.Max(distance,view.nearClipPlane+.08f);
            lens.localPosition = Vector3.Lerp(home,lens.parent.InverseTransformPoint(eye),weight);
            lens.localRotation = Quaternion.Slerp(aim,Quaternion.Inverse(lens.parent.rotation)*face.rotation,weight);
        }

        try
        {
            Vector3 offset = start;
            while (flare < 1)
            {
                if (!SceneSwap.SurfaceScene.isLoaded || !view || !player) yield break;
                if (TerminalPause.BlocksGameplayInput || Time.timeScale==0) {yield return null;continue;}
                float dt = Mathf.Min(.08f,Time.deltaTime);
                elapsed += dt;
                flight.BlendDaylight(elapsed);
                var input = InputHandler.instance;
                if (input && !input.InstrumentFocused) input.SetInstrumentFocus(true);
                if (!course.Landed)
                {
                    Vector3 axes = input ? input.moveInput : Vector3.zero;
                    var result = course.Step(new Vector2(axes.x,axes.z),dt);
                    if (result == LandingCourse.Result.Clear && clear) landerAudio.PlayOneShot(clear,.55f);
                    if (result == LandingCourse.Result.Strike || result == LandingCourse.Result.Aborted)
                    {
                        if (impact) landerAudio.PlayOneShot(impact,.7f);
                        EquipmentCaption.Play(course.Layer==1 || course.Layer==2 ? "Turbulence shakes the lander" : "Debris strikes the lander");
                    }
                    if (!course.Landed)
                    {
                        offset = start * course.Height;
                        // Finish the horizontal approach over the authored landing site.
                        float drift = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.1f,.4f,course.Height));
                        offset.x *= drift;
                        offset.z *= drift;
                        offset += new Vector3(course.Ship.x,0,course.Ship.y)*Mathf.Min(9,offset.y*.44f);
                    }
                }
                if (course.Landed) flare = Mathf.Min(1,flare+dt/.95f);
                var position = offset*((1-flare)*(1-flare));
                flight.Move(position);
                if (move?.activeControl != null) pad = move.activeControl.device is Gamepad;
                console.UpdateApproach(course,position,pad);
                Frame(Mathf.SmoothStep(0,1,Mathf.Min(elapsed/.58f,1-flare)));
                if (course.Aborted)
                {
                    EquipmentCaption.Play("Landing gear damaged");
                    yield return new WaitForSeconds(1.1f);
                    feedback.Begin(true,.72f);
                    yield return new WaitForSeconds(.72f);
                    yield break;
                }
                yield return null;
            }
        }
        finally
        {
            if (view) lens.SetLocalPositionAndRotation(home,aim);
            if (player) player.SetInstrumentFocus(false);
        }
    }
    private void TryLaunch()
    {
        if (launching || SceneSwap.IsBusy) return;
        if (ServiceRequired)
        {
            RefreshText();
            return;
        }

        if (requireObjectivesToReturn && !objectivesComplete)
        {
            Debug.Log("Lander: launch blocked, the surface objectives are not complete yet.", this);
            return;
        }

        surfaceLander = FindSurfaceLander();
        StartCoroutine(LaunchRoutine());
    }

    private IEnumerator LaunchRoutine()
    {
        launching = true;
        feedback.Begin(true, launchDelay);

        if (surfaceLander != null) surfaceLander.isLaunching = true;
        else Debug.LogWarning("Lander: no LanderSurface found in the surface scene; launching without it.", this);

        onLaunchStarted?.Invoke();

        float engineTime = launchSound != null ? Mathf.Min(launchDelay, launchSound.length) : 0f;
        if (launchDelay > engineTime)
            yield return new WaitForSeconds(launchDelay - engineTime);
        if (engineTime > 0f)
        {
            PlaySound(launchSound, launchSound.length - engineTime);
            yield return new WaitForSeconds(engineTime);
        }

        // SET SURFACE SURVEY OBJECTIVE IN PLANETMANAGER TO TRUE!!!! IMPORTANT FOR OBJECTIVE TRACKING
        if (planetManager != null)
            planetManager.currentSystemLanderComplete = true;

        //Unloads the planet scene; SceneSwap's ReturnedToShip event updates the GameManager phase.
        SceneSwap.ReturnToShip();
    }

    private void HandleSurfaceEntered()
    {
        descending = false;
        feedback.Arrive(false);
        ReleaseButton();
        SetCabinLanded(true);
        if (touchdownSound) landerAudio.PlayOneShot(touchdownSound, .58f);
        SilentSuns.Menu.EquipmentCaption.Play("Landing struts hit the ground");
        onLanderLand?.Invoke();

        //Look only inside the surface scene
        surfaceObjectives = FindSurfaceObjectives();
        if (surfaceObjectives == null)
        {
            Debug.LogWarning("Lander: no ObjectiveSystem in the surface scene, so launching is allowed straight away.", this);
            objectivesComplete = true;
            return;
        }

        surfaceObjectives.AllObjectivesCompleted += HandleObjectivesComplete;
        if (surfaceObjectives.AllComplete) HandleObjectivesComplete();
    }

    private void HandleObjectivesComplete()
    {
        if (objectivesComplete) return;
        Debug.Log("Lander: surface objectives complete.", this);
        objectivesComplete = true;
        onObjectivesComplete?.Invoke();
    }

    private void HandleReturnedToShip()
    {
        if (launching && objectivesComplete && surfaceObjectives != null && surfaceObjectives.AllComplete &&
            planetManager != null && planetManager.CurrentPlanet != null)
        {
            var data = SilentSuns.Menu.MasterComputerData.For(SilentSuns.Menu.TerminalGameSession.Manager);
            var planet = planetManager.CurrentPlanet;
            if (data != null)
            {
                string planetLabel = string.IsNullOrWhiteSpace(planet.name) ? planet.gameObject.name : planet.name;
                data.RaiseAlert($"surface-survey-{planetManager.currentSystem}-{planet.surfaceScene}",
                    "SURFACE SURVEY RECEIVED", $"PLANET: {planetLabel.ToUpperInvariant()}\n" +
                    $"SURFACE OBJECTIVES COMPLETE: {surfaceObjectives.Objectives.Count}\nLANDER RETURN CONFIRMED.");
            }
        }
        StopAllCoroutines();
        descending = false;
        feedback.Arrive(true);
        ReleaseButton();
        UnhookObjectives();
        SetCabinLanded(false);
        surfaceLander = null;
        launching = false;
        objectivesComplete = false;
        PlaySound(dockingSound);
        SilentSuns.Menu.EquipmentCaption.Play("Docking clamps engage");
        onLanderReturn?.Invoke();
    }

    private void PlaySound(AudioClip clip, float offset = 0f)
    {
        if (clip == null) return;
        landerAudio.clip = clip;
        landerAudio.time = offset;
        landerAudio.Play();
    }

    //The ship Player is switched off while you're on the surface
    private void ReleaseButton()
    {
        if (landerButton != null)
            landerButton.ResetButton();
    }

    private void UnhookObjectives()
    {
        if (surfaceObjectives != null)
            surfaceObjectives.AllObjectivesCompleted -= HandleObjectivesComplete;
        surfaceObjectives = null;
    }

    private static ObjectiveSystem FindSurfaceObjectives()
    {
        Scene surface = SceneSwap.SurfaceScene;
        if (!surface.IsValid()) return null;

        foreach (GameObject root in surface.GetRootGameObjects())
        {
            ObjectiveSystem system = root.GetComponentInChildren<ObjectiveSystem>(true);
            if (system != null) return system;
        }
        return null;
    }

    //Searches only the surface scene and includes inactive objects
    private static LanderSurface FindSurfaceLander()
    {
        Scene surface = SceneSwap.SurfaceScene;
        if (!surface.IsValid()) return null;

        foreach (GameObject root in surface.GetRootGameObjects())
        {
            LanderSurface lander = root.GetComponentInChildren<LanderSurface>(true);
            if (lander != null) return lander;
        }
        return null;
    }

    private void Display(string state, string message, string action, string key, bool caution = false)
    {
        if (console) console.Show(state,message,action,key,caution);
        else if (statusText) statusText.text = message + "\n" + action;
    }

    private void RefreshText()
    {
        if (descending || launching || SceneSwap.IsBusy)
        {
            Display("IN TRANSIT",descending ? "DESCENDING" :
                launching ? "ASCENDING" : "TRANSFER","Stand clear of the hatch",descending ? "LAND" : "WAIT");
        }
        else if (SceneSwap.OnSurface)
        {
            if (ServiceRequired)
            {
                string reason = pilot.LensDamage <= 0 ? "LOW HEALTH" :
                    pilot.Condition == HealthCondition.Good ? "VISOR CRACKED" : "LOW HEALTH + CRACKED VISOR";
                Display("LAUNCH LOCKED",reason,serviceDirections,"LOCKED",true);
            }
            else if (requireObjectivesToReturn && !objectivesComplete)
            {
                Display("LAUNCH LOCKED","SURVEY INCOMPLETE",PendingSurveyText(),"LOCKED",true);
            }
            else
                Display("ON SURFACE",objectivesComplete ? "SURVEY COMPLETE" : "READY FOR LIFTOFF",
                    "Return to orbit","LAUNCH");
        }
        else if (station && (station.Damaged || station.Busy))
            station.ShowStatus(console);
        else
        {
            var planet = planetManager ? planetManager.CurrentPlanet : null;
            if (planet == null)
                Display("STANDBY","NO TARGET","Enter planetary orbit","LAND");
            else if (SurveyGuidance.MissingScan(planet) is string scan)
                Display("LANDING LOCKED","SCAN REQUIRED",scan,"LAND",true);
            else if (!planet.isLandable)
                Display("STANDBY","NO LANDING SITE","Select another planet","LAND");
            else if (!planet.landingReady)
                Display("STANDBY","AWAITING CLEARANCE","Check the survey log","LAND");
            else if (planetManager.currentSystemLanderComplete)
                Display("IN ORBIT","SURVEY FILED","Return to surface","LAND");
            else
                Display("IN ORBIT","SITE CONFIRMED","Deploy lander","LAND");
        }
    }

    private string PendingSurveyText()
    {
        if (surfaceObjectives != null)
            foreach (var objective in surfaceObjectives.Objectives)
                if (objective != null && !objective.IsComplete && objective.IsRunning)
                    return objective.GetProgressText().Replace('\n',' ');
        return "Finish the surface survey";
    }

    private void CheckDebugKey()
    {
        if (!SceneSwap.OnSurface) return;

        var keyboard = UnityEngine.InputSystem.Keyboard.current;
        if (keyboard != null && keyboard.f9Key.wasPressedThisFrame)
        {
            HandleObjectivesComplete();
            Debug.Log("Lander: DEBUG F9 pressed, surface objectives marked complete.", this);
        }
    }
}

