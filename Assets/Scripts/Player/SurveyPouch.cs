using UnityEngine;
using SilentSuns.Menu;

// The pouch shares the receiver's belt, but stays on the hips when the CRT is drawn.
public sealed partial class SurveyLegs
{
    Transform pouch, lid, sampleGrip;
    Material pouchFinish;
    public bool Unloading { get; private set; }
    float cover, glanceWeight, handWeight, workView;
    Transform sample, workTray;
    Vector3 sampleCenter, destination;
    Quaternion seated, lidRest;
    Quaternion pocketPose;
    StoneGrip stoneGrip;
    float sampleHeight;
    float transit, returnStroke;
    bool lookAtPouch;
    Vector3 eyeRest, eyeLean;

    void RestoreLean()
    {
        if (eyeLean != Vector3.zero && view && view.transform.parent == transform &&
            view.transform.localPosition == eyeRest + eyeLean)
            view.transform.localPosition = eyeRest;
        eyeLean = Vector3.zero;
    }

    static readonly Vector3 pocketOffset = new Vector3(.31f, -.047f, .097f);

    // On a high step the thigh pushes the bottom of the bag forward.
    // Swing around the belt seam, leaving the mouth fixed for the pickup.
    void FollowThigh()
    {
        pouch.SetPositionAndRotation(receiverMount.TransformPoint(pocketOffset),
            receiverMount.rotation * Quaternion.Euler(0, 7, 0));
        if (Unloading) return;
        Vector3 knee = pouch.InverseTransformDirection(right.shin.position - right.thigh.position);
        float flex = Mathf.Atan2(knee.z, -knee.y) * Mathf.Rad2Deg;
        float tilt = Mathf.Clamp(flex - 40, 0, 22);
        if (tilt > 0)
            pouch.RotateAround(pouch.TransformPoint(0, .108f, 0), pouch.right, -tilt);
    }

    void FitPouch()
    {
        pouch = new GameObject("Sample pocket").transform;
        pouch.SetParent(receiverMount, false);
        pouch.localPosition = pocketOffset;
        pouch.localRotation = Quaternion.Euler(0, 7, 0);
        pouch.SetParent(hips, true);
        var shell = Instantiate(Resources.Load<GameObject>("SurveyKit/Sample-Pouch"), pouch, false).transform;
        shell.localRotation = Quaternion.Euler(0, 180, 0) * shell.localRotation;
        shell.localScale = Vector3.Scale(shell.localScale, new Vector3(1.76f, 1.19f, 1.42f));
        lid = shell.Find("Foldover lid");
        lidRest = lid.localRotation;
        pouchFinish = new Material(Resources.Load<Shader>("MineralBench/FieldFinish"));
        foreach (var part in shell.GetComponentsInChildren<MeshRenderer>())
        {
            part.gameObject.layer = gameObject.layer;
            var slots = part.sharedMaterials;
            System.Array.Fill(slots, pouchFinish);
            part.sharedMaterials = slots;
        }
        sampleGrip = new GameObject("Sample grip").transform;
        sampleGrip.SetParent(pouch, false);
    }

    bool fromReceiver;
    Vector3 railPosition;
    Quaternion railRotation;

    internal bool OpenPouch(Transform tray)
    {
        workTray = tray;
        Reach(0, 0, 0);
        Unloading = true;
        lookAtPouch = !GamePreferences.ReducedMotion;
        fromReceiver = gripFrame >= Time.frameCount - 1 && rightGrip && brace > .1f;
        if (fromReceiver)
        {
            railPosition = pouch.InverseTransformPoint(rightGrip.position);
            railRotation = Quaternion.Inverse(pouch.rotation) * rightGrip.rotation;
        }
        return fromReceiver;
    }

    internal void Reach(float open, float glance, float grip, float focus = 0)
    {
        cover = open;
        glanceWeight = glance;
        handWeight = grip;
        workView = focus;
    }

    internal void DrawStone(Transform item, Vector3 seat, Quaternion rotation, float pull, float withdraw)
    {
        if (sample != item)
        {
            var bounds = item.GetComponent<MeshFilter>().sharedMesh.bounds;
            sampleCenter = bounds.center;
            stoneGrip = PocketGrip(item.name);
            pocketPose = Quaternion.Euler(0, 0, 180);
            sampleHeight = bounds.size.y * item.localScale.x;
        }
        sample = item;
        destination = seat;
        seated = rotation;
        transit = pull;
        returnStroke = withdraw;
    }

