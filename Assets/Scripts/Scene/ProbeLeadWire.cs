using UnityEngine;

/// <summary>
/// 表笔导线：从表笔尾部的出线口拉一条下垂的曲线到万用表插孔（COM / VΩ）。
/// 表笔被拖动时导线实时跟随，看起来就是插在表上的一支真表笔。曲线绘制逻辑在 BezierLeadLine。
/// </summary>
[DisallowMultipleComponent]
public class ProbeLeadWire : BezierLeadLine
{
    [Tooltip("表笔上的出线口（子物体），留空则用表笔自身")]
    public Transform wireEnd;

    [Tooltip("万用表上的插孔位置")]
    public Transform socket;

    protected override Vector3? StartPoint()
    {
        return wireEnd != null ? wireEnd.position : transform.position;
    }

    protected override Vector3? EndPoint()
    {
        return socket != null ? socket.position : (Vector3?)null;
    }

    protected override Vector3 StartControlOffset()
    {
        return new Vector3(-0.35f, -startSag, 0f);
    }

    protected override Vector3 EndControlOffset()
    {
        return new Vector3(0.85f, -endSag, 0f);
    }
}
