using System;
using System.Collections;
using System.Collections.Generic;
using ClimbPole;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace K31Shared
{
    public enum ToastKind { Info, Good, Warn, Bad }
    public enum SfxKind { Click, Pop, Good, Bad, Tick, Clack, Trip, Beep, Zap, Whoosh, Win }

    /// <summary>
    /// 通用指针手柄：点击 / 拖拽统一回调页面坐标（1920×1080 设计画布，左上角为原点、y 向下）。
    /// 同时挂 Button 会造成一次点击触发两处，点击与拖拽并存的可操作元素只用这一个组件。
    /// </summary>
    public sealed class K31Drag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
    {
        public RectTransform page;
        public Action<Vector2> onBegin, onDrag, onEnd, onClick;

        public Vector2 Last { get; private set; }

        Vector2 ToPage(Vector2 screen)
        {
            Vector2 lp;
            if (page == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(page, screen, null, out lp)) return Last;
            return new Vector2(lp.x + 960f, 540f - lp.y);
        }

        public void OnPointerClick(PointerEventData e)
        {
            Last = ToPage(e.position);
            if (onClick != null) onClick(Last);
        }

        public void OnBeginDrag(PointerEventData e)
        {
            Last = ToPage(e.position);
            if (onBegin != null) onBegin(Last);
        }

        public void OnDrag(PointerEventData e)
        {
            Vector2 p = ToPage(e.position);
            if (onDrag != null) onDrag(p);
            Last = p;
        }

        public void OnEndDrag(PointerEventData e)
        {
            Last = ToPage(e.position);
            if (onEnd != null) onEnd(Last);
        }
    }

    public abstract partial class K31BaseLevel
    {
        // ------------------------------------------------------------ 配色与版面

        public static readonly Color BgTop = Hex("#1B2B3D");
        public static readonly Color BgBot = Hex("#0C1521");
        public static readonly Color Panel = Hex("#132337");
        public static readonly Color PanelHi = Hex("#1F3A57");
        public static readonly Color Ink = Hex("#EDF3FA");
        public static readonly Color Muted = Hex("#A9BDD2");
        public static readonly Color Dim = Hex("#6B8299");
        public static readonly Color Accent = Hex("#2F80ED");
        public static readonly Color AccentLight = Hex("#6FB1FF");
        public static readonly Color Good = Hex("#2FBF71");
        public static readonly Color Warn = Hex("#F2C94C");
        public static readonly Color Bad = Hex("#E2574C");
        public static readonly Color Orange = Hex("#F28C28");
        public static readonly Color Copper = Hex("#D98A4A");
        public static readonly Color Steel = Hex("#B9C2CC");
        public static readonly Color WireL1 = Hex("#F2C01A");
        public static readonly Color WireL2 = Hex("#22A64B");
        public static readonly Color WireL3 = Hex("#E03A2F");
        public static readonly Color WireN = Hex("#2F6FE4");
        public static readonly Color WirePE = Hex("#9BBF2E");
        public static readonly Color BoxYellow = Hex("#F5B31B");

        protected const float PageW = 1920f, PageH = 1080f;
        public const float ContentY = 186f;     // 阶段内容区上沿（顶栏 100 + 任务条）
        public const float ContentH = 812f;     // 内容区高度（下沿 998，以下留给提示条和 AI 助手按钮）

        public static Color Hex(string h)
        {
            h = h.TrimStart('#');
            return new Color(Convert.ToInt32(h.Substring(0, 2), 16) / 255f, Convert.ToInt32(h.Substring(2, 2), 16) / 255f,
                Convert.ToInt32(h.Substring(4, 2), 16) / 255f, 1f);
        }

        // ------------------------------------------------------------ 界面引用

        protected Canvas canvas;
        protected RectTransform root, page, bgLayer, chromeLayer, stageLayer, fxLayer, modalLayer, toastLayer, confettiLayer;
        Coroutine confettiCo;
        protected Sprite spCircle, spRing, spRect, spGlow, spPanel, spBtn, spCheck, spCross, spHazard;
        protected Font uiFont;
        protected readonly Dictionary<string, Sprite> spriteCache = new Dictionary<string, Sprite>();

        // 顶栏与任务条
        protected readonly List<Image> chipBg = new List<Image>();
        protected readonly List<Image> chipIcon = new List<Image>();
        protected readonly List<RectTransform> chipCheck = new List<RectTransform>();
        protected Text bannerNum, bannerTitle, bannerTask;
        protected RectTransform bannerRt;

        // 引导
        protected RectTransform guideTarget;
        protected bool guideOn;
        protected Vector2 guidePoint;
        protected float guideRadius;
        protected RectTransform guideRingRt, guideHandRt;

        // 提示条
        protected RectTransform toastRt;
        protected CanvasGroup toastGroup;
        protected Image toastIcon;
        protected Text toastText;
        protected Coroutine toastRoutine;
        protected int toastSeq;

        // 弹窗
        protected RectTransform modalDim, modalCard;
        protected bool modalOpen;

        // 音效
        protected AudioSource sfxSource, goodSource, motorSource;
        protected readonly Dictionary<SfxKind, AudioClip> clips = new Dictionary<SfxKind, AudioClip>();
        protected AudioClip humClip;

        // ------------------------------------------------------------ 根节点搭建

        protected void BuildUiRoot()
        {
            spCircle = SpriteFactory.Circle(64, Color.white);
            spRing = SpriteFactory.Ring(96, 7, Color.white);
            spRect = SpriteFactory.Rect(8, 8, Color.white);
            spPanel = SpriteFactory.RoundedSlice(18, Color.white);
            spBtn = SpriteFactory.RoundedSlice(14, Color.white);
            spCheck = SpriteFactory.Check(64, Color.white);
            spCross = SpriteFactory.RoundedSlice(6, Color.white);
            spGlow = MakeGlowSprite(128);
            spHazard = MakeHazardSprite();
            uiFont = LoadUiFont();
            InitSfx();

            var go = new GameObject("K31UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(transform, false);
            canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(PageW, PageH);
            // Expand：任何屏幕比例下 1920×1080 设计画布都完整可见，多出来的部分由背景填充
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            root = (RectTransform)go.transform;

            bgLayer = Stretch(root, "背景");
            var bg = bgLayer.gameObject.AddComponent<Image>();
            bg.sprite = SpriteFactory.VerticalGradient(8, 256, BgTop, BgBot);
            bg.raycastTarget = false;

            page = At(root, "页面", 0f, 0f, PageW, PageH);
            page.anchorMin = page.anchorMax = new Vector2(0.5f, 0.5f);
            page.pivot = new Vector2(0.5f, 0.5f);
            page.anchoredPosition = Vector2.zero;

            chromeLayer = Stretch(page, "顶栏");
            stageLayer = Stretch(page, "阶段内容");
            fxLayer = Stretch(page, "特效");
            modalLayer = Stretch(page, "弹窗");
            toastLayer = Stretch(page, "提示条");
            // 庆祝碎纸屑单独一层：独立于 fxLayer，切阶段重建页面时不会被 ClearTransientFx 清掉
            confettiLayer = Stretch(page, "彩纸屑");

            BuildChrome();
            BuildGuide();
            BuildToast();
        }

        protected Font LoadUiFont()
        {
            Font f = Resources.Load<Font>("Scene4ChineseFont");
            if (f == null) f = Resources.Load<Font>("ClimbPoleFont");
            if (f == null) f = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "Noto Sans CJK SC", "Arial" }, 36);
            return f;
        }

        // ------------------------------------------------------------ 资源加载

        /// <summary>按 Resources 相对路径加载贴图，例如 "K3301/breaker_3p"。</summary>
        public Sprite Load(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            Sprite sp;
            if (spriteCache.TryGetValue(key, out sp)) return sp;
            // 贴图若导入成「Multiple」精灵，直接 Load 会拿到一小块；这里取面积最大的子图
            var all = Resources.LoadAll<Sprite>(key);
            if (all != null && all.Length > 0)
            {
                sp = all[0];
                for (int i = 1; i < all.Length; i++)
                    if (all[i].rect.width * all[i].rect.height > sp.rect.width * sp.rect.height) sp = all[i];
            }
            if (sp == null)
            {
                var tex = Resources.Load<Texture2D>(key);
                if (tex != null) sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            }
            if (sp != null) spriteCache[key] = sp;
            return sp;
        }

        /// <summary>九宫格精灵（border 单位为贴图像素）。</summary>
        public Sprite LoadSlice(string key, float border)
        {
            string ck = key + "#slice" + border;
            Sprite sp;
            if (spriteCache.TryGetValue(ck, out sp)) return sp;
            var raw = Load(key);
            if (raw == null) return null;
            sp = Sprite.Create(raw.texture, raw.rect, new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(border, border, border, border));
            spriteCache[ck] = sp;
            return sp;
        }

        protected Sprite MakeGlowSprite(int size)
        {
            var cols = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f;
                float dy = (y + 0.5f) / size * 2f - 1f;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                cols[y * size + x] = new Color(1f, 1f, 1f, a * a);
            }
            return MakeSprite(cols, size, size);
        }

        protected Sprite MakeHazardSprite()
        {
            const int N = 64;
            var cols = new Color[N * N];
            Color a = Hex("#F5B31B"), b = Hex("#20262D");
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                int band = (x + y) / 16;
                cols[y * N + x] = (band & 1) == 0 ? a : b;
            }
            var sp = MakeSprite(cols, N, N);
            sp.texture.wrapMode = TextureWrapMode.Repeat;
            sp.texture.Apply();
            return sp;
        }

        protected Sprite MakeSprite(Color[] cols, int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(cols);
            tex.Apply();
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.hideFlags = HideFlags.HideAndDontSave;
            var sp = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            sp.hideFlags = HideFlags.HideAndDontSave;
            return sp;
        }

        // ------------------------------------------------------------ 布局基础件（页面坐标：左上角原点，y 向下）

        protected RectTransform At(Transform p, string name, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(p, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        /// <summary>以中心定位的矩形（锚点仍在父节点左上角，anchoredPosition 即中心）。</summary>
        protected RectTransform AtC(Transform p, string name, float cx, float cy, float w, float h)
        {
            var rt = At(p, name, 0f, 0f, w, h);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(cx, -cy);
            return rt;
        }

        protected RectTransform Stretch(Transform p, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(p, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }

        protected void Clear(Transform t)
        {
            if (t == null) return;
            for (int i = t.childCount - 1; i >= 0; i--)
            {
                var c = t.GetChild(i);
                c.gameObject.SetActive(false);
                c.SetParent(null, false);
                Destroy(c.gameObject);
            }
        }

        /// <summary>矩形中心在页面坐标里的位置（对任意锚点 / 缩放 / 旋转都成立）。</summary>
        protected Vector2 PageOf(RectTransform rt)
        {
            if (rt == null) return Vector2.zero;
            Vector2 lp = page.InverseTransformPoint(rt.TransformPoint(rt.rect.center));
            return new Vector2(lp.x + PageW * 0.5f, PageH * 0.5f - lp.y);
        }

        /// <summary>清掉特效层里的临时动画物体（引导手势保留）。</summary>
        protected void ClearTransientFx()
        {
            if (fxLayer == null) return;
            for (int i = fxLayer.childCount - 1; i >= 0; i--)
            {
                var c = fxLayer.GetChild(i);
                if (c == guideRingRt || c == guideHandRt) continue;
                c.gameObject.SetActive(false);
                c.SetParent(null, false);
                Destroy(c.gameObject);
            }
        }

        // ------------------------------------------------------------ 基础控件

        protected Image ImageOf(RectTransform rt, Sprite sp, Color col)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sp;
            img.color = col;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>深色圆角面板。</summary>
        protected Image PanelBox(Transform p, string name, float x, float y, float w, float h, Color fill)
        {
            var img = ImageOf(At(p, name, x, y, w, h), spPanel, fill);
            img.type = Image.Type.Sliced;
            return img;
        }

        /// <summary>实心圆角矩形 / 胶囊（radius 为圆角半径）。</summary>
        protected Image RoundBox(Transform p, string name, float x, float y, float w, float h, Color fill, float radius)
        {
            var img = ImageOf(At(p, name, x, y, w, h), SpriteFactory.RoundedSlice(Mathf.Max(1, Mathf.RoundToInt(radius)), Color.white), fill);
            img.type = Image.Type.Sliced;
            return img;
        }

        protected Image CircleBox(Transform p, string name, float cx, float cy, float d, Color fill)
        {
            return ImageOf(AtC(p, name, cx, cy, d, d), spCircle, fill);
        }

        protected Image RingBox(Transform p, string name, float cx, float cy, float d, Color fill)
        {
            return ImageOf(AtC(p, name, cx, cy, d, d), spRing, fill);
        }

        protected Image Line(Transform p, string name, float x1, float y1, float x2, float y2, float thick, Color c)
        {
            float dx = x2 - x1, dy = y2 - y1;
            float len = Mathf.Max(1f, Mathf.Sqrt(dx * dx + dy * dy));
            var rt = At(p, name, 0f, 0f, len, thick);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2((x1 + x2) * 0.5f, -(y1 + y2) * 0.5f);
            rt.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(-(y2 - y1), dx) * Mathf.Rad2Deg);
            return ImageOf(rt, spRect, c);
        }

        protected Text Label(Transform p, string name, string text, float x, float y, float w, float h, int size, Color col,
            TextAnchor anchor = TextAnchor.MiddleLeft, bool bold = false, bool wrap = false)
        {
            var t = At(p, name, x, y, w, h).gameObject.AddComponent<Text>();
            t.font = uiFont;
            t.fontSize = size;
            t.color = col;
            t.alignment = anchor;
            t.text = text ?? "";
            t.raycastTarget = false;
            t.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            return t;
        }

        /// <summary>贴图（保持宽高比，居中填入矩形）。</summary>
        protected Image Pic(Transform p, string name, string key, float x, float y, float w, float h)
        {
            var img = ImageOf(At(p, name, x, y, w, h), Load(key), Color.white);
            img.preserveAspect = true;
            return img;
        }

        /// <summary>九宫格贴图（箱壳、铜排、导轨等）。ppuMul 传 1/k 可让边框随缩放等比放大。</summary>
        protected Image SlicePic(Transform p, string name, string key, float border, float x, float y, float w, float h, Color tint, float ppuMul = 1f, bool tiled = false)
        {
            var img = ImageOf(At(p, name, x, y, w, h), LoadSlice(key, border), tint);
            img.type = tiled ? Image.Type.Tiled : Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = ppuMul;
            return img;
        }

        /// <summary>图标 + 文字按钮。</summary>
        protected Image TextButton(Transform p, string name, string iconKey, string text, float x, float y, float w, float h, Color bg, Action onClick)
        {
            var img = ImageOf(At(p, name, x, y, w, h), spBtn, bg);
            img.type = Image.Type.Sliced;
            img.raycastTarget = true;
            HookButton(img, onClick);
            float iconW = string.IsNullOrEmpty(iconKey) ? 0f : h * 0.62f;
            if (iconW > 0f) Pic(img.transform, "图标", iconKey, 16f, (h - iconW) * 0.5f, iconW, iconW);
            int size = Mathf.RoundToInt(h * 0.42f);
            Label(img.transform, "文字", text, iconW > 0f ? 18f + iconW : 0f, 0f, w - iconW - (iconW > 0f ? 34f : 0f), h, size, Ink,
                TextAnchor.MiddleCenter, true);
            return img;
        }

        /// <summary>纯图标按钮。</summary>
        protected Image IconButton(Transform p, string name, string iconKey, float x, float y, float size, Color bg, Color iconCol, Action onClick)
        {
            var img = ImageOf(At(p, name, x, y, size, size), spBtn, bg);
            img.type = Image.Type.Sliced;
            img.raycastTarget = true;
            HookButton(img, onClick);
            var ic = Pic(img.transform, "图标", iconKey, size * 0.2f, size * 0.2f, size * 0.6f, size * 0.6f);
            ic.color = iconCol;
            return img;
        }

        protected void HookButton(Image img, Action onClick)
        {
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var cb = b.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.18f, 1.18f, 1.14f, 1f);
            cb.pressedColor = new Color(0.78f, 0.84f, 0.92f, 1f);
            cb.selectedColor = Color.white;
            cb.disabledColor = new Color(0.62f, 0.62f, 0.62f, 0.7f);
            cb.fadeDuration = 0.06f;
            b.colors = cb;
            if (onClick != null) b.onClick.AddListener(() => { Sfx(SfxKind.Click, 0.5f); onClick(); });
        }

        /// <summary>给图形挂点击 / 拖拽手柄（回调页面坐标）。</summary>
        protected K31Drag Draggable(Graphic g, Action<Vector2> onEnd = null, Action<Vector2> onDrag = null, Action<Vector2> onClick = null, Action<Vector2> onBegin = null)
        {
            g.raycastTarget = true;
            var d = g.gameObject.AddComponent<K31Drag>();
            d.page = page;
            d.onEnd = onEnd;
            d.onDrag = onDrag;
            d.onClick = onClick;
            d.onBegin = onBegin;
            return d;
        }

        // ------------------------------------------------------------ 顶栏、任务条

        protected void BuildChrome()
        {
            Clear(chromeLayer);

            var bar = ImageOf(At(chromeLayer, "顶栏底", 0f, 0f, PageW, 100f), spPanel, Hex("#0D1A2A"));
            bar.type = Image.Type.Sliced;
            var stripe = ImageOf(At(chromeLayer, "警示条", 0f, 96f, PageW, 10f), spHazard, Color.white);
            stripe.type = Image.Type.Tiled;

            Label(chromeLayer, "标题", LevelTitle, 24f, 10f, 470f, 46f, TitleFontSize, Ink, TextAnchor.MiddleLeft, true);
            Label(chromeLayer, "副标题", HeaderSubtitle, 26f, 58f, 470f, 26f, 15, Muted);

            chipBg.Clear();
            chipIcon.Clear();
            chipCheck.Clear();
            const float chipX0 = 496f, chipW = 136f, chipGap = 4f;
            for (int i = 0; i < StageChipCount; i++)
            {
                float x = chipX0 + i * (chipW + chipGap);
                var bg = ImageOf(At(chromeLayer, "阶段" + (i + 1), x, 18f, chipW, 64f), spBtn, PanelHi);
                bg.type = Image.Type.Sliced;
                var numBg = CircleBox(bg.transform, "序号", 14f, 12f, 22f, Hex("#2C4663"));
                Label(numBg.rectTransform, "数字", (i + 1).ToString(), 0f, 0f, 22f, 22f, 13, Color.white, TextAnchor.MiddleCenter, true);
                var ic = Pic(bg.transform, "图标", StageIconKeys[i], 8f, 20f, 34f, 34f);
                Label(bg.transform, "名称", StageShortNames[i], 46f, 0f, chipW - 48f, 64f, 15, Muted, TextAnchor.MiddleLeft, true);
                var ck = AtC(bg.transform, "完成", chipW - 10f, 10f, 22f, 22f);
                ImageOf(ck, spCircle, Good);
                var cki = Pic(ck, "勾", "K3201/ui_check", 3f, 3f, 16f, 16f);
                cki.color = Color.white;
                ck.gameObject.SetActive(false);
                chipBg.Add(bg);
                chipIcon.Add(ic);
                chipCheck.Add(ck);
            }

            IconButton(chromeLayer, "重玩", "K3201/ui_restart", 1806f, 24f, 52f, PanelHi, Ink, () => ResetLevel(true));
            IconButton(chromeLayer, "返回选关", "K3201/ui_exit", 1864f, 24f, 52f, PanelHi, Ink, () => LevelExit.ToLevelSelect());

            bannerRt = PanelBox(chromeLayer, "任务条", 30f, 112f, PageW - 60f, 64f, Panel).rectTransform;
            var num = CircleBox(bannerRt, "序号", 44f, 32f, 44f, Accent);
            bannerNum = Label(num.rectTransform, "序号文字", "1", 0f, 0f, 44f, 44f, 24, Color.white, TextAnchor.MiddleCenter, true);
            bannerTitle = Label(bannerRt, "阶段名", "", 82f, 0f, 330f, 64f, 25, Ink, TextAnchor.MiddleLeft, true);
            bannerTask = Label(bannerRt, "任务", "", 410f, 0f, PageW - 60f - 430f, 64f, 22, Muted);
        }

        protected void RefreshChrome()
        {
            int curChip = ChipIndexOf(stage);
            for (int i = 0; i < chipBg.Count; i++)
            {
                bool done = i < curChip;
                bool cur = i == curChip;
                chipBg[i].color = cur ? Accent : done ? Hex("#1E5A3C") : PanelHi;
                chipIcon[i].color = cur ? Color.white : done ? Good : new Color(1f, 1f, 1f, 0.42f);
                chipCheck[i].gameObject.SetActive(done);
                var name = chipBg[i].transform.Find("名称");
                if (name != null) name.GetComponent<Text>().color = cur ? Color.white : done ? Ink : Muted;
            }
            RefreshBanner();
        }

        protected void RefreshBanner()
        {
            if (bannerTitle == null) return;
            bannerRt.gameObject.SetActive(true);
            int chip = ChipIndexOf(stage);
            bannerTitle.text = "第 " + (chip + 1) + " 步 · " + StageShortNames[chip];
            bannerNum.text = (chip + 1).ToString();
            bannerTask.text = taskText ?? "";
        }

        // ------------------------------------------------------------ 引导

        protected void BuildGuide()
        {
            guideRingRt = AtC(fxLayer, "引导圈", 0f, 0f, 120f, 120f);
            ImageOf(guideRingRt, spRing, new Color(1f, 0.84f, 0.3f, 0.95f));
            guideHandRt = AtC(fxLayer, "引导手势", 0f, 0f, 80f, 80f);
            ImageOf(guideHandRt, Load("K3201/ui_point"), Color.white);
            guideRingRt.gameObject.SetActive(false);
            guideHandRt.gameObject.SetActive(false);
        }

        /// <summary>让金色引导圈跟随某个界面元素（元素移动时圈也会跟着动）。</summary>
        public void GuideTo(Transform target, float pad = 14f)
        {
            var rt = target as RectTransform;
            if (rt == null) { GuideOff(); return; }
            guideTarget = rt;
            float gw = rt.rect.width, gh = rt.rect.height;
            guideRadius = Mathf.Min(Mathf.Max(gw, gh) * 0.5f, Mathf.Min(gw, gh) * 0.5f + 18f) + pad;
            guideOn = true;
        }

        public void GuideAt(float x, float y, float radius)
        {
            guideTarget = null;
            guidePoint = new Vector2(x, y);
            guideRadius = radius;
            guideOn = true;
        }

        public void GuideOff()
        {
            guideOn = false;
        }

        protected void UpdateGuide()
        {
            if (guideRingRt == null) return;
            if (guideRingRt.gameObject.activeSelf != guideOn) guideRingRt.gameObject.SetActive(guideOn);
            if (guideHandRt.gameObject.activeSelf != guideOn) guideHandRt.gameObject.SetActive(guideOn);
            if (!guideOn) return;
            Vector2 c = guideTarget != null ? PageOf(guideTarget) : guidePoint;
            float t = Time.unscaledTime;
            float pulse = 1f + Mathf.Sin(t * 4.2f) * 0.06f;
            float d = guideRadius * 2f * pulse;
            guideRingRt.sizeDelta = new Vector2(d, d);
            guideRingRt.anchoredPosition = new Vector2(c.x, -c.y);
            guideRingRt.localEulerAngles = new Vector3(0f, 0f, t * 40f);
            float tap = 1f + Mathf.Sin(t * 7.5f) * 0.14f;
            guideHandRt.sizeDelta = new Vector2(80f * tap, 80f * tap);
            guideHandRt.anchoredPosition = new Vector2(c.x + guideRadius * 0.55f, -(c.y - guideRadius * 0.55f));
        }

        // ------------------------------------------------------------ 提示条

        protected void BuildToast()
        {
            toastRt = At(toastLayer, "提示条", 0f, 0f, 600f, 76f);
            toastRt.anchorMin = toastRt.anchorMax = new Vector2(0.5f, 0f);
            toastRt.pivot = new Vector2(0.5f, 0f);
            toastRt.anchoredPosition = new Vector2(0f, 10f);
            var bg = ImageOf(toastRt, spPanel, Hex("#0B1624"));
            bg.type = Image.Type.Sliced;
            bg.raycastTarget = false;
            toastGroup = toastRt.gameObject.AddComponent<CanvasGroup>();
            toastGroup.alpha = 0f;
            toastGroup.blocksRaycasts = false;
            toastGroup.interactable = false;
            toastIcon = Pic(toastRt, "图标", "K3201/ui_info", 18f, 16f, 44f, 44f);
            toastText = Label(toastRt, "文字", "", 76f, 0f, 500f, 76f, 24, Ink, TextAnchor.MiddleLeft);
            toastRt.gameObject.SetActive(false);
        }

        public void Toast(string msg, ToastKind kind, float duration = 3.2f)
        {
            if (toastRt == null) return;
            toastSeq++;
            int my = toastSeq;
            string key = kind == ToastKind.Good ? "K3201/ui_check" : kind == ToastKind.Bad ? "K3201/ui_cross" : kind == ToastKind.Warn ? "K3201/ui_warn" : "K3201/ui_info";
            Color col = kind == ToastKind.Good ? Good : kind == ToastKind.Bad ? Bad : kind == ToastKind.Warn ? Warn : AccentLight;
            toastIcon.sprite = Load(key);
            toastIcon.color = col;
            string txt = msg ?? "";
            toastText.text = txt;
            float tw = 0f;
            foreach (char ch in txt) tw += ch < 128 ? 13f : 24f;
            float bw = Mathf.Clamp(tw + 120f, 320f, 1380f);
            toastRt.sizeDelta = new Vector2(bw, 76f);
            toastText.rectTransform.sizeDelta = new Vector2(bw - 92f, 76f);
            if (kind != ToastKind.Good && kind != ToastKind.Bad) Sfx(SfxKind.Click, 0.45f);
            toastRt.gameObject.SetActive(true);
            toastRt.SetAsLastSibling();
            toastGroup.alpha = 1f;
            toastRt.localScale = Vector3.one;
            if (toastRoutine != null) StopCoroutine(toastRoutine);
            toastRoutine = StartCoroutine(ToastRoutine(my, duration));
        }

        protected IEnumerator ToastRoutine(int seq, float dur)
        {
            float t = 0f;
            while (t < 0.2f && toastRt != null)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / 0.2f);
                float s = k < 0.6f ? Mathf.Lerp(0.6f, 1.12f, k / 0.6f) : Mathf.Lerp(1.12f, 1f, (k - 0.6f) / 0.4f);
                toastRt.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            if (toastRt != null) toastRt.localScale = Vector3.one;
            yield return new WaitForSecondsRealtime(Mathf.Max(0.4f, dur));
            if (seq != toastSeq) yield break;
            t = 0f;
            while (t < 0.3f && toastRt != null)
            {
                t += Time.unscaledDeltaTime;
                if (seq != toastSeq) yield break;
                toastGroup.alpha = 1f - Mathf.Clamp01(t / 0.3f);
                yield return null;
            }
            if (seq == toastSeq && toastRt != null) toastRt.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------ 通用动效

        /// <summary>弹性放大（成功落位的「啵」一下）。</summary>
        protected void Pop(RectTransform rt, float amount = 0.28f)
        {
            if (rt == null) return;
            StartCoroutine(PopRoutine(rt, amount));
        }

        protected IEnumerator PopRoutine(RectTransform rt, float amount)
        {
            float t = 0f;
            while (t < 0.34f && rt != null)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / 0.34f);
                float s = 1f + Mathf.Sin(k * Mathf.PI) * amount * (1f - k * 0.35f);
                rt.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            if (rt != null) rt.localScale = Vector3.one;
        }

        /// <summary>横向抖动（错误反馈）。</summary>
        protected void Shake(RectTransform rt)
        {
            if (rt == null) return;
            StartCoroutine(ShakeRoutine(rt));
        }

        protected IEnumerator ShakeRoutine(RectTransform rt)
        {
            Vector2 basePos = rt.anchoredPosition;
            float t = 0f;
            while (t < 0.4f && rt != null)
            {
                t += Time.unscaledDeltaTime;
                float amp = 12f * (1f - Mathf.Clamp01(t / 0.4f));
                rt.anchoredPosition = basePos + new Vector2(Mathf.Sin(t * 60f) * amp, 0f);
                yield return null;
            }
            if (rt != null) rt.anchoredPosition = basePos;
        }


        /// <summary>点击正确设备时的反馈动画：图块放大回弹 + 白光 + 扩散圈 + 对勾。</summary>
        protected void PopTile(RectTransform rt, Color col)
        {
            if (rt == null) return;
            StartCoroutine(PopTileRoutine(rt));
            Vector2 c = PageOf(rt);
            float w = rt.rect.width, h = rt.rect.height;
            BurstAt(c.x, c.y - 4f, 0);
            StartCoroutine(ClickFxRoutine(c.x, c.y, w, h, col));
        }

        protected IEnumerator PopAfterRebuild(string key)
        {
            yield return null;
            RectTransform rt;
            if (equipTargets.TryGetValue(key, out rt) && rt != null) PopTile(rt, Good);
        }

        protected IEnumerator PopTileRoutine(RectTransform rt)
        {
            Vector2 basePos = rt.anchoredPosition;
            float w = rt.rect.width, h = rt.rect.height;
            float t = 0f;
            const float dur = 0.30f;
            while (t < dur && rt != null)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / dur);
                float s = 1f + Mathf.Sin(k * Mathf.PI) * 0.18f;
                rt.localScale = new Vector3(s, s, 1f);
                rt.anchoredPosition = basePos + new Vector2(-w * (s - 1f) * 0.5f, h * (s - 1f) * 0.5f);
                yield return null;
            }
            if (rt != null) { rt.localScale = Vector3.one; rt.anchoredPosition = basePos; }
        }

        protected IEnumerator ClickFxRoutine(float cx, float cy, float w, float h, Color col)
        {
            float ringSize = Mathf.Max(w, h);
            var ring = AtC(fxLayer, "点击圈", cx, cy, ringSize, ringSize);
            var rimg = ImageOf(ring, spRing, col);
            var flash = AtC(fxLayer, "点击光", cx, cy, w, h);
            var fimg = ImageOf(flash, spPanel, new Color(1f, 1f, 1f, 0.55f));
            fimg.type = Image.Type.Sliced;
            float fa = w * h > 30000f ? 0.28f : 0.55f;
            float t = 0f;
            const float dur = 0.38f;
            while (t < dur && ring != null && flash != null)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / dur);
                float e = 1f - Mathf.Pow(1f - k, 2.2f);
                float rs = 0.72f + e * 0.72f;
                ring.localScale = new Vector3(rs, rs, 1f);
                var rc = col; rc.a = 0.95f * (1f - k);
                rimg.color = rc;
                float fs = 1f + e * 0.22f;
                flash.localScale = new Vector3(fs, fs, 1f);
                fimg.color = new Color(1f, 1f, 1f, fa * (1f - k));
                yield return null;
            }
            if (ring != null) { ring.gameObject.SetActive(false); Destroy(ring.gameObject); }
            if (flash != null) { flash.gameObject.SetActive(false); Destroy(flash.gameObject); }
        }

        protected void Tween(float dur, Action<float> onUpdate, Action onDone = null, bool easeOut = true)
        {
            StartCoroutine(TweenRoutine(dur, onUpdate, onDone, easeOut));
        }

        protected IEnumerator TweenRoutine(float dur, Action<float> onUpdate, Action onDone, bool easeOut)
        {
            float t = 0f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / dur);
                if (onUpdate != null) onUpdate(easeOut ? 1f - Mathf.Pow(1f - k, 3f) : k * k * k);
                yield return null;
            }
            if (onUpdate != null) onUpdate(1f);
            if (onDone != null) onDone();
        }

        /// <summary>在页面某处弹出勾 / 叉 / 星，并向上飘散。</summary>
        protected void BurstAt(float x, float y, int kind)
        {
            string key = kind == 0 ? "K3201/ui_check" : kind == 1 ? "K3201/ui_cross" : kind == 2 ? "K3201/ui_star" : "K3201/ui_warn";
            Color col = kind == 0 ? Good : kind == 1 ? Bad : kind == 2 ? Warn : AccentLight;
            StartCoroutine(BurstRoutine(Load(key), col, x, y));
        }

        protected void Burst(RectTransform rt, int kind = 0)
        {
            if (rt == null) return;
            Vector2 c = PageOf(rt);
            BurstAt(c.x, c.y - 4f, kind);
        }

        protected IEnumerator BurstRoutine(Sprite sp, Color col, float x, float y)
        {
            var rt = AtC(fxLayer, "反馈", x, y, 76f, 76f);
            ImageOf(rt, sp, col);
            float t = 0f;
            const float dur = 0.7f;
            while (t < dur && rt != null)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / dur);
                float s = k < 0.25f ? Mathf.Lerp(0.4f, 1.3f, k / 0.25f) : Mathf.Lerp(1.3f, 1.05f, Mathf.Clamp01((k - 0.25f) / 0.25f));
                rt.localScale = new Vector3(s, s, 1f);
                var c = col;
                c.a = k < 0.55f ? 1f : Mathf.Clamp01(1f - (k - 0.55f) / 0.45f);
                rt.GetComponent<Image>().color = c;
                rt.anchoredPosition = new Vector2(x, -(y - 34f * k));
                yield return null;
            }
            if (rt != null) { rt.gameObject.SetActive(false); Destroy(rt.gameObject); }
        }

        /// <summary>电火花（接线成功、合闸）。</summary>
        protected void Spark(float x, float y, Color col)
        {
            Sfx(SfxKind.Zap, 0.4f);
            StartCoroutine(SparkRoutine(x, y, col));
        }

        protected IEnumerator SparkRoutine(float x, float y, Color col)
        {
            var rt = AtC(fxLayer, "电火花", x, y, 96f, 96f);
            var img = ImageOf(rt, spGlow, col);
            float t = 0f;
            while (t < 0.45f && rt != null)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / 0.45f);
                float s = 0.4f + k * 1.6f;
                rt.localScale = new Vector3(s, s, 1f);
                var c = col;
                c.a = 1f - k;
                img.color = c;
                yield return null;
            }
            if (rt != null) { rt.gameObject.SetActive(false); Destroy(rt.gameObject); }
        }

        /// <summary>飘字（「咔哒」「太紧」之类的即时反馈）。</summary>
        protected void FloatText(float x, float y, string text, Color col, int size = 28)
        {
            StartCoroutine(FloatTextRoutine(x, y, text, col, size));
        }

        protected IEnumerator FloatTextRoutine(float x, float y, string text, Color col, int size)
        {
            var rt = AtC(fxLayer, "飘字", x, y, 420f, 48f);
            var t = Label(rt, "文字", text, 0f, 0f, 420f, 48f, size, col, TextAnchor.MiddleCenter, true);
            var ol = t.gameObject.AddComponent<Outline>();
            ol.effectColor = new Color(0f, 0f, 0f, 0.8f);
            ol.effectDistance = new Vector2(1.5f, -1.5f);
            float time = 0f;
            const float dur = 0.95f;
            while (time < dur && rt != null)
            {
                time += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(time / dur);
                rt.anchoredPosition = new Vector2(x, -(y - 56f * k));
                var c = col;
                c.a = k < 0.6f ? 1f : Mathf.Clamp01(1f - (k - 0.6f) / 0.4f);
                t.color = c;
                yield return null;
            }
            if (rt != null) { rt.gameObject.SetActive(false); Destroy(rt.gameObject); }
        }

        /// <summary>把一张贴图沿弧线从 A 飞到 B。</summary>
        protected void FlyTo(string key, Vector2 from, Vector2 to, float size, float dur, Action onDone = null)
        {
            StartCoroutine(FlyRoutine(key, from, to, size, dur, onDone));
        }

        protected IEnumerator FlyRoutine(string key, Vector2 from, Vector2 to, float size, float dur, Action onDone)
        {
            var rt = AtC(fxLayer, "飞行", from.x, from.y, size, size);
            var img = Pic(rt, "图", key, 0f, 0f, size, size);
            float t = 0f;
            while (t < dur && rt != null)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / dur);
                float e = 1f - Mathf.Pow(1f - k, 2.4f);
                Vector2 pos = Vector2.Lerp(from, to, e) + new Vector2(0f, -Mathf.Sin(k * Mathf.PI) * 90f);
                rt.anchoredPosition = new Vector2(pos.x, -pos.y);
                float s = Mathf.Lerp(1f, 0.45f, k);
                rt.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            if (rt != null) { rt.gameObject.SetActive(false); Destroy(rt.gameObject); }
            if (onDone != null) onDone();
        }

        protected void Confetti(bool big)
        {
            if (confettiLayer == null) confettiLayer = Stretch(page, "彩纸屑");
            ClearConfetti();
            confettiCo = StartCoroutine(ConfettiRoutine(big ? 90 : 44, big));
        }

        /// <summary>清掉正在飘落 / 还没落完的碎纸屑（开始新一轮庆祝或重玩时调用）。</summary>
        protected void ClearConfetti()
        {
            if (confettiCo != null) { StopCoroutine(confettiCo); confettiCo = null; }
            if (confettiLayer == null) return;
            for (int i = confettiLayer.childCount - 1; i >= 0; i--)
            {
                var c = confettiLayer.GetChild(i);
                c.gameObject.SetActive(false);
                Destroy(c.gameObject);
            }
        }

        /// <summary>完成时的碎纸屑：彩色小纸片/长条从屏幕上方飘落，边下坠边左右摇摆、翻转（scaleX 翻面模拟纸片打转）。</summary>
        protected IEnumerator ConfettiRoutine(int count, bool big)
        {
            if (confettiLayer == null) yield break;
            var rng = new System.Random(big ? 17 : 9);
            Color[] cols =
            {
                Hex("#FF5A5F"), Hex("#FFC44E"), Hex("#4FC3F7"), Hex("#7ED957"),
                Hex("#B388FF"), Hex("#F06292"), Hex("#FF8A65"), Hex("#4DD0E1"), Hex("#FFF1C9")
            };
            var rts = new RectTransform[count];
            var imgs = new Image[count];
            var bx = new float[count];
            var x = new float[count];
            var y = new float[count];
            var vx = new float[count];
            var vy = new float[count];
            var rot = new float[count];
            var rotSpd = new float[count];
            var swayAmp = new float[count];
            var swayFreq = new float[count];
            var swayPhase = new float[count];
            var flipPhase = new float[count];
            var flipSpd = new float[count];
            var alive = new bool[count];

            for (int i = 0; i < count; i++)
            {
                float w, h;
                if (rng.NextDouble() < 0.25)
                {
                    w = 7f + (float)rng.NextDouble() * 5f;   // 细长彩带
                    h = 20f + (float)rng.NextDouble() * 14f;
                }
                else
                {
                    w = 10f + (float)rng.NextDouble() * 8f;  // 小方纸片
                    h = 9f + (float)rng.NextDouble() * 9f;
                }
                float px = big
                    ? 30f + (float)rng.NextDouble() * (PageW - 60f)
                    : PageW * 0.22f + (float)rng.NextDouble() * PageW * 0.56f;
                float py = -30f - (float)rng.NextDouble() * (big ? 360f : 220f);
                var rt = AtC(confettiLayer, "碎纸屑", px, py, w, h);
                var img = ImageOf(rt, spRect, cols[rng.Next(cols.Length)]);
                img.raycastTarget = false;
                rt.localEulerAngles = new Vector3(0f, 0f, (float)rng.NextDouble() * 360f);

                rts[i] = rt; imgs[i] = img; alive[i] = true;
                bx[i] = px; x[i] = px; y[i] = py;
                vx[i] = ((float)rng.NextDouble() - 0.5f) * 90f;
                vy[i] = 70f + (float)rng.NextDouble() * (big ? 150f : 100f);
                rot[i] = (float)rng.NextDouble() * 360f;
                rotSpd[i] = ((float)rng.NextDouble() - 0.5f) * 420f;
                swayAmp[i] = 18f + (float)rng.NextDouble() * 42f;
                swayFreq[i] = 1.6f + (float)rng.NextDouble() * 2.2f;
                swayPhase[i] = (float)rng.NextDouble() * Mathf.PI * 2f;
                flipPhase[i] = (float)rng.NextDouble() * Mathf.PI * 2f;
                flipSpd[i] = 3f + (float)rng.NextDouble() * 5f;
            }

            const float maxDur = 4.2f;
            float t = 0f;
            int remaining = count;
            while (t < maxDur && remaining > 0)
            {
                float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                t += dt;
                for (int i = 0; i < count; i++)
                {
                    if (!alive[i] || rts[i] == null) continue;
                    vy[i] += 130f * dt;                 // 纸片很轻，慢慢加速下落
                    vx[i] *= 1f - 0.25f * dt;
                    bx[i] += vx[i] * dt;
                    y[i] += vy[i] * dt;
                    x[i] = bx[i] + Mathf.Sin(t * swayFreq[i] + swayPhase[i]) * swayAmp[i];
                    rot[i] += rotSpd[i] * dt;
                    rts[i].anchoredPosition = new Vector2(x[i], -y[i]);
                    rts[i].localEulerAngles = new Vector3(0f, 0f, rot[i]);
                    float flip = Mathf.Cos(flipPhase[i] + t * flipSpd[i]);
                    float sx = (flip >= 0f ? 1f : -1f) * Mathf.Max(0.18f, Mathf.Abs(flip));
                    rts[i].localScale = new Vector3(sx, 1f, 1f);

                    float alpha = t > maxDur - 0.6f ? Mathf.Clamp01((maxDur - t) / 0.6f) : 1f;
                    var c = imgs[i].color;
                    if (!Mathf.Approximately(c.a, alpha)) { c.a = alpha; imgs[i].color = c; }
                    if (y[i] > PageH + 40f || alpha <= 0f)
                    {
                        alive[i] = false;
                        remaining--;
                        rts[i].gameObject.SetActive(false);
                    }
                }
                yield return null;
            }
            for (int i = 0; i < count; i++)
                if (rts[i] != null) { rts[i].gameObject.SetActive(false); Destroy(rts[i].gameObject); }
            confettiCo = null;
        }

        // ------------------------------------------------------------ 弹窗

        protected void ShowModal(string title, string body, string closeLabel, Action onClose)
        {
            CloseModal();
            modalOpen = true;
            modalDim = Stretch(modalLayer, "遮罩");
            var dim = ImageOf(modalDim, spRect, new Color(0.02f, 0.05f, 0.09f, 0.72f));
            dim.raycastTarget = true;

            modalCard = At(modalDim, "卡片", PageW * 0.5f - 440f, 230f, 880f, 520f);
            var card = PanelBox(modalDim, "卡片底", PageW * 0.5f - 440f, 230f, 880f, 520f, Hex("#152840"));
            modalCard = card.rectTransform;
            var mark = CircleBox(modalCard, "图标底", 70f, 70f, 76f, Accent);
            Pic(mark.transform, "图标", "K3201/ui_bolt", 10f, 10f, 56f, 56f);
            Label(modalCard, "标题", title, 128f, 30f, 720f, 80f, 36, Ink, TextAnchor.MiddleLeft, true);
            Label(modalCard, "正文", body, 50f, 124f, 780f, 250f, 25, Muted, TextAnchor.UpperLeft, false, true);
            if (!string.IsNullOrEmpty(closeLabel))
                TextButton(modalCard, "关闭按钮", null, closeLabel, 290f, 420f, 300f, 64f, Accent, () =>
                {
                    CloseModal();
                    if (onClose != null) onClose();
                });
            modalCard.localScale = Vector3.one * 0.8f;
            Pop(modalCard, 0.3f);
        }

        protected void CloseModal()
        {
            modalOpen = false;
            if (modalDim != null) { modalDim.gameObject.SetActive(false); modalDim.SetParent(null, false); Destroy(modalDim.gameObject); }
            modalDim = null;
            modalCard = null;
        }

        // ------------------------------------------------------------ 程序生成音效

        protected void InitSfx()
        {
            var go = new GameObject(GetType().Name + "Sfx");
            go.transform.SetParent(transform, false);
            if (FindAnyObjectByType<AudioListener>() == null) go.AddComponent<AudioListener>();
            sfxSource = go.AddComponent<AudioSource>();
            goodSource = go.AddComponent<AudioSource>();
            motorSource = go.AddComponent<AudioSource>();
            foreach (var s in new[] { sfxSource, goodSource, motorSource })
            {
                s.playOnAwake = false;
                s.spatialBlend = 0f;
                s.volume = 0.85f;
            }
            clips[SfxKind.Click] = MakeTone(new[] { 880f }, 0.05f, 0.3f, false);
            clips[SfxKind.Pop] = MakeTone(new[] { 520f, 920f }, 0.045f, 0.34f, false);
            clips[SfxKind.Good] = MakeTone(new[] { 1175f, 1568f }, 0.07f, 0.34f, false);
            clips[SfxKind.Bad] = MakeTone(new[] { 196f, 147f }, 0.13f, 0.3f, true);
            clips[SfxKind.Tick] = MakeTone(new[] { 2300f, 2900f }, 0.024f, 0.22f, false);
            clips[SfxKind.Clack] = MakeTone(new[] { 150f, 92f }, 0.045f, 0.5f, true);
            clips[SfxKind.Trip] = MakeTone(new[] { 430f, 120f }, 0.07f, 0.45f, true);
            clips[SfxKind.Beep] = MakeTone(new[] { 2700f }, 0.17f, 0.36f, false);
            clips[SfxKind.Zap] = MakeSweep(1500f, 320f, 0.14f, 0.3f);
            clips[SfxKind.Whoosh] = MakeNoise(0.4f, 0.24f);
            clips[SfxKind.Win] = MakeTone(new[] { 523f, 659f, 784f, 1047f }, 0.1f, 0.36f, false);
            humClip = MakeHum();
        }

        protected AudioClip MakeTone(float[] freqs, float durPer, float vol, bool square)
        {
            const int sr = 44100;
            int per = Mathf.RoundToInt(sr * durPer);
            int total = per * freqs.Length;
            var data = new float[total];
            for (int i = 0; i < total; i++)
            {
                int fi = i / per;
                int local = i % per;
                float t = local / (float)per;
                float env = Mathf.Pow(1f - t, 1.5f);
                float ph = 2f * Mathf.PI * freqs[fi] * local / sr;
                float s = Mathf.Sin(ph);
                if (square) s = Mathf.Sign(s) * 0.6f;
                data[i] = s * env * vol;
            }
            var clip = AudioClip.Create("k31_tone", total, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        protected AudioClip MakeSweep(float f0, float f1, float dur, float vol)
        {
            const int sr = 44100;
            int total = Mathf.RoundToInt(sr * dur);
            var data = new float[total];
            float ph = 0f;
            for (int i = 0; i < total; i++)
            {
                float t = i / (float)total;
                ph += 2f * Mathf.PI * Mathf.Lerp(f0, f1, t) / sr;
                data[i] = Mathf.Sin(ph) * Mathf.Pow(1f - t, 1.2f) * vol;
            }
            var clip = AudioClip.Create("k31_sweep", total, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        protected AudioClip MakeNoise(float dur, float vol)
        {
            const int sr = 22050;
            int total = Mathf.RoundToInt(sr * dur);
            var data = new float[total];
            var rng = new System.Random(11);
            float last = 0f;
            for (int i = 0; i < total; i++)
            {
                float t = i / (float)total;
                float env = Mathf.Sin(t * Mathf.PI);
                last = Mathf.Lerp(last, (float)(rng.NextDouble() * 2.0 - 1.0), 0.18f);
                data[i] = last * env * vol;
            }
            var clip = AudioClip.Create("k31_noise", total, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        protected AudioClip MakeHum()
        {
            const int sr = 22050;
            int total = sr * 2;
            var data = new float[total];
            for (int i = 0; i < total; i++)
            {
                float ph = 2f * Mathf.PI * i / sr;
                data[i] = (Mathf.Sin(ph * 110f) * 0.5f + Mathf.Sin(ph * 220f) * 0.3f + Mathf.Sin(ph * 330f) * 0.12f) * 0.3f;
            }
            var clip = AudioClip.Create("k31_hum", total, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        protected void Sfx(SfxKind kind, float vol = 1f, float pitch = 1f)
        {
            AudioClip clip;
            if (!clips.TryGetValue(kind, out clip) || clip == null) return;
            if (kind == SfxKind.Good)
            {
                goodSource.pitch = pitch;
                goodSource.PlayOneShot(clip, vol);
                return;
            }
            if (sfxSource != null)
            {
                sfxSource.pitch = pitch;
                sfxSource.PlayOneShot(clip, vol);
                sfxSource.pitch = 1f;
            }
        }

        protected void SetMotorRunning(bool on)
        {
            if (motorSource == null || humClip == null) return;
            if (on && !motorSource.isPlaying)
            {
                motorSource.clip = humClip;
                motorSource.loop = true;
                motorSource.volume = 0.5f;
                motorSource.Play();
            }
            else if (!on && motorSource.isPlaying) motorSource.Stop();
        }
    }
}
