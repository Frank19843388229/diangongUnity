using System.Collections.Generic;
using UnityEngine;

namespace K3105Wiring
{
    /// <summary>
    /// K31-05 数据层：导线颜色、器件排版、端子坐标、接线答案（电气网络）。
    /// 端子坐标一律记「原图像素」（x 向右、y 向下，原点在图片左上角），运行时按子精灵 rect 换算成世界坐标，
    /// 图片重抠、缩放或重新排版后只改这里，不用动交互和 UI。
    /// </summary>
    public partial class K3105WiringLevel : MonoBehaviour
    {
        const string TargetSceneName = "K3105";
        const string ResDir = "K3105";

        // =====================================================================
        //  导线颜色：主回路 黄/绿/红，按钮控制回路全用黑色，PE 接地用黄绿（与 K31-03 / K31-04 一致）
        // =====================================================================
        static readonly string[] ColorHex = { "#F2C200", "#28B93C", "#E0352C", "#93B82E", "#16181D" };
        static readonly string[] ColorShort = { "黄 L1", "绿 L2", "红 L3", "黄绿 PE", "黑 控制" };
        static readonly string[] ColorName =
        {
            "黄色 L1 相线", "绿色 L2 相线", "红色 L3 相线", "黄绿色 PE 接地线", "黑色 控制线"
        };
        static readonly Color[] WirePalette = BuildPalette();
        const int ColL1 = 0, ColL2 = 1, ColL3 = 2, ColPE = 3, ColCtrl = 4;
        // 进关卡默认选黑色：控制回路 14 根全是黑线
        const int DefaultColor = ColCtrl;

        static Color[] BuildPalette()
        {
            var arr = new Color[ColorHex.Length];
            for (int i = 0; i < arr.Length; i++)
            {
                Color c;
                if (!ColorUtility.TryParseHtmlString(ColorHex[i], out c)) c = Color.white;
                arr[i] = c;
            }
            return arr;
        }

        // =====================================================================
        //  器件（场景里的 Sprite 根对象，命名 = PartObjNames；缺失时用 Resources 里的抠图现建）
        // =====================================================================
        static readonly string[] PartFiles =
        {
            "qf_3p", "fu1_3p", "fu2_2p", "km_contactor", "aux_nc_block", "km_contactor", "aux_nc_block",
            "fr_thermal", "motor_terminal_block", "ground_bar", "motor_3ph", "buttons_3", "button_terminal_block"
        };
        static readonly string[] PartObjNames =
        {
            "qf_3p_0", "fu1_3p_0", "fu2_2p_0", "km_contactor_0", "aux_nc_block_0", "km_contactor_1", "aux_nc_block_1",
            "fr_thermal_0", "motor_terminal_block_0", "ground_bar_0", "motor_3ph_0", "buttons_3_0", "button_terminal_block_0"
        };
        static readonly string[] PartDisplay =
        {
            "QF 总闸", "FU1 主电路熔断器", "FU2 控制回路熔断器", "KM1 正转接触器", "KM1 常闭辅助触点", "KM2 反转接触器", "KM2 常闭辅助触点",
            "FR 热继电器", "电机接线排", "PE 接地排", "三相异步电动机", "按钮盒", "按钮接线排"
        };
        const int P_QF = 0, P_FU1 = 1, P_FU2 = 2, P_KM1 = 3, P_AUX1 = 4, P_KM2 = 5, P_AUX2 = 6,
            P_FR = 7, P_MTB = 8, P_PE = 9, P_MOTOR = 10, P_BTN = 11, P_BTNB = 12;
        // 器件基础缩放（按原图 100 px = 1 单位）：复用 K3103/K3104 的器件沿用原换算，新增触点块 / 接线排 / 接地排按原图
        static readonly float[] PartScale =
        {
            0.99476f, 0.92105f, 0.92308f, 0.99138f, 0.99138f, 0.99138f, 0.99138f,
            0.94421f, 1.0f, 1.0f, 0.91195f, 1.25523f, 1.53226f
        };

