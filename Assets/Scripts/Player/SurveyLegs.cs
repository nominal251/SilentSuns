using UnityEngine;
using UnityEngine.SceneManagement;

// Visual only. The player capsule still handles motion, stairs and interactions.
[DisallowMultipleComponent]
public sealed partial class SurveyLegs : MonoBehaviour
{
    internal const float WalkStep = .58f;
    internal const float BootCentre = .065f;
    private const float Stance = .131f;
    private const float KneeAllowance = .015f;
    // Keep ankles under the pelvis. Both need the same first-person eye offset,
    // including where the footstep system places a print.
    private const float HipZ = -.251f;
    private const float IdleAnkleZ = .018f;
    private const float StepWidthScale = .115f;
    internal static Vector3 ContactOffset(Vector3 local, int side) =>
        new Vector3(side * Stance + local.x * StepWidthScale * WalkStep * .5f, 0,
                    HipZ + local.z * WalkStep * .5f);

    // The source animation bends the knee and rolls the toes. Adapt that same
    // bend plane to the ground under each foot without replacing the joint twist.
    private sealed class Leg
    {
        public readonly Transform thigh, shin, boot, toe;
        private readonly float upper, lower;
        public Vector3 ankle;
        public Quaternion rotation;

        public Leg(Transform hips, string side)
        {
            thigh = hips.Find("thigh_" + side);
            shin = thigh.Find("calf_" + side);
            boot = shin.Find("foot_" + side);
            toe = boot.Find("toe_" + side);
            upper = Vector3.Distance(thigh.position, shin.position);
            lower = Vector3.Distance(shin.position, boot.position);
        }

        public float HeightLimit()
        {
            Vector3 gap = thigh.position - ankle;
            float reach = upper + lower - KneeAllowance;
            float rise = Mathf.Sqrt(Mathf.Max(.01f, reach * reach - gap.x * gap.x - gap.z * gap.z));
            return rise - gap.y;
        }

        public void Pose()
        {
            Vector3 toBoot = ankle - thigh.position;
            float reach = Mathf.Clamp(toBoot.magnitude, .01f, upper + lower - KneeAllowance);
            Vector3 axis = toBoot.normalized;
            float along = (upper * upper - lower * lower + reach * reach) / (2 * reach);
            Vector3 upperLeg = shin.position - thigh.position;
            Vector3 bend = Vector3.ProjectOnPlane(upperLeg, boot.position - thigh.position);
            Vector3 pole = Vector3.ProjectOnPlane(bend, axis).normalized;
            Vector3 knee = axis * along + pole * Mathf.Sqrt(Mathf.Max(0, upper * upper - along * along));
            thigh.rotation = Quaternion.FromToRotation(upperLeg, knee) * thigh.rotation;
            shin.rotation = Quaternion.FromToRotation(boot.position - shin.position, axis * reach - knee) * shin.rotation;
            boot.rotation = rotation;
        }
    }

    private PlayerMovement player;
    private Camera view;
    private Collider capsule;
    private PlayerHealth health;
    private PlayerSurfaceAudio steps;
    private Transform suit;
    private Leg left, right;
    private int groundMask;
    private readonly RaycastHit[] hits = new RaycastHit[8];
    private const string RigPath = "SurveyKit/SurveyBody";
    private Transform hips;
    private Quaternion pelvisRest;
    private float pelvisCentre;
    private AnimationClip idle, walk;
    private Transform[] joints;
    private Quaternion[] idlePose;
    private float idleTime, phase, walking;
    private Vector3 travel = Vector3.forward;
    private int lastSwing;
    private bool planted;
    internal bool Visible => suit && suit.gameObject.activeInHierarchy;

    internal void Bind(PlayerMovement owner, Camera eye, Collider body, PlayerHealth vitals, int mask)
    {
        player = owner;
        view = eye;
        capsule = body;
        health = vitals;
        groundMask = mask;
        steps = GetComponent<PlayerSurfaceAudio>();
    }

    float receiverFreeAt;
    internal bool AtControl => Time.time < receiverFreeAt;
    internal void FreeHands(float seconds) => receiverFreeAt = Mathf.Max(receiverFreeAt, Time.time + seconds);

    readonly System.Collections.Generic.List<SkinnedMeshRenderer> controlSleeve = new();
    internal void UsingControl(bool active)
    {
        foreach (var part in controlSleeve)
            if (part) part.forceRenderingOff = active;
    }

