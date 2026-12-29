using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 隐患排查 AI 判分：把考生写下的隐患与标准答案比对（低压 11 条 / 高压 6 条）。
/// 优先用本地大模型（Qwen2.5-0.5B）做语义判分；模型未就绪或输出不可解析时，
/// 自动退回关键词要点比对，保证离线也能出分。
/// </summary>
public class HazardGraderRig : MonoBehaviour
{
    public enum HazardPreset { LowVoltage = 0, HighVoltage = 1 }

    [SerializeField] private HazardPreset preset = HazardPreset.LowVoltage;

    [Header("模型")]
    [SerializeField] private int maxReplyTokens = 64;

    [Header("入口按钮")]
    [SerializeField] private Vector2 toggleAnchor = new Vector2(1f, 0f);
    [SerializeField] private Vector2 toggleOffset = new Vector2(-118f, 48f);
    [SerializeField] private Vector2 toggleSize = new Vector2(200f, 60f);
    [SerializeField] private string toggleText = "隐患判分";

    // ------------------------------------------------------------ 标准答案（低压）
    static readonly string[] LowAnswers =
    {
        "在金属平台上使用二类电动工具",
        "未配备漏电保护器",
        "移动电动工具导线绝缘破损",
        "插板电源线未使用橡皮护套软电缆",
        "作业人员未佩戴安全帽",
        "登杆作业人员未按规范携带器材",
        "灯杆作业区域未设置封闭护栏",
        "箱体或箱门接地松脱",
        "电缆未从箱体底部出线孔出线",
        "严禁使用同一开关直接控制两台及以上用电设备",
        "箱体内有杂物",
    };

    // 每条答案的关键词组（| 分隔同义写法）。
    // MustMatch 中的组必须全部命中，用来区分“出现部件词”与“明确写出违规状态”；
    // Exclude 命中则整段不算（用于排除“接地牢固/无杂物”等合规表述）。
    // 没有 MustMatch 的条目沿用“命中 ≥2 组且覆盖率 ≥60%”的旧规则。
    sealed class HazardRule
    {
        public readonly string[] Groups;
        public readonly int[] MustMatch;
        public readonly string[] Exclude;

        public HazardRule(string[] groups, int[] mustMatch, string[] exclude = null)
        {
            Groups = groups;
            MustMatch = mustMatch ?? new int[0];
            Exclude = exclude ?? new string[0];
        }

        public bool IsHit(string segment)
        {
            if (segment.Length == 0) return false;
            foreach (string ex in Exclude)
                if (ContainsAny(segment, ex)) return false;

            int matched = 0;
            foreach (string g in Groups)
                if (ContainsAny(segment, g)) matched++;

            if (MustMatch.Length == 0)
            {
                float coverage = (float)matched / Mathf.Max(1, Groups.Length);
                return matched >= 2 && coverage >= 0.6f;
            }

            foreach (int idx in MustMatch)
                if (idx < 0 || idx >= Groups.Length || !ContainsAny(segment, Groups[idx])) return false;
            if (IsUncertain(segment)) return false;
            return matched >= Mathf.Min(2, Groups.Length);
        }
    }

