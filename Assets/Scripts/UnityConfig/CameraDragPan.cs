using UnityEngine;
using UnityEngine.EventSystems;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// 左键/手指按住空白处拖动平移相机，指针在 UI 上时不触发，避免和滑块冲突。
/// 可平移范围默认取整块背景图的覆盖范围：100% 缩放时也能左右拖动，
/// 向右滑可以看到背景图右侧的内容；放大后平移范围随之变大。
/// </summary>
public class CameraDragPan : MonoBehaviour
{
    public enum PanLimit
    {
        [Tooltip("只在 100% 缩放时的画面内平移（放大后才拖得动）")]
        BaseView = 0,

        [Tooltip("可在整块背景图的覆盖范围内平移（100% 也能左右拖，看得到背景右侧）")]
        BackgroundCoverage = 1
    }

    public Camera targetCamera;

    [Tooltip("100% 缩放时的正交尺寸，0 = 启动时取相机当前值")]
    public float baseOrthoSize = 0f;

    [Tooltip("基准视野中心（BaseView 模式的夹紧中心）")]
    public Vector2 baseCenter = Vector2.zero;

    [Tooltip("可平移范围：BackgroundCoverage = 整块背景图内自由平移（推荐）")]
    public PanLimit panLimit = PanLimit.BackgroundCoverage;

    [Tooltip("拖动方向：取消 = 内容跟随手指（向右滑画面右移，推荐）；勾选 = 相机跟随手指（向右滑相机右移、画面左移）")]
    public bool cameraFollowsPointer = false;

    [Tooltip("只允许横向平移：纵向锁死在基准中心，上下拖不动")]
    public bool onlyHorizontal = true;

    [Tooltip("可选：手动指定平移范围的渲染器；留空自动取背景条带")]
    public Renderer[] panBoundsSource;

    [Header("缩放")]
    [Tooltip("鼠标滚轮缩放：上滚放大、下滚缩小（移动端无效）")]
    public bool wheelZoom = false;

    [Tooltip("双指捏合缩放：张开放大、捏拢缩小。场景里已有 ScreenZoomSlider 时保持关闭，避免抢捏合手势")]
    public bool pinchZoom = false;

    [Tooltip("最大放大倍率（%），对应正交尺寸除以倍率")]
    public float maxZoomPercent = 300f;

    private bool dragging;
    private Vector2 lastPos;
    private Bounds panBounds;
    private bool panBoundsValid;
    private bool pinching;
    private float pinchStartDist;
    private float pinchStartOrtho;

    // 正在放大检视、拖动工具/表笔、转旋钮等工具手势期间，平移/缩放都让路（放大状态下否则会跟着跑）
    private static bool ToolBusy
    {
        get
        {
            return TapInspectDrag.AnyBusy || MultimeterDial.AnyRotating || ProbeDrag2D.AnyDragging ||
                   PointerMultimeterZero.AnyAdjusting || PointerMultimeterDial.AnyInteracting ||
                   EarthTesterSimulator.AnyInteracting || ScreenZoomControl.AnyDragging ||
                   ClampMeterFlow.AnyInteracting;
        }
    }

    private void Awake()
    {
        if (targetCamera == null) targetCamera = Camera.main;
        if (baseOrthoSize <= 0f) baseOrthoSize = targetCamera.orthographicSize;
    }

    private void Update()
    {
        // 双指捏合：开启捏合缩放时由这里接管，否则暂停平移让路（滑块等脚本处理）
        if (HasMultipleTouches())
        {
            dragging = false;
            if (!pinchZoom || targetCamera == null || ToolBusy) return;
            HandlePinch();
            targetCamera.transform.position = ClampPosition(targetCamera.transform.position);
            return;
        }
        pinching = false;

        if (ToolBusy)
        {
            dragging = false;
            return;
        }

        if (TryGetPointer(out bool down, out bool held, out bool up, out Vector2 pos, out int pointerId))
        {
            if (down)
            {
                bool overUI = EventSystem.current != null &&
                              (pointerId >= 0
                                  ? EventSystem.current.IsPointerOverGameObject(pointerId)
                                  : EventSystem.current.IsPointerOverGameObject());
                // 按在可检视/拖动的工具上：这次手势归工具，不启动画面平移
                bool overTool = TapInspectDrag.IsPointerOverAny(targetCamera, pos) ||
                                EarthTesterSimulator.IsPointerOverInteractive(targetCamera, pos) ||
                                ClampMeterFlow.IsPointerOverInteractive(targetCamera, pos) ||
                                ScreenZoomControl.IsPointerOverControl(pos);
                if (!overUI && !overTool)
                {
                    dragging = true;
                    lastPos = pos;
                }
            }

            if (up) dragging = false;

            if (dragging && held)
            {
                Vector2 delta = pos - lastPos;
                lastPos = pos;
                if (delta != Vector2.zero)
                {
                    float unitsPerPixel = targetCamera.orthographicSize * 2f / Mathf.Max(1, Screen.height);
                    // cameraFollowsPointer：手指右滑 → 相机右移（看到画面右侧）
                    // 否则：手指右滑 → 相机左移（内容跟着手指走）
                    Vector3 dir = cameraFollowsPointer ? (Vector3)(delta * unitsPerPixel)
                                                       : -(Vector3)(delta * unitsPerPixel);
                    if (onlyHorizontal) dir.y = 0f;
                    Vector3 p = targetCamera.transform.position + dir;
                    targetCamera.transform.position = ClampPosition(p);
                }
            }
        }

        // 滚轮缩放：上滚放大、下滚缩小
        if (wheelZoom) HandleWheel();

        // 缩放变化（滚轮/滑块/捏合）后视野可能越界，每帧夹紧
        targetCamera.transform.position = ClampPosition(targetCamera.transform.position);
    }