    private void Equip()
    {
        var prefab = Resources.Load<GameObject>(RigPath);
        AnimationClip grasp = null;
        foreach (var clip in Resources.LoadAll<AnimationClip>(RigPath))
        {
            if (clip.name == "Astronaut|grasp") grasp = clip;
            if (clip.name == "Astronaut|walk") walk = clip;
            if (clip.name == "Astronaut|idle") idle = clip;
        }
        if (!prefab || !idle || !walk || !grasp)
        {
            Debug.LogError("The survey suit needs its walk, grasp and idle clips.", this);
            enabled = false;
            return;
        }
        suit = Instantiate(prefab, transform, false).transform;
        suit.name = "SurveyBody";
        var animator = suit.GetComponentInChildren<Animator>(true);
        if (animator) animator.enabled = false;
        var legs = Fabric("SurveyLegs-Workwear");
        var upper = Fabric("BodyCloth");
        var gloves = Fabric("FieldReceiver-Workwear");
        foreach (var part in suit.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            part.gameObject.layer = gameObject.layer;
            part.rootBone = suit;
            part.updateWhenOffscreen = true;
            part.allowOcclusionWhenDynamic = false;
            var material = part.sharedMaterial.name;
            if (part.name.StartsWith("Right ") &&
                (part.name.EndsWith(" upper sleeve") || material.StartsWith("FieldReceiver")))
                controlSleeve.Add(part);
            part.SetPropertyBlock(material.StartsWith("FieldReceiver") ? gloves :
                material.StartsWith("Body cloth") ? upper : legs);
        }
        hips = suit.Find("Astronaut/hips");
        left = new Leg(hips, "L");
        right = new Leg(hips, "R");
        joints = hips.GetComponentsInChildren<Transform>(true);
        FitArms(grasp);
        FitPouch();
        idlePose = new Quaternion[joints.Length];
    }

    private static MaterialPropertyBlock Fabric(string name)
    {
        var atlas = Resources.Load<Texture2D>("SurveyKit/" + name);
        var fabric = new MaterialPropertyBlock();
        fabric.SetTexture("_BaseMap", atlas);
        fabric.SetTexture("_MainTex", atlas);
        fabric.SetColor("_BaseColor", Color.white);
        fabric.SetColor("_Color", Color.white);
        return fabric;
    }

    // Only sample the visual child. No root motion or second clock on the player.
    private void SampleSuit()
    {
        idleTime = Mathf.Repeat(idleTime + Time.deltaTime, idle.length);
        if (walking < 1f) idle.SampleAnimation(suit.gameObject, idleTime);
        if (walking <= 0f) return;
        Vector3 rest = hips.localPosition;
        if (walking < 1f)
            for (int i = 0; i < joints.Length; i++) idlePose[i] = joints[i].localRotation;
        walk.SampleAnimation(suit.gameObject, phase * walk.length);
        if (walking >= 1f) return;
        hips.localPosition = Vector3.Lerp(rest, hips.localPosition, walking);
        for (int i = 0; i < joints.Length; i++)
            joints[i].localRotation = Quaternion.Slerp(idlePose[i], joints[i].localRotation, walking);
    }

    private void OnDisable()
    {
        EndPacking();
        RestoreLean();
        if (suit) suit.gameObject.SetActive(false);
    }

