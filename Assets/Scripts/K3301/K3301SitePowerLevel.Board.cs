using System;
using System.Collections.Generic;
using ClimbPole;
using UnityEngine;
using K31Shared;
using UnityEngine.UI;

namespace K3301
{
    /// <summary>箱体 / 负荷种类。Z 总配电箱、F 分配电箱、L 照明开关箱、D 动力开关箱、PB 单相配电箱（配电箱接线阶段）。</summary>
    public enum BoxKind { Z, F, L, D, Lamp, Motor, PB }

    public partial class K3301SitePowerLevel
    {
        const float BoxPad = 18f;      // 箱壳黄色边框宽度（设计单位）

        // ---- 单相配电箱（器件与布局照搬 PowerBox 配电箱安装关）：左侧是箱外进线区，原点在箱壳外沿左上角
        const float PbOutside = 132f;                    // 箱壳左侧的箱外进线区宽
        const float PbW = 1040f, PbH = 690f;             // 箱壳外沿尺寸
        const float PbDevY = 176f, PbDevH = 280f;        // 导轨上 6 个器件的纵向位置
        const float PbYT = 198f, PbYB = 434f;            // 器件上 / 下接线螺钉的纵坐标
        const float PbStudX = -52f, PbStudDy = 62f;      // 箱外进线端子的 x / 端子间距（要放下端子控件的直径）
        const float PbTbX = 992f, PbTbY0 = 520f, PbTbDy = 26f;   // 零线排 6 位螺钉
        const float PbPeY = 600f;                        // 接地排螺钉的 y
        const float PbBodyX = 713f;                      // 箱体接地螺钉的 x
        static readonly string[] PbDevName = { "总开关", "电源保护", "厨卫插座开关", "房间插座开关", "照明 1", "照明 2" };
        static readonly string[] PbDevSprite = { "K3301/breaker_2p", "K3301/spd_2p", "K3301/rcd_3p", "K3301/rcd_3p", "K3301/breaker_1p", "K3301/breaker_1p" };
        static readonly float[] PbDevX = { 60f, 256.7f, 379.3f, 557.2f, 735.1f, 817.7f };
        static readonly float[] PbDevW = { 124.8f, 116.5f, 171.9f, 171.9f, 76.6f, 76.6f };

        // ---- 箱内线槽（纵坐标 / 横坐标，内容单位）。下标 0 → 4 对应去照明 2 / 照明 1 / 房间插座 / 厨卫插座 / 电源保护
        static readonly float[] PbLaneN = { 62f, 75f, 88f };                       // 顶部线槽外层：电源保护 / 厨卫 / 房间的 N
        static readonly float[] PbLaneL = { 110f, 123f, 136f, 149f, 162f };         // 顶部线槽内层：L 母线 5 股
        static readonly float[] PbGapX = { 195f, 208f, 221f, 234f, 247f };          // 总开关与电源保护之间的竖向线槽
        static readonly float[] PbFanY = { 486f, 499f, 512f, 525f, 538f };          // 总开关下出线 L 的扇形支线
        static readonly float[] PbCorrX = { 916f, 929f, 942f, 955f };               // 零线排左侧竖向线槽：总开关 N / 房间 / 厨卫 / 电源保护
        const float PbYN = 474f, PbYPe = 554f, PbYBody = 638f, PbYIn = 652f, PbXIn = 40f;

        static float PbPole(int dev, float frac) { return PbDevX[dev] + PbDevW[dev] * frac; }

        static readonly Color LightInk = Hex("#2B3440");
        static readonly Color ScrewSteel = Hex("#D2D9E0");
        static readonly Color ScrewLoose = Hex("#F5A23A");
        // 电缆外皮：要压得过深蓝色背景，太黑会“隐身”
        static readonly Color Jacket = Hex("#414A54");
        static readonly Color JacketHi = Hex("#626D79");

        sealed class Term
        {
            public string id, name, tag, group;
            public Color color;
            public BoxKind box;
            public float dx, dy;           // 箱体内容坐标
            public float ex, ey;           // 导线离开端子的方向
            public bool loose, active;
            public float pageX, pageY;     // 最近一次建板时的页面坐标
            public int serial = -1;        // 控件属于哪一次建板
            public RectTransform rt, screwRt, haloRt;
            public Image head, wireRing;
            public Color wireColor;
            public bool small;         // 铜排 / 端子排上的小端子：控件整体缩小，排上才排得下
        }

        sealed class Wire
        {
            public Term a, b;
            public Color color;
            public int run;
            public int ri = -1;        // 对应的接线规则（决定线径）
            public bool pe;
        }

        sealed class Switch
        {
            public string id, name, sprite;
            public BoxKind box;
            public int kind;               // 0 三极断路器 1 两极断路器外观 2 漏电保护器
            public float dx, dy, w, h;
            public bool on, tripped;
            public Image img;
            public RectTransform rt, lever;
            public Image leverImg;
        }

        sealed class BoxView
        {
            public BoxKind kind;
            public RectTransform rt;
            public float x, y, k, w, h;
            public float ox, oy;       // 内容原点的页面坐标：箱壳边框内侧左上角（PB 是箱壳外沿左上角，箱外进线区用负坐标）

            /// <summary>箱体内容坐标 → 页面坐标。</summary>
            public Vector2 Point(float cx, float cy)
            {
                return new Vector2(ox + cx * k, oy + cy * k);
            }
        }

        /// <summary>以箱体内容坐标（未缩放）绘制箱内元素，统一乘缩放系数。</summary>
        sealed class Painter
        {
            public K3301SitePowerLevel L;
            public RectTransform p;
            public BoxKind box;
            public float k, x0, y0;

            public float S(float v) { return v * k; }
            public int F(float v) { return Mathf.Max(9, Mathf.RoundToInt(v * k)); }

            public RectTransform At(string n, float x, float y, float w, float h)
            {
                return L.At(p, n, S(x), S(y), S(w), S(h));
            }

            public Image Img(string n, Sprite sp, Color c, float x, float y, float w, float h)
            {
                return L.ImageOf(At(n, x, y, w, h), sp, c);
            }

            public Text Txt(string n, string text, float x, float y, float w, float h, int size, Color c,
                TextAnchor a = TextAnchor.MiddleLeft, bool bold = false)
            {
                return L.Label(p, n, text, S(x), S(y), S(w), S(h), F(size), c, a, bold);
            }

            public Image Pic(string n, string key, float x, float y, float w, float h)
            {
                return L.Pic(p, n, key, S(x), S(y), S(w), S(h));
            }

            public Image Slice(string n, string key, float border, float x, float y, float w, float h, Color tint, bool tiled = false)
            {
                return L.SlicePic(p, n, key, border, S(x), S(y), S(w), S(h), tint, 1f / k, tiled);
            }

            /// <summary>圆角矩形（表头格、端子排等）。</summary>
            public Image Box(string n, float x, float y, float w, float h, Color c, float r)
            {
                return L.RoundBox(p, n, S(x), S(y), S(w), S(h), c, S(r));
            }

            public Image Line(string n, float x1, float y1, float x2, float y2, float t, Color c)
            {
                return L.Line(p, n, S(x1), S(y1), S(x2), S(y2), S(t), c);
            }

            public Image Circle(string n, float cx, float cy, float d, Color c)
            {
                return L.CircleBox(p, n, S(cx), S(cy), S(d), c);
            }

            /// <summary>红色感叹号标记（隐患点）。</summary>
            public Image Mark(string n, float cx, float cy)
            {
                var c = Circle(n, cx, cy, 44f, Hex("#E2574C"));
                L.Label(c.rectTransform, "叹号", "!", 0f, 0f, S(44f), S(44f), F(30), Color.white, TextAnchor.MiddleCenter, true);
                c.name = n;
                return c;
            }

            /// <summary>标题行（内容区顶部 0..30）。</summary>
            public void Title(string text, string tag)
            {
                Txt("箱名", text, 0f, -2f, 300f, 32f, 20, LightInk, TextAnchor.MiddleLeft, true);
                if (!string.IsNullOrEmpty(tag))
                    Txt("箱签", tag, 0f, 2f, BoxContentW(box) , 26f, 14, Hex("#6B5A1E"), TextAnchor.MiddleRight, true);
            }

            /// <summary>深色端子底座。</summary>
            public Image Strip(float x, float y, float w)
            {
                return Slice("端子底座", "K3301/tex_term_strip", 10, x, y, w, 30f, Color.white);
            }

            /// <summary>铜排（tint 为色条）。</summary>
            public Image Bar(float x, float y, float w, Color tint)
            {
                var bar = Slice("铜排", "K3301/tex_busbar", 12, x, y, w, 28f, Color.white);
                var stripe = Img("色条", L.spRect, tint, x + 6f, y + 11f, w - 12f, 6f);
                return bar;
            }

            /// <summary>静态螺钉（不可操作的端子）。</summary>
            public void Screw(float x, float y, Color c)
            {
                Circle("孔", x, y, 26f, Hex("#1E242B"));
                Img("螺钉", L.spCircle, ScrewSteel, x - 9f, y - 9f, 18f, 18f);
                Line("槽1", x - 5.5f, y, x + 5.5f, y, 2.2f, Hex("#4A525B"));
                Line("槽2", x, y - 5.5f, x, y + 5.5f, 2.2f, Hex("#4A525B"));
                Img("相色", L.spCircle, c, x - 2.5f, y + 15f, 5f, 5f);
            }

