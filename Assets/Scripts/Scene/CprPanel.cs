using System;
using ClimbPole;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 心肺复苏分步引导面板（高压 / 低压触电关卡共用，外观一致）：
/// 标题与循环数 → 六步进度 → 当前步骤说明 → 动作按钮（按压步骤改为计数 + 实时频率）→ 状态行。
/// 面板不含流程逻辑，只按 CprSequence 的状态刷新；按钮点击通过 onPrimary / onSecondary 交给关卡处理。
/// </summary>
public sealed class CprPanel
{
    public static readonly string[] StepNames = { "判断意识", "呼救", "判断呼吸脉搏", "胸外按压", "开放气道", "人工呼吸" };

    static readonly Color PanelBg = UITheme.Hex("#0E1B2AEE");
    static readonly Color PanelLine = UITheme.Hex("#365067");
    static readonly Color PanelSoft = UITheme.Hex("#14283A");
    static readonly Color Accent = UITheme.Hex("#2F80ED");
    static readonly Color AccentLight = UITheme.Hex("#6FB1FF");
    static readonly Color Good = UITheme.Hex("#2FBF71");
    static readonly Color Warn = UITheme.Hex("#F2C94C");
    static readonly Color Ink = UITheme.Hex("#EAF2FA");
    static readonly Color Muted = UITheme.Hex("#9DB1C4");

    static readonly Vector2 TopLeft = new Vector2(0f, 1f);
    static readonly Vector2 TopRight = new Vector2(1f, 1f);
    static readonly Vector2 TopCenter = new Vector2(0.5f, 1f);

    /// <summary>面板固定高度；宽度由关卡按布局给定（高压 510，低压 330）。</summary>
    public const float Height = 286f;

    public Action onPrimary;
    public Action onSecondary;

    public RectTransform root;
    public readonly Text[] chips = new Text[6];

    Font font;
    int fontSize;
    float inner;
    Text cycleText, instruction, status, countText, bpmText;
    Image holdPill;      // 人工呼吸的提示条（面板不放按钮，吹气在场景里按住伤者完成）
    Text holdLabel;
    bool holdOn;
    float holdValue;
    bool holdOver;
    UIButton primary, secondary;

