using UnityEngine;

/// <summary>
/// 任务栏道具目录：挂在粉色底板 task_board 上，是“加道具”的唯一数据入口。
/// items 里的顺序 = 槽位从左到右的顺序；场景槽位结构完全由本目录 + 道具定义生成
/// （菜单 Tools/任务栏/从定义重建任务栏）。出发门槛 requiredGear 也由这里自动求和。
/// </summary>
[DisallowMultipleComponent]
public class TaskbarCatalog : MonoBehaviour
{
    [Header("道具定义表（顺序 = 槽位从左到右）")]
    public TaskbarItemDefinition[] items;

    [Header("生成目标")]
    [Tooltip("Content_item：重建时清空其全部子物体并按定义重新生成")]
    public Transform content;
    [Tooltip("工人（卡通工人侧面_0）：连接穿戴引用、计算出发门槛用")]
    public GameObject worker;
    [Tooltip("白方块槽位贴图")]
    public Sprite slotSprite;

    [Header("槽位布局（Content_item 局部坐标）")]
    public Vector3 firstSlotLocal = new Vector3(-7.1173f, -2.6646f, 10f);
    [Tooltip("相邻槽位的 X 间距")]
    public float slotSpacing = 3.829f;
    public Vector3 slotScale = new Vector3(3.1001f, 2.3104f, 1.3182f);

    [System.NonSerialized] public bool workshopPresentation;
    private DoorPortalTransfer transfer;
    private WorkerGearGate gearGate;
    private WrapStrapImpactTest impactTest;
    private bool lastOutdoor;
    private TextMesh objective;
    private Transform objectivePanel;
    private Sprite objectivePanelSprite;
    private static TaskbarCatalog activeCatalog;
    private Transform scrollParent;
    private SpriteMask scrollMask;
    private SpriteRenderer scrollTrack;
    private SpriteRenderer scrollThumb;
    private Sprite scrollSprite;
    private ManualConveyor2D conveyor;
    private Vector3 baseContentLocalPosition;
    private float viewCenterX;
    private float viewCenterY;
    private float viewWidth;
    private float viewHeight;
    private float trackWidth;
    private float trackY;
    private float trackZ;
    private float maxScroll;
    private float scrollOffset;
    private float thumbWidth;
    private bool scrollDragging;
    private float grabOffsetPixels;

    private static readonly Color ScrollTrackColor = new Color(0.03f, 0.08f, 0.12f, 0.84f);
    private static readonly Color ScrollThumbColor = new Color(1f, 0.71f, 0.22f, 0.98f);

    /// <summary>出发门槛 = 所有计入门槛的道具数量之和（帽 1 + 手套 2 = 3）</summary>
    public int ComputeRequiredGear()
    {
        int total = 0;
        if (items == null) return 0;
        foreach (TaskbarItemDefinition d in items)
            if (d != null) total += d.GateContribution;
        return total;
    }

    /// <summary>按路径在工人下找节点（如 "Skeleton/Body/Head"；空路径返回 null）</summary>
    public Transform FindWorkerNode(string path)
    {
        if (worker == null || string.IsNullOrEmpty(path)) return null;
        return worker.transform.Find(path);
    }

    private void Awake()
    {
        activeCatalog = this;
        transfer = FindFirstObjectByType<DoorPortalTransfer>();
        gearGate = worker != null ? worker.GetComponent<WorkerGearGate>() : FindFirstObjectByType<WorkerGearGate>();
        impactTest = FindFirstObjectByType<WrapStrapImpactTest>();
        if (content != null)
        {
            baseContentLocalPosition = content.localPosition;
            conveyor = content.GetComponent<ManualConveyor2D>();
            scrollParent = content.parent;
            scrollMask = scrollParent != null ? scrollParent.GetComponent<SpriteMask>() : null;
            BuildScrollbar();
        }
        ApplyTaskbarPalette();
        ApplyActVisibility(false);
    }

    private void OnDestroy()
    {
        if (activeCatalog == this) activeCatalog = null;
        if (scrollSprite != null) Destroy(scrollSprite);
    }