            /// <summary>登记端子位置；不可操作的端子直接画成静态螺钉。</summary>
            public void Term(string id)
            {
                Term t = L.termMap[id];
                t.pageX = x0 + S(t.dx);
                t.pageY = y0 + S(t.dy);
                if (!t.active) Screw(t.dx, t.dy, t.color);
            }
        }

        // ------------------------------------------------------------ 板上数据

        readonly List<Term> terms = new List<Term>();
        readonly Dictionary<string, Term> termMap = new Dictionary<string, Term>();
        readonly List<Wire> wires = new List<Wire>();
        readonly List<Switch> switches = new List<Switch>();
        readonly List<BoxView> boxViews = new List<BoxView>();
        RectTransform boardLayer, wireLayer, termLayer;
        int boardSerial;
        float boardK = 1f;

        // 现场状态（跨阶段保留）
        bool doorOpen, doorPeFixed, boxGroundFixed, breakerSeated, signHung = true;

        // 当前阶段的交互开关
        bool switchesClickable, testsClickable;
        Action<Term> termClick;
        Action<Term> termPress;
        Action<Term, Vector2> termDrag, termRelease;
        Action<Switch> switchClick, testClick;

        static float BoxContentW(BoxKind k)
        {
            switch (k)
            {
                case BoxKind.Z: return 440f;
                case BoxKind.F: return 560f;
                case BoxKind.L: return 400f;
                case BoxKind.D: return 400f;
                case BoxKind.PB: return PbOutside + PbW;
                default: return 200f;
            }
        }

        static float BoxContentH(BoxKind k)
        {
            switch (k)
            {
                case BoxKind.Z: return 660f;
                case BoxKind.F: return 640f;
                case BoxKind.L: return 330f;
                case BoxKind.D: return 330f;
                case BoxKind.PB: return PbH;
                default: return 300f;
            }
        }

        /// <summary>现场状态全部复位（重新开始关卡时调用）。</summary>
        void ResetSiteState()
        {
            doorOpen = false;
            doorPeFixed = false;
            boxGroundFixed = false;
            breakerSeated = false;
            signHung = true;
            wires.Clear();
            for (int i = 0; i < rules.Count; i++) rules[i].done = false;
            for (int i = 0; i < terms.Count; i++) { terms[i].loose = false; terms[i].active = false; terms[i].rt = null; terms[i].serial = -1; }
            for (int i = 0; i < switches.Count; i++) { switches[i].on = false; switches[i].tripped = false; switches[i].rt = null; switches[i].lever = null; }
            ClearCables();
        }

        void DefineBoard()
        {
            // ---- 总配电箱
            AddTerm("Z_L1", "总箱出线 L1", "L1", WireL1, "", BoxKind.Z, 90f, 601f, 0f, 1f);
            AddTerm("Z_L2", "总箱出线 L2", "L2", WireL2, "", BoxKind.Z, 150f, 601f, 0f, 1f);
            AddTerm("Z_L3", "总箱出线 L3", "L3", WireL3, "", BoxKind.Z, 210f, 601f, 0f, 1f);
            for (int i = 0; i < 3; i++)
            {
                AddTerm("Z_N" + i, "总箱 N 零排", "", WireN, "Z_N", BoxKind.Z, 272f + i * 60f, 126f, 1f, 0f);
                AddTerm("Z_PE" + i, "总箱 PE 接地排", "", WirePE, "Z_PE", BoxKind.Z, 272f + i * 60f, 208f, 1f, 0f);
            }
            AddTerm("Z_DOOR", "总箱箱门接地螺钉", "", WirePE, "", BoxKind.Z, 277f, 277f, 0f, -1f);

            // ---- 分配电箱
            AddTerm("F_IN_L1", "分箱进线 L1", "L1", WireL1, "", BoxKind.F, 220f, 53f, 0f, -1f);
            AddTerm("F_IN_L2", "分箱进线 L2", "L2", WireL2, "", BoxKind.F, 280f, 53f, 0f, -1f);
            AddTerm("F_IN_L3", "分箱进线 L3", "L3", WireL3, "", BoxKind.F, 340f, 53f, 0f, -1f);
            AddTerm("F_L", "分箱照明出线 L", "L", WireL3, "", BoxKind.F, 90f, 591f, 0f, 1f);
            AddTerm("F_P1", "分箱动力出线 L1", "L1", WireL1, "", BoxKind.F, 380f, 591f, 0f, 1f);
            AddTerm("F_P2", "分箱动力出线 L2", "L2", WireL2, "", BoxKind.F, 430f, 591f, 0f, 1f);
            AddTerm("F_P3", "分箱动力出线 L3", "L3", WireL3, "", BoxKind.F, 480f, 591f, 0f, 1f);
            for (int i = 0; i < 3; i++)
            {
                AddTerm("F_N" + i, "分箱 N 零排", "", WireN, "F_N", BoxKind.F, 215f + i * 45f, 422f, 0f, 1f);
                AddTerm("F_PE" + i, "分箱 PE 接地排", "", WirePE, "F_PE", BoxKind.F, 215f + i * 45f, 494f, 0f, 1f);
            }

            // ---- 照明开关箱
            AddTerm("L_IN_L", "照明箱进线 L", "L", WireL3, "", BoxKind.L, 70f, 53f, 0f, -1f);
            AddTerm("L_IN_N", "照明箱进线 N", "N", WireN, "", BoxKind.L, 268f, 53f, 0f, -1f);
            AddTerm("L_IN_PE", "照明箱进线 PE", "PE", WirePE, "", BoxKind.L, 356f, 53f, 0f, -1f);
            AddTerm("L_OUT_L", "照明箱出线 L", "L", WireL3, "", BoxKind.L, 196f, 244f, 0f, 1f);
            AddTerm("L_OUT_N", "照明箱出线 N", "N", WireN, "", BoxKind.L, 268f, 244f, 0f, 1f);
            AddTerm("L_OUT_PE", "照明箱出线 PE", "PE", WirePE, "", BoxKind.L, 356f, 250f, 0f, 1f);

            // ---- 动力开关箱
            AddTerm("D_IN_L1", "动力箱进线 L1", "L1", WireL1, "", BoxKind.D, 65f, 53f, 0f, -1f);
            AddTerm("D_IN_L2", "动力箱进线 L2", "L2", WireL2, "", BoxKind.D, 130f, 53f, 0f, -1f);
            AddTerm("D_IN_L3", "动力箱进线 L3", "L3", WireL3, "", BoxKind.D, 195f, 53f, 0f, -1f);
            AddTerm("D_IN_PE", "动力箱进线 PE", "PE", WirePE, "", BoxKind.D, 356f, 53f, 0f, -1f);
            AddTerm("D_OUT_U", "动力箱出线 U", "U", WireL1, "", BoxKind.D, 196f, 244f, 0f, 1f);
            AddTerm("D_OUT_V", "动力箱出线 V", "V", WireL2, "", BoxKind.D, 248f, 244f, 0f, 1f);
            AddTerm("D_OUT_W", "动力箱出线 W", "W", WireL3, "", BoxKind.D, 300f, 244f, 0f, 1f);
            AddTerm("D_OUT_PE", "动力箱出线 PE", "PE", WirePE, "", BoxKind.D, 80f, 250f, 0f, 1f);

            // ---- 负荷
            AddTerm("M_L_L", "照明灯 L", "L", WireL3, "", BoxKind.Lamp, 50f, 272f, -1f, 0f);
            AddTerm("M_L_N", "照明灯 N", "N", WireN, "", BoxKind.Lamp, 100f, 272f, -1f, 0f);
            AddTerm("M_L_PE", "照明灯 PE", "PE", WirePE, "", BoxKind.Lamp, 150f, 272f, -1f, 0f);
            AddTerm("M_U", "电动机 U", "U", WireL1, "", BoxKind.Motor, 35f, 282f, -1f, 0f);
            AddTerm("M_V", "电动机 V", "V", WireL2, "", BoxKind.Motor, 80f, 282f, -1f, 0f);
            AddTerm("M_W", "电动机 W", "W", WireL3, "", BoxKind.Motor, 125f, 282f, -1f, 0f);
            AddTerm("M_PE", "电动机 PE", "PE", WirePE, "", BoxKind.Motor, 170f, 282f, -1f, 0f);

            // ---- 单相配电箱（配电箱接线阶段）。端子编号沿用 PowerBox 配电箱安装关：S<器件序号>T/B<极>、TB 零线排、PE 接地排
            AddTerm("IN_L", "进线 L（火线）", "", WireL3, "", BoxKind.PB, PbStudX, PbYT, 1f, 0f);
            AddTerm("IN_N", "进线 N（零线）", "", WireN, "", BoxKind.PB, PbStudX, PbYT + PbStudDy, 1f, 0f);
            AddTerm("IN_PE", "进线 PE（地线）", "", WirePE, "", BoxKind.PB, PbStudX, PbYT + PbStudDy * 2f, 1f, 0f);
            // S0 总开关（2P 断路器）
            AddTerm("S0T1", "总开关上进线 L", "", WireL3, "", BoxKind.PB, PbPole(0, 0.25f), PbYT, 0f, -1f);
            AddTerm("S0T2", "总开关上进线 N", "", WireN, "", BoxKind.PB, PbPole(0, 0.75f), PbYT, 0f, -1f);
            AddTerm("S0B1", "总开关下出线 L", "", WireL3, "", BoxKind.PB, PbPole(0, 0.25f), PbYB, 0f, 1f);
            AddTerm("S0B2", "总开关下出线 N", "", WireN, "", BoxKind.PB, PbPole(0, 0.75f), PbYB, 0f, 1f);
            // S1 电源保护（浪涌保护器）：上 L / N，下 PE
            AddTerm("S1T1", "电源保护上进线 L", "", WireL3, "", BoxKind.PB, PbPole(1, 0.28f), PbYT, 0f, -1f);
            AddTerm("S1T2", "电源保护上进线 N", "", WireN, "", BoxKind.PB, PbPole(1, 0.72f), PbYT, 0f, -1f);
            AddTerm("S1B1", "电源保护下 PE", "", WirePE, "", BoxKind.PB, PbPole(1, 0.70f), PbYB, 0f, 1f);
            // S2 / S3 两个插座回路的漏电保护器：出线（负荷侧）本关不接，只画成静态螺钉
            AddTerm("S2T1", "厨卫插座开关上进线 L", "", WireL3, "", BoxKind.PB, PbPole(2, 0.25f), PbYT, 0f, -1f);
            AddTerm("S2T2", "厨卫插座开关上进线 N", "", WireN, "", BoxKind.PB, PbPole(2, 0.75f), PbYT, 0f, -1f);
            AddTerm("S2B1", "厨卫插座开关出线 L", "", WireL3, "", BoxKind.PB, PbPole(2, 0.25f), PbYB, 0f, 1f);
            AddTerm("S2B2", "厨卫插座开关出线 N", "", WireN, "", BoxKind.PB, PbPole(2, 0.75f), PbYB, 0f, 1f);
            AddTerm("S3T1", "房间插座开关上进线 L", "", WireL3, "", BoxKind.PB, PbPole(3, 0.25f), PbYT, 0f, -1f);
            AddTerm("S3T2", "房间插座开关上进线 N", "", WireN, "", BoxKind.PB, PbPole(3, 0.75f), PbYT, 0f, -1f);
            AddTerm("S3B1", "房间插座开关出线 L", "", WireL3, "", BoxKind.PB, PbPole(3, 0.25f), PbYB, 0f, 1f);
            AddTerm("S3B2", "房间插座开关出线 N", "", WireN, "", BoxKind.PB, PbPole(3, 0.75f), PbYB, 0f, 1f);
            // S4 / S5 照明回路的 1P 断路器
            AddTerm("S4T1", "照明 1 开关上进线", "", WireL3, "", BoxKind.PB, PbPole(4, 0.5f), PbYT, 0f, -1f);
            AddTerm("S4B1", "照明 1 开关出线", "", WireL3, "", BoxKind.PB, PbPole(4, 0.5f), PbYB, 0f, 1f);
            AddTerm("S5T1", "照明 2 开关上进线", "", WireL3, "", BoxKind.PB, PbPole(5, 0.5f), PbYT, 0f, -1f);
            AddTerm("S5B1", "照明 2 开关出线", "", WireL3, "", BoxKind.PB, PbPole(5, 0.5f), PbYB, 0f, 1f);
            for (int i = 0; i < 6; i++)
                AddTerm("TB" + (i + 1), "零线排第 " + (i + 1) + " 位", "", WireN, "TB", BoxKind.PB, PbTbX, PbTbY0 + PbTbDy * i, -1f, 0f).small = true;
            AddTerm("PE1", "接地排左螺钉", "", WirePE, "PEB", BoxKind.PB, 200f, PbPeY, 0f, -1f).small = true;
            AddTerm("PE2", "接地排右螺钉", "", WirePE, "PEB", BoxKind.PB, 257f, PbPeY, 0f, -1f).small = true;
            AddTerm("BODY_PE", "箱体接地螺钉", "", WirePE, "", BoxKind.PB, PbBodyX, PbPeY, 0f, 1f).small = true;

            // ---- 开关器件
            AddSwitch("Z_QF", "总断路器", 0, "K3301/breaker_3p", BoxKind.Z, 40f, 84f, 160f, 250f);
            AddSwitch("Z_RCD", "总漏电保护器", 2, "K3301/rcd_3p", BoxKind.Z, 65f, 384f, 110f, 179f);
            AddSwitch("F_QF", "分箱总断路器", 0, "K3301/breaker_3p", BoxKind.F, 200f, 84f, 160f, 250f);
            AddSwitch("F_L", "照明支路断路器", 1, "K3301/breaker_2p", BoxKind.F, 50f, 376f, 80f, 179f);
            AddSwitch("F_P", "动力支路断路器", 0, "K3301/breaker_3p", BoxKind.F, 350f, 376f, 120f, 187f);
            AddSwitch("L_QF", "照明箱断路器", 1, "K3301/breaker_2p", BoxKind.L, 46f, 82f, 56f, 125f);
            AddSwitch("L_RCD", "照明箱漏电保护器", 2, "K3301/rcd_3p", BoxKind.L, 176f, 76f, 84f, 137f);
            AddSwitch("D_QF", "动力箱断路器", 0, "K3301/breaker_3p", BoxKind.D, 36f, 80f, 81f, 126f);
            AddSwitch("D_RCD", "动力箱漏电保护器", 2, "K3301/rcd_3p", BoxKind.D, 200f, 76f, 84f, 137f);
            AddSwitch("M_SW", "设备开关", 1, "K3301/breaker_2p", BoxKind.Motor, 140f, 178f, 40f, 76f);
        }

