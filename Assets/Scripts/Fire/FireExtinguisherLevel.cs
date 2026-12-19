using System;
using System.Collections;
using System.Collections.Generic;
using ClimbPole;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 灭火器选型实训 —— 选型判分版。
///
/// 玩法：依次出现 5 个真实火灾场景（配电柜 / 线路插座 / 工作台 / 电缆桥架 / 物料间），
/// 考生从底栏 5 种灭火器（干粉、二氧化碳、水基型、泡沫、金属）中选出最合适的一具。
/// 选对：灭火并给出依据；选错：说明为什么不能用，扣分后重选。
/// 5 轮结束出总分与「灭火器选型对照表」。
///
/// 全部 UI 运行时生成；场景里只需摆好 5 张背景图（挂 BackgroundFitter），
/// 把灭火器图标与火苗帧序列拖到本组件的 Inspector 上即可。
/// </summary>
[DisallowMultipleComponent]
public class FireExtinguisherLevel : MonoBehaviour
{
    // ================================================================
    //  灭火器定义（顺序 = 底栏从左到右）
    // ================================================================
    public class ExtDef
    {
        public string key;    // 判分用的键
        public string name;   // 卡片标题
        public string sub;    // 卡片副标题（适用火灾类别）
        public Sprite icon;
        public ExtRig rig;    // 零件装配数据（可空）
    }

    // ================================================================
    //  轮次定义
    // ================================================================
    public class RoundSpec
    {
        public string title;              // 场景名
        public string sceneObject;        // 场景里的背景物体名
        public string desc;               // 火情描述
        public string correct;            // 正确灭火器 key
        public string why;                // 正确依据
        public Dictionary<string, string> tips; // 错误选项 → 为什么不能用
        public Vector2 flameUV;           // 火焰在背景图中的归一化位置
        public float flameHeight;         // 火焰目标高度（世界单位）
    }

    static Dictionary<string, string> Tips(params string[] kv)
    {
        var d = new Dictionary<string, string>();
        for (int i = 0; i + 1 < kv.Length; i += 2) d[kv[i]] = kv[i + 1];
        return d;
    }

    // —— 答案表：改这里就能改题 ——
    static readonly RoundSpec[] Rounds =
    {
        new RoundSpec
        {
            title = "配电柜火灾",
            sceneObject = "火灾场景1_配电柜_0",
            desc = "配电室内配电柜内部短路起火，柜体仍带电，柜内装有精密仪表和继电器。",
            correct = "二氧化碳",
            why = "二氧化碳灭火器不导电、喷后不留残渣，不会损坏柜内仪表和绝缘，是带电精密设备的首选。",
            tips = Tips(
                "干粉",   "干粉喷后残留大量粉末，会附着在仪表触点上，腐蚀并降低绝缘，精密配电柜不宜使用。",
                "水基型", "水基型灭火器以水为主，导电性极强，扑救带电配电柜会直接触电。",
                "泡沫",   "泡沫液含水导电，还会污染柜内设备，带电火灾严禁使用。",
                "金属",   "金属灭火器（D类）专用于钾、钠、镁等金属火灾，对电气火灾无效。"),
            flameUV = new Vector2(0.50f, 0.47f), flameHeight = 1.55f
        },
        new RoundSpec
        {
            title = "线路插座火灾",
            sceneObject = "火灾场景2_线路插座_0",
            desc = "插座内部接触不良打火，引燃下方纸屑与木地板边角，线路仍然带电。",
            correct = "干粉",
            why = "ABC 干粉既能扑灭纸张木屑这类 A 类固体火，又能用于带电设备，一具灭火器兼顾两种火源。",
            tips = Tips(
                "二氧化碳", "二氧化碳对纸屑这类固体深层火冷却不足，表面扑灭后容易阴燃复燃。",
                "水基型",   "插座线路仍带电，水基型灭火器导电，使用会触电。",
                "泡沫",     "泡沫液导电，且难以渗入纸屑堆内部，带电线路火灾禁用。",
                "金属",     "金属灭火器只对金属火灾有效，对固体和电气火灾都不适用。"),
            flameUV = new Vector2(0.50f, 0.47f), flameHeight = 0.85f
        },
        new RoundSpec
        {
            title = "工作台火灾",
            sceneObject = "火灾场景3_工作台_0",
            desc = "工作台上洒落的机油与清洗剂被电烙铁引燃，油面明火正在蔓延。",
            correct = "泡沫",
            why = "泡沫灭火器喷出的泡沫能覆盖在油面上，隔绝空气并冷却，是 B 类液体火灾的专用手段。",
            tips = Tips(
                "干粉",     "干粉能压住火苗，但对油面覆盖不严，高温油液很容易再次复燃。",
                "二氧化碳", "二氧化碳对油类液体冷却能力有限，扑灭后油温仍高，极易复燃。",
                "水基型",   "水柱直接冲击油面会让燃油飞溅，火势反而扩散。",
                "金属",     "金属灭火器对液体火灾无效。"),
            flameUV = new Vector2(0.395f, 0.47f), flameHeight = 0.95f
        },
        new RoundSpec
        {
            title = "电缆桥架火灾",
            sceneObject = "火灾场景4_电缆桥架_0",
            desc = "走廊上方电缆桥架内电缆短路起火，桥架狭长、烟雾浓重，电缆仍带电。",
            correct = "二氧化碳",
            why = "二氧化碳不导电、无残留，喷流能伸进桥架缝隙，不会二次损坏电缆和桥架内设备。",
            tips = Tips(
                "干粉",   "干粉残留粉末会附着在电缆和桥架上，清理困难，还会降低绝缘性能。",
                "水基型", "桥架内电缆带电，水基型导电，会沿水流触电。",
                "泡沫",   "泡沫含水导电，而且很难进入桥架内部，压不住里面的火。",
                "金属",   "金属灭火器不适用于电缆火灾。"),
            flameUV = new Vector2(0.41f, 0.795f), flameHeight = 1.05f
        },
        new RoundSpec
        {
            title = "物料间火灾",
            sceneObject = "火灾场景5_物料间_0",
            desc = "物料间堆放的纸箱、木料和棉纱被引燃，属于典型 A 类固体火灾，火已深入堆垛内部。",
            correct = "水基型",
            why = "水基型灭火器含水量大、渗透性强，能深入纸箱堆内部冷却降温，防止阴燃复燃。",
            tips = Tips(
                "干粉",     "干粉对堆垛深层火渗透差，表面压灭后内部仍在阴燃，容易复燃。",
                "二氧化碳", "二氧化碳冷却能力弱，对固体深层火效果差，很快会复燃。",
                "泡沫",     "泡沫也能灭 A 类火，但对纸箱堆的渗透和冷却不如水基型彻底。",
                "金属",     "金属灭火器只用于钾、钠、镁等金属火灾，对纸箱木材无效。"),
            flameUV = new Vector2(0.50f, 0.42f), flameHeight = 1.30f
        },
    };

    // ================================================================
    //  Inspector
    // ================================================================
    [Header("灭火器图标（顺序：干粉 / 二氧化碳 / 水基型 / 泡沫 / 金属）")]
    public Sprite[] extinguisherIcons = new Sprite[5];

    /// <summary>
    /// 灭火器零件装配数据：瓶体 + 阀座总成 + 上压把 + 保险销拉环 + 喷射总成拼成一具完整灭火器。
    /// 像素坐标都以各自的零件图为准（美术是同一模型分件渲染，各件远近不同，用 z 归一）。
    /// </summary>
    [Serializable]
    public class ExtRig
    {
        public Sprite body, valve, handle, pin, hose;
        public float z = 1f;                                   // 该型号相对标准件的渲染比例
        public Vector2 stem;                                   // 阀座总成：螺纹底中心
        public Vector2 dome;                                   // 瓶体：顶部圆顶中心
        public Vector2 hPivot;                                 // 上压把：转轴孔
        public Vector2 pinFrac = new Vector2(0.23f, 0.49f);    // 保险销：拉环圆心（归一化）
        public Vector2 hoseFrac = new Vector2(0.93f, 0.005f);  // 喷射总成：接头位置（归一化）
        public Vector2 nozzleFrac = new Vector2(0.28f, 0.94f); // 喷射总成：喷口位置（归一化）
        public bool hoseFlip;                                  // 软管方向反了（接头在左上）就镜像

