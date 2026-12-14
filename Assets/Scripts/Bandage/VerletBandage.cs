using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 包扎训练的关卡宿主：开局选关，进关后摆好手臂、定好镜头，把输入交给当前关卡。
/// 第一关 = 前臂螺旋反折；第二关 = 肘关节 8 字包扎。
/// </summary>
[DisallowMultipleComponent]
public class VerletBandage : MonoBehaviour
{
    [Header("绷带尺寸")]
    [Tooltip("布条宽度（米）")]
    [Min(0.02f)] public float bandageWidth = 0.1f;
    [Tooltip("布条厚度（米）")]
    [Min(0.001f)] public float thickness = 0.002f;

    [Header("卷筒（只作手臂摆位的参考点）")]
    [Tooltip("卷筒轴心。手臂按「卷筒出口 + 这个方向走 wrapArcDistance」摆放，模型本身不显示")]
    public Transform rollPivot;
    [Tooltip("卷筒半径（米）")]
    [Min(0.01f)] public float rollRadius = 0.09f;
    [Tooltip("卷筒厚度（米）")]
    [Min(0.01f)] public float rollDepth = 0.105f;
    [Tooltip("布条在桌面上的走向（水平角度，度）。0 = +Z，90 = +X")]
    [Range(-180f, 180f)] public float stripDirectionAngle = 59f;

    [Header("手臂")]
    [Tooltip("可选：已有手臂模型。留空 = 关卡自己画一条前臂")]
    public Transform wrapTarget;
    [Tooltip("手臂半径（米）")]
    [Min(0.02f)] public float wrapRadius = 0.075f;
    [Tooltip("手臂长度（米）")]
    [Min(0.05f)] public float wrapLength = 0.52f;
    [Tooltip("手臂横在离卷筒出口多远的布条位置（米）")]
    [Min(0.1f)] public float wrapArcDistance = 0.8f;
    [Tooltip("手臂相对布条走向的偏转（度）。0 = 正横跨，90 = 顺着布条躺")]
    [Range(-90f, 90f)] public float wrapYaw = 12f;

    [Header("相机")]
    public bool cameraOrbit = true;
    public Vector3 orbitTarget = new Vector3(-0.28f, 0.05f, 0.55f);
    public float orbitYaw = -34f;
    public float orbitPitch = 46f;
    public float orbitDistance = 1.55f;
    [Tooltip("拖空白处转视角的灵敏度（度 / 像素）")]
    public float orbitSensitivity = 0.32f;
    [Tooltip("俯角上下限（度）")]
    public float orbitMinPitch = 8f, orbitMaxPitch = 86f;
    [Tooltip("滚轮缩放范围（米）")]
    public float orbitMinDistance = 0.35f, orbitMaxDistance = 3.2f;

    [Header("桌面")]
    [Tooltip("可选：桌面碰撞体（取其顶面高度）。留空则从场景上方往下打一条射线")]
    public Collider tableCollider;

    [Header("界面")]
    [Tooltip("按钮字体（要包含中文字形）。留空 = 依次尝试系统雅黑 / 思源黑体")]
    public Font uiFont;

    IBandageLevel level;
    BandageMenu menu;
    Camera viewCamera;
    Vector3 wrapA, wrapB;
    float wrapHitRadius, tableTop;
    Vector3 homeFocus, homeOrbit;
    bool orbiting;
    Vector2 orbitFrom;

    public bool InLevel { get { return level != null; } }

    void Awake()
    {
        PurgeStaleHud();
        ResolveTable();
        HideRoll();
        PlaceArm();
        ResolveCamera();
        homeFocus = orbitTarget;
        homeOrbit = new Vector3(orbitYaw, orbitPitch, orbitDistance);
        ApplyCamera();
    }

