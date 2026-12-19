using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 安全标志大挑战 —— 三模式版本
///   1) 标志抢答（经典限时答题）
///   2) 工位装配（策略：按工位情境从标志架挑 3 个正确标志挂上）
///   3) 天降特训（街机：标志从天而降，按 1-4 投入对应类别槽）
/// 全部 UI 运行时代码搭建；题库 Resources/signs.json，图片 Resources/SafetySigns/。
/// </summary>
public class SafetySignGame : MonoBehaviour
{
    // ---------- 数据 ----------
    [System.Serializable]
    public class SignEntry
    {
        public string file;
        public string name;
        public string cat;
        public string tip;
    }

    [System.Serializable]
    public class SignDb
    {
        public SignEntry[] signs;
    }

    [System.Serializable]
    public class SignCropEntry
    {
        public string file;
        public float textTop;
    }

    [System.Serializable]
    public class SignCropDb
    {
        public SignCropEntry[] entries;
    }

    public class Scenario
    {
        public string title;
        public string desc;
        public string[] req;   // 三个正确标志名
        public string why;     // 解析
        public Scenario(string t, string d, string[] r, string w)
        {
            title = t; desc = d; req = r; why = w;
        }
    }

    public class FallingSign
    {
        public GameObject go;
        public RectTransform rt;
        public Image img;
        public int cat;          // 0禁止 1警告 2指令 3提示
        public float x;
        public float y;
        public float speed;
        public int state;        // 0下落 1捕获动画中
        public float scale = 1f;
    }

    enum Mode { Menu, Quiz, Loadout, Falling }

    const int QuizRounds = 10;
    const float QuizTimeLimit = 10f;
    const int LoadoutRounds = 8;
    static readonly string[] CatKeys = { "禁止", "警告", "指令", "提示" };

    // ---------- 共享字段 ----------
    readonly System.Random rng = new System.Random();
    List<SignEntry> db;
    Dictionary<string, SignEntry> byName;
    Dictionary<string, Sprite> spriteCache;
    Dictionary<string, float> cropTopByFile;
    Dictionary<string, Sprite> quizSpriteCache;
    LocalChat aiChat;
    bool aiExplainPending;
    int aiExplainRound;
    Scenario[] scenarios;

    Font font;
    Canvas canvas;
    Camera uiCam;
    Mode mode = Mode.Menu;

    // ---------- 面板 ----------
    GameObject menuPanel, quizPanel, loadoutPanel, fallingPanel, resultPanel;

    // ---------- 抢答模式字段 ----------
    Text quizRoundText, quizScoreText, quizStreakText, quizTimerText;
    Image quizTimerBar, quizSignImage, quizCatBadge;
    Text quizCatBadgeText, quizFeedbackText, quizTipText;
    Text quizResultScoreText, quizResultDetailText, quizResultRankText;
    readonly Button[] quizOptionBtns = new Button[4];
    readonly Text[] quizOptionTexts = new Text[4];
    readonly Image[] quizOptionBgs = new Image[4];
    Button quizNextBtn;
    int quizRound, quizScore, quizCorrectCount, quizStreak, quizBestStreak;
    List<SignEntry> quizQueue;
    SignEntry quizCurrent;
    int quizCorrectIdx;
    float quizTimeLeft;
    bool quizAwaitingAnswer, quizAwaitingNext;

    // ---------- 工位装配字段 ----------
    Text loRoundText, loScoreText, loScenarioTitle, loScenarioDesc;
    Text loFeedbackText, loWhyText, loResultScoreText, loResultDetailText, loResultRankText;
    readonly Image[] loSlotBgs = new Image[3];
    readonly Image[] loSlotImgs = new Image[3];
    readonly Button[] loSlotBtns = new Button[3];
    readonly Button[] loShelfBtns = new Button[8];
    readonly Image[] loShelfImgs = new Image[8];
    readonly Text[] loShelfTexts = new Text[8];
    Button loSubmitBtn, loNextBtn;
    SignEntry[] loSlots = new SignEntry[3];
    SignEntry[] loShelf = new SignEntry[8];
    Scenario loCurrent;
    int loRound, loScore, loCorrectRounds, loLastGain;

    // ---------- 天降特训字段 ----------
    Text faScoreText, faComboText, faLivesText, faResultScoreText, faResultDetailText, faResultRankText;
    Image faCatchLine;
    readonly Image[] faBinImgs = new Image[4];
    readonly Color[] faBinBase = new Color[4];
    readonly float[] faBinFlash = new float[4];
    Button faNextBtn;
    readonly List<FallingSign> falling = new List<FallingSign>();
    float faSpawnT, faSpawnInterval = 1.4f, faSpeed = 160f, faLineFlash;
    int faScore, faLives, faCombo, faBestCombo, faCaught, faMissed;
    bool faEnded;

    // ---------- 配色 ----------
    static readonly Dictionary<string, Color> CatColor = new Dictionary<string, Color>
    {
        { "禁止", new Color(0.90f, 0.22f, 0.21f) },
        { "警告", new Color(0.98f, 0.82f, 0.12f) },
        { "指令", new Color(0.12f, 0.53f, 0.90f) },
        { "提示", new Color(0.26f, 0.65f, 0.30f) },
    };
    static readonly Color BgColor = new Color(0.13f, 0.15f, 0.20f);
    static readonly Color CardColor = new Color(0.17f, 0.20f, 0.27f);
    static readonly Color BtnColor = new Color(0.23f, 0.28f, 0.38f);
    static readonly Color SlotColor = new Color(0.10f, 0.12f, 0.16f);
    static readonly Color TextColor = new Color(0.92f, 0.94f, 0.97f);
    static readonly Color SubColor = new Color(0.65f, 0.70f, 0.78f);
    static readonly Color OkColor = new Color(0.36f, 0.85f, 0.42f);
    static readonly Color BadColor = new Color(0.95f, 0.36f, 0.30f);

