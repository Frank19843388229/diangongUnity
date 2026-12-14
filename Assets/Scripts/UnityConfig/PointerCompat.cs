using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

/// <summary>
/// 统一的屏幕指针读取（触摸 / 鼠标）。
/// 新输入系统在手机上不会把触摸模拟成鼠标（Mouse.current 为 null），
/// 所以“按下 / 拖动 / 松手”必须从这里取，不能直接用 Mouse.current。
/// 每帧第一次访问时刷新一次，整帧内所有脚本看到的都是同一份快照。
/// </summary>
public static class PointerCompat
{
    private const int MouseId = -1;

    private static int tickedFrame = -1;
    private static bool tracking;          // 是否正在跟踪一次按下
    private static int trackingId = MouseId; // 跟踪中的手指 id（鼠标为 -1）
    private static Vector2 lastScreen;

    private static Vector2 screen;
    private static bool pressed;
    private static bool held;
    private static bool released;
    private static bool canceled;

    /// <summary>指针屏幕坐标（松手那一帧是松手时的位置）</summary>
    public static Vector2 Screen { get { Tick(); return screen; } }

    /// <summary>本帧是否有新的按下（第一根手指 / 鼠标左键）</summary>
    public static bool PressedThisFrame { get { Tick(); return pressed; } }

    /// <summary>本帧是否仍在按住</summary>
    public static bool Held { get { Tick(); return held; } }

    /// <summary>本帧是否刚松手（触摸抬起 / 鼠标左键抬起）</summary>
    public static bool ReleasedThisFrame { get { Tick(); return released; } }

    /// <summary>这次结束是系统打断（来电、系统手势、切后台），应视为取消而不是正常松手</summary>
    public static bool Canceled { get { Tick(); return canceled; } }

    /// <summary>当前按下是否来自触摸</summary>
    public static bool IsTouch { get { Tick(); return trackingId != MouseId; } }

    /// <summary>按下手指的 id；鼠标为 -1</summary>
    public static int PointerId { get { Tick(); return trackingId; } }

    public static void Tick()
    {
        int frame = Time.frameCount;
        if (tickedFrame == frame) return;
        tickedFrame = frame;

        pressed = held = released = canceled = false;
        Vector2 pos = lastScreen;

        if (!Application.isFocused)
        {
            // 切后台/失焦：这次按下作废，按取消处理，避免道具卡在手指上
            if (tracking)
            {
                tracking = false;
                released = true;
                canceled = true;
            }
            screen = lastScreen = pos;
            return;
        }

        if (!tracking)
        {
            // 先看触摸：手机上只有 Touchscreen，Mouse.current 是 null
            var touchscreen = Touchscreen.current;
            if (touchscreen != null && touchscreen.primaryTouch.press.wasPressedThisFrame)
            {
                var touch = touchscreen.primaryTouch;
                tracking = true;
                trackingId = touch.touchId.ReadValue();
                pos = touch.position.ReadValue();
                pressed = true;
                held = true;
            }
            else
            {
                var mouse = Mouse.current;
                if (mouse != null && mouse.leftButton.wasPressedThisFrame)
                {
                    tracking = true;
                    trackingId = MouseId;
                    pos = mouse.position.ReadValue();
                    pressed = true;
                    held = true;
                }
            }
        }
        else if (trackingId != MouseId)
        {
            var touch = FindTouch(Touchscreen.current, trackingId);
            if (touch == null)
            {
                // 触摸槽被回收（松手/系统抢走）：按正常松手处理，停在最后位置
                tracking = false;
                released = true;
            }
            else
            {
                pos = touch.position.ReadValue();
                if (!touch.press.isPressed)
                {
                    // 抬起或被打断：结束这次拖拽
                    tracking = false;
                    released = true;
                    canceled = touch.phase.ReadValue() == UnityEngine.InputSystem.TouchPhase.Canceled;
                }
                else held = true;
            }
        }
        else
        {
            var mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.isPressed)
            {
                tracking = false;
                released = true;
            }
            else held = true;
            if (mouse != null) pos = mouse.position.ReadValue();
        }

        screen = lastScreen = pos;
    }

    private static TouchControl FindTouch(Touchscreen touchscreen, int touchId)
    {
        if (touchscreen == null) return null;
        var touches = touchscreen.touches;
        for (int i = 0; i < touches.Count; i++)
        {
            var touch = touches[i];
            if (touch.touchId.ReadValue() == touchId) return touch;
        }
        return null;
    }
}
