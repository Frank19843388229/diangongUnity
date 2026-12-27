using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using ClimbPole;

namespace ClimbPole2
{
    /// <summary>拖拽手柄：统一回调页面坐标（1920×1080 设计画布，左上角原点，y 向下）。</summary>
    public sealed class MocapDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
    {
        public RectTransform page;
        public Action<Vector2> onBegin, onDrag, onEnd, onClick;
        public Vector2 Last { get; private set; }

        public static Vector2 ToPage(RectTransform page, Vector2 screen)
        {
            if (page == null) return new Vector2(960f, 540f);
            Vector2 lp;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(page, screen, null, out lp))
                return new Vector2(960f, 540f);
            return new Vector2(lp.x + page.rect.width * 0.5f, page.rect.height * 0.5f - lp.y);
        }

        public void OnPointerClick(PointerEventData e)
        {
            Last = ToPage(page, e.position);
            if (onClick != null) onClick(Last);
        }

        public void OnBeginDrag(PointerEventData e)
        {
            Last = ToPage(page, e.position);
            if (onBegin != null) onBegin(Last);
        }

        public void OnDrag(PointerEventData e)
        {
            Vector2 p = ToPage(page, e.position);
            Last = p;
            if (onDrag != null) onDrag(p);
        }

        public void OnEndDrag(PointerEventData e)
        {
            Last = ToPage(page, e.position);
            if (onEnd != null) onEnd(Last);
        }
    }

    /// <summary>按住/松手（冲击试验施加冲击用）。</summary>
    public sealed class MocapHold : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public Action onDown, onUp;
        bool down;

        public void OnPointerDown(PointerEventData e)
        {
            down = true;
            if (onDown != null) onDown();
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (!down) return;
            down = false;
            if (onUp != null) onUp();
        }

        public void OnPointerExit(PointerEventData e)
        {
            if (!down) return;
            down = false;
            if (onUp != null) onUp();
        }

        void OnDisable()
        {
            if (!down) return;
            down = false;
            if (onUp != null) onUp();
        }
    }

    /// <summary>简单点击（按钮、检查点、脚扣节拍点）。onClickPos 拿到点击的页面坐标（1920×1080，左上原点）。</summary>
    public sealed class MocapTap : MonoBehaviour, IPointerClickHandler
    {
        public RectTransform page;
        public Action onClick;
        public Action<Vector2> onClickPos;
        public void OnPointerClick(PointerEventData e)
        {
            if (onClickPos != null)
            {
                onClickPos(MocapDrag.ToPage(page, e.position));
                return;
            }
            if (onClick != null) onClick();
        }
    }

    public enum ToastKind { Info, Good, Warn, Bad }

    public partial class ClimbPoleMocapLevel
    {
        // ------------------------------------------------------------ 调色板与尺寸

        public static readonly Color BgTop = Hex("#0B1C2E");
        public static readonly Color BgMid = Hex("#0E2439");
        public static readonly Color BgBot = Hex("#07111C");
        public static readonly Color Ink = Hex("#EEF5FC");
        public static readonly Color Muted = Hex("#9DB4CA");
        public static readonly Color Dim = Hex("#68819A");
        public static readonly Color Accent = Hex("#3B9CFF");
        public static readonly Color AccentLight = Hex("#7CC4FF");
        public static readonly Color Cyan = Hex("#37D6E8");
        public static readonly Color Good = Hex("#33CC7A");
        public static readonly Color Warn = Hex("#F5C24B");
        public static readonly Color Bad = Hex("#F06458");
        public static readonly Color Orange = Hex("#F2994A");
        public static readonly Color PanelFill = Hex("#0E1D2F");
        public static readonly Color PanelStroke = Hex("#2B5175");
        public static readonly Color CardFill = Hex("#14283E");
        public static readonly Color CardStroke = Hex("#2C4F72");

        const float PageW = 1920f, PageH = 1080f;
        const float DockX = 1498f, DockY = 118f, DockW = 392f, DockH = 846f;
        const float AnchorX = 790f, AnchorTopY = 148f;
        const float TargetCx = 790f, TargetCy = 545f, TargetFigH = 720f;

        public static Color Hex(string h)
        {
            Color c;
            ColorUtility.TryParseHtmlString(h.StartsWith("#") ? h : "#" + h, out c);
            return c;
        }

        // ------------------------------------------------------------ UI 引用

        Canvas canvas;
        RectTransform root, bgRoot, page, bgPage, worldLayer, poleLayer, markerLayer, stageLayer, dockLayer, fxLayer, chromeLayer, toastLayer, resultLayer;
        MocapSkeletonGraphic skel;
        RectTransform mocapBadge;
        Image poleImg;

        Font uiFont;
        Sprite spRect, spCircle, spRing, spCheck, spGlow;
        readonly Dictionary<string, Sprite> sliceCache = new Dictionary<string, Sprite>();
        readonly Dictionary<string, Sprite> spriteCache = new Dictionary<string, Sprite>();

        // 顶栏
        readonly List<Image> chipBg = new List<Image>();
        readonly List<Text> chipNum = new List<Text>();
        readonly List<Text> chipName = new List<Text>();
        readonly List<Image> chipCheck = new List<Image>();
        Text timerText, comboText, taskStageText, taskText, taskHintText, taskStepText;

        // 提示条
        RectTransform toastRt;
        Image toastBg, toastDot;
        Text toastText;
        float toastTimer;
        int toastKind;
        const float ToastDur = 2.4f;

        // 跟随骨架的 UI 与落点
        sealed class FollowMark
        {
            public RectTransform rt;
            public bool useBase;
            public Vector2 basePos;
            public int ja = -1, jb = -1;
            public float w = 0.5f;
            public Vector2 offset;
        }
        readonly List<FollowMark> follows = new List<FollowMark>();

        // 拖拽状态
        string dragId;
        RectTransform dragGhost;
        Vector2 dragPos;

        void BuildUiRoot()
        {
            uiFont = LoadUiFont();
            spRect = SpriteFactory.Rect(8, 8, Color.white);
            spCircle = SpriteFactory.Circle(64, Color.white);
            spRing = SpriteFactory.Ring(128, 8, Color.white);
            spCheck = SpriteFactory.Check(64, Color.white);
            spGlow = MakeGlowSprite();

            var go = new GameObject("ClimbPoleMocapUI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(transform, false);
            canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(PageW, PageH);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            root = (RectTransform)go.transform;

            bgRoot = UiNode(root, "全屏底");
            StretchFull(bgRoot);
            var bgImg = bgRoot.gameObject.AddComponent<Image>();
            bgImg.sprite = spRect;
            bgImg.color = Hex("#050C15");
            bgImg.raycastTarget = false;

            page = UiNode(root, "页面");
            page.anchorMin = page.anchorMax = new Vector2(0.5f, 0.5f);
            page.pivot = new Vector2(0.5f, 0.5f);
            page.anchoredPosition = Vector2.zero;
            page.sizeDelta = new Vector2(PageW, PageH);

            bgPage = StretchLayer(page, "背景");
            worldLayer = StretchLayer(page, "动捕舞台");
            markerLayer = StretchLayer(page, "交互锚点");
            stageLayer = StretchLayer(page, "阶段界面");
            dockLayer = StretchLayer(stageLayer, "右操作台");
            fxLayer = StretchLayer(page, "特效");
            chromeLayer = StretchLayer(page, "顶栏任务区");
            toastLayer = StretchLayer(page, "提示层");
            resultLayer = StretchLayer(page, "结算层");
            resultLayer.gameObject.SetActive(false);

            BuildWorld();
            BuildMocapBadge();
            BuildChrome();
            BuildToast();
        }

        Font LoadUiFont()
        {
            Font f = Resources.Load<Font>("Scene4ChineseFont");
            if (f == null) f = Resources.Load<Font>("ClimbPoleFont");
            if (f == null) f = Resources.Load<Font>("ClimbPole/Font");
            if (f == null)
            {
                try { f = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei UI", "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "SimHei", "Arial" }, 36); }
                catch { }
            }
            if (f == null) f = Resources.GetBuiltinResource<Font>("Arial.ttf");
            return f;
        }

        // ------------------------------------------------------------ 动捕舞台与背景

        void BuildWorld()
        {
            // 页面背景渐变
            var grad = FillRect(bgPage, "夜空渐变", 0f, 0f, PageW, PageH, SpriteFactory.VerticalGradient(8, 256, BgTop, Hex("#10293F")));
            grad.color = Color.white;
            // 下方压暗
            var lower = FillRect(bgPage, "下方压暗", 0f, 540f, PageW, 540f, SpriteFactory.VerticalGradient(8, 128, new Color(0.03f, 0.07f, 0.12f, 0f), new Color(0.02f, 0.04f, 0.07f, 0.86f)));
            lower.color = Color.white;

            // 背景科技网格
            Color gridCol = new Color(0.42f, 0.70f, 1f, 0.045f);
            for (int x = 60; x < 1500; x += 120)
                FillRect(bgPage, "网格V", x, 0f, 1f, 910f, spRect).color = gridCol;
            for (int y = 60; y < 900; y += 120)
                FillRect(bgPage, "网格H", 0f, y, 1500f, 1f, spRect).color = gridCol;

            // 人物背后的冷色聚光
            var glow1 = CenteredImage(bgPage, "舞台辉光", 790f, 520f, 900f, 900f, spGlow, new Color(0.18f, 0.50f, 0.90f, 0.24f));
            glow1.raycastTarget = false;
            var glow2 = CenteredImage(bgPage, "舞台辉光2", 790f, 470f, 560f, 560f, spGlow, new Color(0.25f, 0.75f, 0.95f, 0.13f));
            glow2.raycastTarget = false;

            // 地面
            var floor = FillRect(bgPage, "地面", 0f, 902f, PageW, 178f, SpriteFactory.VerticalGradient(8, 128, Hex("#173752"), Hex("#081420")));
            floor.color = new Color(1f, 1f, 1f, 0.94f);
            var floorLine = FillRect(bgPage, "地平线", 0f, 900f, PageW, 2f, spRect);
            floorLine.color = new Color(0.45f, 0.80f, 1f, 0.45f);
            for (int i = 0; i < 4; i++)
            {
                float w = 420f + i * 210f;
                var ring = CenteredImage(bgPage, "地面光环" + i, 790f, 922f + i * 14f, w, 54f + i * 16f, MakeEllipseSprite(96, 48), new Color(0.30f, 0.65f, 1f, 0.10f - i * 0.02f));
                ring.raycastTarget = false;
            }
            var stageLight = CenteredImage(bgPage, "立足光圈", 790f, 916f, 520f, 92f, spGlow, new Color(0.35f, 0.78f, 1f, 0.30f));
            stageLight.raycastTarget = false;

            // 电杆层（登杆 / 杆上保护 / 下杆时显示）
            poleLayer = StretchLayer(worldLayer, "电杆层");
            var pg = CenteredImage(poleLayer, "电杆辉光", AnchorX, 500f, 480f, 1040f, spGlow, new Color(0.25f, 0.58f, 0.95f, 0.25f));
            pg.raycastTarget = false;
            Sprite poleSprite = SpriteFactory.Art("pole_cement");
            poleImg = AtImage(poleLayer, "电杆", AnchorX - 150f, 82f, 300f, 842f, poleSprite, new Color(0.88f, 0.94f, 1f, 0.97f));
            // 横担高亮挂点装饰
            var crossGlow = CenteredImage(poleLayer, "横担灯光", AnchorX, AnchorTopY + 8f, 260f, 44f, spGlow, new Color(0.40f, 0.80f, 1f, 0.35f));
            crossGlow.raycastTarget = false;
            poleLayer.gameObject.SetActive(false);

            // 动捕骨架图（全屏）
            var sg = new GameObject("MocapSkeleton", typeof(RectTransform), typeof(CanvasRenderer), typeof(MocapSkeletonGraphic));
            sg.transform.SetParent(worldLayer, false);
            var srt = (RectTransform)sg.transform;
            StretchFull(srt);
            skel = sg.GetComponent<MocapSkeletonGraphic>();
            skel.data = MocapData.Instance;
            skel.pageRect = page;
            skel.raycastTarget = false;
            skel.color = Color.white;
        }

        void BuildMocapBadge()
        {
            mocapBadge = Box(stageLayer, "动捕标签", 24f, 104f, 304f, 40f, Hex("#0A1B2CE6"), 20, Hex("#2A5B7E"), 1.5f).rectTransform;
            var dot = CenteredImage(mocapBadge, "点", 22f, 20f, 10f, 10f, spCircle, Cyan);
            dot.raycastTarget = false;
            Label(mocapBadge, "文", "media3 真人动捕 · 33 关键点", 38f, 0f, 256f, 40f, 16, AccentLight, TextAnchor.MiddleLeft, true);
        }

        // ------------------------------------------------------------ 顶栏、任务条

        void BuildChrome()
        {
            Clear(chromeLayer);
            chipBg.Clear(); chipNum.Clear(); chipName.Clear(); chipCheck.Clear();

            var bar = FillRect(chromeLayer, "顶栏", 0f, 0f, PageW, 86f, spRect);
            bar.color = Hex("#07131FF2");
            var barLine = FillRect(chromeLayer, "顶栏线", 0f, 85f, PageW, 2f, spRect);
            barLine.color = new Color(0.30f, 0.62f, 0.95f, 0.55f);

            var back = MakeButton(chromeLayer, "back", 24f, 19f, 128f, 48f, "‹ 选关", 20, Hex("#13283D"), Hex("#35648C"), BackToSelect, 14);
            back.name = "返回选关";
            Label(chromeLayer, "标题", "登杆作业实操", 172f, 9f, 340f, 40f, 28, Ink, TextAnchor.MiddleLeft, true);
            Label(chromeLayer, "副标题", "真人动捕 · media3 全流程闯关", 172f, 47f, 340f, 24f, 15, Muted, TextAnchor.MiddleLeft);

            float chipW = 146f, gap = 6f, startX = 500f;
            for (int i = 0; i < (int)MocapStage.Count; i++)
            {
                float x = startX + i * (chipW + gap);
                var bg = Box(chromeLayer, "阶段" + (i + 1), x, 16f, chipW, 54f, Hex("#0D1D2F"), 14, Hex("#264667"), 1.5f);
                var num = Label(bg.transform, "序号", (i + 1).ToString(), 8f, 0f, 24f, 54f, 15, Dim, TextAnchor.MiddleCenter, true);
                var name = Label(bg.transform, "名称", StageChipNames[i], 31f, 0f, 86f, 54f, 18, Muted, TextAnchor.MiddleLeft, true);
                var ck = AtImage(bg.transform, "完成", chipW - 30f, 17f, 20f, 20f, spCheck, Good);
                ck.gameObject.SetActive(false);
                chipBg.Add(bg); chipNum.Add(num); chipName.Add(name); chipCheck.Add(ck);
            }
            timerText = Label(chromeLayer, "计时", "用时 00:00", 1412f, 16f, 190f, 54f, 19, Muted, TextAnchor.MiddleLeft, true);
            comboText = Label(chromeLayer, "连击", "连击 ×0", 1618f, 16f, 270f, 54f, 19, Dim, TextAnchor.MiddleLeft, true);

            // 底部任务条
            var taskBar = FillRect(chromeLayer, "任务条", 0f, 986f, PageW, 94f, spRect);
            taskBar.color = Hex("#06101BEF");
            var taskLine = FillRect(chromeLayer, "任务条线", 0f, 984f, PageW, 2f, spRect);
            taskLine.color = new Color(0.30f, 0.62f, 0.95f, 0.55f);
            var stepBadge = Box(chromeLayer, "步骤徽章", 26f, 1000f, 70f, 66f, Hex("#163B5C"), 16, Hex("#3E86BE"), 1.5f);
            taskStepText = Label(stepBadge.transform, "数字", "01", 0f, 0f, 70f, 66f, 28, Ink, TextAnchor.MiddleCenter, true);
            taskStageText = Label(chromeLayer, "阶段名", "", 112f, 995f, 760f, 28f, 17, AccentLight, TextAnchor.MiddleLeft, true);
            // 右侧留给 AI 助手悬浮按钮（约 x1702~1902）
            taskText = Label(chromeLayer, "任务内容", "", 112f, 1022f, 1200f, 46f, 25, Ink, TextAnchor.MiddleLeft, true);
            taskHintText = Label(chromeLayer, "操作提示", "", 1316f, 1004f, 374f, 60f, 15, Muted, TextAnchor.MiddleRight);
        }

        public void RefreshChrome()
        {
            for (int i = 0; i < chipBg.Count; i++)
            {
                bool done = (int)stage > i;
                bool active = (int)stage == i;
                if (active)
                {
                    chipBg[i].sprite = GetSlice(14, Hex("#1B4B73"), Hex("#55A8E8"), 2.2f);
                    chipNum[i].color = AccentLight;
                    chipName[i].color = Ink;
                }
                else if (done)
                {
                    chipBg[i].sprite = GetSlice(14, Hex("#103527"), Hex("#2E8B61"), 1.6f);
                    chipNum[i].color = Good;
                    chipName[i].color = Hex("#BFE8D2");
                }
                else
                {
                    chipBg[i].sprite = GetSlice(14, Hex("#0C1C2C"), Hex("#22405D"), 1.4f);
                    chipNum[i].color = Dim;
                    chipName[i].color = Dim;
                }
                chipBg[i].color = Color.white;
                chipCheck[i].gameObject.SetActive(done);
            }
            UpdateTaskBar();
        }

        void UpdateTaskBar()
        {
            if (taskText == null) return;
            taskStepText.text = ((int)stage + 1).ToString("00");
            taskStageText.text = "第 " + (int)(stage + 1) + " 步 / " + (int)MocapStage.Count + "  ·  " + StageNames[(int)stage];
            taskText.text = taskTextValue;
            taskHintText.text = taskHintValue;
        }

        public void SetTask(string text, string hint = null)
        {
            taskTextValue = text ?? "";
            if (hint != null) taskHintValue = hint;
            UpdateTaskBar();
        }

        string taskTextValue = "";
        string taskHintValue = "跟随动捕骨架完成操作";

        // ------------------------------------------------------------ 提示条

        void BuildToast()
        {
            toastRt = At(toastLayer, "提示条", 480f, 902f, 960f, 66f);
            toastBg = toastRt.gameObject.AddComponent<Image>();
            toastBg.sprite = GetSlice(18, Hex("#0D2438F2"), Hex("#3B7EAD"), 2f);
            toastBg.type = Image.Type.Sliced;
            toastBg.color = Color.white;
            toastBg.raycastTarget = false;
            toastDot = CenteredImage(toastRt, "圆点", 34f, 33f, 16f, 16f, spCircle, Accent);
            toastDot.raycastTarget = false;
            toastText = Label(toastRt, "文字", "", 58f, 0f, 884f, 66f, 23, Ink, TextAnchor.MiddleLeft, true);
            toastRt.gameObject.SetActive(false);
        }

        public void Toast(string msg, ToastKind kind, float duration = ToastDur)
        {
            if (toastRt == null) return;
            toastKind = (int)kind;
            Color col = kind == ToastKind.Good ? Good : kind == ToastKind.Bad ? Bad : kind == ToastKind.Warn ? Warn : AccentLight;
            Color border = kind == ToastKind.Good ? Hex("#2E9E65") : kind == ToastKind.Bad ? Hex("#C24C42") : kind == ToastKind.Warn ? Hex("#C79A32") : Hex("#3B7EAD");
            toastBg.sprite = GetSlice(18, Hex("#0C2033F5"), border, 2f);
            toastDot.color = col;
            toastText.text = msg;
            toastText.color = kind == ToastKind.Bad ? Hex("#FFD9D4") : Ink;
            toastTimer = duration;
            toastRt.gameObject.SetActive(true);
            toastRt.SetAsLastSibling();
            // 轻微弹入
            toastRt.localScale = new Vector3(0.94f, 0.94f, 1f);
            toastPop = 1f;
        }

        float toastPop;

        void UpdateToast(float dt)
        {
            if (toastRt == null || !toastRt.gameObject.activeSelf) return;
            toastPop = Mathf.Max(0f, toastPop - dt * 7f);
            float s = 1f - 0.06f * toastPop;
            toastRt.localScale = new Vector3(s, s, 1f);
            toastTimer -= dt;
            var cg = toastRt.GetComponent<CanvasGroup>();
            if (cg == null) cg = toastRt.gameObject.AddComponent<CanvasGroup>();
            cg.alpha = toastTimer < 0.35f ? Mathf.Clamp01(toastTimer / 0.35f) : 1f;
            if (toastTimer <= 0f) toastRt.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------ 基础 UI 工具

        static RectTransform UiNode(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        static RectTransform StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }

        RectTransform StretchLayer(Transform parent, string name)
        {
            var rt = UiNode(parent, name);
            StretchFull(rt);
            return rt;
        }

        /// <summary>按页面左上角坐标定位（x 向右、y 向下），锚点/轴心都在左上角。</summary>
        RectTransform At(Transform parent, string name, float x, float y, float w, float h)
        {
            var rt = UiNode(parent, name);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        /// <summary>相对父节点中心放置（轴心/锚点都在中心），dy 向上为正。</summary>
        RectTransform Mid(Transform parent, string name, float dx, float dy, float w, float h)
        {
            var rt = UiNode(parent, name);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(dx, dy);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        Image WhiteBox(Transform parent, string name, float x, float y, float w, float h, int radius)
        {
            var img = At(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
            img.sprite = GetSlice(radius, Color.white, Color.white, 0f);
            img.type = Image.Type.Sliced;
            img.color = Color.white;
            img.raycastTarget = false;
            return img;
        }

        Sprite ResourceSprite(string res)
        {
            if (string.IsNullOrEmpty(res)) return null;
            string key = "res:" + res;
            Sprite sp;
            if (spriteCache.TryGetValue(key, out sp) && sp != null) return sp;
            sp = Resources.Load<Sprite>(res);
            if (sp == null)
            {
                var tex = Resources.Load<Texture2D>(res);
                if (tex != null) sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            }
            if (sp != null) spriteCache[key] = sp;
            return sp;
        }

        Text MidLabel(Transform parent, string name, string text, float dx, float dy, float w, float h, int size, Color col, bool bold = true)
        {
            var t = Mid(parent, name, dx, dy, w, h).gameObject.AddComponent<Text>();
            t.font = uiFont;
            t.fontSize = size;
            t.color = col;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.raycastTarget = false;
            t.supportRichText = true;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.text = text;
            return t;
        }

        Image MidImage(Transform parent, string name, float dx, float dy, float w, float h, Sprite sprite, Color? tint = null)
        {
            var img = Mid(parent, name, dx, dy, w, h).gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = tint ?? Color.white;
            img.preserveAspect = sprite != null;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>以页面坐标 (x,y) 为中心放置（轴心 0.5,0.5）。</summary>
        RectTransform Centered(Transform parent, string name, float x, float y, float w, float h)
        {
            var rt = UiNode(parent, name);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        Image FillRect(Transform parent, string name, float x, float y, float w, float h, Sprite sprite)
        {
            var img = At(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.raycastTarget = false;
            return img;
        }

        Image AtImage(Transform parent, string name, float x, float y, float w, float h, Sprite sprite, Color? tint = null)
        {
            var img = FillRect(parent, name, x, y, w, h, sprite);
            img.color = tint ?? Color.white;
            img.preserveAspect = sprite != null;
            return img;
        }

        Image CenteredImage(Transform parent, string name, float x, float y, float w, float h, Sprite sprite, Color? tint = null)
        {
            var img = Centered(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = tint ?? Color.white;
            img.preserveAspect = sprite != null;
            img.raycastTarget = false;
            return img;
        }

        Image Box(Transform parent, string name, float x, float y, float w, float h, Color fill, int radius = 16, Color? stroke = null, float strokeW = 2f)
        {
            var img = At(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
            img.sprite = GetSlice(radius, fill, stroke ?? Color.clear, stroke.HasValue ? strokeW : 0f);
            img.type = Image.Type.Sliced;
            img.color = Color.white;
            img.raycastTarget = false;
            return img;
        }

        Image CenteredBox(Transform parent, string name, float x, float y, float w, float h, Color fill, int radius = 16, Color? stroke = null, float strokeW = 2f)
        {
            var img = Centered(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
            img.sprite = GetSlice(radius, fill, stroke ?? Color.clear, stroke.HasValue ? strokeW : 0f);
            img.type = Image.Type.Sliced;
            img.color = Color.white;
            img.raycastTarget = false;
            return img;
        }

        Sprite GetSlice(int radius, Color fill, Color stroke, float strokeW)
        {
            string key = radius + ":" + ColorUtility.ToHtmlStringRGBA(fill) + ":" + ColorUtility.ToHtmlStringRGBA(stroke) + ":" + strokeW.ToString("F1");
            Sprite sp;
            if (sliceCache.TryGetValue(key, out sp) && sp != null) return sp;
            sp = SpriteFactory.RoundedSlice(radius, fill, strokeW > 0f ? (Color?)stroke : null, strokeW);
            sliceCache[key] = sp;
            return sp;
        }

        Text Label(Transform parent, string name, string text, float x, float y, float w, float h, int size, Color col,
            TextAnchor align = TextAnchor.MiddleLeft, bool bold = false)
        {
            var t = At(parent, name, x, y, w, h).gameObject.AddComponent<Text>();
            t.font = uiFont;
            t.fontSize = size;
            t.color = col;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.raycastTarget = false;
            t.supportRichText = true;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.font = uiFont;
            t.text = text;
            return t;
        }

        Image MakeButton(Transform parent, string name, float x, float y, float w, float h, string label, int fontSize,
            Color fill, Color stroke, Action onClick, int radius = 16)
        {
            var img = Box(parent, name, x, y, w, h, fill, radius, stroke, 2f);
            img.raycastTarget = true;
            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            var cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
            cb.pressedColor = new Color(0.82f, 0.85f, 0.9f, 1f);
            cb.selectedColor = Color.white;
            cb.disabledColor = new Color(0.6f, 0.62f, 0.66f, 0.7f);
            cb.fadeDuration = 0.06f;
            btn.colors = cb;
            if (onClick != null) btn.onClick.AddListener(() => { PlaySfx(Snd.Click); onClick(); });
            var t = Label(img.transform, "文字", label, 0f, 0f, w, h, fontSize, Ink, TextAnchor.MiddleCenter, true);
            StretchFull(t.rectTransform);
            return img;
        }

        Image MakeTapButton(Transform parent, string name, float x, float y, float w, float h, Action onClick)
        {
            var img = Box(parent, name, x, y, w, h, Hex("#1E5C8A"), 18, Hex("#6FC0FF"), 2.5f);
            img.raycastTarget = true;
            var tap = img.gameObject.AddComponent<MocapTap>();
            tap.onClick = () => { if (onClick != null) onClick(); };
            return img;
        }

        Sprite Art(string file)
        {
            if (string.IsNullOrEmpty(file)) return null;
            Sprite sp;
            if (spriteCache.TryGetValue(file, out sp) && sp != null) return sp;
            sp = SpriteFactory.Art(file);
            if (sp == null)
            {
                Sprite fallback = null;
                switch (file)
                {
                    case "safety_belt": fallback = SpriteFactory.IconBelt(); break;
                    case "foot_clasp": fallback = SpriteFactory.IconClasp(); break;
                    case "safety_rope": fallback = SpriteFactory.IconRope(); break;
                    case "fall_arrester": fallback = SpriteFactory.IconArrester(); break;
                    case "fence_telescopic": fallback = SpriteFactory.IconFence(); break;
                    case "sign_no_close_warning": fallback = SpriteFactory.IconSign(); break;
                }
                sp = fallback;
            }
            if (sp != null) spriteCache[file] = sp;
            return sp;
        }

        Sprite MakeGlowSprite()
        {
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var cols = new Color[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - r);
                a = a * a * (3f - 2f * a);
                cols[y * n + x] = new Color(1f, 1f, 1f, a);
            }
            tex.SetPixels(cols);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }

        Sprite MakeEllipseSprite(int w, int h)
        {
            string key = "ellipse:" + w + "x" + h;
            Sprite sp;
            if (spriteCache.TryGetValue(key, out sp) && sp != null) return sp;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var cols = new Color[w * h];
            float hw = w * 0.5f, hh = h * 0.5f;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = (x + 0.5f - hw) / hw, dy = (y + 0.5f - hh) / hh;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01((1f - d) * hw * 0.5f);
                cols[y * w + x] = new Color(1f, 1f, 1f, a);
            }
            tex.SetPixels(cols);
            tex.Apply();
            sp = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            spriteCache[key] = sp;
            return sp;
        }

        // ------------------------------------------------------------ 跟随骨架的点

        void AddFollow(RectTransform rt, int ja, int jb = -1, float w = 0.5f, Vector2 offset = default(Vector2))
        {
            follows.Add(new FollowMark { rt = rt, useBase = false, ja = ja, jb = jb, w = w, offset = offset });
        }

        void AddFollowBase(RectTransform rt, Vector2 pagePos, Vector2 offset = default(Vector2))
        {
            follows.Add(new FollowMark { rt = rt, useBase = true, basePos = pagePos, offset = offset });
        }

        Vector2 FollowPos(FollowMark f)
        {
            if (f.useBase) return f.basePos + f.offset;
            if (skel == null) return new Vector2(790f, 520f);
            Vector2 p = skel.PagePointBetween(f.ja, f.jb, f.w);
            return p + f.offset;
        }

        void UpdateFollows()
        {
            for (int i = 0; i < follows.Count; i++)
            {
                var f = follows[i];
                if (f.rt == null) continue;
                Vector2 p = FollowPos(f);
                f.rt.anchoredPosition = new Vector2(p.x, -p.y);
            }
        }

        Vector2 JointPage(int ja, int jb = -1, float w = 0.5f)
        {
            if (skel == null) return new Vector2(790f, 520f);
            return skel.PagePointBetween(ja, jb, w);
        }

        // ------------------------------------------------------------ 音效

        AudioSource sfxSource;
        readonly Dictionary<int, AudioClip> sfxClips = new Dictionary<int, AudioClip>();

        enum Snd { Click = 0, Good = 1, Bad = 2, Win = 3, Tick = 4, Step = 5 }

        void PlaySfx(Snd kind)
        {
            if (sfxSource == null)
            {
                sfxSource = gameObject.GetComponent<AudioSource>();
                if (sfxSource == null) sfxSource = gameObject.AddComponent<AudioSource>();
                sfxSource.playOnAwake = false;
                sfxSource.spatialBlend = 0f;
                sfxSource.volume = 0.22f;
            }
            AudioClip clip;
            int key = (int)kind;
            if (!sfxClips.TryGetValue(key, out clip) || clip == null)
            {
                clip = BuildTone(kind);
                sfxClips[key] = clip;
            }
            if (clip != null) sfxSource.PlayOneShot(clip);
        }

        static AudioClip BuildTone(Snd kind)
        {
            int rate = 44100;
            float dur;
            float[] freqs;
            switch (kind)
            {
                case Snd.Good: dur = 0.16f; freqs = new[] { 660f, 990f }; break;
                case Snd.Bad: dur = 0.18f; freqs = new[] { 200f, 150f }; break;
                case Snd.Win: dur = 0.42f; freqs = new[] { 523f, 659f, 784f, 1047f }; break;
                case Snd.Step: dur = 0.09f; freqs = new[] { 420f }; break;
                case Snd.Tick: dur = 0.05f; freqs = new[] { 880f }; break;
                default: dur = 0.06f; freqs = new[] { 760f }; break;
            }
            int n = Mathf.CeilToInt(rate * dur);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float prog = t / dur;
                int seg = Mathf.Min(freqs.Length - 1, Mathf.FloorToInt(prog * freqs.Length));
                float local = prog * freqs.Length - seg;
                float env = Mathf.Sin(Mathf.Clamp01(local) * Mathf.PI) * (1f - prog * 0.35f);
                float f = freqs[seg];
                data[i] = Mathf.Sin(2f * Mathf.PI * f * t) * env * 0.5f;
            }
            var clip = AudioClip.Create("cp_snd_" + (int)kind, n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // ------------------------------------------------------------ 彩带特效

        void Confetti(bool big)
        {
            int count = big ? 54 : 22;
            var rng = new System.Random(big ? 11 : 5);
            Color[] cols = { Warn, Good, Accent, AccentLight, Orange, Hex("#E86AB2") };
            for (int i = 0; i < count; i++)
            {
                float size = 8f + (float)rng.NextDouble() * 8f;
                var img = CenteredImage(fxLayer, "彩带", 960f + ((float)rng.NextDouble() - 0.5f) * 500f, 260f + (float)rng.NextDouble() * 80f, size, size * 1.8f, spRect, cols[rng.Next(cols.Length)]);
                img.raycastTarget = false;
                var p = new ConfettiParticle
                {
                    rt = img.rectTransform,
                    vel = new Vector2(((float)rng.NextDouble() - 0.5f) * 620f, -180f - (float)rng.NextDouble() * 320f),
                    rot = (float)rng.NextDouble() * 360f,
                    spin = ((float)rng.NextDouble() - 0.5f) * 720f,
                    life = 1.1f + (float)rng.NextDouble() * 0.7f,
                    maxLife = 1.8f,
                    color = img.color
                };
                confetti.Add(p);
            }
        }

        sealed class ConfettiParticle
        {
            public RectTransform rt;
            public Vector2 vel;
            public float rot, spin, life, maxLife;
            public Color color;
        }
        readonly List<ConfettiParticle> confetti = new List<ConfettiParticle>();

        void UpdateConfetti(float dt)
        {
            for (int i = confetti.Count - 1; i >= 0; i--)
            {
                var p = confetti[i];
                if (p.rt == null) { confetti.RemoveAt(i); continue; }
                p.life -= dt;
                p.vel.y += 900f * dt;
                p.vel.x *= 0.995f;
                Vector2 pos = p.rt.anchoredPosition;
                pos.x += p.vel.x * dt;
                pos.y -= p.vel.y * dt;
                p.rt.anchoredPosition = pos;
                p.rot += p.spin * dt;
                p.rt.localEulerAngles = new Vector3(0f, 0f, p.rot);
                var img = p.rt.GetComponent<Image>();
                if (img != null)
                {
                    Color c = p.color;
                    c.a = Mathf.Clamp01(p.life / 0.35f);
                    img.color = c;
                }
                if (p.life <= 0f)
                {
                    UnityEngine.Object.Destroy(p.rt.gameObject);
                    confetti.RemoveAt(i);
                }
            }
        }

        void ClearConfetti()
        {
            for (int i = 0; i < confetti.Count; i++)
                if (confetti[i].rt != null) UnityEngine.Object.Destroy(confetti[i].rt.gameObject);
            confetti.Clear();
        }

        // ------------------------------------------------------------ 返回与结算面板

        void BackToSelect()
        {
            SceneManager.LoadScene("LevelSelect");
        }

        void ShowResultCard()
        {
            resultLayer.gameObject.SetActive(true);
            Clear(resultLayer);
            var dim = StretchLayer(resultLayer, "遮罩");
            var dimImg = dim.gameObject.AddComponent<Image>();
            dimImg.sprite = spRect;
            dimImg.color = new Color(0.01f, 0.03f, 0.06f, 0.78f);
            dimImg.raycastTarget = true;

            float cw = 960f, ch = 700f;
            var card = Box(resultLayer, "结算卡", 480f, 176f, cw, ch, Hex("#0F2236F7"), 26, Hex("#3B79AD"), 2.5f);
            var topBand = Box(card.transform, "顶条", 34f, 26f, cw - 68f, 6f, Accent, 3);
            topBand.color = new Color(0.35f, 0.72f, 1f, 0.75f);

            Label(card.transform, "标题", "登杆作业完成", 50f, 48f, 460f, 56f, 40, Ink, TextAnchor.MiddleLeft, true);
            Label(card.transform, "副标题", "media3 真人动捕 · 全流程实操闯关通关", 52f, 104f, 600f, 32f, 20, Muted, TextAnchor.MiddleLeft);

            // 评分星
            for (int i = 0; i < 3; i++)
            {
                bool on = i < stars;
                var st = PicOn(card.transform, "星" + i, cw - 270f + i * 76f, 46f, 62f, 62f, "K3201/ui_star", on ? Warn : Hex("#2A3E54"));
                st.color = on ? Warn : Hex("#2A3E54");
            }
            Label(card.transform, "评价", stars >= 3 ? "操作规范 · 一次到位" : stars == 2 ? "流程完成 · 细节可再练" : "流程完成 · 建议再练一次",
                cw - 300f, 108f, 252f, 30f, 18, stars >= 3 ? Good : Warn, TextAnchor.MiddleRight, true);

            // 数据三格
            string timeStr = FormatTime(levelTime);
            string[] vals = { timeStr, mistakes.ToString(), comboBest.ToString() };
            string[] caps = { "总用时", "失误次数", "最高连击" };
            for (int i = 0; i < 3; i++)
            {
                var cell = Box(card.transform, "数据" + i, 50f + i * 292f, 158f, 272f, 104f, Hex("#132B42"), 16, Hex("#2A4E70"), 1.5f);
                Label(cell.transform, "值", vals[i], 0f, 12f, 272f, 48f, 34, Ink, TextAnchor.MiddleCenter, true);
                Label(cell.transform, "名", caps[i], 0f, 62f, 272f, 28f, 17, Muted, TextAnchor.MiddleCenter);
            }

            // 要点回顾
            Label(card.transform, "回顾标题", "操作要点回顾", 52f, 288f, 300f, 32f, 21, AccentLight, TextAnchor.MiddleLeft, true);
            string[] recap =
            {
                "选具：正确选择安全带（含围杆带、安全绳）与脚扣，先挂好 D 形环",
                "试验：脚扣、安全绳、围杆带逐一做冲击试验，合格才可登杆",
                "杆上：高挂低用，保护绳先挂后拆；上下杆左右脚交替、握牢踩实"
            };
            for (int i = 0; i < recap.Length; i++)
            {
                float y = 334f + i * 62f;
                var dot = Box(card.transform, "序号底" + i, 52f, y, 36f, 36f, Hex("#1A4C72"), 18);
                Label(dot.transform, "号", (i + 1).ToString(), 0f, 0f, 36f, 36f, 19, AccentLight, TextAnchor.MiddleCenter, true);
                Label(card.transform, "回顾" + i, recap[i], 104f, y - 4f, cw - 160f, 46f, 20, Hex("#D6E4F2"), TextAnchor.MiddleLeft);
            }

            var again = MakeButton(card.transform, "再练一次", 50f, ch - 106f, 300f, 66f, "再练一次", 24, Hex("#1B4C74"), Hex("#5EA9E4"), () => ResetLevel(true), 18);
            again.rectTransform.anchoredPosition = new Vector2(50f, -(ch - 106f));
            var back = MakeButton(card.transform, "返回选关", cw - 350f, ch - 106f, 300f, 66f, "返回选关", 24, Hex("#143349"), Hex("#3C6B8F"), BackToSelect, 18);
            back.rectTransform.anchoredPosition = new Vector2(cw - 350f, -(ch - 106f));
        }

        Image PicOn(Transform parent, string name, float x, float y, float w, float h, string res, Color tint)
        {
            Sprite sp = ResourceSprite(res);
            var img = AtImage(parent, name, x, y, w, h, sp, tint);
            img.preserveAspect = true;
            return img;
        }

        static string FormatTime(float sec)
        {
            int s = Mathf.Max(0, Mathf.FloorToInt(sec));
            return (s / 60).ToString("00") + ":" + (s % 60).ToString("00");
        }

        static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
                UnityEngine.Object.Destroy(t.GetChild(i).gameObject);
        }
    }
}