    /// <summary>
    /// 界面画布是根对象，宿主被销毁时不会跟着走。编辑器里关掉「域重载」后，
    /// 上一轮调试留下的「选关」画布会活到下一次播放：它排序更高，会盖在关卡界面上面，
    /// 看起来就是「点了卡片菜单不消失」。进场先把这类浮层清干净。
    /// </summary>
    static void PurgeStaleHud()
    {
        foreach (Canvas c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include))
        {
            if (c == null) continue;
            if (c.name == "选关" || c.name == "包扎挑战界面") Object.DestroyImmediate(c.gameObject);
        }
    }

    void OnDestroy()
    {
        if (level != null) { level.Dispose(); level = null; }
        if (menu != null) { menu.Dispose(); menu = null; }
    }

    /// <summary>卷筒只当摆位参考，模型不显示（否则会挡在镜头前）。</summary>
    void HideRoll()
    {
        if (rollPivot == null) return;
        foreach (Renderer r in rollPivot.GetComponentsInChildren<Renderer>()) r.enabled = false;
    }

    void Start()
    {
        OpenMenu();
    }

    void Update()
    {
        // 安卓返回键（新输入系统里就是 Escape）：关卡里退回选关，光是「直接退出应用」太难用了。
        // 选关界面里不接管，交给系统默认行为。
        if (level != null && BackPressed()) { OpenMenu(); return; }

        BandagePointer.State pointer = BandagePointer.Read();
        if (menu != null && menu.Visible)
        {
            menu.Input(pointer);
            return;
        }
        if (level == null) return;
        if (level.Input(pointer)) { OpenMenu(); return; }
        Orbit(pointer);
    }

    static bool BackPressed()
    {
        Keyboard keyboard = Keyboard.current;
        return keyboard != null && keyboard.escapeKey.wasPressedThisFrame;
    }

    /// <summary>
    /// 拖动空白处转视角、滚轮缩放。关卡抓住了指针（正在拖布条 / 布卷）就不转，
    /// 免得同一次拖动既缠布又甩镜头。
    /// </summary>
    void Orbit(BandagePointer.State pointer)
    {
        if (!cameraOrbit || viewCamera == null) return;

        // 双指捏合：手机上代替滚轮。捏合期间不甩镜头（否则两指稍微一动画面就转飞）
        if (MobileAdapt.TryPinch(out float pinchRatio))
        {
            orbiting = false;
            if (Mathf.Abs(pinchRatio - 1f) > 0.001f)
            {
                orbitDistance = Mathf.Clamp(orbitDistance / pinchRatio, orbitMinDistance, orbitMaxDistance);
                ApplyCamera();
            }
            return;
        }

        if (pointer.pressed)
        {
            orbiting = !level.Capturing;
            orbitFrom = pointer.position;
        }

        if (orbiting && pointer.held)
        {
            Vector2 delta = pointer.position - orbitFrom;
            if (delta.sqrMagnitude > 0f)
            {
                orbitFrom = pointer.position;
                // 真开始甩镜头了，就把「没抓到金点」那条提示收掉，别盖着关卡的操作指引
                level.ClearHint();
                orbitYaw = Mathf.Repeat(orbitYaw + delta.x * orbitSensitivity, 360f);
                orbitPitch = Mathf.Clamp(orbitPitch - delta.y * orbitSensitivity, orbitMinPitch, orbitMaxPitch);
                ApplyCamera();
            }
        }

        if (pointer.released || pointer.canceled) orbiting = false;

        // 滚轮：新输入系统一格是 120，旧 Input 是 1，先归一化再取指数，两种都跟手
        float notch = Mathf.Abs(pointer.scroll) > 10f ? pointer.scroll / 120f : pointer.scroll;
        if (Mathf.Abs(notch) > 0.01f)
        {
            orbitDistance = Mathf.Clamp(orbitDistance * Mathf.Exp(-notch * 0.20f), orbitMinDistance, orbitMaxDistance);
            ApplyCamera();
        }
    }

    void ResolveTable()
    {
        tableTop = 0f;
        if (tableCollider != null)
        {
            tableTop = tableCollider.bounds.max.y;
            return;
        }

        // 从场景上方往下打一条射线，打到谁就用谁的顶面
        if (Physics.Raycast(transform.position + Vector3.up * 0.6f, Vector3.down, out RaycastHit hit, 3f))
            tableTop = hit.point.y;
    }

    /// <summary>手臂按布条走向摆在桌面上：从卷筒出口沿 stripDirectionAngle 走 wrapArcDistance，横跨布条。</summary>
    void PlaceArm()
    {
        Vector3 dir = Quaternion.Euler(0f, stripDirectionAngle, 0f) * Vector3.forward;
        Vector3 origin = rollPivot != null ? rollPivot.position : transform.position;
        Vector3 center = origin + dir * wrapArcDistance;
        center.y = tableTop + wrapRadius + 0.006f;

        Vector3 axisDir = Quaternion.Euler(0f, 90f + wrapYaw, 0f) * dir;
        axisDir.y = 0f;
        if (axisDir.sqrMagnitude < 1e-6f) axisDir = Vector3.right;
        axisDir.Normalize();

        float len = Mathf.Max(2f * wrapRadius, wrapLength);
        if (wrapTarget != null)
            wrapTarget.SetPositionAndRotation(center, Quaternion.FromToRotation(Vector3.up, axisDir));

        wrapA = center - axisDir * (len * 0.5f - wrapRadius);
        wrapB = center + axisDir * (len * 0.5f - wrapRadius);
        wrapHitRadius = Mathf.Max(0.02f, wrapRadius);
    }

    void ResolveCamera()
    {
        if (!cameraOrbit) return;
        if (viewCamera == null) viewCamera = Camera.main;
        if (viewCamera == null) viewCamera = FindAnyObjectByType<Camera>();
    }

    void ApplyCamera()
    {
        if (!cameraOrbit || viewCamera == null) return;
        Quaternion rotation = Quaternion.Euler(orbitPitch, orbitYaw, 0f);
        viewCamera.transform.SetPositionAndRotation(orbitTarget + rotation * (Vector3.back * orbitDistance), rotation);
    }

    Font ResolveFont()
    {
        if (uiFont != null) return uiFont;
        try
        {
            Font font = Font.CreateDynamicFontFromOSFont(new[]
            {
                "Microsoft YaHei UI", "Microsoft YaHei", "Noto Sans CJK SC", "Noto Sans SC",
                "Source Han Sans CN", "Droid Sans Fallback", "Arial"
            }, 32);
            if (font != null) return font;
        }
        catch { }

        return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    /// <summary>回到选关：关掉当前关卡，镜头回到场景默认机位。</summary>
    public void OpenMenu()
    {
        if (level != null)
        {
            level.Dispose();
            level = null;
        }

        orbitTarget = homeFocus;
        orbitYaw = homeOrbit.x;
        orbitPitch = homeOrbit.y;
        orbitDistance = homeOrbit.z;
        ApplyCamera();

        if (menu == null)
        {
            menu = new BandageMenu(transform, ResolveFont());
            menu.OnPick = EnterLevel;
        }
        menu.Show(true);
    }

    /// <summary>进入关卡：0 = 螺旋反折（前臂），1 = 8 字包扎（手部：腕 + 手背）。</summary>
    public void EnterLevel(int index)
    {
        if (level != null) return;
        Camera cam = viewCamera != null ? viewCamera : Camera.main;
        if (cam == null || wrapHitRadius <= 0f) return;
        if (menu != null) menu.Show(false);

        Vector3 axis = (wrapB - wrapA).normalized;
        if (Vector3.Dot(axis, cam.transform.right) < 0f) axis = -axis;
        Vector3 center = (wrapA + wrapB) * 0.5f;

        if (index == 1)
        {
            var figure8 = new BandageFigure8(transform, cam, center, axis, tableTop, bandageWidth, thickness, ResolveFont());
            level = figure8;

            // 这一关自己把镜头拉到了手部特写。机位参数得跟着改，
            // 否则玩家一拖空白处就瞬间退回开场全景，手缩成一个小点，手机上根本点不中。
            if (cameraOrbit && viewCamera != null)
            {
                orbitTarget = figure8.Focus;
                orbitDistance = Mathf.Max((viewCamera.transform.position - figure8.Focus).magnitude, 0.05f);
                Vector3 euler = viewCamera.transform.rotation.eulerAngles;
                orbitYaw = Mathf.Repeat(euler.y, 360f);
                orbitPitch = Mathf.Clamp(Mathf.Repeat(euler.x + 180f, 360f) - 180f, orbitMinPitch, orbitMaxPitch);
                // 特写距离比默认最近距离还近，不把下限放开的话第一次捏合会先跳一下
                orbitMinDistance = Mathf.Min(orbitMinDistance, orbitDistance);
            }
            return;
        }

        // 第一关：镜头转到手臂侧上方
        if (cameraOrbit && viewCamera != null)
        {
            Vector3 forward = Vector3.Cross(axis, Vector3.up).normalized;
            // 原来 yaw=atan2(forward)（约 71°）是从手掌侧面/截面方向看过去，
            // 手背被压成一块竖起的板。绕到手背那一侧（+209°）并把俯角抬到 60°，
            // 四指、指甲、手背起伏都能看清，同时绷带和布卷仍在画面里。
            // 原来从手掌截面方向看（yaw=71、pitch=36），手背被压成一块竖起的板。
            // 往手背侧偏 21° 并把俯角抬到 60°，手背/四指/指甲都看得清，布卷也在画面里。
            orbitYaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg - 21f;
            orbitPitch = 60f;
            float extent = (wrapB - wrapA).magnitude + 2f * wrapHitRadius;
            orbitDistance = Mathf.Max(extent * 1.9f, 0.85f);
            orbitTarget = center - Vector3.up * (wrapHitRadius * 0.16f);
            ApplyCamera();
        }

        level = new BandageChallenge(transform, cam, center, axis, (wrapB - wrapA).magnitude, wrapHitRadius,
            bandageWidth, thickness, ResolveFont(), wrapTarget == null);
    }
}
