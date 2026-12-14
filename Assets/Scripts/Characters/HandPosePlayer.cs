// ---------------------------------------------------------------------------
// HandPosePlayer.cs
// 作用：原生 2D 手部姿态播放器。仅通过 Transform 枢轴层级做「旋转 + 纵向压扁」，
//       在张开与松握两种姿态间插值，不依赖 Spine / 2D Animation 蒙皮。
// 依赖：Hand_Rig.prefab（由 Assets/Editor/HandNativeSetup.cs 生成），
//       12 个同名子节点，且各 Sprite 枢轴位于关节处。
// ---------------------------------------------------------------------------

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Diangong.Hands
{
    /// <summary>单根手指关节的抓握参数。</summary>
    [System.Serializable]
    public struct JointPose
    {
        public string bone;        // 节点名，如 index_p
        public float rot;          // 绕 Z 轴旋转角（度，正 = 屏幕逆时针）
        public float scaleY;       // 纵向缩放（<1 表示透视缩短）
        public float offsetYpx;    // 图像坐标下移位移（像素，向下为正）
    }

    /// <summary>
    /// 手部姿态播放器：0 = 五指张开，1 = 松握。
    /// 用法：<c>yield return hand.Grip(0.18f);</c> / <c>yield return hand.Release(0.18f);</c>
    /// </summary>
    [DisallowMultipleComponent]
    public class HandPosePlayer : MonoBehaviour
    {
        [Header("换算")]
        [Tooltip("Sprite 的 Pixels Per Unit，需与导入设置一致")]
        public float pixelsPerUnit = 100f;

        [Header("姿态参数（默认即松握）")]
        [Tooltip("张开 -> 松握 时各关节的目标参数")]
        public JointPose[] gripPose =
        {
            new JointPose { bone = "index_p",  rot = -3f, scaleY = 0.60f, offsetYpx = 22f },
            new JointPose { bone = "middle_p", rot =  0f, scaleY = 0.62f, offsetYpx = 22f },
            new JointPose { bone = "ring_p",   rot =  3f, scaleY = 0.60f, offsetYpx = 22f },
            new JointPose { bone = "index_d",  rot = -4f, scaleY = 0.62f, offsetYpx =  0f },
            new JointPose { bone = "middle_d", rot =  0f, scaleY = 0.64f, offsetYpx =  0f },
            new JointPose { bone = "ring_d",   rot =  4f, scaleY = 0.62f, offsetYpx =  0f },
            // 小指近节只是贴掌缘的楔形切片、拇指近节为对角带状，均不参与形变
            new JointPose { bone = "pinky_p",  rot =  0f, scaleY = 1.00f, offsetYpx =  0f },
            new JointPose { bone = "pinky_d",  rot =  3f, scaleY = 0.72f, offsetYpx =  6f },
            new JointPose { bone = "thumb_p",  rot =  0f, scaleY = 1.00f, offsetYpx =  0f },
            new JointPose { bone = "thumb_d",  rot = -4f, scaleY = 0.78f, offsetYpx =  0f },
        };

        /// <summary>关节运行时快照：原始位置 / 目标位置 / 目标角度与缩放。</summary>
        class Joint
        {
            public Transform t;
            public Vector3 basePos;
            public Vector3 gripPos;
            public Quaternion baseRot;
            public Quaternion gripRot;
            public Vector3 baseScale;
            public Vector3 gripScale;
        }

        readonly List<Joint> joints = new List<Joint>();

        /// <summary>当前是否处于握持状态（含过渡中）。</summary>
        public bool IsGripping { get; private set; }

        void Awake()
        {
            CacheJoints();
        }

        /// <summary>
        /// 确保关节缓存已建立。实例化时对象可能处于非激活态导致 Awake 未执行，
        /// 此时外部在显示前显式调用本方法，避免 SetGrip01 空转。
        /// </summary>
        public void EnsureReady()
        {
            if (joints == null || joints.Count == 0) CacheJoints();
        }

        void CacheJoints()
        {
            joints.Clear();
            foreach (JointPose p in gripPose)
            {
                Transform t = FindDeep(transform, p.bone);
                if (t == null)
                {
                    Debug.LogWarning("[HandPosePlayer] 找不到关节节点：" + p.bone, this);
                    continue;
                }

                Vector3 pos = t.localPosition;
                Vector3 scale = t.localScale;
                Quaternion rot = t.localRotation;

                joints.Add(new Joint
                {
                    t = t,
                    basePos = pos,
                    baseRot = rot,
                    baseScale = scale,
                    gripPos = pos + new Vector3(0f, -p.offsetYpx / pixelsPerUnit, 0f),
                    gripRot = Quaternion.Euler(0f, 0f, p.rot),
                    gripScale = new Vector3(scale.x, scale.y * p.scaleY, scale.z)
                });
            }
        }

        /// <summary>0 = 完全张开，1 = 完全握持。可每帧调用。</summary>
        public void SetGrip01(float t)
        {
            if (joints == null || joints.Count == 0) CacheJoints();
            t = Mathf.Clamp01(t);
            for (int i = 0; i < joints.Count; i++)
            {
                Joint j = joints[i];
                j.t.localPosition = Vector3.LerpUnclamped(j.basePos, j.gripPos, t);
                j.t.localRotation = Quaternion.SlerpUnclamped(j.baseRot, j.gripRot, t);
                j.t.localScale = Vector3.LerpUnclamped(j.baseScale, j.gripScale, t);
            }
        }

        /// <summary>单帧直接设为握持 / 张开。</summary>
        public void SetGripping(bool grip)
        {
            SetGrip01(grip ? 1f : 0f);
            IsGripping = grip;
        }

        /// <summary>在 duration 秒内握紧。</summary>
        public IEnumerator Grip(float duration = 0.18f)
        {
            yield return Transition(1f, duration);
            IsGripping = true;
        }

        /// <summary>在 duration 秒内张开。</summary>
        public IEnumerator Release(float duration = 0.18f)
        {
            yield return Transition(0f, duration);
            IsGripping = false;
        }

        IEnumerator Transition(float target, float duration)
        {
            float from = CurrentT();
            if (duration <= 0f)
            {
                SetGrip01(target);
                yield break;
            }

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                SetGrip01(Mathf.LerpUnclamped(from, target, k));
                yield return null;
            }
            SetGrip01(target);
        }

        /// <summary>递归按名字查找子节点（零件为多层嵌套，不能只用 transform.Find）。</summary>
        static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindDeep(root.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }

        /// <summary>反推当前 0..1 进度（以首个关节的 Y 缩放为准）。</summary>
        float CurrentT()
        {
            if (joints.Count == 0) return IsGripping ? 1f : 0f;
            Joint j = joints[0];
            float span = j.baseScale.y - j.gripScale.y;
            if (Mathf.Abs(span) < 1e-5f) return IsGripping ? 1f : 0f;
            return Mathf.Clamp01((j.baseScale.y - j.t.localScale.y) / span);
        }
    }
}
