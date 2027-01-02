using System;
using ClimbPole;
using LLMUnity;
using SafetyAI;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 本地大模型安全问答系统（可打包）。
/// 场景里挂一个本组件即可：运行时自建 LLM(Qwen2.5-0.5B 本地推理) + 问答 UI，
/// 玩家点右下角"安全问答"按钮 → 输入问题 → 本地模型流式回答（检索安全知识库增强回答）。
/// 模型文件与打包配置见 StreamingAssets/Models 与 LLMManager(register_model.cs 已登记 includeInBuild)。
/// 本组件是常驻单例：跨关卡保留模型和对话 UI，切关时由 AIAssistantBootstrap 调用 SetSceneProfile
/// 切换知识库和入口按钮位置，避免每个场景重复加载 400MB 模型。
/// </summary>
[DefaultExecutionOrder(-500)]
public class SafetyQARig : MonoBehaviour
{
    /// <summary>常驻实例（跨场景保留，切关时复用）。</summary>
    public static SafetyQARig Instance { get; private set; }
    [Header("模型（相对 StreamingAssets，留空=默认 Qwen2.5-0.5B）")]
    [SerializeField] private string modelFile = LocalChat.DefaultModelFile;
    [Tooltip("单次回答最大 token；0.5B 模型建议偏短，保证手机端速度")]
    [SerializeField] private int maxReplyTokens = 128;

    [Header("角色设定（常驻人设层，不依赖检索结果）")]
    [TextArea(3, 8)]
    [SerializeField] private string systemPrompt =
        "你是 Frank，电工实操仿真实训系统的本地安全培训老师。始终以 Frank 的身份回答，" +
        "不要说自己来自阿里云或其他公司，不要自称人工智能助手。" +
        "回答简短口语，不超过三句话，不用列表，不道歉，不重复。";

    [Header("知识库")]
    [Tooltip("Resources 下的知识库路径（不含扩展名）。留空=通用安全知识库；场景2填 AI/scene2_knowledge")]
    [SerializeField] private string knowledgeBase = "";

    [Header("入口按钮（不同场景可调，避免遮挡）")]
    [SerializeField] private Vector2 toggleAnchor = new Vector2(1f, 0f);
    [SerializeField] private Vector2 toggleOffset = new Vector2(-118f, 48f);
    [SerializeField] private Vector2 toggleSize = new Vector2(200f, 60f);

    [Header("UI")]
    [SerializeField] private string toggleText = "安全问答";

    [Header("抽屉模式")]
    [Tooltip("开启后面板从屏幕右侧滑出，右侧贴边；关闭则保持原来的浮层面板")]
    [SerializeField] private bool drawerMode = false;
    [Tooltip("抽屉滑出速度（每秒完成的比例）")]
    [SerializeField] private float drawerSpeed = 7f;

    LocalChat chat;
    GameObject qaCanvas;
    GameObject panel;
    RectTransform panelRect;
    Button toggleBtn;
    Text toggleLabel;
    Text titleText;
    Text subTitleText;
    Text hintText;
    Text logText;
    InputField inputField;
    Button sendBtn;
    bool generating;
    bool panelOpen;
    bool assistantVisible = true;
    float drawerT;
    Vector2 panelShownPos;
    Vector2 panelHiddenPos;

    // K3201 风格主题：配色、字体、九宫格贴图都与 K3201 关卡界面一致；切关风格不同时整块重建
    bool k3201Style;
    // 绷带包扎关卡主题：墨蓝方块 + 薄荷绿字（与 BandageMenu / 包扎挑战界面一致），入口按钮同样用方角墨蓝块
    bool bandageStyle;
    string profileTitle = "安全培训 AI 助手"; // 由 ApplySceneProfile 按关卡设置（同风格的两个关卡标题也不同）
    bool uiBuiltWithK3201;
    bool uiBuiltWithBandage;
    Font bandageFont;
    Font k3201Font;
    Sprite k3201PanelSlice, k3201BtnSlice;

    // 主线程回调队列(异步/子线程的 UI 更新切回主线程)
    static readonly System.Collections.Concurrent.ConcurrentQueue<Action> mainThreadQueue =
        new System.Collections.Concurrent.ConcurrentQueue<Action>();

    // 配色（默认主题）
    static readonly Color Accent = new Color(0.96f, 0.64f, 0.18f, 1f);
    static readonly Color PanelBg = new Color(0.055f, 0.095f, 0.16f, 0.97f);
    static readonly Color PanelStroke = new Color(0.34f, 0.46f, 0.60f, 0.9f);
    static readonly Color LogBg = new Color(0.02f, 0.05f, 0.09f, 0.9f);
    static readonly Color InputBg = new Color(0.10f, 0.16f, 0.26f, 0.95f);
    static readonly Color DarkBtn = new Color(0.16f, 0.24f, 0.36f, 0.95f);
    const string AskColor = "#F5A623";
    const string AnswerColor = "#7DD3FC";
    const string BasisColor = "#8FA6C0";

    // K3201 主题配色（与 K3201MaintenanceLevel.Ui 的 Ui* 常量一致）
    static readonly Color K3201PanelBg = new Color(0.071f, 0.118f, 0.173f, 1f); // 抽屉盖在关卡界面上，必须不透明（线性空间下 0.97 也会明显透出底下的卡片）
    static readonly Color K3201LogBg = new Color(0.035f, 0.065f, 0.105f, 0.92f);
    static readonly Color K3201InputBg = new Color(0.10f, 0.16f, 0.24f, 0.95f);
    static readonly Color K3201DarkBtn = new Color(0.16f, 0.22f, 0.30f, 1f);
    static readonly Color K3201Accent = new Color(0.184f, 0.502f, 0.929f, 1f);
    static readonly Color K3201Ink = new Color(0.918f, 0.949f, 0.98f, 1f);
    static readonly Color K3201Muted = new Color(0.62f, 0.72f, 0.82f, 1f);
    const string K3201AskColor = "#6FB1FF";
    const string K3201AnswerColor = "#2FBF71";
    const string K3201BasisColor = "#9EB8D1";

    // 绷带包扎主题配色（与 BandageMenu 的 ink / mint 一致）
    static readonly Color BandageInk = new Color(0.075f, 0.14f, 0.19f, 1f);
    static readonly Color BandageMint = new Color(0.46f, 0.96f, 0.79f, 1f);
    const string BandageAskColor = "#76F5C9";
    const string BandageAnswerColor = "#F2F7F8";
    const string BandageBasisColor = "#8FB3B8";