    private void Update()
    {
        bool outdoor = transfer != null && transfer.IsOutdoor;
        if (outdoor != lastOutdoor)
        {
            lastOutdoor = outdoor;
            ApplyActVisibility(outdoor);
        }
        UpdateScrollbar();
        if (workshopPresentation)
        {
            if (objective != null && objective.gameObject.activeSelf) objective.gameObject.SetActive(false);
            if (objectivePanel != null && objectivePanel.gameObject.activeSelf) objectivePanel.gameObject.SetActive(false);
        }
        else RefreshObjective(outdoor);
    }

    /// <summary>Scrollbar hit area is kept in sync with its rendered track and blocks item taps underneath.</summary>
    public static bool IsPointerOverScrollbar(Vector2 screenPoint)
    {
        return activeCatalog != null && activeCatalog.IsOverScrollbar(screenPoint);
    }

    private void BuildScrollbar()
    {
        if (scrollParent == null || scrollMask == null || scrollMask.sprite == null) return;

        viewCenterX = scrollParent.InverseTransformPoint(scrollMask.transform.position).x;
        viewCenterY = scrollParent.InverseTransformPoint(scrollMask.transform.position).y;
        viewWidth = scrollMask.sprite.bounds.size.x *
                    Mathf.Abs(scrollMask.transform.lossyScale.x / scrollParent.lossyScale.x);
        viewHeight = scrollMask.sprite.bounds.size.y *
                     Mathf.Abs(scrollMask.transform.lossyScale.y / scrollParent.lossyScale.y);
        if (viewWidth <= 0f || viewHeight <= 0f) return;

        trackWidth = Mathf.Max(0.1f, viewWidth - 0.10f);
        trackY = viewCenterY - viewHeight * 0.5f + 0.055f;
        trackZ = baseContentLocalPosition.z;
        if (content.childCount > 0) trackZ += content.GetChild(0).localPosition.z * content.localScale.z;

        Texture2D white = Texture2D.whiteTexture;
        scrollSprite = Sprite.Create(white, new Rect(0f, 0f, white.width, white.height),
            new Vector2(0.5f, 0.5f), white.width);
        scrollTrack = CreateScrollbarPart("TaskbarScrollTrack", ScrollTrackColor, 22);
        scrollThumb = CreateScrollbarPart("TaskbarScrollThumb", ScrollThumbColor, 23);
    }

    private SpriteRenderer CreateScrollbarPart(string objectName, Color color, int sortingOrder)
    {
        GameObject part = new GameObject(objectName);
        part.transform.SetParent(scrollParent, false);
        SpriteRenderer renderer = part.AddComponent<SpriteRenderer>();
        renderer.sprite = scrollSprite;
        renderer.color = color;
        renderer.sortingOrder = sortingOrder;
        renderer.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
        return renderer;
    }

