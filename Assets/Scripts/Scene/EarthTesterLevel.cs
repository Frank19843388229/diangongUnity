using System.Collections;
using ClimbPole;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 接地电阻测试仪的关卡化表现：左侧任务清单 + 步骤进度 + 计时 / 失误统计 + 完成结算弹窗。
/// 由 EarthTesterSimulator 在运行时自动挂载；只有相机平移到该工位时才淡入，不干扰其他仪表模块。
/// </summary>
[DisallowMultipleComponent]
public class EarthTesterLevel : MonoBehaviour
{
    const int StepCount = 5;
    const float ShowMinCamX = 19f;
    const float CardW = 500f;
    const float CardH = 500f;
    const float RowH = 46f;
    const float RowGap = 7f;
    const float RowsTop = 176f;

    static readonly string[] StepLabels =
    {
        "检流计机械调零",
        "测试线接 A / B / C",
        "倍率旋至 ×100",
        "摇表至 120 r/min",
        "调平刻度盘，读取阻值",
    };

    static readonly string[] StepBodies =
    {
        "点击检流计表盘，确认指针指零",
        "红 E → A，黑 P → B，蓝 C → C",
        "点击倍率旋钮，转到 ×100 档",
        "点击摇柄开始，保持约 120 r/min",
        "转动大刻度盘，使检流计回零",
    };

    EarthTesterSimulator sim;
    Camera cam;
    RectTransform root;
    CanvasGroup group;
    Image progressFill;
    Text timerText, mistakeText, progressText;
    SceneStepCard stepCard;

    readonly Image[] rowBg = new Image[StepCount];
    readonly Image[] dotBg = new Image[StepCount];
    readonly Image[] checkMarks = new Image[StepCount];
    readonly Text[] dotLabels = new Text[StepCount];
    readonly Text[] rowLabels = new Text[StepCount];
    readonly Image[] activeBars = new Image[StepCount];
    readonly int[] rowState = new int[StepCount];

    GameObject resultRoot;
    CanvasGroup resultGroup;
    RectTransform resultCard;
    Text resultReading, resultJudge, resultNote, resultStats;

    Sprite rowSprite, rowActiveSprite, dotPending, dotActive, dotDone, checkSprite;

    bool crankLatched, resultShown, timerRunning;
    float timerStart, timerStop;
    int lastMistakes = -1, lastSeconds = -1, lastProgress = -1;
    float mistakeFlash;

    // ---------------------------------------------------------------- 绑定

    /// <summary>由 EarthTesterSimulator 创建后调用，搭建整套关卡 UI</summary>
    public void Bind(EarthTesterSimulator owner)
    {
        sim = owner;
        cam = Camera.main;

        rowSprite = SpriteFactory.RoundedSlice(4, UITheme.Row);
        rowActiveSprite = SpriteFactory.RoundedSlice(4, UITheme.RowActive);
        dotPending = SpriteFactory.Circle(40, UITheme.RowActive);
        dotActive = SpriteFactory.Circle(40, UITheme.Accent);
        dotDone = SpriteFactory.Circle(40, UITheme.Good);
        checkSprite = SpriteFactory.Check(30, Color.white);

        BuildCanvas();
        BuildTaskCard();
        BuildResult();
        stepCard = SceneStepCard.Create(transform, 250, 6);
        ResetLevel();
    }

    void BuildCanvas()
    {
        var go = new GameObject("接地电阻_关卡UI", typeof(RectTransform));
        go.transform.SetParent(transform, false);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 60;

        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = ClimbPole.UIScale.Reference;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();

        root = (RectTransform)go.transform;
        group = go.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;
    }

    // ---------------------------------------------------------------- 任务卡

