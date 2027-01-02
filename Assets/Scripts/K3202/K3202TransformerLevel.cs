using System;
using UnityEngine;
using K31Shared;

namespace K3202
{
    /// <summary>
    /// K32-02 10kV 柱上 2# 变压器跌落式熔断器故障处理。
    /// 流程：操作票 → 工器具 → 互检 → 复诵 → 安全措施 → 模拟倒闸 → 倒闸操作（停电 → 处理故障·装回熔管 → 送电，20 步）→ 整理场地。
    /// 与 K32-03 共用 K32Shared.K32TransformerLevel 的全部流程与绘制，这里只给本关的操作票数据、模拟屏顺序与差异开关。
    /// </summary>
    public class K3202TransformerLevel : K32Shared.K32TransformerLevel
    {
        public const string TargetSceneName = "K3202";

        protected override string LevelTitle { get { return "K32-02 10kV柱上2#变压器跌落式熔断器故障处理"; } }
        protected override string HeaderSubtitle { get { return "高压实操 · 10kV 柱上 2# 变压器跌落式熔断器故障处理"; } }
        protected override string TicketSubtitle { get { return "10kV · 柱上 2# 变压器跌落式熔断器故障处理操作票"; } }
        protected override string FinishFlowSummary { get { return "操作票 · 工器具 · 互检 · 复诵 · 安全措施 · 模拟屏 · 停电→处理故障→送电 20 步 · 整理场地"; } }

        // ------------------------------------------------------------ 现场初始状态（运行中 → 停电 → 处理故障 → 送电）

        protected override bool HasGroundingScene { get { return false; } }
        protected override bool UsesClimber { get { return true; } }   // 复用 K3203 的梯子 + 电工爬杆（本关第 6/8/10 步电工上杆操作）
        protected override bool HasFuseTube { get { return true; } }
        protected override bool InitialCap410On { get { return true; } }
        protected override bool InitialOut411Closed { get { return true; } }
        protected override bool InitialIn401Closed { get { return true; } }
        protected override bool InitialFuseClosed { get { return true; } }

        // ------------------------------------------------------------ 操作票（20 步）

        static readonly string[] TicketSteps =
        {
            "退出 410 电容器组。",
            "拉开 411 出线开关。",
            "检查 411 出线开关确已拉开。",
            "拉开 401-2 进线刀闸。",
            "检查 401-2 进线刀闸确已拉开。",
            "拉开 10kV 柱上 2#变压器高压侧跌落式熔断器。",
            "检查 10kV 柱上 2#变压器高压侧跌落式熔断器确已拉开。",
            "处理故障：装回跌落式熔断器熔管。",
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
            "取下 10kV 柱上 2#变压器工作区域围栏上“止步，高压危险”和“在此工作”标示牌，拆除围栏。"
        };

        static readonly string[] TicketTargets =
        {
            "Cap410Switch", "Out411Switch", "Out411Check", "In401Handle", "In401Check",
            "FuseA", "FuseCheck", "FuseTube", "In401Check",
            "FuseA", "FuseCheck", "TransCheck", "LvVoltageCheck", "Out411Check",
            "In401Handle", "In401Check", "Out411Switch", "Out411Check", "Cap410Switch", "FenceSign"
        };

        static readonly string[] TicketDoneHints =
        {
            "410 电容器组已退出",
            "411 出线开关已拉开",
            "411 出线开关确已拉开",
            "401-2 进线刀闸已拉开",
            "401-2 进线刀闸确已拉开",
            "跌落式熔断器已拉开（先中间相、后两边相）",
            "跌落式熔断器确已拉开",
            "故障熔管已更换、装回熔管",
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
            "围栏及两块标示牌已拆除"
        };

        // 操作票小游戏：12 行 + 6 空（空位对应上面的 6 个完整操作）
        static readonly int[] TicketRowsShownK = { 0, 1, 3, 4, 5, 6, 7, 8, 9, 16, 18, 19 };
        static readonly int[] TicketBlankSteps = { 0, 5, 7, 9, 16, 18 };

        static readonly string[] TicketPoolCorrect =
        {
            "退出 410 电容器组。",
            "拉开 10kV 柱上 2#变压器高压侧跌落式熔断器。",
            "处理故障：装回跌落式熔断器熔管。",
            "合上 10kV 柱上 2#变压器高压侧跌落式熔断器。",
            "合上 411 出线开关。",
            "投入 410 电容器组。"
        };

        static readonly string[] TicketPoolWrong =
        {
            "先合中间相，后合两边相。",
            "停电时先拉两边相，后拉中间相。",
            "处理故障时取下熔管后不再装回。"
        };