    // ---------- 工位情境库 ----------
    static Scenario[] BuildScenarios()
    {
        return new Scenario[]
        {
            new Scenario("配电柜检修作业",
                "开关已断电并挂牌，检修期间绝不能让它再送电；手部防护和区域警示都要到位。",
                new string[] { "禁止合闸", "必须戴防护手套", "当心触电" },
                "检修挂牌防误送电；防护手套防电弧灼伤；区域警示触电风险。"),
            new Scenario("喷漆车间",
                "密闭喷漆房，有机溶剂气味重，溶剂挥发气体一遇火花就爆。",
                new string[] { "必须戴防毒面具", "必须消除静电", "禁止烟火" },
                "防毒面具防有机溶剂；静电放电火花可引燃溶剂蒸气；明火绝对禁止。"),
            new Scenario("高空作业平台",
                "3 米高的检修平台，下方还有人员走动，工具也别往下掉。",
                new string[] { "必须系安全带", "必须戴安全帽", "当心坠落" },
                "2 米以上必须系安全带高挂低用；安全帽防上下双重伤害；警示坠落风险。"),
            new Scenario("电焊作业点",
                "弧光刺眼、焊烟呛人，环境封闭不通风。",
                new string[] { "必须戴遮光护目镜", "当心弧光", "必须通风" },
                "弧光伤眼必须遮光护目；区域警示弧光辐射；烟尘需强制通风。"),
            new Scenario("配电房巡检",
                "设备外壳要可靠接地，通道口严禁堆物，灭火器材位置要醒目。",
                new string[] { "必须接地", "禁止阻塞", "灭火设备" },
                "接地保障漏电保护；消防通道严禁阻塞；灭火器材定位标识。"),
            new Scenario("电缆井作业",
                "地下有限空间，久未通风，贸然进入可能一口'闷气'。",
                new string[] { "当心有限空间", "当心窒息", "必须通风" },
                "先通风、再检测、后作业；缺氧窒息是有限空间头号杀手。"),
            new Scenario("化学品仓库",
                "强酸强碱分区存放，标签清晰，库内严禁任何火源。",
                new string[] { "当心腐蚀", "当心中毒", "禁止烟火" },
                "腐蚀品警示接触风险；有毒品种类多；火源会引发泄漏灾情。"),
            new Scenario("机加工车间",
                "车床钻床正在运转，袖口手套都是卷入隐患。",
                new string[] { "当心机械伤人", "禁止戴手套", "必须戴防护眼镜" },
                "旋转机械严禁戴手套（会被卷入）；飞屑伤眼需护目镜。"),
            new Scenario("油品库房",
                "桶装汽油柴油，静电就是隐形打火机。",
                new string[] { "禁止吸烟", "必须穿防静电鞋", "禁止放置易燃物" },
                "油库禁烟；防静电鞋导走人体静电；易燃物必须撤离。"),
            new Scenario("雨天户外临时用电",
                "移动电缆盘供电，设备金属外壳必须保护，收工记得断电。",
                new string[] { "当心触电", "必须接地", "必须拔出插头" },
                "雨天触电风险倍增；外壳接地保平安；下班拔插头彻底断电。"),
            new Scenario("蓄电池充电间",
                "充电析出氢气，通风又差，一点火星就炸。",
                new string[] { "当心充电电池", "必须通风", "禁止烟火" },
                "析氢爆炸风险；强制通风排氢；火源绝对禁止。"),
            new Scenario("变频器机房",
                "强磁场设备运行中，植入金属器械的人员进去就是危险。",
                new string[] { "当心磁场", "禁止心脏起搏器者靠近", "禁止携带金属手表或饰物" },
                "强磁场干扰起搏器可致命；金属物品会被磁场吸附飞出。"),
        };
    }

    // ---------- 初始化 ----------
    void Awake()
    {
        // 手机适配：锁定横屏 + 常亮
        Screen.autorotateToPortrait = false;
        Screen.autorotateToPortraitUpsideDown = false;
        Screen.autorotateToLandscapeLeft = true;
        Screen.autorotateToLandscapeRight = true;
        Screen.orientation = ScreenOrientation.AutoRotation;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;

        LoadDb();
        scenarios = BuildScenarios();
        font = Font.CreateDynamicFontFromOSFont("Microsoft YaHei", 28);
        BuildCanvas();
        BuildMenu();
        BuildQuiz();
        BuildLoadout();
        BuildFalling();
        BuildResult();
        SetMode(Mode.Menu);
        Debug.Log("[安全标志大挑战] 初始化完成，题库 " + db.Count + " 个标志，情境 " + scenarios.Length + " 个");
    }

    void LoadDb()
    {
        var ta = Resources.Load<TextAsset>("signs");
        if (ta == null)
        {
            Debug.LogError("[安全标志大挑战] 找不到 Resources/signs.json");
            db = new List<SignEntry>();
            byName = new Dictionary<string, SignEntry>();
            return;
        }
        db = new List<SignEntry>(JsonUtility.FromJson<SignDb>(ta.text).signs);
        byName = new Dictionary<string, SignEntry>();
        foreach (var s in db)
            if (!byName.ContainsKey(s.name)) byName[s.name] = s;
        spriteCache = new Dictionary<string, Sprite>();

        // 抢答题只显示图形部分，裁掉原图底部的标志名称文字（避免答案直接暴露）
        cropTopByFile = new Dictionary<string, float>();
        quizSpriteCache = new Dictionary<string, Sprite>();
        var cropAsset = Resources.Load<TextAsset>("signs_texttop");
        if (cropAsset != null)
        {
            var cropDb = JsonUtility.FromJson<SignCropDb>(cropAsset.text);
            if (cropDb != null && cropDb.entries != null)
                foreach (var e in cropDb.entries)
                    if (e != null && !string.IsNullOrEmpty(e.file))
                        cropTopByFile[e.file] = e.textTop;
        }
    }

    /// <summary>抢答题图片：按 signs_texttop.json 裁掉底部文字，只保留标志图形。</summary>
    Sprite LoadQuizSprite(string file)
    {
        if (quizSpriteCache == null) return LoadSprite(file);
        Sprite sp;
        if (quizSpriteCache.TryGetValue(file, out sp)) return sp;

        var full = LoadSprite(file);
        float top;
        if (full == null || cropTopByFile == null || !cropTopByFile.TryGetValue(file, out top) || top <= 0.02f || top >= 0.98f)
        {
            quizSpriteCache[file] = full;
            return full;
        }

        var r = full.rect;
        float h = r.height * top;
        var crop = new Rect(r.x, r.y + r.height - h, r.width, h);
        sp = Sprite.Create(full.texture, crop, new Vector2(0.5f, 0.5f), full.pixelsPerUnit, 0, SpriteMeshType.FullRect);
        sp.name = file + "_quiz";
        quizSpriteCache[file] = sp;
        return sp;
    }

    Sprite LoadSprite(string file)
    {
        if (spriteCache == null) return null;
        Sprite sp;
        if (spriteCache.TryGetValue(file, out sp)) return sp;
        sp = Resources.Load<Sprite>("SafetySigns/" + file);
        spriteCache[file] = sp;
        return sp;
    }

    SignEntry GetSign(string name)
    {
        SignEntry e;
        if (byName != null && byName.TryGetValue(name, out e)) return e;
        Debug.LogError("[安全标志大挑战] 题库缺少标志: " + name);
        return null;
    }

