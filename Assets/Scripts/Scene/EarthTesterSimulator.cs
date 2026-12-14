using System.Collections.Generic;
using ClimbPole;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 接地电阻测试仪（ZC29B-2 型手摇式）模拟器，按 media7 视频的操作流程制作：
/// ① 点击检流计表盘，确认指针指零；
/// ② 把红/黑/蓝三根测试线分别接到模拟接地极面板 A/B/C；
/// ③ 点击倍率旋钮转到 ×100（未知接地电阻从最大倍率开始）；
/// ④ 点一下摇柄开始摇表，转动大刻度盘让检流计回零；
/// ⑤ 稳定后读数 4.9×100=490Ω，对照静电接地 ≤100Ω 判为不合格。
/// 表体、面板用工程里已切好的贴图，指针/刻度/摇柄/测试线/提示全部运行时生成。
/// </summary>
[DisallowMultipleComponent]
public class EarthTesterSimulator : MonoBehaviour
{
    [Header("外观（工程贴图）")]
    public Sprite bodySprite;
    public Sprite panelSprite;
    public Sprite knobSprite;
    [Tooltip("表体贴图的缩放（贴图 512px，100 像素/单位）")]
    public float bodyScale = 0.7f;
    [Tooltip("模拟接地极面板的缩放")]
    public float panelScale = 0.55f;
    [Tooltip("面板中心相对本物体的位置")]
    public Vector2 panelCenter = new Vector2(0f, 4.55f);

    [Header("测量参数")]
    [Tooltip("模拟接地电阻（欧姆）。视频答案：4.9×100=490Ω")]
    public float targetResistance = 490f;
    [Tooltip("倍率档位（×1 / ×10 / ×100）")]
    public float[] multipliers = { 1f, 10f, 100f };
    [Tooltip("正确档位下标（2 = ×100）")]
    public int targetMultiplierIndex = 2;
    [Tooltip("大刻度盘最小读数间隔")]
    public float dialStep = 0.1f;

    [Header("摇柄")]
    public float targetRpm = 120f;
    public float spinUpSeconds = 1.1f;
    public float spinDownSeconds = 1.8f;

    // ---------------------------------------------------------------- 常量

    enum Term { None, E, P, C }

    const float Ppu = 100f;
    const float BodyPx = 512f;

    const int BodyOrder = 0;
    const int IndicatorOrder = 2;
    const int NeedleOrder = 3;
    const int MarkerOrder = 4;
    const int WireOrder = 5;
    const int ClipOrder = 8;

    // 表体像素坐标（512×512 贴图）
    const float DialPxX = 136f, DialPxY = 208f, DialRadiusPx = 97f;
    const float KnobPxX = 252f, KnobPxY = 293f;
    const float MeterPxX = 399f, MeterPxY = 276f, MeterNeedlePx = 88f;
    const float CrankPxX = 489f, CrankPxY = 215f;
    static readonly Vector2[] TerminalPx = { new Vector2(247f, 94f), new Vector2(302f, 94f), new Vector2(353f, 94f) };

    // 面板像素坐标（512×512 贴图）：A 上、B 中、C 下（对准面板上金属夹的中心）
    static readonly Vector2[] JackPx = { new Vector2(272f, 161f), new Vector2(250f, 272f), new Vector2(225f, 406f) };

    static readonly Color RedLead = new Color(0.82f, 0.10f, 0.10f, 1f);
    static readonly Color BlackLead = new Color(0.10f, 0.10f, 0.10f, 1f);
    static readonly Color BlueLead = new Color(0.16f, 0.34f, 0.66f, 1f);
    static readonly Color PointColor = new Color(1f, 0.60f, 0.16f, 1f);
    static readonly Color PanelBg = new Color(0.055f, 0.106f, 0.165f, 0.94f);
    static readonly Color PanelLine = new Color(0.42f, 0.69f, 1f, 0.55f);

    // ---------------------------------------------------------------- 运行时

    Camera cam;
    SceneToast toast;
    TextMesh stepText, liveText, gearText;
    GameObject[] jackMarks = new GameObject[3];
    Vector3[] jackLocal = new Vector3[3];
    Vector3[] terminalLocal = new Vector3[3];
    ProbeDrag2D[] clips = new ProbeDrag2D[3];
    readonly Term[] clipTerm = { Term.E, Term.P, Term.C };
    static readonly Term[] requiredJackTerm = { Term.E, Term.P, Term.C };
    readonly Color[] clipColor = { RedLead, BlackLead, BlueLead };
    readonly Term[] jackTerm = { Term.None, Term.None, Term.None };

    Transform needlePivot, dialPointerPivot, knobMark, crankPivot, crankRot, crankGrip;
    float needleZ, mechOffset = 2.6f, dialValue, crankAngle = 62f, angularSpeed;
    int multiplierIndex;

    bool zeroChecked, done, crankOn;
    float balanceTimer, hintCooldown;
    int lastWrongHash;
    float finalDial, finalMult;
    readonly int[] clipJack = { -1, -1, -1 };

