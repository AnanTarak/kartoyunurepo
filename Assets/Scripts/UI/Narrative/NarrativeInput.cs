using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace PatatesJoe.UI
{
    /// <summary>The keys of dialogues and prompts, in one place. Only the Input System; works at time scale 0.</summary>
    static class NarrativeInput
    {
        public const string InteractKey = "E";

        /// <summary>Space, Enter, right mouse button or the lower gamepad button: finishes a line, then goes to the next.</summary>
        public static bool AdvancePressed
        {
            get
            {
                var keys = Keyboard.current;
                return keys != null && (Down(keys.spaceKey) || Down(keys.enterKey) || Down(keys.numpadEnterKey))
                    || Mouse.current != null && Down(Mouse.current.rightButton)
                    || Gamepad.current != null && Down(Gamepad.current.buttonSouth);
            }
        }

        /// <summary>The left mouse button. What it means depends on what lies under it, so only who draws the window may ask.</summary>
        public static bool ClickPressed => Mouse.current != null && Down(Mouse.current.leftButton);

        public static Vector2 Pointer => Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;

        /// <summary>Any key a dialogue listens to is still down.</summary>
        public static bool AnyHeld
        {
            get
            {
                var keys = Keyboard.current;
                return keys != null && (keys.spaceKey.isPressed || keys.enterKey.isPressed || keys.numpadEnterKey.isPressed)
                    || Mouse.current != null && (Mouse.current.rightButton.isPressed || Mouse.current.leftButton.isPressed)
                    || Gamepad.current != null && Gamepad.current.buttonSouth.isPressed || SkipHeld;
            }
        }

        public static bool SkipHeld => Keyboard.current != null && Keyboard.current.xKey.isPressed || Gamepad.current != null && Gamepad.current.buttonEast.isPressed;

        public static bool FastHeld => Keyboard.current != null && Keyboard.current.shiftKey.isPressed || Gamepad.current != null && Gamepad.current.rightTrigger.isPressed;

        /// <summary>E, or the left gamepad button: not the one that goes on in a dialogue.</summary>
        public static bool InteractPressed => Keyboard.current != null && Down(Keyboard.current.eKey) || Gamepad.current != null && Down(Gamepad.current.buttonWest);

        public static bool ConfirmPressed => Keyboard.current != null && (Down(Keyboard.current.enterKey) || Down(Keyboard.current.numpadEnterKey));

        public static bool GamepadConfirmPressed => Gamepad.current != null && Down(Gamepad.current.buttonSouth);

        public static bool BackPressed => Keyboard.current != null && Down(Keyboard.current.escapeKey) || Gamepad.current != null && Down(Gamepad.current.startButton);

        static bool Down(ButtonControl button) => button.wasPressedThisFrame;
    }
}