    // ---------- Canvas ----------
    void BuildCanvas()
    {
        var go = new GameObject("GameCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        uiCam = Camera.main;
        if (uiCam == null)
        {
            uiCam = new GameObject("UICamera").AddComponent<Camera>();
            uiCam.gameObject.tag = "MainCamera";
        }
        uiCam.clearFlags = CameraClearFlags.SolidColor;
        uiCam.backgroundColor = BgColor;
        canvas.worldCamera = uiCam;
        canvas.planeDistance = 10f;

        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = ClimbPole.UIScale.Reference;
        scaler.matchWidthOrHeight = 1f; // 手机横屏适配：按宽度缩放

        if (EventSystem.current == null)
        {
#if ENABLE_INPUT_SYSTEM
            new GameObject("EventSystem", typeof(EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
#else
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
#endif
        }
    }

    // ---------- UI 通用 ----------
    RectTransform Container(string name, Transform parent)
    {
        var go = new GameObject(name);
        var rt = go.AddComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        return rt;
    }

    RectTransform Overlay(string name, Transform parent, Color c)
    {
        var rt = Container(name, parent);
        rt.gameObject.AddComponent<Image>().color = c;
        return rt;
    }

    RectTransform PanelRect(string name, Transform parent, Vector2 aMin, Vector2 aMax, Color c)
    {
        var go = new GameObject(name);
        var rt = go.AddComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = aMin;
        rt.anchorMax = aMax;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        var img = go.AddComponent<Image>();
        img.color = c;
        return rt;
    }

    Text MakeText(Transform parent, string content, int size, Color c,
        TextAnchor align, Vector2 aMin, Vector2 aMax)
    {
        var go = new GameObject("Text");
        var rt = go.AddComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = aMin;
        rt.anchorMax = aMax;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        var t = go.AddComponent<Text>();
        t.font = font;
        t.text = content;
        t.fontSize = ClimbPole.UIScale.Text(size);
        t.color = c;
        t.alignment = align;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }

    Button MakeButton(Transform parent, string label, int size, Vector2 aMin, Vector2 aMax, Color bg)
    {
        var go = new GameObject("Btn_" + label);
        var rt = go.AddComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = aMin;
        rt.anchorMax = aMax;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        var img = go.AddComponent<Image>();
        img.color = bg;
        var btn = go.AddComponent<Button>();
        var cb = btn.colors;
        cb.highlightedColor = new Color(bg.r * 1.25f, bg.g * 1.25f, bg.b * 1.25f);
        cb.pressedColor = new Color(bg.r * 0.7f, bg.g * 0.7f, bg.b * 0.7f);
        btn.colors = cb;
        var txt = MakeText(go.transform, label, size, Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one);
        txt.horizontalOverflow = HorizontalWrapMode.Overflow;
        return btn;
    }

    Button MakeBackButton(Transform parent)
    {
        var b = MakeButton(parent, "◀ 菜单", 30, new Vector2(0.01f, 0.93f), new Vector2(0.11f, 0.99f), BtnColor);
        b.onClick.AddListener(() => SetMode(Mode.Menu));
        return b;
    }

    // ---------- 主菜单 ----------
    void BuildMenu()
    {
        menuPanel = Overlay("MenuPanel", canvas.transform, BgColor).gameObject;

        MakeText(menuPanel.transform, "安 全 标 志 大 挑 战", 88, CatColor["警告"],
            TextAnchor.MiddleCenter, new Vector2(0.1f, 0.80f), new Vector2(0.9f, 0.95f));
        MakeText(menuPanel.transform, "电工安全特训 · 三种玩法 · 139 个国家标准标志", 32, SubColor,
            TextAnchor.MiddleCenter, new Vector2(0.1f, 0.72f), new Vector2(0.9f, 0.80f));

        var modes = new[]
        {
            new { key = "quiz",    title = "标志抢答",      desc = "限时四选一，连击翻倍\n经典快答热身赛", color = CatColor["指令"] },
            new { key = "loadout", title = "工位装配",      desc = "看情境挑标志挂上墙\n策略烧脑 · 最练判断", color = CatColor["提示"] },
            new { key = "falling", title = "天降特训",      desc = "标志从天而降按1-4分类\n手速反应 · 越来越快", color = CatColor["禁止"] },
        };
        var anchors = new Vector2[]
        {
            new Vector2(0.06f, 0.36f), new Vector2(0.375f, 0.36f), new Vector2(0.69f, 0.36f),
        };
        for (int i = 0; i < modes.Length; i++)
        {
            var m = modes[i];
            var card = PanelRect("Mode_" + m.key, menuPanel.transform,
                anchors[i], new Vector2(anchors[i].x + 0.25f, anchors[i].y + 0.30f), CardColor);
            var btn = MakeButton(card, m.title, 52, new Vector2(0.05f, 0.55f), new Vector2(0.95f, 0.88f), m.color);
            MakeText(card.transform, m.desc, 28, SubColor, TextAnchor.MiddleCenter,
                new Vector2(0.03f, 0.10f), new Vector2(0.97f, 0.52f));
            Mode target = i == 0 ? Mode.Quiz : i == 1 ? Mode.Loadout : Mode.Falling;
            btn.onClick.AddListener(() => SetMode(target));
        }

        MakeText(menuPanel.transform, "手机点按 / 电脑鼠标点击即可玩，也支持键盘 1-4 与回车", 26, SubColor,
            TextAnchor.MiddleCenter, new Vector2(0.1f, 0.24f), new Vector2(0.9f, 0.32f));

        // 主菜单左上角：直接回选关大厅
        var exitBtn = MakeButton(menuPanel.transform, "返回选关", 30, new Vector2(0.02f, 0.88f), new Vector2(0.16f, 0.96f), BtnColor);
        exitBtn.onClick.AddListener(LevelExit.ToLevelSelect);
    }

    // ---------- 模式切换 ----------
    void SetMode(Mode m)
    {
        mode = m;
        menuPanel.SetActive(m == Mode.Menu);
        quizPanel.SetActive(m == Mode.Quiz);
        loadoutPanel.SetActive(m == Mode.Loadout);
        fallingPanel.SetActive(m == Mode.Falling);
        resultPanel.SetActive(false);
        if (m == Mode.Quiz) QuizReset();
        if (m == Mode.Loadout) LoadoutReset();
        if (m == Mode.Falling) FallingReset();

        // 安全问答入口只在菜单/抢答模式显示，装配与天降模式的底部操作区不能遮挡
        var qa = FindAnyObjectByType<SafetyQARig>();
        if (qa != null) qa.SetAssistantVisible(m == Mode.Menu || m == Mode.Quiz);
    }

    // =====================================================
    //  模式一：标志抢答
    // =====================================================
    void BuildQuiz()
    {
        var panel = Container("QuizPanel", canvas.transform);
        quizPanel = panel.gameObject;

        quizRoundText = MakeText(panel, "第 1/10 题", 34, TextColor, TextAnchor.MiddleLeft,
            new Vector2(0.03f, 0.92f), new Vector2(0.35f, 0.99f));
        quizScoreText = MakeText(panel, "得分 0", 34, CatColor["警告"], TextAnchor.MiddleCenter,
            new Vector2(0.35f, 0.92f), new Vector2(0.65f, 0.99f));
        quizStreakText = MakeText(panel, "", 34, OkColor, TextAnchor.MiddleRight,
            new Vector2(0.65f, 0.92f), new Vector2(0.97f, 0.99f));

        var barBg = PanelRect("TimerBg", panel, new Vector2(0.05f, 0.885f), new Vector2(0.95f, 0.915f),
            new Color(0.08f, 0.09f, 0.12f));

        var barGo = new GameObject("TimerBar");
        var barRt = barGo.AddComponent<RectTransform>();
        barRt.SetParent(barBg.transform, false);
        barRt.anchorMin = Vector2.zero;
        barRt.anchorMax = Vector2.one;
        barRt.offsetMin = Vector2.zero;
        barRt.offsetMax = Vector2.zero;
        quizTimerBar = barGo.AddComponent<Image>();
        quizTimerBar.type = Image.Type.Filled;
        quizTimerBar.fillMethod = Image.FillMethod.Horizontal;
        quizTimerBar.fillAmount = 1f;

        quizTimerText = MakeText(panel, "10.0s", 30, SubColor, TextAnchor.MiddleRight,
            new Vector2(0.83f, 0.92f), new Vector2(0.97f, 0.99f));

        var cardRt = PanelRect("SignCard", panel, new Vector2(0.06f, 0.42f), new Vector2(0.42f, 0.85f), Color.white);
        var imgGo = new GameObject("SignImage");
        var imgRt = imgGo.AddComponent<RectTransform>();
        imgRt.SetParent(cardRt.transform, false);
        imgRt.anchorMin = new Vector2(0.06f, 0.06f);
        imgRt.anchorMax = new Vector2(0.94f, 0.94f);
        imgRt.offsetMin = Vector2.zero;
        imgRt.offsetMax = Vector2.zero;
        quizSignImage = imgGo.AddComponent<Image>();
        quizSignImage.preserveAspect = true;

        var badgeRt = PanelRect("CatBadge", panel, new Vector2(0.06f, 0.33f), new Vector2(0.42f, 0.40f), CatColor["指令"]);
        quizCatBadge = badgeRt.GetComponent<Image>();
        quizCatBadgeText = MakeText(badgeRt.transform, "", 30, Color.white,
            TextAnchor.MiddleCenter, Vector2.zero, Vector2.one);
        badgeRt.gameObject.SetActive(false);

        quizTipText = MakeText(panel, "", 26, SubColor, TextAnchor.UpperLeft,
            new Vector2(0.06f, 0.05f), new Vector2(0.42f, 0.30f));

        MakeText(panel, "这个标志的含义是？", 40, TextColor, TextAnchor.MiddleLeft,
            new Vector2(0.46f, 0.815f), new Vector2(0.96f, 0.875f));

        Vector2[] slots =
        {
            new Vector2(0.46f, 0.66f), new Vector2(0.71f, 0.66f),
            new Vector2(0.46f, 0.47f), new Vector2(0.71f, 0.47f),
        };
        for (int i = 0; i < 4; i++)
        {
            var b = MakeButton(panel, "", 30, slots[i],
                new Vector2(slots[i].x + 0.23f, slots[i].y + 0.15f), BtnColor);
            quizOptionBtns[i] = b;
            quizOptionBgs[i] = b.GetComponent<Image>();
            quizOptionTexts[i] = b.GetComponentInChildren<Text>();
            quizOptionTexts[i].fontSize = ClimbPole.UIScale.Text(30);
            int idx = i;
            b.onClick.AddListener(() => QuizAnswer(idx));
        }

        quizFeedbackText = MakeText(panel, "", 34, TextColor, TextAnchor.MiddleLeft,
            new Vector2(0.46f, 0.30f), new Vector2(0.96f, 0.42f));

        quizNextBtn = MakeButton(panel, "下一题", 34,
            new Vector2(0.70f, 0.08f), new Vector2(0.96f, 0.22f), CatColor["指令"]);
        quizNextBtn.onClick.AddListener(QuizOnNext);
        quizNextBtn.gameObject.SetActive(false);

        // 抢答顶栏排满：返回键放在底部中间空位（「安全问答」右侧、「下一题」左侧）
        var exitBtn = MakeButton(panel, "返回选关", 30, new Vector2(0.575f, 0.085f), new Vector2(0.695f, 0.205f), BtnColor);
        exitBtn.onClick.AddListener(LevelExit.ToLevelSelect);
    }

    void QuizReset()
    {
        quizRound = 0; quizScore = 0; quizCorrectCount = 0; quizStreak = 0; quizBestStreak = 0;
        quizQueue = new List<SignEntry>(db);
        Shuffle(quizQueue);
        QuizNextRound();
        Debug.Log("[抢答] 开局");
    }

    void QuizNextRound()
    {
        quizRound++;
        quizCurrent = quizQueue[(quizRound - 1) % quizQueue.Count];

        var opts = new List<SignEntry>();
        var catPool = db.FindAll(x => x.cat == quizCurrent.cat && x.name != quizCurrent.name);
        Shuffle(catPool);
        for (int i = 0; i < catPool.Count && opts.Count < 3; i++)
            opts.Add(catPool[i]);
        if (opts.Count < 3)
        {
            var rest = db.FindAll(x => x.name != quizCurrent.name && !opts.Contains(x));
            Shuffle(rest);
            for (int i = 0; i < rest.Count && opts.Count < 3; i++)
                opts.Add(rest[i]);
        }
        opts.Insert(rng.Next(opts.Count + 1), quizCurrent);
        quizCorrectIdx = opts.IndexOf(quizCurrent);

        for (int i = 0; i < 4; i++)
        {
            quizOptionTexts[i].text = opts[i].name;
            quizOptionTexts[i].color = Color.white;
            quizOptionBtns[i].interactable = true;
            quizOptionBgs[i].color = BtnColor;
        }

        var spr = LoadQuizSprite(quizCurrent.file);
        quizSignImage.sprite = spr;
        quizSignImage.color = spr != null ? Color.white : new Color(1f, 1f, 1f, 0.25f);

        quizFeedbackText.text = "";
        quizTipText.text = "";
        quizCatBadge.gameObject.SetActive(false);
        quizNextBtn.gameObject.SetActive(false);
        quizRoundText.text = "第 " + quizRound + "/" + QuizRounds + " 题";
        quizTimeLeft = QuizTimeLimit;
        quizAwaitingAnswer = true;
        quizAwaitingNext = false;
        QuizHud();
    }

    void QuizAnswer(int picked)
    {
        if (!quizAwaitingAnswer)
            return;
        quizAwaitingAnswer = false;

        bool right = picked == quizCorrectIdx;
        if (right)
        {
            quizStreak++;
            quizBestStreak = Mathf.Max(quizBestStreak, quizStreak);
            quizCorrectCount++;
            int mult = quizStreak >= 6 ? 3 : quizStreak >= 3 ? 2 : 1;
            int gain = (100 + (int)(quizTimeLeft * 10f)) * mult;
            quizScore += gain;
            quizFeedbackText.color = OkColor;
            quizFeedbackText.text = "√ 答对了！ +" + gain + (mult > 1 ? "（连击 ×" + mult + "）" : "");
        }
        else
        {
            quizStreak = 0;
            quizFeedbackText.color = BadColor;
            string yours = picked >= 0 ? "你选了「" + quizOptionTexts[picked].text + "」" : "时间到！";
            quizFeedbackText.text = "× " + yours + "  正确答案：" + quizCurrent.name;
        }

        for (int i = 0; i < 4; i++)
        {
            quizOptionBtns[i].interactable = false;
            if (i == quizCorrectIdx)
                quizOptionBgs[i].color = OkColor;
            else if (i == picked)
                quizOptionBgs[i].color = BadColor;
        }

        Color cc;
        CatColor.TryGetValue(quizCurrent.cat, out cc);
        quizCatBadge.color = cc;
        quizCatBadgeText.text = quizCurrent.cat + "标志";
        quizCatBadge.gameObject.SetActive(true);
        quizTipText.text = "小知识：" + quizCurrent.tip;
        if (!right) ExplainWithAI(quizCurrent, quizRound);

        quizNextBtn.GetComponentInChildren<Text>().text = quizRound >= QuizRounds ? "查看战绩" : "下一题";
        quizNextBtn.gameObject.SetActive(true);
        quizAwaitingNext = true;
        QuizHud();
    }

    /// <summary>答错后调用本地模型生成通俗讲解，结果写入左下角小知识区。</summary>
    void ExplainWithAI(SignEntry sign, int round)
    {
        if (aiChat == null) aiChat = FindAnyObjectByType<LocalChat>();
        if (aiChat == null) return;
        aiExplainPending = true;
        aiExplainRound = round;
        quizTipText.text = "小知识：" + sign.tip + "\nAI 讲解生成中…";
        AskAiExplanation(sign, round);
    }

    async void AskAiExplanation(SignEntry sign, int round)
    {
        string answer = null;
        try
        {
            answer = await aiChat.Ask("安全标志「" + sign.name + "」是什么含义？用两三句话告诉工人在现场要注意什么。");
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("[AI讲解] 调用失败：" + ex.Message);
        }
        if (this == null || !aiExplainPending || round != aiExplainRound || quizTipText == null) return;
        aiExplainPending = false;
        if (string.IsNullOrEmpty(answer))
        {
            quizTipText.text = "小知识：" + sign.tip;
            return;
        }
        answer = answer.Trim();
        if (answer.Length > 110) answer = answer.Substring(0, 110) + "…";
        quizTipText.text = "小知识：" + sign.tip + "\nAI：" + answer;
        Debug.Log("[AI讲解] " + sign.name + "：" + answer);
    }

    void QuizOnNext()
    {        if (!quizAwaitingNext)
            return;
        quizAwaitingNext = false;
        if (quizRound >= QuizRounds)
            ShowResult("抢答赛结束", quizScore,
                "答对 " + quizCorrectCount + "/" + QuizRounds +
                " · 正确率 " + (quizCorrectCount * 100f / QuizRounds).ToString("F0") +
                "% · 最高连击 " + quizBestStreak);
        else
            QuizNextRound();
    }

    void QuizHud()
    {
        quizScoreText.text = "得分 " + quizScore;
        quizStreakText.text = quizStreak >= 2 ? quizStreak + " 连击" : "";
    }

    void QuizUpdate()
    {
        if (quizAwaitingAnswer)
        {
            quizTimeLeft -= Time.deltaTime;
            float fill = Mathf.Max(0f, quizTimeLeft / QuizTimeLimit);
            quizTimerBar.fillAmount = fill;
            quizTimerBar.color = Color.Lerp(BadColor, OkColor, fill);
            quizTimerText.text = Mathf.Max(0f, quizTimeLeft).ToString("F1") + "s";
            int dig = DigitPressed();
            if (dig >= 0)
            {
                QuizAnswer(dig);
                return;
            }
            if (quizTimeLeft <= 0f)
                QuizAnswer(-1);
        }
        else if (quizAwaitingNext && EnterPressed())
        {
            QuizOnNext();
        }
    }

    // =====================================================
    //  模式二：工位装配
    // =====================================================
    void BuildLoadout()
    {
        var panel = Container("LoadoutPanel", canvas.transform);
        loadoutPanel = panel.gameObject;

        MakeBackButton(panel.transform);
        var loExitBtn = MakeButton(panel, "返回选关", 30, new Vector2(0.12f, 0.93f), new Vector2(0.29f, 0.99f), BtnColor);
        loExitBtn.onClick.AddListener(LevelExit.ToLevelSelect);
        loRoundText = MakeText(panel, "工位 1/8", 34, TextColor, TextAnchor.MiddleCenter,
            new Vector2(0.30f, 0.93f), new Vector2(0.70f, 0.99f));
        loScoreText = MakeText(panel, "得分 0", 34, CatColor["警告"], TextAnchor.MiddleRight,
            new Vector2(0.70f, 0.93f), new Vector2(0.97f, 0.99f));

        var cardRt = PanelRect("ScenarioCard", panel, new Vector2(0.03f, 0.80f), new Vector2(0.97f, 0.92f), CardColor);
        loScenarioTitle = MakeText(cardRt.transform, "", 40, CatColor["指令"], TextAnchor.MiddleLeft,
            new Vector2(0.02f, 0.02f), new Vector2(0.30f, 0.98f));
        loScenarioDesc = MakeText(cardRt.transform, "", 30, TextColor, TextAnchor.MiddleLeft,
            new Vector2(0.32f, 0.02f), new Vector2(0.98f, 0.98f));

        MakeText(panel, "待挂标志槽（点槽取回）：", 28, SubColor, TextAnchor.MiddleLeft,
            new Vector2(0.06f, 0.72f), new Vector2(0.60f, 0.78f));
        float[] slotX = { 0.10f, 0.26f, 0.42f };
        for (int i = 0; i < 3; i++)
        {
            var slot = PanelRect("Slot" + i, panel,
                new Vector2(slotX[i], 0.545f), new Vector2(slotX[i] + 0.135f, 0.71f), SlotColor);
            loSlotBgs[i] = slot.GetComponent<Image>();
            var imgGo = new GameObject("SlotImg");
            var imgRt = imgGo.AddComponent<RectTransform>();
            imgRt.SetParent(slot.transform, false);
            imgRt.anchorMin = new Vector2(0.10f, 0.08f);
            imgRt.anchorMax = new Vector2(0.90f, 0.94f);
            imgRt.offsetMin = Vector2.zero;
            imgRt.offsetMax = Vector2.zero;
            loSlotImgs[i] = imgGo.AddComponent<Image>();
            loSlotImgs[i].preserveAspect = true;
            int idx = i;
            var btn = slot.gameObject.AddComponent<Button>();
            btn.onClick.AddListener(() => LoadoutSlotClick(idx));
            loSlotBtns[i] = btn;
        }

        loSubmitBtn = MakeButton(panel, "提交装配", 36,
            new Vector2(0.62f, 0.58f), new Vector2(0.80f, 0.68f), OkColor);
        loSubmitBtn.onClick.AddListener(LoadoutSubmit);
        loNextBtn = MakeButton(panel, "下一个工位", 36,
            new Vector2(0.83f, 0.58f), new Vector2(0.99f, 0.68f), CatColor["指令"]);
        loNextBtn.onClick.AddListener(LoadoutNext);
        loNextBtn.gameObject.SetActive(false);

        loFeedbackText = MakeText(panel, "", 32, TextColor, TextAnchor.MiddleLeft,
            new Vector2(0.62f, 0.50f), new Vector2(0.99f, 0.57f));
        loWhyText = MakeText(panel, "", 26, SubColor, TextAnchor.UpperLeft,
            new Vector2(0.62f, 0.06f), new Vector2(0.99f, 0.50f));

        MakeText(panel, "标志架（点击选入）：", 28, SubColor, TextAnchor.MiddleLeft,
            new Vector2(0.06f, 0.49f), new Vector2(0.60f, 0.545f));
        for (int i = 0; i < 8; i++)
        {
            int col = i % 4, row = i / 4;
            float x = 0.06f + col * 0.135f;
            float yTop = row == 0 ? 0.275f : 0.075f;
            var cell = PanelRect("Shelf" + i, panel,
                new Vector2(x, yTop), new Vector2(x + 0.125f, yTop + 0.185f), CardColor);
            var imgGo = new GameObject("ShelfImg");
            var imgRt = imgGo.AddComponent<RectTransform>();
            imgRt.SetParent(cell.transform, false);
            imgRt.anchorMin = new Vector2(0.10f, 0.16f);
            imgRt.anchorMax = new Vector2(0.90f, 0.96f);
            imgRt.offsetMin = Vector2.zero;
            imgRt.offsetMax = Vector2.zero;
            loShelfImgs[i] = imgGo.AddComponent<Image>();
            loShelfImgs[i].preserveAspect = true;
            var txt = MakeText(cell.transform, "", 20, TextColor, TextAnchor.MiddleCenter,
                new Vector2(0.02f, 0.0f), new Vector2(0.98f, 0.16f));
            txt.resizeTextForBestFit = true;
            loShelfTexts[i] = txt;
            int idx = i;
            var btn = cell.gameObject.AddComponent<Button>();
            btn.onClick.AddListener(() => LoadoutPick(idx));
            loShelfBtns[i] = btn;
        }
    }

    void LoadoutReset()
    {
        loRound = 0; loScore = 0; loCorrectRounds = 0;
        Debug.Log("[装配] 开局");
        LoadoutNextRound();
    }

    void LoadoutNextRound()
    {
        loRound++;
        loCurrent = scenarios[(loRound - 1) % scenarios.Length];
        loScenarioTitle.text = loCurrent.title;
        loScenarioDesc.text = loCurrent.desc;
        loRoundText.text = "工位 " + loRound + "/" + LoadoutRounds;
        loFeedbackText.text = "";
        loWhyText.text = "";
        loNextBtn.gameObject.SetActive(false);
        loSubmitBtn.gameObject.SetActive(true);
        loSubmitBtn.interactable = false;

        // 标志架：3 正确 + 5 干扰
        var shelf = new List<SignEntry>();
        foreach (var name in loCurrent.req)
        {
            var e = GetSign(name);
            if (e != null) shelf.Add(e);
        }
        var decoyPool = db.FindAll(x => System.Array.IndexOf(loCurrent.req, x.name) < 0);
        Shuffle(decoyPool);
        for (int i = 0; i < decoyPool.Count && shelf.Count < 8; i++)
            shelf.Add(decoyPool[i]);
        while (shelf.Count < 8) shelf.Add(db[rng.Next(db.Count)]);
        Shuffle(shelf);
        for (int i = 0; i < 8; i++)
        {
            loShelf[i] = shelf[i];
            loShelfImgs[i].sprite = LoadSprite(loShelf[i].file);
            loShelfImgs[i].color = loShelf[i] != null && loShelfImgs[i].sprite != null ? Color.white : new Color(1, 1, 1, 0.2f);
            loShelfTexts[i].text = loShelf[i] != null ? loShelf[i].name : "?";
            loShelfBtns[i].interactable = true;
            loShelfBtns[i].GetComponent<Image>().color = CardColor;
        }
        for (int i = 0; i < 3; i++)
        {
            loSlots[i] = null;
            loSlotImgs[i].sprite = null;
            loSlotBgs[i].color = SlotColor;
        }
    }

    void LoadoutPick(int shelfIdx)
    {
        if (!loShelfBtns[shelfIdx].interactable)
            return;
        int slot = -1;
        for (int i = 0; i < 3; i++)
            if (loSlots[i] == null) { slot = i; break; }
        if (slot < 0)
        {
            loFeedbackText.color = BadColor;
            loFeedbackText.text = "槽位已满，先点击槽位取回标志";
            return;
        }
        loSlots[slot] = loShelf[shelfIdx];
        loSlotImgs[slot].sprite = LoadSprite(loShelf[shelfIdx].file);
        loSlotBgs[slot].color = new Color(0.15f, 0.22f, 0.32f);
        loShelfBtns[shelfIdx].interactable = false;
        loShelfBtns[shelfIdx].GetComponent<Image>().color = new Color(0.10f, 0.11f, 0.14f);
        loFeedbackText.text = "";
        LoadoutCheckSubmit();
    }

    void LoadoutSlotClick(int slotIdx)
    {
        if (loSlots[slotIdx] == null)
            return;
        for (int i = 0; i < 8; i++)
        {
            if (loShelf[i] == loSlots[slotIdx])
            {
                loShelfBtns[i].interactable = true;
                loShelfBtns[i].GetComponent<Image>().color = CardColor;
                break;
            }
        }
        loSlots[slotIdx] = null;
        loSlotImgs[slotIdx].sprite = null;
        loSlotBgs[slotIdx].color = SlotColor;
        LoadoutCheckSubmit();
    }

    void LoadoutCheckSubmit()
    {
        bool full = true;
        for (int i = 0; i < 3; i++)
            if (loSlots[i] == null) { full = false; break; }
        loSubmitBtn.interactable = full;
    }

    void LoadoutSubmit()
    {
        int correct = 0;
        for (int i = 0; i < 3; i++)
        {
            bool ok = loSlots[i] != null && System.Array.IndexOf(loCurrent.req, loSlots[i].name) >= 0;
            loSlotBgs[i].color = ok ? new Color(0.13f, 0.42f, 0.20f) : new Color(0.45f, 0.13f, 0.12f);
            if (ok) correct++;
        }
        bool perfect = correct == 3;
        int gain = correct * 100 + (perfect ? 50 : 0);
        loScore += gain;
        loLastGain = gain;
        if (perfect) loCorrectRounds++;
        loFeedbackText.color = perfect ? OkColor : (correct > 0 ? CatColor["警告"] : BadColor);
        loFeedbackText.text = perfect
            ? "√ 装配完美！ +" + gain + "（全对奖励 50）"
            : "挂对 " + correct + "/3，+" + gain;
        loWhyText.text = "解析：" + loCurrent.why;
        loScoreText.text = "得分 " + loScore;
        loSubmitBtn.interactable = false;
        loNextBtn.GetComponentInChildren<Text>().text = loRound >= LoadoutRounds ? "查看战绩" : "下一个工位";
        loNextBtn.gameObject.SetActive(true);
        Debug.Log("[装配] 工位" + loRound + " 挂对" + correct + "/3 得分" + loScore);
    }

    void LoadoutNext()
    {
        if (loRound >= LoadoutRounds)
        {
            ShowResult("工位装配结束", loScore,
                "完美装配 " + loCorrectRounds + "/" + LoadoutRounds + " 个工位 · 挑战情境：设备检修、危化品、有限空间等");
        }
        else
            LoadoutNextRound();
    }

    // =====================================================
    //  模式三：天降特训
    // =====================================================
    static readonly float[] BinCenterX = { -640f, -213f, 213f, 640f }; // 设计坐标(1920宽)，按画布宽等比换算
    float faSpawnY, faCatchY, faBinY;
    float faSpawnYFrac = 0.30f, faCatchYFrac = -0.1135f, faBinYFrac = -0.385f;

    void BuildFalling()
    {
        var panel = Container("FallingPanel", canvas.transform);
        fallingPanel = panel.gameObject;

        MakeBackButton(panel.transform);
        var faExitBtn = MakeButton(panel, "返回选关", 30, new Vector2(0.115f, 0.93f), new Vector2(0.245f, 0.99f), BtnColor);
        faExitBtn.onClick.AddListener(LevelExit.ToLevelSelect);
        faLivesText = MakeText(panel, "♥♥♥", 40, BadColor, TextAnchor.MiddleLeft,
            new Vector2(0.26f, 0.93f), new Vector2(0.42f, 0.99f));
        faScoreText = MakeText(panel, "得分 0", 40, CatColor["警告"], TextAnchor.MiddleCenter,
            new Vector2(0.35f, 0.93f), new Vector2(0.65f, 0.99f));
        faComboText = MakeText(panel, "", 40, OkColor, TextAnchor.MiddleRight,
            new Vector2(0.70f, 0.93f), new Vector2(0.97f, 0.99f));

        var lineRt = PanelRect("CatchLine", panel, new Vector2(0.05f, 0.383f), new Vector2(0.95f, 0.390f),
            new Color(0.92f, 0.94f, 0.97f, 0.35f));
        faCatchLine = lineRt.GetComponent<Image>();

        var labels = new[] { "1 禁止", "2 警告", "3 指令", "4 提示" };
        for (int i = 0; i < 4; i++)
        {
            Color c;
            CatColor.TryGetValue(CatKeys[i], out c);
            var bin = PanelRect("Bin" + i, panel,
                new Vector2(BinCenterX[i] / 1920f + 0.5f - 0.105f, 0.05f),
                new Vector2(BinCenterX[i] / 1920f + 0.5f + 0.105f, 0.19f), c);
            faBinImgs[i] = bin.GetComponent<Image>();
            faBinBase[i] = c;
            MakeText(bin.transform, labels[i], 34, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one);
            // 手机触屏：点击槽位 = 接住最低的标志
            var tap = bin.gameObject.AddComponent<Button>();
            tap.transition = Button.Transition.None;
            int idx = i;
            tap.onClick.AddListener(() => FallingTapBin(idx));
        }

        MakeText(panel, "看标志类别，点下方槽位（或按数字键）把它接住！漏接扣心，接错连击清零", 26, SubColor,
            TextAnchor.MiddleCenter, new Vector2(0.10f, 0.885f), new Vector2(0.90f, 0.925f));
    }

    /// <summary>按画布实际尺寸计算天降模式的坐标（适配任意宽高比）。</summary>
    void FallingComputeLayout()
    {
        var rect = fallingPanel.GetComponent<RectTransform>().rect;
        faSpawnY = faSpawnYFrac * rect.height;
        faCatchY = faCatchYFrac * rect.height;
        faBinY = faBinYFrac * rect.height;
    }

    void FallingReset()
    {
        faScore = 0; faLives = 3; faCombo = 0; faBestCombo = 0; faCaught = 0; faMissed = 0;
        faSpawnT = 0.4f; faSpawnInterval = 1.4f; faSpeed = 160f; faLineFlash = 0f;
        faEnded = false;
        ClearFallingItems();
        FallingComputeLayout();
        FallingHud();
        Debug.Log("[天降] 开局");
    }

    /// <summary>触屏：点槽位接住当前最低的标志。</summary>
    void FallingTapBin(int bin)
    {
        if (faEnded)
            return;
        FallingSign lowest = null;
        foreach (var it in falling)
            if (it.state == 0 && (lowest == null || it.y < lowest.y)) lowest = it;
        if (lowest != null)
            FallingCatch(lowest, bin);
    }

    void ClearFallingItems()
    {
        foreach (var it in falling)
            if (it.go != null) Object.Destroy(it.go);
        falling.Clear();
    }

    void FallingHud()
    {
        faScoreText.text = "得分 " + faScore;
        faLivesText.text = faLives > 0 ? new string('♥', faLives) : "";
        faComboText.text = faCombo >= 2 ? "连击 x" + faCombo : "";
    }

    void FallingSpawn()
    {
        SignEntry entry = null;
        Sprite sp = null;
        for (int tries = 0; tries < 5 && sp == null; tries++)
        {
            entry = db[rng.Next(db.Count)];
            sp = LoadSprite(entry.file);
        }
        if (entry == null || sp == null)
        {
            Debug.LogError("[天降] 找不到可用的标志图片，跳过本次生成");
            return;
        }
        int cat = System.Array.IndexOf(CatKeys, entry.cat);
        if (cat < 0) return;
        var go = new GameObject("Fall_" + entry.file);
        var rt = go.AddComponent<RectTransform>();
        rt.SetParent(fallingPanel.transform, false);
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(96f, 128f);
        var img = go.AddComponent<Image>();
        img.sprite = LoadSprite(entry.file);
        img.preserveAspect = true;
        float halfW = fallingPanel.GetComponent<RectTransform>().rect.width * 0.42f;
        var item = new FallingSign
        {
            go = go, rt = rt, img = img, cat = cat,
            x = (float)(rng.NextDouble() * 2.0 - 1.0) * halfW,
            y = faSpawnY,
            speed = faSpeed * (0.9f + (float)rng.NextDouble() * 0.25f),
            state = 0,
        };
        falling.Add(item);
        FallingLayout(item);
    }

    void FallingLayout(FallingSign it)
    {
        it.rt.anchoredPosition = new Vector2(it.x, it.y);
        it.rt.localScale = new Vector3(it.scale, it.scale, 1f);
    }

    void FallingUpdate()
    {
        if (faEnded)
            return;
        // 生成
        faSpawnT -= Time.deltaTime;
        int active = 0;
        foreach (var it in falling)
            if (it.state == 0) active++;
        if (faSpawnT <= 0f && active < 4 && faLives > 0)
        {
            FallingSpawn();
            faSpawnT = faSpawnInterval;
        }

        // 找最低的下落标志
        FallingSign lowest = null;
        foreach (var it in falling)
        {
            if (it.state == 0)
            {
                if (lowest == null || it.y < lowest.y) lowest = it;
            }
        }
        foreach (var it in falling)
            it.scale = (it == lowest && it.state == 0) ? 1.18f : 1f;

        // 移动
        for (int i = falling.Count - 1; i >= 0; i--)
        {
            var it = falling[i];
            if (it.state == 0)
            {
                it.y -= it.speed * Time.deltaTime;
                if (it.y < faCatchY)
                {
                    faMissed++;
                    faLives--;
                    faCombo = 0;
                    faLineFlash = 0.3f;
                    Object.Destroy(it.go);
                    falling.RemoveAt(i);
                    FallingHud();
                    if (faLives <= 0)
                    {
                        faEnded = true;
                        ShowResult("天降特训结束", faScore,
                            "接住 " + faCaught + " · 漏接 " + faMissed +
                            " · 最高连击 x" + faBestCombo + " · 心干了吗？再来一局！");
                        return;
                    }
                }
            }
            else
            {
                var target = new Vector2(BinCenterX[it.cat] / 1920f * fallingPanel.GetComponent<RectTransform>().rect.width, faBinY);
                var p = new Vector2(it.x, it.y);
                var np = Vector2.MoveTowards(p, target, 1500f * Time.deltaTime);
                it.x = np.x; it.y = np.y;
                it.scale = Mathf.Max(0.3f, it.scale - Time.deltaTime * 2.2f);
                if (Vector2.Distance(np, target) < 18f || it.scale <= 0.32f)
                {
                    Object.Destroy(it.go);
                    falling.RemoveAt(i);
                    continue;
                }
            }
            FallingLayout(it);
        }

        // 槽位闪光衰减
        for (int i = 0; i < 4; i++)
        {
            if (faBinFlash[i] > 0f)
            {
                faBinFlash[i] -= Time.deltaTime;
                faBinImgs[i].color = Color.Lerp(faBinBase[i], Color.white, Mathf.Max(0f, faBinFlash[i]) * 2f);
            }
        }
        if (faLineFlash > 0f)
        {
            faLineFlash -= Time.deltaTime;
            faCatchLine.color = new Color(0.95f, 0.36f, 0.30f, Mathf.Max(0.2f, faLineFlash * 2.5f));
        }

        // 输入
        int dig = DigitPressed();
        if (dig >= 0 && lowest != null)
            FallingCatch(lowest, dig);
    }

    void FallingCatch(FallingSign item, int dig)
    {
        falling.Remove(item);
        if (dig == item.cat)
        {
            faCaught++;
            faCombo++;
            faBestCombo = Mathf.Max(faBestCombo, faCombo);
            faScore += 100 + faCombo * 20;
            faSpawnInterval = Mathf.Max(0.55f, faSpawnInterval - 0.045f);
            faSpeed = Mathf.Min(400f, faSpeed + 9f);
            faBinFlash[dig] = 0.25f;
            item.state = 1;
            falling.Add(item); // 重新加入做捕获动画
        }
        else
        {
            faCombo = 0;
            faScore = Mathf.Max(0, faScore - 30);
            faBinFlash[dig] = 0.25f;
            Object.Destroy(item.go);
        }
        FallingHud();
    }

    // =====================================================
    //  结算面板（共享）
    // =====================================================
    void BuildResult()
    {
        var rt = Overlay("ResultPanel", canvas.transform, BgColor);
        resultPanel = rt.gameObject;

        MakeText(rt, "挑战结束", 64, TextColor, TextAnchor.MiddleCenter,
            new Vector2(0.1f, 0.78f), new Vector2(0.9f, 0.92f));
        var rank = MakeText(rt, "", 88, CatColor["警告"], TextAnchor.MiddleCenter,
            new Vector2(0.1f, 0.58f), new Vector2(0.9f, 0.78f));
        quizResultRankText = rank;
        loResultRankText = rank;
        faResultRankText = rank;
        var score = MakeText(rt, "", 56, CatColor["警告"], TextAnchor.MiddleCenter,
            new Vector2(0.1f, 0.46f), new Vector2(0.9f, 0.58f));
        quizResultScoreText = score;
        loResultScoreText = score;
        faResultScoreText = score;
        var detail = MakeText(rt, "", 32, SubColor, TextAnchor.MiddleCenter,
            new Vector2(0.1f, 0.34f), new Vector2(0.9f, 0.46f));
        quizResultDetailText = detail;
        loResultDetailText = detail;
        faResultDetailText = detail;

        var menuBtn = MakeButton(rt, "回 主 菜 单", 40,
            new Vector2(0.25f, 0.14f), new Vector2(0.49f, 0.26f), CatColor["指令"]);
        menuBtn.onClick.AddListener(() => SetMode(Mode.Menu));

        var exitBtn = MakeButton(rt, "退 出 选 关", 40,
            new Vector2(0.51f, 0.14f), new Vector2(0.75f, 0.26f), CatColor["禁止"]);
        exitBtn.onClick.AddListener(LevelExit.ToLevelSelect);
    }

    void ShowResult(string title, int score, string detail)
    {
        quizPanel.SetActive(false);
        loadoutPanel.SetActive(false);
        fallingPanel.SetActive(false);
        resultPanel.SetActive(true);

        resultPanel.transform.Find("Text").GetComponent<Text>().text = title;
        quizResultScoreText.text = "总分 " + score;
        quizResultDetailText.text = detail;

        string rank;
        Color rc;
        if (score >= 3000) { rank = "★★★ 安全之神"; rc = CatColor["警告"]; }
        else if (score >= 2000) { rank = "★★ 安全标兵"; rc = OkColor; }
        else if (score >= 1200) { rank = "★ 合格电工"; rc = CatColor["指令"]; }
        else if (score >= 600) { rank = "安全新人，继续加油"; rc = SubColor; }
        else { rank = "再接再厉！"; rc = SubColor; }
        quizResultRankText.text = rank;
        quizResultRankText.color = rc;
        Debug.Log("[安全标志大挑战] " + title + ": " + score + "分 · " + detail);
    }

    // =====================================================
    //  输入与主循环
    // =====================================================
    int DigitPressed()
    {
#if ENABLE_INPUT_SYSTEM
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb == null) return -1;
        for (int i = 0; i < 4; i++)
        {
            var digit = (UnityEngine.InputSystem.Key)((int)UnityEngine.InputSystem.Key.Digit1 + i);
            var numpad = (UnityEngine.InputSystem.Key)((int)UnityEngine.InputSystem.Key.Numpad1 + i);
            if (kb[digit].wasPressedThisFrame || kb[numpad].wasPressedThisFrame)
                return i;
        }
        return -1;
#else
        for (int i = 0; i < 4; i++)
        {
            if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i))
                return i;
        }
        return -1;
#endif
    }

