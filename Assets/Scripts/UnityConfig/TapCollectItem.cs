using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// "点一下收集"道具（区别于 DragConfig 的拖拽穿戴），两步交互：
/// ① 点槽位里的道具 → 脱离底栏飞到屏幕中央放大，背景压暗；
/// ② 再点中央的道具 → 确认"已拿"（计入出发门槛）并直接消失；点空白处 → 飞回槽位取消。
/// 确认后只关闭渲染、组件保留，门槛仍能计数；底栏隐藏时才真正销毁。
/// 用于脚扣这类"第一场景只需带走、第二场景才穿戴"的道具。由 TaskbarBuilder 按定义生成。
/// </summary>
[DisallowMultipleComponent]
public class TapCollectItem : MonoBehaviour
{
    [Tooltip("是否计入出发门槛（与定义一致，由 TaskbarBuilder 连接）")]
    public bool countsTowardGate = true;
    [Tooltip("确认后中央短暂浮现的提示文字")]
    public string collectedLabel = "已拿";
    [Tooltip("提示文字颜色")]
    public Color collectedTint = new Color(0.55f, 1f, 0.6f, 1f);
    [Tooltip("待收集时的呼吸幅度（邀请点击），0=不呼吸")]
    [Range(0f, 0.3f)] public float idlePulse = 0.06f;
    [Tooltip("中央放大后占屏幕高度的比例")]
    [Range(0.2f, 0.9f)] public float inspectScreenHeight = 0.4f;
    [Tooltip("飞入/飞回时长（秒）")]
    public float flyDuration = 0.22f;
    [Tooltip("检视时背景压暗颜色")]
    public Color dimColor = new Color(0f, 0f, 0f, 0.55f);
    [Tooltip("确认后触发的冲击试验：空=不触发；WrapStrap=围杆带；SafetyRope=安全绳")]
    public string impactTrigger = "";

    private enum State { InSlot, FlyingToCenter, Inspecting, FlyingBack, Collected }
    private State state = State.InSlot;

    // 有道具正在飞入/检视/飞回时，其他道具不响应新的点击/拖拽（避免两个道具同时放大）
    private static int running;
    public static bool AnyRunning => running > 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRunning() { running = 0; }

    /// <summary>是否已确认拿走</summary>
    public bool IsCollected => state == State.Collected;
    /// <summary>是否还等着被点（底栏据此保持出现）</summary>
    public bool IsPending => !IsCollected && isActiveAndEnabled;

    private Camera cam;
    private Collider2D col;
    private SpriteRenderer sr;
    private Vector3 baseScale;

    // 槽位原始状态（取消/确认后恢复）
    private Transform origParent;
    private Vector3 origLocalPos, origLocalScale, slotWorldPos, slotWorldScale;
    private Quaternion origLocalRot;
    private int origOrder;
    private SpriteMaskInteraction origMask;

    // 飞行插值
    private float flyT;
    private Vector3 flyFromPos, flyToPos, flyFromScale, flyToScale;

    private GameObject dimGo;
    private GameObject toastGo;
    private TextMesh toastText;
    private float toastTimer;
    private Color toastTint;
    private const float ToastLife = 0.7f;

    private const int DimOrder = 90;
    private const int CenterOrder = 100;

    private void Awake()
    {
        cam = Camera.main;
        sr = GetComponent<SpriteRenderer>();
        col = GetComponent<Collider2D>();
        if (col == null)
        {
            var box = gameObject.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            if (sr != null && sr.sprite != null) { box.size = sr.sprite.bounds.size; box.offset = sr.sprite.bounds.center; }
            col = box;
        }
        baseScale = transform.localScale;
    }

    private void Update()
    {
        if (toastTimer > 0f) UpdateToast();

        switch (state)
        {
            case State.InSlot: UpdateInSlot(); break;
            case State.FlyingToCenter: UpdateFly(true); break;
            case State.Inspecting: UpdateInspecting(); break;
            case State.FlyingBack: UpdateFly(false); break;
        }
    }

    // ---------- ① 槽位待收集 ----------

    private void UpdateInSlot()
    {
        if (idlePulse > 0f)
            transform.localScale = baseScale * (1f + idlePulse * Mathf.Sin(Time.time * 3f));

        if (InteractionLock.Locked || AnyRunning || GloveAirtightnessTest.AnyInspecting ||
            TaskbarCatalog.IsPointerOverScrollbar(PointerCompat.Screen)) return; // 工人序列、道具动画或滚动条区域内：不响应点击
        if (cam == null) cam = Camera.main;
        if (cam == null) return;

        if (PointerCompat.PressedThisFrame &&
            IsPointerOnThis(ScreenToWorld(PointerCompat.Screen)))
            BeginInspect();
    }

