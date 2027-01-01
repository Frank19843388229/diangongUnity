using UnityEngine;
using K31Shared;

namespace K3106
{
    public partial class K3106SendPowerLevel
    {
        // ------------------------------------------------------------ 工器具与防护用品（同 10/0.4kV 成套开关柜检修后送电作业：7 样）

        static readonly ToolDef[] ToolCardDefs =
        {
            new ToolDef("工频信号发生器", "K3201/equip_voltmeter", 0),
            new ToolDef("低压验电器", "K3101/tool_lv_detector", 0),
            new ToolDef("接地线", "K3201/tool_groundwire", 0),
            new ToolDef("标示牌", "K3201/sign_noclose", 0),
            new ToolDef("绝缘手套", "K3201/tool_gloves", 1),
            new ToolDef("绝缘靴", "K3201/tool_shoes", 1),
            new ToolDef("安全帽", "K3201/tool_helmet", 1),
            new ToolDef("万用表（不需要）", "K3201/tool_multimeter", 2),
            new ToolDef("钳形电流表（不需要）", "K3201/ui_clamp", 2),
            new ToolDef("螺丝刀（不需要）", "K3201/tool_screwdriver", 2),
            new ToolDef("手电筒（不需要）", "K3201/tool_flashlight", 2)
        };

        static readonly string[] RequiredToolNameList =
        {
            "工频信号发生器", "低压验电器", "接地线", "标示牌", "绝缘手套", "绝缘靴", "安全帽"
        };

        protected override ToolDef[] ToolCards { get { return ToolCardDefs; } }
        protected override int ToolNeedCount { get { return 7; } }
        protected override string[] RequiredToolNames { get { return RequiredToolNameList; } }

        // ------------------------------------------------------------ 送电倒闸操作票（22 步，视频评分表原题）

        static readonly string[] SendTicketSteps =
        {
            "拆除 1#变压器低压侧 1#接地线。",
            "取下 401 进线开关操作把手上“已接地”标示牌。",
            "取下 401 进线开关操作把手上“禁止合闸、有人工作”标示牌。",
            "检查 401 进线开关在断开位置。",
            "取下 211 出线开关操作把手上“禁止合闸、有人工作”标示牌。",
            "拆除 201 进线柜、201-41 计量柜、49PT 柜周围围栏，取下“止步、高压危险”标示牌。",
            "取下 211-7 接地刀闸操作把手上“已接地”标示牌。",
            "合上 211 出线开关控制电源。",
            "合上 211 出线开关储能电源。",
            "拉开 211-7 接地刀闸。",
            "检查 211-7 接地刀闸确已拉开。",
            "将 211 出线开关手车摇至工作位置。",
            "检查 211 出线开关手车在工作位置。",
            "合上 211 出线开关。",
            "检查 211 出线开关确已合上。",
            "将 401 进线开关摇至工作位置。",
            "检查 401 进线开关在工作位置。",
            "合上 401 进线开关。",
            "检查 401 进线开关确已合上。",
            "合上 411 各出线开关。",
            "检查 411 各出线开关确已合上。",
            "投入 410 电容器组。"
        };

        static readonly string[] SendTicketTargets =
        {
            "TransGround", "401Handle", "401Handle", "401Check", "211Handle", "Fence",
            "211GroundLever", "211Ctrl", "211Store", "211GroundSwitch", "211GroundCheck",
            "211Handcart", "211PosCheck", "211Switch", "211Check", "401Handcart",
            "401PosCheck", "401Switch", "401Check", "411Switch", "411Check", "410Switch"
        };

        static readonly int[] SendTicketSignNeeded =
        {
            -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1
        };

        static readonly string[] SendTicketDoneHints =
        {
            "1# 接地线已拆除",
            "已取 401 开关“已接地”牌",
            "已取 401 开关“禁止合闸、有人工作”牌",
            "401 进线开关确在断开位置",
            "已取 211 开关“禁止合闸、有人工作”牌",
            "围栏及“止步、高压危险”牌已拆除",
            "已取 211-7“已接地”牌",
            "211 控制电源已合上",
            "211 储能电源已合上",
            "211-7 接地刀闸已拉开",
            "211-7 接地刀闸确已拉开",
            "211 手车已摇至工作位",
            "211 手车确在工作位",
            "211 出线开关已合上",
            "211 出线开关确已合上",
            "401 手车已摇至工作位",
            "401 手车确在工作位",
            "401 进线开关已合上",
            "401 进线开关确已合上",
            "411 各出线开关已合上",
            "411 各出线开关确已合上",
            "410 电容器组已投入运行"
        };

        static readonly int[] SendTicketBlanks = { 0, 6, 9, 11, 13, 19 };

        static readonly string[] SendTicketPoolCorrect =
        {
            "拆除 1#变压器低压侧 1#接地线。",
            "取下 211-7 接地刀闸操作把手上“已接地”标示牌。",
            "拉开 211-7 接地刀闸。",
            "将 211 出线开关手车摇至工作位置。",
            "合上 211 出线开关。",
            "合上 411 各出线开关。"
        };

        static readonly string[] SendTicketPoolWrong =
        {
            "合上 211-7 接地刀闸。",
            "将 211 出线开关手车摇至试验位置。",
            "拉开 411 各出线开关。"
        };

        static readonly int[] SendTicketRows = { 0, 2, 3, 6, 9, 10, 11, 13, 15, 17, 19, 21 };

        static readonly string[] SendRuleStepTexts =
        {
            "拆除 1#变压器低压侧 1#接地线。", "合上 211 出线开关。"
        };

        protected override string[] StepTexts { get { return SendTicketSteps; } }
        protected override string[] StepTargets { get { return SendTicketTargets; } }
        protected override int[] StepSignNeeded { get { return SendTicketSignNeeded; } }
        protected override string[] StepDoneHints { get { return SendTicketDoneHints; } }
        protected override int[] StepBlanks { get { return SendTicketBlanks; } }
        protected override string[] StepPoolCorrect { get { return SendTicketPoolCorrect; } }
        protected override string[] StepPoolWrong { get { return SendTicketPoolWrong; } }
        protected override int[] TicketRowsShown { get { return SendTicketRows; } }
        protected override string[] RuleStepTexts { get { return SendRuleStepTexts; } }

        protected override bool SignsRemovedByClick { get { return true; } }
        protected override int GroundWireStep { get { return 0; } }
        protected override bool GroundWireNeedsDrag { get { return false; } }
        protected override bool MeasureSetsFence { get { return false; } }

        // ------------------------------------------------------------ 现场初始状态：检修结束、待送电

        protected override void ResetBoardState()
        {
            cap410Closed = false;
            out411Closed = false;
            in401Closed = false;
            out211Closed = false;
            in401Test = true;
            out211Test = true;
            ground211Closed = true;
            storePowerOn = false;
            ctrlPowerOn = false;
            lamp211Lit = false;
            sign211Switch = true;
            sign211Ground = true;
            signCableDoor = false;
            sign401Ground = true;
            sign401NoClose = true;
            fenceSet = true;
            signFenceHung = true;
            transVerified = true;
            transGrounded = true;
            cableDoorOpen = false;
            lampFaultFound = false;
            lampReplaced = false;
            lampOn = false;
        }

        // ------------------------------------------------------------ 阶段 5 安全措施检查状态

        bool measureCheckFence, measureCheckSigns, measureCheckGround;

        protected override void OnStageEntered(K31Stage s)
        {
            if (s == K31Stage.Measures)
                measureCheckFence = measureCheckSigns = measureCheckGround = false;
        }

        protected override string DebugStage8() { return ""; }
    }
}
