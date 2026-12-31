using UnityEngine;

namespace K3101
{
    public partial class K3101OutgoingLevel
    {
        // ------------------------------------------------------------ 工器具与防护用品（视频清单）

        static readonly ToolDef[] ToolCardDefs =
        {
            new ToolDef("工频信号发生器", "K3201/equip_voltmeter", 0),
            new ToolDef("高压验电器", "K3201/tool_pen", 0),
            new ToolDef("低压验电器", "K3201/tool_pen", 0),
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
            "工频信号发生器", "高压验电器", "低压验电器", "接地线", "标示牌", "绝缘手套", "绝缘靴", "安全帽"
        };

        protected override ToolDef[] ToolCards { get { return ToolCardDefs; } }
        protected override int ToolNeedCount { get { return 8; } }
        protected override string[] RequiredToolNames { get { return RequiredToolNameList; } }

        // ------------------------------------------------------------ 阶段 8 故障排除

        int faultPhase;     // 0 关门 1 开门后 2 已发现故障点 3 已更换 4 灯已亮
        bool faultDoorHint, faultTriedSwitch;

        protected override void EnterStage8()
        {
            faultPhase = 0;
            faultDoorHint = faultTriedSwitch = false;
        }

        protected override string DebugStage8()
        {
            return " faultPhase=" + faultPhase;
        }
    }
}
