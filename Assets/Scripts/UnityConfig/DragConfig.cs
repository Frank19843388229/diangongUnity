using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
public class DragConfig : MonoBehaviour
{
    [Header("拖到目标上自动装备")]
    [Tooltip("工人（由 TaskbarBuilder 从道具定义自动连接）")]
    public Transform targetTransform;
    public Collider2D equipTarget;
    public Transform equipPoint;
    [Tooltip("戴好后挂到这个节点下（例如手臂骨骼），留空则挂在目标角色上")]
    public Transform attachTarget;

    [Header("成对装备（数量 2→1→0）")]
    [Tooltip("库存模式：每次装备按顺序激活一个同款装备体（各自配好 equipPoint/attachTarget，初始不勾选 active），" +
             "本体留在槽位充当库存并显示剩余数量；装备瞬间本体的 Equip Scale 会同步给穿戴体（改本体一处即可）。" +
             "数量用完后本体停用。留空＝原行为（把自己挂上去）")]
    public DragConfig[] equipClones;

    [Header("装备位置微调")]
    [Range(0f, 1f)] public float headHeightRatio = 0.92f;
    [Range(0f, 1f)] public float headHorizontalRatio = 0.5f;
    [Range(0f, 1f)] public float brimHeightRatio = 0.2f;
    public Vector3 equipScale = new Vector3(0.058f, 0.037f, 1f);
    public float equipAngleZ = -30f;
    public Vector2 equipOffset = new Vector2(0f, -0.35f);
    public bool bringToFront = true;

    [Header("戴好后模拟下颚带")]
    public bool createChinStrap = true;
    [Tooltip("带子的汇合终点（放在耳朵下/下巴处）")]
    public Transform earPoint; 
    
    [Tooltip("带子的前侧起点（在帽子上建个空物体拖进来）")]
    public Transform strapFrontPoint;
    
    [Tooltip("带子的后侧起点（在帽子上建个空物体拖进来）")]
    public Transform strapBackPoint;

    public float strapThickness = 0.05f; 
    public Color strapColor = new Color(0.1f, 0.1f, 0.1f, 1f);

    [Tooltip("戴上帽子后，帽带从帽子挂点缓慢长到耳朵的时长（秒），0 = 立刻连好")]
    public float strapGrowDuration = 1.2f;

    [Header("任务栏槽位")]
    [HideInInspector] public Vector3 homePosition;
    [HideInInspector] public bool hasHome;
    public bool returnHomeIfNotEquipped = true;

    [Header("出发门槛")]
    [Tooltip("穿戴后是否计入 WorkerGearGate 的“穿齐才出发”数量（装饰性道具取消勾选）")]
    public bool countsTowardGate = true;

    [Header("检视前置")]
    [Tooltip("由外部流程置位：为 true 时暂时不能拖动（如绝缘手套必须先完成气密性试验）")]
    public bool dragBlocked;

    public bool IsDragging => dragging;

    /// <summary>是否还有东西可拖（库存用完时返回 false）</summary>
    public bool IsDraggable => !stockDepleted && isActiveAndEnabled;

    /// <summary>当前是否已穿戴在工人身上（双向拖拽的"穿戴中"标记）</summary>
    public bool IsEquipped => equipped;

    /// <summary>是否有穿戴中的装备正被拖起（底栏据此重新出现，方便放回）</summary>
    public static bool IsWornItemDragged => wornDragging != null && wornDragging.dragging;

    private Camera cam;
    private Collider2D col;
    private SpriteRenderer sr;
    private bool dragging;
    private float zCoord;
    private Vector3 offset;
    private int originalSortingOrder;

    // 穿戴状态与"槽位之家"快照（Awake 时记录，脱下时原样还原）
    private bool equipped;
    private Transform homeParent;
    private Vector3 homeLocalScale;
    private Quaternion homeLocalRot;
    private int homeSortingOrder;
    private static DragConfig wornDragging; // 正在被拖动的穿戴中装备（静态，供底栏查询）