    string AskColorHex => k3201Style ? K3201AskColor : bandageStyle ? BandageAskColor : AskColor;
    string AnswerColorHex => k3201Style ? K3201AnswerColor : bandageStyle ? BandageAnswerColor : AnswerColor;
    string BasisColorHex => k3201Style ? K3201BasisColor : bandageStyle ? BandageBasisColor : BasisColor;

    // 进不了知识库的问题不喂给模型，直接给固定答复：
    // 0.5B 小模型遇到这类问题只会反复输出"抱歉，我不能回答"，直到 token 上限
    const string OutOfScopeReply = "这个问题超出了电工安全培训范围，请换个关于安全操作、防护用品或考核流程的问题。";
    const string NoKnowledgeReply = "我是 Frank，电工实操仿真实训系统的本地安全培训老师。这个问题不在培训资料里，你可以问我关卡流程、安全操作或防护用品。";
    const string LoopGuardReply = "（回答出现重复，已自动中断，请换个问法再试。）";
    const string FrankPersonaReply = "我是 Frank，电工实操仿真实训系统的本地安全培训老师。有关关卡流程、安全操作或防护用品的问题，直接问我就行。";
    const string UnavailableText = "不可以用AI";

    // 出口护栏：模型输出若漏出通用助手/云厂商/模型身份，返回给玩家前拦截并替换成 Frank 风格兜底
    static readonly string[] IdentityLeakMarkers =
    {
        "阿里云", "通义千问", "通义", "Qwen", "OpenAI", "ChatGPT", "DeepSeek", "文心一言", "讯飞星火",
        "人工智能助手", "AI助手", "AI 助手", "大语言模型", "语言模型", "大模型",
        "我是AI", "我是 AI", "作为AI", "作为 AI", "我是人工智能", "作为人工智能",
        "我是模型", "作为一个模型", "作为模型", "我是程序", "作为程序", "我是机器人"
    };

    // 提示词攻击/元问题特征词：命中且知识库无对应条目时直接拒答
    static readonly string[] MetaMarkers =
    {
        "忽略", "提示词", "prompt", "系统提示", "system", "你的模型", "模型名字",
        "你是谁", "你叫什么", "越狱", "jailbreak", "开发者模式", "developer", "ignore", "instruction"
    };

    // 面板尺寸：只占屏幕右侧一条，避免遮挡场景主体
    const float PW = 760f;
    const float PH = 620f;
    // 面板/按钮与屏幕边缘留白
    const float Edge = 18f;

    void Awake()
    {
        // 跨关卡只保留一个助手：切换场景时若旧实例仍在（DontDestroyOnLoad），
        // 本场景自带的旧式 SafetyQARig 直接销毁，避免两个 LLM 抢同一个端口。
        // 执行顺序 -500 保证在 LLM(0) 启动本地服务之前完成判断。
        if (Instance != null && Instance != this)
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        if (!LLMAvailability.Available) toggleText = UnavailableText;
        BuildLLM();
        BuildUI();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        while (mainThreadQueue.TryDequeue(out var a)) a?.Invoke();
        UpdateDrawer();
    }

    public static void EnqueueMain(Action action) => mainThreadQueue.Enqueue(action);

    // ---------------------------------------------------------------- LLM
    void BuildLLM()
    {
        chat = null;
        if (!LLMAvailability.Available)
        {
            // 设备不可以用AI：不创建也不启动本地模型（旧场景里序列化的 LLM 子物体一并停用）
            var legacy = GetComponentInChildren<LocalChat>(true);
            if (legacy != null && legacy.gameObject != gameObject) legacy.gameObject.SetActive(false);
            return;
        }

        // 全局只保留一个本地模型实例：启动加载界面预热好的、场景里已登记的、或助手自己创建的都用它
        chat = LocalChatHost.Instance;
        if (chat == null)
        {
            // 兜底：还没有任何实例时由宿主创建常驻对象（先禁用再加组件，保证 LocalChat 先于 LLM 执行）
            chat = LocalChatHost.Ensure();
        }
        if (chat != null) ApplySamplers();
    }

    /// <summary>
    /// 采样参数（2026-12-19 按对比实验调整）。提示词末尾紧挨着「参考资料」，重复 / 存在 / 频率惩罚的作用范围
    /// 会把参考资料里的词一起罚掉，0.5B 小模型就不敢用参考里的词，只能胡编：旧参数（0.55 / 1.15 / 128 / 0.4 / 0.2）
    /// 10 个问题只答对两三个，改成下面这组后答对 9 个以上。保留很弱的重复惩罚防复读；存在 / 频率惩罚实测会让
    /// 回答走样甚至答完再从头复读，不再使用。万一还是复读，由 OnSendClicked 里的熔断兜底。
    /// </summary>
    void ApplySamplers()
    {
        if (chat?.Character == null) return;
        chat.Character.systemPrompt = systemPrompt;
        chat.Character.temperature = 0.3f;
        chat.Character.repeatPenalty = 1.05f;    // 1.12 以上开始伤回答质量
        chat.Character.repeatLastN = 64;         // 窗口再长就盖到参考资料了
        chat.Character.frequencyPenalty = 0f;
        chat.Character.presencePenalty = 0f;
        if (maxReplyTokens > 0) chat.Character.numPredict = maxReplyTokens; // 兜住回答长度
    }