        Term AddTerm(string id, string name, string tag, Color color, string group, BoxKind box, float dx, float dy, float ex, float ey)
        {
            var t = new Term { id = id, name = name, tag = tag, color = color, group = group ?? "", box = box, dx = dx, dy = dy, ex = ex, ey = ey };
            terms.Add(t);
            termMap[id] = t;
            return t;
        }

        void AddSwitch(string id, string name, int kind, string sprite, BoxKind box, float dx, float dy, float w, float h)
        {
            var s = new Switch { id = id, name = name, kind = kind, sprite = sprite, box = box, dx = dx, dy = dy, w = w, h = h };
            switches.Add(s);
        }

        Switch FindSwitch(string id)
        {
            for (int i = 0; i < switches.Count; i++) if (switches[i].id == id) return switches[i];
            return null;
        }

        BoxView FindBox(BoxKind kind)
        {
            for (int i = 0; i < boxViews.Count; i++) if (boxViews[i].kind == kind) return boxViews[i];
            return null;
        }

        // ------------------------------------------------------------ 建板

        /// <summary>开始建板：创建箱体 / 导线 / 端子三层，清掉所有端子的可操作标记（由阶段自行激活）。</summary>
        void BeginBoard()
        {
            boardLayer = Stretch(stageLayer, "箱体层");
            wireLayer = Stretch(stageLayer, "导线层");
            termLayer = Stretch(stageLayer, "端子层");
            boardSerial++;
            boxViews.Clear();
            // 导线层重建了：旧的电缆段 / 电缆牌 / 电流点都已销毁，引用要清掉
            for (int r = 0; r < 5; r++) { cableSegs[r] = null; cableLabelRts[r] = null; cablePaths[r] = null; }
            cableDots.Clear();
            switchesClickable = false;
            testsClickable = false;
            termClick = null;
            termPress = null;
            termDrag = null;
            termRelease = null;
            switchClick = null;
            testClick = null;
        }

        BoxView PlaceBox(BoxKind kind, float x, float y, float k)
        {
            // PB 的内容区左侧是箱外进线区，不画箱壳；内容原点取箱壳外沿左上角，进线端子用负坐标
            float inset = kind == BoxKind.PB ? PbOutside : 0f;
            float w = (BoxContentW(kind) + BoxPad * 2f) * k;
            float h = (BoxContentH(kind) + BoxPad * 2f) * k;
            var rt = At(boardLayer, "箱_" + kind, x, y, w, h);
            var bv = new BoxView
            {
                kind = kind, rt = rt, x = x, y = y, k = k, w = w, h = h,
                ox = x + (BoxPad + inset) * k, oy = y + BoxPad * k
            };
            boxViews.Add(bv);

            // 阴影 + 箱壳
            float sx = inset * k, sw = w - sx;
            var sh = SlicePic(rt, "阴影", "K3301/tex_box_shadow", 32, sx - 12f * k, -10f * k, sw + 24f * k, h + 26f * k, new Color(1f, 1f, 1f, 0.85f), 1f / k);
            sh.raycastTarget = false;
            string shell = kind == BoxKind.Lamp || kind == BoxKind.Motor ? "K3301/tex_box_gray" : "K3301/tex_box_yellow";
            SlicePic(rt, "箱壳", shell, 40, sx, 0f, sw, h, Color.white, 40f / (BoxPad * k));

            // 内容容器：原点在黄色边框内侧左上角（PB 为箱壳外沿左上角），箱内元素全部按内容坐标画在它里面（叠在箱壳之上）
            var content = At(rt, "内容", (BoxPad + inset) * k, BoxPad * k, (BoxContentW(kind) - inset) * k, BoxContentH(kind) * k);
            var b = new Painter { L = this, p = content, box = kind, k = k, x0 = bv.ox, y0 = bv.oy };

            switch (kind)
            {
                case BoxKind.Z: PaintZ(b); break;
                case BoxKind.F: PaintF(b); break;
                case BoxKind.L: PaintL(b); break;
                case BoxKind.D: PaintD(b); break;
                case BoxKind.Lamp: PaintLamp(b); break;
                case BoxKind.Motor: PaintMotor(b); break;
                case BoxKind.PB: PaintPB(b); break;
            }
            return bv;
        }

        /// <summary>建板收尾：给可操作端子生成控件。</summary>
        void EndBoard()
        {
            for (int i = 0; i < terms.Count; i++)
            {
                Term t = terms[i];
                if (t.active && t.serial != boardSerial) BuildTermWidget(t);
                else if (!t.active) { t.rt = null; t.serial = -1; }
            }
        }

