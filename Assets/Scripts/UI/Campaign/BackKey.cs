using UnityEngine.InputSystem;

namespace PatatesJoe.UI
{
    /// <summary>Escape, or the right button of a gamepad: one screen back.</summary>
    static class BackKey
    {
        public static bool Pressed => Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame
            || Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame;
    }
}
