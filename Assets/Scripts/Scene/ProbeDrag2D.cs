using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 表笔的简单拖拽：按住就跟着手指/鼠标走，松手停在原地。
/// 与 TapInspectDrag 的区别：不放大、不压暗背景，专门给万用表红黑表笔这种"对碰测试"用。
/// </summary>
[DisallowMultipleComponent]
public class ProbeDrag2D : MonoBehaviour
{
    [Tooltip("表笔尖端（子物体），红黑表笔是否接触就按它俩的距离算")]
    public Transform tip;

    [Tooltip("拖动时的渲染层级")]
    public int dragSortingOrder = 40;

    [Tooltip("贴边留白（世界单位）")]
    public float edgePadding = 0.15f;

    [Tooltip("最小触控直径（像素），小线夹也保持可点击")]
    public float minimumHitDiameterPixels = 44f;

    [Tooltip("由外部流程置位：为 true 时暂时不能拖动（如漏电测试进行中禁止触碰接线）")]
    public bool dragLocked;

    /// <summary>尖端：红黑表笔接触判定取这个点</summary>
    public Transform Tip => tip != null ? tip : transform;

    /// <summary>是否正在被拖动</summary>
    public bool IsDragging { get; private set; }

    /// <summary>有表笔正在被拖动时，场景平移等全局输入应让路</summary>
    public static bool AnyDragging { get; private set; }

    // 按下当帧仲裁：重叠处只允许一支表笔被抓住（按显示层级取最上面那支），
    // 否则两支会同时平移相同位移，永远胶在一起分不开。
    static readonly List<ProbeDrag2D> all = new List<ProbeDrag2D>();
    static int pressFrame = -1;
    static ProbeDrag2D pressWinner;

    Camera cam;
    Collider2D col;
    SpriteRenderer sr;
    int homeOrder;
    float zCoord;
    Vector3 offset;
    Vector3 homePosition;
    Quaternion homeRotation;

    void Awake()
    {
        cam = Camera.main;
        sr = GetComponent<SpriteRenderer>();
        col = GetComponent<Collider2D>();
        homeOrder = sr != null ? sr.sortingOrder : 0;
        homePosition = transform.position;
        homeRotation = transform.rotation;
    }

    /// <summary>重置回场景开场位置（供场景重置面板调用）</summary>
    public void ResetToHome()
    {
        if (IsDragging) End();
        transform.position = homePosition;
        transform.rotation = homeRotation;
        offset = Vector3.zero;
        if (sr != null) sr.sortingOrder = homeOrder;
    }

    void Update()
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) return;

        // 流程锁定：正在拖的也立刻松手，锁住期间不响应任何按下
        if (dragLocked)
        {
            if (IsDragging) End();
            pressWinner = ReferenceEquals(pressWinner, this) ? null : pressWinner;
            return;
        }

        ResolvePress();

        if (!IsDragging)
        {
            if (ReferenceEquals(pressWinner, this)) Begin();
            return;
        }

        if (PointerCompat.Held)
        {
            Vector3 world = ScreenToWorld(PointerCompat.Screen);
            Vector3 target = world + offset;
            target.z = transform.position.z;
            transform.position = target;
            KeepOnScreen();
            offset = transform.position - world;
            offset.z = 0f;
        }

        if (PointerCompat.ReleasedThisFrame || PointerCompat.Canceled) End();
    }

    static bool CanInteract()
    {
        return !InteractionLock.Locked && !TaskbarCatalog.IsPointerOverScrollbar(PointerCompat.Screen);
    }

    /// <summary>本实例当前是否允许交互（含流程锁）</summary>
    bool CanInteractThis()
    {
        return !dragLocked && CanInteract();
    }

    void Begin()
    {
        zCoord = cam.WorldToScreenPoint(transform.position).z;
        offset = transform.position - ScreenToWorld(PointerCompat.Screen);
        offset.z = 0f;
        if (sr != null) sr.sortingOrder = dragSortingOrder;
        IsDragging = true;
        AnyDragging = true;
    }

    void End()
    {
        IsDragging = false;
        AnyDragging = false;
        if (sr != null) sr.sortingOrder = homeOrder;
    }

    /// <summary>每帧只仲裁一次按下事件，重叠区只选中一支（显示层级最上面的那支）</summary>
    static void ResolvePress()
    {
        if (pressFrame == Time.frameCount) return;
        pressFrame = Time.frameCount;
        pressWinner = null;
        if (!PointerCompat.PressedThisFrame) return;

        ProbeDrag2D best = null;
        int bestOrder = int.MinValue;
        for (int i = 0; i < all.Count; i++)
        {
            var p = all[i];
            if (p == null || !p.isActiveAndEnabled || !p.CanInteractThis()) continue;
            if (!p.IsPointerOnThis(p.ScreenToWorld(PointerCompat.Screen))) continue;
            int o = p.sr != null ? p.sr.sortingOrder : 0;
            if (best == null || o > bestOrder) { best = p; bestOrder = o; }
        }
        pressWinner = best;
    }

    void OnEnable() { all.Add(this); }

    void OnDisable()
    {
        all.Remove(this);
        AnyDragging = false;
    }

    /// <summary>整支表笔不许拖出屏幕（按贴图包围盒留白）</summary>
    void KeepOnScreen()
    {
        if (sr == null || sr.sprite == null) return;

        float d = Mathf.Abs(cam.transform.position.z - transform.position.z);
        Vector3 bl = cam.ViewportToWorldPoint(new Vector3(0f, 0f, d));
        Vector3 tr = cam.ViewportToWorldPoint(new Vector3(1f, 1f, d));

        Bounds b = sr.bounds;
        float dx = 0f, dy = 0f;
        if (b.min.x < bl.x + edgePadding) dx = bl.x + edgePadding - b.min.x;
        else if (b.max.x > tr.x - edgePadding) dx = tr.x - edgePadding - b.max.x;
        if (b.min.y < bl.y + edgePadding) dy = bl.y + edgePadding - b.min.y;
        else if (b.max.y > tr.y - edgePadding) dy = tr.y - edgePadding - b.max.y;

        if (dx != 0f || dy != 0f) transform.position += new Vector3(dx, dy, 0f);
    }

    bool IsPointerOnThis(Vector3 world)
    {
        float unitsPerPixel = cam != null ? cam.orthographicSize * 2f / Mathf.Max(1, Screen.height) : 0f;
        float touchRadius = Mathf.Max(0f, minimumHitDiameterPixels * 0.5f * unitsPerPixel);
        if (touchRadius > 0f && Vector2.Distance(world, transform.position) <= touchRadius) return true;

        if (col != null && col.enabled)
            foreach (Collider2D hit in Physics2D.OverlapPointAll(world))
                if (hit == col) return true;

        if (sr == null) return false;
        Bounds b = sr.bounds;
        return world.x >= b.min.x && world.x <= b.max.x && world.y >= b.min.y && world.y <= b.max.y;
    }

    Vector3 ScreenToWorld(Vector2 screen)
    {
        Vector3 p = screen;
        p.z = zCoord > 0f ? zCoord : cam.WorldToScreenPoint(transform.position).z;
        return cam.ScreenToWorldPoint(p);
    }
}
