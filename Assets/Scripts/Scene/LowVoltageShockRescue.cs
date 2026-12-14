using System;
using System.Collections;
using System.Collections.Generic;
using ClimbPole;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 低压触电事故现场应急处理（第一视角）。
/// 流程：判断环境 → 拉闸切断总电源 → 用木棒将伤者拖离带电区域 → 拨打 120 → 心肺复苏。
/// 本实训不模拟穿戴绝缘手套/绝缘靴，重点考核断电、隔离、单手操作、呼救和胸外按压。
/// </summary>
[DisallowMultipleComponent]
public partial class LowVoltageShockRescue : MonoBehaviour
{
    enum Phase { Intro, Judge, CutPower, Separate, Call120, Cpr, Completed }
    enum CallKind { None, Power, Emergency, Egg }

    // ------------------------------------------------------------------ 配色
    static readonly Color PanelBg = UITheme.Hex("#0E1B2AEE");
    static readonly Color PanelSoft = UITheme.Hex("#14283A");
    static readonly Color PanelLine = UITheme.Hex("#365067");
    static readonly Color Accent = UITheme.Hex("#2F80ED");
    static readonly Color AccentLight = UITheme.Hex("#6FB1FF");
    static readonly Color Good = UITheme.Hex("#2FBF71");
    static readonly Color Warn = UITheme.Hex("#F2C94C");
    static readonly Color Bad = UITheme.Hex("#E2574C");
    static readonly Color Ink = UITheme.Hex("#EAF2FA");
    static readonly Color Muted = UITheme.Hex("#9DB1C4");
    static readonly Color DimInk = UITheme.Hex("#647B90");
    static readonly Color ScreenBg = PhoneShell.ScreenFill;
    static readonly Color ScreenInk = PhoneShell.Ink;
    static readonly Color ScreenSub = PhoneShell.Sub;
    static readonly Color ScreenLine = PhoneShell.Line;
    static readonly Color ScreenSoft = PhoneShell.Soft;

    static readonly string[] StepLabels = { "判断环境", "切断电源", "脱离触电", "拨打120", "心肺复苏" };

    // ------------------------------------------------------------------ 场景引用
    Transform worker, breaker, stick, breakerHandle;
    SpriteRenderer workerSr, breakerSr, stickSr;
    Camera cam;

    Vector3 workerHomePos, stickHomePos;
    Quaternion workerHomeRot, stickHomeRot;
    Vector3 stickHomeScale;
    int stickHomeOrder;
    Vector3 handleHome;
    float handleOnY;

    // ------------------------------------------------------------------ 状态
    Phase phase = Phase.Intro;
    bool hazardCable;
    bool powerNotified, powerCut, victimSafe, called120;
    bool busy, dragging;
    int mistakes;
    float startedAt;
    float sparkBurstUntil;

    // ------------------------------------------------------------------ UI
    Font font;
    Canvas canvas;
    RectTransform canvasRect, viewLayer, worldLayer, hudLayer, toastLayer;
    RectTransform introModal, helpModal, resultModal, phoneModal;
    Text objectiveTitle, objectiveBody, stepBadgeText;
    readonly Image[] stepChips = new Image[5];
    readonly Text[] stepChipTexts = new Text[5];
    UIButton phoneBtn, helpBtn, resetBtn;
    Image phoneDot;
    Text phoneBtnLabel;
    CanvasGroup toastGroup;
    Text toastText;
    Image toastIcon;
    float toastHideAt;
    Text resultStats, resultRating;
    CprPanel cprPanel;
    Text phoneHomeHint, phoneNumberDisplay, dialNumber, dialStatus, callHeader, callTimer;
    GameObject phoneHomeRoot, phoneDialRoot, phoneCallRoot;
    Image dialRing;
    UIButton phoneDeleteKey, phoneCallKey;
    string phoneNumber = "";
    RectTransform callBubbles;
    float phoneHintUntil;
    CallKind callKind;
    bool callConnected;
    float callStart;
    Coroutine dialRoutine;

    // ------------------------------------------------------------------ 世界标记 / 效果
    WorldSpot stickSpot, breakerSpot, cprSpot;
    SpriteRenderer cprHandsSr;
    Vector3 cprHandsHome;
    WorldLabel liveLabel, safeLabel;
    Transform cableRoot;
    SpriteRenderer cableTip;
    readonly List<SpriteRenderer> sparkBits = new List<SpriteRenderer>();
    Transform sparkRoot;
    SpriteRenderer sparkGlow, sparkRing;
    GameObject safeZoneRoot;
    SpriteRenderer safeFill;
    Image dragLine;

    // ------------------------------------------------------------------ 拖拽
    float grabPointerX, grabWorkerX;

    // 木棒拖动
    bool stickDragging, hooked, pointerConsumed;
    Vector3 stickGrabOffset;
    float hookStickX, hookWorkerX;
    const float VictimSafeX = 0.95f;
    const float VictimTargetX = 1.75f;

