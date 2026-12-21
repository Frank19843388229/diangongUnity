using System.Collections.Generic;
using UnityEngine;

namespace K3104Wiring
{
    /// <summary>
    /// K31-04 数据层：导线颜色、器件排版、端子坐标、接线答案（电气网络）。
    /// 端子坐标一律记「原图像素」（x 向右、y 向下，原点在图片左上角），运行时按子精灵 rect 换算成世界坐标，
    /// 图片重抠、缩放或重新排版后只改这里，不用动交互和 UI。
    /// </summary>
    public partial class K3104WiringLevel : MonoBehaviour
    {
        const string TargetSceneName = "K3104";
        const string ResDir = "K3104";

        // =====================================================================
        //  导线颜色：主回路 黄/绿/红，按钮控制回路与电流表测量线全用黑色，PE 接地用黄绿
        // =====================================================================
        static readonly string[] ColorHex = { "#F2C200", "#28B93C", "#E0352C", "#93B82E", "#16181D" };
        static readonly string[] ColorShort = { "黄 L1", "绿 L2", "红 L3", "黄绿 PE", "黑 控制" };
        static readonly string[] ColorName =
        {
            "黄色 L1 相线", "绿色 L2 相线", "红色 L3 相线", "黄绿色 PE 接地线", "黑色 控制／测量线"
        };
        static readonly Color[] WirePalette = BuildPalette();
        const int ColL1 = 0, ColL2 = 1, ColL3 = 2, ColPE = 3, ColCtrl = 4;
        // 进关卡默认选黑色：控制回路 7 根 + 电流表测量线 6 根都是黑线，与 K31-03 一致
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
        //  器件（场景里的 Sprite 根对象，命名 = 场景对象名；缺失时用 Resources 里的抠图现建）
        // =====================================================================
        static readonly string[] PartFiles =
        {
            "qf_3p", "fu1_3p", "fu2_2p", "buttons_3", "km_contactor", "fr_thermal", "motor_3ph",
            "ammeter", "ammeter", "ammeter", "current_transformer", "current_transformer", "current_transformer", "pe_block"
        };
        static readonly string[] PartObjNames =
        {
            "qf_3p_0", "fu1_3p_0", "fu2_2p_0", "buttons_3_0", "km_contactor_0", "fr_thermal_0", "motor_3ph_0",
            "ammeter_0", "ammeter_1", "ammeter_2", "current_transformer_0", "current_transformer_1", "current_transformer_2", "pe_block_0"
        };
        static readonly string[] PartDisplay =
        {
            "QF 总闸", "FU1 主电路熔断器", "FU2 控制回路熔断器", "按钮盒", "KM 交流接触器", "FR 热继电器", "三相异步电动机",
            "电流表 A1", "电流表 A2", "电流表 A3", "电流互感器 TA1", "电流互感器 TA2", "电流互感器 TA3", "PE 接地排"
        };
        const int P_QF = 0, P_FU1 = 1, P_FU2 = 2, P_BTN = 3, P_KM = 4, P_FR = 5, P_MOTOR = 6,
            P_AM1 = 7, P_AM2 = 8, P_AM3 = 9, P_CT1 = 10, P_CT2 = 11, P_CT3 = 12, P_PE = 13;
        // 器件基础缩放（按原图 100 px = 1 单位）：复用 K3103 的 7 个器件沿用原换算；新增的电流表 / 互感器 / 接地排按原图
        static readonly float[] PartScale =
        {
            0.99476f, 0.92105f, 0.92308f, 1.25523f, 0.99138f, 0.94421f, 0.91195f,
            1.0f, 1.0f, 1.0f, 1.0f, 1.0f, 1.0f, 1.0f
        };