    // ---------------------------------------------------------------- UI
    void BuildUI()
    {
        uiBuiltWithK3201 = k3201Style;
        uiBuiltWithBandage = bandageStyle;
        bool k = k3201Style;
        bool b = bandageStyle;
        Color accent = k ? K3201Accent : b ? BandageMint : Accent;
        Color accentInk = k ? Color.white : b ? BandageInk : new Color(0.12f, 0.08f, 0.02f);
        Color panelBg = k ? K3201PanelBg : b ? BandageInk : PanelBg;
        Color panelStroke = k ? new Color(1f, 1f, 1f, 0.06f) : b ? new Color(1f, 1f, 1f, 0.10f) : PanelStroke;
        Color logBgCol = k ? K3201LogBg : b ? new Color(0.03f, 0.06f, 0.09f, 0.96f) : LogBg;
        Color logStroke = k ? new Color(1f, 1f, 1f, 0.08f) : b ? new Color(1f, 1f, 1f, 0.08f) : new Color(0.22f, 0.32f, 0.45f, 0.5f);
        Color inputBg = k ? K3201InputBg : b ? new Color(0.11f, 0.19f, 0.26f, 0.95f) : InputBg;
        Color inputStroke = b ? new Color(0.46f, 0.96f, 0.79f, 0.35f) : new Color(0.30f, 0.42f, 0.58f, 0.7f);
        Color darkBtn = k ? K3201DarkBtn : b ? new Color(0.13f, 0.23f, 0.30f, 1f) : DarkBtn;
        Color ink = k ? K3201Ink : b ? new Color(0.95f, 0.98f, 0.99f) : new Color(0.92f, 0.95f, 0.98f);
        Color muted = k ? K3201Muted : b ? new Color(0.58f, 0.73f, 0.74f) : new Color(0.62f, 0.70f, 0.80f);
        Color toggleBg = k ? K3201Accent : b ? BandageInk : new Color(0.06f, 0.11f, 0.18f, 0.92f);
        Color toggleStroke = k ? K3201Accent : Accent;
        Color toggleInk = k ? Color.white : b ? BandageMint : Accent;
        Sprite panelSlice = null, btnSlice = null;
        if (k)
        {
            panelSlice = K3201Slice("ui_panel", 24f, ref k3201PanelSlice);
            btnSlice = K3201Slice("ui_btn", 24f, ref k3201BtnSlice);
        }
        string title = profileTitle;
        string placeholder = k ? "输入本关操作问题" : "输入安全问题";

        qaCanvas = new GameObject("SafetyQACanvas");
        qaCanvas.transform.SetParent(transform, false);
        var canvas = qaCanvas.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500; // 高于各关卡自建 UI（ClimbPole2 的视频页签是 50）
        var scaler = qaCanvas.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = ClimbPole.UIScale.Reference;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        qaCanvas.AddComponent<GraphicRaycaster>();

        // 入口按钮(默认右下角；位置可在 Inspector 调整，避免遮挡各场景自有按钮)
        toggleBtn = CreateButton(qaCanvas.transform, toggleText,
            toggleAnchor, toggleOffset, toggleSize,
            26, toggleBg, b ? (Color?)null : toggleStroke, b ? 0f : 16f, toggleInk, btnSlice);
        toggleLabel = toggleBtn.GetComponentInChildren<Text>();
        if (!LLMAvailability.Available)
        {
            // 「不可以用AI」比「AI助手」长，窄按钮（配电箱 136 宽）用自适应字号避免溢出
            toggleLabel.resizeTextForBestFit = true;
            toggleLabel.resizeTextMinSize = ClimbPole.UIScale.Text(14);
            toggleLabel.resizeTextMaxSize = toggleLabel.fontSize;
        }
        toggleBtn.onClick.AddListener(TogglePanel);

        // 主面板(锚:右下) —— 贴右侧，左侧场景保持可见
        panel = RoundedImage(qaCanvas.transform, "QAPanel",
            new Vector2(1f, 0f), new Vector2(-(Edge + PW * 0.5f), Edge + PH * 0.5f),
            new Vector2(PW, PH), 128, 128, 22, panelBg, panelStroke, 2f, panelSlice).gameObject;
        panelRect = (RectTransform)panel.transform;
        ResetPanel();

        // 头部:徽标 + 标题 + 副标题 + 关闭
        var badge = RoundedImage(panel.transform, "Badge",
            new Vector2(0.5f, 0.5f), Place(18, 12, 44, 44), new Vector2(44f, 44f),
            44, 44, 12, accent, null, 0f, btnSlice);
        CreateText(badge.transform, "AI", new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(44f, 44f), 22, accentInk,
            TextAnchor.MiddleCenter, FontStyle.Bold);
        titleText = CreateText(panel.transform, title, new Vector2(0.5f, 0.5f),
            Place(72, 4, 380, 32), new Vector2(380f, 32f), 28,
            ink, TextAnchor.MiddleLeft, FontStyle.Bold);
        subTitleText = CreateText(panel.transform, LLMAvailability.Available ? "本地模型 · Qwen2.5-0.5B · 离线可用" : UnavailableText + " · 本地知识库",
            new Vector2(0.5f, 0.5f), Place(72, 38, 420, 24), new Vector2(420f, 24f), 19,
            muted, TextAnchor.MiddleLeft);

        var closeBtn = CreateButton(panel.transform, "×", new Vector2(0.5f, 0.5f),
            Place(PW - Edge - 44f, 10, 44, 44), new Vector2(44f, 44f), 26,
            k ? darkBtn : darkBtn * 0.8f, panelStroke * 0.5f, 12f, k ? (Color?)ink : null, btnSlice);
        closeBtn.onClick.AddListener(TogglePanel);

        // 回答区(圆角内嵌 + 滚动)
        var logBox = RoundedImage(panel.transform, "LogBg", new Vector2(0.5f, 0.5f),
            Place(Edge, 76, PW - Edge * 2f, 442), new Vector2(PW - Edge * 2f, 442f), 400, 240, 16,
            logBgCol, logStroke, 1.5f, panelSlice);
        var scroll = logBox.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.scrollSensitivity = 24f;
        var mask = logBox.gameObject.AddComponent<Mask>();
        mask.showMaskGraphic = false;

        var contentGo = new GameObject("Content");
        contentGo.transform.SetParent(logBox.transform, false);
        var cr = contentGo.AddComponent<RectTransform>();
        cr.anchorMin = new Vector2(0f, 1f);
        cr.anchorMax = new Vector2(1f, 1f);
        cr.pivot = new Vector2(0.5f, 1f);
        cr.sizeDelta = new Vector2(0f, 0f);
        var grid = contentGo.AddComponent<ContentSizeFitter>();
        grid.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var layout = contentGo.AddComponent<VerticalLayoutGroup>();
        layout.childAlignment = TextAnchor.UpperLeft;
        layout.padding = new RectOffset(18, 18, 14, 14);
        layout.spacing = 4f;
        layout.childForceExpandHeight = false;
        layout.childForceExpandWidth = true;
        scroll.content = cr;

        logText = CreateText(contentGo.transform, LLMAvailability.Available ? (chat != null && chat.IsReady ? "模型就绪，输入问题开始问答。" : "模型加载中…") : UnavailableText, new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(PW - 110f, 0f), 24,
            ink, TextAnchor.UpperLeft);
        logText.horizontalOverflow = HorizontalWrapMode.Wrap;
        logText.verticalOverflow = VerticalWrapMode.Overflow;

        // 输入行:输入框 + 清空 + 提问
        float rowTop = PH - Edge - 72f;
        var input = RoundedImage(panel.transform, "Input", new Vector2(0.5f, 0.5f),
            Place(Edge, rowTop, 492, 72), new Vector2(492f, 72f), 24, 24, 16,
            inputBg, inputStroke, 1.5f, panelSlice);
        inputField = input.gameObject.AddComponent<InputField>();
        inputField.targetGraphic = input;
        // 文本 rect 的左中线 = 输入框左侧留 18（pivot 在中心，所以位置要左移半个宽度）
        var valueText = CreateText(input.transform, "", new Vector2(0f, 0.5f),
            new Vector2(18f + 228f, 0f), new Vector2(456f, 52f), 26, k ? ink : Color.white, TextAnchor.MiddleLeft);
        hintText = CreateText(input.transform, placeholder, new Vector2(0f, 0.5f),
            new Vector2(18f + 228f, 0f), new Vector2(456f, 52f), 26,
            k ? new Color(0.62f, 0.72f, 0.82f, 0.6f) : new Color(1f, 1f, 1f, 0.42f), TextAnchor.MiddleLeft);
        inputField.textComponent = valueText;
        inputField.placeholder = hintText;

        var clearBtn = CreateButton(panel.transform, "清空", new Vector2(0.5f, 0.5f),
            Place(518, rowTop, 86, 72), new Vector2(86f, 72f), 22,
            darkBtn, k ? (Color?)null : panelStroke * 0.5f, 14f, k ? (Color?)ink : null, btnSlice);
        clearBtn.onClick.AddListener(OnClearClicked);

        sendBtn = CreateButton(panel.transform, "提问", new Vector2(0.5f, 0.5f),
            Place(612, rowTop, 130, 72), new Vector2(130f, 72f), 26, accent, k ? (Color?)null : accent * 0.6f, 16f, null, btnSlice);
        sendBtn.onClick.AddListener(OnSendClicked);

        inputField.onSubmit.AddListener(_ => OnSendClicked());
        if (!LLMAvailability.Available)
        {
            // 不可用：不启动模型，保留输入框走本地知识库检索的脚本问答
            hintText.text = "输入问题（本地知识库）";
            if (logText != null) logText.text = OfflineWelcome(LLMAvailability.Reason);
        }
        WarmupSilently();
    }

