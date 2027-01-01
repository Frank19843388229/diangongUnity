using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using K31Shared;

namespace K3106
{
    /// <summary>
    /// K31-06 10kV 高压开关柜倒闸操作（送电：检修结束 → 拆除安全措施 → 恢复送电）。
    /// 依据泽众培训实操视频 BV1RLxs6bEZu（030102-K31-03 10kV 高压开关柜倒闸操作）：
    /// 完善操作票 → 选择工器具和仪器仪表 → 互检安全防护用品 → 倒闸操作执行监护复诵制度 →
    /// 倒闸操作安全措施（检查检修安全措施在位）→ 模拟倒闸操作（反序预演）→
    /// 倒闸操作（现场 22 步送电操作票）→ 整理场地。共 8 个阶段。
    /// 通用流程在 K31BaseLevel，本关只提供送电票数据、反序现场状态与第 5 阶段安全措施检查。
    /// </summary>
    public partial class K3106SendPowerLevel : K31BaseLevel
    {
        public const string TargetSceneName = "K3106";

        static readonly string[] StageNames =
        {
            "操作票", "工器具", "互检", "复诵", "安全检查", "模拟倒闸", "倒闸操作", "整理场地"
        };

        static readonly string[] StageFullNames =
        {
            "完善操作票", "选择工器具和仪器仪表", "互检安全防护用品", "倒闸操作执行监护复诵制度",
            "倒闸操作安全措施", "模拟倒闸操作", "倒闸操作", "整理场地"
        };

        static readonly string[] StageIcons =
        {
            "K3201/ui_sheet", "K3201/tool_wrench", "K3201/tool_helmet", "K3201/ui_screen",
            "K3201/ui_fence", "K3201/ui_sheet_switch", "K3201/ui_breaker", "K3201/ui_box"
        };

        protected override string LevelTitle { get { return "K31-06 高压开关柜送电倒闸"; } }
        protected override int TitleFontSize { get { return 20; } }
        protected override string HeaderSubtitle { get { return "高压实操 · 10kV 高压开关柜倒闸操作"; } }
        protected override string TicketSubtitle { get { return "10/0.4kV · 高压开关柜送电倒闸操作"; } }
        protected override string[] StageShortNames { get { return StageNames; } }
        protected override string[] StageIconKeys { get { return StageIcons; } }
        protected override bool HasStage8 { get { return false; } }
        protected override string OperateDoneNextLabel { get { return "完成 · 整理场地 →"; } }
        protected override string FinishFlowSummary { get { return "操作票 · 工器具 · 互检 · 复诵 · 安全检查 · 模拟屏 · 倒闸 · 整理场地"; } }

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
            if (FindAnyObjectByType<K3106SendPowerLevel>() != null) return;
            var go = new GameObject("K3106SendPowerLevel");
            go.AddComponent<K3106SendPowerLevel>();
        }
    }
}
