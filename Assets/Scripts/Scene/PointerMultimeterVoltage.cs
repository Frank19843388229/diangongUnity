using ClimbPole;
using UnityEngine;

/// <summary>
/// 指针万用表电压测量：机械调零、Ω 档短接与欧姆调零完成后，旋转到对应电压档，
/// 再把红黑表笔拖到 AC / DC 电路图上。判定方式与数字万用表一致（两支笔尖都在同一张电路图内），
/// 指针按测到的电压顺时针偏转，表盘内部的读数条显示读数。
/// 交流与直流已拆成两个独立关卡，本组件靠 <see cref="target"/> 决定这一关只认哪一种电路。
/// </summary>
[DisallowMultipleComponent]
public class PointerMultimeterVoltage : MonoBehaviour
{
    /// <summary>本关要测的电路：Both 是老的一关测两个，AcOnly / DcOnly 是拆关后的单目标</summary>
    public enum MeasureTarget { Both, AcOnly, DcOnly }

    [Header("指针表")]
    public PointerMultimeterZero pointer;
    public PointerMultimeterDial dial;

    [Header("本关目标")]
    [Tooltip("Both = 一关要量 AC + DC（旧行为）；AcOnly / DcOnly = 拆关后一关只量一种")]
    public MeasureTarget target = MeasureTarget.Both;
    [Tooltip("步骤卡绑定的关卡号，进关时由 LevelModeController 改写")]
    public int levelForCard = 3;

    [Header("表笔（留空按名字自动找）")]
    public ProbeDrag2D redProbe;
    public ProbeDrag2D blackProbe;
    public string redProbeName = "红表笔_b";
    public string blackProbeName = "黑表笔_b";
    [Tooltip("笔尖在表笔贴图内的本地坐标（与数字万用表表笔一致）")]
    public Vector2 tipLocalPos = new Vector2(2.12f, 0f);
    [Tooltip("表笔平时的渲染层级：高于导线(5)与表体(0)")]
    public int probeSortingOrder = 10;

    [Header("电路图（留空按名字自动找）")]
    public SpriteRenderer acCircuit;
    public SpriteRenderer dcCircuit;

    [Header("读数")]
    public string acVoltText = "220.0 V";
    public string dcVoltText = "12.0 V";
    [Tooltip("量 AC 时指针从零位顺时针偏转的角度（250V 档 ≈ 220/250 满度）")]
    public float acDeflection = 76f;
    [Tooltip("量 DC 时指针从零位顺时针偏转的角度（50V 档 ≈ 12/50 满度）")]
    public float dcDeflection = 21f;

    [Header("接触点标记")]
    public float contactDotSize = 0.25f;

    /// <summary>AC / DC 电路电压是否已量到</summary>
    public bool AcMeasured { get; private set; }
    public bool DcMeasured { get; private set; }

    /// <summary>本关是否要量交流 / 直流（拆关后只有一个为 true）</summary>
    bool NeedAc { get { return target != MeasureTarget.DcOnly; } }
    bool NeedDc { get { return target != MeasureTarget.AcOnly; } }

    /// <summary>本关要求的电路是否都量到了</summary>
    bool Complete { get { return (!NeedAc || AcMeasured) && (!NeedDc || DcMeasured); } }

    /// <summary>提示文案里的电路称呼：拆关后只说本关那一种，别让玩家去找另一张图</summary>
    string CircuitPhrase
    {
        get
        {
            if (target == MeasureTarget.AcOnly) return "AC 交流回路";
            if (target == MeasureTarget.DcOnly) return "DC 直流回路";
            return "AC / DC 电路";
        }
    }

    /// <summary>
    /// 切换本关目标（LevelModeController 进关时调用）。
    /// 交流 / 直流两关共用这一个组件和同一张步骤卡，所以顺带把步骤卡换绑到本关。
    /// level 传负数表示只改目标、不动步骤卡的关卡绑定（自由练习 / 其它关卡里用）。
    /// </summary>
    public void SetTarget(MeasureTarget t, int level = -1)
    {
        target = t;
        if (level < 0) return;
        levelForCard = level;
        if (stepCard != null) stepCard.LevelIndex = level;
    }

    enum Reading { None, Ac, Dc }

