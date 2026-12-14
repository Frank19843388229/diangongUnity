using UnityEngine;

/// <summary>
/// 让 2D 背景图适配任意屏幕比例：
/// 始终保持图片原始宽高比（不拉伸、不变形），并居中铺满摄像机视野。
/// 支持横竖屏切换、分辨率变化、正交/透视摄像机，以及摄像机移动。
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
[DefaultExecutionOrder(-100)] // 保证在其他脚本前执行
public class BackgroundFitter : MonoBehaviour
{
    public enum FitMode
    {
        [Tooltip("铺满屏幕：等比放大到完全覆盖屏幕，超出的部分被裁掉（推荐做背景）")]
        Cover = 0,

        [Tooltip("完整显示：等比缩小到完整放进屏幕，多余区域留空（不裁切图片）")]
        Contain = 1
    }

    [Tooltip("适配方式：Cover = 铺满并裁切，Contain = 完整显示并留边")]
    public FitMode fitMode = FitMode.Cover;

    [Tooltip("额外放大倍数，1 = 刚好铺满，1.05 = 多留 5% 余量防止边缘露白")]
    [Min(0.01f)]
    public float extraScale = 1f;

    [Tooltip("按固定正交尺寸计算视野（0 = 跟随相机当前值）。" +
             "相机可缩放/平移的场景填基准值，背景保持世界固定，不随缩放缩小或跳位")]
    [Min(0f)]
    public float fitOrthoSize = 0f;

    [Tooltip("是否跟随摄像机移动，让背景始终居中于视野")]
    public bool followCamera = true;

    [Tooltip("是否按像素对齐，减少背景移动时的抖动和摩尔纹")]
    public bool snapToPixel = true;

    [Header("锚点对齐（可选）")]
    [Tooltip("开启后不再简单居中，而是把图片内的锚点比例位置对齐到 anchorWorld；" +
             "位置会被夹紧在铺满屏幕的范围内，优先保证不露边")]
    public bool useAnchor = false;

    [Tooltip("图片内的锚点比例坐标（0~1，左下为原点），例如 (0.525, 0) = 横向 52.5%、底边")]
    public Vector2 anchorInImage = new Vector2(0.5f, 0.5f);

    [Tooltip("锚点要对齐到的世界坐标（只取 x/y）")]
    public Vector2 anchorWorld = Vector2.zero;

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
        // 摄像机可能稍后才生成，这里持续兜底获取
        if (cam == null)
        {
            cam = Camera.main;
            if (cam == null) return;
        }

        // 只在屏幕尺寸 / 摄像机视野变化时重新计算，节省性能
        if (lastWidth != Screen.width || lastHeight != Screen.height ||
            !Mathf.Approximately(lastOrthoSize, cam.orthographicSize) ||
            !Mathf.Approximately(lastAspect, cam.aspect))
        {
            Fit();
        }
    }

    [ContextMenu("立即适配背景")]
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
        Vector2 spriteSize = GetSpriteWorldSize();
        if (spriteSize.x <= 0f || spriteSize.y <= 0f) return;

        // 摄像机可视区域的世界尺寸
        GetCameraWorldSize(out float camWidth, out float camHeight);
        if (camWidth <= 0f || camHeight <= 0f) return;

        // 取 max = 铺满屏幕（裁掉超出部分）；取 min = 完整显示（可能留边）
        // 两者都只用一个缩放值，保证 X/Y 等比，图片不会被拉扁或拉长
        float scaleX = camWidth / spriteSize.x;
        float scaleY = camHeight / spriteSize.y;
        float scale = (fitMode == FitMode.Cover) ? Mathf.Max(scaleX, scaleY) : Mathf.Min(scaleX, scaleY);
        scale *= Mathf.Max(0.01f, extraScale);

        transform.localScale = new Vector3(scale, scale, 1f);

        if (!followCamera) return;

        Vector3 pos;
        if (useAnchor)
        {
            // 图片内锚点比例 → 相对轴心的本地偏移 → 世界偏移
            Vector3 bcenter = sr.sprite.bounds.center;
            Vector3 bsize = sr.sprite.bounds.size;
            Vector3 anchorLocal = new Vector3(
                bcenter.x + (anchorInImage.x - 0.5f) * bsize.x,
                bcenter.y + (anchorInImage.y - 0.5f) * bsize.y, 0f);
            Vector3 anchorOffset = transform.rotation * Vector3.Scale(anchorLocal, transform.localScale);

            pos = new Vector3(anchorWorld.x - anchorOffset.x, anchorWorld.y - anchorOffset.y, transform.position.z);

            // 夹紧：锚点对齐让位于铺满屏幕，任何比例下都不露边
            float halfW = bsize.x * scale * 0.5f;
            float halfH = bsize.y * scale * 0.5f;
            float camX = cam.transform.position.x, camY = cam.transform.position.y;
            float minX = camX + camWidth * 0.5f - halfW - anchorOffset.x;
            float maxX = camX - camWidth * 0.5f + halfW - anchorOffset.x;
            float minY = camY + camHeight * 0.5f - halfH - anchorOffset.y;
            float maxY = camY - camHeight * 0.5f + halfH - anchorOffset.y;
            pos.x = minX <= maxX ? Mathf.Clamp(pos.x, minX, maxX) : (minX + maxX) * 0.5f;
            pos.y = minY <= maxY ? Mathf.Clamp(pos.y, minY, maxY) : (minY + maxY) * 0.5f;
        }
        else
        {
            // 图片轴心不在中心时补偿偏移，保证图片中心对准摄像机中心
            Vector3 pivotOffset = transform.rotation * (sr.sprite.bounds.center * scale);
            pos = cam.transform.position - pivotOffset;
            pos.z = transform.position.z; // 保持原来的 z，避免前后层级变化
        }

        if (snapToPixel && cam.orthographic)
        {
            float unitsPerPixel = cam.orthographicSize * 2f / Mathf.Max(1, Screen.height);
            pos.x = Mathf.Round(pos.x / unitsPerPixel) * unitsPerPixel;
            pos.y = Mathf.Round(pos.y / unitsPerPixel) * unitsPerPixel;
        }

        transform.position = pos;
    }

    private Vector2 GetSpriteWorldSize()
    {
        // Sliced / Tiled 模式以 SpriteRenderer.size 为准，Simple 模式用图片原始尺寸
        if (sr.drawMode == SpriteDrawMode.Sliced || sr.drawMode == SpriteDrawMode.Tiled)
            return sr.size;

        return sr.sprite.bounds.size;
    }

    private void GetCameraWorldSize(out float width, out float height)
    {
        if (cam.orthographic)
        {
            float ortho = fitOrthoSize > 0f ? fitOrthoSize : cam.orthographicSize;
            height = ortho * 2f;
            width = height * cam.aspect;
        }
        else
        {
            // 透视摄像机：取图片所在深度处的可视高度
            float distance = Vector3.Dot(transform.position - cam.transform.position, cam.transform.forward);
            distance = Mathf.Max(distance, cam.nearClipPlane + 0.01f);
            height = 2f * distance * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            width = height * cam.aspect;
        }
    }
}
