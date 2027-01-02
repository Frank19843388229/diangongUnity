using System;
using System.Collections.Generic;
using UnityEngine;

namespace K31Shared
{
    public enum K31SignKind { NoClose = 0, Grounded, HighVoltage, WorkHere }

    public abstract partial class K31BaseLevel
    {
        // ------------------------------------------------------------ 标示牌

        protected static readonly string[] SignLabel =
        {
            "禁止合闸\n有人工作", "已接地", "止步\n高压危险", "在此工作"
        };

        protected static Color SignInk(K31SignKind k) => k == K31SignKind.WorkHere ? Hex("#15803D") : Hex("#C81E1E");

        // ------------------------------------------------------------ 倒闸操作票（25 步，视频原题）

        protected static readonly string[] TicketStepText =
        {
            "退出 410 电容器组。",
            "拉开 411 各出线开关。",
            "检查 411 各出线开关确已拉开。",
            "拉开 401 进线开关。",
            "检查 401 进线开关确已拉开。",
            "将 401 进线开关摇至试验位置。",
            "检查 401 进线开关在试验位置。",
            "检查 211 出线带电显示器三相灯亮。",
            "拉开 211 出线开关。",
            "检查 211 出线开关确已拉开。",
            "检查 211 出线带电显示器三相灯灭。",
            "将 211 出线开关手车摇至试验位置。",
            "检查 211 出线开关手车在试验位置。",
            "合上 211-7 接地刀闸。",
            "检查 211-7 接地刀闸确已合上。",
            "拉开 211 出线开关储能电源。",
            "拉开 211 出线开关控制电源。",
            "在 211 出线开关操作把手上悬挂“禁止合闸、有人工作”标示牌。",
            "在 211-7 接地刀闸操作把手上悬挂“已接地”标示牌。",
            "在 201 进线柜、201-41 计量柜、49PT 柜周边装设围栏，悬挂“止步、高压危险”标示牌。",
            "在 211 出线柜电缆室门处悬挂“在此工作”标示牌。",
            "在 1# 变压器低压侧验电，确认无电。",
            "在 1# 变压器低压侧挂 1# 接地线。",
            "在 401 进线开关操作把手上悬挂“已接地”标示牌。",
            "在 401 进线开关操作把手上悬挂“禁止合闸、有人工作”标示牌。"
        };

        /// <summary>每步在设备场景里对应的可操作目标（按钮 / 拖放点）名。</summary>
        protected static readonly string[] TicketTarget =
        {
            "410Switch", "411Switch", "411Check", "401Switch", "401Check", "401Handcart", "401PosCheck",
            "211Display", "211Switch", "211Check", "211Display", "211Handcart", "211PosCheck",
            "211GroundSwitch", "211GroundCheck", "211Store", "211Ctrl", "211Handle", "211GroundLever",
            "Fence", "211CableDoor", "TransVerify", "TransGround", "401Handle", "401Handle"
        };

        /// <summary>悬挂标示牌步骤所需的牌型；-1 表示不是挂牌步骤。</summary>
        protected static readonly int[] TicketSignNeeded =
        {
            -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1,
            (int)K31SignKind.NoClose, (int)K31SignKind.Grounded, -1,
            (int)K31SignKind.WorkHere, -1, -1, (int)K31SignKind.Grounded, (int)K31SignKind.NoClose
        };

        /// <summary>现场设备上的确认提示（执行成功后显示）。</summary>
        protected static readonly string[] TicketDoneHint =
        {
            "410 电容器组已退出运行", "411 各出线开关已拉开", "411 出线开关确已拉开（分闸位置）",
            "401 进线开关已拉开", "401 进线开关确已拉开（分闸位置）", "401 进线开关手车已摇至试验位置",
            "401 进线开关确在试验位置", "211 出线带电显示器三相灯亮（有电）", "211 出线开关已拉开",
            "211 出线开关确已拉开", "211 出线带电显示器三相灯灭（无电）", "211 出线开关手车已摇至试验位置",
            "211 出线开关手车确在试验位置", "211-7 接地刀闸已合上", "211-7 接地刀闸确已合上",
            "211 出线开关储能电源已拉开", "211 出线开关控制电源已拉开", "已挂“禁止合闸、有人工作”牌",
            "已挂“已接地”牌", "围栏及“止步、高压危险”标示牌已设置到位", "已挂“在此工作”牌",
            "1# 变压器低压侧验明无电（0V）", "1# 接地线已挂在 1# 变压器低压侧", "已挂“已接地”牌",
            "已挂“禁止合闸、有人工作”牌"
        };