    void BuildTaskCard()
    {
        var card = UIKit.PanelStroked(root, "任务卡", UITheme.Panel,
            new Color(0.24f, 0.48f, 0.76f, 0.55f), 4, 2f);
        // 放到右上角空白区：避开左上角的缩放标签和右上角“重置”开关，也不压住仪表本体
        UIKit.Anchor(card.rectTransform, new Vector2(1, 1), new Vector2(1, 1),
            new Vector2(-26f - CardW, -72f - CardH), new Vector2(-26f, -72f));

        // 关卡标签
        var chip = UIKit.Panel(card.transform, "关卡标签", UITheme.Accent, 2);
        UIKit.Anchor(chip.rectTransform, new Vector2(0, 1), new Vector2(0, 1),
            new Vector2(20, -50), new Vector2(138, -20));
        var chipLabel = UIKit.Label(chip.transform, "关卡 01", 18, Color.white, TextAnchor.MiddleCenter, true);
        UIKit.Stretch(chipLabel.rectTransform, 0, 0, 0, 0);

        var title = UIKit.Label(card.transform, "接地电阻测量", 34, UITheme.Text, TextAnchor.MiddleLeft, true);
        UIKit.Anchor(title.rectTransform, new Vector2(0, 1), new Vector2(1, 1),
            new Vector2(20, -100), new Vector2(-20, -56));

        var objective = UIKit.Label(card.transform,
            "任务：测出接地极阻值，判断是否满足静电接地 ≤100 Ω", 17, UITheme.Muted);
        UIKit.Anchor(objective.rectTransform, new Vector2(0, 1), new Vector2(1, 1),
            new Vector2(20, -148), new Vector2(-20, -102));

        // 进度条
        var barBg = UIKit.Panel(card.transform, "进度条", new Color(0.35f, 0.55f, 0.75f, 0.28f), 5);
        UIKit.Anchor(barBg.rectTransform, new Vector2(0, 1), new Vector2(1, 1),
            new Vector2(20, -170), new Vector2(-20, -160));

        var fillRt = UIKit.Node(barBg.transform, "进度");
        var fill = fillRt.gameObject.AddComponent<Image>();
        fill.sprite = SpriteFactory.Rounded(220, 20, 2, UITheme.AccentLight);
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = (int)Image.OriginHorizontal.Left;
        fill.fillAmount = 0f;
        fill.raycastTarget = false;
        UIKit.Stretch(fillRt, 1, 1, 1, 1);
        progressFill = fill;

        // 五个步骤
        for (int i = 0; i < StepCount; i++)
        {
            float top = RowsTop + i * (RowH + RowGap);
            var row = UIKit.Panel(card.transform, "步骤" + (i + 1), UITheme.Row, 4);
            UIKit.Anchor(row.rectTransform, new Vector2(0, 1), new Vector2(1, 1),
                new Vector2(16f, -top - RowH), new Vector2(-16f, -top));
            rowBg[i] = row;

            var bar = UIKit.Panel(row.transform, "当前", UITheme.AccentLight, 2);
            UIKit.Anchor(bar.rectTransform, new Vector2(0, 0), new Vector2(0, 1),
                new Vector2(0, 7), new Vector2(4, -7));
            activeBars[i] = bar;

            var dot = UIKit.Img(row.transform, "序号底", dotPending);
            UIKit.Anchor(dot.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f),
                new Vector2(14, -15), new Vector2(44, 15));
            dotBg[i] = dot;

            var num = UIKit.Label(dot.transform, (i + 1).ToString(), 19, Color.white,
                TextAnchor.MiddleCenter, true);
            UIKit.Stretch(num.rectTransform, 0, 0, 0, 0);
            dotLabels[i] = num;

            var tick = UIKit.Img(dot.transform, "勾", checkSprite);
            UIKit.Stretch(tick.rectTransform, 7, 7, 7, 7);
            tick.gameObject.SetActive(false);
            checkMarks[i] = tick;

            var label = UIKit.Label(row.transform, StepLabels[i], 21, UITheme.Muted);
            UIKit.Anchor(label.rectTransform, new Vector2(0, 0), new Vector2(1, 1),
                new Vector2(54, 4), new Vector2(-12, -4));
            rowLabels[i] = label;
        }

        // 底部统计
        timerText = UIKit.Label(card.transform, "用时 00:00", 19, UITheme.Muted, TextAnchor.MiddleLeft);
        UIKit.Anchor(timerText.rectTransform, new Vector2(0, 0), new Vector2(0, 0),
            new Vector2(20, 18), new Vector2(190, 54));