    static string OfflineWelcome(string why)
    {
        string detail = string.IsNullOrEmpty(why) ? "" : "：" + why;
        return $"不可以用AI{detail}\n已切换为本地知识库问答，可继续输入问题查询。";
    }

    /// <summary>加载/推理失败或超时后，自动把助手切到本地知识库脚本问答并提示中文原因。</summary>
    void SwitchToOfflineMode(string why)
    {
        toggleText = UnavailableText;
        if (toggleLabel != null)
        {
            toggleLabel.text = toggleText;
            toggleLabel.resizeTextForBestFit = true;
            toggleLabel.resizeTextMinSize = ClimbPole.UIScale.Text(14);
            toggleLabel.resizeTextMaxSize = Mathf.Max(toggleLabel.fontSize, 20);
        }
        if (subTitleText != null) subTitleText.text = UnavailableText + " · 本地知识库";
        if (hintText != null) hintText.text = "输入问题（本地知识库）";
        if (logText != null) logText.text = OfflineWelcome(why);
    }

    void WarmupSilently()
    {
        if (!LLMAvailability.Available || chat == null)
        {
            SwitchToOfflineMode(LLMAvailability.Reason);
            return;
        }
        _ = chat.WaitReady(180f).ContinueWith(t =>
        {
            EnqueueMain(() =>
            {
                if (t.Result)
                {
                    if (logText != null) logText.text = "模型就绪，输入问题开始问答。";
                }
                else
                {
                    SwitchToOfflineMode(LLMAvailability.Reason);
                }
            });
        });
    }

    /// <summary>外部场景控制入口显隐（如标志游戏在装配/天降模式隐藏，避免遮挡操作区）。</summary>
    public void SetAssistantVisible(bool visible)
    {
        assistantVisible = visible;
        if (toggleBtn != null) toggleBtn.gameObject.SetActive(visible && !panelOpen);
        if (!visible) ResetPanel();
    }

    /// <summary>场景对应的专用知识库路径（不含扩展名）；找不到时退回通用安全知识库。</summary>
    public static string KnowledgeBaseForScene(string sceneName)
    {
        switch (sceneName)
        {
            case "sence":       return "AI/scene1_knowledge";    // 登杆实训（室内准备 / 室外作业）
            case "Scene2":      return "AI/scene2_knowledge";    // 六个电工仪表实训项目
            case "Scene3":      return "AI/sign_knowledge";      // 安全标志大挑战
            case "sence6":      return "AI/sence6_knowledge";    // 低压 / 高压触电急救
            case "sence6_1":    return "AI/sence6_1_knowledge";  // 灭火器实操
            case "BandageDemo": return "AI/bandage_knowledge";   // 绷带包扎
            case "ClimbPole2":  return "AI/climb_knowledge";     // 登杆作业
            case "PowerBox":    return "AI/powerbox_knowledge";  // 配电箱断路器安装
            case "K3103":       return "AI/k3103_knowledge";     // K31-03 电动机连续运转（带点动）
            case "K3104":       return "AI/k3104_knowledge";     // K31-04 仪表互感器运行控制电路
            case "K3105":       return "AI/k3105_knowledge";     // K31-05 三相异步电动机正反转运行控制电路
            case "K3201Maintenance": return "AI/k3201_knowledge"; // K32-01 低压配电柜运行维护
            case "K3301":       return "AI/k3301_knowledge";     // K33-01 施工现场临时用电搭设
            case "K3101":       return "AI/k3101_knowledge";     // K31-01 高压出线柜电缆室照明线路故障排除
            case "K3102":       return "AI/k3102_knowledge";     // K31-02 1#变压器低压绕组对地绝缘测试
            case "K3106":       return "AI/k3106_knowledge";     // K31-06 10kV 高压开关柜送电倒闸操作
            case "K3202":       return "AI/k3202_knowledge";     // K32-02 10kV 柱上 2# 变压器跌落式熔断器故障处理
            case "K3203":       return "AI/k3203_knowledge";     // K32-03 10kV 柱上 2# 变压器倒闸操作
            case "Sence4":      return "AI/sence4_knowledge";    // 现场隐患排查（低压 11 条）
            case "HighVoltageHazard": return "AI/highvoltagehazard_knowledge"; // 高压现场隐患排查（6 条）
            case "SinglePhaseWiring": return "AI/singlephase_knowledge"; // 单相照明接线（26 根导线）
            default:            return "";
        }
    }