    Vector3 dialLocal, knobLocal, meterLocal, crankHubLocal;
    float dialRadius, meterNeedleLen;

    static readonly List<EarthTesterSimulator> all = new List<EarthTesterSimulator>();

    EarthTesterLevel level;

    /// <summary>正在拖刻度盘/点按本仪表时，相机平移让路</summary>
    public static bool AnyInteracting { get; private set; }

    // ---------------------------------------------------------------- 关卡状态（只读）

    /// <summary>是否已完成检流计机械调零</summary>
    public bool ZeroChecked => zeroChecked;
    /// <summary>三根测试线是否已按 E/P/C → A/B/C 正确接好</summary>
    public bool WiredNow => Wired;
    /// <summary>倍率是否已转到正确档位（×100）</summary>
    public bool GearCorrect => multiplierIndex == targetMultiplierIndex;
    /// <summary>摇柄是否处于开启状态</summary>
    public bool CrankOn => crankOn;
    /// <summary>当前实际转速（r/min）</summary>
    public float RpmNow => Rpm;
    /// <summary>大刻度盘当前读数</summary>
    public float DialNow => dialValue;
    /// <summary>当前倍率数值</summary>
    public float MultiplierNow => CurrentMultiplier;
    /// <summary>测量是否已完成（检流计回零并稳定）</summary>
    public bool Completed => done;
    /// <summary>完成时的刻度读数</summary>
    public float FinalDialValue => finalDial;
    /// <summary>完成时的倍率</summary>
    public float FinalMultiplier => finalMult;
    /// <summary>完成时的测量阻值（Ω）</summary>
    public float FinalReading => finalDial * finalMult;
    /// <summary>本次操作中的失误次数（关卡结算用）</summary>
    public int MistakeCount { get; private set; }

    float CurrentMultiplier => multipliers != null && multipliers.Length > 0
        ? multipliers[Mathf.Clamp(multiplierIndex, 0, multipliers.Length - 1)]
        : 100f;

    float Rpm => angularSpeed / 6f;

    // ---------------------------------------------------------------- 生命周期

    void OnEnable()
    {
        if (!all.Contains(this)) all.Add(this);
    }

    void OnDisable()
    {
        all.Remove(this);
        AnyInteracting = false;
    }

    void Awake()
    {
        cam = Camera.main;
        BuildStation();
    }

    void Start()
    {
        // 关卡 UI（任务清单 / 进度 / 计时 / 失误 / 结算弹窗）运行时自动挂载
        level = GetComponent<EarthTesterLevel>();
        if (level == null) level = gameObject.AddComponent<EarthTesterLevel>();
        level.Bind(this);

        if (toast != null)
        {
            toast.Show("接地电阻测试仪 · 使用前检查",
                "① 点击检流计表盘，确认指针指零（检流计居中为 0）", UITheme.AccentLight, 5f);
        }
    }

    // ---------------------------------------------------------------- 搭建

    void BuildStation()
    {
        if (multipliers == null || multipliers.Length == 0) multipliers = new[] { 1f, 10f, 100f };
        if (targetMultiplierIndex < 0 || targetMultiplierIndex >= multipliers.Length) targetMultiplierIndex = multipliers.Length - 1;

        toast = SceneToast.Create(transform, 300);

        // 表体（场景里已有静态贴图则直接复用）
        Transform body = FindChild("接地电阻测试仪_表体");
        if (body == null)
        {
            var go = new GameObject("接地电阻测试仪_表体");
            go.transform.SetParent(transform, false);
            body = go.transform;
        }
        body.localPosition = Vector3.zero;
        body.localScale = Vector3.one * bodyScale;
        var bodySr = body.GetComponent<SpriteRenderer>();
        if (bodySr == null) bodySr = body.gameObject.AddComponent<SpriteRenderer>();
        if (bodySprite != null) bodySr.sprite = bodySprite;
        bodySr.sortingOrder = BodyOrder;

        // 模拟接地极面板
        Transform panel = FindChild("接地电阻测试仪_面板");
        if (panel == null)
        {
            var go = new GameObject("接地电阻测试仪_面板");
            go.transform.SetParent(transform, false);
            panel = go.transform;
        }
        panel.localPosition = new Vector3(panelCenter.x, panelCenter.y, 2f);
        panel.localScale = Vector3.one * panelScale;
        var panelSr = panel.GetComponent<SpriteRenderer>();
        if (panelSr == null) panelSr = panel.gameObject.AddComponent<SpriteRenderer>();
        if (panelSprite != null) panelSr.sprite = panelSprite;
        panelSr.sortingOrder = BodyOrder;

        // 关键位置（本物体本地坐标）
        dialLocal = BodyPoint(DialPxX, DialPxY);
        dialRadius = DialRadiusPx / Ppu * bodyScale;
        knobLocal = BodyPoint(KnobPxX, KnobPxY);
        meterLocal = BodyPoint(MeterPxX, MeterPxY);
        meterNeedleLen = MeterNeedlePx / Ppu * bodyScale;
        crankHubLocal = BodyPoint(CrankPxX, CrankPxY);
        for (int i = 0; i < 3; i++)
        {
            terminalLocal[i] = BodyPoint(TerminalPx[i].x, TerminalPx[i].y);
            jackLocal[i] = PanelPoint(JackPx[i].x, JackPx[i].y);
        }

        BuildJackMarks();
        BuildDialMarker();
        BuildKnobMarker();
        BuildNeedle();
        BuildCrank();
        BuildStatusPanel();
        BuildLeads();
    }

