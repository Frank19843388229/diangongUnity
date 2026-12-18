using ClimbPole;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 漏电保护测试的"用前调整"三步引导：
/// ① 测试仪从手动档（MT）切到自动档（AT）；
/// ② 给漏电保护器合闸；
/// ③ 接线：红夹接火线（左上端子），黑夹接零线（右上端子 N）。
/// 前两步靠点击完成，第三步靠拖动两根测试线的接线夹完成；
/// 测试仪放大检视时点 AT/MT 不会误触发缩回（通过 TapInspectDrag.ClickBlocker）。
/// </summary>
[DisallowMultipleComponent]
public class LeakTesterSetupFlow : MonoBehaviour
{
    public enum Step { Mode, Breaker, Wiring, Done }

    [Header("场景引用（留空按名字自动找）")]
    public SpriteRenderer tester;
    public SpriteRenderer protector;
    [Tooltip("红色测试线的接线夹")]
    public ProbeDrag2D redClip;
    [Tooltip("黑色测试线的接线夹")]
    public ProbeDrag2D blackClip;

    [Header("测试仪按钮（图内归一化坐标，左下为原点）")]
    public Vector2 atPoint = new Vector2(0.491f, 0.520f);
    public Vector2 mtPoint = new Vector2(0.491f, 0.320f);
    [Tooltip("按钮热区半径（占测试仪图宽的百分比）")]
    [Range(0.02f, 0.3f)] public float buttonRadius = 0.26f;

    [Header("漏电保护器（图内归一化坐标）")]
    public Vector2 leverPoint = new Vector2(0.168f, 0.326f);
    [Tooltip("手柄热区半径（占漏保图宽的百分比）")]
    [Range(0.02f, 0.4f)] public float leverRadius = 0.22f;
    [Tooltip("火线端子（左上）")]
    public Vector2 livePoint = new Vector2(0.237f, 0.907f);
    [Tooltip("零线端子（右上，印有 N）")]
    public Vector2 neutralPoint = new Vector2(0.710f, 0.907f);
    [Tooltip("端子吸附半径（占漏保图宽的百分比）。端子在漏保顶部、贴近屏幕上边缘，" +
             "接线夹受贴边限制最高只能到端子下方一点，半径过小会怎么拖都判不上")]
    [Range(0.02f, 0.4f)] public float terminalRadius = 0.30f;
    [Tooltip("还没走到接线步骤时也显示火线/零线端子标记（接线步骤会变大强调）")]
    public bool showTerminalsAlways = true;
    [Tooltip("蓝色手柄（独立精灵，合闸时上滑；留空按名字自动找）")]
    public Transform breakerHandle;
    [Tooltip("合闸时手柄上滑的距离（父物体本地单位，100 像素 = 1）")]
    public float handleTravel = 1.2f;
    [Tooltip("蓝色复位按钮（独立精灵，跳闸弹出、点击按回；留空按名字自动找）")]
    public Transform breakerButton;
    [Tooltip("按钮弹出时下移的距离（父物体本地单位）")]
    public float buttonTravel = 0.45f;
    [Tooltip("测试仪 TEST 键（图内归一化坐标）")]
    public Vector2 testPoint = new Vector2(0.499f, 0.420f);
    [Tooltip("模拟漏电流读数（mA）")]
    public float tripCurrentMa = 30.0f;
    [Tooltip("模拟跳闸时间（秒）")]
    public float tripSeconds = 0.025f;

    [Header("过关判定")]
    [Tooltip("额定剩余动作电流（mA）：实测跳闸电流不大于它才算动作电流合格")]
    public float ratedMa = 30f;
    [Tooltip("允许的最长动作时间（秒）：30mA 漏保按 GB/T 16916.1 取 0.1s")]
    public float maxTripSeconds = 0.10f;

    [Header("提示")]
    [Tooltip("进入场景后延迟多久弹第一步提示（避开万用表开场提示）")]
    public float startHintDelay = 4.2f;

    [Header("结算")]
    [Tooltip("本关在关卡选择里的序号（0 起）：切到别的关卡时收起结算卡")]
    public int levelIndex = 1;
    [Tooltip("结算卡画布排序值：盖住场景与步骤卡，低于关卡侧栏（330）")]
    public int resultSortingOrder = 320;

    public Step CurrentStep => step;
    public bool IsAutoMode => autoMode;
    public bool BreakerClosed => breakerClosed;
    /// <summary>本关是否已完成一次漏电保护测试（跳闸并给出结论）</summary>
    public bool IsCompleted => completed;
    /// <summary>测试结论：动作电流与动作时间都在限值内</summary>
    public bool TestPassed => passed;
    public bool TripCurrentOk => tripCurrentMa <= ratedMa + 0.01f;
    public bool TripTimeOk => tripSeconds <= maxTripSeconds + 1e-4f;

    Step step = Step.Mode;
    bool autoMode;
    bool breakerClosed;
    bool reversedHinted;
    bool orderHinted;
    bool hintShown;
    SceneToast toast;

    // 同一个状态下的重复操作只提示一次：状态推进时清空，避免反复刷屏
    readonly System.Collections.Generic.HashSet<string> hintedKeys = new System.Collections.Generic.HashSet<string>();
    Step lastStep;
    int lastRunState;
    bool stateTracked;

    SpriteRenderer dotLive, dotNeutral, dotReset;
    SpriteRenderer guideRing;            // 瞎点引导圈：连续点空后在当前步骤目标处脉动提示
    TapInspectDrag testerInspector;      // 测试仪上的放大检视（流程期间禁用，防止瞎点被圈进去出不来）
    int missedTaps;                      // 连续未命中任何热区的点击数
    float lastMissTime;
    float guideUntil;
    Vector3 guidePos;
    Step guideStep = Step.Done;
    Vector3? redSnapTarget, blackSnapTarget;   // 磁吸：松手落在端子附近时自动吸上
    Vector3 redSnapFrom, blackSnapFrom;
    float redSnapT, blackSnapT;
    Vector3 handleHome;
    Vector3 buttonHome;
    Vector3 redClipHome, blackClipHome;
    bool clipHomeCaptured;
    int tripCount;                // 跳闸过几次
    bool buttonPopped;
    bool completed;               // 已经出过一次测试结论（过关判定已给出）
    bool passed;                  // 结论：合格
    int runState;                 // 0 待机 1 测试中 2 已跳闸
    float runT;
    TextMesh lcdMain, lcdSub;
    SpriteRenderer lcdBg;
    SpriteRenderer keyAt, keyTest, keyMt;
    TextMesh keyAtLabel, keyTestLabel, keyMtLabel;
    SceneStepCard stepCard;
    static Sprite circleSprite;

    // 结算卡：跳闸出结论后弹出，给读数、判定和「再测一次 / 下一关」
    RectTransform resultRoot;
    Text resultTitle, resultReading, resultLimit, resultNote;
    LevelModeController levelMode;
    // 标记统一画在贴图、测试线夹、表笔之上，避免被挡住看不见
    const int MarkerOrder = 30;

    void OnEnable()
    {
        TapInspectDrag.ClickBlocker = IsPointerOverTesterButton;
    }

    void OnDisable()
    {
        if (TapInspectDrag.ClickBlocker == (System.Func<Vector2, bool>)IsPointerOverTesterButton)
            TapInspectDrag.ClickBlocker = null;
    }