    bool EnterPressed()
    {
#if ENABLE_INPUT_SYSTEM
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb == null) return false;
        return kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.KeypadEnter);
#endif
    }

    bool EscapePressed()
    {
#if ENABLE_INPUT_SYSTEM
        var kb = UnityEngine.InputSystem.Keyboard.current;
        return kb != null && kb.escapeKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Escape);
#endif
    }

    void Update()
    {
        if (EscapePressed())
        {
            SetMode(Mode.Menu);
            return;
        }
        if (mode == Mode.Quiz) QuizUpdate();
        else if (mode == Mode.Falling) FallingUpdate();
    }

    void Shuffle<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            T tmp = list[i];
            list[i] = list[j];
            list[j] = tmp;
        }
    }

    // =====================================================
    //  调试钩子（SendMessage 调用）
    // =====================================================
    /// <summary>进入抢答模式（兼容外部入口）。</summary>
    public void OnStart()
    {
        SetMode(Mode.Quiz);
    }

    public void DebugDumpState()
    {
        Debug.LogFormat("[dump] mode={0} db={1} quizPanel={2} loPanel={3} faPanel={4} fallingItems={5} slots=[{6},{7},{8}] shelf0={9}",
            mode, db != null ? db.Count : -1,
            quizPanel != null, loadoutPanel != null, fallingPanel != null,
            falling.Count,
            loSlots[0] != null ? loSlots[0].name : "null",
            loSlots[1] != null ? loSlots[1].name : "null",
            loSlots[2] != null ? loSlots[2].name : "null",
            loShelf[0] != null ? loShelf[0].name : "null");
    }

    /// <summary>调试：进入抢答模式并自动答完全部题目。</summary>
    public void DebugDemoAutoPlay()
    {
        SetMode(Mode.Quiz);
        for (int i = 0; i < QuizRounds; i++)
        {
            QuizAnswer(quizCorrectIdx);
            QuizOnNext();
        }
    }

    /// <summary>调试：进入装配模式并自动完成 1 轮（停在解析界面）。</summary>
    public void DebugDemoLoadoutOne()
    {
        SetMode(Mode.Loadout);
        LoadoutRoundDemo();
    }

    /// <summary>调试：进入装配模式并自动打完全部 8 轮。</summary>
    public void DebugDemoLoadoutAll()
    {
        SetMode(Mode.Loadout);
        for (int r = 0; r < LoadoutRounds; r++)
        {
            LoadoutRoundDemo();
            LoadoutNext();
        }
    }

    void LoadoutRoundDemo()
    {
        // 从货架上找到三个正确标志依次放入槽
        int slot = 0;
        for (int i = 0; i < 8 && slot < 3; i++)
        {
            if (loShelf[i] != null && System.Array.IndexOf(loCurrent.req, loShelf[i].name) >= 0)
            {
                loSlots[slot] = loShelf[i];
                loSlotImgs[slot].sprite = LoadSprite(loShelf[i].file);
                loSlotBgs[slot].color = new Color(0.15f, 0.22f, 0.32f);
                loShelfBtns[i].interactable = false;
                loShelfBtns[i].GetComponent<Image>().color = new Color(0.10f, 0.11f, 0.14f);
                slot++;
            }
        }
        loSubmitBtn.interactable = true;
        LoadoutSubmit();
    }

    /// <summary>调试：进入天降模式（不打）。</summary>
    public void DebugDemoFalling()
    {
        SetMode(Mode.Falling);
    }

    /// <summary>调试：把当前最低的标志按正确类别接住。</summary>
    public void DebugCatchCorrect()
    {
        if (faEnded)
            return;
        FallingSign lowest = null;
        foreach (var it in falling)
            if (it.state == 0 && (lowest == null || it.y < lowest.y)) lowest = it;
        if (lowest == null)
        {
            FallingSpawn();
            foreach (var it in falling)
                if (it.state == 0 && (lowest == null || it.y < lowest.y)) lowest = it;
        }
        if (lowest != null)
            FallingCatch(lowest, lowest.cat);
    }

    /// <summary>调试：检查全部标志 Sprite 是否可加载。</summary>
    public void DebugCheckSprites()
    {
        int bad = 0;
        foreach (var s in db)
        {
            if (LoadSprite(s.file) == null)
            {
                bad++;
                Debug.LogError("[sprite missing] " + s.file);
            }
        }
        Debug.LogFormat("[sprite check] total={0} missing={1}", db.Count, bad);
    }

    /// <summary>调试：模拟手机点按正确槽位（走 FallingTapBin 触屏路径）。</summary>
    public void DebugTapBinCorrect()
    {
        if (faEnded)
            return;
        FallingSign lowest = null;
        foreach (var it in falling)
            if (it.state == 0 && (lowest == null || it.y < lowest.y)) lowest = it;
        if (lowest == null)
        {
            FallingSpawn();
            foreach (var it in falling)
                if (it.state == 0 && (lowest == null || it.y < lowest.y)) lowest = it;
        }
        if (lowest != null)
            FallingTapBin(lowest.cat);
    }
}
