using System;
using System.Collections;
using ClimbPole;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 高压 / 低压触电急救两关的共用基类：
/// 通用配色、UI 小工具、提示条、心肺复苏（按住吹气）流程。
/// 两关只在场景对象、阶段枚举与少量文案/表现上有差异，由子类实现钩子方法。
/// </summary>
public abstract partial class ShockRescueBase : MonoBehaviour
{
    // ------------------------------------------------------------------ 配色（两关一致）
    protected static readonly Color PanelBg = UITheme.Hex("#0E1B2AEE");
    protected static readonly Color PanelSoft = UITheme.Hex("#14283A");
    protected static readonly Color PanelLine = UITheme.Hex("#365067");
    protected static readonly Color Accent = UITheme.Hex("#2F80ED");
    protected static readonly Color AccentLight = UITheme.Hex("#6FB1FF");
    protected static readonly Color Good = UITheme.Hex("#2FBF71");
    protected static readonly Color Warn = UITheme.Hex("#F2C94C");
    protected static readonly Color Bad = UITheme.Hex("#E2574C");
    protected static readonly Color Ink = UITheme.Hex("#EAF2FA");
    protected static readonly Color Muted = UITheme.Hex("#9DB1C4");

    // ------------------------------------------------------------------ 通用 UI 字段
    protected Font font;
    protected Canvas canvas;
    protected RectTransform canvasRect, worldLayer, hudLayer, toastLayer;
    protected CanvasGroup toastGroup;
    protected Text toastText;
    protected Image toastIcon;
    protected float toastHideAt;

    // ------------------------------------------------------------------ 心肺复苏状态
    protected readonly CprSequence cpr = new CprSequence();
    protected CprPanel cprPanel;
    protected string cprStatus = "";
    protected bool cprLocked;
    protected Coroutine pulseRoutine, breathRoutine, bubbleRoutine;
    protected CprSpeechBubble cprBubble;
    protected CprWorldProgress cprProgress;
    protected bool breathHolding;
    protected bool sceneBreath;
    protected float breathHeldAt;
    protected float breathRiseK;
    protected Vector3 breathBaseScale;
    protected bool busy, called120;

    // ------------------------------------------------------------------ 手机弹窗 / 通话气泡（两关共用）
    protected RectTransform phoneModal;
    protected Coroutine phoneSlideRoutine;
    protected string phoneNumber = "";
    protected RectTransform callBubbles;
    protected float callBubbleY;

    // ------------------------------------------------------------------ 子类差异钩子
    protected abstract bool IsCall120Phase { get; }
    protected abstract bool IsCprPhase { get; }
    protected abstract void SetPhaseCpr();
    protected abstract Transform CprVictim { get; }
    protected abstract Vector3 VictimHeadWorld();
    protected abstract void RefreshAll();
    protected abstract void CompleteTraining();
    protected abstract IEnumerator PulseCheckRoutine();

    // ------------------------------------------------------------------ 基础小工具
    protected static void Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    protected Image Raw(Transform parent, string name, Color color, bool raycast = false)
    {
        var rt = UIKit.Node(parent, name);
        var img = rt.gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = raycast;
        return img;
    }

    protected Image Box(Transform parent, string name, Color color, int radius = 16, bool raycast = false)
    {
        var rt = UIKit.Node(parent, name);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = SpriteFactory.RoundedSlice(radius, Color.white);
        img.type = Image.Type.Sliced;
        img.color = color;
        img.raycastTarget = raycast;
        return img;
    }

    protected Image BoxStroked(Transform parent, string name, Color fill, Color stroke, int radius = 16,
        float width = 2f, bool raycast = false)
    {
        var rt = UIKit.Node(parent, name);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = SpriteFactory.RoundedSlice(radius, fill, stroke, width);
        img.type = Image.Type.Sliced;
        img.color = Color.white;
        img.raycastTarget = raycast;
        return img;
    }

    protected Image Circle(Transform parent, string name, Color color, int diameter = 64, bool raycast = false)
    {
        var rt = UIKit.Node(parent, name);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = SpriteFactory.Circle(diameter, Color.white);
        img.color = color;
        img.raycastTarget = raycast;
        return img;
    }

    protected Text T(Transform parent, string name, string text, int size, Color color,
        TextAnchor anchor = TextAnchor.MiddleLeft, bool bold = false)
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

    protected UIButton MakeButton(Transform parent, string label, int size, Color bg, Action onClick,
        bool ghost = false, int radius = 18)
    {
        Image panel;
        Color textColor = Color.white;
        if (ghost)
        {
            panel = BoxStroked(parent, "按钮", new Color(0.055f, 0.11f, 0.17f, 0.94f),
                new Color(0.36f, 0.51f, 0.64f, 0.7f), radius, 2f, true);
            textColor = Ink;
        }
        else
        {
            panel = Box(parent, "按钮", bg, radius, true);
        }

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
        if (onClick != null) btn.onClick.AddListener(() => onClick());

        var txt = T(panel.transform, "文字", label, size, textColor, TextAnchor.MiddleCenter, true);
        UIKit.Stretch(txt.rectTransform, 10, 4, 10, 4);

        var group = panel.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = true;

        return new UIButton { rect = panel.rectTransform, button = btn, bg = panel, label = txt, group = group };
    }

