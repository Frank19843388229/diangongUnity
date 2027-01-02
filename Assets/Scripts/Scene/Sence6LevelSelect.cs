using System.Collections;
using System.Collections.Generic;
using ClimbPole;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 实训大厅（系统首页）：先选择低压 / 高压作业类别，再点选关卡，确认后进入对应场景。
/// 场景里只需要一个挂本组件的物体，界面在运行时生成。
/// 关卡清单以代码内置列表为准；场景里如果残留了少了关卡的旧列表，运行时会自动整体补齐。
/// </summary>
[DisallowMultipleComponent]
public class Sence6LevelSelect : MonoBehaviour
{
    // 顺序即场景里序列化的 icon 值，改动时要同步 LevelSelect.unity。
    public enum IconKind { Bolt, Extinguisher, Bandage, Gear, Pole, Meter, Sign, Hazard, Cabinet, Lamp }

    /// <summary>选关首页先选的作业类别：低压 / 高压。</summary>
    public enum VoltageKind { Low = 0, High = 1 }

    /// <summary>
    /// 选关大厅当前选择的作业类别。进入关卡场景后，LevelModeController 用它判断高压专属子关（钳形电流表）是否开放。
    /// 默认按高压处理，方便在编辑器里直接播放 Scene2 调试；从大厅进入时由 ChooseVoltage 覆盖。
    /// </summary>
    public static VoltageKind SelectedVoltage { get; private set; } = VoltageKind.High;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetSelectedVoltage() { SelectedVoltage = VoltageKind.High; }

    /// <summary>关卡适用的作业类别（可同时适用于两类，如科目四应急处置）。</summary>
    [System.Flags]
    public enum VoltageMask { None = 0, Low = 1, High = 2, Both = Low | High }

    [System.Serializable]
    public class LevelEntry
    {
        public string title;
        [Tooltip("Build Settings 里的场景名（不含路径和扩展名）")]
        public string sceneName;
        public string description;
        public IconKind icon = IconKind.Bolt;
        [Tooltip("适用作业类别：低压 / 高压 / 两者通用")]
        public VoltageMask voltage = VoltageMask.Low;
        [Tooltip("关卡色标")]
        public Color accent = new Color(0.890f, 0.604f, 0.110f);
        [Tooltip("没有封面时的图标颜色")]
        public Color tint = new Color(0.992f, 0.949f, 0.863f);
    }

    [Header("关卡")]
    [Tooltip("内置的完整关卡清单；运行时发现场景里的列表缺关卡，会用这份整体替换")]
    public List<LevelEntry> levels = BuiltInLevels();

    [Header("标题")]
    public string heading = "电工实操仿真实训";
    public string subHeading = "选择关卡开始练习";

    // 素材侵权联系：与 README「素材说明」保持一致
    const string InfringementContactQQ = "3067625388";
    const string InfringementNoticeBody =
        "素材仅供教学实训，部分内容参考自网络。\n如侵犯您的权益请联系删除，感谢理解。\nQQ：" + InfringementContactQQ + "（点击复制）";
    const string InfringementCopiedText = "已复制 QQ：" + InfringementContactQQ;

    [Header("画布")]
    public int canvasSortingOrder = 100;

    /// <summary>全部实训关卡，按实训模块顺序排列（视频考核 → 仪表 → 标志 → 隐患 → 急救 → 消防 → 包扎 → 配电箱安装 → 单相照明接线 → 电动机连续运转带点动）。</summary>
    static List<LevelEntry> BuiltInLevels()
    {
        return new List<LevelEntry>
        {
            new LevelEntry
            {
                title = "登杆作业实操考核", sceneName = "ClimbPole2", voltage = VoltageMask.Low,
                description = "用具选配 / 穿戴检查 / 冲击试验 / 登杆作业 / 杆上保护 / 下杆收工 · 真人动捕 6 步闯关",
                icon = IconKind.Pole, accent = UITheme.Hex("#1F8F9E"), tint = UITheme.Hex("#DFF1F3")
            },
            new LevelEntry
            {
                title = "电工仪表测量", sceneName = "Scene2", voltage = VoltageMask.Both,
                description = "插座验电 / 漏保 / 万用表 / 兆欧表 / 钳形表（仅高压）",
                icon = IconKind.Meter, accent = UITheme.Hex("#6157C4"), tint = UITheme.Hex("#E9E7F8")
            },
            new LevelEntry
            {
                title = "安全标志辨识", sceneName = "Scene3", voltage = VoltageMask.Both,
                description = "抢答 / 工位装配 / 天降特训 · 139 个国标标志",
                icon = IconKind.Sign, accent = UITheme.Hex("#B45309"), tint = UITheme.Hex("#F7E8D9")
            },
            new LevelEntry
            {
                title = "现场隐患排查", sceneName = "Sence4", voltage = VoltageMask.Low,
                description = "仿真人 / 配电柜 / 工作台周边隐患辨识与判分",
                icon = IconKind.Hazard, accent = UITheme.Hex("#B23A6B"), tint = UITheme.Hex("#F8E4EC")
            },
            new LevelEntry
            {
                title = "高压现场隐患排查", sceneName = "HighVoltageHazard", voltage = VoltageMask.High,
                description = "接地刀闸 / 手车操作 / 安全工器具 / 围栏设置 · 高压隐患辨识与判分",
                icon = IconKind.Hazard, accent = UITheme.Hex("#C2410C"), tint = UITheme.Hex("#FBE7DA")
            },
            new LevelEntry
            {
                title = "触电急救演练", sceneName = "sence6", voltage = VoltageMask.Both,
                description = "低压 / 高压触电应急处置 · 断电、脱离带电体",
                icon = IconKind.Bolt, accent = UITheme.Hex("#E39A1C"), tint = UITheme.Hex("#FDF2DC")
            },
            new LevelEntry
            {
                title = "灭火器选型实操", sceneName = "sence6_1", voltage = VoltageMask.Both,
                description = "五类火场轮换 · 五类灭火器选型与原因解析",
                icon = IconKind.Extinguisher, accent = UITheme.Hex("#DC4C3E"), tint = UITheme.Hex("#FBE5E2")
            },
            new LevelEntry
            {
                title = "绷带包扎", sceneName = "BandageDemo", voltage = VoltageMask.Both,
                description = "前臂螺旋反折包扎 · 拖拽绷带沿前臂缠绕固定",
                icon = IconKind.Bandage, accent = UITheme.Hex("#2E9E68"), tint = UITheme.Hex("#E2F3EA")
            },
            new LevelEntry
            {
                title = "配电箱安装", sceneName = "PowerBox", voltage = VoltageMask.Both,
                description = "器件检测 / 导轨排布 / 三色接线 · 配电箱实操安装",
                icon = IconKind.Cabinet, accent = UITheme.Hex("#2563EB"), tint = UITheme.Hex("#DCEAFF")
            },
            new LevelEntry
            {
                title = "单相照明接线", sceneName = "SinglePhaseWiring", voltage = VoltageMask.Both,
                description = "电度表 / 断路器 / 端子排 · 单相照明设备接线与校验",
                icon = IconKind.Lamp, accent = UITheme.Hex("#0891B2"), tint = UITheme.Hex("#DCF4FA")
            },
            new LevelEntry
            {
                title = "K31-03 连续运转带点动", sceneName = "K3103", voltage = VoltageMask.Both,
                description = "接触器自锁 / 复合按钮点动 · 主控回路接线",
                icon = IconKind.Cabinet, accent = UITheme.Hex("#7C3AED"), tint = UITheme.Hex("#EDE7FB")
            },
            new LevelEntry
            {
                title = "K31-04 仪表互感器", sceneName = "K3104", voltage = VoltageMask.Both,
                description = "熔断器 / 电流互感器 / 电流表 · 电动机运行控制接线",
                icon = IconKind.Meter, accent = UITheme.Hex("#C2410C"), tint = UITheme.Hex("#FBE7DA")
            },
            new LevelEntry
            {
                title = "K31-05 正反转", sceneName = "K3105", voltage = VoltageMask.Both,
                description = "双重互锁 / KM1 正转 KM2 反转 · 主控回路接线",
                icon = IconKind.Gear, accent = UITheme.Hex("#0F766E"), tint = UITheme.Hex("#E0F2F1")
            },
            new LevelEntry
            {
                title = "K31-01 高压出线柜照明故障", sceneName = "K3101", voltage = VoltageMask.High,
                description = "完善操作票 / 工器具与互检 / 监护复诵 / 模拟倒闸 / 25 步倒闸 / 电缆室照明故障排除",
                icon = IconKind.Cabinet, accent = UITheme.Hex("#B91C1C"), tint = UITheme.Hex("#FEE2E2")
            },
            new LevelEntry
            {
                title = "K31-02 变压器低压绕组绝缘测试", sceneName = "K3102", voltage = VoltageMask.High,
                description = "完善操作票 / 工器具与互检 / 监护复诵 / 模拟倒闸 / 25 步倒闸 / 兆欧表低压绕组对地绝缘测试",
                icon = IconKind.Cabinet, accent = UITheme.Hex("#B91C1C"), tint = UITheme.Hex("#FEE2E2")
            },
            new LevelEntry
            {
                title = "K31-06 高压开关柜送电倒闸", sceneName = "K3106", voltage = VoltageMask.High,
                description = "完善操作票 / 工器具与互检 / 监护复诵 / 安全检查 / 模拟倒闸 / 22 步送电倒闸 / 整理场地",
                icon = IconKind.Cabinet, accent = UITheme.Hex("#B91C1C"), tint = UITheme.Hex("#FEE2E2")
            },
            new LevelEntry
            {
                title = "K32-02 10kV 柱上 2# 变压器跌落式熔断器故障处理", sceneName = "K3202", voltage = VoltageMask.High,
                description = "完善操作票 / 工器具与互检 / 监护复诵 / 安全措施 / 模拟倒闸 / 停电→处理故障→送电 20 步 / 整理场地",
                icon = IconKind.Cabinet, accent = UITheme.Hex("#B91C1C"), tint = UITheme.Hex("#FEE2E2")
            },
            new LevelEntry
            {
                title = "K32-03 10kV 柱上 2# 变压器倒闸操作", sceneName = "K3203", voltage = VoltageMask.High,
                description = "完善操作票 / 工器具与互检 / 监护复诵 / 安全措施 / 模拟倒闸 / 19 步倒闸操作 / 整理场地",
                icon = IconKind.Cabinet, accent = UITheme.Hex("#B91C1C"), tint = UITheme.Hex("#FEE2E2")
            },
            new LevelEntry
            {
                title = "K32-01 低压配电柜运行维护", sceneName = "K3201Maintenance", voltage = VoltageMask.Both,
                description = "工器具准备 / 停送电顺序 / 验电 / 柜内维护 · 运行维护作业",
                icon = IconKind.Cabinet, accent = UITheme.Hex("#1D4ED8"), tint = UITheme.Hex("#DCE6FB")
            },
            new LevelEntry
            {
                title = "K33-01 施工现场临时用电搭设", sceneName = "K3301", voltage = VoltageMask.Both,
                description = "三级配电 / 两级保护 · 穿戴劳保到停电收工全流程",
                icon = IconKind.Bolt, accent = UITheme.Hex("#B45309"), tint = UITheme.Hex("#FEF3C7")
            },
        };
    }

