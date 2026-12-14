using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 围杆带 / 安全绳冲击试验（点击底栏对应道具触发）：
/// 工人从屏幕右侧走到水泥电杆旁，系上粗 LineRenderer 绳带（围杆带=红、安全绳=白），
/// 围杆带面朝杆双手握带后仰受力；安全绳转过身背对杆、绳系腰背前倾受力；下沉回弹后松带，
/// 转身走回屏幕最右侧落点并转回原朝向。
/// 前提：requiredEquipName 指定的道具（安全带）已穿戴，否则 TapCollectItem 确认时提示并退回。
/// 挂在工人（卡通工人侧面_0）上；由 TapCollectItem.impactTrigger 调用 Trigger()。
/// </summary>
[DisallowMultipleComponent]
public class WrapStrapImpactTest : MonoBehaviour
{
    [Header("引用（留空自动找）")]
    public Transform pole;
    public WorkerWalkRig walkRig;
    public DoorPortalTransfer portal;
    [Tooltip("装备门控（留空自动取本物体上的 WorkerGearGate）；穿齐所有装备才触发爬杆")]
    public WorkerGearGate gearGate;

    [Header("站位")]
    [Tooltip("工人站在电杆中心右侧多远")]
    public float standOffset = 1.9f;
    public float walkSpeed = 1.2f;

    [Header("绳带")]
    [Tooltip("绳子粗细（世界单位）")]
    public float strapWidth = 0.14f;
    public Color wrapStrapColor = new Color(0.80f, 0.22f, 0.16f);
    public Color safetyRopeColor = new Color(0.93f, 0.92f, 0.86f);
    [Tooltip("绕身安全带的颜色（区别于白色防坠器长绳）")]
    public Color safetyBeltColor = new Color(0.95f, 0.55f, 0.15f);
    [Tooltip("系绕点相对工人腰部的高度偏移")]
    public float anchorYOffset = 0f;
    [Tooltip("松弛时绳子中段下垂量")]
    public float idleSag = 0.08f;

    [Header("冲击动作")]
    public float leanAngle = 18f;
    public float leanDuration = 0.5f;
    public float dipAmount = 0.07f;

    [Header("前提条件")]
    [Tooltip("冲击试验前必须已穿戴的拖拽道具名（空=不限制）；未穿时点确认只提示并飞回槽位")]
    public string requiredEquipName = "安全带_穿戴_0";

    [Header("脚扣踩扣上杆冲击")]
    [Tooltip("上杆抬升高度（脚扣扣在杆上、人踩立悬起）")]
    public float climbHeight = 0.7f;
    [Tooltip("踩扣站位：工人根节点在电杆中心右侧多远")]
    public float climbStandOffset = 0.6f;
    [Tooltip("踩扣上杆时躯干倾角（度）；直立踩扣，不抱杆")]
    public float climbBodyLean = 8f;

    [Header("脚扣钩扣（钩住电杆）")]
    [Tooltip("钩扣与脚踏的颜色（金属灰）")]
    public Color footBuckleColor = new Color(0.52f, 0.54f, 0.57f);
    [Tooltip("钩扣环抱电杆的半径（世界单位）")]
    public float hookRadius = 0.28f;
    [Tooltip("钩扣/脚踏的线宽（世界单位）")]
    public float hookThickness = 0.08f;
    [Tooltip("未钩住时钩口张开角度（度，开口朝工人一侧）")]
    public float hookOpenGap = 150f;
    [Tooltip("钩住电杆后钩口夹紧角度（度）")]
    public float hookClosedGap = 40f;
    [Tooltip("钩扣从脚边甩到杆上并夹紧的时长（秒）")]
    public float hookSnapDuration = 0.45f;
    [Tooltip("脚踏承托脚掌的长度（世界单位）")]
    public float pedalLength = 0.36f;
    [Tooltip("抬脚踩上脚扣、重心压上去的时长（秒）")]
    public float stepOnDuration = 0.55f;
    [Tooltip("承重下沉时钩扣随之下沉的比例（1=脚踏始终贴住脚掌，0=钩扣固定不动）")]
    [Range(0f, 1f)] public float hookSinkRatio = 1f;

    [Header("爬杆")]
    [Tooltip("爬杆时根节点贴杆距离（电杆中心右侧）")]
    public float climbHugOffset = 0.35f;
    [Tooltip("爬杆时躯干向杆倾角（度）")]
    public float climbLean = 22f;
    [Tooltip("爬杆上升高度")]
    public float climbRise = 3.2f;
    [Tooltip("踩扣冲击下沉量（比围杆带冲击更明显，体现重量压到脚扣上）")]
    public float climbDipAmount = 0.18f;
    [Tooltip("踩扣站定后、冲击前的停顿（秒），让冲击成为独立节拍")]
    public float climbStandHold = 0.4f;
    [Tooltip("爬杆上升时长（秒）")]
    public float climbDuration = 6.4f;
    [Tooltip("上杆和下杆各自交替踩扣的次数")]
    [Range(2, 8)] public int climbStepCount = 4;
    [Tooltip("抬腿寻找上一只脚扣时的髋关节摆幅（度）")]
    public float climbStepAmp = 42f;
    [Tooltip("防坠绳锚点相对腰部的偏移（右上）")]
    public Vector2 fallAnchorOffset = new Vector2(2.5f, 2.2f);

    LineRenderer strap;
    Transform handPoint;
    Transform armNear, armFar, body, head;
    Transform legNear, legFar;
    SpriteRenderer torsoSr;
    bool busy;
    bool strapOn;
    bool waistAnchor;
    bool pendingFootBuckle;
    bool climbRopesOn;
    bool climbing;
    bool impactTestDone;
    Vector3 fallAnchor;
    LineRenderer climbRope, climbHandRope, climbStrap, climbBelt;
    LineRenderer footHook, footPedal;
    Transform footNear;
    Vector3 hookDrawCenter;
    float hookDrawGap;
    float footHookSink;
    float footPedalEndX;