    /// <param name="anchor">面板在屏幕上的锚点（高压左上，低压右上）。</param>
    public static CprPanel Build(Transform layer, Font font, Vector2 anchor, Vector2 anchoredPos, float width)
    {
        var p = new CprPanel { font = font, inner = width - 40f, fontSize = width >= 480f ? 17 : 13 };

        p.root = UIKit.Node(layer, "心肺复苏引导");
        var rt = p.root;
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = anchor;
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = new Vector2(width, Height);

        var card = UIKit.PanelStroked(rt, "面板", PanelBg, PanelLine, 22, 2f);
        UIKit.Stretch(card.rectTransform, 0, 0, 0, 0);
        card.raycastTarget = true; // 挡住面板下方透到场景里的点击

        var title = p.Lbl(rt, "标题", "心肺复苏  30 : 2 × " + CprSequence.CycleCount + " 循环",
            p.fontSize + 3, Ink, TextAnchor.MiddleLeft, true);
        Place(title.rectTransform, TopLeft, TopLeft, new Vector2(20, -12), new Vector2(p.inner - 150f, 28));
        p.cycleText = p.Lbl(rt, "循环", "", p.fontSize + 2, AccentLight, TextAnchor.MiddleRight, true);
        Place(p.cycleText.rectTransform, TopRight, TopRight, new Vector2(-20, -12), new Vector2(150, 28));

        float chipW = (p.inner - 20f) / 3f;
        for (int i = 0; i < StepNames.Length; i++)
        {
            int row = i / 3, col = i % 3;
            var c = p.Lbl(rt, "步骤" + (i + 1), "○ " + StepNames[i], p.fontSize - 1, Muted, TextAnchor.MiddleLeft, false);
            Place(c.rectTransform, TopLeft, TopLeft,
                new Vector2(20 + col * (chipW + 10f), -46 - row * 24f), new Vector2(chipW, 22));
            p.chips[i] = c;
        }

        p.instruction = p.Lbl(rt, "说明", "", p.fontSize, Ink, TextAnchor.UpperLeft, false);
        p.instruction.verticalOverflow = VerticalWrapMode.Overflow;
        Place(p.instruction.rectTransform, TopLeft, TopLeft, new Vector2(20, -100), new Vector2(p.inner, 92));

        p.primary = p.Btn(rt, "主动作");
        p.primary.button.onClick.AddListener(() => { if (p.onPrimary != null) p.onPrimary(); });

        // 人工呼吸：面板上不放按钮，只留一条提示；吹气要在场景里按住伤者口鼻完成
        p.holdPill = UIKit.PanelStroked(rt, "吹气提示", PanelSoft, PanelLine, 18, 2f);
        p.holdPill.raycastTarget = false;
        Place(p.holdPill.rectTransform, TopCenter, TopCenter,
            new Vector2(0, -198), new Vector2(Mathf.Min(p.inner, 340f), 44));

        p.holdLabel = p.Lbl(p.holdPill.transform, "吹气提示文字", "", p.fontSize, Ink, TextAnchor.MiddleCenter, true);
        UIKit.Stretch(p.holdLabel.rectTransform, 10, 4, 10, 4);

        p.holdPill.gameObject.SetActive(false);

        p.secondary = p.Btn(rt, "次动作");
        p.secondary.button.onClick.AddListener(() => { if (p.onSecondary != null) p.onSecondary(); });

        p.countText = p.Lbl(rt, "按压计数", "0 / " + CprSequence.CompressionsPerCycle, 28, Ink, TextAnchor.MiddleLeft, true);
        Place(p.countText.rectTransform, TopLeft, TopLeft, new Vector2(20, -198), new Vector2(p.inner * 0.5f, 44));
        p.bpmText = p.Lbl(rt, "频率", "0 次/分", 22, AccentLight, TextAnchor.MiddleRight, true);
        Place(p.bpmText.rectTransform, TopRight, TopRight, new Vector2(-20, -198), new Vector2(p.inner * 0.5f, 44));

        p.status = p.Lbl(rt, "状态", "", p.fontSize, Muted, TextAnchor.MiddleLeft, false);
        p.status.verticalOverflow = VerticalWrapMode.Overflow;
        Place(p.status.rectTransform, TopLeft, TopLeft, new Vector2(20, -250), new Vector2(p.inner, 22));

        rt.gameObject.SetActive(false);
        return p;
    }

