using UnityEngine;

// One player-sized reach for loose controls. Track the moving handle, not
// the much larger invisible box used for picking it with the cursor.
internal sealed class ControlReach
{
    Transform plane, part;
    SurveyLegs.EquipmentReach hand;
    SurveyLegs suit;
    Component target, candidate, finished;
    Camera eye;
    float savedNear;
    const float GloveNear = .035f;
    Vector3 point;
    Quaternion neutral;
    float hover, lift, grip, until;
    bool gripped, bar;
    Button key;
    RotarySwitch dial;

    public bool Active => plane && plane.gameObject.activeSelf;
    internal bool ReachingFor(Component control) => control && Active && gripped && target == control;
    internal bool AtContact => Active && gripped && lift >= 1f && grip >= 1f;

    // Count the operating stroke from contact, including for a tap from rest.
    internal void BeginStroke()
    {
        float duration = dial ? Mathf.Max(.24f, dial.animationDuration) :
            target is FlipSwitch2 lever ? Mathf.Max(.26f, lever.animationDuration) : key ? .085f : .26f;
        until = Time.time + duration + .045f;
    }

    public bool Working => Active && gripped &&
        (Time.time < until || (dial && dial.Turning));
    // The previous frame must have shown the glove closed over the handle.
    internal MasterComputerSelector HeldSelector =>
        Active && lift >= 1f && grip >= 1f && dial && !dial.Turning
            ? target as MasterComputerSelector : null;

    public void Aim(Camera view, Component control, bool use)
    {
        if (!view) { Hide(); return; }
        if (candidate != control)
        {
            candidate = control;
            finished = null;
            hover = 0;
        }
        hover += Time.deltaTime;
        if (control is MasterComputerSelector && !SilentSuns.Menu.TerminalToolInput.BlocksInput) return;
        if (!control || (!use && (control == finished || Working || hover < .09f))) return;
        if (target == control && !use) return;

        if (control is not (FlipSwitch or FlipSwitch2 or Button or RotarySwitch or MasterComputerSelector)) return;
        var selector = control as MasterComputerSelector;
        var knob = selector ? selector.GetComponentInChildren<RotarySwitch>() : control as RotarySwitch;
        var toggle = control as FlipSwitch;
        var lever = control as FlipSwitch2;
        var button = control as Button;
        if (button && (button.GetComponentInParent<SampleItem>() ||
                       button.GetComponentInParent<ExcavationDrillObjective>())) return;
        Transform moving = knob ? knob.dial : toggle ? toggle.lever :
            lever ? lever.lever : button ? button.transform : null;
        if (!moving) return;

        if (eye && eye != view)
        {
            Dispose();
            plane = null;
        }
        if (!plane)
        {
            plane = new GameObject("Control reach").transform;
            plane.SetParent(view.transform, true);
            hand = new SurveyLegs.EquipmentReach(plane);
        }
        if (!Active || target != control)
        {
            lift = grip = 0;
            gripped = false;
            target = control;
            eye = view;
            suit = view.GetComponentInParent<SurveyLegs>();
            key = button;
            dial = knob;
            part = moving;
            bar = lever && lever.AcceptsCollect;
            var mesh = moving;
            if (bar)
                foreach (var child in moving.GetComponentsInChildren<Transform>())
                    if (child.name == "Pull handle") { mesh = child; break; }
            point = mesh.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh
                ? part.InverseTransformPoint(mesh.TransformPoint(filter.sharedMesh.bounds.center))
                : Vector3.zero;
            if (!bar && !key && !selector && filter && filter.sharedMesh)
            {
                var bounds = filter.sharedMesh.bounds;
                // The paddle pivots at the bottom. Take the exposed rib at the tip.
                point.y = bounds.max.y;
                if (!knob) point.z = Mathf.Lerp(bounds.center.z, bounds.max.z, .56f);
            }
            neutral = part.localRotation;
            plane.gameObject.SetActive(true);
        }
        if (suit && bar) suit.FreeHands(use ? 2f : .35f);
        if (!use) return;
        neutral = part.localRotation;
        gripped = true;

        // Keep the approach active until the caller commits or cancels it.
        until = Time.time + .3f;
    }