    // 爬杆按钮（世界空间、相机锚定）：穿齐+冲击完成才点亮，点击播放爬杆
    GameObject climbBtnGo;
    SpriteRenderer climbBtnSr;
    TextMesh climbBtnLabel, climbBtnHint;
    Vector3 climbBtnBaseScale;
    bool climbBtnReady;
    float climbBtnHintFlash;
    static readonly Color ClimbBtnReadyColor = new Color(0.95f, 0.62f, 0.15f);
    static readonly Color ClimbBtnLockedColor = new Color(0.42f, 0.45f, 0.50f);
    static readonly Color ClimbHintColor = new Color(0.85f, 0.87f, 0.90f);

    // 先后顺序锁：安全带(前置道具)未穿时锁住脚扣拖拽，穿上后解锁
    DragConfig[] footClaspDrags;
    bool footClaspLocked;
    bool footClaspHintShown;
    SceneToast orderToast;

    /// <summary>是否已完成围杆带/安全绳冲击试验；未做冲击试验就爬杆属安全隐患，故爬杆以此为前提。</summary>
    public bool ImpactTestCompleted => impactTestDone;
    float sag;
    float homeX;
    bool homeReady;
    Vector3 basePos;
    Vector3 origScale;

    const int Segments = 12;
    const float GripArmNear = -78f;
    const float GripArmFar = -72f;
    const float ClimbArmNear = -95f;
    const float ClimbArmFar = -88f;
    const float ClimbLegNear = -18f;
    const float ClimbLegFar = -8f;
    const float ClimbGripArmNear = -140f;
    const float ClimbGripArmFar = -134f;
    const float ClimbStepLegNear = -55f;
    const float ClimbStepLegFar = -8f;
    const float PoleHalfWidth = 0.2f;

    void Awake()
    {
        if (walkRig == null) walkRig = GetComponent<WorkerWalkRig>();
        if (portal == null) portal = GetComponent<DoorPortalTransfer>();
        if (gearGate == null) gearGate = GetComponent<WorkerGearGate>();
        if (pole == null)
        {
            var p = GameObject.Find("水泥电杆_0");
            if (p != null) pole = p.transform;
        }
        if (walkRig != null)
        {
            body = walkRig.body;
            head = walkRig.head;
            armNear = walkRig.armNear;
            armFar = walkRig.armFar;
            legNear = walkRig.legNear;
            legFar = walkRig.legFar;
            if (body != null) torsoSr = body.GetComponentInChildren<SpriteRenderer>(true);
        }
        handPoint = FindDeep(transform, "HandPoint");
        footNear = FindDeep(transform, "FootPoint");
        origScale = transform.localScale;
    }

    void Start()
    {
        StartCoroutine(RecordHome());
    }

    IEnumerator RecordHome()
    {
        if (portal != null)
        {
            while (!portal.IsOutdoor || walkRig.Current == WorkerWalkRig.Pose.Walk)
                yield return null;
        }
        homeX = transform.position.x;
        homeReady = true;
        BuildClimbButton();
    }

