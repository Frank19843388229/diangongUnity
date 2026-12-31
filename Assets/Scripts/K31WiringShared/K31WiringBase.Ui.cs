using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace K31WiringShared
{
    /// <summary>
    /// K31-03 / K31-04 / K31-05 接线关卡共用界面层：桌面说明卡 / 参考图卡 / 接线面板，
    /// 手机四边抽屉，任务系统（步骤 / 用时 / 失误 / 评分），参考图放大层。样式与 SinglePhaseWiring 关卡保持一致。
    /// </summary>
    public abstract partial class K31WiringBase
    {
        protected static readonly Color DarkText = new Color(0.11f, 0.15f, 0.22f, 1f);
        protected static readonly Color MutedText = new Color(0.25f, 0.31f, 0.39f, 1f);
        protected static readonly Color AccentBlue = new Color(0.15f, 0.38f, 0.92f, 1f);
        protected static readonly Color SuccessGreen = new Color(0.09f, 0.64f, 0.29f, 1f);
        protected static readonly Color ErrorRed = new Color(0.82f, 0.16f, 0.16f, 1f);
        protected static readonly Color InfoBg = new Color(0.14f, 0.33f, 0.72f, 1f);
        protected static readonly Color TaskIdleSeg = new Color(0.86f, 0.89f, 0.93f, 1f);

        // ------------------------------------------------------------ 关卡差异（由子类实现）

        protected abstract string LevelTitle { get; }
        protected abstract string HintText { get; }
        protected abstract string SuccessDescription { get; }

        protected virtual int TaskStepCount { get { return 3; } }
        protected virtual string[] TaskStepNums { get { return new[] { "①", "②", "③" }; } }
        protected virtual string[] TaskStepTitles { get { return new[] { "选择颜色", "连接导线", "检查接线" }; } }
        protected virtual float CameraHalfW { get { return 7.0f; } }
        protected virtual float CameraHalfH { get { return 3.3f; } }
        protected virtual float CameraCx { get { return -0.45f; } }
        protected virtual float CameraCy { get { return 0.15f; } }

        protected const float MobileBarMaxW = 1420f;
        protected const float MobileBarH = 260f;

        protected Canvas canvas;
        protected CanvasScaler uiScaler;
        protected Texture2D refTexture;
        protected RawImage refZoomRaw;
        protected RectTransform zoomRoot;
        protected RectTransform zframe;
        protected bool zoomOpen;

        protected RectTransform leftCardRect;
        protected RectTransform refCardRect;
        protected RectTransform wiringPanelRect;
        protected RectTransform resetBtnRect;
        protected RectTransform toastRect;
        protected CanvasGroup toastGroup;
        protected Image toastImg;
        protected Text toastText;
        protected float toastTimer;

        protected Text desktopProgressText;
        protected Text mobileProgressText;
        protected Text bottomBarCountText;
        protected Text mobileTaskStepText;
        protected Text mobileTaskTitleText;
        protected RectTransform taskCardRect;
        protected string lastTaskHint = "";
        protected string lastTaskTitle = "";

        // ---- 任务系统（对齐其他关卡：任务卡 + 步骤清单 + 用时/失误 + 结算评分）----
        protected int taskMistakes;
        protected float taskTimerStart, taskTimerStop;
        protected bool taskTimerRunning;
        protected float mistakeFlash;
        protected int lastTaskSeconds = -1;
        protected int lastTaskCompleted = -1;
        protected int lastTaskMistakes = -1;
        protected int[] stepRowState;
        protected int[] stepChipState;
        // 桌面说明卡（手机端为左抽屉）里的步骤清单
        protected Image[] stepRowBgs;
        protected Image[] stepDots;
        protected Text[] stepDotTexts;
        protected Text[] stepLabels;
        protected Image[] stepBars;
        protected Image taskProgressFill;
        protected Text taskTimerText, taskMistakeText, taskDoneText;
        // 手机任务卡
        protected Text mobileTaskStatsText;
        protected Image[] mTaskSegs;
        // 手机进度抽屉
        protected Text mobileDrawerStatsText;
        protected Image[] mStepChips;
        protected Text[] mStepChipTexts;

        protected void InitTaskArrays()
        {
            int n = TaskStepCount;
            stepRowState = new int[n];
            stepChipState = new int[n];
            stepRowBgs = new Image[n];
            stepDots = new Image[n];
            stepDotTexts = new Text[n];
            stepLabels = new Text[n];
            stepBars = new Image[n];
            mTaskSegs = new Image[n];
            mStepChips = new Image[n];
            mStepChipTexts = new Text[n];
        }
        // 结算弹窗
        protected CanvasGroup successGroup;
        protected RectTransform successCardRect;
        protected Text resultStatsText;

        protected readonly List<Image> colorBtnBgs = new List<Image>();
        protected readonly List<Image> colorBtnBars = new List<Image>();

        // 手机四边抽屉
        protected bool mobileUi;
        protected RectTransform uiRoot;
        protected RectTransform topStatusRect;
        protected RectTransform mobileWiringRect;
        protected GameObject bottomTab;
        protected Vector2 leftClosedPos, leftOpenPos, rightClosedPos, rightOpenPos, topClosedPos, topOpenPos, bottomClosedPos, bottomOpenPos;
        protected float leftOff, rightOff, topOff, bottomOff;
        protected float leftTarget, rightTarget, topTarget, bottomTarget;
        protected int edgeGesture;
        protected Vector2 edgeStart;
        protected bool edgeMoved;

        protected GameObject successOverlay;

        // =====================================================================
        //  UI 基础构件
        // =====================================================================
        protected static Font LoadUiFont()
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

        protected static RectTransform MakeNode(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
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

        protected RectTransform MakeCard(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color fill)
        {
            var rt = MakeNode(parent, name, anchor, pivot, pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = uiCardSprite;
            img.type = Image.Type.Sliced;
            img.color = fill;
            img.raycastTarget = true;
            return rt;
        }

        protected Text MakeLabel(Transform parent, string name, string text, int size, Color color, TextAnchor align, bool bold,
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

        protected static Color Hex(string hex)
        {
            Color c;
            if (!ColorUtility.TryParseHtmlString(hex, out c)) return Color.white;
            return c;
        }

        protected static float CanvasScaleState()
        {
            return Mathf.Max(0.01f, Mathf.Sqrt((Screen.width / 1920f) * (Screen.height / 1080f)));
        }

        protected Image MakeImage(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color color, bool rounded = false)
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

        protected void StyleButtonColors(Button btn)
        {
            var cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(0.93f, 0.96f, 1f, 1f);
            cb.pressedColor = new Color(0.82f, 0.88f, 0.97f, 1f);
            cb.selectedColor = Color.white;
            cb.fadeDuration = 0.08f;
            btn.colors = cb;
        }

        protected RectTransform MakeButtonSized(Transform parent, string name, string text, Vector2 anchor, Vector2 pivot,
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

        protected RectTransform MakeColorButton(Transform parent, int idx, Vector2 pos, Vector2 size, int fontSize, float swatch)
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

        protected bool IsMobileUi()
        {
#if UNITY_EDITOR
            if (ForceDesktopUi) return false;
#endif
            if (MobileAdapt.IsMobile) return true;
            if (Touchscreen.current != null) return true;
            float aspect = Screen.width / Mathf.Max(1f, (float)Screen.height);
            return aspect >= 1.8f;
        }

        // =====================================================================
        //  界面搭建
        // =====================================================================
        protected void BuildUi()
        {
            InitTaskArrays();
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                es.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }

            var go = new GameObject("K31WiringUI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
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
            var tl = new Vector2(0f, 1f);
            var tr = new Vector2(1f, 1f);

            // ---------- 左上说明卡（样式对齐 PowerBox） ----------
            var left = MakeCard(root, "说明卡", tl, tl, new Vector2(32f, -32f), new Vector2(392f, 444f + (TaskStepCount - 3) * 40f), new Color(1f, 1f, 1f, 0.96f));
            leftCardRect = left;
            MakeLabel(left, "标题", LevelTitle, 24, DarkText, TextAnchor.MiddleLeft, true,
                tl, tl, new Vector2(22f, -14f), new Vector2(348f, 38f));
            MakeImage(left, "分隔线", tl, tl, new Vector2(22f, -60f), new Vector2(348f, 1.5f), Hex("#E3E8EF"));
            BuildDesktopTaskSteps(left);

            // ---------- 右上参考图卡 ----------
            var refCard = MakeCard(root, "参考图卡", tr, tr, new Vector2(-24f, -28f), new Vector2(300f, 296f), new Color(1f, 1f, 1f, 0.96f));
            refCardRect = refCard;
            MakeLabel(refCard, "标题", "参考图", 24, DarkText, TextAnchor.MiddleLeft, true,
                tl, tl, new Vector2(16f, -10f), new Vector2(130f, 34f));
            MakeLabel(refCard, "放大提示", "点击放大", 16, Hex("#2563EB"), TextAnchor.MiddleRight, true,
                tr, tr, new Vector2(-14f, -14f), new Vector2(130f, 26f));
            var frame = MakeImage(refCard, "图框", tl, tl, new Vector2(14f, -48f), new Vector2(272f, 204f), Hex("#D5DCE5"));
            var raw = MakeRefImage(frame.rectTransform, "参考图", new Vector2(266f, 198f));
            raw.raycastTarget = false;
            raw.color = refTexture != null ? Color.white : new Color(0.9f, 0.9f, 0.9f, 1f);
            MakeLabel(refCard, "说明", "点击图片可放大查看", 15, Hex("#667085"), TextAnchor.MiddleLeft, false,
                tl, tl, new Vector2(16f, -258f), new Vector2(268f, 26f));

            // ---------- 顶部居中提示条（淡入淡出） ----------
            toastRect = MakeNode(root, "提示条", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(660f, 56f));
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
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(640f, 56f));

            // ---------- 桌面：右侧接线面板（参考图卡下方） ----------
            BuildDesktopWiringPanel(root);

            // ---------- 常驻返回选关（左下角，桌面/手机布局通用；放在放大层/抽屉层之前，面板打开时让位） ----------
            MakeButtonSized(root, "返回选关", "返回选关", new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(20f, 20f), new Vector2(170f, 52f), SuccessGreen, Color.white,
                LevelExit.ToLevelSelect, 24);

            // ---------- 手机：四边抽屉 ----------
            if (mobileUi) SetupMobileLayout(root);

            // ---------- 参考图放大层 ----------
            BuildZoomOverlay(root);
            if (mobileUi) ApplyCameraFit();
            UpdateTJEntryButtons();
        }

        protected void BuildDesktopWiringPanel(Transform root)
        {
            var tr = new Vector2(1f, 1f);
            var tl = new Vector2(0f, 1f);
            bool tjEntry = HasTJointEntry;
            var card = MakeCard(root, "接线面板", tr, tr, new Vector2(-24f, -336f), new Vector2(300f, tjEntry ? 400f : 344f), new Color(1f, 1f, 1f, 0.96f));
            wiringPanelRect = card;
            MakeLabel(card, "标题", "接线", 24, DarkText, TextAnchor.MiddleLeft, true,
                tl, tl, new Vector2(16f, -10f), new Vector2(90f, 32f));
            MakeLabel(card, "图例", "选颜色 → 点两端子", 15, Hex("#2563EB"), TextAnchor.MiddleRight, true,
                tr, tr, new Vector2(-14f, -14f), new Vector2(190f, 24f));

            for (int i = 0; i < WirePalette.Length; i++)
            {
                int col = i % 2;
                int row = i / 2;
                MakeColorButton(card, i, new Vector2(14f + col * 138f, -52f - row * 60f), new Vector2(130f, 54f), 15, 22f);
            }

            if (tjEntry)
            {
                var tjBtn = MakeButtonSized(card, "制作T形接头", "制作T形接头", tl, tl,
                    new Vector2(14f, -236f), new Vector2(272f, 54f), Hex("#E8F0FE"), Hex("#2563EB"), OpenTJoint, 21);
                RegisterTJEntryButton(tjBtn);
            }
            MakeButtonSized(card, "检查接线", "检查接线", tl, tl,
                new Vector2(14f, tjEntry ? -298f : -232f), new Vector2(272f, 54f), SuccessGreen, Color.white, CheckWiring, 23);
            MakeLabel(card, "提示", "点导线可移除 · 每端子最多接 2 根", 14, Hex("#98A2B3"), TextAnchor.MiddleLeft, false,
                tl, tl, new Vector2(16f, tjEntry ? -360f : -294f), new Vector2(268f, 20f));
        }

        // =====================================================================
        //  任务系统：步骤清单 / 用时 / 失误 / 任务卡（对齐其他关卡的模式）
        // =====================================================================
        protected void StartTaskTimer()
        {
            if (taskTimerRunning || success) return;
            taskTimerRunning = true;
            taskTimerStart = Time.unscaledTime;
            taskTimerStop = 0f;
        }

        protected int TaskElapsedSeconds()
        {
            if (!taskTimerRunning) return 0;
            float end = taskTimerStop > 0f ? taskTimerStop : Time.unscaledTime;
            return Mathf.Max(0, Mathf.FloorToInt(end - taskTimerStart));
        }

        protected static string TaskClock(int s)
        {
            return (s / 60).ToString("00") + ":" + (s % 60).ToString("00");
        }

        protected void AddMistake()
        {
            taskMistakes++;
            mistakeFlash = 1f;
        }

        protected void BuildDesktopTaskSteps(Transform card)
        {
            var tl = new Vector2(0f, 1f);
            for (int i = 0; i < TaskStepCount; i++)
            {
                var row = MakeNode(card, "步骤" + (i + 1), tl, tl,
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

            // 导线进度条 + 进度文字 + 重置（K31-04 多一步接头，整体下移 40）
            float dy = (TaskStepCount - 3) * 40f;
            MakeImage(card, "进度底", tl, tl, new Vector2(22f, -204f - dy), new Vector2(348f, 10f), Hex("#E3E8EF"), true);
            taskProgressFill = MakeImage(card, "进度条", tl, tl, new Vector2(22f, -204f - dy), new Vector2(0f, 10f), AccentBlue);
            desktopProgressText = MakeLabel(card, "进度", "已接导线 0 / " + requiredCount, 20, AccentBlue, TextAnchor.MiddleLeft, true,
                tl, tl, new Vector2(22f, -218f - dy), new Vector2(200f, 34f));
            resetBtnRect = MakeButtonSized(card, "重置按钮", "重置", new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-24f, -220f - dy), new Vector2(128f, 40f), Hex("#EEF2F7"), Hex("#334155"), ResetLevel, 19);

            // 用时 / 失误 / 完成
            taskTimerText = MakeLabel(card, "用时", "用时 00:00", 17, MutedText, TextAnchor.MiddleLeft, false,
                tl, tl, new Vector2(22f, -256f - dy), new Vector2(130f, 28f));
            taskMistakeText = MakeLabel(card, "失误", "失误 0", 17, MutedText, TextAnchor.MiddleCenter, true,
                tl, tl, new Vector2(150f, -256f - dy), new Vector2(100f, 28f));
            taskDoneText = MakeLabel(card, "完成", "完成 0 / " + TaskStepCount, 17, MutedText, TextAnchor.MiddleRight, false,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-22f, -256f - dy), new Vector2(130f, 28f));

            // 接线要点
            MakeImage(card, "分隔线2", tl, tl, new Vector2(22f, -286f - dy), new Vector2(348f, 1.5f), Hex("#E3E8EF"));
            MakeLabel(card, "要点", "接线要点", 17, DarkText, TextAnchor.MiddleLeft, true,
                tl, tl, new Vector2(22f, -294f - dy), new Vector2(120f, 24f));
            MakeLabel(card, "要点说明", HintText, 15, Hex("#475467"), TextAnchor.UpperLeft, false,
                tl, tl, new Vector2(22f, -318f - dy), new Vector2(348f, 112f + (TaskStepCount - 3) * 6f));
        }

        protected virtual string TaskCardBody(int step, int wiresDone, int wiresTotal)
        {
            if (step < 0) return "接线正确\n全部校验通过！";
            switch (step)
            {
                case 0:
                    return "在接线面板\n选导线颜色\n主回路按相色 · 控制回路黑色";
                case 1:
                    return "点两个端子接一根导线\n可点选，也可按住拖动\n已接 " + wiresDone + " / " + wiresTotal;
                default:
                    return "点「检查接线」\n校验接线是否正确";
            }
        }

        protected virtual void FillTaskDone(bool[] done)
        {
            done[0] = everPickedColor || wires.Count > 0;
            done[1] = requiredCount > 0 && wires.Count >= requiredCount;
            done[2] = success;
        }

        protected void ApplyStepRow(int i, int state)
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

        protected void ApplyMobileStepChip(int i, int state)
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

        protected void UpdateTaskHint()
        {
            if (canvas == null) return;

            bool[] done = new bool[TaskStepCount];
            FillTaskDone(done);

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

            // 导线进度条（桌面说明卡）
            if (taskProgressFill != null)
            {
                float p = requiredCount > 0 ? Mathf.Clamp01(wires.Count / (float)requiredCount) : 0f;
                taskProgressFill.rectTransform.sizeDelta = new Vector2(348f * p, 10f);
                taskProgressFill.color = success ? SuccessGreen : AccentBlue;
            }

            // 手机任务卡：标题 = 当前步骤名，正文 = 当前该做什么，底部步骤条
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
                string body = TaskCardBody(current, wires.Count, requiredCount);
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

        // =====================================================================
        //  手机布局：四边抽屉（左说明 / 右参考 / 上进度 / 下接线）
        // =====================================================================
        protected void SetupMobileLayout(Transform root)
        {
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

            // 说明卡里的进度文字和重置按钮在手机上由底部接线条 / 进度抽屉承担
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

        protected void BuildMobileTaskCard(Transform parent, float insL, float insT)
        {
            var tl = new Vector2(0f, 1f);
            var card = MakeCard(parent, "任务卡", tl, tl,
                new Vector2(8f + insL, -6f - insT), new Vector2(240f, 158f), new Color(1f, 1f, 1f, 0.96f));
            taskCardRect = card;
            card.SetAsFirstSibling();
            MakeImage(card, "色条", tl, tl, new Vector2(11f, -10f), new Vector2(5f, 26f), Hex("#2563EB"));
            mobileTaskTitleText = MakeLabel(card, "标题", TaskStepNums[0] + " " + TaskStepTitles[0], 22, DarkText, TextAnchor.MiddleLeft, true,
                tl, tl, new Vector2(22f, -5f), new Vector2(212f, 30f));
            mobileTaskStepText = MakeLabel(card, "当前任务", "", 17, Hex("#1F2A37"), TextAnchor.UpperLeft, true,
                tl, tl, new Vector2(12f, -34f), new Vector2(218f, 82f));
            mobileTaskStatsText = MakeLabel(card, "统计", "用时 00:00 · 失误 0", 15, Hex("#667085"), TextAnchor.MiddleLeft, false,
                tl, tl, new Vector2(12f, -116f), new Vector2(218f, 22f));
            float segGap = 4f;
            float segW = (240f - 24f - (TaskStepCount - 1) * segGap) / TaskStepCount;
            for (int i = 0; i < TaskStepCount; i++)
            {
                mTaskSegs[i] = MakeImage(card, "步骤段" + (i + 1), tl, tl,
                    new Vector2(12f + i * (segW + segGap), -144f), new Vector2(segW, 6f), Hex("#DCE3EC"), true);
            }
        }

        protected void BuildMobileTopDrawer(Transform parent, float insT, float canvasW)
        {
            float w = Mathf.Min(600f, Mathf.Max(360f, canvasW - 24f));
            var tl = new Vector2(0f, 1f);
            var card = MakeCard(parent, "手机进度抽屉", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -16f - insT), new Vector2(w, 272f), new Color(1f, 1f, 1f, 0.97f));
            topStatusRect = card;
            topClosedPos = new Vector2(0f, 272f + 24f + insT);
            topOpenPos = new Vector2(0f, -24f - insT);
            card.anchoredPosition = topClosedPos;
            card.gameObject.SetActive(false);

            MakeLabel(card, "标题", "进度", 22, DarkText, TextAnchor.MiddleLeft, true,
                tl, tl, new Vector2(24f, -12f), new Vector2(100f, 32f));
            mobileProgressText = MakeLabel(card, "进度值", "已接导线 0 / " + requiredCount, 30, AccentBlue, TextAnchor.MiddleLeft, true,
                tl, tl, new Vector2(24f, -42f), new Vector2(w - 48f, 40f));
            MakeLabel(card, "提示", "四条边往里滑，也可点边上把手", 15, Hex("#98A2B3"), TextAnchor.MiddleRight, false,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -12f), new Vector2(300f, 28f));

            float chipGap = 10f;
            float cw = (w - 48f - chipGap * (TaskStepCount - 1)) / TaskStepCount;
            int cf = cw < 100f ? 13 : (cw < 122f ? 15 : 19);
            for (int i = 0; i < TaskStepCount; i++)
            {
                var chip = MakeNode(card, "步骤" + (i + 1), tl, tl,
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

            mobileDrawerStatsText = MakeLabel(card, "统计", "用时 00:00　　失误 0　　完成 0 / " + TaskStepCount, 20, Hex("#475467"), TextAnchor.MiddleLeft, false,
                tl, tl, new Vector2(24f, -156f), new Vector2(w - 48f, 34f));

            MakeButtonSized(card, "手机重置", "重置", tl, tl,
                new Vector2(24f, -200f), new Vector2(160f, 50f), Hex("#EEF2F7"), Hex("#334155"), ResetLevel, 24);
            MakeButtonSized(card, "手机全屏", "全屏", tl, tl,
                new Vector2(198f, -200f), new Vector2(160f, 50f), Hex("#E8F0FE"), Hex("#2563EB"), ToggleFullscreen, 24);
        }

        protected void BuildMobileWiringBar(Transform parent, float insB, float canvasW)
        {
            float barW = Mathf.Min(MobileBarMaxW, Mathf.Max(860f, canvasW - 24f));
            float barH = MobileBarH;
            var tl = new Vector2(0f, 1f);
            var card = MakeCard(parent, "手机接线条", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 16f + insB), new Vector2(barW, barH), new Color(1f, 1f, 1f, 0.98f));
            mobileWiringRect = card;
            bottomOpenPos = new Vector2(0f, 16f + insB);
            bottomClosedPos = new Vector2(0f, -barH - 16f - insB);
            card.anchoredPosition = bottomClosedPos;
            card.gameObject.SetActive(false);

            bool narrow = barW < 1150f;
            MakeLabel(card, "标题", "接线", narrow ? 26 : 30, DarkText, TextAnchor.MiddleLeft, true,
                tl, tl, new Vector2(22f, -8f), new Vector2(130f, 44f));
            MakeLabel(card, "图例", "选颜色 → 点两个端子接线　｜　点已接的导线可移除",
                narrow ? 17 : 22, Hex("#667085"), TextAnchor.MiddleLeft, true,
                tl, tl, new Vector2(116f, -8f), new Vector2(barW - 146f, 44f));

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
            bool tjEntry = HasTJointEntry;
            float countW = barW * (tjEntry ? 0.13f : 0.15f);
            bottomBarCountText = MakeLabel(card, "数量", "已接 0 / " + requiredCount, narrow ? 20 : 24, Hex("#667085"), TextAnchor.MiddleLeft, false,
                tl, tl, new Vector2(pad, rowY - 14f), new Vector2(countW, 48f));
            float bx = pad + countW + 10f;
            float bw = (barW - bx - pad - gap * (tjEntry ? 2f : 1f)) / (tjEntry ? 3f : 2f);
            int bf = narrow ? 20 : 26;
            float btnX = bx;
            if (tjEntry)
            {
                var tjBtn = MakeButtonSized(card, "制作T形接头", "制作T形接头", tl, tl,
                    new Vector2(btnX, rowY), new Vector2(bw, 76f), Hex("#E8F0FE"), Hex("#2563EB"), OpenTJoint, bf - 2);
                RegisterTJEntryButton(tjBtn);
                btnX += bw + gap;
            }
            MakeButtonSized(card, "检查接线", "检查接线", tl, tl,
                new Vector2(btnX, rowY), new Vector2(bw, 76f), Hex("#16A34A"), Color.white, CheckWiring, bf);
            MakeButtonSized(card, "重置", "重置", tl, tl,
                new Vector2(btnX + bw + gap, rowY), new Vector2(bw, 76f), Hex("#EEF2F7"), Hex("#334155"), ResetLevel, bf);
        }

        protected void BuildMobileTabs(Transform parent, float insL, float insR, float insT, float insB)
        {
            MakeMobileTab(parent, "左把手", "说明", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(4f + insL, 0f), new Vector2(64f, 92f), 1);
            MakeMobileTab(parent, "右把手", "参考", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-4f - insR, 0f), new Vector2(64f, 92f), 2);
            MakeMobileTab(parent, "上把手", "进度", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -2f - insT), new Vector2(120f, 38f), 4);
            bottomTab = MakeMobileTab(parent, "下把手", "接线", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 2f + insB), new Vector2(120f, 44f), 3);
        }

        protected GameObject MakeMobileTab(Transform parent, string name, string text, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, int which)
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

        protected void ToggleFullscreen()
        {
            Screen.fullScreen = !Screen.fullScreen;
            ShowStatus(Screen.fullScreen ? "已进入全屏" : "已退出全屏", InfoBg, 2f);
        }

        protected bool AnyDrawerOpen()
        {
            return leftOff > 0.01f || rightOff > 0.01f || topOff > 0.01f || bottomOff > 0.01f;
        }

        protected bool InsideAnyOpenDrawer(Vector2 screen)
        {
            if (leftOff > 0.01f && RectTransformUtility.RectangleContainsScreenPoint(leftCardRect, screen, null)) return true;
            if (rightOff > 0.01f && RectTransformUtility.RectangleContainsScreenPoint(refCardRect, screen, null)) return true;
            if (topOff > 0.01f && RectTransformUtility.RectangleContainsScreenPoint(topStatusRect, screen, null)) return true;
            if (bottomOff > 0.01f && RectTransformUtility.RectangleContainsScreenPoint(mobileWiringRect, screen, null)) return true;
            return false;
        }

        protected void CloseAllDrawers()
        {
            leftTarget = rightTarget = topTarget = bottomTarget = 0f;
        }

        protected bool TryBeginEdgeGesture(Vector2 screen)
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

        protected void UpdateEdgeGesture(Vector2 screen)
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

        protected void EndEdgeGesture()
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

        protected void CloseOtherDrawers(int keep)
        {
            if (keep != 1) leftTarget = 0f;
            if (keep != 2) rightTarget = 0f;
            if (keep != 3) bottomTarget = 0f;
            if (keep != 4) topTarget = 0f;
        }

        protected void OpenDrawer(int which)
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

        protected void UpdateMobileDrawers(float dt)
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

        protected void ApplyMobileDrawers()
        {
            ApplyMobileDrawer(leftCardRect, leftClosedPos, leftOpenPos, leftOff, leftTarget > 0.5f || edgeGesture == 1);
            ApplyMobileDrawer(refCardRect, rightClosedPos, rightOpenPos, rightOff, rightTarget > 0.5f || edgeGesture == 2);
            ApplyMobileDrawer(topStatusRect, topClosedPos, topOpenPos, topOff, topTarget > 0.5f || edgeGesture == 4);
            ApplyMobileDrawer(mobileWiringRect, bottomClosedPos, bottomOpenPos, bottomOff, true);
        }

        protected void ApplyMobileDrawer(RectTransform rt, Vector2 closed, Vector2 open, float t, bool keepActive)
        {
            if (rt == null) return;
            bool want = keepActive || t > 0.001f;
            if (rt.gameObject.activeSelf != want) rt.gameObject.SetActive(want);
            if (want) rt.anchoredPosition = Vector2.LerpUnclamped(closed, open, t);
        }

        // =====================================================================
        //  参考图显示 / 放大 / 提示条 / 相机适配
        // =====================================================================
        protected RawImage MakeRefImage(RectTransform frame, string name, Vector2 maxSize)
        {
            var rt = MakeNode(frame, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, maxSize);
            var raw = rt.gameObject.AddComponent<RawImage>();
            raw.texture = refTexture;
            raw.raycastTarget = false;
            FitRawImage(raw, maxSize);
            return raw;
        }

        protected void FitRawImage(RawImage raw, Vector2 maxSize)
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

        protected void BuildZoomOverlay(Transform root)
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

        protected void OpenZoom()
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

        protected void CloseZoom()
        {
            zoomOpen = false;
            if (zoomRoot != null) zoomRoot.gameObject.SetActive(false);
        }

        protected void UpdateToast(float dt)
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

        protected void ApplyCameraFit()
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
            const float topFrac = 0.09f;
            float usableH = Mathf.Max(0.35f, 1f - barFrac - topFrac);
            // 手机排版里要保证不被接线条 / 顶部挡住的内容范围（各关不同，由子类覆盖）
            float halfW = CameraHalfW;
            float halfH = CameraHalfH;
            float cx = CameraCx;
            float cy = CameraCy;
            float ortho = Mathf.Max(5f, Mathf.Max(halfW * 2f * 1.04f / (2f * aspect * 0.94f), halfH * 2f * 1.03f / (2f * usableH)));
            cam.orthographicSize = ortho;
            float camY = cy - (barFrac - topFrac) * ortho;
            cam.transform.position = new Vector3(cx, camY, cam.transform.position.z);
        }

        // =====================================================================
        //  结算弹窗 / 颜色选择 / 提示条
        // =====================================================================
        protected GameObject BuildSuccessOverlay()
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
            MakeLabel(card, "说明", SuccessDescription, 21, Hex("#667085"), TextAnchor.MiddleCenter, false,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -114f), new Vector2(640f, 64f));
            MakeImage(card, "分隔线", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -190f), new Vector2(600f, 1.5f), Hex("#E3E8EF"));
            MakeLabel(card, "结果", "全部 " + requiredCount + " 根导线校验通过", 24, SuccessGreen, TextAnchor.MiddleCenter, true,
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

        protected void OnSelectColor(int idx)
        {
            selectedColor = idx;
            everPickedColor = true;
            StartTaskTimer();
            SetWireStart(null);
            HidePreview();
            UpdateColorButtons();
            UpdateTaskHint();
            ShowStatus("已选择 " + ColorNames[idx] + " · 点两个端子接线（可点击或按住拖动）", InfoBg, 3f);
            if (mobileUi) CloseAllDrawers();
        }

        protected void UpdateColorButtons()
        {
            for (int i = 0; i < colorBtnBgs.Count; i++)
            {
                bool on = (i % WirePalette.Length) == selectedColor;
                if (i < colorBtnBars.Count && colorBtnBars[i] != null) colorBtnBars[i].enabled = on;
                if (colorBtnBgs[i] != null)
                    colorBtnBgs[i].color = on ? Hex("#DCEBFF") : Hex("#F2F5F9");
            }
        }

        protected void ShowStatus(string msg, Color bg, float seconds)
        {
            if (toastText != null) toastText.text = msg;
            if (toastImg != null) toastImg.color = bg;
            if (toastGroup != null) toastGroup.alpha = 1f;
            toastTimer = seconds;
        }
    }
}