        // ---- 各箱体内容（内容坐标，原点为箱壳内侧左上角）

        void PaintZ(Painter b)
        {
            b.Title("一级箱 · 总配电箱", "TN-S 三相五线");

            // 进线（电源侧，静态）
            b.Txt("进线", "进线", 0f, 38f, 50f, 30f, 16, LightInk, TextAnchor.MiddleLeft, true);
            b.Strip(50f, 38f, 180f);
            b.Screw(90f, 53f, WireL1);
            b.Screw(150f, 53f, WireL2);
            b.Screw(210f, 53f, WireL3);
            for (int i = 0; i < 3; i++) b.Line("进线", 90f + i * 60f, 62f, 104f + i * 35.2f, 84f, 3f, PhaseColor(i));

            Device(b, "Z_QF");
            // 总断路器 → 漏电保护器的三根跳线
            float[] qfB = { 104f, 139.2f, 176f }, rcdT = { 91f, 116f, 142f };
            for (int i = 0; i < 3; i++) b.Line("跳线", qfB[i], 334f, rcdT[i], 384f, 3.5f, PhaseColor(i));
            Device(b, "Z_RCD");
            b.Txt("器件名", "总断路器", 20f, 60f, 60f, 20f, 12, Hex("#5A6673"));
            b.Txt("器件名", "漏电保护器", 20f, 452f, 60f, 20f, 12, Hex("#5A6673"));

            // 出线
            b.Txt("出线", "出线", 0f, 586f, 50f, 30f, 16, LightInk, TextAnchor.MiddleLeft, true);
            b.Strip(50f, 586f, 180f);
            float[] rcdB = { 91f, 116f, 142f }, outX = { 90f, 150f, 210f };
            for (int i = 0; i < 3; i++) b.Line("出线", rcdB[i], 563f, outX[i], 586f, 3.5f, PhaseColor(i));
            b.Term("Z_L1");
            b.Term("Z_L2");
            b.Term("Z_L3");
            b.Txt("去向", "→ 分配电箱 · 五芯电缆", 40f, 620f, 200f, 20f, 12, Hex("#5A6673"), TextAnchor.MiddleCenter);

            // N / PE 排
            b.Txt("N标题", "N 零线排", 232f, 84f, 180f, 24f, 17, Hex("#1D56C4"), TextAnchor.MiddleLeft, true);
            b.Bar(232f, 112f, 200f, WireN);
            b.Txt("PE标题", "PE 接地排", 232f, 166f, 180f, 24f, 17, Hex("#4E7A0B"), TextAnchor.MiddleLeft, true);
            b.Bar(232f, 194f, 200f, WirePE);
            for (int i = 0; i < 3; i++) { b.Term("Z_N" + i); b.Term("Z_PE" + i); }

            // 箱门接地端子
            b.Txt("门标题", "箱门接地", 232f, 246f, 90f, 16f, 12, Hex("#5A6673"), TextAnchor.MiddleLeft, true);
            b.Strip(232f, 262f, 90f);
            b.Term("Z_DOOR");
            if (doorPeFixed) DoorPeWire(b, true);

            // 禁止合闸牌（作业期间挂着）
            if (signHung)
            {
                var sign = b.Pic("禁止合闸牌", "K3301/sign_noclose", 344f, 240f, 96f, 60f);
                sign.name = "禁止合闸牌";
            }

            // 箱体接地（PE 排 → 接地极）：没接好时用橙色虚线示意并挂感叹标记
            if (boxGroundFixed)
            {
                b.Line("接地线", 236f, 210f, 222f, 232f, 5f, Hex("#1B1E22"));
                b.Line("接地线", 222f, 232f, 222f, 616f, 5f, Hex("#1B1E22"));
            }
            else
            {
                Color ghost = new Color(0.90f, 0.56f, 0.22f, 0.85f);
                b.Line("接地虚线", 236f, 210f, 222f, 232f, 5f, ghost);
                for (int i = 0; i < 10; i++) b.Line("接地虚线", 222f, 240f + i * 38f, 222f, 258f + i * 38f, 5f, ghost);
                b.Mark("接地标记", 222f, 440f);
            }
            GroundSymbol(b, 222f, 620f);
            b.Txt("接地说明", "重复接地", 0f, 600f, 200f, 20f, 12, Hex("#5A6673"), TextAnchor.MiddleRight);

            // 隐患：箱门黄绿地线脱开（线头耷拉着）、元器件没卡牢
            if (!doorPeFixed)
            {
                b.Line("门地线头", 277f, 277f, 262f, 304f, 4.5f, WirePE);
                b.Line("门地线头", 262f, 304f, 256f, 312f, 4.5f, Hex("#5E8A12"));
                b.Mark("地线标记", 302f, 320f);
            }
            if (!breakerSeated) b.Mark("松动标记", 200f, 404f);

            // 出线口
            Knockout(b, 330f, 342f);
            b.Txt("出线口", "下出线口", 270f, 362f, 160f, 20f, 12, Hex("#5A6673"), TextAnchor.MiddleCenter);
        }

        void PaintF(Painter b)
        {
            b.Title("二级箱 · 分配电箱", "一机一闸一漏一箱");

            b.Strip(180f, 38f, 180f);
            float[] inX = { 220f, 280f, 340f }, top = { 264f, 299.2f, 336f };
            for (int i = 0; i < 3; i++) { b.Term("F_IN_L" + (i + 1)); b.Line("进线", inX[i], 62f, top[i], 84f, 3.5f, PhaseColor(i)); }
            Device(b, "F_QF");
            b.Txt("器件名", "总断路器", 200f, 60f, 80f, 20f, 12, Hex("#5A6673"));

            // 三相母线 → 两条支路
            for (int i = 0; i < 3; i++)
            {
                b.Line("母线", top[i], 334f, top[i], 346f + i * 4f, 3.5f, PhaseColor(i));
                b.Line("母线", top[i], 346f + i * 4f, i == 0 ? 69f : 452f, 346f + i * 4f, 3.5f, PhaseColor(i));
            }
            b.Line("母线", 69f, 346f, 69f, 376f, 3.5f, WireL1);
            float[] pTop = { 398f, 424.4f, 452f };
            for (int i = 0; i < 3; i++) b.Line("母线", pTop[i], 346f + i * 4f, pTop[i], 376f, 3.5f, PhaseColor(i));
            Device(b, "F_L");
            Device(b, "F_P");

            // 支路出线
            b.Strip(30f, 576f, 120f);
            b.Line("出线", 68.8f, 555f, 90f, 576f, 3.5f, WireL3);
            b.Term("F_L");
            b.Strip(350f, 576f, 160f);
            float[] pOut = { 380f, 430f, 480f };
            for (int i = 0; i < 3; i++) b.Line("出线", pTop[i], 563f, pOut[i], 576f, 3.5f, PhaseColor(i));
            b.Term("F_P1");
            b.Term("F_P2");
            b.Term("F_P3");
            b.Txt("去向", "→ 照明开关箱 · 三芯", 10f, 608f, 160f, 20f, 12, Hex("#5A6673"), TextAnchor.MiddleCenter);
            b.Txt("去向", "→ 动力开关箱 · 四芯", 340f, 608f, 180f, 20f, 12, Hex("#5A6673"), TextAnchor.MiddleCenter);

            // N / PE 排
            b.Txt("N标题", "N 零线排", 180f, 384f, 150f, 22f, 16, Hex("#1D56C4"), TextAnchor.MiddleLeft, true);
            b.Bar(190f, 408f, 140f, WireN);
            b.Txt("PE标题", "PE 接地排", 180f, 456f, 150f, 22f, 16, Hex("#4E7A0B"), TextAnchor.MiddleLeft, true);
            b.Bar(190f, 480f, 140f, WirePE);
            for (int i = 0; i < 3; i++) { b.Term("F_N" + i); b.Term("F_PE" + i); }

            Knockout(b, 270f, 548f);
            b.Txt("出线口", "出线口", 200f, 566f, 160f, 20f, 12, Hex("#5A6673"), TextAnchor.MiddleCenter);
        }

        void PaintL(Painter b)
        {
            b.Title("三级箱 · 照明开关箱", "一火一零一地");

            b.Strip(40f, 38f, 250f);
            b.Strip(320f, 38f, 70f);
            b.Term("L_IN_L");
            b.Term("L_IN_N");
            b.Term("L_IN_PE");
            b.Slice("导轨", "K3301/tex_din_rail", 10, 20f, 206f, 360f, 14f, Color.white, true);

            // L：进线 → 断路器 → 跳线 → 漏保
            b.Line("L线", 70f, 62f, 70f, 70f, 3.5f, WireL3);
            b.Line("L线", 70f, 70f, 59f, 70f, 3.5f, WireL3);
            b.Line("L线", 59f, 70f, 59f, 82f, 3.5f, WireL3);
            b.Line("跳线", 59f, 207f, 59f, 224f, 3.5f, WireL3);
            b.Line("跳线", 59f, 224f, 120f, 224f, 3.5f, WireL3);
            b.Line("跳线", 120f, 224f, 120f, 68f, 3.5f, WireL3);
            b.Line("跳线", 120f, 68f, 196f, 68f, 3.5f, WireL3);
            b.Line("跳线", 196f, 68f, 196f, 76f, 3.5f, WireL3);
            // N：直通
            b.Line("N线", 268f, 62f, 268f, 244f, 3.5f, WireN);
            // PE：进线 → PE 排
            b.Line("PE线", 356f, 62f, 356f, 236f, 3.5f, WirePE);

            Device(b, "L_QF");
            Device(b, "L_RCD");
            b.Line("出线", 195.7f, 213f, 196f, 244f, 3.5f, WireL3);
            b.Term("L_OUT_L");
            b.Term("L_OUT_N");

            b.Txt("PE标题", "PE", 300f, 220f, 40f, 16f, 12, Hex("#4E7A0B"), TextAnchor.MiddleLeft, true);
            b.Bar(300f, 236f, 90f, WirePE);
            b.Term("L_OUT_PE");

            b.Txt("去向", "→ 照明灯 · 三芯电缆", 10f, 276f, 220f, 22f, 13, Hex("#5A6673"), TextAnchor.MiddleLeft);
            SideKnockout(b, true, 150f);
        }

