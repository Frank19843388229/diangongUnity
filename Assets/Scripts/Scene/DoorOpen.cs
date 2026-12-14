using UnityEngine;

/// <summary>
/// 开门动画：人物走到门口附近时，门以合页为轴做“向侧面打开”的收缩动画，
/// 全程保持合页边位置不动。挂在门（door_0）上使用。
/// </summary>
[DisallowMultipleComponent]
public class DoorOpen : MonoBehaviour
{
    [Header("触发")]
    [Tooltip("触发者（留空自动找卡通工人侧面_0）")]
    public Transform trigger;

    [Tooltip("触发距离：触发者与门中心的水平距离小于该值时开门")]
    public float openDistance = 1.6f;

    [Header("动画")]
    [Tooltip("开门时长（秒）")]
    public float duration = 0.6f;

    [Tooltip("门打开后保留的宽度比例（0=完全收拢）")]
    [Range(0f, 1f)] public float minScaleRatio = 0.02f;

    [Tooltip("合页在哪一侧：true=左边固定（门向左侧开）")]
    public bool hingeOnLeft = true;

    [Tooltip("开门前的小延迟（秒）")]
    public float delay = 0.15f;

    private SpriteRenderer sr;
    private bool triggered;
    private bool opening;
    private bool finished;
    private float wait;
    private float t;

    private float hingeWorldX;
    private float halfWidth;      // 开门前（世界）门的一半宽度
    private Vector3 localPos0;     // 开门前（关闭）的 localPosition，避免 y/z 被动
    private Vector3 startLocalScale;

    private Transform parentTf;
    private float parentWorldScaleX;

    private bool ready;

    /// <summary>是否已触发开门</summary>
    public bool IsTriggered => triggered;

    /// <summary>开门动画是否已播完</summary>
    public bool IsFinished => finished;

    private void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        if (trigger == null)
        {
            GameObject w = GameObject.Find("卡通工人侧面_0");
            if (w != null) trigger = w.transform;
        }
    }

    private void Start()
    {
        startLocalScale = transform.localScale;
        localPos0 = transform.localPosition;
        parentTf = transform.parent;
        parentWorldScaleX = parentTf != null ? Mathf.Abs(parentTf.lossyScale.x) : 1f;

        if (sr != null && sr.sprite != null)
        {
            Bounds b = sr.bounds;
            hingeWorldX = hingeOnLeft ? b.min.x : b.max.x;
            halfWidth = b.extents.x;
            ready = true;
        }
    }

    private void Update()
    {
        if (finished || !ready) return;

        // 等人物走到门口附近再开门
        if (!triggered)
        {
            if (trigger == null) return;
            if (Mathf.Abs(trigger.position.x - transform.position.x) > openDistance) return;
            triggered = true;
        }

        // 限制单帧步进，避免偶发的大卡顿让动画一帧跳完
        float dt = Mathf.Min(Time.deltaTime, 0.05f);

        if (!opening)
        {
            if (wait < delay) { wait += dt; return; }
            opening = true;
        }

        t += dt / Mathf.Max(0.01f, duration);
        float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
        float s = Mathf.Lerp(1f, minScaleRatio, k);   // s=1 关闭，s<1 开

        // 合页在一边时门以该边收缩：
        // 左合页：中心向左移动；右合页：中心向右移动
        // 关闭→当前的世界中心位移，最后要换算回 localPosition 写回（父物体 scale 影响世界/局部）
        float deltaWorld = hingeOnLeft ? halfWidth * (s - 1f) : halfWidth * (1f - s);
        Vector3 lp = localPos0;
        lp.x += deltaWorld / parentWorldScaleX;
        transform.localPosition = lp;

        Vector3 sc = startLocalScale;
        sc.x = startLocalScale.x * s;
        transform.localScale = sc;

        if (t >= 1f)
        {
            t = 1f;
            finished = true;
        }
    }
}
