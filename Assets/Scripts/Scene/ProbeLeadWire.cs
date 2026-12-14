using UnityEngine;

/// <summary>
/// 表笔导线：从表笔尾部的出线口拉一条下垂的曲线到万用表插孔（COM / VΩ）。
/// 表笔被拖动时导线实时跟随，看起来就是插在表上的一支真表笔。
/// </summary>
[DisallowMultipleComponent]
public class ProbeLeadWire : MonoBehaviour
{
    [Tooltip("表笔上的出线口（子物体），留空则用表笔自身")]
    public Transform wireEnd;

    [Tooltip("万用表上的插孔位置")]
    public Transform socket;

    [Tooltip("导线颜色（红表笔配红，黑表笔配黑）")]
    public Color color = Color.red;

    [Tooltip("线宽（世界单位）")]
    public float thickness = 0.075f;

    [Tooltip("曲线分段数")]
    [Range(6, 64)] public int segments = 28;

    [Tooltip("离开表笔后向下垂的距离")]
    public float startSag = 0.55f;

    [Tooltip("接近插孔前的下垂距离")]
    public float endSag = 1.0f;

    [Tooltip("渲染层级：低于表笔(10)、高于万用表(0)")]
    public int sortingOrder = 5;

    LineRenderer line;
    Vector3[] points;

    void Awake()
    {
        Build();
    }

    void OnValidate()
    {
        if (line != null)
        {
            line.startWidth = line.endWidth = thickness;
            line.startColor = line.endColor = color;
            line.sortingOrder = sortingOrder;
        }
    }

    void Build()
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
        line.material = new Material(Shader.Find("Sprites/Default"));

        points = new Vector3[segments];
    }

    void LateUpdate()
    {
        if (line == null) return;

        Transform a = wireEnd != null ? wireEnd : transform;
        if (socket == null) { line.enabled = false; return; }
        line.enabled = true;

        // 三次贝塞尔：出线口 → 向下垂 → 从插孔下方回勾 → 插孔
        Vector3 p0 = a.position;
        Vector3 p3 = socket.position;
        Vector3 p1 = p0 + new Vector3(-0.35f, -startSag, 0f);
        Vector3 p2 = p3 + new Vector3(0.85f, -endSag, 0f);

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