        // 排版（桌面与手机同一套，手机端相机按内容范围自适应，见 ApplyCameraFit）：
        // 左侧自上而下 QF / FU1 / FU2 → KM1、KM2 并排（正面叠常闭辅助触点块）→ FR → 地排、电机接线排 → 电机；
        // 右侧按钮盒（已预接至按钮接线排，仅展示）+ 按钮接线排。
        static readonly Vector2[] DesktopLayoutPos =
        {
            new Vector2(-2.20f, 2.75f), new Vector2(-0.80f, 2.72f), new Vector2(0.20f, 2.72f),
            new Vector2(-1.95f, 0.55f), new Vector2(-1.95f, 0.55f), new Vector2(-0.42f, 0.55f), new Vector2(-0.42f, 0.55f),
            new Vector2(-2.03f, -1.70f), new Vector2(-2.36f, -2.95f), new Vector2(-4.02f, -2.45f),
            new Vector2(-2.50f, -4.30f), new Vector2(2.55f, 1.62f), new Vector2(2.42f, -1.42f)
        };
        const float DesktopScale = 0.62f, DesktopBtnScale = 0.74f;
        static readonly Vector2[] MobileLayoutPos =
        {
            new Vector2(-2.20f, 2.75f), new Vector2(-0.80f, 2.72f), new Vector2(0.20f, 2.72f),
            new Vector2(-1.95f, 0.55f), new Vector2(-1.95f, 0.55f), new Vector2(-0.42f, 0.55f), new Vector2(-0.42f, 0.55f),
            new Vector2(-2.03f, -1.70f), new Vector2(-2.36f, -2.95f), new Vector2(-4.02f, -2.45f),
            new Vector2(-2.50f, -4.30f), new Vector2(2.55f, 1.62f), new Vector2(2.42f, -1.42f)
        };
        const float MobileScale = 0.62f, MobileBtnScale = 0.74f;

        static float PartScaleOf(int i, bool mobile)
        {
            if (i == P_BTN) return PartScale[i] * (mobile ? MobileBtnScale : DesktopBtnScale);
            return PartScale[i] * (mobile ? MobileScale : DesktopScale);
        }

        // =====================================================================
        //  端子表
        // =====================================================================
        struct TermDef
        {
            public string id;        // 物理端子 id
            public string node;      // 电气节点；电机接线排同一列的上下两端、接触器上/下两个 A2 是同一个节点
            public string display;   // 提示文字里用的名字
            public int part;         // 所属器件（< 0 表示运行时生成的电源 / PE 圆点）
            public float px, py;     // 器件端子：原图像素坐标
            public string anchor;    // 圆点端子：相对哪个端子偏移
            public Vector2 offset;   // 圆点端子：相对锚点的偏移
            public string label;     // 端子旁的文字（空 = 不画，图片上已印有标识）
            public Vector2 labelOffset;
            public TextAnchor labelAnchor;
            public float labelScale;
            public bool lightLabel;  // 深色器件上用白字
            public Color? labelCol;  // 指定标签颜色（按钮排：SB1 绿 / SB2 黑 / SB3 红）
            public int dotColor;     // 圆点端子的颜色（< 0 = 灰色展示点）
            public int ring;         // 图片上端子环的外径（px），运行时高亮环画在它外侧
            public int exit;         // 导线出线方向：2 = 按端子在器件上的位置自动，0 = 不指定，+1 向上，-1 向下
        }

        readonly List<TermDef> defs = new List<TermDef>();

        void DefPart(string id, int part, float px, float py, string display, string label = "",
            float lx = 0f, float ly = 0.28f, TextAnchor la = TextAnchor.MiddleCenter, float ls = 0.42f,
            bool light = false, string node = null, int ring = 30, int exit = 2, Color? labelCol = null)
        {
            defs.Add(new TermDef
            {
                id = id, node = node ?? id, display = display, part = part, px = px, py = py,
                label = label, labelOffset = new Vector2(lx, ly), labelAnchor = la,
                labelScale = ls, lightLabel = light, labelCol = labelCol, dotColor = -1, ring = ring, exit = exit
            });
        }

