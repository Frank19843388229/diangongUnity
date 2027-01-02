using System;
using System.Collections;
using System.Collections.Generic;
using ClimbPole;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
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

    /// <summary>
    /// K31/K33 系列关卡共用的 UI 工具基类：
    /// 配色、资源与精灵生成、页面布局、顶栏/引导/提示条、弹窗、程序化音效与测试钩子。
    /// </summary>
    public abstract partial class K31UiBase : MonoBehaviour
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
        protected Coroutine confettiCo;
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

        protected void BuildGuide()
        {
            guideRingRt = AtC(fxLayer, "引导圈", 0f, 0f, 120f, 120f);
            ImageOf(guideRingRt, spRing, new Color(1f, 0.84f, 0.3f, 0.95f));
            guideHandRt = AtC(fxLayer, "引导手势", 0f, 0f, 80f, 80f);
            ImageOf(guideHandRt, Load("K3201/ui_point"), Color.white);
            guideRingRt.gameObject.SetActive(false);
            guideHandRt.gameObject.SetActive(false);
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

        protected Font LoadUiFont()
        {
            Font f = Resources.Load<Font>("Scene4ChineseFont");
            if (f == null) f = Resources.Load<Font>("ClimbPoleFont");
            if (f == null) f = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "Noto Sans CJK SC", "Arial" }, 36);
            return f;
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

        protected void SetupCameraAndEventSystem()
        {
            var cam = Camera.main;
            if (cam == null) cam = FindAnyObjectByType<Camera>();
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera", typeof(Camera));
                camGo.tag = "MainCamera";
                cam = camGo.GetComponent<Camera>();
                cam.orthographic = true;
                cam.orthographicSize = 5f;
                camGo.transform.position = new Vector3(0f, 0f, -10f);
            }
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = BgBot;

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

#if UNITY_EDITOR
        protected static readonly List<RaycastResult> testHits = new List<RaycastResult>();

        protected static PointerEventData TestPointer(float x, float y)
        {
            var es = EventSystem.current;
            return new PointerEventData(es) { position = new Vector2(x, Screen.height - y), button = PointerEventData.InputButton.Left };
        }

        protected static GameObject TestRaycast(PointerEventData e)
        {
            testHits.Clear();
            EventSystem.current.RaycastAll(e, testHits);
            return testHits.Count > 0 ? testHits[0].gameObject : null;
        }

        /// <summary>测试钩子：点击页面坐标 (x, y)，返回命中的物体名。</summary>
        public string TestClick(float x, float y)
        {
            if (modalOpen) return "modal open";
            var e = TestPointer(x, y);
            var go = TestRaycast(e);
            if (go == null) return "no hit";
            ExecuteEvents.ExecuteHierarchy(go, e, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.ExecuteHierarchy(go, e, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.ExecuteHierarchy(go, e, ExecuteEvents.pointerClickHandler);
            return "click " + go.name;
        }

        /// <summary>测试钩子：从页面坐标 (x1, y1) 拖到 (x2, y2)。</summary>
        public string TestDrag(float x1, float y1, float x2, float y2, int steps)
        {
            var e = TestPointer(x1, y1);
            var go = TestRaycast(e);
            if (go == null) return "no hit";
            ExecuteEvents.ExecuteHierarchy(go, e, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.ExecuteHierarchy(go, e, ExecuteEvents.beginDragHandler);
            for (int i = 1; i <= steps; i++)
            {
                e.position = new Vector2(Mathf.Lerp(x1, x2, i / (float)steps), Screen.height - Mathf.Lerp(y1, y2, i / (float)steps));
                ExecuteEvents.Execute(go, e, ExecuteEvents.dragHandler);
            }
            e.position = new Vector2(x2, Screen.height - y2);
            ExecuteEvents.Execute(go, e, ExecuteEvents.endDragHandler);
            ExecuteEvents.ExecuteHierarchy(go, e, ExecuteEvents.pointerUpHandler);
            return "drag " + go.name;
        }
#endif
    }
}