        public bool ready
        {
            get { return body != null && valve != null && handle != null && pin != null && hose != null; }
        }
    }

    [Header("灭火器零件（顺序同上；留空则该型号退回单张图标）")]
    public ExtRig[] extRigs = new ExtRig[5];

    [Header("火苗帧序列")]
    public Sprite[] flameSmall;
    public Sprite[] flameMedium;
    public Sprite[] flameLarge;

    [Header("计分")]
    public int fullScore = 20;      // 每轮满分
    public int penalty = 6;         // 每错一次扣分
    public int minScore = 8;        // 每轮最低分

    [Header("游戏化元素")]
    public bool enableCombo = true;         // 显示连击
    public bool enableAchievements = true;  // 启用成就系统

    [Header("灭火操作模式")]
    public bool requireNozzleAim = true;    // true = 只有喷头对准火焰才灭火；false = 压把一按就灭火
    public float aimRange = 520f;           // 有效射程：喷口到火焰根部的距离上限（画布单位，转喷头瞄准后放宽）
    public float extinguishNeed = 1.15f;    // 对准后需要持续喷射多久才把火压灭（秒）

    // 游戏化状态
    int currentCombo = 0;                   // 连击 = 连续选对的轮数，选错清零
    readonly Queue<Achievement> achievementQueue = new Queue<Achievement>();   // 排队等待弹出的成就
    Coroutine achievementRoutine;
    float roundStartTime = 0f;              // 本轮开始时间

    // 成就定义
    class Achievement
    {
        public string id;
        public string name;
        public string description;
        public bool unlocked;

        public Achievement(string id, string name, string desc)
        {
            this.id = id;
            this.name = name;
            this.description = desc;
            this.unlocked = false;
        }
    }

    Achievement[] achievements = new Achievement[]
    {
        new Achievement("first_blood", "初露锋芒", "第一次答对"),
        new Achievement("combo_3", "连击大师", "达成3连击"),
        new Achievement("combo_5", "势不可挡", "达成5连击"),
        new Achievement("perfect", "完美主义", "一轮满分通过"),
        new Achievement("speed_demon", "速度恶魔", "10秒内答对"),
        new Achievement("all_perfect", "百战百胜", "全部满分通过"),
        new Achievement("fire_master", "灭火大师", "完成全部实训")
    };

    // ================================================================
    //  配色
    // ================================================================
    static readonly Color Ink = new Color(0.92f, 0.95f, 0.98f, 1f);
    static readonly Color Muted = new Color(0.68f, 0.75f, 0.82f, 1f);
    static readonly Color Dim = new Color(0.48f, 0.56f, 0.64f, 1f);
    static readonly Color Amber = new Color(1f, 0.68f, 0.22f, 1f);
    static readonly Color Good = new Color(0.24f, 0.78f, 0.48f, 1f);
    static readonly Color Bad = new Color(0.89f, 0.35f, 0.30f, 1f);
    static readonly Color CardFill = new Color(0.055f, 0.085f, 0.13f, 0.94f);
    static readonly Color CardLine = new Color(0.30f, 0.40f, 0.50f, 0.55f);
    static readonly Color BarFill = new Color(0.03f, 0.05f, 0.08f, 0.86f);

    // ================================================================
    //  运行时
    // ================================================================
    List<ExtDef> exts = new List<ExtDef>();
    List<SpriteRenderer> backgrounds = new List<SpriteRenderer>();
    List<FlameFlicker> flames = new List<FlameFlicker>();
    List<FlameFlicker> satFlames = new List<FlameFlicker>();   // 全部伴生小火苗（切轮/重开时统一隐藏）
    List<FlameFlicker>[] satByRound;                            // 每轮火场的伴生小火苗
    List<Image> cardFrames = new List<Image>();
    List<UIButton> cardButtons = new List<UIButton>();
    List<CanvasGroup> cardGroups = new List<CanvasGroup>();

    Canvas canvas;
    RectTransform trayRoot, infoCard, feedbackRoot, resultRoot, introRoot, fadeRoot;
    CanvasGroup infoGroup, trayGroup;
    FireDrill drill;
    ExtDef pendingExt;
    Text titleLabel, scoreLabel, infoTitle, infoDesc, feedbackTitle, feedbackBody, feedbackBtnLabel;
    Image feedbackPanel, feedbackIcon;
    CanvasGroup fadeGroup, feedbackGroup, resultGroup, introGroup;
    UIButton feedbackBtn;
    Text resultScore, resultGrade, resultNote;
    RectTransform resultRows;

    // 游戏化UI元素
    Text comboLabel;
    CanvasGroup comboGroup, achievementGroup;
    RectTransform achievementRoot;
    Text achievementTitle, achievementDesc;
    Image achievementIcon;

    int roundIndex = -1;
    int[] mistakes;
    bool answered, busy;
    float startTime;

    static Font uiFont;
    public static Font UiFont
    {
        get
        {
            if (uiFont != null) return uiFont;
            uiFont = Resources.Load<Font>("Scene4ChineseFont");
            if (uiFont == null) uiFont = UITheme.Font;
            return uiFont;
        }
    }

    // ================================================================
    //  生命周期
    // ================================================================
    void Awake()
    {
        EnsureEventSystem();
        BuildExtList();
        CollectBackgrounds();

        mistakes = new int[Rounds.Length];
        for (int i = 0; i < mistakes.Length; i++) mistakes[i] = 0;

        BuildCanvas();
        BuildTopBar();
        BuildInfoCard();
        BuildTray();
        BuildFeedback();
        BuildResult();
        BuildIntro();
        BuildFade();
        BuildGameificationUI();  // 添加游戏化UI
        drill = FireDrill.Create(canvas.transform);
        drill.requireNozzleAim = requireNozzleAim;
        drill.aimRange = aimRange;
        drill.extinguishNeed = extinguishNeed;
        CreateFlames();
    }

    void BuildGameificationUI()
    {
        if (enableCombo) BuildComboUI();
        if (enableAchievements) BuildAchievementUI();
    }

    void BuildComboUI()
    {
        var comboRoot = Node(canvas.transform, "连击显示");
        Place(comboRoot, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-220f, -140f), new Vector2(-20f, -90f));
        comboGroup = comboRoot.gameObject.AddComponent<CanvasGroup>();
        comboGroup.alpha = 0f;

        var bg = PanelStroked(comboRoot, "连击底", new Color(0.8f, 0.4f, 0.1f, 0.9f), new Color(1f, 0.8f, 0.4f, 0.8f), 12, 2f);
        Stretch(bg.rectTransform, 0f, 0f, 0f, 0f);