    void Start()
    {
        FindRefs();
        BuildKeyButtons();
        BuildMarkers();
        BuildGuideRing();
        BuildLcd();
        BuildHintCard();
        BuildResultCard();
        if (tester != null) testerInspector = tester.GetComponent<TapInspectDrag>();
        if (breakerHandle != null) handleHome = breakerHandle.localPosition;
        if (breakerButton != null) buttonHome = breakerButton.localPosition;
        CaptureClipHome();
    }

    /// <summary>记住两根测试线夹的开场位置，重置时放回原处</summary>
    void CaptureClipHome()
    {
        if (clipHomeCaptured) return;
        if (redClip != null) redClipHome = redClip.transform.position;
        if (blackClip != null) blackClipHome = blackClip.transform.position;
        clipHomeCaptured = true;
    }

    void FindRefs()
    {
        if (tester == null)
        {
            var go = GameObject.Find("漏电保护测试仪_抠图_0");
            if (go != null) tester = go.GetComponent<SpriteRenderer>();
        }
        if (protector == null)
        {
            var go = GameObject.Find("漏电保护器_AI正面_透明_0");
            if (go != null) protector = go.GetComponent<SpriteRenderer>();
        }
        if (redClip == null)
        {
            var go = GameObject.Find("漏保测试线_红_接线夹");
            if (go != null) redClip = go.GetComponent<ProbeDrag2D>();
        }
        if (blackClip == null)
        {
            var go = GameObject.Find("漏保测试线_黑_接线夹");
            if (go != null) blackClip = go.GetComponent<ProbeDrag2D>();
        }
        if (breakerHandle == null)
        {
            var go = GameObject.Find("漏电保护器_手柄");
            if (go != null) breakerHandle = go.transform;
        }
        if (breakerButton == null)
        {
            var go = GameObject.Find("漏电保护器_按钮");
            if (go != null) breakerButton = go.transform;
        }
    }

    void Update()
    {
        if (tester == null || protector == null) return;

        // 状态推进时清掉"只提示一次"的记录，新一轮操作可以再给提示
        if (!stateTracked || lastStep != step || lastRunState != runState)
        {
            stateTracked = true;
            lastStep = step;
            lastRunState = runState;
            hintedKeys.Clear();
        }

        LockClipsDuringTest();
        RefreshMarkers();
        RefreshKeyButtons();
        AnimateHandle();
        AnimateButton();
        HandleClicks();
        UpdateSnap();
        UpdateGuide();
        RunTest();
        CheckWiring();
        RevertWiringIfBroken();

        // 流程未走完前禁用测试仪的放大检视：瞎点机身不会被圈进检视模式出不来
        if (testerInspector != null) testerInspector.enabled = (step == Step.Done);

        if (!hintShown && step == Step.Mode && Time.unscaledTime > startHintDelay)
        {
            hintShown = true;
            Show("漏电保护测试 · 用前调整",
                "① 点测试仪上的 AT 键，把手动档调成自动档", UITheme.AccentLight, 4.5f);
        }

        UpdateHint();
        UpdateResultVisibility();
    }

    /// <summary>测试进行中锁死接线夹：真实设备带电测试时不允许触碰接线</summary>
    void LockClipsDuringTest()
    {
        bool locked = runState == 1;
        if (redClip != null) redClip.dragLocked = locked;
        if (blackClip != null) blackClip.dragLocked = locked;
    }

    /// <summary>已经接好的线被拉走后，退回接线步骤，必须重新接好才能测试</summary>
    void RevertWiringIfBroken()
    {
        if (step != Step.Done || runState != 0) return;
        if (IsWiredCorrectly()) return;

        step = Step.Wiring;
        ShowOnce("wire-pulled", "接线已断开",
            "重新把红夹接到火线（左上端子）、黑夹接到零线（右上 N 端子）", UITheme.Warn, 3.5f);
    }

    // ---------------------------------------------------------------- 重置

    /// <summary>把整套用前调整与测试状态恢复到开场：档位、合闸、复位按钮、接线、读数全部归零</summary>
    public void ResetFlow()
    {
        step = Step.Mode;
        autoMode = false;
        breakerClosed = false;
        buttonPopped = false;
        runState = 0;
        runT = 0f;
        completed = false;
        passed = false;
        reversedHinted = false;
        orderHinted = false;
        tripCount = 0;
        hintedKeys.Clear();
        hintShown = true;   // 别再弹开场那条，改用下面这条重置提示

        // 测试线夹回到开场位置（否则下一轮接线会被判成"已经接好"）
        CaptureClipHome();
        redSnapTarget = blackSnapTarget = null;
        missedTaps = 0;
        if (guideRing != null) guideRing.enabled = false;
        if (redClip != null)
        {
            redClip.dragLocked = false;
            redClip.transform.position = redClipHome;
        }
        if (blackClip != null)
        {
            blackClip.dragLocked = false;
            blackClip.transform.position = blackClipHome;
        }

        // 手柄/按钮的动画会在 Update 里自动滑回原位
        SetLcd("0.000 mA", "");
        HideResultCard();
        stepCard?.Reopen();

        Show("漏电保护测试已重置", "① 先把测试仪切到自动档（AT），再合闸、接线", UITheme.AccentLight, 4.5f);
    }

    // ---------------------------------------------------------------- 点击：模式与合闸

    void HandleClicks()
    {
        // 结算卡弹出时挡住场景点击：必须先在卡上选「再测一次」或「下一关」
        if (resultRoot != null && resultRoot.gameObject.activeSelf) return;
        if (!PointerCompat.PressedThisFrame) return;

        Vector3 pointer = PointerWorld(tester);
        if ((redClip != null && Vector2.Distance(pointer, redClip.transform.position) <= TouchRadius(0f)) ||
            (blackClip != null && Vector2.Distance(pointer, blackClip.transform.position) <= TouchRadius(0f)))
            return;

        // ① 复位按钮：只有跳闸后才是弹出的，用户唯一能做的就是"按回"
        if (OverButton())
        {
            RegisterHit();
            HandleResetButton();
            return;
        }

        // ② 测试仪三键（AT / TEST / MT）在图上纵向排列、热区彼此相邻，
        // 逐个 if 判定会让重叠区永远被排在前面的键抢走（点 AT 落进 TEST 热区 → 误报"还不能测试"）。
        // 这里改为"就近命中"：指针离哪个键最近就触发哪个，重叠区不再误判。
        Vector3 w = PointerWorld(tester);
        float dAt = Vector2.Distance(w, KeyWorld(tester, atPoint));
        float dTest = Vector2.Distance(w, KeyWorld(tester, testPoint));
        float dMt = Vector2.Distance(w, KeyWorld(tester, mtPoint));
        float keyRadius = TouchRadius(tester.bounds.size.x * buttonRadius);

        if (dTest <= keyRadius && dTest <= dAt && dTest <= dMt) { RegisterHit(); HandleTest(); return; }
        if (dAt <= keyRadius && dAt <= dMt) { RegisterHit(); SwitchToAuto(); return; }
        if (dMt <= keyRadius) { RegisterHit(); SwitchToManual(); return; }

        // ③ 合闸手柄
        if (OverLever()) { RegisterHit(); HandleLever(); return; }

        // ④ 什么都没点中：计入"瞎点"，连点几次后弹引导圈指向当前步骤目标
        RegisterMiss();
    }