        void DefDot(string id, string anchorId, float dx, float dy, string display, string label, float lx, float ly, int color, float ls = 0.5f)
        {
            defs.Add(new TermDef
            {
                id = id, node = id, display = display, part = -1, anchor = anchorId, offset = new Vector2(dx, dy),
                label = label, labelOffset = new Vector2(lx, ly), labelAnchor = TextAnchor.MiddleCenter,
                labelScale = ls, lightLabel = false, labelCol = null, dotColor = color, ring = 0, exit = 0
            });
        }

        static readonly Color RowGreen = new Color(0.09f, 0.56f, 0.22f, 1f);
        static readonly Color RowDark = new Color(0.12f, 0.16f, 0.22f, 1f);
        static readonly Color RowRed = new Color(0.80f, 0.15f, 0.13f, 1f);

        // 坐标取自抠图的端子环中心；ring 取自端子环外径测量
        void BuildTermDefs()
        {
            defs.Clear();

            // ---- QF 总闸：上进线、下出线 ----
            DefPart("QF_IN_L1", P_QF, 34.1f, 40.0f, "QF 进线 L1");
            DefPart("QF_IN_L2", P_QF, 94.1f, 40.0f, "QF 进线 L2");
            DefPart("QF_IN_L3", P_QF, 154.3f, 40.3f, "QF 进线 L3");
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

            // ---- KM1 正转接触器：线圈 A1 / A2（上、下各一个 A2）、主触点 1/L1·3/L2·5/L3 → 2/T1·4/T2·6/T3、辅助常开 13NO·14NO ----
            DefPart("KM1_A1", P_KM1, 52.2f, 20.2f, "KM1 线圈 A1", "", 0f, 0.28f, TextAnchor.MiddleCenter, 0.42f, false, null, 26);
            DefPart("KM1_A2T", P_KM1, 172.5f, 18.8f, "KM1 线圈 A2（上）", "", 0f, 0.28f, TextAnchor.MiddleCenter, 0.42f, false, "KM1_A2", 26);
            DefPart("KM1_1L1", P_KM1, 32.3f, 58.0f, "KM1 主触点 1/L1", "", 0f, 0.28f, TextAnchor.MiddleCenter, 0.42f, false, null, 28);
            DefPart("KM1_3L2", P_KM1, 92.3f, 58.0f, "KM1 主触点 3/L2", "", 0f, 0.28f, TextAnchor.MiddleCenter, 0.42f, false, null, 28);
            DefPart("KM1_5L3", P_KM1, 152.6f, 58.0f, "KM1 主触点 5/L3", "", 0f, 0.28f, TextAnchor.MiddleCenter, 0.42f, false, null, 28);
            DefPart("KM1_13NO", P_KM1, 212.6f, 58.1f, "KM1 辅助常开 13NO", "", 0f, 0.28f, TextAnchor.MiddleCenter, 0.42f, false, null, 28);
            DefPart("KM1_2T1", P_KM1, 32.3f, 239.9f, "KM1 主触点 2/T1", "", 0f, 0.28f, TextAnchor.MiddleCenter, 0.42f, false, null, 30);
            DefPart("KM1_4T2", P_KM1, 92.4f, 239.8f, "KM1 主触点 4/T2", "", 0f, 0.28f, TextAnchor.MiddleCenter, 0.42f, false, null, 30);
            DefPart("KM1_6T3", P_KM1, 152.5f, 239.8f, "KM1 主触点 6/T3", "", 0f, 0.28f, TextAnchor.MiddleCenter, 0.42f, false, null, 30);
            DefPart("KM1_14NO", P_KM1, 212.6f, 240.0f, "KM1 辅助常开 14NO", "", 0f, 0.28f, TextAnchor.MiddleCenter, 0.42f, false, null, 28);
            DefPart("KM1_A2B", P_KM1, 172.5f, 279.1f, "KM1 线圈 A2（下）", "", 0f, -0.24f, TextAnchor.MiddleCenter, 0.42f, false, "KM1_A2", 26);
            // KM1 正面辅助触点块：只用常闭 61NC / 62NC（互锁），左侧 53NO / 54NO 不开放
            DefPart("KM1_61NC", P_AUX1, 74f, 24f, "KM1 辅助常闭 61NC", "NC", 0.105f, 0f, TextAnchor.MiddleLeft, 0.28f, true, null, 22, 0);
            DefPart("KM1_62NC", P_AUX1, 74f, 64f, "KM1 辅助常闭 62NC", "NC", 0.105f, 0f, TextAnchor.MiddleLeft, 0.28f, true, null, 22, 0);

            // ---- KM2 反转接触器（同上）----
            DefPart("KM2_A1", P_KM2, 52.2f, 20.2f, "KM2 线圈 A1", "", 0f, 0.28f, TextAnchor.MiddleCenter, 0.42f, false, null, 26);
            DefPart("KM2_A2T", P_KM2, 172.5f, 18.8f, "KM2 线圈 A2（上）", "", 0f, 0.28f, TextAnchor.MiddleCenter, 0.42f, false, "KM2_A2", 26);
            DefPart("KM2_1L1", P_KM2, 32.3f, 58.0f, "KM2 主触点 1/L1", "", 0f, 0.28f, TextAnchor.MiddleCenter, 0.42f, false, null, 28);
            DefPart("KM2_3L2", P_KM2, 92.3f, 58.0f, "KM2 主触点 3/L2", "", 0f, 0.28f, TextAnchor.MiddleCenter, 0.42f, false, null, 28);
            DefPart("KM2_5L3", P_KM2, 152.6f, 58.0f, "KM2 主触点 5/L3", "", 0f, 0.28f, TextAnchor.MiddleCenter, 0.42f, false, null, 28);
            DefPart("KM2_13NO", P_KM2, 212.6f, 58.1f, "KM2 辅助常开 13NO", "", 0f, 0.28f, TextAnchor.MiddleCenter, 0.42f, false, null, 28);
            DefPart("KM2_2T1", P_KM2, 32.3f, 239.9f, "KM2 主触点 2/T1", "", 0f, 0.28f, TextAnchor.MiddleCenter, 0.42f, false, null, 30);
            DefPart("KM2_4T2", P_KM2, 92.4f, 239.8f, "KM2 主触点 4/T2", "", 0f, 0.28f, TextAnchor.MiddleCenter, 0.42f, false, null, 30);
            DefPart("KM2_6T3", P_KM2, 152.5f, 239.8f, "KM2 主触点 6/T3", "", 0f, 0.28f, TextAnchor.MiddleCenter, 0.42f, false, null, 30);
            DefPart("KM2_14NO", P_KM2, 212.6f, 240.0f, "KM2 辅助常开 14NO", "", 0f, 0.28f, TextAnchor.MiddleCenter, 0.42f, false, null, 28);
            DefPart("KM2_A2B", P_KM2, 172.5f, 279.1f, "KM2 线圈 A2（下）", "", 0f, -0.24f, TextAnchor.MiddleCenter, 0.42f, false, "KM2_A2", 26);
            DefPart("KM2_61NC", P_AUX2, 74f, 24f, "KM2 辅助常闭 61NC", "NC", 0.105f, 0f, TextAnchor.MiddleLeft, 0.28f, true, null, 22, 0);
            DefPart("KM2_62NC", P_AUX2, 74f, 64f, "KM2 辅助常闭 62NC", "NC", 0.105f, 0f, TextAnchor.MiddleLeft, 0.28f, true, null, 22, 0);

            // ---- FR 热继电器：主回路上进下出；右侧辅助触点 95/96 常闭（串在控制回路里，导线从上方进出）、97/98 常开（不用）----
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

            // ---- 电机接线排：4 列 × 2 行（PE / U / V / W），同一列的上下两端内部连通，同一电气节点 ----
            DefPart("MTB_PE_T", P_MTB, 24f, 30f, "电机接线排 PE 上", "PE", 0f, 0.20f, TextAnchor.MiddleCenter, 0.36f, false, "MTB_PE", 22, 1, RowGreen);
            DefPart("MTB_U_T", P_MTB, 64f, 30f, "电机接线排 U 上", "U", 0f, 0.20f, TextAnchor.MiddleCenter, 0.36f, false, "MTB_U", 22, 1, RowDark);
            DefPart("MTB_V_T", P_MTB, 104f, 30f, "电机接线排 V 上", "V", 0f, 0.20f, TextAnchor.MiddleCenter, 0.36f, false, "MTB_V", 22, 1, RowDark);
            DefPart("MTB_W_T", P_MTB, 144f, 30f, "电机接线排 W 上", "W", 0f, 0.20f, TextAnchor.MiddleCenter, 0.36f, false, "MTB_W", 22, 1, RowDark);
            DefPart("MTB_PE_B", P_MTB, 24f, 84f, "电机接线排 PE 下", "", 0f, -0.20f, TextAnchor.MiddleCenter, 0.36f, false, "MTB_PE", 22, -1);
            DefPart("MTB_U_B", P_MTB, 64f, 84f, "电机接线排 U 下", "", 0f, -0.20f, TextAnchor.MiddleCenter, 0.36f, false, "MTB_U", 22, -1);
            DefPart("MTB_V_B", P_MTB, 104f, 84f, "电机接线排 V 下", "", 0f, -0.20f, TextAnchor.MiddleCenter, 0.36f, false, "MTB_V", 22, -1);
            DefPart("MTB_W_B", P_MTB, 144f, 84f, "电机接线排 W 下", "", 0f, -0.20f, TextAnchor.MiddleCenter, 0.36f, false, "MTB_W", 22, -1);

            // ---- PE 接地排：竖排 4 只；本电路用最上（接电源 PE）和最下（接电机接线排 PE 上）----
            DefPart("PE_BAR_1", P_PE, 22f, 22f, "PE 接地排 上（接电源 PE）", "", 0f, 0f, TextAnchor.MiddleCenter, 0.42f, false, null, 16, 0);
            DefPart("PE_BAR_2", P_PE, 22f, 52f, "PE 接地排 2（本电路不用）", "PE 地排", 0.24f, 0f, TextAnchor.MiddleLeft, 0.42f, false, null, 16, 0);
            DefPart("PE_BAR_3", P_PE, 22f, 82f, "PE 接地排 3（本电路不用）", "", 0f, 0f, TextAnchor.MiddleCenter, 0.42f, false, null, 16, 0);
            DefPart("PE_BAR_4", P_PE, 22f, 112f, "PE 接地排 下（接电机接线排 PE 上）", "", 0f, 0f, TextAnchor.MiddleCenter, 0.42f, false, null, 16, -1);

            // ---- 电动机：U / V / W，外壳 PE ----
            DefPart("M_U", P_MOTOR, 160.3f, 19.2f, "电机 U");
            DefPart("M_V", P_MOTOR, 220.4f, 19.2f, "电机 V");
            DefPart("M_W", P_MOTOR, 280.4f, 19.9f, "电机 W");
            DefPart("M_PE", P_MOTOR, 298.3f, 117.5f, "电机外壳 PE");

            // ---- 按钮接线排：12 行 × 左列 12 个端子（按钮盒已预接至接线排，本关直接接接线排）----
            // 每只按钮触点占上下两行：SB1-NO 1/2 行、SB1-NC 3/4 行、SB2-NO 5/6 行、SB2-NC 7/8 行、SB3-NO 9/10 行、SB3-NC 11/12 行
            DefPart("SB1_NO_1", P_BTNB, 36f, 24f, "按钮排 SB1-NO 上端子", "SB1-NO", 0.59f, -0.114f, TextAnchor.MiddleLeft, 0.36f, false, null, 18, 0, RowGreen);
            DefPart("SB1_NO_2", P_BTNB, 36f, 48f, "按钮排 SB1-NO 下端子", "", 0f, 0f, TextAnchor.MiddleCenter, 0.36f, false, null, 18, 0);
            DefPart("SB1_NC_1", P_BTNB, 36f, 72f, "按钮排 SB1-NC 上（本电路不用）", "SB1-NC", 0.59f, -0.114f, TextAnchor.MiddleLeft, 0.36f, false, null, 18, 0, RowGreen);
            DefPart("SB1_NC_2", P_BTNB, 36f, 96f, "按钮排 SB1-NC 下（本电路不用）", "", 0f, 0f, TextAnchor.MiddleCenter, 0.36f, false, null, 18, 0);
            DefPart("SB2_NO_1", P_BTNB, 36f, 120f, "按钮排 SB2-NO 上端子", "SB2-NO", 0.59f, -0.114f, TextAnchor.MiddleLeft, 0.36f, false, null, 18, 0, RowDark);
            DefPart("SB2_NO_2", P_BTNB, 36f, 144f, "按钮排 SB2-NO 下端子", "", 0f, 0f, TextAnchor.MiddleCenter, 0.36f, false, null, 18, 0);
            DefPart("SB2_NC_1", P_BTNB, 36f, 168f, "按钮排 SB2-NC 上（本电路不用）", "SB2-NC", 0.59f, -0.114f, TextAnchor.MiddleLeft, 0.36f, false, null, 18, 0, RowDark);
            DefPart("SB2_NC_2", P_BTNB, 36f, 192f, "按钮排 SB2-NC 下（本电路不用）", "", 0f, 0f, TextAnchor.MiddleCenter, 0.36f, false, null, 18, 0);
            DefPart("SB3_NO_1", P_BTNB, 36f, 216f, "按钮排 SB3-NO 上（本电路不用）", "SB3-NO", 0.59f, -0.114f, TextAnchor.MiddleLeft, 0.36f, false, null, 18, 0, RowRed);
            DefPart("SB3_NO_2", P_BTNB, 36f, 240f, "按钮排 SB3-NO 下（本电路不用）", "", 0f, 0f, TextAnchor.MiddleCenter, 0.36f, false, null, 18, 0);
            DefPart("SB3_NC_1", P_BTNB, 36f, 264f, "按钮排 SB3-NC 上端子", "SB3-NC", 0.59f, -0.114f, TextAnchor.MiddleLeft, 0.36f, false, null, 18, 0, RowRed);
            DefPart("SB3_NC_2", P_BTNB, 36f, 288f, "按钮排 SB3-NC 下端子", "", 0f, 0f, TextAnchor.MiddleCenter, 0.36f, false, null, 18, 0);

            // ---- 电源进线 L1 / L2 / L3（N 只展示，接了算接错）与 PE 进线：运行时圆点，跟着器件走 ----
            DefDot("SRC_L1", "QF_IN_L1", 0f, 0.45f, "电源 L1", "L1", 0f, 0.26f, ColL1);
            DefDot("SRC_L2", "QF_IN_L2", 0f, 0.45f, "电源 L2", "L2", 0f, 0.26f, ColL2);
            DefDot("SRC_L3", "QF_IN_L3", 0f, 0.45f, "电源 L3", "L3", 0f, 0.26f, ColL3);
            DefDot("SRC_N", "QF_IN_L3", 0.55f, 0.45f, "电源 N（本电路不用）", "N", 0f, 0.26f, -1);
            DefDot("PE_EXT", "PE_BAR_1", -0.42f, 0f, "PE 电源进线", "PE", 0f, 0.26f, ColPE, 0.46f);
        }