    /// <summary>完整刷新：循环数、六步进度、说明、按钮、计数与状态。</summary>
    public void Refresh(CprSequence cpr, string statusText, bool primaryLocked)
    {
        if (root == null) return;
        bool done = cpr.Complete;

        cycleText.text = done ? "已完成" : "第 " + cpr.Cycle + " / " + CprSequence.CycleCount + " 循环";
        cycleText.color = done ? Good : AccentLight;

        int cur = (int)cpr.Current;
        for (int i = 0; i < chips.Length; i++)
        {
            bool isDone = i < cur;
            bool on = i == cur;
            chips[i].text = (isDone ? "✓ " : on ? "● " : "○ ") + StepNames[i];
            chips[i].color = isDone ? Good : (on ? AccentLight : Muted);
            chips[i].fontStyle = on ? FontStyle.Bold : FontStyle.Normal;
        }

        instruction.text = Instruction(cpr);
        status.text = statusText ?? "";
        status.color = done ? Good : Muted;

        var step = cpr.Current;
        bool compress = step == CprSequence.Step.Compress;
        bool breathe = step == CprSequence.Step.Breathe;
        bool airway = step == CprSequence.Step.Airway;
        bool showPrimary = !compress && !done && !breathe && !airway;
        bool showSecondary = false;   // 开放气道改成在场景里点伤者口部，面板不再放按钮

        if (showSecondary)
        {
            float w = (inner - 12f) * 0.5f;
            Place(primary.rect, TopLeft, TopLeft, new Vector2(20, -198), new Vector2(w, 44));
            Place(secondary.rect, TopRight, TopRight, new Vector2(-20, -198), new Vector2(w, 44));
        }
        else
        {
            Place(primary.rect, TopCenter, TopCenter, new Vector2(0, -198), new Vector2(Mathf.Min(inner, 340f), 44));
        }
        primary.label.text = PrimaryLabel(cpr);
        secondary.label.text = "② 仰头举颏";
        primary.rect.gameObject.SetActive(showPrimary);
        secondary.rect.gameObject.SetActive(showSecondary);
        SetEnabled(primary, showPrimary && !primaryLocked && !(step == CprSequence.Step.Airway && cpr.AirwayCleared));
        SetEnabled(secondary, showSecondary && !primaryLocked && cpr.AirwayCleared);

        // 人工呼吸 / 开放气道：面板上不放按钮，只留一条提示，动作都在场景里点伤者完成
        if (holdPill != null)
        {
            holdPill.gameObject.SetActive(breathe || airway);
            if (breathe || airway)
            {
                Place(holdPill.rectTransform, TopCenter, TopCenter,
                    new Vector2(0, -198), new Vector2(Mathf.Min(inner, 340f), 44));
                if (holdLabel != null && !holdOn)
                    holdLabel.text = breathe
                        ? "按住伤者口鼻 · 吹气（第 " + (cpr.Breaths + 1) + " 次）"
                        : (cpr.AirwayCleared ? "点伤者口部 · 仰头举颏" : "点伤者口部 · 清理口腔异物");
            }
        }

        countText.rectTransform.gameObject.SetActive(compress);
        bpmText.rectTransform.gameObject.SetActive(compress);

        RefreshLive(cpr);
        if (step != CprSequence.Step.Breathe) ClearHoldProgress();
    }

    /// <summary>只刷新按压相关的动态数据（关卡每帧调用）。</summary>
    public void RefreshLive(CprSequence cpr)
    {
        if (root == null) return;

        if (cpr.Current == CprSequence.Step.Compress && countText != null)
        {
            countText.text = cpr.Compressions + " / " + CprSequence.CompressionsPerCycle;
            int bpm = Mathf.RoundToInt(cpr.CurrentBpm);
            bpmText.text = bpm + " 次/分";
            bpmText.color = cpr.InBand ? Good : (bpm > 0 ? Warn : AccentLight);
        }

        ApplyHold();
    }

    /// <summary>吹气进度：t01 为「已吹够 1 秒」的完成度（0—1），over 表示已超过 2 秒。</summary>
    public void SetHoldProgress(float t01, bool over)
    {
        holdOn = true;
        holdValue = Mathf.Clamp01(t01);
        holdOver = over;
        ApplyHold();
    }

    public void ClearHoldProgress()
    {
        holdOn = false;
        holdValue = 0f;
        holdOver = false;
        ApplyHold();
    }

    /// <summary>不画进度条，只用提示文字的颜色表示吹气状态：白＝还不够 1 秒，绿＝吹够了，黄＝过猛。</summary>
    void ApplyHold()
    {
        if (holdLabel == null) return;
        if (!holdOn) { holdLabel.color = Ink; return; }
        holdLabel.color = holdOver ? Warn : (holdValue >= 0.999f ? Good : Ink);
    }

    /// <summary>只改状态行文字（按住吹气时逐帧刷新用，避免整个面板重排）。</summary>
    public void SetStatus(string text, Color? color = null)
    {
        if (status == null) return;
        status.text = text ?? "";
        if (color.HasValue) status.color = color.Value;
    }

    /// <summary>只改吹气提示条的文字（按住吹气时显示实时秒数）。</summary>
    public void SetBreathLabel(string text)
    {
        if (holdLabel == null) return;
        holdLabel.text = text ?? "";
    }

    public void SetVisible(bool on)
    {
        if (root != null && root.gameObject.activeSelf != on) root.gameObject.SetActive(on);
    }

    // ------------------------------------------------------------------ 文案

