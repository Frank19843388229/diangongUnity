using UnityEngine;

/// <summary>
/// 可拖拽导线的公共实现（LeakTesterLead / ProbeLeadWire 共用）：
/// 根据两端 Transform 每帧用三次贝塞尔曲线重绘一条自然下垂的 LineRenderer。
/// 子类只负责提供两端点与偏移量、以及自己的序列化字段名。
/// </summary>
public abstract class BezierLeadLine : MonoBehaviour
{
    [Tooltip("导线颜色（红/黑）")]
    public Color color = Color.red;

    [Tooltip("线宽（世界单位）")]
    public float thickness = 0.1f;

    [Tooltip("曲线分段数")]
    [Range(6, 64)] public int segments = 32;

    [Tooltip("离开起点后向下垂的距离")]
    public float startSag = 0.5f;

    [Tooltip("到达终点前的下垂距离")]
    public float endSag = 0.25f;

    [Tooltip("渲染层级：高于仪表(0)、低于表笔(10)")]
    public int sortingOrder = 5;

    protected LineRenderer line;
    protected Vector3[] points;

    /// <summary>曲线起点（固定端），返回 null 表示隐藏导线。</summary>
    protected abstract Vector3? StartPoint();
    /// <summary>曲线终点（可拖动端），返回 null 表示隐藏导线。</summary>
    protected abstract Vector3? EndPoint();
    /// <summary>起点控制点相对起点的偏移（横向、纵向）。</summary>
    protected virtual Vector3 StartControlOffset() { return new Vector3(0f, -startSag, 0f); }
    /// <summary>终点控制点相对终点的偏移（横向、纵向）。</summary>
    protected virtual Vector3 EndControlOffset() { return new Vector3(0f, -endSag, 0f); }

    protected virtual void Awake()
    {
        Build();
    }

    protected virtual void OnValidate()
    {
        if (line != null)
        {
            line.startWidth = line.endWidth = thickness;
            line.startColor = line.endColor = color;
            line.sortingOrder = sortingOrder;
        }
    }

    protected void Build()
    {
        line = GetComponent<LineRenderer>();
        if (line == null) line = gameObject.AddComponent<LineRenderer>();

        line.useWorldSpace = true;
        line.positionCount = segments;
        line.startWidth = line.endWidth = thickness;
        line.numCapVertices = 8;
        line.numCornerVertices = 4;
        line.alignment = LineAlignment.View;
        line.textureMode = LineTextureMode.Stretch;
        line.startColor = line.endColor = color;
        line.sortingOrder = sortingOrder;
        Shader shader = Shader.Find("Sprites/Default");
        if (line.sharedMaterial == null || line.sharedMaterial.shader != shader)
            line.material = new Material(shader);

        points = new Vector3[segments];
    }

    protected virtual void LateUpdate()
    {
        if (line == null) return;
        Vector3? a = StartPoint();
        Vector3? b = EndPoint();
        if (!a.HasValue || !b.HasValue) { line.enabled = false; return; }
        line.enabled = true;

        Vector3 p0 = a.Value;
        Vector3 p3 = b.Value;
        Vector3 p1 = p0 + StartControlOffset();
        Vector3 p2 = p3 + EndControlOffset();

        float z = p0.z;
        p0.z = p1.z = p2.z = p3.z = z;

        for (int i = 0; i < segments; i++)
        {
            float t = i / (float)(segments - 1);
            float u = 1f - t;
            points[i] = u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * p3;
        }
        line.SetPositions(points);
    }
}
