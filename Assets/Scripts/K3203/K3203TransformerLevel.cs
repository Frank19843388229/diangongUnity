using System;
using UnityEngine;
using K31Shared;

namespace K3203
{
    /// <summary>
    /// K32-03 10kV 柱上 2# 变压器倒闸操作（检修结束 → 送电，19 步操作票，参考视频 BV1o5xs6FENH）。
    /// 流程、绘制、爬梯动画全部在 K32Shared.K32TransformerLevel；这里只提供本关的操作票数据与差异开关。
    /// </summary>
    public class K3203TransformerLevel : K32Shared.K32TransformerLevel
    {
        public const string TargetSceneName = "K3203";

        protected override string LevelTitle { get { return "K32-03 10kV柱上2#变压器倒闸操作"; } }
        protected override string HeaderSubtitle { get { return "高压实操 · 10kV 柱上 2# 变压器倒闸操作"; } }
        protected override string TicketSubtitle { get { return "10kV · 柱上 2# 变压器倒闸操作票"; } }
        protected override string FinishFlowSummary { get { return "操作票 · 工器具 · 互检 · 复诵 · 安全措施 · 模拟屏 · 19 步倒闸 · 整理场地"; } }

        // ------------------------------------------------------------ 送电倒闸操作票（19 步，视频评分表原题）

        static readonly string[] TicketSteps =
        {
            "拆除 401-2 进线刀闸变压器侧 1#接地线。",
            "取下 401-2 进线刀闸操作把手上“已接地”标示牌。",
            "取下 401-2 进线刀闸操作把手上“禁止合闸，有人工作”标示牌。",
            "拆除 10kV 柱上 2#变压器高压侧跌落式熔断器变压器侧验电接地环 2#接地线。",
            "取下 10kV 柱上 2#变压器电线杆上“已接地”标示牌。",
            "取下 10kV 柱上 2#变压器电线杆上“禁止合闸，有人工作”标示牌。",
            "检查 401-2 进线刀闸在断开位置。",
            "合上 10kV 柱上 2#变压器高压侧跌落式熔断器。",
            "检查 10kV 柱上 2#变压器高压侧跌落式熔断器确已合上。",
            "检查 10kV 柱上 2#变压器运行正常。",
            "检查 10kV 柱上 2#变压器低压侧三相电压正常。",
            "检查 411 出线开关在断开位置。",
            "合上 401-2 进线刀闸。",
            "检查 401-2 进线刀闸确已合上。",
            "合上 411 出线开关。",
            "检查 411 出线开关确已合上。",
            "投入 410 电容器组。",
            "取下工作区域围栏出入口处“在此工作”标示牌。",
            "取下 10kV 柱上 2#变压器工作区域围栏上“止步，高压危险”标示牌，拆除围栏。"
        };

        static readonly string[] TicketTargets =
        {
            "Wire401", "Sign401Ground", "Sign401NoClose", "WireFuse", "PoleSignGround", "PoleSignNoClose",
            "In401Check", "FuseA", "FuseCheck", "TransCheck", "LvVoltageCheck", "Out411Check",
            "In401Handle", "In401Check", "Out411Switch", "Out411Check", "Cap410Switch",
            "WorkSign", "FenceSign"
        };

        static readonly string[] TicketDoneHints =
        {
            "1# 接地线已拆除",
            "已取 401-2 刀闸“已接地”牌",
            "已取 401-2 刀闸“禁止合闸，有人工作”牌",
            "2# 接地线已拆除",
            "已取电杆“已接地”牌",
            "已取电杆“禁止合闸，有人工作”牌",
            "401-2 进线刀闸确在断开位置",
            "跌落式熔断器已合上（先两边相、后中间相）",
            "跌落式熔断器确已合上",
            "柱上 2# 变压器运行正常",
            "低压侧三相电压正常（380V / 220V）",
            "411 出线开关确在断开位置",
            "401-2 进线刀闸已合上",
            "401-2 进线刀闸确已合上",
            "411 出线开关已合上",
            "411 出线开关确已合上",
            "410 电容器组已投入",
            "已取围栏出入口“在此工作”牌",
            "围栏及“止步，高压危险”牌已拆除"
        };

        static readonly int[] TicketRowsShownK = { 0, 1, 2, 3, 4, 5, 6, 7, 8, 12, 16, 18 };
        static readonly int[] TicketBlankSteps = { 0, 6, 8, 12, 16, 18 };

        static readonly string[] TicketPoolCorrect =
        {
            "拆除 401-2 进线刀闸变压器侧 1#接地线。",
            "检查 401-2 进线刀闸在断开位置。",
            "检查高压侧跌落式熔断器确已合上。",
            "合上 401-2 进线刀闸。",
            "投入 410 电容器组。",
            "取下工作区域围栏出入口处“在此工作”标示牌。"
        };

        static readonly string[] TicketPoolWrong =
        {
            "先合中间相，后合两边相。",
            "拉开 401-2 进线刀闸。",
            "取下 411 出线开关操作把手上“禁止合闸，有人工作”标示牌。"
        };

