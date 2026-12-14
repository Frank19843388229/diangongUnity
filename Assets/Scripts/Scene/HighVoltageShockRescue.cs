using System.Collections;
using System.Collections.Generic;
using ClimbPole;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// 高压触电事故现场应急处理（与低压 sence6 同一场景内的第二套演练）。
/// 高压不能自行拉闸，流程固定为：
/// 1 电话通知供电单位停电 → 2 戴绝缘手套、穿绝缘靴 → 3 用绝缘杆使触电者脱离带电体
/// → 4 拨打 120 → 5 心肺复苏。
/// 画面只保留：伤者、断落导线、绝缘杆、装备按钮，其余交给背景图。
/// </summary>
[DisallowMultipleComponent]
public partial class HighVoltageShockRescue : MonoBehaviour
{
    public enum Phase { Notify, Wear, Separate, Call120, Cpr, Completed }

    // ------------------------------------------------------------------ 配色（与低压关一致）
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
    static readonly Color ScreenBg = UITheme.Hex("#F4F7FB");
    static readonly Color ScreenInk = UITheme.Hex("#1F2D35");
    static readonly Color ScreenSub = UITheme.Hex("#687781");
    static readonly Color ScreenLine = UITheme.Hex("#D8E2EA");
    static readonly Color ScreenSoft = UITheme.Hex("#E9EFF5");

    static readonly string[] StepLabels = { "通知停电", "佩戴护具", "脱离触电", "拨打120", "心肺复苏" };

    // ------------------------------------------------------------------ 场景布局（世界坐标，与低压共用同一正交视野）
    const float VictimHomeX = 1.05f;
    const float VictimHomeY = -2.30f;
    const float VictimHomeZ = -1.00f;
    const float VictimRotZ = 270.67f;
    const float VictimScaleX = 0.39f;
    const float VictimScaleY = 0.48f;

    const float RodHomeX = 8.05f;
    const float RodHomeY = -3.55f;
    const float RodScale = 0.30f;
    const float RodHomeRot = 11f;

    const float VictimSafeX = 4.20f;      // 拖离目标
    const float VictimReachX = 3.90f;     // 判定脱离的阈值

    // ------------------------------------------------------------ 心肺复苏（流程状态机与引导面板两关共用）
    readonly CprSequence cpr = new CprSequence();
    CprPanel cprPanel;
    string cprStatus = "";
    bool cprLocked;                                   // 判断脉搏 / 吹气动画进行中，锁住按钮
    Coroutine pulseRoutine, breathRoutine, flashRoutine, bubbleRoutine;
    CprSpeechBubble cprBubble;                       // 喊话气泡：贴在伤者头顶上方
    CprWorldProgress cprProgress;                    // 场景内的复苏进度（跟随伤者）
    // 人工呼吸：按住按钮持续吹气，胸廓随按住时长抬起
    bool breathHolding;
    bool sceneBreath;        // 本次吹气是在场景里按住伤者发起的（而不是面板按钮）
    float breathHeldAt;
    float breathRiseK;
    Vector3 breathBaseScale;

    // ------------------------------------------------------------------ 场景对象
    Transform victim, rod;
    SpriteRenderer victimSr, rodSr;
    Transform cableRoot;
    SpriteRenderer cableTip;
    Camera cam;
    GameObject victimGo, rodGo;

    Vector3 rodHomePos;
    Vector3 victimHomePos;

    // ------------------------------------------------------------------ 状态
    Phase phase = Phase.Notify;
    bool powerOff, glovesOn, bootsOn, victimSafe, called120;
    bool busy, rodDragging, hooked, pointerConsumed;
    int mistakes;
    float startedAt;
    float rodGrabDx, hookRodX, hookVictimX;