    private void LateUpdate()
    {
        RestoreLean();
        if (packing && player && player.inMinigame) return;
        EndPacking();
        if (!player || !player.isActiveAndEnabled || !player.IsOnFoot || !capsule || !capsule.enabled ||
            !HelmetVitals.IsPlanetScene(SceneManager.GetActiveScene()) || player.inMinigame ||
            player.movementLocked || player.InServiceBay || player.ReadingLander || (health && health.health <= 0) ||
            !view || view.transform.parent != transform || view.transform.localPosition.sqrMagnitude > .04f)
        {
            if (Visible) suit.gameObject.SetActive(false);
            return;
        }
        if (!suit) Equip();
        if (!suit) return;
        if (!Visible) suit.gameObject.SetActive(true);

        Vector3 ground = new Vector3(transform.position.x, capsule.bounds.min.y, transform.position.z);
        Vector3 velocity = steps ? steps.StepVelocity : Vector3.zero;
        float amount = Mathf.InverseLerp(.1f, 1.9f, velocity.magnitude);
        walking = Mathf.MoveTowards(walking, amount, Time.deltaTime * 5f);
        if (amount <= 0f)
        {
            lastSwing = 0;
            planted = false;
        }
        else
        {
            if (lastSwing != 0 && lastSwing != steps.SwingFoot) planted = true;
            lastSwing = steps.SwingFoot;
            // Left heel contact is frame 0. Right heel contact is frame 15.
            phase = (steps.SwingFoot > 0 ? 0f : .5f) + .5f * steps.StepProgress;
            travel = Vector3.Lerp(travel, transform.InverseTransformDirection(velocity.normalized),
                walking <= .18f ? 1f : 1f - Mathf.Exp(-Time.deltaTime * 20f));
        }
        suit.position = ground + transform.forward * HipZ;
        // Build the running pose as the suit gains speed, even when
        // sprint is pressed at a standstill or while pushing into a wall.
        float drive = player.RunningInSuit ? Mathf.InverseLerp(2.4f, 4.3f, velocity.magnitude) : 0;
        sprintBlend = Mathf.MoveTowards(sprintBlend, drive, Time.deltaTime * 4);
        SampleSuit();
        PlaceBoot(left, -1);
        PlaceBoot(right, 1);

        // Reduce the imported pelvis swing with the whole belt attached.
        // Preserve the sampled upper-body orientation and both foot targets.
        var upperPose = spine.rotation;
        var centre = hips.localPosition;
        centre.x = Mathf.Lerp(centre.x, pelvisCentre, .45f * walking);
        hips.localPosition = centre;
        hips.localRotation = Quaternion.Slerp(hips.localRotation, pelvisRest, .54f * walking);
        spine.rotation = upperPose;
        if (Unloading) LeanOverTray();
        float drop = Mathf.Min(left.HeightLimit(), right.HeightLimit());
        if (drop < 0) hips.position += Vector3.up * Mathf.Max(-.16f, drop);
        left.Pose();
        right.Pose();
        FollowThigh();
        FollowReceiver();
        if (Unloading) UnloadPouch();

        void PlaceBoot(Leg leg, int side)
        {
            // Preserve the actual ankle path, lift and foot roll. Turn only the
            // horizontal stride for reverse and side steps, keeping boots apart.
            Vector3 local = suit.InverseTransformPoint(leg.boot.position);
            float idleZ = IdleAnkleZ * (1f - walking);
            float stride = local.z - idleZ;
            Vector3 offset = new Vector3(local.x + stride * travel.x * StepWidthScale, 0,
                HipZ + idleZ + stride * travel.z);
            if (planted && side != lastSwing && amount > 0f)
            {
                // Hold the planted boot near its mark, easing off before toe-off.
                var error = transform.InverseTransformPoint(steps.PlantedAnkle) - offset;
                float weight = walking * (1f - Mathf.SmoothStep(0, 1,
                    Mathf.InverseLerp(.55f, .95f, steps.StepProgress)));
                offset.x += Mathf.Clamp(error.x, -.016f, .016f) * weight;
                offset.z += Mathf.Clamp(error.z, -.05f, .05f) * weight;
            }
            Vector3 sole = ground + transform.TransformDirection(offset);
            Vector3 normal = GroundNormal(ref sole);
            leg.ankle = sole + normal * (local.y + .0005f);
            leg.rotation = Quaternion.FromToRotation(Vector3.up, normal) * leg.boot.rotation;
            // Match the arm drive with a higher recovering heel. Leave the
            // planted boot, contact timing and player capsule alone.
            if (side == lastSwing && sprintBlend > 0)
            {
                float t = steps.StepProgress;
                float arc = Mathf.Sin(t * Mathf.PI);
                float heel = sprintBlend * arc * arc * Mathf.Max(0, travel.z);
                // Recover the heel behind the knee, then lead with the knee
                // as the foot comes through. Both offsets vanish at contact.
                leg.ankle += heel * (Vector3.up * .155f + transform.forward * Mathf.Lerp(-.30f, .22f, t));
                leg.rotation = Quaternion.AngleAxis(40 * heel * (1 - t), transform.right) * leg.rotation;
            }
        }
    }

    private Vector3 GroundNormal(ref Vector3 sole)
    {
        int count = Physics.RaycastNonAlloc(sole + Vector3.up * .32f, Vector3.down, hits, .59f,
            groundMask, QueryTriggerInteraction.Ignore);
        float best = float.PositiveInfinity;
        Vector3 normal = Vector3.up;
        for (int i = 0; i < count; i++)
        {
            var hit = hits[i];
            if (hit.distance >= best || hit.normal.y < .65f || hit.collider.transform.IsChildOf(transform)) continue;
            best = hit.distance;
            sole.y = hit.point.y;
            normal = hit.normal;
        }
        return normal;
    }
}