    /// <summary>点中了有效热区：清空瞎点计数、隐藏引导圈</summary>
    void RegisterHit()
    {
        missedTaps = 0;
        if (guideRing != null) guideRing.enabled = false;
    }

    /// <summary>连续点空 3 次（5 秒内）→ 在当前步骤目标处弹脉动引导圈</summary>
    void RegisterMiss()
    {
        float now = Time.unscaledTime;
        missedTaps = (now - lastMissTime <= 5f) ? missedTaps + 1 : 1;
        lastMissTime = now;
        if (missedTaps >= 3) ShowGuide();
    }

    /// <summary>在当前步骤的目标位置显示脉动引导圈，并配合一条指向性提示</summary>
    void ShowGuide()
    {
        switch (step)
        {
            case Step.Mode:
                guidePos = KeyWorld(tester, atPoint);
                Show("看着这里", "点测试仪中部的 AT 键（蓝圈处）把手动档调成自动档", UITheme.AccentLight, 3.5f);
                break;
            case Step.Breaker:
                guidePos = breakerHandle != null ? breakerHandle.position : KeyWorld(protector, leverPoint);
                Show("看着这里", "点漏电保护器的蓝色手柄（蓝圈处）给它合闸", UITheme.AccentLight, 3.5f);
                break;
            case Step.Wiring:
                guidePos = KeyWorld(protector, livePoint);
                Show("看着这里", "把红夹拖到火线端子（蓝圈处），黑夹拖到右边 N 端子", UITheme.AccentLight, 3.5f);
                break;
            default:
                return;   // Done 阶段不需要引导
        }
        guideStep = step;
        guideUntil = Time.unscaledTime + 3.5f;
        if (guideRing != null) guideRing.enabled = true;
        missedTaps = 0;
    }

    /// <summary>引导圈脉动动画；超时或步骤推进后隐藏</summary>
    void UpdateGuide()
    {
        if (guideRing == null || !guideRing.enabled) return;
        if (guideStep != step || Time.unscaledTime > guideUntil)
        {
            guideRing.enabled = false;
            return;
        }
        float pulse = 1f + 0.2f * Mathf.Sin(Time.unscaledTime * 5.5f);
        float diameter = 0.62f;
        guideRing.transform.position = new Vector3(guidePos.x, guidePos.y, tester != null ? tester.transform.position.z - 0.06f : -0.1f);
        guideRing.transform.localScale = new Vector3(diameter * pulse, diameter * pulse, 1f);
    }

    /// <summary>复位按钮：真实漏保只在跳闸后弹出，平时锁在凹槽里按不动；弹出后只能按回一次</summary>
    void HandleResetButton()
    {
        if (!buttonPopped || runState != 2)
        {
            ShowOnce("reset-noop", "复位按钮无需操作",
                "它在面板中下部、手柄右侧（橙色标记处），只有漏保跳闸后才弹出，届时按回才能重新合闸",
                UITheme.Muted, 3f);
            return;
        }

        buttonPopped = false;
        Show("复位按钮已按回", "机械机构已上膛，可以重新给漏电保护器合闸", UITheme.Good, 3f);
    }

    /// <summary>
    /// 按真实状态把「用前调整」的步骤往前推（只前进、不回退）。
    /// 之前步骤只在各自的操作分支里 +1，一旦操作顺序反过来就会卡死：
    /// 先合闸（step 还停在 Mode）→ 再按 AT，step 只走到 Breaker，
    /// 而手柄已经合上、再点只会提示"已合闸，不需要重复合闸"，
    /// 接线判定又要求 step==Wiring —— 于是永远到不了 Done，TEST 键点了只会被拒。
    /// </summary>
    void SyncStep()
    {
        if (runState != 0 || step == Step.Done) return;
        if (step == Step.Mode && autoMode) step = Step.Breaker;
        if (step == Step.Breaker && autoMode && breakerClosed) step = Step.Wiring;
        // Wiring → Done 交给 CheckWiring：那里要在接好线时给一条成功提示
    }

    /// <summary>切自动档（AT）：测试中与跳闸后都锁死，不允许随意切档</summary>
    void SwitchToAuto()
    {
        if (runState == 1)
        {
            ShowOnce("at-running", "测试进行中，档位已锁定", "等本测试结束再切换档位", UITheme.Warn, 2.5f);
            return;
        }
        if (runState == 2)
        {
            ShowOnce("at-tripped", "漏保已跳闸", "先把弹出的复位按钮按回，再操作档位", UITheme.Warn, 2.5f);
            return;
        }
        if (autoMode)
        {
            ShowOnce("at-again", "已经是自动档（AT）", "直接按 TEST 键开始漏电保护测试", UITheme.Muted, 2.2f);
            return;
        }

        autoMode = true;
        Step before = step;
        SyncStep();
        if (step == Step.Wiring && before < Step.Wiring)
        {
            Show("用前调整 ① 完成 · 已切到自动档（AT）",
                breakerClosed
                    ? "漏保已经合闸了，③ 接线：红夹接火线（左上端子），黑夹接零线（右上 N 端子）"
                    : "② 点漏电保护器的蓝色手柄，给它合闸", UITheme.Good, 4f);
        }
        else if (step == Step.Breaker)
        {
            Show("用前调整 ① 完成 · 已切到自动档（AT）",
                "② 点漏电保护器的蓝色手柄，给它合闸", UITheme.Good, 4f);
        }
        else
        {
            Show("已切到自动档（AT）", "接着按步骤完成用前调整", UITheme.Good, 2.4f);
        }
    }

    /// <summary>切手动档（MT）：测试流程里属误操作，只做提示，不推进任何步骤</summary>
    void SwitchToManual()
    {
        if (runState == 1)
        {
            ShowOnce("mt-running", "测试进行中，档位已锁定", "等本测试结束再切换档位", UITheme.Warn, 2.5f);
            return;
        }
        if (runState == 2)
        {
            ShowOnce("mt-tripped", "漏保已跳闸", "先把弹出的复位按钮按回，再操作档位", UITheme.Warn, 2.5f);
            return;
        }
        if (!autoMode)
        {
            ShowOnce("mt-again", "已经是手动档（MT）", "漏电保护测试必须使用自动档，请按 AT", UITheme.Warn, 2.5f);
            return;
        }

        autoMode = false;
        reversedHinted = false;
        if (step == Step.Mode)
            Show("现在是手动档（MT）", "请按 AT 键，把手动档调成自动档", UITheme.Warn, 3f);
        else
            Show("已切回手动档（MT）", "漏电测试应使用自动档，请再按 AT", UITheme.Warn, 3f);
    }