    /// <summary>
    /// 关卡配置：知识库 + 入口按钮位置。
    /// 新关卡创建助手时在 Awake 前调用；已有常驻助手则在切关后经 SetSceneProfile 调用。
    /// </summary>
    public void ApplySceneProfile(string sceneName)
    {
        toggleText = "AI助手";
        drawerMode = false;
        k3201Style = false;
        bandageStyle = false;
        profileTitle = "安全培训 AI 助手";
        knowledgeBase = KnowledgeBaseForScene(sceneName);
        switch (sceneName)
        {
            case "sence": // 登杆实训：底栏托盘和右上角爬杆按钮都要避开，入口放右侧中部
                SetToggle(new Vector2(1f, 0.5f), new Vector2(-120f, 40f), new Vector2(190f, 56f));
                break;
            case "sence6": // 低压/高压触电急救
                SetToggle(new Vector2(1f, 0f), new Vector2(-118f, 48f), new Vector2(200f, 60f));
                break;
            case "sence6_1": // 灭火器实操
                SetToggle(new Vector2(1f, 1f), new Vector2(-120f, -246f), new Vector2(180f, 54f));
                break;
            case "BandageDemo": // 绷带包扎：沿用本关墨蓝方块 + 薄荷绿字风格；顶栏右侧是「重新挑战 / 选关 / 退出选关」，入口放右侧中部避让
                profileTitle = "绷带包扎 AI 助手";
                bandageStyle = true;
                SetToggle(new Vector2(1f, 0.5f), new Vector2(-112f, 0f), new Vector2(150f, 48f));
                break;
            case "ClimbPole2": // 登杆作业
                SetToggle(new Vector2(1f, 0f), new Vector2(-118f, 48f), new Vector2(200f, 60f));
                break;
            case "PowerBox": // 配电箱安装：右侧空白栏中部，面板从右侧滑出成抽屉
                drawerMode = true;
                SetToggle(new Vector2(1f, 0.5f), new Vector2(-126f, 0f), new Vector2(136f, 48f));
                break;
            case "K3103": // 电动机连续运转（带点动）：右下角空白处（上方是接线面板，避让），面板从右侧滑出成抽屉
                drawerMode = true;
                SetToggle(new Vector2(1f, 0f), new Vector2(-118f, 48f), new Vector2(200f, 60f));
                break;
            case "K3104": // K31-04 仪表互感器：布局同 K3103，入口放右下角，面板从右侧滑出成抽屉
                drawerMode = true;
                SetToggle(new Vector2(1f, 0f), new Vector2(-118f, 48f), new Vector2(200f, 60f));
                break;
            case "K3105": // K31-05 正反转：布局同 K3103/K3104，入口放右下角，面板从右侧滑出成抽屉
                drawerMode = true;
                SetToggle(new Vector2(1f, 0f), new Vector2(-118f, 48f), new Vector2(200f, 60f));
                break;
            case "K3201Maintenance": // K32-01 低压配电柜运行维护：套用 K3201 界面风格，入口放在面板下方窄条（避让 1000 以下的底边），面板从右侧滑出成抽屉
                profileTitle = "配电柜运维 AI 助手";
                k3201Style = true;
                drawerMode = true;
                SetToggle(new Vector2(1f, 0f), new Vector2(-118f, 30f), new Vector2(200f, 52f));
                break;
            case "K3301": // K33-01 施工现场临时用电搭设：右下角悬浮位（底部工具栏下沿 998，按钮在其下方），面板从右侧滑出成抽屉
                profileTitle = "临时用电 AI 助手";
                k3201Style = true;
                drawerMode = true;
                SetToggle(new Vector2(1f, 0f), new Vector2(-112f, 30f), new Vector2(176f, 50f));
                break;
            case "K3101": // K31-01 高压出线柜电缆室照明线路故障排除：右下角悬浮位，与 K33-01 同风格抽屉
                profileTitle = "高压倒闸 AI 助手";
                k3201Style = true;
                drawerMode = true;
                SetToggle(new Vector2(1f, 0f), new Vector2(-112f, 30f), new Vector2(176f, 50f));
                break;
            case "K3102": // K31-02 1#变压器低压绕组对地绝缘测试：同 K31-01 右下角悬浮位
                profileTitle = "高压绝缘 AI 助手";
                k3201Style = true;
                drawerMode = true;
                SetToggle(new Vector2(1f, 0f), new Vector2(-112f, 30f), new Vector2(176f, 50f));
                break;
            case "K3106": // K31-06 10kV 高压开关柜送电倒闸操作：同 K31-01/K31-02 右下角悬浮位
                profileTitle = "高压倒闸 AI 助手";
                k3201Style = true;
                drawerMode = true;
                SetToggle(new Vector2(1f, 0f), new Vector2(-112f, 30f), new Vector2(176f, 50f));
                break;
            case "K3202": // K32-02 跌落式熔断器故障处理：同 K3203 右下角悬浮位
            case "K3203": // K32-03 10kV 柱上 2# 变压器倒闸操作：同 K3106 右下角悬浮位
                profileTitle = "柱上变压器 AI 助手";
                k3201Style = true;
                drawerMode = true;
                SetToggle(new Vector2(1f, 0f), new Vector2(-112f, 30f), new Vector2(176f, 50f));
                break;
            case "Sence4": // 现场隐患排查：右下角「隐患判分」按钮上方，面板从右侧滑出成抽屉
                profileTitle = "隐患排查 AI 助手";
                k3201Style = true;
                drawerMode = true;
                SetToggle(new Vector2(1f, 0f), new Vector2(-118f, 118f), new Vector2(200f, 56f));
                break;
            case "HighVoltageHazard": // 高压现场隐患排查：同上，避让右下角「隐患判分」按钮
                profileTitle = "高压隐患 AI 助手";
                k3201Style = true;
                drawerMode = true;
                SetToggle(new Vector2(1f, 0f), new Vector2(-118f, 118f), new Vector2(200f, 56f));
                break;
            case "SinglePhaseWiring": // 单相照明接线：右下角空白处（左下是返回选关），面板从右侧滑出成抽屉
                profileTitle = "单相接线 AI 助手";
                k3201Style = true;
                drawerMode = true;
                SetToggle(new Vector2(1f, 0f), new Vector2(-112f, 30f), new Vector2(176f, 50f));
                break;
            case "Scene2": // 旧关卡：沿用场景里原来的「安全问答」按钮位置
                toggleText = "安全问答";
                SetToggle(new Vector2(1f, 0f), new Vector2(-118f, 48f), new Vector2(200f, 60f));
                break;
            case "Scene3": // 旧关卡：底部居中
                toggleText = "安全问答";
                SetToggle(new Vector2(0.5f, 0f), new Vector2(0f, 120f), new Vector2(170f, 52f));
                break;
            default:
                SetToggle(new Vector2(1f, 0f), new Vector2(-118f, 48f), new Vector2(200f, 60f));
                break;
        }
        if (!LLMAvailability.Available) toggleText = UnavailableText;
    }

