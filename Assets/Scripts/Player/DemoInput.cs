using UnityEngine;
using UnityEngine.InputSystem;

namespace LostKingdom
{
    /// <summary>
    /// Central input polling (keyboard/mouse plus gamepad). Automated play-mode tests can drive the game
    /// through <see cref="Simulated"/> without touching device state.
    /// </summary>
    public static class DemoInput
    {
        public sealed class Simulation
        {
            public Vector2 move, look;
            public bool sprint, jump, interact, map, pause, skip, attack;
        }

        /// <summary>When set, replaces device input. Pulse flags (jump, interact, map, pause) are consumed after one read.</summary>
        public static Simulation Simulated;

        static bool Consume(ref bool flag) { bool v = flag; flag = false; return v; }

        public static Vector2 Move
        {
            get
            {
                if (Simulated != null) return Vector2.ClampMagnitude(Simulated.move, 1);
                Vector2 v = Vector2.zero;
                var k = Keyboard.current;
                if (k != null)
                {
                    int right = (k.dKey.isPressed || k.rightArrowKey.isPressed) ? 1 : 0;
                    int left = (k.aKey.isPressed || k.leftArrowKey.isPressed) ? 1 : 0;
                    int forward = (k.wKey.isPressed || k.upArrowKey.isPressed) ? 1 : 0;
                    int backward = (k.sKey.isPressed || k.downArrowKey.isPressed) ? 1 : 0;
                    v = new Vector2(right - left, forward - backward);
                }
                if (Gamepad.current != null && v == Vector2.zero) v = Gamepad.current.leftStick.ReadValue();
                return Vector2.ClampMagnitude(v, 1);
            }
        }

        public static Vector2 Look
        {
            get
            {
                if (Simulated != null) return Simulated.look;
                Vector2 v = Mouse.current == null ? Vector2.zero : Mouse.current.delta.ReadValue();
                if (Gamepad.current != null) v += Gamepad.current.rightStick.ReadValue() * 9f;
                return v;
            }
        }

        public static float Zoom => Simulated != null || Mouse.current == null ? 0 : Mouse.current.scroll.ReadValue().y;

        public static bool Jump => Simulated != null ? Consume(ref Simulated.jump)
            : (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame) || (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame);

        public static bool Sprint => Simulated != null ? Simulated.sprint
            : (Keyboard.current != null && (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed)) || (Gamepad.current != null && Gamepad.current.leftStickButton.isPressed);

        public static bool Interact(Key key)
        {
            if (Simulated != null) return Consume(ref Simulated.interact);
            if (Gamepad.current != null && Gamepad.current.buttonWest.wasPressedThisFrame) return true;
            if (Keyboard.current == null) return false;
            var keyboard = Keyboard.current;
            bool requestedKey = key != Key.None && keyboard[key].wasPressedThisFrame;
            return requestedKey || keyboard.eKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame;
        }

        /// <summary>Sword swing: left mouse button, F, or the gamepad north button or right trigger.</summary>
        public static bool Attack => Simulated != null ? Consume(ref Simulated.attack)
            : (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && Cursor.lockState == CursorLockMode.Locked) || (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
              || (Gamepad.current != null && (Gamepad.current.buttonNorth.wasPressedThisFrame || Gamepad.current.rightTrigger.wasPressedThisFrame));

        public static bool Map => Simulated != null ? Consume(ref Simulated.map)
            : (Keyboard.current != null && (Keyboard.current.mKey.wasPressedThisFrame || Keyboard.current.tabKey.wasPressedThisFrame)) || (Gamepad.current != null && Gamepad.current.selectButton.wasPressedThisFrame);

        public static bool Pause => Simulated != null ? Consume(ref Simulated.pause)
            : (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) || (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);

        /// <summary>Held to skip cinematics (Space, Enter, Escape or gamepad A).</summary>
        public static bool SkipHeld => Simulated != null ? Simulated.skip
            : (Keyboard.current != null && (Keyboard.current.spaceKey.isPressed || Keyboard.current.enterKey.isPressed || Keyboard.current.escapeKey.isPressed)) || (Gamepad.current != null && Gamepad.current.buttonSouth.isPressed);
    }
}