    private void BeginInspect()
    {
        running++;
        transform.localScale = baseScale;
        origParent = transform.parent;
        origLocalPos = transform.localPosition;
        origLocalScale = transform.localScale;
        origLocalRot = transform.localRotation;
        slotWorldPos = transform.position;
        slotWorldScale = transform.lossyScale;
        origOrder = sr != null ? sr.sortingOrder : 0;
        origMask = sr != null ? sr.maskInteraction : SpriteMaskInteraction.None;

        // 脱离底栏遮罩，挂到相机下（相机静止，世界中心即屏幕中心）
        transform.SetParent(cam.transform, true);
        if (sr != null) { sr.maskInteraction = SpriteMaskInteraction.None; sr.sortingOrder = CenterOrder; }

        flyFromPos = transform.position;
        flyFromScale = transform.localScale;
        flyToPos = new Vector3(cam.transform.position.x, cam.transform.position.y, flyFromPos.z);
        float targetH = inspectScreenHeight * 2f * cam.orthographicSize;
        float nativeH = sr != null && sr.sprite != null ? sr.sprite.bounds.size.y : 1f;
        float s = targetH / Mathf.Max(1e-4f, nativeH);
        flyToScale = new Vector3(s, s, 1f);

        EnsureDim();
        SetDim(true);
        flyT = 0f;
        state = State.FlyingToCenter;
    }

    // ---------- 飞行插值 ----------

