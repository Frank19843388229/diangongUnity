using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// 移动端适配总闸（桌面端自动空转，不改 PC 表现）。
///
/// 1) 运行时参数：锁横屏（左右都行、不倒着横）、60 帧、屏幕常亮、多点触控。
/// 2) 安全区：安卓开了「在安全区外渲染」（ProjectSettings.androidRenderOutsideSafeArea=1），
///    刘海、圆角、手势条会直接压在 HUD 上。这里每帧把各 Canvas 的顶层 HUD 元素往安全区里推，
///    满屏铺底的背景 / 遮罩不动。
/// 3) EventSystem 收敛：场景里常有好几个关卡各自建 EventSystem（警告刷屏；多个 EventSystem
///    会重复派发指针事件，手机上就是「点一下触发两次」），只留一个。
/// 4) 双指捏合：给「只认滚轮」的关卡补上手机缩放。
///
/// 不需要手动挂：BeforeSceneLoad 自己建一个 DontDestroyOnLoad 的隐藏驱动。
/// </summary>
public static class MobileAdapt
{
    /// <summary>移动端目标帧率。手机上锁 60，桌面不动。</summary>
    public const int MobileFrameRate = 60;

    /// <summary>安全区内缩的调试覆盖（编辑器里塞一个假刘海验证用，正式包不要用）。</summary>
    public static bool HasSafeAreaOverride;
    public static Rect SafeAreaOverride;

    static bool booted;

#if UNITY_EDITOR
    /// <summary>编辑器里强制按移动端跑（只用于验证移动端分支；正式包没有这个开关）。</summary>
    public static bool ForceMobile;
#endif

    /// <summary>当前是否移动端（Android / iOS 真机）。编辑器里恒为 false，除非打开 ForceMobile。</summary>
    public static bool IsMobile
    {
        get
        {
#if UNITY_EDITOR
            return ForceMobile;
#elif UNITY_ANDROID || UNITY_IOS
            return true;
#else
            return false;
#endif
        }
    }

    /// <summary>「拖空白处转视角」后面跟的缩放说法：手机是捏合，桌面是滚轮。</summary>
    public static string ZoomHint
    {
        get { return IsMobile ? "双指捏合缩放" : "滚轮缩放"; }
    }

    public static string OrbitHint
    {
        get { return "拖空白处转视角 · " + ZoomHint; }
    }

    /// <summary>当前安全区（屏幕像素，左下角原点）。可被调试覆盖替换。</summary>
    public static Rect SafeArea
    {
        get
        {
            if (HasSafeAreaOverride) return SafeAreaOverride;
            return Screen.safeArea;
        }
    }

    /// <summary>
    /// 安全区相对屏幕四条边各内缩了多少像素（没有刘海 / 手势条时为 0）。
    /// 关卡自己排版时用它们算留白：只靠每帧把 HUD 推进安全区，
    /// 一排里靠左的那块被推走以后会撞上中间那块。
    /// </summary>
    public static float InsetLeft { get { return Mathf.Max(0f, SafeArea.xMin); } }
    public static float InsetRight { get { return Mathf.Max(0f, Screen.width - SafeArea.xMax); } }
    public static float InsetBottom { get { return Mathf.Max(0f, SafeArea.yMin); } }
    public static float InsetTop { get { return Mathf.Max(0f, Screen.height - SafeArea.yMax); } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        if (booted) return;
        booted = true;

        ApplyRuntime();

        var go = new GameObject("[MobileAdapt]");
        Object.DontDestroyOnLoad(go);
        go.hideFlags = HideFlags.HideInHierarchy;
        go.AddComponent<Driver>();
    }

    static void ApplyRuntime()
    {
        if (!IsMobile) return;

        // 横屏：左右都行，但不允许竖屏、不允许倒着横（手机倒过来玩很别扭）
        Screen.autorotateToPortrait = false;
        Screen.autorotateToPortraitUpsideDown = false;
        Screen.autorotateToLandscapeLeft = true;
        Screen.autorotateToLandscapeRight = true;
        Screen.orientation = ScreenOrientation.AutoRotation;

        Application.targetFrameRate = MobileFrameRate;
        QualitySettings.vSyncCount = 0;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
#if ENABLE_LEGACY_INPUT_MANAGER
        // 纯新输入系统（activeInputHandler=1）下这行是空转，多点触控靠 Touchscreen 本身就支持
        Input.multiTouchEnabled = true;
#endif
    }

    /// <summary>重新套用运行时参数（改了 ForceMobile 之后手动调用，验证用）。</summary>
    public static void ReapplyRuntime()
    {
        ApplyRuntime();
    }

#if ENABLE_INPUT_SYSTEM
    static Vector2 pinchAnchor;
    static float pinchPrev;
#endif