    public static string Instruction(CprSequence cpr)
    {
        switch (cpr.Current)
        {
            case CprSequence.Step.Judge:
                return "轻拍伤者双肩，大声呼唤：「您好，请醒醒！」";
            case CprSequence.Step.CallHelp:
                return "伤者无意识。挥动手臂大声呼救：「伤者无意识，快来人帮忙，拨打 120！」";
            case CprSequence.Step.Pulse:
                return "一听二看三感受：听呼吸音、看胸廓起伏、感受气流；食指中指并拢找喉结，向内滑 2—3 厘米触摸颈动脉。";
            case CprSequence.Step.Compress:
                return "两乳头连线中点，双手叠扣、掌根用力、双臂伸直；深度 5—6 cm，频率 100—120 次/分。点击伤者胸口连续按压 30 次。";
            case CprSequence.Step.Airway:
                return cpr.AirwayCleared
                    ? "口腔异物已清理。仰头举颏：一手压前额、一手托下颌，使下颌、耳廓连线与地面垂直。点伤者口部完成。"
                    : "点伤者口部清理口腔异物：将伤者头偏向一侧，清除口、鼻腔异物；然后再点一次做仰头举颏。";
            case CprSequence.Step.Breathe:
                return "捏住鼻翼、包住口部，<b>在场景里按住伤者口鼻，持续吹气 1 秒以上</b>，见胸廓抬起后松口松鼻；连续吹 2 次。不足 1 秒气没进去，超过 2 秒易致胃胀气。";
            default:
                return CprSequence.CycleCount + " 个循环（30 : 2）已完成，持续监护至 120 到达。";
        }
    }

    public static string PrimaryLabel(CprSequence cpr)
    {
        switch (cpr.Current)
        {
            case CprSequence.Step.Judge: return "轻拍双肩 · 大声呼唤";
            case CprSequence.Step.CallHelp: return "挥臂呼救";
            case CprSequence.Step.Pulse: return "一听二看三感受 · 触摸颈动脉";
            case CprSequence.Step.Airway: return "① 清理口腔异物";
            case CprSequence.Step.Breathe: return "按住不放 · 吹气（第 " + (cpr.Breaths + 1) + " 次）";
            default: return "";
        }
    }

    // ------------------------------------------------------------------ 内部小工具

    static void SetEnabled(UIButton b, bool on)
    {
        if (b.group != null)
        {
            b.group.interactable = on;
            b.group.alpha = on ? 1f : 0.45f;
        }
    }

    static void Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    Text Lbl(Transform parent, string name, string text, int size, Color color, TextAnchor anchor, bool bold)
    {
        var rt = UIKit.Node(parent, name);
        var t = rt.gameObject.AddComponent<Text>();
        t.font = font != null ? font : UITheme.Font;
        t.text = text;
        t.fontSize = ClimbPole.UIScale.Text(size);
        t.color = color;
        t.alignment = anchor;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Truncate;
        t.raycastTarget = false;
        t.supportRichText = true;
        t.lineSpacing = 1.14f;
        if (bold) t.fontStyle = FontStyle.Bold;
        return t;
    }

    UIButton Btn(Transform parent, string name)
    {
        var panel = UIKit.PanelStroked(parent, name, Accent, Color.clear, 18, 2f);
        panel.raycastTarget = true;
        var btn = panel.gameObject.AddComponent<Button>();
        btn.targetGraphic = panel;
        var cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.07f, 1.07f, 1.07f, 1f);
        cb.pressedColor = new Color(0.84f, 0.84f, 0.84f, 1f);
        cb.selectedColor = Color.white;
        cb.disabledColor = new Color(0.65f, 0.65f, 0.65f, 1f);
        cb.fadeDuration = 0.08f;
        btn.colors = cb;
        var group = panel.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = true;
        var txt = Lbl(panel.transform, "文字", "", fontSize, Color.white, TextAnchor.MiddleCenter, true);
        UIKit.Stretch(txt.rectTransform, 10, 4, 10, 4);
        return new UIButton { rect = panel.rectTransform, button = btn, bg = panel, label = txt, group = group };
    }
}
