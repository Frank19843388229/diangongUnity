using System.Collections.Generic;
using ClimbPole;
using UnityEngine;

/// <summary>
/// 兆欧表（绝缘电阻表）使用前检查：接两条测试线 → 开路试验（∞）→ 短路试验（0）。
/// 两条测试线完全复用场景里漏保测试线的那套做法：
///   · 导线用 LeakTesterLead（同粗细 0.1、同下垂、同层级）
///   · 线夹用同一个 Knob 贴图 + ProbeDrag2D，按住即可拖动
/// 试验方法：按住摇柄绕轴旋转"摇表"，转速足够时指针才摆到位、才显示读数（还原真实手摇表）。
/// 静止不摇时指针自由垂落、读数 —。
///   开路：两条线的线夹分开（不接触）→ 摇表指针指 ∞
///   短路：两个线夹夹在一起（短接）→ 摇表指针指 0
/// 自检通过后进入三相电机绝缘测量：把两个线夹分别夹到电路图上的 U/V/W 测点
/// 或接地圆点，摇表稳定后记录相间绝缘电阻，最后按规程判断电机绝缘状态。
/// </summary>
[DisallowMultipleComponent]
public class MegohmmeterFlow : MonoBehaviour
{
    public enum Step { Wiring, OpenTest, ShortTest, Insulation, Done }

    [Header("场景引用（留空按名字自动找）")]
    public SpriteRenderer body;
    public Transform crank;
    [Tooltip("摇柄旋转轴心（留空自动找“兆欧表_摇柄轴”，没有则在摇柄与表体的连接点自动建一个）")]
    public Transform crankPivot;

    [Header("表盘指针")]
    [Tooltip("指针转轴（相对表体中心的世界偏移）。表盘弧线是 ∪ 形，轴在弧线上方、指针朝下扫")]
    public Vector2 dialPivotOffset = new Vector2(-0.02f, 0.87f);
    [Tooltip("指针长度（世界单位）")]
    public float needleLength = 1.20f;
    [Tooltip("指向 ∞ 的角度（相对竖直向下，左负右正；表盘 ∞ 在右端）")]
    public float infinityAngle = 38f;
    [Tooltip("指向 0 的角度（表盘 0 在左端）")]
    public float zeroAngle = -41f;
    [Tooltip("指针跟随速度")]
    public float needleFollow = 7f;

    public enum CrankMode
    {
        [Tooltip("点一下摇柄开始持续摇，再点一下停（开关式）")]
        Toggle = 0,
        [Tooltip("按住摇柄才摇，松手停（还原真实手摇）")]
        Hold = 1
    }

    [Header("摇表")]
    [Tooltip("摇柄操作方式：开关式 / 按住式")]
    public CrankMode crankMode = CrankMode.Toggle;
    [Tooltip("摇柄旋转方向：勾选=顺时针（真实兆欧表手摇方向）")]
    public bool crankClockwise = true;
    [Tooltip("摇柄 3D 效果：握把随纵深上下摆动的幅度（世界单位），模拟略微俯视")]
    public float crankDepthAmp = 0.06f;
    [Tooltip("标准摇表转速（转/分钟）。规程要求约 120 r/min")]
    public float targetRpm = 120f;
    [Tooltip("按住摇柄后升到标准转速所需时间（秒）")]
    public float spinUpSeconds = 0.45f;
    [Tooltip("松手后停转所需时间（秒）")]
    public float spinDownSeconds = 0.9f;
    [Tooltip("判定为有效摇表的最小转速比例（相对标准转速）")]
    [Range(0.1f, 1f)] public float minSpinRatio = 0.75f;
    [Tooltip("在摇柄下方显示实时转速")]
    public bool showRpm = true;

    [Header("接线")]
    [Tooltip("两条测试线在表体上的固定端（相对表体中心的世界偏移）。端子是顶部黑色面板上左右两个接线柱")]
    public Vector2 redTerminalOffset = new Vector2(-0.55f, 1.29f);
    public Vector2 blackTerminalOffset = new Vector2(0.48f, 1.28f);
    [Tooltip("线夹初始摆放位置（相对表体中心）")]
    public Vector2 redClipStartOffset = new Vector2(-1.30f, -0.60f);
    public Vector2 blackClipStartOffset = new Vector2(-1.30f, 0.20f);
    [Tooltip("线夹进入该半径内视为接到端子")]
    public float terminalRadius = 0.35f;
    [Tooltip("两个线夹距离小于该值视为短接（夹体金属接触的距离，稍分开即不算）")]
    public float shortDistance = 0.35f;

    [Header("三相电机绝缘测量（电路图）")]
    [Tooltip("代表三相电机绕组的电路图物体名，留空自动查找")]
    public string diagramName = "电路图_去水印去N_0";
    [Tooltip("U/V/W 端子在电路图贴图里的像素坐标（左上角为原点）")]
    public Vector2 uPixel = new Vector2(93.5f, 234f);
    public Vector2 vPixel = new Vector2(621f, 234f);
    public Vector2 wPixel = new Vector2(1154f, 234f);
    [Tooltip("接地圆点相对电路图中心的偏移（世界单位）")]
    public Vector2 groundOffset = new Vector2(3.0f, -1.95f);
    [Tooltip("线夹贴近测点/接地点的判定半径（世界单位）")]
    public float terminalSnapRadius = 0.36f;
    [Tooltip("摇表转速达标后读数稳定多久算完成一次测量（秒）")]
    public float recordSeconds = 1.0f;
    [Header("各测点绝缘阻值（MΩ，负值表示 ∞）")]
    public float wvMohm = 0f;
    public float wuMohm = 1000f;
    public float vuMohm = 1000f;
    public float vGroundMohm = -1f;
    [Tooltip("相间绝缘低于该值判为不合格")]
    public float passMohm = 0.5f;

