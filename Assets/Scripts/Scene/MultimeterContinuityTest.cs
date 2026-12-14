using ClimbPole;
using UnityEngine;

/// <summary>
/// 万用表通断（蜂鸣）档自检：把红、黑表笔的笔尖碰到一起，
/// 两支表笔通过万用表内部构成回路 → 发出蜂鸣声，说明表笔和万用表都是好的。
/// 判定用两个笔尖的世界坐标距离，带松开迟滞，避免在临界点反复响。
/// </summary>
[DisallowMultipleComponent]
public class MultimeterContinuityTest : MonoBehaviour
{
    [Header("表笔")]
    public ProbeDrag2D redProbe;
    public ProbeDrag2D blackProbe;

    [Tooltip("旋钮：只有转到蜂鸣档才允许通断蜂鸣；留空＝不设门槛")]
    public MultimeterDial dial;

    [Header("接触判定")]
    [Tooltip("两个笔尖距离小于该值即视为短接（世界单位）")]
    public float connectDistance = 0.28f;

    [Tooltip("已经短接后，拉开到该距离才算分开（迟滞，防止临界点反复响）")]
    public float releaseDistance = 0.55f;

    [Header("蜂鸣")]
    [Tooltip("蜂鸣频率（Hz），通断档一般是 2kHz 左右")]
    public float beepFrequency = 2000f;

    [Range(0f, 1f)] public float volume = 0.3f;

    [Header("提示")]
    [Tooltip("提示条 Canvas 排序层级")]
    public int canvasSortingOrder = 300;

    [Tooltip("提示停留秒数")]
    public float toastSeconds = 2.6f;

    [Header("电压测量（通断测试完成后解锁）")]
    [Tooltip("AC 电路图渲染器（留空则按名字 简单串联回路_AC 自动找）")]
    public SpriteRenderer acCircuit;
    [Tooltip("DC 电路图渲染器（留空则按名字 简单串联回路_DC 自动找）")]
    public SpriteRenderer dcCircuit;
    [Tooltip("万用表表身，用来摆读数屏（留空按名字 数字万用表_抠图_0 找）")]
    public SpriteRenderer meterBody;

    [Tooltip("量 AC 电路要求的档位名，必须与旋钮档位表一致")]
    public string acGearName = "交流电压 V~";
    [Tooltip("量 DC 电路要求的档位名")]
    public string dcGearName = "直流电压 V=";
    [Tooltip("AC 电路测量读数")]
    public string acVoltText = "220.0 V";
    [Tooltip("DC 电路测量读数")]
    public string dcVoltText = "12.0 V";

    [Tooltip("读数屏中心相对表身中心的偏移（世界单位）")]
    public Vector2 lcdOffset = new Vector2(-0.03f, 1.87f);
    [Tooltip("读数屏尺寸（世界单位）")]
    public Vector2 lcdSize = new Vector2(1.77f, 0.80f);
    [Tooltip("读数字号（世界单位 ≈ 字号×fontSize/10）")]
    public float lcdCharSize = 0.075f;

    [Header("接触点标记")]
    [Tooltip("笔尖碰到电路图时在接触位置显示的圆点直径（世界单位）")]
    public float contactDotSize = 0.25f;

    [Header("电路图接线点")]
    [Tooltip("接线点在电路图内的归一化位置（0~1，左下为原点），只标电源两端")]
    public Vector2[] junctionPoints = new Vector2[]
    {
        new Vector2(0.210f, 0.609f),   // 电池上端
        new Vector2(0.210f, 0.381f),   // 电池下端
    };
    [Tooltip("接线点圆点直径（世界单位）")]
    public float junctionDotSize = 0.24f;

    /// <summary>当前红黑表笔是否短接（蜂鸣中）</summary>
    public bool Connected { get; private set; }

    /// <summary>通断测试是否已完成（已成功蜂鸣过）</summary>
    public bool ContinuityPassed { get; private set; }

    /// <summary>是否已进入第二阶段：电压测量</summary>
    public bool VoltagePhase { get; private set; }

    /// <summary>AC / DC 电路电压是否已量到</summary>
    public bool AcMeasured { get; private set; }
    public bool DcMeasured { get; private set; }

    AudioSource source;
    SceneToast toast;
    SceneStepCard stepCard;
    bool ready;
    bool wrongRangeHinted;
    bool hintPre;