    static readonly HazardRule[] LowRules =
    {
        new HazardRule(new[] { "金属平台", "二类|Ⅱ类|ii类|2类", "电动工具" }, new[] { 1 }),
        new HazardRule(new[] { "漏电保护器|漏保|漏电开关|漏电断路器|漏电保护", "未配备|没配备|没有配备|未装|没装|未安装|没有安装|未设|没有|没|未|无|缺|失效|失灵|损坏|不动作|拒动" }, new[] { 1 }),
        new HazardRule(new[] { "电动工具|电钻|角磨机|手电钻|切割机|打磨机", "导线|电线|电源线|电缆|线缆|外皮|铜线|线芯|绝缘层|护套线", "破损|破皮|破裂|磨破|磨烂|磨坏|破口|裂口|开裂|露出铜线|铜线露出|铜线露|露铜|露线|裸露|绝缘损坏|绝缘破损|绝缘失效|绝缘坏|老化|破了" }, new[] { 2 }),
        new HazardRule(new[] { "插板|插座|插线板|接线板|排插", "电源线|电线|电缆|线缆|导线", "橡皮|橡胶|橡套", "护套|软电缆|软线", "未使用|未用|没用|没有使用|没有用|未采用|没采用|不是|非|未穿|没穿|无" }, new[] { 4 }),
        new HazardRule(new[] { "安全帽|安全头盔", "未佩戴|未戴|没戴|没有戴|不戴|脱|摘|没|未|不" }, new[] { 1 }),
        new HazardRule(new[] { "登杆|登高|上杆|爬杆", "器材|工具|材料|绳索|安全带|脚扣", "未按规范|未按|未携带|未带|没带|不带|缺少|未配|没配|没有|未|没|违规|不规范|不全|不齐" }, new[] { 2 }),
        new HazardRule(new[] { "灯杆|灯柱|电杆", "护栏|围栏|围挡|封闭|隔离|警戒", "未设置|未设|没有设置|没设|未围|没围|未|没|没有|缺" }, new[] { 2 }),
        new HazardRule(new[] { "箱体|箱门|配电箱|箱壳|电箱|柜体", "接地", "松脱|松动|松|脱落|断开|断裂|脱|断|未接地|没接地|未接|没接|不牢|不牢靠|不良|失效|缺失" }, new[] { 1, 2 }),
        new HazardRule(new[] { "电缆|导线|电线|线缆", "出线孔|穿线孔|出线口|出线", "底部|箱底|下方", "未从|没从|没有从|不从|未由|没有由|未经过|不经过|没经过|未走|没走|未穿|没穿|未出|没出|侧面|侧壁|顶部|箱顶" }, new[] { 3 }),
        new HazardRule(new[] { "同一开关|一个开关|同一断路器|同一回路", "两台|两个|多台|多个", "用电设备|设备|负载|电器" }, new int[0]),
        new HazardRule(new[] { "箱体|箱内|配电箱内|柜内", "杂物|工具|垃圾|材料|东西", "有杂物|杂物多|杂乱|堆放|堆积|存放|放着|丢弃|散落|乱|很多|过多|存在|遗留" }, new[] { 2 }, new[] { "没有杂物|无杂物|没有垃圾|无垃圾|整洁|干净|无任何杂物" }),
    };

    static readonly string[] UncertaintyPhrases =
    {
        "不知道", "不确定", "不清楚", "有没有", "是否", "不明", "不明确"
    };

    static bool IsUncertain(string segment)
    {
        foreach (string phrase in UncertaintyPhrases)
            if (segment.Contains(phrase)) return true;
        return false;
    }

    // ------------------------------------------------------------ 标准答案（高压）
    static readonly string[] HighAnswers =
    {
        "接地刀闸处于合闸状态下操作手车",
        "作业人员未正确穿工作服、戴安全帽",
        "操作无监护人员",
        "停（送）电顺序错误",
        "作业人员未正确穿绝缘手套、绝缘靴、护目镜",
        "未正确设置围栏",
    };