        // ------------------------------------------------------------ 操作票"完善操作票"小游戏：6 个空 + 备选

        protected static readonly int[] TicketBlanks = { 3, 8, 11, 13, 22, 17 };       // 票面空位对应上面的完整操作
        protected static readonly string[] TicketPoolCorrect =
        {
            "拉开 401 进线开关。", "拉开 211 出线开关。", "将 211 出线开关手车摇至试验位置。",
            "合上 211-7 接地刀闸。", "在 1# 变压器低压侧挂 1# 接地线。",
            "在 211 出线开关操作把手上悬挂“禁止合闸、有人工作”标示牌。"
        };
        protected static readonly string[] TicketPoolWrong =
        {
            "合上 201 进线开关。", "拉开 410 接地刀闸。", "在 401 进线开关操作把手上悬挂“在此工作”标示牌。"
        };

        // ------------------------------------------------------------ 可被子类覆盖的操作票数据（默认 K31-01/K31-02 停电 25 步）

        protected virtual string[] StepTexts { get { return TicketStepText; } }
        protected virtual string[] StepTargets { get { return TicketTarget; } }
        protected virtual int[] StepSignNeeded { get { return TicketSignNeeded; } }
        protected virtual string[] StepDoneHints { get { return TicketDoneHint; } }
        protected virtual int[] StepBlanks { get { return TicketBlanks; } }
        protected virtual string[] StepPoolCorrect { get { return TicketPoolCorrect; } }
        protected virtual string[] StepPoolWrong { get { return TicketPoolWrong; } }
        protected virtual int[] TicketRowsShown { get { return TicketRows; } }
        protected virtual string[] RuleStepTexts { get { return RuleStepText; } }

        // ------------------------------------------------------------ 工器具与防护用品（视频清单）

        protected struct ToolDef
        {
            public string name, sprite;
            public int kind;    // 0 工具仪表 1 防护用品
            public ToolDef(string n, string s, int k) { name = n; sprite = s; kind = k; }
        }

        // ------------------------------------------------------------ 现场设备状态

        protected bool cap410Closed, out411Closed, in401Closed, out211Closed;
        protected bool in401Test, out211Test, ground211Closed, storePowerOn, ctrlPowerOn, lamp211Lit;
        protected bool sign211Switch, sign211Ground, signCableDoor, sign401Ground, sign401NoClose;
        protected bool fenceSet, signFenceHung;
        protected bool transVerified, transGrounded;
        protected bool cableDoorOpen, lampFaultFound, lampReplaced, lampOn;

        /// <summary>第 5 阶段（安全措施）是否给第 7 阶段现场保留围栏/标示牌（停电类关卡为 true）。</summary>
        protected virtual bool MeasureSetsFence { get { return true; } }

        protected virtual void ResetBoardState()
        {
            cap410Closed = true;
            out411Closed = true;
            in401Closed = true;
            out211Closed = true;
            in401Test = false;
            out211Test = false;
            ground211Closed = false;
            storePowerOn = true;
            ctrlPowerOn = true;
            lamp211Lit = true;
            sign211Switch = false;
            sign211Ground = false;
            signCableDoor = false;
            sign401Ground = false;
            sign401NoClose = false;
            fenceSet = false;
            signFenceHung = false;
            transVerified = false;
            transGrounded = false;
            cableDoorOpen = false;
            lampFaultFound = false;
            lampReplaced = false;
            lampOn = false;
        }

