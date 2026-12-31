using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using K31Shared;

namespace K3101
{
    /// <summary>
    /// K31-01 高压出线柜电缆室照明线路故障排除（10/0.4kV 变配电系统成套开关柜）。
    /// 依据泽众培训实操视频 BV1dLxs6bExY：完善操作票 → 选择工器具和仪器仪表 → 互检安全防护用品 →
    /// 倒闸操作执行监护复诵制度（唱票→复诵→确认→执行）→ 倒闸操作安全措施（围栏 / 标示牌 / 摆放工器具）→
    /// 模拟倒闸操作（10/0.4kV 变配电模拟屏）→ 倒闸操作（现场 25 步操作票）→ 故障排除（211 出线柜电缆室照明灯损坏）→
    /// 整理场地。
    /// 通用流程在 K31BaseLevel，本关只提供数据与第 8 阶段「故障排除」。
    /// </summary>
    public partial class K3101OutgoingLevel : K31BaseLevel
    {
        public const string TargetSceneName = "K3101";
        const string ResDir = "K3101";

        static readonly string[] StageNames =
        {
            "操作票", "工器具", "互检", "复诵", "安全措施", "模拟倒闸", "倒闸操作", "故障排除", "整理场地"
        };

        static readonly string[] StageFullNames =
        {
            "完善操作票", "选择工器具和仪器仪表", "互检安全防护用品", "倒闸操作执行监护复诵制度",
            "倒闸操作安全措施", "模拟倒闸操作", "倒闸操作", "故障排除", "整理场地"
        };

        static readonly string[] StageIcons =
        {
            "K3201/ui_sheet", "K3201/tool_wrench", "K3201/tool_helmet", "K3201/ui_screen",
            "K3201/ui_fence", "K3201/ui_sheet_switch", "K3201/ui_breaker", "K3201/ui_bolt", "K3201/ui_box"
        };

        protected override string LevelTitle { get { return "K31-01 高压出线柜照明故障排除"; } }
        protected override string TicketSubtitle { get { return "10/0.4kV · 高压出线柜照明故障排除"; } }
        protected override string[] StageShortNames { get { return StageNames; } }
        protected override string[] StageIconKeys { get { return StageIcons; } }
        protected override string OperateDoneNextLabel { get { return "完成 · 故障排除 →"; } }
        protected override string FinishFlowSummary { get { return "操作票 · 工器具 · 互检 · 复诵 · 安全措施 · 模拟屏 · 倒闸 · 故障排除 · 整理场地"; } }

        protected override void BuildStage8() { BuildFault(); }
        protected override void TickStage8(float dt) { TickFault(dt); }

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
            if (FindAnyObjectByType<K3101OutgoingLevel>() != null) return;
            var go = new GameObject("K3101OutgoingLevel");
            go.AddComponent<K3101OutgoingLevel>();
        }
    }
}
