using UnityEngine;

/// <summary>
/// 绝缘手套的气密性试验（挂在底栏的手套本体上）：
/// ① 未试验时点击手套 → 脱离底栏飞到屏幕中央放大，背景压暗；
/// ② 按住放大的手套充气一段时间，观察是否漏气；
/// ③ 充满后判定“无漏气 · 气密性良好”，自动缩回槽位，随后松开拖拽门控，
///    才能按原流程拖到工人手上穿戴。
/// 试验完成前 DragConfig.dragBlocked 一直为 true，防止跳过检查直接穿戴。
/// </summary>
[DisallowMultipleComponent]
public class GloveAirtightnessTest : MonoBehaviour
{
    [Header("试验参数")]
    [Tooltip("按住手套充气的时长（秒）")]
    public float holdSeconds = 2f;
    [Tooltip("放大后占屏幕高度的比例")]
    [Range(0.25f, 0.8f)] public float inspectScreenHeight = 0.52f;
    [Tooltip("飞入/飞回时长（秒）")]
    public float flyDuration = 0.22f;
    [Tooltip("合格后自动缩回的延时（秒）")]
    public float autoReturnDelay = 1.6f;
    [Tooltip("充气时的最大膨胀比例")]
    [Range(0f, 0.35f)] public float inflateAmount = 0.12f;
    [Tooltip("检视时背景压暗颜色")]
    public Color dimColor = new Color(0f, 0f, 0f, 0.55f);

    /// <summary>是否已完成气密性试验</summary>
    public bool Inspected => inspected;

    /// <summary>戴上一只手套后调用:重置检查状态,要求重新做一次气密性试验(共两次,每只手套一次)。</summary>
    public void RequireFreshInspection()
    {
        if (state != State.InSlot) return; // 检查进行中不打断
        inspected = false;
        completedAt = -1f;
        if (drag != null) drag.dragBlocked = true; // 重新锁住,直到再次检查合格
    }

    /// <summary>有手套正在放大检视/试验时，其他道具不响应点击与拖拽</summary>
    public static bool AnyInspecting => anyInspecting;

    private enum State { InSlot, FlyingToCenter, Inspecting, FlyingBack }
    private State state = State.InSlot;

    private static bool anyInspecting;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic() { anyInspecting = false; }

    private bool inspected;
    private bool holding;
    private float holdT;
    private float completedAt = -1f;

    private Camera cam;
    private Collider2D col;
    private SpriteRenderer sr;
    private DragConfig drag;

    // 原位快照
    private Transform homeParent;
    private Vector3 homeLocalPos, homeLocalScale;
    private Quaternion homeLocalRot;
    private int homeOrder;
    private SpriteMaskInteraction homeMask;

    // 飞行插值
    private float flyT;
    private Vector3 flyFromPos, flyToPos, flyFromScale, flyToScale;
    private Vector3 baseInspectScale, inflatedScale;

    // 压暗与提示
    private GameObject dimGo;
    private TextMesh titleText, detailText, percentText;
    private SpriteRenderer barPanel, barBg, barFill;
    private float uiOrthoSize;
    private float barWidth;
    private float barLeft;
    private float barY;

    private const int DimOrder = 90;
    private const int InspectOrder = 100;
    private const int UiOrder = 101;

    private static Sprite whiteSprite;

    private void Awake()
    {
        cam = Camera.main;
        sr = GetComponent<SpriteRenderer>();
        drag = GetComponent<DragConfig>();
        col = GetComponent<Collider2D>();
        // 试验合格前禁止拖拽穿戴
        if (drag != null) drag.dragBlocked = true;
        SnapshotHome();
        BuildUi();
    }

    private void OnDestroy()
    {
        if (dimGo != null) Destroy(dimGo);
        if (titleText != null) Destroy(titleText.gameObject);
        if (detailText != null) Destroy(detailText.gameObject);
        if (percentText != null) Destroy(percentText.gameObject);
        if (barPanel != null) Destroy(barPanel.gameObject);
        if (barBg != null) Destroy(barBg.gameObject);
        if (barFill != null) Destroy(barFill.gameObject);
    }