        void PaintD(Painter b)
        {
            b.Title("三级箱 · 动力开关箱", "三火一地");

            b.Strip(30f, 38f, 200f);
            b.Strip(320f, 38f, 70f);
            float[] inX = { 65f, 130f, 195f }, qfT = { 68.4f, 86.2f, 104.9f };
            for (int i = 0; i < 3; i++) { b.Term("D_IN_L" + (i + 1)); b.Line("进线", inX[i], 62f, inX[i], 68f, 3.5f, PhaseColor(i)); b.Line("进线", inX[i], 68f, qfT[i], 68f, 3.5f, PhaseColor(i)); b.Line("进线", qfT[i], 68f, qfT[i], 80f, 3.5f, PhaseColor(i)); }
            b.Term("D_IN_PE");
            b.Slice("导轨", "K3301/tex_din_rail", 10, 20f, 206f, 360f, 14f, Color.white, true);

            // 断路器 → 漏保：三根汇成一根跳线束
            for (int i = 0; i < 3; i++) b.Line("跳线", qfT[i], 206f, 150f, 226f, 3.5f, PhaseColor(i));
            b.Line("跳线束", 150f, 226f, 190f, 226f, 9f, Hex("#3A4149"));
            b.Line("跳线束", 190f, 226f, 190f, 66f, 9f, Hex("#3A4149"));
            b.Line("跳线束", 190f, 66f, 220f, 66f, 9f, Hex("#3A4149"));
            b.Line("跳线束", 220f, 66f, 220f, 76f, 9f, Hex("#3A4149"));

            // PE：沿右侧下行，再沿底部回到 PE 排
            b.Line("PE线", 356f, 62f, 356f, 292f, 3.5f, WirePE);
            b.Line("PE线", 356f, 292f, 80f, 292f, 3.5f, WirePE);
            b.Line("PE线", 80f, 292f, 80f, 264f, 3.5f, WirePE);

            Device(b, "D_QF");
            Device(b, "D_RCD");
            float[] rcdB = { 219.7f, 258.8f }, outX = { 196f, 248f, 300f };
            for (int i = 0; i < 3; i++) b.Line("出线", rcdB[Mathf.Min(i, 1)], 213f, outX[i], 244f, 3.5f, PhaseColor(i));
            b.Term("D_OUT_U");
            b.Term("D_OUT_V");
            b.Term("D_OUT_W");

            b.Txt("PE标题", "PE", 30f, 220f, 40f, 16f, 12, Hex("#4E7A0B"), TextAnchor.MiddleLeft, true);
            b.Bar(30f, 236f, 100f, WirePE);
            b.Term("D_OUT_PE");
            b.Txt("去向", "→ 电动机 · 四芯电缆", 150f, 300f, 220f, 22f, 13, Hex("#5A6673"), TextAnchor.MiddleRight);
            SideKnockout(b, true, 150f);
        }

        /// <summary>
        /// 单相配电箱（配电箱接线阶段）。内容原点在箱壳外沿左上角，箱外进线区用负坐标；
        /// 器件、端子排的位置和端子编号照搬 PowerBox 配电箱安装关。
        /// </summary>
        void PaintPB(Painter b)
        {
            b.Txt("箱名", "单相配电箱", 18f, 1f, 200f, 16f, 13, Hex("#6B5A1E"), TextAnchor.MiddleLeft, true);

            // 箱外：进线端子排与标注（可操作的端子控件由端子层生成；标注放端子左侧，深色底上用亮色）
            b.Txt("进线标题", "进线", -PbOutside, PbYT - 48f, PbOutside, 22f, 15, Ink, TextAnchor.MiddleCenter, true);
            b.Slice("进线排", "K3301/tex_term_strip", 10, PbStudX - 18f, PbYT - 26f, 36f, PbStudDy * 2f + 52f, Color.white);
            b.Txt("进线L", "L 火线", -PbOutside, PbYT - 11f, 58f, 22f, 12, Hex("#FF7368"), TextAnchor.MiddleRight, true);
            b.Txt("进线N", "N 零线", -PbOutside, PbYT + PbStudDy - 11f, 58f, 22f, 12, Hex("#62A8FF"), TextAnchor.MiddleRight, true);
            b.Txt("进线PE", "PE 地线", -PbOutside, PbYT + PbStudDy * 2f - 11f, 58f, 22f, 12, Hex("#B4D455"), TextAnchor.MiddleRight, true);
            SideKnockout(b, false, PbYT + PbStudDy * 0.5f);

            // 导轨与器件
            b.Slice("导轨", "K3301/tex_din_rail", 10, 36f, PbDevY + 34f, 890f, 12f, Color.white, true);
            b.Slice("导轨", "K3301/tex_din_rail", 10, 36f, PbDevY + PbDevH - 46f, 890f, 12f, Color.white, true);
            for (int i = 0; i < 6; i++)
            {
                // 表头格以相邻器件的中线分界，正好各占一段
                float l = i == 0 ? 40f : (PbPole(i - 1, 0.5f) + PbPole(i, 0.5f)) * 0.5f;
                float r = i == 5 ? 914f : (PbPole(i, 0.5f) + PbPole(i + 1, 0.5f)) * 0.5f;
                b.Box("表头" + i, l, 22f, r - l - 2f, 28f, Hex("#DCE6F1"), 5f);
                b.Txt("表头名" + i, PbDevName[i], l, 22f, r - l - 2f, 28f, 16, LightInk, TextAnchor.MiddleCenter, true);
                b.Pic("器件" + i, PbDevSprite[i], PbDevX[i], PbDevY, PbDevW[i], PbDevH);
            }
            // 登记箱内全部 PB 端子的页面坐标：可操作的由端子层生成控件，负荷侧出线本关不接、画成静态螺钉
            string[] pbTerms =
            {
                "IN_L", "IN_N", "IN_PE",
                "S0T1", "S0T2", "S0B1", "S0B2", "S1T1", "S1T2", "S1B1",
                "S2T1", "S2T2", "S2B1", "S2B2", "S3T1", "S3T2", "S3B1", "S3B2",
                "S4T1", "S4B1", "S5T1", "S5B1",
                "TB1", "TB2", "TB3", "TB4", "TB5", "TB6", "PE1", "PE2", "BODY_PE",
            };
            foreach (var id in pbTerms) b.Term(id);

            // 零线排（右下，竖装六位）
            b.Box("零线排", PbTbX - 18f, 466f, 36f, PbH - 18f - 466f, Hex("#F08A2A"), 5f);
            for (int i = 0; i < 5; i++)
            {
                float y = PbTbY0 + PbTbDy * (i + 0.5f);
                b.Line("零排格", PbTbX - 16f, y, PbTbX + 16f, y, 1.5f, Hex("#C4621A"));
            }
            b.Circle("N徽", PbTbX, 490f, 30f, Hex("#1D56C4"));
            b.Txt("N字", "N", PbTbX - 15f, 475f, 30f, 30f, 17, Color.white, TextAnchor.MiddleCenter, true);
            b.Txt("零排标题", "N 零线排 →", 760f, 482f, 145f, 20f, 14, Hex("#1D56C4"), TextAnchor.MiddleRight, true);

            // 接地排（左下）与箱体接地螺钉
            b.Txt("PE标题", "PE 接地排", 143f, 564f, 172f, 20f, 14, Hex("#4E7A0B"), TextAnchor.MiddleCenter, true);
            b.Bar(143f, 587f, 172f, WirePE);
            b.Txt("箱体接地", "箱体接地", PbBodyX - 60f, 566f, 120f, 18f, 12, Hex("#5A6673"), TextAnchor.MiddleCenter, true);
            GroundSymbol(b, PbBodyX + 64f, PbPeY);

            // 底部线槽（进线 PE、箱体接地线沿它回到接地排）
            b.Box("线槽", 30f, 626f, 800f, 40f, Hex("#C9D2DC"), 6f);
            for (float x = 46f; x < 824f; x += 24f) b.Line("槽孔", x, 632f, x, 660f, 4f, Hex("#AAB5C1"));

            // 端子旁的回路标记：放在导线不会经过的一侧
            PbTag(b, PbPole(0, 0.25f) - 21f, PbYT - 18f, "L", WireL3);
            PbTag(b, PbPole(0, 0.75f) + 21f, PbYT - 18f, "N", WireN);
            PbTag(b, PbPole(0, 0.25f) - 21f, PbYB + 18f, "L", WireL3);
            PbTag(b, PbPole(0, 0.75f) + 21f, PbYB + 18f, "N", WireN);
            PbTag(b, PbPole(1, 0.28f) - 21f, PbYT - 18f, "L", WireL3);
            PbTag(b, PbPole(1, 0.72f) + 21f, PbYT - 18f, "N", WireN);
            PbTag(b, PbPole(1, 0.70f) + 21f, PbYB + 18f, "PE", WirePE);
            PbTag(b, PbPole(2, 0.25f) - 21f, PbYT - 18f, "L", WireL3);
            PbTag(b, PbPole(2, 0.75f) + 21f, PbYT - 18f, "N", WireN);
            PbTag(b, PbPole(3, 0.25f) - 21f, PbYT - 18f, "L", WireL3);
            PbTag(b, PbPole(3, 0.75f) + 21f, PbYT - 18f, "N", WireN);

            // 贴好的标识（接线校验通过后）
            if (stickerPe) b.Pic("接地标识", "K3301/sticker_pe", 92f, PbPeY - 22f, 44f, 44f);
            if (stickerN) b.Pic("零排标识", "K3301/sticker_n", PbTbX - 20f, 470f, 40f, 40f);
        }