    [Tooltip("穿齐后自动触发的冲击试验：空=不触发；FootBuckle=脚扣抱杆冲击")]
    public string impactTrigger = "";

    // 库存模式（equipClones 非空）：已装备数量与数量标签
    private int equippedCount;
    private GameObject labelGo;
    private TextMesh labelText;
    private MeshRenderer labelRenderer;
    private bool labelFitted;
    private SpriteRenderer pinkBoard; // 粉色底板，用于数量标签随遮罩显隐
    private bool stockDepleted; // 数量到 0：停止拖拽，但继续让标签跟随手套

    private void Awake()
    {
        cam = Camera.main;
        sr = GetComponent<SpriteRenderer>();
        EnsureCollider();
        ResolveTarget();
        CleanupStaleStraps();

        // 记录初始层级：拖动/装备改过的 sortingOrder 松手或换槽时还原回这个值
        originalSortingOrder = sr != null ? sr.sortingOrder : 0;

        // 自己把出生位置记成"槽位"（局部坐标：槽位挂在摄像机下会跟着走，
        // 存世界坐标会让"回槽位"跑偏）。TaskbarBuilder 生成的道具 hasHome 初始为 false
        if (!hasHome)
        {
            homePosition = transform.localPosition;
            hasHome = true;
        }

        // 快照"槽位之家"：脱下装备时按这里原样还原（父级/缩放/旋转/层级/位置）
        homeParent = transform.parent;
        homeLocalScale = transform.localScale;
        homeLocalRot = transform.localRotation;
        homeSortingOrder = sr != null ? sr.sortingOrder : 0;

        EnsureQuantityLabel();
    }

    private void OnDestroy()
    {
        if (wornDragging == this) wornDragging = null;
    }

    private void Update()
    {
        SyncQuantityLabel();

        if (stockDepleted) return; // 库存用完：标签继续跟随，但不再响应拖拽

        if (cam == null) cam = Camera.main;
        if (cam == null) return;

        if (PointerCompat.PressedThisFrame && !TaskbarCatalog.IsPointerOverScrollbar(PointerCompat.Screen) &&
            !InteractionLock.Locked && !TapCollectItem.AnyRunning && !dragBlocked &&
            !GloveAirtightnessTest.AnyInspecting)
        {
            zCoord = cam.WorldToScreenPoint(transform.position).z;
            Vector3 world = ScreenToWorld(PointerCompat.Screen);
            if (IsPointerOnThis(world))
            {
                dragging = true;
                offset = transform.position - world;
                if (sr != null)
                {
                    originalSortingOrder = sr.sortingOrder;
                    // 拖动时置顶显示，但必须落在 SpriteMask 自定义范围（-100~100）内，
                    // 否则拖出粉色区域不会被遮罩裁掉（原来 1000 超出范围导致不裁剪）
                    sr.sortingOrder = 50;
                    // 拖动中受 MaskBoard 遮罩约束：出粉色区域就隐藏
                    // 穿戴中的装备人在粉色区外，加遮罩会立刻隐形——保持 None，脱下回槽位时再恢复
                    if (!equipped) sr.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
                }
                // 穿戴中的装备被抓住：通知底栏重新出现，给"放回"一个可见目标
                if (equipped) wornDragging = this;
            }
        }

        if (dragging && PointerCompat.Held)
        {
            Vector3 world = ScreenToWorld(PointerCompat.Screen);
            Vector3 target = world + offset;
            target.z = transform.position.z;
            transform.position = target;

            // 穿戴中的不在拖动中段判定装备：人本来就压在工人身上，否则一抓就被弹回去；
            // 何时算"脱下/重新戴上"完全由松手位置决定。
            // 还须先拖离出生槽位：靠右的槽位（如绝缘鞋）正好压在工人包围盒内，
            // CanEquip 在槽位里就为真，不加这条会在按下的瞬间自动穿戴、根本拖不起来。
            if (!equipped && !InteractionLock.Locked && HasLeftHomeSlot() && CanEquip(world)) Equip();
        }

        if (dragging && PointerCompat.ReleasedThisFrame)
        {
            Vector3 world = ScreenToWorld(PointerCompat.Screen);
            // 系统打断（来电/切后台）或序列运行中松手：原样放回，不算穿/脱
            if (PointerCompat.Canceled || InteractionLock.Locked) CancelDrag();
            else if (CanEquip(world) && (equipped || HasLeftHomeSlot())) Equip();
            else if (equipped) Unequip(); // 从人身上拖下来：脱下、回槽位
            else CancelDrag();
        }
    }

