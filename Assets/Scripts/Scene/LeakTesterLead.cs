using UnityEngine;

/// <summary>
/// 漏保测试仪的可拖拽测试线：一端固定在测试仪出线孔，另一端（接线夹）可拖动，
/// 导线实时跟随并自然下垂。红/黑两根各挂一个。
/// </summary>
[DisallowMultipleComponent]
public class LeakTesterLead : MonoBehaviour
{
    [Tooltip("固定在测试仪上的出线孔")]
    public Transform fixedEnd;

    [Tooltip("可拖动的接线夹（挂 ProbeDrag2D 的子物体）")]
    public Transform movableEnd;

    [Tooltip("导线颜色（红/黑）")]
    public Color color = Color.red;

    [Tooltip("线宽（世界单位）")]
    public float thickness = 0.1f;

    [Tooltip("曲线分段数")]
    [Range(6, 64)] public int segments = 32;

    [Tooltip("离开出线孔后向下垂的距离")]
    public float startSag = 0.5f;

    [Tooltip("接线夹前的下垂距离")]
    public float endSag = 0.25f;

    [Tooltip("离开出线孔后的横向偏移")]
    public float startSideways = 0f;

    [Tooltip("渲染层级：高于漏保/测试仪(0)、低于表笔(10)")]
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
        if (line.sharedMaterial == null)
            line.material = new Material(Shader.Find("Sprites/Default"));

        points = new Vector3[segments];
    }

    void LateUpdate()
    {
        if (line == null) return;
        if (fixedEnd == null || movableEnd == null) { line.enabled = false; return; }
        line.enabled = true;

        // 三次贝塞尔：出线孔 → 向下垂 → 从接线夹下方回勾 → 接线夹
        Vector3 p0 = fixedEnd.position;
        Vector3 p3 = movableEnd.position;
        Vector3 p1 = p0 + new Vector3(startSideways, -startSag, 0f);
        Vector3 p2 = p3 + new Vector3(0f, -endSag, 0f);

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