    /// <summary>合闸手柄：跳闸后必须先复位按钮才能合闸；已合闸不重复动作</summary>
    void HandleLever()
    {
        if (runState == 1)
        {
            ShowOnce("lever-running", "测试进行中，手柄已锁定", "等本测试结束后再操作手柄", UITheme.Warn, 2.5f);
            return;
        }
        if (breakerClosed)
        {
            ShowOnce("lever-again", "漏电保护器已合闸",
                "不需要重复合闸；测试跳闸后要先按回复位按钮，再重新合闸", UITheme.Muted, 2.5f);
            return;
        }
        if (buttonPopped)
        {
            ShowOnce("lever-popped", "复位按钮未按回",
                "先点面板中下部、手柄右侧的橙色小圆钮把它按回，机械机构上膛后才能合闸", UITheme.Warn, 3.5f);
            return;
        }

        breakerClosed = true;
        if (runState == 2)
        {
            runState = 0;
            completed = false;   // 重新合闸进入下一轮，结论清空
            passed = false;
            SetLcd("0.000 mA", "");
        }

        Step before = step;
        SyncStep();
        if (step == Step.Wiring && before < Step.Wiring)
        {
            Show("用前调整 ② 完成 · 已合闸",
                "③ 接线：红夹接火线（左上端子），黑夹接零线（右上 N 端子）",
                UITheme.Good, 4.5f);
        }
        else if (step == Step.Mode)
        {
            Show("漏电保护器已合闸", "先按 AT 键把测试仪切到自动档，再接线", UITheme.Good, 3f);
        }
        else
        {
            Show("漏电保护器已合闸", "接着按步骤完成用前调整", UITheme.Good, 2.4f);
        }
    }

    // ---------------------------------------------------------------- 接线判定

    void CheckWiring()
    {
        if (redClip == null || blackClip == null) return;

        Vector3 red = redClip.Tip.position;
        Vector3 black = blackClip.Tip.position;

        // 还没轮到接线就把夹子搭到端子上：按"操作的顺序"给一次提醒
        if (step == Step.Mode || step == Step.Breaker)
        {
            bool anyOnTerminal =
                OverPoint(protector, livePoint, terminalRadius, red) || OverPoint(protector, neutralPoint, terminalRadius, red) ||
                OverPoint(protector, livePoint, terminalRadius, black) || OverPoint(protector, neutralPoint, terminalRadius, black);
            if (anyOnTerminal && !orderHinted)
            {
                orderHinted = true;
                Show("顺序不对", "先把手动档调成自动档，再给漏电保护器合闸，最后接线", UITheme.Warn, 3.5f);
            }
            else if (!anyOnTerminal)
            {
                orderHinted = false;
            }
            return;
        }

        if (step != Step.Wiring) return;

        bool redLive = OverPoint(protector, livePoint, terminalRadius, red);
        bool blackNeutral = OverPoint(protector, neutralPoint, terminalRadius, black);
        bool redNeutral = OverPoint(protector, neutralPoint, terminalRadius, red);
        bool blackLive = OverPoint(protector, livePoint, terminalRadius, black);

        if (redLive && blackNeutral)
        {
            step = Step.Done;
            Show("用前调整完成 · 接线正确",
                "红夹→火线、黑夹→零线，合闸、自动档就绪，可以开始漏电保护测试", UITheme.Good, 5f);
            return;
        }

        if ((redNeutral || blackLive) && !reversedHinted)
        {
            reversedHinted = true;
            Show("接线接反了", "红夹接火线（左上端子），黑夹接零线（右上 N 端子）", UITheme.Warn, 3.5f);
        }
        else if (!redNeutral && !blackLive)
        {
            reversedHinted = false;
        }
    }

    /// <summary>接线是否正确：红夹→火线端子、黑夹→零线端子（TEST 前实时复核）</summary>
    bool IsWiredCorrectly()
    {
        if (redClip == null || blackClip == null) return false;
        return OverPoint(protector, livePoint, terminalRadius, redClip.Tip.position)
            && OverPoint(protector, neutralPoint, terminalRadius, blackClip.Tip.position);
    }

    // ---------------------------------------------------------------- 磁吸接线

    /// <summary>
    /// 松手位置落在端子判定半径 1.4 倍以内时，夹子自动吸附到端子上：
    /// 「差一点」也算接上，瞎点的人不会被无形的判定半径卡住。
    /// </summary>
    void UpdateSnap()
    {
        if (protector == null) return;
        if (step == Step.Wiring && runState == 0)
        {
            Vector2 live = KeyWorld(protector, livePoint);
            Vector2 neutral = KeyWorld(protector, neutralPoint);
            float magnetR = protector.bounds.size.x * terminalRadius * 1.4f;

            TrySnap(redClip, live, magnetR, ref redSnapTarget, ref redSnapFrom, ref redSnapT);
            TrySnap(blackClip, neutral, magnetR, ref blackSnapTarget, ref blackSnapFrom, ref blackSnapT);
        }

        TweenSnap(redClip, ref redSnapTarget, ref redSnapFrom, ref redSnapT);
        TweenSnap(blackClip, ref blackSnapTarget, ref blackSnapFrom, ref blackSnapT);
    }

    void TrySnap(ProbeDrag2D clip, Vector2 terminal, float magnetR,
        ref Vector3? target, ref Vector3 from, ref float t)
    {
        if (clip == null || target.HasValue) return;
        if (clip.IsDragging || clip.dragLocked) return;
        float d = Vector2.Distance(clip.Tip.position, terminal);
        if (d > magnetR) return;

        // 把夹子本体补间到「尖端落在端子上」的位置
        Vector3 tipOffset = clip.Tip.position - clip.transform.position;
        target = new Vector3(terminal.x, terminal.y, clip.transform.position.z) - tipOffset;
        from = clip.transform.position;
        t = 0f;
        bool isRed = clip == redClip;
        ShowOnce("snap-" + (isRed ? "红" : "黑"), "接线吸附",
            isRed ? "红夹已吸到火线端子上" : "黑夹已吸到零线（N）端子上", UITheme.Good, 2f);
    }

    void TweenSnap(ProbeDrag2D clip, ref Vector3? target, ref Vector3 from, ref float t)
    {
        if (clip == null || !target.HasValue) return;
        if (clip.IsDragging) { target = null; return; }   // 用户又抓住了就取消吸附
        t += Time.deltaTime * 7f;
        float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
        clip.transform.position = Vector3.Lerp(from, target.Value, k);
        if (t >= 1f) target = null;
    }

    // ---------------------------------------------------------------- 常驻提示

    void BuildHintCard()
    {
        stepCard = SceneStepCard.Create(transform, 250, 1);
    }

