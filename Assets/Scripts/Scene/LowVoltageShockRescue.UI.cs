using System;
using System.Collections;
using ClimbPole;
using UnityEngine;
using UnityEngine.UI;

/// <summary>UI 与手机通话界面（LowVoltageShockRescue 的 partial 实现）。</summary>
public partial class LowVoltageShockRescue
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
        t.lineSpacing = 1.12f;
        if (bold) t.fontStyle = FontStyle.Bold;
        return t;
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

        return new UIButton
        {
            rect = panel.rectTransform,
            button = btn,
            bg = panel,
            label = txt,
            group = group
        };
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
        var go = new GameObject("低压触电应急UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.transform.SetParent(transform, false);
        canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 80;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = ClimbPole.UIScale.Reference;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        canvasRect = (RectTransform)go.transform;

        viewLayer = Layer("氛围层", false);
        worldLayer = Layer("场景标记层", false);
        hudLayer = Layer("HUD层", true);
        toastLayer = Layer("提示层", false);
    }

    // ------------------------------------------------------------------ 总装
    void BuildUi()
    {
        BuildHud();
        BuildCprGuide();
        BuildToast();
        BuildHelp();
        BuildResult();
        BuildPhone();
    }

    void BuildHud()
    {
        // 左上任务卡（只留标题 + 一句话）
        var card = BoxStroked(hudLayer, "任务卡", PanelBg, PanelLine, 18, 2f);
        Place(card.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(28, -26), new Vector2(500, 126));

        var strip = Box(card.transform, "任务色条", Accent, 3);
        Place(strip.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(14, -18), new Vector2(5, 90));

        objectiveTitle = T(card.transform, "标题", "判断环境", 25, Ink, TextAnchor.MiddleLeft, true);
        Place(objectiveTitle.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(32, -18), new Vector2(440, 34));

        objectiveBody = T(card.transform, "说明", "", 17, Muted);
        objectiveBody.verticalOverflow = VerticalWrapMode.Overflow;
        Place(objectiveBody.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(32, -58), new Vector2(440, 54));

        // 右上功能按钮
        phoneBtn = MakeButton(hudLayer, "手机", 18, Accent, OpenPhone, false, 23);
        Place(phoneBtn.rect, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-28, -20), new Vector2(154, 48));
        phoneBtnLabel = phoneBtn.label;

        phoneDot = Circle(phoneBtn.rect, "来电红点", Bad, 24);
        Place(phoneDot.rectTransform, new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-11, -9), new Vector2(12, 12));

        helpBtn = MakeButton(hudLayer, "帮助", 15, Color.clear, OpenHelp, true, 20);
        Place(helpBtn.rect, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-192, -26), new Vector2(66, 36));

        resetBtn = MakeButton(hudLayer, "重置", 15, Color.clear, () => ResetAll(true, true), true, 20);
        Place(resetBtn.rect, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-266, -26), new Vector2(66, 36));

        // 常驻返回选关大厅（与右上功能按钮同排，放在最左侧）
        var backBtn = MakeButton(hudLayer, "返回选关", 16, Good, LevelExit.ToLevelSelect, false, 20);
        Place(backBtn.rect, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-386, -26), new Vector2(150, 36));
    }

    /// <summary>心肺复苏分步引导面板（与高压关同一外观）：挂右上角手机按钮下方。</summary>
    void BuildCprGuide()
    {
        cprPanel = CprPanel.Build(hudLayer, font, new Vector2(1, 1), new Vector2(-28, -92), 330f);
        cprPanel.onPrimary = CprPrimary;
        cprPanel.onSecondary = CprSecondary;
        cprBubble = CprSpeechBubble.Create(worldLayer, font);
        cprProgress = CprWorldProgress.Create(worldLayer, font);
    }

    /// <summary>场景内的复苏进度：跟随伤者身体，按压显示 12 / 30，吹气随按住时长涨。</summary>
    void UpdateCprProgress()
    {
        if (cprProgress == null) return;
        if (phase != Phase.Cpr || worker == null || workerSr == null) { cprProgress.Hide(); return; }

        Bounds b = workerSr.bounds;
        cprProgress.SetAnchor(new Vector3(b.center.x, b.max.y + 0.55f, worker.position.z));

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
    RectTransform BuildModalRoot(string name, float w, float h, out Image card,
        bool dimBlocks = true)
    {
        var root = UIKit.Node(canvas.transform, name);
        UIKit.Stretch(root, 0, 0, 0, 0);

        var dim = Raw(root, "遮罩", new Color(0.015f, 0.03f, 0.05f, 0.90f), dimBlocks);
        UIKit.Stretch(dim.rectTransform, 0, 0, 0, 0);

        card = BoxStroked(root, "面板", PanelBg, PanelLine, 26, 2f, true);
        Place(card.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(w, h));

        var glow = Raw(card.transform, "顶部高光", new Color(Accent.r, Accent.g, Accent.b, 0.8f));
        UIKit.Anchor(glow.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1),
            new Vector2(-w * 0.25f, -1), new Vector2(w * 0.25f, 1));

        root.gameObject.SetActive(false);
        return root;
    }

    // ------------------------------------------------------------------ 开场说明
    // ------------------------------------------------------------------ 帮助
    void BuildHelp()
    {
        Image card;
        helpModal = BuildModalRoot("帮助", 940, 660, out card);

        var title = T(card.transform, "标题", "安全操作要点", 32, Ink, TextAnchor.MiddleLeft, true);
        Place(title.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(44, -36), new Vector2(700, 44));

        var sub = T(card.transform, "副标题", "低压触电应急处理 · 正确顺序与严禁动作", 16, Muted);
        Place(sub.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(44, -82), new Vector2(700, 26));

        var left = Box(card.transform, "正确做法", new Color(Good.r, Good.g, Good.b, 0.08f), 16);
        Place(left.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(44, -126), new Vector2(420, 396));
        var leftTitle = T(left.transform, "栏目标题", "正确做法", 21, Good, TextAnchor.MiddleLeft, true);
        Place(leftTitle.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(22, -18), new Vector2(360, 30));
        var leftBody = T(left.transform, "条目",
            "1. 先观察、确认现场安全，再靠近\n\n" +
            "2. 点击漏电保护器闸柄，拉闸切断电源\n\n" +
            "3. 严禁徒手拉扯触电者或导线\n\n" +
            "4. 全程单手操作，避免形成回路\n\n" +
            "5. 勾住衣角，把伤者拖离带电区\n\n" +
            "6. 确认脱离电源后立即拨打 120\n\n" +
            "7. 判断意识、呼救、判断呼吸脉搏\n    30 次按压 + 2 次吹气 = 1 个循环，共做 " + CprSequence.CycleCount + " 个循环",
            16, Ink);
        leftBody.verticalOverflow = VerticalWrapMode.Overflow;
        Place(leftBody.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(22, -56), new Vector2(372, 320));

        var right = Box(card.transform, "严禁动作", new Color(Bad.r, Bad.g, Bad.b, 0.09f), 16);
        Place(right.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(480, -126), new Vector2(416, 396));
        var rightTitle = T(right.transform, "栏目标题", "严禁动作", 21, Bad, TextAnchor.MiddleLeft, true);
        Place(rightTitle.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(22, -18), new Vector2(360, 30));
        var rightBody = T(right.transform, "条目",
            "✕ 徒手拉拽触电者\n\n" +
            "✕ 双手同时接触伤者或金属\n\n" +
            "✕ 站在潮湿地面操作\n\n" +
            "✕ 直接触碰头部、手部皮肤\n\n" +
            "✕ 未切断电源就移动伤者\n\n" +
            "✕ 断电前拨打 120 后干等",
            16, UITheme.Hex("#F2A19A"));
        rightBody.verticalOverflow = VerticalWrapMode.Overflow;
        Place(rightBody.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(22, -56), new Vector2(372, 320));

        var tip = T(card.transform, "提示", "提示：木棒必须干燥；拖拽时只接触衣物，不接触皮肤。", 15, Warn);
        Place(tip.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(44, -542), new Vector2(852, 26));

        var close = MakeButton(card.transform, "知道了", 20, Accent, CloseHelp, false, 24);
        Place(close.rect, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 32), new Vector2(240, 54));
    }

    void OpenHelp()
    {
        if (helpModal != null) helpModal.gameObject.SetActive(true);
    }

    void CloseHelp()
    {
        if (helpModal != null) helpModal.gameObject.SetActive(false);
    }

    // ------------------------------------------------------------------ 结算
    void BuildResult()
    {
        Image card;
        resultModal = BuildModalRoot("结算", 820, 560, out card);

        var check = Circle(card.transform, "完成标记", new Color(Good.r, Good.g, Good.b, 0.16f), 128);
        Place(check.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -42), new Vector2(98, 98));
        var checkText = T(check.transform, "对勾", "✓", 50, Good, TextAnchor.MiddleCenter, true);
        UIKit.Stretch(checkText.rectTransform, 0, -4, 0, 0);

        var title = T(card.transform, "标题", "应急处置完成", 34, Ink, TextAnchor.MiddleCenter, true);
        Place(title.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -158), new Vector2(700, 44));

        resultStats = T(card.transform, "统计", "", 19, Muted, TextAnchor.MiddleCenter);
        Place(resultStats.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -214), new Vector2(700, 32));

        resultRating = T(card.transform, "评价", "", 25, Good, TextAnchor.MiddleCenter, true);
        Place(resultRating.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -258), new Vector2(700, 36));

        var note = T(card.transform, "复盘",
            "正确顺序：判断环境 → 拉闸断电 → 拖离带电区 → 拨打 120 → 心肺复苏\n" +
            "心肺复苏：判断意识 → 呼救 → 判断呼吸脉搏 → 30 次按压 → 开放气道 → 2 次吹气（30:2 × " + CprSequence.CycleCount + " 循环）。",
            15, Muted, TextAnchor.MiddleCenter);
        note.verticalOverflow = VerticalWrapMode.Overflow;
        Place(note.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -316), new Vector2(720, 70));

        var retry = MakeButton(card.transform, "重新练习", 21, Accent, () => ResetAll(true, true), false, 26);
        Place(retry.rect, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-220, 42), new Vector2(220, 58));

        var exit = MakeButton(card.transform, "返回选关", 21, Good, LevelExit.ToLevelSelect, false, 26);
        Place(exit.rect, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(10, 42), new Vector2(200, 58));

        var close = MakeButton(card.transform, "查看现场", 19, Color.clear,
            () => { if (resultModal != null) resultModal.gameObject.SetActive(false); }, true, 24);
        Place(close.rect, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(218, 42), new Vector2(200, 58));
    }

    // ------------------------------------------------------------------ 手机
    void BuildPhone()
    {
        Image dimCard;
        phoneModal = BuildModalRoot("手机", PhoneShell.Width, PhoneShell.Height, out dimCard);
        // 取消 BuildModalRoot 的默认大卡片，改用统一手机外壳（PhoneShell）
        dimCard.gameObject.SetActive(false);

        var screen = PhoneShell.Build(phoneModal, ClosePhone);

        BuildPhoneHome(screen);
        BuildPhoneDial(screen);
        BuildPhoneCall(screen);

        phoneModal.gameObject.SetActive(false);
    }

    void BuildPhoneHome(Transform screen)
    {
        phoneHomeRoot = UIKit.Node(screen, "拨号界面").gameObject;
        var rt = (RectTransform)phoneHomeRoot.transform;
        UIKit.Stretch(rt, 0, 0, 0, 0);

        var header = T(rt, "标题", "拨号", 27, ScreenInk, TextAnchor.MiddleLeft, true);
        Place(header.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(28, -78), new Vector2(320, 38));

        var sub = T(rt, "副标题", "输入电话号码", 13, ScreenSub);
        Place(sub.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(28, -114), new Vector2(320, 20));

        var numberBox = BoxStroked(rt, "号码栏", Color.white, ScreenLine, 16, 2f, true);
        Place(numberBox.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -148), new Vector2(334, 76));

        phoneNumberDisplay = T(rt, "号码", "请输入号码", 36, ScreenInk, TextAnchor.MiddleLeft, true);
        Place(phoneNumberDisplay.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(44, -158), new Vector2(220, 56));

        // 「删除」键：与高压关同一套做法（按下删一位，按住连续删）
        phoneDeleteKey = PhoneShell.DeleteKey(rt, DeletePhoneDigit);
        Place(phoneDeleteKey.rect, new Vector2(0, 1), new Vector2(0, 1), new Vector2(270, -160), new Vector2(68, 56));

        string[] keys = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "＊", "0", "＃" };
        for (int i = 0; i < keys.Length; i++)
        {
            int row = i / 3;
            int col = i % 3;
            string digit = keys[i];
            var key = PhoneShell.Key(rt, digit, () => AppendPhoneDigit(digit));
            Place(key.rect, new Vector2(0, 1), new Vector2(0, 1),
                new Vector2(24 + col * 118, -250 - row * 68), new Vector2(98, 58));
        }

        phoneCallKey = PhoneShell.Make(rt, "拨打", 20, Good, Color.clear, 29, OnDialCall, 10f, 4f, Color.white);
        Place(phoneCallKey.rect, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 112), new Vector2(210, 58));

        phoneHomeHint = T(rt, "提示", "", 12, ScreenSub, TextAnchor.MiddleCenter);
        phoneHomeHint.verticalOverflow = VerticalWrapMode.Overflow;
        Place(phoneHomeHint.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 54), new Vector2(330, 44));

        RefreshPhoneDialer();
    }

    void AppendPhoneDigit(string digit)
    {
        if (phoneNumber.Length >= 15) return;
        phoneNumber += digit;
        RefreshPhoneDialer();
    }

    void DeletePhoneDigit()
    {
        if (phoneNumber.Length == 0) return;
        phoneNumber = phoneNumber.Substring(0, phoneNumber.Length - 1);
        RefreshPhoneDialer();
    }

    void RefreshPhoneDialer()
    {
        bool hasNumber = !string.IsNullOrEmpty(phoneNumber);
        if (phoneNumberDisplay != null)
        {
            phoneNumberDisplay.text = hasNumber ? phoneNumber : "请输入号码";
            phoneNumberDisplay.color = hasNumber ? ScreenInk : ScreenSub;
        }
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

    /// <summary>拨号盘「拨打」回调：彩蛋表优先，然后才是演练内的有效号码。</summary>
    void OnDialCall()
    {
        if (string.IsNullOrEmpty(phoneNumber)) return;
        if (phase == Phase.Completed) return;

        // 彩蛋优先：911 / 110 / 119 / 10086 等游戏内号码
        if (PhoneShell.TryGetEgg(phoneNumber, out var egg))
        {
            StartEggCall(egg);
            return;
        }

        // 正常流程：120 是急救号码，95598 是本关通知停电的号码
        if (phoneNumber == "120")
        {
            StartEmergencyCall();
            return;
        }
        if (phoneNumber == "95598")
        {
            StartPowerCall();
            return;
        }

        ShowDialStatus("无法接通，请拨打 120", Bad);
    }

    void ShowDialStatus(string text, Color color)
    {
        if (phoneHomeHint != null)
        {
            phoneHomeHint.text = text;
            phoneHomeHint.color = color;
            phoneHintUntil = Time.unscaledTime + 3f;
        }
        ShowToast(text, color, 2.4f);
    }

    void StartPowerCall()
    {
        if (phase != Phase.CutPower)
        {
            ShowToast("当前不需要通知停电，请按步骤操作", Warn);
            return;
        }
        if (powerNotified)
        {
            ShowToast("停电申请已受理，请立即点击闸柄拉闸", Warn);
            return;
        }
        BeginCall(CallKind.Power);
    }

    void StartEmergencyCall()
    {
        if (phase != Phase.Call120)
        {
            ShowToast("先完成断电和脱离触电，再拨打 120", Warn);
            return;
        }
        if (called120)
        {
            ShowToast("120 已呼叫，请保持电话畅通", Good);
            return;
        }
        BeginCall(CallKind.Emergency);
    }

    void BeginCall(CallKind kind)
    {
        callKind = kind;
        callConnected = false;
        ShowPhoneDial(kind);
        if (dialRoutine != null) StopCoroutine(dialRoutine);
        dialRoutine = StartCoroutine(CallRoutine(kind));
    }

    /// <summary>彩蛋来电：只借用通话界面输出吐槽，不碰 called120 / phase。</summary>
    void StartEggCall(PhoneShell.EggEntry egg)
    {
        if (egg == null) return;
        callKind = CallKind.Egg;
        callConnected = false;
        if (phoneHomeRoot != null) phoneHomeRoot.SetActive(false);
        if (phoneDialRoot != null) phoneDialRoot.SetActive(false);
        if (phoneCallRoot != null) phoneCallRoot.SetActive(true);
        SetCallDisplay(egg.Caller, "?", "???", ScreenSub);
        if (callTimer != null) callTimer.text = "正在呼叫…";
        ClearBubbles();
        if (dialRoutine != null) StopCoroutine(dialRoutine);
        dialRoutine = StartCoroutine(EggConnectRoutine(egg));
    }

    IEnumerator EggConnectRoutine(PhoneShell.EggEntry egg)
    {
        float t = 0f;
        while (t < 1.2f)
        {
            t += Time.unscaledDeltaTime;
            if (callTimer != null)
                callTimer.text = "正在呼叫" + new string('.', 1 + (int)(t * 2.4f) % 3);
            yield return null;
        }
        if (callKind != CallKind.Egg) { dialRoutine = null; yield break; }

        callConnected = true;
        callStart = Time.unscaledTime;
        if (callTimer != null) callTimer.text = "00:00";
        ClearBubbles();
        AddBubble(phoneNumber, true);
        AddBubble(egg.Line, false);
        ShowToast("这通电话不能替代真实急救，真出事请用真电话拨 120", Warn, 4f);
        dialRoutine = null;
    }

    void BuildPhoneDial(Transform screen)
    {
        phoneDialRoot = UIKit.Node(screen, "拨号中").gameObject;
        var rt = (RectTransform)phoneDialRoot.transform;
        UIKit.Stretch(rt, 0, 0, 0, 0);

        var title = T(rt, "标题", "正在拨号", 20, ScreenInk, TextAnchor.MiddleCenter, true);
        Place(title.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -92), new Vector2(320, 30));

        dialNumber = T(rt, "号码", "95598", 40, ScreenInk, TextAnchor.MiddleCenter, true);
        Place(dialNumber.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -160), new Vector2(340, 56));

        dialStatus = T(rt, "状态", "正在呼叫…", 15, ScreenSub, TextAnchor.MiddleCenter);
        Place(dialStatus.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -216), new Vector2(320, 24));

        var ringBg = Circle(rt, "拨号盘", new Color(0.18f, 0.75f, 0.45f, 0.12f), 128);
        Place(ringBg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -10), new Vector2(132, 132));

        dialRing = UIKit.Node(ringBg.transform, "旋转环").gameObject.AddComponent<Image>();
        dialRing.sprite = SpriteFactory.Ring(128, 7, Color.white);
        dialRing.color = Good;
        dialRing.raycastTarget = false;
        UIKit.Stretch(dialRing.rectTransform, 8, 8, 8, 8);

        var callIcon = T(ringBg.transform, "电话", "☎", 42, Good, TextAnchor.MiddleCenter, true);
        UIKit.Stretch(callIcon.rectTransform, 0, 0, 0, 0);

        var tip = T(rt, "提示", "正在接通，请稍候…", 12, ScreenSub, TextAnchor.MiddleCenter);
        Place(tip.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 156), new Vector2(320, 22));

        var cancel = PhoneShell.Make(rt, "取消", 18, UITheme.Hex("#E2574C"), Color.clear, 26, CancelCall, 10f, 4f, Color.white);
        Place(cancel.rect, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 62), new Vector2(150, 50));

        phoneDialRoot.SetActive(false);
    }

    void BuildPhoneCall(Transform screen)
    {
        phoneCallRoot = UIKit.Node(screen, "通话中").gameObject;
        var rt = (RectTransform)phoneCallRoot.transform;
        UIKit.Stretch(rt, 0, 0, 0, 0);

        callHeader = T(rt, "通话对象", "供电服务 95598", 16, ScreenSub, TextAnchor.MiddleCenter);
        Place(callHeader.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -82), new Vector2(330, 24));

        var avatar = Circle(rt, "头像", new Color(Accent.r, Accent.g, Accent.b, 0.14f), 128);
        Place(avatar.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -120), new Vector2(92, 92));
        var avatarText = T(avatar.transform, "图标", "电", 34, Accent, TextAnchor.MiddleCenter, true);
        UIKit.Stretch(avatarText.rectTransform, 0, 0, 0, 0);

        var title = T(rt, "名称", "供电服务", 23, ScreenInk, TextAnchor.MiddleCenter, true);
        Place(title.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -222), new Vector2(320, 32));

        callTimer = T(rt, "计时", "00:00", 16, ScreenSub, TextAnchor.MiddleCenter);
        Place(callTimer.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -256), new Vector2(320, 26));

        callBubbles = UIKit.Node(rt, "对话");
        Place(callBubbles, new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -300), new Vector2(334, 372));

        var hang = PhoneShell.Make(rt, "挂断", 19, Bad, Color.clear, 26, EndCall, 10f, 4f, Color.white);
        Place(hang.rect, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 62), new Vector2(150, 50));

        phoneCallRoot.SetActive(false);
    }

    // ------------------------------------------------------------------ 手机流程
    void OpenPhone()
    {
        if (phase == Phase.Intro)
        {
            ShowToast("请先点击「开始处置」", Warn);
            return;
        }
        if (phase == Phase.Completed)
        {
            ShowToast("应急处置已完成，可重置后重新练习", Warn);
            return;
        }
        RebuildPhone();
        ShowPhoneModal(true);
        RefreshPhoneDialer();
        ShowPhoneHome();
        RefreshPhoneHint();
    }

    void RefreshPhoneHint()
    {
        if (phoneHomeHint == null) return;
        if (phase == Phase.CutPower)
            phoneHomeHint.text = "先切断现场电源，再靠近伤者。";
        else if (phase == Phase.Call120)
            phoneHomeHint.text = "请输入急救电话 120，再点击拨打。";
        else if (phase == Phase.Separate)
            phoneHomeHint.text = "先把伤者拖到安全区，再拨打 120。";
        else
            phoneHomeHint.text = "当前无需通话，请先完成现场处置。";
        phoneHomeHint.color = ScreenSub;
        phoneHintUntil = 0f;
    }

    /// <summary>
    /// 每次打开手机都重建拨号界面。
    /// 二次打开时旧界面会残留状态（按键不可点、旧层盖在新层上），重建最稳。
    /// </summary>
    void RebuildPhone()
    {
        if (phoneSlideRoutine != null) { StopCoroutine(phoneSlideRoutine); phoneSlideRoutine = null; }
        if (phoneModal != null) Destroy(phoneModal.gameObject);
        phoneNumber = "";
        BuildPhone();
    }

    void ClosePhone()
    {
        if (callConnected)
        {
            EndCall();
            return;
        }
        if (dialRoutine != null)
        {
            StopCoroutine(dialRoutine);
            dialRoutine = null;
        }
        callKind = CallKind.None;
        if (phoneModal != null) ShowPhoneModal(false);
    }

    void CancelCall()
    {
        if (dialRoutine != null)
        {
            StopCoroutine(dialRoutine);
            dialRoutine = null;
        }
        callKind = CallKind.None;
        callConnected = false;
        RefreshPhoneDialer();
        ShowPhoneHome();
    }

    void ShowPhoneHome()
    {
        if (phoneHomeRoot != null) phoneHomeRoot.SetActive(true);
        if (phoneDialRoot != null) phoneDialRoot.SetActive(false);
        if (phoneCallRoot != null) phoneCallRoot.SetActive(false);
    }

    void ShowPhoneDial(CallKind kind)
    {
        if (phoneHomeRoot != null) phoneHomeRoot.SetActive(false);
        if (phoneCallRoot != null) phoneCallRoot.SetActive(false);
        if (phoneDialRoot != null) phoneDialRoot.SetActive(true);
        if (dialNumber != null) dialNumber.text = kind == CallKind.Power ? "95598" : "120";
        if (dialStatus != null) dialStatus.text = "正在呼叫…";
    }

    void ShowPhoneCall(CallKind kind)
    {
        if (phoneHomeRoot != null) phoneHomeRoot.SetActive(false);
        if (phoneDialRoot != null) phoneDialRoot.SetActive(false);
        if (phoneCallRoot != null) phoneCallRoot.SetActive(true);

        bool power = kind == CallKind.Power;
        if (callTimer != null) callTimer.text = "00:00";
        SetCallDisplay(power ? "供电服务 95598" : "急救中心 120",
            power ? "电" : "＋", power ? "供电服务" : "急救中心", power ? Accent : Bad);
    }

    /// <summary>统一设置来电名、头像字与名称，正常来电和彩蛋来电共用。</summary>
    void SetCallDisplay(string header, string avatar, string name, Color avatarColor)
    {
        if (callHeader != null) callHeader.text = header;
        if (phoneCallRoot == null) return;
        var labels = phoneCallRoot.GetComponentsInChildren<Text>(true);
        for (int i = 0; i < labels.Length; i++)
        {
            if (labels[i] == null) continue;
            if (labels[i].name == "图标")
            {
                labels[i].text = avatar;
                labels[i].color = avatarColor;
            }
            else if (labels[i].name == "名称")
            {
                labels[i].text = name;
            }
        }
    }

    IEnumerator CallRoutine(CallKind kind)
    {
        bool power = kind == CallKind.Power;
        float t = 0f;
        while (t < 1.7f)
        {
            t += Time.unscaledDeltaTime;
            if (dialStatus != null)
                dialStatus.text = "正在呼叫" + new string('.', 1 + (int)(t * 2.2f) % 3);
            yield return null;
        }

        callConnected = true;
        callStart = Time.unscaledTime;
        ShowPhoneCall(kind);
        ClearBubbles();

        AddBubble(power ? "您好，这里是供电服务。" : "您好，120 急救中心。", false);
        yield return new WaitForSecondsRealtime(0.9f);

        if (!callConnected || callKind != kind) { dialRoutine = null; yield break; }
        AddBubble(power
            ? "现场有一名工人触电，请立即切断电源！"
            : "地点：配电实训室。一名工人触电，已脱离电源，请尽快派车。", true);
        yield return new WaitForSecondsRealtime(1.15f);

        if (!callConnected || callKind != kind) { dialRoutine = null; yield break; }
        AddBubble(power
            ? "已受理，正在远程断电，请保持电话畅通。"
            : "已登记，请保持电话畅通，救护车马上出发。", false);
        dialRoutine = null;
    }

    void ClearBubbles()
    {
        if (callBubbles == null) return;
        for (int i = callBubbles.childCount - 1; i >= 0; i--)
            Destroy(callBubbles.GetChild(i).gameObject);
        callBubbleY = 0f;
    }

    float callBubbleY;

    void AddBubble(string text, bool me)
    {
        if (callBubbles == null) return;
        float width = me ? 246f : 292f;
        int perLine = me ? 11 : 14;
        int lines = Mathf.Max(1, Mathf.CeilToInt(text.Length / (float)perLine));
        float height = lines * 23f + 22f;

        var bubble = Box(callBubbles, "气泡", me ? Accent : ScreenSoft, 15);
        bubble.rectTransform.anchorMin = bubble.rectTransform.anchorMax = new Vector2(me ? 1f : 0f, 1f);
        bubble.rectTransform.pivot = new Vector2(me ? 1f : 0f, 1f);
        bubble.rectTransform.anchoredPosition = new Vector2(me ? -2f : 2f, -callBubbleY);
        bubble.rectTransform.sizeDelta = new Vector2(width, height);

        var label = T(bubble.transform, "内容", text, 14, me ? Color.white : ScreenInk);
        label.verticalOverflow = VerticalWrapMode.Overflow;
        UIKit.Stretch(label.rectTransform, 14, 9, 14, 9);

        callBubbleY += height + 10f;
    }

    void EndCall()
    {
        if (dialRoutine != null)
        {
            StopCoroutine(dialRoutine);
            dialRoutine = null;
        }

        bool wasPower = callKind == CallKind.Power;
        bool wasEmergency = callKind == CallKind.Emergency;
        callKind = CallKind.None;
        callConnected = false;
        callStart = 0f;

        if (phoneModal != null) phoneModal.gameObject.SetActive(false);

        if (wasPower)
        {
            if (!powerNotified)
            {
                powerNotified = true;
                RefreshAll();
                ShowToast("停电申请已受理。立即点击闸柄拉闸", Good, 3.6f);
            }
            return;
        }

        if (wasEmergency && !called120)
        {
            BeginCprPhase();
        }
    }

    void UpdatePhone()
    {
        if (phoneModal == null || !phoneModal.gameObject.activeSelf) return;

        if (phoneHintUntil > 0f && Time.unscaledTime >= phoneHintUntil &&
            phoneHomeRoot != null && phoneHomeRoot.activeSelf)
            RefreshPhoneHint();

        if (dialRing != null && phoneDialRoot != null && phoneDialRoot.activeSelf)
            dialRing.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -Time.unscaledTime * 260f);

        if (callConnected && callTimer != null)
            callTimer.text = FormatTime(Time.unscaledTime - callStart);
    }
}
