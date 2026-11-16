using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// A tiny adapter around player input.
///
/// The whole game asks for input through these five methods, so all of the
/// Input System calls live in one place. GameManager and PaddleController
/// never touch the input API directly.
///
/// The project requires Unity's Input System package (it is listed in
/// Packages/manifest.json). Every method is null-safe: if a device is
/// missing - no mouse, no keyboard, no touch screen - it simply reports
/// "nothing pressed" instead of crashing.
///
/// Students: you never need to edit this file.
/// </summary>
public static class InputCompat
{
    /// <summary>True on the frame the player clicks or taps.</summary>
    public static bool PointerPressed()
    {
        // A touchpad reports as a mouse, a touch screen as a Touchscreen,
        // so these two checks cover every pointer we support.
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

    /// <summary>
    /// -1 = left, +1 = right, 0 = nothing pressed.
    /// Reads the arrow keys or A / D.
    /// </summary>
    public static float HorizontalAxis()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return 0f;

        bool left = keyboard.leftArrowKey.isPressed || keyboard.aKey.isPressed;
        bool right = keyboard.rightArrowKey.isPressed || keyboard.dKey.isPressed;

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
}
