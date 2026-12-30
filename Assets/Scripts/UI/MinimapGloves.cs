using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using SilentSuns.Menu;

public partial class Minimap
{
    private Transform primaryGrip, supportGrip;
    private SurveyLegs suit;
    private PlayerSurfaceAudio footfalls;
    private Vector3 carryDrift, primarySeat, supportSeat;
    private bool onBelt;
    private float gripDraw;
    private enum GripState { Unknown, Docked, InHand, Lowering }
    private GripState gripState;
    private AudioSource switchAudio, beltAudio;
    private AudioClip beltSlide, beltDock;

    private sealed class ReceiverKey
    {
        private readonly Transform cap;
        private readonly Vector3 rest;
        public readonly AudioClip click;
        public ReceiverKey(Transform cap, string sound)
        {
            this.cap = cap;
            rest = cap.localPosition;
            click = SurfaceSound.Clip(sound);
        }
        public void Depress(float amount) => cap.localPosition = rest + Vector3.forward * (.0025f * amount);

        public bool Under(Ray ray)
        {
            var plane = new Plane(cap.parent.forward, cap.position);
            if (!plane.Raycast(ray, out float d)) return false;
            Vector3 offset = cap.parent.InverseTransformPoint(ray.GetPoint(d)) - rest;
            return Mathf.Abs(offset.x) < .011f && Mathf.Abs(offset.y) < .012f;
        }
    }

    private ReceiverKey listKey, backKey, confirmKey, movingKey, waitingKey;
    private System.Action onContact, waitingContact;
    private float gesture;
    private GameObject lastSelection;
    private bool KeyBusy => movingKey != null || waitingKey != null;

    private void PressSwitch(ReceiverKey key, System.Action commit)
    {
        if (switchAudio && key != null && key.click)
        {
            switchAudio.panStereo = key == confirmKey ? .12f : -.12f;
            switchAudio.clip = key.click;
            switchAudio.Play();
        }
        commit();
    }

    private void UpdateBeltAudio(float draw)
    {
        // Follow the physical grip, including automatic glances and M from
        // the belt. Separate release and seat thresholds avoid rattling.
        if (gripState == GripState.Unknown)
            gripState = onBelt ? GripState.Docked : GripState.InHand;
        else if (gripState == GripState.Docked && draw >= .36f)
        {
            gripState = GripState.InHand;
            if (beltAudio.clip) beltAudio.PlayOneShot(beltAudio.clip);
        }
        else if (gripState != GripState.Docked && onBelt)
        {
            gripState = GripState.Docked;
            if (beltDock) beltAudio.PlayOneShot(beltDock);
        }
        else if (gripState == GripState.InHand && !raised && draw < .82f)
        {
            gripState = GripState.Lowering;
            if (beltSlide) beltAudio.PlayOneShot(beltSlide);
        }
        else if (gripState == GripState.Lowering && raised)
            gripState = GripState.InHand;
    }

    private void ResetReceiverAudio()
    {
        gripState = GripState.Unknown;
        if (switchAudio) switchAudio.Stop();
        if (beltAudio) beltAudio.Stop();
    }

    private void ResetKey()
    {
        movingKey?.Depress(0);
        movingKey = waitingKey = null;
        onContact = waitingContact = null;
        gesture = 0;
    }

    private void RequestKey(ReceiverKey key, System.Action commit)
    {
        // Non-visual and reduced-motion paths never need an animation to complete.
        if (key == null || !suit || !suit.Visible || !playerMovement.isActiveAndEnabled ||
            GamePreferences.ReducedMotion)
        {
            ResetKey();
            PressSwitch(key, commit);
            return;
        }
        // Ignore repeated activation of the old page during the downstroke.
        // A selection on the next page can wait for the previous thumb to lift.
        if (onContact != null || waitingKey != null) return;
        waitingKey = key;
        waitingContact = commit;
    }