    /// <summary>
    /// 双指捏合检测。返回 false = 当前不是双指手势（调用方按普通拖拽处理）。
    /// ratio = 本帧两指间距 ÷ 上帧间距：&gt;1 是张开（要放大 = 相机拉近）。
    /// </summary>
    public static bool TryPinch(out float ratio)
    {
        ratio = 1f;
#if ENABLE_INPUT_SYSTEM
        var touchscreen = Touchscreen.current;
        if (touchscreen == null)
        {
            pinchPrev = 0f;
            return false;
        }

        float dist = 0f;
        int found = 0;
        var touches = touchscreen.touches;
        for (int i = 0; i < touches.Count && found < 2; i++)
        {
            var touch = touches[i];
            if (!touch.press.isPressed) continue;
            Vector2 pos = touch.position.ReadValue();
            if (found == 0) pinchAnchor = pos;
            else dist = Vector2.Distance(pinchAnchor, pos);
            found++;
        }

        if (found < 2 || dist <= 0f)
        {
            pinchPrev = 0f;
            return false;
        }

        if (pinchPrev <= 0f)
        {
            pinchPrev = dist;
            return true; // 刚按下：只建立基准，这一帧不缩放
        }

        ratio = dist / pinchPrev;
        pinchPrev = dist;
        return true;
#else
        return false;
#endif
    }

    /// <summary>
    /// 场景里只留一个 EventSystem，多余的关掉（不销毁，避免关卡里存的引用变 null）。
    /// 一个都没启用时重新点亮一个 —— 否则留下的那个被关卡销毁后，整个 UI 就哑了。
    /// </summary>
    public static int CollapseEventSystems()
    {
        EventSystem[] all = Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None);
        if (all.Length == 0) return 0;

        // 优先留 UI 正在用的那个（EventSystem.current）；其次留第一个「启用且模块在」的
        EventSystem keep = null;
        EventSystem current = EventSystem.current;
        if (current != null && current.isActiveAndEnabled) keep = current;