    /// <summary>取消拖拽：穿戴中的重新挂回工人，未穿戴的回出生槽位。</summary>
    private void CancelDrag()
    {
        dragging = false;
        if (wornDragging == this) wornDragging = null;
        if (equipped) { Equip(); return; }
        if (sr != null) sr.sortingOrder = originalSortingOrder;
        if (returnHomeIfNotEquipped && hasHome) transform.localPosition = homePosition;
    }

    private Transform GetTarget() => targetTransform != null ? targetTransform : (equipTarget != null ? equipTarget.transform : null);

    /// <summary>是否已把道具拖离出生槽位（按自身宽度的一定比例判定，避免槽位压在工人身上时一按就穿戴）</summary>
    private bool HasLeftHomeSlot()
    {
        if (homeParent == null || !hasHome) return true;
        Vector3 homeWorld = homeParent.TransformPoint(homePosition);
        float threshold = sr != null ? Mathf.Max(0.05f, sr.bounds.size.x * 0.25f) : 0.25f;
        return (transform.position - homeWorld).sqrMagnitude > threshold * threshold;
    }

    private bool CanEquip(Vector3 worldPoint)
    {
        Transform target = GetTarget();
        if (target == null) return false;
        if (equipTarget != null && equipTarget.OverlapPoint(worldPoint)) return true;
        if (!TryGetWorldBounds(target, out Bounds bounds)) return false;

        bool pointerInside = worldPoint.x >= bounds.min.x && worldPoint.x <= bounds.max.x &&
                             worldPoint.y >= bounds.min.y && worldPoint.y <= bounds.max.y;
        if (pointerInside) return true;

        Vector3 center = transform.position;
        return center.x >= bounds.min.x && center.x <= bounds.max.x &&
               center.y >= bounds.min.y && center.y <= bounds.max.y;
    }

