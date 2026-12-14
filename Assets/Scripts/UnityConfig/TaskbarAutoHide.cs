using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 底栏里没有任何“还需要拖动”的道具时，隐藏整条粉色底栏
/// （粉色底板、白方块、库存道具、遮罩一起隐藏）；出现可拖道具时自动恢复。
/// 挂在粉色底板 task_board 上使用。
/// </summary>
[DisallowMultipleComponent]
public class TaskbarAutoHide : MonoBehaviour
{
    private readonly List<SpriteRenderer> sprites = new List<SpriteRenderer>();
    private readonly List<SpriteMask> masks = new List<SpriteMask>();
    private readonly List<Collider2D> colliders = new List<Collider2D>();

    private bool hidden;
    private DoorPortalTransfer transfer;

    private void Awake()
    {
        Collect();
        transfer = FindFirstObjectByType<DoorPortalTransfer>();
    }

    /// <summary>收集底栏下所有需要跟随显隐的渲染/碰撞组件（含未激活对象）</summary>
    private void Collect()
    {
        sprites.Clear();
        masks.Clear();
        colliders.Clear();

        foreach (SpriteRenderer r in GetComponentsInChildren<SpriteRenderer>(true)) sprites.Add(r);
        foreach (SpriteMask m in GetComponentsInChildren<SpriteMask>(true)) masks.Add(m);
        foreach (Collider2D c in GetComponentsInChildren<Collider2D>(true)) colliders.Add(c);
    }

    private void LateUpdate()
    {
        // 室外（蓝天白云）是下一幕舞台：道具即使全部穿戴/收集完，粉色框也保持显示
        bool shouldHide = !HasDraggableItem() && (transfer == null || !transfer.IsOutdoor);
        if (shouldHide == hidden) return;

        hidden = shouldHide;

        // 每次状态切换重新收集：装备走的道具已经不在底栏下，不能跟着一起隐藏
        Collect();

        foreach (SpriteRenderer r in sprites) if (r != null) r.enabled = !shouldHide;
        foreach (SpriteMask m in masks) if (m != null) m.enabled = !shouldHide;
        foreach (Collider2D c in colliders) if (c != null) c.enabled = !shouldHide;

        // 隐藏的这一刻：粉色框里已无可拖道具，把装备遗留的库存图片/数量标签真正销毁
        if (shouldHide) DestroyDepletedLeftovers();
    }

    /// <summary>销毁库存遗留（本体图片 + 数量标签），交给每个 DragConfig 自己处理</summary>
    private void DestroyDepletedLeftovers()
    {
        foreach (DragConfig d in GetComponentsInChildren<DragConfig>(true))
            if (d != null) d.DestroyDepletedLeftovers();
        foreach (TapCollectItem t in GetComponentsInChildren<TapCollectItem>(true))
            if (t != null) t.DestroyDepletedLeftovers();
    }

    /// <summary>底栏里是否还有可拖动的道具</summary>
    private bool HasDraggableItem()
    {
        // 有穿戴中的装备正被抓着 → 底栏保持出现，给“拖回来放回槽位”一个可见目标
        if (DragConfig.IsWornItemDragged) return true;

        foreach (DragConfig d in GetComponentsInChildren<DragConfig>(true))
        {
            if (d == null) continue;
            if (d.IsDraggable) return true;
        }
        // 还有点一下没拿的收集道具（如脚扣）→ 底栏保持出现；
        // 全场景查：正被拿到屏幕中央查看的道具暂时不在底栏下，也不能触发隐藏（否则会销毁其它已拿道具）
        foreach (TapCollectItem t in FindObjectsByType<TapCollectItem>(FindObjectsInactive.Include))
        {
            if (t == null) continue;
            if (t.IsPending) return true;
        }
        return false;
    }
}
