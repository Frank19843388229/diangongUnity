using System;
using System.Collections;
using ClimbPole;
using UnityEngine;
using UnityEngine.UI;

/// <summary>高压关卡的 UI 与手机界面（partial 实现）。</summary>
public partial class HighVoltageShockRescue
{
    // ------------------------------------------------------------------ 基础小工具
    static void Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    Image Raw(Transform parent, string name, Color color, bool raycast = false)
    {
        var rt = UIKit.Node(parent, name);
        var img = rt.gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = raycast;
        return img;
    }

    Image Box(Transform parent, string name, Color color, int radius = 16, bool raycast = false)
    {
        var rt = UIKit.Node(parent, name);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = SpriteFactory.RoundedSlice(radius, Color.white);
        img.type = Image.Type.Sliced;
        img.color = color;
        img.raycastTarget = raycast;
        return img;
    }

    Image BoxStroked(Transform parent, string name, Color fill, Color stroke, int radius = 16,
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

    Image Circle(Transform parent, string name, Color color, int diameter = 64, bool raycast = false)
    {
        var rt = UIKit.Node(parent, name);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = SpriteFactory.Circle(diameter, Color.white);
        img.color = color;
        img.raycastTarget = raycast;
        return img;
    }

    Text T(Transform parent, string name, string text, int size, Color color,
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

    /// <summary>图片：保持比例、不挡点击（点击交给底下的按钮）。</summary>
    Image Pic(Transform parent, string name, Sprite sprite, Color color)
    {
        var rt = UIKit.Node(parent, name);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.preserveAspect = true;
        img.raycastTarget = false;
        return img;
    }

    /// <summary>底部护具图钉：手套 / 绝缘靴直接用实物图片表示，穿好后右上角亮起绿色对勾。</summary>
    class GearPill
    {
        public RectTransform root;
        public Image bg, icon, check;
        public CanvasGroup group;
        public Button button;

        public void SetWorn(bool worn)
        {
            if (check != null)
            {
                bool on = worn;
                if (check.gameObject.activeSelf != on) check.gameObject.SetActive(on);
            }
            if (icon != null) icon.color = worn ? new Color(1f, 1f, 1f, 0.62f) : Color.white;
        }
    }

    GearPill BuildGearPill(string name, float x, string art, Sprite fallback, Action onClick)
    {
        var root = UIKit.Node(hudLayer, name);
        Place(root, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(x, 146), new Vector2(132, 104));

        var bg = BoxStroked(root, "底", new Color(0.055f, 0.11f, 0.17f, 0.94f),
            new Color(0.36f, 0.51f, 0.64f, 0.75f), 28, 2f, true);
        UIKit.Stretch(bg.rectTransform, 0, 0, 0, 0);

        var btn = bg.gameObject.AddComponent<Button>();
        btn.targetGraphic = bg;
        var cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.07f, 1.07f, 1.07f, 1f);
        cb.pressedColor = new Color(0.84f, 0.84f, 0.84f, 1f);
        cb.selectedColor = Color.white;
        cb.disabledColor = new Color(0.65f, 0.65f, 0.65f, 1f);
        cb.fadeDuration = 0.08f;
        btn.colors = cb;
        if (onClick != null) btn.onClick.AddListener(() => onClick());

        Sprite sprite = SpriteFactory.Art(art);
        if (sprite == null) sprite = fallback;
        var icon = Pic(bg.transform, "图", sprite, Color.white);
        UIKit.Stretch(icon.rectTransform, 10, 4, 10, 4);

        var check = Circle(bg.transform, "完成", new Color(Good.r, Good.g, Good.b, 0.96f), 32);
        Place(check.rectTransform, new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-4, -4), new Vector2(32, 32));
        var tick = T(check.transform, "对勾", "✓", 18, Color.white, TextAnchor.MiddleCenter, true);
        UIKit.Stretch(tick.rectTransform, 0, -2, 0, 0);
        check.gameObject.SetActive(false);

        var group = root.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = true;
        group.interactable = true;

        return new GearPill { root = root, bg = bg, icon = icon, check = check, group = group, button = btn };
    }