    // ------------------------------------------------------------ 心肺复苏（流程状态机与引导面板两关共用）
    readonly CprSequence cpr = new CprSequence();
    string cprStatus = "";
    bool cprLocked;                             // 判断脉搏 / 吹气动画进行中，锁住按钮
    Coroutine pulseRoutine, breathRoutine, cprAnim, bubbleRoutine;
    CprSpeechBubble cprBubble;                   // 喊话气泡：贴在伤者头顶上方
    CprWorldProgress cprProgress;                // 场景内的复苏进度（跟随伤者）
    // 人工呼吸：按住按钮持续吹气，胸廓随按住时长抬起
    bool breathHolding;
    bool sceneBreath;        // 本次吹气是在场景里按住伤者发起的（而不是面板按钮）
    float breathHeldAt;
    float breathRiseK;
    Vector3 breathBaseScale;

    readonly Vector3 Contact = new Vector3(-5.55f, -1.78f, -0.5f);

    sealed class WorldSpot
    {
        public RectTransform root;
        public Image fill;
        public Image ring;
        public Text label;
        public Vector3 world;
        public Color color;
        public Action action;

        public void SetActive(bool on)
        {
            if (root != null && root.gameObject.activeSelf != on)
                root.gameObject.SetActive(on);
        }

        public void SetColor(Color c)
        {
            color = c;
            if (fill != null) fill.color = new Color(c.r, c.g, c.b, 0.18f);
            if (ring != null) ring.color = c;
        }

        public void Pulse(float t)
        {
            if (root == null || !root.gameObject.activeSelf) return;
            float p = 0.5f + 0.5f * Mathf.Sin(t * 4.2f);
            if (ring != null)
            {
                ring.rectTransform.localScale = Vector3.one * (1f + p * 0.10f);
                ring.color = new Color(color.r, color.g, color.b, 0.55f + p * 0.45f);
            }
            if (fill != null)
                fill.color = new Color(color.r, color.g, color.b, 0.10f + p * 0.10f);
        }
    }

    // ------------------------------------------------------------------ 生命周期
    void Awake()
    {
        font = Resources.Load<Font>("Scene4ChineseFont");
        if (font == null) font = UITheme.Font;

        EnsureEventSystem();
        FindRefs();
        CaptureHomes();
        BuildCanvas();
        BuildUi();
        BuildWorldFx();
        ResetAll(true, true);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoInstall()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Install();
    }