    public void Draw(bool awaitingTurn = false)
    {
        if (!Active) return;
        if (!eye || !part || !target || !target.gameObject.activeInHierarchy) { Hide(); return; }
        var cam = eye.transform;
        var at = key ? key.FingerContact(cam.forward) : part.TransformPoint(point);
        var delta = at - cam.position;
        if ((target is not MasterComputerSelector && delta.sqrMagnitude > 1.1f*1.1f && !gripped) || delta.sqrMagnitude > 12 || Vector3.Dot(delta.normalized,cam.forward) < .46f)
        { Hide(); return; }

        // Leave the glove seated between consecutive stops on the same dial.
        bool keepDial = dial && target is RotarySwitch && gripped && candidate == target && Time.time < until + .84f;
        bool hold = Working || awaitingTurn || keepDial;
        bool ready = candidate == target && (!gripped || key);
        float travel = target is RotarySwitch ? (hold ? .29f : .36f) : (hold ? .22f : .29f);
        lift = Mathf.MoveTowards(lift,hold || ready ? 1 : 0,Time.deltaTime / travel);
        if (lift <= 0)
        {
            // Only suppress a repeat hover while the same control is still under the pointer.
            var done = gripped && candidate == target ? target : null;
            Hide();
            candidate = finished = done;
            return;
        }
        // The normal ship near plane can slice through the palm at
        // arm's length. Borrow a closer plane only for this reach.
        if (savedNear == 0 && eye.nearClipPlane > GloveNear)
        {
            savedNear = eye.nearClipPlane;
            eye.nearClipPlane = GloveNear;
        }
        if (suit)
        {
            if (bar) suit.FreeHands(.35f);
            suit.UsingControl(true);
        }
        float reach = Mathf.SmoothStep(0,1,lift);
        if (target is MasterComputerSelector && dial)
        {
            float squeeze = hold ? Mathf.SmoothStep(0,1,Mathf.InverseLerp(.35f,.92f,reach)) : ready ? .65f * reach : 0;
            grip = Mathf.MoveTowards(grip, squeeze, Time.deltaTime / (hold ? .085f : .19f));
            hand.Selector(cam,part,reach,grip);
            return;
        }
        if (!bar && !key)
        {
            // Keep the hand open until it clears the near side of the handle.
            float closure = dial ? Mathf.InverseLerp(.62f, .98f, reach) : Mathf.InverseLerp(.42f, .95f, reach);
            float wrap = hold ? Mathf.SmoothStep(0, 1, closure) : ready ? (dial ? .2f : .35f) : 0;
            grip = Mathf.MoveTowards(grip, wrap, Time.deltaTime / (dial ? .165f : hold ? .108f : .14f));
            hand.PanelGrip(cam,part,at,dial,reach,grip);
            return;
        }
        float angle = 0;
        if (!key) angle = Mathf.Clamp(Mathf.DeltaAngle(neutral.eulerAngles.x,part.localEulerAngles.x)*.16f,-15,15);
        float pressure = hold ? 1 : ready ? (key ? .56f : .34f) * reach : 0;
        float gripTime = hold ? .077f : .14f;
        grip = Mathf.MoveTowards(grip, pressure, Time.deltaTime / gripTime);
        var inward = key ? key.PressDirection(cam.forward) : delta.normalized;
        hand.Operate(cam,at,inward,reach,grip,angle*grip,key,bar);
    }

    public void Hide()
    {
        if (savedNear > 0 && eye && Mathf.Approximately(eye.nearClipPlane, GloveNear))
            eye.nearClipPlane = savedNear;
        savedNear = 0;
        if (suit && Active) suit.UsingControl(false);
        if (plane) plane.gameObject.SetActive(false);
        finished = candidate = target = null;
        hover = lift = grip = 0;
        gripped = false;
    }

    public void Dispose()
    {
        Hide();
        if (plane) Object.Destroy(plane.gameObject);
    }
}

