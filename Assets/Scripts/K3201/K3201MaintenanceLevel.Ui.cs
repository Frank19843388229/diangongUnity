using System;
using System.Collections;
using System.Collections.Generic;
using ClimbPole;
using UnityEngine;
using UnityEngine.UI;

namespace K3201Maintenance
{
    public partial class K3201MaintenanceLevel
    {
        // ------------------------------------------------------------ 配色
        static readonly Color UiBgTop = new Color(0.078f, 0.125f, 0.188f, 1f);
        static readonly Color UiBgBot = new Color(0.031f, 0.055f, 0.086f, 1f);
        static readonly Color UiPanel = new Color(0.071f, 0.118f, 0.173f, 0.96f);
        static readonly Color UiPanelSoft = new Color(1f, 1f, 1f, 0.045f);
        static readonly Color UiPanelHi = new Color(0.13f, 0.22f, 0.33f, 0.95f);
        static readonly Color UiInk = new Color(0.918f, 0.949f, 0.980f, 1f);
        static readonly Color UiMuted = new Color(0.62f, 0.72f, 0.82f, 1f);
        static readonly Color UiDim = new Color(0.40f, 0.50f, 0.60f, 1f);
        static readonly Color UiAccent = new Color(0.184f, 0.502f, 0.929f, 1f);
        static readonly Color UiAccentLight = new Color(0.435f, 0.694f, 1f, 1f);
        static readonly Color UiGood = new Color(0.184f, 0.749f, 0.443f, 1f);
        static readonly Color UiWarn = new Color(0.949f, 0.788f, 0.298f, 1f);
        static readonly Color UiBad = new Color(0.886f, 0.341f, 0.298f, 1f);
        static readonly Color UiYellow = new Color(0.93f, 0.78f, 0.18f, 1f);
        static readonly Color UiGreen = new Color(0.20f, 0.72f, 0.38f, 1f);
        static readonly Color UiRed = new Color(0.90f, 0.28f, 0.22f, 1f);
        static readonly Color UiCopper = new Color(0.86f, 0.55f, 0.28f, 1f);
        static readonly Color UiPlate = new Color(0.56f, 0.62f, 0.69f, 0.95f);

        const float PageW = 1920f, PageH = 1080f;

        static readonly string[] PhaseIcons =
        {
            "tool_wrench", "ui_magnifier", "ui_breaker", "tool_wrench", "ui_bolt", "ui_box"
        };

        // ------------------------------------------------------------ UI 引用与缓存
        bool uiReady;
        bool pageDirty;
        Canvas canvas;
        RectTransform root, pageRoot, fxLayer;
        Sprite cardSprite, pillSprite, btnSprite, btnPillSprite, circleSprite, ringSprite, whiteSprite, bgSprite, glowSprite;
        Sprite[] digitSprites;
        Font uiFont;
        readonly Dictionary<string, Sprite> spriteCache = new Dictionary<string, Sprite>();

        // 音效（程序生成）
        AudioSource sfxSource;
        AudioClip clipClick, clipGood, clipBad, clipLevel;

        // 关卡切换与庆祝
        LevelPhase lastSeenPhase;
        bool hasLastPhase;
        bool prepAdvancing;
        int dragDepth; // 拖拽中延迟页面重建，避免拖拽手柄被销毁
        bool uiDustFound;   // 测温扫描发现积灰后才显示积灰靶标
        bool mimicFlashing; // 模拟屏顺序演示播放中
        string mimicHintShownFor = "";
        RectTransform[] thermalCabTabs = new RectTransform[3];

        // 手势引导（常驻，位于 fxLayer）
        bool guideOn;
        float guideX, guideY, guideR, guideW, guideH;
        int guideMode; // 0 圈+手势 1 圈+箭头 2 仅圈
        RectTransform guideRingRt, guideHandRt, guideArrowRt;
        Image guideRingImg, guideHandImg, guideArrowImg;

        // 反馈提示条（图标 + 中文提示）
        RectTransform badgeRect;
        CanvasGroup badgeGroup;
        Image badgeIcon;
        Text badgeText;
        Coroutine badgeRoutine;
        int badgeSeq;

        Coroutine shakeRoutine;

        // ------------------------------------------------------------ 根节点搭建

        void BuildUiRoot()
        {
            // 写实金属质感九宫格贴图（面板 / 立体按钮）
            cardSprite = LoadSliceSprite("ui_panel", 24);
            pillSprite = cardSprite;
            btnSprite = LoadSliceSprite("ui_btn", 24);
            btnPillSprite = LoadSliceSprite("ui_btn_pill", 52);
            circleSprite = SpriteFactory.Circle(64, Color.white);
            ringSprite = SpriteFactory.Ring(64, 7, Color.white);
            whiteSprite = SpriteFactory.Rect(8, 8, Color.white);
            bgSprite = SpriteFactory.VerticalGradient(8, 256, UiBgTop, UiBgBot);
            glowSprite = MakeGlowSprite(128);
            uiFont = LoadUiFont();
            EnsureDigits();
            InitSfx();

            var go = new GameObject("K3201UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(transform, false);
            canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(PageW, PageH);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            root = (RectTransform)go.transform;

            pageRoot = AtStretch(root, "页面");
            fxLayer = AtStretch(root, "特效");

            BuildGuide();
            BuildBadge();

            uiReady = true;
            RefreshAll();
        }

        Font LoadUiFont()
        {
            Font f = Resources.Load<Font>("ClimbPoleFont");
            if (f == null) f = Resources.Load<Font>("ClimbPole/Font");
            if (f == null) f = Resources.Load<Font>("Scene4ChineseFont");
            if (f == null) f = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "Noto Sans CJK SC", "Arial" }, 36);
            return f;
        }

        Text Label(Transform p, string name, string text, float x, float y, float w, float h, int size, Color col,
            TextAnchor anchor = TextAnchor.MiddleLeft, bool bold = false)
        {
            var rt = At(p, name, x, y, w, h);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = uiFont;
            t.fontSize = size;
            t.color = col;
            t.alignment = anchor;
            t.text = text;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            return t;
        }

        // 图标在左 + 文字按钮
        Image TextButton(Transform p, string name, string iconKey, string text, float x, float y, float w, float h,
            Color bg, Color iconCol, Color textCol, Action onClick)
        {
            var img = PanelButton(p, name, x, y, w, h, bg, onClick, true);
            var ic = SpriteImg(img.transform, "图标", iconKey, 24f, h * 0.5f - 22f, 44f, 44f);
            ic.color = iconCol;
            Label(img.transform, "文字", text, 82f, 0f, w - 96f, h, 28, textCol, TextAnchor.MiddleLeft, true);
            return img;
        }

        // 页签：图标 + 文字 + 完成勾
        Image TabButton(Transform p, string name, string iconKey, string text, float x, float y, bool active, bool done, Action onClick)
        {
            Color bg = active ? UiAccent : new Color(0.14f, 0.20f, 0.28f, 1f);
            var img = PanelButton(p, name, x, y, 122f, 46f, bg, onClick, true);
            var icImg = SpriteImg(img.transform, "图标", iconKey, 10f, 8f, 30f, 30f);
            icImg.color = active ? Color.white : UiMuted;
            Label(img.transform, "文字", text, 44f, 0f, 78f, 46f, 22, active ? Color.white : UiInk, TextAnchor.MiddleLeft, active);
            if (done)
            {
                var cb = CircleBox(img.transform, "完成", 112f, 4f, 18f, UiGood);
                var ck = SpriteImg(cb.transform, "勾", "ui_check", 4f, 4f, 10f, 10f);
                ck.color = Color.white;
            }
            return img;
        }

        // ------------------------------------------------------------ 程序生成音效

        void InitSfx()
        {
            var go = new GameObject("K3201Sfx");
            go.transform.SetParent(transform, false);
            if (FindAnyObjectByType<AudioListener>() == null) go.AddComponent<AudioListener>();
            sfxSource = go.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
            sfxSource.spatialBlend = 0f;
            sfxSource.volume = 0.85f;
            clipClick = MakeTone("k3201_click", new[] { 880f }, 0.055f, 0.32f, false);
            clipGood = MakeTone("k3201_good", new[] { 1175f, 1568f }, 0.075f, 0.36f, false);
            clipBad = MakeTone("k3201_bad", new[] { 196f, 147f }, 0.13f, 0.34f, true);
            clipLevel = MakeTone("k3201_level", new[] { 523f, 659f, 784f, 1047f }, 0.095f, 0.38f, false);
        }

