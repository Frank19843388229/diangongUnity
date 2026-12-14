using UnityEngine;

/// <summary>
/// 横向拼贴背景条带适配（多张相同背景图并排铺满屏幕）：
/// 所有拼贴图共用同一个 Cover 缩放（等比、不变形），第一张对齐基准视野中心，
/// 后续每张紧跟前一张右边缘（间距 = 缩放后图宽），任意屏幕比例下都不露边、
/// 不出现接缝错位或重影。按固定正交尺寸（fitOrthoSize）计算，缩放/平移相机时保持世界固定。
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
[DefaultExecutionOrder(-100)] // 与 BackgroundFitter 一致，先于其他脚本执行
public class BackgroundStripFitter : MonoBehaviour
{
    [Tooltip("条带中的所有背景图（按从左到右顺序，第一张通常填自身）。留空则只适配自身")]
    public SpriteRenderer[] copies;

    [Tooltip("按固定正交尺寸计算基准视野（0 = 跟随相机当前值）。可缩放/平移的场景填基准值，背景保持世界固定")]
    [Min(0f)]
    public float fitOrthoSize = 5f;

    [Tooltip("额外放大余量。拼贴模式建议保持 1：大于 1 会让相邻图重叠错位；如需防边缘露白请改用单图 BackgroundFitter")]
    [Min(1f)]
    public float extraScale = 1f;

    [Tooltip("条带锚点：第一张图的中心对齐到的世界坐标（只取 x/y）")]
    public Vector2 stripCenter = new Vector2(0f, 0f);

    private SpriteRenderer sr;
    private Camera cam;
    private int lastWidth, lastHeight;
    private float lastOrthoSize, lastAspect;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        cam = Camera.main;
    }

    void OnEnable()
    {
        Fit();
    }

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

    [ContextMenu("立即适配条带")]
    public void Fit()
    {
        if (sr == null) sr = GetComponent<SpriteRenderer>();
        if (cam == null) cam = Camera.main;
        if (sr == null || sr.sprite == null || cam == null) return;

        lastWidth = Screen.width;
        lastHeight = Screen.height;
        lastOrthoSize = cam.orthographicSize;
        lastAspect = cam.aspect;

        // 背景图片的世界尺寸（未缩放）
        Vector2 size = sr.sprite.bounds.size;
        if (size.x <= 0f || size.y <= 0f) return;

        // 基准视野的世界尺寸
        float viewH;
        if (cam.orthographic)
        {
            float ortho = fitOrthoSize > 0f ? fitOrthoSize : cam.orthographicSize;
            viewH = ortho * 2f;
        }
        else
        {
            float distance = Vector3.Dot(transform.position - cam.transform.position, cam.transform.forward);
            distance = Mathf.Max(distance, cam.nearClipPlane + 0.01f);
            viewH = 2f * distance * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        }
        float viewW = viewH * cam.aspect;
        if (viewW <= 0f || viewH <= 0f) return;

        // Cover：等比放大到完全覆盖基准视野（与 BackgroundFitter 同一套公式）
        float scale = Mathf.Max(viewW / size.x, viewH / size.y) * Mathf.Max(1f, extraScale);
        float width = size.x * scale; // 缩放后的图宽 = 拼贴间距

        if (copies == null || copies.Length == 0) copies = new[] { sr };

        Vector3 bc = sr.sprite.bounds.center; // 轴心不在中心时补偿，保证几何中心落在目标点
        for (int i = 0; i < copies.Length; i++)
        {
            var c = copies[i];
            if (c == null || c.sprite == null) continue;

            c.transform.localScale = new Vector3(scale, scale, 1f);

            Vector3 p = c.transform.position;
            p.x = stripCenter.x + width * i - bc.x * scale;
            p.y = stripCenter.y - bc.y * scale;
            // z 保持每张自己的值，避免改变前后层级
            c.transform.position = p;
        }
    }
}
