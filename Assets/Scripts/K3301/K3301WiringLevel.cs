using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace K3301Wiring
{
    /// <summary>
    /// K33-01 施工现场临时用电搭设 · 纯接线专项（选电缆 + TN-S 箱间/负载接线 + 螺钉复紧 + 接线评分）。
    /// 依据题库 030101-K33-01 电路图（第 56 页）与评分标准（第 5/6/7 项）：
    /// 总配电箱 ↔ 分配电箱 YC-5×6 五芯；分配电箱 → 动力开关箱 YC-4×4 四芯（三火一地）；
    /// 分配电箱 → 照明开关箱 YC-3×4 三芯（一火一零一地）；照明/动力开关箱出线接照明灯与三相电机；
    /// 另含 1 处箱门黄绿保护线维修补装。不含通电测试、仪表检测与拆线整理。
    /// 螺钉交互遵循项目 WIRING_SCREWDRIVER_STANDARD.md（拧松出橙圈 → 接线 → 复紧后校验）。
    /// </summary>
    public partial class K3301WiringLevel : MonoBehaviour
    {
        public const string TargetSceneName = "K3301";
        const string ResDir = "K3301";

        enum CablePack { YC5 = 0, YC4 = 1, YC3 = 2, DoorPE = 3 }
        enum ColorKind { L1 = 0, L2 = 1, L3 = 2, L = 3, N = 4, PE = 5 }

        sealed class CableDef
        {
            public CablePack pack;
            public string name;
            public string shortName;
            public string sub;
            public ColorKind[] colors;
        }

        sealed class TermDef
        {
            public string id, title, tag;
        }

        sealed class Term
        {
            public string id, title, tag;
            public bool loose;
            public bool active;     // 是否属于当前子关（可操作）
            public int segOf = -1;  // 该端子所属的接线段（子关）
            public RectTransform rt;
            public RectTransform screwRt;
            public Image halo, border, screwHead, screwCross;
            public float screwAngle;
            public float punch;
            public Vector2 basePos;
            public string group;
        }

        sealed class Wire
        {
            public Term a, b;
            public CablePack pack;
            public ColorKind color;
            public List<Image> segs = new List<Image>();
            public Image endA, endB;
            public Button midBtn;
            public GameObject midGo;
        }

        sealed class WireRule
        {
            public int segIdx;
            public List<Term> endsA = new List<Term>();
            public List<Term> endsB = new List<Term>();
            public CablePack pack;
            public ColorKind color;
            public string hint;
            public string label; // 用于错误提示的回路名

            public bool Matches(Term x, Term y)
            {
                return (endsA.Contains(x) && endsB.Contains(y)) || (endsB.Contains(x) && endsA.Contains(y));
            }
        }

        sealed class SegInfo
        {
            public string title, spec, hint;
            public CablePack pack;
        }

        public const int SubCount = 6;

        static readonly Dictionary<ColorKind, Color> KindColors = new Dictionary<ColorKind, Color>
        {
            { ColorKind.L1, new Color(0.95f, 0.75f, 0.06f, 1f) }, // 黄相线
            { ColorKind.L2, new Color(0.13f, 0.68f, 0.29f, 1f) }, // 绿相线
            { ColorKind.L3, new Color(0.89f, 0.20f, 0.18f, 1f) }, // 红相线
            { ColorKind.L,  new Color(0.88f, 0.21f, 0.18f, 1f) }, // 单相火红
            { ColorKind.N,  new Color(0.18f, 0.44f, 0.89f, 1f) }, // N 蓝
            { ColorKind.PE, new Color(0.62f, 0.76f, 0.18f, 1f) }, // PE 黄绿
        };

        static readonly Dictionary<ColorKind, string> KindNames = new Dictionary<ColorKind, string>
        {
            { ColorKind.L1, "L1 黄" },
            { ColorKind.L2, "L2 绿" },
            { ColorKind.L3, "L3 红" },
            { ColorKind.L,  "L 红（火）" },
            { ColorKind.N,  "N 蓝（零）" },
            { ColorKind.PE, "PE 黄绿（地）" },
        };

        // ------------------------------------------------------------ 运行状态
        bool built;
        int curSub;                     // 当前子关 0..5（对应接线段 ①..⑥）
        readonly bool[] subPassed = new bool[SubCount];
        CablePack curPack = CablePack.YC5;
        ColorKind curColor = ColorKind.L1;
        bool screwMode, stripMode;
        Term wireStart;
        float previewTimer;
        int score = 100;
        float levelTime;
        bool checkPassed, modalOpen;
        string tipText = "";
        Color tipColor = Color.white;

        readonly List<CableDef> cableDefs = new List<CableDef>();
        readonly List<Term> terms = new List<Term>();
        readonly Dictionary<string, Term> termMap = new Dictionary<string, Term>();
        readonly List<Wire> wires = new List<Wire>();
        readonly List<WireRule> rules = new List<WireRule>();
        readonly List<WireRule> activeRules = new List<WireRule>();
        readonly List<Term> activeTerms = new List<Term>();
        readonly List<SegInfo> segs = new List<SegInfo>();
        readonly List<RectTransform> confetti = new List<RectTransform>();
        readonly List<Vector2> confettiVel = new List<Vector2>();

        public int CurrentSub { get { return curSub; } }
        public bool IsSubPassed(int sub) { return sub >= 0 && sub < SubCount && subPassed[sub]; }

        // UI 引用
        Canvas canvas;
        RectTransform root, stageRect, boardLayer, wireLayer, termLayer, fxLayer, modalLayer;
        Text tipTextComp, doorStatusText, checkBtnText;
        readonly Image[] packBtns = new Image[4];
        readonly Text[] packTexts = new Text[4];
        Image screwdriverBtnBg, stripBtnBg, screwdriverIcon;
        RectTransform screwdriverFloatRt;
        readonly List<Button> colorButtons = new List<Button>();
        readonly List<Image> colorBtnBg = new List<Image>();
        readonly List<Text> colorBtnText = new List<Text>();
        RectTransform colorBarRt;

        Sprite circleSprite, ringSprite, screwHeadSprite, screwCrossSprite, whiteSprite;
        Sprite panelSprite, btnSprite, pillSprite;
        readonly Dictionary<string, Sprite> spriteCache = new Dictionary<string, Sprite>();
        Font uiFont;

        AudioSource audioSource;
        AudioClip clipClick, clipGood, clipBad, clipTwist, clipWin;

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
            return string.Equals(sceneName, TargetSceneName, StringComparison.OrdinalIgnoreCase);
        }

        static void EnsureLevel()
        {
            if (!IsLevelScene(SceneManager.GetActiveScene().name)) return;
            if (FindAnyObjectByType<K3301WiringLevel>() != null) return;
            var go = new GameObject("K3301WiringLevel");
            go.AddComponent<K3301WiringLevel>();
        }

        void Start()
        {
            if (!built) Build();
        }

        void OnDestroy()
        {
            // 重置静态精灵缓存引用（Sprite 资源本身可保留，避免重进关卡泄漏）
            spriteCache.Clear();
        }

        void Build()
        {
            built = true;
            SetupCameraAndEventSystem();
            DefineCatalogs();
            BuildUiRoot();
            InitSfx();
            ResetLevel(false);
        }

        void SetupCameraAndEventSystem()
        {
            Camera cam = Camera.main;
            if (cam == null) cam = FindAnyObjectByType<Camera>();
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
                camGo.tag = "MainCamera";
                cam = camGo.GetComponent<Camera>();
            }
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.11f, 0.16f, 1f);
            if (cam.GetComponent<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();

            var es = FindAnyObjectByType<EventSystem>();
            if (es == null)
            {
                var esGo = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                es = esGo.GetComponent<EventSystem>();
            }
            var inputMod = es.GetComponent<InputSystemUIInputModule>();
            if (inputMod == null) inputMod = es.gameObject.AddComponent<InputSystemUIInputModule>();
            if (!inputMod.enabled) inputMod.enabled = true;
        }

        // ------------------------------------------------------------ 数据定义

        void DefineCatalogs()
        {
            cableDefs.Clear();
            cableDefs.Add(new CableDef
            {
                pack = CablePack.YC5, name = "五芯电缆 YC-5×6", shortName = "五芯 YC-5×6", sub = "三火一零一地",
                colors = new[] { ColorKind.L1, ColorKind.L2, ColorKind.L3, ColorKind.N, ColorKind.PE }
            });
            cableDefs.Add(new CableDef
            {
                pack = CablePack.YC4, name = "四芯电缆 YC-4×4", shortName = "四芯 YC-4×4", sub = "三火一地",
                colors = new[] { ColorKind.L1, ColorKind.L2, ColorKind.L3, ColorKind.PE }
            });
            cableDefs.Add(new CableDef
            {
                pack = CablePack.YC3, name = "三芯电缆 YC-3×4", shortName = "三芯 YC-3×4", sub = "一火一零一地",
                colors = new[] { ColorKind.L, ColorKind.N, ColorKind.PE }
            });
            cableDefs.Add(new CableDef
            {
                pack = CablePack.DoorPE, name = "黄绿跨接保护线", shortName = "门保护线", sub = "黄绿软线 PE",
                colors = new[] { ColorKind.PE }
            });

            terms.Clear();
            termMap.Clear();

            segs.Add(new SegInfo { title = "① 总箱 → 分配电箱", spec = "五芯 YC-5×6", pack = CablePack.YC5,
                hint = "总箱 L1/L2/L3 接分配电箱 QF 进 L1/L2/L3（黄/绿/红）；两边 N 排接蓝线、PE 排接黄绿线（N、PE 接排上任一螺钉，每孔一根）。" });
            segs.Add(new SegInfo { title = "② 分箱 → 照明箱进线", spec = "三芯 YC-3×4", pack = CablePack.YC3,
                hint = "一火一零一地：火线 L 红 从分配电箱 1QF 出线端 L 接到照明箱进线 L；零线 N 蓝 从分配电箱 N 排接到照明箱进线 N；PE 黄绿从分配电箱 PE 排接到照明箱进线 PE。" });
            segs.Add(new SegInfo { title = "③ 分箱 → 动力箱进线", spec = "四芯 YC-4×4", pack = CablePack.YC4,
                hint = "三火一地（不接零线！）：L1黄/L2绿/L3红 从分配电箱 2QF 出线 L1/L2/L3 接到动力箱进线 L1/L2/L3；PE 黄绿从分配电箱 PE 排接到动力箱进线 PE。" });
            segs.Add(new SegInfo { title = "④ 照明箱 → 照明灯", spec = "三芯 YC-3×4", pack = CablePack.YC3,
                hint = "照明箱出线（一火一零一地）：从照明箱出线 L / N / PE 分别接红线、蓝线、黄绿线到右侧「照明负荷」端子的 L / N / PE。" });
            segs.Add(new SegInfo { title = "⑤ 动力箱 → 三相电机", spec = "四芯 YC-4×4", pack = CablePack.YC4,
                hint = "动力箱出线（三火一地）：U / V / W 分别用 黄 / 绿 / 红 相线接到右侧电机端子 U / V / W，PE 端子接黄绿线到电机 PE。" });
            segs.Add(new SegInfo { title = "⑥ 箱门保护线补装", spec = "黄绿软保护线", pack = CablePack.DoorPE,
                hint = "动力开关箱箱门缺跨接保护线：选底部「门保护线」，把螺丝刀把「门PE」和箱底「PE 接地柱」螺钉拧松（橙圈）后连上，再点螺丝刀把两颗螺钉都拧紧。" });

            // 总配电箱端子
            AddTerm("Z_L1", "总配电箱出线 L1", "L1", "");
            AddTerm("Z_L2", "总配电箱出线 L2", "L2", "");
            AddTerm("Z_L3", "总配电箱出线 L3", "L3", "");
            for (int i = 0; i < 2; i++) AddTerm("Z_N" + i, "总配电箱 N 零排", "", "Z_N");
            for (int i = 0; i < 2; i++) AddTerm("Z_PE" + i, "总配电箱 PE 接地排", "", "Z_PE");

            // 分配电箱端子
            AddTerm("F_QF_L1", "分配电箱 QF 进线 L1", "L1", "");
            AddTerm("F_QF_L2", "分配电箱 QF 进线 L2", "L2", "");
            AddTerm("F_QF_L3", "分配电箱 QF 进线 L3", "L3", "");
            AddTerm("F_1QF_L", "分配电箱 1QF 出线 L（照明）", "L", "");
            AddTerm("F_2QF_L1", "分配电箱 2QF 出线 L1（动力）", "L1", "");
            AddTerm("F_2QF_L2", "分配电箱 2QF 出线 L2（动力）", "L2", "");
            AddTerm("F_2QF_L3", "分配电箱 2QF 出线 L3（动力）", "L3", "");
            for (int i = 0; i < 5; i++) AddTerm("F_N" + i, "分配电箱 N 零排 " + (i + 1) + " 号", "", "F_N");
            for (int i = 0; i < 5; i++) AddTerm("F_PE" + i, "分配电箱 PE 排 " + (i + 1) + " 号", "", "F_PE");

            // 照明开关箱
            AddTerm("L_IN_L", "照明开关箱进线 L", "L", "");
            AddTerm("L_IN_N", "照明开关箱进线 N", "N", "");
            AddTerm("L_IN_PE", "照明开关箱进线 PE", "PE", "");
            AddTerm("L_OUT_L", "照明开关箱出线 L", "L", "");
            AddTerm("L_OUT_N", "照明开关箱出线 N", "N", "");
            AddTerm("L_OUT_PE", "照明开关箱出线 PE", "PE", "");

            // 动力开关箱
            AddTerm("D_IN_L1", "动力开关箱进线 L1", "L1", "");
            AddTerm("D_IN_L2", "动力开关箱进线 L2", "L2", "");
            AddTerm("D_IN_L3", "动力开关箱进线 L3", "L3", "");
            AddTerm("D_IN_PE", "动力开关箱进线 PE", "PE", "");
            AddTerm("D_OUT_U", "动力开关箱出线 U", "U", "");
            AddTerm("D_OUT_V", "动力开关箱出线 V", "V", "");
            AddTerm("D_OUT_W", "动力开关箱出线 W", "W", "");
            AddTerm("D_OUT_PE", "动力开关箱出线 PE", "PE", "");
            AddTerm("D_DOOR_PE", "动力开关箱箱门端子 门PE", "门PE", "");
            AddTerm("D_BOX_PE0", "动力开关箱 PE 接地柱 1 号", "箱PE", "D_BOX_PE");
            AddTerm("D_BOX_PE1", "动力开关箱 PE 接地柱 2 号", "箱PE", "D_BOX_PE");

            // 负荷端子
            AddTerm("M_L_L", "照明负荷端子 L", "L", "");
            AddTerm("M_L_N", "照明负荷端子 N", "N", "");
            AddTerm("M_L_PE", "照明负荷端子 PE", "PE", "");
            AddTerm("M_U", "三相电机端子 U", "U", "");
            AddTerm("M_V", "三相电机端子 V", "V", "");
            AddTerm("M_W", "三相电机端子 W", "W", "");
            AddTerm("M_PE", "三相电机端子 PE", "PE", "");

            BuildRules();
            InitTermSegs();
            ApplySubData();
        }

        // 记录每颗端子属于哪个接线段（子关），用于点错端子时提示
        void InitTermSegs()
        {
            foreach (var t in terms) t.segOf = -1;
            foreach (var r in rules)
            {
                foreach (var t in r.endsA) if (t.segOf < 0) t.segOf = r.segIdx;
                foreach (var t in r.endsB) if (t.segOf < 0) t.segOf = r.segIdx;
            }
        }

        // 根据 curSub 计算本子关的规则与可操作端子
        void ApplySubData()
        {
            activeRules.Clear();
            activeTerms.Clear();
            foreach (var r in rules) if (r.segIdx == curSub) activeRules.Add(r);
            foreach (var t in terms) t.active = false;
            foreach (var r in activeRules)
            {
                foreach (var t in r.endsA) { if (!t.active) { t.active = true; activeTerms.Add(t); } }
                foreach (var t in r.endsB) { if (!t.active) { t.active = true; activeTerms.Add(t); } }
            }
        }

        Term AddTerm(string id, string title, string tag, string group)
        {
            var t = new Term { id = id, title = title, tag = tag, group = group, loose = false, screwAngle = 0f };
            terms.Add(t);
            termMap[id] = t;
            return t;
        }

        List<Term> GroupOrIds(string group, params string[] ids)
        {
            var list = new List<Term>();
            if (!string.IsNullOrEmpty(group))
            {
                foreach (var t in terms) if (t.group == group) list.Add(t);
            }
            if (ids != null)
                foreach (var id in ids) if (termMap.ContainsKey(id)) list.Add(termMap[id]);
            return list;
        }

        void AddRule(int seg, string groupA, string[] idsA, string groupB, string[] idsB, CablePack pack, ColorKind color, string label)
        {
            rules.Add(new WireRule
            {
                segIdx = seg, endsA = GroupOrIds(groupA, idsA), endsB = GroupOrIds(groupB, idsB),
                pack = pack, color = color, label = label, hint = label
            });
        }

        void BuildRules()
        {
            rules.Clear();
            // 0: 总箱 -> 分配电箱（五芯）
            AddRule(0, "", new[] { "Z_L1" }, "", new[] { "F_QF_L1" }, CablePack.YC5, ColorKind.L1, "总箱 L1 → 分配电箱 QF 进线 L1（黄）");
            AddRule(0, "", new[] { "Z_L2" }, "", new[] { "F_QF_L2" }, CablePack.YC5, ColorKind.L2, "总箱 L2 → 分配电箱 QF 进线 L2（绿）");
            AddRule(0, "", new[] { "Z_L3" }, "", new[] { "F_QF_L3" }, CablePack.YC5, ColorKind.L3, "总箱 L3 → 分配电箱 QF 进线 L3（红）");
            AddRule(0, "Z_N", null, "F_N", null, CablePack.YC5, ColorKind.N, "总箱 N 零排 → 分配电箱 N 零排（蓝，各用独立螺钉）");
            AddRule(0, "Z_PE", null, "F_PE", null, CablePack.YC5, ColorKind.PE, "总箱 PE 接地排 → 分配电箱 PE 接地排（黄绿）");
            // 1: 分配电箱 -> 照明箱进线（三芯）
            AddRule(1, "", new[] { "F_1QF_L" }, "", new[] { "L_IN_L" }, CablePack.YC3, ColorKind.L, "分配电箱 1QF 出线 L → 照明箱进线 L（红）");
            AddRule(1, "F_N", null, "", new[] { "L_IN_N" }, CablePack.YC3, ColorKind.N, "分配电箱 N 零排 → 照明箱进线 N（蓝）");
            AddRule(1, "F_PE", null, "", new[] { "L_IN_PE" }, CablePack.YC3, ColorKind.PE, "分配电箱 PE 排 → 照明箱进线 PE（黄绿）");
            // 2: 分配电箱 -> 动力箱进线（四芯）
            AddRule(2, "", new[] { "F_2QF_L1" }, "", new[] { "D_IN_L1" }, CablePack.YC4, ColorKind.L1, "分配电箱 2QF 出线 L1 → 动力箱进线 L1（黄）");
            AddRule(2, "", new[] { "F_2QF_L2" }, "", new[] { "D_IN_L2" }, CablePack.YC4, ColorKind.L2, "分配电箱 2QF 出线 L2 → 动力箱进线 L2（绿）");
            AddRule(2, "", new[] { "F_2QF_L3" }, "", new[] { "D_IN_L3" }, CablePack.YC4, ColorKind.L3, "分配电箱 2QF 出线 L3 → 动力箱进线 L3（红）");
            AddRule(2, "F_PE", null, "", new[] { "D_IN_PE" }, CablePack.YC4, ColorKind.PE, "分配电箱 PE 排 → 动力箱进线 PE（黄绿）");
            // 3: 照明箱出线 -> 照明负荷（三芯）
            AddRule(3, "", new[] { "L_OUT_L" }, "", new[] { "M_L_L" }, CablePack.YC3, ColorKind.L, "照明箱出线 L → 照明灯 L（红）");
            AddRule(3, "", new[] { "L_OUT_N" }, "", new[] { "M_L_N" }, CablePack.YC3, ColorKind.N, "照明箱出线 N → 照明灯 N（蓝）");
            AddRule(3, "", new[] { "L_OUT_PE" }, "", new[] { "M_L_PE" }, CablePack.YC3, ColorKind.PE, "照明箱出线 PE → 照明灯 PE（黄绿）");
            // 4: 动力箱出线 -> 电机（四芯）
            AddRule(4, "", new[] { "D_OUT_U" }, "", new[] { "M_U" }, CablePack.YC4, ColorKind.L1, "动力箱出线 U → 电机 U（黄）");
            AddRule(4, "", new[] { "D_OUT_V" }, "", new[] { "M_V" }, CablePack.YC4, ColorKind.L2, "动力箱出线 V → 电机 V（绿）");
            AddRule(4, "", new[] { "D_OUT_W" }, "", new[] { "M_W" }, CablePack.YC4, ColorKind.L3, "动力箱出线 W → 电机 W（红）");
            AddRule(4, "", new[] { "D_OUT_PE" }, "", new[] { "M_PE" }, CablePack.YC4, ColorKind.PE, "动力箱出线 PE → 电机 PE（黄绿）");
            // 5: 箱门保护线
            AddRule(5, "", new[] { "D_DOOR_PE" }, "D_BOX_PE", null, CablePack.DoorPE, ColorKind.PE, "动力箱门端子 门PE → 箱底 PE 接地柱（黄绿保护线）");
        }

        // ------------------------------------------------------------ 工具模式与交互

        public void SelectCablePack(int index)
        {
            if (index < 0 || index >= cableDefs.Count) return;
            if (index != (int)segs[curSub].pack)
            {
                ShowTip($"本子关只用「{cableDefs[(int)segs[curSub].pack].name}」，不用切换线材", TipInfo);
                return;
            }
            curPack = (CablePack)index;
            // 默认选中该电缆第一个线芯；门保护线自动选 PE
            curColor = cableDefs[index].colors[0];
            // 规范 2.2：选线材自动放下螺丝刀，并退出拆线模式
            screwMode = false;
            stripMode = false;
            wireStart = null;
            RefreshColorSwatches(true);
            RefreshModeVisuals();
            ShowTip("已选线材：" + cableDefs[index].name + " · " + KindNames[curColor] + " · 点两个已拧松（橙圈）端子接线", TipInfo);
        }

        public void SelectWireColorIndex(int colorIdx)
        {
            var cd = GetCableDef(curPack);
            if (colorIdx < 0 || colorIdx >= cd.colors.Length) return;
            curColor = cd.colors[colorIdx];
            screwMode = false;
            stripMode = false;
            wireStart = null;
            RefreshColorSwatches(false);
            RefreshModeVisuals();
            ShowTip("当前线芯：" + KindNames[curColor] + "（来自 " + cd.name + "）· 点两个已拧松的端子接线", TipInfo);
        }

        CableDef GetCableDef(CablePack p)
        {
            foreach (var c in cableDefs) if (c.pack == p) return c;
            return cableDefs[0];
        }

        public void SetScrewMode(bool on)
        {
            screwMode = on;
            if (on)
            {
                stripMode = false;
                wireStart = null;
            }
            RefreshModeVisuals();
            RefreshColorSwatches(false);
            if (on) ShowTip("螺丝刀模式：点端子螺钉拧松（转橙 × 套橙圈）或再点拧紧复紧 · 选线芯颜色自动放下螺丝刀", TipWarn);
        }

        public void ToggleScrewMode()
        {
            SetScrewMode(!screwMode);
            Sfx(0);
        }

        public void ToggleStripMode()
        {
            stripMode = !stripMode;
            if (stripMode)
            {
                screwMode = false;
                wireStart = null;
            }
            RefreshWireDeleteButtons();
            RefreshModeVisuals();
            RefreshColorSwatches(false);
            if (stripMode) ShowTip("拆线模式：点击导线中点的橙色 × 拆下一根线（或直接点端子拆掉该端子上的线）", TipWarn);
            else ShowTip("已退出拆线模式", TipInfo);
            Sfx(0);
        }

        public void ClickTerminalById(string id)
        {
            if (termMap.TryGetValue(id, out var t)) OnTerminalClicked(t);
        }

        void OnTerminalClicked(Term t)
        {
            if (modalOpen) return;
            if (!t.active)
            {
                int s = Mathf.Clamp(t.segOf, 0, SubCount - 1);
                ShowTip($"这个端子（{t.title}）属于子关 {s + 1}「{segs[s].title}」，本子关不用接它", TipInfo);
                Sfx(2);
                return;
            }
            t.punch = 1f;
            if (screwMode)
            {
                ToggleScrew(t);
                return;
            }
            if (stripMode)
            {
                int removed = RemoveWiresOn(t);
                RefreshWireDeleteButtons();
                RefreshTaskCards();
                ShowTip(removed > 0
                    ? $"已拆下 {t.title} 上的 {removed} 根导线（螺钉仍处拧松状态，记得用螺丝刀复紧）"
                    : $"{t.title} 上没有接线可拆", removed > 0 ? TipWarn : TipInfo);
                Sfx(removed > 0 ? 0 : 2);
                return;
            }
            if (!t.loose)
            {
                ShowTip($"这个端子的螺钉还拧着（{t.title}）：点「螺丝刀」拧松（套橙圈）就能接线", TipBad);
                Sfx(2);
                return;
            }
            if (wireStart == null)
            {
                wireStart = t;
                ShowTip($"接线起点：{t.title} · 当前线芯 {KindNames[curColor]} · 再点另一个已拧松的端子完成接线", TipInfo);
                Sfx(0);
            }
            else if (wireStart == t)
            {
                wireStart = null;
                ShowTip("已取消起点选择 · 请点两个已拧松（橙圈）的端子接线", TipInfo);
                Sfx(0);
            }
            else
            {
                AddWire(wireStart, t, curPack, curColor);
                wireStart = null;
                RefreshTaskCards();
            }
        }

        public void ToggleScrewLooseById(string id)
        {
            if (termMap.TryGetValue(id, out var t) && t.active) ToggleScrew(t);
        }

        void ToggleScrew(Term t)
        {
            t.loose = !t.loose;
            if (checkPassed)
            {
                checkPassed = false;
            }
            RefreshScrewVisual(t);
            RefreshTaskCards();
            Sfx(3);
            if (t.loose)
                ShowTip($"螺钉已拧松（橙圈 ×）：{t.title} · 现在可以把导线接到这里", TipWarn);
            else
                ShowTip($"螺钉已拧紧：{t.title}", TipGood);
        }

        void RefreshScrewVisual(Term t)
        {
            if (t.halo == null) return;
            t.halo.gameObject.SetActive(t.loose);
            Color headCol = t.loose ? new Color(1f, 0.66f, 0.22f, 1f) : new Color(0.96f, 0.97f, 1f, 1f);
            Color crossCol = t.loose ? new Color(0.36f, 0.16f, 0.02f, 1f) : new Color(0.10f, 0.12f, 0.16f, 1f);
            t.screwHead.color = headCol;
            t.screwCross.color = crossCol;
        }

        int CountWiresOn(Term t)
        {
            int n = 0;
            foreach (var w in wires) if (w.a == t || w.b == t) n++;
            return n;
        }

        bool SamePair(Term a, Term b, Wire w)
        {
            return (w.a == a && w.b == b) || (w.a == b && w.b == a);
        }

        public void AddWireByIds(string idA, string idB, int pack, int color)
        {
            if (!termMap.TryGetValue(idA, out var a) || !termMap.TryGetValue(idB, out var b)) return;
            if (!a.active || !b.active) return;
            AddWire(a, b, (CablePack)pack, (ColorKind)color);
            RefreshTaskCards();
        }

        void AddWire(Term a, Term b, CablePack pack, ColorKind color)
        {
            if (!a.loose || !b.loose)
            {
                ShowTip($"螺钉还没拧松：先用螺丝刀把 {a.title} / {b.title} 的螺钉拧松再接线", TipBad);
                Sfx(2);
                return;
            }
            foreach (var w in wires)
            {
                if (SamePair(a, b, w))
                {
                    ShowTip($"这两个端子之间已经有线了，不要重复接线（{a.title} ↔ {b.title}）", TipBad);
                    Sfx(2);
                    return;
                }
            }

            var wire = new Wire { a = a, b = b, pack = pack, color = color };
            BuildWireVisual(wire);
            wires.Add(wire);
            checkPassed = false;
            RefreshWireDeleteButtons();
            Sfx(1);

            int usedA = CountWiresOn(a), usedB = CountWiresOn(b);
            if (usedA > 1 || usedB > 1)
                ShowTip($"已接上 {KindNames[color]}，但注意：{(usedA > 1 ? a.title : b.title)} 上压了不止 1 根线（一孔多线会扣分）", TipWarn);
            else
                ShowTip($"已接线：{a.title} ↔ {b.title}（{KindNames[color]}）· 接完请用螺丝刀把橙圈螺钉复紧", TipGood);
        }

        int RemoveWiresOn(Term t)
        {
            int n = 0;
            for (int i = wires.Count - 1; i >= 0; i--)
            {
                if (wires[i].a == t || wires[i].b == t)
                {
                    DestroyWireVisual(wires[i]);
                    wires.RemoveAt(i);
                    n++;
                }
            }
            checkPassed = false;
            return n;
        }

        void RemoveWire(Wire w)
        {
            if (w == null || !wires.Contains(w)) return;
            DestroyWireVisual(w);
            wires.Remove(w);
            checkPassed = false;
            RefreshWireDeleteButtons();
            RefreshTaskCards();
            Sfx(0);
        }

        void ClearWiresAndScrews()
        {
            foreach (var w in wires) DestroyWireVisual(w);
            wires.Clear();
            foreach (var t in terms)
            {
                t.loose = false;
                t.screwAngle = 0f;
                t.punch = 0f;
                if (t.screwRt != null) t.screwRt.localEulerAngles = Vector3.zero;
                RefreshScrewVisual(t);
            }
            screwMode = false; stripMode = false; wireStart = null; checkPassed = false; modalOpen = false;
            CloseModal();
        }

        public void ClearAllWires()
        {
            ClearWiresAndScrews();
            RebuildBoard();
            RefreshModeVisuals();
            RefreshColorSwatches(true);
            RefreshWireDeleteButtons();
            RefreshTaskCards();
            ShowTip("已清空本子关接线并复位螺钉 · 请重新接线（拧松→接线→复紧→检查接线）", TipInfo);
            Sfx(0);
        }

        // 切换 / 进入子关：该子关从头开始（已通过标记保留）
        public void GoToSub(int sub)
        {
            if (sub < 0 || sub >= SubCount) return;
            curSub = sub;
            ApplySubData();
            ClearWiresAndScrews();
            curPack = segs[sub].pack;
            curColor = cableDefs[(int)curPack].colors[0];
            score = 100; checkPassed = false;
            foreach (var c in confetti) if (c != null) Destroy(c.gameObject);
            confetti.Clear(); confettiVel.Clear();
            RebuildBoard();
            RefreshColorSwatches(true);
            RefreshModeVisuals();
            RefreshWireDeleteButtons();
            RefreshTaskCards();
            RefreshScoreUI();
            ShowTip($"子关 {sub + 1}/6 · {segs[sub].title}：{segs[sub].hint}", TipInfo);
            Sfx(0);
        }

        // 重玩整关：清空全部子关通过标记，回到子关 1
        public void ResetWholeLevel()
        {
            for (int i = 0; i < SubCount; i++) subPassed[i] = false;
            curSub = 0;
            ApplySubData();
            ResetLevel(true);
        }

        // 重置当前子关（重玩 / 再练一次 / 清线）
        public void ResetLevel(bool announce = true)
        {
            ClearWiresAndScrews();
            curPack = segs[curSub].pack;
            curColor = cableDefs[(int)curPack].colors[0];
            score = 100; levelTime = 0f; checkPassed = false;
            foreach (var c in confetti) if (c != null) Destroy(c.gameObject);
            confetti.Clear(); confettiVel.Clear();
            RebuildBoard();
            RefreshColorSwatches(true);
            RefreshModeVisuals();
            RefreshWireDeleteButtons();
            RefreshTaskCards();
            RefreshScoreUI();
            ShowTip($"子关 {curSub + 1}/6 · {segs[curSub].title}：{segs[curSub].hint}", TipInfo);
            if (announce) Sfx(0);
        }

        // ------------------------------------------------------------ 检查接线与评分

        int RuleDeduct(WireRule r)
        {
            if (r.segIdx == 5) return 4; // 箱门保护线未规范连接扣 4
            if (r.color == ColorKind.N) return 3; // 零线未规范连接扣 3
            if (r.color == ColorKind.PE) return 3; // 接地线未规范连接扣 3
            return 2; // 电缆/相线连接问题扣 2
        }

        public string CheckWiring()
        {
            // 规范 2.6：只拦截“带线但还拧松”的端子（只看本子关的端子）
            var looseWired = new List<Term>();
            foreach (var t in activeTerms) if (t.loose && CountWiresOn(t) > 0) looseWired.Add(t);
            if (looseWired.Count > 0)
            {
                string firstName = looseWired[0].title;
                ShowTip($"还有 {looseWired.Count} 个带线端子的螺钉没拧紧（如 {firstName}，橙圈处）：拿起螺丝刀点橙圈处复紧", TipBad);
                Sfx(2);
                foreach (var t in looseWired) t.punch = 1.4f;
                return "LOOSE:" + looseWired.Count;
            }

            bool[] ruleUsed = new bool[activeRules.Count];
            bool[] wireUsed = new bool[wires.Count];
            var errors = new List<string>();
            int deduct = 0;

            // 第一轮：端点对完全匹配 → 校验电缆包与线色
            for (int i = 0; i < wires.Count; i++)
            {
                var w = wires[i];
                for (int j = 0; j < activeRules.Count; j++)
                {
                    if (ruleUsed[j]) continue;
                    var r = activeRules[j];
                    if (!r.Matches(w.a, w.b)) continue;
                    ruleUsed[j] = true;
                    wireUsed[i] = true;
                    if (w.pack != r.pack)
                    {
                        if (r.segIdx == 5)
                        {
                            deduct += 4;
                            errors.Add($"[保护线] {r.label} 应选黄绿跨接保护线，当前线材选错（扣4分）");
                        }
                        else
                        {
                            deduct += 2;
                            errors.Add($"[电缆选型] {r.label} 电缆选错（应选 {GetCableDef(r.pack).name}，扣2分）");
                        }
                    }
                    if (w.color != r.color)
                    {
                        int dc = (r.color == ColorKind.N || r.color == ColorKind.PE || w.color == ColorKind.N || w.color == ColorKind.PE) ? 3 : 1;
                        // 零/地混接扣分上限不重复叠加到离谱，扣标准项
                        deduct += dc;
                        errors.Add($"[导线颜色] {r.label} 线色不对（当前用了 {KindNames[w.color]}，应为 {KindNames[r.color]}，扣{dc}分）");
                    }
                    break;
                }
            }

            // 第二轮：未匹配线若与某漏接规则共享一端（一端接错位置）→ 合并只扣一次
            for (int i = 0; i < wires.Count; i++)
            {
                if (wireUsed[i]) continue;
                var w = wires[i];
                bool paired = false;
                for (int j = 0; j < activeRules.Count; j++)
                {
                    if (ruleUsed[j]) continue;
                    var r = activeRules[j];
                    bool share = r.endsA.Contains(w.a) || r.endsA.Contains(w.b) || r.endsB.Contains(w.a) || r.endsB.Contains(w.b);
                    if (!share) continue;
                    ruleUsed[j] = true;
                    wireUsed[i] = true;
                    paired = true;
                    int dc = RuleDeduct(r);
                    deduct += dc;
                    errors.Add($"[接错位置] {r.label} 的线一端接错到了 {OtherEnd(r, w).title}（扣{dc}分）");
                    break;
                }
                if (!paired)
                {
                    // 完全多余/跨箱错接
                    int dc = (w.color == ColorKind.N || w.color == ColorKind.PE) ? 3 : 4;
                    deduct += dc;
                    string tag = dc == 4 ? "错接开关箱/断路器" : "零地线接错位置";
                    errors.Add($"[{tag}] {w.a.title} ↔ {w.b.title} 不应直接相连（多余导线请拆线模式拆掉，扣{dc}分）");
                }
            }

            // 第三轮：剩余漏接规则
            int missingCount = 0;
            for (int j = 0; j < activeRules.Count; j++)
            {
                if (ruleUsed[j]) continue;
                var r = activeRules[j];
                int dc = RuleDeduct(r);
                deduct += dc;
                missingCount++;
                string kind = r.segIdx == 5 ? "保护线未接" : r.color == ColorKind.N ? "零线未规范连接" : r.color == ColorKind.PE ? "接地线未规范连接" : "回路未接通";
                errors.Add($"[{kind}] 缺少：{r.hint}（扣{dc}分）");
            }

            // 一孔多线（一个端子压接 2 根以上导线）
            int multiCount = 0;
            foreach (var t in activeTerms)
            {
                int c = CountWiresOn(t);
                if (c >= 2)
                {
                    multiCount++;
                    deduct += 1;
                    errors.Add($"[一孔多线] {t.title} 上压接了 {c} 根导线（请换用排上空余螺钉分孔压接，扣1分）");
                }
            }

            score = Mathf.Max(0, 100 - deduct);
            RefreshScoreUI();
            RefreshTaskCards();

            if (errors.Count == 0)
            {
                checkPassed = true;
                wireStart = null;
                screwMode = false;
                stripMode = false;
                RefreshModeVisuals();
                RefreshWireDeleteButtons();
                ShowTip($"子关 {curSub + 1} 接线检查通过：电缆选型、零地分接、颜色与复紧全部正确！", TipGood);
                Sfx(4);
                SpawnConfetti();
                OnSubPassed();
                return "PASS score=" + score + " sub=" + (curSub + 1);
            }
            else
            {
                checkPassed = false;
                Sfx(2);
                ShowTip($"检查发现 {errors.Count} 处问题（当前估算 {score} 分）：点「继续修改」后按清单修正", TipBad);
                OpenFailModal(errors, missingCount, multiCount);
                return $"FAIL score={score} errors={errors.Count} deduct={deduct}";
            }
        }

        Term OtherEnd(WireRule r, Wire w)
        {
            if (r.endsA.Contains(w.a)) return w.b;
            if (r.endsA.Contains(w.b)) return w.a;
            if (r.endsB.Contains(w.a)) return w.b;
            return w.a;
        }

        // 顶栏已去掉得分/进度牌：得分只在检查结果弹窗里显示，进度显示在子关标签上
        void RefreshScoreUI()
        {
        }

        int CountCorrectWires()
        {
            bool[] used = new bool[activeRules.Count];
            int n = 0;
            foreach (var w in wires)
            {
                for (int j = 0; j < activeRules.Count; j++)
                {
                    if (used[j]) continue;
                    if (activeRules[j].Matches(w.a, w.b))
                    {
                        used[j] = true;
                        if (w.pack == activeRules[j].pack && w.color == activeRules[j].color && CountWiresOn(w.a) == 1 && CountWiresOn(w.b) == 1)
                            n++;
                        break;
                    }
                }
            }
            return n;
        }

        // ------------------------------------------------------------ 每帧动画

        void Update()
        {
            if (!built) return;
            levelTime += Time.deltaTime;

            float dt = Time.deltaTime;
            foreach (var t in terms)
            {
                if (t.screwRt == null) continue;
                float targetZ = t.loose ? -45f : 0f;
                if (t.loose && Mathf.Abs(targetZ - t.screwAngle) > 0.1f)
                {
                    // 拧松时朝 -45 转
                    t.screwAngle = Mathf.MoveTowardsAngle(t.screwAngle, targetZ, dt * 260f);
                }
                else
                {
                    t.screwAngle = Mathf.LerpAngle(t.screwAngle, targetZ, Mathf.Clamp01(dt * 16f));
                }
                t.screwRt.localEulerAngles = new Vector3(0f, 0f, t.screwAngle);

                if (t.punch > 0f)
                {
                    t.punch = Mathf.Max(0f, t.punch - dt * 5f);
                    float s = 1f + 0.16f * Mathf.Sin(t.punch * Mathf.PI);
                    t.rt.localScale = new Vector3(s, s, 1f);
                }
                else if (t.rt.localScale != Vector3.one)
                {
                    t.rt.localScale = Vector3.one;
                }
                if (t.border != null)
                    t.border.color = (t == wireStart) ? new Color(0.12f, 0.56f, 1f, 1f) : new Color(0.10f, 0.12f, 0.16f, 1f);
            }

            // 预览线更新
            previewTimer += dt;
            if (wireStart != null) DrawPreviewLine();
            else ClearPreviewLine();

            // 螺丝刀浮标跟随鼠标
            if (screwdriverFloatRt != null)
            {
                bool show = screwMode && !modalOpen;
                if (screwdriverFloatRt.gameObject.activeSelf != show) screwdriverFloatRt.gameObject.SetActive(show);
                if (show)
                {
                    Vector2 local;
                    var parentRt = screwdriverFloatRt.parent as RectTransform;
                    if (parentRt != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRt, GetPointerScreenPos(), null, out local))
                    {
                        screwdriverFloatRt.anchorMin = screwdriverFloatRt.anchorMax = new Vector2(0.5f, 0.5f);
                        screwdriverFloatRt.pivot = new Vector2(0.5f, 0.5f);
                        screwdriverFloatRt.anchoredPosition = local + new Vector2(28f, -24f);
                        float rot = (Mathf.Sin(Time.time * 18f) * 12f);
                        screwdriverFloatRt.localEulerAngles = new Vector3(0f, 0f, rot - 20f);
                    }
                }
            }

            // 门保护线完成徽标实时刷新
            if (doorStatusText != null)
            {
                bool doorOk = IsRuleSatisfied(rules[rules.Count - 1]);
                string want = doorOk ? "保护线已补装规范" : "保护线待补装";
                if (doorStatusText.text != want)
                {
                    doorStatusText.text = want;
                    doorStatusText.color = doorOk ? new Color(0.06f, 0.46f, 0.22f, 1f) : new Color(0.62f, 0.15f, 0.06f, 1f);
                }
            }

            // 彩带粒子（不用协程，重置安全）
            for (int i = confetti.Count - 1; i >= 0; i--)
            {
                if (confetti[i] == null) { confetti.RemoveAt(i); confettiVel.RemoveAt(i); continue; }
                var rt = confetti[i];
                Vector2 pos = rt.anchoredPosition;
                Vector2 vel = confettiVel[i];
                vel.y -= 620f * dt;
                vel.x *= 0.995f;
                pos += vel * dt;
                rt.anchoredPosition = pos;
                rt.localEulerAngles += new Vector3(0f, 0f, (i % 2 == 0 ? 220f : -190f) * dt);
                confettiVel[i] = vel;
                if (pos.y < -1150f)
                {
                    Destroy(rt.gameObject);
                    confetti.RemoveAt(i);
                    confettiVel.RemoveAt(i);
                }
            }
        }

        bool IsRuleSatisfied(WireRule r)
        {
            foreach (var w in wires)
            {
                if (!r.Matches(w.a, w.b)) continue;
                if (w.pack == r.pack && w.color == r.color && CountWiresOn(w.a) == 1 && CountWiresOn(w.b) == 1 && !w.a.loose && !w.b.loose)
                    return true;
            }
            return false;
        }

        Vector2 GetPointerScreenPos()
        {
#if ENABLE_INPUT_SYSTEM
            if (UnityEngine.InputSystem.Mouse.current != null)
                return UnityEngine.InputSystem.Mouse.current.position.ReadValue();
            if (UnityEngine.InputSystem.Touchscreen.current != null && UnityEngine.InputSystem.Touchscreen.current.touches.Count > 0)
                return UnityEngine.InputSystem.Touchscreen.current.touches[0].position.ReadValue();
            return Vector2.zero;
#else
            return Input.mousePosition;
#endif
        }

        // ------------------------------------------------------------ 音效

        void InitSfx()
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.spatialBlend = 0f;
            audioSource.volume = 0.7f;
            clipClick = MakeTone("click", 620f, 0.05f, 0.5f);
            clipGood = MakeChord("good", new[] { 784f, 1046f }, 0.16f);
            clipBad = MakeTone("bad", 165f, 0.22f, 0.8f);
            clipTwist = MakeNoiseTick("twist");
            clipWin = MakeChord("win", new[] { 523f, 659f, 784f, 1046f }, 0.5f);
        }

        void Sfx(int kind)
        {
            if (audioSource == null) return;
            switch (kind)
            {
                case 0: audioSource.PlayOneShot(clipClick, 0.5f); break;
                case 1: audioSource.PlayOneShot(clipGood, 0.7f); break;
                case 2: audioSource.PlayOneShot(clipBad, 0.7f); break;
                case 3: audioSource.PlayOneShot(clipTwist, 0.8f); break;
                case 4: audioSource.PlayOneShot(clipWin, 0.9f); break;
            }
        }

        AudioClip MakeTone(string name, float freq, float dur, float decay)
        {
            int sr = 44100, n = (int)(sr * dur);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float env = Mathf.Exp(-t * 18f * decay);
                data[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.35f * env;
            }
            var clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        AudioClip MakeChord(string name, float[] freqs, float dur)
        {
            int sr = 44100, n = (int)(sr * dur);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                int seg = Mathf.Min(freqs.Length - 1, (int)(t / (dur / freqs.Length)));
                float f = freqs[seg];
                float env = Mathf.Exp(-t * 4.5f);
                data[i] = (Mathf.Sin(2f * Mathf.PI * f * t) + 0.3f * Mathf.Sin(2f * Mathf.PI * f * 2f * t)) * 0.22f * env;
            }
            var clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        AudioClip MakeNoiseTick(string name)
        {
            int sr = 44100, n = (int)(sr * 0.07f);
            var data = new float[n];
            var rnd = new System.Random(7);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float env = Mathf.Exp(-t * 55f);
                data[i] = ((float)rnd.NextDouble() * 2f - 1f) * 0.35f * env + Mathf.Sin(2f * Mathf.PI * 320f * t) * 0.25f * env;
            }
            var clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        void SpawnConfetti()
        {
            Color[] cols = { TipGood, TipWarn, TipAccent, new Color(0.95f, 0.35f, 0.45f), new Color(0.5f, 0.85f, 0.95f) };
            var rnd = new System.Random(EnvTick());
            for (int i = 0; i < 46; i++)
            {
                var rt = At(fxLayer, "彩带" + i, 0, 0, 14f, 20f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                float x = 420f + (float)rnd.NextDouble() * 1080f;
                float y = -220f - (float)rnd.NextDouble() * 80f;
                rt.anchoredPosition = new Vector2(x, y);
                rt.localEulerAngles = new Vector3(0, 0, (float)rnd.NextDouble() * 180f);
                var im = rt.gameObject.AddComponent<Image>();
                im.sprite = whiteSprite;
                im.color = cols[i % cols.Length];
                im.raycastTarget = false;
                confetti.Add(rt);
                confettiVel.Add(new Vector2(((float)rnd.NextDouble() - 0.5f) * 380f, 420f + (float)rnd.NextDouble() * 480f));
            }
        }

        int EnvTick()
        {
            return Environment.TickCount;
        }
    }
}