    [Header("提示")]
    public float startHintDelay = 2.0f;

    public Step CurrentStep => step;
    public bool BothWired => redWired && blackWired;
    public bool IsShorted => twoClipsDistance <= shortDistance;
    public float CrankSpeed => Mathf.Abs(angularSpeed);
    public string Reading => reading;

    Step step = Step.Wiring;
    bool redWired, blackWired;
    bool hintShown, shortHinted, wrongOrderHinted;

    /// <summary>三相电机的四个测量点</summary>
    enum Term { None, U, V, W, Ground }

    /// <summary>一次相间/相对地绝缘测量</summary>
    sealed class MeasureItem
    {
        public readonly string label;
        public readonly Term a, b;
        public readonly float mohm;
        public bool done;

        public MeasureItem(string label, Term a, Term b, float mohm)
        {
            this.label = label;
            this.a = a;
            this.b = b;
            this.mohm = mohm;
        }
    }

    Transform diagram;
    readonly List<MeasureItem> measures = new List<MeasureItem>();
    Vector3 uPos, vPos, wPos, groundPos;
    float recordTimer;
    float noPairTime;
    bool recordHintShown;

    float crankAngle;
    float angularSpeed;
    bool cranking;
    bool crankHeld;
    bool crankOn;
    float twoClipsDistance;
    float needleAngle;
    string reading = "—";

    SpriteRenderer needleSr;
    Transform needlePivot;
    // 摇柄分件：轴座、摇臂、握把
    Transform crankArm, crankGrip;
    SpriteRenderer crankHubSr, crankArmSr, crankGripSr;
    Vector2 crankRest;          // 静止姿态下握把安装点相对轴心的偏移
    float crankPartScale = 1f;
    TextMesh readingText;
    TextMesh rpmText;
    ProbeDrag2D redClip, blackClip;
    LineRenderer redWire, blackWire;
    Camera cam;
    Sprite clipSprite;
    float clipScale = 2.2f;
    SceneToast toast;
    SceneStepCard stepCard;

    const int WireOrder = 5;
    const int ClipOrder = 6;
    const int NeedleOrder = 12;

    void Start()
    {
        cam = Camera.main;
        FindRefs();
        BuildNeedle();
        BuildReadingText();
        BuildRpmText();
        BuildLeads();
        BuildThreePhaseTargets();
        toast = SceneToast.Create(transform, 300);
        stepCard = SceneStepCard.Create(transform, 310, 5, true);
    }

    void FindRefs()
    {
        if (body == null)
        {
            var go = GameObject.Find("兆欧表_表体_无摇柄_0");
            if (go != null) body = go.GetComponent<SpriteRenderer>();
        }
        if (crank == null)
        {
            var go = GameObject.Find("兆欧表_摇柄_0");
            if (go != null) crank = go.transform;
        }
        if (diagram == null && !string.IsNullOrEmpty(diagramName))
        {
            var go = GameObject.Find(diagramName);
            if (go != null) diagram = go.transform;
        }
        if (crankPivot == null && crank != null)
        {
            var go = GameObject.Find("兆欧表_摇柄轴");
            if (go != null) crankPivot = go.transform;
        }
        if (crankPivot == null && crank != null) BuildCrankPivot();
        if (crank != null && crankArm == null) BuildCrankParts();
        // 线夹贴图与缩放直接取场景里漏保测试线的，保证外观一致
        var template = GameObject.Find("漏保测试线_红_接线夹");
        if (template != null)
        {
            var tsr = template.GetComponent<SpriteRenderer>();
            if (tsr != null && tsr.sprite != null)
            {
                clipSprite = tsr.sprite;
                clipScale = Mathf.Max(0.1f, tsr.transform.lossyScale.x);
            }
        }
    }

    /// <summary>
    /// 没有单独轴心时，在摇柄的转轴圆环中心建一个轴心。
    /// 圆环不在贴图中心：贴图 89×72 px（100 ppu），环心在中心左上约 (-0.20, +0.28)。
    /// 同时把摇柄摆正——场景里它被转了约 -89°，摇臂朝下、握把朝左，和参考图不一致。
    /// </summary>
    void BuildCrankPivot()
    {
        // 摆正成参考图姿态：摇臂朝右、握把朝下
        crank.localRotation = Quaternion.identity;

        Vector3 hubLocal = new Vector3(-0.20f, 0.28f, 0f) * Mathf.Abs(crank.lossyScale.x);
        Vector3 hubWorld = crank.position + hubLocal;

        var pivot = new GameObject("兆欧表_摇柄轴").transform;
        pivot.SetParent(body != null ? body.transform : crank.parent, true);
        pivot.position = hubWorld;
        pivot.rotation = body != null ? body.transform.rotation : Quaternion.identity;
        pivot.localScale = Vector3.one;

        crank.SetParent(pivot, true);
        crankPivot = pivot;
    }

