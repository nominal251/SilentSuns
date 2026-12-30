using SilentSuns.Menu;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(FieldMechanism))]
public sealed class LandingGearStation : MonoBehaviour
{
    static readonly string[] Controls = {"PortValve","NoseValve","StarboardValve","HandPump"};
    static readonly string[] Names = {"PORT","NOSE","STBD","PUMP"};
    FieldMechanism panel;
    MasterComputerView view;
    BoxCollider[] handles;
    Light workLight;
    readonly System.Collections.Generic.Queue<(int index, int direction)> pending = new();
    readonly BoxCollider[] grips = new BoxCollider[4];
    readonly Quaternion[] atRest = new Quaternion[4];
    SurveyLegs.EquipmentReach hands;
    int working = -1;
    float reach, stroke, idle, lean, holdViewUntil;
    Vector2 lastClick;
    bool repeatClick;
    Vector3 workCentre;
    int selected;
    bool closing, usePad;
    float releaseAt;
    ResourceManager Ship => TerminalGameSession.Manager ? TerminalGameSession.Manager.Resources : null;
    public bool Damaged => Ship && Ship.SectionDamaged(ResourceManager.HullSection.LandingGear);
    public bool Busy => view && view.Active;

    void Awake()
    {
        panel = GetComponent<FieldMechanism>();
        view = gameObject.AddComponent<MasterComputerView>();
        handles = GetComponentsInChildren<BoxCollider>();
        foreach (var handle in handles)
        {
            int index = System.Array.IndexOf(Controls,handle.name);
            if (index < 0) continue;
            grips[index] = handle;
            atRest[index] = Quaternion.Inverse(transform.rotation)*handle.transform.rotation;
        }
        if (!Damaged) panel.SetGearReady();
        workLight = new GameObject("Strut inspection light").AddComponent<Light>();
        workLight.transform.SetParent(transform,false);
        workLight.transform.localPosition = new Vector3(-.025f,.41f,-.78f);
        workLight.type = LightType.Spot;
        workLight.range = 1.15f * transform.lossyScale.x;
        workLight.spotAngle = 97;
        workLight.innerSpotAngle = 76;
        workLight.color = new Color(.88f,.93f,1);
        workLight.intensity = 0;
        workLight.enabled = false;
    }

    public void Damage()
    {
        if (!Ship || Damaged) return;
        panel.ResetMachine();
        Ship.ApplyHullDamageAtSection(ResourceManager.HullSection.LandingGear);
    }

    public void BeginRepair()
    {
        if (Busy || !Damaged || !Camera.main || TerminalToolInput.BlocksInput ||
            TerminalPause.BlocksGameplayInput || DerelictShipEvent.PowerInterrupted) return;
        hands ??= new SurveyLegs.EquipmentReach(transform.parent,true);
        selected = 3;
        lean = holdViewUntil = 0;
        repeatClick = false;
        // Centre the struts at the height of the pump.
        var pivot = transform.InverseTransformPoint(grips[3].bounds.center);
        workCentre = transform.TransformPoint(0,pivot.y + .015f,pivot.z);
        usePad = Gamepad.current != null && Gamepad.current.buttonSouth.isPressed;
        TerminalToolInput.Begin(this, EndUse, Leave, confine:true);
        var face = transform.parent;
        // Look down over the hands, leaving both the CRT and the feet visible.
        var direction = face.rotation * Quaternion.Euler(14,0,0);
        view.Begin(face.TransformPoint(0,-.275f,-.19f),direction*Vector3.forward,
            direction*Vector3.up,1.32f,1.09f,false);
    }

    public void ShowStatus(LanderReadout screen)
    {
        if (!Busy)
            screen.Show("IN ORBIT","GEAR DAMAGED","Balance the struts below","REPAIR",true);
        else if (panel.Complete)
            screen.Show("IN ORBIT","GEAR READY","Landing unlocked","LAND",false);
        else
        {
            string action = panel.Pressure == 0 ? "Pump to build pressure" : "Match the yellow marks";
            string hint = usePad ? "A extend  X retract  B exit" : "Left extend  Right retract";
            screen.Show($"OIL {panel.Pressure}/4",action,hint,usePad ? Names[selected] : "REPAIR",true);
        }
    }

