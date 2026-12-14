using UnityEngine;
using UnityEngine.InputSystem;

public class ManualConveyor2D : MonoBehaviour
{
    [Header("拖拽设置")]
    public float dragSpeed = 1f;          
    public float smoothTime = 0.1f;       
    
    [Header("边界限制")]
    public float minX = -5f;              
    public float maxX = 5f;               

    [Header("防冲突设置")]
    [Tooltip("可留空：会自动检测指针下的 DragConfig（帽子/手套）。也可以把它们的 Collider2D 拖进来，点到了就不滑动底栏")]
    public Collider2D[] itemColliders; 

    private float targetX;                
    private float velocityX = 0f;         
    private bool isDragging;
    private bool isHoldingItem; // 标记：是不是抓到了物品
    private float dragStartMouseX;
    private float dragStartContentX;
    private Camera cam;
    private bool scrollbarDragging;

    /// <summary>TaskbarCatalog sets the actual scroll range from the mask and the visible slots.</summary>
    public void SetScrollbarBounds(float leftX, float rightX)
    {
        minX = Mathf.Min(leftX, rightX);
        maxX = Mathf.Max(leftX, rightX);
        targetX = Mathf.Clamp(targetX, minX, maxX);
    }

    /// <summary>Keep the scrollbar as the source of truth while its thumb is being dragged.</summary>
    public void SetScrollbarDragging(bool dragging, float contentX)
    {
        if (dragging)
        {
            scrollbarDragging = true;
            isDragging = false;
            targetX = Mathf.Clamp(contentX, minX, maxX);
            velocityX = 0f;
            return;
        }

        if (!scrollbarDragging) return;
        scrollbarDragging = false;
        targetX = Mathf.Clamp(contentX, minX, maxX);
        velocityX = 0f;
    }

    public void ResetScrollPosition(float localX)
    {
        scrollbarDragging = false;
        isDragging = false;
        targetX = localX;
        velocityX = 0f;
        transform.localPosition = new Vector3(localX, transform.localPosition.y, transform.localPosition.z);
    }

    void Start()
    {
        targetX = transform.localPosition.x;
    }

