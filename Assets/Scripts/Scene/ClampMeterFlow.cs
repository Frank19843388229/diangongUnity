using System.Collections.Generic;
using ClimbPole;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

/// <summary>
/// 钳形电流表 · 测导线电流（电工仪表测量 Scene2 的第 7 个子关）。
/// 器材用的是 Assets/Art/Reference/工具与仪表/钳形电流表.png（UNI-T UT203 抠图照片），
/// 在 AgentScripts/clamp_cut.py 里按可动部件切成四张零件图放进 Resources/Scene2：
///   clamp_body    表体（固定钳口 + 表壳 + 印刷刻度，窗口镂空、LCD 数字擦净）
///   clamp_jaw     活动钳口（绕右侧转轴转动开合）
///   clamp_trigger 钳口扳机（左侧红色拨杆）
///   clamp_knob    旋钮（带指示条，绕圆心转动切档）
/// 操作流程：旋钮切到 40A 电流档 → 点击扳机张开钳口 → 拖动钳形表让钳口套住被测导线
/// → 再点扳机合上钳口 → 读数 6.80 A。
/// 教学要点：被测回路只有一根导线，钳口要套住这根导线并完全闭合后才读数；
/// 量程按被测电流选（400A 档分辨率低误差大）。
/// 陈列_C7、卡片、标题与关卡站位全部在场景加载时运行时搭建，不需要改 Scene2.unity。
/// </summary>
[DisallowMultipleComponent]
public class ClampMeterFlow : MonoBehaviour
{
    // ---------------------------------------------------------------- 站位（LevelModeController 也会引用）
    public const int LevelIndex = 6;
    public const float ColumnX = 26.1f;
    public const float MeterHomeX = 24.2f;
    public const float MeterHomeY = -0.20f;
    public const float PanelHomeX = 30.2f;
    public const float PanelHomeY = -0.15f;
    public const float FocusX = 27.2f;
    public const float FocusY = -0.25f;
    public const float Ortho = 4.50f;
    public const float MeterScale = 0.62f;

    // ---------------------------------------------------------------- 钳形表贴图几何（原图 271×742，100 像素/单位）
    // 本地坐标 = ((px - 135.5) / 100, (371 - py) / 100)，表根节点缩放 MeterScale
    const float PxPerUnit = 100f;
    static readonly Vector3 RingLocal = new Vector3(0.135f, 2.44f, 0f);        // 钳口窗口中心 (149,127)
    const float WindowHalfWLocal = 0.50f;                                      // 窗口半宽 50px
    const float WindowHalfHLocal = 0.745f;                                     // 窗口半高 74.5px
    const float OpenAngle = 34f;                                               // 钳口张开角度（绕转轴 z 旋转 -OpenAngle）
    static readonly Vector3 HingeLocal = new Vector3(1.045f, 1.39f, 0f);       // 钳口转轴 (240,232)
    static readonly Vector3 JawSpriteLocal = new Vector3(0.33f, 0.06f, 0f);    // 钳口贴图画布中心（345×760，pad 4,15）
    static readonly Vector3 DialLocal = new Vector3(0.515f, 0.26f, 0f);        // 旋钮圆心 (187,345)
    static readonly Vector3 TriggerPivotLocal = new Vector3(-0.835f, 1.21f, 0f); // 扳机转轴 (52,250)
    static readonly Vector2 TriggerHitA = new Vector2(-0.85f, 1.00f);          // 扳机拨杆命中线段
    static readonly Vector2 TriggerHitB = new Vector2(-1.08f, 0.05f);
    static readonly Vector3 TriggerMidLocal = new Vector3(-1.00f, 0.55f, 0f);
    static readonly Vector3 LcdLocal = new Vector3(0.165f, -1.33f, 0f);        // LCD 数字中心 (152,504)
    static readonly Vector3 LcdUnitLocal = new Vector3(0.615f, -1.10f, 0f);    // LCD 单位角标 (197,481)

