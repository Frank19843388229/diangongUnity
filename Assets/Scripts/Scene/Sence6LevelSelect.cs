using System.Collections;
using System.Collections.Generic;
using ClimbPole;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 实训大厅（系统首页）：点选关卡，确认后进入对应场景。
/// 场景里只需要一个挂本组件的物体，界面在运行时生成。
/// 关卡清单以代码内置列表为准；场景里如果残留了少了关卡的旧列表，运行时会自动整体补齐。
/// </summary>
[DisallowMultipleComponent]
public class Sence6LevelSelect : MonoBehaviour
{
    // 顺序即场景里序列化的 icon 值，改动时要同步 LevelSelect.unity。
    public enum IconKind { Bolt, Extinguisher, Bandage, Gear, Pole, Meter, Sign, Hazard, Cabinet, Lamp }

    [System.Serializable]
    public class LevelEntry
    {
        public string title;
        [Tooltip("Build Settings 里的场景名（不含路径和扩展名）")]
        public string sceneName;
        public string description;
        public IconKind icon = IconKind.Bolt;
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

    [Header("画布")]
    public int canvasSortingOrder = 100;

    /// <summary>全部实训关卡，按实训模块顺序排列（视频考核 → 仪表 → 标志 → 隐患 → 急救 → 消防 → 包扎 → 配电箱安装 → 单相照明接线）。</summary>
    static List<LevelEntry> BuiltInLevels()
    {
        return new List<LevelEntry>
        {
            new LevelEntry
            {
                title = "视频实操考核", sceneName = "ClimbPole2",
                description = "科目一安全用具选择 · 边看视频边答题",
                icon = IconKind.Pole, accent = UITheme.Hex("#1F8F9E"), tint = UITheme.Hex("#DFF1F3")
            },
            new LevelEntry
            {
                title = "电工仪表测量", sceneName = "Scene2",
                description = "插座验电 / 漏保 / 万用表 / 兆欧表 共 6 个子关",
                icon = IconKind.Meter, accent = UITheme.Hex("#6157C4"), tint = UITheme.Hex("#E9E7F8")
            },
            new LevelEntry
            {
                title = "安全标志辨识", sceneName = "Scene3",
                description = "抢答 / 工位装配 / 天降特训 · 139 个国标标志",
                icon = IconKind.Sign, accent = UITheme.Hex("#B45309"), tint = UITheme.Hex("#F7E8D9")
            },
            new LevelEntry
            {
                title = "现场隐患排查", sceneName = "Sence4",
                description = "仿真人 / 配电柜 / 工作台周边隐患辨识与判分",
                icon = IconKind.Hazard, accent = UITheme.Hex("#B23A6B"), tint = UITheme.Hex("#F8E4EC")
            },
            new LevelEntry
            {
                title = "触电急救演练", sceneName = "sence6",
                description = "低压 / 高压触电应急处置 · 断电、脱离带电体",
                icon = IconKind.Bolt, accent = UITheme.Hex("#E39A1C"), tint = UITheme.Hex("#FDF2DC")
            },
            new LevelEntry
            {
                title = "灭火器选型实操", sceneName = "sence6_1",
                description = "五类火场轮换 · 五类灭火器选型与原因解析",
                icon = IconKind.Extinguisher, accent = UITheme.Hex("#DC4C3E"), tint = UITheme.Hex("#FBE5E2")
            },
            new LevelEntry
            {
                title = "绷带包扎", sceneName = "BandageDemo",
                description = "前臂螺旋反折包扎 · 拖拽绷带沿前臂缠绕固定",
                icon = IconKind.Bandage, accent = UITheme.Hex("#2E9E68"), tint = UITheme.Hex("#E2F3EA")
            },
            new LevelEntry
            {
                title = "配电箱安装", sceneName = "PowerBox",
                description = "器件检测 / 导轨排布 / 三色接线 · 配电箱实操安装",
                icon = IconKind.Cabinet, accent = UITheme.Hex("#2563EB"), tint = UITheme.Hex("#DCEAFF")
            },
            new LevelEntry
            {
                title = "单相照明接线", sceneName = "SinglePhaseWiring",
                description = "电度表 / 断路器 / 端子排 · 单相照明设备接线与校验",
                icon = IconKind.Lamp, accent = UITheme.Hex("#0891B2"), tint = UITheme.Hex("#DCF4FA")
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

    readonly List<StageCard> cards = new List<StageCard>();
    readonly List<Sprite> generatedSprites = new List<Sprite>();
    Canvas canvas;
    CanvasGroup pageFade;
    ScrollRect gridScroll;
    RectTransform page, gridViewport, gridContent, briefing, launchRect;
    Text gridHint, levelCount, briefingTag, briefingName, briefingDescription, launchLabel;
    Button launchButton;
    Vector2 lastViewportSize;
    int lastColumnCount;
    int selectedIndex = -1;
    bool loading;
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
        for (int i = 0; i < builtin.Count; i++)
        {
            bool found = false;
            for (int j = 0; j < levels.Count; j++)
            {
                if (levels[j] != null && levels[j].sceneName == builtin[i].sceneName) { found = true; break; }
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
            BuildPage();
            return;
        }
        startupLoadingShown = true;
        StartCoroutine(StartupLoadingRoutine());
    }

    /// <summary>启动加载界面：判断本机能不能用本地大模型（LM），并展示安全操作规程，再进入选关大厅。</summary>
    IEnumerator StartupLoadingRoutine()
    {
        var root = UIKit.Node(canvas.transform, "启动加载界面");
        UIKit.Stretch(root, 0f, 0f, 0f, 0f);
        var group = root.gameObject.AddComponent<CanvasGroup>();

        var back = UIKit.Img(root, "背景", BuildBackdrop());
        back.preserveAspect = false;
        back.raycastTarget = true;
        UIKit.Stretch(back.rectTransform, 0f, 0f, 0f, 0f);
        PlaceInRow(Block(root, "顶部信号线", Signal).rectTransform, 0f, 0f, 0f, 5f);

        var kicker = UIKit.Label(root, "实训中心  /  启动检测", 16, Signal, TextAnchor.MiddleCenter, true);
        UIKit.Anchor(kicker.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -56f), new Vector2(0f, -28f));
        var title = UIKit.Label(root, heading, 36, TitleInk, TextAnchor.MiddleCenter, true);
        UIKit.Anchor(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -112f), new Vector2(0f, -60f));
        var status = UIKit.Label(root, "正在检测本地 AI 是否可用…", 20, SubInk, TextAnchor.MiddleCenter);
        UIKit.Anchor(status.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -142f), new Vector2(0f, -114f));
        var reason = UIKit.Label(root, "", 16, SubInk, TextAnchor.MiddleCenter);
        UIKit.Anchor(reason.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -166f), new Vector2(0f, -142f));

