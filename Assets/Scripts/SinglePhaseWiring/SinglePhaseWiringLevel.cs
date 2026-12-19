using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SinglePhaseWiring
{
    /// <summary>
    /// 单相电度表带照明设备接线关卡。
    /// 玩法按 WIRING_SCREWDRIVER_STANDARD：螺丝刀点螺钉拧松出现橙圈 → 选导线颜色接线 → 螺丝刀复紧螺钉 → 检查接线。
    /// 器件图片已经摆在场景中，运行时只在其端子上叠加端子环/螺钉/导线，不修改原始图片资源。
    /// </summary>
    public partial class SinglePhaseWiringLevel : MonoBehaviour
    {
        const string TargetSceneName = "SinglePhaseWiring";
        const float BaseDiameter = 0.30f;
        const float HitRadius = 0.36f;
        const float WireWidth = 0.075f;
        const float WireHitRadius = 0.15f;

        // 器件排版：铺满 16:9 画布左右两侧（避开左上说明卡与右侧参考图/接线面板）
        static readonly string[] WideLayoutNames =
        {
            "electric_meter_0", "ballast_0", "日光灯灯具_0",
            "mcb_sh202_c63_2p_0", "漏电保护器_AI正面_透明_0", "mcb_sh202_c63_2p_0 (1)", "接线端子排_0", "bulb_0",
            "接线端子排_0 (1)", "插座面板_抠图_0", "switch_front_0", "switch_front_0 (1)", "switch_front_0 (2)"
        };
        // 桌面（16:9 左右、宽高比 < 1.8）：三排铺满，避开左上说明卡与右侧参考图/接线面板
        static readonly Vector2[] WideLayoutPos =
        {
            new Vector2(-2.25f, 2.98f), new Vector2(0.75f, 3.62f), new Vector2(3.05f, 2.22f),
            new Vector2(-7.15f, -0.78f), new Vector2(-4.25f, -0.78f), new Vector2(-1.35f, -0.78f), new Vector2(1.9f, -0.72f), new Vector2(7.45f, -2.5f),
            new Vector2(-7.05f, -3.8f), new Vector2(-4.25f, -3.8f), new Vector2(-1.35f, -3.8f), new Vector2(1.55f, -3.8f), new Vector2(4.45f, -3.8f)
        };
        // 手机横屏（宽高比 ≥ 1.8，底部有接线工具条占 25% 高度）：两排更扁，铺满左右，分组对齐参考图
        // 上排：电能表 / QF1 / QF2 / QF3 / EL 灯泡 / 右侧列（日光灯管-镇流器-接线端子排 自上而下）
        // 下排：地排 / 五孔插座 X5 / S1 / S2 / S3
        static readonly Vector2[] MobileLayoutPos =
        {
            new Vector2(-7.08f, 1.45f), new Vector2(5.909f, 1.08f), new Vector2(5.909f, 2.60f),
            new Vector2(-4.5f, 1.45f), new Vector2(-2.344f, 1.45f), new Vector2(-0.1865f, 1.45f), new Vector2(5.909f, -0.30f), new Vector2(1.947f, 1.45f),
            new Vector2(-7.18f, -1.86f), new Vector2(-3.39f, -1.86f), new Vector2(0.175f, -1.86f), new Vector2(3.765f, -1.86f), new Vector2(7.355f, -1.86f)
        };

        static readonly Color Orange = new Color(1f, 0.56f, 0.06f, 1f);
        static readonly Color DarkText = new Color(0.11f, 0.15f, 0.22f, 1f);
        static readonly Color MutedText = new Color(0.25f, 0.31f, 0.39f, 1f);
        static readonly Color AccentBlue = new Color(0.15f, 0.38f, 0.92f, 1f);
        static readonly Color SuccessGreen = new Color(0.09f, 0.64f, 0.29f, 1f);
        static readonly Color ErrorRed = new Color(0.82f, 0.16f, 0.16f, 1f);
        static readonly Color InfoBg = new Color(0.14f, 0.33f, 0.72f, 1f);

        static readonly string[] ColorHex = { "#E0352C", "#2F6FE4", "#93B82E" };
        static readonly string[] ColorShort = { "红 L", "蓝 N", "黄绿 PE" };
        static readonly string[] ColorName = { "红色 L 相线", "蓝色 N 零线", "黄绿色 PE 地线" };
        static readonly Color[] WirePalette = BuildPalette();

        class Term
        {
            public string id;
            public string label;
            public string display;
            public Vector3 pos;
            public GameObject go;
            public SpriteRenderer ring;
            public SpriteRenderer halo;
            public SpriteRenderer screw;
            public TextMesh labelMesh;
            public Vector2 labelOffset;
            public float vScale;
            public bool loose;
        }

        class Wire
        {
            public Term a;
            public Term b;
            public int color;
            public LineRenderer line;
            public Vector3[] points;
        }

        struct Req
        {
            public string a;
            public string b;
            public int color;
            public Req(string a, string b, int color) { this.a = a; this.b = b; this.color = color; }
        }

        readonly Dictionary<string, Term> terms = new Dictionary<string, Term>();
        readonly List<Term> termList = new List<Term>();
        readonly List<Wire> wires = new List<Wire>();
        readonly List<Req> required = new List<Req>();

        Camera cam;
        Transform worldRoot;
        Sprite ringSprite;
        Sprite screwSprite;
        Sprite uiCardSprite;
        Sprite uiPillSprite;
        Sprite cursorSprite;
        Material lineMaterial;
        Font uiFont;

        const float MobileBarMaxW = 1420f;
        const float MobileBarH = 260f;

        Canvas canvas;
        CanvasScaler uiScaler;
        Texture2D refTexture;
        RawImage refZoomRaw;
        RectTransform zoomRoot;
        RectTransform zframe;
        bool zoomOpen;

        RectTransform leftCardRect;
        RectTransform refCardRect;
        RectTransform wiringPanelRect;
        RectTransform resetBtnRect;
        RectTransform toastRect;
        CanvasGroup toastGroup;
        Image toastImg;
        Text toastText;
        float toastTimer;

        Text desktopProgressText;
        Text mobileProgressText;
        Text bottomBarCountText;
        Text mobileTaskStepText;
        Text mobileTaskTitleText;
        RectTransform taskCardRect;
        string lastTaskHint = "";
        string lastTaskTitle = "";

        // ---- 任务系统（对齐其他关卡：任务卡 + 步骤清单 + 用时/失误 + 结算评分）----
        const int TaskStepCount = 5;
        static readonly string[] TaskStepNums = { "①", "②", "③", "④", "⑤" };
        static readonly string[] TaskStepTitles = { "制作接头", "拧松端子", "连接导线", "复紧螺钉", "检查接线" };
        bool everLoosened;
        int taskMistakes;
        float taskTimerStart, taskTimerStop;
        bool taskTimerRunning;
        float mistakeFlash;
        int lastTaskSeconds = -1;
        int lastTaskCompleted = -1;
        int lastTaskMistakes = -1;
        readonly int[] stepRowState = { -1, -1, -1, -1, -1 };
        readonly int[] stepChipState = { -1, -1, -1, -1, -1 };
        // 桌面说明卡（手机端为左抽屉）里的步骤清单
        readonly Image[] stepRowBgs = new Image[TaskStepCount];
        readonly Image[] stepDots = new Image[TaskStepCount];
        readonly Text[] stepDotTexts = new Text[TaskStepCount];
        readonly Text[] stepLabels = new Text[TaskStepCount];
        readonly Image[] stepBars = new Image[TaskStepCount];
        Image taskProgressFill;
        Text taskTimerText, taskMistakeText, taskDoneText;
        // 手机任务卡
        Text mobileTaskStatsText;
        readonly Image[] mTaskSegs = new Image[TaskStepCount];
        // 手机进度抽屉
        Text mobileDrawerStatsText;
        readonly Image[] mStepChips = new Image[TaskStepCount];
        readonly Text[] mStepChipTexts = new Text[TaskStepCount];
        // 结算弹窗
        CanvasGroup successGroup;
        RectTransform successCardRect;
        Text resultStatsText;

        readonly List<Image> screwBtnBgs = new List<Image>();
        readonly List<Text> screwBtnTexts = new List<Text>();
        readonly List<Image> colorBtnBgs = new List<Image>();
        readonly List<Image> colorBtnBars = new List<Image>();
        Sprite uiDotSprite;
        Sprite uiRowSprite;

        // 手机四边抽屉
        bool mobileUi;
        RectTransform uiRoot;
        RectTransform topStatusRect;
        RectTransform mobileWiringRect;
        GameObject bottomTab;
        Vector2 leftClosedPos, leftOpenPos, rightClosedPos, rightOpenPos, topClosedPos, topOpenPos, bottomClosedPos, bottomOpenPos;
        float leftOff, rightOff, topOff, bottomOff;
        float leftTarget, rightTarget, topTarget, bottomTarget;
        int edgeGesture;
        Vector2 edgeStart;
        bool edgeMoved;
        int lastScreenW, lastScreenH;

        GameObject successOverlay;

        LineRenderer previewLine;
        Term wireStart;
        bool screwMode;
        int selectedColor = 0;
        bool success;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBootstrap()
        {
            // 直接从本场景开播走 AfterSceneLoad；从关卡选择器 LoadScene 进来时只会触发 sceneLoaded，
            // 所以两条路都挂上，保证无论怎么进入都会创建关卡对象。
            SceneManager.sceneLoaded -= OnSceneLoadedBootstrap;
            SceneManager.sceneLoaded += OnSceneLoadedBootstrap;
            EnsureLevel();
        }

        static void OnSceneLoadedBootstrap(Scene scene, LoadSceneMode mode)
        {
            EnsureLevel();
        }

        static void EnsureLevel()
        {
            if (SceneManager.GetActiveScene().name != TargetSceneName) return;
            if (FindAnyObjectByType<SinglePhaseWiringLevel>() != null) return;
            var go = new GameObject("SinglePhaseWiringLevel");
            go.AddComponent<SinglePhaseWiringLevel>();
        }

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

        void Start()
        {
            if (built) return;
            Build();
        }

        bool built;

        void Build()
        {
            built = true;
            cam = Camera.main;
            if (cam == null)
            {
                var cgo = new GameObject("Main Camera");
                cgo.tag = "MainCamera";
                cam = cgo.AddComponent<Camera>();
                cam.orthographic = true;
                cam.orthographicSize = 5f;
                cgo.transform.position = new Vector3(0f, 0f, -10f);
            }

            uiFont = LoadUiFont();
            lineMaterial = new Material(Shader.Find("Sprites/Default"));
            ringSprite = BuildRingSprite(128, 0.94f, 0.66f);
            screwSprite = BuildScrewSprite(64);
            uiCardSprite = BuildUiRoundedSprite(64, 20f, 24f);
            uiPillSprite = BuildUiRoundedSprite(48, 15f, 18f);
            uiDotSprite = BuildCircleSprite(64);
            uiRowSprite = BuildUiRoundedSprite(32, 10f, 12f);
            var sdTex = Resources.Load<Texture2D>("SinglePhaseWiring/screwdriver");
            if (sdTex != null)
                cursorSprite = Sprite.Create(sdTex, new Rect(0f, 0f, sdTex.width, sdTex.height), new Vector2(0.976f, 0.066f), 100f);
            refTexture = Resources.Load<Texture2D>("SinglePhaseWiring/ref_schematic");

            var rootGo = new GameObject("SinglePhaseWiring_Runtime");
            worldRoot = rootGo.transform;

            BuildRequired();
            ApplyWideLayout();
            BuildTerminals();
            BuildUi();
            RefreshAllTerms();
            UpdateColorButtons();
            UpdateScrewButton();
            UpdateProgress();
            UpdateTaskHint();
            lastScreenW = Screen.width;
            lastScreenH = Screen.height;
            ShowStatus("先制作导线接头（剥线 → 绞合 → 上锡），再拧松端子接线", InfoBg, 5f);
            OpenPrep();
        }

        // =====================================================================
        //  答案定义
        // =====================================================================
        void BuildRequired()
        {
            // 0=红L 1=蓝N 2=黄绿PE
            AddReq("IN_L", "M1", 0);
            AddReq("IN_N", "M3", 1);
            AddReq("IN_PE", "GND_ANY", 2);

            AddReq("M2", "QF1_L", 0);
            AddReq("M4", "QF1_N", 1);

            AddReq("QF1_oL", "QF2_L", 0);
            AddReq("QF1_oL", "QF3_L", 0);
            AddReq("QF1_oN", "QF2_N", 1);
            AddReq("QF1_oN", "QF3_N", 1);

            AddReq("QF2_oL", "X5_L", 0);
            AddReq("QF2_oN", "X5_N", 1);
            AddReq("GND_ANY", "X5_PE", 2);

            AddReq("QF3_oL", "S1_L", 0);
            AddReq("QF3_oL", "S3_L", 0);
            AddReq("QF3_oN", "EL_N", 1);
            AddReq("QF3_oN", "TB_N", 1);

            AddReq("S1_L1", "S2_L1", 0);
            AddReq("S1_L2", "S2_L2", 0);
            AddReq("S2_L", "EL_L", 0);
            AddReq("S3_L1", "TB_L", 0);

            AddReq("TB_L", "BAL_L", 0);
            AddReq("TB_N", "BAL_N", 1);

            AddReq("TUBE_L1", "BAL_L1", 1);
            AddReq("TUBE_L2", "BAL_L2", 1);
            AddReq("TUBE_R1", "BAL_L3", 0);
            AddReq("TUBE_R2", "BAL_L4", 0);
        }

        void AddReq(string a, string b, int color)
        {
            required.Add(new Req(a, b, color));
        }

        // 运行时兜底排版：即使场景文件还是旧坐标（未重新加载/未保存），播放时也按新排版摆放
        void ApplyWideLayout()
        {
            var pos = IsMobileUi() ? MobileLayoutPos : WideLayoutPos;
            for (int i = 0; i < WideLayoutNames.Length; i++)
            {
                var tr = FindTr(WideLayoutNames[i]);
                if (tr == null) continue;
                var p = tr.position;
                tr.position = new Vector3(pos[i].x, pos[i].y, p.z);
            }
        }

        // =====================================================================
        //  端子布置（按场景中已摆放的器件图片计算）
        // =====================================================================
        void BuildTerminals()
        {
            // 电源进线（跟在电度表左侧，随排版一起移动）
            var meter = FindTr("electric_meter_0");
            Vector3 meterCenter = meter != null ? meter.position : new Vector3(-2.25f, 2.98f, 0f);
            AddTerm("IN_L", "L进线", "电源进线 L", meterCenter + new Vector3(-2.10f, 0.84f, 0f), Vector2.zero, new Vector2(0f, -0.30f), 0.95f);
            AddTerm("IN_N", "N进线", "电源进线 N", meterCenter + new Vector3(-2.10f, 0.22f, 0f), Vector2.zero, new Vector2(0f, -0.30f), 0.95f);
            AddTerm("IN_PE", "PE进线", "电源进线 PE", meterCenter + new Vector3(-2.10f, -0.40f, 0f), Vector2.zero, new Vector2(0f, -0.30f), 0.95f);

            // 电度表 1~4 端子
            if (meter != null)
            {
                AddTerm("M1", "1", "电度表 1 端子", SpriteNorm(meter, 0.19f, 0.135f), Vector2.zero, new Vector2(0f, -0.28f), 0.86f);
                AddTerm("M2", "2", "电度表 2 端子", SpriteNorm(meter, 0.39f, 0.135f), Vector2.zero, new Vector2(0f, -0.28f), 0.86f);
                AddTerm("M3", "3", "电度表 3 端子", SpriteNorm(meter, 0.61f, 0.135f), Vector2.zero, new Vector2(0f, -0.28f), 0.86f);
                AddTerm("M4", "4", "电度表 4 端子", SpriteNorm(meter, 0.81f, 0.135f), Vector2.zero, new Vector2(0f, -0.28f), 0.86f);
            }

            // 断路器排：左=QF1，中=QF2(漏电保护器)，右=QF3
            var qf1 = FindTr("mcb_sh202_c63_2p_0");
            if (qf1 != null)
            {
                AddTerm("QF1_L", "L", "QF1 上端 L", SpriteNorm(qf1, 0.252f, 0.908f), Vector2.zero, new Vector2(0f, 0.24f), 0.95f);
                AddTerm("QF1_N", "N", "QF1 上端 N", SpriteNorm(qf1, 0.740f, 0.908f), Vector2.zero, new Vector2(0f, 0.24f), 0.95f);
                AddTerm("QF1_oL", "L", "QF1 下端 L", SpriteNorm(qf1, 0.252f, 0.101f), Vector2.zero, new Vector2(0f, -0.25f), 0.95f);
                AddTerm("QF1_oN", "N", "QF1 下端 N", SpriteNorm(qf1, 0.740f, 0.101f), Vector2.zero, new Vector2(0f, -0.25f), 0.95f);
            }
            var qf2 = FindTr("漏电保护器_AI正面_透明_0");
            if (qf2 != null)
            {
                AddTerm("QF2_L", "L", "QF2 漏电保护器上端 L", SpriteNorm(qf2, 0.205f, 0.900f), Vector2.zero, new Vector2(0f, 0.25f), 0.95f);
                AddTerm("QF2_N", "N", "QF2 漏电保护器上端 N", SpriteNorm(qf2, 0.665f, 0.900f), Vector2.zero, new Vector2(0f, 0.25f), 0.95f);
                AddTerm("QF2_oL", "L", "QF2 漏电保护器下端 L", SpriteNorm(qf2, 0.235f, 0.105f), Vector2.zero, new Vector2(0f, -0.26f), 0.95f);
                AddTerm("QF2_oN", "N", "QF2 漏电保护器下端 N", SpriteNorm(qf2, 0.655f, 0.105f), Vector2.zero, new Vector2(0f, -0.26f), 0.95f);
            }
            var qf3 = FindTr("mcb_sh202_c63_2p_0 (1)");
            if (qf3 != null)
            {
                AddTerm("QF3_L", "L", "QF3 上端 L", SpriteNorm(qf3, 0.252f, 0.908f), Vector2.zero, new Vector2(0f, 0.24f), 0.95f);
                AddTerm("QF3_N", "N", "QF3 上端 N", SpriteNorm(qf3, 0.740f, 0.908f), Vector2.zero, new Vector2(0f, 0.24f), 0.95f);
                AddTerm("QF3_oL", "L", "QF3 下端 L", SpriteNorm(qf3, 0.252f, 0.101f), Vector2.zero, new Vector2(0f, -0.25f), 0.95f);
                AddTerm("QF3_oN", "N", "QF3 下端 N", SpriteNorm(qf3, 0.740f, 0.101f), Vector2.zero, new Vector2(0f, -0.25f), 0.95f);
            }

            // 五孔插座 L / PE / N
            var socket = FindTr("插座面板_抠图_0");
            if (socket != null)
            {
                AddTerm("X5_L", "L", "X5 五孔插座 L", SpriteNorm(socket, 0.20f, 0.94f), Vector2.zero, new Vector2(0f, -0.25f), 0.9f);
                AddTerm("X5_PE", "PE", "X5 五孔插座 PE", SpriteNorm(socket, 0.50f, 0.94f), Vector2.zero, new Vector2(0f, -0.25f), 0.9f);
                AddTerm("X5_N", "N", "X5 五孔插座 N", SpriteNorm(socket, 0.80f, 0.94f), Vector2.zero, new Vector2(0f, -0.25f), 0.9f);
            }

            // 地排（左下横向端子排）
            var peBar = FindTr("接线端子排_0 (1)");
            Vector3 peCenter = peBar != null ? peBar.position : new Vector3(-7.05f, -3.8f, 0f);
            AddTerm("GND_PE1", "PE", "地排 端子1", peCenter + new Vector3(-0.56f, 0.02f, 0f), Vector2.zero, new Vector2(0f, 0.34f), 0.85f);
            AddTerm("GND_PE2", "PE", "地排 端子2", peCenter + new Vector3(0.56f, 0.02f, 0f), Vector2.zero, new Vector2(0f, 0.34f), 0.85f);

            // 开关 S1 / S2 / S3
            var s1 = FindTr("switch_front_0");
            if (s1 != null)
            {
                AddTerm("S1_L", "L", "S1 双控开关 L", SpriteNorm(s1, 0.22f, 0.94f), Vector2.zero, new Vector2(0f, -0.25f), 0.9f);
                AddTerm("S1_L1", "L1", "S1 双控开关 L1", SpriteNorm(s1, 0.50f, 0.94f), Vector2.zero, new Vector2(0f, -0.25f), 0.9f);
                AddTerm("S1_L2", "L2", "S1 双控开关 L2", SpriteNorm(s1, 0.78f, 0.94f), Vector2.zero, new Vector2(0f, -0.25f), 0.9f);
            }
            var s2 = FindTr("switch_front_0 (1)");
            if (s2 != null)
            {
                AddTerm("S2_L2", "L2", "S2 双控开关 L2", SpriteNorm(s2, 0.22f, 0.94f), Vector2.zero, new Vector2(0f, -0.25f), 0.9f);
                AddTerm("S2_L1", "L1", "S2 双控开关 L1", SpriteNorm(s2, 0.50f, 0.94f), Vector2.zero, new Vector2(0f, -0.25f), 0.9f);
                AddTerm("S2_L", "L", "S2 双控开关 L", SpriteNorm(s2, 0.78f, 0.94f), Vector2.zero, new Vector2(0f, -0.25f), 0.9f);
            }
            var s3 = FindTr("switch_front_0 (2)");
            if (s3 != null)
            {
                AddTerm("S3_L", "L", "S3 单控开关 L", SpriteNorm(s3, 0.32f, 0.94f), Vector2.zero, new Vector2(0f, -0.25f), 0.9f);
                AddTerm("S3_L1", "L1", "S3 单控开关 L1", SpriteNorm(s3, 0.68f, 0.94f), Vector2.zero, new Vector2(0f, -0.25f), 0.9f);
            }

            // EL 照明灯（灯泡）
            var bulb = FindTr("bulb_0");
            if (bulb != null)
            {
                AddTerm("EL_N", "N", "EL 照明灯 N", new Vector3(bulb.position.x - 0.28f, bulb.position.y - 0.77f, 0f), Vector2.zero, new Vector2(0f, -0.26f), 0.8f);
                AddTerm("EL_L", "L", "EL 照明灯 L", new Vector3(bulb.position.x + 0.28f, bulb.position.y - 0.77f, 0f), Vector2.zero, new Vector2(0f, -0.26f), 0.8f);
            }

            // 日光灯管左右各两针（上下拉开，方便触屏点选）
            var tube = FindTr("日光灯灯具_0");
            Vector3 tubeCenter = tube != null ? tube.position : new Vector3(3.05f, 2.22f, 0f);
            AddTerm("TUBE_L1", "1", "日光灯左端 1", tubeCenter + new Vector3(-2.30f, 0.25f, 0f), Vector2.zero, new Vector2(-0.02f, 0.31f), 0.72f);
            AddTerm("TUBE_L2", "2", "日光灯左端 2", tubeCenter + new Vector3(-2.30f, -0.25f, 0f), Vector2.zero, new Vector2(-0.02f, -0.31f), 0.72f);
            AddTerm("TUBE_R1", "3", "日光灯右端 1", tubeCenter + new Vector3(2.30f, 0.25f, 0f), Vector2.zero, new Vector2(0.02f, 0.31f), 0.72f);
            AddTerm("TUBE_R2", "4", "日光灯右端 2", tubeCenter + new Vector3(2.30f, -0.25f, 0f), Vector2.zero, new Vector2(0.02f, -0.31f), 0.72f);

            // 接线端子排（右中）：L / N 两个公共端子，每个端子允许接两根线
            var strip = FindTr("接线端子排_0");
            Vector3 stripCenter = strip != null ? strip.position : new Vector3(1.9f, -0.72f, 0f);
            AddTerm("TB_L", "L", "接线端子排 L", stripCenter + new Vector3(-0.42f, 0.02f, 0f), Vector2.zero, new Vector2(0f, 0.35f), 0.85f);
            AddTerm("TB_N", "N", "接线端子排 N", stripCenter + new Vector3(0.42f, 0.02f, 0f), Vector2.zero, new Vector2(0f, 0.35f), 0.85f);

            // 镇流器：左侧 4 个接线螺钉（1/2 接灯管左端，3/4 接灯管右端），右侧另生成 L/N 电源输入端子
            var ballast = FindTr("ballast_0");
            if (ballast != null)
            {
                // 左侧 4 个端子原本只隔 0.15，手机上无法点选，纵向拉开到 0.36；4 号标签放左侧，避免和下方端子排的 L 标签挤在一起
                AddTerm("BAL_L1", "1", "镇流器 端子1", ballast.position + new Vector3(-0.93f, 0.63f, 0f), Vector2.zero, new Vector2(0.26f, 0f), 0.58f);
                AddTerm("BAL_L2", "2", "镇流器 端子2", ballast.position + new Vector3(-0.93f, 0.21f, 0f), Vector2.zero, new Vector2(0.26f, 0f), 0.58f);
                AddTerm("BAL_L3", "3", "镇流器 端子3", ballast.position + new Vector3(-0.93f, -0.21f, 0f), Vector2.zero, new Vector2(0.26f, 0f), 0.58f);
                AddTerm("BAL_L4", "4", "镇流器 端子4", ballast.position + new Vector3(-0.93f, -0.63f, 0f), Vector2.zero, new Vector2(-0.26f, 0f), 0.58f);
                AddTerm("BAL_L", "L", "镇流器 L 输入", ballast.position + new Vector3(1.02f, 0.25f, 0f), Vector2.zero, new Vector2(0f, 0.28f), 0.72f);
                AddTerm("BAL_N", "N", "镇流器 N 输入", ballast.position + new Vector3(1.02f, -0.25f, 0f), Vector2.zero, new Vector2(0f, -0.28f), 0.72f);
            }
        }

        Transform FindTr(string name)
        {
            var go = GameObject.Find(name);
            return go != null ? go.transform : null;
        }

        Vector3 SpriteNorm(Transform t, float u, float v)
        {
            var sr = t.GetComponent<SpriteRenderer>();
            if (sr != null && sr.sprite != null)
            {
                var b = sr.sprite.bounds;
                Vector3 local = new Vector3((u - 0.5f) * b.size.x, (v - 0.5f) * b.size.y, 0f);
                Vector3 p = t.TransformPoint(local);
                p.z = 0f;
                return p;
            }
            return new Vector3(t.position.x, t.position.y, 0f);
        }

        void AddTerm(string id, string label, string display, Vector3 pos, Vector2 unused, Vector2 labelOffset, float vScale)
        {
            var t = new Term
            {
                id = id,
                label = label,
                display = display,
                pos = new Vector3(pos.x, pos.y, 0f),
                labelOffset = labelOffset,
                vScale = vScale
            };
            var go = new GameObject("T_" + id);
            go.transform.SetParent(worldRoot, false);
            go.transform.position = t.pos;
            t.go = go;

            var ringGo = new GameObject("环");
            ringGo.transform.SetParent(go.transform, false);
            t.ring = ringGo.AddComponent<SpriteRenderer>();
            t.ring.sprite = ringSprite;
            t.ring.color = new Color(0.18f, 0.44f, 0.92f, 0.95f);
            t.ring.sortingOrder = 31;

            var haloGo = new GameObject("橙圈");
            haloGo.transform.SetParent(go.transform, false);
            t.halo = haloGo.AddComponent<SpriteRenderer>();
            t.halo.sprite = ringSprite;
            t.halo.color = new Color(1f, 0.58f, 0.08f, 0.9f);
            t.halo.sortingOrder = 30;

            var screwGo = new GameObject("螺钉");
            screwGo.transform.SetParent(go.transform, false);
            t.screw = screwGo.AddComponent<SpriteRenderer>();
            t.screw.sprite = screwSprite;
            t.screw.color = new Color(0.93f, 0.95f, 0.98f, 1f);
            t.screw.sortingOrder = 33;

            var labGo = new GameObject("标签");
            labGo.transform.SetParent(go.transform, false);
            labGo.transform.localPosition = new Vector3(labelOffset.x, labelOffset.y, 0f);
            t.labelMesh = labGo.AddComponent<TextMesh>();
            t.labelMesh.font = uiFont;
            t.labelMesh.fontSize = 56;
            t.labelMesh.characterSize = 0.11f;
            t.labelMesh.anchor = TextAnchor.MiddleCenter;
            t.labelMesh.alignment = TextAlignment.Center;
            t.labelMesh.color = new Color(0.12f, 0.16f, 0.22f, 1f);
            t.labelMesh.text = label;
            var lr = labGo.GetComponent<MeshRenderer>();
            if (lr != null)
            {
                lr.sortingOrder = 36;
                if (uiFont != null) lr.sharedMaterial = uiFont.material;
            }
            labGo.transform.localScale = Vector3.one * 0.58f;

            terms[id] = t;
            termList.Add(t);
        }

        // =====================================================================
        //  输入与交互
        // =====================================================================
        void Update()
        {
            if (!built) return;
            if (cam == null) cam = Camera.main;
            if (cam == null) return;

            float dt = Time.deltaTime;
            if (Screen.width != lastScreenW || Screen.height != lastScreenH)
            {
                lastScreenW = Screen.width;
                lastScreenH = Screen.height;
                if (mobileUi) ApplyCameraFit();
            }

            Vector2 sp = PointerCompat.Screen;
            HandlePointer(sp);

            if (prepOpen)
            {
                UpdatePrep(sp, dt);
                if (cursorRig != null) cursorRig.enabled = false;
            }
            else
            {
                Vector3 wp = ScreenToWorld(sp);
                UpdateHover(wp);
                UpdateCursorRig(wp);
            }
            UpdateMobileDrawers(dt);
            UpdateToast(dt);
            UpdateTaskHint();
        }

        void HandlePointer(Vector2 sp)
        {
            if (zoomOpen)
            {
                if (PointerCompat.PressedThisFrame) CloseZoom();
                return;
            }

            if (prepOpen)
            {
                HandlePrepPointer(sp);
                return;
            }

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
                    if (refCardRect != null && refCardRect.gameObject.activeInHierarchy &&
                        RectTransformUtility.RectangleContainsScreenPoint(refCardRect, sp, null))
                    {
                        OpenZoom();
                        return;
                    }
                    if (IsPointerOverUi()) return;
                    if (AnyDrawerOpen())
                    {
                        if (InsideAnyOpenDrawer(sp)) return;
                        CloseAllDrawers();
                        TryBeginEdgeGesture(sp);
                        return;
                    }
                    if (TryBeginEdgeGesture(sp)) return;
                }
                else
                {
                    if (refCardRect != null && RectTransformUtility.RectangleContainsScreenPoint(refCardRect, sp, null))
                    {
                        OpenZoom();
                        return;
                    }
                    if (IsPointerOverUi()) return;
                }

                if (success) return;
                HandlePress(ScreenToWorld(sp));
                return;
            }

            if (PointerCompat.Held)
            {
                if (wireStart != null) UpdatePreview(ScreenToWorld(sp));
            }
            else if (PointerCompat.ReleasedThisFrame)
            {
                if (wireStart != null)
                {
                    Vector3 wp = ScreenToWorld(sp);
                    var t = NearestTerm(wp, HitRadiusNow());
                    if (t != null && t != wireStart && t.loose)
                    {
                        AddWire(wireStart, t, selectedColor);
                        wireStart = null;
                    }
                }
                HidePreview();
            }
        }

        Vector3 ScreenToWorld(Vector2 screen)
        {
            float z = Mathf.Abs(cam.transform.position.z);
            Vector3 p = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, z));
            p.z = 0f;
            return p;
        }

        bool IsPointerOverUi()
        {
            if (EventSystem.current == null) return false;
            var data = new PointerEventData(EventSystem.current);
            data.position = PointerCompat.Screen;
            data.pointerId = PointerCompat.PointerId;
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(data, hits);
            return hits.Count > 0;
        }

        Term hovered;

        float TermVisualScale()
        {
            // 手机端端子环原本放大 2 倍，相邻端子（电能表 1~4、镇流器 1~4、开关 L/L1/L2 等）间距只有 0.42~0.6，环会挤在一起；收到 1.5 倍
            return mobileUi ? 1.5f : 1f;
        }

        float HitRadiusNow()
        {
            return HitRadius * (mobileUi ? 1.9f : 1f);
        }

        float WireHitRadiusNow()
        {
            return WireHitRadius * (mobileUi ? 1.8f : 1f);
        }

        void UpdateHover(Vector3 wp)
        {
            Term nearest = NearestTerm(wp, HitRadiusNow());
            if (nearest == hovered) return;
            hovered = nearest;
            float ts = TermVisualScale();
            for (int i = 0; i < termList.Count; i++)
            {
                var t = termList[i];
                float target = BaseDiameter * t.vScale * ts * (t == hovered ? (mobileUi ? 1.1f : 1.22f) : 1f);
                t.ring.transform.localScale = Vector3.one * target;
                t.halo.transform.localScale = Vector3.one * HaloDiameter(t, t == hovered);
                t.screw.transform.localScale = Vector3.one * ((t.loose ? 0.22f : 0.15f) * t.vScale * ts) * (t == hovered ? 1.15f : 1f);
            }
        }

        void RefreshAllTerms()
        {
            for (int i = 0; i < termList.Count; i++) RefreshTerm(termList[i]);
        }

        float HaloDiameter(Term t, bool isHover)
        {
            float f = Mathf.Clamp(t.vScale / 0.88f, 0.68f, 1f);
            float ratio = mobileUi ? 1.28f : 1.75f * f;
            return BaseDiameter * t.vScale * TermVisualScale() * ratio * (isHover ? (mobileUi ? 1.06f : 1.12f) : 1f);
        }

        void RefreshTerm(Term t)
        {
            float ts = TermVisualScale();
            float d = BaseDiameter * t.vScale * ts;
            t.ring.transform.localScale = Vector3.one * d;
            t.halo.enabled = t.loose;
            t.halo.transform.localScale = Vector3.one * HaloDiameter(t, false);
            t.halo.transform.localRotation = Quaternion.identity;
            t.screw.color = t.loose ? Orange : new Color(0.93f, 0.95f, 0.98f, 1f);
            t.screw.transform.localScale = Vector3.one * ((t.loose ? 0.22f : 0.15f) * t.vScale * ts);
            t.screw.transform.localRotation = Quaternion.Euler(0f, 0f, t.loose ? -45f : 0f);
            t.halo.enabled = t.loose;
        }

        Term NearestTerm(Vector3 wp, float radius)
        {
            Term best = null;
            float bestD = radius;
            for (int i = 0; i < termList.Count; i++)
            {
                float d = Vector2.Distance(new Vector2(wp.x, wp.y), new Vector2(termList[i].pos.x, termList[i].pos.y));
                if (d < bestD)
                {
                    bestD = d;
                    best = termList[i];
                }
            }
            return best;
        }

        void HandlePress(Vector3 wp)
        {
            if (screwMode)
            {
                var t = NearestTerm(wp, HitRadiusNow());
                if (t == null)
                {
                    ShowStatus("用螺丝刀点端子上的螺钉，把它拧松", InfoBg, 2.4f);
                    return;
                }
                ToggleTermLoose(t);
                return;
            }

            var term = NearestTerm(wp, HitRadiusNow());
            if (term != null)
            {
                if (!term.loose)
                {
                    ShowStatus("「" + term.display + "」螺钉还拧着：点「螺丝刀」拧松（出现橙圈）再接线", ErrorRed, 3.2f);
                    return;
                }
                if (wireStart == null)
                {
                    wireStart = term;
                    ShowStatus("已选中「" + term.display + "」，再点/拖到另一个橙圈端子完成接线", InfoBg, 2.6f);
                }
                else if (wireStart == term)
                {
                    wireStart = null;
                    HidePreview();
                    ShowStatus("已取消起点选择", InfoBg, 1.8f);
                }
                else
                {
                    AddWire(wireStart, term, selectedColor);
                    wireStart = null;
                    HidePreview();
                }
                return;
            }

            if (wireStart != null)
            {
                wireStart = null;
                HidePreview();
                ShowStatus("已取消起点选择", InfoBg, 1.8f);
                return;
            }

            var hitWire = NearestWire(wp, WireHitRadiusNow());
            if (hitWire != null)
            {
                RemoveWire(hitWire);
            }
        }

        void ToggleTermLoose(Term t)
        {
            t.loose = !t.loose;
            RefreshTerm(t);
            if (t.loose)
            {
                everLoosened = true;
                StartTaskTimer();
                ShowStatus("螺钉已拧松（橙圈 ×）· 现在可以把导线接到「" + t.display + "」", InfoBg, 2.8f);
            }
            else
                ShowStatus("螺钉已拧紧 · 「" + t.display + "」", SuccessGreen, 2.2f);
        }

        void AddWire(Term a, Term b, int colorIdx)
        {
            if (a == null || b == null || a == b) return;
            if (!a.loose || !b.loose)
            {
                ShowStatus("只能在橙圈（螺钉已拧松）的端子上接线", ErrorRed, 2.6f);
                return;
            }
            for (int i = 0; i < wires.Count; i++)
            {
                var w = wires[i];
                if ((w.a == a && w.b == b) || (w.a == b && w.b == a))
                {
                    ShowStatus("这两个端子之间已经接过一根导线，不能重复连接", ErrorRed, 2.8f);
                    return;
                }
            }
            int ca = WireCount(a), cb = WireCount(b);
            if (ca >= 2 || cb >= 2)
            {
                ShowStatus("该端子最多接两根线，请点击已有导线移除多余的一根", ErrorRed, 3f);
                return;
            }

            var wire = new Wire { a = a, b = b, color = colorIdx };
            StartTaskTimer();
            wire.points = BuildWirePoints(a.pos, b.pos);
            var go = new GameObject("Wire");
            go.transform.SetParent(worldRoot, false);
            wire.line = go.AddComponent<LineRenderer>();
            wire.line.material = lineMaterial;
            wire.line.useWorldSpace = true;
            wire.line.positionCount = wire.points.Length;
            wire.line.SetPositions(wire.points);
            wire.line.widthMultiplier = WireWidth;
            wire.line.startWidth = WireWidth;
            wire.line.endWidth = WireWidth;
            wire.line.numCapVertices = 4;
            wire.line.numCornerVertices = 2;
            wire.line.sortingOrder = 28;
            Color wc = WirePalette[colorIdx];
            wire.line.startColor = wc;
            wire.line.endColor = wc;
            wires.Add(wire);
            UpdateProgress();
            ShowStatus("已接好一根" + ColorName[colorIdx] + "（" + a.display + " → " + b.display + "）", InfoBg, 2.4f);
        }

        int WireCount(Term t)
        {
            int c = 0;
            for (int i = 0; i < wires.Count; i++)
            {
                if (wires[i].a == t || wires[i].b == t) c++;
            }
            return c;
        }

        void RemoveWire(Wire w)
        {
            if (w == null) return;
            if (w.line != null) Destroy(w.line.gameObject);
            wires.Remove(w);
            UpdateProgress();
            ShowStatus("已移除一根" + ColorName[w.color] + "导线", InfoBg, 2f);
        }

        void ClearWires()
        {
            for (int i = 0; i < wires.Count; i++)
            {
                if (wires[i].line != null) Destroy(wires[i].line.gameObject);
            }
            wires.Clear();
            wireStart = null;
            HidePreview();
            UpdateProgress();
        }

        Wire NearestWire(Vector3 wp, float radius)
        {
            Wire best = null;
            float bestD = radius;
            Vector2 p = new Vector2(wp.x, wp.y);
            for (int i = 0; i < wires.Count; i++)
            {
                var pts = wires[i].points;
                if (pts == null) continue;
                for (int k = 0; k < pts.Length - 1; k++)
                {
                    Vector2 a = pts[k], b = pts[k + 1];
                    float d = DistPointSeg(p, a, b);
                    if (d < bestD)
                    {
                        bestD = d;
                        best = wires[i];
                    }
                }
            }
            return best;
        }

        static float DistPointSeg(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float len = ab.sqrMagnitude;
            if (len < 1e-6f) return Vector2.Distance(p, a);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len);
            return Vector2.Distance(p, a + ab * t);
        }

        Vector3[] BuildWirePoints(Vector3 a, Vector3 b)
        {
            const int n = 28;
            var pts = new Vector3[n];
            float dist = Vector3.Distance(a, b);
            float sag = Mathf.Clamp(0.16f + dist * 0.10f, 0.18f, 0.68f);
            Vector3 p0 = a;
            Vector3 p3 = b;
            Vector3 p1 = a + new Vector3(0f, -sag, 0f);
            Vector3 p2 = b + new Vector3(0f, -sag * 0.85f, 0f);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)(n - 1);
                float u = 1f - t;
                Vector3 p = u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * p3;
                p.z = 0f;
                pts[i] = p;
            }
            return pts;
        }

        void UpdatePreview(Vector3 wp)
        {
            if (wireStart == null) { HidePreview(); return; }
            if (previewLine == null)
            {
                var go = new GameObject("WirePreview");
                go.transform.SetParent(worldRoot, false);
                previewLine = go.AddComponent<LineRenderer>();
                previewLine.material = lineMaterial;
                previewLine.useWorldSpace = true;
                previewLine.numCapVertices = 4;
                previewLine.sortingOrder = 29;
            }
            Vector3 end = wp;
            var over = NearestTerm(wp, HitRadiusNow());
            if (over != null && over != wireStart && over.loose) end = over.pos;
            var pts = BuildWirePoints(wireStart.pos, end);
            previewLine.widthMultiplier = WireWidth * 0.85f;
            previewLine.startWidth = WireWidth * 0.85f;
            previewLine.endWidth = WireWidth * 0.85f;
            previewLine.positionCount = pts.Length;
            previewLine.SetPositions(pts);
            Color c = WirePalette[Mathf.Clamp(selectedColor, 0, WirePalette.Length - 1)];
            c.a = 0.72f;
            previewLine.startColor = c;
            previewLine.endColor = c;
            previewLine.enabled = true;
        }

        void HidePreview()
        {
            if (previewLine != null) previewLine.enabled = false;
        }

        // =====================================================================
        //  校验 / 重置 / 成功
        // =====================================================================
        void CheckWiring()
        {
            if (!prepDone)
            {
                AddMistake();
                ShowStatus("还没制作导线接头：先点「制作接头」完成剥线、绞合、上锡", ErrorRed, 4f);
                return;
            }
            if (wires.Count == 0)
            {
                AddMistake();
                ShowStatus("还没有接任何导线：先点「螺丝刀」拧松螺钉，再选颜色接线", ErrorRed, 3.2f);
                return;
            }

            var used = new bool[wires.Count];
            int missing = 0;
            int wrongColor = 0;

            for (int i = 0; i < required.Count; i++)
            {
                var r = required[i];
                int idx = FindWireIndex(r, used);
                if (idx < 0)
                {
                    missing++;
                }
                else
                {
                    used[idx] = true;
                    if (wires[idx].color != r.color) wrongColor++;
                }
            }

            int extra = 0;
            for (int i = 0; i < used.Length; i++)
            {
                if (!used[i]) extra++;
            }

            if (missing > 0)
            {
                AddMistake();
                ShowStatus("接线还不完整：还差 " + missing + " 根导线，请对照参考图和答案继续接线", ErrorRed, 4f);
                return;
            }
            if (wrongColor > 0)
            {
                AddMistake();
                ShowStatus("有 " + wrongColor + " 根导线颜色不对，请对照答案检查导线颜色", ErrorRed, 4f);
                return;
            }
            if (extra > 0)
            {
                AddMistake();
                ShowStatus("有 " + extra + " 根多余导线，请点击多余导线将其移除", ErrorRed, 4f);
                return;
            }

            int looseWithWire = 0;
            for (int i = 0; i < termList.Count; i++)
            {
                var t = termList[i];
                if (t.loose && WireCount(t) > 0) looseWithWire++;
            }
            if (looseWithWire > 0)
            {
                AddMistake();
                ShowStatus("还有 " + looseWithWire + " 个接线端子没有拧紧，点「螺丝刀」把螺钉复紧后再检查", ErrorRed, 4f);
                return;
            }

            ShowSuccess();
        }

        int FindWireIndex(Req r, bool[] used)
        {
            for (int i = 0; i < wires.Count; i++)
            {
                if (used[i]) continue;
                var w = wires[i];
                if (r.a == "GND_ANY")
                {
                    if (w.b.id == r.b && IsGnd(w.a)) return i;
                    if (w.a.id == r.b && IsGnd(w.b)) return i;
                }
                else if (r.b == "GND_ANY")
                {
                    if (w.a.id == r.a && IsGnd(w.b)) return i;
                    if (w.b.id == r.a && IsGnd(w.a)) return i;
                }
                else
                {
                    if ((w.a.id == r.a && w.b.id == r.b) || (w.a.id == r.b && w.b.id == r.a)) return i;
                }
            }
            return -1;
        }

        static bool IsGnd(Term t)
        {
            return t != null && (t.id == "GND_PE1" || t.id == "GND_PE2");
        }

        void ResetLevel()
        {
            success = false;
            everLoosened = false;
            taskMistakes = 0;
            taskTimerRunning = false;
            taskTimerStart = 0f;
            taskTimerStop = 0f;
            mistakeFlash = 0f;
            lastTaskSeconds = -1;
            lastTaskCompleted = -1;
            lastTaskMistakes = -1;
            lastTaskTitle = "";
            lastTaskHint = "";
            for (int i = 0; i < TaskStepCount; i++)
            {
                stepRowState[i] = -1;
                stepChipState[i] = -1;
            }
            if (taskMistakeText != null) taskMistakeText.rectTransform.localScale = Vector3.one;
            if (successOverlay != null) successOverlay.SetActive(false);
            ResetPrep();
            ClearWires();
            for (int i = 0; i < termList.Count; i++)
            {
                termList[i].loose = false;
                RefreshTerm(termList[i]);
            }
            screwMode = false;
            selectedColor = 0;
            UpdateScrewButton();
            UpdateColorButtons();
            UpdateProgress();
            UpdateTaskHint();
            ShowStatus("已重置：先点「制作接头」完成剥线、绞合、上锡", InfoBg, 2.8f);
            OpenPrep();
        }

        int TaskScore(int seconds)
        {
            return Mathf.Clamp(100 - taskMistakes * 10 - Mathf.Max(0, (seconds - 180) / 15) * 2, 0, 100);
        }

        void ShowSuccess()
        {
            success = true;
            if (taskTimerRunning && taskTimerStop <= 0f) taskTimerStop = Time.unscaledTime;
            wireStart = null;
            HidePreview();
            ShowStatus("校验通过：接线正确！全部导线颜色正确、端子螺钉已拧紧", SuccessGreen, 5f);
            if (successOverlay == null)
            {
                successOverlay = BuildSuccessOverlay();
            }
            int seconds = TaskElapsedSeconds();
            if (resultStatsText != null)
                resultStatsText.text = "用时 " + TaskClock(seconds) + "　　失误 " + taskMistakes + " 次　　评分 " + TaskScore(seconds);
            successOverlay.SetActive(true);
            successOverlay.transform.SetAsLastSibling();
            if (successGroup != null) successGroup.alpha = 0f;
            if (successCardRect != null) successCardRect.localScale = Vector3.one * 0.94f;
            StartCoroutine(PlaySuccessAnim());
        }

        IEnumerator PlaySuccessAnim()
        {
            float t = 0f;
            while (t < 0.22f && success)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / 0.22f);
                if (successGroup != null) successGroup.alpha = k;
                if (successCardRect != null) successCardRect.localScale = Vector3.one * Mathf.Lerp(0.94f, 1f, k);
                yield return null;
            }
            if (!success) yield break;
            if (successGroup != null) successGroup.alpha = 1f;
            if (successCardRect != null) successCardRect.localScale = Vector3.one;
        }

        void UpdateProgress()
        {
            string txt = "已接导线 " + wires.Count + " / " + required.Count;
            if (desktopProgressText != null) desktopProgressText.text = txt;
            if (mobileProgressText != null) mobileProgressText.text = txt;
            if (bottomBarCountText != null) bottomBarCountText.text = "已接 " + wires.Count + " / " + required.Count;
        }

        // =====================================================================
        //  UI
        // =====================================================================
        static Font LoadUiFont()
        {
            Font f = Resources.Load<Font>("ClimbPoleFont");
            if (f == null) f = Resources.Load<Font>("ClimbPole/Font");
            if (f == null) f = Resources.Load<Font>("Scene4ChineseFont");
            if (f == null)
            {
                string[] names = { "Microsoft YaHei UI", "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "Source Han Sans SC", "Arial Unicode MS", "Arial" };
                f = Font.CreateDynamicFontFromOSFont(names, 40);
            }
            if (f == null) f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return f;
        }

        static RectTransform MakeNode(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        RectTransform MakeCard(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color fill)
        {
            var rt = MakeNode(parent, name, anchor, pivot, pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = uiCardSprite;
            img.type = Image.Type.Sliced;
            img.color = fill;
            img.raycastTarget = true;
            return rt;
        }

        Text MakeLabel(Transform parent, string name, string text, int size, Color color, TextAnchor align, bool bold,
            Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 box)
        {
            var rt = MakeNode(parent, name, anchor, pivot, pos, box);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = uiFont;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = true;
            t.raycastTarget = false;
            t.lineSpacing = 1.25f;
            return t;
        }

        RectTransform MakeButton(Transform parent, string name, string text, Vector2 anchor, Vector2 pivot,
            Vector2 pos, Vector2 size, Color bg, Color fg, UnityAction onClick)
        {
            var rt = MakeNode(parent, name, anchor, pivot, pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = uiPillSprite;
            img.type = Image.Type.Sliced;
            img.color = bg;
            img.raycastTarget = true;
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            var cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(0.93f, 0.96f, 1f, 1f);
            cb.pressedColor = new Color(0.82f, 0.88f, 0.97f, 1f);
            cb.selectedColor = Color.white;
            cb.fadeDuration = 0.08f;
            btn.colors = cb;
            btn.onClick.AddListener(onClick);
            MakeLabel(rt, "文字", text, 23, fg, TextAnchor.MiddleCenter, true,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
            return rt;
        }

        static Color Hex(string hex)
        {
            Color c;
            if (!ColorUtility.TryParseHtmlString(hex, out c)) return Color.white;
            return c;
        }

        static float CanvasScaleState()
        {
            return Mathf.Max(0.01f, Mathf.Sqrt((Screen.width / 1920f) * (Screen.height / 1080f)));
        }

        Image MakeImage(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color color, bool rounded = false)
        {
            var rt = MakeNode(parent, name, anchor, pivot, pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            if (rounded)
            {
                img.sprite = uiPillSprite;
                img.type = Image.Type.Sliced;
            }
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        void StyleButtonColors(Button btn)
        {
            var cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(0.93f, 0.96f, 1f, 1f);
            cb.pressedColor = new Color(0.82f, 0.88f, 0.97f, 1f);
            cb.selectedColor = Color.white;
            cb.fadeDuration = 0.08f;
            btn.colors = cb;
        }

        RectTransform MakeButtonSized(Transform parent, string name, string text, Vector2 anchor, Vector2 pivot,
            Vector2 pos, Vector2 size, Color bg, Color fg, UnityAction onClick, int fontSize)
        {
            var rt = MakeNode(parent, name, anchor, pivot, pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = uiPillSprite;
            img.type = Image.Type.Sliced;
            img.color = bg;
            img.raycastTarget = true;
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            StyleButtonColors(btn);
            btn.onClick.AddListener(onClick);
            MakeLabel(rt, "文字", text, fontSize, fg, TextAnchor.MiddleCenter, true,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
            return rt;
        }

        RectTransform MakeColorButton(Transform parent, int idx, Vector2 pos, Vector2 size, int fontSize, float swatch)
        {
            var rt = MakeNode(parent, "颜色" + idx, new Vector2(0f, 1f), new Vector2(0f, 1f), pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = uiPillSprite;
            img.type = Image.Type.Sliced;
            img.color = Hex("#F2F5F9");
            img.raycastTarget = true;
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            StyleButtonColors(btn);
            btn.onClick.AddListener(() => OnSelectColor(idx));

            var sw = MakeImage(rt, "色块", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(swatch, swatch), WirePalette[idx]);
            var dot = sw.GetComponent<Image>();
            dot.sprite = uiDotSprite;
            dot.color = WirePalette[idx];
            MakeLabel(rt, "名称", ColorShort[idx], fontSize, DarkText, TextAnchor.MiddleLeft, true,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f + swatch + 8f, 0f),
                new Vector2(size.x - 10f - swatch - 14f, size.y));
            var bar = MakeImage(rt, "选中条", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(2f, 0f),
                new Vector2(4f, size.y - 14f), Hex("#2563EB"));
            bar.enabled = false;
            colorBtnBgs.Add(img);
            colorBtnBars.Add(bar);
            return rt;
        }

        bool IsMobileUi()
        {
            if (MobileAdapt.IsMobile) return true;
            if (Touchscreen.current != null) return true;
            float aspect = Screen.width / Mathf.Max(1f, (float)Screen.height);
            return aspect >= 1.8f;
        }

        void BuildUi()
        {
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                es.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }

            var go = new GameObject("SinglePhaseWiringUI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(transform, false);
            canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            uiScaler = go.GetComponent<CanvasScaler>();
            uiScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            uiScaler.referenceResolution = new Vector2(1920f, 1080f);
            uiScaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            uiScaler.matchWidthOrHeight = 0.5f;
            Transform root = go.transform;
            uiRoot = (RectTransform)root;

            // ---------- 左上说明卡（样式对齐 PowerBox） ----------
            var left = MakeCard(root, "说明卡", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(32f, -32f), new Vector2(392f, 436f), new Color(1f, 1f, 1f, 0.96f));
            leftCardRect = left;
            MakeLabel(left, "标题", "单相电度表带照明设备接线", 26, DarkText, TextAnchor.MiddleLeft, true,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -14f), new Vector2(348f, 38f));
            MakeImage(left, "分隔线", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -60f), new Vector2(348f, 1.5f), Hex("#E3E8EF"));
            BuildDesktopTaskSteps(left);
            desktopProgressText = MakeLabel(left, "进度", "已接导线 0 / 26", 21, AccentBlue, TextAnchor.MiddleLeft, true,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(22f, 16f), new Vector2(226f, 36f));
            var resetRt = MakeButtonSized(left, "重置按钮", "重置", new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-16f, 12f), new Vector2(108f, 46f), Hex("#EEF2F7"), Hex("#334155"), ResetLevel, 20);
            resetBtnRect = resetRt;

            // ---------- 右上参考图卡 ----------
            var refCard = MakeCard(root, "参考图卡", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -28f), new Vector2(300f, 296f), new Color(1f, 1f, 1f, 0.96f));
            refCardRect = refCard;
            MakeLabel(refCard, "标题", "参考图", 24, DarkText, TextAnchor.MiddleLeft, true,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -10f), new Vector2(130f, 34f));
            MakeLabel(refCard, "放大提示", "点击放大", 16, Hex("#2563EB"), TextAnchor.MiddleRight, true,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -14f), new Vector2(130f, 26f));
            var frame = MakeImage(refCard, "图框", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, -48f), new Vector2(272f, 204f), Hex("#D5DCE5"));
            var raw = MakeRefImage(frame.rectTransform, "参考图", new Vector2(266f, 198f));
            raw.raycastTarget = false;
            raw.color = refTexture != null ? Color.white : new Color(0.9f, 0.9f, 0.9f, 1f);
            MakeLabel(refCard, "说明", "点击图片可放大查看", 15, Hex("#667085"), TextAnchor.MiddleLeft, false,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -258f), new Vector2(268f, 26f));

            // ---------- 顶部居中提示条（淡入淡出） ----------
            toastRect = MakeNode(root, "提示条", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(680f, 56f));
            toastImg = toastRect.gameObject.AddComponent<Image>();
            toastImg.sprite = uiPillSprite;
            toastImg.type = Image.Type.Sliced;
            toastImg.color = InfoBg;
            toastImg.raycastTarget = false;
            toastGroup = toastRect.gameObject.AddComponent<CanvasGroup>();
            toastGroup.alpha = 0f;
            toastGroup.blocksRaycasts = false;
            toastGroup.interactable = false;
            toastText = MakeLabel(toastRect, "文字", "", 21, Color.white, TextAnchor.MiddleCenter, true,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(660f, 56f));

            // ---------- 桌面：右侧接线面板（参考图卡下方） ----------
            BuildDesktopWiringPanel(root);

            // ---------- 常驻返回选关（左下角，桌面/手机布局通用；放在放大层/抽屉层之前，面板打开时让位） ----------
            MakeButtonSized(root, "返回选关", "返回选关", new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(20f, 20f), new Vector2(170f, 52f), SuccessGreen, Color.white,
                LevelExit.ToLevelSelect, 24);

            // ---------- 手机：全屏 + 四边抽屉 ----------
            if (IsMobileUi()) SetupMobileLayout(root);

            // ---------- 参考图放大层 ----------
            BuildZoomOverlay(root);
            if (mobileUi) ApplyCameraFit();
        }

        void BuildDesktopWiringPanel(Transform root)
        {
            var card = MakeCard(root, "接线面板", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -336f), new Vector2(300f, 312f), new Color(1f, 1f, 1f, 0.96f));
            wiringPanelRect = card;
            MakeLabel(card, "标题", "接线", 24, DarkText, TextAnchor.MiddleLeft, true,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -10f), new Vector2(90f, 32f));
            MakeLabel(card, "图例", "橙圈 × ＝ 已拧松可接线", 15, Hex("#B45309"), TextAnchor.MiddleRight, true,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -14f), new Vector2(200f, 24f));

            for (int i = 0; i < WirePalette.Length; i++)
            {
                int col = i % 2;
                int row = i / 2;
                bool lastWide = (WirePalette.Length % 2 == 1) && i == WirePalette.Length - 1;
                float bx = 14f + (lastWide ? 0f : col * 138f);
                float bw = lastWide ? 272f : 130f;
                MakeColorButton(card, i, new Vector2(bx, -52f - row * 60f), new Vector2(bw, 54f), 17, 22f);
            }

            var prepRt = MakeButtonSized(card, "制作接头", "制作接头", new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(14f, -174f), new Vector2(130f, 50f), Hex("#F2F5F9"), Hex("#1F2A37"), OpenPrep, 19);
            prepEntryBgs.Add(prepRt.GetComponent<Image>());
            prepEntryTexts.Add(prepRt.Find("文字").GetComponent<Text>());
            var sdRt = MakeButtonSized(card, "螺丝刀", "螺丝刀", new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(154f, -174f), new Vector2(132f, 50f), Hex("#F2F5F9"), Hex("#1F2A37"), ToggleScrewMode, 19);
            screwBtnBgs.Add(sdRt.GetComponent<Image>());
            screwBtnTexts.Add(sdRt.Find("文字").GetComponent<Text>());
            MakeButtonSized(card, "检查接线", "检查接线", new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(14f, -234f), new Vector2(272f, 54f), SuccessGreen, Color.white, CheckWiring, 23);
        }

        // =====================================================================
        //  手机布局：全屏 + 四边抽屉（左说明 / 右参考 / 上进度 / 下接线）
        // =====================================================================
        void SetupMobileLayout(Transform root)
        {
            mobileUi = true;

            var mr = MakeNode(root, "手机抽屉层", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1920f, 1080f));
            mr.anchorMin = Vector2.zero;
            mr.anchorMax = Vector2.one;
            mr.offsetMin = Vector2.zero;
            mr.offsetMax = Vector2.zero;

            float scale = CanvasScaleState();
            float canvasW = Screen.width / scale;
            float insL = MobileAdapt.InsetLeft / scale;
            float insR = MobileAdapt.InsetRight / scale;
            float insT = (Screen.height - MobileAdapt.SafeArea.yMax) / scale;
            float insB = MobileAdapt.SafeArea.yMin / scale;

            // 左说明卡 → 左抽屉
            leftCardRect.SetParent(mr, false);
            leftClosedPos = new Vector2(-392f - 24f - insL, -32f - insT);
            leftOpenPos = new Vector2(24f + insL, -32f - insT);
            leftCardRect.anchoredPosition = leftClosedPos;
            leftCardRect.gameObject.SetActive(false);

            if (desktopProgressText != null) desktopProgressText.gameObject.SetActive(false);
            if (resetBtnRect != null) resetBtnRect.gameObject.SetActive(false);
            if (wiringPanelRect != null) wiringPanelRect.gameObject.SetActive(false);

            // 右参考图卡 → 右抽屉
            refCardRect.SetParent(mr, false);
            rightClosedPos = new Vector2(300f + 24f + insR, -28f - insT);
            rightOpenPos = new Vector2(-24f - insR, -28f - insT);
            refCardRect.anchoredPosition = rightClosedPos;
            refCardRect.gameObject.SetActive(false);

            BuildMobileTaskCard(mr, insL, insT);
            BuildMobileTopDrawer(mr, insT, canvasW);
            BuildMobileWiringBar(mr, insB, canvasW);
            BuildMobileTabs(mr, insL, insR, insT, insB);

            if (toastRect != null) toastRect.anchoredPosition = new Vector2(0f, -54f - insT);

            leftOff = rightOff = topOff = 0f;
            leftTarget = rightTarget = topTarget = 0f;
            bottomOff = 1f;
            bottomTarget = 1f;
            edgeGesture = 0;
            if (bottomTab != null) bottomTab.SetActive(false);
            ApplyMobileDrawers();
        }

        void BuildMobileTaskCard(Transform parent, float insL, float insT)
        {
            var card = MakeCard(parent, "任务卡", new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(8f + insL, -6f - insT), new Vector2(240f, 158f), new Color(1f, 1f, 1f, 0.96f));
            taskCardRect = card;
            card.SetAsFirstSibling();
            MakeImage(card, "色条", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(11f, -10f), new Vector2(5f, 26f), Hex("#2563EB"));
            mobileTaskTitleText = MakeLabel(card, "标题", "① 拧松端子", 22, DarkText, TextAnchor.MiddleLeft, true,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -5f), new Vector2(212f, 30f));
            mobileTaskStepText = MakeLabel(card, "当前任务", "", 20, Hex("#1F2A37"), TextAnchor.UpperLeft, true,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -34f), new Vector2(218f, 82f));
            mobileTaskStatsText = MakeLabel(card, "统计", "用时 00:00 · 失误 0", 15, Hex("#667085"), TextAnchor.MiddleLeft, false,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -116f), new Vector2(218f, 22f));
            float segGap = 4f;
            float segW = (240f - 24f - (TaskStepCount - 1) * segGap) / TaskStepCount;
            for (int i = 0; i < TaskStepCount; i++)
            {
                mTaskSegs[i] = MakeImage(card, "步骤段" + (i + 1), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(12f + i * (segW + segGap), -144f), new Vector2(segW, 6f), Hex("#DCE3EC"), true);
            }
        }

        void BuildMobileTopDrawer(Transform parent, float insT, float canvasW)
        {
            float w = Mathf.Min(600f, Mathf.Max(360f, canvasW - 24f));
            var card = MakeCard(parent, "手机进度抽屉", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -16f - insT), new Vector2(w, 272f), new Color(1f, 1f, 1f, 0.97f));
            topStatusRect = card;
            topClosedPos = new Vector2(0f, 272f + 24f + insT);
            topOpenPos = new Vector2(0f, -24f - insT);
            card.anchoredPosition = topClosedPos;
            card.gameObject.SetActive(false);

            MakeLabel(card, "标题", "进度", 22, DarkText, TextAnchor.MiddleLeft, true,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -12f), new Vector2(100f, 32f));
            mobileProgressText = MakeLabel(card, "进度值", "已接导线 0 / 26", 30, AccentBlue, TextAnchor.MiddleLeft, true,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -42f), new Vector2(w - 48f, 40f));
            MakeLabel(card, "提示", "四条边往里滑，也可点边上把手", 15, Hex("#98A2B3"), TextAnchor.MiddleRight, false,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -12f), new Vector2(300f, 28f));

            float chipGap = 10f;
            float cw = (w - 48f - chipGap * (TaskStepCount - 1)) / TaskStepCount;
            int cf = cw < 100f ? 13 : (cw < 122f ? 15 : 19);
            for (int i = 0; i < TaskStepCount; i++)
            {
                var chip = MakeNode(card, "步骤" + (i + 1), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(24f + i * (cw + chipGap), -88f), new Vector2(cw, 54f));
                var img = chip.gameObject.AddComponent<Image>();
                img.sprite = uiPillSprite;
                img.type = Image.Type.Sliced;
                img.color = Hex("#F2F5F9");
                img.raycastTarget = false;
                mStepChips[i] = img;
                mStepChipTexts[i] = MakeLabel(chip, "文字", TaskStepNums[i] + " " + TaskStepTitles[i], cf, Hex("#667085"), TextAnchor.MiddleCenter, false,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(cw, 54f));
            }

            mobileDrawerStatsText = MakeLabel(card, "统计", "用时 00:00　　失误 0　　完成 0 / 5", 20, Hex("#475467"), TextAnchor.MiddleLeft, false,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -156f), new Vector2(w - 48f, 34f));

            MakeButtonSized(card, "手机重置", "重置", new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(24f, -200f), new Vector2(160f, 50f), Hex("#EEF2F7"), Hex("#334155"), ResetLevel, 24);
            MakeButtonSized(card, "手机全屏", "全屏", new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(198f, -200f), new Vector2(160f, 50f), Hex("#E8F0FE"), Hex("#2563EB"), ToggleFullscreen, 24);
        }

        void BuildMobileWiringBar(Transform parent, float insB, float canvasW)
        {
            float barW = Mathf.Min(MobileBarMaxW, Mathf.Max(860f, canvasW - 24f));
            float barH = MobileBarH;
            var card = MakeCard(parent, "手机接线条", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 16f + insB), new Vector2(barW, barH), new Color(1f, 1f, 1f, 0.98f));
            mobileWiringRect = card;
            bottomOpenPos = new Vector2(0f, 16f + insB);
            bottomClosedPos = new Vector2(0f, -barH - 16f - insB);
            card.anchoredPosition = bottomClosedPos;
            card.gameObject.SetActive(false);

            bool narrow = barW < 1150f;
            MakeLabel(card, "标题", "接线", narrow ? 26 : 30, DarkText, TextAnchor.MiddleLeft, true,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -8f), new Vector2(130f, 44f));
            MakeLabel(card, "图例", "<color=#B45309>橙圈 × ＝ 已拧松可接线</color>　｜　蓝圈灰十字 ＝ 未拧松",
                narrow ? 17 : 22, Hex("#667085"), TextAnchor.MiddleLeft, true,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(116f, -8f), new Vector2(barW - 146f, 44f));

            const float pad = 20f;
            const float gap = 10f;
            int colorCount = WirePalette.Length;
            float cw = (barW - pad * 2f - gap * (colorCount - 1)) / colorCount;
            int cf = cw < 185f ? 18 : 24;
            float sw = cw < 185f ? 26f : 34f;
            for (int i = 0; i < WirePalette.Length; i++)
            {
                MakeColorButton(card, i, new Vector2(pad + i * (cw + gap), -50f), new Vector2(cw, 74f), cf, sw);
            }

            float rowY = -134f;
            float countW = barW * 0.15f;
            bottomBarCountText = MakeLabel(card, "数量", "已接 0 / 26", narrow ? 20 : 24, Hex("#667085"), TextAnchor.MiddleLeft, false,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(pad, rowY - 14f), new Vector2(countW, 48f));
            float bx = pad + countW + 10f;
            float bw = (barW - bx - pad - gap * 3f) / 4f;
            int bf = narrow ? 20 : 26;
            var prepRt = MakeButtonSized(card, "制作接头", "制作接头", new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(bx, rowY), new Vector2(bw, 76f), Hex("#F2F5F9"), Hex("#1F2A37"), OpenPrep, bf);
            prepEntryBgs.Add(prepRt.GetComponent<Image>());
            prepEntryTexts.Add(prepRt.Find("文字").GetComponent<Text>());
            var sdRt = MakeButtonSized(card, "螺丝刀", "螺丝刀 · 拧松", new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(bx + (bw + gap), rowY), new Vector2(bw, 76f), Hex("#F2F5F9"), Hex("#1F2A37"), ToggleScrewMode, bf);
            screwBtnBgs.Add(sdRt.GetComponent<Image>());
            screwBtnTexts.Add(sdRt.Find("文字").GetComponent<Text>());
            MakeButtonSized(card, "检查接线", "检查接线", new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(bx + (bw + gap) * 2f, rowY), new Vector2(bw, 76f), Hex("#16A34A"), Color.white, CheckWiring, bf);
            MakeButtonSized(card, "重置", "重置", new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(bx + (bw + gap) * 3f, rowY), new Vector2(bw, 76f), Hex("#EEF2F7"), Hex("#334155"), ResetLevel, bf);
        }

        void BuildMobileTabs(Transform parent, float insL, float insR, float insT, float insB)
        {
            MakeMobileTab(parent, "左把手", "说明", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(4f + insL, 0f), new Vector2(64f, 92f), 1);
            MakeMobileTab(parent, "右把手", "参考", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-4f - insR, 0f), new Vector2(64f, 92f), 2);
            MakeMobileTab(parent, "上把手", "进度", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -2f - insT), new Vector2(120f, 38f), 4);
            bottomTab = MakeMobileTab(parent, "下把手", "接线", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 2f + insB), new Vector2(120f, 44f), 3);
        }

        GameObject MakeMobileTab(Transform parent, string name, string text, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, int which)
        {
            var rt = MakeNode(parent, name, anchor, pivot, pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = uiPillSprite;
            img.type = Image.Type.Sliced;
            img.color = new Color(0.94f, 0.97f, 1f, 0.95f);
            img.raycastTarget = true;
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            StyleButtonColors(btn);
            btn.onClick.AddListener(() => OpenDrawer(which));
            MakeLabel(rt, "文字", text, 18, Hex("#2563EB"), TextAnchor.MiddleCenter, true,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
            return rt.gameObject;
        }

        void ToggleFullscreen()
        {
            Screen.fullScreen = !Screen.fullScreen;
            ShowStatus(Screen.fullScreen ? "已进入全屏" : "已退出全屏", InfoBg, 2f);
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
            if (bottomOff < 0.1f && screen.y < best) { best = screen.y; g = 3; }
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
            float s = canvas != null ? Mathf.Max(0.01f, canvas.scaleFactor) : 1f;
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
                case 1:
                    leftTarget = 1f;
                    leftCardRect.gameObject.SetActive(true);
                    break;
                case 2:
                    rightTarget = 1f;
                    refCardRect.gameObject.SetActive(true);
                    break;
                case 3:
                    bottomTarget = 1f;
                    mobileWiringRect.gameObject.SetActive(true);
                    break;
                case 4:
                    topTarget = 1f;
                    topStatusRect.gameObject.SetActive(true);
                    break;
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
            ApplyCameraFit();
            if (taskCardRect != null)
            {
                bool showTask = leftTarget <= 0.5f && leftOff < 0.02f;
                if (taskCardRect.gameObject.activeSelf != showTask) taskCardRect.gameObject.SetActive(showTask);
            }
            if (bottomTab != null)
            {
                bool showTab = bottomOff < 0.9f;
                if (bottomTab.activeSelf != showTab) bottomTab.SetActive(showTab);
            }
        }

        void ApplyMobileDrawers()
        {
            ApplyMobileDrawer(leftCardRect, leftClosedPos, leftOpenPos, leftOff, leftTarget > 0.5f || edgeGesture == 1);
            ApplyMobileDrawer(refCardRect, rightClosedPos, rightOpenPos, rightOff, rightTarget > 0.5f || edgeGesture == 2);
            ApplyMobileDrawer(topStatusRect, topClosedPos, topOpenPos, topOff, topTarget > 0.5f || edgeGesture == 4);
            ApplyMobileDrawer(mobileWiringRect, bottomClosedPos, bottomOpenPos, bottomOff, true);
        }

        void ApplyMobileDrawer(RectTransform rt, Vector2 closed, Vector2 open, float t, bool keepActive)
        {
            if (rt == null) return;
            bool want = keepActive || t > 0.001f;
            if (rt.gameObject.activeSelf != want) rt.gameObject.SetActive(want);
            if (want) rt.anchoredPosition = Vector2.LerpUnclamped(closed, open, t);
        }

        // =====================================================================
        //  参考图显示 / 放大 / 提示条 / 任务提示 / 相机适配
        // =====================================================================
        RawImage MakeRefImage(RectTransform frame, string name, Vector2 maxSize)
        {
            var rt = MakeNode(frame, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, maxSize);
            var raw = rt.gameObject.AddComponent<RawImage>();
            raw.texture = refTexture;
            raw.raycastTarget = false;
            FitRawImage(raw, maxSize);
            return raw;
        }

        void FitRawImage(RawImage raw, Vector2 maxSize)
        {
            if (raw == null) return;
            if (refTexture != null && refTexture.width > 0 && refTexture.height > 0)
            {
                float sc = Mathf.Min(maxSize.x / refTexture.width, maxSize.y / refTexture.height);
                raw.rectTransform.sizeDelta = new Vector2(refTexture.width * sc, refTexture.height * sc);
            }
            else
            {
                raw.rectTransform.sizeDelta = maxSize;
            }
        }

        void BuildZoomOverlay(Transform root)
        {
            zoomRoot = MakeNode(root, "参考图放大层", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1920f, 1080f));
            zoomRoot.anchorMin = Vector2.zero;
            zoomRoot.anchorMax = Vector2.one;
            zoomRoot.offsetMin = Vector2.zero;
            zoomRoot.offsetMax = Vector2.zero;
            var dim = zoomRoot.gameObject.AddComponent<Image>();
            dim.color = new Color(0.04f, 0.07f, 0.11f, 0.78f);
            dim.raycastTarget = true;

            var zoomCard = MakeCard(zoomRoot, "放大卡", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1920f, 1080f), new Color(1f, 1f, 1f, 0.99f));
            zoomCard.anchorMin = Vector2.zero;
            zoomCard.anchorMax = Vector2.one;
            zoomCard.offsetMin = Vector2.zero;
            zoomCard.offsetMax = Vector2.zero;
            MakeLabel(zoomCard, "标题", "参考接线图 · 点击任意处关闭", 28, DarkText, TextAnchor.MiddleCenter, true,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(960f, 38f));
            zframe = MakeNode(zoomCard, "图框", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -24f), new Vector2(1600f, 900f));
            var zbg = zframe.gameObject.AddComponent<Image>();
            zbg.color = Color.white;
            zbg.raycastTarget = false;
            refZoomRaw = MakeRefImage(zframe, "照片", new Vector2(1560f, 860f));
            refZoomRaw.raycastTarget = false;
            zoomRoot.gameObject.SetActive(false);
        }

        void OpenZoom()
        {
            if (zoomRoot == null || success) return;
            float scale = Mathf.Max(0.01f, (canvas != null ? canvas.scaleFactor : CanvasScaleState()));
            float canvasW = Screen.width / scale;
            float canvasH = Screen.height / scale;
            if (zframe != null) zframe.sizeDelta = new Vector2(canvasW - 24f, canvasH - 76f);
            if (refZoomRaw != null) FitRawImage(refZoomRaw, new Vector2(canvasW - 44f, canvasH - 96f));
            zoomRoot.gameObject.SetActive(true);
            zoomRoot.SetAsLastSibling();
            zoomOpen = true;
        }

        void CloseZoom()
        {
            zoomOpen = false;
            if (zoomRoot != null) zoomRoot.gameObject.SetActive(false);
        }

        void UpdateToast(float dt)
        {
            if (toastGroup == null) return;
            if (toastTimer > 0f)
            {
                toastTimer -= dt;
                float a = toastTimer > 0.25f ? 1f : Mathf.Clamp01(toastTimer / 0.25f);
                toastGroup.alpha = a;
            }
            else if (toastGroup.alpha > 0f)
            {
                toastGroup.alpha = 0f;
            }
        }

        // =====================================================================
        //  任务系统：步骤清单 / 用时 / 失误 / 任务卡（对齐其他关卡的模式）
        // =====================================================================
        static readonly Color TaskIdleSeg = new Color(0.86f, 0.89f, 0.93f, 1f);

        void StartTaskTimer()
        {
            if (taskTimerRunning || success) return;
            taskTimerRunning = true;
            taskTimerStart = Time.unscaledTime;
            taskTimerStop = 0f;
        }

        int TaskElapsedSeconds()
        {
            if (!taskTimerRunning) return 0;
            float end = taskTimerStop > 0f ? taskTimerStop : Time.unscaledTime;
            return Mathf.Max(0, Mathf.FloorToInt(end - taskTimerStart));
        }

        static string TaskClock(int s)
        {
            return (s / 60).ToString("00") + ":" + (s % 60).ToString("00");
        }

        void AddMistake()
        {
            taskMistakes++;
            mistakeFlash = 1f;
        }

        void BuildDesktopTaskSteps(Transform card)
        {
            for (int i = 0; i < TaskStepCount; i++)
            {
                var row = MakeNode(card, "步骤" + (i + 1), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(22f, -68f - i * 44f), new Vector2(348f, 40f));
                var bg = row.gameObject.AddComponent<Image>();
                bg.sprite = uiRowSprite;
                bg.type = Image.Type.Sliced;
                bg.color = Hex("#F2F5F9");
                bg.raycastTarget = false;
                stepRowBgs[i] = bg;
                stepBars[i] = MakeImage(row, "当前", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(4f, 24f), AccentBlue);
                stepBars[i].gameObject.SetActive(false);
                var dot = MakeNode(row, "序号", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(28f, 28f));
                stepDots[i] = dot.gameObject.AddComponent<Image>();
                stepDots[i].sprite = uiDotSprite;
                stepDots[i].raycastTarget = false;
                stepDotTexts[i] = MakeLabel(dot, "数字", (i + 1).ToString(), 16, Color.white, TextAnchor.MiddleCenter, true,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(28f, 28f));
                stepLabels[i] = MakeLabel(row, "名称", TaskStepTitles[i], 19, Hex("#667085"), TextAnchor.MiddleLeft, false,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(48f, 0f), new Vector2(292f, 36f));
            }
            MakeImage(card, "进度底", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -294f), new Vector2(348f, 10f), Hex("#E3E8EF"), true);
            taskProgressFill = MakeImage(card, "进度条", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -294f), new Vector2(0f, 10f), AccentBlue);
            taskTimerText = MakeLabel(card, "用时", "用时 00:00", 17, MutedText, TextAnchor.MiddleLeft, false,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -308f), new Vector2(130f, 28f));
            taskMistakeText = MakeLabel(card, "失误", "失误 0", 17, MutedText, TextAnchor.MiddleCenter, true,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(150f, -308f), new Vector2(100f, 28f));
            taskDoneText = MakeLabel(card, "完成", "完成 0 / 5", 17, MutedText, TextAnchor.MiddleRight, false,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-22f, -308f), new Vector2(130f, 28f));
        }

        static string TaskCardBody(int step, int wiresDone, int wiresTotal, int looseAll)
        {
            if (step < 0) return "接线正确\n全部校验通过！";
            switch (step)
            {
                case 0:
                    return "点「制作接头」\n剥线 → 绞合 → 上锡\n先做好导线接头";
                case 1:
                    return "点「螺丝刀」\n拧松端子螺钉\n出现橙圈再接线";
                case 2:
                    if (looseAll == 0)
                        return "用「螺丝刀」\n拧松下一组端子\n再继续接线";
                    return "选颜色，点或拖\n两个橙圈端子\n已接 " + wiresDone + " / " + wiresTotal;
                case 3:
                    return "点「螺丝刀」\n把橙圈螺钉复紧\n还剩 " + looseAll + " 个";
                default:
                    return "点「检查接线」\n校验接线是否正确";
            }
        }

        void ApplyStepRow(int i, int state)
        {
            if (stepRowState[i] == state) return;
            stepRowState[i] = state;
            if (stepRowBgs[i] == null) return;
            bool done = state == 2, active = state == 1;
            stepRowBgs[i].color = active ? Hex("#E8F0FE") : (done ? Hex("#ECFDF3") : Hex("#F2F5F9"));
            if (stepBars[i] != null) stepBars[i].gameObject.SetActive(active);
            if (stepDots[i] != null) stepDots[i].color = done ? SuccessGreen : (active ? AccentBlue : Hex("#C9D2DE"));
            if (stepDotTexts[i] != null)
            {
                stepDotTexts[i].text = done ? "✓" : (i + 1).ToString();
                stepDotTexts[i].fontSize = done ? 18 : 16;
            }
            if (stepLabels[i] != null)
            {
                stepLabels[i].color = active ? DarkText : (done ? Hex("#475467") : Hex("#667085"));
                stepLabels[i].fontStyle = active ? FontStyle.Bold : FontStyle.Normal;
            }
        }

        void ApplyMobileStepChip(int i, int state)
        {
            if (stepChipState[i] == state) return;
            stepChipState[i] = state;
            if (mStepChips[i] == null) return;
            bool done = state == 2, active = state == 1;
            mStepChips[i].color = done ? Hex("#ECFDF3") : (active ? Hex("#E8F0FE") : Hex("#F2F5F9"));
            if (mStepChipTexts[i] != null)
            {
                mStepChipTexts[i].text = (done ? "✓ " : TaskStepNums[i] + " ") + TaskStepTitles[i];
                mStepChipTexts[i].color = done ? SuccessGreen : (active ? AccentBlue : Hex("#667085"));
                mStepChipTexts[i].fontStyle = active ? FontStyle.Bold : FontStyle.Normal;
            }
        }

        void UpdateTaskHint()
        {
            if (canvas == null) return;

            int looseAll = 0;
            for (int i = 0; i < termList.Count; i++)
            {
                if (termList[i].loose) looseAll++;
            }

            bool[] done = new bool[TaskStepCount];
            done[0] = prepDone;
            done[1] = everLoosened || wires.Count > 0;
            done[2] = required.Count > 0 && wires.Count >= required.Count;
            done[3] = done[2] && looseAll == 0;
            done[4] = success;

            int current = -1;
            int completed = 0;
            for (int i = 0; i < TaskStepCount; i++)
            {
                if (done[i]) completed++;
                else if (current < 0) current = i;
            }

            // 步骤清单（桌面说明卡 / 手机左抽屉）与手机进度抽屉的步骤条
            for (int i = 0; i < TaskStepCount; i++)
            {
                int st = done[i] ? 2 : (i == current ? 1 : 0);
                ApplyStepRow(i, st);
                ApplyMobileStepChip(i, st);
            }

            // 计时 / 失误 / 完成数
            int seconds = TaskElapsedSeconds();
            if (seconds != lastTaskSeconds || completed != lastTaskCompleted || taskMistakes != lastTaskMistakes)
            {
                lastTaskSeconds = seconds;
                lastTaskCompleted = completed;
                lastTaskMistakes = taskMistakes;
                string clock = TaskClock(seconds);
                if (taskTimerText != null) taskTimerText.text = "用时 " + clock;
                if (mobileTaskStatsText != null) mobileTaskStatsText.text = "用时 " + clock + " · 失误 " + taskMistakes;
                if (mobileDrawerStatsText != null)
                    mobileDrawerStatsText.text = "用时 " + clock + "　　失误 " + taskMistakes + "　　完成 " + completed + " / " + TaskStepCount;
            }
            if (taskMistakeText != null)
            {
                string ms = "失误 " + taskMistakes;
                if (taskMistakeText.text != ms) taskMistakeText.text = ms;
                taskMistakeText.color = taskMistakes > 0 ? ErrorRed : MutedText;
            }
            if (taskDoneText != null)
            {
                string ds = "完成 " + completed + " / " + TaskStepCount;
                if (taskDoneText.text != ds) taskDoneText.text = ds;
            }
            if (mistakeFlash > 0f)
            {
                mistakeFlash = Mathf.Max(0f, mistakeFlash - Time.unscaledDeltaTime * 3f);
                if (taskMistakeText != null) taskMistakeText.rectTransform.localScale = Vector3.one * (1f + 0.25f * mistakeFlash);
            }
            else if (taskMistakeText != null && taskMistakeText.rectTransform.localScale != Vector3.one)
            {
                taskMistakeText.rectTransform.localScale = Vector3.one;
            }

            // 进度条（桌面说明卡）
            if (taskProgressFill != null)
            {
                float p = required.Count > 0 ? Mathf.Clamp01(wires.Count / (float)required.Count) : 0f;
                taskProgressFill.rectTransform.sizeDelta = new Vector2(348f * p, 10f);
                taskProgressFill.color = success ? SuccessGreen : AccentBlue;
            }

            // 手机任务卡：标题=当前步骤名，正文=当前该做什么，底部 4 段步骤条
            if (mobileTaskTitleText != null)
            {
                string title = current < 0 ? "接线完成" : TaskStepNums[current] + " " + TaskStepTitles[current];
                if (title != lastTaskTitle)
                {
                    lastTaskTitle = title;
                    mobileTaskTitleText.text = title;
                }
            }
            if (mobileTaskStepText != null)
            {
                string body = TaskCardBody(current, wires.Count, required.Count, looseAll);
                if (body != lastTaskHint)
                {
                    lastTaskHint = body;
                    mobileTaskStepText.text = body;
                }
            }
            for (int i = 0; i < TaskStepCount; i++)
            {
                if (mTaskSegs[i] == null) continue;
                Color c = done[i] ? SuccessGreen : (i == current ? AccentBlue : TaskIdleSeg);
                if (mTaskSegs[i].color != c) mTaskSegs[i].color = c;
            }
        }

        void ApplyCameraFit()
        {
            if (cam == null) return;
            if (!mobileUi)
            {
                cam.orthographicSize = 5f;
                var p0 = cam.transform.position;
                cam.transform.position = new Vector3(0f, 0f, p0.z);
                return;
            }
            float aspect = Mathf.Max(0.2f, Screen.width / Mathf.Max(1f, (float)Screen.height));
            float scale = CanvasScaleState();
            float canvasH = Screen.height / scale;
            float barFrac = Mathf.Clamp01(MobileBarH * Mathf.Clamp01(bottomOff) / Mathf.Max(1f, canvasH));
            float topFrac = 0.09f;
            float usableH = Mathf.Max(0.35f, 1f - barFrac - topFrac);
            const float halfW = 9.0f;
            const float halfH = 3.25f;
            const float cx = -0.45f;
            const float cy = 0.25f;
            float ortho = Mathf.Max(5f, Mathf.Max(halfW * 2f * 1.04f / (2f * aspect * 0.94f), halfH * 2f * 1.03f / (2f * usableH)));
            cam.orthographicSize = ortho;
            float camY = cy - (barFrac - topFrac) * ortho;
            cam.transform.position = new Vector3(cx, camY, cam.transform.position.z);
        }

        GameObject BuildSuccessOverlay()
        {
            var overlay = MakeNode(canvas.transform, "成功层", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1920f, 1080f)).gameObject;
            var rt = overlay.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var dim = overlay.AddComponent<Image>();
            dim.color = new Color(0.04f, 0.07f, 0.11f, 0.62f);
            dim.raycastTarget = true;
            successGroup = overlay.AddComponent<CanvasGroup>();

            var card = MakeCard(overlay.transform, "成功卡", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(720f, 470f), new Color(1f, 1f, 1f, 0.99f));
            successCardRect = card;
            MakeImage(card, "色条", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -26f), new Vector2(64f, 6f), Hex("#16A34A"));
            MakeLabel(card, "标题", "接线正确！", 40, DarkText, TextAnchor.MiddleCenter, true,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -54f), new Vector2(640f, 54f));
            MakeLabel(card, "说明", "单相电度表带照明设备接线已完成：导线接头锡焊、全部导线颜色正确、端子螺钉已拧紧。", 21, Hex("#667085"), TextAnchor.MiddleCenter, false,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -114f), new Vector2(640f, 64f));
            MakeImage(card, "分隔线", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -190f), new Vector2(600f, 1.5f), Hex("#E3E8EF"));
            MakeLabel(card, "结果", "全部 " + required.Count + " 根导线校验通过", 24, SuccessGreen, TextAnchor.MiddleCenter, true,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -204f), new Vector2(640f, 36f));
            resultStatsText = MakeLabel(card, "统计", "", 26, DarkText, TextAnchor.MiddleCenter, true,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -252f), new Vector2(660f, 40f));
            MakeLabel(card, "提示", "用时越短、失误越少，评分越高", 16, Hex("#98A2B3"), TextAnchor.MiddleCenter, false,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -298f), new Vector2(640f, 26f));
            MakeButtonSized(card, "再练一次", "再练一次", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(-140f, 52f), new Vector2(250f, 64f), Hex("#EEF2F7"), Hex("#334155"), ResetLevel, 24);
            MakeButtonSized(card, "返回选关", "返回选关", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(130f, 52f), new Vector2(250f, 64f), Hex("#16A34A"), Color.white, () => LevelExit.ToLevelSelect(), 24);
            overlay.SetActive(false);
            return overlay;
        }

        void ToggleScrewMode()
        {
            screwMode = !screwMode;
            if (screwMode) StartTaskTimer();
            wireStart = null;
            HidePreview();
            UpdateScrewButton();
            UpdateTaskHint();
            if (screwMode)
                ShowStatus("螺丝刀已拿起：点端子上的螺钉可拧松（出现橙圈 ×），再点一次可拧紧", InfoBg, 3.4f);
            else
                ShowStatus("已收起螺丝刀", InfoBg, 1.8f);
            if (mobileUi) CloseAllDrawers();
        }

        void UpdateScrewButton()
        {
            for (int i = 0; i < screwBtnBgs.Count; i++)
            {
                if (screwBtnBgs[i] != null) screwBtnBgs[i].color = screwMode ? Hex("#2563EB") : Hex("#F2F5F9");
            }
            for (int i = 0; i < screwBtnTexts.Count; i++)
            {
                if (screwBtnTexts[i] == null) continue;
                screwBtnTexts[i].text = screwMode ? "螺丝刀 · 使用中" : "螺丝刀 · 拧松";
                screwBtnTexts[i].color = screwMode ? Color.white : Hex("#1F2A37");
            }
        }

        void OnSelectColor(int idx)
        {
            selectedColor = idx;
            StartTaskTimer();
            screwMode = false;
            wireStart = null;
            HidePreview();
            UpdateScrewButton();
            UpdateColorButtons();
            UpdateTaskHint();
            ShowStatus("已选择 " + ColorName[idx] + " · 点两个橙圈端子接线（可点击或按住拖动）", InfoBg, 3f);
            if (mobileUi) CloseAllDrawers();
        }

        void UpdateColorButtons()
        {
            for (int i = 0; i < colorBtnBgs.Count; i++)
            {
                bool on = (i % WirePalette.Length) == selectedColor;
                if (i < colorBtnBars.Count && colorBtnBars[i] != null) colorBtnBars[i].enabled = on;
                if (colorBtnBgs[i] != null)
                    colorBtnBgs[i].color = on ? Hex("#DCEBFF") : Hex("#F2F5F9");
            }
        }

        void ShowStatus(string msg, Color bg, float seconds)
        {
            if (toastText != null) toastText.text = msg;
            if (toastImg != null) toastImg.color = bg;
            if (toastGroup != null) toastGroup.alpha = 1f;
            toastTimer = seconds;
        }

        // =====================================================================
        //  螺丝刀光标
        // =====================================================================
        SpriteRenderer cursorRig;

        void UpdateCursorRig(Vector3 wp)
        {
            if (cursorRig == null)
            {
                var go = new GameObject("ScrewdriverCursor");
                go.transform.SetParent(worldRoot, false);
                cursorRig = go.AddComponent<SpriteRenderer>();
                cursorRig.sprite = cursorSprite;
                cursorRig.sortingOrder = 46;
            }
            cursorRig.enabled = screwMode && !success;
            if (!cursorRig.enabled) return;
            // 图片轴心取在刀尖，刀尖跟随指针
            cursorRig.transform.rotation = Quaternion.Euler(0f, 0f, -22f);
            cursorRig.transform.localScale = Vector3.one * 0.16f;
            cursorRig.transform.position = wp;
        }

        // =====================================================================
        //  运行时程序化精灵
        // =====================================================================
        static Sprite BuildRingSprite(int size, float outerR, float innerR)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float c = size * 0.5f;
            float ro = outerR * c;
            float ri = innerR * c;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(c, c));
                    float a = Mathf.Clamp01(ro - d + 0.5f) * Mathf.Clamp01(d - ri + 0.5f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            sp.name = "RuntimeRing";
            return sp;
        }

        static Sprite BuildCircleSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float c = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(c, c));
                    float a = Mathf.Clamp01(c - 2f - d + 0.5f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            sp.name = "RuntimeCircle";
            return sp;
        }

        static Sprite BuildScrewSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float c = size * 0.5f;
            float arm = size * 0.34f;
            float half = size * 0.105f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - c;
                    float dy = y + 0.5f - c;
                    bool h = Mathf.Abs(dy) <= half && Mathf.Abs(dx) <= arm;
                    bool v = Mathf.Abs(dx) <= half && Mathf.Abs(dy) <= arm;
                    bool roundH = Vector2.Distance(new Vector2(Mathf.Abs(dx), dy), new Vector2(arm - half, 0f)) <= half;
                    bool roundV = Vector2.Distance(new Vector2(dx, Mathf.Abs(dy)), new Vector2(0f, arm - half)) <= half;
                    float a = (h || v || roundH || roundV) ? 1f : 0f;
                    // 中心圆孔
                    float dc = Vector2.Distance(new Vector2(dx, dy), Vector2.zero);
                    if (dc < size * 0.055f) a = 0f;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            sp.name = "RuntimeScrew";
            return sp;
        }

        static Sprite BuildUiRoundedSprite(int size, float radius, float border)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float c = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = Mathf.Abs(x + 0.5f - c);
                    float py = Mathf.Abs(y + 0.5f - c);
                    float hw = c - 1f;
                    float qx = Mathf.Max(px - (hw - radius), 0f);
                    float qy = Mathf.Max(py - (hw - radius), 0f);
                    float d = Mathf.Sqrt(qx * qx + qy * qy) - radius;
                    float a = Mathf.Clamp01(0.5f - d);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
            sp.name = "RuntimeUiRounded";
            return sp;
        }

        void OnDestroy()
        {
            if (lineMaterial != null) Destroy(lineMaterial);
            if (ringSprite != null) Destroy(ringSprite.texture);
            if (screwSprite != null) Destroy(screwSprite.texture);
            if (cursorSprite != null) Destroy(cursorSprite);
            if (uiCardSprite != null) Destroy(uiCardSprite.texture);
            if (uiPillSprite != null) Destroy(uiPillSprite.texture);
            if (uiDotSprite != null) Destroy(uiDotSprite.texture);
            if (uiRowSprite != null) Destroy(uiRowSprite.texture);
        }
    }
}