    /// <summary>场景切换（关卡选择器跳转等）后同样要补装，否则只有播放起始场景才有 UI 框架</summary>
    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) { Install(); }

    static void Install()
    {
        if (UnityEngine.Object.FindAnyObjectByType<LowVoltageShockRescue>() != null) return;
        var scene = SceneManager.GetActiveScene();
        if (scene == null || !scene.name.ToLowerInvariant().Contains("sence6")) return;
        var go = new GameObject("低压触电应急处理");
        go.AddComponent<LowVoltageShockRescue>();
    }

    static void EnsureEventSystem()
    {
        var es = UnityEngine.Object.FindAnyObjectByType<EventSystem>();
        if (es == null)
        {
            var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            var module = go.GetComponent<InputSystemUIInputModule>();
            if (module != null) module.AssignDefaultActions();
            return;
        }

        var existing = es.GetComponent<BaseInputModule>();
        if (existing == null)
        {
            var module = es.gameObject.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
        }
        else if (existing is InputSystemUIInputModule input && input.actionsAsset == null)
        {
            input.AssignDefaultActions();
        }
    }

    void FindRefs()
    {
        cam = Camera.main;
        GameObject go;

        go = GameObject.Find("卡通工人侧面_0");
        if (go != null) { worker = go.transform; workerSr = go.GetComponent<SpriteRenderer>(); }
        go = GameObject.Find("漏电保护器_AI正面_透明_0");
        if (go != null)
        {
            breaker = go.transform;
            breakerSr = go.GetComponent<SpriteRenderer>();
            breakerHandle = breaker.Find("漏电保护器_手柄");
        }
        go = GameObject.Find("木棒_0");
        if (go != null) { stick = go.transform; stickSr = go.GetComponent<SpriteRenderer>(); }

        if (worker == null) Debug.LogWarning("[低压触电] 未找到触电者：卡通工人侧面_0");
        if (breaker == null) Debug.LogWarning("[低压触电] 未找到漏电保护器");
        if (stick == null) Debug.LogWarning("[低压触电] 未找到木棒");
    }

    void CaptureHomes()
    {
        if (worker != null)
        {
            workerHomePos = worker.position;
            workerHomeRot = worker.rotation;
        }
        if (stick != null)
        {
            stickHomePos = stick.position;
            stickHomeRot = stick.rotation;
            stickHomeScale = stick.localScale;
            stickHomeOrder = stickSr != null ? stickSr.sortingOrder : 0;
        }
        if (breakerHandle != null)
        {
            handleHome = breakerHandle.localPosition;
            float onOffset = breakerSr != null ? breakerSr.bounds.size.y * 0.14f : 0.38f;
            handleOnY = handleHome.y + onOffset / Mathf.Abs(breaker.lossyScale.y);
            SetBreakerOn(true);
        }
    }

    void SetBreakerOn(bool on)
    {
        if (breakerHandle == null) return;
        var p = breakerHandle.localPosition;
        p.y = on ? handleOnY : handleHome.y;
        breakerHandle.localPosition = p;
    }

    // ------------------------------------------------------------------ 初始 / 重置
    void ResetAll(bool showIntro, bool resetTimer)
    {
        StopAllCoroutines();
        dialRoutine = null;
        busy = false;
        dragging = false;
        callKind = CallKind.None;
        callConnected = false;

        hazardCable = false;
        powerNotified = powerCut = victimSafe = called120 = false;
        cpr.Reset();
        cprStatus = "";
        cprLocked = false;
        pulseRoutine = null;
        breathRoutine = null;
        cprAnim = null;
        bubbleRoutine = null;
        breathHolding = false;
        sceneBreath = false;
        breathRiseK = 0f;
        if (cprPanel != null) cprPanel.ClearHoldProgress();
        if (cprProgress != null) cprProgress.Hide();
        if (cprBubble != null) cprBubble.Hide();
        stickDragging = false;
        hooked = false;
        mistakes = 0;
        if (resetTimer) startedAt = 0f;
        sparkBurstUntil = 0f;

        if (phoneModal != null) phoneModal.gameObject.SetActive(false);
        if (helpModal != null) helpModal.gameObject.SetActive(false);
        if (resultModal != null) resultModal.gameObject.SetActive(false);
        ResetFx();

        if (worker != null)
        {
            worker.position = workerHomePos;
            worker.rotation = workerHomeRot;
            if (breathBaseScale != Vector3.zero) worker.localScale = breathBaseScale;
            if (workerSr != null) workerSr.color = Color.white;
        }
        if (stick != null)
        {
            stick.gameObject.SetActive(true);
            stick.position = stickHomePos;
            stick.rotation = stickHomeRot;
            stick.localScale = stickHomeScale;
            if (stickSr != null) stickSr.sortingOrder = stickHomeOrder;
        }
        SetBreakerOn(true);

        if (sparkRoot != null) sparkRoot.gameObject.SetActive(true);
        if (sparkGlow != null) sparkGlow.gameObject.SetActive(true);
        if (sparkRing != null) sparkRing.gameObject.SetActive(true);
        SetSparkBitsVisible(true);
        SetLiveLabel(true);

        if (safeZoneRoot != null) safeZoneRoot.SetActive(false);
        if (safeLabel != null) safeLabel.SetVisible(false);
        if (dragLine != null) dragLine.gameObject.SetActive(false);

        if (toastGroup != null) toastGroup.alpha = 0f;
        if (toastText != null) toastText.text = "";

        RefreshAll();

        StartTraining();
    }

    void StartTraining()
    {
        if (introModal != null) introModal.gameObject.SetActive(false);
        if (resultModal != null) resultModal.gameObject.SetActive(false);
        if (helpModal != null) helpModal.gameObject.SetActive(false);
        phase = Phase.CutPower;
        startedAt = Time.unscaledTime;
        mistakes = 0;
        RefreshAll();
        ShowToast("现场确认完毕：点击漏电保护器闸柄拉闸", Accent, 3.6f);
    }

    void CompleteTraining()
    {
        if (phase == Phase.Completed) return;
        phase = Phase.Completed;
        called120 = true;
        RefreshAll();

        float elapsed = Mathf.Max(0f, Time.unscaledTime - startedAt);
        if (resultStats != null)
        {
            string rateText = "   ·   按压 " + cpr.TotalCompressions + " 次   ·   频率达标 " + cpr.InBandPercent + "%";
            resultStats.text = "用时 " + FormatTime(elapsed) + "   ·   违规操作 " + mistakes + " 次" + rateText;
        }
        if (resultRating != null)
        {
            int pct = cpr.InBandPercent;
            int breathPct = cpr.BreathPercent;
            bool excellent = mistakes == 0 && pct >= 90 && breathPct >= 100;
            bool pass = mistakes <= 2 && pct >= 70 && breathPct >= 50;
            string rating = excellent ? "优秀" : (pass ? "合格" : "需加强");
            // 吹气时长不规范时点出来，方便学员知道扣分扣在哪
            string breathNote = breathPct >= 100 ? "" : "（吹气时长规范 " + breathPct + "%）";
            resultRating.text = "评价：" + rating + breathNote;
            resultRating.color = excellent ? Good : (pass ? Warn : Bad);
        }
        if (resultModal != null) resultModal.gameObject.SetActive(true);
    }

    static string FormatTime(float seconds)
    {
        int s = Mathf.RoundToInt(seconds);
        return (s / 60).ToString("00") + ":" + (s % 60).ToString("00");
    }

    // ------------------------------------------------------------------ 每帧
    void Update()
    {
        float t = Time.unscaledTime;

        pointerConsumed = false;
        UpdateStickDrag();
        UpdateGrabHand();

        UpdateWorldSpots(t);
        UpdateSceneBreath();
        UpdateSparks(t);
        UpdateToast();
        UpdatePhone();
        UpdateHudPulse(t);
        if (phase == Phase.Cpr && cprPanel != null) cprPanel.RefreshLive(cpr);
        UpdateCprProgress();
        UpdateSafeZone(t);
        UpdateVictimDrag();

        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            if (helpModal != null && helpModal.gameObject.activeSelf) helpModal.gameObject.SetActive(false);
            else if (phoneModal != null && phoneModal.gameObject.activeSelf) ClosePhone();
        }
    }

    void UpdateWorldSpots(float t)
    {
        if (breakerSpot != null && breaker != null)
            breakerSpot.world = breakerHandle != null
                ? breakerHandle.position
                : breaker.position + new Vector3(0f, -0.60f, 0f);
        if (stickSpot != null && stick != null)
            stickSpot.world = stick.position + new Vector3(0f, 0.20f, 0f);
        if (cprSpot != null && worker != null)
            cprSpot.world = GetCprChestWorld();

        PlaceSpotOnScreen(stickSpot);
        PlaceSpotOnScreen(breakerSpot);
        PlaceSpotOnScreen(cprSpot);

        if (stickSpot != null) stickSpot.Pulse(t);
        if (breakerSpot != null) breakerSpot.Pulse(t);
        if (cprSpot != null) cprSpot.Pulse(t);

        if (PointerCompat.PressedThisFrame && !pointerConsumed && !PointerOverUI())
        {
            Vector2 p = PointerCompat.Screen;
            if (!TryBeginSceneBreath(p) && !TrySceneAirway(p))
            {
                if (SpotContains(breakerSpot, p)) { pointerConsumed = true; breakerSpot.action?.Invoke(); }
                else if (SpotContains(cprSpot, p)) { pointerConsumed = true; cprSpot.action?.Invoke(); }
            }
        }
    }

    /// <summary>开放气道步骤：点伤者头部（口部），第一下清理口腔异物，第二下仰头举颏。</summary>
    bool TrySceneAirway(Vector2 screen)
    {
        if (phase != Phase.Cpr || cpr.Current != CprSequence.Step.Airway || cprLocked || busy) return false;
        if (worker == null || workerSr == null) return false;

        Vector3 w = ScreenToWorld(screen, worker.position.z);
        Bounds b = workerSr.bounds;
        bool onHead = w.x > b.max.x - b.size.x * 0.34f && w.x < b.max.x + 0.10f &&
                      w.y > b.min.y + b.size.y * 0.30f && w.y < b.max.y + 0.10f;
        if (!onHead) return false;

        pointerConsumed = true;
        if (!cpr.AirwayCleared) CprPrimary();
        else CprSecondary();
        return true;
    }

    /// <summary>人工呼吸步骤：在场景里按住伤者（口鼻）开始吹气，和面板按钮等效。</summary>
    bool TryBeginSceneBreath(Vector2 screen)
    {
        if (phase != Phase.Cpr || cpr.Current != CprSequence.Step.Breathe) return false;
        if (worker == null || workerSr == null) return false;

        Vector3 w = ScreenToWorld(screen, worker.position.z);
        Bounds b = workerSr.bounds;
        if (w.x < b.min.x || w.x > b.max.x || w.y < b.min.y || w.y > b.max.y) return false;

        pointerConsumed = true;
        CprBreathDown();
        sceneBreath = breathHolding;   // 只有真的开始了才跟踪松手
        return true;
    }

    /// <summary>场景里按住伤者吹气时，松手即结束这一次吹气。</summary>
    void UpdateSceneBreath()
    {
        if (!sceneBreath) return;
        if (PointerCompat.Held && !PointerCompat.ReleasedThisFrame) return;
        sceneBreath = false;
        CprBreathUp();
    }

    void PlaceSpotOnScreen(WorldSpot spot)
    {
        if (spot == null || spot.root == null || cam == null) return;
        if (!spot.root.gameObject.activeSelf) return;
        Vector3 sp = cam.WorldToScreenPoint(spot.world);
        if (sp.z < 0f)
        {
            var g = spot.root.GetComponent<CanvasGroup>();
            if (g != null) g.alpha = 0f;
            return;
        }
        var group = spot.root.GetComponent<CanvasGroup>();
        if (group != null) group.alpha = 1f;
        spot.root.position = sp;
    }

    static bool SpotContains(WorldSpot spot, Vector2 screen)
    {
        return spot != null && spot.root != null && spot.root.gameObject.activeSelf &&
               RectTransformUtility.RectangleContainsScreenPoint(spot.root, screen, null);
    }

    void UpdateHudPulse(float t)
    {
        if (phoneDot != null)
        {
            bool on = phase == Phase.Call120 && !called120;
            phoneDot.gameObject.SetActive(on);
            if (on)
            {
                float a = 0.55f + 0.45f * Mathf.Sin(t * 6f);
                phoneDot.color = new Color(Bad.r, Bad.g, Bad.b, a);
            }
        }
    }

    void UpdateToast()
    {
        if (toastGroup == null || toastGroup.alpha <= 0f) return;
        float now = Time.unscaledTime;
        if (now > toastHideAt)
        {
            toastGroup.alpha = Mathf.MoveTowards(toastGroup.alpha, 0f, Time.unscaledDeltaTime * 3.2f);
            if (toastGroup.alpha <= 0.001f) toastGroup.gameObject.SetActive(false);
        }
    }

    void UpdateSafeZone(float t)
    {
        if (safeZoneRoot == null) return;
        bool show = phase == Phase.Separate || phase == Phase.Call120 ||
            phase == Phase.Cpr || phase == Phase.Completed;
        if (safeZoneRoot.activeSelf != show) safeZoneRoot.SetActive(show);
        if (!show) return;

        if (safeFill != null)
        {
            Color c = safeFill.color;
            c.a = victimSafe ? 0.42f : 0.24f + 0.08f * (0.5f + 0.5f * Mathf.Sin(t * 3f));
            safeFill.color = c;
        }
    }

    // ------------------------------------------------------------------ 提示 / 公共入口
    void ShowToast(string text, Color color, float seconds = 2.8f)
    {
        if (toastGroup == null) return;
        toastText.text = text;
        toastIcon.color = color;
        toastGroup.gameObject.SetActive(true);
        toastGroup.alpha = 1f;
        toastHideAt = Time.unscaledTime + Mathf.Max(0.2f, seconds);
    }

    void Mistake(string text)
    {
        mistakes++;
        ShowToast(text, Bad, 3f);
        if (workerSr != null) StartCoroutine(FlashWorker());
    }

    IEnumerator FlashWorker()
    {
        if (workerSr == null) yield break;
        Color old = workerSr.color;
        workerSr.color = new Color(1f, 0.42f, 0.42f, old.a);
        yield return new WaitForSecondsRealtime(0.28f);
        if (workerSr != null) workerSr.color = old;
    }

    void RefreshAll()
    {
        RefreshObjective();
        RefreshChips();
        RefreshSpots();
        RefreshPhoneButton();
    }

    void RefreshObjective()
    {
        if (objectiveTitle == null) return;

        int step = 0;
        string title = "", body = "";
        switch (phase)
        {
            case Phase.Intro:
                step = 0;
                title = "判断环境";
                body = "确认现场安全后再靠近伤者。";
                break;
            case Phase.Judge:
                step = 0;
                title = "判断环境";
                if (hazardCable)
                    body = "隐患已确认，准备切断电源。";
                else
                    body = "环顾四周，点击场景中的隐患，确认现场是否安全。";
                break;
            case Phase.CutPower:
                step = 1;
                title = "切断电源";
                body = "点击漏电保护器闸柄拉闸；切勿徒手接触伤者或导线。";
                break;
            case Phase.Separate:
                step = 2;
                title = "脱离触电环境";
                body = hooked
                    ? "已勾住衣角，继续向右拖动，把伤者移到安全位置。"
                    : "拖动木棒勾住伤者衣角，向右拖离带电区；严禁触碰头部、手部皮肤。";
                break;
            case Phase.Call120:
                step = 3;
                title = "拨打 120";
                body = "点击右上角「拨打120」，说明地点和伤情，等待专业救援。";
                break;
            case Phase.Cpr:
                step = 4;
                title = "心肺复苏";
                body = "按右侧引导完成：判断意识 → 呼救 → 判断呼吸脉搏 → 30 次按压 → 开放气道 → 2 次吹气，共 " + CprSequence.CycleCount + " 个循环。";
                break;
            case Phase.Completed:
                step = 4;
                title = "应急处置完成";
                body = "伤者已脱离带电区域，120 已呼叫，心肺复苏 " + CprSequence.CycleCount + " 个循环已完成。";
                break;
        }

        if (stepBadgeText != null)
            stepBadgeText.text = phase == Phase.Completed ? "已完成" :
                ("步骤 " + (step + 1) + " / 5");
        objectiveTitle.text = title;
        objectiveBody.text = body;
    }

    void RefreshChips()
    {
        int active = (phase == Phase.Judge || phase == Phase.Intro) ? 0 :
            phase == Phase.CutPower ? 1 :
            phase == Phase.Separate ? 2 :
            phase == Phase.Call120 ? 3 :
            phase == Phase.Cpr ? 4 : 5;
        for (int i = 0; i < 5; i++)
        {
            bool done = i < active || phase == Phase.Completed;
            bool on = i == active && phase != Phase.Completed;
            if (stepChips[i] != null)
                stepChips[i].color = done ? UITheme.Hex("#1D513C") : (on ? Accent : PanelSoft);
            if (stepChipTexts[i] != null)
            {
                stepChipTexts[i].text = (done ? "√ " : (i + 1) + " ") + StepLabels[i];
                stepChipTexts[i].color = done ? Good : (on ? Color.white : Muted);
            }
        }
    }

    void RefreshSpots()
    {
        if (stickSpot != null)
            stickSpot.SetActive(phase == Phase.Separate && !victimSafe);
        if (breakerSpot != null) breakerSpot.SetActive(phase == Phase.CutPower && !powerCut);
        if (cprSpot != null) cprSpot.SetActive(phase == Phase.Cpr && cpr.Current == CprSequence.Step.Compress && !cprLocked);

        RefreshCprGuide();

        if (stickSpot != null) stickSpot.SetColor(Warn);
        if (breakerSpot != null) breakerSpot.SetColor(Warn);
    }

    void RefreshCprGuide()
    {
        bool show = phase == Phase.Cpr;
        if (show) SyncCprHandsToWorker();
        if (cprPanel != null)
        {
            cprPanel.SetVisible(show);
            if (show) cprPanel.Refresh(cpr, cprStatus, cprLocked);
        }
        bool hands = show && cpr.Current == CprSequence.Step.Compress;
        if (cprHandsSr != null && cprHandsSr.gameObject.activeSelf != hands)
            cprHandsSr.gameObject.SetActive(hands);
    }

    void RefreshPhoneButton()
    {
        if (phoneBtnLabel != null)
        {
            if (phase == Phase.Call120 && !called120) phoneBtnLabel.text = "拨打120";
            else phoneBtnLabel.text = "手机";
        }
        if (phoneDot != null)
        {
            bool on = phase == Phase.Call120 && !called120;
            phoneDot.gameObject.SetActive(on);
        }
    }

    // ------------------------------------------------------------------ 场景交互
    IEnumerator JudgeDoneRoutine()
    {
        busy = true;
        yield return new WaitForSecondsRealtime(1.3f);
        busy = false;
        phase = Phase.CutPower;
        RefreshAll();
        ShowToast("现场确认完毕：点击漏电保护器闸柄拉闸", Accent, 3.6f);
    }

    // ------------------------------------------------------------------ 拖动木棒
    bool TryBeginStickDrag(Vector2 screen)
    {
        if (stick == null || stickSr == null) return false;
        if (phase != Phase.Separate) return false;
        if (busy || dragging) return false;

        Vector3 w = ScreenToWorld(screen, stick.position.z);
        Bounds b = stickSr.bounds;
        const float pad = 0.35f;
        if (w.x < b.min.x - pad || w.x > b.max.x + pad || w.y < b.min.y - pad || w.y > b.max.y + pad)
            return false;

        stickDragging = true;
        pointerConsumed = true;
        ShowGrabHand(true);
        stickGrabOffset = stick.position - w;
        stickGrabOffset.z = 0f;
        hookStickX = stick.position.x;
        hookWorkerX = worker != null ? worker.position.x : 0f;
        hooked = false;
        if (stickSr != null) stickSr.sortingOrder = 40;
        stick.localScale = stickHomeScale * 1.06f;
        RefreshObjective();
        return true;
    }

    void UpdateStickDrag()
    {
        if (!stickDragging)
        {
            if (!busy && !dragging && PointerCompat.PressedThisFrame && !PointerOverUI())
                TryBeginStickDrag(PointerCompat.Screen);
            return;
        }

        if (PointerCompat.ReleasedThisFrame || PointerCompat.Canceled)
        {
            EndStickDrag();
            return;
        }

        StickDragStep(PointerCompat.Screen);
    }

    void StickDragStep(Vector2 screen)
    {
        if (stick == null) { stickDragging = false; return; }

        Vector3 w = ScreenToWorld(screen, stick.position.z);
        Vector3 p = w + stickGrabOffset;
        p.z = stick.position.z;

        if (cam != null && cam.orthographic)
        {
            float halfH = cam.orthographicSize;
            float halfW = halfH * cam.aspect;
            float cx = cam.transform.position.x;
            float cy = cam.transform.position.y;
            p.x = Mathf.Clamp(p.x, cx - halfW + 1.2f, cx + halfW - 1.2f);
            p.y = Mathf.Clamp(p.y, cy - halfH + 0.9f, cy + halfH - 0.9f);
        }
        stick.position = p;

        if (phase == Phase.Separate && !victimSafe)
        {
            UpdateHookPull(p);
        }
    }

    void UpdateHookPull(Vector3 stickPos)
    {
        if (worker == null) return;

        if (!hooked)
        {
            Bounds b = workerSr != null ? workerSr.bounds : new Bounds(worker.position, Vector3.one * 2f);
            bool over = stickPos.x > b.min.x - 0.5f && stickPos.x < b.max.x + 0.5f &&
                        stickPos.y > b.min.y - 0.3f && stickPos.y < b.max.y + 0.9f;
            if (!over) return;

            hooked = true;
            hookStickX = stickPos.x;
            hookWorkerX = worker.position.x;
            ShowToast("已勾住衣角，继续向右拖动，把伤者拉出带电区", Good, 2.8f);
            RefreshObjective();
        }

        float nx = Mathf.Clamp(hookWorkerX + (stickPos.x - hookStickX), workerHomePos.x, VictimTargetX);
        worker.position = new Vector3(nx, workerHomePos.y, workerHomePos.z);

        if (nx >= VictimSafeX)
        {
            EndStickDrag();
            CompleteSeparation();
        }
    }

    void EndStickDrag()
    {
        stickDragging = false;
        hooked = false;
        ShowGrabHand(false);
        if (stick != null)
        {
            stick.localScale = stickHomeScale;
            if (stickSr != null) stickSr.sortingOrder = 30;
        }
        RefreshAll();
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
        if (worker == null) return Vector3.zero;
        if (workerSr != null && workerSr.sprite != null)
        {
            Bounds b = workerSr.bounds;
            return new Vector3(b.max.x - b.extents.x * 0.30f, b.max.y + 0.30f, worker.position.z);
        }
        return worker.position + new Vector3(0.8f, 1.2f, 0f);
    }

    /// <summary>按压步骤：点胸口热点计一次按压，频率 100—120 次/分才计入 30 次。</summary>
    void OnChestClicked()
    {
        if (phase != Phase.Cpr || cprLocked) return;
        pointerConsumed = true;
        if (cpr.Current != CprSequence.Step.Compress) return;

        var r = cpr.RegisterCompression(Time.unscaledTime);
        if (cprAnim != null) StopCoroutine(cprAnim);
        cprAnim = StartCoroutine(CompressChestRoutine());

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
            if (cprPanel != null) cprPanel.Refresh(cpr, cprStatus, cprLocked);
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
        if (worker != null) breathBaseScale = worker.localScale;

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
        if (worker == null || breathBaseScale == Vector3.zero) return;
        worker.localScale = breathBaseScale * (1f + 0.05f * k);
    }

    /// <summary>胸廓回落：规范吹气先停 0.3 秒再落，短吹直接落。</summary>
    IEnumerator BreathFallRoutine(bool holdFirst)
    {
        if (worker == null || breathBaseScale == Vector3.zero) yield break;
        if (holdFirst) yield return new WaitForSecondsRealtime(0.3f);

        float from = breathRiseK;
        float dur = holdFirst ? 0.55f : 0.25f;
        float t = 0f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Lerp(from, 0f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / dur)));
            worker.localScale = breathBaseScale * (1f + 0.05f * k);
            yield return null;
        }
        worker.localScale = breathBaseScale;
        breathRiseK = 0f;
    }

    /// <summary>按压反馈：复苏手势向下压 0.18 再弹回；不占用 busy，避免 100+ 次/分时丢点击。</summary>
    IEnumerator CompressChestRoutine()
    {
        if (cprHandsSr != null)
        {
            Vector3 home = cprHandsHome;
            float t = 0f;
            while (t < 0.10f)
            {
                t += Time.unscaledDeltaTime;
                cprHandsSr.transform.position = Vector3.Lerp(home,
                    home + new Vector3(0f, -0.18f, 0f), Mathf.Clamp01(t / 0.10f));
                yield return null;
            }
            t = 0f;
            while (t < 0.16f)
            {
                t += Time.unscaledDeltaTime;
                cprHandsSr.transform.position = Vector3.Lerp(home + new Vector3(0f, -0.18f, 0f),
                    home, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.16f)));
                yield return null;
            }
            cprHandsSr.transform.position = home;
        }
        cprAnim = null;
    }

    void OnBreakerClicked()
    {
        if (phase != Phase.CutPower || powerCut || busy) return;
        pointerConsumed = true;
        StartCoroutine(PowerOffRoutine());
    }

    IEnumerator PowerOffRoutine()
    {
        busy = true;
        stickDragging = false;
        if (breakerSpot != null) breakerSpot.SetActive(false);

        if (breakerHandle != null)
        {
            float t = 0f;
            while (t < 0.24f)
            {
                t += Time.unscaledDeltaTime;
                var p = breakerHandle.localPosition;
                p.y = Mathf.Lerp(p.y, handleHome.y, Mathf.Clamp01(t / 0.24f));
                breakerHandle.localPosition = p;
                yield return null;
            }
            SetBreakerOn(false);
        }

        sparkBurstUntil = Time.unscaledTime + 0.45f;
        if (breakerSr != null) StartCoroutine(FlashSprite(breakerSr));
        yield return new WaitForSecondsRealtime(0.45f);

        powerCut = true;
        SetLiveLabel(false);
        if (sparkRoot != null) sparkRoot.gameObject.SetActive(false);
        if (sparkGlow != null) sparkGlow.gameObject.SetActive(false);
        if (sparkRing != null) sparkRing.gameObject.SetActive(false);
        if (cableTip != null) cableTip.color = new Color(0.34f, 0.36f, 0.38f, 1f);

        ShowToast("咔哒！总闸已断开，电源已切断", Good, 3f);
        yield return new WaitForSecondsRealtime(0.8f);

        phase = Phase.Separate;
        busy = false;
        RefreshAll();
        ShowToast("电源已切断。用木棒勾住衣角，把伤者向右拖离带电区", Accent, 3.4f);
        yield return null;
    }

    IEnumerator FlashSprite(SpriteRenderer sr)
    {
        if (sr == null) yield break;
        sr.color = new Color(1f, 0.92f, 0.45f, 1f);
        yield return new WaitForSecondsRealtime(0.12f);
        if (sr != null) sr.color = Color.white;
    }

    // ------------------------------------------------------------------ 拖拽伤者
    void UpdateVictimDrag()
    {
        // 伤者只能由木棒勾住衣角移动。直接点击或拖动伤者一律按违规处理，
        // 避免学员绕过“断电 → 绝缘隔离 → 脱离触电”的考核流程。
        if (phase == Phase.Separate && !victimSafe && !busy && !stickDragging &&
            !pointerConsumed && PointerCompat.PressedThisFrame && !PointerOverUI())
        {
            TryBeginVictimDrag(PointerCompat.Screen);
        }
    }

    void TryBeginVictimDrag(Vector2 screen)
    {
        if (worker == null || workerSr == null) return;
        Vector3 w = ScreenToWorld(screen, worker.position.z);
        Bounds b = workerSr.bounds;
        if (w.x < b.min.x || w.x > b.max.x || w.y < b.min.y || w.y > b.max.y) return;

        Mistake("严禁徒手拉扯触电者！请使用干燥木棒勾住衣角");
    }

    void CompleteSeparation()
    {
        if (victimSafe) return;
        victimSafe = true;
        dragging = false;
        if (dragLine != null) dragLine.gameObject.SetActive(false);

        Vector3 from = worker.position;
        StartCoroutine(SnapVictimRoutine(from));
    }

    IEnumerator SnapVictimRoutine(Vector3 from)
    {
        busy = true;
        Vector3 to = new Vector3(VictimTargetX, workerHomePos.y, workerHomePos.z);
        float t = 0f;
        while (t < 0.32f)
        {
            t += Time.unscaledDeltaTime;
            worker.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.32f)));
            yield return null;
        }
        worker.position = to;
        busy = false;
        phase = Phase.Call120;
        if (safeLabel != null) { safeLabel.SetText("已脱离带电体"); safeLabel.SetVisible(true); }
        RefreshAll();
        ShowToast("已脱离触电环境，全程未直接接触皮肤", Good, 3.2f);
        StartCoroutine(ReturnStickHomeRoutine());
    }

    IEnumerator ReturnStickHomeRoutine()
    {
        if (stick == null) yield break;
        Vector3 p0 = stick.position;
        Quaternion r0 = stick.rotation;
        float t = 0f;
        while (t < 0.45f)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.45f));
            stick.position = Vector3.Lerp(p0, stickHomePos, k);
            stick.rotation = Quaternion.Slerp(r0, stickHomeRot, k);
            yield return null;
        }
        stick.position = stickHomePos;
        stick.rotation = stickHomeRot;
        if (stickSr != null) stickSr.sortingOrder = stickHomeOrder;
    }

    void UpdateDragLine(Vector2 screen)
    {
        if (dragLine == null) return;
        Vector2 hand = stick != null && cam != null
            ? (Vector2)cam.WorldToScreenPoint(stick.position)
            : new Vector2(Screen.width * 0.90f, Screen.height * 0.10f);
        Vector2 d = screen - hand;
        // 拖拽线的长度要换算成画布单位（屏幕像素 ÷ 画布缩放），否则界面放大后线会画长。
        float canvasScale = canvas != null && canvas.scaleFactor > 0.0001f ? canvas.scaleFactor : 1f;
        dragLine.rectTransform.position = hand;
        dragLine.rectTransform.sizeDelta = new Vector2(Mathf.Max(1f, d.magnitude / canvasScale), 20f);
        float angle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
        dragLine.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
    }

    Vector3 ScreenToWorld(Vector2 screen, float z)
    {
        if (cam == null) return Vector3.zero;
        float depth = Mathf.Abs(cam.transform.position.z - z);
        return cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, depth));
    }

    bool PointerOverUI()
    {
        var es = EventSystem.current;
        if (es == null) return false;
        if (PointerCompat.IsTouch) return es.IsPointerOverGameObject(PointerCompat.PointerId);
        return es.IsPointerOverGameObject();
    }
}