    private void AnimateKey(float draw, out float left, out float right, out float press)
    {
        left = right = press = 0;
        if (movingKey == null)
        {
            if (waitingKey == null || draw < .98f) return;
            movingKey = waitingKey;
            onContact = waitingContact;
            waitingKey = null;
            waitingContact = null;
        }

        // Never skip the depressed frame, even if one update spans the whole stroke.
        const float bottom = .13f;
        gesture += Time.deltaTime;
        if (onContact != null) gesture = Mathf.Min(gesture, bottom);
        float Ease(float from, float to) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(from,to,gesture));
        float reach = Ease(0,.082f) * (1 - Ease(.225f,.35f));
        press = Ease(.082f,bottom) * (1 - Ease(.176f,.225f));
        if (movingKey == confirmKey) right = reach;
        else left = movingKey == listKey ? reach : -reach;
        movingKey.Depress(press);
        if (onContact != null && gesture >= bottom)
        {
            var commit = onContact;
            onContact = null;
            PressSwitch(movingKey, commit);
        }
        if (gesture >= .35f)
        {
            movingKey = null;
            gesture = 0;
        }
    }

    private void BindGloves()
    {
        Transform root = receiver.transform;
        primaryGrip = root.Find("GlovedGrip");
        supportGrip = root.Find("SupportGrip");
        ReceiverKey Key(string id, string sound) => root.Find(id) is Transform cap ? new ReceiverKey(cap, sound) : null;
        listKey = Key("TaskKey", "ReceiverList");
        backKey = Key("BackKey", "ReceiverBack");
        confirmKey = Key("ModeKey", "ReceiverConfirm");
        // Keep the emitter alive when the screen powers off at the belt.
        switchAudio = SurfaceSound.Add(gameObject, "ReceiverConfirm");
        switchAudio.volume = .55f;
        beltAudio = SurfaceSound.Add(gameObject, "ReceiverDraw");
        beltAudio.volume = .32f;
        beltSlide = SurfaceSound.Clip("ReceiverSlide");
        beltDock = SurfaceSound.Clip("ReceiverDock");
        if (primaryGrip) primarySeat = primaryGrip.localPosition + new Vector3(-.005f,-.019f,0);
        if (supportGrip) supportSeat = supportGrip.localPosition + new Vector3(.005f,-.014f,0);
    }

    // The keys sit outside the panel, so their pointer hits don't interfere
    // with UI row selection or need physical colliders in the player's aim.
    private void CheckCaseButtons()
    {
        if (!trackerPanel.activeSelf || !view || Mouse.current?.leftButton.wasPressedThisFrame != true) return;
        var ray = view.ScreenPointToRay(Mouse.current.position.ReadValue());
        if (backKey?.Under(ray) == true)
        {
            if (browsing == TrackerMode.Overall) RequestKey(backKey, FinishTracker);
            else RequestKey(backKey, ShowCategories);
        }
        else if (listKey?.Under(ray) == true)
        {
            if (browsing == TrackerMode.Overall) RequestKey(listKey, FinishTracker);
            else RequestKey(listKey, ShowCategories);
        }
        else if (confirmKey?.Under(ray) == true)
        {
            // The input module can deselect a row on pointer-down outside
            // the canvas. Confirm the row that was highlighted on screen.
            var selected = EventSystem.current?.currentSelectedGameObject ?? lastSelection;
            foreach (var row in taskRows)
                if (selected && row.button.gameObject == selected && selected.activeInHierarchy) { Pin(row); break; }
        }
    }

    private void ShowCategories()
    {
        browsing = TrackerMode.Overall;
        RefreshTasks(true);
    }

    // Both hands stay on the same physical rails while walking and reading.
    // The right hand lets go first when the left returns the case to its mount.
    private Vector3 PoseGloves(bool reduced, float glance)
    {
        if (!suit || suit.gameObject != playerMovement.gameObject)
        {
            suit = playerMovement.GetComponent<SurveyLegs>();
            footfalls = playerMovement.GetComponent<PlayerSurfaceAudio>();
        }
        // A quick look down can cross the entire glance range in one frame.
        // Let both hands clear the cradle before the receiver turns.
        float desired = Mathf.Max(Mathf.Clamp01(glance / .27f), focusProgress) * lift;
        gripDraw = reduced || gripState == GripState.Unknown ? desired :
            Mathf.MoveTowards(gripDraw, desired, 2.8f * Time.deltaTime);
        float draw = gripDraw;
        onBelt = draw <= .26f;
        if (beltAudio) UpdateBeltAudio(draw);
        float held = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.01f,.26f,draw));
        float braced = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.61f,.96f,draw));
        if (supportGrip && supportGrip.gameObject.activeSelf != (braced > 0))
            supportGrip.gameObject.SetActive(braced > 0);

        AnimateKey(draw, out float left, out float right, out float press);
        if (primaryGrip) primaryGrip.localPosition = primarySeat + Vector3.up * (.005f * left);
        if (supportGrip) supportGrip.localPosition = supportSeat + Vector3.down * (.005f * right);
        if (suit) suit.HoldReceiver(primaryGrip, supportGrip, held, braced, draw, left, right, press);

        if (reduced) return carryDrift = Vector3.zero;
        Vector3 drift = Vector3.zero;
        if (focusProgress == 0 && footfalls && footfalls.StepVelocity.sqrMagnitude > .01f)
        {
            float step = (footfalls.SwingFoot > 0 ? 0 : 1) + footfalls.StepProgress;
            float wave = Mathf.PI * step;
            drift = new Vector3(.004f * Mathf.Sin(wave), -.006f * Mathf.Cos(2 * wave), .48f * Mathf.Sin(wave));
        }
        return carryDrift = Vector3.Lerp(carryDrift, drift, 1f - Mathf.Exp(-Time.deltaTime * 15));
    }
}