    void UpdateHint()
    {
        if (stepCard == null) return;

        string stepLabel, title, body;
        Color color;
        int active;
        if (runState == 1)
        {
            stepLabel = "测试中";
            title = "正在升流，请等待跳闸";
            body = "保持接线，不要触碰测试线夹";
            color = UITheme.Accent;
            active = 3;
        }
        else if (runState == 2)
        {
            if (completed)
            {
                // 跳闸后就直接给结论：动作电流、动作时间都在限值内才算过关
                stepLabel = passed ? "合格" : "不合格";
                title = "漏电保护测试完成";
                body = passed
                    ? tripCurrentMa.ToString("0.0") + " mA · " + tripSeconds.ToString("0.000") + " s，限值内；复位后可重测"
                    : "超出 " + ratedMa.ToString("0") + " mA / " + maxTripSeconds.ToString("0.00") + " s 限值，应停用检修";
                color = passed ? UITheme.Good : UITheme.Bad;
                active = 4;      // 四个进度点全绿：本关已走完
            }
            else
            {
                stepLabel = "4 / 4";
                title = buttonPopped ? "按回复位按钮" : "重新合闸";
                body = buttonPopped ? "点击橙色小圆钮，再拉合蓝色手柄" : "复位完成，点击蓝色手柄重新合闸";
                color = UITheme.Warn;
                active = 3;
            }
        }
        else if (!autoMode)
        {
            stepLabel = "1 / 4";
            title = "切换到自动档";
            body = "点击测试仪上的 AT 键";
            color = UITheme.Accent;
            active = 0;
        }
        else if (!breakerClosed)
        {
            stepLabel = "2 / 4";
            title = "给漏电保护器合闸";
            body = "点击蓝色手柄";
            color = UITheme.Accent;
            active = 1;
        }
        else if (!IsWiredCorrectly())
        {
            stepLabel = "3 / 4";
            title = "接好红黑测试线";
            body = "红夹 → 火线，黑夹 → N";
            color = UITheme.Accent;
            active = 2;
        }
        else
        {
            stepLabel = "4 / 4";
            title = "开始漏电保护测试";
            body = "点击测试仪上的 TEST 键";
            color = UITheme.Good;
            active = 3;
        }

        stepCard.Show(active, stepLabel, title, body, color, 4);
    }

    // ---------------------------------------------------------------- 标记

    void BuildMarkers()
    {
        // 接线点：火线红、零线蓝（国标 L 红 / N 蓝），画在测试线夹子之上，带白圈更好认
        dotLive = NewDot("接线点_火线", new Color(0.92f, 0.24f, 0.20f, 0.98f));
        dotNeutral = NewDot("接线点_零线", new Color(0.20f, 0.45f, 0.95f, 0.98f));
        // 复位按钮很小、未跳闸时还压在面板凹槽里，给个常显标记让人找得到
        dotReset = NewDot("复位按钮_标记", new Color(1f, 0.72f, 0.15f, 0.98f));

        AddHalo(dotLive);
        AddHalo(dotNeutral);
        AddHalo(dotReset);
    }

    SpriteRenderer NewDot(string name, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = GetCircle();
        sr.color = color;
        sr.sortingOrder = MarkerOrder;
        sr.enabled = false;
        return sr;
    }

    /// <summary>瞎点引导圈：空心圆环，脉动提示"点这里"</summary>
    void BuildGuideRing()
    {
        var go = new GameObject("瞎点引导圈");
        go.transform.SetParent(transform, false);
        guideRing = go.AddComponent<SpriteRenderer>();
        guideRing.sprite = GetRing();
        guideRing.color = new Color(0.18f, 0.42f, 1f, 0.95f);
        guideRing.sortingOrder = MarkerOrder + 2;
        guideRing.enabled = false;
    }