    private void UpdateScrollbar()
    {
        if (content == null || scrollParent == null || scrollMask == null || scrollTrack == null || scrollThumb == null) return;

        float viewportLeft = viewCenterX - viewWidth * 0.5f;
        float viewportRight = viewCenterX + viewWidth * 0.5f;
        float contentRight = float.NegativeInfinity;
        for (int i = 0; i < content.childCount; i++)
        {
            Transform slot = content.GetChild(i);
            if (!slot.gameObject.activeSelf) continue;
            SpriteRenderer renderer = slot.GetComponent<SpriteRenderer>();
            if (renderer == null || renderer.sprite == null) continue;
            float centerX = scrollParent.InverseTransformPoint(slot.position).x +
                            (baseContentLocalPosition.x - content.localPosition.x);
            float halfWidth = renderer.bounds.extents.x / Mathf.Max(0.0001f, scrollParent.lossyScale.x);
            contentRight = Mathf.Max(contentRight, centerX + halfWidth);
        }

        maxScroll = float.IsNegativeInfinity(contentRight)
            ? 0f
            : Mathf.Max(0f, contentRight - (viewportRight - 0.035f));
        if (maxScroll <= 0.01f)
        {
            scrollOffset = 0f;
            scrollDragging = false;
            content.localPosition = baseContentLocalPosition;
            if (conveyor != null) conveyor.SetScrollbarBounds(baseContentLocalPosition.x, baseContentLocalPosition.x);
            scrollTrack.enabled = false;
            scrollThumb.enabled = false;
            return;
        }

        if (conveyor != null)
            conveyor.SetScrollbarBounds(baseContentLocalPosition.x - maxScroll, baseContentLocalPosition.x);

        // Read current conveyor position so manual swipes and its auto-advance keep the thumb in sync.
        if (!scrollDragging)
            scrollOffset = Mathf.Clamp(baseContentLocalPosition.x - content.localPosition.x, 0f, maxScroll);

        float ratio = Mathf.Clamp01(viewWidth / (viewWidth + maxScroll));
        thumbWidth = trackWidth * Mathf.Clamp(ratio, 0.16f, 1f);
        scrollTrack.enabled = true;
        scrollThumb.enabled = true;
        scrollTrack.transform.localPosition = new Vector3(viewCenterX, trackY, trackZ);
        scrollTrack.transform.localScale = new Vector3(trackWidth, 0.018f, 1f);

        float thumbTravel = Mathf.Max(0f, trackWidth - thumbWidth);
        float normalized = maxScroll > 0f ? scrollOffset / maxScroll : 0f;
        float thumbCenterX = viewCenterX - trackWidth * 0.5f + thumbWidth * 0.5f + thumbTravel * normalized;
        scrollThumb.transform.localPosition = new Vector3(thumbCenterX, trackY, trackZ - 0.001f);
        scrollThumb.transform.localScale = new Vector3(thumbWidth, 0.060f, 1f);

        HandleScrollbarInput(thumbCenterX);
    }

    private void HandleScrollbarInput(float thumbCenterX)
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        Vector3 leftScreen = cam.WorldToScreenPoint(scrollParent.TransformPoint(
            new Vector3(viewCenterX - trackWidth * 0.5f, trackY, trackZ)));
        Vector3 rightScreen = cam.WorldToScreenPoint(scrollParent.TransformPoint(
            new Vector3(viewCenterX + trackWidth * 0.5f, trackY, trackZ)));
        Vector3 thumbScreen = cam.WorldToScreenPoint(scrollParent.TransformPoint(
            new Vector3(thumbCenterX, trackY, trackZ)));
        Vector2 pointer = PointerCompat.Screen;

        if (PointerCompat.PressedThisFrame && !InteractionLock.Locked && !TapCollectItem.AnyRunning &&
            IsOverScrollbar(pointer))
        {
            float thumbHalfPixels = Mathf.Abs(rightScreen.x - leftScreen.x) * thumbWidth / trackWidth * 0.5f;
            bool pressedThumb = Mathf.Abs(pointer.x - thumbScreen.x) <= thumbHalfPixels + 8f;
            grabOffsetPixels = pressedThumb ? pointer.x - thumbScreen.x : 0f;
            scrollDragging = true;
            ApplyScrollbarPointer(pointer.x - grabOffsetPixels, leftScreen.x, rightScreen.x);
        }

        if (scrollDragging && PointerCompat.Held)
            ApplyScrollbarPointer(pointer.x - grabOffsetPixels, leftScreen.x, rightScreen.x);