    void Update()
    {
        float lightLevel = DerelictShipEvent.PowerInterrupted ? 0 :
            Busy ? .37f : Damaged ? .21f : 0;
        workLight.intensity = Mathf.MoveTowards(workLight.intensity,
            lightLevel * transform.lossyScale.x * transform.lossyScale.x,Time.deltaTime);
        workLight.enabled = workLight.intensity > 0;
        if (!Busy) return;
        if (DerelictShipEvent.PowerInterrupted || !Camera.main) { EndUse(); return; }
        if (TerminalPause.BlocksGameplayInput || Time.timeScale == 0) return;
        panel.Tick(Time.deltaTime);
        if (closing || !view.Settled) return;
        // Stay over the struts across a burst of strokes. Return to the
        // readout after the hand withdraws, or when changing pad selection.
        bool workingNow = pending.Count > 0 || (working >= 0 && (!usePad || working == selected));
        if (workingNow) holdViewUntil = Time.time + .85f;
        bool close = !GamePreferences.ReducedMotion && (panel.Complete ?
            Time.time < releaseAt - .81f : workingNow || Time.time < holdViewUntil);
        lean = Mathf.MoveTowards(lean, close ? 1 : 0, Time.deltaTime / (close ? .42f : .58f));
        view.LeanTo(workCentre,1.12f,.775f,lean);
        AnimateRepair(Time.deltaTime);
        if (panel.Complete)
        {
            if (Time.time >= releaseAt) Leave();
            return;
        }

        int direction = 0;
        var pad = Gamepad.current;
        if (pad != null)
        {
            if (pad.buttonEast.wasPressedThisFrame) { Leave(); return; }
            bool left = pad.dpad.left.wasPressedThisFrame || pad.leftStick.left.wasPressedThisFrame;
            bool right = pad.dpad.right.wasPressedThisFrame || pad.leftStick.right.wasPressedThisFrame;
            if (left || right)
            {
                selected = (selected + (left ? 3 : 1)) % 4;
                usePad = true;
                holdViewUntil = 0;
            }
            if (pad.buttonSouth.wasPressedThisFrame) direction = 1;
            if (pad.buttonWest.wasPressedThisFrame) direction = -1;
            if (direction != 0) usePad = true;
        }
        var mouse = Mouse.current;
        // A camera move alone must not retarget consecutive pump strokes.
        // As soon as the pointer moves, pick against the current world view.
        if (usePad || mouse == null || lean <= 0 || (mouse.position.ReadValue()-lastClick).sqrMagnitude > 9)
            repeatClick = false;
        if (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame))
        {
            usePad = false;
            if (!repeatClick)
            {
                lastClick = mouse.position.ReadValue();
                var ray = Camera.main.ScreenPointToRay(lastClick);
                int hit = -1;
                foreach (var handle in handles)
                    if (handle.Raycast(ray,out _,5)) { hit = System.Array.IndexOf(Controls,handle.name); break; }
                if (hit < 0) return;
                selected = hit;
                repeatClick = true;
            }
            direction = mouse.leftButton.wasPressedThisFrame ? 1 : -1;
        }
        if (direction == 0 || (selected == 3 && direction < 0)) return;
        if (pending.Count < 4) pending.Enqueue((selected,direction));
    }

    void AnimateRepair(float dt)
    {
        if (working < 0)
        {
            if (pending.Count == 0) return;
            working = pending.Peek().index;
        }
        stroke = Mathf.Max(0,stroke-dt);
        bool same = pending.Count > 0 && pending.Peek().index == working;
        bool withdraw = stroke == 0 && !same && (pending.Count > 0 || idle >= .50f || panel.Complete);
        if (stroke == 0) idle += dt;
        reach = Mathf.MoveTowards(reach,withdraw ? 0 : 1,dt/(withdraw ? .32f : .4f));
        if (reach <= 0)
        {
            hands.Hide();
            working = -1;
            return;
        }
        // Commit on contact. A second stroke can use the same grip.
        if (reach >= 1 && same && stroke == 0)
        {
            var request = pending.Dequeue();
            idle = 0;
            stroke = .43f;
            if (panel.Operate(Controls[working],request.direction) && panel.Complete)
            {
                pending.Clear();
                Ship.RestoreLandingGear();
                releaseAt = Time.time + 1.2f;
            }
        }

        var handle = grips[working];
        var relative = Quaternion.Inverse(transform.rotation)*handle.transform.rotation;
        var delta = relative * Quaternion.Inverse(atRest[working]);
        float turn = Vector3.SignedAngle(Vector3.up,delta*Vector3.up,Vector3.forward);
        bool pump = working == 3;
        var centre = handle.transform.TransformPoint(handle.center);
        if (pump)
        {
            // The collider covers the entire lever, including the hinge.
            // The red sleeve is 201.6 mm down the arm in the panel model.
            centre = handle.transform.position + transform.TransformVector(delta * Vector3.down * .2016f);
        }
        else
        {
            // Span the short selector bar with the palm just outside its hub.
            var edge = new Vector3(working==0 ? -.008f : .008f,0,-.014f);
            centre += transform.TransformDirection(delta*edge);
        }
        float lift = Mathf.SmoothStep(0,1,reach/.85f);
        float close = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.68f,1,reach));
        hands.WorkGrip(transform,centre,turn,pump,working==0,lift,close,anchorToHandle:true);
    }

    void ReleaseGrip()
    {
        pending.Clear();
        working = -1;
        reach = stroke = idle = 0;
        hands?.Hide();
    }

    void Leave()
    {
        if (!Busy || closing) return;
        ReleaseGrip();
        closing = true;
        view.Return(EndUse);
    }
    void EndUse()
    {
        ReleaseGrip();
        if (Busy) view.Restore();
        closing = false;
        TerminalToolInput.End(this);
    }
    void OnDisable()
    {
        if (workLight) workLight.enabled = false;
        if (TerminalToolInput.CurrentTool == this) EndUse();
    }
}
