using System.Collections.Generic;
using UnityEngine;
using K31WiringShared;

namespace K3103Wiring
{
    /// <summary>
    /// K31-03 数据层：导线颜色、器件排版、端子坐标、接线答案（电气网络）。
    /// 端子坐标一律记「原图像素」（x 向右、y 向下，原点在图片左上角），运行时按子精灵 rect 换算成世界坐标，
    /// 图片重抠、缩放或重新排版后只改这里，不用动交互和 UI。
    /// </summary>
    public partial class K3103WiringLevel : K31WiringBase
    {
        // =====================================================================
        //  器件（场景里的 Sprite 根对象，命名 = 图片文件名 + _0）
        // =====================================================================
        static readonly string[] PartFileList =
        {
            "qf_3p", "fu1_3p", "fu2_2p", "buttons_3", "km_contactor", "fr_thermal", "motor_3ph"
        };
        static readonly string[] PartDisplay =
        {
            "QF 总闸", "FU1 主电路熔断器", "FU2 控制回路熔断器", "按钮盒", "KM 交流接触器", "FR 热继电器", "三相异步电动机"
        };
        const int P_QF = 0, P_FU1 = 1, P_FU2 = 2, P_BTN = 3, P_KM = 4, P_FR = 5, P_MOTOR = 6;
        // 器件基础缩放（按原图 100 px = 1 单位）：QF/FU/KM/FR/电机按原图宽度、按钮盒按原图高度换算
        static readonly float[] PartScale = { 0.99476f, 0.92105f, 0.92308f, 1.25523f, 0.99138f, 0.94421f, 0.91195f };

        // 排版：主回路 QF → FU1 → KM → FR → 电机 沿「左上 → 右下」一级级下行，
        // 上一级器件的下端子正对下一级器件的上端子，导线都是干净的 S 形，不压别的器件。
        // 桌面（宽高比 < 1.8）：台阶铺满画面，FU2 在 KM 正上方（控制电源从 QF 下口过来），按钮盒在右上空区。
        static readonly Vector2[] DesktopLayoutPos =
        {
            new Vector2(-4.16f, 3.35f), new Vector2(-2.28f, 1.52f), new Vector2(1.0f, 3.15f), new Vector2(3.6f, 2.35f),
            new Vector2(-0.36f, -0.18f), new Vector2(1.68f, -1.62f), new Vector2(3.96f, -3.41f)
        };
        const float DesktopScale = 0.70f, DesktopBtnScale = 1.0f;
        // 手机横屏（宽高比 ≥ 1.8，底部接线条占 25% 高度）：同一套台阶尽量放大（上下顶到视图边缘），按钮盒原尺寸放右侧空区。
        // 0.76 是高度允许的上限：再大电机就出画面；此时最密的热继电器端子间距约 0.29。
        // QF 再压低一点：底部接线条展开时相机会下移，电源圆点上方的 L1/L2/L3 标签不能被顶边裁掉
        static readonly Vector2[] MobileLayoutPos =
        {
            new Vector2(-6.2f, 2.9f), new Vector2(-4.33f, 1.147f), new Vector2(-1.0f, 3.25f), new Vector2(5.2f, 1.9f),
            new Vector2(-2.32f, -0.617f), new Vector2(-0.18f, -2.027f), new Vector2(2.19f, -3.4f)
        };
        const float MobileScale = 0.76f, MobileBtnScale = 1.0f;

        protected override float PartScaleOf(int i, bool mobile)
        {
            if (i == P_BTN) return PartScale[i] * (mobile ? MobileBtnScale : DesktopBtnScale);
            return PartScale[i] * (mobile ? MobileScale : DesktopScale);
        }

        protected override string[] PartFiles { get { return PartFileList; } }
        protected override Vector2[] DesktopPos { get { return DesktopLayoutPos; } }
        protected override Vector2[] MobilePos { get { return MobileLayoutPos; } }