        // 排版：按参考接线图的空间关系（左上 QF/FU1/FU2 → 右上电流表 → 右中互感器 → 左下 KM/FR/电机、PE 排 → 右下按钮盒）。
        // 桌面（宽高比 < 1.8）：整体铺在视野中间，四周给说明卡 / 参考图 / 接线面板留空。
        static readonly Vector2[] DesktopLayoutPos =
        {
            new Vector2(-2.196f, 2.765f), new Vector2(-0.765f, 2.731f), new Vector2(0.192f, 2.731f), new Vector2(2.489f, -2.360f),
            new Vector2(-1.946f, 0.403f), new Vector2(-2.029f, -1.939f), new Vector2(-2.206f, -3.884f),
            new Vector2(1.308f, 2.667f), new Vector2(2.690f, 2.667f), new Vector2(4.071f, 2.667f),
            new Vector2(1.288f, 0.060f), new Vector2(2.690f, 0.060f), new Vector2(4.071f, 0.060f),
            new Vector2(-4.028f, -2.453f)
        };
        const float DesktopScale = 0.62f, DesktopBtnScale = 0.86f;
        // 手机横屏（宽高比 ≥ 1.8，底部接线条占 25% 高度）：同一套布局略放大，相机按内容范围自适应（见 ApplyCameraFit）。
        static readonly Vector2[] MobileLayoutPos =
        {
            new Vector2(-2.210f, 2.815f), new Vector2(-0.750f, 2.780f), new Vector2(0.225f, 2.780f), new Vector2(2.570f, -2.415f),
            new Vector2(-1.955f, 0.405f), new Vector2(-2.040f, -1.985f), new Vector2(-2.220f, -3.970f),
            new Vector2(1.365f, 2.715f), new Vector2(2.775f, 2.715f), new Vector2(4.185f, 2.715f),
            new Vector2(1.345f, 0.055f), new Vector2(2.775f, 0.055f), new Vector2(4.185f, 0.055f),
            new Vector2(-4.080f, -2.510f)
        };
        const float MobileScale = 0.64f, MobileBtnScale = 0.88f;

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
            public string node;      // 电气节点；接触器上、下两个 A2 是同一个节点
            public string display;   // 提示文字里用的名字
            public int part;         // 所属器件（< 0 表示运行时生成的电源 / 地排圆点）
            public float px, py;     // 器件端子：原图像素坐标
            public string anchor;    // 圆点端子：相对哪个端子偏移
            public Vector2 offset;   // 圆点端子：相对锚点的偏移
            public string label;     // 端子旁的文字（空 = 不画，图片上已印有标识）
            public Vector2 labelOffset;
            public TextAnchor labelAnchor;
            public float labelScale;
            public bool lightLabel;  // 深色器件上用白字
            public int dotColor;     // 圆点端子的颜色（< 0 = 灰色展示点）
            public int ring;         // 图片上端子环的外径（px），运行时高亮环画在它外侧
            public int exit;         // 导线出线方向：2 = 按端子在器件上的位置自动，0 = 不指定，+1 向上，-1 向下
        }

        readonly List<TermDef> defs = new List<TermDef>();

        void DefPart(string id, int part, float px, float py, string display, string label = "",
            float lx = 0f, float ly = 0.28f, TextAnchor la = TextAnchor.MiddleCenter, float ls = 0.42f,
            bool light = false, string node = null, int ring = 30, int exit = 2)
        {
            defs.Add(new TermDef
            {
                id = id, node = node ?? id, display = display, part = part, px = px, py = py,
                label = label, labelOffset = new Vector2(lx, ly), labelAnchor = la,
                labelScale = ls, lightLabel = light, dotColor = -1, ring = ring, exit = exit
            });
        }

        void DefDot(string id, string anchorId, float dx, float dy, string display, string label, float lx, float ly, int color, float ls = 0.5f)
        {
            defs.Add(new TermDef
            {
                id = id, node = id, display = display, part = -1, anchor = anchorId, offset = new Vector2(dx, dy),
                label = label, labelOffset = new Vector2(lx, ly), labelAnchor = TextAnchor.MiddleCenter,
                labelScale = ls, lightLabel = false, dotColor = color, ring = 0, exit = 0
            });
        }

        // 坐标取自抠图的端子环中心（螺钉孔质心）；ring 取自端子环外径测量
        void BuildTermDefs()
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