    // ------------------------------------------------------------------ UI
    Font font;
    Canvas canvas;
    RectTransform canvasRect, worldLayer, hudLayer, toastLayer;
    RectTransform helpModal, resultModal, phoneModal;
    GearPill glovePill, bootPill;
    Text objectiveTitle, objectiveBody;
    UIButton phoneBtn, helpBtn, resetBtn;
    Image phoneDot;
    Text phoneBtnLabel;
    CanvasGroup toastGroup;
    Text toastText;
    Image toastIcon;
    float toastHideAt;
    Text resultStats, resultRating;
    RectTransform phoneHomeRoot, phoneCallRoot;
    Text phoneNumberDisplay, callHeader, callTimer, callStatus;
    Text phoneHomeHint, callAvatarText;
    UIButton phoneDeleteKey, phoneCallKey;
    string phoneNumber = "";
    RectTransform callBubbles;
    float callBubbleY;
    float callStart;
    bool callConnected;
    int callKind;     // 0 无 1 供电 2 急救 3 彩蛋
    PhoneShell.EggEntry activeEgg;
    Coroutine callRoutine;
    float phoneHintUntil;

    // ------------------------------------------------------------------ 生命周期
    void Awake()
    {
        font = Resources.Load<Font>("Scene4ChineseFont");
        if (font == null) font = UITheme.Font;

        EnsureEventSystem();
        cam = Camera.main;
        BuildCanvas();
        BuildUi();
        BuildWorld();
        ResetAll(true);
    }

    static void EnsureEventSystem()
    {
        if (Object.FindAnyObjectByType<EventSystem>() != null) return;
        var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        var module = go.GetComponent<InputSystemUIInputModule>();
        if (module != null) module.AssignDefaultActions();
    }

    /// <summary>场景里的工人立绘被低压关复用，这里取它的 Sprite（对象可能已 SetActive(false)，不能用 GameObject.Find）。</summary>
    static Sprite FindSceneWorkerSprite()
    {
        var all = Resources.FindObjectsOfTypeAll<SpriteRenderer>();
        for (int i = 0; i < all.Length; i++)
        {
            var sr = all[i];
            if (sr == null || sr.sprite == null) continue;
            if (!sr.gameObject.scene.IsValid()) continue;
            if (sr.gameObject.name == "卡通工人侧面_0") return sr.sprite;
        }
        return null;
    }

    // ------------------------------------------------------------------ 重置 / 开始
    public void ResetAll(bool resetTimer)
    {
        StopAllCoroutines();
        ResetWearFx();
        ResetFirstPersonFx();
        callRoutine = null;
        busy = false;
        rodDragging = false;
        hooked = false;
        powerOff = glovesOn = bootsOn = victimSafe = called120 = false;
        mistakes = 0;
        callKind = 0;
        callConnected = false;
        phoneNumber = "";
        cpr.Reset();
        cprStatus = "";
        cprLocked = false;
        pulseRoutine = null;
        breathRoutine = null;
        flashRoutine = null;
        bubbleRoutine = null;
        breathHolding = false;
        sceneBreath = false;
        breathRiseK = 0f;
        if (cprPanel != null) cprPanel.ClearHoldProgress();
        if (cprProgress != null) cprProgress.Hide();
        if (cprBubble != null) cprBubble.Hide();

        if (helpModal != null) helpModal.gameObject.SetActive(false);
        if (resultModal != null) resultModal.gameObject.SetActive(false);
        if (phoneModal != null) phoneModal.gameObject.SetActive(false);
        if (phoneHomeRoot != null) RefreshPhoneDialer();

        if (victim != null)
        {
            victim.position = victimHomePos;
            victim.rotation = Quaternion.Euler(0f, 0f, VictimRotZ);
            if (breathBaseScale != Vector3.zero) victim.localScale = breathBaseScale;
            if (victimSr != null) victimSr.color = Color.white;
        }
        if (rod != null)
        {
            rod.gameObject.SetActive(false);
            rod.position = rodHomePos;
            rod.rotation = Quaternion.Euler(0f, 0f, RodHomeRot);
            float s = SpriteFactory.UnitSize(rodSr != null ? rodSr.sprite : null);
            rod.localScale = Vector3.one * (4.3f / Mathf.Max(0.001f, s));
        }
        if (cableTip != null) cableTip.color = new Color(0.93f, 0.30f, 0.16f, 1f);

        if (toastGroup != null) { toastGroup.alpha = 0f; toastGroup.gameObject.SetActive(false); }

        phase = Phase.Notify;
        if (resetTimer) startedAt = Time.unscaledTime;
        RefreshAll();
        ShowToast("高压设备触电：先电话通知供电单位停电，严禁自行操作开关", Accent, 4.2f);
    }