    // 档位：与表盘印刷的白色档位点一致（角度为档位点相对旋钮圆心的方向，0°=右，逆时针为正）
    static readonly string[] GearNames = { "OFF", "V~", "Ω", "通断", "Hz", "40A", "400A" };
    static readonly string[] GearTitles =
    {
        "OFF（关机）", "V~ 交流电压档", "Ω 电阻档", "通断 / 二极管档", "Hz% 频率档", "40A 交流电流档", "400A 交流电流档"
    };
    static readonly float[] GearAngles = { 245f, 224f, 203f, 178f, 160f, 138f, 116f };
    const float PointerAngle = 158f;           // 照片里旋钮指示端（带小圆头的一端）的朝向
    const int TargetGear = 5;                  // 40A 交流电流档
    const float LoadCurrent = 6.8f;            // 被测单相负载电流（A）

    // 被测回路面板（460×540，100 像素/单位；面板中心为原点）：只有一根被测导线，位于面板中线
    const float WireLocalY = 0f;
    const float WireXMin = -1.22f, WireXMax = 1.22f;
    static readonly Color WireColor = new Color(0.84f, 0.24f, 0.20f, 1f);

    // 表身拖动范围（世界坐标）
    const float DragMinX = 23.0f, DragMaxX = 31.4f, DragMinY = -2.10f, DragMaxY = 1.70f;

    // 渲染层级
    const int OrderShadow = -1, OrderBody = 4, OrderJaw = 5, OrderKnob = 6, OrderTrigger = 6,
              OrderLcdText = 8, OrderLabel = 8, OrderHint = 9;

    static readonly Color TitleInk = new Color(0.14f, 0.2f, 0.28f, 1f);
    static readonly Color WireLabelInk = new Color(0.13f, 0.19f, 0.26f, 1f);
    static readonly Color LcdInk = new Color(0.09f, 0.16f, 0.11f, 1f);

    static readonly List<ClampMeterFlow> all = new List<ClampMeterFlow>();

    /// <summary>正在拖动表身时，相机平移让路</summary>
    public static bool AnyInteracting { get; private set; }

    // ---------------------------------------------------------------- 运行时引用
    Camera cam;
    SceneToast toast;
    SceneStepCard stepCard;
    Transform panelRoot;
    Transform jawPivot, triggerPivot, knobT;
    SpriteRenderer triggerSr, hintRing;
    SpriteRenderer wireSr;
    float wireWorldY;
    float wireWorldXMin, wireWorldXMax;
    TextMesh lcdText, lcdUnit;

    // ---------------------------------------------------------------- 状态
    int gearIndex;
    float knobAngle, knobTargetAngle;
    bool jawOpen;
    float jawT;                 // 0 = 钳口闭合，1 = 完全张开
    bool dragging;
    Vector3 dragOffset;
    bool wireInJaw;             // 钳口窗口正罩住被测导线（张开时用于预览 / 闭合时就是被钳住）
    bool wireClamped;           // 钳口完全闭合时是否钳住了被测导线
    float readingStable;
    bool completed;
    string lcdShown, lcdUnitShown;
    readonly HashSet<string> hintsShown = new HashSet<string>();
    bool ready;