        protected override void BuildTermDefs()
        {
            defs.Clear();

            // ---- QF 总闸：上进线、下出线 ----
            DefPart("QF_IN_L1", P_QF, 34.1f, 40.0f, "QF 进线 L1");
            DefPart("QF_IN_L2", P_QF, 94.1f, 40.0f, "QF 进线 L2");
            DefPart("QF_IN_L3", P_QF, 154.3f, 40.3f, "QF 进线 L3");
            // 下口标签放右下：导线从端子正下方出线，文字不让开会被压住
            DefPart("QF_OUT_L1", P_QF, 34.2f, 242.0f, "QF 出线 L1", "L1", 0.19f, -0.24f);
            DefPart("QF_OUT_L2", P_QF, 94.2f, 242.1f, "QF 出线 L2", "L2", 0.19f, -0.24f);
            DefPart("QF_OUT_L3", P_QF, 154.5f, 242.0f, "QF 出线 L3", "L3", 0.19f, -0.24f);

            // ---- FU1 主电路熔断器 ----
            DefPart("FU1_IN_L1", P_FU1, 34.7f, 21.5f, "FU1 进线 L1", "L1", 0.19f, 0.24f);
            DefPart("FU1_IN_L2", P_FU1, 94.8f, 21.6f, "FU1 进线 L2", "L2", 0.19f, 0.24f);
            DefPart("FU1_IN_L3", P_FU1, 154.8f, 21.4f, "FU1 进线 L3", "L3", 0.19f, 0.24f);
            DefPart("FU1_OUT_L1", P_FU1, 34.7f, 221.8f, "FU1 出线 L1", "L1", 0.19f, -0.24f);
            DefPart("FU1_OUT_L2", P_FU1, 94.8f, 222.0f, "FU1 出线 L2", "L2", 0.19f, -0.24f);
            DefPart("FU1_OUT_L3", P_FU1, 155.0f, 221.9f, "FU1 出线 L3", "L3", 0.19f, -0.24f);

            // ---- FU2 控制回路熔断器 ----
            DefPart("FU2_IN1", P_FU2, 34.1f, 21.3f, "FU2 进线 1（控制电源 L1）", "1", 0.17f, 0.24f);
            DefPart("FU2_IN2", P_FU2, 94.1f, 21.3f, "FU2 进线 2（控制电源 L2）", "2", 0.17f, 0.24f);
            DefPart("FU2_OUT1", P_FU2, 34.0f, 221.9f, "FU2 出线 1", "1", 0.17f, -0.24f);
            DefPart("FU2_OUT2", P_FU2, 94.1f, 221.9f, "FU2 出线 2", "2", 0.17f, -0.24f);

            // ---- 按钮盒：上红 SB3 停止 / 中黑 SB1 点动（复合）/ 下绿 SB2 连续启动 ----
            // 图片上每个按钮的 4 个端子画的是原理图符号：红圈 = 常闭（右上 + 左下，红线闭合），绿圈 = 常开（左上 + 右下，绿线断开）。
            // 左列端子标奇数号（标在盒左侧），右列标偶数号（标在盒右侧）；本电路用不到的触点（SB3 常开、SB2 常闭）不开放
            DefPart("SB3_12", P_BTN, 47.6f, 13.4f, "SB3 停止按钮 常闭 12", "12", 0.2f, 0f, TextAnchor.MiddleLeft, 0.42f, true, null, 22, 0);
            DefPart("SB3_11", P_BTN, 12.5f, 51.3f, "SB3 停止按钮 常闭 11", "SB3·11", -0.2f, 0f, TextAnchor.MiddleRight, 0.42f, false, null, 22, 0);
            DefPart("SB1_23", P_BTN, 12.5f, 93.9f, "SB1 点动按钮 常开 23", "SB1·23", -0.2f, 0f, TextAnchor.MiddleRight, 0.42f, false, null, 22, 0);
            DefPart("SB1_12", P_BTN, 47.4f, 93.7f, "SB1 点动按钮 常闭 12", "12", 0.2f, 0f, TextAnchor.MiddleLeft, 0.42f, true, null, 22, 0);
            DefPart("SB1_11", P_BTN, 12.5f, 131.5f, "SB1 点动按钮 常闭 11", "SB1·11", -0.2f, 0f, TextAnchor.MiddleRight, 0.42f, false, null, 22, 0);
            DefPart("SB1_24", P_BTN, 47.8f, 132.7f, "SB1 点动按钮 常开 24", "24", 0.2f, 0f, TextAnchor.MiddleLeft, 0.42f, true, null, 22, 0);
            DefPart("SB2_13", P_BTN, 12.5f, 174.0f, "SB2 启动按钮 常开 13", "SB2·13", -0.2f, 0f, TextAnchor.MiddleRight, 0.42f, false, null, 22, 0);
            DefPart("SB2_14", P_BTN, 47.8f, 213.5f, "SB2 启动按钮 常开 14", "14", 0.2f, 0f, TextAnchor.MiddleLeft, 0.42f, true, null, 22, 0);

            // ---- KM 交流接触器：线圈 A1 / A2（上、下各一个 A2）、主触点 1/L1·3/L2·5/L3 → 2/T1·4/T2·6/T3、辅助常开 13NO·14NO ----
            DefPart("KM_A1", P_KM, 52.2f, 20.2f, "KM 线圈 A1", "", 0f, 0.28f, TextAnchor.MiddleCenter, 0.42f, false, null, 26);
            DefPart("KM_A2T", P_KM, 172.5f, 18.8f, "KM 线圈 A2（上）", "", 0f, 0.28f, TextAnchor.MiddleCenter, 0.42f, false, "KM_A2", 26);
            DefPart("KM_1L1", P_KM, 32.3f, 58.0f, "KM 主触点 1/L1", "", 0f, 0.28f, TextAnchor.MiddleCenter, 0.42f, false, null, 28);
            DefPart("KM_3L2", P_KM, 92.3f, 58.0f, "KM 主触点 3/L2", "", 0f, 0.28f, TextAnchor.MiddleCenter, 0.42f, false, null, 28);
            DefPart("KM_5L3", P_KM, 152.6f, 58.0f, "KM 主触点 5/L3", "", 0f, 0.28f, TextAnchor.MiddleCenter, 0.42f, false, null, 28);
            DefPart("KM_13NO", P_KM, 212.6f, 58.1f, "KM 辅助常开 13NO", "", 0f, 0.28f, TextAnchor.MiddleCenter, 0.42f, false, null, 28);
            DefPart("KM_2T1", P_KM, 32.3f, 239.9f, "KM 主触点 2/T1", "", 0f, 0.28f, TextAnchor.MiddleCenter, 0.42f, false, null, 30);
            DefPart("KM_4T2", P_KM, 92.4f, 239.8f, "KM 主触点 4/T2", "", 0f, 0.28f, TextAnchor.MiddleCenter, 0.42f, false, null, 30);
            DefPart("KM_6T3", P_KM, 152.5f, 239.8f, "KM 主触点 6/T3", "", 0f, 0.28f, TextAnchor.MiddleCenter, 0.42f, false, null, 30);
            DefPart("KM_14NO", P_KM, 212.6f, 240.0f, "KM 辅助常开 14NO", "", 0f, 0.28f, TextAnchor.MiddleCenter, 0.42f, false, null, 28);
            DefPart("KM_A2B", P_KM, 172.5f, 279.1f, "KM 线圈 A2（下）", "", 0f, -0.24f, TextAnchor.MiddleCenter, 0.42f, false, "KM_A2", 26);

            // ---- FR 热继电器：主回路上进下出；右侧辅助触点 95/96 常闭（本电路用，导线从上方进出）、97/98 常开（不用）----
            DefPart("FR_L1_IN", P_FR, 34.0f, 51.2f, "FR 主回路进线 L1", "L1", 0f, 0.24f, TextAnchor.MiddleCenter, 0.42f, true, null, 26);
            DefPart("FR_L2_IN", P_FR, 74.0f, 51.5f, "FR 主回路进线 L2", "L2", 0f, 0.24f, TextAnchor.MiddleCenter, 0.42f, true, null, 26);
            DefPart("FR_L3_IN", P_FR, 114.9f, 51.1f, "FR 主回路进线 L3", "L3", 0f, 0.24f, TextAnchor.MiddleCenter, 0.42f, true, null, 26);
            DefPart("FR_T1_OUT", P_FR, 33.9f, 149.0f, "FR 主回路出线 T1", "T1", 0f, -0.26f, TextAnchor.MiddleCenter, 0.42f, true, null, 34);
            DefPart("FR_T2_OUT", P_FR, 74.0f, 149.3f, "FR 主回路出线 T2", "T2", 0f, -0.26f, TextAnchor.MiddleCenter, 0.42f, true, null, 34);
            DefPart("FR_T3_OUT", P_FR, 114.0f, 149.3f, "FR 主回路出线 T3", "T3", 0f, -0.26f, TextAnchor.MiddleCenter, 0.42f, true, null, 34);
            DefPart("FR_96", P_FR, 174.0f, 127.1f, "FR 常闭触点 96", "", 0f, 0f, TextAnchor.MiddleCenter, 0.42f, false, null, 22, 1);
            DefPart("FR_95", P_FR, 214.1f, 127.2f, "FR 常闭触点 95", "", 0f, 0f, TextAnchor.MiddleCenter, 0.42f, false, null, 22, 1);
            DefPart("FR_97", P_FR, 174.2f, 167.3f, "FR 常开触点 97（本电路不用）", "", 0f, 0f, TextAnchor.MiddleCenter, 0.42f, false, null, 22);
            DefPart("FR_98", P_FR, 214.1f, 167.2f, "FR 常开触点 98（本电路不用）", "", 0f, 0f, TextAnchor.MiddleCenter, 0.42f, false, null, 22);

            // ---- 电动机：U / V / W，外壳 PE ----
            DefPart("M_U", P_MOTOR, 160.3f, 19.2f, "电机 U");
            DefPart("M_V", P_MOTOR, 220.4f, 19.2f, "电机 V");
            DefPart("M_W", P_MOTOR, 280.4f, 19.9f, "电机 W");
            // 电机外壳 PE：标签由旁边的「PE 地排」圆点承担，这里不再画，免得两个 PE 叠在一起
            DefPart("M_PE", P_MOTOR, 298.3f, 117.5f, "电机外壳 PE");

            // ---- 电源进线 L1 / L2 / L3（N 只展示，接了算接错）与 PE 地排：运行时圆点，跟着器件走 ----
            DefDot("SRC_L1", "QF_IN_L1", 0f, 0.45f, "电源 L1", "L1", 0f, 0.26f, ColL1);
            DefDot("SRC_L2", "QF_IN_L2", 0f, 0.45f, "电源 L2", "L2", 0f, 0.26f, ColL2);
            DefDot("SRC_L3", "QF_IN_L3", 0f, 0.45f, "电源 L3", "L3", 0f, 0.26f, ColL3);
            DefDot("SRC_N", "QF_IN_L3", 0.55f, 0.45f, "电源 N（本电路不用）", "N", 0f, 0.26f, -1);
            DefDot("PE_EXT", "M_PE", 0.5f, 0.05f, "PE 地排", "PE 地排", 0f, -0.3f, ColPE, 0.46f);
        }