        /// <summary>端子旁的小圆标（L / N / PE），颜色与对应的导线一致。</summary>
        static void PbTag(Painter b, float cx, float cy, string text, Color col)
        {
            var c = b.Circle("标记" + text, cx, cy, 20f, col);
            b.L.Label(c.rectTransform, "字", text, 0f, 0f, b.S(20f), b.S(20f), b.F(11), Color.white, TextAnchor.MiddleCenter, true);
        }

        void PaintLamp(Painter b)
        {
            b.Title("照明负荷", "一火一零一地");
            var glow = b.Img("灯光", spGlow, new Color(1f, 0.9f, 0.5f, 0f), 5f, 30f, 190f, 220f);
            glow.name = "灯光";
            var bulb = b.Pic("灯泡", "K3301/bulb", 45f, 44f, 110f, 196f);
            bulb.name = "灯泡";
            SideKnockout(b, false, 200f);
            b.Strip(20f, 257f, 160f);
            b.Term("M_L_L");
            b.Term("M_L_N");
            b.Term("M_L_PE");
        }

        void PaintMotor(Painter b)
        {
            b.Title("三相电动机", "三火一地");
            var motor = b.Pic("电机", "K3301/motor", 10f, 36f, 150f, 134f);
            motor.name = "电机";
            Device(b, "M_SW");
            b.Txt("器件名", "设备开关", 120f, 256f, 80f, 16f, 11, Hex("#5A6673"), TextAnchor.MiddleCenter);
            SideKnockout(b, false, 215f);
            b.Strip(15f, 267f, 170f);
            b.Term("M_U");
            b.Term("M_V");
            b.Term("M_W");
            b.Term("M_PE");
        }

        static Color PhaseColor(int i)
        {
            return i == 0 ? WireL1 : i == 1 ? WireL2 : WireL3;
        }

        /// <summary>箱体左右两侧的出线口（竖长的椭圆，压在黄色箱边上）。</summary>
        void SideKnockout(Painter b, bool right, float cy)
        {
            float cx = right ? BoxContentW(b.box) : 0f;
            b.Img("出线口沿", SpriteFactory.Ellipse(32, 72, Hex("#8A6412")), Color.white, cx - 16f, cy - 36f, 32f, 72f);
            b.Img("出线口", SpriteFactory.Ellipse(26, 62, Hex("#15181C")), Color.white, cx - 13f, cy - 31f, 26f, 62f);
        }

        void Knockout(Painter b, float cx, float cy)
        {
            b.Img("出线口沿", SpriteFactory.Ellipse(64, 24, Hex("#8A6412")), Color.white, cx - 40f, cy - 13f, 80f, 26f);
            b.Img("出线口", SpriteFactory.Ellipse(64, 24, Hex("#15181C")), Color.white, cx - 36f, cy - 11f, 72f, 22f);
        }

        void GroundSymbol(Painter b, float cx, float cy)
        {
            b.Line("接地1", cx - 22f, cy, cx + 22f, cy, 4f, Hex("#1B1E22"));
            b.Line("接地2", cx - 14f, cy + 8f, cx + 14f, cy + 8f, 4f, Hex("#1B1E22"));
            b.Line("接地3", cx - 6f, cy + 16f, cx + 6f, cy + 16f, 4f, Hex("#1B1E22"));
        }

        void DoorPeWire(Painter b, bool fixedUp)
        {
            b.Line("门接地线", 277f, 262f, 277f, 236f, 4.5f, WirePE);
            b.Line("门接地线", 277f, 236f, 262f, 222f, 4.5f, Hex("#5E8A12"));
            b.Line("门接地线", 262f, 222f, 236f, 210f, 4.5f, WirePE);
        }

        /// <summary>画一个可切换的器件（断路器 / 漏保），并叠加可动手柄。</summary>
        void Device(Painter b, string id)
        {
            Switch s = FindSwitch(id);
            if (s == null) return;
            var rt = b.At("器件_" + id, s.dx, s.dy, s.w, s.h);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = Load(s.sprite);
            img.preserveAspect = true;
            img.raycastTarget = false;
            s.rt = rt;
            s.img = img;

            // 元器件没卡牢：在导轨上翘着（检查阶段点一下就位）
            if (id == "Z_RCD" && !breakerSeated)
            {
                rt.localEulerAngles = new Vector3(0f, 0f, 7f);
                rt.anchoredPosition += new Vector2(6f * b.k, 10f * b.k);
            }

            // 手柄
            float lw, lh, lx, ly;
            LeverGeom(s, s.on, out lw, out lh, out lx, out ly);
            var lever = AtC(rt, "手柄", lx * b.k, ly * b.k, lw * b.k, lh * b.k);
            var li = ImageOf(lever, spBtn, LeverColor(s));
            li.type = Image.Type.Sliced;
            // 手柄上的防滑纹
            Line(lever, "纹", lw * b.k * 0.2f, lh * b.k * 0.5f, lw * b.k * 0.8f, lh * b.k * 0.5f, 2f * b.k, new Color(1f, 1f, 1f, 0.25f));
            s.lever = lever;
            s.leverImg = li;

            // 漏保上的试验按钮
            if (s.kind == 2)
            {
                var tb = RoundBox(rt, "试验钮", s.w * 0.40f * b.k, s.h * 0.255f * b.k, s.w * 0.30f * b.k, s.h * 0.09f * b.k, Hex("#F08A2A"), 6f * b.k);
                var tt = Label(tb.transform, "T", "T", 0f, 0f, s.w * 0.30f * b.k, s.h * 0.09f * b.k, Mathf.Max(9, Mathf.RoundToInt(s.h * 0.075f * b.k)), Hex("#B4400A"), TextAnchor.MiddleCenter, true);
                tb.name = "试验钮_" + id;
                if (testsClickable)
                {
                    var hit = AtC(rt, "试验区", s.w * 0.55f * b.k, s.h * 0.30f * b.k, s.w * 0.42f * b.k, s.h * 0.2f * b.k);
                    var hi = ImageOf(hit, spRect, new Color(1f, 1f, 1f, 0.001f));
                    Draggable(hi, null, null, p => { if (testClick != null) testClick(s); });
                }
            }

            if (switchesClickable)
            {
                var hitRt = AtC(rt, "点击区", s.w * 0.5f * b.k, s.h * 0.5f * b.k, s.w * b.k + 16f * b.k, s.h * b.k + 16f * b.k);
                var hi = ImageOf(hitRt, spRect, new Color(1f, 1f, 1f, 0.001f));
                Draggable(hi, null, null, p => { if (switchClick != null) switchClick(s); });
            }
        }

        void LeverGeom(Switch s, bool on, out float w, out float h, out float cx, out float cy)
        {
            switch (s.kind)
            {
                case 0: w = s.w * 0.60f; h = s.h * 0.085f; cx = s.w * 0.685f; cy = s.h * (on ? 0.425f : 0.475f); break;
                case 1: w = s.w * 0.90f; h = s.h * 0.10f; cx = s.w * 0.5f; cy = s.h * (on ? 0.455f : 0.525f); break;
                default: w = s.w * 0.24f; h = s.h * 0.145f; cx = s.w * 0.225f; cy = s.h * (on ? 0.62f : 0.75f); break;
            }
        }

        Color LeverColor(Switch s)
        {
            if (s.kind == 2) return s.tripped ? Hex("#E0662E") : Hex("#2F6FE4");
            return s.kind == 1 ? Hex("#1E2226") : Hex("#4B5158");
        }

        /// <summary>刷新器件手柄位置（合闸 / 分闸 / 跳闸）。</summary>
        void RefreshSwitch(Switch s, bool animate)
        {
            if (s == null || s.lever == null) return;
            float w, h, cx, cy;
            LeverGeom(s, s.on, out w, out h, out cx, out cy);
            float k = boardK;
            Vector2 target = new Vector2(cx * k, -cy * k);
            if (s.leverImg != null) s.leverImg.color = LeverColor(s);
            if (!animate)
            {
                s.lever.anchoredPosition = target;
                return;
            }
            Vector2 from = s.lever.anchoredPosition;
            Tween(0.09f, v => { if (s.lever != null) s.lever.anchoredPosition = Vector2.Lerp(from, target, v); });
        }

        /// <summary>箱体里指定名字的图片（如灯光 / 电机 / 禁止合闸牌）。</summary>
        Image FindInBox(BoxKind box, string name)
        {
            BoxView bv = FindBox(box);
            if (bv == null) return null;
            var tr = FindDeep(bv.rt, name);
            return tr == null ? null : tr.GetComponent<Image>();
        }

        static Transform FindDeep(Transform root, string name)
        {
            for (int i = 0; i < root.childCount; i++)
            {
                var c = root.GetChild(i);
                if (c.name == name) return c;
                var r = FindDeep(c, name);
                if (r != null) return r;
            }
            return null;
        }