    static readonly HazardRule[] HighRules =
    {
        new HazardRule(new[] { "接地刀闸|接地开关|接地闸刀|接地闸|接地刀|地刀", "合闸|闭合|合上|处于合|在合|未分|没分|未拉开|未断|没断|带接地", "操作手车|手车操作|摇手车|摇进|摇出|推拉手车|移动手车|移开手车|手车|断路器手车" }, new[] { 0, 1, 2 }),
        new HazardRule(new[] { "工作服|劳保服|工装|工作衣|作业服|安全帽|安全头盔", "未|没|不|缺|不正确|不规范|未正确|未穿戴|未佩戴|未戴|未穿|不戴|不穿|脱" }, new[] { 1 }),
        new HazardRule(new[] { "监护|监护人|监护人员|看护|监视|单人操作|单人作业|一人操作|独自操作|无人监护|无监护", "无|没有|未设|未安排|未派|缺|缺少|无人|不在|未|单人|一人|独自" }, new[] { 1 }),
        new HazardRule(new[] { "停电|送电|停送电|停（送）电|停(送)电|停送", "错误|错|反了|颠倒|不对|有误|不当|违规|不正确|不符合|混乱|搞反|弄反|未按|没有按|不按|顺序错|顺序不对|步骤错" }, new[] { 1 }),
        new HazardRule(new[] { "绝缘手套|绝缘靴|绝缘鞋|绝缘胶靴|绝缘胶鞋|护目镜|防护眼镜|防护面罩|绝缘防护用品", "未|没|不|缺|不正确|不规范|未正确|未穿戴|未佩戴|未戴|未穿|不戴|不穿" }, new[] { 1 }),
        new HazardRule(new[] { "围栏|护栏|围挡|隔离栏|隔离围栏|遮栏|遮拦|警戒带|警戒线|封闭围栏|安全围栏", "未|没|不|缺|不正确|不规范|未正确|不到位|不全|不完整|未设|没有|缺少" }, new[] { 1 }),
    };

    string[] Answers => preset == HazardPreset.HighVoltage ? HighAnswers : LowAnswers;
    HazardRule[] Rules => preset == HazardPreset.HighVoltage ? HighRules : LowRules;
    string GraderTitle => preset == HazardPreset.HighVoltage ? "高压现场隐患排查 · 判分" : "作业现场隐患排查 · 判分";

    const string GraderSystemPrompt =
        "你是电工安全考核阅卷员。每条输出一行：序号|考生原文中的证据片段。没有命中就只输出0。不解释，不重复。";

    // 配色
    static readonly Color AnswerColor = new Color(0.49f, 0.83f, 0.99f);
    const string AskColor = "#F5A623";
    const string AnswerHex = "#7DD3FC";

    const float PW = 780f;
    const float PH = 760f;
    const float Edge = 18f;

    LocalChat chat;
    Canvas canvas;
    GameObject panel;
    Button toggleBtn;
    Button gradeBtn;
    InputField inputField;
    Text statusText;
    Text resultText;
    bool generating;
    bool modelReady;

    void Awake()
    {
        HazardUI.EnsureEventSystem();
        FindChat();
        if (!LLMAvailability.Available) toggleText = "不可以用AI";
        BuildUI();
    }

    void Update()
    {
        if (chat == null) return;
        if (!modelReady && chat.IsReady)
        {
            modelReady = true;
            if (statusText != null)
                statusText.text = "本地模型已就绪（Qwen2.5-0.5B），可以判分。";
        }
    }

    // ------------------------------------------------------------ 模型
    void FindChat()
    {
        chat = FindAnyObjectByType<LocalChat>();
        if (!LLMAvailability.Available)
        {
            // 设备不可以用AI：不创建也不启动本地模型（场景里序列化的 LLM 一并停用）
            if (chat != null && chat.gameObject != gameObject) chat.gameObject.SetActive(false);
            chat = null;
            return;
        }
        if (chat == null)
        {
            // 兜底：场景没配模型时运行时创建（先禁用再启用，保证 Awake 顺序）
            var go = new GameObject("LocalLLM(Qwen2.5-0.5B)");
            go.SetActive(false);
            chat = go.AddComponent<LocalChat>();
            go.SetActive(true);
        }

        if (chat != null && chat.Character != null)
        {
            var c = chat.Character;
            c.systemPrompt = GraderSystemPrompt;
            c.temperature = 0.3f;       // 判分要稳定，不要发散
            c.repeatPenalty = 1.15f;
            c.repeatLastN = 96;
            c.frequencyPenalty = 0.2f;
            c.presencePenalty = 0.35f;
            if (maxReplyTokens > 0) c.numPredict = maxReplyTokens;
        }
    }