    private void OnDisable()
    {
        if (state == State.InSlot) return;
        state = State.InSlot;
        anyInspecting = false;
        if (drag != null) drag.dragBlocked = !inspected;
        SetDim(false);
        SetUiVisible(false);
    }

    private void Update()
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) return;

        switch (state)
        {
            case State.InSlot: UpdateInSlot(); break;
            case State.FlyingToCenter: UpdateFly(true); break;
            case State.Inspecting: UpdateInspecting(); break;
            case State.FlyingBack: UpdateFly(false); break;
        }
    }

    // ---------- ① 槽位：未试验则点击放大 ----------

    private void UpdateInSlot()
    {
        if (inspected) return; // 已合格：点击交给 DragConfig 直接拖拽
        if (InteractionLock.Locked || TapCollectItem.AnyRunning) return;
        if (TaskbarCatalog.IsPointerOverScrollbar(PointerCompat.Screen)) return;
        if (!PointerCompat.PressedThisFrame) return;

        if (IsPointerOnThis(ScreenToWorld(PointerCompat.Screen))) BeginInspect();
    }

    private void BeginInspect()
    {
        SnapshotHome();
        anyInspecting = true;
        if (drag != null) drag.dragBlocked = true;

        flyFromPos = transform.position;
        flyFromScale = transform.localScale;
        flyToPos = new Vector3(cam.transform.position.x, cam.transform.position.y, flyFromPos.z);
        float targetH = inspectScreenHeight * 2f * cam.orthographicSize;
        float nativeH = sr != null && sr.sprite != null ? sr.sprite.bounds.size.y : 1f;
        float s = targetH / Mathf.Max(1e-4f, nativeH);
        flyToScale = new Vector3(s, s, 1f);
        baseInspectScale = flyToScale;
        inflatedScale = new Vector3(
            baseInspectScale.x * (1f + inflateAmount * 0.45f),
            baseInspectScale.y * (1f + inflateAmount),
            1f);

        // 脱离底栏遮罩，挂到相机下（相机静止，世界中心即屏幕中心）
        transform.SetParent(cam.transform, true);
        if (sr != null)
        {
            sr.maskInteraction = SpriteMaskInteraction.None;
            sr.sortingOrder = InspectOrder;
        }

        holding = false;
        holdT = 0f;
        completedAt = -1f;
        EnsureDim();
        SetDim(true);
        ShowPrompt("绝缘手套 · 气密性试验",
            "按住手套口向内充气 " + holdSeconds.ToString("0.#") + " 秒\n观察手套是否漏气");
        UpdateProgress(0f, false);
        SetUiVisible(true);

        flyT = 0f;
        state = State.FlyingToCenter;
    }

    // ---------- ② 中央：按住充气，完成后自动缩回 ----------

    private void UpdateInspecting()
    {
        if (completedAt >= 0f)
        {
            // 合格后先回落一点，再自动缩回槽位
            float settle = Mathf.Clamp01((Time.time - completedAt) / 0.55f);
            transform.localScale = Vector3.Lerp(inflatedScale, baseInspectScale, settle);
            if ((PointerCompat.PressedThisFrame && Time.time - completedAt > 0.6f) ||
                Time.time - completedAt >= autoReturnDelay)
                BeginReturn();
            return;
        }

        if (!holding)
        {
            if (!PointerCompat.PressedThisFrame) return;

            if (IsPointerOnThis(ScreenToWorld(PointerCompat.Screen)))
            {
                holding = true;
                holdT = 0f;
                ShowPrompt("正在充气…", "保持按住，观察手套是否漏气");
            }
            else
            {
                // 点空白处取消本次检视，未合格仍不能拖拽
                BeginReturn();
            }
            return;
        }

        if (!PointerCompat.Held)
        {
            // 提前松手：充气不完整，重来
            holding = false;
            holdT = 0f;
            transform.localScale = baseInspectScale;
            UpdateProgress(0f, false);
            ShowPrompt("充气未完成", "请按住手套口持续充气 " + holdSeconds.ToString("0.#") + " 秒");
            return;
        }

        holdT += Time.deltaTime;
        float k = Mathf.Clamp01(holdT / Mathf.Max(0.05f, holdSeconds));
        ApplyInflation(k);
        UpdateProgress(k, false);

        if (k >= 1f) CompleteTest();
    }

    private void CompleteTest()
    {
        holding = false;
        holdT = holdSeconds;
        inspected = true;
        completedAt = Time.time;
        transform.localScale = inflatedScale;
        UpdateProgress(1f, true);
        ShowPrompt("气密性试验 · 合格", "无漏气，气密性良好\n即将缩回，随后可拖到工人手上穿戴");
    }

    private void ApplyInflation(float k)
    {
        transform.localScale = Vector3.Lerp(baseInspectScale, inflatedScale, Mathf.Clamp01(k));
    }

    private void BeginReturn()
    {
        holding = false;
        flyFromPos = transform.position;
        flyFromScale = transform.localScale;
        flyToPos = homeLocalPos;
        if (homeParent != null) flyToPos = homeParent.TransformPoint(homeLocalPos);
        flyToScale = homeLocalScale;
        SetUiVisible(false);
        flyT = 0f;
        state = State.FlyingBack;
    }

    // ---------- 飞行插值 ----------

    private void UpdateFly(bool toCenter)
    {
        flyT += Time.deltaTime / Mathf.Max(0.01f, flyDuration);
        float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(flyT));
        transform.position = Vector3.Lerp(flyFromPos, flyToPos, k);
        transform.localScale = Vector3.Lerp(flyFromScale, flyToScale, k);

        if (flyT < 1f) return;

        transform.position = flyToPos;
        transform.localScale = flyToScale;

        if (toCenter)
        {
            state = State.Inspecting;
            return;
        }

        FinishReturn();
    }

    private void FinishReturn()
    {
        SetDim(false);
        SetUiVisible(false);
        if (homeParent != null) transform.SetParent(homeParent, false);
        transform.localPosition = homeLocalPos;
        transform.localScale = homeLocalScale;
        transform.localRotation = homeLocalRot;
        if (sr != null)
        {
            sr.sortingOrder = homeOrder;
            sr.maskInteraction = homeMask;
        }

        state = State.InSlot;
        anyInspecting = false;
        if (drag != null) drag.dragBlocked = !inspected;
    }

    private void SnapshotHome()
    {
        homeParent = transform.parent;
        homeLocalPos = transform.localPosition;
        homeLocalScale = transform.localScale;
        homeLocalRot = transform.localRotation;
        if (sr != null)
        {
            homeOrder = sr.sortingOrder;
            homeMask = sr.maskInteraction;
        }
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
        dimSr.sprite = WhiteSprite();
        dimSr.color = dimColor;
        dimSr.sortingOrder = DimOrder;
        float h = 2f * cam.orthographicSize;
        float w = h * cam.aspect;
        Vector3 native = dimSr.sprite.bounds.size;
        dimGo.transform.localScale = new Vector3(w / Mathf.Max(1e-4f, native.x), h / Mathf.Max(1e-4f, native.y), 1f);
        dimGo.transform.localPosition = new Vector3(0f, 0f, 10f);
        dimGo.SetActive(false);
    }

    private void SetDim(bool on) { if (dimGo != null) dimGo.SetActive(on); }

    // ---------- 世界空间提示与充气进度 ----------

    private void BuildUi()
    {
        if (cam == null) return;
        uiOrthoSize = cam.orthographicSize;
        titleText = MakeText("气密性标题", 72, 0.06f, new Color(1f, 1f, 1f, 1f), FontStyle.Bold, UiOrder);
        detailText = MakeText("气密性说明", 52, 0.052f, new Color(0.84f, 0.92f, 1f, 1f), FontStyle.Normal, UiOrder);
        percentText = MakeText("气密性进度", 48, 0.042f, new Color(1f, 1f, 1f, 0.92f), FontStyle.Bold, UiOrder + 2);

        float h = uiOrthoSize;
        titleText.transform.localPosition = new Vector3(0f, h * 0.82f, 10f);
        detailText.transform.localPosition = new Vector3(0f, h * 0.72f, 10f);

        barWidth = h * 1.15f;
        barLeft = -barWidth * 0.5f;
        barY = -h * 0.64f; // 放在放大手套下方，避免压住手套图案

        barPanel = MakeQuad("充气面板", new Color(0.02f, 0.05f, 0.09f, 0.78f), UiOrder - 1);
        barPanel.transform.localPosition = new Vector3(0f, barY - 0.1f, 10f);
        barPanel.transform.localScale = new Vector3(barWidth + 0.3f, 0.48f, 1f);

        barBg = MakeQuad("充气进度底", new Color(0.55f, 0.60f, 0.68f, 0.9f), UiOrder);
        barBg.transform.localPosition = new Vector3(0f, barY, 10f);
        barBg.transform.localScale = new Vector3(barWidth, 0.07f, 1f);

        barFill = MakeQuad("充气进度", new Color(0.18f, 0.72f, 0.95f, 1f), UiOrder + 1);
        barFill.transform.localPosition = new Vector3(barLeft, barY, 10f);
        barFill.transform.localScale = new Vector3(0.0001f, 0.07f, 1f);

        percentText.transform.localPosition = new Vector3(0f, barY - 0.19f, 10f);
        SetUiVisible(false);
    }

    private TextMesh MakeText(string objectName, int fontSize, float characterSize, Color color,
        FontStyle style, int sortingOrder)
    {
        var go = new GameObject(objectName);
        go.transform.SetParent(cam.transform, false);
        var text = go.AddComponent<TextMesh>();
        text.fontSize = fontSize;
        text.characterSize = characterSize;
        text.anchor = TextAnchor.MiddleCenter;
        text.alignment = TextAlignment.Center;
        text.fontStyle = style;
        text.color = color;

        Font font = null;
        try { font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { }
        if (font == null) { try { font = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch { } }
        if (font == null)
        {
            try { font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "Arial" }, 48); } catch { }
        }
        if (font != null)
        {
            text.font = font;
            var mesh = go.GetComponent<MeshRenderer>();
            if (mesh != null) mesh.sharedMaterial = font.material;
        }
        var renderer = go.GetComponent<MeshRenderer>();
        if (renderer != null) renderer.sortingOrder = sortingOrder;
        return text;
    }

    private SpriteRenderer MakeQuad(string objectName, Color color, int sortingOrder)
    {
        var go = new GameObject(objectName);
        go.transform.SetParent(cam.transform, false);
        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = WhiteSprite();
        renderer.color = color;
        renderer.sortingOrder = sortingOrder;
        return renderer;
    }

    private static Sprite WhiteSprite()
    {
        if (whiteSprite == null)
        {
            Texture2D white = Texture2D.whiteTexture;
            whiteSprite = Sprite.Create(white, new Rect(0f, 0f, white.width, white.height),
                new Vector2(0.5f, 0.5f), white.width);
        }
        return whiteSprite;
    }

    private void ShowPrompt(string title, string detail)
    {
        if (titleText != null) titleText.text = title;
        if (detailText != null) detailText.text = detail;
    }

    private void UpdateProgress(float k, bool passed)
    {
        k = Mathf.Clamp01(k);
        if (barFill != null)
        {
            float w = Mathf.Max(0.0001f, barWidth * k);
            barFill.transform.localScale = new Vector3(w, 0.07f, 1f);
            barFill.transform.localPosition = new Vector3(barLeft + w * 0.5f, barY, 10f);
            barFill.color = passed ? new Color(0.22f, 0.78f, 0.45f, 1f) : new Color(0.18f, 0.72f, 0.95f, 1f);
        }
        if (percentText != null)
        {
            if (passed) percentText.text = "无漏气 · 气密性良好";
            else if (k <= 0f) percentText.text = "按住手套开始充气";
            else percentText.text = Mathf.RoundToInt(k * 100f) + "%";
            percentText.color = passed ? new Color(0.45f, 1f, 0.62f, 1f) : new Color(1f, 1f, 1f, 0.92f);
        }
    }

    private void SetUiVisible(bool on)
    {
        if (titleText != null) titleText.gameObject.SetActive(on);
        if (detailText != null) detailText.gameObject.SetActive(on);
        if (percentText != null) percentText.gameObject.SetActive(on);
        if (barPanel != null) barPanel.gameObject.SetActive(on);
        if (barBg != null) barBg.gameObject.SetActive(on);
        if (barFill != null) barFill.gameObject.SetActive(on);
    }
}