        // ------------------------------------------------------------ 端子控件

        void BuildTermWidget(Term t)
        {
            float k = boardK, hs = (t.small ? 27f : 60f) * k;   // 点击区：小端子的不能超过排上的螺钉间距，否则会盖住相邻螺钉
            var rt = AtC(termLayer, "端子_" + t.id, t.pageX, t.pageY, hs, hs);
            t.rt = rt;
            t.serial = boardSerial;
            var hit = rt.gameObject.AddComponent<Image>();
            hit.sprite = spCircle;
            hit.color = new Color(1f, 1f, 1f, 0.001f);
            hit.raycastTarget = true;

            float c = hs * 0.5f;                       // 控件中心
            float hole = (t.small ? 22f : 34f) * k, halo = (t.small ? 30f : 50f) * k, ring = (t.small ? 26f : 40f) * k;
            float scr = (t.small ? 18f : 24f) * k, ss = scr * 0.5f;
            CircleBox(rt, "孔", c, c, hole, Hex("#1E242B"));
            t.haloRt = AtC(rt, "橙圈", c, c, halo, halo);
            ImageOf(t.haloRt, spRing, Orange);
            t.wireRing = RingBox(rt, "线色环", c, c, ring, Color.white);

            t.screwRt = AtC(rt, "螺钉", c, c, scr, scr);
            t.head = CircleBox(t.screwRt, "头", ss, ss, scr, ScrewSteel);
            Line(t.screwRt, "槽1", 0f, ss, scr, ss, 2.4f * k, Hex("#4A525B"));
            Line(t.screwRt, "槽2", ss, 0f, ss, scr, 2.4f * k, Hex("#4A525B"));

            if (!string.IsNullOrEmpty(t.tag))
            {
                var tl = Label(termLayer, "标_" + t.id, t.tag, t.pageX - 24f * k, t.pageY + 30f * k, 48f * k, 22f * k,
                    Mathf.Max(11, Mathf.RoundToInt(15f * k)), Ink, TextAnchor.MiddleCenter, true);
                var ol = tl.gameObject.AddComponent<Outline>();
                ol.effectColor = new Color(0f, 0f, 0f, 0.85f);
                ol.effectDistance = new Vector2(1f, -1f);
            }

            Draggable(hit,
                onEnd: p => { if (termRelease != null) termRelease(t, p); },
                onDrag: p => { if (termDrag != null) termDrag(t, p); },
                onClick: p => { if (termClick != null) termClick(t); },
                onBegin: p => { if (termPress != null) termPress(t); });
            RefreshTermVisual(t);
        }

        void RefreshTermVisual(Term t)
        {
            if (t.rt == null || t.serial != boardSerial) return;
            if (t.haloRt != null) t.haloRt.gameObject.SetActive(t.loose);
            if (t.screwRt != null)
            {
                t.screwRt.localEulerAngles = new Vector3(0f, 0f, t.loose ? 45f : 0f);
                float s = t.loose ? 1.18f : 1f;
                t.screwRt.localScale = new Vector3(s, s, 1f);
            }
            if (t.head != null) t.head.color = t.loose ? ScrewLoose : ScrewSteel;
            if (t.wireRing != null)
            {
                bool has = WireOn(t) != null;
                t.wireRing.gameObject.SetActive(has);
                t.wireRing.color = has ? t.wireColor : Color.white;
            }
        }

        /// <summary>螺钉拧动的小动画（转 90°）。</summary>
        void AnimateScrew(Term t, float fromAngle, float toAngle)
        {
            if (t.screwRt == null) return;
            RectTransform srt = t.screwRt;
            Tween(0.14f, v => { if (srt != null) srt.localEulerAngles = new Vector3(0f, 0f, Mathf.Lerp(fromAngle, toAngle, v)); },
                () => RefreshTermVisual(t));
        }

        Wire WireOn(Term t)
        {
            for (int i = 0; i < wires.Count; i++) if (wires[i].a == t || wires[i].b == t) return wires[i];
            return null;
        }

        // ------------------------------------------------------------ 导线 / 电缆

        /// <summary>清空导线层并重画当前板上存在的所有导线。</summary>
        void RedrawWires()
        {
            Clear(wireLayer);
            foreach (var w in wires) DrawWire(w);
        }

        bool OnBoard(Term t)
        {
            return t.serial == boardSerial && t.serial >= 0;
        }

        // ------------------------------------------------------------ 走线（单相配电箱内）
        // 全部走箱内线槽的正交折线，线径只取决于规则（端子编号），不随接线先后变化：
        //  · L 母线  总开关下出线 L → 器件下方的扇形支线 → 总开关与电源保护之间的竖向线槽 → 顶部线槽内层 5 股 → 下到各开关上进线 L
        //  · N       三个开关的上进线 N 向上穿出顶部线槽外层 3 股 → 零线排左侧竖向线槽 → 零线排；总开关下出线 N 沿器件下方横穿过去
        //  · PE      进线 PE 沿箱内左壁下行、箱体接地螺钉沿底部线槽回去，都从下方进入接地排；电源保护下 PE 直接下到接地排
        // 顶部线槽里 N 的竖向出线必然穿过 L 母线的横线（每个器件上进线 L、N 左右交错），这是这只箱子接线本身决定的。

        /// <summary>把折线的每个拐角换成圆弧。</summary>
        static List<Vector2> RoundPath(Vector2[] pts, float r)
        {
            var path = new List<Vector2>();
            path.Add(pts[0]);
            for (int i = 1; i < pts.Length - 1; i++)
            {
                Vector2 a = pts[i - 1], c = pts[i], d = pts[i + 1];
                float la = Vector2.Distance(a, c), ld = Vector2.Distance(c, d);
                if (la < 0.5f || ld < 0.5f) continue;
                float rr = Mathf.Min(r, la * 0.45f, ld * 0.45f);
                Vector2 p1 = c + (a - c).normalized * rr, p2 = c + (d - c).normalized * rr;
                path.Add(p1);
                for (int s = 1; s < 5; s++)
                {
                    float t = s / 5f, u = 1f - t;
                    path.Add(u * u * p1 + 2f * u * t * c + t * t * p2);
                }
                path.Add(p2);
            }
            path.Add(pts[pts.Length - 1]);
            return path;
        }

        /// <summary>一根导线的折线采样点（页面坐标）：先按规则在箱体内容坐标里排出折线，再换算到页面。</summary>
        List<Vector2> WirePath(Wire w)
        {
            BoxView pb = FindBox(BoxKind.PB);
            Rule r = w.ri >= 0 && w.ri < rules.Count ? rules[w.ri] : null;
            if (pb == null || r == null)
                return new List<Vector2> { new Vector2(w.a.pageX, w.a.pageY), new Vector2(w.b.pageX, w.b.pageY) };

            // A 是规则的出线端、B 是进线端（与玩家先点哪一头无关）
            Term A, B;
            if (MatchEnd(r, w.a, true) && MatchEnd(r, w.b, false)) { A = w.a; B = w.b; }
            else { A = w.b; B = w.a; }
            float ax = A.dx, ay = A.dy, bx = B.dx, by = B.dy;
            var p0 = new Vector2(ax, ay);
            Vector2[] pts;
            if (r.a == "IN_L")
                pts = new[] { p0, new Vector2(bx, by) };
            else if (r.a == "IN_N")
                pts = new[] { p0, new Vector2(bx - 24f, ay), new Vector2(bx - 24f, by), new Vector2(bx, by) };
            else if (r.a == "S0B1")
            {
                int j = 4 - (B.id[1] - '1');          // S1T1 走最内层，越靠右的开关层数越靠外
                pts = new[] { p0, new Vector2(ax, PbFanY[j]), new Vector2(PbGapX[j], PbFanY[j]), new Vector2(PbGapX[j], PbLaneL[j]), new Vector2(bx, PbLaneL[j]), new Vector2(bx, by) };
            }
            else if (r.a == "S0B2" || r.a == "S1T2" || r.a == "S2T2" || r.a == "S3T2")
            {
                int c = r.a == "S0B2" ? 0 : r.a == "S3T2" ? 1 : r.a == "S2T2" ? 2 : 3;
                float laneY = c == 0 ? PbYN : PbLaneN[3 - c], corrX = PbCorrX[c];
                pts = new[] { p0, new Vector2(ax, laneY), new Vector2(corrX, laneY), new Vector2(corrX, by), new Vector2(bx, by) };
            }
            else if (r.a == "IN_PE")
                pts = new[] { p0, new Vector2(PbXIn, ay), new Vector2(PbXIn, PbYIn), new Vector2(bx, PbYIn), new Vector2(bx, by) };
            else if (r.a == "S1B1")
                pts = new[] { p0, new Vector2(ax, PbYPe), new Vector2(bx, PbYPe), new Vector2(bx, by) };
            else
                pts = new[] { p0, new Vector2(ax, PbYBody), new Vector2(bx, PbYBody), new Vector2(bx, by) };   // 箱体接地螺钉 → 接地排

            var path = RoundPath(pts, 9f);
            for (int i = 0; i < path.Count; i++) path[i] = pb.Point(path[i].x, path[i].y);
            return path;
        }

        void DrawWire(Wire w)
        {
            if (!OnBoard(w.a) || !OnBoard(w.b)) return;
            List<Vector2> path = WirePath(w);
            float thick = (w.pe ? 11f : 10f) * boardK;
            for (int i = 0; i < path.Count - 1; i++)
            {
                Color c = w.pe ? (i % 2 == 0 ? WirePE : Hex("#5E8A12")) : w.color;
                Vector2 pa = path[i], pb = path[i + 1];
                Line(wireLayer, "线段", pa.x, pa.y, pb.x, pb.y, thick, c);
            }
        }

