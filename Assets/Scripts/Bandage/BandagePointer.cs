using UnityEngine;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
#endif

/// <summary>
/// 绷带用的屏幕指针读取：同一时刻只跟踪一次按下（鼠标左键或一根手指）。
/// 按下时记住 touchId，之后只跟这根手指，第二根手指不会抢走拖拽；
/// 触屏 / 鼠标、新输入系统（ENABLE_INPUT_SYSTEM）/ 旧 Input 都支持；每帧只采样一次。
/// 失焦 / 切后台的收尾由使用方在 OnApplicationFocus 里做（这里不拦截，方便编辑器后台调试）。
/// </summary>
public static class BandagePointer
{
    /// <summary>一帧内的指针快照。</summary>
    public struct State
    {
        public Vector2 position; // 屏幕像素坐标（左下角为原点）
        public bool pressed;     // 本帧刚按下
        public bool held;        // 正在按住
        public bool released;    // 本帧松开
        public bool canceled;    // 松开是因为触点被系统收回（来电、系统手势等）
        public bool isTouch;     // 这次按下来自触屏
        public float scroll;     // 本帧滚轮增量（像素；只有鼠标有）
    }

    const int MouseId = -1; // 鼠标的跟踪 id
    const int None = -2;    // 没有在跟踪任何按下

    static State state;
    static int trackingId = None;
    static int tickedFrame = -1;

    // 项目关闭了进入 Play 时的域重载，静态字段会跨次保留，这里强制复位
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        state = default(State);
        trackingId = None;
        tickedFrame = -1;
    }

    /// <summary>取本帧指针状态（每帧第一次调用时采样）。</summary>
    public static State Read()
    {
        int frame = Time.frameCount;
        if (tickedFrame != frame)
        {
            tickedFrame = frame;
            Tick();
        }
        return state;
    }

    static void Tick()
    {
        state.pressed = false;
        state.released = false;
        state.canceled = false;
        state.scroll = 0f;

#if ENABLE_INPUT_SYSTEM
        Mouse mouse = Mouse.current;
        if (mouse != null) state.scroll = mouse.scroll.ReadValue().y;

        if (trackingId == None)
        {
            Touchscreen touchScreen = Touchscreen.current;
            TouchControl touch = touchScreen != null && touchScreen.primaryTouch.press.wasPressedThisFrame
                ? touchScreen.primaryTouch
                : null;
            if (touch != null)
            {
                trackingId = touch.touchId.ReadValue();
                state.position = touch.position.ReadValue();
                state.isTouch = true;
                state.pressed = true;
                state.held = touch.press.isPressed;
                state.released = !state.held; // 极短的点击：同一帧内按下又抬起
            }
            else if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                trackingId = MouseId;
                state.position = mouse.position.ReadValue();
                state.isTouch = false;
                state.pressed = true;
                state.held = mouse.leftButton.isPressed;
                state.released = !state.held;
            }
            else
            {
                state.held = false;
            }
            return;
        }

        if (trackingId == MouseId)
        {
            if (mouse == null || !mouse.leftButton.isPressed)
            {
                trackingId = None;
                state.held = false;
                state.released = true;
            }
            else
            {
                state.held = true;
            }

            if (mouse != null) state.position = mouse.position.ReadValue();
            return;
        }

        TouchControl tracked = FindTouch(trackingId);
        if (tracked == null)
        {
            // 触摸槽被回收：按正常松手处理，停在最后位置
            trackingId = None;
            state.held = false;
            state.released = true;
            return;
        }

        state.position = tracked.position.ReadValue();
        if (tracked.press.isPressed)
        {
            state.held = true;
            return;
        }

        trackingId = None;
        state.held = false;
        state.released = true;
        state.canceled = tracked.phase.ReadValue() == UnityEngine.InputSystem.TouchPhase.Canceled;
#else
        state.scroll = Input.mouseScrollDelta.y;

        if (trackingId == None)
        {
            if (Input.touchCount > 0)
            {
                Touch touch = Input.GetTouch(0);
                if (touch.phase == TouchPhase.Began)
                {
                    trackingId = touch.fingerId;
                    state.position = touch.position;
                    state.isTouch = true;
                    state.pressed = true;
                    state.held = true;
                }
                else
                {
                    state.held = false;
                }
            }
            else if (Input.GetMouseButtonDown(0))
            {
                trackingId = MouseId;
                state.position = Input.mousePosition;
                state.isTouch = false;
                state.pressed = true;
                state.held = true;
            }
            else
            {
                state.held = false;
            }

            return;
        }

        if (trackingId == MouseId)
        {
            if (Input.GetMouseButtonUp(0))
            {
                trackingId = None;
                state.held = false;
                state.released = true;
            }
            else
            {
                state.held = Input.GetMouseButton(0);
            }

            state.position = Input.mousePosition;
            return;
        }

        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch touch = Input.GetTouch(i);
            if (touch.fingerId != trackingId) continue;
            state.position = touch.position;
            if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
            {
                trackingId = None;
                state.held = false;
                state.released = true;
                state.canceled = touch.phase == TouchPhase.Canceled;
            }
            else
            {
                state.held = true;
            }

            return;
        }

        trackingId = None;
        state.held = false;
        state.released = true;
#endif
    }

#if ENABLE_INPUT_SYSTEM
    static TouchControl FindTouch(int touchId)
    {
        Touchscreen touchScreen = Touchscreen.current;
        if (touchScreen == null) return null;
        var touches = touchScreen.touches;
        for (int i = 0; i < touches.Count; i++)
        {
            TouchControl touch = touches[i];
            if (touch.touchId.ReadValue() == touchId) return touch;
        }

        return null;
    }
#endif
}