        // =====================================================================
        //  接线答案：按「电气网络」校验，而不是逐根比对固定线对
        //  - AddNet：必须直接连通的一组端子（主回路、PE），带颜色
        //  - AddCtrl / AddSwitch：控制回路。按钮、触点、线圈两个端子没有极性，允许正接或反接，
        //    校验时取错误最少的那种朝向。
        // =====================================================================
        class Net
        {
            public int color;
            public List<string> terms = new List<string>();
            public Dictionary<string, int> pairColor;   // 个别线对另有颜色（本关不用，保留供校验代码兼容）
        }
        class Sw
        {
            public string a, b;
            public int n0, n1;
        }

        readonly List<Net> nets = new List<Net>();          // 固定网络
        readonly List<Net> ctrlNets = new List<Net>();      // 控制回路原理图节点（固定部分）
        readonly List<Sw> switches = new List<Sw>();        // 可翻转的触点 / 线圈
        int requiredCount;

        // 控制回路原理图节点编号（沿电流方向，对应参考图右侧控制回路）
        const int CN_FU2OUT1 = 0;   // FU2 出线 1 → FR 常闭 95
        const int CN_FR_SB3 = 1;    // FR 常闭 96 → SB3 停止常闭（按钮排 SB3-NC 下）
        const int CN_A = 2;         // 节点 A：SB3 出线 = SB1-NO 下 / SB2-NO 下 / KM1 13NO / KM2 13NO（五处并线）
        const int CN_B = 3;         // 节点 B：SB1-NO 上 = KM1 14NO = KM2 常闭 61NC（正转支路）
        const int CN_C = 4;         // 节点 C：SB2-NO 上 = KM2 14NO = KM1 常闭 61NC（反转支路）
        const int CN_KM1_COIL = 5;  // KM2 常闭 62NC → KM1 线圈 A2
        const int CN_KM2_COIL = 6;  // KM1 常闭 62NC → KM2 线圈 A2
        const int CN_FU2OUT2 = 7;   // 两线圈另一端 A1 → FU2 出线 2（同一相）