        if (scrollDragging && (PointerCompat.ReleasedThisFrame || PointerCompat.Canceled))
        {
            scrollDragging = false;
            if (conveyor != null) conveyor.SetScrollbarDragging(false, content.localPosition.x);
        }
    }

    private void ApplyScrollbarPointer(float pointerX, float leftScreenX, float rightScreenX)
    {
        if (Mathf.Abs(rightScreenX - leftScreenX) < 1f) return;
        float ratio = Mathf.Clamp01((pointerX - leftScreenX) / (rightScreenX - leftScreenX));
        float thumbTravel = Mathf.Max(0f, trackWidth - thumbWidth);
        float normalized = thumbTravel > 0f
            ? Mathf.Clamp01((ratio * trackWidth - thumbWidth * 0.5f) / thumbTravel)
            : 0f;
        scrollOffset = normalized * maxScroll;
        content.localPosition = new Vector3(baseContentLocalPosition.x - scrollOffset,
            content.localPosition.y, content.localPosition.z);
        if (conveyor != null)
        {
            conveyor.SetScrollbarDragging(true, content.localPosition.x);
            conveyor.SetScrollbarBounds(baseContentLocalPosition.x - maxScroll, baseContentLocalPosition.x);
        }
    }

    private bool IsOverScrollbar(Vector2 screenPoint)
    {
        if (scrollTrack == null || scrollThumb == null || !scrollTrack.enabled || !scrollThumb.enabled || maxScroll <= 0.01f)
            return false;
        Camera cam = Camera.main;
        if (cam == null) return false;

        Vector3 left = cam.WorldToScreenPoint(scrollParent.TransformPoint(
            new Vector3(viewCenterX - trackWidth * 0.5f, trackY, trackZ)));
        Vector3 right = cam.WorldToScreenPoint(scrollParent.TransformPoint(
            new Vector3(viewCenterX + trackWidth * 0.5f, trackY, trackZ)));
        Vector3 center = cam.WorldToScreenPoint(scrollParent.TransformPoint(
            new Vector3(viewCenterX, trackY, trackZ)));
        return screenPoint.x >= left.x - 10f && screenPoint.x <= right.x + 10f &&
               Mathf.Abs(screenPoint.y - center.y) <= 20f;
    }

    /// <summary>Replace the harsh magenta and blank white tiles with a quieter palette.</summary>
    private void ApplyTaskbarPalette()
    {
        SpriteRenderer board = GetComponent<SpriteRenderer>();
        if (board != null)
        {
            board.color = new Color(0.10f, 0.18f, 0.27f, 0.96f);
            board.sortingOrder = -1;
        }

        if (content == null) return;
        foreach (Transform slot in content)
        {
            if (slot == null || !slot.name.StartsWith("Square")) continue;
            SpriteRenderer sr = slot.GetComponent<SpriteRenderer>();
            if (sr == null) continue;
            sr.color = new Color(0.70f, 0.79f, 0.86f, 0.92f);
            sr.sortingOrder = 0;
        }
    }

    private void RefreshObjective(bool outdoor)
    {
        if (objective == null) BuildObjective();
        if (objective == null) return;

        if (!outdoor)
        {
            int prepared = gearGate != null ? gearGate.PreparedCount : 0;
            int required = gearGate != null ? gearGate.RequiredGear : ComputeRequiredGear();
            if (gearGate != null && gearGate.IsGearComplete)
            {
                SetObjective(
                    "第一步 · 安全准备已完成",
                    "操作：正在前往室外电杆作业区",
                    "用途：穿齐防护、带好工具后才能出发");
            }
            else
            {
                SetObjective(
                    "第一步 · 安全准备  " + prepared + " / " + required,
                    "操作：点手套放大做气密性试验\n再拖戴安全帽、手套、绝缘鞋，点脚扣、安全带查看",
                    "用途：备齐防护和工具，解锁前往作业区");
            }
        }
        else if (impactTest != null && !impactTest.IsPrerequisiteMet())
        {
            SetObjective(
                "第二步 · 穿戴安全带",
                "操作：把底栏安全带拖到工人腰间\n穿好后再进行受力检查",
                "用途：提供防坠保护，是后续检查的前提");
        }
        else if (impactTest != null && !impactTest.ImpactTestCompleted)
        {
            SetObjective(
                "第三步 · 检查装备受力",
                "操作：穿好两只脚扣，随后自动测试\n围杆带/安全绳点开查看，再点确认",
                "用途：验证扣具和连接点受力；不会自动登杆");
        }
        else if (impactTest != null && impactTest.CanClimb)
        {
            SetObjective(
                "第四步 · 登杆作业（可停在这里）",
                "操作：只有点击右上角「爬杆」才开始\n不点按钮就不会登杆",
                "用途：登高检查安全绳，再交替换手、换脚下杆");
        }
        else
        {
            SetObjective(
                "作业区准备中",
                "操作：按提示穿戴装备并完成受力检查",
                "用途：确认防坠保护和脚扣连接可靠");
        }
    }

    private void SetObjective(string step, string action, string purpose)
    {
        objective.text = step + "\n" + action + "\n" + purpose;
        UpdateObjectivePanel();
    }

    private void UpdateObjectivePanel()
    {
        if (objectivePanel == null || objective == null) return;
        MeshRenderer textRenderer = objective.GetComponent<MeshRenderer>();
        Camera cam = Camera.main;
        if (textRenderer == null || cam == null) return;

        Bounds textBounds = textRenderer.bounds;
        Vector3 center = cam.transform.InverseTransformPoint(textBounds.center);
        float maxWidth = cam.orthographicSize * cam.aspect * 2f - 0.8f;
        float width = Mathf.Min(textBounds.size.x + 0.42f, maxWidth);
        float height = textBounds.size.y + 0.28f;
        objectivePanel.localPosition = new Vector3(center.x, center.y, objective.transform.localPosition.z + 0.08f);
        // Texture2D.whiteTexture is 4×4 here, so each world-size scale spans four units.
        objectivePanel.localScale = new Vector3(width * 0.25f, height * 0.25f, 1f);
    }

    private void BuildObjective()
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        GameObject go = new GameObject("TaskObjective");
        go.transform.SetParent(cam.transform, false);
        go.transform.localPosition = new Vector3(-cam.orthographicSize * cam.aspect + 0.55f,
            cam.orthographicSize - 0.42f, 8f);
        objective = go.AddComponent<TextMesh>();
        objective.fontSize = 46;
        objective.characterSize = 0.06f;
        objective.anchor = TextAnchor.UpperLeft;
        objective.alignment = TextAlignment.Left;
        objective.fontStyle = FontStyle.Bold;
        objective.color = new Color(1f, 1f, 1f, 1f);
        Font font = null;
        try { font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { }
        if (font == null) { try { font = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch { } }
        if (font != null)
        {
            objective.font = font;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        }
        go.GetComponent<MeshRenderer>().sortingOrder = 90;

        GameObject panelGo = new GameObject("TaskObjectivePanel");
        panelGo.transform.SetParent(cam.transform, false);
        objectivePanel = panelGo.transform;
        Texture2D white = Texture2D.whiteTexture;
        objectivePanelSprite = Sprite.Create(
            white,
            new Rect(0f, 0f, white.width, white.height),
            new Vector2(0.5f, 0.5f),
            1f);
        SpriteRenderer panelRenderer = panelGo.AddComponent<SpriteRenderer>();
        panelRenderer.sprite = objectivePanelSprite;
        panelRenderer.color = new Color(0.03f, 0.09f, 0.13f, 0.74f);
        panelRenderer.sortingOrder = 89;
        UpdateObjectivePanel();
    }

    /// <summary>
    /// 按幕切换槽位：第一幕道具只在房间显示，outdoorOnly 的第二幕道具只在室外显示。
    /// 激活的槽位从左到右紧凑重排，保证第二幕道具出现在第一个可见槽位（不用滑动底栏）。
    /// </summary>
    private void ApplyActVisibility(bool outdoor)
    {
        if (content == null || items == null) return;
        scrollOffset = 0f;
        scrollDragging = false;
        content.localPosition = baseContentLocalPosition;
        if (conveyor != null) conveyor.ResetScrollPosition(baseContentLocalPosition.x);
        int visible = 0;
        for (int i = 0; i < items.Length; i++)
        {
            TaskbarItemDefinition def = items[i];
            if (def == null) continue;
            Transform slot = content.Find("Square" + (i + 1));
            if (slot == null) continue;
            bool show = def.outdoorOnly ? outdoor : !outdoor;
            if (show)
            {
                slot.localPosition = firstSlotLocal + new Vector3(slotSpacing * visible, 0f, 0f);
                visible++;
            }
            slot.gameObject.SetActive(show);
        }
    }
}