    // 启动加载界面展示的安全操作规程
    static readonly string[] SafetyRules =
    {
        "工作时按规定戴好防护用品，检查安全用具的完好性与绝缘性。",
        "设备检维修时严禁带电作业，必须切断设备电源并验明无电后方可作业。",
        "禁止带负荷拉合闸。",
        "电机检修后必须遥测相间及相对地绝缘电阻，绝缘电阻合格方可试车。空载电流应不超过规定范围。",
        "凡是暂时拆除的电气设备的导线电源端必须用绝缘胶布包好，不得有裸露部分。对不再使用的电源管线应拆除。",
        "电器设备的保护接地或接零必须完好、合格。",
        "螺口灯头的开关必须接在相线上，灯口螺纹必须接在零线上。",
        "临时装设的电器设备，必须符合临时接线安全技术规程。",
        "每次作业完工后，必须清点所有工具、材料及零配件，以防遗失和留在设备内造成事故。",
        "低压电停电时，按规定办理停电手续，并会同申请停电人去现场检查、验电、挂地线或设遮拦，在开关的操作把上挂“禁止合闸，有人作业”的警示牌。在同一线路上有两组或以上人员同时工作时，必须分别办理停电手续，并在此路断路器上挂以数量相等的警示牌；必须在各组完全完工后，方可摘警示牌送电。",
        "在动力配电盘、配电箱、开关、变压器等各种电器设备的附近，不准堆放易燃易爆、潮湿或其他危及安全，影响维护检修的物品。遇火情时严禁用泡沫或水基灭火器，应用干粉或二氧化碳灭火器扑救。",
    };

    static readonly Color PageBack = UITheme.Hex("#0A111A");
    static readonly Color PanelBack = UITheme.Hex("#141F2B");
    static readonly Color TitleInk = UITheme.Hex("#F5F7FB");
    static readonly Color SubInk = UITheme.Hex("#A7B7C9");
    static readonly Color CardLine = UITheme.Hex("#344453");
    static readonly Color Signal = UITheme.Hex("#FFC44E");
    static readonly Color DarkInk = UITheme.Hex("#171710");

    const float PageInset = 46f, ContentTop = 158f, ContentBottom = 160f;
    const float GapX = 22f, GapY = 18f, MinColumnWidth = 264f;
    const float MinWideCardHeight = 214f, MinNarrowCardHeight = 240f;

    sealed class StageCard
    {
        public RectTransform slot;
        public Image frame, badge, coverShade;
        public RawImage cover;
        public Text badgeText;
        public LevelEntry entry;
        public int number;
        public bool ready;
    }

    sealed class StartupCheckRow
    {
        public Image dot;
        public Text value;
    }

    readonly List<StageCard> cards = new List<StageCard>();
    readonly List<Sprite> generatedSprites = new List<Sprite>();
    readonly Dictionary<string, Sprite> iconCache = new Dictionary<string, Sprite>();
    Canvas canvas;
    CanvasGroup pageFade;
    ScrollRect gridScroll;
    RectTransform page, gridViewport, gridContent, briefing, launchRect;
    RectTransform voltagePage;
    Text gridHint, levelCount, briefingTag, briefingName, briefingDescription, launchLabel;
    Button launchButton;
    Vector2 lastViewportSize;
    int lastColumnCount;
    int selectedIndex = -1;
    bool loading;
    bool levelListOpen;
    Sprite backdropSprite;
    static bool startupLoadingShown;

    // 项目关闭了 Reload Domain，静态状态要在每次进入 Play 时手动复位
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStartupLoading() => startupLoadingShown = false;

    void Awake()
    {
        // 场景里序列化的可能是旧列表（只有 4 关）：缺关卡就用内置清单整体替换，保证不漏关卡。
        if (levels == null || !HasAllBuiltInLevels()) levels = BuiltInLevels();
    }

#if UNITY_EDITOR
    void OnValidate()
    {
        // 编辑器里把场景中的旧数据同步成内置清单，Inspector 立刻就能看到全部关卡。
        if (levels == null || !HasAllBuiltInLevels()) levels = BuiltInLevels();
    }
#endif

    bool HasAllBuiltInLevels()
    {
        var builtin = BuiltInLevels();
        if (levels == null || levels.Count != builtin.Count) return false;
        for (int i = 0; i < builtin.Count; i++)
        {
            bool found = false;
            for (int j = 0; j < levels.Count; j++)
            {
                if (levels[j] != null && levels[j].sceneName == builtin[i].sceneName
                    && levels[j].voltage == builtin[i].voltage) { found = true; break; }
            }
            if (!found) return false;
        }
        return true;
    }

    void Start()
    {
        EnsureEventSystem();
        BuildCanvas();
        if (startupLoadingShown)
        {
            BuildVoltagePage();
            return;
        }
        startupLoadingShown = true;
        StartCoroutine(StartupLoadingRoutine());
    }

    /// <summary>
    /// 启动加载界面：判断本机能不能用本地大模型（LM），并展示安全操作规程，再进入选关大厅。
    /// 硬件够用时真正加载模型并发一条预热消息，等模型输出完成才进入选关界面。
    /// </summary>
    IEnumerator StartupLoadingRoutine()
    {
        var root = UIKit.Node(canvas.transform, "启动加载界面");
        UIKit.Stretch(root, 0f, 0f, 0f, 0f);
        var group = root.gameObject.AddComponent<CanvasGroup>();

        var back = UIKit.Img(root, "背景", BackdropSprite());
        back.preserveAspect = false;
        back.raycastTarget = true;
        UIKit.Stretch(back.rectTransform, 0f, 0f, 0f, 0f);
        PlaceInRow(Block(root, "顶部信号线", Signal).rectTransform, 0f, 0f, 0f, 5f);

        // 页眉：与选关大厅保持左对齐，避免居中排版与大页风格割裂
        var kicker = UIKit.Label(root, "实训中心  /  启动检测", 16, Signal, TextAnchor.MiddleLeft, true);
        PlaceInRow(kicker.rectTransform, PageInset, -PageInset, -20f, 28f);
        var title = UIKit.Label(root, heading, 38, TitleInk, TextAnchor.MiddleLeft, true);
        PlaceInRow(title.rectTransform, PageInset, -PageInset, -48f, 58f);
        var headerTag = UIKit.Label(root, "LOCAL AI  ·  设备能力自检", 15, SubInk, TextAnchor.MiddleRight);
        PlaceInRow(headerTag.rectTransform, PageInset, -PageInset, -68f, 28f);
        PlaceInRow(Block(root, "页眉分隔", CardLine).rectTransform, PageInset, -PageInset, -126f, 2f);

        const float MainTop = 150f, MainBottom = 36f, LeftW = 420f, CardGap = 24f;
        var cardFill = new Color(0.047f, 0.086f, 0.133f, 0.92f);
        var cardStroke = new Color(0.34f, 0.46f, 0.60f, 0.55f);

        // 左侧：检测状态卡片
        var leftCard = UIKit.PanelStroked(root, "启动检测卡片", cardFill, cardStroke, 20, 1.5f);
        UIKit.Anchor(leftCard.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f),
            new Vector2(PageInset, MainBottom), new Vector2(PageInset + LeftW, -MainTop));

