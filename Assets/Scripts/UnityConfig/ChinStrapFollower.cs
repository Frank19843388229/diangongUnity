using UnityEngine;

/// <summary>
/// 帽带跟随 + 生长：LineRenderer 每帧把两端点贴到指定的两个 Transform 上，
/// 这样工人走动、头部动画时帽带不会留在原地；
/// 同时戴上帽子后，帽带会从帽子上的挂点缓慢“长”到耳朵。
/// 挂在下颚带物体（StrapFront / StrapBack）上。
/// </summary>
public class ChinStrapFollower : MonoBehaviour
{
    [Tooltip("起点（帽子上的前/后挂点）")]
    public Transform from;

    [Tooltip("终点（耳朵/下巴点）")]
    public Transform to;

    [Tooltip("固定渲染用的世界 Z（避免被人物挡住或穿到背景后面）")]
    public float worldZ = float.NaN;

    [Tooltip("从帽子挂点缓慢长到耳朵的时长（秒），0 = 立刻连好")]
    public float growDuration = 1.2f;

    [Tooltip("生长曲线：让两端更柔和（SmoothStep）")]
    public bool smoothGrowth = true;

    private LineRenderer line;
    private float elapsed;
    private bool grown;

    /// <summary>是否已经长到耳朵</summary>
    public bool IsGrown => grown;

    private void Awake()
    {
        line = GetComponent<LineRenderer>();
    }

    private void LateUpdate()
    {
        if (line == null || from == null || to == null) return;

        Vector3 a = from.position;
        Vector3 b = to.position;

        if (!grown)
        {
            if (growDuration <= 0f)
            {
                grown = true;
            }
            else
            {
                // 限制单帧步进，避免大卡顿让帽带一帧就长完
                elapsed += Mathf.Min(Time.deltaTime, 0.05f);
                float k = Mathf.Clamp01(elapsed / growDuration);
                float e = smoothGrowth ? Mathf.SmoothStep(0f, 1f, k) : k;
                b = Vector3.Lerp(a, b, e);   // 末端从挂点慢慢走向耳朵
                if (k >= 1f) grown = true;
            }
        }

        if (!float.IsNaN(worldZ))
        {
            a.z = worldZ;
            b.z = worldZ;
        }

        line.SetPosition(0, a);
        line.SetPosition(1, b);
    }
}