        mistakeText = UIKit.Label(card.transform, "失误 0", 19, UITheme.Muted, TextAnchor.MiddleCenter, true);
        UIKit.Anchor(mistakeText.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0),
            new Vector2(-90, 18), new Vector2(90, 54));

        progressText = UIKit.Label(card.transform, "完成 0 / 5", 19, UITheme.Muted, TextAnchor.MiddleRight);
        UIKit.Anchor(progressText.rectTransform, new Vector2(1, 0), new Vector2(1, 0),
            new Vector2(-180, 18), new Vector2(-20, 54));
    }

    // ---------------------------------------------------------------- 结算弹窗

    void BuildResult()
    {
        var result = UIKit.Node(root, "结算");
        UIKit.Stretch(result, 0, 0, 0, 0);
        resultRoot = result.gameObject;
        resultGroup = result.gameObject.AddComponent<CanvasGroup>();
        resultGroup.alpha = 0f;

        var dim = UIKit.Panel(result, "遮罩", new Color(0.02f, 0.05f, 0.08f, 0.78f), 0);
        UIKit.Stretch(dim.rectTransform, 0, 0, 0, 0);
        dim.raycastTarget = true;

        var card = UIKit.Panel(result, "结算卡", new Color(0.06f, 0.12f, 0.19f, 0.99f), 4);
        UIKit.Anchor(card.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(-430, -270), new Vector2(430, 270));
        resultCard = card.rectTransform;

        var icon = UIKit.Img(card.transform, "图标", SpriteFactory.Circle(128, UITheme.Warn));
        UIKit.Anchor(icon.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1),
            new Vector2(-48, -134), new Vector2(48, -38));
        var mark = UIKit.Label(icon.transform, "!", 54, new Color(0.10f, 0.15f, 0.20f, 1f),
            TextAnchor.MiddleCenter, true);
        UIKit.Stretch(mark.rectTransform, 0, 0, 0, 0);

        var title = UIKit.Label(card.transform, "接地电阻测量 · 完成", 34, UITheme.Text,
            TextAnchor.MiddleCenter, true);
        UIKit.Anchor(title.rectTransform, new Vector2(0, 1), new Vector2(1, 1),
            new Vector2(40, -196), new Vector2(-40, -146));

        resultReading = UIKit.Label(card.transform, "", 44, UITheme.AccentLight,
            TextAnchor.MiddleCenter, true);
        UIKit.Anchor(resultReading.rectTransform, new Vector2(0, 1), new Vector2(1, 1),
            new Vector2(40, -256), new Vector2(-40, -202));

        resultJudge = UIKit.Label(card.transform, "", 32, UITheme.Bad, TextAnchor.MiddleCenter, true);
        UIKit.Anchor(resultJudge.rectTransform, new Vector2(0, 1), new Vector2(1, 1),
            new Vector2(40, -306), new Vector2(-40, -260));

        resultNote = UIKit.Label(card.transform, "", 20, UITheme.Muted, TextAnchor.MiddleCenter);
        UIKit.Anchor(resultNote.rectTransform, new Vector2(0, 1), new Vector2(1, 1),
            new Vector2(40, -344), new Vector2(-40, -310));

        resultStats = UIKit.Label(card.transform, "", 22, UITheme.Text, TextAnchor.MiddleCenter);
        UIKit.Anchor(resultStats.rectTransform, new Vector2(0, 1), new Vector2(1, 1),
            new Vector2(40, -400), new Vector2(-40, -352));

        var btnRow = UIKit.Node(card.transform, "按钮");
        UIKit.Anchor(btnRow, new Vector2(0, 0), new Vector2(1, 0),
            new Vector2(80, 36), new Vector2(-80, 116));
        var layout = btnRow.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 24f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = false;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = false;

        var again = UIKit.Button(btnRow, "再测一次", 24, UITheme.Accent, Retake, ButtonStyle.Primary, 4);
        again.rect.sizeDelta = new Vector2(210, 80);

        var exit = UIKit.Button(btnRow, "返回选关", 24, UITheme.Good, LevelExit.ToLevelSelect, ButtonStyle.Primary, 4);
        exit.rect.sizeDelta = new Vector2(210, 80);

        var close = UIKit.Button(btnRow, "关闭", 24, UITheme.Accent, CloseResult, ButtonStyle.Ghost, 4);
        close.rect.sizeDelta = new Vector2(210, 80);

        resultRoot.SetActive(false);
    }

    // ---------------------------------------------------------------- 每帧

    void Update()
    {
        if (sim == null || group == null || rowBg[0] == null || progressFill == null) return;
        if (cam == null) cam = Camera.main;

        bool near = cam != null && cam.transform.position.x >= ShowMinCamX;
        group.alpha = Mathf.MoveTowards(group.alpha, near ? 1f : 0f, Time.unscaledDeltaTime * 4f);
        bool visible = group.alpha > 0.85f;
        group.blocksRaycasts = visible;
        group.interactable = visible;
        if (group.alpha <= 0.001f) return;

        UpdateTimer();
        UpdateSteps();
        UpdateStats();

        if (sim.Completed) ShowResult();
    }

    void UpdateTimer()
    {
        if (timerRunning || resultShown) return;
        if (sim.ZeroChecked || sim.WiredNow || sim.GearCorrect || sim.CrankOn || sim.DialNow > 0.001f)
        {
            timerRunning = true;
            timerStart = Time.unscaledTime;
            timerStop = 0f;
        }
    }

    void UpdateSteps()
    {
        if (!crankLatched && sim.CrankOn && sim.RpmNow >= 90f) crankLatched = true;

        bool[] done =
        {
            sim.ZeroChecked,
            sim.WiredNow,
            sim.GearCorrect,
            crankLatched,
            sim.Completed
        };

        int completed = 0;
        int current = -1;
        for (int i = 0; i < StepCount; i++)
        {
            if (done[i]) completed++;
            else if (current < 0) current = i;
            ApplyRow(i, done[i] ? 2 : (i == current ? 1 : 0));
        }

        if (stepCard != null)
        {
            bool allDone = current < 0;
            int active = Mathf.Clamp(current, 0, StepCount - 1);
            string step = allDone ? "完成" : (current + 1) + " / " + StepCount;
            string title = allDone ? "接地电阻测量完成" : StepLabels[current];
            string body = allDone
                ? "阻值 " + sim.FinalReading.ToString("0") + " Ω，静电接地 ≤100 Ω"
                : StepBodies[current];
            Color color = allDone
                ? (sim.FinalReading <= 100f ? UITheme.Good : UITheme.Bad)
                : UITheme.Accent;
            stepCard.Show(active, step, title, body, color, StepCount);
        }

        float target = completed / (float)StepCount;
        progressFill.fillAmount = Mathf.MoveTowards(progressFill.fillAmount, target,
            Time.unscaledDeltaTime * 2f);

        if (completed != lastProgress)
        {
            lastProgress = completed;
            progressText.text = "完成 " + completed + " / " + StepCount;
        }
    }

    void ApplyRow(int i, int state)
    {
        if (rowBg[i] == null || dotBg[i] == null || checkMarks[i] == null ||
            dotLabels[i] == null || rowLabels[i] == null || activeBars[i] == null) return;
        if (rowState[i] == state) return;
        rowState[i] = state;

        bool done = state == 2;
        bool active = state == 1;
        rowBg[i].sprite = active ? rowActiveSprite : rowSprite;
        dotBg[i].sprite = done ? dotDone : (active ? dotActive : dotPending);
        checkMarks[i].gameObject.SetActive(done);
        dotLabels[i].gameObject.SetActive(!done);
        rowLabels[i].color = active ? UITheme.Text : UITheme.Muted;
        rowLabels[i].fontStyle = active ? FontStyle.Bold : FontStyle.Normal;
        activeBars[i].gameObject.SetActive(active);
    }

    void UpdateStats()
    {
        int seconds = Mathf.FloorToInt(Elapsed);
        if (seconds != lastSeconds)
        {
            lastSeconds = seconds;
            timerText.text = "用时 " + Clock(seconds);
        }

        if (sim.MistakeCount != lastMistakes)
        {
            lastMistakes = sim.MistakeCount;
            mistakeText.text = "失误 " + lastMistakes;
            if (lastMistakes > 0) mistakeFlash = 1f;
        }
        mistakeText.color = lastMistakes > 0 ? UITheme.Bad : UITheme.Muted;

        if (mistakeFlash > 0f)
        {
            mistakeFlash = Mathf.Max(0f, mistakeFlash - Time.unscaledDeltaTime * 3f);
            mistakeText.rectTransform.localScale = Vector3.one * (1f + 0.25f * mistakeFlash);
        }
        else if (mistakeText.rectTransform.localScale != Vector3.one)
        {
            mistakeText.rectTransform.localScale = Vector3.one;
        }
    }

    // ---------------------------------------------------------------- 结算

    void ShowResult()
    {
        if (resultShown) return;
        resultShown = true;
        if (stepCard != null) stepCard.gameObject.SetActive(false);
        if (timerRunning && timerStop <= 0f) timerStop = Time.unscaledTime;

        int seconds = Mathf.FloorToInt(Elapsed);
        int mistakes = sim.MistakeCount;
        int score = Mathf.Clamp(100 - mistakes * 10 - Mathf.Max(0, (seconds - 120) / 15) * 3, 0, 100);
        float reading = sim.FinalReading;

        resultReading.text = sim.FinalDialValue.ToString("0.0") + " × " +
                             sim.FinalMultiplier.ToString("0") + " = " +
                             reading.ToString("0") + " Ω";

        bool qualified = reading <= 100f;
        resultJudge.text = qualified ? "判定：合格" : "判定：不合格";
        resultJudge.color = qualified ? UITheme.Good : UITheme.Bad;
        resultNote.text = qualified
            ? "静电接地要求 ≤ 100 Ω，本次测量阻值达标"
            : "静电接地要求 ≤ 100 Ω，本次测量阻值超标";
        resultStats.text = "用时 " + Clock(seconds) + "　　失误 " + mistakes + " 次　　评分 " + score;

        resultRoot.SetActive(true);
        resultGroup.alpha = 0f;
        resultCard.localScale = Vector3.one * 0.94f;
        StartCoroutine(PlayResult());
    }

    IEnumerator PlayResult()
    {
        float t = 0f;
        while (t < 0.22f)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / 0.22f);
            resultGroup.alpha = k;
            resultCard.localScale = Vector3.one * Mathf.Lerp(0.94f, 1f, k);
            yield return null;
        }
        resultGroup.alpha = 1f;
        resultCard.localScale = Vector3.one;
    }

    void Retake()
    {
        if (sim == null) return;
        sim.ResetFlow();   // ResetFlow 内会回调 ResetLevel，关闭弹窗并清空计时
    }

    void CloseResult()
    {
        if (resultRoot != null) resultRoot.SetActive(false);
    }

    // ---------------------------------------------------------------- 重置

    /// <summary>由 EarthTesterSimulator.ResetFlow 调用：关闭弹窗、清空计时与步骤状态</summary>
    public void ResetLevel()
    {
        crankLatched = false;
        resultShown = false;
        timerRunning = false;
        timerStart = 0f;
        timerStop = 0f;
        lastMistakes = -1;
        lastSeconds = -1;
        lastProgress = -1;
        mistakeFlash = 0f;

        if (rowBg[0] == null || progressFill == null) return;

        if (resultRoot != null) resultRoot.SetActive(false);
        if (stepCard != null) stepCard.gameObject.SetActive(true);
        stepCard?.Reopen();
        if (progressFill != null) progressFill.fillAmount = 0f;
        if (mistakeText != null) mistakeText.rectTransform.localScale = Vector3.one;
        for (int i = 0; i < StepCount; i++) rowState[i] = -1;

        if (sim != null)
        {
            UpdateSteps();
            UpdateStats();
        }
    }

    // ---------------------------------------------------------------- 工具

    float Elapsed
    {
        get
        {
            if (!timerRunning) return 0f;
            return Mathf.Max(0f, (timerStop > 0f ? timerStop : Time.unscaledTime) - timerStart);
        }
    }

    static string Clock(int seconds)
    {
        return (seconds / 60).ToString("00") + ":" + (seconds % 60).ToString("00");
    }
}