        var badge = UIKit.Panel(leftCard.transform, "检测徽标", new Color(0.96f, 0.64f, 0.18f, 1f), 22);
        UIKit.Anchor(badge.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(32f, -92f), new Vector2(96f, -28f));
        var badgeText = UIKit.Label(badge.transform, "AI", 24, new Color(0.12f, 0.08f, 0.02f), TextAnchor.MiddleCenter, true);
        UIKit.Stretch(badgeText.rectTransform, 0f, 0f, 0f, 0f);

        var badgeKicker = UIKit.Label(leftCard.transform, "本地模型 · 设备能力", 17, SubInk, TextAnchor.MiddleLeft);
        UIKit.Anchor(badgeKicker.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(114f, -58f), new Vector2(-32f, -32f));
        var status = UIKit.Label(leftCard.transform, "正在检测本地 AI…", 27, TitleInk, TextAnchor.MiddleLeft, true);
        UIKit.Anchor(status.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(114f, -100f), new Vector2(-32f, -62f));

        var leftLine = Block(leftCard.transform, "分隔线", CardLine);
        UIKit.Anchor(leftLine.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(32f, -128f), new Vector2(-32f, -126f));

        var reason = UIKit.Label(leftCard.transform, "正在检查内存、处理器与模型文件…", 20, SubInk, TextAnchor.UpperLeft);
        reason.lineSpacing = 1.25f;
        reason.verticalOverflow = VerticalWrapMode.Overflow;
        UIKit.Anchor(reason.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(32f, -212f), new Vector2(-32f, -146f));

        var barBg = UIKit.Panel(leftCard.transform, "检测进度底", new Color(0.20f, 0.28f, 0.37f, 0.9f), 6);
        UIKit.Anchor(barBg.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(32f, -242f), new Vector2(-32f, -234f));
        var barFill = UIKit.Panel(barBg.transform, "检测进度", Signal, 6);
        barFill.rectTransform.anchorMin = new Vector2(0f, 0f);
        barFill.rectTransform.anchorMax = new Vector2(0f, 1f);
        barFill.rectTransform.offsetMin = Vector2.zero;
        barFill.rectTransform.offsetMax = Vector2.zero;

        var progressHint = UIKit.Label(leftCard.transform, "正在检测…", 16, SubInk, TextAnchor.MiddleLeft);
        UIKit.Anchor(progressHint.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(32f, -274f), new Vector2(-32f, -250f));

        var hwRow = BuildCheckRow(leftCard.transform, 286f, "硬件环境");
        var aiRow = BuildCheckRow(leftCard.transform, 332f, "本地 AI 模型");
        var kbRow = BuildCheckRow(leftCard.transform, 378f, "降级知识库");

