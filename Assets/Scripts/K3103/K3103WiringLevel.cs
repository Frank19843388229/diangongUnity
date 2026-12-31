using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using K31WiringShared;

namespace K3103Wiring
{
    /// <summary>
    /// K31-03 三相异步电动机单向连续运转电路接线（带点动控制）。
    /// 玩法（按 K3103_LEVEL_DESIGN.md，本关卡不用螺丝刀）：选导线颜色 → 点 / 拖两个端子接线 → 检查接线。
    /// 通用交互与界面在 K31WiringBase，本关只提供数据、答案网络与文案。
    /// </summary>
    public partial class K3103WiringLevel : K31WiringBase
    {
        const string TargetSceneName = "K3103";

        protected override string ResDir { get { return "K3103"; } }
        protected override string LevelTitle { get { return "K31-03 连续运转（带点动）"; } }
        protected override string HintText
        {
            get
            {
                return "主回路：黄 L1 · 绿 L2 · 红 L3（按相序）\n" +
                       "控制回路（含按钮 SB1/SB2/SB3 引线）：统一用黑色\n" +
                       "电机外壳 → PE 地排：黄绿双色\n" +
                       "按钮盒：上红 SB3 停止 · 中黑 SB1 点动 · 下绿 SB2 启动";
            }
        }
        protected override string SuccessDescription
        {
            get { return "K31-03 三相异步电动机单向连续运转（带点动控制）接线已完成，全部导线颜色正确。"; }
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
            if (FindAnyObjectByType<K3103WiringLevel>() != null) return;
            var go = new GameObject("K3103WiringLevel");
            go.AddComponent<K3103WiringLevel>();
        }
    }
}
