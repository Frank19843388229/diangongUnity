using UnityEngine;

/// <summary>
/// 云朵随机飘动：用 Perlin 噪声让云在原位附近缓慢随机游走（水平/垂直范围可调），
/// 噪声按启动时刻归零，进入播放时不会跳变；只改本地坐标，天空背景移动/缩放时依然跟随。
/// 挂在云朵节点（云朵_x_0）上使用。
/// </summary>
[DisallowMultipleComponent]
public class CloudDrift : MonoBehaviour
{
    [Tooltip("水平游走范围（相对原位的半径，本地单位）")]
    [Min(0f)] public float horizontalRange = 1.2f;

    [Tooltip("垂直游走范围（相对原位的半径，本地单位）")]
    [Min(0f)] public float verticalRange = 0.3f;

    [Tooltip("游走速度（噪声时间缩放，越大动得越快）")]
    [Min(0f)] public float speed = 0.08f;

    private Vector3 home;
    private float seedX;
    private float seedY;
    private float baseNoiseX;
    private float baseNoiseY;

    private void Awake()
    {
        home = transform.localPosition;
        seedX = Random.value * 1000f;
        seedY = Random.value * 1000f;
        baseNoiseX = Mathf.PerlinNoise(seedX, 0f);
        baseNoiseY = Mathf.PerlinNoise(seedY, 0f);
    }

    private void Update()
    {
        if (speed <= 0f) return;

        float t = Time.time * speed;
        float nx = Mathf.PerlinNoise(seedX, t) - baseNoiseX;
        float ny = Mathf.PerlinNoise(seedY, t) - baseNoiseY;

        transform.localPosition = home + new Vector3(nx * 2f * horizontalRange, ny * 2f * verticalRange, 0f);
    }
}