        // 卡片底部：AI 生成插画（Resources/LevelSelect/loading_ai_art）+ 离线说明
        var artSprite = LoadLoadingArt();
        if (artSprite != null)
        {
            var artBox = UIKit.PanelStroked(leftCard.transform, "AI插画框", new Color(0.06f, 0.11f, 0.17f, 0.9f),
                new Color(0.30f, 0.42f, 0.58f, 0.45f), 14, 1f);
            UIKit.Anchor(artBox.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(32f, 14f), new Vector2(-32f, 232f));
            var artImg = UIKit.Img(artBox.transform, "AI插画", artSprite);
            artImg.preserveAspect = true;
            UIKit.Stretch(artImg.rectTransform, 5f, 30f, 5f, 5f);
            var artNote = UIKit.Label(artBox.transform, "离线运行 · 本地模型与知识库随应用打包", 13, SubInk, TextAnchor.MiddleCenter);
            UIKit.Anchor(artNote.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(8f, 4f), new Vector2(-8f, 28f));
            var artTagBg = UIKit.Panel(artBox.transform, "AI生成标注底", new Color(0.05f, 0.09f, 0.14f, 0.82f), 8);
            UIKit.Anchor(artTagBg.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(10f, -32f), new Vector2(160f, -8f));
            var artTag = UIKit.Label(artTagBg.transform, "图片均由 AI 生成", 12, SubInk, TextAnchor.MiddleCenter);
            UIKit.Stretch(artTag.rectTransform, 0f, 0f, 0f, 0f);
        }
        else
        {
            var note = UIKit.PanelStroked(leftCard.transform, "离线说明", new Color(0.08f, 0.14f, 0.21f, 0.75f),
                new Color(0.30f, 0.42f, 0.58f, 0.45f), 14, 1f);
            UIKit.Anchor(note.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(32f, -590f), new Vector2(-32f, -472f));
            var noteTitle = UIKit.Label(note.transform, "离线运行  ·  数据保存在本机", 17, TitleInk, TextAnchor.MiddleLeft, true);
            UIKit.Anchor(noteTitle.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(16f, -42f), new Vector2(-16f, -12f));
            var noteBody = UIKit.Label(note.transform, "本地模型与安全知识库随应用打包，无需联网即可使用。", 16, SubInk, TextAnchor.UpperLeft);
            noteBody.lineSpacing = 1.15f;
            noteBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            noteBody.verticalOverflow = VerticalWrapMode.Overflow;
            UIKit.Anchor(noteBody.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f),
                new Vector2(16f, 10f), new Vector2(-16f, -46f));
        }

        // 右侧：安全操作规程（两列排版，填满卡片而不是堆在上半部）
        var rules = UIKit.PanelStroked(root, "安全操作规程", cardFill, cardStroke, 20, 1.5f);
        UIKit.Anchor(rules.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f),
            new Vector2(PageInset + LeftW + CardGap, MainBottom), new Vector2(-PageInset, -MainTop));

        var titleMark = Block(rules.transform, "标题色条", Signal);
        UIKit.Anchor(titleMark.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(28f, -54f), new Vector2(34f, -28f));
        var rulesTitle = UIKit.Label(rules.transform, "安全操作规程", 24, TitleInk, TextAnchor.MiddleLeft, true);
        UIKit.Anchor(rulesTitle.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(48f, -56f), new Vector2(308f, -26f));
        var rulesSub = UIKit.Label(rules.transform, "实训前必读  ·  共 " + SafetyRules.Length + " 条", 16, SubInk, TextAnchor.MiddleRight);
        UIKit.Anchor(rulesSub.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-268f, -54f), new Vector2(-28f, -28f));
        var rulesLine = Block(rules.transform, "标题分隔", CardLine);
        UIKit.Anchor(rulesLine.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(28f, -76f), new Vector2(-28f, -74f));

        // 按文字量平衡两列：1–7 条左列，8–11 条右列（10、11 条较长），避免右列溢出版面
        BuildRuleColumn(rules.transform, 0f, 0.5f, 28f, 14f, 0, 7);
        BuildRuleColumn(rules.transform, 0.5f, 1f, 14f, 28f, 7, SafetyRules.Length);

        // 先渲染一帧极轻首屏，再执行检测：避免检测与跳转挤在同一帧、页面一闪而过
        yield return null;

        // 第一步：硬件/模型文件快速筛查（Evaluate 本身是同步的）
        bool hardwareOk = LLMAvailability.Evaluate();

        void ShowOffline(string fallbackReason)
        {
            bool phoneUnsupported = LLMAvailability.PhoneConfigUnsupported;
            status.text = phoneUnsupported ? "手机配置不支持" : "不可以用AI";
            status.color = UITheme.Bad;
            string why = LLMAvailability.Reason;
            if (string.IsNullOrEmpty(why)) why = fallbackReason;
            if (phoneUnsupported)
                reason.text = "手机配置不支持：" + why + "，已切换为本地知识库问答。";
            else
                reason.text = string.IsNullOrEmpty(why)
                    ? "当前设备暂不满足本地大模型运行要求，已切换为本地知识库问答。"
                    : why + "，已切换为本地知识库问答。";
            SetCheckRow(hwRow, hardwareOk, hardwareOk ? "通过" : "不满足");
            SetCheckRow(aiRow, false, "不可用");
            SetCheckRow(kbRow, true, "已切换");
            progressHint.text = phoneUnsupported
                ? "已跳过模型预热  ·  知识库降级模式"
                : "检测完成  ·  知识库降级模式";
        }

        if (!hardwareOk)
        {
            // 手机配置不支持本地大模型：不加载模型、不发预热消息，直接以知识库降级模式进入选关
            ShowOffline(null);
            if (LLMAvailability.PhoneConfigUnsupported)
                Debug.Log($"[LevelSelect] 手机配置不支持本地 AI（{LLMAvailability.Reason}），跳过模型加载与预热，直接进入选关");
        }
        else
        {
            // 第二步：配置够用就加载模型，并发一条预热消息，等模型把回复完整输出完才进选关大厅，
            // 这样进入关卡后第一次提问不用再等模型冷启动。
            status.text = "正在唤醒本地 AI";
            status.color = Signal;
            reason.text = "设备性能满足运行本地大模型，正在加载模型…";
            SetCheckRow(hwRow, true, "通过");
            SetCheckPending(aiRow, "加载中");
            SetCheckRow(kbRow, true, "已启用");
            progressHint.text = "正在加载本地模型…";
            SetStartupProgress(barFill, 0.08f);

            LocalChat chat = LocalChatHost.Ensure();
            if (chat == null)
            {
                LLMAvailability.MarkLoadFailed("本地模型初始化失败");
                ShowOffline(null);
            }
            else
            {
                var readyTask = chat.WaitReady(180f);
                float loadStart = Time.unscaledTime;
                while (!readyTask.IsCompleted)
                {
                    float elapsed = Time.unscaledTime - loadStart;
                    // 模型加载没有细粒度进度：按时间缓慢推进到 55%，不假装已经加载完
                    SetStartupProgress(barFill, Mathf.Lerp(0.08f, 0.55f, Mathf.Clamp01(elapsed / 30f)));
                    progressHint.text = $"正在加载本地模型… {elapsed:0}s";
                    yield return null;
                }

                bool loaded = readyTask.IsCompleted && !readyTask.IsFaulted && !readyTask.IsCanceled && readyTask.Result;
                if (!loaded)
                {
                    LocalChatHost.Discard(chat);
                    ShowOffline(null);
                }
                else
                {
                    // 第三步：发消息给模型并等待输出完成（限制回复长度，不写入对话历史）
                    status.text = "本地 AI 可用";
                    status.color = UITheme.Good;
                    reason.text = "模型已加载，正在发送预热消息并等待模型输出完成…";
                    SetCheckPending(aiRow, "预热中");
                    progressHint.text = "等待模型输出…";
                    SetStartupProgress(barFill, 0.55f);

                    var reply = new System.Text.StringBuilder();
                    var warmTask = chat.WarmupChat(LocalChat.StartupWarmupPrompt, LocalChat.StartupWarmupTokens, token =>
                    {
                        lock (reply) reply.Append(token);
                    });
                    while (!warmTask.IsCompleted)
                    {
                        string shown;
                        lock (reply) shown = reply.ToString();
                        shown = shown.Replace("\r", "").Replace("\n", " ").Trim();
                        if (shown.Length > 14) shown = "…" + shown.Substring(shown.Length - 14);
                        progressHint.text = shown.Length > 0 ? "模型输出：" + shown : "等待模型输出…";
                        // 按已输出字数推进（预热回复有长度上限，输出完即到 90%，最后再补到 100%）
                        float warmProgress = 0f;
                        lock (reply) warmProgress = Mathf.Clamp01(reply.Length / 36f);
                        SetStartupProgress(barFill, Mathf.Lerp(0.55f, 0.9f, warmProgress));
                        yield return null;
                    }

                    bool warmed = warmTask.IsCompleted && !warmTask.IsFaulted && !warmTask.IsCanceled
                                  && !string.IsNullOrWhiteSpace(warmTask.Result);
                    if (warmed)
                    {
                        SetCheckRow(aiRow, true, "已就绪");
                        reason.text = "本地 AI 已就绪，正在进入实训大厅…";
                        progressHint.text = "预热完成  ·  本地 AI 模式";
                    }
                    else
                    {
                        // 模型加载成功但发消息没拿到完整输出：按不可用处理，释放模型内存
                        LLMAvailability.MarkLoadFailed("模型预热消息未完成");
                        LocalChatHost.Discard(chat);
                        ShowOffline(null);
                    }
                }
            }
        }

        // 进度条走到 100% 表示流程结束
        SetStartupProgress(barFill, 1f);

        // 短暂停留让玩家看清结果，不做长时间强制展示
        float t = 0f;
        const float holdSeconds = 0.4f;
        while (t < holdSeconds)
        {
            t += Time.unscaledDeltaTime;
            yield return null;
        }

        // 淡出加载界面
        t = 0f;
        while (t < 0.25f)
        {
            t += Time.unscaledDeltaTime;
            group.alpha = Mathf.Lerp(1f, 0f, Mathf.Clamp01(t / 0.25f));
            yield return null;
        }
        Destroy(root.gameObject);

        // 构建并淡入作业类别选择页
        BuildVoltagePage();
        if (pageFade != null)
        {
            pageFade.alpha = 0f;
            t = 0f;
            while (t < 0.25f)
            {
                t += Time.unscaledDeltaTime;
                pageFade.alpha = Mathf.Lerp(0f, 1f, Mathf.Clamp01(t / 0.25f));
                yield return null;
            }
            pageFade.alpha = 1f;
        }
    }

    static StartupCheckRow BuildCheckRow(Transform parent, float top, string title)
    {
        var row = UIKit.PanelStroked(parent, "检查项_" + title, new Color(0.09f, 0.15f, 0.22f, 0.85f),
            new Color(0.30f, 0.40f, 0.52f, 0.45f), 12, 1f);
        UIKit.Anchor(row.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(32f, -(top + 46f)), new Vector2(-32f, -top));
        var dot = UIKit.Panel(row.transform, "状态点", Color.white, 7);
        dot.color = UITheme.Dim;
        UIKit.Anchor(dot.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(16f, -7f), new Vector2(30f, 7f));
        var label = UIKit.Label(row.transform, title, 18, UITheme.Text, TextAnchor.MiddleLeft);
        UIKit.Anchor(label.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f),
            new Vector2(40f, 0f), new Vector2(-100f, 0f));
        var value = UIKit.Label(row.transform, "待检测", 17, UITheme.Muted, TextAnchor.MiddleRight);
        UIKit.Anchor(value.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 1f),
            new Vector2(-106f, 0f), new Vector2(-14f, 0f));
        return new StartupCheckRow { dot = dot, value = value };
    }

    static void SetCheckRow(StartupCheckRow row, bool ok, string text)
    {
        if (row == null) return;
        Color c = ok ? UITheme.Good : UITheme.Bad;
        if (row.dot != null) row.dot.color = c;
        if (row.value != null)
        {
            row.value.text = text;
            row.value.color = c;
        }
    }

    /// <summary>检查项进行中（琥珀色）。</summary>
    static void SetCheckPending(StartupCheckRow row, string text)
    {
        if (row == null) return;
        if (row.dot != null) row.dot.color = Signal;
        if (row.value != null)
        {
            row.value.text = text;
            row.value.color = Signal;
        }
    }

    static void SetStartupProgress(Image fill, float value)
    {
        if (fill == null) return;
        fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(value), 1f);
    }

    static void BuildRuleColumn(Transform parent, float anchorMinX, float anchorMaxX,
        float left, float right, int start, int end)
    {
        var col = UIKit.Node(parent, "规程列");
        UIKit.Anchor(col, new Vector2(anchorMinX, 0f), new Vector2(anchorMaxX, 1f),
            new Vector2(left, 20f), new Vector2(-right, -90f));
        // 用单个富文本一次性排版：自动换行可靠，避免 VerticalLayoutGroup 低估换行后的文本高度
        var sb = new System.Text.StringBuilder();
        for (int i = start; i < end; i++)
        {
            if (i > start) sb.Append('\n');
            sb.Append($"<color=#FFC44E><b>{(i + 1):D2}</b></color>  {SafetyRules[i]}");
        }
        var item = UIKit.Label(col, sb.ToString(), 17, new Color(0.88f, 0.92f, 0.97f), TextAnchor.UpperLeft);
        item.horizontalOverflow = HorizontalWrapMode.Wrap;
        item.verticalOverflow = VerticalWrapMode.Overflow;
        item.lineSpacing = 1.15f;
        item.supportRichText = true;
        UIKit.Stretch(item.rectTransform, 0f, 0f, 0f, 0f);
    }

    static void EnsureEventSystem()
    {
        if (FindAnyObjectByType<EventSystem>() != null) return;
        var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        go.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
    }

    void BuildCanvas()
    {
        var go = new GameObject("关卡选择UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.transform.SetParent(transform, false);
        canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = canvasSortingOrder;
        var scaler = go.GetComponent<CanvasScaler>();
        UIScale.Apply(scaler);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
    }

    void BuildVoltagePage()
    {
        ClearLevelPageRefs();
        voltagePage = UIKit.Node(canvas.transform, "作业类别选择");
        UIKit.Stretch(voltagePage, 0, 0, 0, 0);
        pageFade = voltagePage.gameObject.AddComponent<CanvasGroup>();
        levelListOpen = false;

        var back = UIKit.Img(voltagePage, "电路纹理背景", BackdropSprite());
        back.preserveAspect = false;
        back.raycastTarget = true;
        UIKit.Stretch(back.rectTransform, 0, 0, 0, 0);

        PlaceInRow(Block(voltagePage, "顶部信号线", Signal).rectTransform, 0f, 0f, 0f, 5f);
        var kicker = UIKit.Label(voltagePage, "实训中心  /  自由训练", 17, Signal, TextAnchor.MiddleLeft, true);
        PlaceInRow(kicker.rectTransform, PageInset, -PageInset, -20f, 30f);
        var title = UIKit.Label(voltagePage, "选择作业类别", 49, TitleInk, TextAnchor.MiddleLeft, true);
        PlaceInRow(title.rectTransform, PageInset, -PageInset, -46f, 64f);
        var sub = UIKit.Label(voltagePage, heading + "  ·  先选择低压或高压电工作业，再进入对应关卡列表", 19, SubInk, TextAnchor.MiddleLeft);
        PlaceInRow(sub.rectTransform, PageInset, -PageInset, -109f, 32f);
        PlaceInRow(Block(voltagePage, "页眉分隔", CardLine).rectTransform, PageInset, -PageInset, -149f, 2f);

        var area = UIKit.Node(voltagePage, "类别卡片区");
        UIKit.Anchor(area, new Vector2(0f, 0f), new Vector2(1f, 1f),
            new Vector2(PageInset, 56f), new Vector2(-PageInset, -186f));
        BuildCategoryCard(area, 0, VoltageKind.Low);
        BuildCategoryCard(area, 1, VoltageKind.High);

        int lowCount = CountLevels(VoltageKind.Low);
        int highCount = CountLevels(VoltageKind.High);
        var hint = UIKit.Label(voltagePage, $"低压 {lowCount} 个实训关卡  ·  高压 {highCount} 个实训关卡  ·  点击卡片进入", 15, SubInk, TextAnchor.MiddleCenter);
        UIKit.Anchor(hint.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(16f, 16f), new Vector2(-16f, 44f));
        AddInfringementNotice(voltagePage);
    }

    /// <summary>
    /// 选关界面右下角的侵权联系提示：平时收起成一行很淡的「素材说明」，
    /// 点一下从右侧滑出小抽屉，显示素材说明与联系 QQ，点击 QQ 行可复制。
    /// </summary>
    void AddInfringementNotice(RectTransform pageRoot)
    {
        Color dimInk = new Color(SubInk.r, SubInk.g, SubInk.b, 0.36f);
        const float openX = -PageInset;
        const float width = 440f;
        const float closedX = -PageInset + width + 24f;

        // 抽屉面板（默认收起在屏幕右侧外）
        var drawer = UIKit.PanelStroked(pageRoot, "素材说明抽屉",
            new Color(0.062f, 0.105f, 0.16f, 0.97f), CardLine, 14, 1.2f);
        drawer.raycastTarget = true;
        var drawerRt = drawer.rectTransform;
        drawerRt.anchorMin = drawerRt.anchorMax = new Vector2(1f, 0f);
        drawerRt.pivot = new Vector2(1f, 0f);
        drawerRt.sizeDelta = new Vector2(width, 126f);
        drawerRt.anchoredPosition = new Vector2(closedX, 32f);
        var drawerGroup = drawer.gameObject.AddComponent<CanvasGroup>();
        drawerGroup.alpha = 0f;
        drawerGroup.blocksRaycasts = false;
        drawer.gameObject.SetActive(false);

        var title = UIKit.Label(drawer.transform, "素材说明", 16, TitleInk, TextAnchor.MiddleLeft, true);
        UIKit.Anchor(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(20f, -42f), new Vector2(-52f, -10f));

        var close = UIKit.Label(drawer.transform, "×", 22, SubInk, TextAnchor.MiddleCenter);
        close.raycastTarget = true;
        UIKit.Anchor(close.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-44f, -40f), new Vector2(-8f, -6f));

        var body = UIKit.Label(drawer.transform, InfringementNoticeBody, 13, SubInk, TextAnchor.UpperLeft);
        body.lineSpacing = 1.2f;
        body.raycastTarget = true;
        UIKit.Anchor(body.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f),
            new Vector2(20f, 12f), new Vector2(-20f, -44f));

        bool drawerOpen = false;
        Coroutine drawerAnim = null;
        void SetDrawer(bool open)
        {
            drawerOpen = open;
            drawerGroup.blocksRaycasts = open;
            if (drawerAnim != null) StopCoroutine(drawerAnim);
            drawerAnim = StartCoroutine(AnimateInfringementDrawer(drawerRt, drawerGroup, openX, closedX, open));
        }

        // 收起时的入口：右下角一行很淡的小字
        var trigger = UIKit.Label(pageRoot, "素材说明", 10, dimInk, TextAnchor.MiddleRight);
        trigger.horizontalOverflow = HorizontalWrapMode.Overflow;
        trigger.raycastTarget = true;
        UIKit.Anchor(trigger.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(-PageInset - 120f, 2f), new Vector2(-PageInset, 34f));
        var triggerBtn = trigger.gameObject.AddComponent<Button>();
        triggerBtn.transition = Selectable.Transition.None;
        triggerBtn.navigation = new Navigation { mode = Navigation.Mode.None };
        triggerBtn.onClick.AddListener(() => SetDrawer(!drawerOpen));

        var closeBtn = close.gameObject.AddComponent<Button>();
        closeBtn.transition = Selectable.Transition.None;
        closeBtn.navigation = new Navigation { mode = Navigation.Mode.None };
        closeBtn.onClick.AddListener(() => SetDrawer(false));

        var bodyBtn = body.gameObject.AddComponent<Button>();
        bodyBtn.transition = Selectable.Transition.None;
        bodyBtn.navigation = new Navigation { mode = Navigation.Mode.None };
        bodyBtn.onClick.AddListener(() =>
        {
            try
            {
                GUIUtility.systemCopyBuffer = InfringementContactQQ;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[LevelSelect] 复制侵权联系 QQ 失败：" + e.Message);
            }
            Debug.Log("[LevelSelect] 已复制侵权联系 QQ：" + InfringementContactQQ);
            if (this != null) StartCoroutine(ShowNoticeCopied(body));
        });
    }

    System.Collections.IEnumerator AnimateInfringementDrawer(RectTransform rt, CanvasGroup group,
        float openX, float closedX, bool open)
    {
        if (rt == null || group == null) yield break;
        if (open) rt.gameObject.SetActive(true);
        float fromA = group.alpha;
        float toA = open ? 1f : 0f;
        float fromX = rt.anchoredPosition.x;
        float toX = open ? openX : closedX;
        const float duration = 0.16f;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            if (rt == null || group == null) yield break;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / duration));
            group.alpha = Mathf.Lerp(fromA, toA, k);
            Vector2 p = rt.anchoredPosition;
            p.x = Mathf.Lerp(fromX, toX, k);
            rt.anchoredPosition = p;
            yield return null;
        }
        if (rt == null || group == null) yield break;
        group.alpha = toA;
        Vector2 end = rt.anchoredPosition;
        end.x = toX;
        rt.anchoredPosition = end;
        if (!open) rt.gameObject.SetActive(false);
    }

    System.Collections.IEnumerator ShowNoticeCopied(Text label)
    {
        if (label == null) yield break;
        label.text = InfringementCopiedText;
        label.color = new Color(SubInk.r, SubInk.g, SubInk.b, 0.95f);
        yield return new WaitForSecondsRealtime(2f);
        if (label != null)
        {
            label.text = InfringementNoticeBody;
            label.color = SubInk;
        }
    }

    void BuildCategoryCard(RectTransform area, int slotIndex, VoltageKind kind)
    {
        bool low = kind == VoltageKind.Low;
        Color accent = low ? UITheme.Hex("#1F8F9E") : UITheme.Hex("#D14343");
        Color tint = low ? UITheme.Hex("#DFF1F3") : UITheme.Hex("#FBE3DF");
        Color fill = new Color(0.078f, 0.122f, 0.169f, 0.96f);
        Color stroke = low ? new Color(0.22f, 0.56f, 0.62f, 0.78f) : new Color(0.78f, 0.30f, 0.26f, 0.78f);

        var card = UIKit.PanelStroked(area, low ? "低压电工作业" : "高压电工作业", fill, stroke, 24, 2f);
        card.raycastTarget = true;
        var rt = card.rectTransform;
        rt.anchorMin = new Vector2(slotIndex == 0 ? 0f : 0.5f, 0f);
        rt.anchorMax = new Vector2(slotIndex == 0 ? 0.5f : 1f, 1f);
        rt.offsetMin = new Vector2(slotIndex == 0 ? 0f : 14f, 0f);
        rt.offsetMax = new Vector2(slotIndex == 0 ? -14f : 0f, 0f);

        var button = card.gameObject.AddComponent<Button>();
        button.targetGraphic = card;
        button.transition = Selectable.Transition.ColorTint;
        var cb = button.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.1f, 1.1f, 1.1f, 1f);
        cb.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f);
        cb.selectedColor = Color.white;
        cb.fadeDuration = 0.08f;
        button.colors = cb;
        var chosen = kind;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(() => ChooseVoltage(chosen));

        var strip = Block(card.transform, "类别色标", accent);
        UIKit.Anchor(strip.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -8f), Vector2.zero);

        var badge = UIKit.Panel(card.transform, "类别徽标", accent, 12);
        UIKit.Anchor(badge.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -92f), new Vector2(252f, -42f));
        var badgeLabel = UIKit.Label(badge.transform, low ? "LOW VOLTAGE" : "HIGH VOLTAGE", 19, Color.white, TextAnchor.MiddleCenter, true);
        badgeLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
        UIKit.Stretch(badgeLabel.rectTransform, 6f, 0f, 6f, 0f);

        var icon = UIKit.Img(card.transform, "类别图标", CardIcon(low ? IconKind.Bolt : IconKind.Pole, accent, tint));
        UIKit.Anchor(icon.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-206f, -232f), new Vector2(-52f, -78f));

        var name = UIKit.Label(card.transform, low ? "低压电工作业" : "高压电工作业", 44, TitleInk, TextAnchor.MiddleLeft, true);
        UIKit.Anchor(name.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(36f, -178f), new Vector2(-224f, -108f));

        var tagline = UIKit.Label(card.transform, low ? "220V / 380V  ·  科目一 ~ 科目四" : "10kV / 0.4kV  ·  科目一 ~ 科目四", 22, accent, TextAnchor.MiddleLeft, true);
        UIKit.Anchor(tagline.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(36f, -232f), new Vector2(-224f, -184f));

        string body = low
            ? "安全用具与电工仪表、作业现场隐患排查、配电箱 / 单相照明 / 电动机控制电路接线、应急处置。"
            : "电气设备安装接线、安全标志、应急处置（与低压共用）；高压专属现场隐患排查，以及安全用具、开关柜与变压器停送电练习。";
        var desc = UIKit.Label(card.transform, body, 19, SubInk, TextAnchor.UpperLeft);
        desc.lineSpacing = 1.22f;
        desc.horizontalOverflow = HorizontalWrapMode.Wrap;
        desc.verticalOverflow = VerticalWrapMode.Overflow;
        UIKit.Anchor(desc.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(36f, -392f), new Vector2(-36f, -254f));

        var line = Block(card.transform, "底部分隔", CardLine);
        UIKit.Anchor(line.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(36f, 92f), new Vector2(-36f, 94f));

        int count = CountLevels(kind);
        var footer = UIKit.Label(card.transform, $"共 {count} 个关卡  ·  点击进入  ›", 23, accent, TextAnchor.MiddleLeft, true);
        UIKit.Anchor(footer.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(36f, 26f), new Vector2(-36f, 78f));
    }

    static bool InCategory(LevelEntry entry, VoltageKind kind)
    {
        if (entry == null) return false;
        VoltageMask need = kind == VoltageKind.Low ? VoltageMask.Low : VoltageMask.High;
        return (entry.voltage & need) != 0;
    }

    int CountLevels(VoltageKind kind)
    {
        int n = 0;
        if (levels != null)
            for (int i = 0; i < levels.Count; i++)
                if (InCategory(levels[i], kind)) n++;
        return n;
    }

    static string CategoryLabel(VoltageKind kind) => kind == VoltageKind.Low ? "低压电工作业" : "高压电工作业";

    void ChooseVoltage(VoltageKind kind)
    {
        if (loading || levelListOpen) return;
        SelectedVoltage = kind;
        if (voltagePage != null)
        {
            Destroy(voltagePage.gameObject);
            voltagePage = null;
        }
        pageFade = null;
        BuildLevelPage(kind);
        if (pageFade != null) StartCoroutine(FadePageIn(pageFade));
    }

    void BackToVoltagePage()
    {
        if (loading || !levelListOpen) return;
        if (page != null)
        {
            Destroy(page.gameObject);
            page = null;
        }
        BuildVoltagePage();
        if (pageFade != null) StartCoroutine(FadePageIn(pageFade));
    }

    IEnumerator FadePageIn(CanvasGroup group)
    {
        if (group == null) yield break;
        group.alpha = 0f;
        float t = 0f;
        const float fadeSeconds = 0.18f;
        while (t < fadeSeconds && group != null)
        {
            t += Time.unscaledDeltaTime;
            group.alpha = Mathf.Lerp(0f, 1f, Mathf.Clamp01(t / fadeSeconds));
            yield return null;
        }
        if (group != null) group.alpha = 1f;
    }

    void ClearLevelPageRefs()
    {
        cards.Clear();
        gridViewport = null;
        gridContent = null;
        gridScroll = null;
        briefing = null;
        briefingTag = null;
        briefingName = null;
        briefingDescription = null;
        launchRect = null;
        launchButton = null;
        launchLabel = null;
        gridHint = null;
        levelCount = null;
        selectedIndex = -1;
        lastColumnCount = 0;
        lastViewportSize = Vector2.zero;
    }

    void BuildLevelPage(VoltageKind kind)
    {
        ClearLevelPageRefs();
        levelListOpen = true;
        page = UIKit.Node(canvas.transform, "实训大厅");
        UIKit.Stretch(page, 0, 0, 0, 0);
        pageFade = page.gameObject.AddComponent<CanvasGroup>();

        var back = UIKit.Img(page, "电路纹理背景", BackdropSprite());
        back.preserveAspect = false;
        back.raycastTarget = true;
        UIKit.Stretch(back.rectTransform, 0, 0, 0, 0);

        PlaceInRow(Block(page, "顶部信号线", Signal).rectTransform, 0f, 0f, 0f, 5f);
        var kicker = UIKit.Label(page, "实训中心  /  " + CategoryLabel(kind), 17, Signal, TextAnchor.MiddleLeft, true);
        PlaceInRow(kicker.rectTransform, PageInset, -PageInset, -20f, 30f);
        var title = UIKit.Label(page, "选择关卡", 49, TitleInk, TextAnchor.MiddleLeft, true);
        PlaceInRow(title.rectTransform, PageInset, -PageInset, -46f, 64f);
        var sub = UIKit.Label(page, heading + "  ·  " + CategoryLabel(kind), 19, SubInk, TextAnchor.MiddleLeft);
        PlaceInRow(sub.rectTransform, PageInset, -PageInset, -109f, 32f);
        levelCount = UIKit.Label(page, "", 21, TitleInk, TextAnchor.MiddleRight, true);
        PlaceInRow(levelCount.rectTransform, PageInset, -PageInset, -64f, 40f);
        PlaceInRow(Block(page, "页眉分隔", CardLine).rectTransform, PageInset, -PageInset, -149f, 2f);

        var backBtnBg = UIKit.PanelStroked(page, "返回类别选择", new Color(0.08f, 0.14f, 0.21f, 0.92f), CardLine, 14, 1.5f);
        backBtnBg.raycastTarget = true;
        UIKit.Anchor(backBtnBg.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-PageInset - 214f, -146f), new Vector2(-PageInset, -100f));
        var backBtn = backBtnBg.gameObject.AddComponent<Button>();
        backBtn.targetGraphic = backBtnBg;
        backBtn.transition = Selectable.Transition.ColorTint;
        var bb = backBtn.colors;
        bb.normalColor = Color.white;
        bb.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
        bb.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f);
        bb.selectedColor = Color.white;
        bb.fadeDuration = 0.08f;
        backBtn.colors = bb;
        backBtn.navigation = new Navigation { mode = Navigation.Mode.None };
        backBtn.onClick.AddListener(BackToVoltagePage);
        var backBtnLabel = UIKit.Label(backBtnBg.transform, "‹  返回类别选择", 18, TitleInk, TextAnchor.MiddleCenter, true);
        UIKit.Stretch(backBtnLabel.rectTransform, 8f, 2f, 8f, 2f);

        BuildGrid(kind);
        levelCount.text = cards.Count.ToString("D2") + "  个实训关卡";
        BuildBriefing();
        AddInfringementNotice(page);
        if (cards.Count > 0)
        {
            int firstReady = cards.FindIndex(card => card.ready);
            SelectStage(Mathf.Max(0, firstReady));
        }
        else
        {
            selectedIndex = -1;
            launchButton.interactable = false;
            launchLabel.text = "暂无关卡";
            briefingTag.text = "暂无关卡";
            briefingName.text = CategoryLabel(kind) + "关卡建设中";
            briefingDescription.text = "该类别暂未接入关卡，可先返回选择其他作业类别";
        }
    }

    void BuildGrid(VoltageKind kind)
    {
        gridViewport = UIKit.Node(page, "关卡视口");
        UIKit.Stretch(gridViewport, PageInset, ContentBottom, PageInset, ContentTop);
        gridViewport.gameObject.AddComponent<RectMask2D>();
        var surface = Block(gridViewport, "滚动触碰区", Color.clear);
        surface.raycastTarget = true;
        UIKit.Stretch(surface.rectTransform, 0f, 0f, 0f, 0f);
        gridContent = UIKit.Node(gridViewport, "关卡网格");
        gridContent.anchorMin = new Vector2(0f, 1f);
        gridContent.anchorMax = Vector2.one;
        gridContent.pivot = new Vector2(0.5f, 1f);
        gridContent.anchoredPosition = Vector2.zero;
        gridContent.sizeDelta = Vector2.zero;

        gridScroll = gridViewport.gameObject.AddComponent<ScrollRect>();
        gridScroll.viewport = gridViewport;
        gridScroll.content = gridContent;
        gridScroll.horizontal = false;
        gridScroll.movementType = ScrollRect.MovementType.Clamped;
        gridScroll.scrollSensitivity = 48f;

        int number = 0;
        for (int i = 0; i < levels.Count; i++)
        {
            if (!InCategory(levels[i], kind)) continue;
            BuildStageCard(levels[i], number);
            number++;
        }
    }

    void BuildStageCard(LevelEntry entry, int index)
    {
        var stage = new StageCard
        {
            entry = entry, number = index + 1,
            ready = !string.IsNullOrEmpty(entry.sceneName) && Application.CanStreamedLevelBeLoaded(entry.sceneName)
        };
        stage.slot = UIKit.Node(gridContent, "关卡_" + (index + 1));
        stage.frame = Block(stage.slot, "选中外框", CardLine);
        UIKit.Stretch(stage.frame.rectTransform, 0f, 0f, 0f, 0f);
        stage.frame.raycastTarget = true;
        var button = stage.slot.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        int cardIndex = cards.Count;
        button.onClick.AddListener(() => SelectStage(cardIndex));
        cards.Add(stage);

        var art = Block(stage.slot, "封面底色", Color.Lerp(PanelBack, entry.accent, 0.24f));
        UIKit.Stretch(art.rectTransform, 3f, 59f, 3f, 3f);
        var cover = Resources.Load<Texture2D>("LevelCovers/" + entry.sceneName);
        if (cover != null)
        {
            stage.cover = UIKit.Node(art.transform, "关卡封面图").gameObject.AddComponent<RawImage>();
            stage.cover.texture = cover;
            stage.cover.raycastTarget = false;
            UIKit.Stretch(stage.cover.rectTransform, 0f, 0f, 0f, 0f);
        }
        else
        {
            var icon = UIKit.Img(art.transform, "关卡图标", CardIcon(entry.icon, entry.tint, PanelBack));
            var center = new Vector2(0.5f, 0.5f);
            Place(icon.rectTransform, center, center, Vector2.zero, new Vector2(108f, 108f));
        }
        stage.coverShade = Block(art.transform, "封面压暗", Color.clear);
        UIKit.Stretch(stage.coverShade.rectTransform, 0f, 0f, 0f, 0f);

        stage.badge = Block(stage.slot, "关卡编号", PageBack);
        Place(stage.badge.rectTransform, Vector2.up, Vector2.up, new Vector2(12f, -12f), new Vector2(58f, 42f));
        stage.badgeText = UIKit.Label(stage.badge.transform, (index + 1).ToString("D2"), 24, TitleInk, TextAnchor.MiddleCenter, true);
        UIKit.Stretch(stage.badgeText.rectTransform, 0f, 0f, 0f, 0f);

        var titleBar = Block(stage.slot, "标题底板", PanelBack);
        UIKit.Anchor(titleBar.rectTransform, Vector2.zero, Vector2.right, new Vector2(3f, 3f), new Vector2(-3f, 59f));
        var edge = Block(titleBar.transform, "关卡色标", entry.accent);
        UIKit.Anchor(edge.rectTransform, Vector2.zero, Vector2.up, Vector2.zero, new Vector2(5f, 0f));
        var name = UIKit.Label(titleBar.transform, entry.title.Replace(" · ", "·"), 25, TitleInk, TextAnchor.MiddleLeft, true);
        UIKit.Stretch(name.rectTransform, 15f, 4f, 14f, 4f);
        FitText(name, 18);
    }

    void BuildBriefing()
    {
        briefing = Block(page, "关卡简报", PanelBack).rectTransform;
        UIKit.Anchor(briefing, Vector2.zero, Vector2.right, new Vector2(PageInset, 24f), new Vector2(-PageInset, 146f));
        UIKit.Anchor(Block(briefing, "简报侧边", Signal).rectTransform, Vector2.zero, Vector2.up, Vector2.zero, new Vector2(4f, 0f));

        briefingTag = UIKit.Label(briefing, "", 15, Signal, TextAnchor.MiddleLeft, true);
        briefingName = UIKit.Label(briefing, "", 28, TitleInk, TextAnchor.MiddleLeft, true);
        briefingDescription = UIKit.Label(briefing, "", 18, SubInk, TextAnchor.MiddleLeft);
        FitText(briefingName, 18);
        FitText(briefingDescription, 15);

        var launch = Block(briefing, "开始实训", Signal);
        launchRect = launch.rectTransform;
        launch.raycastTarget = true;
        launchButton = launch.gameObject.AddComponent<Button>();
        launchButton.targetGraphic = launch;
        var colors = launchButton.colors;
        colors.highlightedColor = Color.white;
        colors.pressedColor = new Color(0.85f, 0.85f, 0.85f);
        colors.selectedColor = Color.white;
        colors.disabledColor = new Color(0.48f, 0.48f, 0.48f);
        colors.fadeDuration = 0.08f;
        launchButton.colors = colors;
        launchButton.interactable = false;
        launchButton.onClick.AddListener(LaunchSelected);
        launchLabel = UIKit.Label(launch.transform, "进入关卡  ›", 24, DarkInk, TextAnchor.MiddleCenter, true);
        UIKit.Stretch(launchLabel.rectTransform, 6f, 0f, 6f, 0f);
        FitText(launchLabel, 17);

        gridHint = UIKit.Label(page, subHeading, 14, SubInk, TextAnchor.MiddleCenter);
        UIKit.Anchor(gridHint.rectTransform, Vector2.zero, Vector2.right, new Vector2(8f, 0f), new Vector2(-8f, 23f));
    }

    void SelectStage(int index)
    {
        if (loading || index < 0 || index >= cards.Count) return;
        selectedIndex = index;
        for (int i = 0; i < cards.Count; i++)
        {
            var card = cards[i];
            bool selected = i == index;
            card.frame.color = selected ? Signal : CardLine;
            card.badge.color = selected ? Signal : PageBack;
            card.badgeText.color = selected ? DarkInk : TitleInk;
            card.coverShade.color = new Color(0.035f, 0.065f, 0.105f, selected ? 0f : card.ready ? 0.26f : 0.56f);
        }
        var stage = cards[index];
        briefingTag.text = "关卡 " + stage.number.ToString("D2") + "  /  " + (stage.ready ? "准备就绪" : "暂不可用");
        briefingName.text = stage.entry.title;
        briefingDescription.text = stage.entry.description;
        launchButton.interactable = stage.ready;
        launchLabel.text = stage.ready ? "进入关卡  ›" : "暂不可用";
    }

    void LaunchSelected()
    {
        if (selectedIndex < 0 || !cards[selectedIndex].ready) return;
        Enter(cards[selectedIndex].entry.sceneName);
    }

    static Image Block(Transform parent, string name, Color color)
    {
        var image = UIKit.Node(parent, name).gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    static void FitText(Text label, int minimum)
    {
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = UIScale.Text(minimum);
        label.resizeTextMaxSize = label.fontSize;
    }

    void LateUpdate()
    {
        if (gridViewport == null || cards.Count == 0) return;

        // Start 时画布可能还没应用 CanvasScaler 的首帧尺寸，不能用那时的高度锁死卡片比例。
        Vector2 size = gridViewport.rect.size;
        if (size.x <= 0f || size.y <= 0f) return;
        if (lastColumnCount != 0 && size == lastViewportSize) return;
        lastViewportSize = size;

        // 宽屏保留四列，空间不足改用两列或一列，而不是把卡片和文字整体缩小。
        int columns = size.x >= 4f * MinColumnWidth + 3f * GapX ? 4
            : size.x >= 2f * MinColumnWidth + GapX ? 2 : 1;
        columns = Mathf.Min(columns, cards.Count);
        int rows = Mathf.CeilToInt(cards.Count / (float)columns);
        float width = (size.x - (columns - 1) * GapX) / columns;
        float availableHeight = size.y - (rows - 1) * GapY;
        float height = Mathf.Max(columns == 4 ? MinWideCardHeight : MinNarrowCardHeight, availableHeight / rows);
        float contentHeight = rows * height + (rows - 1) * GapY;

        for (int i = 0; i < cards.Count; i++)
        {
            var card = cards[i];
            Place(card.slot, Vector2.up, Vector2.up,
                new Vector2(i % columns * (width + GapX), -(i / columns) * (height + GapY)),
                new Vector2(width, height));
            if (card.cover != null) SetCoverCrop(card.cover, (width - 6f) / (height - 62f));
        }

        gridContent.sizeDelta = new Vector2(0f, contentHeight);
        bool overflow = contentHeight > size.y + 0.5f;
        if (columns != lastColumnCount || !overflow)
        {
            gridContent.anchoredPosition = Vector2.zero;
            gridScroll.StopMovement();
        }
        lastColumnCount = columns;
        gridScroll.vertical = overflow;
        levelCount.enabled = size.x >= 480f;
        gridHint.text = overflow ? "滑动浏览更多关卡" : subHeading;
        LayoutBriefing(size.x);
    }

    void LayoutBriefing(float width)
    {
        bool compact = width < 740f;
        float buttonWidth = compact ? Mathf.Clamp(width * 0.30f, 120f, 202f) : 246f;
        float textRight = -(buttonWidth + (compact ? 26f : 40f));
        PlaceInRow(briefingTag.rectTransform, 22f, textRight, -5f, 28f);
        PlaceInRow(briefingName.rectTransform, 22f, textRight, -32f, compact ? 52f : 44f);
        PlaceInRow(briefingDescription.rectTransform, 22f, textRight, compact ? -83f : -76f, compact ? 36f : 40f);
        var right = new Vector2(1f, 0.5f);
        Place(launchRect, right, right, new Vector2(compact ? -12f : -18f, 0f), new Vector2(buttonWidth, 68f));
    }

    static void SetCoverCrop(RawImage image, float aspect)
    {
        float source = (float)image.texture.width / image.texture.height;
        float x = Mathf.Min(1f, aspect / source), y = Mathf.Min(1f, source / aspect);
        image.uvRect = new Rect((1f - x) * 0.5f, (1f - y) * 0.5f, x, y);
    }

    Sprite BackdropSprite()
    {
        if (backdropSprite == null) backdropSprite = BuildBackdrop();
        return backdropSprite;
    }

    /// <summary>启动加载界面左侧底部的 AI 生成插画（Resources/LevelSelect/loading_ai_art）。</summary>
    static Sprite LoadLoadingArt()
    {
        var sp = Resources.Load<Sprite>("LevelSelect/loading_ai_art");
        if (sp == null)
        {
            var tex = Resources.Load<Texture2D>("LevelSelect/loading_ai_art");
            if (tex != null)
                sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        }
        return sp;
    }

    Sprite CardIcon(IconKind kind, Color accent, Color light)
    {
        string key = (int)kind + "|" + ColorUtility.ToHtmlStringRGBA(accent) + "|" + ColorUtility.ToHtmlStringRGBA(light);
        if (!iconCache.TryGetValue(key, out var sprite) || sprite == null)
        {
            sprite = OwnSprite(Icon(kind, accent, light));
            iconCache[key] = sprite;
        }
        return sprite;
    }

    Sprite BuildBackdrop()
    {
        const int w = 512, h = 288;
        var art = new PixelCanvas(w, h, Color.clear);
        var glow = UITheme.Hex("#21364B");
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float dx = (x - 360f) / 365f, dy = (y - 270f) / 275f;
            art.Blend(x, y, Color.Lerp(PageBack, glow, 0.75f * Mathf.Clamp01(1f - dx * dx - dy * dy)));
        }
        var grid = new Color(0.44f, 0.63f, 0.77f, 0.075f);
        for (int x = 8; x < w; x += 19) art.Rect(x, 0f, 1f, h, grid);
        for (int y = 8; y < h; y += 19) art.Rect(0f, y, w, 1f, grid);
        var circuit = new Color(0.45f, 0.68f, 0.88f, 0.19f);
        for (int i = 0; i < 4; i++)
        {
            var a = new Vector2(w, 260f - i * 13f);
            var b = new Vector2(429f + i * 13f, a.y);
            var c = b + new Vector2(-23f, -23f);
            var d = c + new Vector2(-55f, 0f);
            art.Line(a, b, 1.25f, circuit);
            art.Line(b, c, 1.25f, circuit);
            art.Line(c, d, 1.25f, circuit);
            art.Ring(d.x, d.y, 2.5f, 1.2f, circuit);
        }
        return OwnSprite(art.ToSprite(w));
    }

    Sprite OwnSprite(Sprite sprite)
    {
        generatedSprites.Add(sprite);
        return sprite;
    }

    void OnDestroy()
    {
        foreach (var sprite in generatedSprites)
        {
            Destroy(sprite.texture);
            Destroy(sprite);
        }
    }

    static void PlaceInRow(RectTransform rt, float left, float right, float top, float height)
    {
        UIKit.Anchor(rt, new Vector2(0f, 1f), Vector2.one,
            new Vector2(left, top - height), new Vector2(right, top));
    }

    static Sprite Icon(IconKind kind, Color accent, Color light)
    {
        var c = new PixelCanvas(128, 128, Color.clear);
        switch (kind)
        {
            case IconKind.Bolt:
                c.Line(new Vector2(76f, 118f), new Vector2(42f, 66f), 20f, accent);
                c.Line(new Vector2(42f, 66f), new Vector2(72f, 66f), 20f, accent);
                c.Line(new Vector2(72f, 66f), new Vector2(50f, 12f), 20f, accent);
                break;
            case IconKind.Extinguisher:
                c.RoundRect(49f, 4f, 35f, 82f, 10f, accent);
                c.RoundRect(59f, 86f, 15f, 13f, 4f, accent);
                c.RoundRect(51f, 99f, 30f, 13f, 5f, accent);
                c.RoundRect(76f, 101f, 23f, 9f, 4f, accent);
                c.Line(new Vector2(51f, 104f), new Vector2(32f, 92f), 8f, accent);
                c.Line(new Vector2(32f, 92f), new Vector2(29f, 58f), 9f, accent);
                break;
            case IconKind.Bandage:
                c.RoundRect(50f, 20f, 28f, 88f, 7f, accent);
                c.RoundRect(20f, 50f, 88f, 28f, 7f, accent);
                break;
            case IconKind.Pole: // 电杆 + 横担
                c.Line(new Vector2(64f, 6f), new Vector2(64f, 122f), 13f, accent);
                c.Line(new Vector2(24f, 100f), new Vector2(104f, 100f), 9f, accent);
                c.Line(new Vector2(30f, 74f), new Vector2(98f, 74f), 7f, accent);
                c.Ellipse(24f, 106f, 6f, 6f, accent);
                c.Ellipse(104f, 106f, 6f, 6f, accent);
                break;
            case IconKind.Gear: // 安全帽
                c.Arc(64f, 58f, 38f, 15f, 0f, 180f, accent);
                c.Rect(16f, 50f, 96f, 13f, accent);
                break;
            case IconKind.Meter: // 万用表
                c.RoundRect(32f, 6f, 64f, 108f, 12f, accent);
                c.RoundRect(40f, 74f, 48f, 28f, 4f, light);
                c.Ring(64f, 42f, 18f, 7f, light);
                c.Line(new Vector2(64f, 42f), new Vector2(75f, 54f), 5f, light);
                break;
            case IconKind.Sign: // 警示三角
                c.Line(new Vector2(64f, 114f), new Vector2(24f, 30f), 13f, accent);
                c.Line(new Vector2(64f, 114f), new Vector2(104f, 30f), 13f, accent);
                c.Line(new Vector2(24f, 30f), new Vector2(104f, 30f), 13f, accent);
                c.Line(new Vector2(64f, 88f), new Vector2(64f, 60f), 9f, accent);
                c.Ellipse(64f, 46f, 6f, 6f, accent);
                break;
            case IconKind.Hazard: // 放大镜
                c.Ring(54f, 70f, 30f, 11f, accent);
                c.Line(new Vector2(76f, 48f), new Vector2(106f, 18f), 14f, accent);
                break;
            case IconKind.Cabinet: // 配电箱：箱体 + 面板 + 三只断路器 + 进线口
                c.RoundRect(14f, 16f, 100f, 96f, 12f, accent);
                c.RoundRect(24f, 50f, 80f, 50f, 7f, light);
                c.RoundRect(32f, 58f, 16f, 34f, 4f, accent);
                c.RoundRect(56f, 58f, 16f, 34f, 4f, accent);
                c.RoundRect(80f, 58f, 16f, 34f, 4f, accent);
                c.RoundRect(46f, 24f, 36f, 8f, 4f, light);
                break;
            case IconKind.Lamp: // 照明：灯泡 + 灯头 + 光芒
                c.Ellipse(64f, 78f, 31f, 31f, accent);
                c.Ellipse(64f, 78f, 19f, 19f, light);
                c.Line(new Vector2(64f, 68f), new Vector2(64f, 88f), 5f, accent);
                c.Line(new Vector2(64f, 88f), new Vector2(72f, 80f), 4f, accent);
                c.RoundRect(52f, 36f, 24f, 14f, 4f, accent);
                c.RoundRect(55f, 22f, 18f, 12f, 4f, accent);
                c.Line(new Vector2(64f, 122f), new Vector2(64f, 114f), 7f, accent);
                c.Line(new Vector2(22f, 78f), new Vector2(14f, 78f), 7f, accent);
                c.Line(new Vector2(114f, 78f), new Vector2(106f, 78f), 7f, accent);
                c.Line(new Vector2(31f, 109f), new Vector2(37f, 103f), 7f, accent);
                c.Line(new Vector2(97f, 109f), new Vector2(91f, 103f), 7f, accent);
                break;
        }
        return c.ToSprite(128);
    }

    void Enter(string sceneName)
    {
        if (loading) return;
        loading = true;
        StartCoroutine(LoadRoutine(sceneName));
    }

    IEnumerator LoadRoutine(string sceneName)
    {
        launchButton.interactable = false;
        launchLabel.text = "载入中…";
        if (pageFade != null)
        {
            pageFade.blocksRaycasts = false;
            float t = 0f;
            while (t < 0.18f)
            {
                t += Time.unscaledDeltaTime;
                pageFade.alpha = Mathf.Lerp(1f, 0f, Mathf.Clamp01(t / 0.18f));
                yield return null;
            }
        }
        SceneManager.LoadScene(sceneName);
    }

    static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }
}