    UIButton MakeButton(Transform parent, string label, int size, Color bg, Action onClick,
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

    RectTransform Layer(string name, bool interactive)
    {
        var rt = UIKit.Node(canvas.transform, name);
        UIKit.Stretch(rt, 0, 0, 0, 0);
        var group = rt.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = interactive;
        group.interactable = interactive;
        return rt;
    }

    // ------------------------------------------------------------------ 画布
    void BuildCanvas()
    {
        var go = new GameObject("高压触电应急UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.transform.SetParent(transform, false);
        canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 82;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = ClimbPole.UIScale.Reference;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        canvasRect = (RectTransform)go.transform;

        worldLayer = Layer("场景标记层", false);
        hudLayer = Layer("HUD层", true);
        wearFxLayer = Layer("第一人称穿戴层", false);
        toastLayer = Layer("提示层", false);
    }

    void BuildUi()
    {
        BuildHud();
        BuildWearBar();
        BuildToast();
        BuildHelp();
        BuildResult();
        BuildPhone();
        BuildCprPanel();
    }

    void BuildHud()
    {
        var card = BoxStroked(hudLayer, "任务卡", PanelBg, PanelLine, 18, 2f);
        Place(card.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(28, -26), new Vector2(510, 170));

        var strip = Box(card.transform, "任务色条", Accent, 3);
        Place(strip.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(14, -18), new Vector2(5, 132));

        objectiveTitle = T(card.transform, "标题", "通知停电", 25, Ink, TextAnchor.MiddleLeft, true);
        Place(objectiveTitle.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(32, -18), new Vector2(450, 34));

        objectiveBody = T(card.transform, "说明", "", 17, Muted);
        objectiveBody.verticalOverflow = VerticalWrapMode.Overflow;
        Place(objectiveBody.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(32, -56), new Vector2(452, 80));

        phoneBtn = MakeButton(hudLayer, "手机", 18, Accent, OpenPhone, false, 23);
        Place(phoneBtn.rect, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-28, -20), new Vector2(154, 48));
        phoneBtnLabel = phoneBtn.label;

        phoneDot = Circle(phoneBtn.rect, "来电红点", Bad, 24);
        Place(phoneDot.rectTransform, new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-11, -9), new Vector2(12, 12));

        helpBtn = MakeButton(hudLayer, "帮助", 15, Color.clear, () => { if (helpModal != null) helpModal.gameObject.SetActive(true); }, true, 20);
        Place(helpBtn.rect, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-192, -26), new Vector2(66, 36));