    void Update()
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) return;

        if (scrollbarDragging)
        {
            if (PointerCompat.ReleasedThisFrame || PointerCompat.Canceled)
            {
                SetScrollbarDragging(false, transform.localPosition.x);
            }
            else
            {
                transform.localPosition = new Vector3(targetX, transform.localPosition.y, transform.localPosition.z);
                return;
            }
        }

        // 1. 按下（触摸或鼠标左键）
        if (PointerCompat.PressedThisFrame && !TaskbarCatalog.IsPointerOverScrollbar(PointerCompat.Screen))
        {
            Vector3 pointerWorldPos = ScreenToWorld(PointerCompat.Screen);

            // 检查指针下面有没有你的帽子/手套
            isHoldingItem = IsPointerOverItem(pointerWorldPos);

            // 如果按在了道具上，就坚决不让底栏滑动！
            if (isHoldingItem)
            {
                isDragging = false;
            }
            else
            {
                isDragging = true;
                dragStartMouseX = PointerCompat.Screen.x;
                dragStartContentX = targetX;
            }
        }

        // 2. 拖拽中
        if (isDragging && PointerCompat.Held)
        {
            float deltaX = PointerCompat.Screen.x - dragStartMouseX;
            float newX = dragStartContentX + (deltaX * dragSpeed * 0.01f);
            targetX = Mathf.Clamp(newX, minX, maxX);
        }

        // 3. 松开（触摸抬起/取消）
        if (PointerCompat.ReleasedThisFrame)
        {
            isDragging = false;
        }

        // 3.5 可见槽位全用完时自动滑向下一个还有道具的槽位
        if (!isDragging && !scrollbarDragging) AutoAdvance();

        // 4. 应用平滑移动
        if (!isDragging)
        {
            float currentX = Mathf.SmoothDamp(transform.localPosition.x, targetX, ref velocityX, smoothTime);
            transform.localPosition = new Vector3(currentX, transform.localPosition.y, transform.localPosition.z);
        }
        else
        {
            transform.localPosition = new Vector3(targetX, transform.localPosition.y, transform.localPosition.z);
        }
    }

    /// <summary>屏幕坐标转世界坐标：z 取底栏所在平面，透视相机下也能点准</summary>
    private Vector3 ScreenToWorld(Vector2 screen)
    {
        Vector3 point = screen;
        point.z = cam.WorldToScreenPoint(transform.position).z;
        return cam.ScreenToWorldPoint(point);
    }

    /// <summary>
    /// 指针下是否有可拖拽道具：先查 Inspector 里配的 itemColliders（可留空），
    /// 再自动检测该点所有碰撞体上挂的 DragConfig（帽子/手套通用），
    /// 这样即使 itemColliders 没配，拖道具时底栏也不会跟着滚动。
    /// </summary>
    private bool IsPointerOverItem(Vector3 mouseWorldPos)
    {
        if (itemColliders != null)
        {
            foreach (var col in itemColliders)
            {
                if (col != null && col.OverlapPoint(mouseWorldPos)) return true;
            }
        }

        Collider2D[] hits = Physics2D.OverlapPointAll(mouseWorldPos);
        foreach (var hit in hits)
        {
            if (hit != null && (hit.GetComponentInParent<DragConfig>() != null || hit.GetComponentInParent<TapCollectItem>() != null)) return true;
        }
        return false;
    }

    /// <summary>
    /// 窗口里没有"整块可见"的可用槽位、但别处还有带道具的槽位时，
    /// 把离窗口中心最近的可用槽位平滑滑到窗口中央，免得用户手动拖底栏找道具。
    /// 只露一半的槽位不算"看得见"：否则中央槽位用完后下一个道具卡在窗口边缘，容易被漏拿。
    /// </summary>
    private void AutoAdvance()
    {
        SpriteMask mask = GetComponentInParent<SpriteMask>();
        if (mask == null) return;
        Bounds mb = mask.bounds;

        bool anyVisibleUsable = false;
        Transform next = null;
        float nextDist = float.MaxValue;
        foreach (var s in GetComponentsInChildren<Transform>(true))
        {
            if (!s.name.StartsWith("Square") || !s.gameObject.activeSelf) continue;
            if (!HasUsable(s)) continue;
            float wx = s.position.x;
            var sr = s.GetComponent<SpriteRenderer>();
            float halfW = sr != null ? sr.bounds.size.x * 0.5f : 0f;
            if (wx - halfW >= mb.min.x && wx + halfW <= mb.max.x)
            {
                anyVisibleUsable = true;
            }
            else
            {
                // 还没整块进窗口：选离窗口中心最近的一个（左右都可能），滑过去
                float dist = Mathf.Abs(wx - mb.center.x);
                if (dist < nextDist) { nextDist = dist; next = s; }
            }
        }
        // 窗口里已经没有整块可见的可用道具、但别处还有：把最近的那个滑到窗口中央
        if (anyVisibleUsable || next == null) return;

        // localPosition.x 换算成世界位移要乘父级 lossyScale（自身 lossyScale 含 localScale，会算错倍率）
        Transform parent = transform.parent;
        float scale = parent != null ? parent.lossyScale.x : transform.lossyScale.x;
        if (scale <= 0f) return;
        float dLocal = (mb.center.x - next.position.x) / scale;
        targetX = Mathf.Clamp(transform.localPosition.x + dLocal, minX, maxX);
    }

    /// <summary>槽位里是否还有可交互道具（可拖库存 / 待拿收集）</summary>
    private static bool HasUsable(Transform slot)
    {
        foreach (var d in slot.GetComponentsInChildren<DragConfig>(true)) if (d != null && d.IsDraggable) return true;
        foreach (var t in slot.GetComponentsInChildren<TapCollectItem>(true)) if (t != null && t.IsPending) return true;
        return false;
    }
}
