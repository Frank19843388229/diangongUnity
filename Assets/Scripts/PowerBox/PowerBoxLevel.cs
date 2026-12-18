using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace PowerBox
{
    /// <summary>
    /// 配电箱断路器安装（拖动摆放）关卡。
    /// 以 Resources/PowerBox/ref_schematic 配电系统图作为参考图：
    /// 玩家把下方托盘里的 6 个器件按参考图从左到右的顺序（2P断路器 → 浪涌保护器 → 漏电保护器 ×2 → 1P断路器 ×2）
    /// 拖到配电箱导轨上；只有宽度匹配的槽位才能放下，放错自动弹回；全部放对判定完成。
    /// 所有箱体 / 导轨 / 托盘 / 槽位虚框都在运行时用 SDF 程序化绘制，不依赖额外美术资源。
    /// </summary>
    [DisallowMultipleComponent]
    public partial class PowerBoxLevel : MonoBehaviour
    {
        // ---------------- 设计尺寸（世界单位，16:9 视野 17.78 × 10） ----------------
        const float H = 2.62f;            // 所有断路器统一高度
        const float M = 0.70f;            // 1 模数宽度
        // 柜体（面板、导轨、接线端子排、接地排）整体放大倍数；托盘和万用表保持原尺寸
        const float PANEL_SCALE = 1.55f;
        const float GAP = 0.035f * PANEL_SCALE; // 相邻器件间隙
        const float W_1P = 1.0f * M;      // 1P 断路器（1 模数）
        const float W_2P = 1.86f * M;     // 2P 断路器
        const float W_SPD = 1.86f * M;    // 浪涌保护器（2P）
        const float W_RCBO = 2.86f * M;   // 漏电保护器（约 3 模数）

        const float PANEL_BOTTOM = 0.43f - 2.16f;   // 柜体底边保持原位，不压到托盘
        const float PANEL_HW = 4.64f * PANEL_SCALE;
        const float PANEL_HH = 2.16f * PANEL_SCALE;
        const float PANEL_CY = PANEL_BOTTOM + PANEL_HH;
        const float RAIL_Y = PANEL_CY + (0.80f - 0.43f) * PANEL_SCALE;
        const float DUCT_CY = PANEL_CY + (-1.48f - 0.43f) * PANEL_SCALE;

        const float TRAY_HW = 8.36f;
        const float TRAY_HH = 1.39f;
        const float TRAY_CY = -3.41f;
        const float TRAY_GAP = 0.62f;
        const float SCREW_X = -7.02f;
        const float SCREW_ROT = -10f;
        const float SCREW_H = 0.92f;
        const float DMM_X = 7.55f;        // 数字万用表工作台（表身）中心
        const float DMM_Y = -3.26f;
        const float DMM_H = 2.95f;        // 表身高度（比断路器高一档，旋钮和表笔才够大）

        // 面板右下靠右侧壁的六位接线端子排（与实拍配电箱一致，竖装）
        const float TERM_W = 0.34f * PANEL_SCALE;
        const float TERM_H = 0.74f * PANEL_SCALE;
        const float TERM_CX = 4.30f * PANEL_SCALE;
        const float TERM_CY = PANEL_CY + (-0.90f - 0.43f) * PANEL_SCALE;

        // 面板左下的接地排（地排，PE）
        const float GND_W = 1.60f * PANEL_SCALE;
        const float GND_H = 0.26f * PANEL_SCALE;
        const float GND_CX = -2.52f * PANEL_SCALE;
        const float GND_CY = PANEL_CY + (-0.84f - 0.43f) * PANEL_SCALE;

        // 面板底部的箱体接地螺钉：地排要单独接一根黄绿线到箱体（视频里“安装接地排与箱体的接线”）
        const float BODY_CX = 1.98f * PANEL_SCALE;

        // 各种器件接线口相对宽度的位置（上/下），1P 居中、浪涌上 L/N 下 PE、2P/漏保上下各两极
        static readonly float[] PortOne = { 0f };
        static readonly float[] PortTwo = { -0.25f, 0.25f };
        static readonly float[] PortSpdTop = { -0.22f, 0.22f };
        static readonly float[] PortSpdBot = { 0.20f };

        const float MIN_K = 0.72f;

        // 器件种类：0 = 2P断路器，1 = 浪涌保护器，2 = 漏电保护器，3 = 1P断路器，-1 = 螺丝刀
        // （数字万用表不是器件，见 PowerBoxMultimeterRig）
        // 槽位从左到右：宽、宽度类别（0=2P宽，1=漏电保护器宽，2=1P宽）、目标器件种类
        static readonly float[] SlotW = { W_2P * PANEL_SCALE, W_SPD * PANEL_SCALE, W_RCBO * PANEL_SCALE, W_RCBO * PANEL_SCALE, W_1P * PANEL_SCALE, W_1P * PANEL_SCALE };
        static readonly int[] SlotClass = { 0, 0, 1, 1, 2, 2 };
        static readonly int[] SlotTargetKind = { 0, 1, 2, 2, 3, 3 };
        // 托盘里的初始摆放顺序（故意打乱，避免直接按顺序推过去）
        static readonly int[] TrayOrderKind = { 3, 2, 0, 3, 1, 2 };

        static readonly Color ToastInfo = Hex("#1F2A37");
        static readonly Color ToastGood = Hex("#15803D");
        static readonly Color ToastWarn = Hex("#C2740A");
        static readonly Color AccentBlue = Hex("#2563EB");

        sealed class Part
        {
            public SpriteRenderer sr;
            public SpriteRenderer shadow;
            public int kind;
            public int wclass;
            public float width, height;
            public float baseSx, baseSy;
            public Vector2 home;
            public float homeRot;
            public Vector2 pos;
            public float rotZ;
            public float scaleMul = 1f;
            public int slot = -1;
            public int dragOriginSlot = -1;
            public Vector2 originPos;
            public float originRot;
            public bool tested;              // 是否已用数字万用表检测合格
            public int testsDone;            // 已完成的检测次数
            public int pair0;                // 第 1 组端子：断路器记录合/分闸状态位，浪涌记录次数
            public int pair1;                // 第 2 组端子：同上
            public bool breakerOn = true;    // 断路器合闸/分闸状态（浪涌无此状态）
            public TextMesh stateLabel;      // 器件上方的“合闸/分闸”小标签
            public SpriteRenderer badge;     // 检测合格角标
            public GameObject progressGo;    // 托盘里器件底部的检测进度牌
            public SpriteRenderer progressPill;
            public TextMesh progressLabel;
            // 补间动画
            public bool animating;
            public float animT, animDur, animDelay;
            public Vector2 animFrom, animTo;
            public float animRotFrom, animRotTo;
            public float animScaleFrom, animScaleTo;
        }

        // ---------------- 运行时状态 ----------------
        Camera cam;
        Transform worldRoot;
        readonly List<Part> parts = new List<Part>();
        readonly List<Part> progressOrder = new List<Part>();
        readonly Part[] slotParts = new Part[6];
        readonly float[] slotCx = new float[6];
        SpriteRenderer[] ghosts;
        float k = 1f;
        int lastScreenW, lastScreenH;

        Part dragging;
        Vector2 pickDesign;
        bool dragMoved;
        bool pickInTray;
        Vector2 dragOffset;
        bool success;

        // 接线阶段聚焦柜体：隐藏托盘 / 螺丝刀 / 万用表，把柜体放大到整页
        SpriteRenderer traySr, trayShadowSr;
        GameObject trayLabelGo;
        Part screwdriverPart;
        bool panelFocus;

        // UI
        Font uiFont;
        Sprite uiCardSprite, uiPillSprite;
        Text progressText, toastText;
        Text deviceListText;
        // 任务提示：手机端左上角常驻任务卡 + 左侧说明卡的步骤高亮
        RectTransform taskCardRect;
        Text taskStepText;
        Text stepsText;
        long lastTaskSig = -1;
        int lastStepsHl = -1;
        Image toastImg;
        CanvasGroup toastGroup;
        RectTransform refCardRect, resetBtnRect, zoomRoot, toastRect, doneOverlay;
        Texture2D refTexture;
        bool zoomOpen;
        float toastTimer;
        float toastAlpha;

        // ---------------- 手机：四边抽屉 ----------------
        // 底部接线条尺寸（画布参考像素）：小窗口下字号也要看得清，条子加宽加高
        const float MOBILE_BAR_W = 1420f;
        const float MOBILE_BAR_H = 292f;
        bool mobileUi;
        Canvas uiCanvas;
        RectTransform leftCardRect;
        RectTransform topStatusRect;
        RectTransform mobileWiringRect;
        GameObject bottomTab;
        Text mobileProgressText;
        Image[] mobileWireBars;
        float leftOff, leftTarget, rightOff, rightTarget;
        float topOff, topTarget, bottomOff, bottomTarget;
        int edgeGesture;                   // 0=无 1=左 2=右 3=下 4=上
        Vector2 edgeStart;
        bool edgeMoved;
        Vector2 leftClosedPos, leftOpenPos, rightClosedPos, rightOpenPos;
        Vector2 topClosedPos, topOpenPos, bottomClosedPos, bottomOpenPos;
        readonly List<RaycastResult> uiHits = new List<RaycastResult>();

        // 万用表检测状态
        PowerBoxMultimeterRig dmm;
        int dmmContact;                  // 0 = 表笔没接触，1 = 两笔短接自检，2 = 两笔搭在同一器件上
        Part dmmTarget;                  // 两笔同时搭着的器件
        Part dmmLooseTarget;             // 只有一支笔搭着的器件（提示用）
        int dmmPortA = -1, dmmPortB = -1; // 当前两笔搭在该器件上的接线口编号（换端子要重新判定）
        bool dmmGearWarned;
        bool dmmExpectBeep;
        AudioSource beepSource;
        AudioClip beepClip;

        // ---------------- 接线（三色导线） ----------------
        static readonly Color[] WireColors = { Hex("#E0362F"), Hex("#2F6FE4"), Hex("#9BBF2E") };
        static readonly string[] WireColorNames = { "红色 · 相线 L", "蓝色 · 零线 N", "黄绿 · 地线 PE" };

        sealed class Terminal
        {
            public string id;            // 端子编号，后续接线答案按 id 判定
            public Vector2 local;        // worldRoot 下的设计坐标
            public SpriteRenderer ring;  // 接线模式下显示的端子圈
            public TextMesh label;       // 进线端子的“L 火线 / N 零线 / PE 地线”标签
            public float baseScale = 1.6f;
            public bool looped;          // 接地排端子是否已用尖嘴钳把导线末端绕成圈
            public SpriteRenderer loopRing; // 绕圈后的黄绿小环
            public bool loose;           // 螺钉是否已用螺丝刀拧松（拧松后才能接线）
            public SpriteRenderer screw; // 端子上的十字槽螺钉，拧松时会转
            public float screwAngle;     // 螺钉当前转角
            public SpriteRenderer looseHalo; // 拧松后的橙色提示圈，套在端子圈外面
        }

        sealed class Wire
        {
            public Terminal a, b;
            public int color;
            public LineRenderer line;
        }

        readonly List<Terminal> terminals = new List<Terminal>();
        readonly List<Wire> wires = new List<Wire>();
        readonly List<Vector2> tmpPorts = new List<Vector2>();
        /// <summary>关卡阶段：放置器件 → 接线 → 接线校验通过。</summary>
        enum Stage { Placing, Wiring, Checked }
        Stage stage = Stage.Placing;
        bool wiringReady => stage != Stage.Placing;   // 安装完成后进入接线阶段
        bool wiringDone => stage == Stage.Checked;    // 接线校验通过
        int wireColor;                   // 当前选中的导线颜色
        Terminal wireStart;              // 正在拖拽的起点端子
        Terminal wireHover;              // 拖拽时指到的目标端子
        LineRenderer previewLine;
        Vector3 previewEnd;
        GameObject wiringPanel;          // 左侧接线面板
        Text wireCountText;
        Image[] wireSelBars;
        readonly List<Image> wireColorBtnBgs = new List<Image>(); // 手机接线条三个颜色按钮的底色（选中的高亮）
        Material wireMaterial;
        static Sprite anchorSprite;
        static Sprite loopRingSprite;

        // ---------------- 接线前准备（尖嘴钳把导线两端弯成圆环） ----------------
        bool bendPrepActive;             // 接线前弯线准备还没完成
        bool bendLeftDone, bendRightDone;
        float bendLeftPop, bendRightPop; // 刚弯好一端时的弹一下动画
        float bendDoneTimer;             // 两端都弯好后先展示一会儿，再收起
        Transform bendPrepRoot;
        SpriteRenderer bendBackdropSr, bendBodySr, bendLeftEndSr, bendRightEndSr;
        TextMesh bendCaption;
        static Sprite bendBackdropSprite, bendBodySprite, bendStraightEndSprite, bendRingEndSprite;
        const float BendWireY = -0.38f;  // 导线在卡片内的纵向位置（设计单位）
        const float BendEndSpriteX = 3.20f;
        static readonly Vector2 BendLeftAnchor = new Vector2(-3.32f, BendWireY);
        static readonly Vector2 BendRightAnchor = new Vector2(3.32f, BendWireY);
        const float PliersPrepScale = 1.25f;                        // 弯线时钳子略微放大，钳口和线头看得清
        static readonly Vector2 PliersJawLocal = new Vector2(-4.36f, -4.60f); // 闭合钳口尖中点（钳身局部坐标）

        // ---------------- 接地绕圈（尖嘴钳：戴手套握住钳柄，钳口夹住地线线头） ----------------
        const float PLIERS_SPRITE_SCALE = 1.8f / 20.48f; // 尖嘴钳贴图 2048px @100PPU，缩到约 1.8 设计单位高
        // 钳口夹住的线头（露铜端）相对转轴的偏移：取闭合时两片钳口尖部的中点，露铜线头正好插到端子上
        static readonly Vector2 PliersTipOffset = new Vector2(-0.4437f, -0.4683f);
        // 以下局部坐标以钳身子节点单位（贴图像素 / 100，与钳身 Sprite 的 PPU=100 对齐）
        static readonly Vector2 PliersHandPos = new Vector2(5.190f, 5.397f);     // 握柄处（钳柄中段）
        static readonly Vector2 PliersWireTipPos = new Vector2(-5.048f, -5.329f); // 线头露铜端
        const float PliersHandRot = 42.6f;       // 手掌朝向：手腕向右下方伸出（从箱外伸手握钳）
        const float PliersHandScale = 0.8f;
        const float PliersWireRot = 46.55f;      // 线头沿钳口轴线，铜芯朝钳口尖外探出（+x 指向钳柄一侧）
        static Sprite pliersSpriteA, pliersSpriteB, pliersHandSprite, pliersWireSprite;
        bool pliersMode;
        Transform pliersRoot;
        Transform pliersArmA, pliersArmB, pliersHand, pliersWire;
        Terminal pliersHover;
        float pliersSnap;
        readonly List<Image> pliersBtnBgs = new List<Image>();
        readonly List<Text> pliersBtnLabels = new List<Text>();

        // ---------------- 接线前准备 ①：剥线钳剥开导线两端绝缘皮套 ----------------
        bool stripMode;                  // 剥线钳使用中
        bool stripLeftDone, stripRightDone;
        float stripLeftPop, stripRightPop;   // 刚剥好一端时的弹一下
        float stripSleeveL, stripSleeveR;    // 皮套滑出消失动画 0→1
        float stripperSnap;
        Transform stripperRoot;
        SpriteRenderer bendLeftSleeveSr, bendRightSleeveSr;
        static Sprite stripperSprite, bendSleeveSprite;
        const float STRIPPER_SCALE = 2.0f / 12.27f; // 剥线钳贴图 1853×1227 @100PPU，缩到约 2.0 设计单位高
        static readonly Vector2 StripperJawPivot = new Vector2(0.143f, 0.511f); // 剥线口（两钳口咬合处）在贴图中的归一化位置
        readonly List<Image> stripperBtnBgs = new List<Image>();
        readonly List<Text> stripperBtnLabels = new List<Text>();

        // ---------------- 螺钉拧松（螺丝刀） ----------------
        static Sprite screwSprite;
        bool screwMode;
        Transform screwdriverRig;
        Terminal screwTarget;
        Terminal screwHover;
        float screwTwist;                        // 拧动动画剩余时间
        readonly List<Image> screwBtnBgs = new List<Image>();
        readonly List<Text> screwBtnLabels = new List<Text>();

        // ---------------- 最后一步：贴标识（校验通过后把接地标识/零排标识贴到地排/零排） ----------------
        bool labelStepActive;                    // 校验通过后、正在贴标识
        bool groundLabelPasted, neutralLabelPasted;
        bool labelStepDone;                      // 两个标识都贴好，全部完成
        float groundStickerT, neutralStickerT;   // 0=待贴位置，1=已贴到排上（动画进度）
        Transform labelStickerRoot;
        SpriteRenderer groundStickerSr, neutralStickerSr;
        TextMesh groundStickerText, neutralStickerText;
        // 待贴位置 / 贴好位置（worldRoot 下的设计坐标）；贴纸 1.6×0.68 设计单位，手机上也看得清
        static readonly Vector2 GroundStickerPending = new Vector2(GND_CX, GND_CY - 0.80f);
        static readonly Vector2 GroundStickerOnBar = new Vector2(GND_CX + 0.04f, GND_CY);
        static readonly Vector2 NeutralStickerPending = new Vector2(TERM_CX - 0.42f, TERM_CY - 0.90f);
        static readonly Vector2 NeutralStickerOnBar = new Vector2(TERM_CX - 0.46f, TERM_CY - 0.06f);
        const float StickerTextSize = 0.060f;    // 贴纸文字大小（4 个汉字正好放进贴纸）
        const float GroundStickerPastedScale = 0.54f;
        const float NeutralStickerPastedScale = 0.56f;

        // 生成的精灵（销毁时释放）
        readonly List<Sprite> generated = new List<Sprite>();

        // =====================================================================
        //  生命周期
        // =====================================================================
        void Start()
        {
            cam = Camera.main;
            if (cam == null) cam = FindAnyObjectByType<Camera>();
            if (cam == null) { enabled = false; return; }

            InitSlots();
            InitParts();
            BuildProgressOrder();
            EnsureBeep();
            BuildWorld();
            BuildUi();
            BuildInputTerminals();
            BuildTrayLabels();
            BuildPartProgressTags();
            ResetInitial();
            ShowToast("数字万用表 · 先转旋钮到蜂鸣档，再拖红黑表笔测器件", ToastInfo, 5f);
        }

        void OnDestroy()
        {
            for (int i = 0; i < generated.Count; i++)
            {
                if (generated[i] == null) continue;
                if (generated[i].texture != null) Destroy(generated[i].texture);
                Destroy(generated[i]);
            }
            generated.Clear();
        }

        // =====================================================================
        //  布局与器件初始化
        // =====================================================================
        void InitSlots()
        {
            float total = 0f;
            for (int i = 0; i < 6; i++) total += SlotW[i];
            total += GAP * 5f;
            float x = -total * 0.5f;
            for (int i = 0; i < 6; i++)
            {
                slotCx[i] = x + SlotW[i] * 0.5f;
                x += SlotW[i] + GAP;
            }
        }

        static float KindWidth(int kind)
        {
            switch (kind)
            {
                case 0: return W_2P;
                case 1: return W_SPD;
                case 2: return W_RCBO;
                case 3: return W_1P;
                default: return 1f;
            }
        }

        static int KindClass(int kind)
        {
            switch (kind)
            {
                case 0:
                case 1: return 0;
                case 2: return 1;
                case 3: return 2;
                default: return -1;
            }
        }

        /// <summary>数字万用表工作台：表身 + 旋钮 + 红黑表笔，搭在托盘右端（worldRoot 下，跟随整体缩放）。</summary>
        void BuildMultimeter(Material mat, Sprite shadowSprite)
        {
            dmm = PowerBoxMultimeterRig.Build(worldRoot, new Vector2(DMM_X, DMM_Y), DMM_H, mat, shadowSprite);
        }

        void InitParts()
        {
            parts.Clear();
            for (int i = 0; i < 6; i++) slotParts[i] = null;

            var found = FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Exclude);
            var byKind = new List<Part>[4];
            for (int i = 0; i < 4; i++) byKind[i] = new List<Part>();
            Part screw = null;

            for (int i = 0; i < found.Length; i++)
            {
                SpriteRenderer sr = found[i];
                if (sr == null || sr.sprite == null) continue;
                string n = sr.gameObject.name;
                int kind = -2;
                if (n.Contains("mcb_sh202")) kind = 0;
                else if (n.Contains("spd_dk20")) kind = 1;
                else if (n.Contains("漏电保护器")) kind = 2;
                else if (n.Contains("mcb_sh201")) kind = 3;
                else if (n.Contains("螺丝刀")) kind = -1;
                if (kind == -2) continue;

                Vector2 native = sr.sprite.bounds.size;
                if (native.x < 1e-4f || native.y < 1e-4f) continue;

                var p = new Part { sr = sr, kind = kind };
                if (kind >= 0)
                {
                    p.width = KindWidth(kind);
                    p.height = H;
                    p.wclass = KindClass(kind);
                    p.homeRot = 0f;
                    byKind[kind].Add(p);
                }
                else
                {
                    p.height = SCREW_H;
                    p.width = SCREW_H * native.x / native.y;
                    p.wclass = -9;
                    p.home = new Vector2(SCREW_X, TRAY_CY - 0.02f);
                    p.homeRot = SCREW_ROT;
                    screw = p;
                }
                p.baseSx = p.width / native.x;
                p.baseSy = p.height / native.y;
                parts.Add(p);
            }

            // 按打乱后的顺序给 6 个器件分配托盘位置
            float[] trayW = new float[TrayOrderKind.Length];
            float total = 0f;
            for (int i = 0; i < TrayOrderKind.Length; i++)
            {
                trayW[i] = KindWidth(TrayOrderKind[i]);
                total += trayW[i];
            }
            total += TRAY_GAP * (TrayOrderKind.Length - 1);
            float x = -total * 0.5f - 0.15f;
            for (int i = 0; i < TrayOrderKind.Length; i++)
            {
                int kind = TrayOrderKind[i];
                Part p = byKind[kind].Count > 0 ? byKind[kind][0] : null;
                if (p != null)
                {
                    byKind[kind].RemoveAt(0);
                    p.home = new Vector2(x + trayW[i] * 0.5f, TRAY_CY);
                    p.homeRot = 0f;
                }
                x += trayW[i] + TRAY_GAP;
            }
            if (screw != null) { screwdriverPart = screw; /* 位置已在上面设置 */ }
        }

        /// <summary>编辑器里手动把器件按托盘布局摆好（场景视图预览用）。</summary>
        [ContextMenu("预览：把器件摆回托盘")]
        public void EditorBakeTray()
        {
            InitSlots();
            InitParts();
            for (int i = 0; i < parts.Count; i++)
            {
                Part p = parts[i];
                p.pos = p.home;
                p.rotZ = p.homeRot;
                p.scaleMul = 1f;
                p.sr.sortingOrder = 20;
                p.sr.transform.localPosition = new Vector3(p.home.x, p.home.y, 0f);
                p.sr.transform.localRotation = Quaternion.Euler(0f, 0f, p.homeRot);
                p.sr.transform.localScale = new Vector3(p.baseSx, p.baseSy, 1f);
            }
        }

        // =====================================================================
        //  运行时世界搭建
        // =====================================================================
        SpriteRenderer AddSprite(string name, Transform parent, Sprite sprite, int order, Vector2 pos, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(pos.x, pos.y, 0f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            if (mat != null) sr.sharedMaterial = mat;
            return sr;
        }

        Sprite Track(Sprite s)
        {
            generated.Add(s);
            return s;
        }

        void BuildWorld()
        {
            var rootGo = new GameObject("PowerBox_World");
            worldRoot = rootGo.transform;
            worldRoot.SetParent(transform, false);
            worldRoot.localPosition = Vector3.zero;
            Relayout();   // 先按当前分辨率定好整体缩放，万用表标注才按最终比例生成

            Material mat = parts.Count > 0 ? parts[0].sr.sharedMaterial : null;

            Sprite panelShadow = Track(BuildShadowSprite(744, 346, 20f, 13f, 12f, 0.30f, 80f));
            Sprite trayShadow = Track(BuildShadowSprite(1002, 200, 12f, 11f, 10f, 0.24f, 60f));
            Sprite partShadow = Track(BuildShadowSprite(160, 160, 22f, 13f, 16f, 0.40f, 160f));

            var panelShadowSr = AddSprite("配电箱阴影", worldRoot, panelShadow, 8, new Vector2(0f, PANEL_CY - 0.08f * PANEL_SCALE), mat);
            panelShadowSr.transform.localScale = new Vector3(PANEL_SCALE, PANEL_SCALE, 1f);
            AddSprite("配电箱", worldRoot, Track(BuildPanelSprite()), 10, new Vector2(0f, PANEL_CY), mat);
            // 面板右下：六位接线端子排（竖装，贴右侧壁）
            var termShadowSr = AddSprite("接线端子阴影", worldRoot, Track(BuildShadowSprite(54, 118, 6f, 5f, 8f, 0.26f, 160f)), 13, new Vector2(TERM_CX + 0.02f, TERM_CY - 0.05f), mat);
            termShadowSr.transform.localScale = new Vector3(PANEL_SCALE, PANEL_SCALE, 1f);
            AddSprite("接线端子排", worldRoot, Track(BuildTerminalSprite()), 15, new Vector2(TERM_CX, TERM_CY), mat);
            // 面板左下：接地排（零排）
            var gndShadowSr = AddSprite("接地排阴影", worldRoot, Track(BuildShadowSprite(262, 48, 6f, 5f, 8f, 0.22f, 160f)), 13, new Vector2(GND_CX + 0.02f, GND_CY - 0.04f), mat);
            gndShadowSr.transform.localScale = new Vector3(PANEL_SCALE, PANEL_SCALE, 1f);
            AddSprite("接地排", worldRoot, Track(BuildGroundBarSprite()), 15, new Vector2(GND_CX, GND_CY), mat);
            // 面板底部：箱体接地螺钉（地排还要单独接一根黄绿线到箱体）
            var bodyPeGo = new GameObject("箱体接地螺钉");
            bodyPeGo.transform.SetParent(worldRoot, false);
            bodyPeGo.transform.localPosition = new Vector3(BODY_CX, GND_CY, 0f);
            bodyPeGo.transform.localScale = Vector3.one * 1.9f;
            var bodyPeSr = bodyPeGo.AddComponent<SpriteRenderer>();
            bodyPeSr.sprite = GetInputStudSprite();
            bodyPeSr.color = Hex("#9BBF2E");
            bodyPeSr.sortingOrder = 26;
            trayShadowSr = AddSprite("托盘阴影", worldRoot, trayShadow, 8, new Vector2(0f, TRAY_CY - 0.07f), mat);
            traySr = AddSprite("器件托盘", worldRoot, Track(BuildTraySprite()), 10, new Vector2(0f, TRAY_CY), mat);
            // 三类宽度的槽位虚框
            Sprite[] ghostSprites = new Sprite[3];
            ghostSprites[0] = Track(BuildSlotSprite(W_2P * PANEL_SCALE, H * PANEL_SCALE + 0.03f));
            ghostSprites[1] = Track(BuildSlotSprite(W_RCBO * PANEL_SCALE, H * PANEL_SCALE + 0.03f));
            ghostSprites[2] = Track(BuildSlotSprite(W_1P * PANEL_SCALE, H * PANEL_SCALE + 0.03f));
            ghosts = new SpriteRenderer[6];
            for (int s = 0; s < 6; s++)
                ghosts[s] = AddSprite("槽位虚框" + (s + 1), worldRoot, ghostSprites[SlotClass[s]], 12, new Vector2(slotCx[s], RAIL_Y), mat);

            Sprite badgeSprite = Track(BuildTestedBadgeSprite());
            for (int i = 0; i < parts.Count; i++)
            {
                Part p = parts[i];
                p.sr.transform.SetParent(worldRoot, false);
                p.sr.sharedMaterial = mat;
                p.sr.sortingOrder = 20;
                if (p.kind >= 0)
                {
                    p.shadow = AddSprite("阴影_" + p.sr.gameObject.name, worldRoot, partShadow, 14, p.home, mat);
                    p.badge = AddSprite("已检测_" + p.sr.gameObject.name, worldRoot, badgeSprite, 26, p.home, mat);
                    p.badge.enabled = false;
                }
                p.tested = false;
                p.pos = p.home;
                p.rotZ = p.homeRot;
                p.scaleMul = 1f;
                p.slot = -1;
                p.dragOriginSlot = -1;
                p.animating = false;
                ApplyPart(p);
            }

            BuildMultimeter(mat, partShadow);
            Relayout();
        }

        void ResetInitial()
        {
            for (int i = 0; i < parts.Count; i++)
            {
                Part p = parts[i];
                p.pos = p.home;
                p.rotZ = p.homeRot;
                p.scaleMul = 1f;
                p.slot = -1;
                p.dragOriginSlot = -1;
                p.animating = false;
                p.tested = false;
                p.testsDone = 0;
                p.pair0 = 0;
                p.pair1 = 0;
                p.breakerOn = true;
                UpdateBreakerLabel(p);
                if (p.badge != null) p.badge.enabled = false;
                ApplyPart(p);
            }
            success = false;
            progressText.text = "已安装 0 / 6";
            progressText.color = AccentBlue;
            if (dmm != null) dmm.ResetAll();
            dmmContact = 0;
            dmmTarget = null;
            dmmLooseTarget = null;
            dmmPortA = dmmPortB = -1;
            dmmGearWarned = false;
            StopBeep();
            EndWiring();
            UpdateGhosts();
        }

        void Relayout()
        {
            lastScreenW = Screen.width;
            lastScreenH = Screen.height;
            if (cam == null || worldRoot == null) return;

            // 接线阶段：托盘/万用表已隐藏，柜体按“柜体 + 左侧进线标签”占满页面（底部留给接线条）
            if (panelFocus)
            {
                const float fl = -9.30f;
                float fr = PANEL_HW + 0.15f;
                float ft = PANEL_CY + PANEL_HH + 0.12f;
                float fb = PANEL_BOTTOM - 0.12f;
                float cx = (fl + fr) * 0.5f, cy = (ft + fb) * 0.5f;
                float hw = (fr - fl) * 0.5f, hh = (ft - fb) * 0.5f;
                float barH = mobileUi ? MOBILE_BAR_H / 1080f * 2f * cam.orthographicSize : 0f;
                float usableH = 2f * cam.orthographicSize - barH - 0.16f;
                float viewW = 2f * cam.orthographicSize * cam.aspect;
                k = Mathf.Clamp(Mathf.Min(viewW * 0.96f / (hw * 2f), usableH * 0.96f / (hh * 2f)), MIN_K, 1.8f);
                worldRoot.localScale = new Vector3(k, k, 1f);
                worldRoot.localPosition = new Vector3(-cx * k, barH * 0.5f - cy * k, 0f);
                return;
            }

            // 按内容包围盒整体放大并居中：宽度由托盘决定，高度由箱体+托盘决定
            const float contentHalfW = 8.50f;
            const float contentHalfH = 4.90f;
            const float contentCy = 0.08f;
            float vw = 2f * cam.orthographicSize * cam.aspect;
            float vh = 2f * cam.orthographicSize;
            float kx = vw * 0.96f / (contentHalfW * 2f);
            float ky = vh * 0.94f / (contentHalfH * 2f);
            k = Mathf.Clamp(Mathf.Min(kx, ky), MIN_K, 1.32f);
            worldRoot.localScale = new Vector3(k, k, 1f);
            worldRoot.localPosition = new Vector3(0f, -contentCy * k, 0f);
        }

        void SetStageVisible(bool v)
        {
            if (traySr != null) traySr.enabled = v;
            if (trayShadowSr != null) trayShadowSr.enabled = v;
            if (trayLabelGo != null) trayLabelGo.SetActive(v);
            if (screwdriverPart != null)
            {
                if (screwdriverPart.sr != null) screwdriverPart.sr.enabled = v;
                if (screwdriverPart.shadow != null) screwdriverPart.shadow.enabled = v;
            }
            if (dmm != null) dmm.gameObject.SetActive(v);
        }

        // =====================================================================
        //  每帧更新：指针 / 动画 / 提示条
        // =====================================================================
        void Update()
        {
            float dt = Time.deltaTime;
            if (Screen.width != lastScreenW || Screen.height != lastScreenH)
            {
                Relayout();
                if (dmm != null) dmm.ResetProbes();
            }
            HandlePointer();
            Animate(dt);
            UpdateBreakerLabels();
            UpdatePartProgress();
            UpdateDeviceList();
            UpdateMultimeter();
            UpdateWiringDrag();
            UpdatePliers(dt);
            UpdateStripper(dt);
            UpdateScrewdriver(dt);
            UpdateLabelStickers(dt);
            UpdateWires();
            UpdateTaskHint();
            UpdateGhosts();
            UpdateMobileDrawers(dt);
            UpdateToast(dt);
        }

        void HandlePointer()
        {
            Vector2 sp = PointerCompat.Screen;
            if (zoomOpen)
            {
                if (PointerCompat.PressedThisFrame) CloseZoom();
                return;
            }

            // 正在从屏幕边缘拉抽屉：这一帧只处理抽屉
            if (edgeGesture != 0)
            {
                if (PointerCompat.Held) UpdateEdgeGesture(sp);
                else if (PointerCompat.ReleasedThisFrame) EndEdgeGesture();
                return;
            }

            if (PointerCompat.PressedThisFrame)
            {
                if (mobileUi)
                {
                    // 参考图抽屉里的图可点开放大
                    if (refCardRect != null && refCardRect.gameObject.activeInHierarchy &&
                        RectTransformUtility.RectangleContainsScreenPoint(refCardRect, sp, null)) { OpenZoom(); return; }
                    // 点在按钮/把手上：交给 UGUI
                    if (IsPointerOverUi()) return;
                    // 有抽屉开着：点外面关闭，点里面不穿透到场景
                    if (AnyDrawerOpen())
                    {
                        if (InsideAnyOpenDrawer(sp)) return;
                        CloseAllDrawers();
                        TryBeginEdgeGesture(sp); // 正好在另一条边上时，直接拉出新抽屉
                        return;
                    }
                    // 从四条边往里滑：拉出对应抽屉
                    if (TryBeginEdgeGesture(sp)) return;
                }
                else
                {
                    if (refCardRect != null && RectTransformUtility.RectangleContainsScreenPoint(refCardRect, sp, null)) { OpenZoom(); return; }
                    if (resetBtnRect != null && RectTransformUtility.RectangleContainsScreenPoint(resetBtnRect, sp, null)) return;
                }

                // 接线阶段：校验通过后先贴标识，完成后结束；其余先做弯线准备，再轮到螺丝刀/接线
                if (wiringReady)
                {
                    if (labelStepActive)
                    {
                        TryLabelPress(sp);
                        return;
                    }
                    if (labelStepDone) return;
                    if (bendPrepActive)
                    {
                        if (stripMode && TryStripPress(sp)) return;
                        if (pliersMode && TryBendPress(sp)) return;
                        if (stripLeftDone && stripRightDone)
                            ShowToast("接线前准备：点「尖嘴钳」，把导线两端弯成圆环", ToastInfo, 2.6f);
                        else
                            ShowToast("接线前准备：点「剥线钳」，剥开导线两端绝缘皮", ToastInfo, 2.6f);
                        return;
                    }
                    if (screwMode) { TryScrewPress(sp); return; }
                    if (TryWiringPress(sp)) return;
                }
                // 点在表身/表笔上：交给万用表自己处理，别去抓托盘里的器件
                if (dmm != null && dmm.gameObject.activeInHierarchy && dmm.PointerOverRig(sp)) return;
                if (!wiringReady) TryPick(sp);
            }
            if (dragging != null)
            {
                if (PointerCompat.Held) DragTo(sp);
                else if (PointerCompat.ReleasedThisFrame) EndDrag(PointerCompat.Canceled);
            }
        }

        bool IsPointerOverUi()
        {
            if (EventSystem.current == null) return false;
            var data = new PointerEventData(EventSystem.current);
            data.position = PointerCompat.Screen;
            data.pointerId = PointerCompat.PointerId;
            uiHits.Clear();
            EventSystem.current.RaycastAll(data, uiHits);
            return uiHits.Count > 0;
        }

        bool AnyDrawerOpen()
        {
            return leftOff > 0.01f || rightOff > 0.01f || topOff > 0.01f || bottomOff > 0.01f;
        }

        bool InsideAnyOpenDrawer(Vector2 screen)
        {
            if (leftOff > 0.01f && RectTransformUtility.RectangleContainsScreenPoint(leftCardRect, screen, null)) return true;
            if (rightOff > 0.01f && RectTransformUtility.RectangleContainsScreenPoint(refCardRect, screen, null)) return true;
            if (topOff > 0.01f && RectTransformUtility.RectangleContainsScreenPoint(topStatusRect, screen, null)) return true;
            if (bottomOff > 0.01f && RectTransformUtility.RectangleContainsScreenPoint(mobileWiringRect, screen, null)) return true;
            return false;
        }

        void CloseAllDrawers()
        {
            leftTarget = rightTarget = topTarget = bottomTarget = 0f;
        }

        bool TryBeginEdgeGesture(Vector2 screen)
        {
            float band = Mathf.Clamp(Screen.height * 0.055f, 42f, 96f);
            float best = band;
            int g = 0;
            if (leftOff < 0.1f && screen.x < best) { best = screen.x; g = 1; }
            if (rightOff < 0.1f && Screen.width - screen.x < best) { best = Screen.width - screen.x; g = 2; }
            if (topOff < 0.1f && Screen.height - screen.y < best) { best = Screen.height - screen.y; g = 4; }
            if (wiringReady && bottomOff < 0.1f && screen.y < best) { best = screen.y; g = 3; }
            if (g == 0) return false;

            CloseOtherDrawers(g);
            edgeGesture = g;
            edgeStart = screen;
            edgeMoved = false;
            if (g == 1) leftCardRect.gameObject.SetActive(true);
            else if (g == 2) refCardRect.gameObject.SetActive(true);
            else if (g == 3) mobileWiringRect.gameObject.SetActive(true);
            else if (g == 4) topStatusRect.gameObject.SetActive(true);
            ApplyMobileDrawers();
            return true;
        }

        void UpdateEdgeGesture(Vector2 screen)
        {
            Vector2 d = screen - edgeStart;
            if (d.sqrMagnitude > 100f) edgeMoved = true;
            float s = uiCanvas != null ? Mathf.Max(0.01f, uiCanvas.scaleFactor) : 1f;
            switch (edgeGesture)
            {
                case 1:
                    leftOff = Mathf.Clamp01(d.x / Mathf.Max(1f, leftCardRect.rect.width * s * 0.8f));
                    leftTarget = leftOff;
                    break;
                case 2:
                    rightOff = Mathf.Clamp01(-d.x / Mathf.Max(1f, refCardRect.rect.width * s * 0.8f));
                    rightTarget = rightOff;
                    break;
                case 3:
                    bottomOff = Mathf.Clamp01(d.y / Mathf.Max(1f, mobileWiringRect.rect.height * s * 0.8f));
                    bottomTarget = bottomOff;
                    break;
                case 4:
                    topOff = Mathf.Clamp01(-d.y / Mathf.Max(1f, topStatusRect.rect.height * s * 0.8f));
                    topTarget = topOff;
                    break;
            }
            ApplyMobileDrawers();
        }

        void EndEdgeGesture()
        {
            if (!edgeMoved)
            {
                // 在边缘轻点也算拉开
                if (edgeGesture == 1) { leftTarget = 1f; leftOff = 1f; }
                else if (edgeGesture == 2) { rightTarget = 1f; rightOff = 1f; }
                else if (edgeGesture == 3) { bottomTarget = 1f; bottomOff = 1f; }
                else if (edgeGesture == 4) { topTarget = 1f; topOff = 1f; }
            }
            else
            {
                if (edgeGesture == 1) leftTarget = leftOff > 0.25f ? 1f : 0f;
                else if (edgeGesture == 2) rightTarget = rightOff > 0.25f ? 1f : 0f;
                else if (edgeGesture == 3) bottomTarget = bottomOff > 0.25f ? 1f : 0f;
                else if (edgeGesture == 4) topTarget = topOff > 0.25f ? 1f : 0f;
            }
            edgeGesture = 0;
        }

        void CloseOtherDrawers(int keep)
        {
            if (keep != 1) leftTarget = 0f;
            if (keep != 2) rightTarget = 0f;
            if (keep != 3) bottomTarget = 0f;
            if (keep != 4) topTarget = 0f;
        }

        void OpenDrawer(int which)
        {
            if (!mobileUi) return;
            CloseOtherDrawers(which);
            switch (which)
            {
                case 1: leftTarget = 1f; leftCardRect.gameObject.SetActive(true); break;
                case 2: rightTarget = 1f; refCardRect.gameObject.SetActive(true); break;
                case 3:
                    if (!wiringReady) return;
                    bottomTarget = 1f;
                    mobileWiringRect.gameObject.SetActive(true);
                    break;
                case 4: topTarget = 1f; topStatusRect.gameObject.SetActive(true); break;
            }
        }

        void UpdateMobileDrawers(float dt)
        {
            if (!mobileUi) return;
            float step = dt * 7f;
            if (edgeGesture != 1) leftOff = Mathf.MoveTowards(leftOff, leftTarget, step);
            if (edgeGesture != 2) rightOff = Mathf.MoveTowards(rightOff, rightTarget, step);
            if (edgeGesture != 3) bottomOff = Mathf.MoveTowards(bottomOff, bottomTarget, step);
            if (edgeGesture != 4) topOff = Mathf.MoveTowards(topOff, topTarget, step);
            ApplyMobileDrawers();
            // 左抽屉（说明卡）拉出时盖住左上角，先把常驻任务卡收起来，免得露一条边
            if (taskCardRect != null)
            {
                bool showTask = leftTarget <= 0.5f && leftOff < 0.02f;
                if (taskCardRect.gameObject.activeSelf != showTask) taskCardRect.gameObject.SetActive(showTask);
            }
            if (bottomTab != null && bottomTab.activeSelf != (wiringReady && bottomOff < 0.9f))
                bottomTab.SetActive(wiringReady && bottomOff < 0.9f);
        }

        void ApplyMobileDrawers()
        {
            ApplyMobileDrawer(leftCardRect, leftClosedPos, leftOpenPos, leftOff,
                leftTarget > 0.5f || edgeGesture == 1);
            ApplyMobileDrawer(refCardRect, rightClosedPos, rightOpenPos, rightOff,
                rightTarget > 0.5f || edgeGesture == 2);
            ApplyMobileDrawer(topStatusRect, topClosedPos, topOpenPos, topOff,
                topTarget > 0.5f || edgeGesture == 4);
            ApplyMobileDrawer(mobileWiringRect, bottomClosedPos, bottomOpenPos, bottomOff,
                wiringReady || edgeGesture == 3);
        }

        void ApplyMobileDrawer(RectTransform rt, Vector2 closed, Vector2 open, float t, bool keepActive)
        {
            if (rt == null) return;
            bool want = keepActive || t > 0.001f;
            if (rt.gameObject.activeSelf != want) rt.gameObject.SetActive(want);
            if (want) rt.anchoredPosition = Vector2.LerpUnclamped(closed, open, t);
        }

        Vector2 ScreenToDesign(Vector2 screen)
        {
            Vector3 w = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -cam.transform.position.z));
            Vector3 d = worldRoot.InverseTransformPoint(w);
            return new Vector2(d.x, d.y);
        }

        void TryPick(Vector2 screen)
        {
            Vector2 d = ScreenToDesign(screen);
            Part best = null;
            for (int i = 0; i < parts.Count; i++)
            {
                Part p = parts[i];
                float hw = p.width * p.scaleMul * 0.5f + 0.05f;
                float hh = p.height * p.scaleMul * 0.5f + 0.05f;
                if (Mathf.Abs(d.x - p.pos.x) > hw || Mathf.Abs(d.y - p.pos.y) > hh) continue;
                if (best == null || p.sr.sortingOrder >= best.sr.sortingOrder) best = p;
            }
            if (best == null) return;

            pickDesign = d;
            dragMoved = false;
            pickInTray = best.slot < 0;
            dragging = best;
            best.animating = false;
            best.animDelay = 0f;
            best.dragOriginSlot = best.slot;
            if (best.slot >= 0)
            {
                slotParts[best.slot] = null;
                best.slot = -1;
            }
            best.originPos = best.pos;
            best.originRot = best.rotZ;
            dragOffset = best.pos - d;
            best.sr.sortingOrder = 40;
            if (best.shadow != null) best.shadow.sortingOrder = 38;
        }

        void DragTo(Vector2 screen)
        {
            Part p = dragging;
            Vector2 raw = ScreenToDesign(screen);
            if ((raw - pickDesign).sqrMagnitude > 0.12f * 0.12f) dragMoved = true;
            Vector2 d = raw + dragOffset;
            float halfW = (cam.orthographicSize * cam.aspect) / k;
            float halfH = cam.orthographicSize / k;
            float hw = p.width * p.scaleMul * 0.5f;
            float hh = p.height * p.scaleMul * 0.5f;
            p.pos.x = Mathf.Clamp(d.x, -halfW + hw + 0.06f, halfW - hw - 0.06f);
            p.pos.y = Mathf.Clamp(d.y, -halfH + hh + 0.06f, halfH - hh - 0.06f);
        }

        void EndDrag(bool canceled)
        {
            Part p = dragging;
            dragging = null;
            p.sr.sortingOrder = 20;
            if (p.shadow != null) p.shadow.sortingOrder = 14;

            // 托盘里点一下（没拖动）断路器：切换合闸/分闸
            if (!canceled && !dragMoved && pickInTray && p.kind >= 0 && p.kind != 1)
            {
                ToggleBreaker(p);
                ReturnPart(p);
                return;
            }

            if (canceled) { ReturnPart(p); return; }

            // 找最近的同类（同宽度）槽位。
            // 容差 = 到相邻同类槽位中线的距离（也就是槽位虚框的整格）：器件丢在虚框内任何位置都能吸附，
            // 不会因为离槽位中心偏了几十像素就弹回托盘（原来固定 0.62 只有虚框中间一小条能放）。
            int best = -1;
            float bestDx = 1e9f;
            for (int s = 0; s < 6; s++)
            {
                if (SlotClass[s] != p.wclass) continue;
                float dx = Mathf.Abs(p.pos.x - slotCx[s]);
                float dy = Mathf.Abs(p.pos.y - RAIL_Y);
                if (dy <= 1.55f && dx < bestDx) { best = s; bestDx = dx; }
            }
            if (best >= 0)
            {
                float tol = 0.62f;
                for (int s = 0; s < 6; s++)
                {
                    if (s == best || SlotClass[s] != p.wclass) continue;
                    float half = Mathf.Abs(slotCx[s] - slotCx[best]) * 0.5f;
                    if (half > tol) tol = half;
                }
                if (bestDx > tol) best = -1;
            }

            if (best < 0)
            {
                bool overPanel = Mathf.Abs(p.pos.x) <= PANEL_HW && Mathf.Abs(p.pos.y - RAIL_Y) <= 2.0f;
                if (overPanel && p.kind < 0)
                    ShowToast("螺丝刀是工具，不用装到导轨上", ToastWarn);
                else if (overPanel && p.kind >= 0)
                    ShowToast("器件宽度和这个位置不匹配，换一个位置试试", ToastWarn);
                ReturnPart(p);
                return;
            }

            // 没测过的器件不允许上导轨
            if (!p.tested)
            {
                ShowToast("先用红黑表笔检测这个器件（旋钮转到蜂鸣档），合格后再装到导轨上", ToastWarn);
                ReturnPart(p);
                return;
            }

            Part occ = slotParts[best];
            if (occ != null && p.dragOriginSlot < 0)
            {
                // 落点是已占用的槽位：如果同宽度还有空槽，就自动放到最近的那个空槽。
                // 否则两个同款器件时，第二个丢到已经装了同款的格子上会被直接弹回，看起来像“同款不能放”。
                int alt = -1;
                float altDx = 1e9f;
                for (int s = 0; s < 6; s++)
                {
                    if (s == best || SlotClass[s] != p.wclass || slotParts[s] != null) continue;
                    float dx = Mathf.Abs(p.pos.x - slotCx[s]);
                    if (dx < altDx) { alt = s; altDx = dx; }
                }
                if (alt >= 0)
                {
                    best = alt;
                    occ = null;
                }
            }
            if (occ == null)
            {
                PutInSlot(p, best, 0f);
                Evaluate();
                return;
            }

            // 从槽位里拖出来的器件压到另一个已占用的槽位 → 两者互换
            if (p.dragOriginSlot >= 0 && slotParts[p.dragOriginSlot] == null)
            {
                int from = p.dragOriginSlot;
                slotParts[best] = p;
                p.slot = best;
                slotParts[from] = occ;
                occ.slot = from;
                MoveToSlot(p, best, 0f);
                MoveToSlot(occ, from, 0.06f);
                Evaluate();
                return;
            }

            ShowToast("同一宽度的槽位都装了器件，先把原来的拖开再放", ToastWarn);
            ReturnPart(p);
        }

        void PutInSlot(Part p, int s, float delay)
        {
            slotParts[s] = p;
            p.slot = s;
            MoveToSlot(p, s, delay);
        }

        void MoveToSlot(Part p, int s, float delay)
        {
            MoveTo(p, new Vector2(slotCx[s], RAIL_Y), 0f, PANEL_SCALE, 0.16f, delay);
        }

        void ReturnPart(Part p)
        {
            if (p.dragOriginSlot >= 0 && slotParts[p.dragOriginSlot] == null)
            {
                PutInSlot(p, p.dragOriginSlot, 0f);
                return;
            }
            MoveTo(p, p.home, p.homeRot, 1f, 0.24f, 0f);
        }

        Vector2 ToDesign(Vector3 world)
        {
            if (worldRoot == null) return Vector2.zero;
            Vector3 d = worldRoot.InverseTransformPoint(world);
            return new Vector2(d.x, d.y);
        }

        /// <summary>某个点落在哪个器件上（重叠判定，取最近的）。</summary>
        Part DeviceAt(Vector2 d)
        {
            Part best = null;
            float bestDist = 1e9f;
            for (int i = 0; i < parts.Count; i++)
            {
                Part p = parts[i];
                if (p.kind < 0) continue;
                float hw = p.width * p.scaleMul * 0.5f + 0.04f;
                float hh = p.height * p.scaleMul * 0.5f + 0.04f;
                float dx = Mathf.Abs(d.x - p.pos.x);
                float dy = Mathf.Abs(d.y - p.pos.y);
                if (dx > hw || dy > hh) continue;
                float dist = dx * dx + dy * dy;
                if (dist < bestDist) { bestDist = dist; best = p; }
            }
            return best;
        }

        /// <summary>
        /// 万用表检测：旋钮必须在蜂鸣档；两支表笔笔尖同时搭在同一个器件上才判定通断，
        /// 蜂鸣 + 打“已检测”角标，之后才能装到导轨。两笔直接短接则是表笔自检。
        /// </summary>
        void UpdateMultimeter()
        {
            if (dmm == null || dmm.Dial == null || !dmm.gameObject.activeInHierarchy) return;

            Vector2 rt = ToDesign(dmm.RedTip);
            Vector2 bt = ToDesign(dmm.BlackTip);
            Part onRed = DeviceAt(rt);
            Part onBlack = DeviceAt(bt);
            Part target = onRed != null && onRed == onBlack ? onRed : null;
            bool shorted = target == null && (rt - bt).sqrMagnitude <= 0.22f * 0.22f;

            dmm.SetContact(true, onRed != null, dmm.RedTip);
            dmm.SetContact(false, onBlack != null, dmm.BlackTip);

            // 只有一支笔搭在器件上：提示两笔要搭同一个器件
            if (target == null && !shorted && (onRed != null || onBlack != null))
            {
                Part one = onRed != null ? onRed : onBlack;
                if (one != dmmLooseTarget)
                {
                    dmmLooseTarget = one;
                    ShowToast("两支表笔要同时搭在同一个器件上：一笔搭进线、一笔搭出线", ToastInfo, 3.2f);
                }
            }
            else dmmLooseTarget = null;

            int now = target != null ? 2 : (shorted ? 1 : 0);
            if (now == 0)
            {
                dmmPortA = dmmPortB = -1;
                if (dmmContact != 0)
                {
                    dmmContact = 0;
                    dmmTarget = null;
                    StopBeep();
                }
                dmmGearWarned = false;
                return;
            }

            // 规程门槛：旋钮不在蜂鸣档时搭上也不响
            if (!dmm.Dial.ContinuityEnabled)
            {
                dmmPortA = dmmPortB = -1;
                if (dmmContact != 0)
                {
                    dmmContact = 0;
                    dmmTarget = null;
                    StopBeep();
                }
                if (!dmmGearWarned)
                {
                    dmmGearWarned = true;
                    ShowToast("档位不对：先把万用表旋钮转到 Ω))) 蜂鸣档，再搭表笔", ToastWarn, 3.0f);
                }
                return;
            }

            dmmGearWarned = false;
            if (now != dmmContact || target != dmmTarget)
            {
                dmmContact = now;
                dmmTarget = target;
                dmmExpectBeep = false;
                StopBeep();
                if (now == 1)
                {
                    dmmPortA = dmmPortB = -1;
                    dmmExpectBeep = true;
                    StartBeep();
                    ShowToast("表笔自检：0.00 Ω（蜂鸣）· 两笔导通，接着测器件", ToastInfo, 2.8f);
                }
                else
                {
                    dmmPortA = NearestPort(target, rt, 0.30f);
                    dmmPortB = NearestPort(target, bt, 0.30f);
                    TestPorts(target, rt, bt);
                }
            }
            else if (now == 2 && target != null)
            {
                // 两支笔没离开器件、只是在同一器件上换了另一组接线口：也要立即判定
                int pa = NearestPort(target, rt, 0.30f);
                int pb = NearestPort(target, bt, 0.30f);
                if (pa != dmmPortA || pb != dmmPortB)
                {
                    dmmPortA = pa;
                    dmmPortB = pb;
                    dmmExpectBeep = false;
                    StopBeep();
                    TestPorts(target, rt, bt);
                }
                else if (dmmExpectBeep && beepSource != null && !beepSource.isPlaying)
                {
                    StartBeep();
                }
            }
            else if (dmmExpectBeep && beepSource != null && !beepSource.isPlaying)
            {
                StartBeep();
            }
        }

        /// <summary>2P/漏保：左右两极各一次通、一次断，共 4 次；
        /// 1P：合闸、分闸各测一次，共 2 次；
        /// 浪涌：右极 N-PE、左极 L-PE 各测一次，共 2 次。</summary>
        static int TestsNeeded(int kind)
        {
            return kind == 0 || kind == 2 ? 4 : 2;
        }

        /// <summary>按端子成对检测：2P/漏保左右极各测合闸/分闸共 4 次；
        /// 浪涌测右极 N-PE（零对地）和左极 L-PE（火对地），各 1 次，都应开路（OL）；
        /// 1P 一对螺钉测合闸/分闸共 2 次。</summary>
        void TestPorts(Part target, Vector2 red, Vector2 black)
        {
            int a = NearestPort(target, red, 0.30f);
            int b = NearestPort(target, black, 0.30f);
            if (a < 0 || b < 0)
            {
                ShowToast("笔尖要搭在螺钉上：红黑各搭一个接线口再测", ToastWarn, 3.2f);
                return;
            }
            if (a == b)
            {
                ShowToast("两支表笔搭在同一个接线口上了，要跨两个接线口", ToastWarn, 3.0f);
                return;
            }
            int idx = MatchTestPair(target.kind, a, b, out bool expectBeep);
            if (idx < 0)
            {
                ShowToast(WrongPairHint(target.kind), ToastWarn, 3.8f);
                return;
            }

            if (target.kind == 1)
            {
                // 浪涌没有分合闸：右极零对地（N-PE）、左极火对地（L-PE）各测一次，都应开路
                int done = idx == 0 ? target.pair0 : target.pair1;
                if (done >= 1)
                {
                    ShowToast(idx == 0 ? "零对地已经测过了，换测左极火对地" : "火对地已经测过了，换测右极零对地", ToastInfo, 2.8f);
                    return;
                }
                if (idx == 0) target.pair0++; else target.pair1++;
                target.testsDone = target.pair0 + target.pair1;
                expectBeep = false;
            }
            else
            {
                // 断路器：每组端子合闸测一次（应通）、分闸测一次（应断）
                bool on = target.breakerOn;
                int bit = on ? 1 : 2;
                int mask = idx == 0 ? target.pair0 : target.pair1;
                if ((mask & bit) != 0)
                {
                    ShowToast(on ? "合闸状态已经测过了，点一下把手分闸再测" : "分闸状态已经测过了，点一下把手合闸再测", ToastInfo, 3.0f);
                    return;
                }
                if (idx == 0) target.pair0 |= bit; else target.pair1 |= bit;
                target.testsDone = BitCount(target.pair0) + BitCount(target.pair1);
                expectBeep = on;
            }

            dmmExpectBeep = expectBeep;
            if (expectBeep) StartBeep(); else StopBeep();

            int need = TestsNeeded(target.kind);
            string reading = expectBeep ? "万用表读数：0.00 Ω（蜂鸣）" : "万用表读数：OL（开路）";
            if (target.kind != 1) reading += (target.breakerOn ? " · 合闸" : " · 分闸");

            if (target.testsDone < need)
            {
                string next;
                if (target.kind == 1)
                    next = idx == 0 ? "换测另一组：左极火对地（L-PE）" : "换测另一组：右极零对地（N-PE）";
                else
                {
                    int thisMask = idx == 0 ? target.pair0 : target.pair1;
                    bool pairComplete = (thisMask & 1) != 0 && (thisMask & 2) != 0;
                    int otherMask = idx == 0 ? target.pair1 : target.pair0;
                    bool otherComplete = (otherMask & 1) != 0 && (otherMask & 2) != 0;
                    if (!pairComplete)
                        next = "点一下断路器把手" + (target.breakerOn ? "分闸" : "合闸") + "再测同一组";
                    else
                        next = otherComplete ? "继续" : (idx == 0 ? "测另一组（右极）" : "测另一组（左极）");
                }
                ShowToast(reading + " · " + target.testsDone + " / " + need + "，" + next, ToastInfo, 4.0f);
                return;
            }
            target.tested = true;
            if (target.badge != null) target.badge.enabled = true;
            ShowToast(reading + " · " + need + " / " + need + (target.kind == 1 ? "，检测合格" : "，分合闸都正常") + "，可以装到导轨上了", ToastGood, 4.2f);
        }

        static string WrongPairHint(int kind)
        {
            switch (kind)
            {
                case 0:
                case 2:
                    return "测错端子：要测同一极的上下端，左极一次、右极一次";
                case 1:
                    return "测错端子：浪涌要测右极零对地（N-PE）和左极火对地（L-PE），各一次";
                default:
                    return "测错端子：要测上端和下端这一对螺钉";
            }
        }

        /// <summary>器件接线口的设计坐标：先上排后下排。</summary>
        void PartPorts(Part p, List<Vector2> outPts)
        {
            outPts.Clear();
            ScrewOffsets(p.kind, out float[] top, out float[] bot);
            float w = p.width * p.scaleMul;
            float topY = p.pos.y + p.height * p.scaleMul * 0.40f;
            float botY = p.pos.y - p.height * p.scaleMul * 0.40f;
            for (int i = 0; i < top.Length; i++) outPts.Add(new Vector2(p.pos.x + top[i] * w, topY));
            for (int i = 0; i < bot.Length; i++) outPts.Add(new Vector2(p.pos.x + bot[i] * w, botY));
        }

        int NearestPort(Part p, Vector2 d, float radius)
        {
            PartPorts(p, tmpPorts);
            int best = -1;
            float bestD = radius;
            for (int i = 0; i < tmpPorts.Count; i++)
            {
                float dist = Vector2.Distance(tmpPorts[i], d);
                if (dist <= bestD) { bestD = dist; best = i; }
            }
            return best;
        }

        /// <summary>端口编号先上排后下排。2P/漏保：左极 0-2、右极 1-3；浪涌：右极零对地 1-2、左极火对地 0-2；1P：0-1。</summary>
        static int MatchTestPair(int kind, int a, int b, out bool expectBeep)
        {
            expectBeep = true;
            if (kind == 0 || kind == 2)
            {
                if ((a == 0 && b == 2) || (a == 2 && b == 0)) return 0;
                if ((a == 1 && b == 3) || (a == 3 && b == 1)) return 1;
                return -1;
            }
            if (kind == 1)
            {
                expectBeep = false; // 浪涌正常时应开路（OL）
                if ((a == 1 && b == 2) || (a == 2 && b == 1)) return 0; // 右极 N - 下端 PE（零对地）
                if ((a == 0 && b == 2) || (a == 2 && b == 0)) return 1; // 左极 L - 下端 PE（火对地）
                return -1;
            }
            if (kind == 3)
            {
                if ((a == 0 && b == 1) || (a == 1 && b == 0)) return 0;
                return -1;
            }
            return -1;
        }

        /// <summary>点一下断路器切换合闸/分闸。</summary>
        void ToggleBreaker(Part p)
        {
            p.breakerOn = !p.breakerOn;
            UpdateBreakerLabel(p);
            ShowToast(p.breakerOn
                ? "已合闸：测同一组端子应导通（0.00 Ω 蜂鸣）"
                : "已分闸：测同一组端子应开路（OL）", ToastInfo, 3.2f);
            // 表笔还搭在这个器件上时，切闸后立即按新状态重新判定一次，
            // 不需要抬起表笔再放回去。
            if (dmmContact == 2 && dmmTarget == p)
            {
                dmmContact = 0;
                dmmTarget = null;
                dmmPortA = dmmPortB = -1;
                StopBeep();
            }
        }

        void UpdateBreakerLabel(Part p)
        {
            if (p.stateLabel == null) return;
            p.stateLabel.text = p.breakerOn ? "合闸" : "分闸";
            p.stateLabel.color = p.breakerOn ? Hex("#16A34A") : Hex("#DC2626");
        }

        /// <summary>“合闸/分闸”小标签跟着器件走；装上导轨或检测完成后隐藏。</summary>
        void UpdateBreakerLabels()
        {
            for (int i = 0; i < parts.Count; i++)
            {
                Part p = parts[i];
                if (p.stateLabel == null) continue;
                bool show = p.kind >= 0 && p.kind != 1 && p.slot < 0 && !p.tested;
                if (p.stateLabel.gameObject.activeSelf != show) p.stateLabel.gameObject.SetActive(show);
                if (!show) continue;
                float halfW = p.width * p.scaleMul * 0.5f;
                float halfH = p.height * p.scaleMul * 0.5f;
                float lx = p.kind == 3 ? p.pos.x + halfW - 0.24f : p.pos.x;
                p.stateLabel.transform.localPosition = new Vector3(lx, p.pos.y + halfH - 0.26f, 0f);
            }
        }

        /// <summary>托盘里每个器件底部显示自己的检测进度（如 2/4），合格变绿，装上导轨后隐藏。</summary>
        void UpdatePartProgress()
        {
            for (int i = 0; i < parts.Count; i++)
            {
                Part p = parts[i];
                if (p.progressGo == null) continue;
                bool show = p.kind >= 0 && p.slot < 0;
                if (p.progressGo.activeSelf != show) p.progressGo.SetActive(show);
                if (!show) continue;
                int need = TestsNeeded(p.kind);
                int done = Mathf.Clamp(p.testsDone, 0, need);
                p.progressLabel.text = done + "/" + need;
                p.progressPill.color = p.tested ? Hex("#16A34A") : Hex("#1F2A37");
                float s = p.scaleMul * 1.25f;
                p.progressGo.transform.localPosition = new Vector3(
                    p.pos.x, p.pos.y - p.height * p.scaleMul * 0.5f + 0.62f * p.scaleMul, 0f);
                p.progressGo.transform.localScale = new Vector3(s, s, 1f);
            }
        }

        /// <summary>顶部/左侧进度面板里的逐器件进度列表。</summary>
        void UpdateDeviceList()
        {
            if (deviceListText == null) return;
            string s = "";
            int rcbo = 0, one = 0;
            for (int i = 0; i < progressOrder.Count; i++)
            {
                Part p = progressOrder[i];
                if (p.kind < 0) continue;
                string name;
                switch (p.kind)
                {
                    case 0: name = "2P 断路器"; break;
                    case 1: name = "浪涌保护器"; break;
                    case 2: rcbo++; name = "漏保 " + (char)('A' + rcbo - 1); break;
                    default: one++; name = "1P 断路器 " + (char)('A' + one - 1); break;
                }
                int need = TestsNeeded(p.kind);
                int done = Mathf.Clamp(p.testsDone, 0, need);
                string state;
                if (p.slot >= 0) state = "<color=#16A34A>已安装</color>";
                else if (p.tested) state = "<color=#16A34A>" + done + "/" + need + " 合格</color>";
                else state = done + "/" + need;
                s += name + "  " + state + "\n";
            }
            deviceListText.text = s.TrimEnd();
        }

        void BuildProgressOrder()
        {
            progressOrder.Clear();
            for (int i = 0; i < parts.Count; i++)
                if (parts[i].kind >= 0) progressOrder.Add(parts[i]);
            progressOrder.Sort((a, b) => a.home.x.CompareTo(b.home.x));
        }

        void BuildPartProgressTags()
        {
            if (worldRoot == null || uiFont == null) return;
            Sprite pillSprite = Track(BuildProgressPillSprite());
            for (int i = 0; i < parts.Count; i++)
            {
                Part p = parts[i];
                if (p.kind < 0 || p.progressGo != null) continue;
                var go = new GameObject("检测进度_" + p.sr.gameObject.name);
                go.transform.SetParent(worldRoot, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = pillSprite;
                sr.sortingOrder = 31;
                sr.color = Hex("#1F2A37");
                var txtGo = new GameObject("文字");
                txtGo.transform.SetParent(go.transform, false);
                var tm = txtGo.AddComponent<TextMesh>();
                tm.text = "0/" + TestsNeeded(p.kind);
                tm.font = uiFont;
                tm.fontSize = 48;
                tm.characterSize = 0.075f;
                tm.anchor = TextAnchor.MiddleCenter;
                tm.alignment = TextAlignment.Center;
                tm.color = Color.white;
                var mr = txtGo.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    mr.sharedMaterial = uiFont.material;
                    mr.sortingOrder = 32;
                }
                p.progressGo = go;
                p.progressPill = sr;
                p.progressLabel = tm;
            }
        }

        static int BitCount(int v)
        {
            int n = 0;
            while (v != 0) { n += v & 1; v >>= 1; }
            return n;
        }

        /// <summary>器件上下接线口相对宽度的位置。</summary>
        static void ScrewOffsets(int kind, out float[] top, out float[] bottom)
        {
            switch (kind)
            {
                case 3:
                    top = PortOne;
                    bottom = PortOne;
                    break;
                case 1:
                    top = PortSpdTop;
                    bottom = PortSpdBot;
                    break;
                default:
                    top = PortTwo;
                    bottom = PortTwo;
                    break;
            }
        }

        void LateUpdate()
        {
            if (dmm == null || worldRoot == null || !dmm.gameObject.activeInHierarchy) return;
            SnapProbeToScrews(dmm.RedProbe);
            SnapProbeToScrews(dmm.BlackProbe);
        }

        /// <summary>表笔尖靠近器件螺钉时自动吸到螺钉中心，检测点与实物一致。</summary>
        void SnapProbeToScrews(ProbeDrag2D probe)
        {
            if (probe == null) return;
            Vector3 tip = probe.Tip.position;
            float k = worldRoot.lossyScale.x;
            float bestD = 0.40f * k;
            Vector3 best = tip;
            bool found = false;
            for (int i = 0; i < parts.Count; i++)
            {
                Part p = parts[i];
                if (p.kind < 0) continue;
                float topY = p.pos.y + p.height * p.scaleMul * 0.40f;
                float botY = p.pos.y - p.height * p.scaleMul * 0.40f;
                ScrewOffsets(p.kind, out float[] top, out float[] bot);
                float w = p.width * p.scaleMul;
                int n = top.Length + bot.Length;
                for (int s = 0; s < n; s++)
                {
                    bool isTop = s < top.Length;
                    float off = isTop ? top[s] : bot[s - top.Length];
                    Vector3 wp = worldRoot.TransformPoint(new Vector3(p.pos.x + off * w, isTop ? topY : botY, 0f));
                    float d = Vector3.Distance(tip, wp);
                    if (d < bestD) { bestD = d; best = wp; found = true; }
                }
            }
            if (found) probe.transform.position += best - tip;
        }

        void EnsureBeep()
        {
            beepSource = gameObject.AddComponent<AudioSource>();
            beepSource.playOnAwake = false;
            beepSource.spatialBlend = 0f;
            beepSource.volume = 0.32f;
            beepSource.loop = true;
            beepClip = MakeBeep(2000f);
            beepSource.clip = beepClip;
        }

        /// <summary>整周期正弦：循环播放时首尾相接，不会有咔哒声（与 Scene2 通断测试一致）。</summary>
        static AudioClip MakeBeep(float hz)
        {
            const int rate = 44100;
            int cycles = Mathf.Max(1, Mathf.RoundToInt(hz * 0.1f));
            int samples = Mathf.RoundToInt(rate * cycles / Mathf.Max(1f, hz));
            var clip = AudioClip.Create("PowerBoxBeep", samples, 1, rate, false);
            var data = new float[samples];
            for (int i = 0; i < samples; i++)
                data[i] = Mathf.Sin(2f * Mathf.PI * cycles * i / samples) * 0.35f;
            clip.SetData(data, 0);
            return clip;
        }

        void StartBeep()
        {
            if (beepSource == null || beepClip == null) return;
            beepSource.clip = beepClip;
            if (!beepSource.isPlaying) beepSource.Play();
        }

        void StopBeep()
        {
            if (beepSource != null && beepSource.isPlaying) beepSource.Stop();
        }
    }
}
