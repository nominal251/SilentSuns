using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SilentSuns.Menu
{
    // InputHandler owns the live controls. Settings changes this same copy.
    public static class TerminalBindings
    {
        public static InputActionAsset Controls
        {
            get; private set;
        }
        public static bool Listening => operation != null;
        public static int ConsumedFrame { get; private set; } = -1;
        private static InputActionRebindingExtensions.RebindingOperation operation;
        private const string Key = "SilentSuns.Input.Bindings";
        private static bool editing;
        private static string beforeEdit;
        // Stable bit positions per device. Rebinding a key preserves its action's behavior.
        private const string ModeKey = "SilentSuns.Input.PressModes";
        private static int modes, savedModes;
        public const float HoldSeconds = .35f;
        private static int ModeBit(string action, bool pad)
        {
            int bit = action switch {
                "Sprint" => 1, "Crouch" => 2, "Physics Interact" => 4, "Physics Rotate" => 8,
                "Jump" => 16, "Collect" => 32, _ => 0
            };
            return pad ? bit << 8 : bit;
        }
        public static bool CanChangeMode(string action) => ModeBit(action, false) != 0;
        public static bool OneShot(string action) => action == "Jump" || action == "Collect";
        public static bool UsesTap(string action, bool pad) =>
            OneShot(action) ^ ((modes & ModeBit(action, pad)) != 0);
        public static void ChangeMode(string action, bool pad)
        {
            if (editing) modes ^= ModeBit(action, pad);
        }
        private static void SaveModes()
        {
            savedModes = modes;
            PlayerPrefs.SetInt(ModeKey, modes);
        }
        public static bool HasChanges => editing && Controls != null &&
            (modes != savedModes || beforeEdit != Controls.SaveBindingOverridesAsJson());

        public static void BeginEdit()
        {
            if (editing) return;
            editing = true;
            beforeEdit = Controls?.SaveBindingOverridesAsJson();
        }
        public static bool ApplyEdits()
        {
            if (Listening || ConflictWarning().Length > 0) return false;
            if (Controls != null && HasChanges)
            {
                beforeEdit = Controls.SaveBindingOverridesAsJson();
                PlayerPrefs.SetString(Key, beforeEdit);
                SaveModes();
                PlayerPrefs.Save();
            }
            return true;
        }
        public static void DiscardEdits()
        {
            Cancel();
            if (editing) modes = savedModes;
            if (editing && Controls != null && beforeEdit != null)
                Controls.LoadBindingOverridesFromJson(beforeEdit);
        }
        public static void EndEdit() { DiscardEdits(); editing = false; beforeEdit = null; }

        public static string ConflictWarning()
        {
            var conflicts = new List<string>();
            var bindings = new List<(InputAction action, int index)>(Editable());
            for (int i = 0; i < bindings.Count; i++)
            {
                var first = bindings[i];
                string path = Normalize(first.action.bindings[first.index].effectivePath);
                if (path.Length == 0) continue;
                string reserved = ReservedAction(path);
                if (reserved.Length > 0)
                    conflicts.Add(Label(first.action, first.index) + " + " + reserved);
                for (int j = i + 1; j < bindings.Count; j++)
                {
                    var second = bindings[j];
                    if (ContextsOverlap(first.action, first.index, second.action, second.index) &&
                        path == Normalize(second.action.bindings[second.index].effectivePath))
                        conflicts.Add(Label(first.action, first.index) + " + " + Label(second.action, second.index));
                }
            }
            return conflicts.Count == 0 ? "" : "You have conflicting keybinds:\n\n" + string.Join("\n\n", conflicts);
        }

        public static InputActionAsset Initialize(InputActionAsset original)
        {
            if (Controls != null)
                return Controls;
            Controls = UnityEngine.Object.Instantiate(original);
            // On a fresh profile right-click latches the object until the next click (TDD 3.3).
            modes = savedModes = PlayerPrefs.GetInt(ModeKey, ModeBit("Physics Interact", false));
            string saved = PlayerPrefs.GetString(Key, "");
            if (!string.IsNullOrEmpty(saved))
            {
                try
                {
                    Controls.LoadBindingOverridesFromJson(saved);
                    // Leave keys used by older profiles alone. Unset only newly introduced
                    // defaults when a player's existing custom binding already uses that key.
                    foreach (var slot in Editable())
                    {
                        var binding = slot.action.bindings[slot.index];
                        if (binding.overridePath != null ||
                            (binding.path != "<Keyboard>/f" && binding.path != "<Keyboard>/c" &&
                             !IsController(slot.action,slot.index))) continue;
                        foreach (var existing in Editable())
                        {
                            var user = existing.action.bindings[existing.index];
                            if (user.overridePath == null || Normalize(user.overridePath) != Normalize(binding.path)
                                || !ContextsOverlap(slot.action,slot.index,existing.action,existing.index)) continue;
                            slot.action.ApplyBindingOverride(slot.index, "");
                            break;
                        }
                    }
                }
                catch (Exception) { Debug.LogWarning("Saved controls could not be read. Using defaults."); }
            }
            if (editing) beforeEdit = Controls.SaveBindingOverridesAsJson();
            return Controls;
        }

        public static IEnumerable<(InputAction action, int index)> Editable()
        {
            if (Controls == null)
                yield break;
            foreach (var action in Controls.FindActionMap("Player").actions)
            {
                if (action.name == "Debug" || action.name == "Look" || action.name == "ControllerLook")
                    continue;
                for (int i = 0; i < action.bindings.Count; i++)
                    if (!action.bindings[i].isComposite)
                        yield return (action, i);
            }
        }

        public static string Label(InputAction action, int index)
        {
            if (action.name == "Interact" && action.bindings[index].path == "<Mouse>/leftButton") return "INTERACT (ALTERNATE)";
            if (action.name == "Collect") return "COLLECT SAMPLE / CARRY DRILL";
            if (action.name == "Physics Interact") return "PICK UP / DROP";
            if (action.name == "Physics Rotate") return "ROTATE HELD OBJECT";
            if (action.name == "Physics Extend")
                return action.bindings[index].name == "positive" ? "MOVE OBJECT FARTHER" : "MOVE OBJECT CLOSER";
            string part = action.bindings[index].isPartOfComposite ? " " + action.bindings[index].name : "";
            string context = MovementContext(action, index);
            return (action.name + part).ToUpperInvariant() + (context.Length > 0 ? " (" + context + ")" : "");
        }

        public static string Description(InputAction action)
        {
            switch (action.name)
            {
                case "Physics Interact": return "Carry a loose object. Choose Hold or Tap to change how you drop it.";
                case "Collect": return "Pick up samples or the drill. Set it down inside the yellow stakes to drill. Dock the loaded drill on the round pad and pull the red lever.";
                case "Physics Rotate": return "Move the mouse or right stick to turn the held object. The camera stays still.";
                case "Physics Extend": return "Move the held object closer or farther. Scroll for small steps, or hold a key or controller button.";
                case "Interact": return "Use a switch, enter a station or start a field test.";
                case "Crouch": return "Crouch on foot. This key can also control descent in zero gravity.";
                default: return "Select to rebind. ESC cancels. Resolve conflicting actions before applying.";
            }
        }

        public static string MovementContext(InputAction action, int index)
        {
            // PlayerMovement ignores vertical movement on foot and sprint in zero gravity.
            if (action.name == "Collect" || action.name == "Sprint" || action.name == "Jump" || action.name == "Crouch") return "ON FOOT";
            if (action.name == "Roll" || action.name == "Reorient") return "IN SHIP";
            if (action.name == "Move")
                return action.bindings[index].name == "up" || action.bindings[index].name == "down" ?
                    "IN SHIP" : "ON FOOT + IN SHIP";
            return "";
        }

        // Jump and zero-G controls never run together, so they can share a button.
        private static bool ContextsOverlap(InputAction first, int firstIndex, InputAction second, int secondIndex)
        {
            string a = MovementContext(first, firstIndex);
            string b = MovementContext(second, secondIndex);
            return !((a == "ON FOOT" && b == "IN SHIP") || (a == "IN SHIP" && b == "ON FOOT"));
        }

        private static string ReservedAction(string path)
        {
            switch (Normalize(path))
            {
                case "<keyboard>/escape": case "<gamepad>/start": return "PAUSE MENU";
                // B is descend in free flight. Modal focus already consumes it as Back.
                case "<keyboard>/f12": return "SCREENSHOT";
                case "<keyboard>/f1": return "DEBUG GRAVITY TOGGLE";
                case "<keyboard>/j":
                case "<gamepad>/select": return "PLAYER MANUAL";
                case "<keyboard>/n": case "<gamepad>/dpad/left": return "FIELD MAP";
                case "<keyboard>/m": case "<gamepad>/dpad/right": return "CHOOSE TASK";
                default: return "";
            }
        }

        public static bool IsController(InputAction action, int index)
        {
            // Use the original device, even when the player has remapped its control.
            return action.bindings[index].path.StartsWith("<Gamepad>", StringComparison.OrdinalIgnoreCase);
        }

        public static bool Conflicts(InputAction action, int index, string path)
        {
            if (string.IsNullOrEmpty(path))
                return false;
            path = Normalize(path);
            if (ReservedAction(path).Length > 0) return true;
            foreach (var pair in Editable())
                if ((pair.action != action || pair.index != index) &&
                    ContextsOverlap(action, index, pair.action, pair.index) &&
                    string.Equals(Normalize(pair.action.bindings[pair.index].effectivePath), path, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        private static string Normalize(string path)
        {
            // Generic Shift/Ctrl bindings also cover the left and right versions.
            return (path ?? "").ToLowerInvariant().Replace("/leftshift", "/shift").Replace("/rightshift", "/shift")
                .Replace("/leftctrl", "/ctrl").Replace("/rightctrl", "/ctrl").Replace("/leftalt", "/alt").Replace("/rightalt", "/alt");
        }

        public static void Rebind(InputAction action, int index, Action<string> finished)
        {
            Cancel();
            bool pad = IsController(action, index);
            Controls.Disable();
            operation = action.PerformInteractiveRebinding(index)
                .WithControlsExcluding("<Pointer>/position").WithControlsExcluding("<Pointer>/delta")
                .WithControlsExcluding(pad ? "<Keyboard>" : "<Gamepad>")
                .WithControlsExcluding(pad ? "<Mouse>" : "<Touchscreen>")
                .WithCancelingThrough("<Keyboard>/escape").WithTimeout(10)
                .OnCancel(op => Finish("BINDING UNCHANGED", finished))
                .OnComplete(op =>
                {
                    // Keep duplicate choices visible so the player can fix either assignment.
                    Finish(ConflictWarning().Length > 0 ? "CONFLICT / CHANGE EITHER ASSIGNMENT BEFORE APPLYING" :
                        "BINDING CHANGED / APPLY TO SAVE", finished);
                });
            operation.Start();
        }

        private static void Finish(string message, Action<string> finished)
        {
            var old = operation;
            operation = null;
            old?.Dispose();
            Controls?.Enable();
            ConsumedFrame = Time.frameCount;
            finished?.Invoke(message);
        }

        public static void Cancel()
        {
            operation?.Cancel();
        }
        public static void Reset()
        {
            Cancel();
            Controls?.RemoveAllBindingOverrides();
            modes = 0;
            if (!editing) { SaveModes(); PlayerPrefs.DeleteKey(Key); PlayerPrefs.Save(); }
        }

        public static void ResetDevice(bool controller)
        {
            Cancel();
            if (Controls == null) return;
            foreach (var pair in Editable())
                if (IsController(pair.action, pair.index) == controller)
                    pair.action.RemoveBindingOverride(pair.index);
            modes &= controller ? 0xff : 0xff00;
            if (!controller) modes |= ModeBit("Physics Interact", false);
            if (!editing)
            {
                SaveModes();
                PlayerPrefs.SetString(Key, Controls.SaveBindingOverridesAsJson());
                PlayerPrefs.Save();
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRuntime()
        {
            Controls = null;
            modes = savedModes = 0;
            operation = null;
            ConsumedFrame = -1;
            editing = false;
            beforeEdit = null;
        }
    }
}
