using System;
using SilentSuns.Menu;
using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(-40)]
[RequireComponent(typeof(MeshRenderer))]
public class ShipInstrumentStation : MonoBehaviour, Interactable
{
    [Serializable]
    private struct Command
    {
        public string label;
        public Button button;
    }

    [SerializeField] private Command[] commands;
    [SerializeField, Range(8f, 65f)] private float rightPanDegrees = 8f;
    [SerializeField, Range(8f, 65f)] private float leftPanDegrees = 8f;
    private MasterComputerView view;
    private int openedFrame;
    private Button selected;
    private Button held;
    private bool closing, mouseHeld, keyboardHeld, pointerSelecting;
    private GameObject user;
    private Vector2 lastPointer;
    private Transform reachFrame;
    private SurveyLegs.EquipmentReach glove;
    private Vector3 fingertip;
    private float raised;
    private Vector3 reachVelocity;
    private readonly System.Collections.Generic.Queue<Button> taps = new();
    private Button pressed, contact, tapped;
    private float tapUntil;

    private void Start()
    {
        foreach (var command in commands)
        {
            if (!command.button) continue;
            command.button.RegisterStation(this);
            command.button.FinishConsoleKey();
        }
    }

    public void Interact(GameObject source)
    {
        if (!Camera.main || TerminalToolInput.BlocksInput || TerminalPause.BlocksGameplayInput ||
            TerminalShipIntro.IsActive || DerelictShipEvent.PowerInterrupted) return;
        var mesh = GetComponent<MeshFilter>().sharedMesh;
        var uv = mesh.uv;
        var vertices = mesh.vertices;
        int low = 0, high = 0;
        for (int i = 1; i < uv.Length; i++)
        {
            if (uv[i].y - uv[i].x * .01f < uv[low].y - uv[low].x * .01f) low = i;
            if (uv[i].y + uv[i].x * .01f > uv[high].y + uv[high].x * .01f) high = i;
        }
        var forward = -transform.up;
        var up = high == low ? transform.forward : transform.TransformVector(vertices[high] - vertices[low]).normalized;
        var facing = Quaternion.LookRotation(forward, up);
        var inverse = Quaternion.Inverse(facing);
        var center = transform.TransformPoint(mesh.bounds.center);
        var fit = new Bounds(Vector3.zero, Vector3.zero);
        foreach (var corner in vertices) fit.Encapsulate(inverse * (transform.TransformPoint(corner) - center));
        foreach (var command in commands)
        {
            if (!command.button || !command.button.TryGetComponent<Collider>(out var collider)) continue;
            var box = collider.bounds;
            for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                    for (int z = -1; z <= 1; z += 2)
                        fit.Encapsulate(inverse * (box.center + Vector3.Scale(box.extents, new Vector3(x,y,z)) - center));
        }
        user = source;
        // The art meshes have different scales. Keep the glove in world units.
        if (commands.Length > 0)
        {
            reachFrame = new GameObject("Instrument reach").transform;
            reachFrame.SetPositionAndRotation(center, facing);
            glove = new SurveyLegs.EquipmentReach(reachFrame);
        }
        TerminalToolInput.Begin(this, EndUse, RequestExit, confine: true);
        if (!view) view = gameObject.AddComponent<MasterComputerView>();
        var focus = new Vector3(fit.center.x, fit.center.y, fit.min.z);
        view.Begin(center + facing * focus, forward, up, fit.size.x, fit.size.y, rightPanDegrees: rightPanDegrees, leftPanDegrees: leftPanDegrees);
        pointerSelecting = Mouse.current != null;
        if (pointerSelecting) lastPointer = Mouse.current.position.ReadValue();
        openedFrame = Time.frameCount;
        Select(null);
    }

