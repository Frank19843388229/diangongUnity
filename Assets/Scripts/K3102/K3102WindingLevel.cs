using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using K31Shared;

namespace K3102
{
    /// <summary>
    /// K31-02 1# 变压器低压绕组对地绝缘测试（10/0.4kV 变配电系统成套开关柜）。
    /// 依据泽众培训实操视频 BV1jLxs68ET7：完善操作票 → 选择工器具和仪器仪表 → 互检安全防护用品 →
    /// 倒闸操作执行监护复诵制度（唱票→复诵→确认→执行）→ 倒闸操作安全措施（围栏 / 标示牌 / 摆放工器具）→
    /// 模拟倒闸操作（10/0.4kV 变配电模拟屏）→ 倒闸操作（现场 25 步操作票）→
    /// 绝缘测试（1# 变压器低压绕组对地绝缘测试，兆欧表交互沿用 Scene2 实现）→ 整理场地。
    /// 通用流程在 K31BaseLevel，本关只提供数据与第 8 阶段「绝缘测试」。
    /// </summary>
    public partial class K3102WindingLevel : K31BaseLevel
    {
        public const string TargetSceneName = "K3102";
        const string ResDir = "K3102";

        static readonly string[] StageNames =
        {
            "操作票", "工器具", "互检", "复诵", "安全措施", "模拟倒闸", "倒闸操作", "绝缘测试", "整理场地"
        };

        static readonly string[] StageFullNames =
        {
            "完善操作票", "选择工器具和仪器仪表", "互检安全防护用品", "倒闸操作执行监护复诵制度",
            "倒闸操作安全措施", "模拟倒闸操作", "倒闸操作", "1# 变压器低压绕组对地绝缘测试", "整理场地"
        };

        static readonly string[] StageIcons =
        {
            "K3201/ui_sheet", "K3201/tool_wrench", "K3201/tool_helmet", "K3201/ui_screen",
            "K3201/ui_fence", "K3201/ui_sheet_switch", "K3201/ui_breaker", "K3201/tool_megger", "K3201/ui_box"
        };

        protected override string LevelTitle { get { return "K31-02 1#变压器低压绕组对地绝缘测试"; } }
        protected override int TitleFontSize { get { return 19; } }
        protected override string TicketSubtitle { get { return "10/0.4kV · 1#变压器低压绕组对地绝缘测试"; } }
        protected override string[] StageShortNames { get { return StageNames; } }
        protected override string[] StageIconKeys { get { return StageIcons; } }
        protected override string OperateDoneNextLabel { get { return "完成 · 绝缘测试 →"; } }
        protected override string FinishFlowSummary { get { return "操作票 · 工器具 · 互检 · 复诵 · 安全措施 · 模拟屏 · 倒闸 · 绝缘测试 · 整理场地"; } }

        // 工器具多一样兆欧表（8 样），卡片压矮一些
        protected override float ToolGridTop { get { return 96f; } }
        protected override float ToolRowPitch { get { return 180f; } }
        protected override float ToolCardH { get { return 168f; } }
        protected override float ToolIconBoxY { get { return 6f; } }
        protected override float ToolIconBoxH { get { return 100f; } }
        protected override float ToolIconY { get { return 10f; } }
        protected override float ToolIconH { get { return 92f; } }
        protected override float ToolNameY { get { return 110f; } }
        protected override float ToolNameH { get { return 48f; } }
        protected override int ToolNameSize { get { return 18; } }
        protected override float ToolCheckY { get { return 4f; } }
        protected override float ToolCheckSize { get { return 32f; } }

        protected override void BuildStage8() { BuildTest(); }
        protected override void TickStage8(float dt) { TickTest(dt); }

        // ------------------------------------------------------------ 启动与生命周期

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoadedBootstrap;
            SceneManager.sceneLoaded += OnSceneLoadedBootstrap;
            EnsureLevel();
        }

        static void OnSceneLoadedBootstrap(Scene scene, LoadSceneMode mode)
        {
            EnsureLevel();
        }

        static bool IsLevelScene(string sceneName)
        {
            return string.Equals(sceneName, TargetSceneName, StringComparison.OrdinalIgnoreCase);
        }

        static void EnsureLevel()
        {
            var active = SceneManager.GetActiveScene();
            if (!IsLevelScene(active.name)) return;
            if (FindAnyObjectByType<K3102WindingLevel>() != null) return;
            var go = new GameObject("K3102WindingLevel");
            go.AddComponent<K3102WindingLevel>();
        }
    }
}