    internal void ReleaseStone() => sample = null;

    internal void ClosePouch()
    {
        RestoreLean();
        Unloading = false;
        workTray = null;
        sample = null;
        if (lid) lid.localRotation = lidRest;
    }

    // Unwind the lean along with the empty hand so the shoulder never
    // pulls back while the fingers are still releasing the sample.
    float EmptyReturn => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.15f, 1, returnStroke));

    void LeanOverTray()
    {
        // Settle into one inspection position for the whole batch.
        eyeRest = view.transform.localPosition;
        eyeLean = new Vector3(-.051f, .021f, .241f) * workView;
        view.transform.localPosition = eyeRest + eyeLean;
        if (!sample) return;
        float lean = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.33f, .88f, transit)) * (1 - EmptyReturn);
        float across = Mathf.InverseLerp(.19f, -.21f, transform.InverseTransformPoint(destination).x);
        suit.position -= transform.right * (.066f * across * lean);
        spine.rotation = Quaternion.AngleAxis(37 * lean, transform.right) *
            Quaternion.AngleAxis(-28 * across * lean, Vector3.up) * spine.rotation;
    }

    void UnloadPouch()
    {
        // A short glance at the catch on the first draw. Never change player heading.
        if (InputHandler.instance.lookInput.sqrMagnitude > .001f) lookAtPouch = false;
        if (glanceWeight > 0 && lookAtPouch && !TerminalPause.BlocksGameplayInput)
            view.transform.localRotation = Quaternion.Slerp(view.transform.localRotation,
                Quaternion.LookRotation(new Vector3(.122f, -.45f, .103f), Vector3.forward), glanceWeight);

        if (workView > 0 && workTray && lookAtPouch && !TerminalPause.BlocksGameplayInput && !TerminalToolInput.BlocksInput)
        {
            // Aim at the actual extended tray. A fixed pitch can hide the front
            // row behind the visor when the player starts close to the bench.
            var focus = workTray.position + transform.forward * .034f + Vector3.up * .025f;
            var angle = Quaternion.LookRotation(focus - view.transform.position, transform.forward);
            view.transform.rotation = Quaternion.Slerp(view.transform.rotation, angle, workView);
        }

        lid.rotation = Quaternion.AngleAxis(-178 * cover, pouch.right) * lid.parent.rotation * lidRest;

        Vector3 mouth = pouch.TransformPoint(0, .106f, 0);
        // Approach from above the opening so the fingers never pass through a stowed stone.
        Quaternion idlePalm = pouch.rotation * Quaternion.Euler(45, 0, 0) * Quaternion.Euler(0, -12, 92);
        Vector3 wrist = mouth + pouch.rotation * new Vector3(.103f, .197f, .096f);
        Quaternion pose = idlePalm;
        float curl = 0, freeTurn = 1;
        Transform carriedStone = null;
        if (sample)
        {
            // Clear the lip vertically. The palm follows the same arc as the stone
            // until the foot of the specimen is resting on the tray.
            float reachTime = Mathf.Clamp01(transit / .23f);
            // The open pocket exposes the top edge. Seat the fingertips
            // before the sample can start to tilt and lift out of the pocket.
            const float contact = .68f;
            float pickup = Mathf.SmoothStep(0, 1, reachTime / contact);
            // In the upright pocket, tray Z runs down the stone. The low
            // grip on sulfur needs as much rim clearance as a long specimen.
            float longStone = Mathf.InverseLerp(.16f, .24f, sampleHeight);
            float lowGrip = Mathf.InverseLerp(-.060f, -.033f, stoneGrip.Offset.z);
            float reveal = Mathf.Lerp(.55f, 1, Mathf.Max(longStone, lowGrip));
            float lip = reveal * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.59f, 1, cover));
            float liftOut = Mathf.SmoothStep(lip, 1, Mathf.InverseLerp(contact, 1, reachTime));
            float rise = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.23f, .45f, transit));
            float swing = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.43f, 1, transit));
            Vector3 center = Vector3.Scale(sampleCenter, sample.localScale);
            Vector3 rest = destination + seated * center;
            // Long specimens have to come farther out before they can tip.
            // Keep the part below the lip centred between the two walls.
            float exposed = .14f * liftOut;
            float buried = Mathf.Max(0, sampleHeight - exposed);
            float tiltAngle = Mathf.Lerp(44, 24, Mathf.InverseLerp(.024f, .12f, buried)) * liftOut;
            var tilt = Quaternion.AngleAxis(-tiltAngle, pouch.right);
            var tip = tilt * pouch.up;
            Vector3 within = mouth + pouch.up * (.017f * liftOut) +
                tip * (exposed - sampleHeight * .5f) - pouch.forward * (.39f * buried * Mathf.Sin(tiltAngle * Mathf.Deg2Rad));
            Vector3 lift = mouth + pouch.up * .165f + pouch.forward * .072f;
            Vector3 at = Vector3.Lerp(within, lift, rise) + Vector3.up * (.073f * Mathf.Sin(Mathf.PI * rise));
            at = Vector3.Lerp(at, rest, swing) + Vector3.up * (.065f * Mathf.Sin(swing * Mathf.PI));
            sample.rotation = Quaternion.Slerp(tilt * pouch.rotation * pocketPose, seated, .63f * rise + .37f * swing);
            sample.position = at - sample.rotation * center;

            // Approach the exposed face before closing around the crystal.
            Quaternion frame = sample.rotation * Quaternion.Inverse(MineralSampler.TrayPose);
            Vector3 hold = sample.position + frame * stoneGrip.Offset;
            // Lead with the elbow, keeping the thumb clear of the opening.
            // Ease into the contact tangent instead of lifting the wrist twice.
            float arc = 4 * pickup * (1 - pickup);
            float clearance = Mathf.Lerp(.043f, .088f, longStone);
            Vector3 lead = pouch.up * clearance + pouch.forward * .036f;
            lead += frame * Vector3.up * (.067f * pickup);
            hold += lead * arc;
            // Keep the stone fixed in the opening and at its final seat.
            // In between, allow it to turn as one with the forearm.
            float inFlight = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.38f, 1, rise)) *
                Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.998f, .68f, swing));
            float approach = 1 - pickup;
            float leaving = Mathf.SmoothStep(0, 1, returnStroke * 3);
            freeTurn = Mathf.Max(inFlight, Mathf.Max(approach, leaving));
            if (inFlight > 0) carriedStone = sample;
            float release = Mathf.SmoothStep(0, 1, returnStroke * 2.4f);
            float weight = pickup * (1 - EmptyReturn);
            pose = Quaternion.Slerp(idlePalm, frame * stoneGrip.Palm, weight);
            wrist = Vector3.Lerp(wrist, hold, weight) +
                    Vector3.up * (.096f * Mathf.Sin(Mathf.Pow(returnStroke, .74f) * Mathf.PI));
            curl = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.22f, contact, reachTime)) * (1 - release);
        }
        // When the map was up, release its rail and pass above the pouch.
        // Following the descending handset would pull the forearm through it.
        float reach = handWeight;
        if (fromReceiver)
        {
            float arc = Mathf.Sin(Mathf.PI * reach);
            Vector3 start = pouch.TransformPoint(railPosition);
            start.y = Mathf.Max(start.y, mouth.y + .154f);
            wrist = Vector3.Lerp(start, wrist, reach) + (pouch.up * .079f + pouch.forward * .07f) * arc;
            pose = Quaternion.Slerp(pouch.rotation * railRotation, pose, reach);
            curl += (1 - reach) * .45f;
            if (reach >= 1) fromReceiver = false;
            reach = 1;
        }
        if (reach <= 0) return;
        sampleGrip.SetPositionAndRotation(wrist, pose);
        rightArm.DrawFromPocket(pouch, sampleGrip, reach, curl, carriedStone, freeTurn, stoneGrip);
    }

    // Wrist pose in metres relative to the sample lying flat in its tray.
    // These grips straddle a crystal on each piece, not its bounding-box centre.
    internal readonly struct StoneGrip
    {
        public readonly Vector3 Offset;
        public readonly Quaternion Palm;
        // Curl in degrees from index to pinky, then thumb bend and opposition.
        public readonly Vector4 Curl;
        public readonly Vector2 Thumb;
        public StoneGrip(Vector3 offset, Vector3 euler, Vector4 curl, Vector2 thumb)
        {
            Offset = offset;
            Palm = Quaternion.Euler(euler);
            Curl = curl;
            Thumb = thumb;
        }
    }

    // From the belt, grip near the upper edge so the knuckles can point
    // into the opening. The flat tray uses separate side holds below.
    static StoneGrip PocketGrip(string mineral) => mineral switch
    {
        "Dioptase" => new(new(.09650f, .08894f, -.06113f), new(-4.9f, -18.63f, 97.42f),
            new(47, 35, 32, 23), new(32, 0)),
        "Pyrite" => new(new(.04060f, .12189f, -.05557f), new(-4.9f, 9.49f, 110.52f),
            new(29, 29, 32, 41), new(20, 0)),
        "Azurite" => new(new(.08516f, .10006f, -.07213f), new(4.31f, -2.15f, 93.16f),
            new(29, 20, 32, 41), new(20, 0)),
        "Pink quartz" => new(new(.04053f, .12241f, .01110f), new(-4.8f, -16.9f, 107.8f),
            new(29, 35, 38, 44), new(26, 0)),
        _ => new(new(.04413f, .11506f, -.03239f), new(-2.47f, -10.55f, 102.21f),
            new(29, 20, 29, 38), new(29, 25))
    };

    internal static StoneGrip GripFor(string mineral) => mineral switch
    {
        "Dioptase" => new(new(.18022f, .10316f, -.00225f), new(-7, -38.26f, 90.24f),
            new(41, 38, 23, 35), new(20, -12)),
        "Pyrite" => new(new(.06928f, .09062f, .00797f), new(-6.43f, -20.84f, 86.31f),
            new(29, 14, 29, 41), new(20, 0)),
        "Azurite" => new(new(.10057f, .09067f, -.06479f), new(-4, -9.45f, 96.02f),
            new(29, 29, 35, 41), new(20, -12)),
        // Close across the ridge so the pinky clears the row below when repacking.
        "Pink quartz" => new(new(.112f, .091f, .070f), new(-6.26f, -49.38f, 85.09f),
            new(29, 41, 32, 44), new(8, 25)),
        _ => new(new(.10869f, .08485f, .03243f), new(-5.29f, -31.34f, 78.59f),
            new(29, 29, 23, 29), new(20, 0))
    };

    bool packing;
    Renderer[] packingParts;
    readonly System.Collections.Generic.List<Renderer> hiddenWhilePacking = new();

    // In the instrument view the body is normally hidden. Use the existing
    // animated suit and shoulder chain, showing only the working arm.
    internal void PackWithRightHand(Transform bench, Vector3 wrist, Quaternion palm, float curl, StoneGrip hold)
    {
        if (!suit) Equip();
        if (!packing)
        {
            packing = true;
            packingParts ??= suit.GetComponentsInChildren<Renderer>(true);
            foreach (var part in packingParts)
            {
                if (!part || part.forceRenderingOff || part.name is "Right upper sleeve" or "Right sleeve"
                    or "Right glove" or "Right wrist latch" or "Right cuff" or "Right tension strap") continue;
                part.forceRenderingOff = true;
                hiddenWhilePacking.Add(part);
            }
            suit.gameObject.SetActive(true);
        }
        idle.SampleAnimation(suit.gameObject, 0);
        rightShoulder.localPosition = rightShoulderRest;
        suit.rotation = bench.rotation;
        sampleGrip.SetPositionAndRotation(wrist, palm);
        rightArm.Carry(bench, suit, sampleGrip, curl, hold);
    }

    internal void EndPacking()
    {
        if (!packing) return;
        packing = false;
        foreach (var part in hiddenWhilePacking)
            if (part) part.forceRenderingOff = false;
        hiddenWhilePacking.Clear();
        suit.gameObject.SetActive(false);
        suit.localRotation = Quaternion.identity;
        rightShoulder.localPosition = rightShoulderRest;
    }

    void OnDestroy()
    {
        if (pouchFinish) Destroy(pouchFinish);
    }
}
