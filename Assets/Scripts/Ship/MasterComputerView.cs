using SilentSuns.Menu;
using UnityEngine;
using UnityEngine.InputSystem;

// A normal exit backs away along the console sightline. Interruptions restore the original pose.
[DefaultExecutionOrder(500)]
public class MasterComputerView : MonoBehaviour
{
    private Camera camera;
    private Rigidbody body;
    private RigidbodyConstraints previousConstraints;
    private Vector3 savedPosition, startPosition, focusPosition, workingPosition;
    private Quaternion savedRotation, startRotation, focusRotation;
    private Vector2 look, smoothLook, initialPointer;
    private float elapsed;
    private bool returning, pointerMoved, transfer;
    private Vector3 exitBody, exitEye;
    private Quaternion exitRotation;
    [SerializeField, Min(.1f)] private float pullback = .86f;
    private System.Action finished;
    public bool Active => camera != null;
    public bool Settled => Active && !returning && elapsed >= .55f;

    public void Begin(Renderer screen)
    {
        float width = screen.transform.TransformVector(Vector3.right).magnitude;
        float height = screen.transform.TransformVector(Vector3.up).magnitude;
        Begin(screen.transform.position, screen.transform.forward, screen.transform.up, width, height);
    }

    private bool allowPan;
    private float rightPanLimit, leftPanLimit;