// Shared by loose panel controls, locker modules and carried disks.
// A click requests a short approach. Hover alone never moves the player.
internal sealed class ControlApproach
{
    internal Behaviour Target { get; private set; }
    PlayerMovement pilot;
    Rigidbody body;
    Transform eye;
    Vector3 point;
    float goal, deadline, speed;
    bool blocked;

    internal void Stop()
    {
        if (body && !body.isKinematic && speed > 0)
            body.linearVelocity = pilot && pilot.IsOnFoot ? Vector3.up * body.linearVelocity.y : Vector3.zero;
        body = null;
        Target = null;
        speed = 0;
        blocked = false;
    }

    // Return true only when the original control can take the queued press.
    internal bool Ready(PlayerMovement player, Transform view, Behaviour control, Vector3 contact,
        float range, bool pressed)
    {
        if (body && (!InputHandler.instance || !Target || Target != control || !control.isActiveAndEnabled ||
            Time.time > deadline || !player || !player.isActiveAndEnabled ||
            player.movementLocked || player.InServiceBay || player.inMinigame ||
            InputHandler.instance.moveInput.sqrMagnitude > .01f || InputHandler.instance.jumpPressed))
        {
            Stop();
            return false;
        }
        if (!pressed && !body) return false;
        if (!control) return false;
        // Scripted views position the camera independently of the player body.
        if (!player || !player.isActiveAndEnabled) return pressed;
        pilot = player;
        eye = view;
        point = contact;
        goal = range;
        Vector3 delta = point - eye.position;
        // Leave some tolerance if the front of the console stops the capsule.
        float allowance = blocked ? .135f : body ? .016f : .085f;
        if (delta.magnitude <= goal + allowance)
        {
            Stop();
            return true;
        }
        if (blocked) { Stop(); return false; }
        if (!body)
        {
            var rb = player.GetComponent<Rigidbody>();
            if (!rb || rb.isKinematic || pilot.movementLocked || pilot.inMinigame ||
                InputHandler.instance.moveInput.sqrMagnitude > .01f) return false;
            body = rb;
            Target = control;
            deadline = Time.time + 2.6f;
        }
        return false;
    }

    internal void Step()
    {
        if (!body) return;
        if (!Target || !eye || !pilot || !pilot.isActiveAndEnabled || body.isKinematic ||
            pilot.movementLocked || pilot.inMinigame || pilot.InServiceBay ||
            SilentSuns.Menu.TerminalPause.BlocksGameplayInput || SilentSuns.Menu.TerminalToolInput.BlocksInput ||
            !InputHandler.instance || InputHandler.instance.moveInput.sqrMagnitude > .01f)
        {
            Stop();
            return;
        }

        Vector3 delta = point - eye.position;
        float remaining = delta.magnitude - goal;
        if (pilot.IsOnFoot)
        {
            if (!pilot.TryGetGround(out _) || Mathf.Abs(delta.y) >= goal) { Stop(); return; }
            float horizontal = Mathf.Sqrt(goal*goal - delta.y*delta.y);
            delta.y = 0;
            remaining = delta.magnitude - horizontal;
        }
        float dt = Time.fixedDeltaTime;
        float limit = Mathf.Min(2.3f, Mathf.Sqrt(12f*Mathf.Max(0,remaining)));
        speed = Mathf.MoveTowards(speed,limit,8f*dt);
        float travel = Mathf.Clamp(remaining,0,speed*dt);
        var direction = delta.normalized;
        // The capsule can brush the terrain on a slight rise toward the dock.
        // Keep normal rigidbody collisions active and stop for actual barriers.
        if (body.SweepTest(direction,out var hit,travel+.025f,QueryTriggerInteraction.Ignore) &&
            !(pilot.IsOnFoot && hit.normal.y >= .72f))
        {
            travel = Mathf.Min(travel,Mathf.Max(0,hit.distance-.025f));
            if (travel < .0005f && remaining > .016f) blocked = true;
        }
        if (pilot.IsOnFoot && !pilot.HasFootingAhead(direction * (travel + .52f)))
        {
            Stop();
            return;
        }
        var gravity = pilot.IsOnFoot ? Vector3.up * body.linearVelocity.y : Vector3.zero;
        body.linearVelocity = gravity + direction*(travel/dt);
    }
}