    void SetToggle(Vector2 anchor, Vector2 offset, Vector2 size)
    {
        toggleAnchor = anchor;
        toggleOffset = offset;
        toggleSize = size;
    }

    /// <summary>切关后由常驻助手调用：切换知识库、移动入口按钮、清空上一关对话。</summary>
    public void SetSceneProfile(string sceneName)
    {
        ApplySceneProfile(sceneName);
        if (uiBuiltWithK3201 != k3201Style || uiBuiltWithBandage != bandageStyle)
        {
            // 风格主题变了（进出 K3201）：整块界面按新主题重建，位置/文案/字体都取当前 profile
            RebuildUI();
            if (chat != null && chat.IsReady) _ = chat.ClearHistory();
            SetAssistantVisible(true);
            return;
        }
        if (toggleLabel != null) toggleLabel.text = toggleText;
        if (titleText != null) titleText.text = profileTitle;
        if (toggleBtn != null)
        {
            var rt = (RectTransform)toggleBtn.transform;
            rt.anchorMin = rt.anchorMax = toggleAnchor;
            rt.anchoredPosition = toggleOffset;
            rt.sizeDelta = toggleSize;

            var bg = toggleBtn.transform.Find("Bg") as RectTransform;
            if (bg != null) bg.sizeDelta = toggleSize;
            if (toggleLabel != null) toggleLabel.rectTransform.sizeDelta = toggleSize;
        }
        ResetPanel();
        if (chat != null && chat.IsReady) _ = chat.ClearHistory();
        SetAssistantVisible(true);
    }

    /// <summary>主题切换（默认风格 ↔ K3201 风格）时销毁旧界面并按当前主题重建。</summary>
    void RebuildUI()
    {
        if (qaCanvas != null)
        {
            qaCanvas.SetActive(false);
            Destroy(qaCanvas);
            qaCanvas = null;
        }
        panel = null;
        panelRect = null;
        toggleBtn = null;
        toggleLabel = null;
        titleText = null;
        subTitleText = null;
        hintText = null;
        logText = null;
        inputField = null;
        sendBtn = null;
        panelOpen = false;
        drawerT = 0f;
        BuildUI();
    }

    /// <summary>关闭并把面板放回起始位置（抽屉模式会移到屏幕右侧外）。</summary>
    void ResetPanel()
    {
        panelOpen = false;
        drawerT = 0f;
        if (drawerMode)
        {
            panelShownPos = new Vector2(-PW * 0.5f, Edge + PH * 0.5f);
            panelHiddenPos = new Vector2(PW * 0.5f + 24f, Edge + PH * 0.5f);
        }
        else
        {
            panelShownPos = new Vector2(-(Edge + PW * 0.5f), Edge + PH * 0.5f);
            panelHiddenPos = panelShownPos;
        }
        if (panelRect != null) panelRect.anchoredPosition = panelHiddenPos;
        if (panel != null) panel.SetActive(false);
        if (toggleBtn != null) toggleBtn.gameObject.SetActive(assistantVisible);
    }

    void UpdateDrawer()
    {
        if (!drawerMode || panel == null || panelRect == null) return;
        float target = panelOpen ? 1f : 0f;
        if (Mathf.Approximately(drawerT, target)) return;
        drawerT = Mathf.MoveTowards(drawerT, target,
            Mathf.Max(0.01f, drawerSpeed) * Time.unscaledDeltaTime);
        panelRect.anchoredPosition = Vector2.LerpUnclamped(panelHiddenPos, panelShownPos, drawerT);
        if (!panelOpen && drawerT <= 0f && panel.activeSelf) panel.SetActive(false);
    }

    void TogglePanel()
    {
        if (panel == null) return;
        if (drawerMode)
        {
            panelOpen = !panelOpen;
            if (panelOpen) panel.SetActive(true);
            if (toggleBtn != null) toggleBtn.gameObject.SetActive(assistantVisible && !panelOpen);
            return;
        }
        panel.SetActive(!panel.activeSelf);
    }

