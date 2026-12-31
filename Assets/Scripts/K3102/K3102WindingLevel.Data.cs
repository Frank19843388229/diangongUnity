using UnityEngine;

namespace K3102
{
    public partial class K3102WindingLevel
    {
        // ------------------------------------------------------------ 工器具与防护用品（视频清单）

        static readonly ToolDef[] ToolCardDefs =
        {
            new ToolDef("工频信号发生器", "K3201/equip_voltmeter", 0),
            new ToolDef("高压验电器", "K3201/tool_pen", 0),
            new ToolDef("低压验电器", "K3201/tool_pen", 0),
            new ToolDef("接地线", "K3201/tool_groundwire", 0),
            new ToolDef("标示牌", "K3201/sign_noclose", 0),
            new ToolDef("兆欧表", "K3201/tool_megger", 0),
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
            "工频信号发生器", "高压验电器", "低压验电器", "接地线", "标示牌", "兆欧表", "绝缘手套", "绝缘靴", "安全帽"
        };

        protected override ToolDef[] ToolCards { get { return ToolCardDefs; } }
        protected override int ToolNeedCount { get { return 9; } }
        protected override string[] RequiredToolNames { get { return RequiredToolNameList; } }

        // ------------------------------------------------------------ 阶段 8 绝缘测试（兆欧表交互参考 Scene2：开路 ∞ → 短路 0 → 绝缘测量；第 1 步直接点摇柄）
        int testPhase;      // 0 接线 1 开路试验 2 短路试验 3 对地绝缘测量 4 完成
        bool testRedWired, testBlackWired;   // 线夹是否已接到表体 L / E 接线柱
        bool testRedDone, testBlackDone;     // 线夹是否已夹到变压器测点
        float testCrankSpeed;                // 摇表角速度（°/s）
        float testCrankAngle;
        bool testCranking;
        float testNeedleAngle;
        float testRecordTimer;
        bool testOpenHinted, testShortHinted, testPairHinted, testWrongWiredHinted;
        string testReading = "—";
        bool testPolarityHinted;

        protected override void EnterStage8()
        {
            // 第 1 步直接点摇柄做开路试验，不再要求拖表笔接固定接线柱
            testPhase = 1;
            testRedWired = testBlackWired = false;
            testRedDone = testBlackDone = false;
            testCrankSpeed = 0f;
            testCrankAngle = 0f;
            testCranking = false;
            testNeedleAngle = 0f;
            testRecordTimer = 0f;
            testOpenHinted = testShortHinted = testPairHinted = testWrongWiredHinted = false;
            testPolarityHinted = false;
            testReading = "—";
            testRedLocal = TestClipStartR;
            testBlackLocal = TestClipStartB;
        }

        protected override string DebugStage8()
        {
            return " testPhase=" + testPhase + " wired=" + testRedWired + "/" + testBlackWired + " reading=" + testReading;
        }
    }
}
