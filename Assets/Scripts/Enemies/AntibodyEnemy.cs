using UnityEngine;

public class AntibodyEnemy : EnemyBase
{
    [SerializeField, Min(.1f)] private float killTimer = 8f;
    [SerializeField] private float rotationSpeed = 2f;
    private float timer;
    private Transform upperBone, lowerBone;
    private Quaternion upperClosedRotation, lowerClosedRotation;
    private AudioSource roar, shot;
    private Light emitter;
    private LineRenderer beam, front;
    private Camera targetView;
    private float discharge;
    [SerializeField, Range(.15f, .55f)] private float hitBelowEyes = .35f;
    private static readonly int Pulse = Shader.PropertyToID("_Pulse");
    private static readonly int Heat = Shader.PropertyToID("_Heat");
    private Material charge;
    private float reach;
    private bool fired, charging;
    private int cover;

    protected override void Awake()
    {
        base.Awake();
        if (agent) agent.updateRotation = false;
        upperBone = transform.Find("Armature/topbone");
        lowerBone = transform.Find("Armature/bottombone");
        if (upperBone) upperClosedRotation = upperBone.localRotation;
        if (lowerBone) lowerClosedRotation = lowerBone.localRotation;
        cover = (layerMask | LayerMask.GetMask("Default","Geometry","Vision Blocker","ExcavatorGround"))
            & ~LayerMask.GetMask("Player");

        roar = SurfaceSound.Add(gameObject, "Lock", 65);
        // Retain direction, but keep the warning audible at long range.
        roar.spatialBlend = .57f;
        shot = SurfaceSound.Add(gameObject, "ArcBurst", 65);
        shot.spatialBlend = .78f;
        shot.volume = .78f;
        var core = new GameObject("Targeting aperture");
        core.transform.SetParent(transform, false);
        var shell = GetComponentInChildren<Renderer>();
        // The prefab root is at the base. Both hinge pivots stay fixed as the shell opens.
        if (upperBone && lowerBone)
            core.transform.position = (upperBone.position + lowerBone.position) * .5f;
        else if (shell)
            core.transform.position = shell.bounds.center;
        reach = shell ? Mathf.Max(.25f, shell.bounds.extents.magnitude * .73f) : .5f;
        emitter = core.AddComponent<Light>();
        emitter.type = LightType.Point;
        emitter.color = new Color(1,.21f,.065f);
        emitter.range = reach * 4;
        emitter.enabled = false;
        charge = new Material(Resources.Load<Shader>("SurfaceFX/Charge"));
        beam = core.AddComponent<LineRenderer>();
        beam.sharedMaterial = charge;
        beam.positionCount = 2;
        beam.useWorldSpace = false;
        beam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        beam.enabled = false;

        // An axial line has no visible width when viewed straight down its length.
        var tip = new GameObject("Beam front");
        tip.transform.SetParent(core.transform, false);
        front = tip.AddComponent<LineRenderer>();
        front.sharedMaterial = charge;
        var face = new MaterialPropertyBlock();
        face.SetFloat(Pulse, 1f);
        front.SetPropertyBlock(face);
        front.positionCount = 2;
        front.useWorldSpace = true;
        front.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        front.enabled = false;
    }

    protected override bool EnemyCanSeePlayer()
    {
        if (!FindPlayer() || PlayerInCabin() || SuitAirGauge.Shelters(playerTransform.position)) return false;
        if (!playerHealth) playerHealth = player.GetComponent<PlayerHealth>();
        if (!playerHealth || playerHealth.health <= 0) return false;
        var offset = playerTransform.position - transform.position;
        return offset.sqrMagnitude <= enemySightDistance * enemySightDistance &&
            !Physics.Linecast(transform.position, playerTransform.position, cover, QueryTriggerInteraction.Ignore);
    }

