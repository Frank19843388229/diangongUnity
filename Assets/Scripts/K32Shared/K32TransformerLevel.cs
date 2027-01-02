using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using K31Shared;

namespace K32Shared
{
    /// <summary>
    /// K32 系列 · 10kV 柱上 2# 变压器现场实操（K32-02 跌落式熔断器故障处理、K32-03 倒闸操作）共用关卡基类。
    /// 玩法与 K31-01 / K31-02 / K31-06 统一：完善操作票 → 选择工器具和仪器仪表 → 互检安全防护用品 →
    /// 倒闸操作执行监护复诵制度 → 倒闸操作安全措施（装设围栏 / 挂牌）→ 模拟倒闸操作（柱上变压器模拟屏）→
    /// 倒闸操作（现场按操作票逐步点设备）→ 整理场地。共 8 个阶段（无第 8 阶段）。
    /// 不计时、不判分、不终止：错误操作只提示原因。
    /// 两关的差异全部通过 Data.cs 里的虚拟配置钩子 + 子类的操作票/模拟屏数据提供。
    /// </summary>
    public abstract partial class K32TransformerLevel : K31BaseLevel
    {
        static readonly string[] StageNames =
        {
            "操作票", "工器具", "互检", "复诵", "安全措施", "模拟倒闸", "倒闸操作", "整理场地"
        };

        static readonly string[] StageIcons =
        {
            "K3201/ui_sheet", "K3201/tool_wrench", "K3201/tool_helmet", "K3201/ui_screen",
            "K3201/ui_fence", "K3201/ui_sheet_switch", "K3201/ui_breaker", "K3201/ui_box"
        };

        protected override int TitleFontSize { get { return 18; } }
        protected override string[] StageShortNames { get { return StageNames; } }
        protected override string[] StageIconKeys { get { return StageIcons; } }
        protected override bool HasStage8 { get { return false; } }
        protected override string OperateDoneNextLabel { get { return "完成 · 整理场地 →"; } }
    }
}
