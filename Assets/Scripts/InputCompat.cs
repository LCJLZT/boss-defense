using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// 输入兼容层：旧 Input Manager 与新 Input System 都能用。
/// 解决把 Active Input Handling 设成新输入系统后 Input.GetKey 抛异常的问题。
/// 两套 API 都支持，不用改配置。
/// </summary>
public static class InputCompat
{
    public static bool GetKeyDown(KeyCode key)
    {
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(key);
#elif ENABLE_INPUT_SYSTEM
        return Pressed(key);
#else
        return false;
#endif
    }

    public static bool GetKey(KeyCode key)
    {
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKey(key);
#elif ENABLE_INPUT_SYSTEM
        return Held(key);
#else
        return false;
#endif
    }

    public static bool GetMouseButtonDown(int button)
    {
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetMouseButtonDown(button);
#elif ENABLE_INPUT_SYSTEM
        if (Mouse.current == null) return false;
        if (button == 0) return Mouse.current.leftButton.wasPressedThisFrame;
        if (button == 1) return Mouse.current.rightButton.wasPressedThisFrame;
        return false;
#else
        return false;
#endif
    }

    /// <summary>按住状态：拖拽怪兽时用。</summary>
    public static bool GetMouseButton(int button)
    {
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetMouseButton(button);
#elif ENABLE_INPUT_SYSTEM
        if (Mouse.current == null) return false;
        if (button == 0) return Mouse.current.leftButton.isPressed;
        if (button == 1) return Mouse.current.rightButton.isPressed;
        return false;
#else
        return false;
#endif
    }

    public static Vector2 MousePosition
    {
        get
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            return Input.mousePosition;
#elif ENABLE_INPUT_SYSTEM
            return Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
#else
            return Vector2.zero;
#endif
        }
    }

    /// <summary>鼠标滚轮：向上为正。</summary>
    public static float MouseScroll
    {
        get
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            return Input.mouseScrollDelta.y;
#elif ENABLE_INPUT_SYSTEM
            return Mouse.current != null ? Mouse.current.scroll.ReadValue().y / 120f : 0f;
#else
            return 0f;
#endif
        }
    }

    /// <summary>鼠标是否落在游戏窗口内（OnGUI 里避免点到面板时还去射线检测）。</summary>
    public static bool MouseInsideScreen
    {
        get
        {
            Vector2 p = MousePosition;
            return p.x >= 0f && p.y >= 0f && p.x <= Screen.width && p.y <= Screen.height;
        }
    }

#if !ENABLE_LEGACY_INPUT_MANAGER && ENABLE_INPUT_SYSTEM
    static bool Pressed(KeyCode key)
    {
        var kb = Keyboard.current;
        if (kb == null) return false;
        Key k = ToKey(key);
        return k != Key.None && kb[k].wasPressedThisFrame;
    }

    static bool Held(KeyCode key)
    {
        var kb = Keyboard.current;
        if (kb == null) return false;
        Key k = ToKey(key);
        return k != Key.None && kb[k].isPressed;
    }

    static Key ToKey(KeyCode key)
    {
        switch (key)
        {
            case KeyCode.Alpha1: return Key.Digit1;
            case KeyCode.Alpha2: return Key.Digit2;
            case KeyCode.Alpha3: return Key.Digit3;
            case KeyCode.R: return Key.R;
            case KeyCode.Q: return Key.Q;
            case KeyCode.Escape: return Key.Escape;
            case KeyCode.Space: return Key.Space;
            default: return Key.None;
        }
    }
#endif
}