    private void FixedUpdate()
    {
        if (fired || SilentSuns.Menu.TerminalPause.BlocksGameplayInput) return;
        bool exposed = EnemyCanSeePlayer();
        if (exposed) transform.LookAt(playerTransform);
        timer = Mathf.Clamp(timer + (exposed ? 1 : -1) * Time.fixedDeltaTime, 0, killTimer);
        float level = timer / killTimer;
        bool opening = level >= .5f;
        float step = rotationSpeed * 90f * Time.fixedDeltaTime;
        if (upperBone) upperBone.localRotation = Quaternion.RotateTowards(upperBone.localRotation,
            opening ? Quaternion.identity : upperClosedRotation, step);
        if (lowerBone) lowerBone.localRotation = Quaternion.RotateTowards(lowerBone.localRotation,
            opening ? Quaternion.Euler(0,90,0) : lowerClosedRotation, step);

        if (exposed && !charging)
            SilentSuns.Menu.EquipmentCaption.Warn("Rising electrical whine");
        charging = exposed;
        SurfaceSound.Loop(roar, exposed ? .09f + .73f * level * level : 0, .84f + .64f * level);
        emitter.enabled = beam.enabled = exposed;
        if (!exposed)
        {
            front.enabled = false;
            if (shot.isPlaying) shot.Stop();
            return;
        }
        float pulse = SilentSuns.Menu.GamePreferences.ReducedMotion ? 1 : .91f + .09f * Mathf.Sin(timer * (4 + level * 7));
        float intensity = (.1f + .9f * level * level) * pulse;
        float buildup = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.48f,.96f,level));
        emitter.intensity = intensity * (5 + 2.4f*buildup);
        var pipeline = UnityEngine.Rendering.Universal.UniversalRenderPipeline.asset;
        charge.SetFloat(Heat, !SilentSuns.Menu.GamePreferences.ReducedMotion && pipeline &&
            pipeline.supportsCameraOpaqueTexture ? buildup : 0);
        roar.pitch += .32f*buildup;
        if (opening) roar.volume = Mathf.Lerp(roar.volume, .89f, buildup);
        fired = timer >= killTimer;
        // The last fraction of the existing lock is the travel time. Cover still interrupts it.
        discharge = Mathf.InverseLerp(killTimer * .96f, killTimer, timer);
        if (discharge > 0)
        {
            // Leave the launch transient clear of the charging drone.
            roar.volume *= .19f;
            if (!front.enabled && shot.clip) shot.Play();
        }
        front.enabled = discharge > 0;
        charge.SetFloat(Pulse, front.enabled ? -1f : 0f);
        if (!front.enabled)
        {
            beam.useWorldSpace = false;
            beam.widthMultiplier = reach * (.32f + 1.12f * intensity);
            beam.startColor = beam.endColor = new Color(1,.19f,.045f,Mathf.Min(1.18f, Mathf.Sqrt(intensity) * (1 + .2f*buildup)));
            var halfSpan = beam.transform.InverseTransformVector(transform.right * (beam.widthMultiplier * .5f));
            beam.SetPosition(0, -halfSpan);
            beam.SetPosition(1, halfSpan);
            return;
        }
        if (!targetView)
        {
            targetView = Camera.main;
            if (!targetView || !targetView.transform.IsChildOf(playerTransform))
                targetView = playerTransform.GetComponentInChildren<Camera>();
        }
        AimDischarge();
        if (!fired) return;
        roar.Stop();
        playerHealth.Kill("Antibody beam");
    }

    private void LateUpdate()
    {
        // Navigation can level the body after the physics tick, even on the lethal frame.
        if (front.enabled && playerTransform) AimDischarge();
    }

    private void AimDischarge()
    {
        Vector3 origin = emitter.transform.position;
        Vector3 eye = targetView ? targetView.transform.position : playerTransform.position;
        // Strike the suit below the visor. Looking around shouldn't steer the hit up into the lens.
        Vector3 chest = eye - playerTransform.up * hitBelowEyes;
        Vector3 center = Vector3.Lerp(origin, chest, discharge);
        beam.useWorldSpace = true;
        beam.startColor = beam.endColor = new Color(1,.055f,.014f);
        beam.widthMultiplier = .115f;
        beam.SetPosition(0, origin);
        beam.SetPosition(1, center);

        // Let the tip pass below the field of view. Limit its apparent size on close passes.
        float distance = Vector3.Distance(eye, center);
        float maxDiameter = SilentSuns.Menu.GamePreferences.ReducedMotion ? .22f : .40f;
        float diameter = Mathf.Min(Mathf.Lerp(reach, .38f, discharge), distance * maxDiameter);
        var half = (targetView ? targetView.transform.right : transform.right) * (.5f * diameter);
        front.widthMultiplier = diameter;
        front.SetPosition(0, center - half);
        front.SetPosition(1, center + half);
    }

    private void OnDisable()
    {
        timer = 0;
        fired = false;
        shot.Stop();
        roar.Stop();
        emitter.enabled = beam.enabled = front.enabled = false;
    }

    private void OnDestroy()
    {
        if (charge) Destroy(charge);
    }
}