        resetBtn = MakeButton(hudLayer, "重置", 15, Color.clear, () => ResetAll(true), true, 20);
        Place(resetBtn.rect, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-266, -26), new Vector2(66, 36));

        // 常驻返回选关大厅（与右上功能按钮同排，放在最左侧）
        var backBtn = MakeButton(hudLayer, "返回选关", 16, Good, LevelExit.ToLevelSelect, false, 20);
        Place(backBtn.rect, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-386, -26), new Vector2(150, 36));
    }

    /// <summary>心肺复苏分步引导面板：挂在任务卡正下方，左侧柜体区域没有可交互物件。</summary>
    void BuildCprPanel()
    {
        cprPanel = CprPanel.Build(hudLayer, font, new Vector2(0, 1), new Vector2(28, -206), 510f);
        cprPanel.onPrimary = CprPrimary;
        cprPanel.onSecondary = CprSecondary;
        cprBubble = CprSpeechBubble.Create(worldLayer, font);
        cprProgress = CprWorldProgress.Create(worldLayer, font);
    }

    /// <summary>场景内的复苏进度：跟随伤者身体，按压显示 12 / 30，吹气随按住时长涨。</summary>
    void UpdateCprProgress()
    {
        if (cprProgress == null) return;
        if (phase != Phase.Cpr || victim == null || victimSr == null) { cprProgress.Hide(); return; }

        Bounds b = victimSr.bounds;
        cprProgress.SetAnchor(new Vector3(b.center.x, b.max.y + 0.55f, victim.position.z));

        if (cpr.Current == CprSequence.Step.Compress)
        {
            cprProgress.ShowCompress(cpr.Compressions, CprSequence.CompressionsPerCycle,
                "按压 " + cpr.Compressions + " / " + CprSequence.CompressionsPerCycle);
            return;
        }
        if (cpr.Current == CprSequence.Step.Breathe)
        {
            if (breathHolding)
            {
                float held = Time.unscaledTime - breathHeldAt;
                cprProgress.ShowBreath(held / CprSequence.BreathMinSeconds,
                    held > CprSequence.BreathMaxSeconds,
                    "吹气 " + held.ToString("0.0") + " 秒");
            }
            else
            {
                cprProgress.ShowBreath(0f, false, "按住伤者口鼻吹气");
            }
            return;
        }
        cprProgress.Hide();
    }

    // ------------------------------------------------------------------ 护具按钮（图片，不再写字）
    void BuildWearBar()
    {
        glovePill = BuildGearPill("护具·绝缘手套", -80f, "insulated_gloves",
            SpriteFactory.IconGloves(), WearGloves);
        bootPill = BuildGearPill("护具·绝缘靴", 80f, "insulated_shoes",
            SpriteFactory.IconShoes(), WearBoots);

        glovePill.root.gameObject.SetActive(false);
        bootPill.root.gameObject.SetActive(false);
    }

    // ------------------------------------------------------------------ 提示条
    void BuildToast()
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

    // ------------------------------------------------------------------ 弹窗框架
    RectTransform BuildModalRoot(string name, float w, float h, out Image card)
    {
        var root = UIKit.Node(canvas.transform, name);
        UIKit.Stretch(root, 0, 0, 0, 0);

        var dim = Raw(root, "遮罩", new Color(0.015f, 0.03f, 0.05f, 0.90f), true);
        UIKit.Stretch(dim.rectTransform, 0, 0, 0, 0);

        card = BoxStroked(root, "面板", PanelBg, PanelLine, 26, 2f, true);
        Place(card.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(w, h));

        var glow = Raw(card.transform, "顶部高光", new Color(Accent.r, Accent.g, Accent.b, 0.8f));
        UIKit.Anchor(glow.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1),
            new Vector2(-w * 0.25f, -1), new Vector2(w * 0.25f, 1));

        root.gameObject.SetActive(false);
        return root;
    }

    // ------------------------------------------------------------------ 帮助
    void BuildHelp()
    {
        Image card;
        helpModal = BuildModalRoot("帮助", 900, 600, out card);

        var title = T(card.transform, "标题", "高压触电脱离电源要点", 32, Ink, TextAnchor.MiddleLeft, true);
        Place(title.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(44, -34), new Vector2(700, 44));

        var sub = T(card.transform, "副标题", "高压与低压最大的区别：不能自己去拉开关", 16, Muted);
        Place(sub.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(44, -80), new Vector2(760, 26));

        var left = Box(card.transform, "正确做法", new Color(Good.r, Good.g, Good.b, 0.08f), 16);
        Place(left.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(44, -122), new Vector2(392, 360));
        var lt = T(left.transform, "栏目标题", "正确顺序", 21, Good, TextAnchor.MiddleLeft, true);
        Place(lt.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(22, -16), new Vector2(340, 30));
        var lb = T(left.transform, "条目",
            "1. 电话通知供电单位停电\n\n" +
            "2. 戴绝缘手套\n\n" +
            "3. 穿绝缘靴\n\n" +
            "4. 用电压等级相符的绝缘杆\n    使触电者脱离带电体\n\n" +
            "5. 拨打 120\n\n" +
            "6. 判断意识、呼救、判断呼吸脉搏\n    30 次按压 + 2 次吹气 = 1 个循环，共做 " + CprSequence.CycleCount + " 个循环",
            16, Ink);
        lb.verticalOverflow = VerticalWrapMode.Overflow;
        Place(lb.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(22, -54), new Vector2(346, 292));

        var right = Box(card.transform, "严禁动作", new Color(Bad.r, Bad.g, Bad.b, 0.09f), 16);
        Place(right.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(464, -122), new Vector2(392, 360));
        var rt2 = T(right.transform, "栏目标题", "严禁动作", 21, Bad, TextAnchor.MiddleLeft, true);
        Place(rt2.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(22, -16), new Vector2(340, 30));
        var rb = T(right.transform, "条目",
            "✕ 自行操作高压开关\n\n" +
            "✕ 未停电就靠近触电者\n\n" +
            "✕ 徒手或戴普通手套拉拽\n\n" +
            "✕ 用木棒、竹竿代替绝缘杆\n\n" +
            "✕ 接触伤者皮肤与伤口\n\n" +
            "✕ 站在积水或潮湿地面",
            16, UITheme.Hex("#F2A19A"));
        rb.verticalOverflow = VerticalWrapMode.Overflow;
        Place(rb.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(22, -54), new Vector2(346, 292));

        var tip = T(card.transform, "提示", "提示：绝缘杆使用前要检查是否受潮、破损，且必须在有效试验期内。", 15, Warn);
        Place(tip.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(44, -492), new Vector2(812, 26));

        var close = MakeButton(card.transform, "知道了", 20, Accent,
            () => { if (helpModal != null) helpModal.gameObject.SetActive(false); }, false, 24);
        Place(close.rect, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 30), new Vector2(240, 54));
    }

    // ------------------------------------------------------------------ 结算
    void BuildResult()
    {
        Image card;
        resultModal = BuildModalRoot("结算", 820, 552, out card);

        var check = Circle(card.transform, "完成标记", new Color(Good.r, Good.g, Good.b, 0.16f), 128);
        Place(check.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -42), new Vector2(98, 98));
        var checkText = T(check.transform, "对勾", "✓", 50, Good, TextAnchor.MiddleCenter, true);
        UIKit.Stretch(checkText.rectTransform, 0, -4, 0, 0);

        var title = T(card.transform, "标题", "高压触电处置完成", 34, Ink, TextAnchor.MiddleCenter, true);
        Place(title.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -156), new Vector2(700, 44));

        resultStats = T(card.transform, "统计", "", 19, Muted, TextAnchor.MiddleCenter);
        Place(resultStats.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -212), new Vector2(700, 32));

        resultRating = T(card.transform, "评价", "", 25, Good, TextAnchor.MiddleCenter, true);
        Place(resultRating.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -256), new Vector2(700, 36));

        var note = T(card.transform, "复盘",
            "正确顺序：通知停电 → 戴绝缘手套 → 穿绝缘靴 → 绝缘杆脱离 → 拨打 120 → 心肺复苏\n" +
            "心肺复苏：判断意识 → 呼救 → 判断呼吸脉搏 → 30 次按压 → 开放气道 → 2 次吹气（30:2 × " + CprSequence.CycleCount + " 循环）。",
            15, Muted, TextAnchor.MiddleCenter);
        note.verticalOverflow = VerticalWrapMode.Overflow;
        Place(note.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -312), new Vector2(720, 70));

        var retry = MakeButton(card.transform, "重新练习", 21, Accent, () => ResetAll(true), false, 26);
        Place(retry.rect, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-220, 40), new Vector2(220, 58));

        var exit = MakeButton(card.transform, "返回选关", 21, Good, LevelExit.ToLevelSelect, false, 26);
        Place(exit.rect, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(10, 40), new Vector2(200, 58));

        var close = MakeButton(card.transform, "查看现场", 19, Color.clear,
            () => { if (resultModal != null) resultModal.gameObject.SetActive(false); }, true, 24);
        Place(close.rect, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(218, 40), new Vector2(200, 58));
    }

    // ------------------------------------------------------------------ 手机
    void BuildPhone()
    {
        Image card;
        phoneModal = BuildModalRoot("手机", PhoneShell.Width, PhoneShell.Height, out card);
        // 不用弹窗默认的大卡片，改成和低压关完全一致的手机外壳（PhoneShell）
        card.gameObject.SetActive(false);

        var screen = PhoneShell.Build(phoneModal, ClosePhone);

        BuildPhoneHome(screen);
        BuildPhoneCall(screen);

        phoneModal.gameObject.SetActive(false);
    }

    void BuildPhoneHome(Transform screen)
    {
        phoneHomeRoot = UIKit.Node(screen, "拨号");
        UIKit.Stretch(phoneHomeRoot, 0, 0, 0, 0);

        var header = T(phoneHomeRoot, "标题", "拨号", 27, PhoneShell.Ink, TextAnchor.MiddleLeft, true);
        Place(header.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(28, -78), new Vector2(320, 38));

        var sub = T(phoneHomeRoot, "副标题", "输入电话号码", 13, PhoneShell.Sub);
        Place(sub.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(28, -114), new Vector2(320, 20));

        // 号码栏：显示用户输入的号码，右侧为「删除」键
        var numberBox = BoxStroked(phoneHomeRoot, "号码栏", Color.white, PhoneShell.Line, 16, 2f, true);
        Place(numberBox.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -148), new Vector2(334, 76));

        phoneNumberDisplay = T(numberBox.transform, "号码", "请输入号码", 36, PhoneShell.Ink, TextAnchor.MiddleLeft, true);
        Place(phoneNumberDisplay.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -10), new Vector2(220, 56));

        // 「删除」键与低压关同一套：按下删一位，按住连续删
        phoneDeleteKey = PhoneShell.DeleteKey(numberBox.transform, DeletePhoneDigit);
        Place(phoneDeleteKey.rect, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-8, 0), new Vector2(68, 56));

        // 3×4 键盘：1-9、＊ 0 ＃
        string[] keys = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "＊", "0", "＃" };
        for (int i = 0; i < keys.Length; i++)
        {
            int row = i / 3;
            int col = i % 3;
            string digit = keys[i];
            var key = PhoneShell.Key(phoneHomeRoot, digit, () => AppendPhoneDigit(digit));
            Place(key.rect, new Vector2(0, 1), new Vector2(0, 1),
                new Vector2(24 + col * 118, -250 - row * 68), new Vector2(98, 58));
        }

        phoneCallKey = PhoneShell.Make(phoneHomeRoot, "拨打", 20, Good, Color.clear, 29, DialCurrentNumber, 10f, 4f, Color.white);
        Place(phoneCallKey.rect, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 112), new Vector2(210, 58));

        phoneHomeHint = T(phoneHomeRoot, "提示", "", 12, PhoneShell.Sub, TextAnchor.MiddleCenter);
        phoneHomeHint.verticalOverflow = VerticalWrapMode.Overflow;
        Place(phoneHomeHint.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 54), new Vector2(330, 44));

        RefreshPhoneDialer();
    }

    void AppendPhoneDigit(string digit)
    {
        if (phoneNumber.Length >= 12) return;
        phoneNumber += digit;
        RefreshPhoneDialer();
    }

    void DeletePhoneDigit()
    {
        if (phoneNumber.Length == 0) return;
        phoneNumber = phoneNumber.Substring(0, phoneNumber.Length - 1);
        RefreshPhoneDialer();
    }

    /// <summary>号码栏文字、退格键与拨打键的可用状态随输入联动。</summary>
    void RefreshPhoneDialer()
    {
        bool hasNumber = !string.IsNullOrEmpty(phoneNumber);
        if (phoneNumberDisplay != null)
        {
            phoneNumberDisplay.text = hasNumber ? phoneNumber : "请输入号码";
            phoneNumberDisplay.color = hasNumber ? PhoneShell.Ink : PhoneShell.Sub;
        }
        if (phoneHomeRoot == null) return;
        if (phoneDeleteKey.button != null)
        {
            phoneDeleteKey.group.interactable = hasNumber;
            phoneDeleteKey.group.alpha = hasNumber ? 1f : 0.45f;
        }
        if (phoneCallKey.button != null)
        {
            phoneCallKey.group.interactable = hasNumber;
            phoneCallKey.group.alpha = hasNumber ? 1f : 0.45f;
        }
    }

    /// <summary>用户在拨号盘点「拨打」：彩蛋表优先，然后才是 95598 / 120。</summary>
    void DialCurrentNumber()
    {
        if (string.IsNullOrEmpty(phoneNumber)) return;
        if (PhoneShell.TryGetEgg(phoneNumber, out var egg))
        {
            StartEggCall(egg);
            return;
        }
        if (phoneNumber == "95598") StartCall(1);
        else if (phoneNumber == "120") StartCall(2);
        else ShowToast("「" + phoneNumber + "」无法接通，请核对号码后重拨", Warn, 2.2f);
    }

    /// <summary>彩蛋来电：只借用通话界面输出吐槽，不碰 called120 / phase。</summary>
    void StartEggCall(PhoneShell.EggEntry egg)
    {
        if (egg == null) return;
        activeEgg = egg;
        StartCall(3);
    }

    void BuildPhoneCall(Transform screen)
    {
        phoneCallRoot = UIKit.Node(screen, "通话中");
        UIKit.Stretch(phoneCallRoot, 0, 0, 0, 0);

        callHeader = T(phoneCallRoot, "通话对象", "供电服务 95598", 16, PhoneShell.Sub, TextAnchor.MiddleCenter);
        Place(callHeader.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -82), new Vector2(330, 24));

        var avatar = Circle(phoneCallRoot, "头像", new Color(Accent.r, Accent.g, Accent.b, 0.14f), 128);
        Place(avatar.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -120), new Vector2(92, 92));
        callAvatarText = T(avatar.transform, "图标", "电", 34, Accent, TextAnchor.MiddleCenter, true);
        UIKit.Stretch(callAvatarText.rectTransform, 0, 0, 0, 0);

        callStatus = T(phoneCallRoot, "状态", "正在呼叫…", 15, PhoneShell.Sub, TextAnchor.MiddleCenter);
        Place(callStatus.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -226), new Vector2(320, 26));

        callTimer = T(phoneCallRoot, "计时", "00:00", 16, PhoneShell.Sub, TextAnchor.MiddleCenter);
        Place(callTimer.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -256), new Vector2(320, 26));

        callBubbles = UIKit.Node(phoneCallRoot, "对话");
        Place(callBubbles, new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -300), new Vector2(334, 300));

        var hang = PhoneShell.Make(phoneCallRoot, "挂断", 19, Bad, Color.clear, 26, EndCall, 10f, 4f, Color.white);
        Place(hang.rect, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 62), new Vector2(150, 50));

        phoneCallRoot.gameObject.SetActive(false);
    }

    // ------------------------------------------------------------------ 手机流程
    void OpenPhone()
    {
        if (phase == Phase.Completed) { ShowToast("演练已完成，点「重置」重新开始", Warn); return; }
        RebuildPhone();
        ShowPhoneModal(true);
        ShowPhoneHome();
        if (phoneHomeHint != null)
        {
            if (phase == Phase.Notify) phoneHomeHint.text = "第一个电话打给供电单位 95598，不是 120。";
            else if (phase == Phase.Call120) phoneHomeHint.text = "请输入 120 拨打急救电话，等调度员指导。";
            else phoneHomeHint.text = "当前阶段无需通话，请先完成现场处置。";
        }
        if (phase == Phase.Wear || phase == Phase.Separate)
            ShowToast("电还没停？先打 95598 通知供电单位停电", Warn, 2.6f);
        else if (phase == Phase.Cpr)
            ShowToast("正在施救，按 120 调度员指导做心肺复苏", Accent, 2.6f);
    }

    void ClosePhone()
    {
        if (callConnected) { EndCall(); return; }
        if (callRoutine != null) { StopCoroutine(callRoutine); callRoutine = null; }
        callKind = 0;
        activeEgg = null;
        if (phoneModal != null) ShowPhoneModal(false);
    }

    void ShowPhoneHome()
    {
        if (phoneHomeRoot != null) phoneHomeRoot.gameObject.SetActive(true);
        if (phoneCallRoot != null) phoneCallRoot.gameObject.SetActive(false);
    }

    /// <summary>
    /// 每次打开手机都重建拨号界面。
    /// 二次打开时旧界面会残留状态（按键不可点、旧层盖在新层上），重建最稳：
    /// 新界面一定挂在最上层，所有按键都是全新的、可点的。
    /// </summary>
    void RebuildPhone()
    {
        if (phoneSlideRoutine != null) { StopCoroutine(phoneSlideRoutine); phoneSlideRoutine = null; }
        if (phoneModal != null) Destroy(phoneModal.gameObject);
        phoneNumber = "";
        BuildPhone();
    }

    void StartCall(int kind)
    {
        if (kind != 3) activeEgg = null;
        bool egg = kind == 3 && activeEgg != null;

        // 彩蛋不参与关卡推进，也不做阶段校验。
        if (egg)
        {
        }
        else if (kind == 1)
        {
            if (powerOff) { ShowToast("供电单位已确认停电", Good); return; }
            if (phase != Phase.Notify) { ShowToast("当前阶段无需再通知停电", Warn); return; }
        }
        else
        {
            if (phase != Phase.Call120) { ShowToast("先完成停电、护具和脱离，再拨打 120", Warn); return; }
            if (called120) { ShowToast("120 已呼叫，请保持电话畅通", Good); return; }
        }

        callKind = kind;
        callConnected = false;
        if (phoneHomeRoot != null) phoneHomeRoot.gameObject.SetActive(false);
        if (phoneCallRoot != null) phoneCallRoot.gameObject.SetActive(true);

        bool power = kind == 1;
        if (callHeader != null) callHeader.text = egg ? activeEgg.Caller : power ? "供电服务 95598" : "急救中心 120";
        if (callAvatarText != null) callAvatarText.text = egg ? "?" : power ? "电" : "急";
        if (callStatus != null) callStatus.text = egg ? "Connecting..." : "正在呼叫…";
        if (callTimer != null) callTimer.text = "00:00";
        ClearBubbles();

        if (callRoutine != null) StopCoroutine(callRoutine);
        callRoutine = StartCoroutine(CallRoutine(kind));
    }

    IEnumerator CallRoutine(int kind)
    {
        bool power = kind == 1;
        bool egg = kind == 3 && activeEgg != null;
        float t = 0f;
        while (t < (egg ? 1.0f : 1.6f))
        {
            t += Time.unscaledDeltaTime;
            if (callStatus != null)
                callStatus.text = egg
                    ? "Connecting" + new string('.', 1 + (int)(t * 2.4f) % 3)
                    : "正在接通" + new string('.', 1 + (int)(t * 2.4f) % 3);
            yield return null;
        }

        callConnected = true;
        callStart = Time.unscaledTime;
        if (callStatus != null) callStatus.text = egg ? "Connected" : "通话中";
        if (egg)
        {
            AddBubble(phoneNumber, true);
            AddBubble(activeEgg.Line, false);
            ShowToast("这通电话不能替代真实急救，真出事请用真电话拨 120", Warn, 4f);
            callRoutine = null;
            yield break;
        }
        AddBubble(power ? "您好，这里是大庆供电服务。" : "您好，120 急救中心。", false);
        yield return new WaitForSecondsRealtime(0.85f);
        if (!callConnected || callKind != kind) { callRoutine = null; yield break; }

        AddBubble(power
            ? "配电室有工人被高压电击，请立即停电！"
            : "高压配电室一人触电，已脱离带电体，请尽快派车。", true);
        yield return new WaitForSecondsRealtime(1.1f);
        if (!callConnected || callKind != kind) { callRoutine = null; yield break; }

        AddBubble(power
            ? "已受理，正在远程断开该线路，请勿靠近柜体。"
            : "已登记，请保持电话畅通，救护车已出发。", false);
        callRoutine = null;
    }

    void ClearBubbles()
    {
        if (callBubbles == null) return;
        for (int i = callBubbles.childCount - 1; i >= 0; i--)
            Destroy(callBubbles.GetChild(i).gameObject);
        callBubbleY = 0f;
    }

    void AddBubble(string text, bool me)
    {
        if (callBubbles == null) return;
        float width = me ? 240f : 292f;
        int perLine = me ? 11 : 14;
        int lines = Mathf.Max(1, Mathf.CeilToInt(text.Length / (float)perLine));
        float height = lines * 24f + 22f;

        var bubble = Box(callBubbles, "气泡", me ? PhoneShell.BubbleMe : PhoneShell.BubbleOther, 15);
        bubble.rectTransform.anchorMin = bubble.rectTransform.anchorMax = new Vector2(me ? 1f : 0f, 1f);
        bubble.rectTransform.pivot = new Vector2(me ? 1f : 0f, 1f);
        bubble.rectTransform.anchoredPosition = new Vector2(me ? -4f : 4f, -callBubbleY);
        bubble.rectTransform.sizeDelta = new Vector2(width, height);

        var label = T(bubble.transform, "内容", text, 15, me ? Color.white : PhoneShell.Ink);
        label.verticalOverflow = VerticalWrapMode.Overflow;
        UIKit.Stretch(label.rectTransform, 14, 8, 14, 8);

        callBubbleY += height + 10f;
    }

    void EndCall()
    {
        if (callRoutine != null) { StopCoroutine(callRoutine); callRoutine = null; }

        int was = callKind;
        callKind = 0;
        activeEgg = null;
        callConnected = false;
        if (phoneModal != null) phoneModal.gameObject.SetActive(false);
        phoneNumber = "";
        ShowPhoneHome();

        if (was == 1)
        {
            OnPowerOffConfirmed();
        }
        else if (was == 2)
        {
            if (!called120) BeginCprPhase();
        }
    }

    void UpdatePhoneTimer()
    {
        if (phoneModal == null || !phoneModal.gameObject.activeSelf) return;
        if (!callConnected || callTimer == null) return;
        callTimer.text = FormatTime(Time.unscaledTime - callStart);
    }

    // ------------------------------------------------------------------ 心肺复苏（流程逻辑在 CprSequence）
    void BeginCprPhase()
    {
        if (phase != Phase.Call120) return;
        called120 = true;
        cpr.Reset();
        cprStatus = "先判断意识：轻拍双肩、大声呼唤";
        cprLocked = false;
        phase = Phase.Cpr;
        RefreshAll();
        ShowToast("已呼叫 120。按调度员指导开始心肺复苏：先轻拍双肩、大声呼唤判断意识", Accent, 4.2f);
    }

    void RefreshCprGuide()
    {
        if (cprPanel == null || cprPanel.root == null) return;
        bool show = phase == Phase.Cpr;
        cprPanel.SetVisible(show);
        if (show) cprPanel.Refresh(cpr, cprStatus, cprLocked);
    }

    /// <summary>面板主按钮：按当前步骤分别处理（轻拍呼唤 / 呼救 / 判断脉搏 / 清理口腔 / 吹气）。</summary>
    void CprPrimary()
    {
        if (phase != Phase.Cpr || cprLocked || busy) return;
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
    void CprSecondary()
    {
        if (phase != Phase.Cpr || cprLocked || busy) return;
        if (cpr.Current == CprSequence.Step.Airway && cpr.TiltHead())
        {
            cprStatus = "仰头举颏完成：下颌、耳廓连线与地面垂直，气道已打开";
            ShowToast("气道已打开，开始人工呼吸", Good, 2f);
        }
        RefreshAll();
    }

    IEnumerator PulseCheckRoutine()
    {
        cprLocked = true;
        RefreshAll();
        float total = CprSequence.PulseCheckSeconds;
        float t = 0f;
        while (t < total)
        {
            t += Time.unscaledDeltaTime;
            cprStatus = "一听二看三感受 · 触摸颈动脉中… " + Mathf.Max(0, Mathf.CeilToInt(total - t)) + " 秒";
            RefreshCprGuide();
            yield return null;
        }
        cprLocked = false;
        cpr.PulseChecked();
        cprStatus = "无呼吸、无颈动脉搏动！立即胸外按压";
        ShowToast("无呼吸、无颈动脉搏动，立即胸外按压", Bad, 2.6f);
        RefreshAll();
        pulseRoutine = null;
    }

    // ------------------------------------------------------------------ 人工呼吸（按住吹气）

    /// <summary>按下主动作：开始吹气。按住越久胸廓抬得越高，1 秒到位。</summary>
    void CprBreathDown()
    {
        if (phase != Phase.Cpr || cprLocked || busy) return;
        if (cpr.Current != CprSequence.Step.Breathe) return;
        if (breathHolding || breathRoutine != null) return;

        breathHolding = true;
        breathHeldAt = Time.unscaledTime;
        breathRiseK = 0f;
        if (victim != null) breathBaseScale = victim.localScale;

        if (cprPanel != null)
        {
            cprPanel.SetBreathLabel("吹气中… 0.0 秒");
            cprPanel.SetStatus("第 " + (cpr.Breaths + 1) + " 次吹气：捏住鼻翼、包住口部，持续吹气 1 秒以上");
        }
        breathRoutine = StartCoroutine(BreatheHoldRoutine());
    }

    /// <summary>松手：结束吹气。这里先把按钮锁住，保证紧接着的 onClick 不会重复触发。</summary>
    void CprBreathUp()
    {
        if (!breathHolding) return;
        breathHolding = false;
        cprLocked = true;
    }

    IEnumerator BreatheHoldRoutine()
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
    void ApplyBreathRise(float k)
    {
        if (victim == null || breathBaseScale == Vector3.zero) return;
        victim.localScale = breathBaseScale * (1f + 0.05f * k);
    }

    /// <summary>胸廓回落：规范吹气先停 0.3 秒再落，短吹直接落。</summary>
    IEnumerator BreathFallRoutine(bool holdFirst)
    {
        if (victim == null || breathBaseScale == Vector3.zero) yield break;
        if (holdFirst) yield return new WaitForSecondsRealtime(0.3f);

        float from = breathRiseK;
        float dur = holdFirst ? 0.55f : 0.25f;
        float t = 0f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Lerp(from, 0f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / dur)));
            victim.localScale = breathBaseScale * (1f + 0.05f * k);
            yield return null;
        }
        victim.localScale = breathBaseScale;
        breathRiseK = 0f;
    }

    /// <summary>轻拍呼唤的喊话气泡：先喊「您好，请醒醒！」，再显示灰色旁白「没有反应」。</summary>
    IEnumerator JudgeBubbleRoutine()
    {
        if (cprBubble == null) { bubbleRoutine = null; yield break; }
        cprBubble.Show("您好，请醒醒！", VictimHeadWorld(), 1.2f);
        yield return new WaitForSecondsRealtime(1.2f);
        cprBubble.Show("……（没有反应）", VictimHeadWorld(), 1.4f, true);
        bubbleRoutine = null;
    }

    /// <summary>伤者平躺、头朝右：取包围盒右上方的头顶位置作为气泡锚点。</summary>
    Vector3 VictimHeadWorld()
    {
        if (victim == null) return Vector3.zero;
        if (victimSr != null && victimSr.sprite != null)
        {
            Bounds b = victimSr.bounds;
            return new Vector3(b.max.x - b.extents.x * 0.30f, b.max.y + 0.30f, victim.position.z);
        }
        return victim.position + new Vector3(0.8f, 1.2f, 0f);
    }

    /// <summary>按压步骤：点伤者胸腹部计一次按压，频率 100—120 次/分才计入 30 次。</summary>
    void OnChestClicked()
    {
        if (phase != Phase.Cpr || cprLocked) return;
        if (cpr.Current != CprSequence.Step.Compress)
        {
            ShowToast("先按左侧引导完成当前步骤", Warn, 1.4f);
            return;
        }

        var r = cpr.RegisterCompression(Time.unscaledTime);
        if (flashRoutine != null) StopCoroutine(flashRoutine);
        flashRoutine = StartCoroutine(CompressRoutine());

        if (r.cycleDone)
        {
            cprStatus = "30 次按压完成，点伤者口部开放气道";
            ShowToast("30 次按压完成：点伤者口部开放气道", Good, 2.2f);
            RefreshAll();
            return;
        }

        if (r.first)
            cprStatus = cpr.TotalCompressions <= 1 ? "开始按压，保持 100—120 次/分（约每秒 1.8 次）" : "节奏中断，重新计拍";
        else if (r.inBand) cprStatus = "频率 " + r.bpm + " 次/分，达标";
        else if (r.bpm < 95) cprStatus = "偏慢：" + r.bpm + " 次/分，加快到 100—120";
        else cprStatus = "偏快：" + r.bpm + " 次/分，放慢到 100—120";
        if (cprPanel != null) cprPanel.Refresh(cpr, cprStatus, cprLocked);
    }

    /// <summary>按压反馈：伤者短暂泛红 + 胸外按压手势下压回弹，同时用 busy 挡掉动画期间的重复点击。</summary>
    IEnumerator CompressRoutine()
    {
        busy = true;
        if (victimSr != null)
        {
            Color c = victimSr.color;
            victimSr.color = new Color(1f, 0.86f, 0.86f, c.a);
            yield return new WaitForSecondsRealtime(0.09f);
            if (victimSr != null) victimSr.color = c;
        }
        yield return CprHandPressRoutine();
        busy = false;
        flashRoutine = null;
    }
}