    /// <summary>滚轮缩放（按滚轮格数平滑换算，一格约 15%）</summary>
    private void HandleWheel()
    {
#if ENABLE_INPUT_SYSTEM
        var mouse = Mouse.current;
        float scrollY = mouse != null ? mouse.scroll.ReadValue().y : 0f;
#else
        float scrollY = Input.mouseScrollDelta.y;
#endif
        if (Mathf.Abs(scrollY) < 0.01f) return;
        float notches = Mathf.Clamp(scrollY / 120f, -1f, 1f);
        SetZoom(targetCamera.orthographicSize * (1f - 0.15f * notches));
    }

    /// <summary>双指捏合缩放：张开放大、捏拢缩小，以捏合开始时的尺寸为基准连续调整</summary>
    private void HandlePinch()
    {
        if (!TryGetTwoTouches(out Vector2 t0, out Vector2 t1)) return;
        float dist = Vector2.Distance(t0, t1);
        if (!pinching)
        {
            pinching = true;
            pinchStartDist = Mathf.Max(1f, dist);
            pinchStartOrtho = targetCamera.orthographicSize;
            return;
        }
        SetZoom(pinchStartOrtho * pinchStartDist / Mathf.Max(1f, dist));
    }

    /// <summary>按倍率上限夹紧正交尺寸：100% = baseOrthoSize（不放大），maxZoomPercent 对应最小尺寸</summary>
    private void SetZoom(float size)
    {
        float min = baseOrthoSize;
        float max = baseOrthoSize * 100f / Mathf.Max(100f, maxZoomPercent);
        targetCamera.orthographicSize = Mathf.Clamp(size, Mathf.Min(min, max), Mathf.Max(min, max));
    }

    private static bool TryGetTwoTouches(out Vector2 a, out Vector2 b)
    {
        a = b = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
        if (Touchscreen.current == null) return false;
        int found = 0;
        foreach (var touch in Touchscreen.current.touches)
        {
            if (!touch.press.isPressed) continue;
            if (found == 0) a = touch.position.ReadValue();
            else if (found == 1) b = touch.position.ReadValue();
            found++;
            if (found >= 2) return true;
        }
        return false;
#else
        if (Input.touchCount < 2) return false;
        a = Input.GetTouch(0).position;
        b = Input.GetTouch(1).position;
        return true;
#endif
    }

    private static bool HasMultipleTouches()
    {
#if ENABLE_INPUT_SYSTEM
        if (Touchscreen.current == null) return false;
        int count = 0;
        foreach (var touch in Touchscreen.current.touches)
        {
            if (touch.press.isPressed && ++count >= 2) return true;
        }
        return false;
#else
        return Input.touchCount >= 2;
#endif
    }

    private static bool TryGetPointer(out bool down, out bool held, out bool up, out Vector2 pos, out int pointerId)
    {
        down = PointerCompat.PressedThisFrame;
        held = PointerCompat.Held;
        up = PointerCompat.ReleasedThisFrame || PointerCompat.Canceled;
        pos = PointerCompat.Screen;
        pointerId = PointerCompat.IsTouch ? PointerCompat.PointerId : -1;
        return true;
    }

    /// <summary>视角复位：相机回到基准视野中心（配合 ScreenZoomSlider.ResetZoom 一起用）</summary>
    public void ResetView()
    {
        dragging = false;
        if (targetCamera == null) targetCamera = Camera.main;
        if (targetCamera == null) return;
        // 本组件负责缩放（滚轮/捏合）时，复位视角也把缩放回到 100%
        if (wheelZoom || pinchZoom) targetCamera.orthographicSize = baseOrthoSize;
        Vector3 p = targetCamera.transform.position;
        targetCamera.transform.position = new Vector3(baseCenter.x, baseCenter.y, p.z);
    }

