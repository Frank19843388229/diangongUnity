using UnityEngine;

/// <summary>
/// 让现有背景图按屏幕比例拉伸铺满（可非等比），用于天空整屏 + 草地底部条带的组合。
/// 与 BackgroundFitter 的等比铺满不同：这里 X/Y 独立缩放，保证草地始终是底部一条而不被拉成整屏。
/// keepLeftOfRoom：背景保持在 center（室外固定位置），但其右边缘绝不越过房间视野左边缘——
/// 窄屏时室外离房间远、不会把门等房间物件带进室外画面；宽屏时自动左移避免在房间里露出室外条带。
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
[DefaultExecutionOrder(-95)]
public class BackgroundScreenFit : MonoBehaviour
{
    public enum HeightFit
    {
        [Tooltip("整屏高度：图片铺满整个屏幕高度（适合天空）")]
        Full = 0,

        [Tooltip("底部条带：图片只占屏幕底部 bandFraction 比例的高度（适合草地）")]
        BottomBand = 1
    }

    [Tooltip("高度适配方式：Full=整屏，BottomBand=底部条带")]
    public HeightFit heightFit = HeightFit.Full;

    [Tooltip("BottomBand 模式下条带占屏幕高度的比例（0~1）")]
    [Range(0.01f, 1f)] public float bandFraction = 0.22f;

    [Tooltip("背景自身期望的固定中心世界坐标（室外区域位置）")]
    public Vector2 center = new Vector2(-20.85f, 0f);

    [Tooltip("限制背景右边缘不越过房间视野左边缘，避免宽屏时室外条带露进房间")]
    public bool keepLeftOfRoom = true;

    [Tooltip("房间中心世界坐标（摄像机主位置），用于计算房间视野左边缘")]
    public Vector2 roomCenter = Vector2.zero;

    [Tooltip("额外放大倍数，1=刚好铺满，1.02=多留 2% 余量防止边缘露白")]
    [Min(1f)] public float extraScale = 1.02f;

    private SpriteRenderer sr;
    private Camera cam;
    private int lastWidth, lastHeight;
    private float lastOrthoSize, lastAspect;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        cam = Camera.main;
    }

    void OnEnable() { Fit(); }

    void Update()
    {
        if (cam == null)
        {
            cam = Camera.main;
            if (cam == null) return;
        }

        if (lastWidth != Screen.width || lastHeight != Screen.height ||
            !Mathf.Approximately(lastOrthoSize, cam.orthographicSize) ||
            !Mathf.Approximately(lastAspect, cam.aspect))
        {
            Fit();
        }
    }

    [ContextMenu("立即适配")]
    public void Fit()
    {
        if (sr == null) sr = GetComponent<SpriteRenderer>();
        if (cam == null) cam = Camera.main;
        if (sr == null || sr.sprite == null || cam == null) return;

        lastWidth = Screen.width;
        lastHeight = Screen.height;
        lastOrthoSize = cam.orthographicSize;
        lastAspect = cam.aspect;

        Vector2 size = sr.sprite.bounds.size;
        if (size.x <= 0f || size.y <= 0f) return;

        float viewH, viewW;
        if (cam.orthographic)
        {
            viewH = cam.orthographicSize * 2f;
        }
        else
        {
            float distance = Mathf.Max(0.01f, Vector3.Dot(transform.position - cam.transform.position, cam.transform.forward));
            viewH = 2f * distance * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        }
        viewW = viewH * cam.aspect;
        if (viewW <= 0f || viewH <= 0f) return;

        float w = viewW * extraScale;
        float h = (heightFit == HeightFit.Full ? viewH : viewH * bandFraction) * extraScale;

        // 横向：取固定中心与“房间左侧相邻位置”中更靠左者，
        // 保证右边缘不越过房间视野左边缘（宽屏不露进房间），窄屏仍停在固定室外位置。
        float cx = center.x;
        if (keepLeftOfRoom)
            cx = Mathf.Min(center.x, roomCenter.x - viewW * 0.5f - w * 0.5f);
        float cy = center.y;

        float sx = w / size.x;
        float sy = h / size.y;
        transform.localScale = new Vector3(sx, sy, 1f);

        // 轴心补偿：保证图片几何中心对准目标中心
        // Full 居中于 cy；BottomBand 底边向下超出屏幕边缘 extraScale 余量，避免底部露白
        Vector3 bc = sr.sprite.bounds.center;
        float centerY = heightFit == HeightFit.Full ? cy : (cy - viewH * 0.5f * extraScale) + h * 0.5f;
        float px = cx - bc.x * sx;
        float py = centerY - bc.y * sy;
        transform.position = new Vector3(px, py, transform.position.z);
    }
}