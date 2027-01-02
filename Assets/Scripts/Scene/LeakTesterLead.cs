using UnityEngine;

/// <summary>
/// 漏保测试仪的可拖拽测试线：一端固定在测试仪出线孔，另一端（接线夹）可拖动，
/// 导线实时跟随并自然下垂。红/黑两根各挂一个。曲线绘制逻辑在 BezierLeadLine。
/// </summary>
[DisallowMultipleComponent]
public class LeakTesterLead : BezierLeadLine
{
    [Tooltip("固定在测试仪上的出线孔")]
    public Transform fixedEnd;

    [Tooltip("可拖动的接线夹（挂 ProbeDrag2D 的子物体）")]
    public Transform movableEnd;

    [Tooltip("离开出线孔后的横向偏移")]
    public float startSideways = 0f;

    protected override Vector3? StartPoint()
    {
        return fixedEnd != null ? fixedEnd.position : (Vector3?)null;
    }

    protected override Vector3? EndPoint()
    {
        return movableEnd != null ? movableEnd.position : (Vector3?)null;
    }

    protected override Vector3 StartControlOffset()
    {
        return new Vector3(startSideways, -startSag, 0f);
    }

    protected override Vector3 EndControlOffset()
    {
        return new Vector3(0f, -endSag, 0f);
    }
}
