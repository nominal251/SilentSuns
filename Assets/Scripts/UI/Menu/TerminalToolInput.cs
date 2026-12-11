using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace SilentSuns.Menu
{
    // Instruments borrow the pointer while in use. They do not pause the world.
    public static class TerminalToolInput
    {
        private static UnityEngine.Object owner;
        private static Action close;
        private static Action escape;
        private static CursorLockMode previousLock;
        private static bool previousVisible;
        private static bool confinePointer;
        private static int releaseFrame = -1;
        public static UnityEngine.Object CurrentTool => owner;
        public static bool BlocksInput => owner != null || Time.frameCount <= releaseFrame;

        public static void Begin(UnityEngine.Object tool, Action closeTool, Action exitOnEscape = null, bool confine = false)
        {
            CloseActive();
            previousLock = Cursor.lockState;
            previousVisible = Cursor.visible;
            owner = tool;
            close = closeTool;
            escape = exitOnEscape;
            confinePointer = confine;
            Cursor.lockState = confine ? CursorLockMode.Confined : CursorLockMode.None;
            Cursor.visible = true;
        }

        private static RaycastHit[] pointerHits = new RaycastHit[8];

        // A console moves the lens away from the operator. Their own capsule can then
        // stand between the lens and the controls, even when the body mesh is hidden.
        public static bool TryGetPhysicalHit(Camera camera, Ray ray, float reach, out RaycastHit hit)
        {
            if (!Physics.Raycast(ray, out hit, reach)) return false;
            var body = hit.rigidbody;
            if (!body || !camera.transform.IsChildOf(body.transform)) return true;

            int count;
            while ((count = Physics.RaycastNonAlloc(ray, pointerHits, reach)) == pointerHits.Length)
                Array.Resize(ref pointerHits, pointerHits.Length * 2);

            float nearest = float.PositiveInfinity;
            hit = default;
            for (int i = 0; i < count; i++)
            {
                var candidate = pointerHits[i];
                if (candidate.rigidbody == body || candidate.distance >= nearest) continue;
                hit = candidate;
                nearest = candidate.distance;
            }
            return nearest < float.PositiveInfinity;
        }

        public static void End(UnityEngine.Object tool)
        {
            if (owner != tool) return;
            owner = null;
            confinePointer = false;
            close = null;
            escape = null;
            Cursor.lockState = previousLock;
            Cursor.visible = previousVisible;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            // The selection click must not also interact with something in the world.
            releaseFrame = Time.frameCount;
        }

        // Pause and game over close the tool before taking over the cursor themselves.
        public static void CloseActive() => close?.Invoke();

        // A computer can use Escape for its exit animation before pause reads the key.
        public static bool TryExitOnEscape()
        {
            if (owner == null || escape == null) return false;
            escape();
            return true;
        }

        private static void RestoreFocus(bool focused)
        {
            if (focused && owner && confinePointer && !TerminalPause.BlocksGameplayInput)
                Cursor.lockState = CursorLockMode.Confined;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            owner = null;
            close = null;
            escape = null;
            releaseFrame = -1;
            confinePointer = false;
            Application.focusChanged -= RestoreFocus;
            Application.focusChanged += RestoreFocus;
        }
    }
}