    // 电压阶段内部状态
    SpriteRenderer lcdBg;
    TextMesh lcdText;
    SpriteRenderer dotRed, dotBlack;
    static Sprite circleRed, circleBlack;
    SpriteRenderer[][] junctionDots;   // [0]=AC、[1]=DC 两张卡各一套接线点
    static Sprite junctionSprite;
    string lcdShown = "";
    bool hintAc, hintDc, completionToasted;
    static Sprite quadSprite;

    void Start()
    {
        BuildAudio();
        FindCircuitRefs();
        BuildLcd();
        BuildContacts();
        BuildJunctions();
        toast = SceneToast.Create(transform, canvasSortingOrder);
        stepCard = SceneStepCard.Create(transform, canvasSortingOrder + 10, 2);
        ready = true;

        if (redProbe != null && blackProbe != null)
            toast.Show("万用表通断测试", "先把旋钮转到蜂鸣档，再把红黑表笔笔尖碰到一起", UITheme.AccentLight, 3.5f);
    }

    void FindCircuitRefs()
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
        if (meterBody == null)
        {
            var go = GameObject.Find("数字万用表_抠图_0");
            if (go != null) meterBody = go.GetComponent<SpriteRenderer>();
        }
    }

    void OnDisable()
    {
        if (source != null) source.Stop();
    }

    /// <summary>重置万用表测试：通断、电压、读数、提示全部回到开场（供场景重置面板调用）</summary>
    public void ResetTest()
    {
        Connected = false;
        ContinuityPassed = false;
        VoltagePhase = false;
        AcMeasured = false;
        DcMeasured = false;

        ready = true;
        wrongRangeHinted = false;
        hintPre = false;
        hintAc = false;
        hintDc = false;
        completionToasted = false;

        if (source != null) source.Stop();

        // 清读数屏
        lcdShown = "";
        if (lcdText != null) lcdText.text = "";
        if (lcdBg != null) lcdBg.enabled = false;

        // 接触点、接线点先藏起来，Update 会按当前状态重新刷新
        if (dotRed != null) dotRed.enabled = false;
        if (dotBlack != null) dotBlack.enabled = false;
        if (junctionDots != null)
            for (int i = 0; i < junctionDots.Length; i++)
                SetJunctions(junctionDots[i], false);
        stepCard?.Reopen();
    }

    void Update()
    {
        if (!ready) return;
        UpdateStepCard();
        if (redProbe == null || blackProbe == null) return;

        RefreshContacts();
        RefreshJunctions();

        float d = Vector3.Distance(redProbe.Tip.position, blackProbe.Tip.position);
        bool touch = Connected ? d <= releaseDistance : d <= connectDistance;

        // 规程门槛：旋钮不在蜂鸣档时短接也不响，提示先换档
        if (touch && dial != null && !dial.ContinuityEnabled)
        {
            if (!wrongRangeHinted)
            {
                wrongRangeHinted = true;
                toast.Show("档位不对", "先把旋钮转到 Ω))) 蜂鸣档，再碰表笔笔尖", UITheme.Warn, 2.6f);
            }
            touch = false;
        }
        if (d > releaseDistance) wrongRangeHinted = false;

        if (touch != Connected) SetConnected(touch);

        if (VoltagePhase)
        {
            hintPre = false;
            UpdateVoltage();
        }
        else
        {
            // 电压阶段还没解锁就把两笔搭上电路图：原本毫无反馈，这里给一次引导
            bool onCircuit =
                (InBounds(acCircuit, redProbe.Tip.position) && InBounds(acCircuit, blackProbe.Tip.position)) ||
                (InBounds(dcCircuit, redProbe.Tip.position) && InBounds(dcCircuit, blackProbe.Tip.position));
            if (onCircuit && !hintPre)
            {
                hintPre = true;
                if (!ContinuityPassed)
                    toast.Show("还不能测电压", "先完成通断测试：旋钮转到蜂鸣档，红黑表笔尖碰一下", UITheme.Warn, 3.5f);
                else
                    toast.Show("先分开表笔", "通断测试已通过，把两笔分开后再去量电路电压", UITheme.Warn, 3.5f);
            }
            else if (!onCircuit) hintPre = false;
        }
    }

    void UpdateStepCard()
    {
        if (stepCard == null) return;

        if (Connected && !VoltagePhase)
        {
            stepCard.Show(0, "1 / 4", "保持短接，确认蜂鸣",
                "听到蜂鸣后分开红黑表笔", UITheme.Good, 4);
        }
        else if (!ContinuityPassed)
        {
            stepCard.Show(0, "1 / 4", "先把旋钮转到蜂鸣档",
                "再将红黑表笔笔尖碰到一起", UITheme.Accent, 4);
        }
        else if (!VoltagePhase)
        {
            stepCard.Show(0, "1 / 4", "通断已通过，分开表笔",
                "分开红黑表笔后进入电压测量", UITheme.Good, 4);
        }
        else if (!AcMeasured)
        {
            stepCard.Show(1, "2 / 4", "测量 AC 电路电压",
                "转到 V~ 档，把表笔接到交流电路两端", UITheme.Accent, 4);
        }
        else if (!DcMeasured)
        {
            stepCard.Show(2, "3 / 4", "测量 DC 电路电压",
                "转到 V= 档，把表笔接到直流电路两端", UITheme.Accent, 4);
        }
        else
        {
            stepCard.Show(3, "4 / 4", "通断与电压测试完成",
                "AC、DC 两个电路均已测量完毕", UITheme.Good, 4);
        }
    }

    void SetConnected(bool on)
    {
        Connected = on;

        if (on)
        {
            ContinuityPassed = true;
            if (source != null) source.Play();
            if (toast != null)
                toast.Show("通断测试 · 已短接", "蜂鸣器响 → 红黑表笔与万用表正常", UITheme.Good, toastSeconds);
        }
        else if (ContinuityPassed && !VoltagePhase)
        {
            // 测试完成：短接蜂鸣过后再分开 → 进入第二阶段
            if (source != null) source.Stop();
            VoltagePhase = true;
            if (toast != null)
                toast.Show("通断测试完成 · 下一步",
                    "把旋钮调到电压档，用红黑表笔去量 AC、DC 两个电路图的电压", UITheme.AccentLight, 4.5f);
        }
        else
        {
            if (source != null) source.Stop();
            if (toast != null)
                toast.Show("通断测试 · 已断开", "表笔分开，蜂鸣停止", UITheme.Muted, 1.6f);
        }
    }

    // ---------------------------------------------------------------- 电压测量

    void UpdateVoltage()
    {
        if (AcMeasured && DcMeasured) { TryShowReading(); return; }

        bool onAc = InBounds(acCircuit, redProbe.Tip.position) && InBounds(acCircuit, blackProbe.Tip.position);
        bool onDc = InBounds(dcCircuit, redProbe.Tip.position) && InBounds(dcCircuit, blackProbe.Tip.position);

        if (onAc) AcMeasured = Measure(AcMeasured, acGearName, acVoltText, "AC 电路", ref hintAc);
        else hintAc = false;

        if (onDc) DcMeasured = Measure(DcMeasured, dcGearName, dcVoltText, "DC 电路", ref hintDc);
        else hintDc = false;

        if (AcMeasured && DcMeasured && !completionToasted)
        {
            completionToasted = true;
            toast.Show("电压测量完成",
                "AC、DC 两个电路图的电压都量完了，通断与电压测试全部通过", UITheme.Good, 5f);
        }
    }

    bool Measure(bool measured, string gearName, string reading, string which, ref bool hintLatched)
    {
        bool gearOk = dial == null || dial.CurrentName == gearName;

        if (!gearOk)
        {
            if (!hintLatched)
            {
                hintLatched = true;
                toast.Show("档位不对 · " + which,
                    "旋钮先调到 " + gearName + " 档，再用表笔量", UITheme.Warn, 3f);
            }
            return measured;
        }

        SetLcd(reading);
        if (!measured)
        {
            measured = true;
            toast.Show(which + " · 电压 " + reading, "档位正确，表笔在电路图上 → 读数保持", UITheme.Good, 3.5f);
        }
        return true;
    }

    /// <summary>两点都已量过：表笔再搭上对应电路时把读数刷新回屏幕</summary>
    void TryShowReading()
    {
        if (InBounds(acCircuit, redProbe.Tip.position) && InBounds(acCircuit, blackProbe.Tip.position))
            SetLcd(acVoltText);
        else if (InBounds(dcCircuit, redProbe.Tip.position) && InBounds(dcCircuit, blackProbe.Tip.position))
            SetLcd(dcVoltText);
    }

    static bool InBounds(SpriteRenderer sr, Vector3 p)
    {
        if (sr == null) return false;
        Bounds b = sr.bounds;
        return p.x >= b.min.x && p.x <= b.max.x && p.y >= b.min.y && p.y <= b.max.y;
    }

    // ---------------------------------------------------------------- 读数屏

    void BuildLcd()
    {
        if (lcdText != null) return;

        Bounds b = meterBody != null ? meterBody.bounds : new Bounds();
        Vector3 center = meterBody != null
            ? b.center + new Vector3(lcdOffset.x, lcdOffset.y, 0f)
            : new Vector3(0f, 1f, -1f);
        int order = 205; // 表身之上、提示条（300）之下

        var bgGo = new GameObject("万用表读数_底");
        lcdBg = bgGo.AddComponent<SpriteRenderer>();
        lcdBg.sprite = GetQuad();
        lcdBg.color = new Color(0f, 0f, 0f, 1f); // 必须不透明，否则原屏数字会透出来
        lcdBg.sortingOrder = order;
        bgGo.transform.position = center;
        bgGo.transform.localScale = new Vector3(lcdSize.x, lcdSize.y, 1f);
        lcdBg.enabled = false;

        var tGo = new GameObject("万用表读数_字");
        lcdText = tGo.AddComponent<TextMesh>();
        lcdText.font = UITheme.Font;
        lcdText.fontSize = 46;
        lcdText.characterSize = lcdCharSize;
        lcdText.anchor = TextAnchor.MiddleCenter;
        lcdText.alignment = TextAlignment.Center;
        lcdText.fontStyle = FontStyle.Bold;
        lcdText.text = "";
        lcdText.color = UITheme.Text;
        var mr = tGo.GetComponent<MeshRenderer>();
        mr.sharedMaterial = lcdText.font.material;
        mr.sortingOrder = order + 1;
        tGo.transform.position = center + new Vector3(0f, 0.10f, 0f); // 动态字体视觉中心略偏下，上抬修正
    }

    void SetLcd(string v)
    {
        if (lcdText == null) BuildLcd();
        if (lcdText == null) return;
        if (lcdShown == v) return;
        lcdShown = v;
        lcdText.text = v;
        if (lcdBg != null) lcdBg.enabled = true;
    }

    /// <summary>1×1 世界单位白色方块，做读数屏底板</summary>
    static Sprite GetQuad()
    {
        if (quadSprite != null) return quadSprite;
        var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
        var px = new Color32[16];
        for (int i = 0; i < 16; i++) px[i] = Color.white;
        tex.SetPixels32(px);
        tex.Apply();
        quadSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4);
        return quadSprite;
    }

    // ---------------------------------------------------------------- 接触点标记

    void BuildContacts()
    {
        if (dotRed == null) dotRed = NewDot("接触点_红", GetCircle(true));
        if (dotBlack == null) dotBlack = NewDot("接触点_黑", GetCircle(false));
    }

    SpriteRenderer NewDot(string name, Sprite circle)
    {
        var go = new GameObject(name);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = circle;
        sr.sortingOrder = 5;        // 电路图(0)之上、表笔(10)之下：点贴在笔尖下方
        sr.enabled = false;
        go.transform.localScale = Vector3.one * contactDotSize;
        return sr;
    }

    /// <summary>笔尖落在任一电路图范围内 → 在该笔尖位置亮出接触点，离开则隐藏</summary>
    void RefreshContacts()
    {
        if (dotRed == null) BuildContacts();
        RefreshDot(dotRed, redProbe.Tip.position);
        RefreshDot(dotBlack, blackProbe.Tip.position);
    }

    void RefreshDot(SpriteRenderer dot, Vector3 tip)
    {
        if (dot == null) return;
        bool on = InBounds(acCircuit, tip) || InBounds(dcCircuit, tip);
        if (on)
        {
            dot.transform.position = tip;
            if (!dot.enabled) dot.enabled = true;
        }
        else if (dot.enabled) dot.enabled = false;
    }

    /// <summary>圆形贴图：实色内盘 + 白色描边（深色线路上也能看出边界）</summary>
    static Sprite GetCircle(bool red)
    {
        if (red && circleRed != null) return circleRed;
        if (!red && circleBlack != null) return circleBlack;

        const int n = 64;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        var px = new Color32[n * n];
        float c = (n - 1) * 0.5f;
        float rOut = n * 0.5f - 1f;
        float rRing = rOut - 7f;
        Color32 fill = red ? new Color32(235, 60, 50, 255) : new Color32(30, 30, 36, 255);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c));
                int i = y * n + x;
                if (d > rOut) px[i] = new Color32(255, 255, 255, 0);
                else if (d > rRing) px[i] = new Color32(255, 255, 255, 255);          // 白描边
                else px[i] = d > rRing - 1.5f ? new Color32(255, 255, 255, 128) : fill; // 内盘（与描边间柔边）
            }
        tex.SetPixels32(px);
        tex.Apply();
        var s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        if (red) circleRed = s; else circleBlack = s;
        return s;
    }

    // ---------------------------------------------------------------- 电路图接线点

    void BuildJunctions()
    {
        if (junctionDots != null) return;
        junctionDots = new SpriteRenderer[2][];
        junctionDots[0] = BuildJunctionSet("接线点_AC", acCircuit);
        junctionDots[1] = BuildJunctionSet("接线点_DC", dcCircuit);
    }

    SpriteRenderer[] BuildJunctionSet(string prefix, SpriteRenderer card)
    {
        var arr = new SpriteRenderer[junctionPoints.Length];
        for (int i = 0; i < arr.Length; i++)
        {
            var go = new GameObject(prefix + "_" + i);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = GetJunction();
            sr.sortingOrder = 4;    // 电路图(0)之上、笔尖接触点(5)之下
            sr.enabled = false;
            go.transform.localScale = Vector3.one * junctionDotSize;
            if (card != null)
            {
                Bounds b = card.bounds;
                Vector2 p = junctionPoints[i];
                go.transform.position = new Vector3(b.min.x + p.x * b.size.x, b.min.y + p.y * b.size.y, 0f);
            }
            arr[i] = sr;
        }
        return arr;
    }

    /// <summary>电压阶段开始后，未测的电路图显示接线点；量完则隐藏</summary>
    void RefreshJunctions()
    {
        if (junctionDots == null) return;
        SetJunctions(junctionDots[0], VoltagePhase && !AcMeasured);
        SetJunctions(junctionDots[1], VoltagePhase && !DcMeasured);
    }

    static void SetJunctions(SpriteRenderer[] arr, bool on)
    {
        for (int i = 0; i < arr.Length; i++)
            if (arr[i] != null && arr[i].enabled != on) arr[i].enabled = on;
    }

    /// <summary>接线点圆形贴图：橙色内盘 + 白描边，白底电路上也醒目</summary>
    static Sprite GetJunction()
    {
        if (junctionSprite != null) return junctionSprite;
        const int n = 64;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        var px = new Color32[n * n];
        float c = (n - 1) * 0.5f;
        float rOut = n * 0.5f - 1f;
        float rRing = rOut - 7f;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c));
                int i = y * n + x;
                if (d > rOut) px[i] = new Color32(255, 255, 255, 0);
                else if (d > rRing) px[i] = new Color32(255, 255, 255, 255);
                else px[i] = d > rRing - 1.5f ? new Color32(255, 255, 255, 128) : new Color32(255, 158, 40, 255);
            }
        tex.SetPixels32(px);
        tex.Apply();
        junctionSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        return junctionSprite;
    }

    // ---------------------------------------------------------------- 蜂鸣音

    void BuildAudio()
    {
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = true;
        source.volume = volume;
        source.spatialBlend = 0f;
        source.clip = MakeBeep(beepFrequency);
    }

    /// <summary>生成一段整周期的正弦波：循环播放时首尾相接，不会有咔哒声</summary>
    AudioClip MakeBeep(float hz)
    {
        const int rate = 44100;

        int cycles = Mathf.Max(1, Mathf.RoundToInt(hz * 0.1f));  // 0.1 秒内的完整周期数
        int samples = Mathf.RoundToInt(rate * cycles / Mathf.Max(1f, hz));

        var clip = AudioClip.Create("通断蜂鸣", samples, 1, rate, false);
        var data = new float[samples];
        for (int i = 0; i < samples; i++)
            data[i] = Mathf.Sin(2f * Mathf.PI * cycles * i / samples) * 0.35f;
        clip.SetData(data, 0);
        return clip;
    }
}