    static Sprite ringSprite;
    static Sprite GetRing()
    {
        if (ringSprite != null) return ringSprite;
        const int size = 96;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var px = new Color32[size * size];
        Vector2 c = new Vector2(size * 0.5f - 0.5f, size * 0.5f - 0.5f);
        float rOuter = size * 0.46f, rInner = size * 0.36f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), c);
                float a = Mathf.Clamp01(rOuter - d) * Mathf.Clamp01(d - rInner + 1.5f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        ringSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return ringSprite;
    }

    /// <summary>在标记后面垫一个白色大圆，深色底图、接线夹压上来时也能看清</summary>
    static void AddHalo(SpriteRenderer dot)
    {
        if (dot == null) return;
        var go = new GameObject(dot.name + "_白圈");
        go.transform.SetParent(dot.transform, false);
        go.transform.localScale = Vector3.one * 1.8f;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = GetCircle();
        sr.color = new Color(1f, 1f, 1f, 0.92f);
        sr.sortingOrder = dot.sortingOrder - 1;
        sr.enabled = dot.enabled;   // 第一帧先跟着父标记一起藏着
    }

    static Sprite GetCircle()
    {
        if (circleSprite != null) return circleSprite;

        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        var px = new Color32[size * size];
        Vector2 c = new Vector2(size * 0.5f - 0.5f, size * 0.5f - 0.5f);
        float r = size * 0.5f - 1f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), c);
                float a = Mathf.Clamp01(r - d);          // 边缘一像素羽化
                if (d < r * 0.62f) a = 1f;               // 内盘实心
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        circleSprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
        return circleSprite;
    }

    void RefreshMarkers()
    {
        // 接线点在接线步骤放大强调；其余步骤按开关决定是否先露出来，方便找到端子
        bool wiring = step == Step.Wiring;
        bool showTerminals = wiring || showTerminalsAlways;
        float terminalDiameter = protector.bounds.size.x * (wiring ? 0.10f : 0.08f);
        if (dotLive != null) Place(dotLive, protector, livePoint, terminalDiameter, showTerminals);
        if (dotNeutral != null) Place(dotNeutral, protector, neutralPoint, terminalDiameter, showTerminals);

        RefreshResetMarker();
    }

    /// <summary>
    /// 复位按钮标记：平时淡显（帮用户找到那个小圆钮在哪），
    /// 跳闸弹出后变亮并脉动，明确提示"该按这里复位了"。
    /// </summary>
    void RefreshResetMarker()
    {
        if (dotReset == null || breakerButton == null) return;

        bool urgent = buttonPopped;
        float diameter = protector.bounds.size.x * (urgent ? 0.21f : 0.16f);
        float pulse = urgent ? 1f + 0.16f * Mathf.Sin(Time.unscaledTime * 6f) : 1f;

        // 标记跟着按钮实际位置走（按钮弹出时会往下移动）
        Vector3 world = breakerButton.position;
        PlaceAt(dotReset, world, diameter, true);
        dotReset.transform.localScale = new Vector3(diameter * pulse, diameter * pulse, 1f);

        // 未跳闸时半透明不抢镜，跳闸后满亮脉动
        SetMarkerAlpha(dotReset, urgent ? 1f : 0.45f, urgent);
    }

    /// <summary>统一设置标记与白圈的透明度（halo 用同系数，保证亮度一致）</summary>
    static void SetMarkerAlpha(SpriteRenderer dot, float alpha, bool haloEnabled)
    {
        if (dot == null) return;
        Color c = dot.color;
        c.a = alpha;
        dot.color = c;

        for (int i = 0; i < dot.transform.childCount; i++)
        {
            var child = dot.transform.GetChild(i).GetComponent<SpriteRenderer>();
            if (child == null) continue;
            Color cc = child.color;
            cc.a = alpha * 0.92f;
            child.color = cc;
            child.enabled = haloEnabled;
        }
    }

    /// <summary>合闸时把抠出来的蓝色手柄往上滑进壳体，分闸再滑回原位</summary>
    void AnimateHandle()
    {
        if (breakerHandle == null) return;
        Vector3 p = breakerHandle.localPosition;
        float targetY = handleHome.y + (breakerClosed ? handleTravel : 0f);
        p.y = Mathf.Lerp(p.y, targetY, 1f - Mathf.Exp(-12f * Time.deltaTime));
        breakerHandle.localPosition = p;
    }

    /// <summary>复位按钮：扣下时往下弹出一点，装上时滑回凹槽</summary>
    void AnimateButton()
    {
        if (breakerButton == null) return;
        Vector3 p = breakerButton.localPosition;
        float targetY = buttonHome.y - (buttonPopped ? buttonTravel : 0f);
        p.y = Mathf.Lerp(p.y, targetY, 1f - Mathf.Exp(-14f * Time.deltaTime));
        breakerButton.localPosition = p;
        // 弹出后滑出凹槽，要画在面板之上才看得见；装回凹槽时回到面板之下
        var sr = breakerButton.GetComponent<SpriteRenderer>();
        if (sr != null) sr.sortingOrder = buttonPopped ? 3 : 1;
    }

    bool OverButton()
    {
        if (breakerButton == null) return false;
        var sr = breakerButton.GetComponent<SpriteRenderer>();
        if (sr == null) return false;
        // 按钮本身很小，热区放大一些，配合橙色标记一起好点中
        return Vector2.Distance(PointerWorld(protector), breakerButton.position) <= TouchRadius(sr.bounds.size.x * 1.35f);
    }

    // ---------------------------------------------------------------- 漏电测试与读数

    /// <summary>还没到能测试的地步时，说清楚到底缺哪一步（别再只丢一句"先完成用前调整"）</summary>
    string MissingSetupText()
    {
        if (!autoMode) return "先按 AT 键，把测试仪从手动档（MT）切到自动档（AT）";
        if (!breakerClosed) return "先点漏电保护器的蓝色手柄给它合闸";
        if (!IsWiredCorrectly()) return "还没接好线：红夹→火线（左上端子），黑夹→零线（右上 N 端子）";
        return "先完成用前调整：自动档 → 合闸 → 接线";
    }

    void HandleTest()
    {
        // 测试进行中重复按 TEST：静默忽略，绝不重入
        if (runState == 1) return;

        // 步骤可能因为操作顺序（先合闸后按 AT 之类）停在中间，按下前先按真实状态对齐一次
        SyncStep();

        if (step != Step.Done)
        {
            ShowOnce("test-step", "还不能测试", MissingSetupText(), UITheme.Warn, 3f);
            return;
        }
        if (runState == 2)
        {
            ShowOnce("test-tripped", "漏保已跳闸", "先把复位按钮按回，再合闸，才能重新测试", UITheme.Warn, 3f);
            return;
        }
        if (!autoMode)
        {
            ShowOnce("test-mt", "还在手动档", "漏电测试要用自动档，先按 AT", UITheme.Warn, 3f);
            return;
        }
        if (!breakerClosed)
        {
            ShowOnce("test-open", "漏保未合闸", "先给漏电保护器合闸再按 TEST", UITheme.Warn, 3f);
            return;
        }
        if (buttonPopped)
        {
            ShowOnce("test-popped", "复位按钮未装上",
                "先点面板中下部、手柄右侧的橙色小圆钮把它按回，再测试", UITheme.Warn, 3.5f);
            return;
        }
        // 关键：按下 TEST 的瞬间实时复核接线，夹子被拖走就不许测
        if (!IsWiredCorrectly())
        {
            ShowOnce("test-wire", "接线不正确",
                "红夹接火线（左上端子），黑夹接零线（右上 N 端子），接好再测", UITheme.Warn, 3.5f);
            return;
        }

        runState = 1;
        runT = 0f;
        SetLcd("0.0 mA", "");
        Show("漏电保护测试进行中", "自动档 · 剩余电流升至 " + tripCurrentMa.ToString("0.0") + " mA",
            UITheme.AccentLight, 1.6f);
    }

    void RunTest()
    {
        if (runState != 1) return;
        runT += Time.deltaTime;
        float k = Mathf.Clamp01(runT / 0.9f);
        SetLcd((tripCurrentMa * k).ToString("0.0") + " mA", "");
        if (k < 1f) return;

        runState = 2;
        breakerClosed = false;
        buttonPopped = true;
        tripCount++;
        completed = true;
        passed = TripCurrentOk && TripTimeOk;
        SetLcd(tripCurrentMa.ToString("0.0") + " mA", tripSeconds.ToString("0.000") + " s");

        if (passed)
        {
            Show("测试完成 · 合格",
                "动作电流 " + tripCurrentMa.ToString("0.0") + " mA（≤ " + ratedMa.ToString("0") + " mA）、"
                + "动作时间 " + tripSeconds.ToString("0.000") + " s（≤ " + maxTripSeconds.ToString("0.00") + " s）；"
                + "复位按钮已弹出，按回可再测一次",
                UITheme.Good, 7f);
        }
        else
        {
            Show("测试完成 · 不合格",
                "动作电流 " + tripCurrentMa.ToString("0.0") + " mA（限 " + ratedMa.ToString("0") + " mA）、"
                + "动作时间 " + tripSeconds.ToString("0.000") + " s（限 " + maxTripSeconds.ToString("0.00") + " s），"
                +                 "该漏保应退出运行检修",
                UITheme.Bad, 7f);
        }

        ShowResultCard();
    }

    // ---------------------------------------------------------------- 结算卡

    void BuildResultCard()
    {
        var go = new GameObject("漏保测试结算", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.transform.SetParent(transform, false);
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = resultSortingOrder;
        UIScale.Apply(go.GetComponent<CanvasScaler>());

        resultRoot = UIKit.Node(canvas.transform, "结算");
        UIKit.Stretch(resultRoot, 0, 0, 0, 0);

        var dim = UIKit.Panel(resultRoot, "遮罩", new Color(0.02f, 0.05f, 0.08f, 0.72f), 0);
        UIKit.Stretch(dim.rectTransform, 0, 0, 0, 0);
        dim.raycastTarget = true;

        var card = UIKit.Panel(resultRoot, "结算卡", new Color(0.06f, 0.12f, 0.19f, 0.99f), 6);
        UIKit.Anchor(card.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(-380f, -250f), new Vector2(380f, 250f));

        resultTitle = UIKit.Label(card.transform, "", 46, UITheme.Text, TextAnchor.MiddleCenter, true);
        UIKit.Anchor(resultTitle.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(40f, -170f), new Vector2(-40f, -40f));

        resultReading = UIKit.Label(card.transform, "", 44, UITheme.Good, TextAnchor.MiddleCenter, true);
        UIKit.Anchor(resultReading.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(40f, -248f), new Vector2(-40f, -178f));

        resultLimit = UIKit.Label(card.transform, "", 21, UITheme.Muted, TextAnchor.MiddleCenter);
        UIKit.Anchor(resultLimit.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(40f, -286f), new Vector2(-40f, -252f));

        var rule = UIKit.Panel(card.transform, "分隔线", new Color(0.25f, 0.34f, 0.42f, 0.8f), 0);
        UIKit.Anchor(rule.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(60f, -296f), new Vector2(-60f, -294f));

        resultNote = UIKit.Label(card.transform, "", 24, UITheme.Text, TextAnchor.MiddleCenter);
        UIKit.Anchor(resultNote.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(40f, -344f), new Vector2(-40f, -304f));

        var row = UIKit.Node(card.transform, "按钮");
        UIKit.Anchor(row, new Vector2(0f, 0f), new Vector2(1f, 0f),
            new Vector2(60f, 36f), new Vector2(-60f, 116f));
        var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 16f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = false;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = false;

        var again = UIKit.Button(row, "再测一次", 24, UITheme.Accent, RetakeTest, ButtonStyle.Ghost, 6);
        again.rect.sizeDelta = new Vector2(180f, 80f);

        var exit = UIKit.Button(row, "返回选关", 24, UITheme.Good, LevelExit.ToLevelSelect, ButtonStyle.Primary, 6);
        exit.rect.sizeDelta = new Vector2(200f, 80f);

        var next = UIKit.Button(row, "下一关  ›", 24, UITheme.Accent, GoNextLevel, ButtonStyle.Primary, 6);
        next.rect.sizeDelta = new Vector2(210f, 80f);

        resultRoot.gameObject.SetActive(false);
    }

    void ShowResultCard()
    {
        if (resultRoot == null) BuildResultCard();
        if (resultRoot == null) return;

        Color tone = passed ? UITheme.Good : UITheme.Bad;
        resultTitle.text = passed ? "测试合格" : "测试不合格";
        resultTitle.color = tone;
        resultReading.text = tripCurrentMa.ToString("0.0") + " mA · " + tripSeconds.ToString("0.000") + " s";
        resultReading.color = tone;
        resultLimit.text = "动作电流限值 ≤ " + ratedMa.ToString("0") + " mA　·　动作时间限值 ≤ "
            + maxTripSeconds.ToString("0.00") + " s";
        resultNote.text = passed
            ? "漏保动作特性符合要求，可继续投运"
            : "动作电流或动作时间超限，应退出运行检修";
        resultNote.color = passed ? UITheme.Text : UITheme.Bad;

        // 结算卡和步骤卡都在屏幕中央，先让步骤卡退场，避免叠在一起
        stepCard?.Dismiss();
        resultRoot.gameObject.SetActive(true);
    }

    void HideResultCard()
    {
        if (resultRoot != null) resultRoot.gameObject.SetActive(false);
    }

    /// <summary>再测一次：收起结算卡，回到「按复位 → 重新合闸」这一步</summary>
    void RetakeTest()
    {
        HideResultCard();
        stepCard?.Reopen();
        Show("再测一次", "先点橙色复位钮，再拉合蓝色手柄，即可重新测试", UITheme.Warn, 4.5f);
    }

    void GoNextLevel()
    {
        HideResultCard();
        if (levelMode == null) levelMode = Object.FindAnyObjectByType<LevelModeController>();
        if (levelMode == null) return;
        int next = levelMode.CurrentLevel + 1;
        if (next >= levelMode.LevelCount) levelMode.ShowMenu();
        else levelMode.EnterLevel(next);
    }

    /// <summary>切到别的关卡时收起结算卡，避免全屏遮罩留在画面上</summary>
    void UpdateResultVisibility()
    {
        if (resultRoot == null || !resultRoot.gameObject.activeSelf) return;
        if (levelMode == null) levelMode = Object.FindAnyObjectByType<LevelModeController>();
        if (levelMode != null && levelMode.CurrentLevel != levelIndex) HideResultCard();
    }

    /// <summary>把贴图里过小的 AT / TEST / MT 重绘成独立按键，视觉与热区都随测试仪放大。</summary>
    void BuildKeyButtons()
    {
        if (tester == null || tester.sprite == null) return;

        keyAt = NewKeyButton("测试仪按键_AT", atPoint, "AT", UITheme.Accent, out keyAtLabel);
        keyTest = NewKeyButton("测试仪按键_TEST", testPoint, "TEST", UITheme.Warn, out keyTestLabel);
        keyMt = NewKeyButton("测试仪按键_MT", mtPoint, "MT", UITheme.Muted, out keyMtLabel);
        RefreshKeyButtons();
    }

    SpriteRenderer NewKeyButton(string name, Vector2 norm, string caption, Color color, out TextMesh label)
    {
        Bounds b = tester.sprite.bounds;
        float width = b.size.x * 0.32f;
        float height = b.size.y * 0.072f;
        float invScale = tester.transform.lossyScale.x > 0.001f ? 1f / tester.transform.lossyScale.x : 1f;

        var go = new GameObject(name);
        go.transform.SetParent(tester.transform, false);
        go.transform.localPosition = new Vector3(
            b.min.x + norm.x * b.size.x,
            b.min.y + norm.y * b.size.y,
            -0.03f);

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = GetKeyPadSprite();
        sr.drawMode = SpriteDrawMode.Sliced;
        sr.size = new Vector2(width, height);
        sr.color = color;
        sr.sortingOrder = 204;

        var textGo = new GameObject("文字");
        textGo.transform.SetParent(go.transform, false);
        textGo.transform.localPosition = new Vector3(0f, 0f, -0.08f);
        label = textGo.AddComponent<TextMesh>();
        label.font = UITheme.Font;
        label.text = caption;
        label.fontSize = caption.Length > 2 ? 44 : 68;
        label.characterSize = 0.022f * invScale;
        label.anchor = TextAnchor.MiddleCenter;
        label.alignment = TextAlignment.Center;
        label.fontStyle = FontStyle.Bold;
        // TEST 之前用的是深色字压在深色键面上，字几乎看不见，玩家根本找不到这个键；
        // 三个键统一白字，键面颜色再用"灰 → 绿"表示能不能按。
        label.color = Color.white;
        var mr = textGo.GetComponent<MeshRenderer>();
        mr.sharedMaterial = UITheme.Font.material;
        mr.sortingOrder = 206;
        return sr;
    }

    static Sprite keyPadSprite;
    static Sprite GetKeyPadSprite()
    {
        if (keyPadSprite != null) return keyPadSprite;
        keyPadSprite = SpriteFactory.RoundedSlice(14, Color.white,
            new Color(0.02f, 0.06f, 0.10f, 0.42f), 3f);
        return keyPadSprite;
    }

    void RefreshKeyButtons()
    {
        if (keyAt == null || keyTest == null || keyMt == null) return;

        Color idle = new Color(0.36f, 0.43f, 0.52f, 1f);
        keyAt.color = autoMode ? UITheme.Good : UITheme.Accent;
        keyMt.color = autoMode ? idle : UITheme.Accent;
        keyTest.color = runState == 1 ? UITheme.Warn
            : step == Step.Done && runState == 0 ? UITheme.Good : idle;

        float pulse = 1f + 0.035f * Mathf.Sin(Time.unscaledTime * 5f);
        keyAt.transform.localScale = Vector3.one * (!autoMode && step == Step.Mode ? pulse : 1f);
        keyTest.transform.localScale = Vector3.one * (step == Step.Done && runState == 0 ? pulse : 1f);
        keyMt.transform.localScale = Vector3.one;
    }

    /// <summary>LCD 读数屏：不透明底盖住原图数字，挂在测试仪下随放大检视一起走</summary>
    void BuildLcd()
    {
        if (lcdMain != null || tester == null) return;

        Bounds lb = tester.sprite.bounds;
        Vector3 center = new Vector3(
            lb.min.x + 0.52f * lb.size.x,
            lb.min.y + 0.698f * lb.size.y, 0f);
        Vector2 size = new Vector2(0.60f * lb.size.x, 0.165f * lb.size.y);
        // 测试仪父级有缩放，字号按世界尺寸补偿，保证读数在任何缩放下都清晰
        float invScale = tester.transform.lossyScale.x > 0.001f ? 1f / tester.transform.lossyScale.x : 1f;

        var bgGo = new GameObject("漏保读数_底");
        bgGo.transform.SetParent(tester.transform, false);
        bgGo.transform.localPosition = center;
        bgGo.transform.localScale = new Vector3(size.x, size.y, 1f);
        lcdBg = bgGo.AddComponent<SpriteRenderer>();
        lcdBg.sprite = GetQuad();
        lcdBg.color = new Color(0.70f, 0.75f, 0.71f, 1f);
        lcdBg.sortingOrder = 205;

        var mainGo = new GameObject("漏保读数_字");
        mainGo.transform.SetParent(tester.transform, false);
        mainGo.transform.localPosition = center + new Vector3(0f, 0.10f * lb.size.y * 0.165f / 0.86f, -0.01f);
        lcdMain = mainGo.AddComponent<TextMesh>();
        lcdMain.font = UITheme.Font;
        lcdMain.fontSize = 46;
        lcdMain.characterSize = 0.065f * invScale;
        lcdMain.anchor = TextAnchor.MiddleCenter;
        lcdMain.alignment = TextAlignment.Center;
        lcdMain.color = new Color(0.10f, 0.12f, 0.10f, 1f);
        var mainMr = mainGo.GetComponent<MeshRenderer>();
        // 不设字体自带 material 时渲染器留着默认 Font Material，字形 UV 对不上、整行字看不见
        mainMr.sharedMaterial = UITheme.Font.material;
        mainMr.sortingOrder = 206;

        var subGo = new GameObject("漏保读数_副");
        subGo.transform.SetParent(tester.transform, false);
        subGo.transform.localPosition = center + new Vector3(0.22f * size.x, -0.30f * size.y, -0.01f);
        lcdSub = subGo.AddComponent<TextMesh>();
        lcdSub.font = UITheme.Font;
        lcdSub.fontSize = 30;
        lcdSub.characterSize = 0.033f * invScale;
        lcdSub.anchor = TextAnchor.MiddleRight;
        lcdSub.alignment = TextAlignment.Right;
        lcdSub.color = new Color(0.10f, 0.12f, 0.10f, 1f);
        var subMr = subGo.GetComponent<MeshRenderer>();
        subMr.sharedMaterial = UITheme.Font.material;
        subMr.sortingOrder = 206;

        SetLcd("0.000 mA", "");
    }

    void SetLcd(string main, string sub)
    {
        if (lcdMain != null) lcdMain.text = main;
        if (lcdSub != null) lcdSub.text = sub;
    }

    static Sprite quadSprite;
    static Sprite GetQuad()
    {
        if (quadSprite != null) return quadSprite;
        Texture2D white = Texture2D.whiteTexture;
        quadSprite = Sprite.Create(white, new Rect(0f, 0f, white.width, white.height), new Vector2(0.5f, 0.5f), white.width);
        return quadSprite;
    }

    static void Place(SpriteRenderer dot, SpriteRenderer host, Vector2 norm, float worldDiameter, bool visible)
    {
        Bounds b = host.bounds;
        PlaceAt(dot, new Vector3(
            b.min.x + norm.x * b.size.x,
            b.min.y + norm.y * b.size.y,
            host.transform.position.z), worldDiameter, visible);
    }

    static void PlaceAt(SpriteRenderer dot, Vector3 world, float worldDiameter, bool visible)
    {
        dot.enabled = visible;
        // 标记的子物体（白圈）跟着一起显隐，别让它们单独留在场景里
        for (int i = 0; i < dot.transform.childCount; i++)
        {
            var child = dot.transform.GetChild(i).GetComponent<SpriteRenderer>();
            if (child != null) child.enabled = visible;
        }
        if (!visible) return;
        dot.transform.position = new Vector3(world.x, world.y, world.z - 0.05f);
        dot.transform.localScale = new Vector3(worldDiameter, worldDiameter, 1f);
    }

    // ---------------------------------------------------------------- 坐标工具

    /// <summary>合闸手柄的热区跟着手柄走（合闸后手柄上滑，点击区域也要跟着上移）</summary>
    bool OverLever()
    {
        if (breakerHandle == null) return OverPoint(protector, leverPoint, leverRadius);
        var hsr = breakerHandle.GetComponent<SpriteRenderer>();
        if (hsr == null) return OverPoint(protector, leverPoint, leverRadius);
        float r = TouchRadius(hsr.bounds.size.x * 0.85f);
        Vector3 w = PointerWorld(protector);
        return Vector2.Distance(w, breakerHandle.position) <= r;
    }

    /// <summary>指针（屏幕）是否落在宿主图内某归一化点的热区里</summary>
    static bool OverPoint(SpriteRenderer host, Vector2 norm, float radiusFraction)
    {
        return host != null && OverPoint(host, norm, radiusFraction, PointerWorld(host));
    }

    /// <summary>宿主图内归一化点的世界坐标（按键热区判定用）</summary>
    static Vector2 KeyWorld(SpriteRenderer host, Vector2 norm)
    {
        Bounds b = host.bounds;
        return new Vector2(b.min.x + norm.x * b.size.x, b.min.y + norm.y * b.size.y);
    }

    /// <summary>世界坐标是否落在宿主图内某归一化点的热区里（半径按图宽百分比）</summary>
    static bool OverPoint(SpriteRenderer host, Vector2 norm, float radiusFraction, Vector3 world)
    {
        if (host == null) return false;
        Bounds b = host.bounds;
        Vector3 p = new Vector3(b.min.x + norm.x * b.size.x, b.min.y + norm.y * b.size.y, world.z);
        return Vector2.Distance(world, p) <= TouchRadius(b.size.x * radiusFraction);
    }

    static float TouchRadius(float fallback)
    {
        var cam = Camera.main;
        float unitsPerPixel = cam != null ? cam.orthographicSize * 2f / Mathf.Max(1, Screen.height) : 0f;
        return Mathf.Max(fallback, unitsPerPixel * 24f);
    }

    static Vector3 PointerWorld(SpriteRenderer host)
    {
        return PointerWorld(host, PointerCompat.Screen);
    }

    static Vector3 PointerWorld(SpriteRenderer host, Vector2 screen)
    {
        var cam = Camera.main;
        if (cam == null) return new Vector3(9999f, 9999f, 0f);
        Vector3 p = screen;
        p.z = cam.WorldToScreenPoint(host.transform.position).z;
        return cam.ScreenToWorldPoint(p);
    }

    /// <summary>供 TapInspectDrag 判断：指针在测试仪 AT/MT 按钮上时不当作放大/缩回</summary>
    bool IsPointerOverTesterButton(Vector2 screen)
    {
        if (tester == null) return false;
        Vector3 w = PointerWorld(tester, screen);
        return OverPoint(tester, atPoint, buttonRadius, w) || OverPoint(tester, mtPoint, buttonRadius, w)
            || OverPoint(tester, testPoint, buttonRadius, w);
    }

    // ---------------------------------------------------------------- 提示条

    void Show(string title, string text, Color color, float seconds)
    {
        if (toast == null) toast = FindObjectOfType<SceneToast>();
        if (toast != null) toast.Show(title, text, color, seconds);
    }

    /// <summary>同一状态内只提示一次：重复点同一个无效操作不会反复刷屏</summary>
    void ShowOnce(string key, string title, string text, Color color, float seconds)
    {
        if (!hintedKeys.Add(key)) return;
        Show(title, text, color, seconds);
    }
}
