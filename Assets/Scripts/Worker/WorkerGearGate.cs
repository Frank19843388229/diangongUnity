using UnityEngine;

/// <summary>
/// 工人“穿齐所有装备后才开始走动”的门控。
/// 装备被戴到工人身上后会被挂到工人节点下，并由 DragConfig 在装备流程里停用自身，
/// 这里统计这种“已穿戴”的装备数量，达到 requiredGear 才让 WorkerWalkRig 进入走路姿态。
/// </summary>
[DisallowMultipleComponent]
public class WorkerGearGate : MonoBehaviour
{
    [Tooltip("工人走路步态（留空自动取本物体上的 WorkerWalkRig）")]
    public WorkerWalkRig walkRig;

    [Tooltip("出发门槛目录（留空自动在场景里找 TaskbarCatalog；找到后下面的数量由目录自动计算，加/减道具无需手改）")]
    public TaskbarCatalog catalog;

    [Tooltip("需要穿戴的装备总数（仅在场景里找不到 TaskbarCatalog 时作为兜底生效）")]
    public int requiredGear = 3;

    /// <summary>是否已经穿齐装备（穿齐后才会走动）</summary>
    public bool IsGearComplete => started;
    public int PreparedCount => preparedGear.Count;
    public int RequiredGear => requiredGear;

    private bool started;

    // 只增不减：已备齐的道具即使随后被底栏隐藏时清理销毁，计数也不回退
    private readonly System.Collections.Generic.HashSet<Object> preparedGear = new System.Collections.Generic.HashSet<Object>();

    private void Awake()
    {
        if (walkRig == null) walkRig = GetComponent<WorkerWalkRig>();
        if (catalog == null) catalog = FindObjectOfType<TaskbarCatalog>();
        // 数量 = 目录里所有“计入门槛”的道具数量之和（帽 1 + 手套 2 = 3）
        if (catalog != null) requiredGear = catalog.ComputeRequiredGear();
    }

    private void Start()
    {
        // 放在 Start：等 WorkerWalkRig.Awake 按自身设置初始化完，再强制进入待机，
        // 这样不会去改你调好的 Walk On Start 等参数，运行时仍然先待机、穿齐才走
        if (walkRig != null) walkRig.SetWalking(false);
    }

    private void Update()
    {
        if (started) return;

        CollectPreparedGear();
        TryStart();
    }

    /// <summary>道具确认备齐时立即登记（如 TapCollectItem 确认后同帧就会被底栏隐藏销毁，
    /// 等下一帧 Update 扫描可能永远数不到它），不依赖脚本执行顺序。</summary>
    public void RegisterPrepared(Object gear)
    {
        if (started || gear == null) return;
        preparedGear.Add(gear);
        TryStart();
    }

    private void TryStart()
    {
        if (preparedGear.Count >= requiredGear)
        {
            started = true;
            if (walkRig != null) walkRig.SetWalking(true);
        }
    }

    /// <summary>把新备齐的装备记入集合：穿戴在工人身上的 + 点一下"已拿"的收集道具（如脚扣）</summary>
    private void CollectPreparedGear()
    {
        foreach (DragConfig d in GetComponentsInChildren<DragConfig>(true))
        {
            if (d == null) continue;
            if (d.countsTowardGate && d.gameObject.activeInHierarchy && d.IsEquipped) preparedGear.Add(d);
        }
        // 收集道具留在底栏（不在工人身上），全场景统计已拿的
        foreach (TapCollectItem t in FindObjectsOfType<TapCollectItem>(true))
        {
            if (t == null) continue;
            if (t.countsTowardGate && t.IsCollected) preparedGear.Add(t);
        }
    }
}