        AudioClip MakeTone(string name, float[] freqs, float durPer, float vol, bool square)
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
            var clip = AudioClip.Create(name, total, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        void Sfx(AudioClip clip, float vol = 1f)
        {
            if (sfxSource != null && clip != null) sfxSource.PlayOneShot(clip, vol);
        }

        // ------------------------------------------------------------ 庆祝粒子

        void Celebrate(bool big)
        {
            Sfx(clipLevel, 0.9f);
            StartCoroutine(CelebrateRoutine(big ? 26 : 16, big));
        }

        IEnumerator CelebrateRoutine(int count, bool big)
        {
            var rng = new System.Random(big ? 7 : 3);
            var rts = new RectTransform[count];
            var imgs = new Image[count];
            var vel = new Vector2[count];
            var spin = new float[count];
            string[] keys = { "ui_star", "ui_check", "ui_spark", "ui_star" };
            Color[] cols = { UiWarn, UiGood, UiAccentLight, new Color(1f, 0.85f, 0.4f, 1f) };
            for (int i = 0; i < count; i++)
            {
                var rt = At(fxLayer, "庆祝", 0f, 0f, 44f, 44f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                int k = rng.Next(keys.Length);
                var img = rt.gameObject.AddComponent<Image>();
                img.sprite = LoadSprite(keys[k]);
                img.color = cols[k];
                img.raycastTarget = false;
                rt.anchoredPosition = new Vector2(960f, -480f);
                rts[i] = rt;
                imgs[i] = img;
                float ang = (float)(rng.NextDouble() * Math.PI * 2.0);
                float spd = 260f + (float)rng.NextDouble() * (big ? 520f : 360f);
                vel[i] = new Vector2(Mathf.Cos(ang) * spd, Mathf.Sin(ang) * spd - 180f);
                spin[i] = ((float)rng.NextDouble() - 0.5f) * 540f;
            }
            float t = 0f;
            const float dur = 1.3f;
            while (t < dur)
            {
                float dt = Time.unscaledDeltaTime;
                t += dt;
                for (int i = 0; i < count; i++)
                {
                    if (rts[i] == null) continue;
                    vel[i] += new Vector2(0f, 520f * dt);
                    Vector2 pos = new Vector2(rts[i].anchoredPosition.x, -rts[i].anchoredPosition.y);
                    pos += vel[i] * dt;
                    rts[i].anchoredPosition = new Vector2(pos.x, -pos.y);
                    rts[i].localEulerAngles = new Vector3(0f, 0f, rts[i].localEulerAngles.z + spin[i] * dt);
                    float k = t / dur;
                    float sc = k < 0.15f ? Mathf.Lerp(0.3f, 1.2f, k / 0.15f) : 1f;
                    rts[i].localScale = new Vector3(sc, sc, 1f);
                    var c = imgs[i].color;
                    c.a = k > 0.65f ? Mathf.Clamp01(1f - (k - 0.65f) / 0.35f) : 1f;
                    imgs[i].color = c;
                }
                yield return null;
            }
            for (int i = 0; i < count; i++)
            {
                if (rts[i] != null)
                {
                    rts[i].gameObject.SetActive(false);
                    Destroy(rts[i].gameObject);
                }
            }
        }

        void BuildGuide()
        {
            guideRingRt = At(fxLayer, "引导圈", 0f, 0f, 80f, 80f);
            guideRingRt.pivot = new Vector2(0.5f, 0.5f);
            guideRingImg = guideRingRt.gameObject.AddComponent<Image>();
            guideRingImg.sprite = ringSprite;
            guideRingImg.type = Image.Type.Simple;
            guideRingImg.color = new Color(1f, 0.82f, 0.3f, 0.9f);
            guideRingImg.raycastTarget = false;

            guideArrowRt = At(fxLayer, "引导箭头", 0f, 0f, 46f, 46f);
            guideArrowRt.pivot = new Vector2(0.5f, 0.5f);
            guideArrowImg = guideArrowRt.gameObject.AddComponent<Image>();
            guideArrowImg.sprite = LoadSprite("ui_arrow");
            guideArrowImg.color = new Color(1f, 0.86f, 0.36f, 1f);
            guideArrowImg.raycastTarget = false;

            guideHandRt = At(fxLayer, "引导手势", 0f, 0f, 92f, 92f);
            guideHandRt.pivot = new Vector2(0.5f, 0.5f);
            guideHandImg = guideHandRt.gameObject.AddComponent<Image>();
            guideHandImg.sprite = LoadSprite("ui_point");
            guideHandImg.color = Color.white;
            guideHandImg.raycastTarget = false;

            guideOn = false;
            guideRingRt.gameObject.SetActive(false);
            guideArrowRt.gameObject.SetActive(false);
            guideHandRt.gameObject.SetActive(false);
        }

        void BuildBadge()
        {
            badgeRect = At(root, "反馈提示", 0f, 0f, 500f, 92f);
            badgeRect.pivot = new Vector2(0.5f, 0f);
            badgeRect.anchorMin = badgeRect.anchorMax = new Vector2(0.5f, 0f);
            badgeRect.anchoredPosition = new Vector2(0f, 14f);
            badgeRect.sizeDelta = new Vector2(500f, 92f);
            var bg = badgeRect.gameObject.AddComponent<Image>();
            bg.sprite = pillSprite;
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.045f, 0.075f, 0.115f, 0.95f);
            bg.raycastTarget = false;
            badgeGroup = badgeRect.gameObject.AddComponent<CanvasGroup>();
            badgeGroup.alpha = 0f;
            badgeGroup.blocksRaycasts = false;
            badgeGroup.interactable = false;

            badgeIcon = At(badgeRect, "图标", 22f, 14f, 64f, 64f).gameObject.AddComponent<Image>();
            badgeIcon.preserveAspect = true;
            badgeIcon.raycastTarget = false;
            badgeText = Label(badgeRect, "文字", "", 100f, 0f, 380f, 92f, 26, UiInk, TextAnchor.MiddleLeft);
            badgeRect.gameObject.SetActive(false);
        }

        Sprite MakeGlowSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var cols = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f;
                float dy = (y + 0.5f) / size * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - d);
                a = a * a;
                cols[y * size + x] = new Color(1f, 1f, 1f, a);
            }
            tex.SetPixels(cols);
            tex.Apply();
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.hideFlags = HideFlags.HideAndDontSave;
            var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            sp.hideFlags = HideFlags.HideAndDontSave;
            return sp;
        }

        // ------------------------------------------------------------ 七段数码（仪表读数）

        void EnsureDigits()
        {
            if (digitSprites != null) return;
            digitSprites = new Sprite[11];
            int[] masks = { 0x3F, 0x06, 0x5B, 0x4F, 0x66, 0x6D, 0x7D, 0x07, 0x7F, 0x6F };
            const int W = 44, H = 76, T = 7;
            int mid = H / 2;
            for (int n = 0; n < 10; n++)
            {
                int m = masks[n];
                var cols = new Color[W * H];
                for (int y = 0; y < H; y++)
                {
                    int py = H - 1 - y;
                    for (int x = 0; x < W; x++)
                    {
                        bool on = false;
                        if ((m & 1) != 0 && x >= T + 1 && x <= W - T - 1 && py >= 0 && py <= T) on = true;
                        if ((m & 2) != 0 && x >= W - T && x <= W - 1 && py >= T + 1 && py <= mid - T / 2 - 1) on = true;
                        if ((m & 4) != 0 && x >= W - T && x <= W - 1 && py >= mid + T / 2 + 1 && py <= H - T - 1) on = true;
                        if ((m & 8) != 0 && x >= T + 1 && x <= W - T - 1 && py >= H - T && py <= H - 1) on = true;
                        if ((m & 16) != 0 && x >= 0 && x <= T - 1 && py >= mid + T / 2 + 1 && py <= H - T - 1) on = true;
                        if ((m & 32) != 0 && x >= 0 && x <= T - 1 && py >= T + 1 && py <= mid - T / 2 - 1) on = true;
                        if ((m & 64) != 0 && x >= T + 1 && x <= W - T - 1 && py >= mid - T / 2 && py <= mid + T / 2) on = true;
                        cols[y * W + x] = on ? new Color(1f, 1f, 1f, 1f) : new Color(1f, 1f, 1f, 0f);
                    }
                }
                digitSprites[n] = MakeSprite(cols, W, H);
            }
            const int DW = 16;
            var dcols = new Color[DW * H];
            for (int y = 0; y < H; y++)
            for (int x = 0; x < DW; x++)
            {
                int py = H - 1 - y;
                bool on = py >= H - 16 && py <= H - 4 && x >= 2 && x <= DW - 3;
                dcols[y * DW + x] = on ? new Color(1f, 1f, 1f, 1f) : new Color(1f, 1f, 1f, 0f);
            }
            digitSprites[10] = MakeSprite(dcols, DW, H);
        }

        Sprite MakeSprite(Color[] cols, int w, int h)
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

        RectTransform Digits(Transform p, string value, float x, float y, float dh, Color col)
        {
            float dw = dh * 44f / 76f;
            float dotW = dh * 16f / 76f;
            float gap = dh * 0.12f;
            float total = 0f;
            for (int i = 0; i < value.Length; i++) total += (value[i] == '.' ? dotW : dw) + (i < value.Length - 1 ? gap : 0f);
            var box = At(p, "数字", x, y, total, dh);
            float cx = 0f;
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                bool dot = c == '.';
                float w = dot ? dotW : dw;
                var rt = At(box, "d" + i, cx, 0f, w, dh);
                var img = rt.gameObject.AddComponent<Image>();
                img.sprite = digitSprites[dot ? 10 : Mathf.Clamp(c - '0', 0, 9)];
                img.color = col;
                img.preserveAspect = false;
                img.raycastTarget = false;
                cx += w + gap;
            }
            return box;
        }

        Sprite LoadSliceSprite(string key, float border)
        {
            var raw = LoadSprite(key);
            if (raw == null) return SpriteFactory.RoundedSlice((int)Mathf.Min(border, 22f), Color.white);
            return Sprite.Create(raw.texture, raw.rect, new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(border, border, border, border));
        }

        Sprite LoadSprite(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            Sprite sp;
            if (spriteCache.TryGetValue(key, out sp)) return sp;
            sp = Resources.Load<Sprite>(ResDir + "/" + key);
            if (sp == null)
            {
                var tex = Resources.Load<Texture2D>(ResDir + "/" + key);
                if (tex != null)
                    sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            }
            if (sp != null) spriteCache[key] = sp;
            return sp;
        }

        // ------------------------------------------------------------ 布局基础件（左上角坐标系）

        RectTransform At(Transform p, string name, float x, float y, float w, float h)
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

        RectTransform AtStretch(Transform p, string name)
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

        void ClearChildren(RectTransform parent)
        {
            if (parent == null) return;
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                var c = parent.GetChild(i).gameObject;
                c.SetActive(false);
                Destroy(c);
            }
        }

        Image PanelBox(Transform p, string name, float x, float y, float w, float h, Color fill, bool pill = false)
        {
            var rt = At(p, name, x, y, w, h);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = pill ? pillSprite : cardSprite;
            img.type = Image.Type.Sliced;
            img.color = fill;
            img.raycastTarget = false;
            return img;
        }

        Image PanelButton(Transform p, string name, float x, float y, float w, float h, Color fill, Action onClick, bool pill = false)
        {
            var rt = At(p, name, x, y, w, h);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = pill ? btnPillSprite : btnSprite;
            img.type = Image.Type.Sliced;
            img.color = fill;
            img.raycastTarget = true;
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var cb = b.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(0.9f, 0.94f, 1f, 1f);
            cb.pressedColor = new Color(0.78f, 0.84f, 0.92f, 1f);
            cb.selectedColor = Color.white;
            cb.disabledColor = new Color(0.62f, 0.62f, 0.62f, 0.7f);
            cb.fadeDuration = 0.06f;
            b.colors = cb;
            if (onClick != null)
                b.onClick.AddListener(() =>
                {
                    Sfx(clipClick, 0.5f);
                    onClick();
                });
            return img;
        }

        Image IconButton(Transform p, string name, string iconKey, float x, float y, float w, float h,
            Color bg, Color iconCol, Action onClick, bool pill = true, float inset = 0.22f)
        {
            var img = PanelButton(p, name, x, y, w, h, bg, onClick, pill);
            float ix = w * inset, iy = h * inset;
            var ic = SpriteImg(img.transform, "图标", iconKey, ix, iy, w - ix * 2f, h - iy * 2f);
            ic.color = iconCol;
            return img;
        }

        Image SpriteImg(Transform p, string name, string resKey, float x, float y, float w, float h)
        {
            var rt = At(p, name, x, y, w, h);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = LoadSprite(resKey);
            img.color = Color.white;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        Image SpriteImg(Transform p, string name, Sprite sp, float x, float y, float w, float h)
        {
            var rt = At(p, name, x, y, w, h);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sp;
            img.color = Color.white;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        Image SpriteButton(Transform p, string name, string resKey, float x, float y, float w, float h, Action onClick)
        {
            var img = SpriteImg(p, name, resKey, x, y, w, h);
            img.raycastTarget = true;
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var cb = b.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.16f, 1.16f, 1.12f, 1f);
            cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            cb.selectedColor = Color.white;
            cb.fadeDuration = 0.05f;
            b.colors = cb;
            if (onClick != null)
                b.onClick.AddListener(() =>
                {
                    Sfx(clipClick, 0.5f);
                    onClick();
                });
            return img;
        }

        void MakeDraggable(Image target, string ghostIcon, float ghostW, float ghostH, Action<Vector2> onDrop, Action<Vector2> onDrag = null, Action onBegin = null)
        {
            if (target == null) return;
            target.raycastTarget = true;
            var d = target.gameObject.AddComponent<K3201DragHandle>();
            d.fxLayer = fxLayer;
            d.sprite = LoadSprite(ghostIcon);
            d.ghostW = ghostW;
            d.ghostH = ghostH;
            d.onBegin = () =>
            {
                dragDepth++;
                Sfx(clipClick, 0.5f);
                if (onBegin != null) onBegin();
            };
            d.onDrag = onDrag;
            d.onDrop = p =>
            {
                dragDepth = Mathf.Max(0, dragDepth - 1);
                if (onDrop != null) onDrop(p);
            };
        }

        Image CircleBox(Transform p, string name, float cx, float cy, float d, Color fill)
        {
            var rt = At(p, name, 0f, 0f, d, d);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(cx, -cy);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = circleSprite;
            img.type = Image.Type.Simple;
            img.color = fill;
            img.raycastTarget = false;
            return img;
        }

        Image Line(Transform p, string name, float x1, float y1, float x2, float y2, float thick, Color c)
        {
            float dx = x2 - x1, dy = y2 - y1;
            float len = Mathf.Max(1f, Mathf.Sqrt(dx * dx + dy * dy));
            var rt = At(p, name, 0f, 0f, len, thick);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2((x1 + x2) * 0.5f, -(y1 + y2) * 0.5f);
            rt.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(dy, dx) * Mathf.Rad2Deg);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = whiteSprite;
            img.color = c;
            img.raycastTarget = false;
            return img;
        }

        Image CheckBadge(Transform p, float x, float y, float d, bool good)
        {
            var bg = CircleBox(p, "状态徽标", x, y, d, good ? UiGood : UiBad);
            var ic = SpriteImg(bg.transform, "符号", good ? "ui_check" : "ui_cross", d * 0.22f, d * 0.22f, d * 0.56f, d * 0.56f);
            ic.color = Color.white;
            return bg;
        }

        void RingAround(Transform parentForRing, RectTransform target, float pad, Color col)
        {
            if (target == null || parentForRing == null) return;
            float cx = target.anchoredPosition.x + target.sizeDelta.x * 0.5f;
            float cy = -target.anchoredPosition.y + target.sizeDelta.y * 0.5f;
            float w = target.sizeDelta.x + pad * 2f, h = target.sizeDelta.y + pad * 2f;
            var rt = At(parentForRing, "光圈", 0f, 0f, w, h);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(cx, -cy);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = ringSprite;
            img.type = Image.Type.Simple;
            img.color = col;
            img.raycastTarget = false;
            rt.SetAsFirstSibling();
        }

        struct FitBox { public float x, y, w, h; }

        FitBox FitRect(Sprite sp, float bx, float by, float bw, float bh)
        {
            float asp = (sp != null && sp.rect.height > 0f) ? sp.rect.width / sp.rect.height : 1f;
            float w = bw, h = bw / asp;
            if (h > bh) { h = bh; w = bh * asp; }
            return new FitBox { x = bx + (bw - w) * 0.5f, y = by + (bh - h) * 0.5f, w = w, h = h };
        }

        Vector2 CenterOf(RectTransform rt)
        {
            float x = 0f, y = 0f;
            var t = rt;
            while (t != null && t != pageRoot && t != root && t != fxLayer)
            {
                x += t.anchoredPosition.x;
                y += -t.anchoredPosition.y;
                t = t.parent as RectTransform;
            }
            // 按自身 pivot 换算到中心（pivot 在左上角时等价于 +半宽/半高；pivot 居中时 anchoredPosition 即中心）
            x += (0.5f - rt.pivot.x) * rt.rect.width;
            y += (rt.pivot.y - 0.5f) * rt.rect.height;
            return new Vector2(x, y);
        }

        static bool InRect(Vector2 p, float x, float y, float w, float h)
        {
            return p.x >= x && p.x <= x + w && p.y >= y && p.y <= y + h;
        }

        // ------------------------------------------------------------ 引导与动效

        void Guide(Transform target, float pad = 14f, int mode = 0)
        {
            var rt = target as RectTransform;
            if (rt == null) { guideOn = false; return; }
            Vector2 c = CenterOf(rt);
            guideOn = true;
            guideX = c.x; guideY = c.y;
            guideW = rt.rect.width + pad * 2f;
            guideH = rt.rect.height + pad * 2f;
            guideR = Mathf.Max(guideW, guideH) * 0.5f;
            guideMode = mode;
        }

        void GuideAt(float x, float y, float r, int mode = 0)
        {
            guideOn = true;
            guideX = x; guideY = y;
            guideW = r * 2f; guideH = r * 2f;
            guideR = r; guideMode = mode;
        }

        void FxGood(RectTransform rt)
        {
            if (rt == null) return;
            Vector2 c = CenterOf(rt);
            Burst(c.x, c.y - 6f, 0);
        }

        void FxBad(RectTransform rt)
        {
            if (rt == null) return;
            Vector2 c = CenterOf(rt);
            Burst(c.x, c.y - 6f, 1);
            Shake(rt);
        }

        void Burst(float x, float y, int kind)
        {
            string key = kind == 0 ? "ui_check" : kind == 1 ? "ui_cross" : kind == 2 ? "ui_warn" : "ui_info";
            Color col = kind == 0 ? UiGood : kind == 1 ? UiBad : kind == 2 ? UiWarn : UiAccentLight;
            Sfx(kind == 0 ? clipGood : kind == 1 ? clipBad : clipClick, kind == 0 ? 0.9f : kind == 1 ? 0.85f : 0.45f);
            StartCoroutine(BurstRoutine(key, col, x, y));
        }

        IEnumerator BurstRoutine(string key, Color col, float x, float y)
        {
            var rt = At(fxLayer, "反馈", 0f, 0f, 84f, 84f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x, -y);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = LoadSprite(key);
            img.color = col;
            img.raycastTarget = false;
            float t = 0f;
            const float dur = 0.72f;
            while (t < dur && rt != null)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / dur);
                float s = k < 0.25f ? Mathf.Lerp(0.4f, 1.3f, k / 0.25f) : Mathf.Lerp(1.3f, 1.08f, Mathf.Clamp01((k - 0.25f) / 0.2f));
                rt.localScale = new Vector3(s, s, 1f);
                var c = col;
                c.a = k < 0.55f ? 1f : Mathf.Clamp01(1f - (k - 0.55f) / 0.45f);
                img.color = c;
                rt.anchoredPosition = new Vector2(x, -(y - 30f * Mathf.Clamp01(k * 1.3f)));
                yield return null;
            }
            if (rt != null) { rt.gameObject.SetActive(false); Destroy(rt.gameObject); }
        }

        void Shake(RectTransform rt)
        {
            if (rt == null) return;
            if (shakeRoutine != null) StopCoroutine(shakeRoutine);
            shakeRoutine = StartCoroutine(ShakeRoutine(rt));
        }

        IEnumerator ShakeRoutine(RectTransform rt)
        {
            Vector2 basePos = rt.anchoredPosition;
            float t = 0f;
            while (t < 0.42f && rt != null)
            {
                t += Time.unscaledDeltaTime;
                float amp = 13f * (1f - Mathf.Clamp01(t / 0.42f));
                rt.anchoredPosition = basePos + new Vector2(Mathf.Sin(t * 58f) * amp, 0f);
                yield return null;
            }
            if (rt != null) rt.anchoredPosition = basePos;
        }

        void FlyIcon(string resKey, Vector2 from, Vector2 to, float size, float dur, float endScale = 1f, Action onDone = null)
        {
            StartCoroutine(FlyRoutine(resKey, from, to, size, dur, endScale, onDone));
        }

        IEnumerator FlyRoutine(string resKey, Vector2 from, Vector2 to, float size, float dur, float endScale, Action onDone)
        {
            var rt = At(fxLayer, "飞行动画", 0f, 0f, size, size);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(from.x, -from.y);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = LoadSprite(resKey);
            img.color = Color.white;
            img.raycastTarget = false;
            float t = 0f;
            while (t < dur && rt != null)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / dur));
                Vector2 pos = Vector2.Lerp(from, to, k) + new Vector2(0f, -Mathf.Sin(k * Mathf.PI) * 40f);
                rt.anchoredPosition = new Vector2(pos.x, -pos.y);
                float s = Mathf.Lerp(1f, endScale, k);
                rt.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            if (rt != null) { rt.gameObject.SetActive(false); Destroy(rt.gameObject); }
            if (onDone != null) onDone();
        }

        void MagnifierSweep(RectTransform target, Action onDone)
        {
            Vector2 c = CenterOf(target);
            StartCoroutine(MagnifierRoutine(c.x, c.y, onDone));
        }

        IEnumerator MagnifierRoutine(float cx, float cy, Action onDone)
        {
            var rt = At(fxLayer, "放大镜", 0f, 0f, 92f, 92f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = LoadSprite("ui_magnifier");
            img.color = new Color(1f, 0.9f, 0.55f, 1f);
            img.raycastTarget = false;
            float t = 0f;
            const float dur = 0.72f;
            while (t < dur && rt != null)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / dur);
                float x = cx + Mathf.Lerp(-120f, 120f, k);
                float y = cy + Mathf.Sin(k * Mathf.PI * 2f) * 26f;
                rt.anchoredPosition = new Vector2(x, -y);
                float s = 0.8f + 0.2f * Mathf.Sin(k * Mathf.PI);
                rt.localScale = new Vector3(s, s, 1f);
                img.color = new Color(1f, 0.9f, 0.55f, k > 0.8f ? Mathf.Clamp01(1f - (k - 0.8f) / 0.2f) : 1f);
                yield return null;
            }
            if (rt != null) { rt.gameObject.SetActive(false); Destroy(rt.gameObject); }
            if (onDone != null) onDone();
        }

        void SparkBurst(float x, float y)
        {
            Sfx(clipGood, 0.7f);
            StartCoroutine(SparkRoutine(x, y));
        }

        IEnumerator SparkRoutine(float x, float y)
        {
            var rt = At(fxLayer, "电火花", 0f, 0f, 96f, 96f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x, -y);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = LoadSprite("ui_spark");
            img.color = new Color(1f, 0.85f, 0.35f, 1f);
            img.raycastTarget = false;
            float t = 0f;
            while (t < 0.5f && rt != null)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / 0.5f);
                float s = 0.5f + k * 1.1f;
                rt.localScale = new Vector3(s, s, 1f);
                rt.localEulerAngles = new Vector3(0f, 0f, k * 90f);
                img.color = new Color(1f, 0.85f, 0.35f, 1f - k);
                yield return null;
            }
            if (rt != null) { rt.gameObject.SetActive(false); Destroy(rt.gameObject); }
        }

        // ------------------------------------------------------------ 刷新管线

        void RefreshAll()
        {
            pageDirty = true;
        }

        void RefreshChrome()
        {
            pageDirty = true;
        }

        void CloseConfirmModal()
        {
        }

        // 文字提示替换为图标徽标弹出动画（不使用任何文字）
        void ShowToast(string msg, ToastKind kind, float duration = 3.4f)
        {
            if (badgeRect == null) return;
            badgeSeq++;
            int my = badgeSeq;
            string key = kind == ToastKind.Good ? "ui_check" : kind == ToastKind.Bad ? "ui_cross" : kind == ToastKind.Warn ? "ui_warn" : "ui_info";
            Color col = kind == ToastKind.Good ? UiGood : kind == ToastKind.Bad ? UiBad : kind == ToastKind.Warn ? UiWarn : UiAccentLight;
            badgeIcon.sprite = LoadSprite(key);
            badgeIcon.color = col;
            string txt = msg ?? "";
            badgeText.text = txt;
            float tw = 0f;
            foreach (char ch in txt) tw += ch < 128 ? 15f : 27f;
            float bw = Mathf.Clamp(130f + tw, 300f, 1500f);
            badgeRect.sizeDelta = new Vector2(bw, 92f);
            badgeText.rectTransform.sizeDelta = new Vector2(bw - 120f, 92f);
            Sfx(kind == ToastKind.Bad ? clipBad : kind == ToastKind.Good ? clipGood : clipClick, 0.7f);
            badgeRect.gameObject.SetActive(true);
            badgeRect.SetAsLastSibling();
            badgeGroup.alpha = 1f;
            badgeRect.localScale = Vector3.one;
            if (badgeRoutine != null) StopCoroutine(badgeRoutine);
            badgeRoutine = StartCoroutine(BadgeRoutine(my, duration));
        }

        IEnumerator BadgeRoutine(int seq, float dur)
        {
            float t = 0f;
            while (t < 0.24f && badgeRect != null)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / 0.24f);
                float s = k < 0.6f ? Mathf.Lerp(0.5f, 1.15f, k / 0.6f) : Mathf.Lerp(1.15f, 1f, (k - 0.6f) / 0.4f);
                badgeRect.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            if (badgeRect != null) badgeRect.localScale = Vector3.one;
            yield return new WaitForSeconds(Mathf.Max(0.6f, dur));
            if (seq != badgeSeq) yield break;
            t = 0f;
            while (t < 0.35f && badgeRect != null)
            {
                t += Time.unscaledDeltaTime;
                if (seq != badgeSeq) yield break;
                badgeGroup.alpha = 1f - Mathf.Clamp01(t / 0.35f);
                yield return null;
            }
            if (seq == badgeSeq && badgeRect != null) badgeRect.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            if (!uiReady) return;
            if (pageDirty && dragDepth <= 0)
            {
                pageDirty = false;
                RebuildPage();
            }
            UpdateGuide();
            if (!hasLastPhase)
            {
                hasLastPhase = true;
                lastSeenPhase = phase;
            }
            else if (phase != lastSeenPhase)
            {
                bool forward = (int)phase > (int)lastSeenPhase;
                lastSeenPhase = phase;
                if (phase == LevelPhase.Prepare)
                {
                    prepAdvancing = false;
                    dragDepth = 0;
                    uiDustFound = false;
                    mimicFlashing = false;
                    mimicHintShownFor = "";
                }
                if (forward)
                {
                    if (phase == LevelPhase.Done) Celebrate(true);
                    else Celebrate(false);
                }
            }
        }

        void UpdateGuide()
        {
            if (guideRingRt == null) return;
            if (guideRingRt.gameObject.activeSelf != guideOn) guideRingRt.gameObject.SetActive(guideOn);
            if (!guideOn)
            {
                if (guideHandRt.gameObject.activeSelf) guideHandRt.gameObject.SetActive(false);
                if (guideArrowRt.gameObject.activeSelf) guideArrowRt.gameObject.SetActive(false);
                return;
            }
            float t = Time.unscaledTime;
            float pulse = 0.5f + 0.5f * Mathf.Sin(t * 4.6f);
            float k = 0.94f + 0.1f * pulse;
            guideRingRt.anchoredPosition = new Vector2(guideX, -guideY);
            guideRingRt.sizeDelta = new Vector2(guideW * k, guideH * k);
            var rc = new Color(1f, 0.84f, 0.34f, 0.55f + 0.4f * pulse);
            guideRingImg.color = rc;

            bool showHand = guideMode == 0;
            bool showArrow = guideMode == 1;
            if (guideHandRt.gameObject.activeSelf != showHand) guideHandRt.gameObject.SetActive(showHand);
            if (guideArrowRt.gameObject.activeSelf != showArrow) guideArrowRt.gameObject.SetActive(showArrow);

            if (showHand)
            {
                float cyc = Mathf.Repeat(t * 1.1f, 1f);
                float approach = cyc < 0.55f ? Mathf.SmoothStep(0f, 1f, cyc / 0.55f) : 1f - Mathf.SmoothStep(0f, 1f, (cyc - 0.55f) / 0.45f);
                float offX = 40f + 46f * (1f - approach);
                float offY = 46f + 52f * (1f - approach);
                guideHandRt.anchoredPosition = new Vector2(guideX + offX, -(guideY + offY));
                float tap = (cyc > 0.5f && cyc < 0.66f) ? 0.84f : 1f;
                guideHandRt.localScale = new Vector3(tap, tap, 1f);
                guideHandImg.color = Color.white;
            }
            if (showArrow)
            {
                float bob = Mathf.Sin(t * 5f) * 10f;
                guideArrowRt.anchoredPosition = new Vector2(guideX, -(guideY - guideR - 44f + bob));
                guideArrowImg.color = new Color(1f, 0.86f, 0.36f, 0.9f + 0.1f * pulse);
            }
        }

        void RebuildPage()
        {
            ClearChildren(pageRoot);
            guideOn = false;
            var bg = AtStretch(pageRoot, "背景").gameObject.AddComponent<Image>();
            bg.sprite = bgSprite;
            bg.color = Color.white;
            bg.raycastTarget = false;

            BuildHeader();
            switch (phase)
            {
                case LevelPhase.Prepare: BuildPreparePage(); break;
                case LevelPhase.Inspect: BuildInspectPage(); break;
                case LevelPhase.PowerOff:
                case LevelPhase.PowerOn: BuildOpsPage(); break;
                case LevelPhase.Service: BuildServicePage(); break;
                case LevelPhase.Cleanup: BuildCleanupPage(); break;
                default: BuildDonePage(); break;
            }
        }

        // ------------------------------------------------------------ 顶栏（关卡进度，无分数无计时）

        void BuildHeader()
        {
            var bar = At(pageRoot, "顶栏", 0f, 0f, PageW, 76f);
            var bg = bar.gameObject.AddComponent<Image>();
            bg.color = new Color(0.035f, 0.063f, 0.098f, 1f);
            bg.raycastTarget = false;
            var acc = At(bar, "顶条", 0f, 0f, PageW, 3f).gameObject.AddComponent<Image>();
            acc.sprite = whiteSprite;
            acc.color = UiAccent;
            acc.raycastTarget = false;

            var logo = SpriteImg(bar, "标志", "ui_cab", 20f, 12f, 52f, 52f);
            logo.color = UiAccentLight;
            Label(bar.transform, "标题", "K32-01 低压配电柜的运行维护", 520f, 8f, 640f, 58f, 30, UiInk, TextAnchor.MiddleLeft, true);
            string[] phaseNames = { "操作前准备", "运行状态巡视", "停电操作", "设备维护", "送电操作", "场地整理", "实训通关" };
            Label(bar.transform, "阶段名", phaseNames[Mathf.Clamp((int)phase, 0, 6)], 1180f, 8f, 540f, 58f, 26, UiAccentLight, TextAnchor.MiddleRight);

            int curPhase = (int)phase;
            for (int i = 0; i < PhaseIcons.Length; i++)
            {
                bool act = i == curPhase;
                bool done = i < curPhase;
                Color chipBg = act ? UiAccent : (done ? new Color(0.09f, 0.24f, 0.19f, 0.95f) : new Color(1f, 1f, 1f, 0.06f));
                Color icCol = act ? Color.white : (done ? UiGood : UiDim);
                var chip = PanelBox(bar, "关卡" + i, 94f + i * 68f, 12f, 56f, 52f, chipBg, true);
                var ic = SpriteImg(chip.transform, "图标", PhaseIcons[i], 11f, 9f, 34f, 34f);
                ic.color = icCol;
                if (done)
                {
                    var cb = CircleBox(chip.transform, "完成", 48f, 6f, 20f, UiGood);
                    var ck = SpriteImg(cb.transform, "勾", "ui_check", 4f, 4f, 12f, 12f);
                    ck.color = Color.white;
                }
                if (i < PhaseIcons.Length - 1)
                {
                    var link = At(bar, "连线" + i, 152f + i * 68f, 36f, 8f, 4f).gameObject.AddComponent<Image>();
                    link.sprite = whiteSprite;
                    link.color = done ? UiGood : new Color(1f, 1f, 1f, 0.15f);
                    link.raycastTarget = false;
                }
            }

            IconButton(bar, "复位", "ui_restart", 1744f, 12f, 52f, 52f, new Color(0.16f, 0.22f, 0.30f, 1f), UiInk, () => ResetLevel(true));
            IconButton(bar, "返回", "ui_exit", 1808f, 12f, 52f, 52f, UiGood, Color.white, () => LevelExit.ToLevelSelect());
        }

        // ------------------------------------------------------------ 小游戏一：拖工具入箱

        void BuildPreparePage()
        {
            var panel = PanelBox(pageRoot, "准备面板", 16f, 88f, 1888f, 904f, UiPanel);
            var wrenchIc = SpriteImg(panel.transform, "工具标", "tool_wrench", 24f, 12f, 40f, 40f);
            wrenchIc.color = UiAccentLight;
            Label(panel.transform, "标题", "操作前准备", 76f, 8f, 260f, 48f, 30, UiInk, TextAnchor.MiddleLeft, true);
            Label(panel.transform, "说明", "把 5 件工器具和正确的记录单拖进工具箱", 320f, 8f, 760f, 48f, 24, UiMuted, TextAnchor.MiddleLeft);

            // 工具箱（写实工具箱照片 + 6 个收纳槽）
            var tray = PanelBox(panel.transform, "工具箱", 520f, 656f, 880f, 228f, new Color(0.10f, 0.16f, 0.24f, 0.96f));
            RingAround(panel.transform, tray.rectTransform, 4f, new Color(1f, 0.84f, 0.34f, 0.35f));
            SpriteImg(tray.transform, "工具箱图", "equip_toolbox", 8f, 10f, 200f, 208f);
            Label(tray.transform, "箱名", "工具箱", 214f, 14f, 240f, 40f, 26, UiMuted, TextAnchor.MiddleLeft, true);
            float[] slotX = new float[6];
            for (int i = 0; i < 6; i++) slotX[i] = 214f + i * 108f;
            Vector2 trayPage = new Vector2(16f + 520f, 88f + 656f);
            const float trayW = 880f, trayH = 228f;
            const float slotW = 100f, slotH = 104f, slotY = 62f;

            for (int i = 0; i < 6; i++)
            {
                bool filled = i < 5 ? toolCatalog[i].selected : selectedRecordSheet == CorrectRecordSheetId;
                string iconKey = i < 5 ? toolCatalog[i].icon : "ui_sheet";
                var slot = PanelBox(tray.transform, "箱槽" + i, slotX[i], slotY, slotW, slotH, filled ? new Color(0.09f, 0.26f, 0.20f, 0.95f) : new Color(1f, 1f, 1f, 0.05f));
                var si = SpriteImg(slot.transform, "图标", iconKey, 12f, 12f, 76f, 80f);
                si.color = filled ? Color.white : new Color(1f, 1f, 1f, 0.18f);
                if (filled) CheckBadge(slot.transform, 84f, 8f, 26f, true);
            }

            // 5 件工器具（可拖入工具箱）
            RectTransform[] toolRects = new RectTransform[toolCatalog.Count];
            for (int i = 0; i < toolCatalog.Count; i++)
            {
                var tool = toolCatalog[i];
                float tx = 24f + i * 372f;
                Color bg = tool.selected ? new Color(0.12f, 0.30f, 0.48f, 0.96f) : UiPanelSoft;
                int idx = i;
                var card = PanelButton(panel.transform, "工具_" + tool.id, tx, 62f, 352f, 300f, bg, () =>
                {
                    if (!toolCatalog[idx].selected)
                    {
                        ToggleToolSelect(tool.id);
                        Vector2 slotPage = new Vector2(16f + 520f + slotX[idx] + slotW * 0.5f, 88f + 656f + slotY + slotH * 0.5f);
                        Burst(slotPage.x, slotPage.y, 0);
                        CheckPrepComplete();
                    }
                });
                toolRects[i] = card.rectTransform;
                PanelBox(card.transform, "图标底", 76f, 20f, 200f, 200f, UiPlate);
                SpriteImg(card.transform, "图标", tool.icon, 86f, 30f, 180f, 180f);
                Label(card.transform, "名称", tool.name, 0f, 232f, 352f, 48f, 26, UiInk, TextAnchor.MiddleCenter, true);
                if (tool.selected)
                {
                    RingAround(panel.transform, card.rectTransform, 3f, UiGood);
                    CheckBadge(card.transform, 296f, 20f, 44f, true);
                }
                Image cardImg = card;
                MakeDraggable(card, tool.icon, 140f, 140f, p =>
                {
                    if (InRect(p, trayPage.x, trayPage.y, trayW, trayH))
                    {
                        if (!toolCatalog[idx].selected)
                        {
                            ToggleToolSelect(tool.id);
                            Vector2 slotPage = new Vector2(16f + 520f + slotX[idx] + slotW * 0.5f, 88f + 656f + slotY + slotH * 0.5f);
                            FlyIcon(tool.icon, p, slotPage, 90f, 0.26f, 0.8f, () => Burst(slotPage.x, slotPage.y, 0));
                        }
                        CheckPrepComplete();
                    }
                    else
                    {
                        Sfx(clipClick, 0.4f);
                        ShowToast("把工具拖到下方工具箱里（也可直接点击卡片）", ToastKind.Info, 2.4f);
                    }
                });
            }

            // 3 张记录单（可拖入工具箱）
            var sheetIcon = SpriteImg(panel.transform, "记录单标", "ui_sheet", 24f, 392f, 40f, 40f);
            sheetIcon.color = UiAccentLight;
            string[] sheetIds = { "inspect_sheet", "repair_sheet", "switch_ticket" };
            string[] sheetIcons = { "ui_sheet", "ui_sheet_wrench", "ui_sheet_switch" };
            string[] sheetNames = { "巡视记录单", "检修记录单", "倒闸操作票" };
            RectTransform[] sheetRects = new RectTransform[3];
            for (int i = 0; i < 3; i++)
            {
                string sid = sheetIds[i];
                string sicon = sheetIcons[i];
                bool sel = selectedRecordSheet == sid;
                float sx = 24f + i * 486f;
                Color bg = sel ? new Color(0.12f, 0.32f, 0.50f, 0.96f) : UiPanelSoft;
                Image sheetCard = null;
                sheetCard = PanelButton(panel.transform, "记录单_" + sid, sx, 440f, 470f, 210f, bg, () =>
                {
                    if (sid == CorrectRecordSheetId)
                    {
                        if (selectedRecordSheet != sid) SelectRecordSheet(sid);
                        Vector2 slotPage = new Vector2(16f + 520f + slotX[5] + slotW * 0.5f, 88f + 656f + slotY + slotH * 0.5f);
                        Burst(slotPage.x, slotPage.y, 0);
                        CheckPrepComplete();
                    }
                    else
                    {
                        Sfx(clipBad, 0.9f);
                        Vector2 c = CenterOf(sheetCard.rectTransform);
                        Burst(c.x, c.y, 1);
                        Shake(sheetCard.rectTransform);
                    }
                });
                var card = sheetCard;
                sheetRects[i] = card.rectTransform;
                var ic = SpriteImg(card.transform, "图标", sicon, 175f, 34f, 120f, 120f);
                ic.color = sel ? Color.white : UiMuted;
                Label(card.transform, "名称", sheetNames[i], 0f, 158f, 470f, 44f, 26, UiInk, TextAnchor.MiddleCenter, true);
                if (sel)
                {
                    RingAround(panel.transform, card.rectTransform, 3f, UiGood);
                    CheckBadge(card.transform, 410f, 20f, 40f, true);
                }
                Image cardImg = card;
                MakeDraggable(card, sicon, 96f, 96f, p =>
                {
                    if (InRect(p, trayPage.x, trayPage.y, trayW, trayH))
                    {
                        if (sid == CorrectRecordSheetId)
                        {
                            if (selectedRecordSheet != sid) SelectRecordSheet(sid);
                            Vector2 slotPage = new Vector2(16f + 520f + slotX[5] + slotW * 0.5f, 88f + 656f + slotY + slotH * 0.5f);
                            FlyIcon(sicon, p, slotPage, 84f, 0.26f, 0.8f, () => Burst(slotPage.x, slotPage.y, 0));
                            CheckPrepComplete();
                        }
                        else
                        {
                            Sfx(clipBad, 0.9f);
                            Burst(p.x, p.y, 1);
                            Shake(cardImg.rectTransform);
                        }
                    }
                    else
                    {
                        Sfx(clipClick, 0.4f);
                        ShowToast("把记录单拖到下方工具箱里（也可直接点击卡片）", ToastKind.Info, 2.4f);
                    }
                });
            }

            // 引导
            bool toolsOk = ToolsSelectionCorrect();
            bool sheetOk = selectedRecordSheet == CorrectRecordSheetId;
            if (!toolsOk)
            {
                for (int i = 0; i < toolCatalog.Count; i++)
                    if (!toolCatalog[i].selected) { Guide(toolRects[i], 8f, 0); break; }
            }
            else if (!sheetOk)
            {
                Guide(sheetRects[0], 8f, 0);
            }
            else
            {
                GuideAt(16f + 540f + 420f, 88f + 664f + 106f, 300f, 1);
            }
        }

        void CheckPrepComplete()
        {
            if (phase != LevelPhase.Prepare || prepAdvancing) return;
            if (!ToolsSelectionCorrect()) return;
            if (selectedRecordSheet != CorrectRecordSheetId) return;
            prepAdvancing = true;
            StartCoroutine(DelayedCall(0.65f, () => { if (phase == LevelPhase.Prepare) ConfirmPrepareAndEnter(); }));
        }

        IEnumerator DelayedCall(float delay, Action act)
        {
            yield return new WaitForSeconds(delay);
            if (act != null) act();
        }

        bool ToolsSelectionCorrect()
        {
            foreach (var t in toolCatalog)
            {
                bool inAnswer = Array.IndexOf(CorrectToolIds, t.id) >= 0;
                if (t.selected != inAnswer) return false;
            }
            return true;
        }

        // ------------------------------------------------------------ 小游戏二：运行巡视

        void BuildInspectPage()
        {
            bool thermalView = view == "thermal";
            float stageH = thermalView ? 800f : 904f;
            var stage = PanelBox(pageRoot, "舞台", 16f, 88f, 1320f, stageH, UiPanel);

            string[][] tabs =
            {
                new[] { "front", "ui_cab", "外观检查" }, new[] { "inc", "ui_breaker", "进线柜" }, new[] { "cap", "ui_bolt", "补偿柜" },
                new[] { "out", "ui_breaker", "出线柜" }, new[] { "thermal", "tool_ir", "红外测温" }
            };
            for (int i = 0; i < tabs.Length; i++)
            {
                string tv = tabs[i][0];
                TabButton(stage.transform, "页签_" + tv, tabs[i][1], tabs[i][2], 14f + i * 128f, 10f, view == tv, InspectTabDone(i),
                    () => SwitchInspectView(tv));
            }

            switch (view)
            {
                case "inc": BuildIncStage(stage.transform); break;
                case "cap": BuildCapStage(stage.transform, false); break;
                case "out": BuildOutStage(stage.transform, false); break;
                case "thermal": BuildThermalStage(stage.transform); break;
                default: BuildFrontStage(stage.transform); break;
            }

            if (thermalView)
            {
                var bar = PanelBox(pageRoot, "操作栏", 16f, 896f, 1320f, 104f, UiPanel);
                BuildThermalBar(bar.transform);
            }
            BuildInspectSide();
        }

        bool InspectTabDone(int tab)
        {
            switch (tab)
            {
                case 0: return inspected.Contains("cab_body") && inspected.Contains("cab_door") && inspected.Contains("cab_seal") && inspected.Contains("cab_run");
                case 1: return voltRead[0] && voltRead[1] && voltRead[2] && inspected.Contains("meter_I") && inspected.Contains("inc_state");
                case 2: return inspected.Contains("cap_state");
                case 3: return outLoopsViewed.Count >= 4;
                default: return GetPointTag(HotCab, HotPoint) == "hot";
            }
        }

        bool InspectTaskDone(int index)
        {
            switch (index)
            {
                case 0: return inspected.Contains("cab_body") && inspected.Contains("cab_door") && inspected.Contains("cab_seal");
                case 1: return inspected.Contains("cab_run");
                case 2: return voltRead[0] && voltRead[1] && voltRead[2] && inspected.Contains("meter_I");
                case 3: return inspected.Contains("inc_state") && inspected.Contains("cap_state") && inspected.Contains("out_state");
                default: return GetPointTag(HotCab, HotPoint) == "hot";
            }
        }

        void BuildInspectSide()
        {
            var side = PanelBox(pageRoot, "侧栏", 1350f, 88f, 554f, 912f, UiPanel);
            string[] icons = { "ui_cab", "ui_sound", "tool_multimeter", "ui_breaker", "tag_hot" };
            string[] jump = { "front", "front", "inc", "inc", "thermal" };
            string[] taskNames = { "检查外观", "听异响、闻异味", "查看仪表读数", "查看各柜状态", "红外测温找发热点" };
            int firstPending = -1;
            RectTransform[] rows = new RectTransform[5];
            for (int i = 0; i < 5; i++)
            {
                int idx = i;
                bool done = InspectTaskDone(i);
                if (!done && firstPending < 0) firstPending = i;
                float ry = 22f + i * 148f;
                rows[i] = At(side.transform, "任务位" + i, 20f, ry, 514f, 132f);
                Color bg = done ? new Color(0.09f, 0.24f, 0.19f, 0.92f) : (idx == firstPending ? UiPanelHi : UiPanelSoft);
                var row = PanelButton(rows[i], "任务" + i, 0f, 0f, 514f, 132f, bg, () => SwitchInspectView(idx == 3 ? NextCabinetView() : jump[idx]));
                var circle = CircleBox(row.transform, "圆", 78f, 66f, 88f, done ? new Color(0.11f, 0.34f, 0.25f, 1f) : new Color(1f, 1f, 1f, 0.08f));
                var ic = SpriteImg(circle.transform, "图标", icons[i], 16f, 16f, 56f, 56f);
                ic.color = done ? UiGood : (idx == firstPending ? UiWarn : UiMuted);
                Label(row.transform, "名称", taskNames[i], 138f, 18f, 300f, 36f, 24, done ? UiGood : UiInk, TextAnchor.MiddleLeft, true);
                if (done) CheckBadge(row.transform, 464f, 30f, 40f, true);
                var barBg = PanelBox(row.transform, "进度底", 150f, 66f, 300f, 16f, new Color(1f, 1f, 1f, 0.1f), true);
                float frac = InspectTaskFraction(i);
                var fill = At(barBg.transform, "进度", 0f, 0f, 300f * Mathf.Clamp01(frac), 16f).gameObject.AddComponent<Image>();
                fill.sprite = whiteSprite;
                fill.color = done ? UiGood : UiWarn;
                fill.raycastTarget = false;
            }
            Image submit = null;
            submit = TextButton(side.transform, "提交", "ui_next", "完成巡视 · 进入停电操作", 20f, 800f, 514f, 84f, UiGood, Color.white, Color.white, () =>
            {
                if (!InspectionAllDone())
                {
                    Sfx(clipBad, 0.9f);
                    Burst(CenterOf(submit.rectTransform).x, CenterOf(submit.rectTransform).y, 1);
                    Shake(submit.rectTransform);
                    return;
                }
                RequestSubmitInspection();
            });
            if (InspectionAllDone()) Guide(submit.rectTransform, 10f, 0);
            else if (CurrentViewDone() && firstPending >= 0) Guide(rows[firstPending], 8f, 0);
        }

        string NextCabinetView()
        {
            if (!inspected.Contains("cap_state")) return "cap";
            if (outLoopsViewed.Count < 4) return "out";
            if (!inspected.Contains("inc_state")) return "inc";
            return "inc";
        }

        bool CurrentViewDone()
        {
            switch (view)
            {
                case "front": return inspected.Contains("cab_body") && inspected.Contains("cab_door") && inspected.Contains("cab_seal") && inspected.Contains("cab_run");
                case "inc": return voltRead[0] && voltRead[1] && voltRead[2] && inspected.Contains("meter_I") && inspected.Contains("inc_state");
                case "cap": return inspected.Contains("cap_state");
                case "out": return outLoopsViewed.Count >= 4;
                case "thermal": return GetPointTag(HotCab, HotPoint) == "hot";
                default: return false;
            }
        }

        float InspectTaskFraction(int index)
        {
            switch (index)
            {
                case 0:
                    return ((inspected.Contains("cab_body") ? 1 : 0) + (inspected.Contains("cab_door") ? 1 : 0) + (inspected.Contains("cab_seal") ? 1 : 0)) / 3f;
                case 1: return inspected.Contains("cab_run") ? 1f : 0f;
                case 2:
                    return ((voltRead[0] ? 1 : 0) + (voltRead[1] ? 1 : 0) + (voltRead[2] ? 1 : 0) + (inspected.Contains("meter_I") ? 1 : 0)) / 4f;
                case 3:
                    return ((inspected.Contains("inc_state") ? 1 : 0) + (inspected.Contains("cap_state") ? 1 : 0) + (outLoopsViewed.Count >= 4 ? 1 : 0)) / 3f;
                default: return GetPointTag(HotCab, HotPoint) == "hot" ? 1f : 0f;
            }
        }

        // ------------------------------------------------------------ 巡视：柜体外观

        Image CheckIconCard(Transform p, float x, float y, float w, float h, string iconKey, bool done, Action onClick,
            string title = null, string subtitle = null)
        {
            Color bg = done ? new Color(0.09f, 0.26f, 0.20f, 0.95f) : UiPanelSoft;
            var card = PanelButton(p, "检查_" + iconKey, x, y, w, h, bg, onClick);
            var circle = CircleBox(card.transform, "圆", 74f, h * 0.5f, 88f, done ? new Color(0.11f, 0.34f, 0.25f, 1f) : new Color(1f, 1f, 1f, 0.08f));
            var ic = SpriteImg(circle.transform, "图标", iconKey, 16f, 16f, 56f, 56f);
            ic.color = done ? UiGood : UiWarn;
            if (!string.IsNullOrEmpty(title))
                Label(card.transform, "名称", title, 140f, subtitle != null ? 36f : 0f, w - 200f, 46f, 28, done ? UiGood : UiInk, TextAnchor.MiddleLeft, true);
            if (!string.IsNullOrEmpty(subtitle))
                Label(card.transform, "说明", subtitle, 140f, 86f, w - 190f, 34f, 20, UiMuted, TextAnchor.MiddleLeft);
            if (done) CheckBadge(card.transform, w - 36f, 30f, 36f, true);
            return card;
        }

        void BuildFrontStage(Transform stage)
        {
            RectTransform[] checkRects = new RectTransform[4];
            string[] keys = { "cab_body", "cab_door", "cab_seal", "cab_run" };
            string[] icons = { "ui_cab", "ui_door", "ui_seal", "ui_sound" };
            string[] titles = { "柜体外观", "柜门关闭", "密封胶条", "运行异响异味" };
            string[] subtitles = { "检查有无变形、破损", "检查柜门是否关闭严密", "检查胶条有无老化开裂", "听异响、闻异味" };
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                string key = keys[i];
                bool done = inspected.Contains(key);
                var card = CheckIconCard(stage, 24f, 92f + i * 190f, 440f, 164f, icons[i], done, () =>
                {
                    bool before = inspected.Contains(key);
                    Vector2 cc = CenterOf(checkRects[idx]);
                    DoFieldCheck(key);
                    if (!before && inspected.Contains(key))
                        MagnifierSweep(checkRects[idx], () => Burst(cc.x, cc.y, 0));
                }, titles[i], subtitles[i]);
                checkRects[i] = card.rectTransform;
            }

            string[] imgKeys = { "cab_outgoing", "cab_incoming", "cab_cap" };
            float[] xs = { 512f, 762f, 1012f };
            for (int i = 0; i < 3; i++)
            {
                var fit = FitRect(LoadSprite(imgKeys[i]), xs[i], 92f, 250f, 760f);
                SpriteImg(stage, "柜体_" + i, imgKeys[i], fit.x, fit.y, fit.w, fit.h);
            }

            int first = -1;
            for (int i = 0; i < 4; i++) if (!inspected.Contains(keys[i])) { first = i; break; }
            if (first >= 0) Guide(checkRects[first], 8f, 0);
        }

        // ------------------------------------------------------------ 巡视：进线柜

        void BuildIncStage(Transform stage)
        {
            var fit = FitRect(LoadSprite("cab_incoming"), 24f, 92f, 240f, 790f);
            SpriteImg(stage, "柜体", "cab_incoming", fit.x, fit.y, fit.w, fit.h);

            var vc = PanelBox(stage, "电压表卡", 272f, 66f, 510f, 380f, UiPanelSoft);
            // 真实电压表照片 + 动态红色指针
            SpriteImg(vc.transform, "电压表", "equip_voltmeter", 10f, 44f, 288f, 298f);
            float mcx = 10f + 288f * 0.56f, mcy = 44f + 298f * 0.60f;
            var needleRt = At(vc.transform, "指针", 0f, 0f, 5f, 108f);
            needleRt.pivot = new Vector2(0.5f, 0f);
            needleRt.anchoredPosition = new Vector2(mcx, -mcy);
            var needleImg = needleRt.gameObject.AddComponent<Image>();
            needleImg.sprite = whiteSprite;
            needleImg.color = new Color(0.92f, 0.12f, 0.1f, 1f);
            needleImg.raycastTarget = false;
            float[] scaleAngles = { 19f, 16.5f, 21.5f };
            needleRt.localEulerAngles = new Vector3(0f, 0f, scaleAngles[Mathf.Clamp(voltGear, 0, 2)]);
            voltNeedleRt = needleRt;
            CircleBox(vc.transform, "轴心", mcx, mcy, 14f, new Color(0.1f, 0.1f, 0.12f, 1f));

            string[] voltVals = { "382.4", "381.8", "383.1" };
            string[] gearNames = { "AB", "BC", "CA" };
            int curGear = Mathf.Clamp(voltGear, 0, 2);
            var lcd = PanelBox(vc.transform, "数显", 316f, 40f, 188f, 54f, new Color(0.02f, 0.07f, 0.05f, 1f));
            Digits(lcd.transform, voltVals[curGear], 18f, 11f, 32f, new Color(0.45f, 0.95f, 0.6f, 1f));
            Label(vc.transform, "当前档位", "当前：U_" + gearNames[curGear], 312f, 96f, 184f, 26f, 20, UiAccentLight, TextAnchor.MiddleCenter, true);

            // 三个转换开关旋钮同时显示：AB / BC / CA，点击任一旋钮切至对应档位并记录线电压
            Color[] phaseCols = { UiYellow, UiGreen, UiRed };
            float[] knobAngles = { 40f, 0f, -40f };
            float[] knobXs = { 340f, 404f, 468f };
            float knobCy = 204f;
            Image[] knobImgs = new Image[3];
            for (int i = 0; i < 3; i++)
            {
                int gearIdx = i;
                float kx = knobXs[i];
                bool sel = (i == curGear);
                bool read = voltRead[i];

                // 档位大字标在旋钮正上方，避免被引导手势遮挡
                Label(vc.transform, "档位名" + i, gearNames[i], kx - 32f, 128f, 64f, 36f, 26,
                    sel ? UiWarn : (read ? UiGood : UiInk), TextAnchor.MiddleCenter, true);

                // 外圈色环：当前选中亮黄、已读绿、未选灰
                Color ringCol = sel ? UiWarn : (read ? UiGood : new Color(0.36f, 0.40f, 0.47f, 1f));
                CircleBox(vc.transform, "旋钮外圈" + i, kx, knobCy, 68f, ringCol);

                Image knobImg = null;
                knobImg = PanelButton(vc.transform, "转换开关" + gearNames[i], 0f, 0f, 58f, 58f,
                    sel ? new Color(0.32f, 0.37f, 0.44f, 1f) : new Color(0.22f, 0.26f, 0.32f, 1f), () =>
                    {
                        Vector2 c = CenterOf(knobImg.rectTransform);
                        SelectVoltageGear(gearIdx);
                        Burst(c.x, c.y - 6f, 3);
                    });
                knobImg.sprite = circleSprite;
                knobImg.type = Image.Type.Simple;
                var knobRt = knobImg.rectTransform;
                knobRt.pivot = new Vector2(0.5f, 0.5f);
                knobRt.anchoredPosition = new Vector2(kx, -knobCy);
                var ind = At(knobRt, "指示", 24f, 5f, 10f, 24f).gameObject.AddComponent<Image>();
                ind.sprite = whiteSprite;
                ind.color = sel ? UiWarn : Color.white;
                ind.raycastTarget = false;
                knobRt.localEulerAngles = new Vector3(0f, 0f, knobAngles[i]);
                knobImgs[i] = knobImg;

                Label(vc.transform, "档位值" + i, read ? (voltVals[i] + "V") : "未读", kx - 34f, 242f, 68f, 28f, 18,
                    read ? UiGood : UiMuted, TextAnchor.MiddleCenter);
            }
            Label(vc.transform, "转换开关标题", "电压转换开关（点击切档）", 306f, 286f, 196f, 32f, 19, UiMuted, TextAnchor.MiddleCenter);

            var ic = PanelBox(stage, "电流表卡", 794f, 66f, 502f, 380f, UiPanelSoft);
            // 真实电流表照片 + 三相电流数显
            SpriteImg(ic.transform, "电流表", "equip_ammeter", 16f, 44f, 250f, 250f);
            string[] iv = { "186", "192", "189" };
            for (int i = 0; i < 3; i++)
            {
                var row = PanelBox(ic.transform, "电流" + i, 276f, 52f + i * 98f, 212f, 86f, new Color(0.03f, 0.06f, 0.05f, 1f));
                CircleBox(row.transform, "相点", 30f, 43f, 26f, phaseCols[i]);
                Digits(row.transform, iv[i], 66f, 23f, 40f, new Color(0.45f, 0.95f, 0.6f, 1f));
            }
            bool meterDone = inspected.Contains("meter_I");
            if (meterDone)
            {
                RingAround(stage, ic.rectTransform, 3f, UiGood);
                CheckBadge(ic.transform, 462f, 16f, 36f, true);
            }
            ic.raycastTarget = true;
            var meterBtn = ic.gameObject.AddComponent<Button>();
            meterBtn.targetGraphic = ic;
            meterBtn.onClick.AddListener(() =>
            {
                bool before = inspected.Contains("meter_I");
                Vector2 cc = CenterOf(ic.rectTransform);
                DoFieldCheck("meter_I");
                if (!before && inspected.Contains("meter_I")) Burst(cc.x, cc.y, 0);
            });

            var sc = PanelBox(stage, "状态卡", 272f, 464f, 1024f, 400f, UiPanelSoft);
            // 真实塑壳断路器照片 + 真实指示灯照片
            SpriteImg(sc.transform, "断路器", "equip_breaker", 20f, 26f, 320f, 356f);
            var lampPanel = PanelBox(sc.transform, "指示面板", 356f, 34f, 644f, 332f, new Color(0f, 0f, 0f, 0.28f));
            SpriteImg(lampPanel.transform, "合闸灯", incBreakerClosed ? "equip_lamp_red" : "equip_lamp_off", 34f, 44f, 110f, 150f);
            SpriteImg(lampPanel.transform, "分闸灯", incBreakerClosed ? "equip_lamp_off" : "equip_lamp_green", 170f, 44f, 110f, 150f);
            var chip1 = PanelBox(lampPanel.transform, "储能", 340f, 62f, 120f, 120f, new Color(1f, 1f, 1f, 0.05f));
            var icc1 = SpriteImg(chip1.transform, "图标", "ui_spark", 24f, 24f, 72f, 72f);
            icc1.color = UiGood;
            var chip2 = PanelBox(lampPanel.transform, "储能灯", 480f, 62f, 120f, 120f, new Color(1f, 1f, 1f, 0.05f));
            var icc2 = SpriteImg(chip2.transform, "图标", "ui_bolt", 24f, 24f, 72f, 72f);
            icc2.color = UiGood;
            var barBg = PanelBox(lampPanel.transform, "状态条底", 34f, 246f, 566f, 22f, new Color(1f, 1f, 1f, 0.1f), true);
            var barFill = At(barBg.transform, "填充", 0f, 0f, 566f, 22f).gameObject.AddComponent<Image>();
            barFill.sprite = whiteSprite;
            barFill.color = incBreakerClosed ? UiRed : UiGreen;
            barFill.raycastTarget = false;

            bool incDone = inspected.Contains("inc_state");
            if (incDone)
            {
                RingAround(stage, sc.rectTransform, 3f, UiGood);
                CheckBadge(sc.transform, 976f, 18f, 36f, true);
            }
            sc.raycastTarget = true;
            var stBtn = sc.gameObject.AddComponent<Button>();
            stBtn.targetGraphic = sc;
            stBtn.onClick.AddListener(() =>
            {
                bool before = inspected.Contains("inc_state");
                Vector2 cc = CenterOf(sc.rectTransform);
                DoFieldCheck("inc_state");
                if (!before && inspected.Contains("inc_state")) Burst(cc.x, cc.y, 0);
            });

            bool voltsDone = voltRead[0] && voltRead[1] && voltRead[2];
            if (!voltsDone)
            {
                int nextGear = !voltRead[0] ? 0 : !voltRead[1] ? 1 : 2;
                Guide(knobImgs[nextGear].rectTransform, 8f, 0);
            }
            else if (!meterDone) Guide(ic.rectTransform, 6f, 0);
            else if (!incDone) Guide(sc.rectTransform, 6f, 0);
        }

        // ------------------------------------------------------------ 巡视/操作：补偿柜

        void BuildCapStage(Transform stage, bool opsMode)
        {
            var fit = FitRect(LoadSprite("cab_cap"), 24f, 92f, 240f, 790f);
            SpriteImg(stage, "柜体", "cab_cap", fit.x, fit.y, fit.w, fit.h);

            var card = PanelBox(stage, "补偿柜面板", 272f, 66f, 1024f, 778f, UiPanelSoft);

            Color swBg = capSwitchClosed ? new Color(0.09f, 0.28f, 0.19f, 0.95f) : new Color(0.32f, 0.13f, 0.12f, 0.95f);
            Image swBtn = null;
            swBtn = PanelButton(card.transform, "投用开关", 24f, 24f, 480f, 420f, swBg, () =>
            {
                if (opsMode)
                {
                    bool before = capSwitchClosed;
                    OnSwitchClicked("cap");
                    if (capSwitchClosed != before) Burst(CenterOf(swBtn.rectTransform).x, CenterOf(swBtn.rectTransform).y, 0);
                    else FxBad(swBtn.rectTransform);
                }
                else
                {
                    bool before = inspected.Contains("cap_state");
                    DoFieldCheck("cap_state");
                    if (!before && inspected.Contains("cap_state")) Burst(CenterOf(swBtn.rectTransform).x, CenterOf(swBtn.rectTransform).y, 0);
                }
            });
            // 真实交流接触器照片 + 真实指示灯
            SpriteImg(swBtn.transform, "接触器", "equip_contactor", 84f, 26f, 312f, 312f);
            SpriteImg(swBtn.transform, "指示灯", capSwitchClosed ? "equip_lamp_green" : "equip_lamp_red", 196f, 334f, 88f, 88f);

            var ctrl = PanelBox(card.transform, "控制器卡", 524f, 24f, 476f, 300f, new Color(0.03f, 0.05f, 0.07f, 1f));
            // 真实电力电容器照片 + 功率因数数显
            SpriteImg(ctrl.transform, "电容器", "equip_capacitor", 16f, 30f, 186f, 240f);
            Digits(ctrl.transform, "0.95", 226f, 36f, 66f, new Color(0.45f, 0.95f, 0.6f, 1f));
            for (int i = 0; i < 6; i++)
                CircleBox(ctrl.transform, "路" + i, 238f + i * 36f, 140f, 24f, UiGreen);
            var cosBarBg = PanelBox(ctrl.transform, "功率条底", 226f, 186f, 224f, 20f, new Color(1f, 1f, 1f, 0.12f), true);
            var cosFill = At(cosBarBg.transform, "填充", 0f, 0f, 224f * 0.95f, 20f).gameObject.AddComponent<Image>();
            cosFill.sprite = whiteSprite;
            cosFill.color = UiGreen;
            cosFill.raycastTarget = false;

            // 下部：真实电容器组照片
            var bank = PanelBox(card.transform, "电容器组", 24f, 468f, 976f, 286f, new Color(0f, 0f, 0f, 0.26f));
            for (int i = 0; i < 3; i++)
            {
                SpriteImg(bank.transform, "电容器" + i, "equip_capacitor", 40f + i * 300f, 22f, 240f, 240f);
                if (!opsMode && capSwitchClosed)
                {
                    var ck = CircleBox(bank.transform, "投运", 40f + i * 300f + 206f, 46f, 34f, UiGood);
                    var cki = SpriteImg(ck.transform, "勾", "ui_check", 8f, 8f, 18f, 18f);
                    cki.color = Color.white;
                }
            }

            bool done = opsMode ? false : inspected.Contains("cap_state");
            if (!opsMode && done)
            {
                RingAround(card.transform, swBtn.rectTransform, 4f, UiGood);
                CheckBadge(swBtn.transform, 438f, 20f, 40f, true);
            }

            // 停电/送电现场按记忆顺序操作，不再显示引导（可返回模拟屏重看顺序）
            if (!opsMode && !done)
            {
                Guide(swBtn.rectTransform, 8f, 0);
            }
        }

        // ------------------------------------------------------------ 巡视/操作：出线柜

        void BuildOutStage(Transform stage, bool opsMode)
        {
            var fit = FitRect(LoadSprite("cab_outgoing"), 24f, 92f, 240f, 790f);
            SpriteImg(stage, "柜体", "cab_outgoing", fit.x, fit.y, fit.w, fit.h);

            var card = PanelBox(stage, "出线柜面板", 272f, 66f, 1024f, 778f, UiPanelSoft);
            RectTransform guideTarget = null;
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                bool closed = outSwitchClosed[i];
                bool lampFault = (i == 2 && out3IndicatorFault);
                int col = i % 2, row = i / 2;
                float lx = 24f + col * 500f;
                float ly = 24f + row * 370f;
                Color bg = opsMode
                    ? (closed ? new Color(0.10f, 0.24f, 0.18f, 0.95f) : new Color(0.30f, 0.14f, 0.13f, 0.95f))
                    : UiPanelSoft;
                Image lc = null;
                lc = PanelButton(card.transform, "回路" + i, lx, ly, 484f, 348f, bg, () =>
                {
                    if (opsMode)
                    {
                        bool before = outSwitchClosed[idx];
                        OnSwitchClicked("out" + idx);
                        if (outSwitchClosed[idx] != before) Burst(CenterOf(lc.rectTransform).x, CenterOf(lc.rectTransform).y, 0);
                        else FxBad(lc.rectTransform);
                    }
                    else
                    {
                        bool before = outLoopsViewed.Contains(idx);
                        ViewOutLoop(idx);
                        if (!before && outLoopsViewed.Contains(idx)) Burst(CenterOf(lc.rectTransform).x, CenterOf(lc.rectTransform).y, 0);
                    }
                });

                // 真实断路器照片 + 真实指示灯照片
                SpriteImg(lc.transform, "断路器", "equip_breaker", 18f, 34f, 214f, 248f);
                var ind = PanelBox(lc.transform, "指示", 240f, 44f, 228f, 208f, new Color(0f, 0f, 0f, 0.28f));
                string lampKey = (closed && !lampFault) ? "equip_lamp_green" : "equip_lamp_off";
                SpriteImg(ind.transform, "指示灯", lampKey, 62f, 18f, 114f, 170f);
                // 异常不再直接标注，需自行观察指示灯是否熄灭

                if (!opsMode)
                {
                    bool viewed = outLoopsViewed.Contains(i);
                    if (viewed) CheckBadge(lc.transform, 444f, 24f, 38f, true);
                    else
                    {
                        Label(lc.transform, "查看提示", "点击查看断路器与指示灯", 0f, 292f, 484f, 40f, 22, UiWarn, TextAnchor.MiddleCenter, true);
                        if (guideTarget == null) guideTarget = lc.rectTransform;
                    }
                }
                else
                {
                    bool wantGuide = false;
                    if (phase == LevelPhase.PowerOff && offSiteStep == 1 && offSubStep == 1 && closed) wantGuide = true;
                    if (phase == LevelPhase.PowerOn && onSiteStep == 2 && onSubStep == 1 && !closed) wantGuide = true;
                    if (wantGuide && guideTarget == null) guideTarget = lc.rectTransform;
                }
            }
            if (!opsMode && guideTarget != null) Guide(guideTarget, 6f, 0);
        }

        // ------------------------------------------------------------ 巡视：红外测温（拖扫描仪 + 拖牌）

        void BuildThermalStage(Transform stage)
        {
            string[] cabKeys = { "cab_incoming", "cab_cap", "cab_outgoing" };
            for (int c = 0; c < 3; c++)
            {
                int ci = c;
                bool act = thermalCab == c;
                Color bg = act ? UiAccent : new Color(0.14f, 0.20f, 0.28f, 1f);
                var tab = IconButton(stage, "测温柜" + c, cabKeys[c], 20f + c * 74f, 64f, 66f, 46f, bg, act ? Color.white : new Color(1f, 1f, 1f, 0.6f),
                    () => SwitchThermalCab(ci), true, 0.08f);
                thermalCabTabs[c] = tab.rectTransform;
            }
            Color heatBg = thermalImaging ? new Color(0.55f, 0.22f, 0.1f, 0.95f) : new Color(0.16f, 0.22f, 0.3f, 1f);
            IconButton(stage, "热成像", "tool_ir", 250f, 64f, 66f, 46f, heatBg, thermalImaging ? UiWarn : UiMuted, ToggleThermalImaging, true, 0.12f);

            string[] imgKeys = { "int_bus", "int_cap", "int_rear" };
            var fit = FitRect(LoadSprite(imgKeys[thermalCab]), 20f, 112f, 850f, 674f);
            var img = SpriteImg(stage, "柜内图", imgKeys[thermalCab], fit.x, fit.y, fit.w, fit.h);
            var frame = PanelBox(stage, "图框", fit.x - 4f, fit.y - 4f, fit.w + 8f, fit.h + 8f, new Color(0.2f, 0.3f, 0.42f, 0.9f));
            frame.transform.SetSiblingIndex(img.transform.GetSiblingIndex());

            // 点击/拖动扫描层：隐藏测点，需用测温仪在柜内图上扫描才能发现
            var tapRt = At(stage, "扫描区", fit.x, fit.y, fit.w, fit.h);
            var tapImg = tapRt.gameObject.AddComponent<Image>();
            tapImg.color = new Color(0f, 0f, 0f, 0f);
            tapImg.raycastTarget = true;
            var clickArea = tapRt.gameObject.AddComponent<K3201ClickArea>();
            clickArea.fxLayer = fxLayer;
            clickArea.onTap = p =>
            {
                if (!thermalImaging) ToggleThermalImaging();
                ScanThermalAt(p);
            };

            if (thermalImaging && thermalCab == HotCab)
            {
                Vector2 hp = new Vector2(fit.x + ThermalAnchors[HotCab, HotPoint].x * fit.w, fit.y + ThermalAnchors[HotCab, HotPoint].y * fit.h);
                var glow = At(stage, "热成像光晕", hp.x - 86f, hp.y - 86f, 172f, 172f).gameObject.AddComponent<Image>();
                glow.sprite = glowSprite;
                glow.color = new Color(1f, 0.45f, 0.12f, 0.85f);
                glow.raycastTarget = false;
            }

            // 只显示已测出的测点（未测点隐藏，增加观察难度）
            for (int p = 0; p < 4; p++)
            {
                int pi = p;
                Vector2 n = ThermalAnchors[thermalCab, p];
                float cx = fit.x + n.x * fit.w, cy = fit.y + n.y * fit.h;
                bool measured = measuredThermalPoints.Contains(thermalCab * 16 + p);
                string tag = GetPointTag(thermalCab, p);
                if (!measured && tag == null)
                {
                    // 未测点显示淡黄色提示圈，提示可扫描位置
                    CircleBox(stage, "测点提示" + p, cx, cy, 54f, new Color(1f, 0.86f, 0.38f, 0.26f));
                    continue;
                }
                float t = ThermalTemps[thermalCab, p];
                bool hot = measured && t > 80f;
                Color fill = measured ? (hot ? UiBad : UiGood) : new Color(0.95f, 0.78f, 0.3f, 0.95f);
                var dot = PanelButton(stage, "测点" + p, cx - 36f, cy - 36f, 72f, 72f, fill, () => ClickThermalPoint(thermalCab, pi), true);
                dot.sprite = circleSprite;
                dot.type = Image.Type.Simple;
                if (measured)
                {
                    var mk = SpriteImg(dot.transform, "标记", hot ? "ui_warn" : "ui_check", 18f, 18f, 36f, 36f);
                    mk.color = Color.white;
                }
                if (tag != null)
                    SpriteImg(stage, "已挂牌" + p, tag == "hot" ? "tag_hot" : "tag_dust", cx - 30f, cy - 94f, 60f, 68f);
            }
            if (thermalCab == HotCab)
            {
                float dx = fit.x + DustAnchor.x * fit.w, dy = fit.y + DustAnchor.y * fit.h;
                if (thermalImaging && !uiDustFound)
                {
                    // 热成像下可见淡淡积灰斑与文字提示，需扫描确认后才出现挂牌靶标
                    var dust = At(stage, "积灰", dx - 46f, dy - 34f, 92f, 68f).gameObject.AddComponent<Image>();
                    dust.sprite = glowSprite;
                    dust.color = new Color(0.78f, 0.78f, 0.74f, 0.55f);
                    dust.raycastTarget = false;
                    Label(stage, "积灰提示", "疑似积灰", dx - 50f, dy + 36f, 100f, 26f, 20, UiMuted, TextAnchor.MiddleCenter, true);
                }
                if (uiDustFound)
                {
                    var dustDot = PanelButton(stage, "积灰点", dx - 36f, dy - 36f, 72f, 72f, new Color(0.66f, 0.68f, 0.72f, 0.95f), () => ClickThermalPoint(HotCab, DustPointIndex), true);
                    dustDot.sprite = circleSprite;
                    dustDot.type = Image.Type.Simple;
                    var dustIc = SpriteImg(dustDot.transform, "图标", "ui_dust", 18f, 18f, 36f, 36f);
                    dustIc.color = Color.white;
                }
                string dtag = GetPointTag(HotCab, DustPointIndex);
                if (dtag != null)
                    SpriteImg(stage, "积灰牌", dtag == "dust" ? "tag_dust" : "tag_hot", dx - 30f, dy - 94f, 60f, 68f);
            }

            // 右侧测点列表（图标 + 温度数字）
            var list = PanelBox(stage, "测点列表", 892f, 112f, 406f, 674f, UiPanelSoft);
            for (int p = 0; p < 4; p++)
            {
                int pi = p;
                bool measured = measuredThermalPoints.Contains(thermalCab * 16 + p);
                float t = ThermalTemps[thermalCab, p];
                bool hot = t > 80f;
                float ry = 20f + p * 120f;
                Color bg = measured ? (hot ? new Color(0.40f, 0.13f, 0.12f, 0.95f) : new Color(1f, 1f, 1f, 0.05f)) : UiPanelSoft;
                var row = PanelButton(list.transform, "测点行" + p, 16f, ry, 374f, 108f, bg, () =>
                {
                    if (measured) return;
                    Sfx(clipClick, 0.5f);
                    ShowToast("该测点尚未测温：请在柜内图上点击或拖动红外测温仪扫描。", ToastKind.Info, 2.6f);
                });
                var dot = CircleBox(row.transform, "圆", 48f, 54f, 52f, measured ? (hot ? UiBad : UiGood) : UiAccent);
                var di = SpriteImg(dot.transform, "图标", measured ? (hot ? "ui_warn" : "ui_check") : "ui_magnifier", 12f, 12f, 28f, 28f);
                di.color = Color.white;
                Label(row.transform, "名称", "测点 " + (p + 1), 100f, 8f, 110f, 30f, 22, UiMuted, TextAnchor.MiddleLeft);
                if (!measured)
                    Label(row.transform, "状态", "待扫描", 210f, 8f, 90f, 30f, 20, UiWarn, TextAnchor.MiddleLeft);
                if (measured)
                {
                    string val = $"{t:0.0}℃";
                    Digits(row.transform, val, 100f, 40f, 36f, hot ? UiWarn : UiGood);
                }
                string tag = GetPointTag(thermalCab, p);
                if (tag != null)
                    SpriteImg(row.transform, "挂牌", tag == "hot" ? "tag_hot" : "tag_dust", 308f, 18f, 52f, 62f);
            }
            if (thermalCab == HotCab)
            {
                float ry = 20f + 4 * 120f;
                var row = PanelButton(list.transform, "积灰行", 16f, ry, 374f, 108f, UiPanelSoft, () =>
                {
                    if (!uiDustFound)
                    {
                        Sfx(clipClick, 0.5f);
                        ShowToast("用红外测温仪扫描柜内隔板，找出积灰位置。", ToastKind.Info, 2.6f);
                        return;
                    }
                    ClickThermalPoint(HotCab, DustPointIndex);
                });
                var dot = CircleBox(row.transform, "圆", 48f, 54f, 52f, new Color(0.5f, 0.54f, 0.6f, 0.95f));
                var di = SpriteImg(dot.transform, "图标", "ui_dust", 12f, 12f, 28f, 28f);
                di.color = Color.white;
                Label(row.transform, "名称", "积灰点", 100f, 30f, 180f, 40f, 24, UiInk, TextAnchor.MiddleLeft);
                string dtag = GetPointTag(HotCab, DustPointIndex);
                if (dtag != null)
                    SpriteImg(row.transform, "挂牌", dtag == "dust" ? "tag_dust" : "tag_hot", 308f, 18f, 52f, 62f);
            }
        }

        // 测温图在舞台内（舞台页面坐标 16,88）
        Vector2 ThermalPointPage(int cab, int point)
        {
            string[] imgKeys = { "int_bus", "int_cap", "int_rear" };
            var fit = FitRect(LoadSprite(imgKeys[cab]), 20f, 112f, 850f, 674f);
            Vector2 n = point == DustPointIndex ? DustAnchor : ThermalAnchors[cab, point];
            return new Vector2(16f + fit.x + n.x * fit.w, 88f + fit.y + n.y * fit.h);
        }

        void BuildThermalBar(Transform bar)
        {
            // 红外测温仪（可拖拽扫描，也可点击自动扫描下一个测点）
            var scanCard = PanelButton(bar, "测温仪", 20f, 6f, 160f, 92f, new Color(0.10f, 0.26f, 0.34f, 0.95f), TapScanner);
            SpriteImg(scanCard.transform, "图标", "tool_ir", 48f, 4f, 64f, 64f);
            Label(scanCard.transform, "名称", "红外测温仪", 0f, 66f, 160f, 24f, 20, UiInk, TextAnchor.MiddleCenter, true);
            MakeDraggable(scanCard, "tool_ir", 96f, 96f,
                p =>
                {
                    if (!thermalImaging) ToggleThermalImaging();
                    ScanThermalAt(p);
                },
                p =>
                {
                    if (!thermalImaging) ToggleThermalImaging();
                    ScanThermalAt(p);
                },
                () => { if (!thermalImaging) ToggleThermalImaging(); });

            // 标示牌（可拖拽挂牌，也可点击拿起后再点目标挂牌）
            var hotCard = PanelButton(bar, "发热点牌", 192f, 6f, 160f, 92f, UiPanelSoft, () => PickThermalTag("hot"));
            SpriteImg(hotCard.transform, "图标", "tag_hot", 52f, 4f, 56f, 64f);
            Label(hotCard.transform, "名称", "发热点牌", 0f, 66f, 160f, 24f, 20, UiInk, TextAnchor.MiddleCenter, true);
            MakeDraggable(hotCard, "tag_hot", 84f, 96f, p => DropThermalTag(p, "hot"));

            var dustCard = PanelButton(bar, "积灰牌", 364f, 6f, 160f, 92f, UiPanelSoft, () => PickThermalTag("dust"));
            SpriteImg(dustCard.transform, "图标", "tag_dust", 52f, 4f, 56f, 64f);
            Label(dustCard.transform, "名称", "此处积灰牌", 0f, 66f, 160f, 24f, 20, UiInk, TextAnchor.MiddleCenter, true);
            MakeDraggable(dustCard, "tag_dust", 84f, 96f, p => DropThermalTag(p, "dust"));
            bool hotTagged = GetPointTag(HotCab, HotPoint) == "hot";
            bool dustTagged = GetPointTag(HotCab, DustPointIndex) == "dust";
            bool hotMeasured = measuredThermalPoints.Contains(HotCab * 16 + HotPoint);
            string opHint;
            if (!thermalImaging || (!hotMeasured && !hotTagged))
                opHint = "① 点击测温仪开启热成像\n② 在柜内图上点击/拖动扫描，找出异常发热点并挂牌";
            else if (!hotTagged)
                opHint = "① 把“发热点”牌拖到柜内红色发热点上\n② 或先点“发热点”牌，再点红色发热点靶标";
            else if (!dustTagged && !InspectionAllDone())
                opHint = uiDustFound ? "把“此处积灰”牌拖到柜内积灰点上\n（或先点“此处积灰”牌，再点积灰靶标）" : "继续用测温仪扫描柜内隔板，找出积灰处并挂牌";
            else
                opHint = "巡视项目已完成\n点击右侧“完成巡视 · 进入停电操作”";
            Label(bar, "操作提示", opHint, 556f, 0f, 760f, 104f, 21, UiMuted, TextAnchor.MiddleLeft);

            // 引导：挂牌阶段直接圈出柜内目标靶标（与围栏挂牌页一致），不再圈底部牌卡
            if (tagToolActive && selectedTagId == "hot" && thermalCab == HotCab)
            {
                Vector2 hp = ThermalPointPage(HotCab, HotPoint);
                GuideAt(hp.x, hp.y, 60f, 0);
            }
            else if (tagToolActive && selectedTagId == "dust" && thermalCab == HotCab)
            {
                Vector2 dp = ThermalPointPage(HotCab, DustPointIndex);
                GuideAt(dp.x, dp.y, 60f, 0);
            }
            else if (!hotTagged && thermalCab != HotCab)
                Guide(thermalCabTabs[HotCab], 8f, 0);
            else if (!hotTagged && !hotMeasured)
                Guide(scanCard.rectTransform, 8f, 0);
            else if (!hotTagged)
            {
                Vector2 hp = ThermalPointPage(HotCab, HotPoint);
                GuideAt(hp.x, hp.y, 60f, 0);
            }
            else if (!dustTagged && !InspectionAllDone())
            {
                if (!uiDustFound) Guide(scanCard.rectTransform, 8f, 0);
                else
                {
                    Vector2 dp = ThermalPointPage(HotCab, DustPointIndex);
                    GuideAt(dp.x, dp.y, 60f, 0);
                }
            }
        }

        void TapScanner()
        {
            if (phase != LevelPhase.Inspect) return;
            if (!thermalImaging)
            {
                ToggleThermalImaging();
                ShowToast("热成像已开启：在柜内图上点击或拖动红外测温仪扫描测点。", ToastKind.Info, 3f);
            }
            else
            {
                ShowToast("在柜内图上点击或拖动，扫描发现异常发热点与积灰处。", ToastKind.Info, 2.6f);
            }
        }

        void PickThermalTag(string tag)
        {
            if (phase != LevelPhase.Inspect) return;
            if (thermalCab != HotCab)
            {
                Sfx(clipBad, 0.9f);
                ShowToast("请先切换到补偿柜，再选择标示牌。", ToastKind.Warn, 2.6f);
                return;
            }
            SelectTagTool(tag);
            Sfx(clipGood, 0.7f);
        }

        void ScanThermalAt(Vector2 p)
        {
            if (phase != LevelPhase.Inspect) return;
            // 扫描范围限制在柜内图内
            for (int pt = 0; pt < 4; pt++)
            {
                if (measuredThermalPoints.Contains(thermalCab * 16 + pt)) continue;
                Vector2 pos = ThermalPointPage(thermalCab, pt);
                if (Vector2.Distance(p, pos) < 96f)
                {
                    ClickThermalPoint(thermalCab, pt);
                    float t = ThermalTemps[thermalCab, pt];
                    bool hot = t > 80f;
                    Burst(pos.x, pos.y, hot ? 2 : 0);
                    break;
                }
            }
            // 补偿柜：扫描到积灰处才标记发现
            if (thermalCab == HotCab && !uiDustFound)
            {
                Vector2 dpos = ThermalPointPage(HotCab, DustPointIndex);
                if (Vector2.Distance(p, dpos) < 96f)
                {
                    uiDustFound = true;
                    Sfx(clipGood, 0.8f);
                    Burst(dpos.x, dpos.y, 2);
                    ShowToast("发现柜内隔板有明显积灰！已标记积灰位置，可挂‘此处积灰’标示牌。", ToastKind.Warn, 3.4f);
                    RefreshAll();
                }
            }
        }

        void DropThermalTag(Vector2 p, string tag)
        {
            if (phase != LevelPhase.Inspect) { Sfx(clipClick, 0.4f); return; }
            if (thermalCab != HotCab)
            {
                Sfx(clipBad, 0.9f);
                Burst(p.x, p.y, 1);
                return;
            }
            if (tag == "hot")
            {
                Vector2 pos = ThermalPointPage(HotCab, HotPoint);
                if (Vector2.Distance(p, pos) < 96f)
                {
                    SelectTagTool("hot");
                    ClickThermalPoint(HotCab, HotPoint);
                    if (GetPointTag(HotCab, HotPoint) == "hot")
                    {
                        FlyIcon("tag_hot", p, new Vector2(pos.x, pos.y - 50f), 76f, 0.28f, 0.85f, () => Burst(pos.x, pos.y - 60f, 0));
                    }
                    else
                    {
                        Sfx(clipBad, 0.9f);
                        Burst(p.x, p.y, 1);
                    }
                }
                else
                {
                    Sfx(clipBad, 0.9f);
                    Burst(p.x, p.y, 1);
                }
            }
            else
            {
                Vector2 pos = ThermalPointPage(HotCab, DustPointIndex);
                if (Vector2.Distance(p, pos) < 96f)
                {
                    SelectTagTool("dust");
                    ClickThermalPoint(HotCab, DustPointIndex);
                    if (GetPointTag(HotCab, DustPointIndex) == "dust")
                    {
                        FlyIcon("tag_dust", p, new Vector2(pos.x, pos.y - 50f), 76f, 0.28f, 0.85f, () => Burst(pos.x, pos.y - 60f, 0));
                    }
                    else
                    {
                        Sfx(clipBad, 0.9f);
                        Burst(p.x, p.y, 1);
                    }
                }
                else
                {
                    Sfx(clipBad, 0.9f);
                    Burst(p.x, p.y, 1);
                }
            }
        }

        // ------------------------------------------------------------ 小游戏通关页（无分数）

        void BuildDonePage()
        {
            var card = PanelBox(pageRoot, "通关面板", 360f, 110f, 1200f, 860f, UiPanel);
            var big = CircleBox(card.transform, "完成", 600f, 250f, 220f, UiGood);
            var ck = SpriteImg(big.transform, "勾", "ui_check", 52f, 52f, 116f, 116f);
            ck.color = Color.white;

            // 6 个关卡图标全部点亮
            for (int i = 0; i < PhaseIcons.Length; i++)
            {
                var chip = PanelBox(card.transform, "关卡" + i, 216f + i * 134f, 430f, 104f, 104f, new Color(0.09f, 0.26f, 0.20f, 0.95f), true);
                var ic = SpriteImg(chip.transform, "图标", PhaseIcons[i], 28f, 28f, 48f, 48f);
                ic.color = UiGood;
                CheckBadge(chip.transform, 90f, 12f, 32f, true);
                if (i < PhaseIcons.Length - 1)
                {
                    var ar = SpriteImg(card.transform, "箭头" + i, "ui_next", 324f + i * 134f, 468f, 28f, 28f);
                    ar.color = UiGood;
                }
            }

            // 装饰星星
            SpriteImg(card.transform, "星1", "ui_star", 170f, 110f, 54f, 54f).color = UiWarn;
            SpriteImg(card.transform, "星2", "ui_star", 960f, 96f, 46f, 46f).color = UiWarn;
            SpriteImg(card.transform, "星3", "ui_star", 1010f, 420f, 38f, 38f).color = UiAccentLight;

            Label(card.transform, "标题", "实训通关", 300f, 372f, 600f, 60f, 40, UiInk, TextAnchor.MiddleCenter, true);
            Label(card.transform, "副标题", "六个关卡全部完成，配电柜运行维护实操结束", 200f, 548f, 800f, 44f, 24, UiMuted, TextAnchor.MiddleCenter);
            var retry = PanelButton(card.transform, "重玩", 310f, 640f, 250f, 96f, UiAccent, () => ResetLevel(true), true);
            var rIc = SpriteImg(retry.transform, "图标", "ui_restart", 34f, 24f, 46f, 46f);
            rIc.color = Color.white;
            Label(retry.transform, "文字", "再玩一次", 92f, 0f, 140f, 96f, 28, Color.white, TextAnchor.MiddleLeft, true);
            var exit = PanelButton(card.transform, "返回选关", 640f, 640f, 250f, 96f, UiGood, () => LevelExit.ToLevelSelect(), true);
            var eIc = SpriteImg(exit.transform, "图标", "ui_exit", 34f, 24f, 46f, 46f);
            eIc.color = Color.white;
            Label(exit.transform, "文字", "返回选关", 92f, 0f, 140f, 96f, 28, Color.white, TextAnchor.MiddleLeft, true);
        }
    }
}