            // ---- 按钮盒：上红 SB3 不用 / 中黑 SB2 停止（常闭）/ 下绿 SB1 启动（常开）----
            // 图片上每个按钮的 4 个端子画的是原理图符号：红圈 = 常闭（右上 + 左下，红线闭合），绿圈 = 常开（左上 + 右下，绿线断开）。
            // 左列端子标奇数号（标在盒左侧），右列标偶数号（标在盒右侧）；本电路只用到 SB2 常闭 11/12 与 SB1 常开 13/14
            DefPart("SB2_12", P_BTN, 47.4f, 93.7f, "SB2 停止按钮 常闭 12", "12", 0.2f, 0f, TextAnchor.MiddleLeft, 0.42f, true, null, 22, 0);
            DefPart("SB2_11", P_BTN, 12.5f, 131.5f, "SB2 停止按钮 常闭 11", "SB2·11", -0.2f, 0f, TextAnchor.MiddleRight, 0.42f, false, null, 22, 0);
            DefPart("SB1_13", P_BTN, 12.5f, 174.0f, "SB1 启动按钮 常开 13", "SB1·13", -0.2f, 0f, TextAnchor.MiddleRight, 0.42f, false, null, 22, 0);
            DefPart("SB1_14", P_BTN, 47.8f, 213.5f, "SB1 启动按钮 常开 14", "14", 0.2f, 0f, TextAnchor.MiddleLeft, 0.42f, true, null, 22, 0);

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
            DefPart("M_PE", P_MOTOR, 298.3f, 117.5f, "电机外壳 PE");

            // ---- 电流表 A1 / A2 / A3：表盘下方左、右两个端子（左端接互感器 S2，右端接 S1）----
            DefPart("AM1_L", P_AM1, 21.5f, 120.0f, "电流表 A1 左端子", "", 0f, 0f, TextAnchor.MiddleCenter, 0.42f, false, null, 21, -1);
            DefPart("AM1_R", P_AM1, 108.5f, 120.0f, "电流表 A1 右端子", "", 0f, 0f, TextAnchor.MiddleCenter, 0.42f, false, null, 21, -1);
            DefPart("AM2_L", P_AM2, 21.5f, 120.0f, "电流表 A2 左端子", "", 0f, 0f, TextAnchor.MiddleCenter, 0.42f, false, null, 21, -1);
            DefPart("AM2_R", P_AM2, 108.5f, 120.0f, "电流表 A2 右端子", "", 0f, 0f, TextAnchor.MiddleCenter, 0.42f, false, null, 21, -1);
            DefPart("AM3_L", P_AM3, 21.5f, 120.0f, "电流表 A3 左端子", "", 0f, 0f, TextAnchor.MiddleCenter, 0.42f, false, null, 21, -1);
            DefPart("AM3_R", P_AM3, 108.5f, 120.0f, "电流表 A3 右端子", "", 0f, 0f, TextAnchor.MiddleCenter, 0.42f, false, null, 21, -1);

            // ---- 电流互感器 TA1 / TA2 / TA3：一次 P1(上)→P2(下) 串在 KM 与 FR 之间，二次 S2(左)/S1(右) 接电流表（字母图上已印）----
            DefPart("CT1_S2", P_CT1, 23f, 11f, "互感器 TA1 二次 S2", "", 0f, 0f, TextAnchor.MiddleCenter, 0.42f, false, null, 16, 1);
            DefPart("CT1_P1", P_CT1, 62f, 11f, "互感器 TA1 一次 P1", "", 0f, 0f, TextAnchor.MiddleCenter, 0.42f, false, null, 16, 1);
            DefPart("CT1_S1", P_CT1, 101f, 11f, "互感器 TA1 二次 S1", "", 0f, 0f, TextAnchor.MiddleCenter, 0.42f, false, null, 16, 1);
            DefPart("CT1_P2", P_CT1, 62f, 71f, "互感器 TA1 一次 P2", "", 0f, 0f, TextAnchor.MiddleCenter, 0.42f, false, null, 16, -1);
            DefPart("CT2_S2", P_CT2, 23f, 11f, "互感器 TA2 二次 S2", "", 0f, 0f, TextAnchor.MiddleCenter, 0.42f, false, null, 16, 1);
            DefPart("CT2_P1", P_CT2, 62f, 11f, "互感器 TA2 一次 P1", "", 0f, 0f, TextAnchor.MiddleCenter, 0.42f, false, null, 16, 1);
            DefPart("CT2_S1", P_CT2, 101f, 11f, "互感器 TA2 二次 S1", "", 0f, 0f, TextAnchor.MiddleCenter, 0.42f, false, null, 16, 1);
            DefPart("CT2_P2", P_CT2, 62f, 71f, "互感器 TA2 一次 P2", "", 0f, 0f, TextAnchor.MiddleCenter, 0.42f, false, null, 16, -1);
            DefPart("CT3_S2", P_CT3, 23f, 11f, "互感器 TA3 二次 S2", "", 0f, 0f, TextAnchor.MiddleCenter, 0.42f, false, null, 16, 1);
            DefPart("CT3_P1", P_CT3, 62f, 11f, "互感器 TA3 一次 P1", "", 0f, 0f, TextAnchor.MiddleCenter, 0.42f, false, null, 16, 1);
            DefPart("CT3_S1", P_CT3, 101f, 11f, "互感器 TA3 二次 S1", "", 0f, 0f, TextAnchor.MiddleCenter, 0.42f, false, null, 16, 1);
            DefPart("CT3_P2", P_CT3, 62f, 71f, "互感器 TA3 一次 P2", "", 0f, 0f, TextAnchor.MiddleCenter, 0.42f, false, null, 16, -1);

