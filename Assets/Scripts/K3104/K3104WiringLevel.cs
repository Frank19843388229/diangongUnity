using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using K31WiringShared;

namespace K3104Wiring
{
    /// <summary>
    /// K31-04 带熔断器（断路器）、仪表、电流互感器的电动机运行控制电路接线。
    /// 玩法（同 K3103，本关卡不用螺丝刀）：选导线颜色 → 点 / 拖两个端子接线 → 检查接线；
    /// 节点 A / 节点 B 并线前要先完成「制作T形接头」。
    /// 通用交互与界面在 K31WiringBase，本关只提供数据、答案网络、T 形接头与文案。
    /// </summary>
    public partial class K3104WiringLevel : K31WiringBase
    {
        const string TargetSceneName = "K3104";

        protected override string ResDir { get { return "K3104"; } }
        protected override string LevelTitle { get { return "K31-04 仪表 · 互感器"; } }
        protected override string HintText
        {
            get
            {
                return "节点 A/B 并线：先点「制作T形接头」做 T 形绞合连接\n" +
                       "主回路：黄 L1 · 绿 L2 · 红 L3（按相序）\n" +
                       "按钮控制回路与电流表测量线：全用黑色\n" +
                       "PE 接地（含 TA1 S2 → 地排右上）：黄绿双色\n" +
                       "按钮盒：中 SB2 停止（常闭）· 下绿 SB1 启动（常开）";
            }
        }
        protected override string SuccessDescription
        {
            get { return "K31-04 带熔断器（断路器）、仪表、电流互感器的电动机运行控制电路接线已完成，全部导线颜色正确。"; }
        }
        protected override string InitialHint { get { return "先点「制作T形接头」做好节点 A、B 接头，再选导线颜色接线：主回路按相色，控制/测量用黑，PE 用黄绿"; } }
        protected override string ResetHint { get { return "已重置：先点「制作T形接头」做节点 A、B 的 T 形接头，再选导线颜色接线"; } }
        protected override bool HasTJointEntry { get { return true; } }

        protected override float CameraHalfW { get { return 4.70f; } }
        protected override float CameraHalfH { get { return 4.45f; } }
        protected override float CameraCx { get { return -0.07f; } }
        protected override float CameraCy { get { return -0.20f; } }

        protected override int TaskStepCount { get { return 4; } }
        protected override string[] TaskStepNums { get { return new[] { "①", "②", "③", "④" }; } }
        protected override string[] TaskStepTitles { get { return new[] { "制作接头", "选择颜色", "连接导线", "检查接线" }; } }

        protected override string TaskCardBody(int step, int wiresDone, int wiresTotal)
        {
            if (step < 0) return "接线正确\n全部校验通过！";
            switch (step)
            {
                case 0:
                    return "点「制作T形接头」\n剥线 → 十字相交\n缠 6~8 圈 → 剪余线";
                case 1:
                    return "在接线面板选颜色\n主回路按相色\n控制/测量用黑 · PE 黄绿";
                case 2:
                    return "点两个端子接一根导线\n可点选，也可按住拖动\n已接 " + wiresDone + " / " + wiresTotal;
                default:
                    return "点「检查接线」\n校验接线是否正确";
            }
        }

        protected override void FillTaskDone(bool[] done)
        {
            done[0] = TJAllDone;
            done[1] = everPickedColor || wires.Count > 0;
            done[2] = requiredCount > 0 && wires.Count >= requiredCount;
            done[3] = success;
        }

        // ------------------------------------------------------------ 启动与生命周期

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBootstrap()
        {
            // 直接从本场景开播走 AfterSceneLoad；从关卡选择器 LoadScene 进来时只会触发 sceneLoaded，
            // 所以两条路都挂上，保证无论怎么进入都会创建关卡对象。
            SceneManager.sceneLoaded -= OnSceneLoadedBootstrap;
            SceneManager.sceneLoaded += OnSceneLoadedBootstrap;
            EnsureLevel();
        }

        static void OnSceneLoadedBootstrap(Scene scene, LoadSceneMode mode)
        {
            EnsureLevel();
        }

        static void EnsureLevel()
        {
            if (SceneManager.GetActiveScene().name != TargetSceneName) return;
            if (FindAnyObjectByType<K3104WiringLevel>() != null) return;
            var go = new GameObject("K3104WiringLevel");
            go.AddComponent<K3104WiringLevel>();
        }
    }
}
