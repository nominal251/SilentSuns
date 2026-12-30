using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SilentSuns.Menu.Tests
{
    public partial class TerminalMenuTests
    {
        private static Component LiveInput() => (Component)Object.FindFirstObjectByType(GameplayType("InputHandler"));
        private static int BindingIndex(string action, string path) => TerminalBindings.Controls.FindAction(action).bindings.ToList().FindIndex(b => b.path == path);
        private static void SetTestBinding(string action, string path, string replacement)
        {
            TerminalBindings.Controls.FindAction(action).ApplyBindingOverride(BindingIndex(action, path), replacement);
        }
        private IEnumerator LoadInputScene()
        {
            yield return SceneManager.LoadSceneAsync(TerminalShipIntro.ShipScene);
            yield return null;
            yield return null;
            var player = SurfacePlayer();
            HoldPlayer(player);
            var body = player.GetComponent<Rigidbody>();
            body.interpolation = RigidbodyInterpolation.None;
            player.transform.position = body.position = new Vector3(0, 200, 0);
            player.transform.rotation = body.rotation = Quaternion.identity;
            body.detectCollisions = false;
            player.transform.Find("Player Camera").localRotation = Quaternion.identity;
            Physics.SyncTransforms();
            // Settle the test teleport before placing a raycast target in front of the camera.
            yield return new WaitForFixedUpdate();
            yield return null;
            Assert.That(TerminalPause.BlocksGameplayInput, Is.False);
        }
        private static GameObject PickupTarget(Component player)
        {
            var target = GameObject.CreatePrimitive(PrimitiveType.Cube);
            target.name = "Input test pickup";
            var view = player.transform.Find("Player Camera");
            target.transform.position = view.position + view.forward * 1.2f;
            target.transform.localScale = Vector3.one * .3f;
            target.AddComponent<Rigidbody>().useGravity = false;
            target.AddComponent(GameplayType("PhysicsInteractable"));
            Physics.SyncTransforms();
            return target;
        }

        [UnityTest, Category("Menu"), Category("InputIntegration")]
        public IEnumerator ControlsOnlyConflictInSharedContexts()
        {
            yield return ReadyMain();
            Click("Main Menu/Terminal Settings");
            Assert.IsTrue(MainSettings.CanApply, TerminalBindings.ConflictWarning());
            SetTestBinding("Crouch", "<Keyboard>/ctrl", "<Keyboard>/space");
            Assert.IsFalse(MainSettings.CanApply);
            StringAssert.Contains("JUMP", TerminalBindings.ConflictWarning());
            StringAssert.Contains("CROUCH", TerminalBindings.ConflictWarning());
            MainSettings.DiscardChanges();
            Assert.IsTrue(MainSettings.CanApply);
        }

        [UnityTest, Category("Menu"), Category("InputIntegration")]
        public IEnumerator PhysicsBindingsUseSettingsApplyDiscardAndDeviceReset()
        {
            yield return ReadyMain();
            Click("Main Menu/Terminal Settings");
            MainSettings.ShowTab("KEYBINDS");
            yield return null;
            Assert.That(TerminalBindings.ConflictWarning(), Is.Empty, "Defaults must not conflict with existing controls.");
            foreach (bool pad in new[] { false, true })
            {
                MainSettings.ShowBindingDevice(pad);
                var labels = MainSettings.GetComponentsInChildren<TMPro.TMP_Text>().Select(t => t.text).ToArray();
                foreach (string name in new[] { "Carry object", "Rotate object", "Pull closer", "Push farther" })
                    Assert.That(labels.Any(t => t.Contains(name)), Is.True, name);
            }
            MainSettings.ShowBindingDevice(false);
            var pickup = TerminalBindings.Controls.FindAction("Physics Interact");
            int index = BindingIndex("Physics Interact", "<Mouse>/rightButton");
            TerminalBindings.Rebind(pickup, index, _ => { });
            yield return new WaitForSecondsRealtime(.15f);
            yield return Press(Key.W);
            yield return new WaitForSecondsRealtime(.2f);
            Assert.That(MainSettings.ApplyChanges(), Is.False);
            Assert.That(TerminalBindings.ConflictWarning(), Does.Contain("PICK UP / DROP").And.Contain("MOVE FORWARD"));
            TerminalBindings.Rebind(pickup, index, _ => { });
            yield return new WaitForSecondsRealtime(.15f);
            yield return Press(Key.H);
            yield return new WaitForSecondsRealtime(.2f);
            Assert.That(MainSettings.ApplyChanges(), Is.True);
            var reach = TerminalBindings.Controls.FindAction("Physics Extend");
            int farther = BindingIndex("Physics Extend", "<Mouse>/scroll/up");
            TerminalBindings.Rebind(reach, farther, _ => { });
            yield return new WaitForSecondsRealtime(.15f);
            yield return Press(Key.V);
            yield return new WaitForSecondsRealtime(.2f);
            Assert.That(reach.bindings[farther].effectivePath, Is.EqualTo("<Keyboard>/v"));
            Assert.That(MainSettings.ApplyChanges(), Is.True);
            var saved = Object.Instantiate(TerminalBindings.Controls);
            try
            {
                saved.RemoveAllBindingOverrides();
                saved.LoadBindingOverridesFromJson(PlayerPrefs.GetString("SilentSuns.Input.Bindings"));
                Assert.That(saved.FindAction("Physics Interact").bindings[index].effectivePath, Is.EqualTo("<Keyboard>/h"));
            }
            finally { Object.Destroy(saved); }
            pickup.ApplyBindingOverride(index, "<Keyboard>/g");
            MainSettings.DiscardChanges();
            Assert.That(pickup.bindings[index].effectivePath, Is.EqualTo("<Keyboard>/h"));
            SetTestBinding("Collect", "<Gamepad>/leftTrigger", "<Gamepad>/buttonWest");
            SetTestBinding("Physics Interact", "<Gamepad>/buttonWest", "<Gamepad>/leftTrigger");
            TerminalBindings.ResetDevice(false);
            Assert.That(pickup.bindings[index].effectivePath, Is.EqualTo("<Mouse>/rightButton"));
            Assert.That(pickup.bindings[BindingIndex("Physics Interact", "<Gamepad>/buttonWest")].effectivePath, Is.EqualTo("<Gamepad>/leftTrigger"));
            Assert.That(MainSettings.ApplyChanges(), Is.True);
        }

        [UnityTest, Category("Menu"), Category("InputIntegration")]
        public IEnumerator RemappedMovementAndInstrumentInteractionReachGameplay()
        {
            yield return LoadInputScene();
            TerminalBindings.BeginEdit();
            SetTestBinding("Move", "<Keyboard>/w", "<Keyboard>/i");
            SetTestBinding("Interact", "<Mouse>/leftButton", "<Keyboard>/h");
            Assert.That(TerminalBindings.ApplyEdits(), Is.True);
            var player = SurfacePlayer();
            var body = player.GetComponent<Rigidbody>();
            body.isKinematic = false;
            body.useGravity = false;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
            yield return new WaitForSeconds(.1f);
            Assert.That(body.linearVelocity.magnitude, Is.LessThan(.01f));
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.I));
            yield return new WaitForSeconds(.15f);
            Assert.That(body.linearVelocity.z, Is.GreaterThan(.1f));
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            HoldPlayer(player);
            var target = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                target.tag = "Interactable";
                target.transform.position = player.transform.position + player.transform.forward * 1.2f;
                target.transform.localScale = Vector3.one * .3f;
                var dial = target.AddComponent(GameplayType("RotarySwitch"));
                Physics.SyncTransforms();
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
                yield return null; yield return null;
                Assert.That(ReadMember(dial, "currentState"), Is.EqualTo(0));
                InputSystem.QueueStateEvent(mouse, new MouseState());
                yield return Press(Key.H);
                Assert.That(ReadMember(dial, "currentState"), Is.EqualTo(1));
                var pause = Object.FindFirstObjectByType<TerminalPause>();
                pause.Pause();
                yield return Press(Key.H);
                Assert.That(ReadMember(dial, "currentState"), Is.EqualTo(1), "Menu input must not turn the instrument.");
            }
            finally { Object.Destroy(target); }
        }

        [UnityTest, Category("Menu"), Category("InputIntegration")]
        public IEnumerator RemappedPickupRotationAndReachStopDuringPause()
        {
            yield return LoadInputScene();
            TerminalBindings.BeginEdit();
            if (TerminalBindings.UsesTap("Physics Interact",false)) TerminalBindings.ChangeMode("Physics Interact",false);
            SetTestBinding("Physics Interact", "<Mouse>/rightButton", "<Keyboard>/h");
            SetTestBinding("Physics Rotate", "<Mouse>/middleButton", "<Keyboard>/g");
            SetTestBinding("Physics Extend", "<Mouse>/scroll/up", "<Keyboard>/v");
            SetTestBinding("Physics Extend", "<Mouse>/scroll/down", "<Keyboard>/c");
            var player = SurfacePlayer();
            var target = PickupTarget(player);
            var hand = (player.transform.Find("Player Camera/Hand") ?? player.transform.Find("Hand"));
            var carrier = player.GetComponent(GameplayType("PhysicsInteractor"));
            var pickup = target.GetComponent(GameplayType("PhysicsInteractable"));
            try
            {
                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right));
                yield return null; yield return null;
                Assert.That(ReadMember(carrier,"HeldObject"), Is.Null);
                InputSystem.QueueStateEvent(mouse, new MouseState());
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.H));
                yield return null; yield return null;
                Assert.That(ReadMember(carrier,"HeldObject"), Is.SameAs(pickup));
                Assert.That(target.GetComponent<Rigidbody>().isKinematic, Is.False);
                float start = hand.localPosition.z;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.H, Key.V));
                yield return new WaitForSeconds(.15f);
                Assert.That(hand.localPosition.z, Is.GreaterThan(start));
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.H, Key.C));
                yield return new WaitForSeconds(.2f);
                Assert.That(hand.localPosition.z, Is.LessThanOrEqualTo(start + .05f));
                var playerRotation = player.transform.rotation;
                var handRotation = hand.rotation;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.H, Key.G));
                InputSystem.QueueStateEvent(mouse, new MouseState { delta = new Vector2(40, 0) });
                yield return null; yield return null;
                Assert.That(Quaternion.Angle(handRotation, hand.rotation), Is.GreaterThan(.5f));
                Assert.That(Quaternion.Angle(playerRotation, player.transform.rotation), Is.LessThan(.01f));
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
                var pause = Object.FindFirstObjectByType<TerminalPause>();
                pause.Pause();
                yield return null; yield return null;
                start = hand.localPosition.z;
                handRotation = hand.rotation;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.H, Key.G, Key.V));
                InputSystem.QueueStateEvent(mouse, new MouseState { delta = new Vector2(40, 0) });
                yield return new WaitForSecondsRealtime(.2f);
                Assert.That(ReadMember(carrier,"HeldObject"), Is.Null);
                Assert.That(hand.localPosition.z, Is.EqualTo(start));
                Assert.That(Quaternion.Angle(handRotation, hand.rotation), Is.LessThan(.01f));
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                InputSystem.QueueStateEvent(mouse, new MouseState());
                yield return null;
                pause.Resume();
                float deadline = Time.realtimeSinceStartup + 2;
                while (TerminalPause.BlocksGameplayInput && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.That(TerminalPause.BlocksGameplayInput, Is.False);
                yield return Press(Key.H);
                Assert.That(ReadMember(carrier,"HeldObject"), Is.Null);
                Assert.That(target.GetComponent<Rigidbody>().isKinematic, Is.False);
                Assert.That(target.GetComponent<Rigidbody>().detectCollisions, Is.True);
            }
            finally { Object.Destroy(target); }
        }

        [UnityTest, Category("Menu"), Category("InputIntegration")]
        public IEnumerator ControllerPickupReachAndRotationUseTheSharedActions()
        {
            yield return LoadInputScene();
            var player = SurfacePlayer();
            var hand = (player.transform.Find("Player Camera/Hand") ?? player.transform.Find("Hand"));
            var target = PickupTarget(player);
            var carrier = (Component)Object.FindAnyObjectByType(GameplayType("PhysicsInteractor"));
            var pickup = target.GetComponent(GameplayType("PhysicsInteractable"));
            // Held objects stay under physics control. Keep the pickup button down during manipulation.
            try
            {
                SetTestBinding("Collect", "<Gamepad>/leftTrigger", "<Gamepad>/buttonWest");
                SetTestBinding("Physics Interact", "<Gamepad>/buttonWest", "<Gamepad>/leftTrigger");
                InputSystem.QueueStateEvent(gamepad, new GamepadState().WithButton(GamepadButton.West));
                yield return null; yield return null;
                Assert.That(ReadMember(carrier,"HeldObject"), Is.Null);
                InputSystem.QueueStateEvent(gamepad, new GamepadState { leftTrigger = 1f });
                yield return null; yield return null;
                Assert.That(ReadMember(carrier,"HeldObject"), Is.SameAs(pickup));
                float before = hand.localPosition.z;
                InputSystem.QueueStateEvent(gamepad, new GamepadState { leftTrigger = 1f }.WithButton(GamepadButton.DpadUp));
                yield return new WaitForSeconds(.15f);
                Assert.That(hand.localPosition.z, Is.GreaterThan(before));
                var rotation = hand.rotation;
                var view = player.transform.rotation;
                GamePreferences.SetOption("ControllerSensitivity", 2);
                InputSystem.QueueStateEvent(gamepad, new GamepadState { rightStick = new Vector2(.7f, 0), leftTrigger=1f }.WithButton(GamepadButton.RightStick));
                yield return new WaitForSeconds(.15f);
                Assert.That(Quaternion.Angle(rotation, hand.rotation), Is.GreaterThan(1));
                Assert.That(Quaternion.Angle(view, player.transform.rotation), Is.LessThan(.01f));
                Assert.That(ReadMember(LiveInput(), "lookSensitivity"), Is.EqualTo(2f));
                InputSystem.QueueStateEvent(gamepad, new GamepadState());
                yield return null; yield return null;
                Assert.That(ReadMember(carrier,"HeldObject"),Is.Null);
            }
            finally { Object.Destroy(target); }
        }

        [UnityTest, Category("Menu"), Category("InputIntegration")]
        public IEnumerator MouseSensitivityAndWheelReachAffectThePlayer()
        {
            yield return LoadInputScene();
            var player = SurfacePlayer();
            var initial = player.transform.rotation;
            TerminalBindings.BeginEdit();
            if (TerminalBindings.UsesTap("Physics Interact",false)) TerminalBindings.ChangeMode("Physics Interact",false);
            GamePreferences.SetMouseSensitivity(1);
            InputSystem.QueueStateEvent(mouse, new MouseState { delta = new Vector2(40, 0) });
            yield return null; yield return null;
            float first = Quaternion.Angle(initial, player.transform.rotation);
            initial = player.transform.rotation;
            GamePreferences.SetMouseSensitivity(2);
            InputSystem.QueueStateEvent(mouse, new MouseState { delta = new Vector2(40, 0) });
            yield return null; yield return null;
            Assert.That(first, Is.GreaterThan(.1f));
            Assert.That(Quaternion.Angle(initial, player.transform.rotation), Is.EqualTo(first * 2).Within(.1f));
            var target = PickupTarget(player);
            var hand = (player.transform.Find("Player Camera/Hand") ?? player.transform.Find("Hand"));
            try
            {
                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right));
                yield return null; yield return null;
                var carrier = player.GetComponent(GameplayType("PhysicsInteractor"));
                Assert.That(ReadMember(carrier,"HeldObject"), Is.SameAs(target.GetComponent(GameplayType("PhysicsInteractable"))));
                float before = hand.localPosition.z;
                InputSystem.QueueStateEvent(mouse, new MouseState { scroll = new Vector2(0, 120) }.WithButton(MouseButton.Right));
                yield return null; yield return null;
                Assert.That(hand.localPosition.z, Is.GreaterThan(before));
                InputSystem.QueueStateEvent(mouse, new MouseState { scroll = new Vector2(0, -120) }.WithButton(MouseButton.Right));
                yield return null; yield return null;
                Assert.That(hand.localPosition.z, Is.EqualTo(before).Within(.01f));
                InputSystem.QueueStateEvent(mouse, new MouseState());
                yield return null; yield return null;
                Assert.IsNull(ReadMember(carrier,"HeldObject"));
            }
            finally { Object.Destroy(target); }
        }
        [UnityTest, Category("Menu"), Category("InputIntegration")]
        public IEnumerator FlightControlsUseTheDocumentedDefaults()
        {
            yield return LoadInputScene();
            TerminalBindings.ResetDevice(false);
            TerminalBindings.ResetDevice(true);
            Assert.That(TerminalBindings.ConflictWarning(), Is.Empty);
            foreach (var pair in new[] {("Interact","<Keyboard>/f"),("Interact","<Mouse>/leftButton"),
                ("Move","<Keyboard>/c"),("Move","<Gamepad>/buttonSouth"),("Move","<Gamepad>/buttonEast"),
                ("Roll","<Gamepad>/leftShoulder"),("Roll","<Gamepad>/rightShoulder"),
                ("Interact","<Gamepad>/rightTrigger"),("Collect","<Gamepad>/leftTrigger")})
                Assert.That(BindingIndex(pair.Item1, pair.Item2), Is.GreaterThanOrEqualTo(0), pair.Item2);
            Assert.IsTrue(TerminalBindings.UsesTap("Physics Interact",false));
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F, Key.C));
            yield return null; yield return null;
            Assert.That((bool)ReadMember(LiveInput(),"interactInput"), Is.True);
            Assert.That(((Vector3)ReadMember(LiveInput(),"moveInput")).y, Is.LessThan(0));
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());
            yield return null;
        }
        [UnityTest, Category("Menu"), Category("InputIntegration")]
        public IEnumerator JumpSharesShipControlsButStillChecksOnFootConflicts()
        {
            yield return LoadInputScene();
            Assert.That(TerminalBindings.ConflictWarning(), Is.Empty);
            var jump = TerminalBindings.Controls.FindAction("Jump");
            int key = BindingIndex("Jump", "<Keyboard>/space");
            Assert.That(TerminalBindings.Label(jump, key), Is.EqualTo("JUMP (ON FOOT)"));
            Assert.That(BindingIndex("Jump", "<Gamepad>/rightShoulder"), Is.GreaterThanOrEqualTo(0));
            jump.ApplyBindingOverride(key, "<Keyboard>/leftShift");
            Assert.That(TerminalBindings.ConflictWarning(), Does.Contain("SPRINT").And.Contain("JUMP"));
            jump.RemoveBindingOverride(key);
            Assert.That(TerminalBindings.ConflictWarning(), Is.Empty);
        }
    }
}
