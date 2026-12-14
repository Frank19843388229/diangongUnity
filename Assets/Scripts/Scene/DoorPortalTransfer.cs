using UnityEngine;

/// <summary>
/// 过门传送：工人走到门口、且门的开门动画播完之后，
/// 带着工人和主相机一起平滑滑到草地（室外）区域，避免瞬移硬切。
/// 相机只在 X 轴上缓入缓出滑动；滑动期间工人同步平移到屏幕右侧的落点
/// （世界坐标上仍是向左走进草地，与走路朝向一致），并播放走路姿态。
/// 挂在工人（卡通工人侧面_0）上，与 WorkerWalkToDoor、DoorOpen 配合使用。
/// </summary>
[DisallowMultipleComponent]
public class DoorPortalTransfer : MonoBehaviour
{
    [Header("前置条件")]
    [Tooltip("走到门口的控制（留空自动取本物体上的 WorkerWalkToDoor）")]
    public WorkerWalkToDoor walkToDoor;

    [Tooltip("门的开门动画（留空自动找 door_0 上的 DoorOpen）")]
    public DoorOpen doorOpen;

    [Tooltip("到门口后等门动画的最长时间（秒）；超时（动画没被触发）也照常传送，避免卡死")]
    public float maxDoorWait = 3f;

    [Header("目标")]
    [Tooltip("草地背景（留空自动找 草地露珠_去水印_0），取其视觉中心作为相机落点")]
    public Transform grass;

    [Tooltip("主相机（留空自动取 Camera.main）")]
    public Camera mainCamera;

    [Tooltip("相机落点在草地中心基础上的额外横向偏移（0 = 正对草地中心）")]
    public float cameraXOffset;

    [Header("工人落点")]
    [Tooltip("传送后工人精灵右边缘所在的屏幕水平位置（0~1 视口比例）；0.97 = 紧贴最右侧留一点边")]
    [Range(0f, 1f)] public float workerScreenX = 0.97f;

    [Tooltip("滑动期间播放走路姿态（世界坐标上他正走进草地，结束时站定）")]
    public bool walkDuringSlide = true;

    [Header("滑动")]
    [Tooltip("相机滑到草地的时长（秒）；0 = 直接瞬移")]
    [Min(0f)] public float slideDuration = 1f;

    [Tooltip("门动画播完后再停顿一下才开始滑动（秒）")]
    [Min(0f)] public float startDelay = 0.15f;

    private bool started;      // 已开始等待/滑动流程
    private bool sliding;      // 正在滑动
    private bool done;         // 全部完成
    private float arrivedTime; // 走到门口的时刻
    private float slideStart;  // 开始滑动的时刻

    private float fromX;       // 滑动起点相机 x
    private float toX;         // 滑动终点相机 x
    private float workerFromX; // 工人起点 x
    private float workerToX;   // 工人终点 x

    private WorkerWalkRig walkRig;

    /// <summary>是否已离开房间进入室外（滑动中或已到位），供底栏等 UI 判断场景</summary>
    public bool IsOutdoor => sliding || done;

    private void Awake()
    {
        if (walkToDoor == null) walkToDoor = GetComponent<WorkerWalkToDoor>();
        if (walkRig == null) walkRig = GetComponent<WorkerWalkRig>();

        if (doorOpen == null)
        {
            GameObject d = GameObject.Find("door_0");
            if (d != null) doorOpen = d.GetComponent<DoorOpen>();
        }

        if (grass == null)
        {
            GameObject g = GameObject.Find("草地露珠_去水印_0");
            if (g != null) grass = g.transform;
        }

        if (mainCamera == null) mainCamera = Camera.main;
    }

    private void Update()
    {
        if (done) return;

        if (sliding)
        {
            UpdateSlide();
            return;
        }

        // 还没走到门口
        if (walkToDoor == null || !walkToDoor.Arrived) return;

        if (arrivedTime == 0f) arrivedTime = Time.time;

        // 走到门口后等门动画播完（动画没触发时按超时兜底）
        if (doorOpen != null && !doorOpen.IsFinished)
        {
            if (Time.time - arrivedTime < maxDoorWait) return;
        }

        if (!started)
        {
            started = true;
            slideStart = Time.time + startDelay;
        }

        if (Time.time < slideStart) return;

        BeginSlide();
    }

    /// <summary>算好起终点，开始滑动（时长为 0 时直接到位）。</summary>
    private void BeginSlide()
    {
        if (mainCamera == null || grass == null)
        {
            Debug.LogWarning("[DoorPortalTransfer] 缺少相机或草地引用，跳过传送。", this);
            done = true;
            InteractionLock.Unlock();
            return;
        }

        SpriteRenderer sr = grass.GetComponent<SpriteRenderer>();
        float targetX = (sr != null && sr.sprite != null) ? sr.bounds.center.x : grass.position.x;
        targetX += cameraXOffset;

        Transform camTf = mainCamera.transform;
        fromX = camTf.position.x;
        toX = targetX;

        // 工人终点：让他的精灵右边缘落在屏幕 workerScreenX 处（相对最终相机中心）
        float halfW = mainCamera.orthographicSize * mainCamera.aspect;
        float desiredRightEdge = toX + (workerScreenX - 0.5f) * 2f * halfW;
        float spriteRightOffset = GetWorkerVisualRightEdge() - transform.position.x;
        workerFromX = transform.position.x;
        workerToX = desiredRightEdge - spriteRightOffset;

        if (Mathf.Abs(toX - fromX) < 0.0001f || slideDuration <= 0f)
        {
            ApplySlide(1f);
            done = true;
            InteractionLock.Unlock();
            return;
        }

        if (walkDuringSlide && walkRig != null) walkRig.SetWalking(true);

        sliding = true;
        slideStart = Time.time;
    }

    /// <summary>按缓入缓出推进滑动。</summary>
    private void UpdateSlide()
    {
        float t = Mathf.Clamp01((Time.time - slideStart) / slideDuration);
        ApplySlide(Mathf.SmoothStep(0f, 1f, t));

        if (t >= 1f)
        {
            sliding = false;
            done = true;
            InteractionLock.Unlock(); // 出发流程（走向门+转场）结束，恢复底栏点击
            if (walkRig != null) walkRig.SetWalking(false);
        }
    }

    /// <summary>把相机和工人都设到进度 k（0~1）对应的位置。</summary>
    private void ApplySlide(float k)
    {
        Transform camTf = mainCamera.transform;

        Vector3 p = camTf.position;
        p.x = Mathf.LerpUnclamped(fromX, toX, k);
        camTf.position = p;

        // 每帧直接写世界坐标：工人是相机子物体时不会被相机拖着跑，非子物体时同样成立
        Vector3 wp = transform.position;
        wp.x = Mathf.LerpUnclamped(workerFromX, workerToX, k);
        transform.position = wp;
    }

    /// <summary>工人所有可见精灵的最右端（世界 x）；没有可见精灵时退回自身位置。</summary>
    private float GetWorkerVisualRightEdge()
    {
        bool any = false;
        float max = float.MinValue;

        foreach (SpriteRenderer r in GetComponentsInChildren<SpriteRenderer>(false))
        {
            if (r == null || !r.enabled || r.sprite == null || r.color.a <= 0.001f) continue;
            float e = r.bounds.max.x;
            if (!any || e > max) { max = e; any = true; }
        }

        return any ? max : transform.position.x;
    }
}