        comboLabel = Label(comboRoot, "0 连击", 24, Color.white, TextAnchor.MiddleCenter, true);
        Place(comboLabel.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(10f, -15f), new Vector2(-10f, 15f));
    }

    void BuildAchievementUI()
    {
        achievementRoot = Node(canvas.transform, "成就提示");
        Place(achievementRoot, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-200f, -180f), new Vector2(200f, -100f));
        achievementGroup = achievementRoot.gameObject.AddComponent<CanvasGroup>();
        achievementGroup.alpha = 0f;

        var bg = PanelStroked(achievementRoot, "成就底", new Color(0.2f, 0.6f, 0.3f, 0.95f), new Color(0.4f, 0.9f, 0.5f, 0.8f), 16, 3f);
        Stretch(bg.rectTransform, 0f, 0f, 0f, 0f);

        // 成就图标（星星）
        achievementIcon = Node(achievementRoot, "图标").gameObject.AddComponent<Image>();
        achievementIcon.sprite = CreateStarSprite();
        achievementIcon.color = new Color(1f, 0.9f, 0.3f);
        achievementIcon.raycastTarget = false;   // 提示卡看不见时也不能挡住下面的点击
        Place(achievementIcon.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(15f, -25f), new Vector2(65f, 25f));

        achievementTitle = Label(achievementRoot, "", 22, Color.white, TextAnchor.MiddleLeft, true);
        Place(achievementTitle.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(80f, -15f), new Vector2(-10f, 15f));

        achievementDesc = Label(achievementRoot, "", 16, new Color(0.9f, 0.95f, 0.9f), TextAnchor.MiddleLeft);
        Place(achievementDesc.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(80f, 8f), new Vector2(-10f, 28f));
    }

    Sprite CreateStarSprite()
    {
        int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        float center = size * 0.5f;
        var px = new Color32[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - center;
                float dy = y + 0.5f - center;
                float angle = Mathf.Atan2(dy, dx);
                float dist = Mathf.Sqrt(dx * dx + dy * dy);

                // 五角星形状
                float starRadius = center * 0.8f;
                float innerRadius = center * 0.4f;
                float pointAngle = Mathf.PI * 2f / 5f;
                float currentAngle = Mathf.Repeat(angle + Mathf.PI * 0.5f, pointAngle);
                float radius = Mathf.Lerp(starRadius, innerRadius, currentAngle / pointAngle);

                if (dist <= radius)
                {
                    px[y * size + x] = new Color32(255, 255, 255, 255);
                }
                else
                {
                    px[y * size + x] = new Color32(255, 255, 255, 0);
                }
            }
        }

        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    void Start()
    {
        PurgeLegacyModules();
        StartCoroutine(PurgeLegacyNextFrame());
        ShowIntro();
    }

    // 项目里 LowVoltageShockRescue / ShockDrillSwitcher 用 RuntimeInitializeOnLoadMethod
    // 在「任何场景」自动生成触电演练模块。本场景不需要，运行时清掉，避免盖住火场画面。
    static readonly string[] LegacyRoots =
    {
        "低压触电应急处理", "触电演练切换", "漏电电缆", "安全区", "心肺复苏手势"
    };

    void PurgeLegacyModules()
    {
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        foreach (var go in scene.GetRootGameObjects())
        {
            if (go == null) continue;
            for (int i = 0; i < LegacyRoots.Length; i++)
            {
                if (go.name != LegacyRoots[i]) continue;
                Destroy(go);
                break;
            }
        }
    }

    IEnumerator PurgeLegacyNextFrame()
    {
        yield return null;
        PurgeLegacyModules();
    }

    void BuildExtList()
    {
        exts.Clear();
        exts.Add(new ExtDef { key = "干粉",     name = "干粉灭火器",   sub = "ABC 干粉 · 固体 / 液体 / 带电" });
        exts.Add(new ExtDef { key = "二氧化碳", name = "二氧化碳灭火器", sub = "CO₂ · 带电设备 / 精密仪器" });
        exts.Add(new ExtDef { key = "水基型",   name = "水基型灭火器", sub = "水雾 · 固体可燃物" });
        exts.Add(new ExtDef { key = "泡沫",     name = "泡沫灭火器",   sub = "泡沫 · 油类液体" });
        exts.Add(new ExtDef { key = "金属",     name = "金属灭火器",   sub = "D 类 · 钾钠镁等金属" });
        for (int i = 0; i < exts.Count; i++)
        {
            if (extinguisherIcons != null && i < extinguisherIcons.Length)
                exts[i].icon = extinguisherIcons[i];
            if (extRigs != null && i < extRigs.Length)
                exts[i].rig = extRigs[i];
        }
    }

    void CollectBackgrounds()
    {
        backgrounds.Clear();

        // 背景物体在场景里是「只留第一张可见」的，GameObject.Find 找不到禁用对象，
        // 所以先按父节点找，再兜底全场景扫描（含未激活）。
        var root = GameObject.Find("火灾场景");
        var all = FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include);

        for (int i = 0; i < Rounds.Length; i++)
        {
            SpriteRenderer sr = null;
            if (root != null)
            {
                var t = root.transform.Find(Rounds[i].sceneObject);
                if (t != null) sr = t.GetComponent<SpriteRenderer>();
            }
            if (sr == null)
            {
                for (int k = 0; k < all.Length; k++)
                    if (all[k] != null && all[k].name == Rounds[i].sceneObject) { sr = all[k]; break; }
            }

            if (sr == null) Debug.LogWarning("[灭火器] 场景里找不到背景：" + Rounds[i].sceneObject);
            backgrounds.Add(sr);
            // 开场先留一张背景做底，避免黑屏
            if (sr != null) sr.gameObject.SetActive(i == 0);
        }
    }

    static void EnsureEventSystem()
    {
        if (UnityEngine.Object.FindAnyObjectByType<EventSystem>() != null) return;
        var go = new GameObject("EventSystem");
        go.AddComponent<EventSystem>();
        var m = go.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
        if (m == null) go.AddComponent<StandaloneInputModule>();
    }

    // ================================================================
    //  画布
    // ================================================================
    void BuildCanvas()
    {
        var go = new GameObject("灭火器实训UI", typeof(RectTransform));
        go.transform.SetParent(transform, false);
        canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 320;
        go.AddComponent<GraphicRaycaster>();
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1536f, 864f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
    }

    // ---------------------------------------------------------------- 控件助手
    static RectTransform Node(Transform parent, string name)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    static RectTransform Stretch(RectTransform rt, float l, float b, float r, float t)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(l, b);
        rt.offsetMax = new Vector2(-r, -t);
        return rt;
    }

    static RectTransform Place(RectTransform rt, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
    {
        rt.anchorMin = aMin;
        rt.anchorMax = aMax;
        rt.offsetMin = oMin;
        rt.offsetMax = oMax;
        return rt;
    }

    static Image Panel(Transform parent, string name, Color color, int radius)
    {
        var rt = Node(parent, name);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = SpriteFactory.RoundedSlice(radius, color);
        img.type = Image.Type.Sliced;
        img.color = Color.white;
        img.raycastTarget = false;
        return img;
    }

    static Image PanelStroked(Transform parent, string name, Color fill, Color stroke, int radius, float w)
    {
        var rt = Node(parent, name);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = SpriteFactory.RoundedSlice(radius, fill, stroke, w);
        img.type = Image.Type.Sliced;
        img.color = Color.white;
        img.raycastTarget = false;
        return img;
    }

    static Text Label(Transform parent, string text, int size, Color color,
        TextAnchor anchor = TextAnchor.MiddleLeft, bool bold = false)
    {
        var rt = Node(parent, "Label");
        var t = rt.gameObject.AddComponent<Text>();
        t.font = UiFont;
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = anchor;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        t.supportRichText = true;
        if (bold) t.fontStyle = FontStyle.Bold;
        return t;
    }

    static UIButton Btn(Transform parent, string label, int size, Color bg, System.Action onClick, int radius = 14)
    {
        var panel = PanelStroked(parent, "Btn_" + label, bg, new Color(1f, 1f, 1f, 0.16f), radius, 2f);
        panel.raycastTarget = true;
        var btn = panel.gameObject.AddComponent<Button>();
        btn.targetGraphic = panel;
        var cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
        cb.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f);
        cb.selectedColor = Color.white;
        cb.fadeDuration = 0.08f;
        btn.colors = cb;
        if (onClick != null) btn.onClick.AddListener(() => onClick());

        var text = Label(panel.transform, label, size, Color.white, TextAnchor.MiddleCenter, true);
        Stretch(text.rectTransform, 12f, 4f, 12f, 4f);

        var group = panel.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = true;

        return new UIButton { rect = panel.rectTransform, button = btn, bg = panel, label = text, group = group };
    }

    /// <summary>给 FireDrill 复用的按钮工厂。</summary>
    public static UIButton MakeButton(Transform parent, string label, int size, Color bg, System.Action onClick)
    {
        return Btn(parent, label, size, bg, onClick);
    }

    // ================================================================
    //  顶栏
    // ================================================================
    void BuildTopBar()
    {
        var bar = Panel(canvas.transform, "顶栏", BarFill, 0);
        Place(bar.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -78f), new Vector2(0f, 0f));

        var restart = Btn(bar.transform, "重新开始", 20, new Color(0.12f, 0.17f, 0.24f, 0.9f), Restart, 10);
        Place(restart.rect, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(22f, -24f), new Vector2(150f, 24f));

        // 常驻返回选关大厅：放在「重新开始」右侧，顶栏左侧空位
        var back = Btn(bar.transform, "返回选关", 20, new Color(0.12f, 0.44f, 0.30f, 0.92f), LevelExit.ToLevelSelect, 10);
        Place(back.rect, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(166f, -24f), new Vector2(316f, 24f));

        titleLabel = Label(bar.transform, "", 26, Ink, TextAnchor.MiddleCenter, true);
        Place(titleLabel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(-360f, -24f), new Vector2(360f, 24f));

        scoreLabel = Label(bar.transform, "", 22, Amber, TextAnchor.MiddleRight, true);
        Place(scoreLabel.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(-260f, -22f), new Vector2(-24f, 22f));
    }

    // ================================================================
    //  火情卡
    // ================================================================
    void BuildInfoCard()
    {
        var card = PanelStroked(canvas.transform, "火情卡", CardFill, CardLine, 14, 2f);
        infoCard = card.rectTransform;
        infoGroup = card.gameObject.AddComponent<CanvasGroup>();
        infoGroup.alpha = 0f;
        Place(infoCard, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -304f), new Vector2(520f, -100f));

        var chip = Panel(card.transform, "标签", new Color(0.85f, 0.32f, 0.18f, 0.95f), 8);
        Place(chip.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -52f), new Vector2(96f, -18f));
        var chipText = Label(chip.transform, "火情", 18, Color.white, TextAnchor.MiddleCenter, true);
        Stretch(chipText.rectTransform, 2f, 1f, 2f, 1f);

        infoTitle = Label(card.transform, "", 27, Ink, TextAnchor.MiddleLeft, true);
        Place(infoTitle.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(108f, -52f), new Vector2(-16f, -16f));

        infoDesc = Label(card.transform, "", 20, Muted, TextAnchor.UpperLeft);
        Place(infoDesc.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f),
            new Vector2(20f, 14f), new Vector2(-18f, -62f));
        infoDesc.lineSpacing = 1.25f;
    }

    // ================================================================
    //  底栏灭火器卡片
    // ================================================================
    void BuildTray()
    {
        var tray = Panel(canvas.transform, "底栏", new Color(0.02f, 0.04f, 0.06f, 0.78f), 0);
        trayRoot = tray.rectTransform;
        trayGroup = tray.gameObject.AddComponent<CanvasGroup>();
        Place(trayRoot, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(0f, 286f));

        var hint = Label(tray.transform, "从下面选出最合适的灭火器", 19, Dim, TextAnchor.MiddleCenter);
        Place(hint.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -34f), new Vector2(0f, -8f));

        float w = 232f, gap = 16f, h = 216f;
        float total = exts.Count * w + (exts.Count - 1) * gap;
        float x0 = -total * 0.5f + w * 0.5f;

        for (int i = 0; i < exts.Count; i++)
        {
            var def = exts[i];
            var frame = PanelStroked(tray.transform, "卡_" + def.key, CardFill, CardLine, 14, 2f);
            frame.raycastTarget = true;
            Place(frame.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(x0 + i * (w + gap) - w * 0.5f, 14f),
                new Vector2(x0 + i * (w + gap) + w * 0.5f, 14f + h));
            cardFrames.Add(frame);

            var btn = frame.gameObject.AddComponent<Button>();
            btn.targetGraphic = frame;
            var cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.10f, 1.10f, 1.10f, 1f);
            cb.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            cb.selectedColor = Color.white;
            cb.fadeDuration = 0.08f;
            btn.colors = cb;
            int idx = i;
            btn.onClick.AddListener(() => Choose(idx));

            var group = frame.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = true;
            cardGroups.Add(group);

                if (def.icon != null)
                {
                    var icon = Node(frame.transform, "图标");
                    var img = icon.gameObject.AddComponent<Image>();
                    img.sprite = def.icon;
                    img.preserveAspect = true;
                    img.raycastTarget = false;
                    Place(icon, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-82f, -138f), new Vector2(82f, -4f));
                }

                var name = Label(frame.transform, def.name, 20, Ink, TextAnchor.MiddleCenter, true);
                Place(name.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(6f, 36f), new Vector2(-6f, 64f));

                var sub = Label(frame.transform, def.sub, 15, Dim, TextAnchor.MiddleCenter);
                Place(sub.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(6f, 12f), new Vector2(-6f, 34f));

            cardButtons.Add(new UIButton { rect = frame.rectTransform, button = btn, bg = frame, label = name, group = group });
        }
    }

    // ================================================================
    //  判定弹窗
    // ================================================================
    void BuildFeedback()
    {
        var root = Node(canvas.transform, "判定层");
        feedbackRoot = root;
        Stretch(root, 0f, 0f, 0f, 0f);
        feedbackGroup = root.gameObject.AddComponent<CanvasGroup>();
        feedbackGroup.alpha = 0f;
        feedbackGroup.blocksRaycasts = false;
        feedbackGroup.interactable = false;

        var dim = Panel(root, "遮罩", new Color(0.01f, 0.03f, 0.05f, 0.55f), 0);
        Stretch(dim.rectTransform, 0f, 0f, 0f, 0f);
        dim.raycastTarget = true;

        feedbackPanel = PanelStroked(root, "判定卡", new Color(0.06f, 0.09f, 0.13f, 0.98f), CardLine, 18, 2f);
        Place(feedbackPanel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(-390f, -190f), new Vector2(390f, 190f));

        // 左侧色条：直接用一个纯色 Image（不用 9 宫格，窄条会被边框压没）
        var bar = Node(feedbackPanel.transform, "色条");
        feedbackIcon = bar.gameObject.AddComponent<Image>();
        feedbackIcon.color = Good;
        feedbackIcon.raycastTarget = false;
        bar.anchorMin = new Vector2(0f, 0f);
        bar.anchorMax = new Vector2(0f, 1f);
        bar.offsetMin = new Vector2(0f, 0f);
        bar.offsetMax = new Vector2(7f, 0f);

        feedbackTitle = Label(feedbackPanel.transform, "", 34, Good, TextAnchor.MiddleLeft, true);
        Place(feedbackTitle.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(34f, -92f), new Vector2(-30f, -34f));

        feedbackBody = Label(feedbackPanel.transform, "", 21, Muted, TextAnchor.UpperLeft);
        Place(feedbackBody.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f),
            new Vector2(34f, 96f), new Vector2(-34f, -100f));
        feedbackBody.lineSpacing = 1.3f;

        feedbackBtn = Btn(feedbackPanel.transform, "下一轮", 22, new Color(0.16f, 0.45f, 0.32f, 0.95f), null, 12);
        Place(feedbackBtn.rect, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-220f, 26f), new Vector2(-34f, 78f));
        feedbackBtnLabel = feedbackBtn.label;
    }

    void ShowFeedback(bool ok, string title, string body, string btnLabel, System.Action onClick)
    {
        feedbackTitle.text = title;
        feedbackTitle.color = ok ? Good : Bad;
        feedbackIcon.color = ok ? Good : Bad;
        feedbackBody.text = body;
        feedbackBtnLabel.text = btnLabel;
        feedbackBtn.bg.sprite = SpriteFactory.RoundedSlice(12,
            ok ? new Color(0.16f, 0.45f, 0.32f, 0.95f) : new Color(0.42f, 0.22f, 0.20f, 0.95f),
            new Color(1f, 1f, 1f, 0.16f), 2f);
        feedbackBtn.bg.type = Image.Type.Sliced;
        feedbackBtn.button.onClick.RemoveAllListeners();
        if (onClick != null) feedbackBtn.button.onClick.AddListener(() => onClick());

        FadeTo(feedbackGroup, 1f, 0.16f);
        feedbackGroup.blocksRaycasts = true;
        feedbackGroup.interactable = true;
    }

    void HideFeedback()
    {
        FadeTo(feedbackGroup, 0f, 0.14f);
        feedbackGroup.blocksRaycasts = false;
        feedbackGroup.interactable = false;
    }

    // ================================================================
    //  结算
    // ================================================================
    void BuildResult()
    {
        var root = Node(canvas.transform, "结算层");
        resultRoot = root;
        Stretch(root, 0f, 0f, 0f, 0f);
        resultGroup = root.gameObject.AddComponent<CanvasGroup>();
        resultGroup.alpha = 0f;
        resultGroup.blocksRaycasts = false;
        resultGroup.interactable = false;

        var dim = Panel(root, "遮罩", new Color(0.01f, 0.03f, 0.05f, 0.86f), 0);
        Stretch(dim.rectTransform, 0f, 0f, 0f, 0f);
        dim.raycastTarget = true;

        var card = PanelStroked(root, "结算卡", new Color(0.055f, 0.085f, 0.13f, 0.99f), CardLine, 18, 2f);
        Place(card.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(-470f, -330f), new Vector2(470f, 330f));

        var head = Label(card.transform, "实训完成 · 选型成绩", 22, Dim, TextAnchor.MiddleLeft, true);
        Place(head.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(36f, -60f), new Vector2(-36f, -26f));

        resultScore = Label(card.transform, "", 64, Amber, TextAnchor.MiddleLeft, true);
        Place(resultScore.rectTransform, new Vector2(0f, 1f), new Vector2(0.5f, 1f),
            new Vector2(36f, -140f), new Vector2(-10f, -62f));

        resultGrade = Label(card.transform, "", 30, Ink, TextAnchor.MiddleRight, true);
        Place(resultGrade.rectTransform, new Vector2(0.5f, 1f), new Vector2(1f, 1f),
            new Vector2(10f, -132f), new Vector2(-36f, -68f));

        resultNote = Label(card.transform, "", 19, Muted, TextAnchor.MiddleLeft);
        Place(resultNote.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(36f, -196f), new Vector2(-36f, -146f));

        var line = Panel(card.transform, "分隔", new Color(1f, 1f, 1f, 0.10f), 0);
        Place(line.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(36f, -206f), new Vector2(-36f, -205f));

        var tableHead = Label(card.transform, "灭火器选型对照表", 20, Dim, TextAnchor.MiddleLeft, true);
        Place(tableHead.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(36f, -242f), new Vector2(-36f, -212f));

        resultRows = Node(card.transform, "对照表");
        Place(resultRows, new Vector2(0f, 0f), new Vector2(1f, 1f),
            new Vector2(36f, 96f), new Vector2(-36f, -252f));

        var again = Btn(card.transform, "再练一次", 22, new Color(0.16f, 0.40f, 0.58f, 0.95f), Restart, 12);
        Place(again.rect, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-340f, 30f), new Vector2(-120f, 82f));

        var exit = Btn(card.transform, "返回选关", 22, new Color(0.16f, 0.44f, 0.30f, 0.95f), LevelExit.ToLevelSelect, 12);
        Place(exit.rect, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(120f, 30f), new Vector2(340f, 82f));
    }

    void FillResultTable()
    {
        for (int i = resultRows.childCount - 1; i >= 0; i--)
            Destroy(resultRows.GetChild(i).gameObject);

        float rowH = 42f;
        for (int i = 0; i < Rounds.Length; i++)
        {
            float y = -i * rowH;
            var bg = Panel(resultRows, "行" + i, new Color(1f, 1f, 1f, i % 2 == 0 ? 0.035f : 0.015f), 6);
            Place(bg.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, y - rowH + 4f), new Vector2(0f, y));

            var name = Label(resultRows, (i + 1) + ". " + Rounds[i].title, 19, Ink, TextAnchor.MiddleLeft);
            Place(name.rectTransform, new Vector2(0f, 1f), new Vector2(0.42f, 1f),
                new Vector2(14f, y - rowH + 4f), new Vector2(0f, y));

            var ans = Label(resultRows, Rounds[i].correct + "灭火器", 19, Amber, TextAnchor.MiddleLeft, true);
            Place(ans.rectTransform, new Vector2(0.42f, 1f), new Vector2(0.72f, 1f),
                new Vector2(0f, y - rowH + 4f), new Vector2(0f, y));

            string mark = mistakes[i] == 0 ? "一次选对" : ("错 " + mistakes[i] + " 次");
            var score = Label(resultRows, mark, 18, mistakes[i] == 0 ? Good : Bad, TextAnchor.MiddleRight);
            Place(score.rectTransform, new Vector2(0.72f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, y - rowH + 4f), new Vector2(-14f, y));
        }
    }

    // ================================================================
    //  开场
    // ================================================================
    void BuildIntro()
    {
        var root = Node(canvas.transform, "开场层");
        introRoot = root;
        Stretch(root, 0f, 0f, 0f, 0f);
        introGroup = root.gameObject.AddComponent<CanvasGroup>();
        introGroup.alpha = 1f;

        var dim = Panel(root, "遮罩", new Color(0.01f, 0.03f, 0.05f, 0.82f), 0);
        Stretch(dim.rectTransform, 0f, 0f, 0f, 0f);
        dim.raycastTarget = true;

        var card = PanelStroked(root, "开场卡", new Color(0.06f, 0.09f, 0.13f, 0.98f), CardLine, 18, 2f);
        Place(card.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(-400f, -230f), new Vector2(400f, 230f));

        var title = Label(card.transform, "灭火器选型实训", 40, Ink, TextAnchor.MiddleCenter, true);
        Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(24f, -104f), new Vector2(-24f, -34f));

        var sub = Label(card.transform, "5 个真实火场 · 选对灭火器才能扑得灭", 20, Amber, TextAnchor.MiddleCenter);
        Place(sub.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(24f, -140f), new Vector2(-24f, -108f));

        string body =
            "① 每轮给出一个火灾场景，看清燃烧物和是否带电。\n" +
            "② 从底栏 5 种灭火器里选出最合适的一具，点一下即判定。\n" +
            "③ 选错会说明为什么不能用，并扣分；选对给出依据。\n" +
            "④ 5 轮结束按总分评级，并附灭火器选型对照表。";
        var text = Label(card.transform, body, 20, Muted, TextAnchor.UpperLeft);
        Place(text.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f),
            new Vector2(42f, 96f), new Vector2(-42f, -156f));
        text.lineSpacing = 1.45f;

        var start = Btn(card.transform, "开始实训", 24, new Color(0.80f, 0.34f, 0.16f, 0.96f), StartRun, 12);
        Place(start.rect, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-120f, 30f), new Vector2(120f, 88f));

        // 开场卡内也要能直接回选关大厅（开场遮罩盖住了顶栏的返回键）
        var back = Btn(card.transform, "返回选关", 24, new Color(0.20f, 0.27f, 0.36f, 0.96f), LevelExit.ToLevelSelect, 12);
        Place(back.rect, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-360f, 30f), new Vector2(-140f, 88f));
    }

    // ================================================================
    //  黑场过渡
    // ================================================================
    void BuildFade()
    {
        var root = Node(canvas.transform, "黑场");
        fadeRoot = root;
        Stretch(root, 0f, 0f, 0f, 0f);
        var img = root.gameObject.AddComponent<Image>();
        img.color = new Color(0.01f, 0.02f, 0.03f, 1f);
        img.raycastTarget = false;
        fadeGroup = root.gameObject.AddComponent<CanvasGroup>();
        fadeGroup.alpha = 1f;
        fadeGroup.blocksRaycasts = false;
    }

    IEnumerator FadeGroup(CanvasGroup g, float target, float dur)
    {
        if (g == null) yield break;
        float from = g.alpha, t = 0f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            g.alpha = Mathf.Lerp(from, target, Mathf.Clamp01(t / dur));
            yield return null;
        }
        g.alpha = target;
    }

    readonly Dictionary<CanvasGroup, Coroutine> fades = new Dictionary<CanvasGroup, Coroutine>();

    /// <summary>淡入淡出（同一层同时只跑一条，避免两条协程互相拉扯）。</summary>
    void FadeTo(CanvasGroup g, float target, float dur)
    {
        if (g == null) return;
        StopFade(g);
        fades[g] = StartCoroutine(FadeGroup(g, target, dur));
    }

    void StopFade(CanvasGroup g)
    {
        if (g == null) return;
        Coroutine c;
        if (fades.TryGetValue(g, out c) && c != null) StopCoroutine(c);
        fades.Remove(g);
    }

    // ================================================================
    //  火焰
    // ================================================================
    // 伴生小火苗：相对主火焰根部的偏移（×主火焰高度）与高度比例，每轮 3 簇
    static readonly Vector2[] SatOffsets = { new Vector2(-1.15f, -0.02f), new Vector2(1.20f, -0.03f), new Vector2(0.50f, -0.01f) };
    static readonly float[] SatSizes = { 0.55f, 0.44f, 0.34f };

    void CreateFlames()
    {
        flames.Clear();
        satFlames.Clear();
        satByRound = new List<FlameFlicker>[Rounds.Length];
        var root = new GameObject("火焰").transform;
        root.SetParent(transform, false);

        for (int i = 0; i < Rounds.Length; i++)
        {
            var go = new GameObject("火焰_" + Rounds[i].title);
            go.transform.SetParent(root, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.material = SpriteFactory.SpriteMaterial;
            sr.sortingOrder = 12;

            var ff = go.AddComponent<FlameFlicker>();
            ff.SetFrames(FramesFor(Rounds[i].flameHeight), Rounds[i].flameHeight);
            ff.SetSorting(12);
            go.SetActive(false);
            flames.Add(ff);

            // ---- 伴生小火苗：主火焰左右各一簇 + 火根前一撮小的，火场更有气势 ----
            satByRound[i] = new List<FlameFlicker>();
            float mainH = Rounds[i].flameHeight;
            for (int s = 0; s < SatOffsets.Length; s++)
            {
                float sh = mainH * SatSizes[s];
                var sgo = new GameObject("火焰_" + Rounds[i].title + "_伴" + (s + 1));
                sgo.transform.SetParent(root, false);
                var ssr = sgo.AddComponent<SpriteRenderer>();
                ssr.material = SpriteFactory.SpriteMaterial;
                ssr.sortingOrder = 11 - s;               // 略低于主火焰，主火在前更有层次
                var sff = sgo.AddComponent<FlameFlicker>();
                sff.SetFrames(FramesFor(sh), sh);
                sff.SetSorting(11 - s);
                sgo.SetActive(false);
                satFlames.Add(sff);
                satByRound[i].Add(sff);
                ff.AddSatellite(sff);                    // 主火焰熄灭时跟着一起熄灭
            }
        }
    }

    // 这些贴图是自动切图产生的：真正的大图只有 1 张，其余是 13x6 之类的碎块，
    // 直接拿来循环会显示成红色横条，所以按尺寸过滤掉。
    static Sprite[] Clean(Sprite[] src)
    {
        if (src == null) return new Sprite[0];
        var list = new List<Sprite>();
        for (int i = 0; i < src.Length; i++)
        {
            var sp = src[i];
            if (sp == null) continue;
            if (sp.rect.width < 128f || sp.rect.height < 128f) continue;
            list.Add(sp);
        }
        return list.ToArray();
    }

    Sprite[] cleanSmall, cleanMedium, cleanLarge;

    Sprite[] FramesFor(float height)
    {
        if (cleanSmall == null)
        {
            cleanSmall = Clean(flameSmall);
            cleanMedium = Clean(flameMedium);
            cleanLarge = Clean(flameLarge);
        }
        if (height >= 1.4f && cleanLarge.Length > 0) return cleanLarge;
        if (height >= 1.0f && cleanMedium.Length > 0) return cleanMedium;
        if (cleanSmall.Length > 0) return cleanSmall;
        if (cleanMedium.Length > 0) return cleanMedium;
        return cleanLarge;
    }

    void PlaceFlame(int i)
    {
        if (i < 0 || i >= flames.Count) return;
        var sr = backgrounds[i];
        if (sr == null) return;

        var b = sr.bounds;
        var spec = Rounds[i];
        Vector3 p = new Vector3(
            b.min.x + spec.flameUV.x * b.size.x,
            b.min.y + spec.flameUV.y * b.size.y,
            0f);

        var f = flames[i];
        if (f == null) return;
        f.transform.position = p;
        f.SetFrames(FramesFor(spec.flameHeight), spec.flameHeight);
        f.Relight();

        if (satByRound == null || i >= satByRound.Length || satByRound[i] == null) return;
        for (int s = 0; s < satByRound[i].Count; s++)
        {
            var sf = satByRound[i][s];
            if (sf == null) continue;
            Vector2 off = SatOffsets[Mathf.Min(s, SatOffsets.Length - 1)] * spec.flameHeight;
            float sh = spec.flameHeight * SatSizes[Mathf.Min(s, SatSizes.Length - 1)];
            sf.transform.position = new Vector3(
                Mathf.Clamp(p.x + off.x, b.min.x + 0.3f, b.max.x - 0.3f),
                Mathf.Clamp(p.y + off.y, b.min.y + 0.05f, b.max.y - 0.05f),
                0f);
            sf.SetFrames(FramesFor(sh), sh);
            sf.Relight();
        }
    }

    // ================================================================
    //  流程
    // ================================================================
    void ShowIntro()
    {
        introGroup.alpha = 1f;
        introGroup.blocksRaycasts = true;
        infoGroup.alpha = 0f;
        PlaceFlame(0);                 // 开场就让第 1 个火场"烧"起来
        FadeTo(fadeGroup, 0f, 0.35f);
    }

    public void StartRun()
    {
        if (busy) return;
        introGroup.blocksRaycasts = false;
        FadeTo(introGroup, 0f, 0.25f);
        StartCoroutine(RunFromScratch());
    }

    void Restart()
    {
        if (busy) return;
        StopAllCoroutines();
        StartCoroutine(RunFromScratch());
    }

    /// <summary>重开时连击、成就从零算，并收起可能被 StopAllCoroutines 打断、停在半路的成就提示。</summary>
    void ResetGamification()
    {
        currentCombo = 0;
        for (int i = 0; i < achievements.Length; i++) achievements[i].unlocked = false;
        achievementQueue.Clear();
        achievementRoutine = null;
        if (achievementGroup != null) achievementGroup.alpha = 0f;
        if (comboGroup != null) comboGroup.alpha = 0f;
    }

    IEnumerator RunFromScratch()
    {
        busy = true;
        ResetGamification();
        // 收起所有层
        HideFeedback();
        resultGroup.alpha = 0f;
        resultGroup.blocksRaycasts = false;
        introGroup.alpha = 0f;
        introGroup.blocksRaycasts = false;
        if (drill != null) drill.Close();
        foreach (var f in flames) if (f != null) f.gameObject.SetActive(false);
        foreach (var f in satFlames) if (f != null) f.gameObject.SetActive(false);

        for (int i = 0; i < mistakes.Length; i++) mistakes[i] = 0;
        answered = false;
        startTime = Time.time;

        StopFade(fadeGroup);
        yield return FadeGroup(fadeGroup, 1f, 0.2f);
        roundIndex = -1;
        yield return GoRound(0);
        busy = false;
    }

    IEnumerator GoRound(int i)
    {
        busy = true;
        StopFade(fadeGroup);
        yield return FadeGroup(fadeGroup, 1f, 0.18f);

        roundIndex = i;
        answered = false;

        if (drill != null) drill.Close();
        if (trayGroup != null)
        {
            trayGroup.alpha = 1f;
            trayGroup.blocksRaycasts = true;
            trayGroup.interactable = true;
        }

        for (int k = 0; k < backgrounds.Count; k++)
            if (backgrounds[k] != null) backgrounds[k].gameObject.SetActive(k == i);

        for (int k = 0; k < flames.Count; k++)
            if (flames[k] != null) flames[k].gameObject.SetActive(false);
        for (int k = 0; k < satFlames.Count; k++)
            if (satFlames[k] != null) satFlames[k].gameObject.SetActive(false);

        var spec = Rounds[i];
        titleLabel.text = "第 " + (i + 1) + " / " + Rounds.Length + " 轮 · " + spec.title;
        infoTitle.text = spec.title;
        infoDesc.text = spec.desc;
        RefreshScore();
        ResetCards();
        infoGroup.alpha = 1f;

        // 记录本轮开始时间（用于时间奖励计算）
        roundStartTime = Time.time;

        yield return null;           // 等 BackgroundFitter 完成适配
        PlaceFlame(i);

        yield return FadeGroup(fadeGroup, 0f, 0.28f);
        busy = false;
    }

    void ResetCards()
    {
        for (int i = 0; i < cardFrames.Count; i++)
        {
            cardFrames[i].color = Color.white;
            cardFrames[i].sprite = SpriteFactory.RoundedSlice(14, CardFill, CardLine, 2f);
            cardFrames[i].type = Image.Type.Sliced;
            cardGroups[i].alpha = 1f;
            cardButtons[i].SetInteractable(true);
        }
    }

    void RefreshScore()
    {
        scoreLabel.text = "得分 " + TotalScore() + " / " + (fullScore * Rounds.Length);
    }

    int RoundScore(int i)
    {
        int s = fullScore - mistakes[i] * penalty;
        return Mathf.Max(minScore, s);
    }

    int TotalScore()
    {
        int t = 0;
        for (int i = 0; i < mistakes.Length; i++) t += RoundScore(i);
        return t;
    }

    public void Choose(int idx)
    {
        if (busy || answered || roundIndex < 0) return;
        if (idx < 0 || idx >= exts.Count) return;

        var spec = Rounds[roundIndex];
        var def = exts[idx];

        if (def.key == spec.correct)
        {
            answered = true;
            MarkCard(idx, Good);
            for (int i = 0; i < cardButtons.Count; i++)
                if (i != idx) cardButtons[i].SetInteractable(false);

            // 连击与成就
            if (enableCombo) HandleCombo();
            if (enableAchievements) CheckAchievements();

            // 火焰留到「压把」那一步再灭，这里不提前扑灭
            RefreshScore();
            pendingExt = def;

            string feedbackTitle = "选对了 · " + def.name;
            if (enableCombo && currentCombo > 1) feedbackTitle += "  " + currentCombo + " 连击";

            ShowFeedback(true, feedbackTitle, spec.why, "开始灭火", StartDrill);
        }
        else
        {
            pendingExt = null;
            mistakes[roundIndex]++;

            // 答错时重置连击
            if (enableCombo)
            {
                ResetCombo();
            }

            string tip;
            if (!spec.tips.TryGetValue(def.key, out tip))
                tip = "这具灭火器不适合当前的燃烧物，换一具再试。";

            MarkCard(idx, Bad);
            RefreshScore();
            StartCoroutine(ShakeCard(idx));

            ShowFeedback(false, "不合适 · " + def.name,
                tip + "\n\n再想一想：先判断燃烧物是什么、现场是否带电。",
                "重新选择",
                Retry);
        }
    }

    /// <summary>连击 = 连续选对的轮数。轮与轮之间隔着整套灭火操作，所以不设时间限制。</summary>
    void HandleCombo()
    {
        currentCombo++;
        UpdateComboDisplay();

        if (currentCombo >= 2) ShowComboEffect();
    }

    void ResetCombo()
    {
        currentCombo = 0;
        UpdateComboDisplay();
    }

    void UpdateComboDisplay()
    {
        if (comboLabel == null) return;

        if (currentCombo > 0)
        {
            comboLabel.text = currentCombo + " 连击";
            FadeTo(comboGroup, 1f, 0.2f);
            StartCoroutine(ComboPulse());
        }
        else
        {
            FadeTo(comboGroup, 0f, 0.2f);
        }
    }

    IEnumerator ComboPulse()
    {
        if (comboGroup == null) yield break;

        var rt = comboGroup.GetComponent<RectTransform>();
        Vector3 originalScale = rt.localScale;

        float duration = 0.3f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;
            float scale = 1f + Mathf.Sin(t * Mathf.PI) * 0.2f;
            rt.localScale = originalScale * scale;
            yield return null;
        }

        rt.localScale = originalScale;
    }

    void ShowComboEffect()
    {
        // 在屏幕上显示连击特效文字
        var effectRoot = Node(canvas.transform, "连击特效");
        Place(effectRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-100f, -50f), new Vector2(100f, 50f));

        var text = Label(effectRoot, currentCombo + " 连击!", 48, new Color(1f, 0.8f, 0.2f), TextAnchor.MiddleCenter, true);
        Stretch(text.rectTransform, 0f, 0f, 0f, 0f);

        // 添加阴影
        var shadow = text.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.5f);
        shadow.effectDistance = new Vector2(2f, -2f);

        StartCoroutine(ComboEffectAnimation(effectRoot));
    }

    IEnumerator ComboEffectAnimation(RectTransform effectRoot)
    {
        var group = effectRoot.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;

        // 上升并淡出
        Vector2 startPos = effectRoot.anchoredPosition;
        float duration = 1.5f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;

            // 位置上升
            effectRoot.anchoredPosition = startPos + new Vector2(0f, t * 100f);

            // 透明度
            if (t < 0.2f)
                group.alpha = t / 0.2f;
            else if (t > 0.7f)
                group.alpha = 1f - (t - 0.7f) / 0.3f;
            else
                group.alpha = 1f;

            // 缩放
            float scale = 1f + Mathf.Sin(t * Mathf.PI) * 0.3f;
            effectRoot.localScale = Vector3.one * scale;

            yield return null;
        }

        Destroy(effectRoot.gameObject);
    }

    /// <summary>答对后检查成就能不能解锁。一次可能同时解锁好几个，所以提示要排队弹。</summary>
    void CheckAchievements()
    {
        if (!IsAchievementUnlocked("first_blood")) UnlockAchievement("first_blood");            // 初露锋芒：第一次答对
        if (currentCombo >= 3 && !IsAchievementUnlocked("combo_3")) UnlockAchievement("combo_3");  // 连击大师：3 连击
        if (currentCombo >= 5 && !IsAchievementUnlocked("combo_5")) UnlockAchievement("combo_5");  // 势不可挡：5 连击
        if (mistakes[roundIndex] == 0 && !IsAchievementUnlocked("perfect")) UnlockAchievement("perfect");   // 完美主义：本轮没选错
        if (Time.time - roundStartTime <= 10f && !IsAchievementUnlocked("speed_demon")) UnlockAchievement("speed_demon");   // 速度恶魔：10 秒内答对

        // 百战百胜：到最后一轮为止一次都没选错
        bool allPerfect = true;
        for (int i = 0; i <= roundIndex; i++)
            if (mistakes[i] > 0) { allPerfect = false; break; }
        if (allPerfect && roundIndex == Rounds.Length - 1 && !IsAchievementUnlocked("all_perfect"))
            UnlockAchievement("all_perfect");
    }

    bool IsAchievementUnlocked(string id)
    {
        foreach (var a in achievements)
        {
            if (a.id == id) return a.unlocked;
        }
        return false;
    }

    void UnlockAchievement(string id)
    {
        foreach (var a in achievements)
        {
            if (a.id == id && !a.unlocked)
            {
                a.unlocked = true;
                ShowAchievement(a);
                break;
            }
        }
    }

    /// <summary>成就排队弹出：前一个播完再播下一个，不会几张提示卡叠在一起抢位置。</summary>
    void ShowAchievement(Achievement achievement)
    {
        if (achievementGroup == null) return;

        achievementQueue.Enqueue(achievement);
        if (achievementRoutine == null) achievementRoutine = StartCoroutine(AchievementQueueRoutine());
    }

    IEnumerator AchievementQueueRoutine()
    {
        while (achievementQueue.Count > 0)
        {
            Achievement a = achievementQueue.Dequeue();
            achievementTitle.text = "🏆 " + a.name;
            achievementDesc.text = a.description;
            yield return AchievementAnimation();
        }
        achievementRoutine = null;
    }

    IEnumerator AchievementAnimation()
    {
        // 从顶部滑入
        var rt = achievementRoot.GetComponent<RectTransform>();
        Vector2 originalPos = rt.anchoredPosition;
        rt.anchoredPosition = originalPos + new Vector2(0f, 100f);

        yield return FadeGroup(achievementGroup, 1f, 0.3f);

        // 滑入动画
        float duration = 0.5f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;
            float easeOut = 1f - Mathf.Pow(1f - t, 3f);
            rt.anchoredPosition = Vector2.Lerp(originalPos + new Vector2(0f, 100f), originalPos, easeOut);
            yield return null;
        }

        // 停留显示
        yield return new WaitForSeconds(3f);

        // 滑出
        elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;
            float easeIn = Mathf.Pow(t, 3f);
            rt.anchoredPosition = Vector2.Lerp(originalPos, originalPos + new Vector2(0f, 100f), easeIn);
            achievementGroup.alpha = 1f - t;
            yield return null;
        }

        achievementGroup.alpha = 0f;
        rt.anchoredPosition = originalPos;
    }

    // ================================================================
    //  灭火操作小游戏
    // ================================================================
    /// <summary>答对后进入「提、拔、握、压」四步操作。</summary>
    public void StartDrill()
    {
        if (drill == null || pendingExt == null) { Advance(); return; }

        HideFeedback();
        infoGroup.alpha = 0f;
        if (trayGroup != null)
        {
            trayGroup.alpha = 0f;
            trayGroup.blocksRaycasts = false;
            trayGroup.interactable = false;
        }

        var spec = Rounds[roundIndex];
        titleLabel.text = "第 " + (roundIndex + 1) + " / " + Rounds.Length + " 轮 · " + spec.title + " · 灭火操作";

        FlameFlicker flame = (roundIndex >= 0 && roundIndex < flames.Count) ? flames[roundIndex] : null;
        drill.Begin(pendingExt.rig, pendingExt.icon, FlameCanvasPos(flame), flame, OnDrillDone, pendingExt.key);
    }

    void OnDrillDone()
    {
        if (drill != null) drill.Close();
        infoGroup.alpha = 1f;
        if (trayGroup != null)
        {
            trayGroup.alpha = 1f;
            trayGroup.blocksRaycasts = true;
            trayGroup.interactable = true;
        }
        Advance();
    }

    /// <summary>火焰（世界坐标）换算到画布本地坐标，供瞄准环定位。</summary>
    Vector2 FlameCanvasPos(FlameFlicker f)
    {
        var canvasRect = canvas.transform as RectTransform;
        if (f == null || canvasRect == null) return Vector2.zero;
        var cam = Camera.main;
        Vector3 sp = cam != null ? cam.WorldToScreenPoint(f.transform.position) : Vector3.zero;
        Vector2 local;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, sp, null, out local);
        return local + new Vector2(0f, -46f);   // 瞄准火焰根部，比火苗中心低一点
    }

    /// <summary>判定后进入下一轮（或结算）。</summary>
    public void Advance()
    {
        if (busy) return;
        HideFeedback();
        if (roundIndex >= Rounds.Length - 1) ShowResult();
        else StartCoroutine(GoRound(roundIndex + 1));
    }

    /// <summary>选错后重选：关掉弹窗，恢复底栏可点。</summary>
    public void Retry()
    {
        HideFeedback();
        ResetCardsKeepScore();
    }

    void ResetCardsKeepScore()
    {
        for (int i = 0; i < cardFrames.Count; i++)
        {
            cardFrames[i].sprite = SpriteFactory.RoundedSlice(14, CardFill, CardLine, 2f);
            cardFrames[i].type = Image.Type.Sliced;
            cardFrames[i].color = Color.white;
            cardButtons[i].SetInteractable(true);
        }
    }

    void MarkCard(int idx, Color c)
    {
        cardFrames[idx].sprite = SpriteFactory.RoundedSlice(14,
            new Color(c.r * 0.22f, c.g * 0.22f, c.b * 0.22f, 0.96f), c, 3f);
        cardFrames[idx].type = Image.Type.Sliced;
    }

    IEnumerator ShakeCard(int idx)
    {
        var rt = cardFrames[idx].rectTransform;
        Vector2 p0 = rt.anchoredPosition;
        float t = 0f;
        while (t < 0.3f)
        {
            t += Time.unscaledDeltaTime;
            float x = Mathf.Sin(t * 46f) * 9f * (1f - t / 0.3f);
            rt.anchoredPosition = p0 + new Vector2(x, 0f);
            yield return null;
        }
        rt.anchoredPosition = p0;
    }

    void ShowResult()
    {
        StopAllCoroutines();

        // 解锁最终成就
        if (enableAchievements && !IsAchievementUnlocked("fire_master"))
        {
            UnlockAchievement("fire_master");
        }

        FillResultTable();
        int total = TotalScore();
        int max = fullScore * Rounds.Length;
        resultScore.text = total + " 分";

        string grade;
        if (total >= max * 0.9f) grade = "优秀 · 选型判断准确";
        else if (total >= max * 0.75f) grade = "良好 · 基本掌握";
        else if (total >= max * 0.6f) grade = "合格 · 仍需巩固";
        else grade = "需加强 · 建议重学灭火器适用范围";
        resultGrade.text = grade;

        int wrong = 0;
        for (int i = 0; i < mistakes.Length; i++) wrong += mistakes[i];
        float sec = Mathf.Max(0f, Time.time - startTime);

        // 添加成就统计
        int achievementCount = 0;
        foreach (var a in achievements) if (a.unlocked) achievementCount++;

        resultNote.text = "共 " + Rounds.Length + " 题，选错 " + wrong + " 次，用时 " +
                          Mathf.FloorToInt(sec / 60f) + " 分 " + Mathf.FloorToInt(sec % 60f) + " 秒" +
                          "\n解锁成就 " + achievementCount + " / " + achievements.Length;

        resultGroup.blocksRaycasts = true;
        resultGroup.interactable = true;
        FadeTo(resultGroup, 1f, 0.25f);
    }
}