    private void Equip()
    {
        dragging = false;
        if (wornDragging == this) wornDragging = null;
        Transform target = GetTarget();
        if (target == null) return;

        // 库存模式：本体留在槽位，按顺序激活穿戴体（近手 → 远手），数量 2→1→0
        if (equipClones != null && equipClones.Length > 0)
        {
            if (equippedCount < equipClones.Length)
            {
                DragConfig clone = equipClones[equippedCount];
                equippedCount++;
                if (clone != null)
                {
                    // 装备缩放从本体同步：只改槽位里本体的 Equip Scale，两只手套装备时一起生效
                    clone.equipScale = equipScale;
                    clone.gameObject.SetActive(true);
                    clone.Equip(); // 克隆体按自己的 equipPoint/attachTarget 走完全相同的装备流程
                }
        UpdateQuantityLabel();
        if (sr != null) sr.sortingOrder = originalSortingOrder;
        if (hasHome) transform.localPosition = homePosition;
        // 绝缘手套:每戴一只需重新做一次气密性试验(共两次),重新锁住拖拽直到再次检查合格
        var airTest = GetComponent<GloveAirtightnessTest>();
        if (airTest != null) airTest.RequireFreshInspection();
        if (equippedCount >= equipClones.Length)
            {
                // 数量用完：本体停用让槽位留空（用 SetActive 而非仅关渲染，
                // 否则 TaskbarAutoHide 显隐切换会把本体贴图重新点亮）
                if (col != null) col.enabled = false;
                if (labelRenderer != null) labelRenderer.enabled = false;
                stockDepleted = true;
                gameObject.SetActive(false);
                NotifyImpactIfNeeded(); // 成对穿齐（如脚扣）：自动触发冲击试验
            }
            }
            return;
        }

        // 戴到角色身上后不再受底栏遮罩约束（角色在粉色区域外，不关掉会整个人消失）
        if (sr != null) sr.maskInteraction = SpriteMaskInteraction.None;

        Vector3 anchor = GetEquipAnchor(target);
        if (sr == null) sr = GetComponent<SpriteRenderer>();

        // 允许负数：Y 为负表示装备时保持上下翻转（手套就是这种情况）
        bool applyScale = equipScale.x != 0f && equipScale.y != 0f;
        // equipScale 直接表示穿戴后的世界缩放（挂接后按父级缩放回填 localScale）。
        // 不再乘槽位链缩放：槽位链是按分辨率自适应的（Square2 运行时 lossy ≈ (3.16, 2.14)，
        // 与编辑器不同），乘上去会让同一装备在不同设备/分辨率下大小漂移。
        Vector3 worldEquipScale = equipScale;

        Vector3 localBrim = Vector3.zero;
        if (sr != null && sr.sprite != null)
        {
            Bounds spriteBounds = sr.sprite.bounds;
            localBrim = new Vector3(spriteBounds.center.x, spriteBounds.min.y + brimHeightRatio * spriteBounds.size.y, 0f);
        }

        Vector3 brimOffset = Vector3.Scale(localBrim, applyScale ? equipScale : transform.localScale);
        Vector3 basePos = new Vector3(anchor.x - brimOffset.x, anchor.y - brimOffset.y, transform.position.z);

        Quaternion equipRotation = Quaternion.Euler(0f, 0f, equipAngleZ);
        Vector3 finalPos = anchor + equipRotation * (basePos - anchor);

        finalPos.x += equipOffset.x;
        finalPos.y += equipOffset.y;
        finalPos.z = transform.position.z;

        transform.position = finalPos;
        transform.rotation = equipRotation;

        // 挂到角色名下：槽位跟着摄像机走时，戴好的帽子/手套才不会被带跑，始终跟着人
        // 指定了 attachTarget（如手臂骨骼）就挂在骨骼上，骨骼动画时装备跟着一起动
        transform.SetParent(attachTarget != null ? attachTarget : target, true);
        // 角度语义 = 相对挂点骨骼：挂接后改写局部旋转，装备与骨骼保持固定相对角度，
        // 骨架摆姿势/走路时装备跟着转，不会出现"装备瞬间世界角度被烤死、换姿势就错位"的问题
        transform.localRotation = Quaternion.Euler(0f, 0f, equipAngleZ);

        if (applyScale)
        {
            Vector3 pl = transform.parent.lossyScale;
            transform.localScale = new Vector3(worldEquipScale.x / pl.x, worldEquipScale.y / pl.y, worldEquipScale.z / pl.z);
        }

        if (bringToFront && sr != null)
        {
            SpriteRenderer targetSr = target.GetComponent<SpriteRenderer>() ?? target.GetComponentInChildren<SpriteRenderer>();
            if (targetSr != null)
            {
                sr.sortingLayerID = targetSr.sortingLayerID;
                sr.sortingOrder = targetSr.sortingOrder + 1;
            }
        }
        else if (sr != null)
        {
            // 不前置的装备（如远侧手套）：还原到槽位层级值（拖动中被置顶过）
            sr.sortingOrder = homeSortingOrder;
        }

        // 首次戴上才生成帽带（拖动中重新放下时不重播生长动画）
        if (createChinStrap && !equipped) CreateChinStraps(target);

        // 保持可抓：双向拖拽靠组件继续运行 + 碰撞体在位，才能"从人身上拖下来"
        equipped = true;
        if (col != null) col.enabled = true;
        NotifyImpactIfNeeded();
    }

    /// <summary>impactTrigger=FootBuckle 的道具穿齐后通知冲击试验（前提满足时自动开做）。</summary>
    private void NotifyImpactIfNeeded()
    {
        // 每穿一只脚扣播放一次冲击动画(两只共两次)——按需求保留
        if (impactTrigger != "FootBuckle") return;
        var test = FindAnyObjectByType<WrapStrapImpactTest>();
        if (test != null) test.NotifyFootBuckleReady();
    }