        static readonly string[] RuleStepTextsK =
        {
            "退出 410 电容器组。",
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

        // ------------------------------------------------------------ 模拟倒闸（23 步：停电 → 处理故障 → 送电）

        static readonly string[] SimStepNames =
        {
            "退出 410 电容器组",
            "拉开 411 出线开关",
            "检查 411 出线开关确已拉开",
            "拉开 401-2 进线刀闸",
            "检查 401-2 进线刀闸确已拉开",
            "拉开跌落式熔断器 · 中间相 B",
            "拉开跌落式熔断器 · 左边相 A",
            "拉开跌落式熔断器 · 右边相 C",
            "检查跌落式熔断器确已拉开",
            "处理故障：装回跌落式熔断器熔管",
            "检查 401-2 进线刀闸在断开位置",
            "合上跌落式熔断器 · 左边相 A",
            "合上跌落式熔断器 · 右边相 C",
            "合上跌落式熔断器 · 中间相 B",
            "检查跌落式熔断器确已合上",
            "检查变压器运行正常、低压侧三相电压正常",
            "检查 411 出线开关在断开位置",
            "合上 401-2 进线刀闸",
            "检查 401-2 进线刀闸确已合上",
            "合上 411 出线开关",
            "检查 411 出线开关确已合上",
            "投入 410 电容器组",
            "取下“在此工作”牌，拆除围栏及“止步，高压危险”牌"
        };

        static readonly string[] SimExpectKeys =
        {
            "Cap410-", "Out411-", "ChkOut411", "In401-", "ChkIn401",
            "FuseB-", "FuseA-", "FuseC-", "ChkFuse", "Tube", "ChkIn401",
            "FuseA+", "FuseC+", "FuseB+", "ChkFuse", "TransCheck", "ChkOut411",
            "In401+", "ChkIn401", "Out411+", "ChkOut411", "Cap410+", "Fence"
        };

        protected override string[] SimSteps { get { return SimStepNames; } }
        protected override string[] SimExpect { get { return SimExpectKeys; } }
        protected override string SimBayTitle { get { return "10kV 柱上 2# 变压器台区（运行 → 停电检修 → 送电）"; } }
        protected override string SimCaption { get { return "唱票 → 复诵 → 确认 → 执行 · 停电 → 处理故障（装回熔管）→ 送电"; } }

        // ------------------------------------------------------------ 现场 20 步：差异钩子

        protected override bool IsFuseOpStep(int step) { return step == 5 || step == 9; }
        protected override bool FuseOpIsClose(int step) { return step == 9; }
        // 第 6 步（拉开熔断器）、第 8 步（处理故障装回熔管）、第 10 步（合上熔断器）三步电工都要爬到杆顶操作
        protected override bool ClimberNeedsTop(int step) { return step == 5 || step == 7 || step == 9; }

        protected override string OperatePhaseBanner(int step)
        {
            if (step <= 6) return "停电倒闸操作";
            if (step == 7) return "处理故障";
            return "送电倒闸操作";
        }

        protected override string OperateTips
        {
            get { return "操作要点：\n① 停电：退电容器 → 拉 411 → 拉 401-2 → 拉跌落式熔断器\n② 分闸先拉中间相、后拉两边相；合闸先合两边相、后合中间相\n③ 操作跌落式熔断器站在上风侧；处理故障时更换熔管并装回"; }
        }

        protected override string StepExtraNote(int step)
        {
            switch (step)
            {
                case 1: return "（分闸指示：411 出线开关已拉开）";
                case 2: return "（分闸指示：411 出线开关确已拉开）";
                case 4: return "（分闸指示：401-2 进线刀闸确已拉开）";
                case 6: return "（三相熔管均已跌落，确已拉开）";
                case 7: return "（已更换同规格熔管并装回）";
                case 10: return "（三相熔管确已合上）";
                case 11: return "（检查：运行声音均匀、油温油位正常）";
                case 12: return "（实测：A/B/C 相电压 380V，相电压 220V）";
                case 15: return "（合闸指示：401-2 进线刀闸确已合上）";
                case 17: return "（合闸指示：411 出线开关确已合上）";
            }
            return "";
        }

        protected override void ApplyStepState(int step)
        {
            switch (step)
            {
                case 0: cap410Closed = false; break;
                case 1: out411Closed = false; break;
                case 2: out411CheckOpen = true; break;
                case 3: in401Closed = false; break;
                case 4: in401CheckOpen = true; break;
                case 5: fuseClosedA = fuseClosedB = fuseClosedC = false; break;
                case 6: fuseCheckOpen = true; break;
                case 7: fuseTubeFixed = true; break;
                case 8: in401CheckOpen = true; break;
                case 9: fuseClosedA = fuseClosedB = fuseClosedC = true; break;
                case 10: fuseCheckClosed = true; break;
                case 11: transNormalChecked = true; break;
                case 12: lvVoltageChecked = true; break;
                case 13: out411CheckOpen = true; break;
                case 14: in401Closed = true; break;
                case 15: in401CheckClosed = true; break;
                case 16: out411Closed = true; break;
                case 17: out411CheckClosed = true; break;
                case 18: cap410Closed = true; break;
                case 19: signFenceHung = false; fenceSet = false; fenceRemoved = true; workHereSet = false; break;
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
            LevelAutoBootstrap.Ensure<K3202TransformerLevel>(TargetSceneName, "K3202TransformerLevel");
        }
    }
}
