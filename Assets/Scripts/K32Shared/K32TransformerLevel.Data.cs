using System;
using UnityEngine;
using K31Shared;

namespace K32Shared
{
    /// <summary>
    /// K32 系列（柱上 2# 变压器）共享数据与配置钩子。
    /// 子类（K32-02 跌落式熔断器故障处理 / K32-03 倒闸操作）只需提供：标题、操作票数据、模拟屏步骤序列、
    /// 现场初始状态与每步状态变化；其余流程/绘制全部在本类与其它 partial 文件中复用。
    /// </summary>
    public abstract partial class K32TransformerLevel
    {
        // ------------------------------------------------------------ 子类必须提供的操作票数据

        protected abstract override string[] StepTexts { get; }
        protected abstract override string[] StepTargets { get; }
        protected abstract override string[] StepDoneHints { get; }
        protected abstract override int[] StepBlanks { get; }
        protected abstract override string[] StepPoolCorrect { get; }
        protected abstract override string[] StepPoolWrong { get; }
        protected abstract override int[] TicketRowsShown { get; }
        protected abstract override string[] RuleStepTexts { get; }

        // 现场操作全部是“点目标执行”（取牌、拆地线也是点目标），不需要先挂/取标示牌子步骤
        protected override int[] StepSignNeeded
        {
            get
            {
                var a = new int[StepTexts.Length];
                for (int i = 0; i < a.Length; i++) a[i] = -1;
                return a;
            }
        }
        protected override bool SignsRemovedByClick { get { return true; } }
        protected override int GroundWireStep { get { return 0; } }
        protected override bool GroundWireNeedsDrag { get { return false; } }

        // ------------------------------------------------------------ 子类可重写的关卡差异

        /// <summary>现场/模拟屏是否有 1#、2# 接地线、401-2 与电杆标示牌（K32-03 检修待送电场景）。</summary>
        protected virtual bool HasGroundingScene { get { return true; } }
        /// <summary>是否在左电杆旁画梯子 + 电工爬杆（拆 2# 接地线时上杆）。</summary>
        protected virtual bool UsesClimber { get { return HasGroundingScene; } }
        /// <summary>现场是否有“故障熔管”待处理（K32-02 跌落式熔断器故障处理）。</summary>
        protected virtual bool HasFuseTube { get { return false; } }

        // 第 7 阶段现场设备初始状态（默认 = K32-03：检修结束待送电，全部断开）
        protected virtual bool InitialCap410On { get { return false; } }
        protected virtual bool InitialOut411Closed { get { return false; } }
        protected virtual bool InitialIn401Closed { get { return false; } }
        protected virtual bool InitialFuseClosed { get { return false; } }

        /// <summary>该步是否“操作跌落式熔断器”（先点「上风侧站位」，再按顺序点 A/B/C 三相）。</summary>
        protected virtual bool IsFuseOpStep(int step) { return false; }
        /// <summary>该熔断器操作步是合闸（true）还是分闸（false）。</summary>
        protected virtual bool FuseOpIsClose(int step) { return true; }
        /// <summary>该步是否必须在杆顶完成（电工没到顶先不判定）。</summary>
        protected virtual bool ClimberNeedsTop(int step) { return false; }
        /// <summary>某步完成 Toast 里的补充说明（分闸指示/检查读数等）。</summary>
        protected virtual string StepExtraNote(int step) { return ""; }
        /// <summary>第 7 阶段左栏“操作要点”文字。</summary>
        protected virtual string OperateTips { get { return ""; } }
        /// <summary>第 7 阶段现场顶部横幅（停电倒闸操作 / 处理故障 / 送电倒闸操作）。</summary>
        protected virtual string OperatePhaseBanner(int step) { return "倒闸操作"; }

        // 模拟屏（第 6 阶段）
        protected abstract string[] SimSteps { get; }
        protected abstract string[] SimExpect { get; }
        protected virtual string SimBayTitle { get { return "10kV 柱上 2# 变压器台区"; } }
        protected virtual string SimFuseHint { get { return "先合两边相 A、C，后合中间相 B"; } }
        protected virtual string SimCaption { get { return "唱票 → 复诵 → 确认 → 执行 · 按顺序点击设备"; } }