    /// <summary>从人身上拖下来（松手时不在工人身上）：脱下装备、送回粉色框槽位</summary>
    private void Unequip()
    {
        dragging = false;
        if (wornDragging == this) wornDragging = null;

        Transform slot = homeParent != null ? homeParent : transform.parent;

        // 成对装备（手套类）：库存本体还在槽位里 → 数量 +1 归入库存，自己回到待命状态
        DragConfig stock = FindStockBody(slot);
        if (stock != null)
        {
            transform.SetParent(slot, false);
            transform.localPosition = homePosition;
            equipped = false;
            if (col != null) col.enabled = false; // 入口由库存本体代表，避免两个物体重叠同时可抓
            stock.OnCloneReturned();
            gameObject.SetActive(false);
            return;
        }

        // 独立道具（帽子，或库存本体已被销毁）：自己回槽位重新变成可拖道具
        if (slot != null) transform.SetParent(slot, false);
        transform.localPosition = homePosition;
        transform.localScale = homeLocalScale;
        transform.localRotation = homeLocalRot;
        if (sr != null)
        {
            sr.sortingOrder = homeSortingOrder;
            sr.maskInteraction = SpriteMaskInteraction.VisibleInsideMask; // 回到粉色区恢复遮罩裁剪
        }
        if (col != null) col.enabled = true;
        equipped = false;
        DestroyStraps();
    }

    /// <summary>在槽位里找包含本对象的库存本体（装备用完被销毁时返回 null）</summary>
    private DragConfig FindStockBody(Transform slot)
    {
        // 穿戴体的 equipClones 被序列化成空数组(非 null)，只有真正的本体(Length>0)才跳过归队
        if (slot == null || (equipClones != null && equipClones.Length > 0)) return null;
        foreach (Transform child in slot)
        {
            if (child == transform) continue;
            DragConfig d = child.GetComponent<DragConfig>();
            if (d != null && d.equipClones != null && System.Array.IndexOf(d.equipClones, this) >= 0)
                return d;
        }
        return null;
    }

    /// <summary>库存模式本体：一个穿戴体回来了（数量 +1，用完状态回滚）</summary>
    public void OnCloneReturned()
    {
        if (equipClones == null || equipClones.Length == 0) return;
        equippedCount = Mathf.Max(0, equippedCount - 1);
        UpdateQuantityLabel();
        if (stockDepleted && equippedCount < equipClones.Length)
        {
            stockDepleted = false;
            if (col != null) col.enabled = true;
            if (sr != null) sr.enabled = true;
            gameObject.SetActive(true);
        }
    }

    private void CreateChinStraps(Transform target)
    {
        // 如果没指定点，就不画
        if (earPoint == null || strapFrontPoint == null || strapBackPoint == null) return;

        Transform oldF = target.Find("StrapFront"); if (oldF != null) Destroy(oldF.gameObject);
        Transform oldB = target.Find("StrapBack"); if (oldB != null) Destroy(oldB.gameObject);

        // 获取世界坐标，并统一 Z 轴保证在 2D 层面显示在人物前面
        Vector3 chinPos = earPoint.position;
        Vector3 frontPos = strapFrontPoint.position;
        Vector3 backPos = strapBackPoint.position;

        chinPos.z = transform.position.z - 0.01f;
        frontPos.z = chinPos.z;
        backPos.z = chinPos.z;

        SpriteRenderer targetSr = target.GetComponent<SpriteRenderer>() ?? target.GetComponentInChildren<SpriteRenderer>();
        int sortingOrder = targetSr != null ? targetSr.sortingOrder + 2 : 1;

        CreateStrap(target, "StrapFront", frontPos, chinPos, strapFrontPoint, earPoint, sortingOrder, targetSr);
        CreateStrap(target, "StrapBack", backPos, chinPos, strapBackPoint, earPoint, sortingOrder, targetSr);
    }