    // ------------------------------------------------------------ UI
    void BuildUI()
    {
        canvas = HazardUI.CreateCanvas("HazardGradeCanvas", transform, 30);

        // 常驻返回选关大厅（左上角）：不打开判分面板也能直接回大厅
        var backBtn = HazardUI.MakeButton(canvas.transform, "返回选关", new Vector2(0f, 1f),
            new Vector2(114f, -52f), new Vector2(180f, 56f), 20,
            new Color(0.16f, 0.44f, 0.30f, 0.95f), HazardUI.PanelStroke * 0.5f, 16f);
        backBtn.onClick.AddListener(LevelExit.ToLevelSelect);

        toggleBtn = HazardUI.MakeButton(canvas.transform, toggleText, toggleAnchor, toggleOffset,
            toggleSize, 26, new Color(0.06f, 0.11f, 0.18f, 0.92f), HazardUI.Accent, 16f, HazardUI.Accent);
        if (!LLMAvailability.Available)
        {
            var toggleLabel = toggleBtn.GetComponentInChildren<Text>();
            if (toggleLabel != null)
            {
                toggleLabel.resizeTextForBestFit = true;
                toggleLabel.resizeTextMinSize = ClimbPole.UIScale.Text(14);
                toggleLabel.resizeTextMaxSize = toggleLabel.fontSize;
            }
        }
        toggleBtn.onClick.AddListener(TogglePanel);

        panel = HazardUI.RoundedImage(canvas.transform, "GradePanel", new Vector2(1f, 0f),
            new Vector2(-(Edge + PW * 0.5f), Edge + PH * 0.5f), new Vector2(PW, PH), 22,
            HazardUI.PanelBg, HazardUI.PanelStroke, 2f).gameObject;
        panel.SetActive(false);

        // 头部
        var badge = HazardUI.RoundedImage(panel.transform, "Badge", new Vector2(0.5f, 0.5f),
            Place(18f, 12f, 44f, 44f), new Vector2(44f, 44f), 12f, HazardUI.Accent);
        HazardUI.Label(badge.transform, "AI", new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(44f, 44f), 22, new Color(0.12f, 0.08f, 0.02f), TextAnchor.MiddleCenter, FontStyle.Bold);
        HazardUI.Label(panel.transform, GraderTitle, new Vector2(0.5f, 0.5f),
            Place(72f, 4f, 440f, 32f), new Vector2(440f, 32f), 28, Color.white,
            TextAnchor.MiddleLeft, FontStyle.Bold);
        HazardUI.Label(panel.transform,
            LLMAvailability.Available ? "本地模型 Qwen2.5-0.5B · 离线阅卷" : "不可以用AI",
            new Vector2(0.5f, 0.5f), Place(72f, 40f, 460f, 24f), new Vector2(460f, 24f), 18,
            new Color(0.62f, 0.70f, 0.80f), TextAnchor.MiddleLeft);

        var close = HazardUI.MakeButton(panel.transform, "×", new Vector2(0.5f, 0.5f),
            Place(PW - Edge - 44f, 10f, 44f, 44f), new Vector2(44f, 44f), 26,
            HazardUI.DarkBtn * 0.8f, HazardUI.PanelStroke * 0.5f, 12f);
        close.onClick.AddListener(TogglePanel);

        var exitBtn = HazardUI.MakeButton(panel.transform, "返回选关", new Vector2(0.5f, 0.5f),
            Place(PW - Edge - 44f - 118f, 12f, 108f, 40f), new Vector2(108f, 40f), 18,
            HazardUI.DarkBtn, HazardUI.PanelStroke * 0.5f, 12f);
        exitBtn.onClick.AddListener(LevelExit.ToLevelSelect);

        statusText = HazardUI.Label(panel.transform,
            LLMAvailability.Available ? "本地模型加载中…（首次启动约需几秒）" : "不可以用AI",
            new Vector2(0.5f, 0.5f), Place(Edge, 76f, PW - Edge * 2f, 24f),
            new Vector2(PW - Edge * 2f, 24f), 18, new Color(0.62f, 0.70f, 0.80f),
            TextAnchor.MiddleLeft);

        // 输入区
        var inputBg = HazardUI.RoundedImage(panel.transform, "Input", new Vector2(0.5f, 0.5f),
            Place(Edge, 104f, PW - Edge * 2f, 140f), new Vector2(PW - Edge * 2f, 140f), 14f,
            HazardUI.InputBg, new Color(0.30f, 0.42f, 0.58f, 0.7f), 1.5f);
        inputField = inputBg.gameObject.AddComponent<InputField>();
        inputField.targetGraphic = inputBg;
        inputField.lineType = InputField.LineType.MultiLineNewline;
        inputField.characterLimit = 800;
        inputField.caretWidth = 2;
        var valueText = HazardUI.StretchedLabel(inputBg.transform, "", 22,
            Color.white, TextAnchor.UpperLeft);
        valueText.horizontalOverflow = HorizontalWrapMode.Wrap;
        valueText.verticalOverflow = VerticalWrapMode.Overflow;
        var hintText = HazardUI.StretchedLabel(inputBg.transform, "写下你找到的隐患，每条一行", 22,
            new Color(1f, 1f, 1f, 0.4f), TextAnchor.UpperLeft);
        inputField.textComponent = valueText;
        inputField.placeholder = hintText;

        int perItem = Mathf.RoundToInt(100f / Answers.Length);
        var hint = HazardUI.Label(panel.transform,
            "共 " + Answers.Length + " 条标准隐患 · 每条约 " + perItem + " 分",
            new Vector2(0.5f, 0.5f),
            Place(Edge, 256f, 400f, 50f), new Vector2(400f, 50f), 18,
            new Color(0.55f, 0.64f, 0.75f), TextAnchor.MiddleLeft);

        var clearBtn = HazardUI.MakeButton(panel.transform, "清空", new Vector2(0.5f, 0.5f),
            Place(470f, 254f, 110f, 56f), new Vector2(110f, 56f), 22,
            HazardUI.DarkBtn, HazardUI.PanelStroke * 0.5f, 14f);
        clearBtn.onClick.AddListener(() =>
        {
            if (inputField != null) inputField.text = "";
            if (resultText != null) resultText.text = InitialHint;
            if (statusText != null) statusText.text = modelReady ? "本地模型已就绪（Qwen2.5-0.5B），可以判分。"
                : LLMAvailability.Available ? "本地模型加载中…（首次启动约需几秒）" : "不可以用AI";
        });

        gradeBtn = HazardUI.MakeButton(panel.transform, "开始判分", new Vector2(0.5f, 0.5f),
            Place(PW - Edge - 170f, 254f, 170f, 56f), new Vector2(170f, 56f), 24,
            HazardUI.Accent, HazardUI.Accent * 0.6f, 16f, new Color(0.12f, 0.08f, 0.02f));
        gradeBtn.onClick.AddListener(OnGradeClicked);
        if (!LLMAvailability.Available)
        {
            // 设备不可以用AI：整个隐患判分禁用，只保留面板显示「不可以用AI」
            inputField.interactable = false;
            hintText.text = "不可以用AI";
            clearBtn.interactable = false;
            gradeBtn.interactable = false;
        }

        // 判分结果
        var resultBg = HazardUI.RoundedImage(panel.transform, "Result", new Vector2(0.5f, 0.5f),
            Place(Edge, 322f, PW - Edge * 2f, PH - Edge - 322f), new Vector2(PW - Edge * 2f, PH - Edge - 322f),
            16f, HazardUI.LogBg, new Color(0.22f, 0.32f, 0.45f, 0.5f), 1.5f);
        var scroll = resultBg.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.scrollSensitivity = 24f;
        var mask = resultBg.gameObject.AddComponent<Mask>();
        mask.showMaskGraphic = false;

        var contentGo = new GameObject("Content", typeof(RectTransform));
        contentGo.transform.SetParent(resultBg.transform, false);
        var crt = (RectTransform)contentGo.transform;
        crt.anchorMin = new Vector2(0f, 1f);
        crt.anchorMax = new Vector2(1f, 1f);
        crt.pivot = new Vector2(0.5f, 1f);
        crt.anchoredPosition = Vector2.zero;
        crt.sizeDelta = Vector2.zero;
        var fitter = contentGo.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var layout = contentGo.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(16, 16, 12, 12);
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        scroll.content = crt;

        resultText = HazardUI.Label(contentGo.transform, InitialHint, new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(PW - Edge * 2f - 40f, 0f), 21,
            new Color(0.86f, 0.91f, 0.96f), TextAnchor.UpperLeft);
        resultText.horizontalOverflow = HorizontalWrapMode.Wrap;
        resultText.verticalOverflow = VerticalWrapMode.Overflow;
    }