        void AddNet(int color, params string[] ts)
        {
            var n = new Net { color = color };
            n.terms.AddRange(ts);
            nets.Add(n);
        }

        void AddCtrl(int color, params string[] ts)
        {
            var n = new Net { color = color };
            n.terms.AddRange(ts);
            ctrlNets.Add(n);
        }

        void AddSwitch(string a, string b, int n0, int n1)
        {
            switches.Add(new Sw { a = a, b = b, n0 = n0, n1 = n1 });
        }

        static string PairKey(string a, string b)
        {
            return string.CompareOrdinal(a, b) <= 0 ? a + "|" + b : b + "|" + a;
        }

        void BuildNets()
        {
            nets.Clear();
            ctrlNets.Clear();
            switches.Clear();

            // ---- 主回路（26 根）----
            AddNet(ColL1, "SRC_L1", "QF_IN_L1");
            AddNet(ColL2, "SRC_L2", "QF_IN_L2");
            AddNet(ColL3, "SRC_L3", "QF_IN_L3");
            // QF 下口：一路去 FU1 主熔断器，L1 / L2 两相并出控制电源熔断器 FU2
            AddNet(ColL1, "QF_OUT_L1", "FU1_IN_L1", "FU2_IN1");
            AddNet(ColL2, "QF_OUT_L2", "FU1_IN_L2", "FU2_IN2");
            AddNet(ColL3, "QF_OUT_L3", "FU1_IN_L3");
            // FU1 出线同时送 KM1 和 KM2 主触点进线（三相对称）
            AddNet(ColL1, "FU1_OUT_L1", "KM1_1L1", "KM2_1L1");
            AddNet(ColL2, "FU1_OUT_L2", "KM1_3L2", "KM2_3L2");
            AddNet(ColL3, "FU1_OUT_L3", "KM1_5L3", "KM2_5L3");
            // KM1 / KM2 出线并联，KM2 输出侧对调 L1 与 L3 实现换相，再进热继电器
            AddNet(ColL1, "KM1_2T1", "KM2_6T3", "FR_L1_IN");
            AddNet(ColL2, "KM1_4T2", "KM2_4T2", "FR_L2_IN");
            AddNet(ColL3, "KM1_6T3", "KM2_2T1", "FR_L3_IN");
            // FR 出线 → 电机接线排上排 →（同一列直通）→ 下排 → 电机 U / V / W
            AddNet(ColL1, "FR_T1_OUT", "MTB_U", "M_U");
            AddNet(ColL2, "FR_T2_OUT", "MTB_V", "M_V");
            AddNet(ColL3, "FR_T3_OUT", "MTB_W", "M_W");
            // ---- PE 接地（3 根，黄绿）----
            // 电源 PE → 接地排最上；接地排最下 → 电机接线排 PE 上；电机接线排 PE 下 → 电机外壳
            AddNet(ColPE, "PE_EXT", "PE_BAR_1");
            AddNet(ColPE, "PE_BAR_4", "MTB_PE", "M_PE");

            // ---- 控制回路（14 根，全部黑色；含按钮接线排引线）----
            AddCtrl(ColCtrl, "FU2_OUT1");                                                      // CN_FU2OUT1
            AddCtrl(ColCtrl);                                                                  // CN_FR_SB3
            AddCtrl(ColCtrl, "SB3_NC_1", "SB1_NO_2", "SB2_NO_2", "KM1_13NO", "KM2_13NO");      // CN_A
            AddCtrl(ColCtrl, "SB1_NO_1", "KM1_14NO", "KM2_61NC");                              // CN_B
            AddCtrl(ColCtrl, "SB2_NO_1", "KM2_14NO", "KM1_61NC");                              // CN_C
            AddCtrl(ColCtrl, "KM2_62NC", "KM1_A2");                                            // CN_KM1_COIL
            AddCtrl(ColCtrl, "KM1_62NC", "KM2_A2");                                            // CN_KM2_COIL
            AddCtrl(ColCtrl, "FU2_OUT2", "KM1_A1", "KM2_A1");                                  // CN_FU2OUT2

            AddSwitch("FR_95", "FR_96", CN_FU2OUT1, CN_FR_SB3);              // 热继电器常闭
            AddSwitch("SB3_NC_1", "SB3_NC_2", CN_A, CN_FR_SB3);              // 停止按钮 SB3（常闭）
            AddSwitch("SB1_NO_2", "SB1_NO_1", CN_A, CN_B);                   // 正转启动按钮 SB1（常开）
            AddSwitch("SB2_NO_2", "SB2_NO_1", CN_A, CN_C);                   // 反转启动按钮 SB2（常开）
            AddSwitch("KM1_13NO", "KM1_14NO", CN_A, CN_B);                   // KM1 自锁常开（与 SB1 并联）
            AddSwitch("KM2_13NO", "KM2_14NO", CN_A, CN_C);                   // KM2 自锁常开（与 SB2 并联）
            AddSwitch("KM2_61NC", "KM2_62NC", CN_B, CN_KM1_COIL);            // KM2 常闭互锁（串在 KM1 线圈支路）
            AddSwitch("KM1_61NC", "KM1_62NC", CN_C, CN_KM2_COIL);            // KM1 常闭互锁（串在 KM2 线圈支路）
            AddSwitch("KM1_A1", "KM1_A2", CN_FU2OUT2, CN_KM1_COIL);          // KM1 线圈
            AddSwitch("KM2_A1", "KM2_A2", CN_FU2OUT2, CN_KM2_COIL);          // KM2 线圈

            requiredCount = CountRequired(0);
        }