            // ---- PE 接地排：2 列 × 3 行（左列 L、右列 R）。本电路：左列三只串起来接电源 PE，右上接互感器 S2，右中接电机外壳 PE ----
            DefPart("PE_L1", P_PE, 16f, 17.5f, "PE 排 左上", "", 0f, 0f, TextAnchor.MiddleCenter, 0.42f, false, null, 16, 0);
            DefPart("PE_R1", P_PE, 42.5f, 17.5f, "PE 排 右上", "", 0f, 0f, TextAnchor.MiddleCenter, 0.42f, false, null, 16, 0);
            DefPart("PE_L2", P_PE, 16f, 48.5f, "PE 排 左中", "", 0f, 0f, TextAnchor.MiddleCenter, 0.42f, false, null, 16, 0);
            DefPart("PE_R2", P_PE, 42.5f, 48.5f, "PE 排 右中", "", 0f, 0f, TextAnchor.MiddleCenter, 0.42f, false, null, 16, 0);
            DefPart("PE_L3", P_PE, 16f, 79.5f, "PE 排 左下", "", 0f, 0f, TextAnchor.MiddleCenter, 0.42f, false, null, 16, 0);
            DefPart("PE_R3", P_PE, 42.5f, 79.5f, "PE 排 右下（本电路不用）", "", 0f, 0f, TextAnchor.MiddleCenter, 0.42f, false, null, 16, 0);