    // ================================================================ 场景搭建（静态入口）

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void HookSceneLoaded()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        EnsureStation();
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsureStation();
    }

    /// <summary>Scene2 加载后补齐第 7 列（陈列_C7、钳形电流表、被测导线回路）；已搭建过直接返回</summary>
    public static void EnsureStation()
    {
        if (SceneManager.GetActiveScene().name != "Scene2") return;
        var board = GameObject.Find("陈列底板");
        if (board == null) return;
        if (board.transform.Find("陈列_C7") != null) return;
        BuildStation(board.transform);
    }

    static void BuildStation(Transform board)
    {
        Color accent = new Color(0.76f, 0.35f, 0.08f, 1f);

        var col = new GameObject("陈列_C7").transform;
        col.SetParent(board, false);
        col.localPosition = Vector3.zero;

        // 卡片 / 卡片阴影：与其它列同规格（500×400、100 像素/单位）；菜单里上下叠放，进关后由 LevelModeController 排成左右两列
        var cardSprite = SpriteFactory.Rounded(500, 400, 30, new Color(0.985f, 0.99f, 1f, 0.97f),
            new Color(0.84f, 0.87f, 0.90f, 1f), 2.5f);
        var shadowSprite = SpriteFactory.Rounded(540, 410, 34, new Color(0.08f, 0.16f, 0.25f, 0.10f));
        NewCard(col, "卡片阴影_C7_上", shadowSprite, new Vector3(ColumnX - 0.05f, 2.12f, 0f), -5);
        NewCard(col, "陈列卡_C7_上", cardSprite, new Vector3(ColumnX, 2.25f, 0f), -4);
        NewCard(col, "卡片阴影_C7_下", shadowSprite, new Vector3(ColumnX - 0.05f, -2.68f, 0f), -5);
        NewCard(col, "陈列卡_C7_下", cardSprite, new Vector3(ColumnX, -2.55f, 0f), -4);

        // 展站色条 / 序号
        var strip = NewCard(col, "展站色条_7", SpriteFactory.Rect(8, 8, Color.white), new Vector3(ColumnX, 4.13f, 0.06f), -2);
        strip.color = accent;
        strip.transform.localScale = new Vector3(4.34f, 0.045f, 1f);

        var badge = NewCard(col, "展站序号_7", SpriteFactory.Circle(128, Color.white), new Vector3(ColumnX - 2.3f, 3.83f, 0.08f), -1);
        badge.color = accent;
        badge.transform.localScale = new Vector3(0.42f, 0.42f, 1f);
        NewText(col, "展站序号文字_7", "7", new Vector3(ColumnX - 2.3f, 3.83f, 0.09f), 46, 0.068f, Color.white, 1);

        // 左右两张卡片上方的标题（进关后 LevelModeController 会把它们挪到各自卡片正上方）
        NewText(col, "标题_钳形电流表", "钳形电流表", new Vector3(ColumnX, 2.88f, 0f), 48, 0.09f, TitleInk, 5);
        NewText(col, "标题_被测导线", "被测导线", new Vector3(ColumnX, 2.88f, 0f), 48, 0.09f, TitleInk, 5);

        // 被测导线回路（先建，钳形表 Awake 里要按名字找它挂导线）
        var panelGo = new GameObject("被测导线回路");
        panelGo.transform.position = new Vector3(PanelHomeX, PanelHomeY, 0f);

        // 钳形电流表本体：组件 Awake 里搭好表体 / 钳口 / 旋钮 / 扳机 / 读数屏与右侧回路
        var meterGo = new GameObject("钳形电流表_测导线电流");
        meterGo.transform.position = new Vector3(MeterHomeX, MeterHomeY, 0f);
        meterGo.transform.localScale = Vector3.one * MeterScale;
        meterGo.AddComponent<ClampMeterFlow>();
    }

    static SpriteRenderer NewCard(Transform parent, string name, Sprite sprite, Vector3 pos, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = order;
        return sr;
    }

    static TextMesh NewText(Transform parent, string name, string text, Vector3 localPos, int fontSize,
        float charSize, Color color, int order, TextAnchor anchor = TextAnchor.MiddleCenter)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        var tm = go.AddComponent<TextMesh>();
        tm.font = UITheme.Font;
        tm.fontSize = fontSize;
        tm.characterSize = charSize;
        tm.anchor = anchor;
        tm.alignment = anchor == TextAnchor.MiddleLeft ? TextAlignment.Left
            : anchor == TextAnchor.MiddleRight ? TextAlignment.Right : TextAlignment.Center;
        tm.fontStyle = FontStyle.Bold;
        tm.text = text;
        tm.color = color;
        var mr = go.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            if (UITheme.Font != null) mr.sharedMaterial = UITheme.Font.material;
            mr.sortingOrder = order;
        }
        return tm;
    }

    static Sprite LoadSprite(string name, System.Func<Sprite> fallback)
    {
        var sp = Resources.Load<Sprite>("Scene2/" + name);
        return sp != null ? sp : fallback();
    }

    // ================================================================ 生命周期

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
        BuildMeter();
        BuildPanel();
        BuildUi();
        ResetFlow(false);
        ready = true;
    }

    void BuildUi()
    {
        Transform uiRoot = panelRoot != null ? panelRoot : transform;
        var ui = new GameObject("钳形表UI").transform;
        ui.SetParent(uiRoot, false);
        toast = SceneToast.Create(ui, 300);
        stepCard = SceneStepCard.Create(ui, 311, LevelIndex);
    }

    // ---------------------------------------------------------------- 表体零件

    void BuildMeter()
    {
        // 阴影
        var shGo = new GameObject("钳形表_阴影");
        shGo.transform.SetParent(transform, false);
        shGo.transform.localPosition = new Vector3(0f, -3.55f, 0f);
        shGo.transform.localScale = new Vector3(0.54f, 0.95f, 1f);
        var shadowSr = shGo.AddComponent<SpriteRenderer>();
        shadowSr.sprite = LoadSprite("clamp_shadow", () => SpriteFactory.Ellipse(420, 110, new Color(0.07f, 0.11f, 0.17f, 0.4f)));
        shadowSr.sortingOrder = OrderShadow;

        // 表体（含固定钳口，照片原图 271×742）
        var bodyGo = new GameObject("钳形表_表体");
        bodyGo.transform.SetParent(transform, false);
        var bodySr = bodyGo.AddComponent<SpriteRenderer>();
        bodySr.sprite = LoadSprite("clamp_body", () => SpriteFactory.Rounded(271, 742, 40, new Color(0.17f, 0.19f, 0.22f, 1f)));
        bodySr.sortingOrder = OrderBody;

        // 活动钳口：绕右侧转轴 (240,232) 转动，顺时针张开
        jawPivot = new GameObject("钳形表_钳口转轴").transform;
        jawPivot.SetParent(transform, false);
        jawPivot.localPosition = HingeLocal;

        var jawGo = new GameObject("钳形表_活动钳口");
        jawGo.transform.SetParent(jawPivot, false);
        jawGo.transform.localPosition = JawSpriteLocal - HingeLocal;
        var jawSr = jawGo.AddComponent<SpriteRenderer>();
        jawSr.sprite = LoadSprite("clamp_jaw", () => SpriteFactory.Ring(300, 46, new Color(0.8f, 0.24f, 0.17f, 1f)));
        jawSr.sortingOrder = OrderJaw;

        // 旋钮：带指示条的照片零件，绕圆心转动
        var knobGo = new GameObject("钳形表_旋钮");
        knobGo.transform.SetParent(transform, false);
        knobGo.transform.localPosition = DialLocal;
        knobT = knobGo.transform;
        var knobSr = knobGo.AddComponent<SpriteRenderer>();
        knobSr.sprite = LoadSprite("clamp_knob", () => SpriteFactory.Circle(124, new Color(0.2f, 0.22f, 0.25f, 1f)));
        knobSr.sortingOrder = OrderKnob;

        // 扳机：左侧红色拨杆，按下时绕上端转轴向内收
        triggerPivot = new GameObject("钳形表_扳机转轴").transform;
        triggerPivot.SetParent(transform, false);
        triggerPivot.localPosition = TriggerPivotLocal;
        var trigGo = new GameObject("钳形表_扳机");
        trigGo.transform.SetParent(triggerPivot, false);
        trigGo.transform.localPosition = -TriggerPivotLocal;
        triggerSr = trigGo.AddComponent<SpriteRenderer>();
        triggerSr.sprite = LoadSprite("clamp_trigger", () => SpriteFactory.Rounded(140, 300, 24, new Color(0.8f, 0.24f, 0.18f, 1f)));
        triggerSr.sortingOrder = OrderTrigger;

        // 液晶读数（照片里的原数字已在表体贴图上擦净，这里叠动态数字与单位）
        lcdText = NewText(transform, "钳形表_读数", "", LcdLocal + new Vector3(0f, 0.10f, 0f), 64, 0.057f, LcdInk, OrderLcdText);
        lcdUnit = NewText(transform, "钳形表_单位", "", LcdUnitLocal, 30, 0.06f, LcdInk, OrderLcdText);

        // 当前步骤的脉动提示圈
        var hintGo = new GameObject("钳形表_操作提示圈");
        hintGo.transform.SetParent(transform, false);
        hintRing = hintGo.AddComponent<SpriteRenderer>();
        hintRing.sprite = SpriteFactory.Ring(128, 9, new Color(1f, 0.72f, 0.25f, 1f));
        hintRing.sortingOrder = OrderHint;
        hintRing.enabled = false;

        ApplyJawPose();
        ApplyKnobPose();
    }

    // ---------------------------------------------------------------- 被测回路面板

    void BuildPanel()
    {
        var found = GameObject.Find("被测导线回路");
        if (found != null) panelRoot = found.transform;
        if (panelRoot == null)
        {
            panelRoot = new GameObject("被测导线回路").transform;
            panelRoot.position = new Vector3(PanelHomeX, PanelHomeY, 0f);
        }

        // 面板底图（断路器 QF + 负载 + 说明）
        var bgGo = new GameObject("被测回路_面板");
        bgGo.transform.SetParent(panelRoot, false);
        var bgSr = bgGo.AddComponent<SpriteRenderer>();
        bgSr.sprite = LoadSprite("clamp_load", () => SpriteFactory.Rounded(460, 540, 28, new Color(0.96f, 0.98f, 1f, 1f)));
        bgSr.sortingOrder = 0;

        // 唯一一根被测导线（红色，位于面板中线）
        var wGo = new GameObject("被测导线");
        wGo.transform.SetParent(panelRoot, false);
        wGo.transform.localPosition = new Vector3(0f, WireLocalY, 0f);
        wireSr = wGo.AddComponent<SpriteRenderer>();
        wireSr.sprite = SpriteFactory.Rounded(244, 16, 8, WireColor, new Color(0.14f, 0.17f, 0.21f, 1f), 2f);
        wireSr.sortingOrder = 1;

        NewText(panelRoot, "导线标注", "被测导线",
            new Vector3(-0.86f, WireLocalY + 0.24f, 0f), 24, 0.105f, WireLabelInk, 2, TextAnchor.MiddleLeft);

        // 导线世界坐标（判定钳口是否套住导线用；面板被挪动后也仍然准确）
        wireWorldY = panelRoot.TransformPoint(new Vector3(0f, WireLocalY, 0f)).y;
        wireWorldXMin = panelRoot.TransformPoint(new Vector3(WireXMin, 0f, 0f)).x;
        wireWorldXMax = panelRoot.TransformPoint(new Vector3(WireXMax, 0f, 0f)).x;
    }

    // ================================================================ 每帧

    void Update()
    {
        if (!ready) return;
        if (cam == null) cam = Camera.main;
        if (cam == null) return;

        AnimateJaw();
        AnimateKnob();
        HandlePointer();
        RefreshWires();
        RefreshReading();
        UpdateStepCard();
        UpdateHintRing();
    }

    // ---------------------------------------------------------------- 输入

    void HandlePointer()
    {
        bool blocked = InteractionLock.Locked || IsPointerOverUI();
        Vector3 world = ScreenToWorld(PointerCompat.Screen);

        if (PointerCompat.PressedThisFrame && !blocked)
        {
            if (HitKnob(world))
            {
                CycleGear();
            }
            else if (HitTrigger(world))
            {
                ToggleJaw();
            }
            else if (HitMeter(world))
            {
                dragging = true;
                dragOffset = transform.position - world;
                dragOffset.z = 0f;
                AnyInteracting = true;
            }
        }

        if (dragging)
        {
            if (PointerCompat.Held)
            {
                Vector3 p = world + dragOffset;
                p.x = Mathf.Clamp(p.x, DragMinX, DragMaxX);
                p.y = Mathf.Clamp(p.y, DragMinY, DragMaxY);
                transform.position = new Vector3(p.x, p.y, transform.position.z);
                AnyInteracting = true;
            }
            else
            {
                dragging = false;
                AnyInteracting = false;
            }
        }
    }

    bool HitKnob(Vector3 world)
    {
        Vector3 local = transform.InverseTransformPoint(world);
        float dx = local.x - DialLocal.x, dy = local.y - DialLocal.y;
        return dx * dx + dy * dy <= 0.68f * 0.68f;
    }

    bool HitTrigger(Vector3 world)
    {
        Vector3 local = transform.InverseTransformPoint(world);
        Vector2 p = new Vector2(local.x, local.y);
        Vector2 ab = TriggerHitB - TriggerHitA;
        float t = Mathf.Clamp01(Vector2.Dot(p - TriggerHitA, ab) / ab.sqrMagnitude);
        return Vector2.Distance(p, TriggerHitA + ab * t) <= 0.42f;
    }

    bool HitMeter(Vector3 world)
    {
        Vector3 local = transform.InverseTransformPoint(world);
        return local.x >= -1.40f && local.x <= 1.45f && local.y >= -3.75f && local.y <= 3.85f;
    }

    void CycleGear()
    {
        int next = (gearIndex + 1) % GearNames.Length;
        // 始终顺时针转动（角度减小）；400A → OFF 绕右侧空档转回
        float delta = Mathf.DeltaAngle(GearAngles[gearIndex], GearAngles[next]);
        if (delta > 0f) delta -= 360f;
        knobTargetAngle += delta;
        gearIndex = next;

        if (gearIndex == TargetGear)
        {
            ShowHint("gear_ok", GearTitles[gearIndex] + " 已选定",
                jawOpen ? "点击扳机合上钳口，让钳口完全闭合后再读数" : "点击扳机张开钳口，把火线 L 或零线 N 套进钳口",
                UITheme.Good, 3.2f);
        }
        else if (gearIndex == 6)
        {
            ShowHint("gear_400", "400A 档量程偏大", "6.8A 用 400A 档分辨率只有 0.1A：点击旋钮换到 40A 档更准确", UITheme.Warn, 3.4f);
        }
        else if (gearIndex == 1 || gearIndex == 2 || gearIndex == 3 || gearIndex == 4)
        {
            ShowHint("gear_wrong_" + gearIndex, "当前是" + GearTitles[gearIndex], "钳口测的是导线电流：继续点击旋钮切到 40A 电流档", UITheme.Warn, 3.0f);
        }
    }

    void ToggleJaw()
    {
        jawOpen = !jawOpen;
        if (jawOpen)
        {
            // 重新张开钳口：清掉“钳口里没导线”的提示锁存，下次合上时还能再提示
            hintsShown.Remove("clamp_none");
            readingStable = 0f;
            if (gearIndex == 0)
                ShowHint("jaw_off", "钳口已张开", "旋钮还在 OFF 档：先点击旋钮切到 40A 电流档", UITheme.AccentLight, 3.0f);
            else if (gearIndex == TargetGear)
                ShowHint("jaw_open", "钳口已张开", "拖动钳形表，把张开的钳口套到被测导线上", UITheme.AccentLight, 3.2f);
        }
        else
        {
            readingStable = 0f;
        }
    }

    // ---------------------------------------------------------------- 动画

    void AnimateJaw()
    {
        float target = jawOpen ? 1f : 0f;
        if (!Mathf.Approximately(jawT, target))
        {
            jawT = Mathf.MoveTowards(jawT, target, Time.deltaTime * 5.5f);
            ApplyJawPose();
        }
        if (triggerPivot != null)
            triggerPivot.localRotation = Quaternion.Euler(0f, 0f, Mathf.SmoothStep(0f, 8f, jawT));
    }

    void ApplyJawPose()
    {
        if (jawPivot != null) jawPivot.localRotation = Quaternion.Euler(0f, 0f, -OpenAngle * jawT);
    }

    void AnimateKnob()
    {
        if (knobT == null) return;
        if (!Mathf.Approximately(knobAngle, knobTargetAngle))
        {
            knobAngle = Mathf.MoveTowards(knobAngle, knobTargetAngle, 900f * Time.deltaTime);
            ApplyKnobPose();
        }
    }

    void ApplyKnobPose()
    {
        if (knobT != null)
            knobT.localRotation = Quaternion.Euler(0f, 0f, knobAngle - PointerAngle);
    }

    // ---------------------------------------------------------------- 导线与读数

    void RefreshWires()
    {
        if (panelRoot == null) return;

        Vector3 ring = transform.TransformPoint(RingLocal);
        // 窗口半高换算到世界单位，再留 10% 余量：贴着钳口内壁不算套住
        float halfH = WindowHalfHLocal * transform.lossyScale.y * 0.90f;
        float marginX = WindowHalfWLocal * transform.lossyScale.x * 0.5f;

        wireInJaw = ring.x >= wireWorldXMin + marginX && ring.x <= wireWorldXMax - marginX
                    && Mathf.Abs(ring.y - wireWorldY) <= halfH;

        bool closed = jawT <= 0.04f;
        wireClamped = closed && wireInJaw;

        if (wireSr != null)
        {
            wireSr.color = wireInJaw ? Color.Lerp(WireColor, Color.white, 0.38f) : WireColor;
            wireSr.transform.localScale = new Vector3(1f, wireInJaw ? 1.4f : 1f, 1f);
        }
    }

    void RefreshReading()
    {
        bool closed = jawT <= 0.04f;
        string text = "";
        string unit = "";

        if (gearIndex == 0)
        {
            text = "";
            if (closed && wireClamped)
                ShowHint("off_on_wire", "旋钮在 OFF 档", "点击旋钮切到 40A 电流档后再读数", UITheme.Warn, 3.0f);
        }
        else if (gearIndex == 1)
        {
            text = "0.0"; unit = "V";
            readingStable = 0f;
            if (closed && wireClamped)
                ShowHint("volt_on_wire", "当前是交流电压档 V~", "钳口测量的是导线电流：点击旋钮切到 40A 电流档", UITheme.Warn, 3.4f);
        }
        else if (gearIndex == 2 || gearIndex == 3)
        {
            text = "OL"; unit = gearIndex == 2 ? "Ω" : "";
            readingStable = 0f;
            if (closed && wireClamped)
                ShowHint("ohm_on_wire", "当前是" + GearTitles[gearIndex], "钳口测量的是导线电流：点击旋钮切到 40A 电流档", UITheme.Warn, 3.4f);
        }
        else if (gearIndex == 4)
        {
            text = "0.0"; unit = "Hz";
            readingStable = 0f;
            if (closed && wireClamped)
                ShowHint("hz_on_wire", "当前是频率档 Hz%", "钳口测量的是导线电流：点击旋钮切到 40A 电流档", UITheme.Warn, 3.4f);
        }
        else if (!closed)
        {
            // 钳口张开时不读数
            text = "";
            readingStable = 0f;
        }
        else if (!wireClamped)
        {
            text = gearIndex == TargetGear ? "0.00" : "0.0"; unit = "A";
            readingStable = 0f;
            ShowHint("clamp_none", "钳口里没有导线", "点击扳机张开钳口，把被测导线套进钳口窗口中央", UITheme.Warn, 3.2f);
        }
        else
        {
            readingStable += Time.deltaTime;
            if (readingStable < 0.25f)
            {
                text = "";
            }
            else
            {
                unit = "A";
                if (gearIndex == 6)          // 400A 档：0.1A 分辨率，精度低
                {
                    text = LoadCurrent.ToString("0.0");
                    ShowHint("range_400", "400A 档量程偏大", "6.8A 用 400A 档读数误差大：点击旋钮换到 40A 档再测", UITheme.Warn, 3.4f);
                }
                else                         // 40A 档（本关目标量程）：0.01A 分辨率
                {
                    text = LoadCurrent.ToString("0.00");
                    if (!completed)
                    {
                        completed = true;
                        ShowHint("done", "测量完成 · " + LoadCurrent.ToString("0.00") + " A",
                            "钳口套住被测导线并完全闭合，40A 档读数 " + LoadCurrent.ToString("0.00") + " A，本关通过",
                            UITheme.Good, 5f);
                    }
                }
            }
        }

        SetLcd(text, unit);
    }

    void SetLcd(string text, string unit)
    {
        if (lcdShown != text)
        {
            lcdShown = text;
            if (lcdText != null) lcdText.text = text;
        }
        if (lcdUnitShown != unit)
        {
            lcdUnitShown = unit;
            if (lcdUnit != null) lcdUnit.text = unit;
        }
    }

    // ---------------------------------------------------------------- 步骤卡与提示圈

    void UpdateStepCard()
    {
        if (stepCard == null) return;
        const int total = 5;
        bool closed = jawT <= 0.04f;

        if (completed)
        {
            stepCard.Show(4, "5 / " + total, "测量完成 · " + LoadCurrent.ToString("0.00") + " A",
                "钳口套住被测导线并完全闭合，40A 档读数 " + LoadCurrent.ToString("0.00") + " A，本关通过", UITheme.Good, total);
        }
        else if (gearIndex != TargetGear)
        {
            stepCard.Show(0, "1 / " + total, "把旋钮切到 40A 电流档",
                "点击表盘旋钮切换档位：负载约 6.8A，选比它略大的 40A 量程", UITheme.Accent, total);
        }
        else if (jawOpen)
        {
            if (wireInJaw)
                stepCard.Show(3, "4 / " + total, "点击扳机，合上钳口", "钳口套住导线后松开扳机让钳口完全闭合，再读数", UITheme.Accent, total);
            else
                stepCard.Show(2, "3 / " + total, "拖动钳形表，让钳口套住被测导线", "把张开的钳口套到这根导线上，让导线落在钳口窗口中央", UITheme.Accent, total);
        }
        else if (!closed)
        {
            stepCard.Show(3, "4 / " + total, "正在读数…", "保持钳口闭合", UITheme.Accent, total);
        }
        else if (!wireClamped)
        {
            stepCard.Show(1, "2 / " + total, "钳口里没有导线", "点击扳机张开钳口，再把被测导线套进钳口窗口中央", UITheme.Warn, total);
        }
        else
        {
            stepCard.Show(3, "4 / " + total, "正在读数…", "保持钳口闭合", UITheme.Accent, total);
        }
    }

    void UpdateHintRing()
    {
        if (hintRing == null) return;

        Vector3 pos = Vector3.zero;
        float scale = 0f;
        if (!completed)
        {
            if (gearIndex != TargetGear)
            {
                pos = DialLocal; scale = 1.35f;                 // ① 点旋钮选档
            }
            else if (!jawOpen)
            {
                pos = TriggerMidLocal; scale = 1.35f;           // ② 点扳机张开钳口
            }
            else if (wireInJaw)
            {
                pos = TriggerMidLocal; scale = 1.35f;           // ④ 点扳机合上钳口
            }
            else
            {
                pos = RingLocal; scale = 1.95f;                 // ③ 把钳口套到导线上
            }
        }

        if (scale <= 0f)
        {
            if (hintRing.enabled) hintRing.enabled = false;
            return;
        }
        if (!hintRing.enabled) hintRing.enabled = true;
        hintRing.transform.localPosition = pos;
        hintRing.transform.localScale = Vector3.one * scale;
        float a = 0.50f + 0.32f * Mathf.Sin(Time.unscaledTime * 5.5f);
        hintRing.color = new Color(1f, 0.72f, 0.25f, Mathf.Clamp(a, 0.18f, 0.86f));
    }

    void ShowHint(string key, string title, string body, Color color, float seconds)
    {
        if (hintsShown.Contains(key)) return;
        hintsShown.Add(key);
        ShowToast(title, body, color, seconds);
    }

    void ShowToast(string title, string body, Color color, float seconds)
    {
        if (toast != null) toast.Show(title, body, color, seconds);
    }

    // ---------------------------------------------------------------- 复位

    /// <summary>重置本关：档位、钳口、表身位置、读数与提示全部回到开场（LevelModeController / SceneResetHub 调用）</summary>
    public void ResetFlow(bool announce = true)
    {
        gearIndex = 0;
        knobAngle = knobTargetAngle = GearAngles[0];
        jawOpen = false;
        jawT = 0f;
        dragging = false;
        AnyInteracting = false;
        wireInJaw = false;
        wireClamped = false;
        readingStable = 0f;
        completed = false;
        hintsShown.Clear();

        transform.position = new Vector3(MeterHomeX, MeterHomeY, 0f);
        if (panelRoot != null) panelRoot.position = new Vector3(PanelHomeX, PanelHomeY, 0f);

        ApplyJawPose();
        ApplyKnobPose();
        if (triggerPivot != null) triggerPivot.localRotation = Quaternion.identity;
        if (hintRing != null) hintRing.enabled = false;
        if (wireSr != null)
        {
            wireSr.color = WireColor;
            wireSr.transform.localScale = Vector3.one;
        }

        lcdShown = null;
        lcdUnitShown = null;
        SetLcd("", "");
        if (stepCard != null) stepCard.Reopen();

        if (announce)
            ShowToast("钳形电流表已重置", "档位、钳口、表身位置与读数全部回到开场状态", UITheme.AccentLight, 3.0f);
    }

    // ================================================================ 工具

    Vector3 ScreenToWorld(Vector2 screen)
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) return transform.position;
        var p = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 10f));
        p.z = transform.position.z;
        return p;
    }

    static bool IsPointerOverUI()
    {
        return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }

    /// <summary>场景平移前查询：指针是否压在钳形表的可交互部位（表身 / 旋钮 / 扳机）</summary>
    public static bool IsPointerOverInteractive(Camera camera, Vector2 screen)
    {
        for (int i = 0; i < all.Count; i++)
        {
            var s = all[i];
            if (s == null || !s.isActiveAndEnabled) continue;
            Vector3 w = s.ScreenToWorld(screen);
            if (s.HitKnob(w) || s.HitTrigger(w) || s.HitMeter(w)) return true;
        }
        return false;
    }
}
