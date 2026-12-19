using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 隐患排查 AI 判分：把考生写下的隐患与 11 条标准答案比对。
/// 优先用本地大模型（Qwen2.5-0.5B）做语义判分；模型未就绪或输出不可解析时，
/// 自动退回关键词要点比对，保证离线也能出分。
/// </summary>
public class HazardGraderRig : MonoBehaviour
{
    [Header("模型")]
    [SerializeField] private int maxReplyTokens = 64;

    [Header("入口按钮")]
    [SerializeField] private Vector2 toggleAnchor = new Vector2(1f, 0f);
    [SerializeField] private Vector2 toggleOffset = new Vector2(-118f, 48f);
    [SerializeField] private Vector2 toggleSize = new Vector2(200f, 60f);
    [SerializeField] private string toggleText = "隐患判分";

    // ------------------------------------------------------------ 标准答案
    static readonly string[] Answers =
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

    // 每条答案的关键词组（| 分隔同义写法）。命中组数占比 ≥ 60% 且至少 2 组，判为命中。
    static readonly string[][] Keywords =
    {
        new[] { "金属平台", "二类|Ⅱ类|ii类|2类", "电动工具" },
        new[] { "漏电保护器|漏保|漏电开关|漏电断路器", "未|没|无|缺|失效" },
        new[] { "电动工具|电钻|角磨机|手电钻", "导线|电线|电源线|电缆", "破损|破皮|破裂|裸露|露铜|绝缘损坏|老化" },
        new[] { "插板|插座|插线板|接线板|排插", "电源线|电线|电缆", "橡皮|橡胶", "护套|软电缆" },
        new[] { "安全帽|安全头盔", "未|没|不戴|脱" },
        new[] { "登杆|登高|上杆|爬杆", "器材|工具|材料|绳索", "未|没|不带|未携带|缺少|违规" },
        new[] { "灯杆|灯柱|电杆", "护栏|围栏|围挡|封闭|隔离", "未|没|没有|缺" },
        new[] { "箱体|箱门|配电箱|箱壳", "接地", "松|脱|断|未接|不牢" },
        new[] { "电缆|导线|电线", "出线孔|穿线孔|出线", "底部|箱底|下方" },
        new[] { "同一开关|一个开关|同一断路器|同一回路", "两台|两个|多台|多个", "用电设备|设备|负载|电器" },
        new[] { "箱体|箱内|配电箱内|柜内", "杂物|工具|垃圾|材料" },
    };

    const string GraderSystemPrompt =
        "你是电工安全考核阅卷员。你只输出数字序号，用逗号分隔，不解释，不要重复句子。";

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
        HazardUI.Label(panel.transform, "作业现场隐患排查 · 判分", new Vector2(0.5f, 0.5f),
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

        var hint = HazardUI.Label(panel.transform, "共 11 条标准隐患 · 每条约 9 分", new Vector2(0.5f, 0.5f),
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

    static string InitialHint => LLMAvailability.Available
        ? "把你在画面中发现的隐患写进上面的输入框，点「开始判分」。\n" +
          "本地 AI 会逐条与 11 条标准隐患比对，给出得分和未命中的漏项。"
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

        bool[] ruleHits = JudgeByRules(input, out int[] groupMatches);
        HashSet<int> aiHits = null;
        bool aiUsed = false;

        if (chat != null)
        {
            bool ready = chat.IsReady;
            if (!ready) ready = await chat.WaitReady(6f);
            if (ready)
            {
                aiHits = await AskAI(input);
                aiUsed = aiHits != null;
            }
        }

        ShowResult(MergeHits(ruleHits, groupMatches, aiHits), aiUsed);
        SetStatus(aiUsed ? "判分完成：本地 AI 阅卷。"
            : LLMAvailability.Available ? "判分完成：本地模型未就绪，本次按要点比对。"
            : "不可以用AI，本次按要点比对。");

        generating = false;
        if (gradeBtn != null) gradeBtn.interactable = true;
    }

    async Task<HashSet<int>> AskAI(string answer)
    {
        if (chat == null || chat.Character == null) return null;
        try
        {
            await chat.ClearHistory();
            var buffer = new StringBuilder();
            bool tripped = false;
            string reply = await chat.Ask(BuildPrompt(answer), token =>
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
            return ParseHits(reply);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[HazardGrader] AI 判分异常：" + e.Message);
            return null;
        }
    }

    static string BuildPrompt(string answer)
    {
        var sb = new StringBuilder();
        sb.Append("标准隐患共11条：\n");
        for (int i = 0; i < Answers.Length; i++)
            sb.Append(i + 1).Append('.').Append(Answers[i]).Append('\n');
        sb.Append("\n考生答案：\n").Append(answer).Append('\n');
        sb.Append("请判断考生答案命中了哪几条标准隐患，只输出命中序号，用逗号分隔，例如：1,3,5。");
        sb.Append("只判断考生明确写出的内容，不要推测。没有命中就输出0。不要输出其他文字。\n命中序号：");
        return sb.ToString();
    }

    static HashSet<int> ParseHits(string reply)
    {
        if (string.IsNullOrWhiteSpace(reply)) return null;

        var set = new HashSet<int>();
        foreach (Match m in Regex.Matches(reply, @"\d+"))
        {
            if (int.TryParse(m.Value, out int v) && v >= 1 && v <= Answers.Length)
                set.Add(v);
        }
        if (set.Count > 0) return set;
        if (Regex.IsMatch(reply, @"(^|\D)0(\D|$)")) return new HashSet<int>();
        return null;
    }

    /// <summary>AI 判中的条目必须至少有 2 组关键词作证，避免 0.5B 模型凭空报序号；要点比对本身不受影响。</summary>
    static bool[] MergeHits(bool[] ruleHits, int[] groupMatches, HashSet<int> aiHits)
    {
        if (aiHits == null) return ruleHits;
        var final = new bool[ruleHits.Length];
        bool echoAll = aiHits.Count >= Answers.Length;
        for (int i = 0; i < final.Length; i++)
        {
            bool aiSupported = !echoAll && aiHits.Contains(i + 1) && groupMatches[i] >= 2;
            final[i] = ruleHits[i] || aiSupported;
        }
        return final;
    }

    static bool[] JudgeByRules(string text, out int[] groupMatches)
    {
        string norm = Normalize(text);
        var hits = new bool[Answers.Length];
        groupMatches = new int[Answers.Length];
        for (int i = 0; i < Answers.Length; i++)
        {
            int matched = 0;
            foreach (string group in Keywords[i])
                if (ContainsAny(norm, group)) matched++;
            groupMatches[i] = matched;
            float coverage = (float)matched / Mathf.Max(1, Keywords[i].Length);
            hits[i] = matched >= 2 && coverage >= 0.6f;
        }
        return hits;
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
            ? "<color=#8FA6C0>阅卷方式：本地 AI（Qwen2.5-0.5B）+ 要点比对</color>\n"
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