            // ---- 电源进线 L1 / L2 / L3（N 只展示，接了算接错）与 PE 圆点：运行时圆点，跟着器件走 ----
            DefDot("SRC_L1", "QF_IN_L1", 0f, 0.45f, "电源 L1", "L1", 0f, 0.26f, ColL1);
            DefDot("SRC_L2", "QF_IN_L2", 0f, 0.45f, "电源 L2", "L2", 0f, 0.26f, ColL2);
            DefDot("SRC_L3", "QF_IN_L3", 0f, 0.45f, "电源 L3", "L3", 0f, 0.26f, ColL3);
            DefDot("SRC_N", "QF_IN_L3", 0.55f, 0.45f, "电源 N（本电路不用）", "N", 0f, 0.26f, -1);
            DefDot("PE_EXT", "PE_L1", -0.42f, 0f, "PE 电源进线", "PE", 0f, 0.26f, ColPE, 0.46f);
        }

        // =====================================================================
        //  接线答案：按「电气网络」校验，而不是逐根比对固定线对
        //  - AddNet：必须直接连通的一组端子（主回路、测量回路、PE），带颜色
        //  - AddCtrl / AddSwitch：控制回路。触点、线圈两个端子没有极性，参考电路图上也不标 11/12 朝向，
        //    所以每个触点允许正接或反接，校验时取错误最少的那种朝向。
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

        // 控制回路原理图节点编号（沿电流方向）
        const int CN_FU2OUT1 = 0;   // FU2 出线 1 → FR 常闭 95
        const int CN_FR_SB3 = 1;    // FR 常闭 96 → SB2 停止常闭 12
        const int CN_A = 2;         // 节点 A：SB2 常闭 11 = SB1 启动常开 13 = KM 自锁 13NO（三根线并一起）
        const int CN_B = 3;         // 节点 B：SB1 启动常开 14 = KM 自锁 14NO = KM 线圈 A2（三根线并一起）
        const int CN_FU2OUT2 = 4;   // KM 线圈 A1 → FU2 出线 2（L2 侧，绿色线）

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

            // ---- 主回路（20 根）----
            AddNet(ColL1, "SRC_L1", "QF_IN_L1");
            AddNet(ColL2, "SRC_L2", "QF_IN_L2");
            AddNet(ColL3, "SRC_L3", "QF_IN_L3");
            // QF 下口：一路去 FU1 主熔断器，FU1 进线端并出控制电源熔断器 FU2（L1 侧黄线、L2 侧绿线）
            AddNet(ColL1, "QF_OUT_L1", "FU1_IN_L1", "FU2_IN1");
            AddNet(ColL2, "QF_OUT_L2", "FU1_IN_L2", "FU2_IN2");
            AddNet(ColL3, "QF_OUT_L3", "FU1_IN_L3");
            AddNet(ColL1, "FU1_OUT_L1", "KM_1L1");
            AddNet(ColL2, "FU1_OUT_L2", "KM_3L2");
            AddNet(ColL3, "FU1_OUT_L3", "KM_5L3");
            // 主回路串入电流互感器一次侧：KM 出线 → 互感器 P1 / P2 → 热继电器进线
            AddNet(ColL1, "KM_2T1", "CT1_P1");
            AddNet(ColL2, "KM_4T2", "CT2_P1");
            AddNet(ColL3, "KM_6T3", "CT3_P1");
            AddNet(ColL1, "CT1_P2", "FR_L1_IN");
            AddNet(ColL2, "CT2_P2", "FR_L2_IN");
            AddNet(ColL3, "CT3_P2", "FR_L3_IN");
            AddNet(ColL1, "FR_T1_OUT", "M_U");
            AddNet(ColL2, "FR_T2_OUT", "M_V");
            AddNet(ColL3, "FR_T3_OUT", "M_W");

            // ---- 测量回路（6 根，黑色）：互感器二次侧 S2/S1 接对应电流表左右端 ----
            // TA1 的 S2 同时再引一根 PE 接地线到地排右上（二次侧一点接地），这一根仍是黄绿，用 pairColor 单独指定
            AddNet(ColCtrl, "AM1_L", "CT1_S2", "PE_R1");
            nets[nets.Count - 1].pairColor = new Dictionary<string, int> { { PairKey("PE_R1", "CT1_S2"), ColPE } };
            AddNet(ColCtrl, "AM1_R", "CT1_S1");
            AddNet(ColCtrl, "AM2_L", "CT2_S2");
            AddNet(ColCtrl, "AM2_R", "CT2_S1");
            AddNet(ColCtrl, "AM3_L", "CT3_S2");
            AddNet(ColCtrl, "AM3_R", "CT3_S1");
            // ---- PE 接地（5 根，黄绿）----
            // 电源 PE → 地排左上 → 左中 → 左下（左列三只串起来）；地排右中 → 电机外壳 PE；地排右上 → TA1 S2（在上面的测量网络里）
            AddNet(ColPE, "PE_EXT", "PE_L1", "PE_L2", "PE_L3");
            AddNet(ColPE, "PE_R2", "M_PE");

            // ---- 按钮控制回路（7 根）：全用黑色 ----
            AddCtrl(ColCtrl, "FU2_OUT1");                            // CN_FU2OUT1
            AddCtrl(ColCtrl);                                        // CN_FR_SB3
            AddCtrl(ColCtrl, "SB2_11", "SB1_13", "KM_13NO");         // CN_A：三根线汇在这里
            AddCtrl(ColCtrl, "SB1_14", "KM_14NO", "KM_A2");          // CN_B：三根线汇在这里
            AddCtrl(ColCtrl, "FU2_OUT2");                            // CN_FU2OUT2
            AddSwitch("FR_95", "FR_96", CN_FU2OUT1, CN_FR_SB3);       // 热继电器常闭
            AddSwitch("SB2_11", "SB2_12", CN_A, CN_FR_SB3);           // 停止按钮（常闭）
            AddSwitch("SB1_13", "SB1_14", CN_A, CN_B);                // 启动按钮（常开）
            AddSwitch("KM_13NO", "KM_14NO", CN_A, CN_B);              // 自锁辅助常开（与启动按钮并联）
            AddSwitch("KM_A1", "KM_A2", CN_FU2OUT2, CN_B);            // 接触器线圈（A1 侧接 FU2 出线 2，A2 侧接节点 B）

            requiredCount = CountRequired(0);
        }

        // 某种触点朝向下，把全部网络接通所需的最少导线数（触点正接时为 38 根）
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