    private void Update()
    {
        // Keep the depressed cryo key in view until the black cover hides the station.
        if (!view || !view.Active || closing || TerminalTransition.EnteringVictory) return;
        if (TerminalPause.BlocksGameplayInput || DerelictShipEvent.PowerInterrupted || !Camera.main || !user || !user.activeInHierarchy)
        {
            EndUse();
            return;
        }
        if (!view.Settled || openedFrame == Time.frameCount) return;
        var mouse = Mouse.current;
        var pad = Gamepad.current;
        var kb = Keyboard.current;
        if (mouse != null && mouse.rightButton.wasPressedThisFrame || pad != null && pad.buttonEast.wasPressedThisFrame)
        {
            RequestExit();
            return;
        }
        bool click = mouse != null && mouse.leftButton.wasPressedThisFrame;
        if (mouse != null)
        {
            Vector2 pointer = mouse.position.ReadValue();
            if (click || pointer != lastPointer) pointerSelecting = true;
            lastPointer = pointer;
        }
        if (pointerSelecting && mouse != null)
        {
            var ray = Camera.main.ScreenPointToRay(mouse.position.ReadValue());
            Button physical = null;
            if (TerminalToolInput.TryGetPhysicalHit(Camera.main, ray, 4.5f, out var hit) && hit.collider.CompareTag("Interactable"))
                hit.collider.TryGetComponent(out physical);
            if (physical && !Array.Exists(commands, command => command.button == physical)) physical = null;
            Select(physical);
        }
        Vector2 direction = Vector2.zero;
        if (pad?.dpad.left.wasPressedThisFrame == true || kb?.leftArrowKey.wasPressedThisFrame == true) direction = Vector2.left;
        else if (pad?.dpad.right.wasPressedThisFrame == true || kb?.rightArrowKey.wasPressedThisFrame == true) direction = Vector2.right;
        else if (pad?.dpad.up.wasPressedThisFrame == true || kb?.upArrowKey.wasPressedThisFrame == true) direction = Vector2.up;
        else if (pad?.dpad.down.wasPressedThisFrame == true || kb?.downArrowKey.wasPressedThisFrame == true) direction = Vector2.down;
        if (direction != Vector2.zero && !held)
        {
            pointerSelecting = false;
            Select(Neighbour(direction));
        }

        if (held && (mouseHeld ? mouse == null || !mouse.leftButton.isPressed :
            keyboardHeld ? kb == null || !kb.enterKey.isPressed : pad == null || !pad.buttonSouth.isPressed)) held = null;
        bool enter = kb != null && kb.enterKey.wasPressedThisFrame;
        bool submit = pad != null && pad.buttonSouth.wasPressedThisFrame;
        if (!held && (click || enter || submit))
        {
            if (!selected && !click && commands.Length != 0) Select(commands[0].button);
            if (selected && taps.Count < 4)
            {
                held = selected;
                taps.Enqueue(held);
                mouseHeld = click;
                keyboardHeld = enter;
            }
        }

        // LateUpdate seats the finger. Commit before navigation and tuning
        // read the key, even if the input was released during the approach.
        if (pressed && (pressed != held || taps.Count != 0))
        {
            pressed.StopInteract();
            pressed = null;
        }
        if (!contact || taps.Count == 0 || taps.Peek() != contact) return;
        var button = taps.Dequeue();
        contact = null;
        if (!button.isActiveAndEnabled) return;
        pressed = tapped = button;
        tapUntil = Time.time + .065f;
        bool accepted = button.CanPressOnScreen;
        button.Interact(user);
        if (accepted && button && user && button.TryGetComponent<EventTrigger>(out var trigger))
            trigger.Fire(user.transform);
    }

    private void LateUpdate()
    {
        if (!reachFrame || !view || !view.Active || !view.Settled || closing) return;
        var down = pressed ? pressed : Time.time < tapUntil ? tapped : null;
        while (taps.Count > 0 && (!taps.Peek() || !taps.Peek().isActiveAndEnabled)) taps.Dequeue();
        var next = taps.Count > 0 ? taps.Peek() : null;
        var target = down ? down : next ? next : selected;
        if (!target && raised <= 0) return;
        bool starting = raised == 0;
        raised = Mathf.MoveTowards(raised, target ? 1 : 0, Time.deltaTime * (next ? 6 : 5));
        if (raised <= 0) { reachVelocity = Vector3.zero; glove.Hide(); return; }
        if (target)
        {
            var point = target.FingerContact(reachFrame.forward);
            if (!down && !next) point += reachFrame.TransformDirection(.021f,-.036f,-.052f);
            if (down || starting)
            {
                fingertip = point;
                reachVelocity = Vector3.zero;
            }
            else if (next)
            {
                fingertip = Vector3.MoveTowards(fingertip, point, Time.deltaTime * 3.4f);
                reachVelocity = Vector3.zero;
            }
            else fingertip = Vector3.SmoothDamp(fingertip, point, ref reachVelocity, .052f, 3.4f);
            if (!down && next && raised == 1 && fingertip == point) contact = next;
        }
        float lift = 1 - Mathf.SmoothStep(0, 1, raised);
        var rest = reachFrame.TransformDirection(.18f, -.52f, -.16f);
        glove.Point(reachFrame, fingertip + rest * lift, down ? 1 : 0, 22, lift);
    }

    private Button Neighbour(Vector2 direction)
    {
        if (!selected) return Array.Find(commands, command => command.button).button;
        Vector2 origin = Camera.main.WorldToScreenPoint(selected.transform.position);
        Button nearest = selected;
        float best = float.PositiveInfinity;
        foreach (var command in commands)
        {
            if (!command.button || command.button == selected) continue;
            Vector2 point = Camera.main.WorldToScreenPoint(command.button.transform.position);
            Vector2 gap = point - origin;
            float forward = Vector2.Dot(gap, direction);
            float sideways = Mathf.Abs(Vector2.Dot(gap, Vector2.Perpendicular(direction)));
            if (forward <= 0 || sideways > forward) continue;
            float score = forward + 3f * sideways;
            if (score >= best) continue;
            best = score;
            nearest = command.button;
        }
        return nearest;
    }

    private bool directionalFocus;
    private void Select(Button key)
    {
        bool directional = !pointerSelecting;
        if (key == selected && directional == directionalFocus) return;
        directionalFocus = directional;
        if (selected) selected.HighlightConsoleKey(false);
        selected = key;
        if (selected) selected.HighlightConsoleKey(true, directional);
    }

    private void CancelPress()
    {
        taps.Clear();
        if (pressed) pressed.StopInteract();
        contact = pressed = tapped = held = null;
        tapUntil = 0;
    }

    public void StopInteract() { }

    private void RequestExit()
    {
        if (closing) return;
        closing = true;
        glove?.Hide();
        Select(null);
        CancelPress();
        view.Return(EndUse);
    }

    public void EndUse()
    {
        Select(null);
        CancelPress();
        if (view && view.Active) view.Restore();
        if (reachFrame) Destroy(reachFrame.gameObject);
        reachFrame = null;
        glove = null;
        raised = 0;
        reachVelocity = Vector3.zero;
        user = null;
        closing = false;
        TerminalToolInput.End(this);
    }

    private void OnDisable() => EndUse();
    private void OnApplicationFocus(bool active) { if (!active) CancelPress(); }
}
