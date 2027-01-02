using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using K31Shared;

namespace K3106
{
    /// <summary>
    /// K31-06 10kV 高压开关柜倒闸操作，玩法与 K31-01 / K31-02 统一：
    /// 完善操作票 → 选择工器具和仪器仪表 → 互检安全防护用品 → 倒闸操作执行监护复诵制度 →
    /// 倒闸操作安全措施（围栏 / 标示牌 / 摆放工器具）→ 模拟倒闸操作（10/0.4kV 变配电模拟屏）→
    /// 倒闸操作（现场 25 步操作票）→ 整理场地。共 8 个阶段（无第 8 阶段故障/绝缘）。
    /// 通用流程与数据全部复用 K31BaseLevel，本关只提供标题、工器具数据与场景引导。
    /// </summary>
    public partial class K3106SendPowerLevel : K31BaseLevel
    {
        public const string TargetSceneName = "K3106";

        static readonly string[] StageNames =
        {
            "操作票", "工器具", "互检", "复诵", "安全措施", "模拟倒闸", "倒闸操作", "整理场地"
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
        protected override string FinishFlowSummary { get { return "操作票 · 工器具 · 互检 · 复诵 · 安全措施 · 模拟屏 · 倒闸 · 整理场地"; } }

        // ------------------------------------------------------------ 启动与生命周期

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBootstrap()
        {
            LevelAutoBootstrap.Hook(EnsureLevel);
        }

        static void EnsureLevel()
        {
            LevelAutoBootstrap.Ensure<K3106SendPowerLevel>(TargetSceneName, "K3106SendPowerLevel");
        }
    }
}
