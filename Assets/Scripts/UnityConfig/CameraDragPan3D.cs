using UnityEngine;

/// <summary>
/// 透视 3D 场景的视角控制：按住左键 / 单指拖动 → 相机沿地面平移（画面跟手滑动），
/// 滚轮 → 前后推拉缩放，F 键 → 回到跟随人物的默认视角。
/// 和 CharacterMove4Dir 的相机跟随配合：拖动后立刻同步跟随偏移，不会被下一帧拉回原位。
/// （2D 正交场景用同目录下的 CameraDragPan，那个按 orthographicSize 和背景条带计算。）
/// </summary>
[DisallowMultipleComponent]
public class CameraDragPan3D : MonoBehaviour
{
    [Header("拖动平移")]
    [Tooltip("留空自动用 Camera.main")]
    public Camera targetCamera;

    [Tooltip("拖动方向：取消 = 画面跟着手走（往右拖画面右滑，推荐）；勾选 = 相机跟着手走（画面反向）")]
    public bool cameraFollowsPointer = false;

    [Tooltip("拖动灵敏度，1 = 手和画面 1:1")]
    public float sensitivity = 1f;

    [Tooltip("只在地面上平移，不改相机高度")]
    public bool lockHeight = true;

    [Tooltip("拖动后把新位置同步给人物控制器的相机跟随")]
    public bool syncFollow = true;

    [Header("滚轮缩放")]
    [Tooltip("滚轮前后推拉相机")]
    public bool wheelZoom = true;

    [Tooltip("每格滚轮改变的距离比例（0.12 = 一格推近/拉远 12%）")]
    public float zoomStep = 0.12f;

    [Tooltip("离焦点最近的距离")]
    public float minDistance = 2.5f;

    [Tooltip("离焦点最远的距离")]
    public float maxDistance = 26f;

    [Header("复位")]
    [Tooltip("按 F 回到默认视角")]
    public bool resetKey = true;

    Camera _cam;
    CharacterMove4Dir _follow;
    bool _dragging;
    Vector2 _lastPos;
    Vector3 _homeOffset;
    bool _homeReady;

    void Awake()
    {
        _cam = targetCamera != null ? targetCamera : Camera.main;
        _follow = Object.FindAnyObjectByType<CharacterMove4Dir>();

        if (_cam != null && _follow != null)
        {
            _homeOffset = _cam.transform.position - _follow.transform.position;
            _homeReady = true;
        }
    }

    void Update()
    {
        if (_cam == null) return;

        // 第一人称由人物脚本自己处理拖动转视角，这里让路，避免一次拖动被两边同时响应
        if (_follow != null && _follow.firstPerson) return;

        HandleDrag();

        if (wheelZoom) HandleWheel();
        if (resetKey) HandleResetKey();
    }

    // ------------------------------------------------------------------ 拖动

    void HandleDrag()
    {
        if (PointerCompat.PressedThisFrame)
        {
            _dragging = true;
            _lastPos = PointerCompat.Screen;
            return;
        }

        if (!_dragging) return;

        if (PointerCompat.ReleasedThisFrame || PointerCompat.Canceled || !PointerCompat.Held)
        {
            _dragging = false;
            return;
        }

        Vector2 pos = PointerCompat.Screen;
        Vector2 delta = pos - _lastPos;
        _lastPos = pos;
        if (delta.sqrMagnitude > 0f) PanBy(delta);
    }

    /// <summary>按屏幕位移平移相机：位移换算成“人物所在深度”的世界距离，手和画面基本 1:1。</summary>
    public void PanBy(Vector2 screenDelta)
    {
        if (_cam == null) return;

        float dist = ReferenceDistance();
        float unitsPerPixel = 2f * dist * Mathf.Tan(_cam.fieldOfView * 0.5f * Mathf.Deg2Rad) /
                              Mathf.Max(1, Screen.height);

        Vector3 right = _cam.transform.right;
        Vector3 forward = _cam.transform.forward;
        right.y = 0f;
        forward.y = 0f;
        if (right.sqrMagnitude < 1e-6f) right = Vector3.right;
        if (forward.sqrMagnitude < 1e-6f) forward = Vector3.forward;
        right.Normalize();
        forward.Normalize();

        float scale = unitsPerPixel * sensitivity;
        Vector3 move = (right * screenDelta.x + forward * screenDelta.y) * scale;
        if (!cameraFollowsPointer) move = -move;
        if (lockHeight) move.y = 0f;

        _cam.transform.position += move;
        SyncFollow();
    }

    // ------------------------------------------------------------------ 缩放

    void HandleWheel()
    {
        float scroll = 0f;
#if ENABLE_INPUT_SYSTEM
        var mouse = UnityEngine.InputSystem.Mouse.current;
        if (mouse != null) scroll = mouse.scroll.ReadValue().y;
#else
        scroll = Input.mouseScrollDelta.y;
#endif
        if (Mathf.Abs(scroll) < 0.01f) return;

        float notches = Mathf.Clamp(scroll / 120f, -1f, 1f);
        ZoomBy(notches);
    }

    /// <summary>推近/拉远相机：始终朝焦点方向走，缩放时画面中心不跑。</summary>
    public void ZoomBy(float notches)
    {
        if (_cam == null || Mathf.Approximately(notches, 0f)) return;

        Vector3 focus = FocusPoint();
        Vector3 toFocus = focus - _cam.transform.position;
        float dist = toFocus.magnitude;
        if (dist < 0.01f) return;

        float target = Mathf.Clamp(dist * (1f - zoomStep * notches), minDistance, maxDistance);
        _cam.transform.position += toFocus.normalized * (dist - target);
        SyncFollow();
    }

    // ------------------------------------------------------------------ 复位

    void HandleResetKey()
    {
#if ENABLE_INPUT_SYSTEM
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb == null || !kb.fKey.wasPressedThisFrame) return;
#else
        if (!Input.GetKeyDown(KeyCode.F)) return;
#endif
        ResetView();
    }

    /// <summary>回到默认视角（人物 + 进场景时记录的偏移）</summary>
    public void ResetView()
    {
        if (_cam == null) return;
        _dragging = false;
        if (!_homeReady) return;

        Vector3 basePos = _follow != null ? _follow.transform.position : Vector3.zero;
        _cam.transform.position = basePos + _homeOffset;
        SyncFollow();
    }

    // ------------------------------------------------------------------ 工具

    /// <summary>把相机位置变化同步给人物控制器的跟随偏移，否则下一帧会被平滑拉回原处。</summary>
    void SyncFollow()
    {
        if (!syncFollow || _follow == null) return;
        _follow.RefreshCameraOffset();
    }

    /// <summary>拖动换算用的参考深度：有跟随目标就取到人物的距离，否则取前方 10 米。</summary>
    float ReferenceDistance()
    {
        if (_follow != null)
            return Mathf.Max(1f, Vector3.Distance(_cam.transform.position, _follow.transform.position));
        return 10f;
    }

    /// <summary>缩放焦点：人物胸口高度，没有人物就取相机前方 10 米。</summary>
    Vector3 FocusPoint()
    {
        if (_follow != null) return _follow.transform.position + Vector3.up * 1f;
        return _cam.transform.position + _cam.transform.forward * 10f;
    }
}
