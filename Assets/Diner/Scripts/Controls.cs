using UnityEngine;
using UnityEngine.InputSystem;

/// Keyboard, mouse and gamepad read in one place.
public static class Controls
{
    static Keyboard K => Keyboard.current;
    static Gamepad G => Gamepad.current;

    public static Vector2 Move
    {
        get
        {
            Vector2 m = Vector2.zero;
            if (K is { } k) m += new Vector2((k.dKey.isPressed || k.rightArrowKey.isPressed ? 1 : 0) - (k.aKey.isPressed || k.leftArrowKey.isPressed ? 1 : 0), (k.wKey.isPressed || k.upArrowKey.isPressed ? 1 : 0) - (k.sKey.isPressed || k.downArrowKey.isPressed ? 1 : 0));
            if (G is { } g) m += g.leftStick.ReadValue() + g.dpad.ReadValue();
            return Vector2.ClampMagnitude(m, 1f);
        }
    }

    public static bool Talk => K?.eKey.wasPressedThisFrame == true || G?.buttonSouth.wasPressedThisFrame == true;
    public static bool Drop => K?.qKey.wasPressedThisFrame == true || G?.buttonWest.wasPressedThisFrame == true;
    public static bool Leave => K?.escapeKey.wasPressedThisFrame == true || G?.buttonEast.wasPressedThisFrame == true;
    public static bool Send => K?.enterKey.wasPressedThisFrame == true || K?.numpadEnterKey.wasPressedThisFrame == true;
    public static bool Thoughts => K?.tabKey.wasPressedThisFrame == true || G?.selectButton.wasPressedThisFrame == true;
}