    private void CreateStrap(Transform parent, string strapName, Vector3 from, Vector3 to, Transform fromPoint, Transform toPoint, int sortingOrder, SpriteRenderer targetSr)
    {
        GameObject go = new GameObject(strapName);
        go.transform.SetParent(parent, true); 

        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true; 
        lr.positionCount = 2;
        // 起始为 0 长度（贴在帽子挂点上），随后由 ChinStrapFollower 慢慢长到耳朵
        lr.SetPosition(0, from);
        lr.SetPosition(1, strapGrowDuration > 0f ? from : to);
        
        lr.startWidth = strapThickness;
        lr.endWidth = strapThickness;
        lr.numCapVertices = 0; 
        
        lr.startColor = strapColor;
        lr.endColor = strapColor;
        
        lr.material = new Material(Shader.Find("Sprites/Default"));
        
        lr.sortingOrder = sortingOrder;
        if (targetSr != null) lr.sortingLayerID = targetSr.sortingLayerID;

        // 跟随帽子挂点/下巴点：工人走动或头部动画时帽带不会留在原地
        ChinStrapFollower follower = go.AddComponent<ChinStrapFollower>();
        follower.from = fromPoint;
        follower.to = toPoint;
        follower.worldZ = to.z;
        follower.growDuration = strapGrowDuration;
    }

    /// <summary>清理上次穿戴流程遗留在目标身上的帽带（防止重复装备/旧数据时叠线）</summary>
    private void CleanupStaleStraps()
    {
        DestroyStraps();
    }

    /// <summary>销毁目标身上的帽带线（仅限开了下颚带的道具，脱手套不会误删帽子的带子）</summary>
    private void DestroyStraps()
    {
        if (!createChinStrap) return;
        Transform target = GetTarget();
        if (target == null) return;
        Transform oldF = target.Find("StrapFront");
        Transform oldB = target.Find("StrapBack");
        if (oldF != null) Destroy(oldF.gameObject);
        if (oldB != null) Destroy(oldB.gameObject);
    }
    private Vector3 GetEquipAnchor(Transform target)
    {
        if (equipPoint != null) return equipPoint.position;
        if (!TryGetWorldBounds(target, out Bounds bounds)) return target.position;
        return new Vector3(Mathf.Lerp(bounds.min.x, bounds.max.x, headHorizontalRatio), Mathf.Lerp(bounds.min.y, bounds.max.y, headHeightRatio), transform.position.z);
    }

    private static bool TryGetWorldBounds(Transform target, out Bounds bounds)
    {
        SpriteRenderer renderer = target.GetComponent<SpriteRenderer>() ?? target.GetComponentInChildren<SpriteRenderer>();
        if (renderer == null) { bounds = default; return false; }
        bounds = renderer.bounds;
        return true;
    }

    private void ResolveTarget()
    {
        // 只做引用间同步；工人引用由 TaskbarBuilder 按道具定义直接连好，不再按名字/tag 查找
        if (targetTransform == null && equipTarget != null) targetTransform = equipTarget.transform;
        if (equipTarget == null && targetTransform != null) equipTarget = targetTransform.GetComponent<Collider2D>();
    }

    private bool IsPointerOnThis(Vector3 world)
    {
        if (col != null && col.enabled)
        {
            Collider2D[] hits = Physics2D.OverlapPointAll(world);
            foreach (Collider2D hit in hits) if (hit == col) return true;
        }
        if (sr != null)
        {
            Bounds bounds = sr.bounds;
            if (world.x >= bounds.min.x && world.x <= bounds.max.x && world.y >= bounds.min.y && world.y <= bounds.max.y) return true;
        }
        return false;
    }

    private Vector3 ScreenToWorld(Vector2 screenPosition)
    {
        Vector3 point = screenPosition;
        point.z = zCoord;
        return cam.ScreenToWorldPoint(point);
    }