    string InitialHint => LLMAvailability.Available
        ? "把你在画面中发现的隐患写进上面的输入框，点「开始判分」。\n" +
          "本地 AI 会逐条与 " + Answers.Length + " 条标准隐患比对，给出得分和未命中的漏项。"
        : "不可以用AI，当前设备无法使用隐患判分。";

    void TogglePanel()
    {
        if (panel == null) return;
        panel.SetActive(!panel.activeSelf);
    }

    // 面板内布局：以左上角为原点 (left, top, w, h)，返回相对面板中心的位置
    static Vector2 Place(float left, float top, float w, float h)
        => new Vector2(left + w * 0.5f - PW * 0.5f, PH * 0.5f - (top + h * 0.5f));

    // ------------------------------------------------------------ 判分
    async void OnGradeClicked()
    {
        if (!LLMAvailability.Available)
        {
            SetStatus("不可以用AI");
            return;
        }
        if (generating) return;
        string input = inputField != null ? inputField.text.Trim() : "";
        if (input.Length == 0)
        {
            SetResult("<color=#F5A623>请先在输入框里写下你找到的隐患，每条一行。</color>");
            return;
        }

        generating = true;
        if (gradeBtn != null) gradeBtn.interactable = false;
        SetStatus("正在判分…（本地模型推理，请稍候）");
        SetResult("<color=#8FA6C0>正在比对标准答案…</color>");

        bool[] ruleHits = JudgeByRules(input, Rules);
        List<AiEvidence> aiEvidence = null;
        bool aiUsed = false;

        if (chat != null)
        {
            bool ready = chat.IsReady;
            if (!ready) ready = await chat.WaitReady(6f);
            if (ready)
            {
                aiEvidence = await AskAI(input);
                aiUsed = aiEvidence != null;
            }
        }

        ShowResult(MergeHits(ruleHits, aiEvidence, input), aiUsed);
        SetStatus(aiUsed ? "判分完成：本地 AI 证据复核。"
            : LLMAvailability.Available ? "判分完成：本地模型未就绪，本次按要点比对。"
            : "不可以用AI，本次按要点比对。");

        generating = false;
        if (gradeBtn != null) gradeBtn.interactable = true;
    }