        /// <summary>该步需要的标示牌是否已挂 / 状态是否满足。</summary>
        protected bool SignHung(int step)
        {
            switch (step)
            {
                case 17: return sign211Switch;
                case 18: return sign211Ground;
                case 20: return signCableDoor;
                case 23: return sign401Ground;
                case 24: return sign401NoClose;
                case 19: return fenceSet && signFenceHung;
                case 22: return transGrounded;
            }
            return false;
        }

        protected void SetSignHung(int step)
        {
            switch (step)
            {
                case 17: sign211Switch = true; break;
                case 18: sign211Ground = true; break;
                case 20: signCableDoor = true; break;
                case 23: sign401Ground = true; break;
                case 24: sign401NoClose = true; break;
                case 22: transGrounded = true; break;
            }
        }

        // ------------------------------------------------------------ 各阶段临时状态

        // 阶段 1 操作票
        protected readonly int[] ticketFilled = { -1, -1, -1, -1, -1, -1 };   // 每个空填了备选池的哪一项
        protected int ticketActiveBlank = -1;
        protected bool ticketSigned, ticketChecked;
        protected readonly List<int> ticketPoolOrder = new List<int>();

        // 阶段 2 工器具
        protected bool[] toolPicked;
        protected int toolPickedCount;

        // 阶段 3 穿戴劳保
        protected bool ppeHelmetOn, ppeFitOk, ppeGlovesOn, ppeShoesOn, ppeDone;
        protected float ppeFit;

        // 阶段 4 监护复诵
        protected int rulePhase, ruleStep;
        protected string ruleBubble = "";

        // 阶段 5 安全措施
        protected bool measureFencePlaced, measureSignPlaced;
        protected readonly bool[] measureToolsPlaced = new bool[4];
        protected static readonly string[] MeasureToolNames = { "工频信号发生器", "低压验电器", "接地线", "标示牌" };
        protected static readonly string[] MeasureToolSprites = { "K3201/equip_voltmeter", "K3101/tool_lv_detector", "K3201/tool_groundwire", "K3201/sign_noclose" };
        protected float measureHintTimer;

        // 阶段 6 模拟屏
        protected int simStep;
        protected bool simCapOff, simOut411Off, simIn401Off, simIn401Test;

        // 阶段 7 倒闸操作
        protected int opStep;
        protected int opPhase;        // 固定为 3（待执行）：点击设备图片 / 拖牌直接执行，不再点按钮复诵确认
        protected bool opAdvancing;
        protected string opBubble = "";

        // 阶段 9 整理场地
        protected readonly bool[] finishPacked = new bool[4];
        protected static readonly string[] FinishItems = { "工频信号发生器", "低压验电器", "接地线", "标示牌" };
        protected static readonly string[] FinishSprites = { "K3201/equip_voltmeter", "K3101/tool_lv_detector", "K3201/tool_groundwire", "K3201/sign_noclose" };
        protected int finishPackedCount;

        // ------------------------------------------------------------ 进入阶段时的状态初始化

        protected virtual void OnStageEntered(K31Stage s) { }