    /// <summary>按当前模式夹紧相机位置</summary>
    private Vector3 ClampPosition(Vector3 pos)
    {
        // 只允许横向：Y 锁死在基准中心，缩放/拖动都不会上下跑
        if (onlyHorizontal)
        {
            pos.y = baseCenter.y;
            pos.z = targetCamera.transform.position.z;
            return ClampHorizontal(pos);
        }

        if (panLimit == PanLimit.BaseView) return ClampToBaseView(pos);
        if (!TryGetPanBounds(out Bounds b)) return ClampToBaseView(pos);

        float halfH = targetCamera.orthographicSize;
        float halfW = halfH * targetCamera.aspect;

        float minX = b.min.x + halfW;
        float maxX = b.max.x - halfW;
        float minY = b.min.y + halfH;
        float maxY = b.max.y - halfH;

        // 视野比背景还大时无法平移，直接居中，避免抖动
        pos.x = minX <= maxX ? Mathf.Clamp(pos.x, minX, maxX) : b.center.x;
        pos.y = minY <= maxY ? Mathf.Clamp(pos.y, minY, maxY) : b.center.y;
        pos.z = targetCamera.transform.position.z;
        return pos;
    }

    /// <summary>横向夹紧：只决定 X 能到哪，Y 由调用方锁定</summary>
    private Vector3 ClampHorizontal(Vector3 pos)
    {
        float halfW = targetCamera.orthographicSize * targetCamera.aspect;

        float minX, maxX;
        if (panLimit == PanLimit.BaseView || !TryGetPanBounds(out Bounds b))
        {
            float baseHalfW = baseOrthoSize * targetCamera.aspect;
            float range = Mathf.Max(0f, baseHalfW - halfW);
            minX = baseCenter.x - range;
            maxX = baseCenter.x + range;
        }
        else
        {
            minX = b.min.x + halfW;
            maxX = b.max.x - halfW;
        }

        pos.x = minX <= maxX ? Mathf.Clamp(pos.x, minX, maxX) : baseCenter.x;
        pos.y = baseCenter.y;
        pos.z = targetCamera.transform.position.z;
        return pos;
    }

    /// <summary>可平移范围：默认取背景条带的整体包围盒（两张拼贴图合起来）</summary>
    private bool TryGetPanBounds(out Bounds bounds)
    {
        bounds = new Bounds(Vector3.zero, Vector3.zero);
        bool any = false;

        if (panBoundsSource != null && panBoundsSource.Length > 0)
        {
            for (int i = 0; i < panBoundsSource.Length; i++)
            {
                Renderer r = panBoundsSource[i];
                if (r == null) continue;
                if (!any) { bounds = r.bounds; any = true; }
                else bounds.Encapsulate(r.bounds);
            }
        }

        if (!any)
        {
            var fitter = Object.FindAnyObjectByType<BackgroundStripFitter>();
            if (fitter != null && fitter.copies != null)
            {
                for (int i = 0; i < fitter.copies.Length; i++)
                {
                    var r = fitter.copies[i];
                    if (r == null) continue;
                    if (!any) { bounds = r.bounds; any = true; }
                    else bounds.Encapsulate(r.bounds);
                }
            }
        }

        if (!any)
        {
            // 兜底：取面积最大的那个 SpriteRenderer（通常就是背景）
            SpriteRenderer best = null;
            float bestArea = 0f;
            foreach (var sr in Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
            {
                if (sr == null || sr.sprite == null) continue;
                float a = sr.bounds.size.x * sr.bounds.size.y;
                if (a > bestArea) { bestArea = a; best = sr; }
            }
            if (best != null) { bounds = best.bounds; any = true; }
        }

        panBounds = bounds;
        panBoundsValid = any;
        return any;
    }

    private Vector3 ClampToBaseView(Vector3 pos)
    {
        float baseHalfH = baseOrthoSize;
        float baseHalfW = baseOrthoSize * targetCamera.aspect;
        float halfH = targetCamera.orthographicSize;
        float halfW = halfH * targetCamera.aspect;

        float rangeX = Mathf.Max(0f, baseHalfW - halfW);
        float rangeY = Mathf.Max(0f, baseHalfH - halfH);
        pos.x = Mathf.Clamp(pos.x, baseCenter.x - rangeX, baseCenter.x + rangeX);
        pos.y = Mathf.Clamp(pos.y, baseCenter.y - rangeY, baseCenter.y + rangeY);
        pos.z = targetCamera.transform.position.z;
        return pos;
    }
}