    sealed class AiEvidence
    {
        public readonly int Index;
        public readonly string Evidence;

        public AiEvidence(int index, string evidence)
        {
            Index = index;
            Evidence = evidence;
        }
    }

    async Task<List<AiEvidence>> AskAI(string answer)
    {
        if (chat == null || chat.Character == null) return null;
        try
        {
            await chat.ClearHistory();
            var buffer = new StringBuilder();
            bool tripped = false;
            string reply = await chat.Ask(BuildPrompt(answer, Answers), token =>
            {
                if (tripped) return;
                buffer.Append(token);
                if (!SafetyQARig.IsRepeating(buffer.ToString())) return;
                // 0.5B 小模型容易陷入复读，发现即中断，退回要点比对
                tripped = true;
                chat.Cancel();
            });
            if (tripped)
            {
                chat.TrimHistory(0);
                return null;
            }
            return ParseEvidence(reply);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[HazardGrader] AI 判分异常：" + e.Message);
            return null;
        }
    }

    static string BuildPrompt(string answer, string[] answers)
    {
        var sb = new StringBuilder();
        sb.Append("标准隐患共").Append(answers.Length).Append("条：\n");
        for (int i = 0; i < answers.Length; i++)
            sb.Append(i + 1).Append('.').Append(answers[i]).Append('\n');
        sb.Append("\n考生答案：\n").Append(answer).Append('\n');
        sb.Append("请判断考生答案明确命中了哪几条标准隐患，每条输出一行，格式：序号|考生原文中的证据片段。\n");
        sb.Append("例如：3|电钻外皮磨破，铜线露出来。\n");
        sb.Append("证据必须照抄考生答案里的原话，不能编造；没有原文证据的不要输出。\n");
        sb.Append("只判断考生明确写出的内容，不要推测。没有命中就只输出：0。不要输出其他文字。\n命中与证据：");
        return sb.ToString();
    }