        protected void EnterStageData(K31Stage s)
        {
            switch (s)
            {
                case K31Stage.Ticket:
                    for (int i = 0; i < ticketFilled.Length; i++) ticketFilled[i] = -1;
                    ticketActiveBlank = -1;
                    ticketSigned = ticketChecked = false;
                    BuildTicketPool();
                    break;
                case K31Stage.Tools:
                    if (toolPicked == null || toolPicked.Length != ToolCards.Length) toolPicked = new bool[ToolCards.Length];
                    Array.Clear(toolPicked, 0, toolPicked.Length);
                    toolPickedCount = 0;
                    break;
                case K31Stage.Ppe:
                    ppeHelmetOn = ppeFitOk = ppeGlovesOn = ppeShoesOn = ppeDone = false;
                    ppeFit = 0f;
                    break;
                case K31Stage.Rules:
                    rulePhase = 0;
                    ruleStep = 0;
                    ruleBubble = "";
                    break;
                case K31Stage.Measures:
                    measureFencePlaced = measureSignPlaced = false;
                    fenceSet = false;
                    signFenceHung = false;
                    Array.Clear(measureToolsPlaced, 0, measureToolsPlaced.Length);
                    measureHintTimer = 0f;
                    break;
                case K31Stage.Simulate:
                    ResetSimState();
                    break;
                case K31Stage.Operate:
                    opStep = 0;
                    opPhase = 3;
                    opAdvancing = false;
                    opBubble = "请监护人唱票，操作人复诵";
                    ResetBoardState();
                    if (MeasureSetsFence)
                    {
                        // 第 5 步安全措施里的围栏与标示牌保留到现场（未做也能在第 20 步补装）
                        fenceSet = measureFencePlaced;
                        signFenceHung = measureSignPlaced;
                    }
                    break;
                case K31Stage.Fault:
                    if (HasStage8) EnterStage8();
                    break;
                case K31Stage.Finish:
                    Array.Clear(finishPacked, 0, finishPacked.Length);
                    finishPackedCount = 0;
                    finishResultShown = false;
                    break;
            }
            OnStageEntered(s);
        }

        protected void BuildTicketPool()
        {
            ticketPoolOrder.Clear();
            int total = StepPoolCorrect.Length + StepPoolWrong.Length;
            for (int i = 0; i < total; i++) ticketPoolOrder.Add(i);
            // 每次进入/重玩随机打乱备选操作顺序
            for (int i = ticketPoolOrder.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                int tmp = ticketPoolOrder[i];
                ticketPoolOrder[i] = ticketPoolOrder[j];
                ticketPoolOrder[j] = tmp;
            }
        }

        protected string TicketPoolText(int id)
        {
            if (id < StepPoolCorrect.Length) return StepPoolCorrect[id];
            return StepPoolWrong[id - StepPoolCorrect.Length];
        }

        protected bool TicketPoolIsCorrect(int id)
        {
            return id >= 0 && id < StepPoolCorrect.Length;
        }

        /// <summary>空位对应的正确备选项 id（与 StepBlanks 顺序一致）。</summary>
        protected int BlankCorrectId(int blank)
        {
            int step = StepBlanks[blank];
            for (int i = 0; i < StepBlanks.Length; i++)
                if (StepBlanks[i] == step) return i;
            return -1;
        }

        protected virtual string DebugStageState()
        {
            switch (stage)
            {
                case K31Stage.Ticket:
                    return " blanks=" + FilledBlankCount() + "/" + StepBlanks.Length + " signed=" + ticketSigned;
                case K31Stage.Tools:
                    return " picked=" + toolPickedCount;
                case K31Stage.Ppe:
                    return " helmet=" + ppeHelmetOn + " fit=" + ppeFit.ToString("0.00") + " fitOk=" + ppeFitOk + " gloves=" + ppeGlovesOn + " shoes=" + ppeShoesOn;
                case K31Stage.Rules:
                    return " phase=" + rulePhase + " step=" + ruleStep;
                case K31Stage.Measures:
                    return " fence=" + measureFencePlaced + " sign=" + measureSignPlaced + " tools=" + MeasureToolPlacedCount();
                case K31Stage.Simulate:
                    return " simStep=" + simStep;
                case K31Stage.Operate:
                    return " opStep=" + opStep + " opPhase=" + opPhase;
                case K31Stage.Fault:
                    return DebugStage8();
                case K31Stage.Finish:
                    return " packed=" + finishPackedCount;
            }
            return "";
        }

        protected int FilledBlankCount()
        {
            int n = 0;
            for (int i = 0; i < ticketFilled.Length; i++) if (ticketFilled[i] >= 0) n++;
            return n;
        }

        protected int MeasureToolPlacedCount()
        {
            int n = 0;
            for (int i = 0; i < measureToolsPlaced.Length; i++) if (measureToolsPlaced[i]) n++;
            return n;
        }
    }
}