    // ------------------------------------------------------------------ 每帧
    void Update()
    {
        pointerConsumed = false;
        UpdateFirstPersonFx();
        UpdateRodDrag();
        UpdateVictimGuard();
        UpdateChestClick();
        UpdateSceneBreath();
        UpdateToast();
        UpdatePhoneTimer();
        if (phase == Phase.Cpr && cprPanel != null) cprPanel.RefreshLive(cpr);
        UpdateCprProgress();

        var kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame)
        {
            if (phoneModal != null && phoneModal.gameObject.activeSelf) ClosePhone();
            else if (helpModal != null && helpModal.gameObject.activeSelf) helpModal.gameObject.SetActive(false);
        }
    }

    // ------------------------------------------------------------------ 世界交互：绝缘杆
    void UpdateRodDrag()
    {
        if (!rodDragging)
        {
            if (rod != null && rod.gameObject.activeSelf && !busy &&
                PointerCompat.PressedThisFrame && !PointerOverUI())
                TryBeginRodDrag(PointerCompat.Screen);
            return;
        }

        if (PointerCompat.ReleasedThisFrame || PointerCompat.Canceled) { EndRodDrag(); return; }
        RodDragStep(PointerCompat.Screen);
    }

    void TryBeginRodDrag(Vector2 screen)
    {
        if (rod == null || rodSr == null) return;
        if (phase != Phase.Separate) return;

        Vector3 w = ScreenToWorld(screen, rod.position.z);
        Bounds b = rodSr.bounds;
        const float pad = 0.45f;
        if (w.x < b.min.x - pad || w.x > b.max.x + pad || w.y < b.min.y - pad || w.y > b.max.y + pad) return;

        rodDragging = true;
        pointerConsumed = true;
        rodGrabDx = rod.position.x - w.x;
        hookRodX = rod.position.x;
        hookVictimX = victim != null ? victim.position.x : 0f;
        hooked = false;
        if (rodSr != null) rodSr.sortingOrder = 40;
        rod.localScale *= 1.05f;
        ShowRodHand(true);
    }

    void RodDragStep(Vector2 screen)
    {
        if (rod == null) { rodDragging = false; return; }

        Vector3 w = ScreenToWorld(screen, rod.position.z);
        Vector3 p = rod.position;
        p.x = w.x + rodGrabDx;
        p.y = w.y;
        p.z = rod.position.z;

        if (cam != null && cam.orthographic)
        {
            float halfH = cam.orthographicSize;
            float halfW = halfH * cam.aspect;
            p.x = Mathf.Clamp(p.x, -halfW + 2.2f, halfW - 1.6f);
            p.y = Mathf.Clamp(p.y, -halfH + 0.9f, halfH - 1.2f);
        }
        rod.position = p;
        if (phase == Phase.Separate && !victimSafe) UpdateHook(p);
    }

    void UpdateHook(Vector3 rodPos)
    {
        if (victim == null) return;

        if (!hooked)
        {
            Bounds b = victimSr != null ? victimSr.bounds : new Bounds(victim.position, Vector3.one * 2f);
            bool over = rodPos.x > b.min.x - 0.6f && rodPos.x < b.max.x + 0.05f &&
                        rodPos.y > b.min.y - 0.4f && rodPos.y < b.max.y + 0.9f;
            if (!over) return;
            hooked = true;
            hookRodX = rodPos.x;
            hookVictimX = victim.position.x;
            ShowToast("已勾住衣物，继续向右拖动，把人带离带电体", Good, 2.6f);
        }

        float nx = Mathf.Clamp(hookVictimX + (rodPos.x - hookRodX), VictimHomeX, VictimSafeX);
        victim.position = new Vector3(nx, victimHomePos.y, victimHomePos.z);
        if (nx >= VictimReachX) { EndRodDrag(); CompleteSeparation(); }
    }

    void EndRodDrag()
    {
        rodDragging = false;
        hooked = false;
        ShowRodHand(false);
        if (rod != null)
        {
            float s = SpriteFactory.UnitSize(rodSr != null ? rodSr.sprite : null);
            rod.localScale = Vector3.one * (4.3f / Mathf.Max(0.001f, s));
            if (rodSr != null) rodSr.sortingOrder = 30;
        }
    }

    /// <summary>只要还没脱离，徒手去点伤者一律记违规。</summary>
    void UpdateVictimGuard()
    {
        if (phase != Phase.Separate || victimSafe || busy || rodDragging) return;
        if (pointerConsumed || !PointerCompat.PressedThisFrame || PointerOverUI()) return;
        if (victim == null || victimSr == null) return;

        Vector3 w = ScreenToWorld(PointerCompat.Screen, victim.position.z);
        Bounds b = victimSr.bounds;
        if (w.x < b.min.x || w.x > b.max.x || w.y < b.min.y || w.y > b.max.y) return;

        pointerConsumed = true;
        Mistake("严禁徒手拉扯触电者！高压必须用绝缘杆使其脱离");
    }

    /// <summary>心肺复苏阶段：点伤者胸腹部即计为一次按压；人工呼吸步骤则改为按住伤者口鼻吹气。</summary>
    void UpdateChestClick()
    {
        if (phase != Phase.Cpr || busy) return;
        if (pointerConsumed || !PointerCompat.PressedThisFrame || PointerOverUI()) return;
        if (victim == null || victimSr == null) return;

        Vector3 w = ScreenToWorld(PointerCompat.Screen, victim.position.z);
        Bounds b = victimSr.bounds;
        if (w.x < b.min.x || w.x > b.max.x || w.y < b.min.y || w.y > b.max.y) return;

        pointerConsumed = true;

        // 人工呼吸：直接在场景里按住伤者（口鼻）吹气，和面板按钮等效
        if (cpr.Current == CprSequence.Step.Breathe)
        {
            CprBreathDown();
            sceneBreath = breathHolding;   // 只有真的开始了才跟踪松手
            return;
        }

        // 开放气道：点伤者头部（口部），第一下清理口腔异物，第二下仰头举颏
        if (cpr.Current == CprSequence.Step.Airway)
        {
            if (!OnVictimHead(w))
            {
                ShowToast("点伤者头部（口部）开放气道", Warn, 1.5f);
                return;
            }
            if (!cpr.AirwayCleared) CprPrimary();
            else CprSecondary();
            return;
        }

        OnChestClicked();
    }

    /// <summary>指针是否落在伤者头部（口部）那一小块区域。</summary>
    bool OnVictimHead(Vector3 w)
    {
        if (victimSr == null) return false;
        Bounds b = victimSr.bounds;
        return w.x > b.max.x - b.size.x * 0.34f && w.x < b.max.x + 0.10f &&
               w.y > b.min.y + b.size.y * 0.30f && w.y < b.max.y + 0.10f;
    }

    /// <summary>场景里按住伤者吹气时，松手即结束这一次吹气。</summary>
    void UpdateSceneBreath()
    {
        if (!sceneBreath) return;
        if (PointerCompat.Held && !PointerCompat.ReleasedThisFrame) return;
        sceneBreath = false;
        CprBreathUp();
    }

    void CompleteSeparation()
    {
        if (victimSafe) return;
        victimSafe = true;
        StartCoroutine(SnapVictimRoutine());
    }

    IEnumerator SnapVictimRoutine()
    {
        busy = true;
        Vector3 from = victim.position;
        Vector3 to = new Vector3(VictimSafeX, victimHomePos.y, victimHomePos.z);
        float t = 0f;
        while (t < 0.32f)
        {
            t += Time.unscaledDeltaTime;
            victim.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.32f)));
            yield return null;
        }
        victim.position = to;
        busy = false;
        phase = Phase.Call120;
        RefreshAll();
        ShowToast("触电者已脱离带电体，立即拨打 120", Good, 3.2f);
        StartCoroutine(ReturnRodRoutine());
    }

    IEnumerator ReturnRodRoutine()
    {
        if (rod == null) yield break;
        rod.gameObject.SetActive(false);
        yield return null;
    }

    // ------------------------------------------------------------------ 装备
    public void WearGloves()
    {
        if (phase != Phase.Wear || glovesOn) return;
        if (wearFxBusy) { gloveQueued = true; return; }
        StartCoroutine(WearGlovesRoutine());
    }

    public void WearBoots()
    {
        if (phase != Phase.Wear || bootsOn) return;
        if (wearFxBusy) { bootQueued = true; return; }
        StartCoroutine(WearBootsRoutine());
    }

    void CheckWearDone()
    {
        if (glovesOn && bootsOn) StartCoroutine(WearDoneRoutine());
    }

    IEnumerator WearDoneRoutine()
    {
        busy = true;
        yield return new WaitForSecondsRealtime(0.75f);
        busy = false;
        phase = Phase.Separate;
        if (rod != null)
        {
            rod.gameObject.SetActive(true);
            rod.position = rodHomePos;
            rod.rotation = Quaternion.Euler(0f, 0f, RodHomeRot);
        }
        RefreshAll();
        ShowToast("护具齐全。用绝缘杆勾住衣物，把触电者拖离带电体", Accent, 3.6f);
    }

    // ------------------------------------------------------------------ 电源
    void OnPowerOffConfirmed()
    {
        if (powerOff) return;
        powerOff = true;
        if (cableTip != null) cableTip.color = new Color(0.34f, 0.36f, 0.38f, 1f);
        phase = Phase.Wear;
        RefreshAll();
        ShowToast("供电单位已停电，线路无电。先戴绝缘手套、穿绝缘靴", Accent, 3.8f);
    }

    // ------------------------------------------------------------------ 评分
    void Mistake(string text)
    {
        mistakes++;
        ShowToast(text, Bad, 3.2f);
        if (victimSr != null) StartCoroutine(FlashVictim());
    }

    IEnumerator FlashVictim()
    {
        if (victimSr == null) yield break;
        Color old = victimSr.color;
        victimSr.color = new Color(1f, 0.45f, 0.42f, old.a);
        yield return new WaitForSecondsRealtime(0.28f);
        if (victimSr != null) victimSr.color = old;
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
            string rate = "　·　按压 " + cpr.TotalCompressions + " 次　·　频率达标 " + cpr.InBandPercent + "%";
            resultStats.text = "用时 " + FormatTime(elapsed) + "　·　违规 " + mistakes + " 次" + rate;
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

    // ------------------------------------------------------------------ 提示
    void ShowToast(string text, Color color, float seconds = 2.8f)
    {
        if (toastGroup == null) return;
        toastText.text = text;
        toastIcon.color = color;
        toastGroup.gameObject.SetActive(true);
        toastGroup.alpha = 1f;
        toastHideAt = Time.unscaledTime + Mathf.Max(0.2f, seconds);
    }

    void UpdateToast()
    {
        if (toastGroup == null || toastGroup.alpha <= 0f) return;
        if (Time.unscaledTime > toastHideAt)
        {
            toastGroup.alpha = Mathf.MoveTowards(toastGroup.alpha, 0f, Time.unscaledDeltaTime * 3.2f);
            if (toastGroup.alpha <= 0.001f) toastGroup.gameObject.SetActive(false);
        }
    }

    // ------------------------------------------------------------------ 刷新
    void RefreshAll()
    {
        RefreshObjective();
        RefreshPills();
        RefreshPhoneButton();
        RefreshCprGuide();
    }

    void RefreshObjective()
    {
        if (objectiveTitle == null) return;

        string title = "", body = "";
        switch (phase)
        {
            case Phase.Notify:
                title = "通知停电";
                body = "点右上「手机」，拨打供电单位电话通知停电；高压设备严禁自己操作开关。";
                break;
            case Phase.Wear:
                title = "佩戴绝缘护具";
                body = "点下方按钮，戴好绝缘手套、穿好绝缘靴，才能靠近带电体。";
                break;
            case Phase.Separate:
                title = "使触电者脱离带电体";
                body = hooked
                    ? "已勾住衣物，继续向右拖动，把人带到安全位置。"
                    : "拖动绝缘杆勾住衣物，把人拖离带电体；只接触衣物，不接触皮肤。";
                break;
            case Phase.Call120:
                title = "拨打 120";
                body = "点右上「拨打120」，说明地点与伤情，等调度员指导。";
                break;
            case Phase.Cpr:
                title = "心肺复苏";
                body = "按左侧引导完成：判断意识 → 呼救 → 判断呼吸脉搏 → 30 次按压 → 开放气道 → 2 次吹气，共 " + CprSequence.CycleCount + " 个循环。";
                break;
            case Phase.Completed:
                title = "应急处置完成";
                body = "已停电 → 已穿戴护具 → 已脱离带电体 → 120 已呼叫 → 心肺复苏 " + CprSequence.CycleCount + " 个循环完成。";
                break;
        }
        objectiveTitle.text = title;
        objectiveBody.text = body;
    }

    void RefreshPills()
    {
        bool show = phase == Phase.Wear;
        if (glovePill != null)
        {
            if (glovePill.root.gameObject.activeSelf != show) glovePill.root.gameObject.SetActive(show);
            glovePill.SetWorn(glovesOn);
        }
        if (bootPill != null)
        {
            if (bootPill.root.gameObject.activeSelf != show) bootPill.root.gameObject.SetActive(show);
            bootPill.SetWorn(bootsOn);
        }
    }

    /// <summary>穿戴动画播放时把底部护具图钉淡出，动画结束后再淡回来。</summary>
    void SetPillAlpha(float alpha)
    {
        if (glovePill != null && glovePill.group != null)
        {
            glovePill.group.alpha = alpha;
            glovePill.group.blocksRaycasts = alpha > 0.01f;
            glovePill.group.interactable = alpha > 0.01f;
        }
        if (bootPill != null && bootPill.group != null)
        {
            bootPill.group.alpha = alpha;
            bootPill.group.blocksRaycasts = alpha > 0.01f;
            bootPill.group.interactable = alpha > 0.01f;
        }
    }

    void RefreshPhoneButton()
    {
        if (phoneBtnLabel != null)
            phoneBtnLabel.text = phase == Phase.Notify ? "拨打95598" :
                                 phase == Phase.Call120 ? "拨打120" : "手机";
        if (phoneDot != null)
        {
            bool on = (phase == Phase.Notify && !powerOff) || (phase == Phase.Call120 && !called120);
            phoneDot.gameObject.SetActive(on);
        }
    }

    bool PointerOverUI()
    {
        var es = EventSystem.current;
        if (es == null) return false;
        if (PointerCompat.IsTouch) return es.IsPointerOverGameObject(PointerCompat.PointerId);
        return es.IsPointerOverGameObject();
    }

    Vector3 ScreenToWorld(Vector2 screen, float z)
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) return Vector3.zero;
        float depth = Mathf.Abs(cam.transform.position.z - z);
        return cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, depth));
    }
}
