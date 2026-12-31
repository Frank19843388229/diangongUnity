using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using K31WiringShared;

namespace K3105Wiring
{
    /// <summary>
    /// K31-05 三相异步电动机正反转运行控制电路接线。
    /// 玩法（同 K3103 / K3104，本关卡不用螺丝刀）：选导线颜色 → 点 / 拖两个端子接线 → 检查接线。
    /// 通用交互与界面在 K31WiringBase，本关只提供数据、答案网络与文案。
    /// </summary>
    public partial class K3105WiringLevel : K31WiringBase
    {
        const string TargetSceneName = "K3105";

        protected override string ResDir { get { return "K3105"; } }
        protected override string LevelTitle { get { return "K31-05 正反转运行"; } }
        protected override string HintText
        {
            get
            {
                return "主回路：黄 L1 · 绿 L2 · 红 L3（按相序）\n" +
                       "KM2 输出换相：2/T1 接红、6/T3 接黄（对调 L1/L3）\n" +
                       "控制回路（含按钮排引线）：统一用黑色\n" +
                       "PE 接地：黄绿双色；按钮排按右侧标签接线";
            }
        }
        protected override string SuccessDescription
        {
            get { return "K31-05 三相异步电动机正反转运行控制电路接线已完成，全部导线颜色正确。"; }
        }
        protected override string InitialHint { get { return "先选导线颜色，再点两个端子接线：主回路按相色，控制回路用黑色，PE 接地用黄绿"; } }

        protected override float CameraHalfW { get { return 4.25f; } }
        protected override float CameraHalfH { get { return 4.60f; } }
        protected override float CameraCx { get { return -0.55f; } }
        protected override float CameraCy { get { return -0.38f; } }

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
            if (FindAnyObjectByType<K3105WiringLevel>() != null) return;
            var go = new GameObject("K3105WiringLevel");
            go.AddComponent<K3105WiringLevel>();
        }
    }
}