    public void Begin(Vector3 center, Vector3 forward, Vector3 up, float width, float height, bool pan = true, float rightPanDegrees = 8f, float leftPanDegrees = 8f)
    {
        camera = Camera.main;
        if (camera == null) return;
        savedPosition = camera.transform.localPosition;
        savedRotation = camera.transform.localRotation;
        startPosition = camera.transform.position;
        startRotation = camera.transform.rotation;
        body = camera.GetComponentInParent<Rigidbody>();
        if (body != null)
        {
            previousConstraints = body.constraints;
            body.constraints = RigidbodyConstraints.FreezeAll;
        }
        allowPan = pan;
        rightPanLimit = rightPanDegrees;
        leftPanLimit = leftPanDegrees;
        float tangent = Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * .5f);
        float distance = Mathf.Max(height / (2 * tangent * .72f), width / (2 * tangent * camera.aspect * .86f));
        workingPosition = focusPosition = center - forward * distance;
        focusRotation = Quaternion.LookRotation(forward, up);
        look = smoothLook = Vector2.zero;
        elapsed = 0; returning = pointerMoved = transfer = false;
        initialPointer = Mouse.current == null ? Vector2.zero : Mouse.current.position.ReadValue();
    }

    // Keep the exit pose tied to the original console, even mid-repair.
    internal void LeanTo(Vector3 target, float width, float height, float amount)
    {
        if (!Settled) return;
        float span = Mathf.Max(height, width / camera.aspect);
        float distance = span / (2 * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * .5f));
        var eye = target - focusRotation * Vector3.forward * Mathf.Max(.56f, distance);
        workingPosition = Vector3.Lerp(focusPosition, eye, Mathf.SmoothStep(0, 1, amount));
    }

    private void LateUpdate()
    {
        if (camera == null || TerminalTransition.EnteringVictory) return;
        elapsed += Time.unscaledDeltaTime;
        float t = Mathf.SmoothStep(0, 1, elapsed / .55f);
        if (returning)
        {
            var parent = camera.transform.parent;
            Vector3 position = transfer ? exitEye : parent == null ? savedPosition : parent.TransformPoint(savedPosition);
            Quaternion rotation = transfer ? startRotation : parent == null ? savedRotation : parent.rotation * savedRotation;
            camera.transform.SetPositionAndRotation(Vector3.Lerp(startPosition, position, t), Quaternion.Slerp(startRotation, rotation, t));
            if (t >= 1)
            {
                if (transfer && body)
                {
                    body.position = exitBody;
                    body.rotation = exitRotation;
                    body.transform.SetPositionAndRotation(exitBody,exitRotation);
                }
                Restore();
            }
            return;
        }
        if (Settled && allowPan)
        {
            Vector2 input = Vector2.zero;
            var mouse = Mouse.current;
            if (mouse != null)
            {
                Vector2 pointer = mouse.position.ReadValue();
                if ((pointer - initialPointer).sqrMagnitude > 9) pointerMoved = true;
                // Only pan at the edges, and never while dragging a log or scrollbar.
                if (pointerMoved && !mouse.leftButton.isPressed && !mouse.rightButton.isPressed)
                    input = new Vector2(Edge(pointer.x / Screen.width), -Edge(pointer.y / Screen.height));
            }
            if (Gamepad.current != null)
            {
                Vector2 stick = Gamepad.current.rightStick.ReadValue();
                if (stick.magnitude > GamePreferences.DeadZone)
                    input = new Vector2(GamePreferences.InvertHorizontal ? -stick.x : stick.x,
                        GamePreferences.InvertLook ? stick.y : -stick.y) * GamePreferences.ControllerSensitivity;
            }
            look += input * (38 * Time.unscaledDeltaTime);
            look = new Vector2(Mathf.Clamp(look.x, -leftPanLimit, rightPanLimit), Mathf.Clamp(look.y, -5, 34));
        }
        smoothLook = Vector2.Lerp(smoothLook, look, 1 - Mathf.Exp(-12 * Time.unscaledDeltaTime));
        camera.transform.SetPositionAndRotation(Vector3.Lerp(startPosition, workingPosition, t),
            Quaternion.Slerp(startRotation, focusRotation * Quaternion.Euler(smoothLook.y, smoothLook.x, 0), t));
    }

    private static float Edge(float value) => value < .14f ? -Mathf.Clamp01((.14f - value) / .14f) : value > .86f ? Mathf.Clamp01((value - .86f) / .14f) : 0;

    public void Return(System.Action onFinished)
    {
        if (camera == null) { onFinished(); return; }
        if (returning) return;
        finished = onFinished;
        bool focused = Settled;
        returning = true; elapsed = 0;
        startPosition = camera.transform.position;
        startRotation = camera.transform.rotation;
        if (focused && body && !body.useGravity && camera.transform.parent == body.transform &&
            body.TryGetComponent<PlayerMovement>(out var pilot) && !pilot.IsOnFoot)
            PlanExit();
    }

    private void PlanExit()
    {
        // Rotate the pilot too, so the next frame of free look starts here.
        exitRotation = startRotation * Quaternion.Inverse(savedRotation);
        Vector3 eyeOffset = exitRotation * Vector3.Scale(savedPosition,body.transform.lossyScale);
        Vector3 goal = focusPosition - (focusRotation * Vector3.forward) * pullback - eyeOffset;
        Vector3 delta = goal - body.position;
        float reach = delta.magnitude;
        if (reach > .001f && body.SweepTest(delta.normalized, out var hit, reach, QueryTriggerInteraction.Ignore))
            reach = Mathf.Max(0, hit.distance - .055f);
        var shell = body.GetComponentInChildren<CapsuleCollider>();
        var turn = exitRotation * Quaternion.Inverse(body.rotation);
        var shellOffset = shell ? turn * (shell.transform.position - body.position) : Vector3.zero;
        var shellFacing = shell ? turn * shell.transform.rotation : Quaternion.identity;
        for(int i=0; i<=12; i++)
        {
            var at = body.position + delta.normalized * (reach * (1-i/12f));
            var eye = at + eyeOffset;
            bool clear = true;
            if (shell)
            {
                foreach (var other in Physics.OverlapSphere(at, shell.bounds.extents.magnitude + eyeOffset.magnitude + .15f,
                    Physics.AllLayers, QueryTriggerInteraction.Ignore))
                {
                    if (other.attachedRigidbody==body || Physics.GetIgnoreCollision(shell,other) ||
                        Physics.GetIgnoreLayerCollision(shell.gameObject.layer,other.gameObject.layer)) continue;
                    if (Physics.ComputePenetration(shell,at+shellOffset,shellFacing,other,other.transform.position,other.transform.rotation,out _,out _))
                    { clear=false; break; }
                }
            }
            if(!clear) continue;
            // Keep the near plane clear even when the lens sits outside the capsule.
            var radius = camera.nearClipPlane * (1 + Mathf.Tan(camera.fieldOfView*Mathf.Deg2Rad*.5f) * camera.aspect);
            foreach (var obstacle in Physics.OverlapSphere(eye,Mathf.Max(.10f,radius),Physics.AllLayers,QueryTriggerInteraction.Ignore))
                if (obstacle.attachedRigidbody!=body) { clear=false; break; }
            if (!clear) continue;
            exitBody=at;
            exitEye=eye;
            transfer=true;
            return;
        }
    }

    // Pause, death, and scene changes release immediately so they can own the camera and pointer.
    public void Restore()
    {
        if (camera != null)
        {
            camera.transform.localPosition = savedPosition;
            camera.transform.localRotation = savedRotation;
        }
        if (body != null) body.constraints = previousConstraints;
        camera = null; body = null;
        var callback = finished; finished = null;
        callback?.Invoke();
    }
    private void OnDisable() => Restore();
}