        // ------------------------------------------------------------ 工器具与防护用品（8 样 + 3 干扰项）

        static readonly ToolDef[] ToolCardDefs =
        {
            new ToolDef("绝缘操作杆", "ClimbPole/rod_key", 0),
            new ToolDef("高压验电器", "K3101/tool_lv_detector", 0),
            new ToolDef("接地线", "K3201/tool_groundwire", 0),
            new ToolDef("标示牌", "K3201/sign_noclose", 0),
            new ToolDef("绝缘手套", "K3201/tool_gloves", 1),
            new ToolDef("绝缘靴", "K3201/tool_shoes", 1),
            new ToolDef("安全帽", "K3201/tool_helmet", 1),
            new ToolDef("护目镜", "K3203/tool_goggles", 1),
            new ToolDef("工作服", "K3201/tool_worksuit", 1),
            new ToolDef("万用表（不需要）", "K3201/tool_multimeter", 2),
            new ToolDef("钳形电流表（不需要）", "K3201/ui_clamp", 2),
            new ToolDef("墨镜（不需要）", "K3201/tool_sunglasses", 2)
        };

        static readonly string[] RequiredToolNameList =
        {
            "绝缘操作杆", "高压验电器", "接地线", "标示牌", "绝缘手套", "绝缘靴", "安全帽", "护目镜", "工作服"
        };

        protected override ToolDef[] ToolCards { get { return ToolCardDefs; } }
        protected override int ToolNeedCount { get { return 9; } }
        protected override string[] RequiredToolNames { get { return RequiredToolNameList; } }

        // ------------------------------------------------------------ 现场设备状态

        protected bool wire401Removed, wireFuseRemoved;   // 1# / 2# 接地线已拆（仅接地场景）
        protected bool poleSignGround, poleSignNoClose;   // 电杆标示牌在位（仅接地场景）
        protected bool fuseClosedA, fuseClosedB, fuseClosedC;
        protected bool fuseCheckOpen, fuseCheckClosed;    // 熔断器位置检查（确已拉开 / 确已合上）
        protected bool fuseTubeFixed;                     // 故障熔管已更换并装回
        protected bool opAtUpwind;
        protected bool in401CheckOpen, in401CheckClosed, out411CheckOpen, out411CheckClosed;
        protected bool transNormalChecked, lvVoltageChecked;
        protected bool fenceRemoved, workHereSet;

        // 阶段 5 安全措施：在此工作牌
        protected bool measureWorkSignPlaced;

        // 阶段 6 模拟屏状态
        protected bool simWire401Removed, simSign401Ground, simSign401NoClose;
        protected bool simWireFuseRemoved, simPoleSignGround, simPoleSignNoClose;
        protected bool simFuseA, simFuseB, simFuseC;
        protected bool simIn401Closed, simOut411Closed, simCapOn, simTubeFixed;
        protected bool simFuseChecked, simIn401Checked, simOut411Checked, simTransChecked, simFenceRemoved;

        protected override void ResetBoardState()
        {
            base.ResetBoardState();
            wire401Removed = false;
            wireFuseRemoved = false;
            poleSignGround = HasGroundingScene;
            poleSignNoClose = HasGroundingScene;
            sign401Ground = HasGroundingScene;
            sign401NoClose = HasGroundingScene;
            in401Closed = InitialIn401Closed;
            out411Closed = InitialOut411Closed;
            cap410Closed = InitialCap410On;
            fenceSet = false;
            signFenceHung = false;
            fenceRemoved = false;
            workHereSet = false;
            fuseClosedA = fuseClosedB = fuseClosedC = InitialFuseClosed;
            fuseCheckOpen = fuseCheckClosed = fuseTubeFixed = false;
            opAtUpwind = false;
            in401CheckOpen = in401CheckClosed = out411CheckOpen = out411CheckClosed = false;
            transNormalChecked = lvVoltageChecked = false;
            ResetClimberState();
        }