        /// <summary>
        /// 各回路电缆在两只箱体上的出线口：内容坐标 x、y 和方向（0 箱底朝下 / 1 右侧朝右 / 2 左侧朝左）。
        /// 从分箱底部出来的两条电缆（去照明箱、去动力箱）错开端口、在线槽里一里一外，互不交叉。
        /// </summary>
        static readonly float[,] Port =
        {
            { 220f, 660f, 0f, 200f, 640f, 0f },     // 0 总箱 → 分箱：都从箱底出线
            { 320f, 640f, 0f, 0f, 200f, 2f },       // 1 分箱 → 照明开关箱：分箱底出，照明箱左侧进
            { 260f, 640f, 0f, 130f, 330f, 0f },     // 2 分箱 → 动力开关箱：都从箱底出线
            { 400f, 150f, 1f, 0f, 200f, 2f },       // 3 照明开关箱 → 照明灯：右出左进
            { 400f, 150f, 1f, 0f, 215f, 2f },       // 4 动力开关箱 → 电动机：右出左进
        };
        static readonly int[] PortLane = { 0, 1, 2, 0, 0 };     // 底部线槽里的层次（0 最贴箱底）

        static readonly BoxKind[] RunFrom = { BoxKind.Z, BoxKind.F, BoxKind.F, BoxKind.L, BoxKind.D };
        static readonly BoxKind[] RunTo = { BoxKind.F, BoxKind.L, BoxKind.D, BoxKind.Lamp, BoxKind.Motor };
        static readonly string[] RunCableNames = { "五芯 5×6", "三芯 3×4", "四芯 4×4", "三芯 3×4", "四芯 4×4" };

        readonly List<Image>[] cableSegs = new List<Image>[5];
        readonly List<Image> cableDots = new List<Image>();
        readonly float[] cableProgress = new float[5];
        readonly RectTransform[] cableLabelRts = new RectTransform[5];
        readonly List<Vector2>[] cablePaths = new List<Vector2>[5];

        /// <summary>回路电缆的折线（页面坐标）：沿箱外线槽走，不压箱内器件。</summary>
        List<Vector2> CablePath(int run)
        {
            BoxView a = FindBox(RunFrom[run]), b = FindBox(RunTo[run]);
            if (a == null || b == null) return null;
            Vector2 p0 = a.Point(Port[run, 0], Port[run, 1]), p3 = b.Point(Port[run, 3], Port[run, 4]);
            int d0 = (int)Port[run, 2], d1 = (int)Port[run, 5];
            float k = boardK, clear = 22f * k;
            Vector2[] pts;
            if (d0 == 0 && d1 == 0)
            {
                // 两只箱都从箱底出线：贴着最靠下的那只箱底走一条水平线槽
                float yC = Mathf.Max(a.y + a.h, b.y + b.h) + clear + PortLane[run] * 19f * k;
                pts = new[] { p0, new Vector2(p0.x, yC), new Vector2(p3.x, yC), p3 };
            }
            else if (d0 == 0 && d1 == 2)
            {
                // 箱底出线、进另一只箱的左侧：底部线槽 → 两箱之间的间隙北上
                float yC = a.y + a.h + clear + PortLane[run] * 19f * k;
                float xGap = (a.x + a.w + b.x) * 0.5f;
                pts = new[] { p0, new Vector2(p0.x, yC), new Vector2(xGap, yC), new Vector2(xGap, p3.y), p3 };
            }
            else
            {
                // 右出左进：穿过两箱间隙
                float xMid = (a.x + a.w + b.x) * 0.5f;
                pts = new[] { p0, new Vector2(xMid, p0.y), new Vector2(xMid, p3.y), p3 };
            }
            return RoundPath(pts, 26f * k);
        }

        static void PlaceSeg(Image img, Vector2 pa, Vector2 pb, float thick)
        {
            float dx = pb.x - pa.x, dy = pb.y - pa.y;
            float len = Mathf.Max(1f, Mathf.Sqrt(dx * dx + dy * dy));
            var rt = img.rectTransform;
            rt.sizeDelta = new Vector2(len, thick);
            rt.anchoredPosition = new Vector2((pa.x + pb.x) * 0.5f, -(pa.y + pb.y) * 0.5f);
            rt.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(-dy, dx) * Mathf.Rad2Deg);
        }

        /// <summary>折线上按弧长比例取点。</summary>
        static Vector2 PointAlong(List<Vector2> path, float t)
        {
            float total = 0f;
            for (int i = 0; i < path.Count - 1; i++) total += Vector2.Distance(path[i], path[i + 1]);
            float want = Mathf.Clamp01(t) * total;
            for (int i = 0; i < path.Count - 1; i++)
            {
                float seg = Vector2.Distance(path[i], path[i + 1]);
                if (want <= seg || i == path.Count - 2) return Vector2.Lerp(path[i], path[i + 1], seg > 0f ? want / seg : 0f);
                want -= seg;
            }
            return path[path.Count - 1];
        }

        /// <summary>画一条已敷设回路的电缆外皮（progress 0..1 用于敷设动画）。</summary>
        void DrawCable(int run, float progress)
        {
            if (FindBox(RunFrom[run]) == null || FindBox(RunTo[run]) == null) return;
            cableProgress[run] = progress;
            if (cableSegs[run] == null) cableSegs[run] = new List<Image>();
            var segs = cableSegs[run];
            List<Vector2> path = CablePath(run);
            cablePaths[run] = path;
            int need = path.Count - 1;
            while (segs.Count < need) segs.Add(Line(wireLayer, "电缆", 0f, 0f, 1f, 0f, 17f * boardK, Jacket));
            int shown = Mathf.RoundToInt(need * Mathf.Clamp01(progress));
            float thick = 17f * boardK, band = 22f * boardK, dist = 0f;
            for (int i = 0; i < segs.Count; i++)
            {
                var img = segs[i];
                bool vis = i < shown;
                img.gameObject.SetActive(vis);
                if (!vis) continue;
                PlaceSeg(img, path[i], path[i + 1], thick);
                img.color = ((int)(dist / band)) % 2 == 0 ? Jacket : JacketHi;
                dist += Vector2.Distance(path[i], path[i + 1]);
            }

            // 电缆牌：贴在最长的一段中间
            var labelRt = cableLabelRts[run];
            if (labelRt == null)
            {
                labelRt = AtC(wireLayer, "电缆牌" + run, 0f, 0f, 110f * boardK, 26f * boardK);
                var bg = ImageOf(labelRt, spBtn, Hex("#0F1721"));
                bg.type = Image.Type.Sliced;
                Label(labelRt, "文字", RunCableNames[run], 0f, 0f, 110f * boardK, 26f * boardK, Mathf.Max(11, Mathf.RoundToInt(13f * boardK)), Warn, TextAnchor.MiddleCenter, true);
                cableLabelRts[run] = labelRt;
            }
            labelRt.gameObject.SetActive(progress >= 1f);
            if (progress >= 1f)
            {
                int best = 0;
                float bestLen = 0f;
                for (int i = 0; i < need; i++)
                {
                    float l = Vector2.Distance(path[i], path[i + 1]);
                    if (l > bestLen) { bestLen = l; best = i; }
                }
                Vector2 mid = (path[best] + path[best + 1]) * 0.5f;
                labelRt.anchoredPosition = new Vector2(mid.x, -mid.y);
            }
        }

        void ClearCables()
        {
            for (int r = 0; r < 5; r++)
            {
                cableProgress[r] = 0f;
                cableSegs[r] = null;
                cablePaths[r] = null;
            }
            for (int r = 0; r < cableLabelRts.Length; r++) cableLabelRts[r] = null;
            cableDots.Clear();
        }

        /// <summary>让带电的回路电缆上出现流动的电流点（断电就撤掉）。</summary>
        void SetCableEnergized(int run, bool on)
        {
            string prefix = "电流_" + run + "_";
            for (int i = cableDots.Count - 1; i >= 0; i--)
            {
                var old = cableDots[i];
                if (old == null || !old.name.StartsWith(prefix)) continue;
                old.gameObject.SetActive(false);
                Destroy(old.gameObject);
                cableDots.RemoveAt(i);
            }
            if (!on || cablePaths[run] == null) return;
            for (int j = 0; j < 3; j++)
            {
                var dot = AtC(wireLayer, "电流", 0f, 0f, 26f * boardK, 26f * boardK);
                var img = ImageOf(dot, spGlow, new Color(1f, 0.86f, 0.4f, 1f));
                img.name = "电流_" + run + "_" + j;
                cableDots.Add(img);
            }
        }

        void ClearCableDots()
        {
            for (int i = 0; i < cableDots.Count; i++)
                if (cableDots[i] != null) { cableDots[i].gameObject.SetActive(false); Destroy(cableDots[i].gameObject); }
            cableDots.Clear();
        }

        /// <summary>电流点沿各自电缆流动。</summary>
        void TickCableDots()
        {
            float t = Time.unscaledTime;
            for (int i = 0; i < cableDots.Count; i++)
            {
                var img = cableDots[i];
                if (img == null) continue;
                var parts = img.name.Split('_');
                int run = int.Parse(parts[1]), j = int.Parse(parts[2]);
                List<Vector2> path = cablePaths[run];
                if (path == null) continue;
                Vector2 pos = PointAlong(path, (t * 0.3f + j / 3f) % 1f);
                img.rectTransform.anchoredPosition = new Vector2(pos.x, -pos.y);
            }
        }
    }
}