        // 控制回路原理图节点编号（沿电流方向）
        const int CN_FU2OUT1 = 0;   // FU2 出线 1 → FR 常闭
        const int CN_FR_SB3 = 1;    // FR 常闭 → SB3 常闭
        const int CN_A = 2;         // 节点 A：SB3 出线 = SB2 / SB1 常开 / SB1 常闭 三路并联的进线
        const int CN_X = 3;         // SB1 常闭 → KM 辅助常开
        const int CN_B = 4;         // 节点 B：三路并联的出线 → KM 线圈
        const int CN_FU2OUT2 = 5;   // KM 线圈另一端 → FU2 出线 2

        // 固定网络编号（BuildNets 里的添加顺序）
        const int N_QF_L1 = 3, N_QF_L2 = 4;
        protected override void BuildNets()
        {
            nets.Clear();
            ctrlNets.Clear();
            switches.Clear();

            // ---- 主回路（16 根）+ 控制电源（2 根）----
            AddNet(ColL1, "SRC_L1", "QF_IN_L1");
            AddNet(ColL2, "SRC_L2", "QF_IN_L2");
            AddNet(ColL3, "SRC_L3", "QF_IN_L3");
            // QF 下口同时给主电路 FU1 和控制回路 FU2 供电：去 FU1 的用相色，去 FU2 的用黑色（控制线）
            AddNet(ColL1, "QF_OUT_L1", "FU1_IN_L1", "FU2_IN1");
            AddNetPair(N_QF_L1, "QF_OUT_L1", "FU2_IN1", ColCtrl);
            AddNetPair(N_QF_L1, "FU1_IN_L1", "FU2_IN1", ColCtrl);
            AddNet(ColL2, "QF_OUT_L2", "FU1_IN_L2", "FU2_IN2");
            AddNetPair(N_QF_L2, "QF_OUT_L2", "FU2_IN2", ColCtrl);
            AddNetPair(N_QF_L2, "FU1_IN_L2", "FU2_IN2", ColCtrl);
            AddNet(ColL3, "QF_OUT_L3", "FU1_IN_L3");
            AddNet(ColL1, "FU1_OUT_L1", "KM_1L1");
            AddNet(ColL2, "FU1_OUT_L2", "KM_3L2");
            AddNet(ColL3, "FU1_OUT_L3", "KM_5L3");
            AddNet(ColL1, "KM_2T1", "FR_L1_IN");
            AddNet(ColL2, "KM_4T2", "FR_L2_IN");
            AddNet(ColL3, "KM_6T3", "FR_L3_IN");
            AddNet(ColL1, "FR_T1_OUT", "M_U");
            AddNet(ColL2, "FR_T2_OUT", "M_V");
            AddNet(ColL3, "FR_T3_OUT", "M_W");
            AddNet(ColPE, "M_PE", "PE_EXT");

            // ---- 控制回路（10 根，全部黑色；含连 SB1/SB2/SB3 按钮的线）----
            AddCtrl(ColCtrl, "FU2_OUT1");    // CN_FU2OUT1
            AddCtrl(ColCtrl);                // CN_FR_SB3
            AddCtrl(ColCtrl);                // CN_A
            AddCtrl(ColCtrl);                // CN_X
            AddCtrl(ColCtrl);                // CN_B
            AddCtrl(ColCtrl, "FU2_OUT2");    // CN_FU2OUT2
            AddSwitch("FR_95", "FR_96", CN_FU2OUT1, CN_FR_SB3);
            AddSwitch("SB3_11", "SB3_12", CN_FR_SB3, CN_A);
            AddSwitch("SB1_11", "SB1_12", CN_A, CN_X);
            AddSwitch("SB1_23", "SB1_24", CN_A, CN_B);
            AddSwitch("SB2_13", "SB2_14", CN_A, CN_B);
            AddSwitch("KM_13NO", "KM_14NO", CN_X, CN_B);
            AddSwitch("KM_A1", "KM_A2", CN_B, CN_FU2OUT2);

            requiredCount = CountRequired(0);
        }
    }
}