    /// <summary>
    /// 把摇柄拆成三个分件做"绕竖轴的手摇"：
    ///   轴座——原贴图上的转轴圆环，固定在轴心不动；
    ///   摇臂——程序生成的金属条，始终从轴心指向握把，长度按旋转透视缩短；
    ///   握把——原贴图上的握把，始终保持竖直，只随摇臂末端平移。
    /// 原来的整张摇柄贴图不再显示，否则会和分件重叠。
    /// </summary>
    void BuildCrankParts()
    {
        var sr = crank.GetComponent<SpriteRenderer>();
        if (sr == null || sr.sprite == null) return;

        float s = Mathf.Max(0.01f, Mathf.Abs(crank.lossyScale.x));
        crankPartScale = s;
        int order = body != null ? body.sortingOrder : 0;

        // 握把安装点 = 原贴图里握把顶部中点 (131, 68)，换算成相对轴心的偏移
        Rect r = sr.sprite.rect;
        Vector2 attachPx = new Vector2(131f, 68f);
        Vector3 attachLocal = new Vector3(
            (attachPx.x - r.center.x) / sr.sprite.pixelsPerUnit,
            (attachPx.y - r.center.y) / sr.sprite.pixelsPerUnit, 0f);
        crankRest = crankPivot.InverseTransformPoint(crank.TransformPoint(attachLocal));

        // 轴座：原贴图上的转轴圆环，停在轴心
        var hub = new GameObject("兆欧表_摇柄轴座");
        hub.transform.SetParent(crankPivot, false);
        hub.transform.localScale = new Vector3(s, s, 1f);
        crankHubSr = hub.AddComponent<SpriteRenderer>();
        crankHubSr.sprite = CropSprite(sr.sprite, new Rect(58f, 77f, 51f, 16f), new Vector2(0.4804f, 0.5f));

        // 摇臂：金属条，左端为轴
        var arm = new GameObject("兆欧表_摇臂");
        arm.transform.SetParent(crankPivot, false);
        crankArm = arm.transform;
        crankArmSr = arm.AddComponent<SpriteRenderer>();
        crankArmSr.sprite = GetArmSprite();
        crankArmSr.sortingOrder = order + 1;

        // 握把：原贴图上的握把，顶部中点为安装点
        var grip = new GameObject("兆欧表_握把");
        grip.transform.SetParent(crankPivot, false);
        crankGrip = grip.transform;
        crankGripSr = grip.AddComponent<SpriteRenderer>();
        crankGripSr.sprite = CropSprite(sr.sprite, new Rect(114f, 16f, 34f, 52f), new Vector2(0.5f, 1f));
        crankGripSr.sortingOrder = order + 3;

        sr.enabled = false;
        ApplyCrankRotation();
    }

    // ---------------------------------------------------------------- 三相电机测点

    /// <summary>
    /// 在电路图上标出 U/V/W 测点，并在旁边画一个接地圆点；
    /// 同时生成白底测量记录板，用来显示每次测量的读数与最终判定。
    /// </summary>
    void BuildThreePhaseTargets()
    {
        if (diagram == null || measures.Count > 0) return;
        var sr = diagram.GetComponent<SpriteRenderer>();
        if (sr == null || sr.sprite == null) { diagram = null; return; }

        RefreshTargetPositions();

        int order = Mathf.Max(0, sr.sortingOrder);
        Color pointColor = new Color(0.95f, 0.55f, 0.12f, 0.95f);
        NewPointMarker("三相测点_U", uPos, order + 4, pointColor, false, null, diagram);
        NewPointMarker("三相测点_V", vPos, order + 4, pointColor, false, null, diagram);
        NewPointMarker("三相测点_W", wPos, order + 4, pointColor, false, null, diagram);
        NewPointMarker("三相测点_接地", groundPos, order + 4,
            new Color(0.18f, 0.70f, 0.42f, 1f), true, "接地", diagram);

        measures.Add(new MeasureItem("V-地", Term.V, Term.Ground, vGroundMohm));
        measures.Add(new MeasureItem("W-V", Term.W, Term.V, wvMohm));
        measures.Add(new MeasureItem("W-U", Term.W, Term.U, wuMohm));
        measures.Add(new MeasureItem("V-U", Term.V, Term.U, vuMohm));
    }

    /// <summary>把电路图贴图上的像素坐标（左上角原点）换算成世界坐标。</summary>
    Vector3 SpritePixelToWorld(SpriteRenderer sr, Vector2 pixel)
    {
        Sprite sp = sr.sprite;
        Rect r = sp.rect;
        Vector2 pivot = sp.pivot;
        float lx = (pixel.x - r.x - pivot.x) / sp.pixelsPerUnit;
        float ly = ((r.height - pixel.y) - pivot.y) / sp.pixelsPerUnit;
        Vector3 world = sr.transform.TransformPoint(new Vector3(lx, ly, 0f));
        world.z = sr.transform.position.z - 0.02f;
        return world;
    }

    void RefreshTargetPositions()
    {
        if (diagram == null) return;
        var sr = diagram.GetComponent<SpriteRenderer>();
        if (sr == null || sr.sprite == null) return;
        uPos = SpritePixelToWorld(sr, uPixel);
        vPos = SpritePixelToWorld(sr, vPixel);
        wPos = SpritePixelToWorld(sr, wPixel);
        groundPos = diagram.position + new Vector3(groundOffset.x, groundOffset.y, 0f);
        groundPos.z = diagram.position.z - 0.02f;
    }

    GameObject NewPointMarker(string name, Vector3 world, int order, Color color, bool filled, string label, Transform parent = null)
    {
        var go = new GameObject(name);
        go.transform.position = world;
        if (parent != null) go.transform.SetParent(parent, true);
        var ring = go.AddComponent<SpriteRenderer>();
        ring.sprite = filled ? SpriteFactory.Ring(64, 12, color) : SpriteFactory.Ring(64, 8, color);
        ring.sortingOrder = order;
        go.transform.localScale = Vector3.one * (filled ? 1.15f : 0.95f);

        if (filled)
        {
            var dot = new GameObject(name + "_芯");
            dot.transform.SetParent(go.transform, false);
            dot.transform.localScale = Vector3.one * 0.62f;
            var dsr = dot.AddComponent<SpriteRenderer>();
            dsr.sprite = SpriteFactory.Circle(64, color);
            dsr.sortingOrder = order;
        }

        if (!string.IsNullOrEmpty(label))
        {
            var text = NewWorldText(name + "_标签", world + new Vector3(0f, -0.50f, -0.01f),
                44, 0.048f, new Color(0.05f, 0.40f, 0.22f, 1f), TextAnchor.MiddleCenter, order + 12);
            text.transform.SetParent(go.transform, true);
            text.text = label;
        }
        return go;
    }

