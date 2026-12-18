using UnityEngine;

namespace Diangong.Tools
{
    /// <summary>
    /// 尖嘴钳 2D 开合绑定。
    /// 层级要求：ArmA、ArmB、PivotCap 都与根节点重合；
    /// 三张图使用同一个转轴像素作为 Sprite Pivot。
    /// </summary>
    [DisallowMultipleComponent]
    public class PliersRig2D : MonoBehaviour
    {
        [Header("钳身节点")]
        [Tooltip("A：上方手柄 + 下方钳口")]
        public Transform armA;

        [Tooltip("B：下方手柄 + 上方钳口")]
        public Transform armB;

        [Tooltip("可选：中心转轴/铆钉盖，不随钳身旋转")]
        public Transform pivotCap;

        [Header("开合参数")]
        [Range(0f, 1f)]
        [Tooltip("0 = 闭合，1 = 完全张开。可直接给 AnimationClip 做曲线。")]
        public float openAmount;

        [Tooltip("单侧最大旋转角度；两侧会按相反方向旋转。")]
        public float maxOpenAngle = 10f;

        [Tooltip("A 件开合方向。若实际方向反了，把本值改成 -1。")]
        public float signA = 1f;

        [Tooltip("B 件开合方向，通常与 A 相反。")]
        public float signB = -1f;

        [Header("代码驱动")]
        public bool codeDriven = true;
        public bool drivePose = true;
        public float openSpeed = 8f;

        float targetOpenAmount;
        float openVelocity;

        public bool IsOpen => targetOpenAmount > 0.5f;

        void Awake()
        {
            targetOpenAmount = openAmount;
            if (drivePose)
                ApplyPose();
        }

        void Update()
        {
            if (!codeDriven)
                return;

            openAmount = Mathf.SmoothDamp(
                openAmount,
                targetOpenAmount,
                ref openVelocity,
                1f / Mathf.Max(0.01f, openSpeed));

            if (Mathf.Abs(openAmount - targetOpenAmount) < 0.0005f)
                openAmount = targetOpenAmount;

            if (drivePose)
                ApplyPose();
        }

        /// <summary>直接设置开合量，不使用平滑。</summary>
        public void SetOpenImmediate(float amount)
        {
            openAmount = targetOpenAmount = Mathf.Clamp01(amount);
            openVelocity = 0f;
            if (drivePose)
                ApplyPose();
        }

        /// <summary>代码驱动：张开。</summary>
        public void Open()
        {
            targetOpenAmount = 1f;
        }

        /// <summary>代码驱动：闭合。</summary>
        public void Close()
        {
            targetOpenAmount = 0f;
        }

        /// <summary>代码驱动：在张开/闭合之间切换。</summary>
        public void Toggle()
        {
            if (targetOpenAmount > 0.5f)
                Close();
            else
                Open();
        }

        /// <summary>供动画事件或外部脚本设置 0~1 开合量。</summary>
        public void SetNormalizedOpen(float amount)
        {
            if (codeDriven)
                targetOpenAmount = Mathf.Clamp01(amount);
            else
            {
                openAmount = Mathf.Clamp01(amount);
                ApplyPose();
            }
        }

        void LateUpdate()
        {
            // AnimationClip 直接写 openAmount 时，也能保证旋转被刷新。
            // 若直接动画子节点 Transform，则关闭 Drive Pose，避免脚本覆盖曲线。
            if (!codeDriven && drivePose)
                ApplyPose();
        }

        void ApplyPose()
        {
            float angleA = openAmount * maxOpenAngle * signA;
            float angleB = openAmount * maxOpenAngle * signB;

            if (armA != null)
                armA.localRotation = Quaternion.Euler(0f, 0f, angleA);

            if (armB != null)
                armB.localRotation = Quaternion.Euler(0f, 0f, angleB);
        }

#if UNITY_EDITOR
        void Reset()
        {
            AutoFindChildren();
        }

        void OnValidate()
        {
            maxOpenAngle = Mathf.Max(0f, maxOpenAngle);
            openAmount = Mathf.Clamp01(openAmount);
            if (drivePose)
                ApplyPose();
        }

        [ContextMenu("自动查找子节点")]
        public void AutoFindChildren()
        {
            armA = FindChildByName(transform, "钳身A", "A", "ArmA");
            armB = FindChildByName(transform, "钳身B", "B", "ArmB");
            pivotCap = FindChildByName(transform, "转轴", "转轴盘", "铆钉", "Pivot");
        }

        static Transform FindChildByName(Transform root, params string[] keys)
        {
            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                string n = child.name;
                for (int k = 0; k < keys.Length; k++)
                {
                    if (n.Contains(keys[k]))
                        return child;
                }
            }
            return null;
        }
#endif
    }
}