        // 某种触点朝向下，把全部网络接通所需的最少导线数（触点正接时为 43 根）
        int CountRequired(int mask)
        {
            var nodeOf = new Dictionary<string, int>();
            BuildNodeMap(mask, nodeOf);
            var size = new int[nets.Count + ctrlNets.Count];
            foreach (var kv in nodeOf) size[kv.Value]++;
            int total = 0;
            for (int i = 0; i < size.Length; i++) total += Mathf.Max(0, size[i] - 1);
            return total;
        }

        // 逻辑端子 → 网络编号：0 .. nets.Count-1 是固定网络，之后依次是控制回路各节点
        void BuildNodeMap(int mask, Dictionary<string, int> nodeOf)
        {
            nodeOf.Clear();
            for (int i = 0; i < nets.Count; i++)
            {
                var ts = nets[i].terms;
                for (int j = 0; j < ts.Count; j++) nodeOf[ts[j]] = i;
            }
            int offset = nets.Count;
            for (int i = 0; i < ctrlNets.Count; i++)
            {
                var ts = ctrlNets[i].terms;
                for (int j = 0; j < ts.Count; j++) nodeOf[ts[j]] = offset + i;
            }
            for (int i = 0; i < switches.Count; i++)
            {
                var s = switches[i];
                bool flip = (mask & (1 << i)) != 0;
                nodeOf[s.a] = offset + (flip ? s.n1 : s.n0);
                nodeOf[s.b] = offset + (flip ? s.n0 : s.n1);
            }
        }
    }
}