    TextMesh NewWorldText(string name, Vector3 world, int fontSize, float charSize, Color color,
        TextAnchor anchor, int order)
    {
        var go = new GameObject(name);
        go.transform.position = world;
        var tm = go.AddComponent<TextMesh>();
        tm.font = UITheme.Font;
        tm.fontSize = fontSize;
        tm.characterSize = charSize;
        tm.anchor = anchor;
        tm.alignment = TextAlignment.Center;
        tm.fontStyle = FontStyle.Bold;
        tm.color = color;
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = UITheme.Font.material;
        mr.sortingOrder = order;
        return tm;
    }

    bool IsFault(MeasureItem m)
    {
        return m.mohm >= 0f && m.mohm < passMohm;
    }

    bool AnyFault()
    {
        for (int i = 0; i < measures.Count; i++)
            if (measures[i].done && IsFault(measures[i])) return true;
        return false;
    }

    bool AllRequiredDone()
    {
        if (measures.Count == 0) return false;
        for (int i = 0; i < measures.Count; i++)
            if (!measures[i].done) return false;
        return true;
    }

    /// <summary>线夹当前落在哪个测点上（不在任何测点返回 None）</summary>
    Term ClipTerm(ProbeDrag2D clip)
    {
        if (clip == null) return Term.None;
        Vector2 p = clip.transform.position;
        Term best = Term.None;
        float bestD = terminalSnapRadius;

        float d = Vector2.Distance(p, uPos);
        if (d <= bestD) { best = Term.U; bestD = d; }
        d = Vector2.Distance(p, vPos);
        if (d <= bestD) { best = Term.V; bestD = d; }
        d = Vector2.Distance(p, wPos);
        if (d <= bestD) { best = Term.W; bestD = d; }
        d = Vector2.Distance(p, groundPos);
        if (d <= bestD + 0.06f) best = Term.Ground;
        return best;
    }

    /// <summary>两个线夹分别落在某对测点上时返回对应的测量项</summary>
    MeasureItem CurrentMeasurePair()
    {
        Term a = ClipTerm(redClip);
        Term b = ClipTerm(blackClip);
        if (a == Term.None || b == Term.None || a == b) return null;
        for (int i = 0; i < measures.Count; i++)
        {
            var m = measures[i];
            if ((m.a == a && m.b == b) || (m.a == b && m.b == a)) return m;
        }
        return null;
    }

    /// <summary>绝缘阻值的显示文字：负值 ∞，接近 0 显示 0，满量程显示 ≥1000</summary>
    static string ValueText(float mohm)
    {
        if (mohm < 0f) return "∞";
        if (mohm <= 0.05f) return "0";
        if (mohm >= 999f) return "≥1000";
        return Mathf.RoundToInt(mohm).ToString();
    }

    /// <summary>阻值映射到指针角度（0 在左、∞ 在右）</summary>
    float MohmToAngle(float mohm)
    {
        if (mohm < 0f) return infinityAngle;
        if (mohm <= 0.01f) return zeroAngle;
        float t = Mathf.Clamp01(Mathf.Log10(1f + mohm) / 3f);
        return Mathf.Lerp(zeroAngle, infinityAngle, t);
    }

    // ---------------------------------------------------------------- 指针与读数

    void BuildNeedle()
    {
        if (body == null || needleSr != null) return;

        var pivotGo = new GameObject("兆欧表_指针轴");
        pivotGo.transform.SetParent(body.transform, false);
        Vector3 world = body.bounds.center + new Vector3(dialPivotOffset.x, dialPivotOffset.y, 0f);
        pivotGo.transform.position = new Vector3(world.x, world.y, body.transform.position.z - 0.05f);
        pivotGo.transform.localScale = Vector3.one / Mathf.Max(1e-4f, body.transform.lossyScale.x);
        needlePivot = pivotGo.transform;

        var go = new GameObject("兆欧表_指针");
        go.transform.SetParent(needlePivot, false);
        needleSr = go.AddComponent<SpriteRenderer>();
        needleSr.sprite = GetNeedleSprite();
        needleSr.color = new Color(0.95f, 0.25f, 0.18f, 1f);
        needleSr.sortingOrder = NeedleOrder;
        float k = needleLength / Mathf.Max(1e-4f, GetNeedleSprite().bounds.size.y);
        go.transform.localScale = new Vector3(k, k, 1f);
        go.transform.localPosition = Vector3.zero;
        // 贴图指针朝上，表盘轴在弧线上方，翻转 180° 让指针朝下扫过刻度
        go.transform.localRotation = Quaternion.Euler(0f, 0f, 180f);
    }

    void BuildReadingText()
    {
        if (body == null || readingText != null) return;

        var go = new GameObject("兆欧表_读数");
        go.transform.SetParent(body.transform, false);
        // 读数放在白色表盘窗口内、刻度弧下方
        Vector3 world = body.bounds.center + new Vector3(0f, -0.50f, 0f);
        go.transform.position = new Vector3(world.x, world.y, body.transform.position.z - 0.06f);
        go.transform.localScale = Vector3.one / Mathf.Max(1e-4f, body.transform.lossyScale.x);

        readingText = go.AddComponent<TextMesh>();
        readingText.font = UITheme.Font;
        readingText.fontSize = 48;
        readingText.characterSize = 0.05f;
        readingText.anchor = TextAnchor.MiddleCenter;
        readingText.alignment = TextAlignment.Center;
        readingText.fontStyle = FontStyle.Bold;
        readingText.color = new Color(0.20f, 0.12f, 0.08f, 1f);
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = UITheme.Font.material;
        mr.sortingOrder = NeedleOrder;
        readingText.text = "—";
    }