    List<AiEvidence> ParseEvidence(string reply)
    {
        if (string.IsNullOrWhiteSpace(reply)) return null;
        var list = new List<AiEvidence>();
        bool sawZero = false;
        foreach (string rawLine in reply.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
        {
            string line = rawLine.Trim();
            Match m = Regex.Match(line, @"^\s*(\d+)\s*[|｜:：]\s*(.+)$");
            if (!m.Success)
            {
                if (Regex.IsMatch(line, @"^\s*0\s*$")) sawZero = true;
                continue;
            }
            if (!int.TryParse(m.Groups[1].Value, out int v)) continue;
            if (v == 0) { sawZero = true; continue; }
            if (v < 1 || v > Answers.Length) continue;
            string evidence = m.Groups[2].Value.Trim().Trim('"', '“', '”', '「', '」', '『', '』', '《', '》', '\'', '`', ' ');
            if (evidence.Length > 0) list.Add(new AiEvidence(v, evidence));
        }
        if (list.Count > 0) return list;
        if (sawZero) return new List<AiEvidence>();
        return null;
    }

    /// <summary>
    /// AI 报出的序号必须同时满足：引用考生原文（原文中确实出现该片段）、原文证据本身复合该条规则。
    /// 0.5B 模型容易凭空报序号或复读全量序号，没有原文证据或全量回显的一律不采纳。
    /// </summary>
    bool[] MergeHits(bool[] ruleHits, List<AiEvidence> ai, string input)
    {
        if (ai == null || ai.Count == 0) return ruleHits;
        var final = new bool[ruleHits.Length];
        Array.Copy(ruleHits, final, ruleHits.Length);

        var distinct = new HashSet<int>();
        foreach (AiEvidence e in ai) distinct.Add(e.Index);
        if (distinct.Count >= Answers.Length) return final;

        string normInput = Normalize(input);
        HazardRule[] rules = Rules;
        foreach (AiEvidence e in ai)
        {
            int idx = e.Index - 1;
            if (idx < 0 || idx >= final.Length || final[idx]) continue;
            string ev = Normalize(e.Evidence);
            if (ev.Length < 2) continue;
            if (!normInput.Contains(ev)) continue;
            if (!rules[idx].IsHit(ev)) continue;
            final[idx] = true;
        }
        return final;
    }

    static bool[] JudgeByRules(string text, HazardRule[] rules)
    {
        string[] segments = SplitSegments(text);
        var hits = new bool[rules.Length];
        for (int i = 0; i < rules.Length; i++)
        {
            for (int s = 0; s < segments.Length; s++)
            {
                if (rules[i].IsHit(segments[s]))
                {
                    hits[i] = true;
                    break;
                }
            }
        }
        return hits;
    }

    // 按行/句/逗号分句再比对，避免另一条里的“未/没/松/不知道”等词串到本条造成误判
    static string[] SplitSegments(string text)
    {
        var list = new List<string>();
        if (string.IsNullOrEmpty(text)) return list.ToArray();
        int start = 0;
        for (int i = 0; i <= text.Length; i++)
        {
            bool cut = i == text.Length;
            if (!cut)
            {
                char c = text[i];
                cut = c == '\n' || c == '\r' || c == '。' || c == '；' || c == ';'
                    || c == '，' || c == ',' || c == '！' || c == '!' || c == '？' || c == '?';
            }
            if (!cut) continue;
            if (i > start)
            {
                string norm = Normalize(text.Substring(start, i - start));
                if (norm.Length > 0) list.Add(norm);
            }
            start = i + 1;
        }
        return list.ToArray();
    }

    static bool ContainsAny(string normalized, string group)
    {
        foreach (string variant in group.Split('|'))
            if (variant.Length > 0 && normalized.Contains(variant)) return true;
        return false;
    }

    static string Normalize(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (char c in s)
        {
            if (char.IsWhiteSpace(c) || char.IsPunctuation(c) || char.IsSymbol(c)) continue;
            char n = c;
            if (n >= '０' && n <= '９') n = (char)(n - '０' + '0');
            sb.Append(char.ToLowerInvariant(n));
        }
        return sb.ToString();
    }

    void ShowResult(bool[] hits, bool aiUsed)
    {
        int count = 0;
        for (int i = 0; i < hits.Length; i++) if (hits[i]) count++;
        int score = Mathf.RoundToInt(count * 100f / Answers.Length);

        var sb = new StringBuilder();
        sb.Append("<color=").Append(AskColor).Append("><b>得分 ").Append(score).Append(" 分</b></color>")
          .Append("    <color=").Append(AnswerHex).Append(">命中 ").Append(count).Append('/')
          .Append(Answers.Length).Append("</color>\n");
        sb.Append(aiUsed
            ? "<color=#8FA6C0>阅卷方式：本地 AI 证据复核（Qwen2.5-0.5B）+ 要点比对</color>\n"
            : LLMAvailability.Available
                ? "<color=#8FA6C0>阅卷方式：要点比对（本地模型未就绪，加载后再试可用 AI 复核）</color>\n"
                : "<color=#8FA6C0>阅卷方式：要点比对（不可以用AI）</color>\n");

        if (count > 0)
        {
            sb.Append("\n<color=#86EFAC><b>已命中</b></color>\n");
            for (int i = 0; i < hits.Length; i++)
                if (hits[i]) sb.Append("<color=#86EFAC>✓</color> ").Append(i + 1).Append(". ")
                            .Append(Answers[i]).Append('\n');
        }

        if (count < Answers.Length)
        {
            sb.Append("\n<color=#FCA5A5><b>未命中</b></color>\n");
            for (int i = 0; i < hits.Length; i++)
                if (!hits[i]) sb.Append("<color=#FCA5A5>×</color> ").Append(i + 1).Append(". ")
                            .Append(Answers[i]).Append('\n');
        }

        if (count == Answers.Length) sb.Append("\n<color=#86EFAC>全部命中，满分！</color>");
        SetResult(sb.ToString());
    }

    void SetResult(string rich)
    {
        if (resultText != null) resultText.text = rich;
    }

    void SetStatus(string msg)
    {
        if (statusText != null) statusText.text = msg;
    }
}