    /// <summary>冲击试验前提是否满足：requiredEquipName 指定的道具（如安全带）已穿戴。</summary>
    public bool IsPrerequisiteMet()
    {
        if (string.IsNullOrEmpty(requiredEquipName)) return true;
        foreach (var d in FindObjectsByType<DragConfig>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (d.name == requiredEquipName) return d.IsEquipped;
        return false;
    }

    /// <summary>点击底栏围杆带/安全绳道具后调用。safetyRope=true 用白色安全绳。</summary>
    public void Trigger(bool safetyRope)
    {
        if (busy || pole == null || walkRig == null) return;
        StartCoroutine(Sequence(safetyRope));
    }

    /// <summary>脚扣穿齐后由 DragConfig 调用；前提（安全带）满足且空闲时自动开做抱杆冲击。</summary>
    public void NotifyFootBuckleReady()
    {
        pendingFootBuckle = true;
    }

    void Update()
    {
        HandleClimbButtonClick();
        HintIfTouchLockedClasp();
    }

    void LateUpdate()
    {
        // 门控可能晚于本组件 Awake 才挂上，懒解析避免 null 短路绕过穿齐检查
        if (gearGate == null) gearGate = GetComponent<WorkerGearGate>();

        // 先后顺序锁：安全带(前置)未穿时锁住脚扣拖拽；穿上后解锁并放行积压的冲击动画
        bool prereqMet = IsPrerequisiteMet();
        SetFootClaspLock(!prereqMet);

        // 穿上脚扣+安全带即触发脚扣冲击试验；爬杆另由"爬杆"按钮触发
        if (pendingFootBuckle && prereqMet && !busy)
        {
            pendingFootBuckle = false;
            StartCoroutine(SequenceFootBuckle());
        }
        if (strapOn) DrawStrap();
        if (climbRopesOn) DrawClimbRopes();
        if (footHook != null) DrawFootBuckle();
        RefreshClimbButton();
    }

    // ---------- 先后顺序锁 ----------
    void CacheFootClaspDrags()
    {
        if (footClaspDrags != null) return;
        var stock = Object.FindObjectsByType<DragConfig>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(d => d.impactTrigger == "FootBuckle");
        if (stock == null) { footClaspDrags = System.Array.Empty<DragConfig>(); return; }
        var list = new System.Collections.Generic.List<DragConfig> { stock };
        if (stock.equipClones != null)
            foreach (var c in stock.equipClones)
                if (c != null) list.Add(c);
        footClaspDrags = list.ToArray();
    }

    void SetFootClaspLock(bool locked)
    {
        CacheFootClaspDrags();
        if (footClaspLocked == locked) return;
        footClaspLocked = locked;
        foreach (var dc in footClaspDrags)
            if (dc != null && !dc.IsEquipped) dc.dragBlocked = locked;
    }

    void HintIfTouchLockedClasp()
    {
        if (!footClaspLocked || !PointerCompat.PressedThisFrame) return;
        CacheFootClaspDrags();
        var cam = Camera.main;
        if (cam == null) return;
        Vector2 sp = PointerCompat.Screen;
        Vector3 wp = cam.ScreenToWorldPoint(new Vector3(sp.x, sp.y, -cam.transform.position.z));
        foreach (var dc in footClaspDrags)
        {
            if (dc == null || dc.IsEquipped) continue;
            var col = dc.GetComponent<Collider2D>();
            if (col != null && col.OverlapPoint(wp)) { ShowOrderHint(); return; }
        }
    }

    void ShowOrderHint()
    {
        if (footClaspHintShown) return;
        footClaspHintShown = true;
        var cam = Camera.main;
        if (cam == null) return;
        if (orderToast == null) orderToast = SceneToast.Create(cam.transform, 95);
        orderToast.Show("穿戴顺序", "先穿安全带，再穿脚扣", new Color(0.95f, 0.62f, 0.15f), 2.6f);
    }

    /// <summary>脚扣冲击试验：走到杆旁把脚扣钩扣甩到杆上夹紧 → 抬脚踩上脚踏、重心压上去悬起，
    /// 橙色安全带绕身、白色防坠器长绳从杆上挂点垂系到安全带，红围杆带系杆、双手扶围杆绳；
    /// 体重压得钩扣和身体一起明显下沉再回弹 → 松扣落地走回。爬杆不自动播放，由"爬杆"按钮触发。</summary>
    IEnumerator SequenceFootBuckle()
    {
        busy = true;
        InteractionLock.Lock();

        yield return WalkToX(pole.position.x + climbStandOffset);
        basePos = transform.position;
        Vector3 climbPos = basePos + Vector3.up * climbHeight;

        // 钩扣先钩住电杆：从脚边甩到杆上并夹紧，之后人才踩上去
        BuildFootBuckle();
        Vector3 footStart = footNear != null ? footNear.position : basePos;
        // 先按踩扣后的腿部姿态取脚底位置，让脚踏正好托住脚掌
        Vector3 footEnd = footStart;
        if (legNear != null && footNear != null)
        {
            SetZ(legNear, ClimbLegNear);
            footEnd = footNear.position;
            SetZ(legNear, 0f);
        }
        float hookLift = hookRadius * Mathf.Sin(hookClosedGap * 0.5f * Mathf.Deg2Rad);
        Vector3 hookTarget = new Vector3(pole.position.x, footEnd.y + climbHeight + hookLift, PoleFrontZ());
        footPedalEndX = footEnd.x;
        hookDrawCenter = footStart;
        hookDrawGap = hookOpenGap;
        footHookSink = 0f;
        yield return Ease(hookSnapDuration, k =>
        {
            float e = Mathf.SmoothStep(0f, 1f, k);
            hookDrawCenter = Vector3.Lerp(footStart, hookTarget, e);
            hookDrawGap = Mathf.Lerp(hookOpenGap, hookClosedGap, e);
        });
        yield return new WaitForSeconds(0.08f);

        walkRig.enabled = false;
        BuildClimbRopes();
        climbRopesOn = true;

        yield return StepOntoFootBuckle(basePos, climbPos);
        yield return new WaitForSeconds(climbStandHold);

        // 冲击：体重压到钩在杆上的脚扣上，钩扣随之下沉+腿部受压，再回弹
        yield return Ease(0.2f, k =>
        {
            Vector3 p = climbPos; p.y -= climbDipAmount * k * k; transform.position = p;
            footHookSink = climbDipAmount * hookSinkRatio * k * k;
            SetZ(legNear, ClimbLegNear - 8f * k);
            SetZ(legFar, ClimbLegFar - 6f * k);
        });
        yield return Ease(0.7f, k =>
        {
            float back = Mathf.Lerp(climbDipAmount, 0f, k) + Mathf.Sin(k * Mathf.PI * 3f) * 0.03f * (1f - k);
            Vector3 p = climbPos; p.y -= back; transform.position = p;
            footHookSink = back * hookSinkRatio;
            SetZ(legNear, Mathf.Lerp(ClimbLegNear - 8f, ClimbLegNear, k));
            SetZ(legFar, Mathf.Lerp(ClimbLegFar - 6f, ClimbLegFar, k));
        });
        transform.position = climbPos;
        footHookSink = 0f;
        SetZ(legNear, ClimbLegNear); SetZ(legFar, ClimbLegFar);
        yield return new WaitForSeconds(0.35f);

        // 松扣：钩口张开，脚离开脚踏
        yield return Ease(0.2f, k => hookDrawGap = Mathf.Lerp(hookClosedGap, hookOpenGap, k));
        ClearFootBuckle();
        yield return LandFromClimb(climbPos, basePos);
        ClearClimbRopes();
        walkRig.enabled = true;
        yield return WalkHome();

        busy = false;
        InteractionLock.Unlock();
    }

    /// <summary>爬杆是否解锁：所有装备穿齐 + 冲击试验完成 + 当前空闲。供"爬杆"按钮点亮与点击门控。</summary>
    public bool CanClimb => !busy && impactTestDone && (gearGate == null || gearGate.IsGearComplete);

    /// <summary>"爬杆"按钮点击入口：仅在 CanClimb 时播放爬杆动画。</summary>
    public void TriggerClimb()
    {
        if (!CanClimb || pole == null || walkRig == null) return;
        StartCoroutine(SequenceClimb());
    }

    /// <summary>爬杆动画（按钮触发）：走到杆旁踩扣悬起 → 抱杆交替踩扣上升 → 顶停 → 下杆 → 落地走回。</summary>
    IEnumerator SequenceClimb()
    {
        busy = true;
        InteractionLock.Lock();

        yield return WalkToX(pole.position.x + climbStandOffset);
        basePos = transform.position;
        Vector3 climbPos = basePos + Vector3.up * climbHeight;
        walkRig.enabled = false;
        BuildClimbRopes();
        climbRopesOn = true;

        // 先抬一只脚踩上低位脚扣，再把胸口贴近电杆，按视频里的登杆姿势开始交替攀爬。
        yield return StepOntoFootBuckle(basePos, climbPos);
        yield return new WaitForSeconds(climbStandHold);

        climbing = true;
        Vector3 hugPos = new Vector3(pole.position.x + climbHugOffset, climbPos.y, climbPos.z);
        Vector3 topPos = hugPos + Vector3.up * climbRise;
        // 防坠绳锚点固定在杆身上(高挂低用):x 不再读 fallAnchorOffset.x(场景里序列化为 2.5,
        // 会让锚点悬在杆右侧半空,安全绳斜拉到天上);x 微调 0.12 = 侧装挂钩视觉,y 高度保留可调
        fallAnchor = new Vector3(pole.position.x + 0.12f, topPos.y + fallAnchorOffset.y, PoleFrontZ());
        float headBeforeClimb = head != null ? Mathf.DeltaAngle(0f, head.localEulerAngles.z) : 0f;
        yield return Ease(0.4f, k =>
        {
            float e = Mathf.SmoothStep(0f, 1f, k);
            transform.position = Vector3.Lerp(climbPos, hugPos, e);
            SetZ(body, Mathf.Lerp(climbBodyLean, climbLean, e));
            SetZ(head, Mathf.Lerp(headBeforeClimb, -5f, e));
            SetZ(armNear, Mathf.Lerp(ClimbArmNear, ClimbGripArmNear, e));
            SetZ(armFar, Mathf.Lerp(ClimbArmFar, ClimbGripArmFar, e));
            SetZ(legNear, Mathf.Lerp(ClimbLegNear, ClimbStepLegNear, e));
            SetZ(legFar, Mathf.Lerp(ClimbLegFar, ClimbStepLegFar, e));
        });

        int steps = Mathf.Clamp(climbStepCount, 2, 8);
        float stepHeight = climbRise / steps;
        float stepDuration = climbDuration / steps;
        Vector3 stepFrom = hugPos;
        for (int i = 0; i < steps; i++)
        {
            Vector3 stepTo = i == steps - 1 ? topPos : stepFrom + Vector3.up * stepHeight;
            // 手和脚交叉发力：抬近腿时远手上探，下一步换另一侧。
            yield return ClimbOneStep(stepFrom, stepTo, (i % 2) == 0, stepDuration, true);
            stepFrom = stepTo;
        }
        yield return CheckTopSafetyConnection();

        // 下杆按相反节奏交替松手、换脚，回到低位脚扣后再落地。
        for (int i = steps - 1; i >= 0; i--)
        {
            Vector3 stepTo = i == 0 ? hugPos : hugPos + Vector3.up * (i * stepHeight);
            // 倒序重复上杆每一拍的领腿：从最高处先放下刚踩上的那只脚。
            yield return ClimbOneStep(stepFrom, stepTo, (i % 2) == 0, stepDuration * 0.9f, false);
            stepFrom = stepTo;
        }
        climbing = false;
        transform.position = hugPos;

        yield return LandFromClimb(climbPos, basePos);
        ClearClimbRopes();
        walkRig.enabled = true;
        yield return WalkHome();

        busy = false;
        InteractionLock.Unlock();
    }

    /// <summary>一拍登杆：对侧手上探抓握，另一只脚抬起找脚扣；身体始终贴杆前倾。</summary>
    IEnumerator ClimbOneStep(Vector3 from, Vector3 to, bool nearLegLeads, float duration, bool ascending)
    {
        float headStart = head != null ? Mathf.DeltaAngle(0f, head.localEulerAngles.z) : 0f;
        float headLook = ascending ? -8f : 10f;
        float headSettle = ascending ? -2f : 5f;
        float legNearLift = ClimbLegNear - climbStepAmp;
        float legFarLift = ClimbLegFar - climbStepAmp;
        float nearArmTarget = nearLegLeads ? ClimbArmNear : ClimbGripArmNear;
        float farArmTarget = nearLegLeads ? ClimbGripArmFar : ClimbArmFar;
        float nearLegTarget = nearLegLeads ? legNearLift : ClimbLegNear;
        float farLegTarget = nearLegLeads ? ClimbLegFar : legFarLift;
        Vector3 reachPos = ascending
            ? Vector3.Lerp(from, to, 0.34f)
            : Vector3.Lerp(from, to, 0.24f);

        // 先抓稳并抬膝，视频中的每次换步都有短暂收腿和重心前移。
        yield return Ease(duration * 0.38f, k =>
        {
            float e = Mathf.SmoothStep(0f, 1f, k);
            transform.position = Vector3.Lerp(from, reachPos, e);
            SetZ(body, Mathf.Lerp(climbLean, climbLean + 4f, e));
            SetZ(head, Mathf.Lerp(headStart, headLook, e));
            SetZ(armNear, Mathf.Lerp(ClimbArmNear, nearArmTarget, e));
            SetZ(armFar, Mathf.Lerp(ClimbArmFar, farArmTarget, e));
            SetZ(legNear, Mathf.Lerp(ClimbLegNear, nearLegTarget, e));
            SetZ(legFar, Mathf.Lerp(ClimbLegFar, farLegTarget, e));
        });

        // 踩实后身体上移，换到下一只手脚；下杆时同一拍向下落脚。
        yield return Ease(duration * 0.62f, k =>
        {
            float e = Mathf.SmoothStep(0f, 1f, k);
            transform.position = Vector3.Lerp(reachPos, to, e);
            SetZ(body, Mathf.Lerp(climbLean + 4f, climbLean, e));
            SetZ(head, Mathf.Lerp(headLook, headSettle, e));
            SetZ(armNear, Mathf.Lerp(nearArmTarget, ClimbArmNear, e));
            SetZ(armFar, Mathf.Lerp(farArmTarget, ClimbArmFar, e));
            SetZ(legNear, Mathf.Lerp(nearLegTarget, ClimbLegNear, e));
            SetZ(legFar, Mathf.Lerp(farLegTarget, ClimbLegFar, e));
        });
    }

    /// <summary>到达作业高度后，一手保持扶杆，另一手挂接并回拉确认防坠绳，再准备下杆。</summary>
    IEnumerator CheckTopSafetyConnection()
    {
        Vector3 stablePosition = transform.position;
        // 先稳住高位抓点，近手上探到挂点；头部跟随手看向连接位置。
        yield return Ease(0.36f, k =>
        {
            float e = Mathf.SmoothStep(0f, 1f, k);
            SetZ(body, Mathf.Lerp(climbLean, climbLean - 3f, e));
            SetZ(armNear, Mathf.Lerp(ClimbArmNear, ClimbGripArmNear, e));
            SetZ(armFar, Mathf.Lerp(ClimbArmFar, ClimbGripArmFar, e));
            SetZ(head, Mathf.Lerp(-2f, -10f, e));
        });
        yield return new WaitForSeconds(0.25f);

        // 手回到腰间摸查挂点，另一手继续扶杆，视线跟着检查安全绳。
        yield return Ease(0.32f, k =>
        {
            float e = Mathf.SmoothStep(0f, 1f, k);
            SetZ(armNear, Mathf.Lerp(ClimbGripArmNear, -38f, e));
            SetZ(head, Mathf.Lerp(-10f, 12f, e));
        });
        yield return new WaitForSeconds(0.25f);

        // 轻轻向外压一下，让防坠绳受力，确认挂点承重后再回到杆边。
        yield return Ease(0.22f, k =>
        {
            float e = Mathf.SmoothStep(0f, 1f, k);
            transform.position = stablePosition + Vector3.right * (0.1f * e);
            SetZ(body, Mathf.Lerp(climbLean - 3f, climbLean - 8f, e));
            SetZ(armNear, -38f);
            SetZ(armFar, ClimbGripArmFar);
            SetZ(head, Mathf.Lerp(12f, 4f, e));
        });
        yield return new WaitForSeconds(0.18f);

        // 确认后回到杆边重新抓稳，再开始交替下杆。
        yield return Ease(0.32f, k =>
        {
            float e = Mathf.SmoothStep(0f, 1f, k);
            transform.position = Vector3.Lerp(stablePosition + Vector3.right * 0.1f, stablePosition, e);
            SetZ(body, Mathf.Lerp(climbLean - 8f, climbLean, e));
            SetZ(armNear, Mathf.Lerp(-38f, ClimbArmNear, e));
            SetZ(armFar, Mathf.Lerp(ClimbGripArmFar, ClimbArmFar, e));
            SetZ(head, Mathf.Lerp(12f, 0f, e));
        });
    }

    // ---------- 共享段落 ----------
    IEnumerator WalkToX(float targetX)
    {
        SetFacing(false);
        walkRig.SetWalking(true);
        while (Mathf.Abs(transform.position.x - targetX) > 0.01f)
        {
            Vector3 p = transform.position;
            p.x = Mathf.MoveTowards(p.x, targetX, walkSpeed * Time.deltaTime);
            transform.position = p;
            yield return null;
        }
        walkRig.SetWalking(false);
    }

    // 踩扣上杆：脚扣扣在杆上、人踩立悬起，双手扶围杆绳保持平衡（不抱杆）
    IEnumerator RiseToClimb(Vector3 from, Vector3 to)
    {
        yield return Ease(0.5f, k =>
        {
            float e = Mathf.SmoothStep(0f, 1f, k);
            transform.position = Vector3.Lerp(from, to, e);
            SetZ(armNear, Mathf.Lerp(0f, ClimbArmNear, e));
            SetZ(armFar, Mathf.Lerp(0f, ClimbArmFar, e));
            SetZ(legNear, Mathf.Lerp(0f, ClimbLegNear, e));
            SetZ(legFar, Mathf.Lerp(0f, ClimbLegFar, e));
            SetZ(body, climbBodyLean * e);
        });
    }

    // 踩扣上杆（脚扣试验专用）：先把近脚抬到脚踏上，再踩实、把重心压上去
    IEnumerator StepOntoFootBuckle(Vector3 from, Vector3 to)
    {
        float half = stepOnDuration * 0.5f;
        Vector3 mid = Vector3.Lerp(from, to, 0.3f);
        yield return Ease(half, k =>
        {
            float e = Mathf.SmoothStep(0f, 1f, k);
            transform.position = Vector3.Lerp(from, mid, e);
            SetZ(body, climbBodyLean * e);
            SetZ(head, Mathf.Lerp(0f, 12f, e));
            SetZ(armNear, Mathf.Lerp(0f, ClimbArmNear, e));
            SetZ(armFar, Mathf.Lerp(0f, ClimbArmFar, e));
            SetZ(legNear, Mathf.Lerp(0f, ClimbStepLegNear, e));
            SetZ(legFar, Mathf.Lerp(0f, ClimbLegFar, e));
        });
        yield return Ease(half, k =>
        {
            float e = Mathf.SmoothStep(0f, 1f, k);
            transform.position = Vector3.Lerp(mid, to, e);
            SetZ(head, Mathf.Lerp(12f, -3f, e));
            SetZ(legNear, Mathf.Lerp(ClimbStepLegNear, ClimbLegNear, e));
        });
    }

    IEnumerator LandFromClimb(Vector3 from, Vector3 to)
    {
        float headStart = head != null ? Mathf.DeltaAngle(0f, head.localEulerAngles.z) : 0f;
        yield return Ease(0.5f, k =>
        {
            float e = Mathf.SmoothStep(0f, 1f, k);
            transform.position = Vector3.Lerp(from, to, e);
            SetZ(armNear, Mathf.Lerp(ClimbArmNear, 0f, e));
            SetZ(armFar, Mathf.Lerp(ClimbArmFar, 0f, e));
            SetZ(legNear, Mathf.Lerp(ClimbLegNear, 0f, e));
            SetZ(legFar, Mathf.Lerp(ClimbLegFar, 0f, e));
            SetZ(body, Mathf.Lerp(climbBodyLean, 0f, e));
            SetZ(head, Mathf.Lerp(headStart, 0f, e));
        });
        transform.position = to;
        SetZ(body, 0f); SetZ(head, 0f); SetZ(armNear, 0f); SetZ(armFar, 0f); SetZ(legNear, 0f); SetZ(legFar, 0f);
    }

    void ClearClimbRopes()
    {
        climbRopesOn = false;
        if (climbRope != null) { Destroy(climbRope.gameObject); climbRope = null; }
        if (climbHandRope != null) { Destroy(climbHandRope.gameObject); climbHandRope = null; }
        if (climbStrap != null) { Destroy(climbStrap.gameObject); climbStrap = null; }
        if (climbBelt != null) { Destroy(climbBelt.gameObject); climbBelt = null; }
        ClearFootBuckle();
    }

    void ClearFootBuckle()
    {
        if (footHook != null) { Destroy(footHook.gameObject); footHook = null; }
        if (footPedal != null) { Destroy(footPedal.gameObject); footPedal = null; }
    }

    IEnumerator WalkHome()
    {
        if (!homeReady) yield break;
        SetFacing(true);
        walkRig.SetWalking(true);
        while (Mathf.Abs(transform.position.x - homeX) > 0.01f)
        {
            Vector3 p = transform.position;
            p.x = Mathf.MoveTowards(p.x, homeX, walkSpeed * Time.deltaTime);
            transform.position = p;
            yield return null;
        }
        walkRig.SetWalking(false);
        SetFacing(false);
    }

    // ---------- 爬杆按钮 ----------
    void BuildClimbButton()
    {
        var cam = Camera.main;
        if (cam == null || climbBtnGo != null) return;
        var existing = cam.transform.Find("ClimbButton");
        if (existing != null) Destroy(existing.gameObject);
        climbBtnGo = new GameObject("ClimbButton");
        climbBtnGo.transform.SetParent(cam.transform, false);
        float o = cam.orthographicSize;
        float halfW = o * cam.aspect;
        climbBtnGo.transform.localPosition = new Vector3(halfW - 2.25f, o - 0.75f, 10f);
        climbBtnBaseScale = Vector3.one * 1.3f;
        climbBtnGo.transform.localScale = climbBtnBaseScale;

        climbBtnSr = climbBtnGo.AddComponent<SpriteRenderer>();
        climbBtnSr.sprite = MakeButtonSprite();
        var shader = Shader.Find("Sprites/Default");
        if (shader != null) climbBtnSr.material = new Material(shader);
        climbBtnSr.sortingOrder = 80;

        climbBtnLabel = MakeButtonText(climbBtnGo.transform, "爬杆", 0.04f, 81);
        climbBtnHint = MakeButtonText(climbBtnGo.transform, "穿齐装备并完成冲击试验后点亮", 0.022f, 81);
        climbBtnHint.anchor = TextAnchor.MiddleCenter;
        climbBtnHint.alignment = TextAlignment.Center;
        climbBtnHint.transform.localPosition = new Vector3(0f, -0.55f, 0f);
        ApplyClimbButtonState(false);
    }

    TextMesh MakeButtonText(Transform parent, string text, float charSize, int order)
    {
        var go = new GameObject("Text");
        go.transform.SetParent(parent, false);
        var tm = go.AddComponent<TextMesh>();
        Font font = null;
        try { font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { }
        if (font == null) { try { font = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch { } }
        if (font != null) { tm.font = font; go.GetComponent<MeshRenderer>().sharedMaterial = font.material; }
        tm.text = text;
        tm.fontSize = 64;
        tm.characterSize = charSize;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.fontStyle = FontStyle.Bold;
        tm.color = Color.white;
        go.GetComponent<MeshRenderer>().sortingOrder = order;
        return tm;
    }

    Sprite MakeButtonSprite()
    {
        const int w = 128, h = 48;
        const float r = 12f;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float cx = Mathf.Clamp(x, r, w - 1 - r);
                float cy = Mathf.Clamp(y, r, h - 1 - r);
                float dx = x - cx, dy = y - cy;
                px[y * w + x] = dx * dx + dy * dy <= r * r ? Color.white : Color.clear;
            }
        tex.SetPixels(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
    }

    void ApplyClimbButtonState(bool ready)
    {
        climbBtnReady = ready;
        if (climbBtnSr != null) climbBtnSr.color = ready ? ClimbBtnReadyColor : ClimbBtnLockedColor;
        if (climbBtnLabel != null) climbBtnLabel.color = ready ? Color.white : new Color(0.80f, 0.82f, 0.85f, 0.9f);
        if (climbBtnHint != null)
        {
            climbBtnHint.gameObject.SetActive(!ready);
            climbBtnHint.color = ClimbHintColor;
        }
    }

    void RefreshClimbButton()
    {
        if (climbBtnGo == null) return;
        bool ready = CanClimb;
        if (ready != climbBtnReady) ApplyClimbButtonState(ready);
        climbBtnGo.transform.localScale = ready
            ? climbBtnBaseScale * (1f + 0.03f * Mathf.Sin(Time.time * 3f))
            : climbBtnBaseScale;
        if (climbBtnHintFlash > 0f)
        {
            climbBtnHintFlash -= Time.deltaTime;
            if (climbBtnHint != null)
                climbBtnHint.color = Color.Lerp(new Color(1f, 0.45f, 0.40f), ClimbHintColor,
                    1f - Mathf.Clamp01(climbBtnHintFlash / 0.6f));
        }
    }

    void HandleClimbButtonClick()
    {
        if (climbBtnGo == null || climbBtnSr == null) return;
        if (InteractionLock.Locked || TapCollectItem.AnyRunning) return;
        if (!PointerCompat.PressedThisFrame) return;
        var cam = Camera.main;
        if (cam == null) return;
        Vector2 sp = PointerCompat.Screen;
        Vector3 wp = cam.ScreenToWorldPoint(new Vector3(sp.x, sp.y,
            cam.WorldToScreenPoint(climbBtnGo.transform.position).z));
        Bounds b = climbBtnSr.bounds;
        if (wp.x < b.min.x || wp.x > b.max.x || wp.y < b.min.y || wp.y > b.max.y) return;
        if (CanClimb) TriggerClimb();
        else climbBtnHintFlash = 0.6f;
    }

    IEnumerator Sequence(bool safetyRope)
    {
        busy = true;
        InteractionLock.Lock(); // 试验期间禁用底栏点击

        // 走到电杆旁（面朝杆=原朝向）
        SetFacing(false);
        float targetX = pole.position.x + standOffset;
        walkRig.SetWalking(true);
        while (Mathf.Abs(transform.position.x - targetX) > 0.01f)
        {
            Vector3 p = transform.position;
            p.x = Mathf.MoveTowards(p.x, targetX, walkSpeed * Time.deltaTime);
            transform.position = p;
            yield return null;
        }
        walkRig.SetWalking(false);
        basePos = transform.position;

        // 安全绳：转过身背对电杆、绳系腰背、前倾受力；围杆带：面朝杆握带后仰
        if (safetyRope) SetFacing(true);
        waistAnchor = safetyRope;
        float leanSign = safetyRope ? 1f : -1f;
        float gripN = safetyRope ? 0f : GripArmNear;
        float gripF = safetyRope ? 0f : GripArmFar;
        float armExtra = safetyRope ? 0f : -6f;

        // 系带、握带
        BuildStrap(safetyRope ? safetyRopeColor : wrapStrapColor);
        strapOn = true;
        sag = idleSag;
        walkRig.enabled = false;
        yield return Ease(0.4f, k =>
        {
            SetZ(armNear, Mathf.Lerp(0f, gripN, k));
            SetZ(armFar, Mathf.Lerp(0f, gripF, k));
        });

        // 拉直 → 下沉 → 回弹 → 恢复
        yield return Ease(leanDuration, k =>
        {
            float e = Mathf.SmoothStep(0f, 1f, k);
            SetZ(body, leanSign * leanAngle * e);
            SetZ(armNear, Mathf.Lerp(gripN, gripN + armExtra, e));
            SetZ(armFar, Mathf.Lerp(gripF, gripF + armExtra, e));
            sag = Mathf.Lerp(idleSag, 0f, e);
        });
        yield return Ease(0.16f, k =>
        {
            Vector3 p = basePos; p.y -= dipAmount * k * k; transform.position = p;
        });
        yield return Ease(0.7f, k =>
        {
            float back = Mathf.Lerp(dipAmount, 0f, k) + Mathf.Sin(k * Mathf.PI * 3f) * 0.02f * (1f - k);
            Vector3 p = basePos; p.y -= back; transform.position = p;
        });
        transform.position = basePos;
        yield return new WaitForSeconds(0.35f);
        yield return Ease(0.45f, k =>
        {
            float e = Mathf.SmoothStep(0f, 1f, k);
            SetZ(body, Mathf.Lerp(leanSign * leanAngle, 0f, e));
            SetZ(armNear, Mathf.Lerp(gripN + armExtra, gripN, e));
            SetZ(armFar, Mathf.Lerp(gripF + armExtra, gripF, e));
            sag = Mathf.Lerp(0f, idleSag, e);
        });

        // 松带、复位，转身走回右侧落点
        strapOn = false;
        waistAnchor = false;
        if (strap != null) { Destroy(strap.gameObject); strap = null; }
        SetZ(body, 0f); SetZ(armNear, 0f); SetZ(armFar, 0f);
        walkRig.enabled = true;

        if (homeReady)
        {
            SetFacing(true); // 转身面朝右往回走
            walkRig.SetWalking(true);
            while (Mathf.Abs(transform.position.x - homeX) > 0.01f)
            {
                Vector3 p = transform.position;
                p.x = Mathf.MoveTowards(p.x, homeX, walkSpeed * Time.deltaTime);
                transform.position = p;
                yield return null;
            }
            walkRig.SetWalking(false);
            SetFacing(false); // 转回原朝向
        }

        // 冲击试验完成：登记安全前提；若脚扣已穿齐且装备穿齐，补触发上杆/爬杆
        impactTestDone = true;
        if (gearGate == null || gearGate.IsGearComplete)
        {
            foreach (var d in FindObjectsByType<DragConfig>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (d.name.StartsWith("脚扣_登杆") && d.IsEquipped) { NotifyFootBuckleReady(); break; }
        }

        busy = false;
        InteractionLock.Unlock();
    }

    /// <summary>2D 水平翻转朝向：faceRight=true 面朝右（镜像），false 恢复原朝向（面朝左）。</summary>
    void SetFacing(bool faceRight)
    {
        Vector3 s = origScale;
        s.x = faceRight ? -Mathf.Abs(origScale.x) : Mathf.Abs(origScale.x);
        transform.localScale = s;
    }

    /// <summary>上杆绳带：橙色安全带绕身一圈；白色长绳为防坠器（杆上挂点垂系到安全带/斜拉锚点）；红围杆带系杆、围杆绳供手扶。</summary>
    void BuildClimbRopes()
    {
        climbRope = MakeRope("防坠器_长绳", safetyRopeColor, 4, strapWidth * 0.9f);
        climbBelt = MakeRope("安全带_绕身", safetyBeltColor, 8, strapWidth * 0.9f);
        climbBelt.loop = true;
        climbHandRope = MakeRope("围杆绳_手扶", safetyRopeColor, 3, strapWidth * 0.9f);
        climbStrap = MakeRope("围杆带_系杆", wrapStrapColor, 2, strapWidth);
    }

    /// <summary>脚扣钩扣：开口的弧形钩（环抱电杆）+ 承托脚掌的脚踏横杆，颜色/粗细可调。</summary>
    void BuildFootBuckle()
    {
        footHook = MakeRope("脚扣_钩扣", footBuckleColor, 18, hookThickness);
        footPedal = MakeRope("脚扣_脚踏", footBuckleColor, 2, hookThickness * 1.4f);
    }

    /// <summary>按当前钩扣中心/开口角度/下沉量绘制钩扣与脚踏；开口朝工人一侧（右侧），钩住后夹紧。</summary>
    void DrawFootBuckle()
    {
        if (footHook == null) return;
        float z = PoleFrontZ();
        Vector3 c = new Vector3(hookDrawCenter.x, hookDrawCenter.y - footHookSink, z);
        float half = hookDrawGap * 0.5f * Mathf.Deg2Rad;
        int n = footHook.positionCount;
        for (int i = 0; i < n; i++)
        {
            float a = Mathf.Lerp(half, Mathf.PI * 2f - half, i / (float)(n - 1));
            footHook.SetPosition(i, c + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * hookRadius);
        }
        if (footPedal != null)
        {
            Vector3 lower = c + new Vector3(Mathf.Cos(-half), Mathf.Sin(-half), 0f) * hookRadius;
            float endX = Mathf.Max(lower.x + pedalLength, footPedalEndX);
            footPedal.SetPosition(0, lower);
            footPedal.SetPosition(1, new Vector3(endX, lower.y, lower.z));
        }
    }

    LineRenderer MakeRope(string ropeName, Color color, int points, float width)
    {
        var go = new GameObject(ropeName);
        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.positionCount = points;
        lr.startWidth = width;
        lr.endWidth = width;
        lr.numCapVertices = 4;
        lr.numCornerVertices = 4;
        lr.startColor = color;
        lr.endColor = color;
        lr.sortingOrder = 30;
        var shader = Shader.Find("Sprites/Default");
        if (shader != null) lr.material = new Material(shader);
        return lr;
    }

    void DrawClimbRopes()
    {
        if (climbRope == null) return;
        // 以躯干精灵的视觉范围定腰线与手扶线，避免枢轴坐标偏差
        float waistY, waistX, handY;
        if (torsoSr != null && torsoSr.sprite != null)
        {
            Bounds b = torsoSr.bounds;
            waistY = b.min.y + b.size.y * 0.25f;
            handY = b.center.y + b.size.y * 0.30f;
            waistX = b.center.x;
        }
        else
        {
            waistY = transform.position.y;
            handY = transform.position.y + 0.45f;
            waistX = transform.position.x;
        }
        float z = PoleFrontZ();
        DrawBeltLoop(waistX, waistY, z);
        if (climbing)
        {
            // 爬杆：双手握围杆带（红横带置于握杆手高度），白防坠器长绳斜拉至锚点
            if (climbHandRope != null) climbHandRope.enabled = false;
            if (climbStrap != null)
            {
                climbStrap.enabled = true;
                float gripY = (torsoSr != null && torsoSr.sprite != null)
                    ? torsoSr.bounds.max.y + 0.25f
                    : transform.position.y + 0.9f;
                climbStrap.SetPosition(0, new Vector3(pole.position.x - PoleHalfWidth - 0.02f, gripY, z - 0.09f));
                climbStrap.SetPosition(1, new Vector3(pole.position.x + PoleHalfWidth + 0.02f, gripY, z - 0.09f));
            }
            Vector3 a = new Vector3(waistX + 0.15f, waistY + 0.06f, z - 0.12f);
            Vector3 mid = (a + fallAnchor) * 0.5f + Vector3.down * 0.15f;
            for (int i = 0; i < 4; i++)
            {
                float t = i / 3f;
                float it = 1f - t;
                climbRope.SetPosition(i, it * it * a + 2f * it * t * mid + t * t * fallAnchor);
            }
            return;
        }
        if (climbStrap != null) climbStrap.enabled = true;
        if (climbHandRope != null) climbHandRope.enabled = true;
        // 白长绳=防坠器：从杆上高处挂点垂下（中段松弛），钩系到绕身安全带靠杆一侧，不缠腰
        float beltRx = BeltRadiusX();
        Vector3 anchor = new Vector3(pole.position.x + PoleHalfWidth * 0.6f, waistY + 1.35f, z - 0.1f);
        Vector3 hook = new Vector3(waistX - beltRx, waistY + 0.02f, z - 0.12f);
        Vector3 ropeMid = (anchor + hook) * 0.5f + Vector3.down * 0.15f;
        for (int i = 0; i < 4; i++)
        {
            float t = i / 3f;
            float it = 1f - t;
            climbRope.SetPosition(i, it * it * anchor + 2f * it * t * ropeMid + t * t * hook);
        }
        // 红围杆带：绕杆一圈的可见横带
        if (climbStrap != null)
        {
            climbStrap.SetPosition(0, new Vector3(pole.position.x - PoleHalfWidth - 0.02f, waistY + 0.16f, z - 0.09f));
            climbStrap.SetPosition(1, new Vector3(pole.position.x + PoleHalfWidth + 0.02f, waistY + 0.16f, z - 0.09f));
        }
        // 围杆绳：手扶高度绕杆一圈并前伸到双手握处
        if (climbHandRope != null)
        {
            float handFrontX = pole.position.x + 0.5f;
            climbHandRope.SetPosition(0, new Vector3(pole.position.x - PoleHalfWidth - 0.04f, handY, z - 0.09f));
            climbHandRope.SetPosition(1, new Vector3(pole.position.x + PoleHalfWidth + 0.04f, handY, z - 0.09f));
            climbHandRope.SetPosition(2, new Vector3(handFrontX, handY - 0.02f, z - 0.11f));
        }
    }

    float BeltRadiusX()
    {
        return torsoSr != null && torsoSr.sprite != null ? torsoSr.bounds.size.x * 0.49f : 0.24f;
    }

    /// <summary>橙色安全带：贴身绕腰一圈的闭合环带（区别于防坠器长绳）。</summary>
    void DrawBeltLoop(float waistX, float waistY, float z)
    {
        if (climbBelt == null) return;
        float rx = BeltRadiusX();
        const float ry = 0.14f;
        for (int i = 0; i < 8; i++)
        {
            float ang = i / 8f * Mathf.PI * 2f;
            climbBelt.SetPosition(i, new Vector3(
                waistX + Mathf.Cos(ang) * rx, waistY + Mathf.Sin(ang) * ry, z - 0.13f));
        }
    }

    void BuildStrap(Color color)
    {
        var go = new GameObject("围杆带");
        strap = go.AddComponent<LineRenderer>();
        strap.useWorldSpace = true;
        strap.positionCount = Segments + 1;
        strap.startWidth = strapWidth;
        strap.endWidth = strapWidth;
        strap.numCapVertices = 4;
        strap.numCornerVertices = 4;
        strap.startColor = color;
        strap.endColor = color;
        strap.sortingOrder = 30;
        var shader = Shader.Find("Sprites/Default");
        if (shader != null) strap.material = new Material(shader);
    }

    void DrawStrap()
    {
        if (strap == null) return;
        float waistY = body != null ? body.position.y : transform.position.y;
        Vector3 a = new Vector3(pole.position.x - 0.15f, waistY + anchorYOffset, PoleFrontZ());
        Vector3 b = waistAnchor && body != null
            ? body.position + Vector3.left * 0.12f // 安全绳系在腰背（背对杆一侧）
            : (handPoint != null ? handPoint.position : transform.position);
        b.z = a.z;
        Vector3 mid = (a + b) * 0.5f + Vector3.down * sag;
        for (int i = 0; i <= Segments; i++)
        {
            float t = (float)i / Segments;
            float it = 1f - t;
            strap.SetPosition(i, it * it * a + 2f * it * t * mid + t * t * b);
        }
    }

    // Keep the body behind the pole while drawing the ropes and contact hand in front.
    float PoleFrontZ() => pole != null ? pole.position.z - 0.15f : transform.position.z - 0.1f;

    static IEnumerator Ease(float dur, System.Action<float> tick)
    {
        float t = 0f;
        while (t < dur)
        {
            t += Time.deltaTime;
            tick(Mathf.Clamp01(t / dur));
            yield return null;
        }
        tick(1f);
    }

    static void SetZ(Transform tr, float deg)
    {
        if (tr != null) tr.localRotation = Quaternion.Euler(0f, 0f, deg);
    }

    static Transform FindDeep(Transform root, string name)
    {
        for (int i = 0; i < root.childCount; i++)
        {
            var c = root.GetChild(i);
            if (c.name == name) return c;
            var r = FindDeep(c, name);
            if (r != null) return r;
        }
        return null;
    }
}