        var barBg = Block(root, "检测进度底", CardLine);
        UIKit.Anchor(barBg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-180f, -182f), new Vector2(180f, -176f));
        var barFill = Block(barBg.transform, "检测进度", Signal);
        barFill.rectTransform.anchorMin = new Vector2(0f, 0f);
        barFill.rectTransform.anchorMax = new Vector2(0f, 1f);
        barFill.rectTransform.offsetMin = Vector2.zero;
        barFill.rectTransform.offsetMax = Vector2.zero;

        // 安全操作规程（加载过程展示）
        var rules = UIKit.PanelStroked(root, "安全操作规程", new Color(0.055f, 0.095f, 0.16f, 0.88f),
            new Color(0.34f, 0.46f, 0.60f, 0.75f), 18, 1.5f);
        UIKit.Anchor(rules.rectTransform, Vector2.zero, Vector2.one, new Vector2(PageInset, 24f), new Vector2(-PageInset, -200f));
        var rulesTitle = UIKit.Label(rules.transform, "安全操作规程", 20, Signal, TextAnchor.MiddleLeft, true);
        UIKit.Anchor(rulesTitle.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -46f), new Vector2(328f, -14f));
        var rulesLine = Block(rules.transform, "标题分隔", CardLine);
        UIKit.Anchor(rulesLine.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(28f, -54f), new Vector2(-28f, -52f));

        var listGo = UIKit.Node(rules.transform, "规程列表");
        listGo.anchorMin = new Vector2(0f, 1f);
        listGo.anchorMax = new Vector2(1f, 1f);
        listGo.pivot = new Vector2(0.5f, 1f);
        listGo.anchoredPosition = new Vector2(0f, -60f);
        listGo.sizeDelta = Vector2.zero;
        var fitter = listGo.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var layout = listGo.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.childAlignment = TextAnchor.UpperLeft;
        layout.padding = new RectOffset(28, 28, 6, 10);
        layout.spacing = 4f;
        layout.childForceExpandHeight = false;
        layout.childForceExpandWidth = true;
        for (int i = 0; i < SafetyRules.Length; i++)
        {
            var item = UIKit.Label(listGo, (i + 1) + ". " + SafetyRules[i], 17,
                new Color(0.88f, 0.92f, 0.97f), TextAnchor.UpperLeft);
            item.horizontalOverflow = HorizontalWrapMode.Wrap;
            item.verticalOverflow = VerticalWrapMode.Overflow;
        }

        // 先渲染一帧，保证加载界面显示出来再开始判断
        yield return null;

        float t = 0f;
        while (t < 0.45f)
        {
            t += Time.unscaledDeltaTime;
            barFill.rectTransform.anchorMax = new Vector2(Mathf.Lerp(0f, 0.2f, Mathf.Clamp01(t / 0.45f)), 1f);
            yield return null;
        }

        // 判断本地大模型（LM）能不能用：按手机性能
        if (LLMAvailability.Evaluate())
        {
            status.text = "本地 AI 可用";
            status.color = UITheme.Good;
            reason.text = "设备性能满足，正在进入实训大厅…";
        }
        else
        {
            status.text = "不可以用AI";
            status.color = UITheme.Bad;
            reason.text = LLMAvailability.Reason;
        }

        // 进度走满并停留一会儿，让玩家看清判断结果与安全操作规程
        t = 0f;
        const float holdSeconds = 3f;
        while (t < holdSeconds)
        {
            t += Time.unscaledDeltaTime;
            barFill.rectTransform.anchorMax = new Vector2(Mathf.Lerp(0.2f, 1f, Mathf.Clamp01(t / holdSeconds)), 1f);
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

        // 构建并淡入选关页
        BuildPage();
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

    void BuildPage()
    {
        page = UIKit.Node(canvas.transform, "实训大厅");
        UIKit.Stretch(page, 0, 0, 0, 0);
        pageFade = page.gameObject.AddComponent<CanvasGroup>();

        var back = UIKit.Img(page, "电路纹理背景", BuildBackdrop());
        back.preserveAspect = false;
        back.raycastTarget = true;
        UIKit.Stretch(back.rectTransform, 0, 0, 0, 0);

        PlaceInRow(Block(page, "顶部信号线", Signal).rectTransform, 0f, 0f, 0f, 5f);
        var kicker = UIKit.Label(page, "实训中心  /  自由训练", 17, Signal, TextAnchor.MiddleLeft, true);
        PlaceInRow(kicker.rectTransform, PageInset, -PageInset, -20f, 30f);
        var title = UIKit.Label(page, "选择关卡", 49, TitleInk, TextAnchor.MiddleLeft, true);
        PlaceInRow(title.rectTransform, PageInset, -PageInset, -46f, 64f);
        var sub = UIKit.Label(page, heading, 19, SubInk, TextAnchor.MiddleLeft);
        PlaceInRow(sub.rectTransform, PageInset, -PageInset, -109f, 32f);
        levelCount = UIKit.Label(page, "", 21, TitleInk, TextAnchor.MiddleRight, true);
        PlaceInRow(levelCount.rectTransform, PageInset, -PageInset, -64f, 40f);
        PlaceInRow(Block(page, "页眉分隔", CardLine).rectTransform, PageInset, -PageInset, -149f, 2f);

        BuildGrid();
        levelCount.text = cards.Count.ToString("D2") + "  个实训关卡";
        BuildBriefing();
        int firstReady = cards.FindIndex(card => card.ready);
        if (cards.Count > 0) SelectStage(Mathf.Max(0, firstReady));
    }

    void BuildGrid()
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

        for (int i = 0; i < levels.Count; i++)
            if (levels[i] != null) BuildStageCard(levels[i], i);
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
            var icon = UIKit.Img(art.transform, "关卡图标", OwnSprite(Icon(entry.icon, entry.tint, PanelBack)));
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