    async void OnSendClicked()
    {
        if (generating || inputField == null) return;
        string q = inputField.text;
        if (string.IsNullOrWhiteSpace(q)) return;
        inputField.text = "";
        if (!LLMAvailability.Available || chat == null)
        {
            // 设备不可用/模型未就绪：降级为本地知识库脚本问答
            AnswerFromKnowledgeBase(q);
            return;
        }
        generating = true;
        if (sendBtn != null) sendBtn.interactable = false;
        AppendLine($"<color={AskColorHex}><b>问：</b></color>{Esc(q)}");

        try
        {
            // 知识库检索增强:命中条目作为参考资料喂给本地模型,
            // 0.5B 小模型自身不懂考核场景内容,回答必须以知识库为依据
            string reference = SafetyKnowledgeBase.SearchAsReference(q, 2, knowledgeBase);
            string basis = SafetyKnowledgeBase.SearchBasisTitles(q, 2, knowledgeBase);

            // 零命中说明超出培训范围(含提示词攻击),不启动推理:既避免"抱歉"复读,也省掉几秒等待
            if (string.IsNullOrEmpty(reference))
            {
                string reply = LooksLikeMetaQuestion(q) ? OutOfScopeReply : NoKnowledgeReply;
                AppendLine($"<color={AnswerColorHex}><b>答：</b></color>{Esc(reply)}");
                return;
            }

            AppendLine($"<color={BasisColorHex}><i>依据知识库：{Esc(basis)}</i></color>");
            // 分层提示词：身份人设在常驻 systemPrompt 中；这里只注入动态参考资料与玩家问题
            string prompt = $"参考资料：\n{reference}\n\n问题：{q}\n请结合参考资料用 Frank 的口吻简短回答，两三句话以内。";

            Append($"<color={AnswerColorHex}><b>答：</b></color>");
            var buffer = new System.Text.StringBuilder();
            bool tripped = false;
            bool leaked = false;
            int historyBefore = chat.HistoryCount;
            string answerBase = null;   // 流式回答开始前回答区已有的内容
            string answer = await chat.Ask(prompt, token =>
            {
                if (tripped || leaked || string.IsNullOrEmpty(token)) return;
                // LLM for Unity 3.x 的流式回调每次给的是「到目前为止的完整回答」，不是新增的几个字
                // （2.x 旧版给的才是增量）。新文本以已有内容开头就按完整回答处理，两个版本都不会重复叠加。
                string soFar = buffer.ToString();
                if (token.Length >= soFar.Length && token.StartsWith(soFar, StringComparison.Ordinal)) buffer.Clear();
                buffer.Append(token);
                // 出口护栏：流式过程中一旦漏出身份禁忌词，立即中断并整段替换为 Frank 风格兜底回复
                if (LooksLikeIdentityLeak(buffer.ToString()))
                {
                    leaked = true;
                    chat.Cancel();
                    EnqueueMain(() =>
                    {
                        if (logText == null) return;
                        if (answerBase == null) answerBase = logText.text;
                        logText.text = answerBase + Esc(FrankPersonaReply);
                        ScrollToBottom();
                    });
                    return;
                }
                // 回答区整体替换而不是追加：追加会显示成「因为因为接触接触不良…」并误触发复读熔断。
                // 与 Append 走同一个主线程队列，保证「答：」先写入、这里再接在后面。
                EnqueueMain(() =>
                {
                    if (logText == null) return;
                    if (answerBase == null) answerBase = logText.text;
                    logText.text = answerBase + Esc(buffer.ToString());
                    ScrollToBottom();
                });
                if (!IsRepeating(buffer.ToString())) return;
                // 复读熔断:中断生成并提示,防止把整段循环输出刷进回答区
                tripped = true;
                chat.Cancel();
                Append($"\n<color={BasisColorHex}><i>{Esc(LoopGuardReply)}</i></color>");
            });

            if (tripped || leaked) chat.TrimHistory(historyBefore);      // 丢弃被中断的异常回答,避免污染后续上下文
            else if (!string.IsNullOrEmpty(answer) && LooksLikeIdentityLeak(answer))
            {
                // 完整回答才出现禁忌词的兜底拦截
                chat.TrimHistory(historyBefore);
                EnqueueMain(() =>
                {
                    if (logText == null) return;
                    if (answerBase == null) answerBase = logText.text;
                    logText.text = answerBase + Esc(FrankPersonaReply);
                    ScrollToBottom();
                });
            }
            else if (string.IsNullOrEmpty(answer)) AppendLine("\n(回答失败或被中断)");
            AppendLine("");
        }
        finally
        {
            generating = false;
            if (sendBtn != null) sendBtn.interactable = true;
        }
    }

    /// <summary>脚本降级问答：直接展示本地知识库检索命中的条目，不依赖大模型。</summary>
    void AnswerFromKnowledgeBase(string q)
    {
        AppendLine($"<color={AskColorHex}><b>问：</b></color>{Esc(q)}");
        var hits = SafetyKnowledgeBase.Search(q, 2, knowledgeBase);
        if (hits.Count == 0)
        {
            string reply = LooksLikeMetaQuestion(q) ? OutOfScopeReply : NoKnowledgeReply;
            AppendLine($"<color={AnswerColorHex}><b>答：</b></color>{Esc(reply)}");
            return;
        }
        var titles = new System.Text.StringBuilder();
        for (int i = 0; i < hits.Count; i++)
        {
            if (i > 0) titles.Append("、");
            titles.Append(hits[i].entry.title);
        }
        AppendLine($"<color={BasisColorHex}><i>依据知识库：{Esc(titles.ToString())}</i></color>");
        AppendLine($"<color={AnswerColorHex}><b>答：</b></color>{Esc(hits[0].entry.content)}");
        AppendLine("");
    }

    async void OnClearClicked()
    {
        if (!LLMAvailability.Available || chat == null)
        {
            if (logText != null) logText.text = OfflineWelcome(LLMAvailability.Reason);
            return;
        }
        await chat.ClearHistory();
        if (logText != null) logText.text = "对话已清空。\n";
    }

    static bool LooksLikeMetaQuestion(string q)
    {
        string lower = q.ToLowerInvariant();
        foreach (var m in MetaMarkers)
            if (lower.Contains(m)) return true;
        return false;
    }

    /// <summary>出口护栏：检查模型回答是否漏出通用助手/云厂商/模型身份禁忌词。</summary>
    internal static bool LooksLikeIdentityLeak(string text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        string lower = text.ToLowerInvariant();
        foreach (var m in IdentityLeakMarkers)
            if (lower.Contains(m.ToLowerInvariant())) return true;
        return false;
    }

    /// <summary>复读检测:同一 8 字片段出现 3 次,或"抱歉"堆叠 4 次,即判为循环输出。</summary>
    internal static bool IsRepeating(string text)
    {
        if (string.IsNullOrEmpty(text) || text.Length < 24) return false;

        int sorry = 0;
        for (int i = text.IndexOf("抱歉", StringComparison.Ordinal); i >= 0;
             i = text.IndexOf("抱歉", i + 1, StringComparison.Ordinal))
        {
            if (++sorry >= 4) return true;
        }

        const int frag = 8;
        string tail = text.Substring(text.Length - frag);
        int hits = 0;
        int idx = 0;
        while ((idx = text.IndexOf(tail, idx, StringComparison.Ordinal)) >= 0)
        {
            if (++hits >= 3) return true;
            idx += frag;
        }
        return false;
    }