        static readonly string[] RuleStepTextsK =
        {
            "拆除 401-2 进线刀闸变压器侧 1#接地线。",
            "合上 10kV 柱上 2#变压器高压侧跌落式熔断器。"
        };

        protected override string[] StepTexts { get { return TicketSteps; } }
        protected override string[] StepTargets { get { return TicketTargets; } }
        protected override string[] StepDoneHints { get { return TicketDoneHints; } }
        protected override int[] StepBlanks { get { return TicketBlankSteps; } }
        protected override string[] StepPoolCorrect { get { return TicketPoolCorrect; } }
        protected override string[] StepPoolWrong { get { return TicketPoolWrong; } }
        protected override int[] TicketRowsShown { get { return TicketRowsShownK; } }
        protected override string[] RuleStepTexts { get { return RuleStepTextsK; } }

        // ------------------------------------------------------------ 模拟倒闸（15 步）

        static readonly string[] SimStepNames =
        {
            "拆除 401-2 进线刀闸变压器侧 1# 接地线",
            "取下 401-2 刀闸操作把手“已接地”标示牌",
            "取下 401-2 刀闸操作把手“禁止合闸，有人工作”标示牌",
            "拆除电杆验电接地环 2# 接地线",
            "取下电杆上“已接地”标示牌",
            "取下电杆上“禁止合闸，有人工作”标示牌",
            "检查 401-2 进线刀闸在断开位置",
            "合上跌落式熔断器 · 左边相 A",
            "合上跌落式熔断器 · 右边相 C",
            "合上跌落式熔断器 · 中间相 B",
            "检查变压器运行正常、低压侧三相电压正常",
            "合上 401-2 进线刀闸",
            "合上 411 出线开关",
            "投入 410 电容器组",
            "取下“在此工作”牌、拆除围栏及“止步，高压危险”牌"
        };

        static readonly string[] SimExpectKeys =
        {
            "Wire401", "Sign401G", "Sign401N", "WireFuse", "PoleSignGround", "PoleSignNoClose",
            "ChkIn401", "FuseA+", "FuseC+", "FuseB+", "TransCheck", "In401+", "Out411+", "Cap410+", "Fence"
        };

        protected override string[] SimSteps { get { return SimStepNames; } }
        protected override string[] SimExpect { get { return SimExpectKeys; } }
        protected override string SimBayTitle { get { return "10kV 柱上 2# 变压器台区（检修结束 · 待送电）"; } }
        protected override string SimFuseHint { get { return "先合两边相 A、C，后合中间相 B"; } }
        protected override string SimCaption { get { return "唱票 → 复诵 → 确认 → 执行 · 先拆地线取牌，再合跌落式熔断器送电"; } }

        // ------------------------------------------------------------ 现场 19 步：差异钩子

        protected override bool IsFuseOpStep(int step) { return step == 7; }
        protected override bool FuseOpIsClose(int step) { return true; }
        protected override bool ClimberNeedsTop(int step) { return step == 3; }
        protected override string OperatePhaseBanner(int step) { return "送电倒闸操作"; }
        protected override string OperateTips { get { return "操作要点：\n① 先拆接地线、取牌，再合闸\n② 跌落式熔断器先合两边相、后合中间相\n③ 操作跌落式熔断器站在上风侧"; } }

        protected override string StepExtraNote(int step)
        {
            switch (step)
            {
                case 6: return "（分闸指示：401-2 进线刀闸确在断开位置）";
                case 9: return "（检查：运行声音均匀、油温油位正常）";
                case 10: return "（实测：A/B/C 相电压 380V，相电压 220V）";
                case 11: return "（分闸指示：411 出线开关确在断开位置）";
            }
            return "";
        }

        protected override void ApplyStepState(int step)
        {
            switch (step)
            {
                case 0: wire401Removed = true; break;
                case 1: sign401Ground = false; break;
                case 2: sign401NoClose = false; break;
                case 3: wireFuseRemoved = true; break;
                case 4: poleSignGround = false; break;
                case 5: poleSignNoClose = false; break;
                case 6: in401CheckOpen = true; break;
                case 7: fuseClosedA = fuseClosedB = fuseClosedC = true; break;
                case 8: fuseCheckClosed = true; break;
                case 9: transNormalChecked = true; break;
                case 10: lvVoltageChecked = true; break;
                case 11: out411CheckOpen = true; break;
                case 12: in401Closed = true; break;
                case 13: in401CheckClosed = true; break;
                case 14: out411Closed = true; break;
                case 15: out411CheckClosed = true; break;
                case 16: cap410Closed = true; break;
                case 17: workHereSet = false; break;
                case 18: signFenceHung = false; fenceSet = false; fenceRemoved = true; break;
            }
        }

        // ------------------------------------------------------------ 启动

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBootstrap()
        {
            LevelAutoBootstrap.Hook(EnsureLevel);
        }

        static void EnsureLevel()
        {
            LevelAutoBootstrap.Ensure<K3203TransformerLevel>(TargetSceneName, "K3203TransformerLevel");
        }
    }
}
