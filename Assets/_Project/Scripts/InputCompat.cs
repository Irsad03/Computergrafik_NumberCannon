using UnityEngine;
using UnityEngine.InputSystem;

// All input in one place, null-safe
public static class InputCompat
{
    // Typing a name: letter shortcuts off
    public static bool TextInputActive;

    // Click / tap this frame
    public static bool PointerPressed()
    {
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            return true;

        if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
            return true;

        return false;
    }

    // Space down
    public static bool SpacePressed()
    {
        return Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
    }

    // R down
    public static bool RestartPressed()
    {
        return Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame;
    }

    // Enter / Space in menus
    public static bool SubmitPressed()
    {
        Keyboard k = Keyboard.current;
        if (k == null) return false;
        return k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame;
    }

    // M down (mute)
    public static bool MutePressed()
    {
        if (TextInputActive) return false;
        return Keyboard.current != null && Keyboard.current.mKey.wasPressedThisFrame;
    }

    // Esc: pause / back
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

    // -1 left, +1 right (arrows or A/D)
    public static float HorizontalAxis()
    {
        return Mathf.Clamp(MoveAxis() + AimAxis(), -1f, 1f);
    }

    // A/D: move cannon
    public static float MoveAxis()
    {
        Keyboard k = Keyboard.current;
        if (k == null) return 0f;
        return Axis(k.aKey.isPressed, k.dKey.isPressed);
    }

    // Arrows: tilt barrel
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

    // Mouse or first touch position, false if none
    public static bool TryGetPointer(out Vector2 screenPoint)
    {
        // Touch wins over mouse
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

    // Mouse movement this frame (px)
    public static float PointerMovement()
    {
        if (Mouse.current == null) return 0f;
        return Mouse.current.delta.ReadValue().magnitude;
    }
}
