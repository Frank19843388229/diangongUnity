using UnityEngine;

/// <summary>
/// 装备穿齐后，工人自动从当前站位走到门口。
/// 走到门前 stopDistance 处停下，并退出走路姿态站定。
/// 挂在工人（卡通工人侧面_0）上使用。
/// </summary>
[DisallowMultipleComponent]
public class WorkerWalkToDoor : MonoBehaviour
{
    [Header("目标")]
    [Tooltip("目标门（留空自动找 door_0）")]
    public Transform door;

    [Header("行走参数")]
    [Tooltip("走路速度（世界单位/秒）")]
    public float speed = 1.2f;

    [Tooltip("停在门前多远的位置")]
    public float stopDistance = 0.8f;

    [Tooltip("到达门口后退出走路姿态（站定）")]
    public bool stopWalkOnArrive = true;

    [Header("引用（留空自动取本物体上的组件）")]
    public WorkerGearGate gearGate;
    public WorkerWalkRig walkRig;

    private bool started;
    private bool arrived;
    private float targetX;

    /// <summary>是否已经开始走向门口</summary>
    public bool IsStarted => started;

    /// <summary>是否已经走到门口停下</summary>
    public bool Arrived => arrived;

    private void Awake()
    {
        if (gearGate == null) gearGate = GetComponent<WorkerGearGate>();
        if (walkRig == null) walkRig = GetComponent<WorkerWalkRig>();
        if (door == null)
        {
            GameObject d = GameObject.Find("door_0");
            if (d != null) door = d.transform;
        }
    }

    private void Update()
    {
        if (arrived) return;

        // 穿齐装备后才开始走
        if (!started)
        {
            if (gearGate != null && !gearGate.IsGearComplete) return;
            if (door == null) return;

            started = true;
            InteractionLock.Lock(); // 出发流程开始：直到过门转场结束都禁用底栏点击
            // 从工人当前所在的一侧靠近门口，停在门前 stopDistance 处
            float side = Mathf.Sign(transform.position.x - door.position.x);
            if (side == 0f) side = 1f;
            targetX = door.position.x + side * stopDistance;
        }

        Vector3 pos = transform.position;
        pos.x = Mathf.MoveTowards(pos.x, targetX, speed * Time.deltaTime);
        transform.position = pos;

        if (Mathf.Abs(pos.x - targetX) < 0.001f)
        {
            arrived = true;
            if (stopWalkOnArrive && walkRig != null) walkRig.SetWalking(false);
            // 锁交给 DoorPortalTransfer 在转场结束时解；没有转场组件时这里自己解
            if (GetComponent<DoorPortalTransfer>() == null) InteractionLock.Unlock();
        }
    }
}