    SceneToast toast;
    SceneStepCard stepCard;
    Reading reading = Reading.None;
    SpriteRenderer dotRed, dotBlack;
    static Sprite dotRedSprite, dotBlackSprite;
    bool hintNotZeroed;
    bool wrongGearHinted;
    bool completionToasted;
    bool wasZeroed;
    bool orderBlocked;
    bool recontactHinted;
    bool wrongCircuitHinted;
    float nextRefindAt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        Ensure();
    }

    /// <summary>给指针表挂上电压测量组件（重置面板启动时也调用，防止播放模式不重载域时漏挂）</summary>
    public static void Ensure()
    {
        var go = GameObject.Find("指针万用表_Sprite_0");
        if (go == null) return;
        PointerMultimeterZero.Ensure();
        PointerMultimeterDial.Ensure();
        if (go.GetComponent<PointerMultimeterVoltage>() == null)
            go.AddComponent<PointerMultimeterVoltage>();
    }

    void Start()
    {
        if (pointer == null) pointer = GetComponent<PointerMultimeterZero>();
        if (dial == null) dial = GetComponent<PointerMultimeterDial>();
        // 域重载关闭时，静态 Bootstrap 不一定再次执行；旧电压组件也必须能补挂新旋钮
        if (dial == null) dial = gameObject.AddComponent<PointerMultimeterDial>();
        FindCircuits();
        SetupProbe(redProbeName, ref redProbe);
        SetupProbe(blackProbeName, ref blackProbe);
        BuildDots();
        stepCard = SceneStepCard.Create(transform, 311, levelForCard);
    }

    void Update()
    {
        UpdateStepCard();
        // 自愈：引用在 Start 时若因器材被隐藏而没找到（acCircuit/dcCircuit/表笔为空），
        // 会造成“调零能过、但永远量不到读数”的死局，这里隔一秒补找一次
        if ((pointer == null || dial == null || redProbe == null || blackProbe == null || acCircuit == null || dcCircuit == null)
            && Time.unscaledTime >= nextRefindAt)
        {
            nextRefindAt = Time.unscaledTime + 1f;
            if (pointer == null) pointer = GetComponent<PointerMultimeterZero>();
            if (dial == null) dial = GetComponent<PointerMultimeterDial>();
            FindCircuits();
            SetupProbe(redProbeName, ref redProbe);
            SetupProbe(blackProbeName, ref blackProbe);
        }
        if (pointer == null || dial == null || redProbe == null || blackProbe == null) return;
        if (toast == null) toast = pointer.Toast;

        Vector3 redTip = redProbe.Tip.position;
        Vector3 blackTip = blackProbe.Tip.position;

        bool onAc = InBounds(acCircuit, redTip) && InBounds(acCircuit, blackTip);
        bool onDc = InBounds(dcCircuit, redTip) && InBounds(dcCircuit, blackTip);
        bool anyTipOn = InBounds(acCircuit, redTip) || InBounds(acCircuit, blackTip)
                     || InBounds(dcCircuit, redTip) || InBounds(dcCircuit, blackTip);

        // 两张电路图的贴图包围盒在中间是重叠的（贴图带透明留白）。两支笔都落在重叠区时，
        // 如果先判 AC 就会一直出 AC 读数，DC 永远量不到、步骤停在 3/4；
        // 所以重叠时按“离哪张卡片中心更近”归属，而不是按判定顺序。
        if (onAc && onDc)
        {
            if (CenterDistance(dcCircuit, redTip, blackTip) < CenterDistance(acCircuit, redTip, blackTip))
                onAc = false;
            else
                onDc = false;
        }

        // 顺序前置：机械调零与欧姆调零都完成前，表笔不算接触电路，不亮接触点、不出读数
        if (!pointer.Zeroed || !dial.OhmZeroed)
        {
            wasZeroed = false;
            orderBlocked = anyTipOn;
            RefreshDots(redTip, blackTip, false);
            reading = Reading.None;
            if (anyTipOn && !hintNotZeroed)
            {
                hintNotZeroed = true;
                if (!pointer.Zeroed)
                    Show("先完成机械调零", "调零前表笔不算接触电路：先把指针调回零位，再重新把表笔接到 " + CircuitPhrase + " 上",
                        UITheme.Warn, 3.8f);
                else
                    Show("先完成欧姆调零", "点击旋钮切到 Ω 档并短接表笔，调节右侧调零钮对准 0Ω，再切到电压档",
                        UITheme.Warn, 4.2f);
            }
            if (!anyTipOn) hintNotZeroed = false;
            return;
        }

        // 刚调完零、表笔还搭在电路上：要求先抬起再重新接，保证“先调零、后测量”的顺序
        if (!wasZeroed)
        {
            wasZeroed = true;
            if (anyTipOn)
            {
                orderBlocked = true;
                recontactHinted = false;
            }
        }
        if (orderBlocked)
        {
            if (!anyTipOn)
            {
                orderBlocked = false;
                recontactHinted = false;
            }
            else
            {
                RefreshDots(redTip, blackTip, false);
                if (!recontactHinted)
                {
                    recontactHinted = true;
                    Show("机械调零完成 · 下一步", "先把表笔抬离电路图，再重新接到 " + CircuitPhrase + " 上测电压",
                        UITheme.AccentLight, 4f);
                }
                return;
            }
        }

        // 拆关后一关只认一种电路：表笔接到另一张图上时给个提示，否则玩家会以为「接上了却没反应」
        bool wrongCircuit = (target == MeasureTarget.AcOnly && onDc) || (target == MeasureTarget.DcOnly && onAc);
        if (wrongCircuit)
        {
            RefreshDots(redTip, blackTip, false);
            ReturnToIdle();
            if (!wrongCircuitHinted)
            {
                wrongCircuitHinted = true;
                bool wantAc = target == MeasureTarget.AcOnly;
                Show(wantAc ? "本关测的是交流电压" : "本关测的是直流电压",
                    wantAc ? "请把红黑表笔接到 AC 交流回路两端" : "请把红黑表笔接到 DC 直流回路两端",
                    UITheme.Warn, 3.6f);
            }
            return;
        }
        wrongCircuitHinted = false;

        // 欧姆调零后还必须切到与电路匹配的电压模式，Ω / OFF / 另一电压档都不出读数
        bool wrongGear = (onAc && !dial.AcVoltageSelected) || (onDc && !dial.DcVoltageSelected);
        if (wrongGear)
        {
            RefreshDots(redTip, blackTip, false);
            ReturnToIdle();
            if (!wrongGearHinted)
            {
                wrongGearHinted = true;
                string gear = onAc ? "V~ 交流电压档" : "V= 直流电压档";
                Show("请切到电压模式", "欧姆调零已完成；点旋钮切到 " + gear + "，再保持表笔接触测量",
                    UITheme.Warn, 3.8f);
            }
            return;
        }
        wrongGearHinted = false;

        RefreshDots(redTip, blackTip, true);
        if (onAc) MeasureAc();
        else if (onDc) MeasureDc();
        else ReturnToIdle();
    }

    void UpdateStepCard()
    {
        if (stepCard == null) return;
        // 单目标：机械调零、Ω 档短接、欧姆调零、切电压档、测量，共 5 步
        int total = target == MeasureTarget.Both ? 6 : 5;

        if (pointer == null || !pointer.Zeroed)
        {
            stepCard.Show(0, "1 / " + total, "先完成机械调零",
                "按住表盘调零螺钉左右拖动，对准左侧零刻度", UITheme.Accent, total);
        }
        else if (dial == null || !dial.OhmZeroed)
        {
            if (dial == null || !dial.OhmSelected)
            {
                stepCard.Show(1, "2 / " + total, "点击旋钮切到 Ω 档",
                    "点一下大旋钮切到 Ω 档，再将红黑表笔笔尖短接", UITheme.Accent, total);
            }
            else if (!dial.ProbesShorted)
            {
                stepCard.Show(1, "2 / " + total, "短接红黑表笔",
                    "保持 Ω 档，把两支表笔的笔尖碰到一起", UITheme.Accent, total);
            }
            else
            {
                stepCard.Show(2, "3 / " + total, "保持短接，进行欧姆调零",
                    "点按或左右拖动右侧 Ω 调零钮，使指针对准右侧 0Ω", UITheme.Warn, total);
            }
        }
        else if (orderBlocked)
        {
            stepCard.Show(3, "4 / " + total, "先抬起表笔，再重新接线",
                "调零完成后，重新把表笔接到电路上", UITheme.Warn, total);
        }
        else if (NeedAc && !AcMeasured)
        {
            if (!dial.AcVoltageSelected)
                stepCard.Show(3, "4 / " + total, "点击旋钮切到交流电压档",
                    "欧姆调零已完成，点旋钮切到 V~ 交流电压档", UITheme.Accent, total);
            else
                stepCard.Show(4, "5 / " + total, "测量 AC 交流电路电压",
                    "将红黑表笔接到交流电路两端", UITheme.Accent, total);
        }
        else if (NeedDc && !DcMeasured)
        {
            if (target == MeasureTarget.Both)
            {
                stepCard.Show(5, "6 / " + total,
                    dial.DcVoltageSelected ? "测量 DC 直流电路电压" : "点击旋钮切到直流电压档",
                    dial.DcVoltageSelected ? "将红黑表笔接到直流电路两端" : "点旋钮切到 V= 档，再测直流电路",
                    UITheme.Accent, total);
            }
            else if (!dial.DcVoltageSelected)
            {
                stepCard.Show(3, "4 / " + total, "点击旋钮切到直流电压档",
                    "欧姆调零已完成，点旋钮切到 V= 直流电压档", UITheme.Accent, total);
            }
            else
            {
                stepCard.Show(4, "5 / " + total, "测量 DC 直流电路电压",
                    "将红黑表笔接到直流电路两端", UITheme.Accent, total);
            }
        }
        else
        {
            string title = target == MeasureTarget.AcOnly ? "交流电压测量完成"
                         : target == MeasureTarget.DcOnly ? "直流电压测量完成"
                         : "指针表电压测量完成";
            string body = target == MeasureTarget.AcOnly ? "AC 交流电路的电压已测量完毕"
                        : target == MeasureTarget.DcOnly ? "DC 直流电路的电压已测量完毕"
                        : "AC、DC 两个电路均已测量完毕";
            stepCard.Show(total - 1, total + " / " + total, title, body, UITheme.Good, total);
        }
    }

    // ---------------------------------------------------------------- 测量

    void MeasureAc()
    {
        if (!NeedAc) return;   // 直流关里不出交流读数
        pointer.SetNeedleTarget(pointer.ZeroAngle - acDeflection);
        if (reading != Reading.Ac)
        {
            reading = Reading.Ac;
            pointer.ShowReading("AC · " + acVoltText);
        }
        if (!AcMeasured)
        {
            AcMeasured = true;
            Show("AC 电路 · 电压 " + acVoltText, "表笔已接在交流电路上，指针偏转位置就是读数", UITheme.Good, 3.5f);
            CheckComplete();
        }
    }

    void MeasureDc()
    {
        if (!NeedDc) return;   // 交流关里不出直流读数
        pointer.SetNeedleTarget(pointer.ZeroAngle - dcDeflection);
        if (reading != Reading.Dc)
        {
            reading = Reading.Dc;
            pointer.ShowReading("DC · " + dcVoltText);
        }
        if (!DcMeasured)
        {
            DcMeasured = true;
            Show("DC 电路 · 电压 " + dcVoltText, "表笔已接在直流电路上，指针偏转位置就是读数", UITheme.Good, 3.5f);
            CheckComplete();
        }
    }

    /// <summary>表笔离开电路图：指针回零，表头提示恢复</summary>
    void ReturnToIdle()
    {
        if (reading == Reading.None) return;
        reading = Reading.None;
        pointer.ReturnNeedle();
        pointer.RestoreLabel();
    }

    void CheckComplete()
    {
        if (!Complete || completionToasted) return;
        completionToasted = true;
        string title = target == MeasureTarget.AcOnly ? "交流电压测量完成"
                     : target == MeasureTarget.DcOnly ? "直流电压测量完成"
                     : "电压测量完成";
        string body = target == MeasureTarget.AcOnly ? "AC 交流电路的电压量完了，本关通过"
                    : target == MeasureTarget.DcOnly ? "DC 直流电路的电压量完了，本关通过"
                    : "AC、DC 两个电路图的电压都量完了，指针表测量全部通过";
        Show(title, body, UITheme.Good, 5f);
    }

    /// <summary>重置测量（供场景重置面板调用）：读数、指针、接触点全部复位</summary>
    public void ResetMeasurement()
    {
        AcMeasured = false;
        DcMeasured = false;
        hintNotZeroed = false;
        wrongGearHinted = false;
        completionToasted = false;
        orderBlocked = false;
        recontactHinted = false;
        wrongCircuitHinted = false;
        wasZeroed = pointer != null && pointer.Zeroed;
        reading = Reading.None;
        if (pointer != null)
        {
            pointer.ReturnNeedle();
            pointer.RestoreLabel();
        }
        if (dial == null) dial = GetComponent<PointerMultimeterDial>();
        if (dial != null) dial.ResetFlow();
        if (dotRed != null) dotRed.enabled = false;
        if (dotBlack != null) dotBlack.enabled = false;
        stepCard?.Reopen();
    }

    // ---------------------------------------------------------------- 表笔

    void FindCircuits()
    {
        if (acCircuit == null)
        {
            var go = GameObject.Find("简单串联回路_AC");
            if (go != null) acCircuit = go.GetComponent<SpriteRenderer>();
        }
        if (dcCircuit == null)
        {
            var go = GameObject.Find("简单串联回路_DC");
            if (go != null) dcCircuit = go.GetComponent<SpriteRenderer>();
        }
    }

    /// <summary>让指针表的表笔也能拖动，并补上笔尖判定点</summary>
    void SetupProbe(string probeName, ref ProbeDrag2D probe)
    {
        if (probe != null) return;
        var go = GameObject.Find(probeName);
        if (go == null) return;

        var sr = go.GetComponent<SpriteRenderer>();
        if (sr != null) sr.sortingOrder = probeSortingOrder;   // 先定层级，ProbeDrag2D 会把它记为归位层级

        var tip = go.transform.Find("笔尖");
        if (tip == null)
        {
            var t = new GameObject("笔尖").transform;
            t.SetParent(go.transform, false);
            t.localPosition = new Vector3(tipLocalPos.x, tipLocalPos.y, 0f);
            tip = t;
        }

        probe = go.GetComponent<ProbeDrag2D>();
        if (probe == null) probe = go.AddComponent<ProbeDrag2D>();
        probe.tip = tip;
    }

    static bool InBounds(SpriteRenderer sr, Vector3 p)
    {
        if (sr == null) return false;
        // 本关被单独藏掉的电路图（拆关后另一张图不显示）不能算接触：
        // 关掉的 SpriteRenderer 仍然有 bounds，不判断 activeInHierarchy 会“量到一张看不见的图”
        if (!sr.gameObject.activeInHierarchy) return false;
        Bounds b = sr.bounds;
        return p.x >= b.min.x && p.x <= b.max.x && p.y >= b.min.y && p.y <= b.max.y;
    }

    /// <summary>两支笔中点离这张电路图中心的距离（用于重叠区归属判定）</summary>
    static float CenterDistance(SpriteRenderer sr, Vector3 a, Vector3 b)
    {
        if (sr == null) return float.MaxValue;
        Vector3 mid = (a + b) * 0.5f;
        Vector3 c = sr.bounds.center;
        return (c.x - mid.x) * (c.x - mid.x) + (c.y - mid.y) * (c.y - mid.y);
    }

    // ---------------------------------------------------------------- 接触点

    void BuildDots()
    {
        if (dotRed == null)
        {
            var go = new GameObject("指针表接触点_红");
            dotRed = go.AddComponent<SpriteRenderer>();
            dotRed.sprite = GetDot(true);
            dotRed.sortingOrder = 5;    // 电路图(0)之上、表笔(10)之下
            dotRed.enabled = false;
            go.transform.localScale = Vector3.one * (contactDotSize / 0.64f);
        }
        if (dotBlack == null)
        {
            var go = new GameObject("指针表接触点_黑");
            dotBlack = go.AddComponent<SpriteRenderer>();
            dotBlack.sprite = GetDot(false);
            dotBlack.sortingOrder = 5;
            dotBlack.enabled = false;
            go.transform.localScale = Vector3.one * (contactDotSize / 0.64f);
        }
    }

    /// <summary>笔尖落在任一电路图内 → 在笔尖处亮出接触点（顺序未到时不接触）</summary>
    void RefreshDots(Vector3 redTip, Vector3 blackTip, bool allow)
    {
        RefreshDot(dotRed, redTip, allow);
        RefreshDot(dotBlack, blackTip, allow);
    }

    void RefreshDot(SpriteRenderer dot, Vector3 tip, bool allow)
    {
        if (dot == null) return;
        bool on = allow && (InBounds(acCircuit, tip) || InBounds(dcCircuit, tip));
        if (on)
        {
            dot.transform.position = new Vector3(tip.x, tip.y, 0f);
            if (!dot.enabled) dot.enabled = true;
        }
        else if (dot.enabled) dot.enabled = false;
    }

    /// <summary>圆形标记：实色内盘 + 白描边（64px、PPU100 → 0.64 世界单位）</summary>
    static Sprite GetDot(bool red)
    {
        if (red && dotRedSprite != null) return dotRedSprite;
        if (!red && dotBlackSprite != null) return dotBlackSprite;

        Color fill = red ? new Color(0.92f, 0.24f, 0.20f) : new Color(0.12f, 0.12f, 0.14f);
        Sprite s = SpriteFactory.Ellipse(64, 64, fill, Color.white, 7f);
        if (red) dotRedSprite = s; else dotBlackSprite = s;
        return s;
    }

    void Show(string title, string text, Color color, float seconds)
    {
        if (toast != null) toast.Show(title, text, color, seconds);
    }
}
