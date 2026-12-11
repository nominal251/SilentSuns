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
        if (!view || !view.Active || closing) return;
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
            keyboardHeld ? kb == null || !kb.enterKey.isPressed : pad == null || !pad.buttonSouth.isPressed)) Release();
        bool enter = kb != null && kb.enterKey.wasPressedThisFrame;
        bool submit = pad != null && pad.buttonSouth.wasPressedThisFrame;
        if (held || !(click || enter || submit)) return;
        if (!selected && !click && commands.Length != 0) Select(commands[0].button);
        var button = selected;
        if (!button) return;
        bool accepted = button.CanPressOnScreen;
        held = button;
        mouseHeld = click;
        keyboardHeld = enter;
        button.Interact(user);
        if (accepted && button.TryGetComponent<EventTrigger>(out var trigger)) trigger.Fire(user.transform);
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

    private void Release()
    {
        if (held) held.StopInteract();
        held = null;
    }

    public void StopInteract() { }

    private void RequestExit()
    {
        if (closing) return;
        closing = true;
        Select(null);
        Release();
        view.Return(EndUse);
    }

    public void EndUse()
    {
        Select(null);
        Release();
        if (view && view.Active) view.Restore();
        user = null;
        closing = false;
        TerminalToolInput.End(this);
    }

    private void OnDisable() => EndUse();
    private void OnApplicationFocus(bool active) { if (!active) Release(); }
}