        if (keep == null)
        {
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null || !all[i].isActiveAndEnabled) continue;
                if (all[i].GetComponent<BaseInputModule>() == null) continue;
                keep = all[i];
                break;
            }
        }

        // 一个都没启用：挑一个活跃的重新点亮，别让 UI 变哑巴
        if (keep == null)
        {
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null || !all[i].gameObject.activeInHierarchy) continue;
                all[i].enabled = true;
                var module = all[i].GetComponent<BaseInputModule>();
                if (module != null) module.enabled = true;
                keep = all[i];
                break;
            }
        }
        if (keep == null) return 0;

        int closed = 0;
        for (int i = 0; i < all.Length; i++)
        {
            EventSystem es = all[i];
            if (es == null || es == keep) continue;
            if (!es.enabled && !AnyModuleEnabled(es)) continue; // 已经关过了，别反复写
            es.enabled = false;
            var modules = es.GetComponents<BaseInputModule>();
            for (int m = 0; m < modules.Length; m++) modules[m].enabled = false;
            closed++;
        }
        return closed;
    }

    static bool AnyModuleEnabled(EventSystem es)
    {
        var modules = es.GetComponents<BaseInputModule>();
        for (int m = 0; m < modules.Length; m++) if (modules[m].enabled) return true;
        return false;
    }

    static readonly List<Canvas> canvases = new List<Canvas>();
    static readonly Vector3[] corners = new Vector3[4];

    /// <summary>重建 Canvas 缓存（场景切换、新关卡建 UI 之后由驱动定期调用）。</summary>
    public static void RefreshCanvases()
    {
        canvases.Clear();
        Canvas[] all = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            Canvas canvas = all[i];
            if (canvas == null || !canvas.isActiveAndEnabled) continue;
            if (canvas.renderMode == RenderMode.WorldSpace) continue;
            Transform parent = canvas.transform.parent;
            if (parent != null && parent.GetComponentInParent<Canvas>() != null) continue; // 只收根 Canvas
            canvases.Add(canvas);
        }
    }

    /// <summary>把缓存里的根 Canvas 的顶层 HUD 推回安全区。每帧调用。</summary>
    public static void FitCanvases()
    {
        float screenW = Screen.width, screenH = Screen.height;
        if (screenW <= 0f || screenH <= 0f) return;

        Rect safe = SafeArea;
        if (safe.width <= 0f || safe.height <= 0f) safe = new Rect(0f, 0f, screenW, screenH);
        // 安全区就是整屏（PC、或者手机没有刘海）：什么都不用做
        if (Mathf.Approximately(safe.width, screenW) && Mathf.Approximately(safe.height, screenH)) return;

        for (int i = 0; i < canvases.Count; i++)
        {
            Canvas canvas = canvases[i];
            if (canvas == null || !canvas.isActiveAndEnabled) continue;

            var canvasRect = canvas.transform as RectTransform;
            if (canvasRect == null || canvasRect.childCount == 0) continue;

            float scale = canvas.scaleFactor;
            if (scale <= 0f) continue;

            Camera cam = null;
            if (canvas.renderMode == RenderMode.ScreenSpaceCamera)
            {
                cam = canvas.worldCamera;
                if (cam == null) continue;
            }

            FitCanvas(canvasRect, safe, scale, cam, screenW, screenH);
        }
    }

    struct HudItem
    {
        public RectTransform rt;
        public bool nearLeft, nearRight, nearBottom, nearTop;
        public float minX, minY, maxX, maxY;
    }

    static readonly List<HudItem> items = new List<HudItem>(32);

    /// <summary>
    /// 按「屏幕四条边」成组让位，而不是逐个元素往里塞：
    /// 底栏和它上面的状态块都贴着下边，要让就一起让，不然底栏上移会压在状态块上（踩过）。
    /// </summary>
    static void FitCanvas(RectTransform canvasRect, Rect safe, float scale, Camera cam,
                          float screenW, float screenH)
    {
        float nearX = screenW * 0.12f;   // 离屏幕边这么近就算「贴这条边」
        float nearY = screenH * 0.12f;

        items.Clear();
        for (int c = 0; c < canvasRect.childCount; c++)
        {
            var child = canvasRect.GetChild(c) as RectTransform;
            if (child == null || !child.gameObject.activeInHierarchy) continue;
            if (child.GetComponent<Canvas>() != null) continue; // 子 Canvas 跟着父走，别重复推

            child.GetWorldCorners(corners);
            Vector2 min = RectTransformUtility.WorldToScreenPoint(cam, corners[0]);
            Vector2 max = min;
            for (int i = 1; i < 4; i++)
            {
                Vector2 p = RectTransformUtility.WorldToScreenPoint(cam, corners[i]);
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }

            float w = max.x - min.x, h = max.y - min.y;
            if (w <= 0f || h <= 0f) continue;
            // 满屏铺底的背景 / 遮罩：本来就该盖住刘海，不动
            if (w >= screenW * 0.85f && h >= screenH * 0.85f) continue;

            items.Add(new HudItem
            {
                rt = child,
                minX = min.x, minY = min.y, maxX = max.x, maxY = max.y,
                nearLeft = min.x <= nearX,
                nearRight = max.x >= screenW - nearX,
                nearBottom = min.y <= nearY,
                nearTop = max.y >= screenH - nearY
            });
        }
        if (items.Count == 0) return;

        // 每条边的让位量：取这条边上「最贴边的那个」缺多少，整组一起补同样的量
        float minLeftX = float.MaxValue, maxRightX = float.MinValue;
        float minBottomY = float.MaxValue, maxTopY = float.MinValue;
        for (int i = 0; i < items.Count; i++)
        {
            HudItem it = items[i];
            if (it.nearLeft && !it.nearRight)
            {
                if (it.minX < minLeftX) minLeftX = it.minX;
            }
            if (it.nearRight && !it.nearLeft)
            {
                if (it.maxX > maxRightX) maxRightX = it.maxX;
            }
            if (it.nearBottom && !it.nearTop)
            {
                if (it.minY < minBottomY) minBottomY = it.minY;
            }
            if (it.nearTop && !it.nearBottom)
            {
                if (it.maxY > maxTopY) maxTopY = it.maxY;
            }
        }

        float pushRight = minLeftX < float.MaxValue ? Mathf.Max(0f, safe.xMin - minLeftX) : 0f;
        float pushLeft = maxRightX > float.MinValue ? Mathf.Min(0f, safe.xMax - maxRightX) : 0f;
        float pushUp = minBottomY < float.MaxValue ? Mathf.Max(0f, safe.yMin - minBottomY) : 0f;
        float pushDown = maxTopY > float.MinValue ? Mathf.Min(0f, safe.yMax - maxTopY) : 0f;

        if (Mathf.Abs(pushRight) < 0.5f && Mathf.Abs(pushLeft) < 0.5f &&
            Mathf.Abs(pushUp) < 0.5f && Mathf.Abs(pushDown) < 0.5f) return;

        for (int i = 0; i < items.Count; i++)
        {
            HudItem it = items[i];
            if (it.rt == null) continue;

            float dx = 0f, dy = 0f;
            if (it.nearLeft && !it.nearRight) dx += pushRight;
            if (it.nearRight && !it.nearLeft) dx += pushLeft;
            if (it.nearBottom && !it.nearTop) dy += pushUp;
            if (it.nearTop && !it.nearBottom) dy += pushDown;
            if (Mathf.Abs(dx) < 0.5f && Mathf.Abs(dy) < 0.5f) continue;

            it.rt.anchoredPosition += new Vector2(dx, dy) / scale;
        }
    }

    /// <summary>
    /// 每帧驱动。放在 DontDestroyOnLoad 的隐藏物体上。
    /// 必须跑在 LateUpdate：各关卡的 HUD 布局是在 Update 里按 Screen 尺寸重算的，
    /// 内缩要是也放 Update，脚本执行顺序一换就被覆盖（实测过，HUD 不肯让位）。
    /// </summary>
    class Driver : MonoBehaviour
    {
        float canvasTimer;
        float eventSystemTimer = 2f;

        void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;

            canvasTimer -= dt;
            if (canvasTimer <= 0f)
            {
                canvasTimer = 0.5f;
                RefreshCanvases();
            }

            FitCanvases();

            eventSystemTimer -= dt;
            if (eventSystemTimer <= 0f)
            {
                eventSystemTimer = 2f;
                CollapseEventSystems();
            }
        }
    }
}
