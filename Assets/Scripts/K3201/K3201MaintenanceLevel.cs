using System;
using System.Collections.Generic;
using ClimbPole;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace K3201Maintenance
{
    public enum LevelPhase { Prepare, Inspect, PowerOff, Service, PowerOn, Cleanup, Done }

    [Serializable]
    public sealed class ToolItem
    {
        public string id;
        public string name;
        public string icon;
        public bool correct;
        public bool selected;
    }

    [Serializable]
    public sealed class RecordField
    {
        public string id;
        public int section;     // 0外观运行 1仪表 2进线补偿 3出线 4发热
        public string label;
        public string group;    // appear / run / meterV / meterI / meterAna / incState / capState / outState / thermal
        public string checkKey; // 用于显示“已检/未检”的现场检查标记（可空）
        public string[] options;
        public int correctIndex;
        public int selected = -1;
    }

    /// <summary>
    /// K32-01 低压配电柜的运行维护（彻底重写版）。
    /// 依据《低压电工作业实操考试题库（2026年版）》030101-K32-01 评分标准与实操视频 BV1k1jc6EEY2：
    /// 选工器具(6件)与巡视记录表 → 运行状态巡视与记录表 → 红外测温找发热点并挂牌 →
    /// 模拟屏停电 → 现场围栏/禁止入内牌 → 停补偿/出线/进线 → 验电自检+三相验电 → 挂接地线 → 挂禁止合闸牌 →
    /// 维护(摘发热牌/扳手紧螺母/摘积灰牌/干燥毛刷清扫) → 模拟屏送电 → 现场拆禁止合闸牌/拆接地线(先导体后接地)/送进线出线补偿/拆牌围栏 → 场地整理。
    /// 满分100，≥80合格；扣分&gt;20分或安全不合格项不通过终止考试记0分；45分钟倒计时。
    /// </summary>
    public partial class K3201MaintenanceLevel : MonoBehaviour
    {
        public const string TargetSceneName = "K3201Maintenance";
        const string ResDir = "K3201";


        // ------------------------------------------------------------ 静态常量数据
        static readonly string[] PhaseNames =
        {
            "操作前准备", "运行状态巡视", "停电操作", "设备维护", "送电操作", "场地整理", "考试结算"
        };

        static readonly string[] RubricShortNames =
        {
            "", "", "选择工器具", "选择记录单", "检查外观", "运行异常检查", "巡视仪表",
            "设备状态指示", "查找发热点", "停电操作", "故障排除", "清洁除尘", "送电操作", "整理场地"
        };

        static readonly float[] RubricMax = { 0f, 0f, 5f, 5f, 3f, 2f, 12f, 12f, 4f, 20f, 10f, 2f, 20f, 4f };

        static readonly string[] CorrectToolIds = { "wrench", "pen", "flashlight", "multimeter", "ir" };
        const string CorrectRecordSheetId = "inspect_sheet";

        static readonly string[] RecordSectionNames =
        {
            "① 外观与运行", "② 仪表指示", "③ 进线与补偿", "④ 出线柜回路", "⑤ 异常发热"
        };

        // 测温数据：[柜0进线 1补偿 2出线, 测点0..3]
        static readonly float[,] ThermalTemps =
        {
            { 41.8f, 42.3f, 41.5f, 43.6f },
            { 118.6f, 45.4f, 46.8f, 48.2f },
            { 43.2f, 44.6f, 47.9f, 42.9f }
        };

        static readonly string[,] ThermalNames =
        {
            { "L1进线母排连接螺母", "L2进线母排连接螺母", "L3进线母排连接螺母", "断路器出线端接点" },
            { "断路器上部母线侧螺母", "断路器下端出线螺母", "熔断器连接端子", "电容器接线端子" },
            { "回路1开关进线端子", "回路2开关进线端子", "回路3开关进线端子", "出线母排搭接螺母" }
        };

        static readonly Vector2[,] ThermalAnchors =
        {
            { new Vector2(0.40f, 0.62f), new Vector2(0.56f, 0.63f), new Vector2(0.70f, 0.63f), new Vector2(0.55f, 0.46f) },
            { new Vector2(0.56f, 0.40f), new Vector2(0.62f, 0.56f), new Vector2(0.42f, 0.60f), new Vector2(0.50f, 0.83f) },
            { new Vector2(0.55f, 0.53f), new Vector2(0.55f, 0.67f), new Vector2(0.55f, 0.80f), new Vector2(0.87f, 0.48f) }
        };

        static readonly Vector2 DustAnchor = new Vector2(0.40f, 0.77f);
        const int DustPointIndex = 4;       // 点序号 4 代表积灰点（仅补偿柜）
        const int HotCab = 1;               // 补偿柜
        const int HotPoint = 0;             // 补偿柜第 0 测点为松动螺母故障点
        const float DustTemp = 44.5f;

        // ------------------------------------------------------------ 运行状态
        LevelPhase phase = LevelPhase.Prepare;
        string view = "tools";              // tools/front/inc/cap/out/thermal/mimic/bus/service/cleanup
        int thermalCab = HotCab;
        bool thermalImaging;
        bool selectedTagHot;                // true 表示手上拿着“发热点”牌，false 表示拿着“此处积灰”牌（tagToolActive 控制是否拿牌）
        bool tagToolActive;
        bool built;

        readonly List<ToolItem> toolCatalog = new List<ToolItem>();
        string selectedRecordSheet;
        readonly string[] recordSheetChoices =
        {
            "inspect_sheet", "repair_sheet", "switch_ticket"
        };

        // 现场检查标记
        readonly HashSet<string> inspected = new HashSet<string>();
        readonly bool[] voltRead = new bool[3];     // AB / BC / CA
        int voltGear;                               // 0 AB 1 BC 2 CA
        readonly HashSet<int> outLoopsViewed = new HashSet<int>();

        // 现场开关状态
        bool incBreakerClosed = true;
        bool capSwitchClosed = true;
        readonly bool[] outSwitchClosed = { true, true, true, true };
        bool out3IndicatorFault = true;             // 出线回路3：开关合闸但指示灯异常（巡视故障回路）

        // 巡视记录字段
        readonly List<RecordField> recordFields = new List<RecordField>();
        bool inspectionModalOpen;
        int recordSection;
        readonly HashSet<string> tempMeasuredCabs = new HashSet<string>();
        readonly HashSet<int> measuredThermalPoints = new HashSet<int>(); // cab*16 + point

        // 测温挂签：key = cab + "_" + pointIndex（pointIndex 4 为积灰点），value = "hot" / "dust"
        readonly Dictionary<string, string> pointTags = new Dictionary<string, string>();
        string selectedTagId;                       // null / "hot" / "dust"

        // 模拟屏与停电/送电现场状态
        bool simIncClosed = true, simCapClosed = true, simOutClosed = true;
        int simOffStep, simOnStep;
        bool offMimicDone, onMimicDone;
        bool offMimicPenaltyGiven, onMimicPenaltyGiven;
        bool offSeqPenaltyGiven, onSeqPenaltyGiven;

        bool fenceSet, noInsideSignHung, noCloseSignOnInc;
        int offSiteStep;                            // 0围栏牌 1停三柜 2验电 3接地线 4禁止合闸牌 5完成
        int offSubStep;                             // 停电柜序：0补偿 1出线 2进线
        bool penSelfTested;
        readonly bool[] phaseTested = new bool[3];
        readonly bool[] clampAttached = new bool[4];// 0接地端夹 1黄L1 2绿L2 3红L3
        int heldClamp = -1;
        bool offSignPromptActive;

        int onSiteStep;                             // 0拆禁止合闸牌 1拆接地线 2合闸送电 3拆禁止入内牌与围栏 4完成
        int onSubStep;                              // 送电柜序：0进线 1出线 2补偿

        // 维护状态
        string maintTool;
        bool hotTagRemoved, nutTightened, dustTagRemoved, dustCleaned;
        int nutTurns, dustWipes;
        float nutAngle = -28f, nutAngleTarget = -28f;
        float brushSwing;

        // 场地整理
        static readonly string[] CleanupNames =
        {
            "活动扳手", "低压验电笔", "手电筒", "万用表",
            "红外测温仪", "干燥毛刷", "低压接地线", "标示牌", "安全围栏"
        };
        static readonly string[] CleanupIcons =
        {
            "tool_wrench", "tool_pen", "tool_flashlight", "tool_multimeter",
            "tool_ir", "tool_brush", "tool_groundwire", "tag_hot", "sign_noinside"
        };
        static readonly string[] DebrisNames = { "包装塑料袋", "废绝缘胶带", "线头碎屑", "纸箱碎块" };
        readonly bool[] cleanupPlaced = new bool[9];
        readonly bool[] debrisCleared = new bool[4];

        // 提示去重（无分数小游戏）
        readonly HashSet<string> onceKeys = new HashSet<string>();

        // 动态视觉引用（由 Ui 部分赋值）
        RectTransform voltNeedleRt, voltKnobRt;
        Image heatGlowImg;
        RectTransform heatGlowRt;
        Image dustOverlayImg;
        Image brushPreviewImg;
        RectTransform nutRectRt;
        int lastIrCab = -1, lastIrPoint = -1;
        readonly Vector2[] busTermStagePos = new Vector2[4];
        float selfTestFlash;
        float laserFlash;

        // ------------------------------------------------------------ 场景启动与生命周期

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoadedBootstrap;
            SceneManager.sceneLoaded += OnSceneLoadedBootstrap;
            EnsureLevel();
        }

        static void OnSceneLoadedBootstrap(Scene scene, LoadSceneMode mode)
        {
            EnsureLevel();
        }

        static bool IsLevelScene(string sceneName)
        {
            return string.Equals(sceneName, TargetSceneName, StringComparison.OrdinalIgnoreCase)
                || string.Equals(sceneName, "k3201", StringComparison.OrdinalIgnoreCase);
        }

        static void EnsureLevel()
        {
            var active = SceneManager.GetActiveScene();
            if (!IsLevelScene(active.name)) return;
            if (FindAnyObjectByType<K3201MaintenanceLevel>() != null) return;
            var go = new GameObject("K3201MaintenanceLevel");
            go.AddComponent<K3201MaintenanceLevel>();
        }

        void Start()
        {
            if (!built) Build();
        }

        void Build()
        {
            built = true;
            SetupCameraAndEventSystem();
            DefineCatalogs();
            DefineRecordFields();
            BuildUiRoot();
            ResetLevel(false);
        }

        void SetupCameraAndEventSystem()
        {
            // 隐藏用户在参考场景中摆放的静态柜图，避免与关卡 Canvas 重叠
            foreach (var sr in FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
            {
                if (sr != null && sr.gameObject.name.StartsWith("distribution_cabinet", StringComparison.OrdinalIgnoreCase))
                    sr.gameObject.SetActive(false);
            }

            var cam = Camera.main;
            if (cam == null)
            {
                var cgo = new GameObject("Main Camera");
                cgo.tag = "MainCamera";
                cam = cgo.AddComponent<Camera>();
                cam.orthographic = true;
                cam.orthographicSize = 5f;
                cgo.transform.position = new Vector3(0f, 0f, -10f);
            }
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.11f, 0.16f, 1f);

            var es = FindAnyObjectByType<EventSystem>();
            if (es == null)
            {
                var esGo = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                es = esGo.GetComponent<EventSystem>();
            }
            var inputMod = es.GetComponent<InputSystemUIInputModule>();
            if (inputMod == null) inputMod = es.gameObject.AddComponent<InputSystemUIInputModule>();
            if (!inputMod.enabled) inputMod.enabled = true;
            inputMod.AssignDefaultActions();
        }

        // ------------------------------------------------------------ 数据定义

        void DefineCatalogs()
        {
            toolCatalog.Clear();
            toolCatalog.Add(new ToolItem { id = "wrench", name = "扳手", icon = "tool_wrench", correct = true });
            toolCatalog.Add(new ToolItem { id = "pen", name = "低压验电笔", icon = "tool_pen", correct = true });
            toolCatalog.Add(new ToolItem { id = "flashlight", name = "手电筒", icon = "tool_flashlight", correct = true });
            toolCatalog.Add(new ToolItem { id = "multimeter", name = "万用表", icon = "tool_multimeter", correct = true });
            toolCatalog.Add(new ToolItem { id = "ir", name = "红外测温仪", icon = "tool_ir", correct = true });
        }

        void AddField(string id, int section, string label, string group, string checkKey, int correct, params string[] options)
        {
            recordFields.Add(new RecordField
            {
                id = id, section = section, label = label, group = group, checkKey = checkKey,
                options = options, correctIndex = correct
            });
        }

        void DefineRecordFields()
        {
            recordFields.Clear();
            // 0 外观与运行
            AddField("ap_body", 0, "柜体有无变形破损", "appear", "cab_body", 0, "无变形、无破损", "有变形或破损");
            AddField("ap_door", 0, "柜门关闭状态", "appear", "cab_door", 0, "关闭严密", "未关闭严密");
            AddField("ap_seal", 0, "柜门密封胶条", "appear", "cab_seal", 0, "无老化，弹性良好", "有老化开裂");
            AddField("ap_noise", 0, "运行异响检查", "run", "cab_run", 0, "无异常响声", "有异常响声");
            AddField("ap_smell", 0, "运行异味检查", "run", "cab_run", 0, "无焦糊异味", "有焦糊异味");

            // 1 仪表指示
            AddField("v_ab", 1, "母线电压 U_AB", "meterV", "volt_AB", 0, "382.4 V", "372.6 V", "395.8 V");
            AddField("v_bc", 1, "母线电压 U_BC", "meterV", "volt_BC", 0, "381.8 V", "391.2 V", "376.0 V");
            AddField("v_ca", 1, "母线电压 U_CA", "meterV", "volt_CA", 0, "383.1 V", "374.5 V", "392.6 V");
            AddField("i_a", 1, "进线柜电流 I_A", "meterI", "meter_I", 0, "186 A", "168 A", "204 A");
            AddField("i_b", 1, "进线柜电流 I_B", "meterI", "meter_I", 0, "192 A", "176 A", "210 A");
            AddField("i_c", 1, "进线柜电流 I_C", "meterI", "meter_I", 0, "189 A", "172 A", "198 A");
            AddField("v_ana", 1, "数值分析是否正常", "meterAna", null, 0, "正常（电压电流均正常）", "异常（电压或电流异常）");

            // 2 进线与补偿柜
            AddField("in_brk", 2, "进线断路器状态", "incState", "inc_state", 0, "合闸状态", "分闸状态");
            AddField("in_lamp", 2, "进线合闸指示灯", "incState", "inc_state", 0, "红灯亮", "红灯熄灭");
            AddField("in_spring", 2, "弹簧储能状态", "incState", "inc_state", 0, "已储能", "未储能");
            AddField("in_springlamp", 2, "储能指示灯状态", "incState", "inc_state", 0, "储能灯亮", "储能灯熄灭");
            AddField("cp_sw", 2, "电容器投用开关", "capState", "cap_state", 0, "投用（合闸）", "退出（分闸）");
            AddField("cp_cnt", 2, "电容器投用路数", "capState", "cap_state", 0, "已投用 6 路", "已投用 2 路", "已投用 0 路");
            AddField("cp_ctrl", 2, "补偿控制器运行", "capState", "cap_state", 0, "运行正常无报警", "控制器报警");
            AddField("cp_pf", 2, "功率因数 cosφ", "capState", "cap_state", 0, "0.95", "0.62", "0.80");

            // 3 出线柜回路
            for (int r = 0; r < 4; r++)
            {
                AddField("out_r" + r, 3, "回路" + (r + 1) + " 开关及指示灯", "outState", "out_state", r == 2 ? 1 : 0,
                    "合闸·指示灯正常", "合闸·指示灯异常", "分闸状态");
            }
            AddField("out_faultloop", 3, "故障回路记录", "outState", "out_state", 3,
                "无故障回路", "回路1", "回路2", "回路3", "回路4");

            // 4 异常发热
            AddField("th_inc", 4, "进线柜发热检查", "thermal_other", "th_inc", 0, "正常", "异常发热");
            AddField("th_cap", 4, "补偿柜发热检查", "thermal", "th_cap", 1, "正常", "异常发热");
            AddField("th_out", 4, "出线柜发热检查", "thermal_other", "th_out", 0, "正常", "异常发热");
            AddField("th_pos", 4, "异常点位置", "thermal", "hot_tagged", 0,
                "补偿柜断路器上部母线侧螺母", "进线柜进线母排接头", "出线柜回路开关接点", "无异常发热点");
        }

        // ------------------------------------------------------------ 重置与分数

        public void ResetLevel(bool announce)
        {
            phase = LevelPhase.Prepare;
            view = "tools";
            thermalCab = HotCab;
            thermalImaging = false;
            tagToolActive = false;
            selectedTagId = null;
            foreach (var t in toolCatalog) t.selected = false;
            selectedRecordSheet = null;

            inspected.Clear();
            for (int i = 0; i < voltRead.Length; i++) voltRead[i] = false;
            voltGear = 0;
            outLoopsViewed.Clear();

            incBreakerClosed = true;
            capSwitchClosed = true;
            for (int i = 0; i < outSwitchClosed.Length; i++) outSwitchClosed[i] = true;
            out3IndicatorFault = true;

            foreach (var f in recordFields) f.selected = -1;
            inspectionModalOpen = false;
            recordSection = 0;
            tempMeasuredCabs.Clear();
            measuredThermalPoints.Clear();
            pointTags.Clear();

            simIncClosed = true; simCapClosed = true; simOutClosed = true;
            simOffStep = 0; simOnStep = 0;
            offMimicDone = false; onMimicDone = false;
            offMimicPenaltyGiven = false; onMimicPenaltyGiven = false;
            offSeqPenaltyGiven = false; onSeqPenaltyGiven = false;

            fenceSet = false; noInsideSignHung = false; noCloseSignOnInc = false;
            offSiteStep = 0; offSubStep = 0;
            penSelfTested = false;
            for (int i = 0; i < phaseTested.Length; i++) phaseTested[i] = false;
            for (int i = 0; i < clampAttached.Length; i++) clampAttached[i] = false;
            heldClamp = -1;
            offSignPromptActive = false;

            onSiteStep = 0; onSubStep = 0;

            maintTool = null;
            hotTagRemoved = false; nutTightened = false; dustTagRemoved = false; dustCleaned = false;
            nutTurns = 0; dustWipes = 0;
            nutAngle = -28f; nutAngleTarget = -28f;

            for (int i = 0; i < cleanupPlaced.Length; i++) cleanupPlaced[i] = false;
            for (int i = 0; i < debrisCleared.Length; i++) debrisCleared[i] = false;

            onceKeys.Clear();
            selfTestFlash = 0f;

            // 复位界面瞬态，避免准备页自动跳转或模拟屏演示状态残留
            prepAdvancing = false;
            dragDepth = 0;
            uiDustFound = false;
            mimicFlashing = false;
            mimicHintShownFor = "";

            if (uiReady) RefreshAll();
            if (announce) ShowToast("已重新开始", ToastKind.Info);
        }

        // 小游戏模式：无分数、无扣分，错误操作只给出提示反馈
        void PenalizeOnce(int rubricIndex, float amount, string onceKey, string reason)
        {
            if (phase == LevelPhase.Done) return;
            if (!string.IsNullOrEmpty(onceKey))
            {
                if (onceKeys.Contains(onceKey)) return;
                onceKeys.Add(onceKey);
            }
            ShowToast(reason, ToastKind.Warn, 3f);
        }

        void PenalizeOffNoMimic()
        {
            ShowToast("停电前请先在模拟屏完成停电预演。", ToastKind.Warn, 3f);
        }

        void PenalizeOffSeq(string reason)
        {
            ShowToast(reason, ToastKind.Warn, 3f);
        }

        void PenalizeOnNoMimic()
        {
            ShowToast("送电前请先在模拟屏完成送电预演。", ToastKind.Warn, 3f);
        }

        void PenalizeOnSeq(string reason)
        {
            ShowToast(reason, ToastKind.Warn, 3f);
        }

        // ------------------------------------------------------------ 阶段一：准备

        public void ToggleToolSelect(string toolId)
        {
            if (phase != LevelPhase.Prepare) return;
            foreach (var t in toolCatalog)
            {
                if (t.id != toolId) continue;
                t.selected = !t.selected;
                RefreshAll();
                return;
            }
        }

        public void SelectRecordSheet(string id)
        {
            if (phase != LevelPhase.Prepare) return;
            selectedRecordSheet = id;
            RefreshAll();
        }

        public void ConfirmPrepareAndEnter()
        {
            if (phase != LevelPhase.Prepare) return;
            foreach (var t in toolCatalog) if (!t.selected) return;
            if (selectedRecordSheet != CorrectRecordSheetId) return;
            phase = LevelPhase.Inspect;
            view = "front";
            RefreshAll();
        }

        public void SwitchInspectView(string v)
        {
            if (phase != LevelPhase.Inspect) return;
            view = v;
            RefreshAll();
        }

        // ------------------------------------------------------------ 阶段二：运行巡视与记录表

        public void DoFieldCheck(string checkKey)
        {
            if (phase != LevelPhase.Inspect && phase != LevelPhase.PowerOff && phase != LevelPhase.PowerOn) return;
            if (!inspected.Contains(checkKey)) inspected.Add(checkKey);

            switch (checkKey)
            {
                case "cab_body":
                    FillField("ap_body", true);
                    ShowToast("外观检查①：柜体表面平整，无变形、无破损。结果已填入巡视记录表。", ToastKind.Good, 4f);
                    break;
                case "cab_door":
                    FillField("ap_door", true);
                    ShowToast("外观检查②：各柜柜门均已关闭严密，门锁完好。结果已填入巡视记录表。", ToastKind.Good, 4f);
                    break;
                case "cab_seal":
                    FillField("ap_seal", true);
                    ShowToast("外观检查③：柜门密封胶条完整无老化、弹性良好。结果已填入巡视记录表。", ToastKind.Good, 4f);
                    break;
                case "cab_run":
                    FillField("ap_noise", true);
                    FillField("ap_smell", true);
                    ShowToast("运行情况检查：现场无异常放电/振动响声，无焦糊异味。结果已填入巡视记录表。", ToastKind.Good, 4.5f);
                    break;
                case "meter_I":
                    FillField("i_a", true);
                    FillField("i_b", true);
                    FillField("i_c", true);
                    ShowToast("已查看进线柜三相电流：I_A=186A，I_B=192A，I_C=189A，三相平衡。已填入记录表。", ToastKind.Good, 4.5f);
                    TryAutoFillAnalysis();
                    break;
                case "inc_state":
                    FillGroupValues("incState", true);
                    ShowToast("已查看进线柜状态：断路器合闸、合闸红灯亮、弹簧已储能、储能灯亮。已填入记录表。", ToastKind.Good, 4.5f);
                    break;
                case "cap_state":
                    FillGroupValues("capState", true);
                    ShowToast("已查看补偿柜状态：投用开关合闸、已投用6路、控制器运行正常无报警、cosφ=0.95。已填入记录表。", ToastKind.Good, 4.8f);
                    break;
            }
            RefreshAll();
        }

        public void ClickVoltageKnob()
        {
            if (phase != LevelPhase.Inspect) return;
            voltGear = (voltGear + 1) % 3;
            voltRead[voltGear] = true;
            string[] keys = { "volt_AB", "volt_BC", "volt_CA" };
            string[] fieldIds = { "v_ab", "v_bc", "v_ca" };
            inspected.Add(keys[voltGear]);
            FillField(fieldIds[voltGear], true);

            string gearName = voltGear == 0 ? "AB" : voltGear == 1 ? "BC" : "CA";
            float val = voltGear == 0 ? 382.4f : voltGear == 1 ? 381.8f : 383.1f;
            int count = (voltRead[0] ? 1 : 0) + (voltRead[1] ? 1 : 0) + (voltRead[2] ? 1 : 0);
            ShowToast($"转换开关切至 {gearName} 档：线电压 = {val:0.0} V（已记录 {count}/3）",
                count == 3 ? ToastKind.Good : ToastKind.Info, 3.5f);
            TryAutoFillAnalysis();
            RefreshAll();
        }

        void TryAutoFillAnalysis()
        {
            if (!(voltRead[0] && voltRead[1] && voltRead[2])) return;
            if (!inspected.Contains("meter_I")) return;
            foreach (var f in recordFields)
            {
                if (f.group == "meterV" || f.group == "meterI")
                {
                    if (f.selected != f.correctIndex) return;
                }
            }
            foreach (var f in recordFields)
            {
                if (f.id != "v_ana") continue;
                if (f.selected >= 0) return;
                f.selected = f.correctIndex;
                ShowToast("数值分析：三相线电压 382V 左右、三相电流 186~192A，三相基本平衡，均在正常范围内。已填入记录表。",
                    ToastKind.Good, 4.2f);
                return;
            }
        }

        public void ViewOutLoop(int loopIndex)
        {
            if (phase != LevelPhase.Inspect) return;
            outLoopsViewed.Add(loopIndex);
            if (outLoopsViewed.Count >= 4)
            {
                FillGroupValues("outState", true);
                if (!inspected.Contains("out_state")) inspected.Add("out_state");
                ShowToast("出线柜回路1～4已全部查看：回路1/2/4合闸指示正常；回路3开关在合闸位但指示灯异常（故障回路：回路3）。已填入记录表。",
                    ToastKind.Good, 5f);
            }
            else
            {
                ShowToast($"已查看回路{loopIndex + 1}状态（出线柜已查看 {outLoopsViewed.Count}/4 回路）", ToastKind.Info, 3f);
            }
            RefreshAll();
        }

        void FillField(string id, bool correctValue)
        {
            foreach (var f in recordFields)
            {
                if (f.id != id) continue;
                f.selected = correctValue ? f.correctIndex : 0;
                return;
            }
        }

        void FillGroupValues(string group, bool correctValue)
        {
            foreach (var f in recordFields)
                if (f.group == group) f.selected = correctValue ? f.correctIndex : 0;
        }

        public void SetRecordField(string fieldId, int optionIndex)
        {
            foreach (var f in recordFields)
            {
                if (f.id != fieldId) continue;
                if (optionIndex < 0 || optionIndex >= f.options.Length) return;
                f.selected = optionIndex;
                if (uiReady) RefreshAll();
                return;
            }
        }

        public void OpenRecordModal(int section)
        {
            recordSection = Mathf.Clamp(section, 0, RecordSectionNames.Length - 1);
            inspectionModalOpen = true;
            if (uiReady) RefreshAll();
        }

        public void CloseRecordModal()
        {
            inspectionModalOpen = false;
            if (uiReady) RefreshAll();
        }

        public void SetRecordSection(int section)
        {
            recordSection = Mathf.Clamp(section, 0, RecordSectionNames.Length - 1);
            if (uiReady) RefreshAll();
        }

        public int RecordFilledCount
        {
            get
            {
                int n = 0;
                foreach (var f in recordFields) if (f.selected >= 0) n++;
                return n;
            }
        }

        bool GroupAllCorrect(string group)
        {
            bool any = false;
            foreach (var f in recordFields)
            {
                if (f.group != group) continue;
                any = true;
                if (f.selected != f.correctIndex) return false;
            }
            return any;
        }

        bool GroupFilled(string group)
        {
            foreach (var f in recordFields)
                if (f.group == group && f.selected < 0) return false;
            return true;
        }

        public bool InspectionAllDone()
        {
            bool app = inspected.Contains("cab_body") && inspected.Contains("cab_door") && inspected.Contains("cab_seal") && inspected.Contains("cab_run");
            bool meter = voltRead[0] && voltRead[1] && voltRead[2] && inspected.Contains("meter_I");
            bool state = inspected.Contains("inc_state") && inspected.Contains("cap_state") && outLoopsViewed.Count >= 4;
            bool hot = GetPointTag(HotCab, HotPoint) == "hot";
            return app && meter && state && hot;
        }

        public void RequestSubmitInspection()
        {
            if (phase != LevelPhase.Inspect) return;
            if (!InspectionAllDone()) { ShowToast("巡视尚未完成：请检查外观、仪表、各柜状态，并挂好“发热点”标示牌。", ToastKind.Warn, 3f); return; }
            CommitInspectionAndStartPowerOff();
        }

        void CommitInspectionAndStartPowerOff()
        {
            CloseConfirmModal();
            phase = LevelPhase.PowerOff;
            view = "mimic";
            inspectionModalOpen = false;
            simIncClosed = true; simCapClosed = true; simOutClosed = true;
            simOffStep = 0;
            tagToolActive = false;
            selectedTagId = null;
            ShowToast("进入停电操作：请先在模拟屏按【补偿柜 → 出线柜 → 进线柜】顺序模拟停电，再到现场柜前执行停电安全措施。",
                ToastKind.Warn, 6f);
            RefreshAll();
        }

        // ------------------------------------------------------------ 红外测温与挂牌

        public void SwitchThermalCab(int cab)
        {
            if (phase != LevelPhase.Inspect) return;
            thermalCab = Mathf.Clamp(cab, 0, 2);
            view = "thermal";
            RefreshAll();
        }

        public void ToggleThermalImaging()
        {
            if (phase != LevelPhase.Inspect) return;
            thermalImaging = !thermalImaging;
            RefreshAll();
        }

        public void SelectTagTool(string tagId)
        {
            if (phase != LevelPhase.Inspect) return;
            selectedTagId = tagId;
            tagToolActive = true;
            ShowToast(tagId == "hot" ? "已拿起‘发热点’标示牌：请点击柜内异常发热点的靶标挂牌。" : "已拿起‘此处积灰’标示牌：请点击积灰处的靶标挂牌。",
                ToastKind.Info, 3.5f);
            RefreshAll();
        }

        public string GetPointTag(int cab, int point)
        {
            string v;
            return pointTags.TryGetValue(cab + "_" + point, out v) ? v : null;
        }

        public void ClickThermalPoint(int cab, int point)
        {
            if (phase != LevelPhase.Inspect) return;
            if (view != "thermal") thermalCab = cab;

            // 点已有标示牌的位置：若未拿牌则取下，拿牌则换挂提示
            string exist = GetPointTag(cab, point);
            if (point != DustPointIndex)
            {
                float t = ThermalTemps[cab, point];
                lastIrCab = cab;
                lastIrPoint = point;
                measuredThermalPoints.Add(cab * 16 + point);
                tempMeasuredCabs.Add("cab" + cab);
                UpdateThermalRecordField(cab);
            }
            else
            {
                ShowToast("该处柜内隔板有明显积灰！请悬挂‘此处积灰’标示牌（下方工具条选牌后点击此靶标），后续停电后用干燥毛刷清除。",
                    ToastKind.Warn, 4.5f);
            }

            if (exist != null && !tagToolActive)
            {
                pointTags.Remove(cab + "_" + point);
                ShowToast("已取下该处的标示牌。", ToastKind.Info);
                RefreshAll();
                return;
            }

            if (tagToolActive && !string.IsNullOrEmpty(selectedTagId))
            {
                if (point != DustPointIndex && selectedTagId == "dust" && point == HotPoint)
                {
                    ShowToast("注意：该处正在异常发热，应挂‘发热点’标示牌，‘此处积灰’牌请挂在积灰处。", ToastKind.Warn, 4f);
                }
                pointTags[cab + "_" + point] = selectedTagId;
                if (selectedTagId == "hot" && cab == HotCab && point == HotPoint)
                {
                    FillField("th_cap", true);
                    FillField("th_pos", true);
                    inspected.Add("hot_tagged");
                    ShowToast("测温 118.6℃！确认补偿柜内断路器上部母线侧螺母松动过热，已在该故障点挂好‘发热点’标示牌并填入发热记录！",
                        ToastKind.Good, 5.2f);
                }
                else if (selectedTagId == "dust" && point == DustPointIndex)
                {
                    ShowToast("已在积灰处悬挂‘此处积灰’标示牌。停电维护清理时记得先摘除它再用干燥毛刷清扫。", ToastKind.Good, 4f);
                }
                else
                {
                    ShowToast("已在此处悬挂标示牌。如挂错位置可再次点击取下（发热点牌应挂在补偿柜异常发热点）。", ToastKind.Info, 4f);
                }
                tagToolActive = false;
                selectedTagId = null;
            }
            else if (point != DustPointIndex)
            {
                float t = ThermalTemps[cab, point];
                bool hot = t > 80f;
                string cabName = cab == 0 ? "进线柜" : cab == 1 ? "补偿柜" : "出线柜";
                string tip = $"红外测温：{cabName} · {ThermalNames[cab, point]} = {t:0.0} ℃ → " + (hot ? "异常发热（温度显著超标）！" : "温度正常");
                if (hot) tip += "\n请在下方工具条选择‘发热点’标示牌，再点此靶标挂牌！";
                ShowToast(tip, hot ? ToastKind.Bad : ToastKind.Info, 5f);
            }
            RefreshAll();
        }

        void UpdateThermalRecordField(int cab)
        {
            float maxT = 0f;
            for (int p = 0; p < 4; p++)
                if (measuredThermalPoints.Contains(cab * 16 + p)) maxT = Mathf.Max(maxT, ThermalTemps[cab, p]);
            bool abnormal = maxT > 80f;
            string fid = cab == 0 ? "th_inc" : cab == 1 ? "th_cap" : "th_out";
            inspected.Add(fid);
            foreach (var f in recordFields)
                if (f.id == fid) f.selected = abnormal ? 1 : 0;
            if (abnormal) FillField("th_pos", true);
        }

        // ------------------------------------------------------------ 阶段三：停电操作

        public void MimicToggle(string group)
        {
            if (phase != LevelPhase.PowerOff && phase != LevelPhase.PowerOn) return;
            view = "mimic";

            if (phase == LevelPhase.PowerOff)
            {
                string[] order = { "cap", "out", "inc" };
                string[] labels = { "补偿柜", "出线柜", "进线柜" };
                if (simOffStep >= 3)
                {
                    ShowToast("模拟屏停电已模拟完成，无需重复操作。请点击‘转现场柜前操作’。", ToastKind.Info);
                    return;
                }
                if (group != order[simOffStep])
                {
                    PenalizeOffSeq($"模拟停电顺序错误：应先停补偿柜 → 再停出线柜 → 最后停进线柜（当前应停 {labels[simOffStep]}）");
                    RefreshAll();
                    return;
                }
                if (group == "cap") simCapClosed = false;
                if (group == "out") simOutClosed = false;
                if (group == "inc") simIncClosed = false;
                simOffStep++;
                if (simOffStep >= 3)
                {
                    offMimicDone = true;
                    ShowToast("模拟屏模拟停电完成（补偿→出线→进线）！请点击下方‘转现场柜前操作’执行现场安全措施。", ToastKind.Good, 5f);
                }
                else
                {
                    ShowToast($"模拟屏已模拟停 {labels[simOffStep - 1]}，下一步模拟停 {labels[simOffStep]}。", ToastKind.Info);
                }
                RefreshAll();
                return;
            }

            // PowerOn 模拟送电：进线 → 出线 → 补偿
            string[] onOrder = { "inc", "out", "cap" };
            string[] onLabels = { "进线柜", "出线柜", "补偿柜" };
            if (simOnStep >= 3)
            {
                ShowToast("模拟屏送电已预演完成。请点击‘转现场柜前操作’执行现场送电。", ToastKind.Info);
                return;
            }
            if (group != onOrder[simOnStep])
            {
                PenalizeOnSeq($"模拟送电顺序错误：应先送进线柜 → 再送出线柜 → 最后送补偿柜（当前应送 {onLabels[simOnStep]}）");
                RefreshAll();
                return;
            }
            if (group == "inc") simIncClosed = true;
            if (group == "out") simOutClosed = true;
            if (group == "cap") simCapClosed = true;
            simOnStep++;
            if (simOnStep >= 3)
            {
                onMimicDone = true;
                ShowToast("模拟屏模拟送电完成（进线→出线→补偿）！注意：模拟只是预演，现场仍须先拆标示牌、拆接地线再合闸。", ToastKind.Good, 6f);
            }
            else
            {
                ShowToast($"模拟屏已预演送 {onLabels[simOnStep - 1]}，下一步预演送 {onLabels[simOnStep]}。", ToastKind.Info);
            }
            RefreshAll();
        }

        public void SwitchSiteView(string v)
        {
            if (phase != LevelPhase.PowerOff && phase != LevelPhase.PowerOn) return;
            if (v == "mimic" && view != "mimic")
            {
                // 回到模拟屏时保留现场状态
            }
            view = v;
            RefreshAll();
        }

        public void GoSiteFromMimic()
        {
            if (phase == LevelPhase.PowerOff)
            {
                if (offSiteStep == 0) view = "fence";
                else if (offSiteStep == 1) view = offSubStep == 0 ? "cap" : offSubStep == 1 ? "out" : "inc";
                else if (offSiteStep == 2 || offSiteStep == 3) view = "bus";
                else view = "inc";
            }
            else if (phase == LevelPhase.PowerOn)
            {
                if (onSiteStep == 0) view = "inc";
                else if (onSiteStep == 1) view = "bus";
                else if (onSiteStep == 2) view = onSubStep == 0 ? "inc" : onSubStep == 1 ? "out" : "cap";
                else if (onSiteStep == 3) view = "fence";
                else view = "inc";
            }
            RefreshAll();
            if (phase == LevelPhase.PowerOff && !offMimicDone)
                ShowToast("提醒：尚未在模拟屏完成停电模拟！请先回模拟屏完成顺序演示。", ToastKind.Warn, 4.5f);
            if (phase == LevelPhase.PowerOn && !onMimicDone)
                ShowToast("提醒：尚未在模拟屏完成送电模拟！请先回模拟屏完成顺序演示。", ToastKind.Warn, 4.5f);
        }

        // 柜面开关统一入口（巡视时仅查看；停电/送电按严格顺序执行）
        public void OnSwitchClicked(string id)
        {
            if (phase == LevelPhase.Inspect)
            {
                if (id == "cap") DoFieldCheck("cap_state");
                else if (id == "inc") DoFieldCheck("inc_state");
                else if (id.StartsWith("out"))
                {
                    int idx = int.Parse(id.Substring(3));
                    ViewOutLoop(idx);
                }
                return;
            }

            if (phase == LevelPhase.PowerOff)
            {
                if (!offMimicDone) { PenalizeOffNoMimic(); ShowToast("停电前必须先在模拟屏模拟停电！请点上方‘模拟屏’标签完成模拟操作。", ToastKind.Bad, 4.5f); RefreshAll(); return; }
                if (offSiteStep == 0)
                {
                    PenalizeOffSeq("未设置安全围栏并挂‘禁止入内’牌就开始停电（缺少停电步骤或顺序错误）");
                    ShowToast("请先完成停电第一步：设置安全围栏并悬挂‘禁止入内’标示牌。", ToastKind.Bad, 4f);
                    RefreshAll();
                    return;
                }
                if (offSiteStep == 1)
                {
                    if (id == "cap")
                    {
                        if (offSubStep != 0) { ShowToast("补偿柜已分闸，请继续按顺序停电。", ToastKind.Info); return; }
                        capSwitchClosed = false;
                        offSubStep = 1;
                        view = "out";
                        ShowToast("补偿柜投用开关已断开（退出运行）。下一步：断开出线柜回路1～4开关。", ToastKind.Good, 4f);
                        RefreshAll();
                        return;
                    }
                    if (id.StartsWith("out"))
                    {
                        if (offSubStep < 1)
                        {
                            PenalizeOffSeq("停电顺序错误：应先停补偿柜，再停出线柜，最后停进线柜（当前须先停补偿柜）");
                            RefreshAll();
                            return;
                        }
                        if (offSubStep > 1) { ShowToast("出线柜已全部停电，请前往进线柜断开 401 断路器。", ToastKind.Info); return; }
                        int r = int.Parse(id.Substring(3));
                        outSwitchClosed[r] = false;
                        int remain = 0;
                        for (int i = 0; i < 4; i++) if (outSwitchClosed[i]) remain++;
                        if (remain == 0)
                        {
                            offSubStep = 2;
                            view = "inc";
                            ShowToast("出线柜回路1～4已全部断开！下一步（最后停电）：到进线柜断开进线断路器 401。", ToastKind.Good, 4.5f);
                        }
                        else
                        {
                            ShowToast($"已断开出线回路{r + 1}，出线柜还剩 {remain} 路未断开。", ToastKind.Info, 2.8f);
                        }
                        RefreshAll();
                        return;
                    }
                    if (id == "inc")
                    {
                        if (offSubStep < 2)
                        {
                            PenalizeOffSeq("停电顺序错误：进线柜必须最后停电！须按补偿柜 → 出线柜 → 进线柜顺序停电");
                            RefreshAll();
                            return;
                        }
                        incBreakerClosed = false;
                        offSubStep = 3;
                        offSiteStep = 2;
                        view = "bus";
                        ShowToast("进线断路器 401 已分闸（分闸绿灯亮，母线失电）。下一步：验电——先按验电笔自检键自检，再对 L1/L2/L3 三相验电。",
                            ToastKind.Good, 5.5f);
                        RefreshAll();
                        return;
                    }
                }
                if (offSiteStep >= 2)
                {
                    ShowToast("线路已停电并采取接地保护措施，接地线未拆除前严禁再操作合闸。", ToastKind.Warn, 3.5f);
                    RefreshAll();
                }
                return;
            }

            if (phase == LevelPhase.PowerOn)
            {
                if (!onMimicDone) { PenalizeOnNoMimic(); ShowToast("送电前必须先在模拟屏模拟送电！请点上方‘模拟屏’标签完成模拟。", ToastKind.Bad, 4.5f); RefreshAll(); return; }
                if (noCloseSignOnInc) { PenalizeOnSeq("未拆除‘禁止合闸，有人工作！’标示牌就试图合闸"); ShowToast("必须先拆除进线柜‘禁止合闸’标示牌！", ToastKind.Bad, 4f); RefreshAll(); return; }
                bool anyGround = false;
                for (int i = 0; i < 4; i++) if (clampAttached[i]) anyGround = true;
                if (anyGround) { PenalizeOnSeq("低压接地线尚未拆除就试图合闸送电"); ShowToast("严禁带接地线合闸！必须先拆除低压接地线！", ToastKind.Bad, 4f); RefreshAll(); return; }

                if (onSiteStep != 2)
                {
                    if (onSiteStep < 2) ShowToast("请先按现场送电步骤拆除标示牌与低压接地线后再合闸。", ToastKind.Warn);
                    else ShowToast("柜面送电已完成，请勿重复操作断路器。", ToastKind.Info);
                    RefreshAll();
                    return;
                }

                if (id == "inc")
                {
                    if (onSubStep != 0) { ShowToast("进线柜已合闸。", ToastKind.Info); return; }
                    incBreakerClosed = true;
                    onSubStep = 1;
                    view = "out";
                    ShowToast("进线柜 401 已合闸送电（合闸红灯亮）！下一步：到出线柜依次合上回路1～4开关。", ToastKind.Good, 4f);
                    RefreshAll();
                    return;
                }
                if (id.StartsWith("out"))
                {
                    if (onSubStep < 1)
                    {
                        PenalizeOnSeq("送电顺序错误：应先送进线柜，再送出线柜，最后送补偿柜");
                        RefreshAll();
                        return;
                    }
                    int r = int.Parse(id.Substring(3));
                    outSwitchClosed[r] = true;
                    out3IndicatorFault = false;
                    int remain = 0;
                    for (int i = 0; i < 4; i++) if (!outSwitchClosed[i]) remain++;
                    if (remain == 0)
                    {
                        if (onSubStep == 1) onSubStep = 2;
                        view = "cap";
                        ShowToast("出线柜回路1～4已全部合闸送电！最后：到补偿柜合上电容器投用开关。", ToastKind.Good, 4.2f);
                    }
                    else ShowToast($"已合上出线回路{r + 1}，还剩 {remain} 路待合闸。", ToastKind.Info, 2.8f);
                    RefreshAll();
                    return;
                }
                if (id == "cap")
                {
                    if (onSubStep < 2)
                    {
                        PenalizeOnSeq("送电顺序错误：补偿柜必须最后送电！请先送完进线柜与出线柜");
                        RefreshAll();
                        return;
                    }
                    if (capSwitchClosed) { ShowToast("补偿柜已在合闸投用状态。", ToastKind.Info); return; }
                    capSwitchClosed = true;
                    onSubStep = 3;
                    onSiteStep = 3;
                    view = "fence";
                    ShowToast("补偿柜投用开关已合上（电容器投入运行）！最后收尾：拆除围栏上的‘禁止入内’标示牌和安全围栏。", ToastKind.Good, 5f);
                    RefreshAll();
                    return;
                }
            }

            ShowToast("维护作业期间严禁合闸操作开关。", ToastKind.Warn);
        }

        public void ToggleFence()
        {
            if (phase != LevelPhase.PowerOff) { RemoveFenceInPowerOn(); return; }
            if (offSiteStep != 0)
            {
                ShowToast(offSiteStep >= 4 || fenceSet ? "安全围栏已设置，停电期间须保持围栏防护。" : "当前不在围栏设置步骤。", ToastKind.Info);
                return;
            }
            if (!offMimicDone)
            {
                PenalizeOffNoMimic();
                ShowToast("请先在模拟屏完成停电模拟，再来现场设置围栏！", ToastKind.Bad, 4f);
                RefreshAll();
                return;
            }
            if (!fenceSet)
            {
                fenceSet = true;
                offSignPromptActive = true;
                ShowToast("安全围栏已设置！下一步：从下方标示牌中选择‘禁止入内’悬挂在围栏上。", ToastKind.Good, 4f);
            }
            RefreshAll();
        }

        void RemoveFenceInPowerOn()
        {
            if (phase != LevelPhase.PowerOn) return;
            if (onSiteStep != 3) { ShowToast("当前不在拆除围栏步骤。", ToastKind.Info); return; }
            if (noInsideSignHung) { ShowToast("请先点击围栏上的‘禁止入内’标示牌将其摘除，再拆除安全围栏。", ToastKind.Warn); return; }
            fenceSet = false;
            onSiteStep = 4;
            ShowToast("‘禁止入内’标示牌与安全围栏均已拆除，送电及现场清理全部完成！请点击底部‘进入场地整理’。", ToastKind.Good, 5f);
            RefreshAll();
        }

        public void HangFenceTagChoice(int choiceIndex)
        {
            // choiceIndex: 0=禁止入内 1=禁止合闸有人工作 2=在此工作
            if (phase != LevelPhase.PowerOff || offSiteStep != 0 || !fenceSet) return;
            if (choiceIndex == 0)
            {
                noInsideSignHung = true;
                offSignPromptActive = false;
                offSiteStep = 1;
                offSubStep = 0;
                view = "cap";
                ShowToast("已在围栏上悬挂‘禁止入内’标示牌！开始柜前停电：先断开补偿柜投用开关。", ToastKind.Good, 5f);
                RefreshAll();
            }
            else
            {
                PenalizeOffSeq("标示牌使用错误：安全围栏上应悬挂‘禁止入内’标示牌");
                RefreshAll();
            }
        }

        public void PenSelfCheck()
        {
            if (phase != LevelPhase.PowerOff) return;
            if (offSiteStep != 2)
            {
                ShowToast("完成柜前停电并分闸进线断路器后，再进入验电环节。", ToastKind.Info);
                return;
            }
            penSelfTested = true;
            selfTestFlash = 1.5f;
            ShowToast("按下低压验电笔自检键：声光报警正常，验电笔完好！请依次点击母排上的 L1、L2、L3 触点验电。", ToastKind.Good, 4.5f);
            RefreshAll();
        }

        public void TestPhasePoint(int phaseIndex)
        {
            if (phase != LevelPhase.PowerOff || phaseIndex < 0 || phaseIndex > 2) return;
            if (offSiteStep < 2) { ShowToast("请先完成柜前停电（停补偿→停出线→停进线）再验电。", ToastKind.Warn); return; }
            if (offSiteStep > 2) { ShowToast("三相验电已完成，继续后续步骤。", ToastKind.Info); return; }
            if (!penSelfTested)
            {
                PenalizeOffSeq("未进行验电笔自检就验电（验电操作步骤不规范）");
                ShowToast("验电前必须先按验电笔自检键做自检！请先点击‘验电笔自检’。", ToastKind.Bad, 4f);
                RefreshAll();
                return;
            }
            phaseTested[phaseIndex] = true;
            string[] pn = { "L1（黄相）", "L2（绿相）", "L3（红相）" };
            int done = (phaseTested[0] ? 1 : 0) + (phaseTested[1] ? 1 : 0) + (phaseTested[2] ? 1 : 0);
            if (done >= 3)
            {
                offSiteStep = 3;
                ShowToast("L1、L2、L3 三相验电笔均不亮，确认三相无电！下一步：挂设低压接地线（先接 PE 接地端子，再按黄→绿→红挂导体端）。",
                    ToastKind.Good, 5.5f);
            }
            else
            {
                ShowToast($"{pn[phaseIndex]}验电：验电笔不亮，确认无电（已验 {done}/3 相）。", ToastKind.Good, 3f);
            }
            RefreshAll();
        }

        public void SelectGroundClamp(int clampIndex)
        {
            if (clampIndex < 0 || clampIndex > 3) return;
            if (clampAttached[clampIndex]) { ShowToast("该线夹已经挂设好。", ToastKind.Info); return; }
            heldClamp = clampIndex;
            string[] cn = { "接地端夹（黑色）", "导体夹 L1（黄色）", "导体夹 L2（绿色）", "导体夹 L3（红色）" };
            ShowToast($"已拿起 {cn[clampIndex]}：请点击母排上的对应挂点，或直接拖拽线夹到挂点。", ToastKind.Info, 3.2f);
            RefreshAll();
        }

        public void TryAttachGround(int clampIndex, int terminalIndex)
        {
            // terminalIndex: 0=PE接地端子, 1=L1母排, 2=L2母排, 3=L3母排
            if (phase != LevelPhase.PowerOff || offSiteStep != 3)
            {
                if (phase == LevelPhase.PowerOff && offSiteStep < 3)
                    ShowToast(offSiteStep == 2 ? "请先完成三相验电后再挂设接地线！" : "请按停电顺序完成前面步骤后再挂接地线。", ToastKind.Warn, 3.5f);
                RefreshAll();
                return;
            }
            if (clampIndex < 0 || clampIndex > 3) return;
            if (clampAttached[clampIndex]) { heldClamp = -1; RefreshAll(); return; }

            if (clampIndex != terminalIndex)
            {
                PenalizeOffSeq("接地线夹具颜色与相序不匹配（须黄对 L1、绿对 L2、红对 L3）");
                RefreshAll();
                return;
            }

            if (clampIndex == 0)
            {
                clampAttached[0] = true;
                heldClamp = -1;
                ShowToast("接地端夹已接至 PE 接地端子！下一步按黄(L1)→绿(L2)→红(L3)顺序挂三相导体端。", ToastKind.Good, 4f);
                RefreshAll();
                return;
            }

            if (!clampAttached[0])
            {
                PenalizeOffSeq("挂接地线顺序错误：必须先接接地端子（PE），后接三相导体端");
                RefreshAll();
                return;
            }

            int nextClamp = !clampAttached[1] ? 1 : (!clampAttached[2] ? 2 : 3);

            if (clampIndex != nextClamp)
            {
                string[] expectNames = { "", "L1（黄）", "L2（绿）", "L3（红）" };
                PenalizeOffSeq($"挂导体端未按黄绿红顺序（当前应先挂 {expectNames[nextClamp]}）");
                RefreshAll();
                return;
            }

            clampAttached[clampIndex] = true;
            heldClamp = -1;
            bool allDone = clampAttached[0] && clampAttached[1] && clampAttached[2] && clampAttached[3];
            if (allDone)
            {
                offSiteStep = 4;
                view = "inc";
                ShowToast("低压接地线挂设完毕（PE接地端→黄→绿→红）！下一步：在进线柜悬挂‘禁止合闸，有人工作！’标示牌。", ToastKind.Good, 5.5f);
            }
            else
            {
                string[] nextNames = { "", "L1（黄）", "L2（绿）", "L3（红）" };
                int after = clampAttached[1] ? (clampAttached[2] ? 3 : 2) : 1;
                ShowToast($"已挂接该相导体端，下一相请挂 {nextNames[after]}。", ToastKind.Info, 3f);
            }
            RefreshAll();
        }

        public void HangOffSignChoice(int choiceIndex)
        {
            // choiceIndex: 0=禁止合闸有人工作 1=禁止入内 2=发热点
            if (phase != LevelPhase.PowerOff || offSiteStep != 4)
            {
                ShowToast("完成停电与接地线挂设后，再悬挂‘禁止合闸’标示牌。", ToastKind.Info);
                return;
            }
            if (choiceIndex == 0)
            {
                noCloseSignOnInc = true;
                offSiteStep = 5;
                view = "inc";
                ShowToast("已在进线柜悬挂‘禁止合闸，有人工作！’标示牌！全部停电安全措施完成，可进入设备维护。", ToastKind.Good, 5.5f);
                RefreshAll();
            }
            else
            {
                PenalizeOffSeq("标示牌错误：停电检修须在进线柜悬挂‘禁止合闸，有人工作！’标示牌");
                RefreshAll();
            }
        }

        public void RequestEnterService()
        {
            if (phase != LevelPhase.PowerOff) return;
            if (offSiteStep < 5)
            {
                ShowToast("停电安全措施尚未全部完成，严禁开门进行柜内维护！", ToastKind.Bad, 4f);
                return;
            }
            EnterService();
        }

        void EnterService()
        {
            phase = LevelPhase.Service;
            view = "service";
            // 保证维护步骤标示牌就位（第8项挂签分数已独立结算）
            pointTags[HotCab + "_" + HotPoint] = "hot";
            pointTags[HotCab + "_" + DustPointIndex] = "dust";
            maintTool = null;
            hotTagRemoved = false; nutTightened = false; dustTagRemoved = false; dustCleaned = false;
            nutTurns = 0; dustWipes = 0;
            nutAngle = -28f; nutAngleTarget = -28f;
            ShowToast("进入设备维护（确认已停电接地）：第一步点击摘除发热点的‘发热点’标示牌。", ToastKind.Info, 5f);
            RefreshAll();
        }

        // ------------------------------------------------------------ 阶段四：维护

        public void SelectMaintTool(string toolId)
        {
            if (phase != LevelPhase.Service) return;
            maintTool = toolId;
            string name = toolId == "wrench" ? "活动扳手" : toolId == "brush" ? "干燥毛刷" : toolId == "screwdriver" ? "螺丝刀" : "钢丝刷";
            ShowToast($"已选用工具：{name}", ToastKind.Info, 2f);
            RefreshAll();
        }

        public void MaintenanceClickHotTag()
        {
            if (phase != LevelPhase.Service) return;
            if (hotTagRemoved) { ShowToast("‘发热点’标示牌已摘除。", ToastKind.Info); return; }
            hotTagRemoved = true;
            pointTags.Remove(HotCab + "_" + HotPoint);
            ShowToast("已摘除‘发热点’标示牌。下一步：在下方选择‘活动扳手’，点击松动螺母将其拧紧（共拧3次）。", ToastKind.Good, 4.5f);
            RefreshAll();
        }

        public void MaintenanceClickNut()
        {
            if (phase != LevelPhase.Service) return;
            if (!hotTagRemoved) { ShowToast("排故规范：请先摘除故障点上的‘发热点’标示牌，再紧固螺母！", ToastKind.Warn, 4f); return; }
            if (nutTightened) { ShowToast("螺母已紧固到位，发热故障已排除。", ToastKind.Info); return; }
            if (maintTool != "wrench") { ShowToast("紧固螺母应使用扳手！请点击下方工具栏的‘活动扳手’后再点螺母。", ToastKind.Warn, 3.5f); return; }

            nutTurns++;
            nutAngleTarget += 150f;
            if (nutTurns >= 3)
            {
                nutTightened = true;
                ShowToast("松动螺母已紧固到位（螺母归正，接触电阻恢复正常，发热消除）！下一步：清洁除尘——摘除‘此处积灰’标示牌。", ToastKind.Good, 5f);
            }
            else
            {
                ShowToast($"正在用扳手紧固松动螺母…（{nutTurns}/3）", ToastKind.Info, 2f);
            }
            RefreshAll();
        }

        public void MaintenanceClickDustTag()
        {
            if (phase != LevelPhase.Service) return;
            if (!nutTightened) { ShowToast("请按维护顺序先排除发热故障（紧固螺母），再进行清洁除尘。", ToastKind.Warn, 3.5f); return; }
            if (dustTagRemoved) { ShowToast("‘此处积灰’标示牌已摘除。", ToastKind.Info); return; }
            dustTagRemoved = true;
            pointTags.Remove(HotCab + "_" + DustPointIndex);
            ShowToast("已摘除‘此处积灰’标示牌。下一步：选择下方‘干燥毛刷’，点击积灰处清扫（共清扫4次）。", ToastKind.Good, 4.5f);
            RefreshAll();
        }

        public void MaintenanceClickDustArea()
        {
            if (phase != LevelPhase.Service) return;
            if (!nutTightened) { ShowToast("请先完成故障排除（紧固发热螺母）再清洁除尘。", ToastKind.Warn); return; }
            if (!dustTagRemoved) { ShowToast("清洁除尘前须先摘除‘此处积灰’标示牌。", ToastKind.Warn); return; }
            if (dustCleaned) { ShowToast("积灰已清除干净。", ToastKind.Info); return; }
            if (maintTool != "brush")
            {
                ShowToast(maintTool == "wirebrush" ? "清洁除尘必须使用干燥毛刷！钢丝刷会损伤母排。" : "请先在下方工具栏选择‘干燥毛刷’再清扫积灰。", ToastKind.Warn, 3.8f);
                return;
            }
            dustWipes++;
            brushSwing = 0.45f;
            if (dustWipes >= 4)
            {
                dustCleaned = true;
                ShowToast("积灰已用干燥毛刷清除干净！故障排除与清洁除尘全部完成，可前往模拟屏送电。", ToastKind.Good, 5.5f);
            }
            else
            {
                ShowToast($"正在用干燥毛刷清扫积灰…（{dustWipes}/4）", ToastKind.Info, 2f);
            }
            RefreshAll();
        }

        public void RequestGoPowerOnFromService()
        {
            if (phase != LevelPhase.Service) return;
            if (!nutTightened || !dustCleaned) { ShowToast("维护尚未完成：请先紧固螺母并清扫积灰。", ToastKind.Warn, 3f); return; }
            StartPowerOnPhase();
        }

        void StartPowerOnPhase()
        {
            phase = LevelPhase.PowerOn;
            view = "mimic";
            simIncClosed = false; simOutClosed = false; simCapClosed = false;
            simOnStep = 0;
            onMimicDone = false;
            maintTool = null;
            ShowToast("进入送电操作：请先在模拟屏按【进线柜 → 出线柜 → 补偿柜】顺序模拟送电，再回现场拆牌、拆接地线、正式送电。",
                ToastKind.Warn, 6f);
            RefreshAll();
        }

        // ------------------------------------------------------------ 阶段五：送电现场收尾

        public void ClickIncNoCloseSign()
        {
            if (phase != LevelPhase.PowerOn) return;
            if (onSiteStep != 0) { ShowToast("‘禁止合闸’标示牌已拆除。", ToastKind.Info); return; }
            if (!onMimicDone)
            {
                PenalizeOnNoMimic();
                ShowToast("请先在模拟屏完成送电模拟预演，再回现场拆除标示牌！", ToastKind.Bad, 4f);
                RefreshAll();
                return;
            }
            noCloseSignOnInc = false;
            onSiteStep = 1;
            view = "bus";
            ShowToast("已拆除进线柜‘禁止合闸，有人工作！’标示牌。下一步：拆除低压接地线——先点击拆下三相导体端夹，最后拆 PE 接地端夹！",
                ToastKind.Good, 5.5f);
            RefreshAll();
        }

        public void ClickAttachedClamp(int clampIndex)
        {
            if (phase == LevelPhase.PowerOff)
            {
                ShowToast("低压接地线已挂设牢固，在拆除步骤前不得取下。", ToastKind.Info, 3f);
                return;
            }
            if (phase != LevelPhase.PowerOn) return;
            if (onSiteStep != 1) { ShowToast("当前不在拆接地线步骤。", ToastKind.Info); return; }
            if (!onMimicDone) { PenalizeOnNoMimic(); RefreshAll(); return; }
            if (!clampAttached[clampIndex]) return;

            if (clampIndex == 0)
            {
                if (clampAttached[1] || clampAttached[2] || clampAttached[3])
                {
                    PenalizeOnSeq("拆接地线顺序错误：必须先拆导体端、后拆接地端（当前三相导体夹未拆完就拆接地夹）");
                    RefreshAll();
                    return;
                }
                clampAttached[0] = false;
                onSiteStep = 2;
                onSubStep = 0;
                view = "inc";
                ShowToast("PE 接地端夹已拆除，低压接地线全部撤除！下一步：按【进线柜 → 出线柜 → 补偿柜】顺序合闸送电。", ToastKind.Good, 5f);
                RefreshAll();
                return;
            }

            clampAttached[clampIndex] = false;
            bool conductorsLeft = clampAttached[1] || clampAttached[2] || clampAttached[3];
            if (!conductorsLeft)
                ShowToast("三相导体端夹已全部拆除！最后请点击拆除 PE 接地端子上的接地夹。", ToastKind.Good, 4f);
            else
                ShowToast("已拆除一个导体端夹，继续拆除其余导体端夹（接地端夹最后拆）。", ToastKind.Info, 3f);
            RefreshAll();
        }

        public void ClickFenceNoInsideSign()
        {
            if (phase != LevelPhase.PowerOn) return;
            if (onSiteStep != 3)
            {
                if (phase == LevelPhase.PowerOn) ShowToast("须完成现场合闸送电（进线→出线→补偿）后，最后拆除‘禁止入内’牌和围栏。", ToastKind.Info);
                return;
            }
            if (!noInsideSignHung) { ShowToast("‘禁止入内’标示牌已摘除，请点击‘拆除安全围栏’。", ToastKind.Info); return; }
            noInsideSignHung = false;
            ShowToast("已摘除围栏上的‘禁止入内’标示牌。请点击下方‘拆除安全围栏’撤去围栏。", ToastKind.Good, 4f);
            RefreshAll();
        }

        // ------------------------------------------------------------ 阶段六：整理场地

        public void RequestEnterCleanup()
        {
            if (phase != LevelPhase.PowerOn || onSiteStep < 4) return;
            phase = LevelPhase.Cleanup;
            view = "cleanup";
            ShowToast("最后一步：将使用过的工器具放回指定位置（点击待归位物品即可归架），并点击清理现场杂物，完成后交卷。",
                ToastKind.Info, 5.5f);
            RefreshAll();
        }

        public void PlaceCleanupItem(int index)
        {
            if (phase != LevelPhase.Cleanup || index < 0 || index >= cleanupPlaced.Length) return;
            if (cleanupPlaced[index]) return;
            cleanupPlaced[index] = true;
            bool all = true;
            for (int i = 0; i < cleanupPlaced.Length; i++) if (!cleanupPlaced[i]) all = false;
            if (all) ShowToast("全部工器具已放置到指定位置！接着清理地面杂物后点击‘交卷’。", ToastKind.Good, 4f);
            RefreshAll();
        }

        public void ClearDebris(int index)
        {
            if (phase != LevelPhase.Cleanup || index < 0 || index >= debrisCleared.Length) return;
            if (debrisCleared[index]) return;
            debrisCleared[index] = true;
            bool all = true;
            for (int i = 0; i < debrisCleared.Length; i++) if (!debrisCleared[i]) all = false;
            if (all) ShowToast("现场杂物已全部清理干净！可以点击‘交卷’完成本关。", ToastKind.Good, 4f);
            RefreshAll();
        }

        public void SubmitCleanupAndFinish()
        {
            if (phase != LevelPhase.Cleanup) return;
            bool allPlaced = true;
            foreach (bool b in cleanupPlaced) if (!b) allPlaced = false;
            bool allCleared = true;
            foreach (bool b in debrisCleared) if (!b) allCleared = false;
            if (!allPlaced || !allCleared) { ShowToast("还有工器具未归位或杂物未清理。", ToastKind.Warn, 3f); return; }
            FinishExam();
        }

        void FinishExam()
        {
            if (phase == LevelPhase.Done) return;
            inspectionModalOpen = false;
            CloseConfirmModal();
            phase = LevelPhase.Done;
            if (uiReady) RefreshAll();
        }

        // ------------------------------------------------------------ Update 动画

        void Update()
        {
            if (!built || phase == LevelPhase.Done) return;

            float dt = Time.deltaTime;


            if (voltKnobRt != null)
            {
                float[] knobAngles = { 0f, -120f, -240f };
                float target = knobAngles[voltGear];
                float cur = voltKnobRt.localEulerAngles.z;
                voltKnobRt.localEulerAngles = new Vector3(0, 0, Mathf.LerpAngle(cur, target, Mathf.Clamp01(dt * 10f)));
            }

            // 螺母旋转
            nutAngle = Mathf.Lerp(nutAngle, nutAngleTarget, Mathf.Clamp01(dt * 8f));
            if (nutRectRt != null) nutRectRt.localEulerAngles = new Vector3(0, 0, nutAngle);

            // 电压转换开关指针平滑摆动
            if (voltNeedleRt != null)
            {
                float[] scaleAngles = { 19f, 16.5f, 21.5f };
                float curZ = voltNeedleRt.localEulerAngles.z;
                if (curZ > 180f) curZ -= 360f;
                voltNeedleRt.localEulerAngles = new Vector3(0, 0, Mathf.Lerp(curZ, scaleAngles[voltGear], Mathf.Clamp01(dt * 9f)));
            }

            // 发热红晕脉动
            if (heatGlowRt != null && heatGlowImg != null)
            {
                bool show = phase == LevelPhase.Service && !nutTightened;
                if (heatGlowRt.gameObject.activeSelf != show) heatGlowRt.gameObject.SetActive(show);
                if (show)
                {
                    float pulse = 0.65f + 0.35f * Mathf.Sin(Time.time * 4f);
                    heatGlowImg.color = new Color(1f, 0.22f, 0.08f, 0.48f * pulse);
                    float s = 1f + 0.08f * Mathf.Sin(Time.time * 4f);
                    heatGlowRt.localScale = new Vector3(s, s, 1f);
                }
            }

            if (selfTestFlash > 0f) selfTestFlash -= dt;
            if (brushSwing > 0f) brushSwing -= dt;
            if (laserFlash > 0f) laserFlash -= dt;

            if (brushPreviewImg != null && brushSwing > 0f)
            {
                brushPreviewImg.rectTransform.localEulerAngles = new Vector3(0, 0, Mathf.Sin(Time.time * 28f) * 22f);
            }
        }
    }

    public enum ToastKind { Info, Good, Warn, Bad }
}