        // 阶段 3 互检
        static readonly string[] PpeItemNames =
        {
            "安全帽帽带系紧", "长发收进帽内", "工作服穿戴规范", "绝缘手套完好", "绝缘靴完好", "防护眼镜佩戴"
        };
        static readonly string[] PpeItemNotes =
        {
            "帽带系紧、帽箍合适，防止低头掉落", "长发全部收进帽内，不得外露",
            "工作服扣好、袖口扎紧，无破损", "手套无破损、无潮湿，压气检漏合格",
            "绝缘靴鞋底完好、无破损受潮", "护目镜镜片无裂纹，佩戴到位"
        };
        protected readonly bool[] ppeChecks = new bool[6];
        protected int ppeCheckCount;

        // 阶段 5 安全措施：在此工作牌
        protected RectTransform measureWorkSignTarget;

        // 阶段 8 整理场地
        static readonly string[] FinishList = { "绝缘操作杆", "高压验电器", "接地线", "标示牌", "伸缩围栏" };
        static readonly string[] FinishIconKeys = { "ClimbPole/rod_key", "K3101/tool_lv_detector", "K3201/tool_groundwire", "K3201/sign_noclose", "K3201/ui_fence" };
        protected readonly bool[] finishDone = new bool[5];
        protected readonly RectTransform[] finishRects = new RectTransform[5];
        protected int finishDoneCount;

        protected override void OnStageEntered(K31Stage s)
        {
            if (s == K31Stage.Ppe)
            {
                ppeDone = false;
                Array.Clear(ppeChecks, 0, ppeChecks.Length);
                ppeCheckCount = 0;
            }
            else if (s == K31Stage.Measures)
            {
                measureWorkSignPlaced = false;
            }
            else if (s == K31Stage.Finish)
            {
                finishDoneCount = 0;
                Array.Clear(finishDone, 0, finishDone.Length);
            }
            else if (s == K31Stage.Operate)
            {
                workHereSet = measureWorkSignPlaced;
                // 从调试钩子直接跳进第 7 阶段时，保证现场有围栏/标示牌可拆（正常流程由阶段 5 设置）
                if (!measureFencePlaced && !measureSignPlaced && !measureWorkSignPlaced)
                {
                    fenceSet = true;
                    signFenceHung = true;
                    workHereSet = true;
                }
                SnapClimberForStage();
            }
        }

        /// <summary>第 7 阶段每一步对应的现场状态变化（由子类按自己的操作票实现）。</summary>
        protected abstract override void ApplyStepState(int step);

        protected override string DebugStageState()
        {
            string s = base.DebugStageState();
            if (stage == K31Stage.Ppe)
                s += " ppe=" + ppeCheckCount + "/6";
            else if (stage == K31Stage.Measures)
                s += " workSign=" + measureWorkSignPlaced;
            else if (stage == K31Stage.Simulate)
                s += " simFuse=" + (simFuseA ? "1" : "0") + (simFuseB ? "1" : "0") + (simFuseC ? "1" : "0")
                    + " simIn401=" + simIn401Closed + " simOut411=" + simOut411Closed + " simCap=" + simCapOn
                    + " simTube=" + simTubeFixed + " simFence=" + simFenceRemoved;
            else if (stage == K31Stage.Operate)
                s += " fuse=" + (fuseClosedA ? "1" : "0") + (fuseClosedB ? "1" : "0") + (fuseClosedC ? "1" : "0")
                    + " upwind=" + opAtUpwind + " wire=" + wire401Removed + "/" + wireFuseRemoved
                    + " signs=" + sign401Ground + "/" + sign401NoClose + "/" + poleSignGround + "/" + poleSignNoClose
                    + " in401=" + in401Closed + " out411=" + out411Closed + " cap410=" + cap410Closed
                    + " fuseChk=" + (fuseCheckOpen ? "O" : "") + (fuseCheckClosed ? "C" : "")
                    + " tube=" + fuseTubeFixed
                    + " fence=" + fenceSet + " fenceSign=" + signFenceHung + " workSign=" + workHereSet
                    + " climb=" + climbT.ToString("0.00");
            else if (stage == K31Stage.Finish)
                s += " packed=" + finishDoneCount + "/" + FinishList.Length;
            return s;
        }
    }
}