    Transform FindChild(string name)
    {
        var t = transform.Find(name);
        return t;
    }

    Vector3 BodyPoint(float px, float py)
    {
        return new Vector3((px - BodyPx * 0.5f) / Ppu * bodyScale, (BodyPx * 0.5f - py) / Ppu * bodyScale, 0f);
    }

    Vector3 PanelPoint(float px, float py)
    {
        return new Vector3(panelCenter.x + (px - BodyPx * 0.5f) / Ppu * panelScale,
                           panelCenter.y + (BodyPx * 0.5f - py) / Ppu * panelScale, 0f);
    }

    SpriteRenderer NewSprite(string name, Transform parent, Sprite sprite, Color tint, int order,
        Vector2 worldSize, Vector3 localPos, float localZ = 0f)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(localPos.x, localPos.y, localZ);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = tint;
        sr.sortingOrder = order;
        if (sprite != null)
        {
            Vector2 native = sprite.bounds.size;
            go.transform.localScale = new Vector3(
                worldSize.x / Mathf.Max(0.0001f, native.x),
                worldSize.y / Mathf.Max(0.0001f, native.y), 1f);
        }
        return sr;
    }

    TextMesh NewText(string name, Vector3 localPos, int fontSize, float charSize, Color color, int order,
        TextAnchor anchor = TextAnchor.MiddleCenter)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = localPos;
        var tm = go.AddComponent<TextMesh>();
        tm.font = UITheme.Font;
        tm.fontSize = fontSize;
        tm.characterSize = charSize;
        tm.anchor = anchor;
        tm.alignment = TextAlignment.Center;
        tm.fontStyle = FontStyle.Bold;
        tm.color = color;
        var mr = go.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            mr.sharedMaterial = UITheme.Font != null ? UITheme.Font.material : mr.sharedMaterial;
            mr.sortingOrder = order;
        }
        return tm;
    }

    // ---------------------------------------------------------------- 面板测点

    void BuildJackMarks()
    {
        var ring = SpriteFactory.Ring(64, 7, PointColor);
        var dot = SpriteFactory.Circle(32, PointColor);
        for (int i = 0; i < 3; i++)
        {
            var root = new GameObject("接地电阻_测点" + (char)('A' + i));
            root.transform.SetParent(transform, false);
            root.transform.localPosition = new Vector3(jackLocal[i].x, jackLocal[i].y, -0.02f);
            var r = root.AddComponent<SpriteRenderer>();
            r.sprite = ring;
            r.sortingOrder = MarkerOrder;
            root.transform.localScale = Vector3.one * (0.22f / Mathf.Max(0.0001f, ring.bounds.size.x));
            var d = new GameObject("点");
            d.transform.SetParent(root.transform, false);
            var dsr = d.AddComponent<SpriteRenderer>();
            dsr.sprite = dot;
            dsr.sortingOrder = MarkerOrder;
            d.transform.localScale = Vector3.one * (0.06f / Mathf.Max(0.0001f, dot.bounds.size.x));
            jackMarks[i] = root;
        }
    }

    // ---------------------------------------------------------------- 大刻度盘

    void BuildDialMarker()
    {
        dialPointerPivot = new GameObject("接地电阻_刻度指针轴").transform;
        dialPointerPivot.SetParent(transform, false);
        dialPointerPivot.localPosition = dialLocal;

        var bar = SpriteFactory.Limb(8, 200, new Color(0.98f, 0.55f, 0.12f, 1f));
        var sr = NewSprite("接地电阻_刻度指针", dialPointerPivot, bar,
            new Color(0.98f, 0.55f, 0.12f, 1f), IndicatorOrder, new Vector2(0.026f, 0.48f), Vector3.zero);
        sr.transform.localPosition = new Vector3(0f, 0.48f, -0.01f);
        dialPointerPivot.localRotation = Quaternion.Euler(0f, 0f, 315f);

        var cap = SpriteFactory.Circle(48, new Color(0.16f, 0.18f, 0.20f, 1f));
        var capSr = NewSprite("接地电阻_刻度轴帽", dialPointerPivot, cap, new Color(0.16f, 0.18f, 0.20f, 1f),
            IndicatorOrder + 1, new Vector2(0.12f, 0.12f), Vector3.zero, -0.02f);
        capSr.transform.localPosition = new Vector3(0f, 0f, -0.02f);
    }

    void BuildKnobMarker()
    {
        if (knobSprite != null)
        {
            var overlay = NewSprite("接地电阻_倍率旋钮", transform, knobSprite, Color.white, IndicatorOrder,
                new Vector2(0.56f, 0.56f), knobLocal, -0.01f);
            overlay.name = "接地电阻_倍率旋钮";
        }

        knobMark = new GameObject("接地电阻_倍率指针轴").transform;
        knobMark.SetParent(transform, false);
        knobMark.localPosition = knobLocal;

        var dot = SpriteFactory.Circle(24, new Color(0.55f, 0.95f, 1f, 1f));
        var sr = NewSprite("接地电阻_倍率指针", knobMark, dot, new Color(0.55f, 0.95f, 1f, 1f),
            IndicatorOrder + 2, new Vector2(0.09f, 0.09f), new Vector3(0f, 0.19f, -0.02f));
        sr.name = "接地电阻_倍率指针";
        knobMark.localRotation = Quaternion.Euler(0f, 0f, KnobMarkAngle);

        // 倍率徽标（贴在旋钮右上方）
        var badge = SpriteFactory.Rounded(64, 26, 10, new Color(0.05f, 0.09f, 0.14f, 0.92f), PanelLine, 1.5f);
        NewSprite("接地电阻_倍率底板", transform, badge, Color.white, IndicatorOrder + 2,
            new Vector2(0.60f, 0.25f), knobLocal + new Vector3(0.30f, 0.03f, 0f), -0.03f);
        gearText = NewText("接地电阻_倍率文字", knobLocal + new Vector3(0.30f, 0.03f, -0.04f), 40, 0.028f,
            Color.white, IndicatorOrder + 3);
        gearText.text = "×" + CurrentMultiplier.ToString("0");
    }

    // ---------------------------------------------------------------- 检流计

    void BuildNeedle()
    {
        needlePivot = new GameObject("接地电阻_检流计指针轴").transform;
        needlePivot.SetParent(transform, false);
        needlePivot.localPosition = meterLocal;

        var bar = SpriteFactory.Limb(6, 200, new Color(0.72f, 0.10f, 0.06f, 1f));
        var sr = NewSprite("接地电阻_检流计指针", needlePivot, bar, new Color(0.72f, 0.10f, 0.06f, 1f),
            NeedleOrder, new Vector2(0.014f, meterNeedleLen), Vector3.zero);
        sr.transform.localPosition = new Vector3(0f, meterNeedleLen, -0.01f);

        var tail = NewSprite("接地电阻_检流计指针尾", needlePivot, bar, new Color(0.72f, 0.10f, 0.06f, 1f),
            NeedleOrder, new Vector2(0.014f, meterNeedleLen * 0.18f), Vector3.zero);
        tail.transform.localPosition = new Vector3(0f, -meterNeedleLen * 0.09f, -0.01f);

        var pivot = SpriteFactory.Circle(40, new Color(0.13f, 0.13f, 0.13f, 1f));
        NewSprite("接地电阻_检流计轴帽", needlePivot, pivot, new Color(0.13f, 0.13f, 0.13f, 1f),
            NeedleOrder + 1, new Vector2(0.055f, 0.055f), new Vector3(0f, 0f, -0.02f));
        needleZ = mechOffset;
        needlePivot.localRotation = Quaternion.Euler(0f, 0f, needleZ);
    }

    float KnobMarkAngle => 180f - multiplierIndex * 45f;

    // ---------------------------------------------------------------- 摇柄

    void BuildCrank()
    {
        crankPivot = new GameObject("接地电阻_摇柄轴").transform;
        crankPivot.SetParent(transform, false);
        crankPivot.localPosition = crankHubLocal;

        var hub = SpriteFactory.Circle(64, new Color(0.13f, 0.13f, 0.13f, 1f));
        NewSprite("接地电阻_摇柄轴座", crankPivot, hub, Color.white, IndicatorOrder,
            new Vector2(0.42f, 0.42f), Vector3.zero, 0.01f);
        var rim = SpriteFactory.Ring(64, 6, new Color(0.62f, 0.64f, 0.66f, 1f));
        NewSprite("接地电阻_摇柄轴圈", crankPivot, rim, Color.white, IndicatorOrder + 1,
            new Vector2(0.38f, 0.38f), Vector3.zero, 0f);

        crankRot = new GameObject("接地电阻_摇柄臂轴").transform;
        crankRot.SetParent(crankPivot, false);
        crankRot.localPosition = Vector3.zero;

        var arm = SpriteFactory.Limb(14, 120, new Color(0.90f, 0.86f, 0.74f, 1f));
        var armSr = NewSprite("接地电阻_摇柄臂", crankRot, arm, Color.white, IndicatorOrder + 1,
            new Vector2(0.095f, 0.58f), new Vector3(0f, 0.58f, 0f));
        armSr.transform.localPosition = new Vector3(0f, 0.58f, -0.01f);

        var grip = SpriteFactory.Rounded(34, 62, 12, new Color(0.91f, 0.87f, 0.75f, 1f),
            new Color(0.55f, 0.50f, 0.40f, 1f), 2f);
        crankGrip = new GameObject("接地电阻_摇柄握把").transform;
        crankGrip.SetParent(crankPivot, false);
        var gripSr = crankGrip.gameObject.AddComponent<SpriteRenderer>();
        gripSr.sprite = grip;
        gripSr.sortingOrder = IndicatorOrder + 3;
        Vector2 native = grip.bounds.size;
        crankGrip.localScale = new Vector3(0.18f / Mathf.Max(0.0001f, native.x), 0.34f / Mathf.Max(0.0001f, native.y), 1f);

        ApplyCrankPose();
    }

    void ApplyCrankPose()
    {
        if (crankRot == null || crankGrip == null) return;
        crankRot.localRotation = Quaternion.Euler(0f, 0f, crankAngle - 90f);
        float rad = crankAngle * Mathf.Deg2Rad;
        var dir = new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f);
        crankGrip.localPosition = dir * 0.60f;
        crankGrip.localRotation = Quaternion.identity;
    }

    // ---------------------------------------------------------------- 状态板

    void BuildStatusPanel()
    {
        var bg = SpriteFactory.Rounded(270, 130, 24, PanelBg, PanelLine, 2f);
        NewSprite("接地电阻_状态板", transform, bg, Color.white, 7,
            new Vector2(2.7f, 1.3f), new Vector3(-0.10f, -2.10f, 0f), -0.05f);

        stepText = NewText("接地电阻_提示", new Vector3(-0.10f, -1.75f, -0.06f), 40, 0.032f,
            UITheme.Text, 8);
        liveText = NewText("接地电阻_读数", new Vector3(-0.10f, -2.27f, -0.06f), 48, 0.038f,
            UITheme.AccentLight, 8);
    }

    // ---------------------------------------------------------------- 测试线

    void BuildLeads()
    {
        var template = GameObject.Find("漏保测试线_红_接线夹");
        Sprite clipSprite = null;
        if (template != null)
        {
            var tsr = template.GetComponent<SpriteRenderer>();
            if (tsr != null) clipSprite = tsr.sprite;
        }
        if (clipSprite == null)
        {
            var fallback = SpriteFactory.Circle(48, Color.white);
            clipSprite = fallback;
        }

        Vector3[] home =
        {
            new Vector3(-1.95f, -1.15f, 0f),
            new Vector3(-1.95f, -1.80f, 0f),
            new Vector3(-1.95f, -2.45f, 0f),
        };

        for (int i = 0; i < 3; i++)
        {
            // 固定在表体端子上的线夹
            NewSprite("接地电阻_端子夹" + clipTerm[i], transform, clipSprite, clipColor[i], ClipOrder - 1,
                new Vector2(0.46f, 0.46f), terminalLocal[i] + new Vector3(0f, 0.05f, -0.02f));

            // 可拖动线夹
            var go = new GameObject("接地电阻_线夹" + clipTerm[i]);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = home[i];
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = clipSprite;
            sr.color = clipColor[i];
            sr.sortingOrder = ClipOrder;
            float world = 0.58f;
            float scale = world / Mathf.Max(0.0001f, Mathf.Max(clipSprite.bounds.size.x, clipSprite.bounds.size.y));
            go.transform.localScale = Vector3.one * scale;

            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = clipSprite.bounds.extents.x;

            var drag = go.AddComponent<ProbeDrag2D>();
            drag.dragSortingOrder = 40;
            drag.edgePadding = 0.05f;
            clips[i] = drag;

            // 导线：端子 → 线夹
            var wireGo = new GameObject("接地电阻_导线" + clipTerm[i]);
            wireGo.SetActive(false);
            wireGo.transform.SetParent(transform, false);
            var lead = wireGo.AddComponent<LeakTesterLead>();
            lead.thickness = 0.055f;
            lead.segments = 36;
            lead.startSag = 0.22f;
            lead.endSag = 0.18f;
            lead.startSideways = -1.15f;   // 先从端子向左铺过表体顶边，再垂到左侧桌面，避开大刻度盘
            lead.sortingOrder = WireOrder;
            lead.color = clipColor[i];

            var anchor = new GameObject("出线孔");
            anchor.transform.SetParent(transform, false);
            anchor.transform.localPosition = terminalLocal[i] + new Vector3(0f, 0.07f, 0f);
            lead.fixedEnd = anchor.transform;
            lead.movableEnd = go.transform;
            wireGo.SetActive(true);

            var lr = wireGo.GetComponent<LineRenderer>();
            if (lr != null)
            {
                lr.startWidth = lr.endWidth = 0.055f;
                lr.startColor = lr.endColor = clipColor[i];
                lr.sortingOrder = WireOrder;
            }
        }
    }

    // ---------------------------------------------------------------- 每帧

    void Update()
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) return;

        UpdateCrankSpin();
        HandlePointer();
        UpdateConnections();
        UpdateNeedle();
        UpdateStatusText();
    }

    void LateUpdate()
    {
        // 线夹靠近测点就吸附，避免"看起来夹住了其实没接上"
        if (clips == null) return;
        for (int i = 0; i < clips.Length; i++)
        {
            if (clips[i] == null) continue;
            int jack = clipJack[i];
            if (jack >= 0)
            {
                Vector3 world = transform.TransformPoint(jackLocal[jack]);
                clips[i].transform.position = new Vector3(world.x, world.y, clips[i].transform.position.z);
            }
        }
    }

    void UpdateCrankSpin()
    {
        bool want = crankOn && !InteractionLock.Locked;
        float target = want ? targetRpm * 6f : 0f;
        float span = Mathf.Max(0.05f, want ? spinUpSeconds : spinDownSeconds);
        angularSpeed = Mathf.MoveTowards(angularSpeed, target, targetRpm * 6f / span * Time.deltaTime);
        crankAngle = Mathf.Repeat(crankAngle - angularSpeed * Time.deltaTime, 360f); // 顺时针
        ApplyCrankPose();
    }

    void HandlePointer()
    {
        bool blocked = InteractionLock.Locked || IsPointerOverUI();
        Vector3 world = ScreenToWorld(PointerCompat.Screen);

        if (PointerCompat.PressedThisFrame && !blocked && !IsPointerOnClip(world))
        {
            if (HitCrank(world))
            {
                crankOn = !crankOn;
                if (crankOn)
                {
                    if (!zeroChecked)
                    {
                        ReportMistake();
                        Tip("先检查检流计零位", "摇表前先点击表盘确认指针指零", UITheme.Warn);
                    }
                    else if (!Wired)
                    {
                        ReportMistake();
                        Tip("还没接好线", "把三根测试线分别接到面板 A / B / C", UITheme.Warn);
                    }
                }
            }
            else if (Vector2.Distance(world, KnobWorld) <= 0.32f)
            {
                multiplierIndex = (multiplierIndex + 1) % multipliers.Length;
                if (gearText != null) gearText.text = "×" + CurrentMultiplier.ToString("0");
                if (knobMark != null) knobMark.localRotation = Quaternion.Euler(0f, 0f, KnobMarkAngle);
                if (multiplierIndex == targetMultiplierIndex)
                    Tip("倍率 ×" + CurrentMultiplier.ToString("0"), "④ 点一下摇柄开始摇表（120 r/min），再转动大刻度盘让检流计回零", UITheme.AccentLight, 4.2f);
            }
            else if (Vector2.Distance(world, DialWorld) <= dialRadius * 1.05f)
            {
                dialDragging = true;
                dialLastAngle = AngleOf(world, DialWorld);
                AnyInteracting = true;
            }
            else if (InMeterCard(world))
            {
                if (!zeroChecked)
                {
                    zeroChecked = true;
                    Tip("检流计已指零", "② 把红（E 接地极）、黑（P 电位极）、蓝（C 电流极）三根线夹分别接到面板 A / B / C",
                        UITheme.Good, 4.2f);
                }
                else
                {
                    Tip("指针在零位", "机械零位已确认，可以开始接线", UITheme.AccentLight, 2f);
                }
            }
        }

        if (dialDragging)
        {
            if (PointerCompat.Held)
            {
                float a = AngleOf(world, DialWorld);
                float delta = Mathf.DeltaAngle(dialLastAngle, a);
                dialLastAngle = a;
                dialValue = Mathf.Clamp(dialValue + delta / 300f * 10f, 0f, 10f);
                dialValue = Mathf.Round(dialValue / Mathf.Max(0.01f, dialStep)) * dialStep;
                if (dialPointerPivot != null)
                    dialPointerPivot.localRotation = Quaternion.Euler(0f, 0f, 315f + dialValue * 30f);
                AnyInteracting = true;
            }
        }

        bool released = PointerCompat.ReleasedThisFrame || PointerCompat.Canceled;
        if (released)
        {
            dialDragging = false;
            AnyInteracting = false;
        }
    }

    bool dialDragging;
    float dialLastAngle;

    Vector3 DialWorld => transform.TransformPoint(dialLocal);
    Vector3 KnobWorld => transform.TransformPoint(knobLocal);

    void UpdateConnections()
    {
        jackTerm[0] = jackTerm[1] = jackTerm[2] = Term.None;
        for (int i = 0; i < 3; i++) clipJack[i] = -1;

        // 每根线夹找最近的测点
        var bestJack = new int[3] { -1, -1, -1 };
        var bestDist = new float[3] { 9f, 9f, 9f };
        for (int i = 0; i < 3; i++)
        {
            if (clips[i] == null) continue;
            Vector2 p = clips[i].transform.position;
            for (int j = 0; j < 3; j++)
            {
                float d = Vector2.Distance(p, transform.TransformPoint(jackLocal[j]));
                if (d <= 0.40f && d < bestDist[i]) { bestDist[i] = d; bestJack[i] = j; }
            }
        }

        // 同一测点被多根线夹压住时，最近的一根占位
        for (int j = 0; j < 3; j++)
        {
            int win = -1;
            float winD = 9f;
            for (int i = 0; i < 3; i++)
            {
                if (bestJack[i] != j || bestDist[i] >= winD) continue;
                winD = bestDist[i];
                win = i;
            }
            if (win >= 0)
            {
                clipJack[win] = j;
                jackTerm[j] = clipTerm[win];
            }
        }

        for (int j = 0; j < 3; j++)
            if (jackMarks[j] != null) jackMarks[j].SetActive(jackTerm[j] == Term.None);

        if (!Wired && jackTerm[0] != Term.None && jackTerm[1] != Term.None && jackTerm[2] != Term.None)
        {
            int hash = (int)jackTerm[0] * 100 + (int)jackTerm[1] * 10 + (int)jackTerm[2];
            if (hash != lastWrongHash && Time.unscaledTime > hintCooldown)
            {
                lastWrongHash = hash;
                hintCooldown = Time.unscaledTime + 5f;
                ReportMistake();
                Tip("接线不正确", "红线（E 接地极）→ A；黑线（P 电位极）→ B；蓝线（C 电流极）→ C", UITheme.Bad, 4f);
            }
        }
        else if (Wired && !wiredHinted)
        {
            wiredHinted = true;
            Tip("接线正确", "③ 点击倍率旋钮，转到 ×100（测未知接地电阻从最大倍率开始）", UITheme.AccentLight, 4.2f);
        }

        if (!Wired)
        {
            wiredHinted = false;
            done = false;
            balanceTimer = 0f;
        }
    }

    bool wiredHinted, gearHinted;

    bool Wired => jackTerm[0] == requiredJackTerm[0] && jackTerm[1] == requiredJackTerm[1] && jackTerm[2] == requiredJackTerm[2];

    bool IsPointerOnClip(Vector3 world)
    {
        var hits = Physics2D.OverlapPointAll(world);
        for (int i = 0; i < hits.Length; i++)
            if (hits[i] != null && hits[i].GetComponent<ProbeDrag2D>() != null) return true;
        return false;
    }

    void UpdateNeedle()
    {
        float measured = dialValue * CurrentMultiplier;
        float target;
        bool measuring = zeroChecked && Wired && Rpm >= 90f;

        if (!zeroChecked)
        {
            target = mechOffset;
        }
        else if (!Wired || Rpm < 8f)
        {
            target = 0f;
        }
        else
        {
            float delta = (measured - targetResistance) / Mathf.Max(1f, targetResistance);
            target = Mathf.Clamp(delta / 0.12f, -1f, 1f) * 34f;
        }

        needleZ = Mathf.MoveTowards(needleZ, -target, 150f * Time.deltaTime);
        if (needlePivot != null) needlePivot.localRotation = Quaternion.Euler(0f, 0f, needleZ);

        if (!done && measuring && Mathf.Abs(measured - targetResistance) <= targetResistance * 0.006f)
        {
            balanceTimer += Time.deltaTime;
            if (balanceTimer >= 0.9f)
            {
                done = true;
                finalDial = dialValue;
                finalMult = CurrentMultiplier;
                Tip("测量完成", "读数 " + finalDial.ToString("0.0") + " × " + finalMult.ToString("0") +
                                " = " + (finalDial * finalMult).ToString("0") + " Ω；静电接地要求 ≤100Ω，判为不合格",
                    UITheme.Bad, 6f);
            }
        }
        else if (!done)
        {
            balanceTimer = 0f;
        }

        // 倍率偏小，摇再久也回不了零：提示一次
        if (!done && crankOn && zeroChecked && Wired && multiplierIndex != targetMultiplierIndex
            && Rpm > 60f && dialValue > 9.9f && !gearHinted)
        {
            gearHinted = true;
            ReportMistake();
            Tip("倍率偏小", "×1 / ×10 量程回不了零，把倍率旋钮转到 ×100 再摇", UITheme.Warn, 4f);
        }
        if (multiplierIndex == targetMultiplierIndex) gearHinted = false;
    }

    void UpdateStatusText()
    {
        if (stepText == null || liveText == null) return;

        if (done)
        {
            stepText.color = UITheme.Bad;
            stepText.text = "静电接地 ≤100Ω · 判定不合格";
            liveText.color = UITheme.Bad;
            liveText.text = "读数 " + finalDial.ToString("0.0") + " × " + finalMult.ToString("0") +
                            " = " + (finalDial * finalMult).ToString("0") + " Ω";
            return;
        }

        stepText.color = UITheme.Text;
        liveText.color = UITheme.AccentLight;

        if (!zeroChecked)
            stepText.text = "① 点击检流计表盘，确认指针指零";
        else if (!Wired)
            stepText.text = "② 三根测试线接到面板 A / B / C";
        else if (multiplierIndex != targetMultiplierIndex)
            stepText.text = "③ 点击倍率旋钮，转到 ×100";
        else if (!crankOn)
            stepText.text = "④ 点一下摇柄开始摇表（120 r/min）";
        else
            stepText.text = "⑤ 转动大刻度盘，让检流计指针回零";

        liveText.text = "×" + CurrentMultiplier.ToString("0") + "　" + Rpm.ToString("0") + " r/min　" +
                        "刻度 " + dialValue.ToString("0.0");
    }

    void Tip(string title, string text, Color color, float seconds = 3.2f)
    {
        if (toast != null) toast.Show(title, text, color, seconds);
    }

    /// <summary>记一次操作失误（关卡结算用）</summary>
    void ReportMistake()
    {
        MistakeCount++;
    }

    // ---------------------------------------------------------------- 命中

    bool HitCrank(Vector3 world)
    {
        if (crankPivot == null) return false;
        if (Vector2.Distance(world, transform.TransformPoint(crankHubLocal)) <= 0.38f) return true;
        if (crankGrip != null &&
            Vector2.Distance(world, transform.TransformPoint(crankPivot.localPosition + crankGrip.localPosition)) <= 0.32f)
            return true;
        return false;
    }

    bool InMeterCard(Vector3 world)
    {
        Vector3 local = transform.InverseTransformPoint(world);
        float minX = BodyPoint(337f, 0f).x, maxX = BodyPoint(462f, 0f).x;
        float minY = BodyPoint(0f, 300f).y, maxY = BodyPoint(0f, 188f).y;
        return local.x >= minX && local.x <= maxX && local.y >= minY && local.y <= maxY;
    }

    Vector3 ScreenToWorld(Vector2 screen)
    {
        var p = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 10f));
        p.z = transform.position.z;
        return p;
    }

    float AngleOf(Vector3 world, Vector3 center)
    {
        Vector2 d = world - center;
        return Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
    }

    static bool IsPointerOverUI()
    {
        return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }

    // ---------------------------------------------------------------- 对外

    /// <summary>场景平移前查询：指针是否压在本仪表的可交互部位</summary>
    public static bool IsPointerOverInteractive(Camera camera, Vector2 screen)
    {
        for (int i = 0; i < all.Count; i++)
        {
            var s = all[i];
            if (s == null || s.cam == null) continue;
            Vector3 w = s.ScreenToWorld(screen);
            if (Vector2.Distance(w, s.DialWorld) <= s.dialRadius * 1.05f) return true;
            if (Vector2.Distance(w, s.KnobWorld) <= 0.34f) return true;
            if (s.HitCrank(w)) return true;
            if (s.InMeterCard(w)) return true;
            if (s.clips != null)
                for (int j = 0; j < s.clips.Length; j++)
                    if (s.clips[j] != null && Vector2.Distance(w, s.clips[j].transform.position) <= 0.40f) return true;
        }
        return false;
    }

    /// <summary>场景重置面板调用：所有状态、刻度、倍率、测试线回到开场</summary>
    public void ResetFlow()
    {
        zeroChecked = false;
        done = false;
        crankOn = false;
        wiredHinted = false;
        gearHinted = false;
        dialDragging = false;
        AnyInteracting = false;
        balanceTimer = 0f;
        hintCooldown = 0f;
        lastWrongHash = 0;
        angularSpeed = 0f;
        crankAngle = 62f;
        dialValue = 0f;
        finalDial = 0f;
        finalMult = 0f;
        multiplierIndex = 0;
        MistakeCount = 0;
        jackTerm[0] = jackTerm[1] = jackTerm[2] = Term.None;
        for (int i = 0; i < clipJack.Length; i++) clipJack[i] = -1;
        needleZ = mechOffset;

        if (dialPointerPivot != null) dialPointerPivot.localRotation = Quaternion.Euler(0f, 0f, 315f);
        if (needlePivot != null) needlePivot.localRotation = Quaternion.Euler(0f, 0f, mechOffset);
        if (knobMark != null) knobMark.localRotation = Quaternion.Euler(0f, 0f, KnobMarkAngle);
        if (gearText != null) gearText.text = "×" + CurrentMultiplier.ToString("0");
        ApplyCrankPose();

        for (int i = 0; i < clips.Length; i++)
        {
            if (clips[i] != null) clips[i].ResetToHome();
            if (jackMarks[i] != null) jackMarks[i].SetActive(true);
        }

        if (level != null) level.ResetLevel();

        Tip("接地电阻测试仪已重置", "指针、刻度盘、倍率、接线全部回到开场状态", UITheme.AccentLight, 3.2f);
    }
}
