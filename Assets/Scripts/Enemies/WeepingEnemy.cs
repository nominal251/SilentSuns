using UnityEngine;

public class WeepingEnemy : EnemyBase
{
    [Header("Peripheral vision")]
    [SerializeField, Range(0, .15f)] private float screenMargin = .045f;
    [SerializeField, Min(0)] private float lookAwayDelay = .55f;
    [Tooltip("Seconds after crossing the oxygen bell sill before pursuit and contact damage can resume.")]
    [SerializeField, Min(0)] private float bellExitGraceSeconds = 3f;
    private bool insideBell;
    private double bellGraceUntil;
    private float unseenFor;
    private Camera view;
    private Collider body;
    private PlayerVision playerVision;
    bool enemySight;
    bool playerSight;

    private EnemyState enemyState;
    private AudioSource sand, fittings, scatter;
    private float lastSpeed, nextRustle;
    private AuditorSand wake;

    private enum EnemyState
    {
        Stalk,
        Hunt
    }

    void Update()
    {
        Logic();
        if (agent && agent.isActiveAndEnabled && agent.isOnNavMesh) MoveEnemy();
    }
    protected override void Awake()
    {
        base.Awake();
        body = GetComponent<Collider>();
        fittings = SurfaceSound.Add(gameObject, "LooseFittings", 12);
        if (gameObject.scene.name == PlayerSurfaceAudio.SpringsScene)
        {
            sand = SurfaceSound.Add(gameObject, "SandShift", 17);
            scatter = SurfaceSound.Add(gameObject, "SandSettle", 14);
            wake = new AuditorSand(transform);
        }
        layerMask |= LayerMask.GetMask("Vision Blocker");

        if (player != null)
        {
            playerVision = player.GetComponent<PlayerVision>();
        }
    }

    private void LateUpdate()
    {
        if (Time.timeScale == 0 || AudioListener.pause || !agent || !agent.isActiveAndEnabled || !agent.isOnNavMesh)
        {
            SilenceMotion();
            return;
        }

        // A pending or blocked route can still be in Hunt. Listen to actual travel.
        float speed = agent.isStopped ? 0f : Vector3.ProjectOnPlane(agent.velocity, Vector3.up).magnitude;
        float motion = Mathf.InverseLerp(.09f, Mathf.Max(moveSpeedHolder, .5f), speed);
        if (sand)
        {
            SurfaceSound.Loop(sand, .36f * motion, .72f + .25f * motion);
            bool braking = lastSpeed > .85f && speed < .1f;
            wake.Move(body ? body.bounds.center : transform.position, agent.velocity, motion, braking);
            if (braking)
            {
                scatter.pitch = 1;
                scatter.volume = .26f * Mathf.Clamp01(lastSpeed / 2f);
                scatter.Play();
            }
        }
        SurfaceSound.Loop(fittings, .085f * motion, .77f + .18f * motion);
        lastSpeed = speed;
    }

    private void OnDisable()
    {
        SilenceMotion();
        wake?.Clear();
    }

    private void OnDestroy() => wake?.Dispose();

    private void SilenceMotion()
    {
        lastSpeed = 0;
        if (sand) sand.Stop();
        if (scatter) scatter.Stop();
        if (fittings) fittings.Stop();
    }

    // A physics contact can be the first observation of an exit, before Update runs.
    internal bool BellProtects(Vector3 position)
    {
        bool sheltered = SuitAirGauge.Shelters(position);
        if (insideBell && !sheltered)
            bellGraceUntil = Time.timeAsDouble + bellExitGraceSeconds;
        insideBell = sheltered;
        return sheltered || Time.timeAsDouble < bellGraceUntil;
    }

    bool PlayerCanSeeEnemy()
    {
        if (playerVision == null && player != null)
            playerVision = player.GetComponent<PlayerVision>();
        if (!view || !view.isActiveAndEnabled) view = Camera.main;
        return !playerVision || playerVision.InCameraView(view, body, screenMargin);
    }

    void Logic()
    {
        bool protectedByBell = FindPlayer() && BellProtects(playerTransform.position);
        // Count the usual look-away delay during the grace period, not after it.
        enemySight = !insideBell && EnemyCanSeePlayer();
        playerSight = PlayerCanSeeEnemy();
        // A little weight shifts in the sand before it begins a close pursuit.
        if (scatter && !protectedByBell && enemySight && !playerSight && unseenFor == 0 &&
            Time.time >= nextRustle && (transform.position-playerTransform.position).sqrMagnitude < 12*12)
        {
            scatter.pitch = .81f;
            scatter.volume = .14f;
            scatter.Play();
            nextRustle = Time.time + 3f;
        }
        unseenFor = playerSight || !enemySight ? 0f : unseenFor + Time.deltaTime;
        enemyState = !protectedByBell && enemySight && !playerSight && unseenFor >= lookAwayDelay
            ? EnemyState.Hunt : EnemyState.Stalk;
    }

    void MoveEnemy()
    {
        switch (enemyState)
        {
            case EnemyState.Hunt:
                agent.isStopped = false;
                agent.speed = moveSpeedHolder;
                agent.SetDestination(playerTransform.position);
                break;

            case EnemyState.Stalk:
                if (agent.hasPath || agent.pathPending) agent.ResetPath();
                if (!agent.isStopped) agent.velocity = Vector3.zero;
                agent.isStopped = true;
                break;
        }
    }
}
