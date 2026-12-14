using UnityEngine;

/// <summary>
/// 侧视 2D 工人走路步态驱动（路线 A：枢轴分层）。
/// 只驱动各关节枢轴的旋转与躯干起伏，根节点的水平位移由外部业务控制。
/// 把角色各部位枢轴拖入对应字段即可；未赋值的枢轴会被静默跳过。
/// </summary>
public class WorkerWalkRig : MonoBehaviour
{
    public enum Pose
    {
        Idle,
        Walk
    }

    [Header("枢轴引用")]
    [Tooltip("躯干枢轴")] public Transform body;
    [Tooltip("头枢轴（脖颈处）")] public Transform head;
    [Tooltip("远侧手臂枢轴（肩）")] public Transform armFar;
    [Tooltip("近侧手臂枢轴（肩）")] public Transform armNear;
    [Tooltip("远侧腿枢轴（髋）")] public Transform legFar;
    [Tooltip("近侧腿枢轴（髋）")] public Transform legNear;

    [Header("启动设置")]
    [Tooltip("进入播放模式后立刻开始走路步态；不勾选则保持待机（只有呼吸起伏）")]
    public bool walkOnStart = true;

    [Header("步态参数")]
    [Tooltip("每秒完整步态周期数")]
    public float walkFrequency = 1.6f;
    [Tooltip("腿部摆幅（度，绕髋枢轴）")]
    public float legSwing = 22f;
    [Tooltip("手臂摆幅（度，绕肩枢轴）")]
    public float armSwing = 16f;
    [Tooltip("躯干上下起伏（世界单位）")]
    public float bodyBob = 0.05f;
    [Tooltip("走路时躯干前倾（度）")]
    public float bodyLean = 4f;
    [Tooltip("远侧肢体幅度衰减 0~1")]
    [Range(0f, 1f)] public float farLimbDamping = 0.5f;
    [Tooltip("待机呼吸起伏（世界单位）")]
    public float idleBreath = 0.015f;

    public Pose Current { get; private set; }

    private float phase;
    private Vector3 idleBodyPos;
    private bool hasIdleBase;

    private void Awake()
    {
        if (body != null)
        {
            idleBodyPos = body.localPosition;
            hasIdleBase = true;
        }

        if (walkOnStart) SetWalking(true);
    }

    /// <summary>切换走路 / 待机姿态。退出走路时立即复位到待机基准。</summary>
    public void SetWalking(bool on)
    {
        Current = on ? Pose.Walk : Pose.Idle;
        if (!on) ResetPose();
    }

    private void Update()
    {
        if (Current == Pose.Walk)
        {
            phase += Time.deltaTime * Mathf.PI * 2f * walkFrequency;
            ApplyWalkPose();
        }
        else
        {
            ApplyIdlePose();
        }
    }

    /// <summary>走路循环：双腿反相摆动，手臂与同侧腿反相，躯干随步伐上下起伏。</summary>
    private void ApplyWalkPose()
    {
        float s = Mathf.Sin(phase);
        float c = Mathf.Cos(phase);

        SetZ(legNear, s * legSwing);
        SetZ(legFar, -s * legSwing * farLimbDamping);

        SetZ(armNear, -s * armSwing);
        SetZ(armFar, s * armSwing * farLimbDamping);

        if (body != null)
        {
            float bob = Mathf.Abs(c) * bodyBob;
            body.localPosition = hasIdleBase
                ? idleBodyPos + new Vector3(0f, bob, 0f)
                : new Vector3(0f, bob, 0f);
            SetZ(body, bodyLean);
        }

        if (head != null) SetZ(head, -bodyLean * 0.5f);
    }

    /// <summary>待机：四肢归位，躯干做小幅呼吸起伏。</summary>
    private void ApplyIdlePose()
    {
        float breath = Mathf.Sin(Time.time * 1.8f) * idleBreath;

        SetZ(legNear, 0f);
        SetZ(legFar, 0f);
        SetZ(armNear, 0f);
        SetZ(armFar, 0f);

        if (body != null)
        {
            body.localPosition = hasIdleBase
                ? idleBodyPos + new Vector3(0f, breath, 0f)
                : new Vector3(0f, breath, 0f);
            SetZ(body, 0f);
        }

        if (head != null) SetZ(head, 0f);
    }

    /// <summary>把所有枢轴复位到基准旋转，躯干回到基准位置。</summary>
    public void ResetPose()
    {
        SetZ(legNear, 0f);
        SetZ(legFar, 0f);
        SetZ(armNear, 0f);
        SetZ(armFar, 0f);

        if (body != null)
        {
            body.localPosition = hasIdleBase ? idleBodyPos : Vector3.zero;
            SetZ(body, 0f);
        }

        if (head != null) SetZ(head, 0f);
    }

    private static void SetZ(Transform tr, float deg)
    {
        if (tr == null) return;
        tr.localRotation = Quaternion.Euler(0f, 0f, deg);
    }
}