    /// <summary>摇柄旁的实时转速，方便对照规程要求的 120 r/min</summary>
    void BuildRpmText()
    {
        if (!showRpm || crank == null || rpmText != null) return;

        var go = new GameObject("兆欧表_转速");
        // 挂在表体下（摇柄会自转，文字不能跟着转）
        go.transform.SetParent(body.transform, false);
        go.transform.position = crank.position + new Vector3(0f, -0.62f, -0.02f);
        go.transform.localScale = Vector3.one / Mathf.Max(1e-4f, body.transform.lossyScale.x);

        rpmText = go.AddComponent<TextMesh>();
        rpmText.font = UITheme.Font;
        rpmText.fontSize = 42;
        rpmText.characterSize = 0.030f;
        rpmText.anchor = TextAnchor.MiddleCenter;
        rpmText.alignment = TextAlignment.Center;
        rpmText.fontStyle = FontStyle.Bold;
        rpmText.color = new Color(0.55f, 0.40f, 0.05f, 1f);
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = UITheme.Font.material;
        mr.sortingOrder = NeedleOrder;
        rpmText.text = "0 r/min";
    }

    static Sprite needleCache;
    Sprite GetNeedleSprite()
    {
        if (needleCache != null) return needleCache;
        const int w = 12, h = 128;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            float t = y / (float)(h - 1);
            float half = Mathf.Lerp(3.2f, 0.7f, t);
            for (int x = 0; x < w; x++)
            {
                float d = Mathf.Abs(x - (w - 1) * 0.5f);
                px[y * w + x] = d <= half ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        tex.filterMode = FilterMode.Bilinear;
        needleCache = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0f), 100f);
        return needleCache;
    }

    static Sprite armCache;
    /// <summary>摇臂金属条（左端为轴），银灰金属渐变，尽量贴近原摇柄的质感</summary>
    Sprite GetArmSprite()
    {
        if (armCache != null) return armCache;
        const int w = 100, h = 16;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        var px = new Color[w * h];
        float r = (h - 1) * 0.5f;
        for (int y = 0; y < h; y++)
        {
            float ny = (y - (h - 1) * 0.5f) / r;                   // -1（下）… +1（上）
            Color c = Color.Lerp(new Color(0.53f, 0.53f, 0.52f), new Color(0.74f, 0.74f, 0.72f), (ny + 1f) * 0.5f);
            c = Color.Lerp(c, Color.white, Mathf.Clamp01(ny - 0.45f) * 0.8f);                          // 顶部高光
            c = Color.Lerp(c, new Color(0.26f, 0.26f, 0.26f), Mathf.Clamp01(-ny - 0.65f) * 1.6f);      // 底边阴影
            for (int x = 0; x < w; x++)
            {
                float dx = x < r ? r - x : (x > w - 1 - r ? x - (w - 1 - r) : 0f);
                float d = Mathf.Sqrt(dx * dx + (y - (h - 1) * 0.5f) * (y - (h - 1) * 0.5f));
                float a = Mathf.Clamp01(r - d + 0.5f);
                px[y * w + x] = new Color(c.r, c.g, c.b, a);
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        tex.filterMode = FilterMode.Bilinear;
        armCache = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0f, 0.5f), 100f);
        return armCache;
    }

    /// <summary>从摇柄原贴图上裁一块出来（贴图不可读，必须用 FullRect）</summary>
    static Sprite CropSprite(Sprite src, Rect rect, Vector2 pivot)
    {
        return Sprite.Create(src.texture, rect, pivot, src.pixelsPerUnit, 0, SpriteMeshType.FullRect);
    }

    // ---------------------------------------------------------------- 两条测试线（与漏保测试线同款）

    void BuildLeads()
    {
        if (body == null || redClip != null) return;

        Vector3 center = body.bounds.center;
        Vector3 redTerm = center + new Vector3(redTerminalOffset.x, redTerminalOffset.y, 0f);
        Vector3 blackTerm = center + new Vector3(blackTerminalOffset.x, blackTerminalOffset.y, 0f);

        redClip = NewClip("兆欧表_红_线夹", center + new Vector3(redClipStartOffset.x, redClipStartOffset.y, 0f), new Color(0.82f, 0.10f, 0.10f, 1f));
        blackClip = NewClip("兆欧表_黑_线夹", center + new Vector3(blackClipStartOffset.x, blackClipStartOffset.y, 0f), new Color(0.10f, 0.10f, 0.10f, 1f));

        redWire = NewLead("兆欧表_红_导线", redTerm, redClip.transform, new Color(0.82f, 0.10f, 0.10f, 1f));
        blackWire = NewLead("兆欧表_黑_导线", blackTerm, blackClip.transform, new Color(0.10f, 0.10f, 0.10f, 1f));
    }

    ProbeDrag2D NewClip(string name, Vector3 world, Color color)
    {
        var go = new GameObject(name);
        go.transform.position = world;
        go.transform.localScale = Vector3.one * clipScale;

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = clipSprite;
        sr.color = color;
        sr.sortingOrder = ClipOrder;

        var col = go.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = clipSprite != null ? clipSprite.bounds.extents.x : 0.1f;

        var drag = go.AddComponent<ProbeDrag2D>();
        drag.dragSortingOrder = 40;
        drag.edgePadding = 0.05f;
        return drag;
    }

    /// <summary>和漏保测试线一样：LeakTesterLead 画三次贝塞尔下垂线</summary>
    LineRenderer NewLead(string name, Vector3 from, Transform to, Color color)
    {
        var go = new GameObject(name);
        go.SetActive(false);   // 先关掉，配置好再激活，避免 Awake 用默认值建线

        var lead = go.AddComponent<LeakTesterLead>();
        lead.thickness = 0.1f;
        lead.segments = 32;
        lead.startSag = 0.5f;
        lead.endSag = 0.25f;
        lead.sortingOrder = WireOrder;
        lead.color = color;

        var fixedGo = new GameObject(name + "_出线孔");
        fixedGo.transform.position = from;
        fixedGo.transform.SetParent(body.transform, true);
        lead.fixedEnd = fixedGo.transform;
        lead.movableEnd = to;

        go.SetActive(true);

        var lr = go.GetComponent<LineRenderer>();
        if (lr != null)
        {
            lr.startWidth = lr.endWidth = 0.1f;
            lr.startColor = lr.endColor = color;
            lr.sortingOrder = WireOrder;
        }
        return lr;
    }

    // ---------------------------------------------------------------- 每帧

    void Update()
    {
        if (body == null) return;

        UpdateCrank();
        UpdateLeads();
        RefreshTargetPositions();
        UpdateStep();
        UpdateNeedle();
        ShowStartHint();
        UpdateStepCard();
    }

    void ShowStartHint()
    {
        if (hintShown || toast == null) return;
        if (Time.unscaledTime < startHintDelay) return;
        hintShown = true;
        toast.Show("兆欧表 · 使用前检查",
            "① 把红、黑两条测试线的线夹接到顶部面板的两个接线柱上", UITheme.AccentLight, 5f);
    }

    void UpdateStepCard()
    {
        if (stepCard == null) return;

        switch (step)
        {
            case Step.Wiring:
                stepCard.Show(0, "1 / 5", "接好两条测试线",
                    "将红、黑线夹夹到表体顶部接线柱", UITheme.Accent, 5);
                break;
            case Step.OpenTest:
                stepCard.Show(1, "2 / 5", "做开路试验",
                    "保持线夹分开并摇表，指针应指 ∞", UITheme.Accent, 5);
                break;
            case Step.ShortTest:
                stepCard.Show(2, "3 / 5", "做短路试验",
                    "将红黑线夹夹在一起，摇表指针应指 0", UITheme.Accent, 5);
                break;
            case Step.Insulation:
                string next = "";
                for (int i = 0; i < measures.Count; i++)
                {
                    if (measures[i].done) continue;
                    next = measures[i].label;
                    break;
                }
                stepCard.Show(3, "4 / 5", string.IsNullOrEmpty(next) ? "测量电机绝缘" : "测绝缘：" + next,
                    "接到对应测点，摇表 1 秒自动记录", UITheme.Accent, 5);
                break;
            case Step.Done:
                bool fault = AnyFault();
                stepCard.Show(4, "5 / 5", fault ? "绝缘测试完成 · 不合格" : "绝缘测试完成 · 合格",
                    fault ? "存在绝缘阻值异常的测点" : "各测点绝缘阻值均正常",
                    fault ? UITheme.Bad : UITheme.Good, 5);
                break;
        }
    }

    /// <summary>
    /// 按住摇柄就一直摇：转速平滑升到标准 120 r/min，松手后慢慢停转。
    /// （不是"点一下转一格"，按住不放可以持续摇。）
    /// </summary>
    void UpdateCrank()
    {
        if (crank == null || cam == null) return;
        if (InteractionLock.Locked) crankHeld = false;

        if (PointerCompat.PressedThisFrame && IsPointerOnCrank() && !IsPointerOnClip())
        {
            if (crankMode == CrankMode.Toggle) crankOn = !crankOn;   // 点一下开，再点一下停
            else crankHeld = true;
        }

        if (crankMode == CrankMode.Hold && (PointerCompat.ReleasedThisFrame || PointerCompat.Canceled))
            crankHeld = false;

        bool wantSpin = crankMode == CrankMode.Toggle ? crankOn : crankHeld;

        float targetSpeed = wantSpin ? TargetDegPerSec : 0f;
        float span = wantSpin ? Mathf.Max(0.05f, spinUpSeconds) : Mathf.Max(0.05f, spinDownSeconds);
        float rate = TargetDegPerSec / span;
        angularSpeed = Mathf.MoveTowards(angularSpeed, targetSpeed, rate * Time.deltaTime);

        // Unity 里 +Z 是逆时针，顺时针要取负
        float dir = crankClockwise ? -1f : 1f;
        crankAngle = Mathf.Repeat(crankAngle + dir * angularSpeed * Time.deltaTime, 360f);
        ApplyCrankRotation();
        cranking = wantSpin;
    }

    /// <summary>
    /// 摇柄绕竖直轴（Y）转动：握把在画面里随摇臂左右摆动，
    /// 转到正对/背对镜头时摇臂按透视缩短；握把始终保持竖直，只平移不旋转。
    /// </summary>
    void ApplyCrankRotation()
    {
        if (crankArm == null || crankGrip == null) return;

        float th = crankAngle * Mathf.Deg2Rad;
        float cs = Mathf.Cos(th);
        float sn = Mathf.Sin(th);

        // 绕 Y 轴旋转的屏幕投影：x 按 cos 伸缩，y 基本不变；略加纵深摆动更立体
        Vector2 p = new Vector2(crankRest.x * cs, crankRest.y + crankDepthAmp * sn);

        // 握把始终竖直；转到镜头这一侧时略微放大
        float gs = crankPartScale * (1f + 0.06f * sn);
        crankGrip.localPosition = new Vector3(p.x, p.y, 0f);
        crankGrip.localRotation = Quaternion.identity;
        crankGrip.localScale = new Vector3(gs, gs, 1f);

        // 摇臂从轴心指向握把，长度就是投影后的距离
        crankArm.localPosition = Vector3.zero;
        crankArm.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg);
        crankArm.localScale = new Vector3(p.magnitude, crankPartScale * (1f + 0.04f * sn), 1f);

        // 转到轴后时被轴座压住，转到轴前时压住轴座
        int order = body != null ? body.sortingOrder : 0;
        bool behind = sn < 0f;
        if (crankGripSr != null) crankGripSr.sortingOrder = order + (behind ? 2 : 3);
        if (crankHubSr != null) crankHubSr.sortingOrder = order + (behind ? 3 : 2);
    }

    /// <summary>标准转速换算成角速度（120 r/min → 720 °/s）</summary>
    float TargetDegPerSec => Mathf.Max(1f, targetRpm) * 360f / 60f;

    /// <summary>判定有效摇表的最小角速度</summary>
    float MinSpinSpeed => TargetDegPerSec * Mathf.Clamp01(minSpinRatio);

    /// <summary>当前转速（转/分钟）</summary>
    public float CurrentRpm => CrankSpeed * 60f / 360f;

    bool IsPointerOnCrank()
    {
        Vector3 hubPos = crankPivot != null ? crankPivot.position : crank.position;
        Vector3 w = ScreenToWorld(PointerCompat.Screen, hubPos.z);
        if (crankPivot != null && Vector2.Distance(w, hubPos) <= 0.90f) return true;
        if (crankGripSr != null)
        {
            Bounds b = crankGripSr.bounds;
            if (w.x >= b.min.x && w.x <= b.max.x && w.y >= b.min.y && w.y <= b.max.y) return true;
        }
        return crankPivot == null && crank != null && Vector2.Distance(w, crank.position) <= 0.55f;
    }

    bool IsPointerOnClip()
    {
        if (redClip == null || blackClip == null) return false;
        Vector3 p = redClip.transform.position;
        Vector3 w = ScreenToWorld(PointerCompat.Screen, p.z);
        return Vector2.Distance(w, p) <= 0.3f || Vector2.Distance(w, blackClip.transform.position) <= 0.3f;
    }

    float PointerAngleTo(Vector3 world)
    {
        Vector3 p = ScreenToWorld(PointerCompat.Screen, world.z);
        Vector2 d = new Vector2(p.x - world.x, p.y - world.y);
        return Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
    }

    Vector3 ScreenToWorld(Vector2 screen, float z)
    {
        Vector3 p = screen;
        p.z = cam.WorldToScreenPoint(new Vector3(0f, 0f, z)).z;
        return cam.ScreenToWorldPoint(p);
    }

    void UpdateLeads()
    {
        if (redClip == null || blackClip == null) return;

        Vector3 center = body.bounds.center;
        Vector3 redTerm = center + new Vector3(redTerminalOffset.x, redTerminalOffset.y, 0f);
        Vector3 blackTerm = center + new Vector3(blackTerminalOffset.x, blackTerminalOffset.y, 0f);

        redWired = Vector2.Distance(redClip.transform.position, redTerm) <= terminalRadius;
        blackWired = Vector2.Distance(blackClip.transform.position, blackTerm) <= terminalRadius;

        twoClipsDistance = Vector2.Distance(redClip.transform.position, blackClip.transform.position);

        // 导线到达端子和线夹之间会稍微抬高，避免与表体重叠
        if (redWire != null) redWire.sortingOrder = WireOrder;
        if (blackWire != null) blackWire.sortingOrder = WireOrder;
    }

    // ---------------------------------------------------------------- 判定

    void UpdateStep()
    {
        bool spinning = CrankSpeed >= MinSpinSpeed;

        if (step == Step.Wiring)
        {
            if (BothWired)
            {
                step = Step.OpenTest;
                toast?.Show("兆欧表接线完成",
                    "② 开路试验：两条线分开，点一下摇柄开始摇（再点一下停），指针应指到 ∞", UITheme.Good, 5f);
                return;
            }
            if (TryDirectMeasure(spinning)) return;
            return;
        }

        if (step == Step.Insulation)
        {
            UpdateInsulation(spinning);
            return;
        }

        if (step == Step.OpenTest || step == Step.ShortTest)
        {
            if (TryDirectMeasure(spinning)) return;
        }

        if (!spinning) return;

        if (step == Step.OpenTest)
        {
            if (IsShorted)
            {
                if (!wrongOrderHinted)
                {
                    wrongOrderHinted = true;
                    toast?.Show("这是短路状态", "开路试验要求两条线分开；先把两个线夹拉开再摇", UITheme.Warn, 3.5f);
                }
                return;
            }
            step = Step.ShortTest;
            toast?.Show("开路试验通过 · 指针 ∞",
                "③ 短路试验：把两个线夹夹在一起（短接），再摇动摇柄，指针应指到 0", UITheme.Good, 5f);
            return;
        }

        if (step == Step.ShortTest)
        {
            if (IsShorted)
            {
                if (measures.Count > 0)
                {
                    step = Step.Insulation;
                    toast?.Show("兆欧表自检通过 · ∞ / 0 都正常",
                        "④ 测三相电机绝缘：把红黑线夹分别夹到电路图的测点上，摇表稳定 1 秒自动记录（V-地、W-V、W-U、V-U）",
                        UITheme.Good, 7f);
                }
                else
                {
                    step = Step.Done;
                    toast?.Show("短路试验通过 · 指针 0",
                        "开路 ∞、短路 0 都正常，兆欧表完好可用", UITheme.Good, 5f);
                }
            }
            else if (!shortHinted)
            {
                shortHinted = true;
                toast?.Show("还没短接", "把红黑两个线夹夹在一起，再摇动摇柄", UITheme.Warn, 3.5f);
            }
        }
    }

    /// <summary>线夹直接夹到电路图测点上并摇表时，跳过使用前检查直接进入绝缘测量</summary>
    bool TryDirectMeasure(bool spinning)
    {
        if (!spinning || measures.Count == 0) return false;
        if (IsShorted || CurrentMeasurePair() == null) return false;

        step = Step.Insulation;
        toast?.Show("直接开始绝缘测量",
            "已跳过使用前检查；摇表稳定 1 秒会自动记录当前测点的绝缘电阻", UITheme.AccentLight, 5f);
        return true;
    }

    /// <summary>三相电机绝缘测量：转速达标、线夹落在某对测点上且稳定一段时间后记录读数</summary>
    void UpdateInsulation(bool spinning)
    {
        if (!spinning)
        {
            recordTimer = 0f;
            noPairTime = 0f;
            return;
        }

        MeasureItem pair = IsShorted ? null : CurrentMeasurePair();
        if (pair == null || pair.done)
        {
            recordTimer = 0f;
            if (pair == null && !IsShorted)
            {
                noPairTime += Time.deltaTime;
                if (!recordHintShown && noPairTime >= 2.5f)
                {
                    recordHintShown = true;
                    toast?.Show("还没接对测点",
                        "把红黑两个线夹分别夹到 U/V/W 测点或接地圆点上，再摇表", UITheme.Warn, 4f);
                }
            }
            return;
        }

        noPairTime = 0f;
        recordTimer += Time.deltaTime;
        if (recordTimer < Mathf.Max(0.2f, recordSeconds)) return;

        recordTimer = 0f;
        pair.done = true;

        bool fault = IsFault(pair);
        toast?.Show("已记录 " + pair.label + " 绝缘电阻",
            "读数 " + ValueText(pair.mohm) + " MΩ" + (fault ? " · 绝缘异常" : " · 绝缘正常"),
            fault ? UITheme.Bad : UITheme.Good, 4f);

        if (AllRequiredDone()) ShowVerdict();
    }

    void ShowVerdict()
    {
        step = Step.Done;

        MeasureItem bad = null;
        for (int i = 0; i < measures.Count; i++)
            if (measures[i].done && IsFault(measures[i])) { bad = measures[i]; break; }

        if (bad != null)
        {
            toast?.Show("绝缘测试完成 · 不合格",
                bad.label + " 绝缘电阻为 " + ValueText(bad.mohm) + " MΩ，低于 " + passMohm +
                " MΩ，判定电机绝缘不合格", UITheme.Bad, 7f);
        }
        else
        {
            toast?.Show("绝缘测试完成 · 合格",
                "各测点绝缘电阻均正常，判定电机绝缘合格", UITheme.Good, 7f);
        }
    }

    void UpdateNeedle()
    {
        if (needlePivot == null || needleSr == null) return;

        // 真实手摇表：摇够转速指针才摆到位并显示读数；静止时指针自由垂落、无读数
        bool spinning = CrankSpeed >= MinSpinSpeed;
        float target;
        string r;

        if (step == Step.Insulation || step == Step.Done)
        {
            // 测量阶段按所夹测点显示对应阻值；线夹悬空视为开路 → ∞
            MeasureItem pair = IsShorted ? null : CurrentMeasurePair();
            float mohm = IsShorted ? 0f : (pair != null ? pair.mohm : float.NegativeInfinity);
            target = spinning ? MohmToAngle(mohm) : 0f;
            r = spinning ? (IsShorted ? "0" : (pair != null ? ValueText(pair.mohm) : "∞")) : "—";
        }
        else
        {
            target = spinning ? (IsShorted ? zeroAngle : infinityAngle) : 0f;
            r = spinning ? (IsShorted ? "0" : "∞") : "—";
        }

        needleAngle = Mathf.Lerp(needleAngle, target, 1f - Mathf.Exp(-needleFollow * Time.deltaTime));
        needlePivot.localRotation = Quaternion.Euler(0f, 0f, needleAngle);

        if (readingText != null && r != reading)
        {
            reading = r;
            readingText.text = r;
        }

        if (rpmText != null)
        {
            string s = Mathf.RoundToInt(CurrentRpm) + " r/min";
            if (rpmText.text != s) rpmText.text = s;
        }
    }

    // ---------------------------------------------------------------- 重置

    /// <summary>重置整个兆欧表检查（供场景重置面板调用）</summary>
    public void ResetFlow()
    {
        step = Step.Wiring;
        redWired = blackWired = false;
        hintShown = false;
        shortHinted = false;
        wrongOrderHinted = false;
        recordHintShown = false;
        recordTimer = 0f;
        noPairTime = 0f;
        for (int i = 0; i < measures.Count; i++) measures[i].done = false;
        angularSpeed = 0f;
        cranking = false;
        crankHeld = false;
        crankOn = false;
        crankAngle = 0f;
        needleAngle = 0f;
        reading = "—";

        if (crankPivot != null) crankPivot.localRotation = Quaternion.identity;
        else if (crank != null) crank.localRotation = Quaternion.identity;
        ApplyCrankRotation();
        if (readingText != null) readingText.text = "—";

        if (body != null && redClip != null && blackClip != null)
        {
            Vector3 center = body.bounds.center;
            redClip.transform.position = center + new Vector3(redClipStartOffset.x, redClipStartOffset.y, 0f);
            blackClip.transform.position = center + new Vector3(blackClipStartOffset.x, blackClipStartOffset.y, 0f);
        }

        stepCard?.Reopen();
        toast?.Show("兆欧表已重置", "① 先把红黑两条测试线接到表体端子上", UITheme.AccentLight, 4f);
    }
}
