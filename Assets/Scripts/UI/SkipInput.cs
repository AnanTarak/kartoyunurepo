using UnityEngine;
using UnityEngine.InputSystem;

namespace PatatesJoe.UI
{
    /// <summary>Click, tap or key that shortens a show. Escape belongs to the pause menu, and nothing counts while it is open.</summary>
    static class SkipInput
    {
        public static bool Pressed
        {
            get
            {
                if (Time.timeScale <= 0) return false;
                var keyboard = Keyboard.current;
                return (Pointer.current != null && Pointer.current.press.wasPressedThisFrame)
                    || (keyboard != null && keyboard.anyKey.wasPressedThisFrame && !keyboard.escapeKey.wasPressedThisFrame)
                    || (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame);
            }
        }
    }
}