    private void UpdateFly(bool toCenter)
    {
        flyT += Time.deltaTime / Mathf.Max(0.01f, flyDuration);
        float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(flyT));
        transform.position = Vector3.Lerp(flyFromPos, flyToPos, k);
        transform.localScale = Vector3.Lerp(flyFromScale, flyToScale, k);
        if (flyT >= 1f)
        {
            transform.position = flyToPos;
            transform.localScale = flyToScale;
            if (toCenter) state = State.Inspecting;
            else { RestoreToSlot(); state = State.InSlot; }
        }
    }

    // ---------- ② 中央检视 ----------

    private void UpdateInspecting()
    {
        if (InteractionLock.Locked || GloveAirtightnessTest.AnyInspecting ||
            TaskbarCatalog.IsPointerOverScrollbar(PointerCompat.Screen)) return; // 工人序列、手套气密性试验或滚动条区域内：不响应点击
        if (cam == null) cam = Camera.main;
        if (cam == null) return;

        if (PointerCompat.PressedThisFrame)
        {
            if (IsPointerOnThis(ScreenToWorld(PointerCompat.Screen))) Confirm();
            else CancelInspect();
        }
    }

    /// <summary>确认拿走：计入门槛、直接消失（组件保留供门槛计数）。</summary>
    private void Confirm()
    {
        WrapStrapImpactTest test = null;
        if (!string.IsNullOrEmpty(impactTrigger)) test = FindAnyObjectByType<WrapStrapImpactTest>();
        // 前提条件（如先穿安全带）：不满足则提示并飞回槽位，不算已拿
        if (test != null && !test.IsPrerequisiteMet())
        {
            SpawnToast("先穿上安全带", new Color(1f, 0.5f, 0.45f, 1f));
            CancelInspect();
            return;
        }
        state = State.Collected;
        RestoreToSlot();
        if (sr != null) sr.enabled = false;
        if (col != null) col.enabled = false;
        // 立即登记门槛：本物体可能在同帧被 TaskbarAutoHide 销毁，晚一帧扫描就数不到了
        if (countsTowardGate)
        {
            var gate = FindAnyObjectByType<WorkerGearGate>();
            if (gate != null) gate.RegisterPrepared(this);
        }
        // 触发冲击试验（围杆带/安全绳）：工人走到杆旁试验后走回右侧
        if (test != null) test.Trigger(impactTrigger == "SafetyRope");
        SpawnToast();
    }

    /// <summary>点空白处取消：飞回槽位。</summary>
    private void CancelInspect()
    {
        flyFromPos = transform.position;
        flyFromScale = transform.localScale;
        flyToPos = slotWorldPos;
        flyToScale = slotWorldScale;
        flyT = 0f;
        state = State.FlyingBack;
    }

    private void RestoreToSlot()
    {
        running = Mathf.Max(0, running - 1);
        SetDim(false);
        if (origParent != null) transform.SetParent(origParent, false);
        transform.localPosition = origLocalPos;
        transform.localScale = origLocalScale;
        transform.localRotation = origLocalRot;
        if (sr != null) { sr.sortingOrder = origOrder; sr.maskInteraction = origMask; }
        baseScale = origLocalScale;
    }

    // ---------- 命中 / 坐标 ----------

    private bool IsPointerOnThis(Vector3 world)
    {
        if (col != null && col.enabled)
            foreach (var hit in Physics2D.OverlapPointAll(world)) if (hit == col) return true;
        if (sr != null && sr.enabled)
        {
            Bounds b = sr.bounds;
            if (world.x >= b.min.x && world.x <= b.max.x && world.y >= b.min.y && world.y <= b.max.y) return true;
        }
        return false;
    }

    private Vector3 ScreenToWorld(Vector2 screen)
    {
        Vector3 p = screen;
        p.z = cam.WorldToScreenPoint(transform.position).z;
        return cam.ScreenToWorldPoint(p);
    }

    // ---------- 背景压暗 ----------

    private void EnsureDim()
    {
        if (dimGo != null) return;
        dimGo = new GameObject(name + "_Dim");
        dimGo.transform.SetParent(cam.transform, false);
        var dimSr = dimGo.AddComponent<SpriteRenderer>();
        var cat = Object.FindAnyObjectByType<TaskbarCatalog>();
        Sprite sq = cat != null ? cat.slotSprite : null;
        if (sq == null) sq = sr != null ? sr.sprite : null;
        dimSr.sprite = sq;
        dimSr.color = dimColor;
        dimSr.sortingOrder = DimOrder;
        float h = 2f * cam.orthographicSize;
        float w = h * cam.aspect;
        Vector3 native = sq != null ? sq.bounds.size : Vector3.one;
        dimGo.transform.localScale = new Vector3(w / Mathf.Max(1e-4f, native.x), h / Mathf.Max(1e-4f, native.y), 1f);
        dimGo.transform.localPosition = new Vector3(0f, 0f, 10f);
        dimGo.SetActive(false);
    }

    private void SetDim(bool on) { if (dimGo != null) dimGo.SetActive(on); }

    // ---------- 中央"已拿"短暂反馈 ----------

    private void SpawnToast(string label = null, Color? tint = null)
    {
        string text = string.IsNullOrEmpty(label) ? collectedLabel : label;
        if (string.IsNullOrEmpty(text)) return;
        toastTint = tint ?? collectedTint;
        if (toastGo == null)
        {
            toastGo = new GameObject(name + "_Toast");
            toastGo.transform.SetParent(cam.transform, false);
            toastText = toastGo.AddComponent<TextMesh>();
            var mr = toastGo.GetComponent<MeshRenderer>();
            Font font = null;
            try { font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { }
            if (font == null) { try { font = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch { } }
            if (font == null) { try { font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "Arial" }, 48); } catch { } }
            if (font != null) { toastText.font = font; mr.sharedMaterial = font.material; }
            toastText.fontSize = 64;
            toastText.characterSize = 0.1f;
            toastText.anchor = TextAnchor.MiddleCenter;
            toastText.alignment = TextAlignment.Center;
            toastText.fontStyle = FontStyle.Bold;
            mr.sortingOrder = CenterOrder + 1;
        }
        toastText.text = text;
        toastGo.transform.localPosition = new Vector3(0f, 0f, 10f);
        toastGo.transform.localScale = Vector3.one * 2f;
        toastText.color = toastTint;
        toastGo.SetActive(true);
        toastTimer = ToastLife;
    }

    private void UpdateToast()
    {
        toastTimer -= Time.deltaTime;
        if (toastGo == null) { toastTimer = 0f; return; }
        float a = Mathf.Clamp01(toastTimer / ToastLife);
        if (toastText != null) { var c = toastTint; c.a = a; toastText.color = c; }
        toastGo.transform.localPosition = new Vector3(0f, (1f - a) * 0.6f, 10f);
        if (toastTimer <= 0f) { toastGo.SetActive(false); toastTimer = 0f; }
    }

    /// <summary>底栏隐藏时清理已拿道具（与 DragConfig 库存遗留一致）。</summary>
    public void DestroyDepletedLeftovers()
    {
        if (!IsCollected) return;
        if (dimGo != null) Destroy(dimGo);
        if (toastGo != null) Destroy(toastGo);
        Destroy(gameObject);
    }
}