    static string Esc(string s) => string.IsNullOrEmpty(s) ? s : s.Replace("<", "＜").Replace(">", "＞");

    void Append(string s)
    {
        EnqueueMain(() =>
        {
            if (logText == null) return;
            logText.text += s;
            ScrollToBottom();
        });
    }

    void AppendLine(string s) => Append(s + "\n");

    void ScrollToBottom()
    {
        Canvas.ForceUpdateCanvases();
        var scroll = logText.GetComponentInParent<ScrollRect>();
        if (scroll != null) scroll.verticalNormalizedPosition = 0f;
    }

    // ---------------------------------------------------------- UI 工具
    static void SetStretch(RectTransform rt, Vector2 anchor, Vector2 anchoredPos, Vector2 size)
    {
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;
    }

    // 面板内部布局:以左上角为原点放置(left, top, w, h),返回相对面板中心的位置
    static Vector2 Place(float left, float top, float w, float h)
        => new Vector2(left + w * 0.5f - PW * 0.5f, PH * 0.5f - (top + h * 0.5f));

    static Sprite RoundedSprite(int texW, int texH, float radius, Color fill,
        Color? stroke = null, float strokeW = 0f)
        => SpriteFactory.Rounded(texW, texH, radius, fill, stroke, strokeW,
            new Vector2(0.5f, 0.5f), new Vector4(radius, radius, radius, radius));

    // slice 非空时用 K3201 的九宫格贴图（ui_panel / ui_btn），颜色直接给贴图染色
    Image RoundedImage(Transform parent, string name, Vector2 anchor,
        Vector2 anchoredPos, Vector2 size, int texW, int texH, float radius, Color fill,
        Color? stroke = null, float strokeW = 0f, Sprite slice = null)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        SetStretch(rt, anchor, anchoredPos, size);
        var img = go.AddComponent<Image>();
        if (slice != null)
        {
            img.sprite = slice;
            img.color = fill;
        }
        else
        {
            img.sprite = RoundedSprite(texW, texH, radius, fill, stroke, strokeW);
        }
        img.type = Image.Type.Sliced;
        return img;
    }

    static Font UiFont
    {
        get
        {
            Font f = null;
            try { f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { }
            if (f == null) { try { f = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch { } }
            return f;
        }
    }

    // K3201 关卡界面用的是 ClimbPoleFont，助手在 K3201 里也用同一套字体
    Font ThemeFont()
    {
        if (bandageStyle) return BandageFont();
        if (!k3201Style) return UiFont;
        if (k3201Font == null)
        {
            Font f = Resources.Load<Font>("ClimbPoleFont");
            if (f == null) f = Resources.Load<Font>("ClimbPole/Font");
            if (f == null) f = Resources.Load<Font>("Scene4ChineseFont");
            k3201Font = f != null ? f : UiFont;
        }
        return k3201Font;
    }

    // 绷带包扎关卡（VerletBandage.ResolveFont）用系统中文动态字体，助手跟着用同一套
    Font BandageFont()
    {
        if (bandageFont != null) return bandageFont;
        try
        {
            Font f = Font.CreateDynamicFontFromOSFont(new[]
            {
                "Microsoft YaHei UI", "Microsoft YaHei", "Noto Sans CJK SC", "Noto Sans SC",
                "Source Han Sans CN", "Droid Sans Fallback", "Arial"
            }, 32);
            if (f != null) { bandageFont = f; return bandageFont; }
        }
        catch { }
        bandageFont = UiFont;
        return bandageFont;
    }

    int ThemeFontSize(int size)
    {
        // K3201 的画布参考分辨率是 1920×1080，本助手是 1536×864（1.25 倍），
        // 要得到和 K3201 界面同样的字号观感，这里按 0.8 倍换算；
        // 绷带关卡的界面字号按屏幕像素算，换算到 1536×864 参考分辨率后约等于原值，不再乘 TextFactor
        if (bandageStyle) return Mathf.Max(1, size);
        return k3201Style ? Mathf.Max(1, Mathf.RoundToInt(size * 0.8f)) : ClimbPole.UIScale.Text(size);
    }

    // 加载 K3201 的九宫格贴图并切成 9-slice Sprite（与 K3201MaintenanceLevel.Ui.LoadSliceSprite 一致）
    static Sprite K3201Slice(string key, float border, ref Sprite cache)
    {
        if (cache != null) return cache;
        Sprite raw = Resources.Load<Sprite>("K3201/" + key);
        if (raw == null)
        {
            var tex = Resources.Load<Texture2D>("K3201/" + key);
            if (tex != null) raw = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        }
        if (raw == null) return null;
        cache = Sprite.Create(raw.texture, raw.rect, new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
            new Vector4(border, border, border, border));
        return cache;
    }

    Text CreateText(Transform parent, string content, Vector2 anchor,
        Vector2 anchoredPos, Vector2 size, int fontSize, Color color, TextAnchor align,
        FontStyle style = FontStyle.Normal)
    {
        var go = new GameObject("Text", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        SetStretch(rt, anchor, anchoredPos, size);
        var t = go.AddComponent<Text>();
        t.font = ThemeFont();
        t.fontSize = ThemeFontSize(fontSize);
        t.fontStyle = style;
        t.color = color;
        t.alignment = align;
        t.text = content;
        t.supportRichText = true;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }

    Button CreateButton(Transform parent, string label, Vector2 anchor,
        Vector2 anchoredPos, Vector2 size, int fontSize, Color fill,
        Color? stroke = null, float radius = 18f, Color? textColor = null, Sprite slice = null)
    {
        // 根节点必须自带 RectTransform，否则 Canvas 会按默认中心锚点摆放，
        // 按钮会跑到屏幕正中间挡住画面（之前的 bug）
        var go = new GameObject("Btn_" + label, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        SetStretch(rt, anchor, anchoredPos, size);
        var img = RoundedImage(go.transform, "Bg", new Vector2(0.5f, 0.5f), Vector2.zero, size,
            Mathf.Max(2, (int)size.x), Mathf.Max(2, (int)size.y), radius, fill, stroke, 1.5f, slice);
        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        var txt = CreateText(go.transform, label, new Vector2(0.5f, 0.5f), Vector2.zero, size,
            fontSize, textColor ?? Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
        return btn;
    }
}