    private void EnsureCollider()
    {
        col = GetComponent<Collider2D>();
        if (col != null) return;
        BoxCollider2D box = gameObject.AddComponent<BoxCollider2D>();
        SpriteRenderer renderer = GetComponent<SpriteRenderer>();
        if (renderer != null && renderer.sprite != null)
        {
            box.size = renderer.sprite.bounds.size;
            box.offset = renderer.sprite.bounds.center;
        }
        col = box;
    }

    // ---------- 数量标签（2→1→0，显示在手套上） ----------

    private void EnsureQuantityLabel()
    {
        if (labelGo != null || equipClones == null || equipClones.Length == 0) return;

        labelGo = new GameObject(name + "_Count");
        labelText = labelGo.AddComponent<TextMesh>();
        labelRenderer = labelGo.GetComponent<MeshRenderer>();

        Font font = null;
        try { font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { }
        if (font == null) { try { font = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch { } }
        if (font == null) { try { font = Font.CreateDynamicFontFromOSFont(new string[] { "Microsoft YaHei", "Arial" }, 48); } catch { } }
        if (font != null)
        {
            labelText.font = font;
            labelRenderer.sharedMaterial = font.material;
        }

        labelText.fontSize = 48;
        labelText.characterSize = 0.05f;
        labelText.anchor = TextAnchor.MiddleCenter;
        labelText.alignment = TextAlignment.Center;
        labelText.fontStyle = FontStyle.Bold;
        labelText.color = Color.white;
        labelText.text = (equipClones.Length - equippedCount).ToString();
    }

    private void UpdateQuantityLabel()
    {
        if (labelText != null && equipClones != null)
            labelText.text = Mathf.Max(0, equipClones.Length - equippedCount).ToString();
    }

    private void SyncQuantityLabel()
    {
        if (labelGo == null || sr == null) return;

        // 标签始终贴在手套（本体）上，并跟随拖拽时的层级变化
        Bounds b = sr.bounds;
        labelGo.transform.position = transform.position + Vector3.up * (b.size.y * 0.18f);
        if (labelRenderer != null) labelRenderer.sortingOrder = sr.sortingOrder + 1;

        // 数字不受 SpriteMask 影响（TextMesh 不吃遮罩），
        // 所以手动按粉色底板范围显隐：滑出粉色区域、或库存用完（底栏隐藏）时一起消失
        if (labelRenderer != null)
            labelRenderer.enabled = !stockDepleted && IsInsidePinkArea(labelGo.transform.position);

        // 文本网格按手套高度自适应（首次拿到有效 bounds 时缩放一次）
        if (!labelFitted && labelRenderer != null)
        {
            Bounds lb = labelRenderer.bounds;
            if (lb.size.y > 1e-6f && b.size.y > 1e-6f)
            {
                labelGo.transform.localScale *= (b.size.y * 0.5f) / lb.size.y;
                labelFitted = true;
            }
        }
    }

    /// <summary>点是否在粉色底板（task_board）范围内，用于数量标签跟随遮罩显隐</summary>
    private bool IsInsidePinkArea(Vector3 world)
    {
        if (pinkBoard == null)
        {
            GameObject tb = GameObject.Find("task_board");
            if (tb != null) pinkBoard = tb.GetComponent<SpriteRenderer>();
        }
        if (pinkBoard == null) return true;
        if (!pinkBoard.enabled) return false; // 底栏整体隐藏时标签也不显示

        Bounds b = pinkBoard.bounds;
        return world.x >= b.min.x && world.x <= b.max.x &&
               world.y >= b.min.y && world.y <= b.max.y;
    }

    /// <summary>
    /// 底栏隐藏（粉色框里已没有可拖动元素）时调用：销毁装备流程的遗留对象——
    /// 数量标签（挂在场景根上）和库存用完的本体图片。只影响本次运行，下次进播放恢复。
    /// </summary>
    public void DestroyDepletedLeftovers()
    {
        if (labelGo != null)
        {
            Destroy(labelGo);
            labelGo = null;
            labelText = null;
            labelRenderer = null;
        }
        // 库存模式本体：数量用完已停用（槽位留空），这里把遗留对象真正销毁
        if (stockDepleted) Destroy(gameObject);
    }
}
