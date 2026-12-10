using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// A tiny adapter around player input.
///
/// The whole game asks for input through these methods, so all of the Input
/// System calls live in one place. No other script touches the input API.
///
/// Every method is null-safe: if a device is missing - no mouse, no keyboard,
/// no touch screen - it simply reports "nothing pressed" instead of crashing.
///
/// Controls of Number Cannon:
///   A / D .............. move the cannon
///   Left / Right ....... tilt the barrel while aiming (move while catching)
///   Mouse .............. aim while aiming, move while catching
///   Space / Click ...... fire
///   Up / Down / Enter .. menus
///   Esc ................ pause / back
/// </summary>
public static class InputCompat
{
    /// <summary>
    /// True while the child types a name (LoginPanel). Letter shortcuts such
    /// as M (mute) and T (teacher) are switched off, so "Emma" stays a name.
    /// </summary>
    public static bool TextInputActive;

    /// <summary>True on the frame the player clicks or taps.</summary>
    public static bool PointerPressed()
    {
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            return true;

        if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
            return true;

        return false;
    }

    /// <summary>True on the frame the space bar goes down.</summary>
    public static bool SpacePressed()
    {
        return Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
    }

    /// <summary>True on the frame the R key goes down.</summary>
    public static bool RestartPressed()
    {
        return Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame;
    }

    /// <summary>Enter or Space: "do the selected thing" in menus.</summary>
    public static bool SubmitPressed()
    {
        Keyboard k = Keyboard.current;
        if (k == null) return false;
        return k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame;
    }

    /// <summary>True on the frame the M key goes down (sound on / off).</summary>
    public static bool MutePressed()
    {
        if (TextInputActive) return false;
        return Keyboard.current != null && Keyboard.current.mKey.wasPressedThisFrame;
    }

    /// <summary>Escape: pause the game or go back in a menu.</summary>
    public static bool CancelPressed()
    {
        return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
    }

    public static bool UpPressed()
    {
        Keyboard k = Keyboard.current;
        return k != null && (k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame);
    }

    public static bool DownPressed()
    {
        Keyboard k = Keyboard.current;
        return k != null && (k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame);
    }

    public static bool LeftPressed()
    {
        Keyboard k = Keyboard.current;
        return k != null && (k.leftArrowKey.wasPressedThisFrame || k.aKey.wasPressedThisFrame);
    }

    public static bool RightPressed()
    {
        Keyboard k = Keyboard.current;
        return k != null && (k.rightArrowKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame);
    }

    /// <summary>T opens the teacher report.</summary>
    public static bool TeacherPressed()
    {
        if (TextInputActive) return false;
        return Keyboard.current != null && Keyboard.current.tKey.wasPressedThisFrame;
    }

    /// <summary>
    /// -1 = left, +1 = right, 0 = nothing pressed.
    /// Reads the arrow keys or A / D.
    /// </summary>
    public static float HorizontalAxis()
    {
        return Mathf.Clamp(MoveAxis() + AimAxis(), -1f, 1f);
    }

    /// <summary>A / D only: moves the cannon.</summary>
    public static float MoveAxis()
    {
        Keyboard k = Keyboard.current;
        if (k == null) return 0f;
        return Axis(k.aKey.isPressed, k.dKey.isPressed);
    }

    /// <summary>Left / Right arrows only: tilts the barrel.</summary>
    public static float AimAxis()
    {
        Keyboard k = Keyboard.current;
        if (k == null) return 0f;
        return Axis(k.leftArrowKey.isPressed, k.rightArrowKey.isPressed);
    }

    static float Axis(bool left, bool right)
    {
        if (left && !right) return -1f;
        if (right && !left) return 1f;
        return 0f;
    }

    /// <summary>
    /// Screen position of the mouse, or of the first finger on a touch screen.
    /// Returns false when there is no pointer at all.
    /// </summary>
    public static bool TryGetPointer(out Vector2 screenPoint)
    {
        // A finger on a touch screen wins over the mouse.
        Touchscreen touch = Touchscreen.current;
        if (touch != null && touch.primaryTouch.press.isPressed)
        {
            screenPoint = touch.primaryTouch.position.ReadValue();
            return true;
        }

        if (Mouse.current != null)
        {
            screenPoint = Mouse.current.position.ReadValue();
            return true;
        }

        screenPoint = Vector2.zero;
        return false;
    }

    /// <summary>How far the mouse moved this frame, in pixels.</summary>
    public static float PointerMovement()
    {
        if (Mouse.current == null) return 0f;
        return Mouse.current.delta.ReadValue().magnitude;
    }
}