    protected RectTransform Layer(string name, bool interactive)
    {
        var rt = UIKit.Node(canvas.transform, name);
        UIKit.Stretch(rt, 0, 0, 0, 0);
        var group = rt.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = interactive;
        group.interactable = interactive;
        return rt;
    }

    // ------------------------------------------------------------------ 提示条
    protected void BuildToast()
    {
        var root = UIKit.Node(toastLayer, "提示");
        Place(root, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 46), new Vector2(1020, 60));
        toastGroup = root.gameObject.AddComponent<CanvasGroup>();
        toastGroup.blocksRaycasts = false;
        toastGroup.interactable = false;
        toastGroup.alpha = 0f;
        root.gameObject.SetActive(false);

        var bg = BoxStroked(root, "底", new Color(0.04f, 0.09f, 0.14f, 0.95f),
            new Color(0.27f, 0.42f, 0.55f, 0.9f), 30, 2f);
        UIKit.Stretch(bg.rectTransform, 0, 0, 0, 0);

        toastIcon = Box(root, "图标", Accent, 4);
        Place(toastIcon.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(20, 0), new Vector2(8, 38));

        toastText = T(root, "文字", "", 18, Ink, TextAnchor.MiddleLeft);
        Place(toastText.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(44, 0), new Vector2(950, 44));
    }

    protected void ShowToast(string text, Color color, float seconds = 2.8f)
    {
        if (toastGroup == null) return;
        toastText.text = text;
        toastIcon.color = color;
        toastGroup.gameObject.SetActive(true);
        toastGroup.alpha = 1f;
        toastHideAt = Time.unscaledTime + Mathf.Max(0.2f, seconds);
    }

    protected void UpdateToast()
    {
        if (toastGroup == null || toastGroup.alpha <= 0f) return;
        if (Time.unscaledTime > toastHideAt)
        {
            toastGroup.alpha = Mathf.MoveTowards(toastGroup.alpha, 0f, Time.unscaledDeltaTime * 3.2f);
            if (toastGroup.alpha <= 0.001f) toastGroup.gameObject.SetActive(false);
        }
    }

    protected static string FormatTime(float seconds)
    {
        int s = Mathf.RoundToInt(seconds);
        return (s / 60).ToString("00") + ":" + (s % 60).ToString("00");
    }

    protected bool PointerOverUI()
    {
        var es = EventSystem.current;
        if (es == null) return false;
        if (PointerCompat.IsTouch) return es.IsPointerOverGameObject(PointerCompat.PointerId);
        return es.IsPointerOverGameObject();
    }

    protected void UpdateSceneBreath()
    {
        if (!sceneBreath) return;
        if (PointerCompat.Held && !PointerCompat.ReleasedThisFrame) return;
        sceneBreath = false;
        CprBreathUp();
    }

    // ------------------------------------------------------------------ 心肺复苏（流程逻辑在 CprSequence）
    protected void BeginCprPhase()
    {
        if (!IsCall120Phase) return;
        called120 = true;
        cpr.Reset();
        cprStatus = "先判断意识：轻拍双肩、大声呼唤";
        cprLocked = false;
        SetPhaseCpr();
        RefreshAll();
        ShowToast("已呼叫 120。按调度员指导开始心肺复苏：先轻拍双肩、大声呼唤判断意识", Accent, 4.2f);
    }

    /// <summary>面板主按钮：按当前步骤分别处理（轻拍呼唤 / 呼救 / 判断脉搏 / 清理口腔 / 吹气）。</summary>
    protected void CprPrimary()
    {
        if (!IsCprPhase || cprLocked || busy) return;
        switch (cpr.Current)
        {
            case CprSequence.Step.Judge:
                if (cpr.TapAndCall())
                {
                    cprStatus = "已轻拍双肩并大声呼唤：伤者无反应";
                    ShowToast("已确认：伤者无反应，立即呼救", Warn, 2.4f);
                    if (bubbleRoutine != null) StopCoroutine(bubbleRoutine);
                    bubbleRoutine = StartCoroutine(JudgeBubbleRoutine());
                }
                break;
            case CprSequence.Step.CallHelp:
                if (cpr.CallForHelp())
                {
                    cprStatus = "已挥臂呼救：拨打 120，等待救援";
                    ShowToast("已挥臂呼救：拨打 120，寻求周围帮助", Accent, 2.6f);
                    if (bubbleRoutine != null) { StopCoroutine(bubbleRoutine); bubbleRoutine = null; }
                    if (cprBubble != null) cprBubble.Show("伤者无意识，快来人帮忙，拨打 120！", VictimHeadWorld(), 2.8f);
                }
                break;
            case CprSequence.Step.Pulse:
                if (pulseRoutine != null) StopCoroutine(pulseRoutine);
                pulseRoutine = StartCoroutine(PulseCheckRoutine());
                break;
            case CprSequence.Step.Airway:
                if (cpr.ClearAirway())
                {
                    cprStatus = "头偏向一侧，口腔异物已清理。下一步：再点伤者口部仰头举颏";
                    ShowToast("口腔异物已清理，再点伤者口部仰头举颏", Good, 1.8f);
                }
                break;
            case CprSequence.Step.Breathe:
                // 人工呼吸改成「按住吹气」：按下 / 松手由 CprBreathDown / CprBreathUp 驱动，
                // 松手时 Button 的 onClick 仍会触发一次，这里必须忽略，否则会重复开始吹气。
                break;
        }
        RefreshAll();
    }

    /// <summary>面板副按钮：开放气道第二步「仰头举颏」。</summary>
    protected void CprSecondary()
    {
        if (!IsCprPhase || cprLocked || busy) return;
        if (cpr.Current == CprSequence.Step.Airway && cpr.TiltHead())
        {
            cprStatus = "仰头举颏完成：下颌、耳廓连线与地面垂直，气道已打开";
            ShowToast("气道已打开，开始人工呼吸", Good, 2f);
        }
        RefreshAll();
    }

    /// <summary>按下主动作：开始吹气。按住越久胸廓抬得越高，1 秒到位。</summary>
    protected void CprBreathDown()
    {
        if (!IsCprPhase || cprLocked || busy) return;
        if (cpr.Current != CprSequence.Step.Breathe) return;
        if (breathHolding || breathRoutine != null) return;

        breathHolding = true;
        breathHeldAt = Time.unscaledTime;
        breathRiseK = 0f;
        var v = CprVictim;
        if (v != null) breathBaseScale = v.localScale;

        if (cprPanel != null)
        {
            cprPanel.SetBreathLabel("吹气中… 0.0 秒");
            cprPanel.SetStatus("第 " + (cpr.Breaths + 1) + " 次吹气：捏住鼻翼、包住口部，持续吹气 1 秒以上");
        }
        breathRoutine = StartCoroutine(BreatheHoldRoutine());
    }

    /// <summary>松手：结束吹气。这里先把按钮锁住，保证紧接着的 onClick 不会重复触发。</summary>
    protected void CprBreathUp()
    {
        if (!breathHolding) return;
        breathHolding = false;
        cprLocked = true;
    }

    protected IEnumerator BreatheHoldRoutine()
    {
        // 按住期间逐帧推进：胸廓抬起 + 按钮内进度条 + 实时秒数
        while (breathHolding)
        {
            float held = Time.unscaledTime - breathHeldAt;
            if (held >= CprSequence.BreathHoldCap) break;   // 一直按着不放，到上限强制结束

            breathRiseK = Mathf.Clamp01(held / CprSequence.BreathMinSeconds);
            ApplyBreathRise(breathRiseK);

            if (cprPanel != null)
            {
                bool over = held > CprSequence.BreathMaxSeconds;
                cprPanel.SetHoldProgress(breathRiseK, over);
                cprPanel.RefreshLive(cpr);
                cprPanel.SetBreathLabel("吹气中… " + held.ToString("0.0") + " 秒");
                cprStatus = over
                    ? "吹气过猛，快松手（>2 秒易胃胀气）"
                    : "吹气中… " + held.ToString("0.0") + " 秒 / 需 1 秒以上";
                cprPanel.SetStatus(cprStatus, over ? Warn : Accent);
            }
            yield return null;
        }

        breathHolding = false;
        cprLocked = true;

        float total = Mathf.Min(Time.unscaledTime - breathHeldAt, CprSequence.BreathHoldCap);
        var r = cpr.RegisterBreath(total);

        if (cprPanel != null) cprPanel.ClearHoldProgress();

        // 胸廓回落：规范的吹气先保持一下再回落，短吹立刻回落
        yield return BreathFallRoutine(r.counted);

        cprLocked = false;

        if (r.tooShort)
        {
            cprStatus = "吹气 " + total.ToString("0.0") + " 秒太短，胸廓未抬起，请重吹";
            ShowToast("吹气时间不够（不足 1 秒），胸廓未抬起，气没进去 —— 请重吹", Bad, 2.4f);
            RefreshAll();
            breathRoutine = null;
            yield break;
        }

        if (cpr.Complete)
        {
            cprStatus = CprSequence.CycleCount + " 个循环（30 : 2）完成！";
            RefreshAll();
            yield return new WaitForSecondsRealtime(0.6f);
            breathRoutine = null;
            CompleteTraining();
            yield break;
        }

        string judge = r.tooLong
            ? "吹气 " + total.ToString("0.0") + " 秒，过猛了（规范 1—2 秒）"
            : "吹气 " + total.ToString("0.0") + " 秒，胸廓抬起，规范";

        if (r.cycleDone)
        {
            cprStatus = "第 2 次吹气完成，进入第 " + cpr.Cycle + " 循环：胸外按压 30 次";
            ShowToast(judge + "；进入第 " + cpr.Cycle + " 循环：胸外按压 30 次", r.tooLong ? Warn : Good, 2.8f);
        }
        else
        {
            cprStatus = judge + "，再吹 1 次";
        }
        RefreshAll();
        breathRoutine = null;
    }

    /// <summary>把伤者胸廓按 k（0—1）抬起，最多放大 5%。</summary>
    protected void ApplyBreathRise(float k)
    {
        var v = CprVictim;
        if (v == null || breathBaseScale == Vector3.zero) return;
        v.localScale = breathBaseScale * (1f + 0.05f * k);
    }

    /// <summary>胸廓回落：规范吹气先停 0.3 秒再落，短吹直接落。</summary>
    protected IEnumerator BreathFallRoutine(bool holdFirst)
    {
        var v = CprVictim;
        if (v == null || breathBaseScale == Vector3.zero) yield break;
        if (holdFirst) yield return new WaitForSecondsRealtime(0.3f);

        float from = breathRiseK;
        float dur = holdFirst ? 0.55f : 0.25f;
        float t = 0f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Lerp(from, 0f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / dur)));
            v.localScale = breathBaseScale * (1f + 0.05f * k);
            yield return null;
        }
        v.localScale = breathBaseScale;
        breathRiseK = 0f;
    }

    /// <summary>轻拍呼唤的喊话气泡：先喊「您好，请醒醒！」，再显示灰色旁白「没有反应」。</summary>
    protected IEnumerator JudgeBubbleRoutine()
    {
        if (cprBubble == null) { bubbleRoutine = null; yield break; }
        cprBubble.Show("您好，请醒醒！", VictimHeadWorld(), 1.2f);
        yield return new WaitForSecondsRealtime(1.2f);
        cprBubble.Show("……（没有反应）", VictimHeadWorld(), 1.4f, true);
        bubbleRoutine = null;
    }

    // ------------------------------------------------------------------ 手机弹窗滑入 / 滑出（两关共用）

    /// <summary>手机弹窗：外壳从下方略微放大滑入，关闭时缩回淡出。</summary>
    protected void ShowPhoneModal(bool show)
    {
        if (phoneModal == null) return;
        if (phoneSlideRoutine != null) { StopCoroutine(phoneSlideRoutine); phoneSlideRoutine = null; }
        if (!phoneModal.gameObject.activeSelf)
        {
            phoneModal.gameObject.SetActive(true);
            var shell0 = phoneModal.Find("手机外壳") as RectTransform;
            if (shell0 != null)
            {
                shell0.localScale = Vector3.one * 0.92f;
                var g0 = shell0.GetComponent<CanvasGroup>();
                if (g0 == null) g0 = shell0.gameObject.AddComponent<CanvasGroup>();
                g0.alpha = 0f;
            }
        }
        phoneSlideRoutine = StartCoroutine(PhoneSlideRoutine(show));
    }

    protected IEnumerator PhoneSlideRoutine(bool show)
    {
        var shell = phoneModal.Find("手机外壳") as RectTransform;
        CanvasGroup group = null;
        if (shell != null)
        {
            group = shell.GetComponent<CanvasGroup>();
            if (group == null) group = shell.gameObject.AddComponent<CanvasGroup>();
        }

        float dur = show ? 0.18f : 0.13f;
        float t = 0f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / dur);
            k = show ? Anim.OutCubic(k) : Anim.InCubic(k);
            if (shell != null)
            {
                shell.localScale = Vector3.LerpUnclamped(Vector3.one * 0.92f, Vector3.one, show ? k : 1f - k);
                if (group != null) group.alpha = show ? k : 1f - k;
            }
            yield return null;
        }

        if (show)
        {
            if (shell != null) shell.localScale = Vector3.one;
            if (group != null) group.alpha = 1f;
        }
        else
        {
            phoneModal.gameObject.SetActive(false);
        }
        phoneSlideRoutine = null;
    }

    protected void ClearBubbles()
    {
        if (callBubbles == null) return;
        for (int i = callBubbles.childCount - 1; i >= 0; i--)
            Destroy(callBubbles.GetChild(i).gameObject);
        callBubbleY = 0f;
    }
}
