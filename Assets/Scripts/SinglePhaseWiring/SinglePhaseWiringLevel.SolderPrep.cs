using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SinglePhaseWiring
{
    /// <summary>
    /// 导线接头制作（锡焊）：
    /// 左右各放一根导线 → 剥线钳剥开两端绝缘皮 → 拖动铜芯绞合 → 电烙铁按住涂抹上锡。
    /// 完成后才能点「检查接线」。
    /// </summary>
    public partial class SinglePhaseWiringLevel
    {
        const float PrepWireY = 30f;
        const float PrepUnstrippedEnd = 60f;
        const float PrepStrippedEnd = 150f;
        const float PrepCopperLen = 90f;
        const float PrepTwistOffset = 55f;
        const int PrepSolderSegments = 22;
        const float PrepSolderHalfSpan = 90f;

        static readonly string[] PrepStepTexts = { "① 剥线", "② 绞合", "③ 上锡" };

        readonly List<Image> prepEntryBgs = new List<Image>();
        readonly List<Text> prepEntryTexts = new List<Text>();

        bool prepDone;
        bool prepOpen;
        bool prepLeftStripped, prepRightStripped, prepTwisted, prepSoldered;
        int prepTool;              // 0 无 / 1 剥线钳 / 2 电烙铁
        bool prepDragging;
        int prepDragSide;          // -1 左导线 / 1 右导线
        float prepDragStartX;
        float prepDragStartOffset;
        float prepLeftOffset, prepRightOffset;
        float prepSolderProgress;
        float prepCloseTimer;

        // 动画状态
        float prepOpenAnim;
        float prepLeftStripAnim, prepRightStripAnim;
        float prepTwistAnim, prepTwistStartL, prepTwistStartR;
        float prepDoneShine;
        float prepSnipAnim;
        Vector2 prepSnipPos;
        Vector2 prepStripperPos, prepIronPos;
        bool prepCursorInit;

        RectTransform prepOverlay, prepCard, prepStage;
        Image prepDim;
        CanvasGroup prepCardGroup;
        Text prepHintText;
        RawImage prepStripperCursor, prepIronCursor;
        Texture2D prepStripperTex, prepIronTex;
        Sprite prepTwistSprite, prepSolderSprite, prepSoftSprite;
        RectTransform prepLeftWire, prepRightWire;
        Image prepLeftIns, prepRightIns, prepLeftCopper, prepRightCopper;
        Image prepLeftSleeve, prepRightSleeve;
        Image prepBraidImg;
        readonly Image[] prepSolderBeads = new Image[PrepSolderSegments];
        readonly float[] prepSolderCover = new float[PrepSolderSegments];
        Image prepSolderShine;
        Image prepHeatGlow;
        Image prepSnipFlash;
        readonly Image[] prepSmoke = new Image[3];
        Image prepLeftHalo, prepRightHalo, prepJointHalo;
        Image prepStripperBtnBg, prepIronBtnBg;
        Text prepStripperBtnText, prepIronBtnText;
        readonly Image[] prepStepChips = new Image[3];
        readonly Text[] prepStepChipTexts = new Text[3];

        // ---------------------------------------------------------------- 入口/关闭

        void OpenPrep()
        {
            if (success) return;
            if (prepOverlay == null) BuildPrepOverlay();
            prepOpen = true;
            prepOverlay.gameObject.SetActive(true);
            prepOverlay.SetAsLastSibling();
            CloseAllDrawers();
            if (screwMode)
            {
                screwMode = false;
                UpdateScrewButton();
            }
            wireStart = null;
            HidePreview();
            if (cursorRig != null) cursorRig.enabled = false;
            prepCloseTimer = 0f;
            prepOpenAnim = 0f;
            prepSnipAnim = 0f;
            prepCursorInit = false;
            if (prepCard != null) prepCard.localScale = Vector3.one * 0.92f;
            if (prepCardGroup != null) prepCardGroup.alpha = 0f;
            if (prepDim != null)
            {
                var dc = prepDim.color;
                dc.a = 0f;
                prepDim.color = dc;
            }
            UpdatePrepVisuals();
            UpdatePrepCursor(PointerCompat.Screen, 0.016f);
        }

        void ClosePrep()
        {
            if (!prepOpen) return;
            prepOpen = false;
            prepDragging = false;
            prepCloseTimer = 0f;
            if (prepOverlay != null) prepOverlay.gameObject.SetActive(false);
            if (!success)
                ShowStatus(prepDone
                    ? "接头制作完成 · 继续接线：先点「螺丝刀」拧松端子螺钉"
                    : "已返回接线 · 可随时再点「制作接头」继续制作导线接头", InfoBg, 3.2f);
            UpdateTaskHint();
            UpdatePrepEntryButtons();
        }

        void ResetPrep()
        {
            prepDone = false;
            prepLeftStripped = prepRightStripped = prepTwisted = prepSoldered = false;
            prepTool = 0;
            prepDragging = false;
            prepDragSide = 0;
            prepDragStartX = prepDragStartOffset = 0f;
            prepLeftOffset = prepRightOffset = 0f;
            prepSolderProgress = 0f;
            for (int i = 0; i < prepSolderCover.Length; i++) prepSolderCover[i] = 0f;
            prepCloseTimer = 0f;
            prepOpenAnim = 1f;
            prepLeftStripAnim = prepRightStripAnim = 0f;
            prepTwistAnim = 0f;
            prepDoneShine = 0f;
            prepSnipAnim = 0f;
            prepCursorInit = false;
            prepOpen = false;
            if (prepOverlay != null) prepOverlay.gameObject.SetActive(false);
            if (prepStage != null) UpdatePrepVisuals();
            UpdatePrepEntryButtons();
        }

        void UpdatePrepEntryButtons()
        {
            for (int i = 0; i < prepEntryBgs.Count; i++)
            {
                if (prepEntryBgs[i] == null) continue;
                prepEntryBgs[i].color = prepDone ? Hex("#ECFDF3") : Hex("#F2F5F9");
            }
            for (int i = 0; i < prepEntryTexts.Count; i++)
            {
                if (prepEntryTexts[i] == null) continue;
                prepEntryTexts[i].text = prepDone ? "接头已完成" : "制作接头";
                prepEntryTexts[i].color = prepDone ? SuccessGreen : Hex("#1F2A37");
            }
        }

        // ---------------------------------------------------------------- 构建界面

        void BuildPrepOverlay()
        {
            prepTwistSprite = BuildTwistedCopperSprite();
            prepSolderSprite = BuildSolderBeadSprite();
            prepSoftSprite = BuildSoftCircleSprite(64);

            prepOverlay = MakeNode(canvas.transform, "接头制作层", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(1920f, 1080f));
            prepOverlay.anchorMin = Vector2.zero;
            prepOverlay.anchorMax = Vector2.one;
            prepOverlay.offsetMin = Vector2.zero;
            prepOverlay.offsetMax = Vector2.zero;
            prepDim = prepOverlay.gameObject.AddComponent<Image>();
            prepDim.color = new Color(0.04f, 0.07f, 0.11f, 0.55f);
            prepDim.raycastTarget = true;

            prepCard = MakeCard(prepOverlay, "接头制作卡", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(1000f, 660f), new Color(1f, 1f, 1f, 0.99f));
            prepCardGroup = prepCard.gameObject.AddComponent<CanvasGroup>();
            prepCardGroup.alpha = 1f;

            MakeLabel(prepCard, "标题", "制作导线接头 · 锡焊", 30, DarkText, TextAnchor.MiddleLeft, true,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -18f), new Vector2(520f, 40f));
            MakeLabel(prepCard, "副标题", "两根导线：剥皮 → 铜芯绞合 → 上锡", 17, Hex("#667085"), TextAnchor.MiddleLeft, false,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -56f), new Vector2(560f, 26f));
            MakeButtonSized(prepCard, "返回接线按钮", "返回接线", new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-24f, -18f), new Vector2(150f, 46f), Hex("#EEF2F7"), Hex("#334155"), ClosePrep, 20);

            prepHintText = MakeLabel(prepCard, "当前提示", "", 22, Hex("#1F2A37"), TextAnchor.MiddleLeft, true,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -94f), new Vector2(944f, 34f));

            prepStage = MakeNode(prepCard, "接头工作台", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -6f), new Vector2(900f, 340f));
            var stageBg = prepStage.gameObject.AddComponent<Image>();
            stageBg.sprite = uiRowSprite;
            stageBg.type = Image.Type.Sliced;
            stageBg.color = Hex("#F6F8FB");
            stageBg.raycastTarget = false;

            // 电烙铁加热光晕（在导线下方）
            prepHeatGlow = MakeImage(prepStage, "加热光晕", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, PrepWireY), new Vector2(170f, 170f), new Color(1f, 0.55f, 0.12f, 0.3f));
            prepHeatGlow.sprite = prepSoftSprite;
            prepHeatGlow.type = Image.Type.Simple;
            prepHeatGlow.gameObject.SetActive(false);

            // 左右两根导线
            prepLeftWire = MakeNode(prepStage, "左导线", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, PrepWireY), new Vector2(0f, 0f));
            prepLeftIns = MakeImage(prepLeftWire, "绝缘皮", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-230f, 0f), new Vector2(340f, 34f), Hex("#E0352C"), true);
            prepLeftCopper = MakeImage(prepLeftWire, "铜芯", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-105f, 0f), new Vector2(PrepCopperLen, 24f), Hex("#D48A3C"), true);

            prepRightWire = MakeNode(prepStage, "右导线", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, PrepWireY), new Vector2(0f, 0f));
            prepRightIns = MakeImage(prepRightWire, "绝缘皮", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(230f, 0f), new Vector2(340f, 34f), Hex("#E0352C"), true);
            prepRightCopper = MakeImage(prepRightWire, "铜芯", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(105f, 0f), new Vector2(PrepCopperLen, 24f), Hex("#D48A3C"), true);

            // 剥下来的绝缘皮套（动画用）
            prepLeftSleeve = MakeImage(prepStage, "左剥下的绝缘皮", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-60f, PrepWireY), new Vector2(44f, 34f), Hex("#E0352C"), true);
            prepLeftSleeve.gameObject.SetActive(false);
            prepRightSleeve = MakeImage(prepStage, "右剥下的绝缘皮", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(60f, PrepWireY), new Vector2(44f, 34f), Hex("#E0352C"), true);
            prepRightSleeve.gameObject.SetActive(false);

            // 绞合后的铜丝束（程序化编织纹理）
            prepBraidImg = MakeImage(prepStage, "绞合铜芯", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, PrepWireY), new Vector2(196f, 38f), Color.white);
            prepBraidImg.sprite = prepTwistSprite;
            prepBraidImg.type = Image.Type.Simple;
            prepBraidImg.gameObject.SetActive(false);

            // 上锡后的锡层：沿接头排布的一串锡珠，随电烙铁拖动逐段镀上
            for (int i = 0; i < PrepSolderSegments; i++)
            {
                float x = Mathf.Lerp(-PrepSolderHalfSpan, PrepSolderHalfSpan, i / (float)(PrepSolderSegments - 1));
                var bead = MakeImage(prepStage, "锡层" + i, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(x, PrepWireY), new Vector2(34f, 34f), Color.white);
                bead.sprite = prepSolderSprite;
                bead.type = Image.Type.Simple;
                bead.gameObject.SetActive(false);
                prepSolderBeads[i] = bead;
            }
            prepSolderShine = MakeImage(prepStage, "锡层高光", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, PrepWireY + 6f), new Vector2(0f, 10f), new Color(1f, 1f, 1f, 0.85f));
            prepSolderShine.sprite = prepSoftSprite;
            prepSolderShine.type = Image.Type.Simple;
            prepSolderShine.gameObject.SetActive(false);

            // 上锡时的松香烟
            for (int i = 0; i < prepSmoke.Length; i++)
            {
                prepSmoke[i] = MakeImage(prepStage, "松香烟" + i, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(0f, PrepWireY), new Vector2(24f, 24f), new Color(0.82f, 0.85f, 0.9f, 0f));
                prepSmoke[i].sprite = prepSoftSprite;
                prepSmoke[i].type = Image.Type.Simple;
                prepSmoke[i].gameObject.SetActive(false);
            }

            prepSnipFlash = MakeImage(prepStage, "剥线闪光", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, PrepWireY), new Vector2(30f, 30f), new Color(1f, 0.86f, 0.35f, 0f));
            prepSnipFlash.sprite = prepSoftSprite;
            prepSnipFlash.type = Image.Type.Simple;
            prepSnipFlash.gameObject.SetActive(false);

            // 操作位置提示圈
            prepLeftHalo = MakeHalo("左端提示", 80f);
            prepRightHalo = MakeHalo("右端提示", 80f);
            prepJointHalo = MakeHalo("接头提示", 160f);

            // 工具光标
            prepStripperTex = Resources.Load<Texture2D>("PowerBox/pliers_stripper");
            prepIronTex = Resources.Load<Texture2D>("SinglePhaseWiring/soldering_iron");
            prepStripperCursor = MakeRawCursor("剥线钳光标", prepStripperTex, new Vector2(0.143f, 0.511f), new Vector2(360f, 238f));
            prepIronCursor = MakeRawCursor("电烙铁光标", prepIronTex, new Vector2(0.03f, 0.20f), new Vector2(480f, 352f));

            // 底部工具按钮
            var b1 = MakeButtonSized(prepCard, "剥线钳按钮", "剥线钳", new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(28f, 26f), new Vector2(180f, 56f), Hex("#F2F5F9"), Hex("#1F2A37"), () => TogglePrepTool(1), 21);
            prepStripperBtnBg = b1.GetComponent<Image>();
            prepStripperBtnText = b1.Find("文字").GetComponent<Text>();
            var b2 = MakeButtonSized(prepCard, "电烙铁按钮", "电烙铁 · 上锡", new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(220f, 26f), new Vector2(210f, 56f), Hex("#F2F5F9"), Hex("#1F2A37"), () => TogglePrepTool(2), 21);
            prepIronBtnBg = b2.GetComponent<Image>();
            prepIronBtnText = b2.Find("文字").GetComponent<Text>();

            // 底部步骤条
            for (int i = 0; i < PrepStepTexts.Length; i++)
            {
                var chipRt = MakeNode(prepCard, "接头步骤" + i, new Vector2(0f, 0f), new Vector2(0f, 0f),
                    new Vector2(502f + i * 160f, 32f), new Vector2(150f, 44f));
                var chipImg = chipRt.gameObject.AddComponent<Image>();
                chipImg.sprite = uiPillSprite;
                chipImg.type = Image.Type.Sliced;
                chipImg.color = Hex("#F2F5F9");
                chipImg.raycastTarget = false;
                prepStepChips[i] = chipImg;
                prepStepChipTexts[i] = MakeLabel(chipRt, "文字", PrepStepTexts[i], 17, Hex("#667085"), TextAnchor.MiddleCenter, false,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150f, 44f));
            }

            prepOverlay.gameObject.SetActive(false);
            UpdatePrepEntryButtons();
        }

        Image MakeHalo(string name, float size)
        {
            var img = MakeImage(prepStage, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, PrepWireY), new Vector2(size, size), new Color(0.15f, 0.38f, 0.92f, 0.95f));
            img.sprite = ringSprite;
            img.type = Image.Type.Simple;
            return img;
        }

        RawImage MakeRawCursor(string name, Texture2D tex, Vector2 pivot, Vector2 size)
        {
            var rt = MakeNode(prepStage, name, new Vector2(0.5f, 0.5f), pivot, Vector2.zero, size);
            var raw = rt.gameObject.AddComponent<RawImage>();
            raw.texture = tex;
            raw.color = tex != null ? Color.white : new Color(1f, 1f, 1f, 0f);
            raw.raycastTarget = false;
            rt.gameObject.SetActive(false);
            return raw;
        }

        // ---------------------------------------------------------------- 程序化贴图

        static Sprite MakeSpriteFromTexture(Texture2D tex, string name)
        {
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.Apply();
            var sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            sp.name = name;
            return sp;
        }

        /// <summary>绞合铜丝束：圆角端 + 斜向编织纹 + 高光</summary>
        static Sprite BuildTwistedCopperSprite()
        {
            const int w = 256, h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color32[w * h];
            Color dark = Hex("#7E3F14");
            Color mid = Hex("#C47730");
            Color light = Hex("#EAB06A");
            float half = h * 0.5f;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float v = y / (h - 1f);
                    float dx = Mathf.Min(x, w - 1 - x);
                    float dy = Mathf.Abs(y - (h - 1) * 0.5f);
                    float alpha = 1f;
                    if (dx < half)
                    {
                        float dist = Vector2.Distance(new Vector2(dx, dy), new Vector2(half, 0f));
                        alpha = Mathf.Clamp01(half - dist + 0.5f);
                    }
                    if (alpha <= 0.001f) { px[y * w + x] = new Color32(0, 0, 0, 0); continue; }

                    // 斜向编织纹：两组交错的螺旋线
                    float phase = x * 0.20f + (v - 0.5f) * 5.2f;
                    float ridge = Mathf.Sin(phase);
                    float ridge2 = Mathf.Sin(x * 0.20f - (v - 0.5f) * 5.2f);
                    float strand = Mathf.Max(ridge, ridge2);
                    float t = Mathf.Clamp01(0.5f + 0.5f * strand);
                    Color c = Color.Lerp(dark, mid, Mathf.SmoothStep(0f, 1f, t * 0.85f + 0.1f));
                    if (strand > 0.55f) c = Color.Lerp(c, light, (strand - 0.55f) / 0.45f * 0.55f);
                    // 顶部高光 + 底部阴影
                    float topHi = Mathf.Exp(-Mathf.Pow((v - 0.30f) / 0.16f, 2f));
                    c = Color.Lerp(c, Color.white, topHi * 0.16f);
                    c = Color.Lerp(c, Color.black, Mathf.Clamp01((0.25f - v) / 0.25f) * 0.28f);
                    // 两端压扁暗边
                    float endShade = Mathf.Clamp01(1f - dx / 10f);
                    c = Color.Lerp(c, dark * 0.8f, endShade * 0.55f);
                    c.a = alpha;
                    px[y * w + x] = c;
                }
            }
            tex.SetPixels32(px);
            return MakeSpriteFromTexture(tex, "TwistedCopper");
        }

        /// <summary>单颗焊锡珠：椭圆锡珠 + 金属纵向渐变 + 镜面高光，叠在一起形成连续锡层</summary>
        static Sprite BuildSolderBeadSprite()
        {
            const int size = 96;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color32[size * size];
            Color edge = Hex("#7C8693");
            Color body = Hex("#C3CAD3");
            Color bright = Hex("#F6F8FB");
            float c = (size - 1) * 0.5f;
            float rx = size * 0.47f;
            float ry = size * 0.40f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - c) / rx;
                    float ny = (y - c) / ry;
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    float alpha = Mathf.Clamp01((1f - d) * 5f);
                    if (alpha <= 0.001f) { px[y * size + x] = new Color32(0, 0, 0, 0); continue; }
                    float v = Mathf.Clamp01((ny + 1f) * 0.5f);
                    float shade = Mathf.Sin(v * Mathf.PI);
                    Color col = Color.Lerp(edge, body, Mathf.SmoothStep(0f, 1f, shade));
                    // 高光偏上，稍微偏左，像锡面反光
                    float spec = Mathf.Exp(-(Mathf.Pow((nx + 0.18f) / 0.42f, 2f) + Mathf.Pow((ny - 0.38f) / 0.30f, 2f)) * 2.2f);
                    col = Color.Lerp(col, bright, Mathf.Clamp01(spec * 0.95f));
                    // 边缘压暗一点，叠起来有锡堆的颗粒感
                    float rim = Mathf.Clamp01((d - 0.72f) / 0.28f);
                    col = Color.Lerp(col, edge * 0.78f, rim * 0.45f);
                    col.a = alpha;
                    px[y * size + x] = col;
                }
            }
            tex.SetPixels32(px);
            return MakeSpriteFromTexture(tex, "SolderBead");
        }

        static Sprite BuildSoftCircleSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color32[size * size];
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c)) / c;
                    float a = Mathf.SmoothStep(1f, 0f, Mathf.Clamp01(d));
                    a *= a;
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels32(px);
            return MakeSpriteFromTexture(tex, "SoftCircle");
        }

        // ---------------------------------------------------------------- 每帧更新

        void UpdatePrep(Vector2 sp, float dt)
        {
            if (!prepOpen) return;

            if (prepOpenAnim < 1f)
            {
                prepOpenAnim = Mathf.Min(1f, prepOpenAnim + dt / 0.20f);
                float e = 1f - Mathf.Pow(1f - prepOpenAnim, 3f);
                if (prepCard != null) prepCard.localScale = Vector3.one * Mathf.Lerp(0.92f, 1f, e);
                if (prepCardGroup != null) prepCardGroup.alpha = e;
                if (prepDim != null)
                {
                    var dc = prepDim.color;
                    dc.a = 0.55f * e;
                    prepDim.color = dc;
                }
            }

            UpdatePrepCursor(sp, dt);

            float pulse = 1f + 0.07f * Mathf.Sin(Time.unscaledTime * 5f);
            if (prepLeftHalo != null && prepLeftHalo.gameObject.activeSelf)
                prepLeftHalo.rectTransform.localScale = Vector3.one * pulse;
            if (prepRightHalo != null && prepRightHalo.gameObject.activeSelf)
                prepRightHalo.rectTransform.localScale = Vector3.one * pulse;
            if (prepJointHalo != null && prepJointHalo.gameObject.activeSelf)
                prepJointHalo.rectTransform.localScale = Vector3.one * pulse;

            if (prepCloseTimer > 0f)
            {
                prepCloseTimer -= dt;
                if (prepCloseTimer <= 0f) ClosePrep();
            }

            bool needVisual = false;

            if (prepSnipAnim > 0f && prepSnipAnim < 1f)
            {
                prepSnipAnim = Mathf.Min(1f, prepSnipAnim + dt / 0.38f);
                needVisual = true;
            }

            if (prepLeftStripped && prepLeftStripAnim < 1f)
            {
                prepLeftStripAnim = Mathf.Min(1f, prepLeftStripAnim + dt / 0.34f);
                needVisual = true;
            }
            if (prepRightStripped && prepRightStripAnim < 1f)
            {
                prepRightStripAnim = Mathf.Min(1f, prepRightStripAnim + dt / 0.34f);
                needVisual = true;
            }

            if (prepTwisted && prepTwistAnim < 1f)
            {
                prepTwistAnim = Mathf.Min(1f, prepTwistAnim + dt / 0.42f);
                float e = Mathf.SmoothStep(0f, 1f, prepTwistAnim);
                prepLeftOffset = Mathf.Lerp(prepTwistStartL, PrepTwistOffset, e);
                prepRightOffset = Mathf.Lerp(prepTwistStartR, PrepTwistOffset, e);
                needVisual = true;
            }

            // 电烙铁：按住并沿铜芯拖动，烙铁头经过的地方慢慢镀上锡
            bool heating = prepTwisted && prepTwistAnim >= 1f && !prepSoldered && !prepDone && prepTool == 2;
            bool overJoint = false;
            Vector2 lpNow;
            bool hasLp = TryPrepStageLocal(sp, out lpNow);
            float heatX = hasLp ? Mathf.Clamp(lpNow.x, -PrepSolderHalfSpan, PrepSolderHalfSpan) : 0f;
            if (heating && PointerCompat.Held && hasLp &&
                Mathf.Abs(lpNow.x) <= 95f && Mathf.Abs(lpNow.y - PrepWireY) <= 65f)
            {
                overJoint = true;
                if (ApplyPrepSolder(lpNow, dt)) needVisual = true;
            }

            if (prepSoldered && prepDoneShine < 1f)
            {
                prepDoneShine = Mathf.Min(1f, prepDoneShine + dt / 0.55f);
                needVisual = true;
            }

            UpdatePrepFx(heating, overJoint, heatX);

            if (needVisual) UpdatePrepVisuals();
        }

        /// <summary>电烙铁在接头某一点停留/划过 dt 秒：只给烙铁头附近的一小段镀锡，返回是否有变化</summary>
        bool ApplyPrepSolder(Vector2 lp, float dt)
        {
            if (prepSoldered) return false;
            float x = Mathf.Clamp(lp.x, -PrepSolderHalfSpan, PrepSolderHalfSpan);
            float t = Mathf.InverseLerp(-PrepSolderHalfSpan, PrepSolderHalfSpan, x) * (PrepSolderSegments - 1);
            bool changed = false;
            for (int i = 0; i < PrepSolderSegments; i++)
            {
                float w = Mathf.Clamp01(1f - Mathf.Abs(i - t) / 2.4f);
                if (w <= 0f || prepSolderCover[i] >= 1f) continue;
                prepSolderCover[i] = Mathf.Min(1f, prepSolderCover[i] + dt * 4.2f * (0.55f + 0.45f * w) * w);
                changed = true;
            }
            if (!changed) return false;
            float sum = 0f;
            int coated = 0;
            for (int i = 0; i < PrepSolderSegments; i++)
            {
                sum += prepSolderCover[i];
                if (prepSolderCover[i] >= 0.9f) coated++;
            }
            prepSolderProgress = sum / PrepSolderSegments;
            if (coated >= PrepSolderSegments - 1) CompletePrepSolder();
            return true;
        }

        void UpdatePrepFx(bool heating, bool overJoint, float heatX)
        {
            if (prepSnipFlash != null)
            {
                bool showFlash = prepSnipAnim > 0f && prepSnipAnim < 1f;
                if (prepSnipFlash.gameObject.activeSelf != showFlash) prepSnipFlash.gameObject.SetActive(showFlash);
                if (showFlash)
                {
                    float a = prepSnipAnim;
                    prepSnipFlash.rectTransform.anchoredPosition = prepSnipPos;
                    float sz = Mathf.Lerp(26f, 86f, a);
                    prepSnipFlash.rectTransform.sizeDelta = new Vector2(sz, sz);
                    var fc = prepSnipFlash.color;
                    fc.a = (1f - a) * 0.95f;
                    prepSnipFlash.color = fc;
                }
            }

            if (prepHeatGlow != null)
            {
                if (heating)
                {
                    if (!prepHeatGlow.gameObject.activeSelf) prepHeatGlow.gameObject.SetActive(true);
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 9f);
                    float size = 130f + 16f * Mathf.Sin(Time.unscaledTime * 7f);
                    prepHeatGlow.rectTransform.anchoredPosition = new Vector2(heatX, PrepWireY);
                    prepHeatGlow.rectTransform.sizeDelta = new Vector2(size, size);
                    var gc = prepHeatGlow.color;
                    gc.a = (overJoint ? 0.38f : 0.18f) + 0.14f * pulse;
                    prepHeatGlow.color = gc;
                }
                else if (prepHeatGlow.gameObject.activeSelf)
                    prepHeatGlow.gameObject.SetActive(false);
            }

            bool showSmoke = heating && (overJoint || prepSolderProgress > 0.02f);
            for (int i = 0; i < prepSmoke.Length; i++)
            {
                var s = prepSmoke[i];
                if (s == null) continue;
                if (!showSmoke)
                {
                    if (s.gameObject.activeSelf) s.gameObject.SetActive(false);
                    continue;
                }
                if (!s.gameObject.activeSelf) s.gameObject.SetActive(true);
                float t = Mathf.Repeat(Time.unscaledTime * 1.5f + i * 0.37f, 1f);
                float x = heatX + Mathf.Sin(Time.unscaledTime * 2.2f + i * 2.1f) * 14f * t;
                s.rectTransform.anchoredPosition = new Vector2(x, PrepWireY + 22f + 78f * t);
                float sz = Mathf.Lerp(16f, 38f, t);
                s.rectTransform.sizeDelta = new Vector2(sz, sz);
                var sc = s.color;
                sc.a = Mathf.Sin(t * Mathf.PI) * 0.42f;
                s.color = sc;
            }
        }

        void UpdatePrepCursor(Vector2 sp, float dt)
        {
            if (prepStage == null) return;
            Vector2 lp;
            bool inside = RectTransformUtility.ScreenPointToLocalPointInRectangle(prepStage, sp, null, out lp);
            if (!prepCursorInit)
            {
                prepStripperPos = prepIronPos = lp;
                prepCursorInit = true;
            }
            float k = 1f - Mathf.Exp(-dt * 24f);
            prepStripperPos = Vector2.Lerp(prepStripperPos, lp, k);
            prepIronPos = Vector2.Lerp(prepIronPos, lp, k);

            bool snipActive = prepSnipAnim > 0f && prepSnipAnim < 1f;
            bool showStripper = prepOpen && !prepDone && (prepTool == 1 || snipActive);
            bool showIron = prepOpen && prepTool == 2 && !prepDone && !prepSoldered;
            if (prepStripperCursor != null)
            {
                prepStripperCursor.gameObject.SetActive(showStripper);
                if (showStripper && snipActive)
                {
                    // 剥线钳扑到线头上咬一口：锁定线头位置 + 张口→合拢→松开 + 挤压回弹
                    float a = Mathf.Clamp01(prepSnipAnim);
                    prepStripperPos = Vector2.Lerp(prepStripperPos, prepSnipPos, 1f - Mathf.Exp(-dt * 46f));
                    prepStripperCursor.rectTransform.anchoredPosition = prepStripperPos;
                    float tilt = a < 0.32f ? Mathf.Lerp(-18f, 8f, a / 0.32f) : Mathf.Lerp(8f, -6f, (a - 0.32f) / 0.68f);
                    prepStripperCursor.rectTransform.localRotation = Quaternion.Euler(0f, 0f, tilt);
                    float bite = Mathf.Sin(Mathf.Clamp01(a / 0.6f) * Mathf.PI);
                    prepStripperCursor.rectTransform.localScale = new Vector3(1f - 0.10f * bite, 1f + 0.08f * bite, 1f);
                }
                else if (showStripper && inside)
                {
                    prepStripperCursor.rectTransform.localScale = Vector3.one;
                    prepStripperCursor.rectTransform.anchoredPosition = prepStripperPos;
                    prepStripperCursor.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -6f);
                }
            }
            if (prepIronCursor != null)
            {
                prepIronCursor.gameObject.SetActive(showIron);
                if (showIron && inside)
                {
                    Vector2 p = prepIronPos;
                    if (prepTwisted && PointerCompat.Held)
                    {
                        p.x += Mathf.Sin(Time.unscaledTime * 26f) * 5f;
                        p.y += Mathf.Cos(Time.unscaledTime * 22f) * 4f;
                    }
                    prepIronCursor.rectTransform.anchoredPosition = p;
                    prepIronCursor.rectTransform.localRotation = Quaternion.Euler(0f, 0f,
                        prepTwisted && PointerCompat.Held ? Mathf.Sin(Time.unscaledTime * 18f) * 4f : 0f);
                }
            }
        }

        bool TryPrepStageLocal(Vector2 sp, out Vector2 lp)
        {
            lp = Vector2.zero;
            if (prepStage == null) return false;
            if (!RectTransformUtility.RectangleContainsScreenPoint(prepStage, sp, null)) return false;
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(prepStage, sp, null, out lp);
        }

        // ---------------------------------------------------------------- 输入

        void HandlePrepPointer(Vector2 sp)
        {
            Vector2 lp;
            if (!TryPrepStageLocal(sp, out lp)) return;
            if (Mathf.Abs(lp.x) > 450f || Mathf.Abs(lp.y) > 170f) return;

            if (PointerCompat.PressedThisFrame)
            {
                if (prepDone)
                {
                    SetPrepHint("接头已经制作完成，点「返回接线」继续接线");
                    return;
                }
                if (prepTool == 1)
                {
                    TryPrepStripAt(lp);
                    return;
                }
                if (prepTool == 2)
                {
                    if (!prepTwisted)
                    {
                        SetPrepHint("先用剥线钳剥皮并把两根铜芯绞合，再用电烙铁上锡");
                        return;
                    }
                    if (prepSoldered) { SetPrepHint("已经上锡完成，点「返回接线」继续接线"); return; }
                    if (Mathf.Abs(lp.x) > 100f || Mathf.Abs(lp.y - PrepWireY) > 70f)
                    {
                        SetPrepHint("把电烙铁移到中间裸露的铜芯上，按住沿铜芯拖动上锡");
                        return;
                    }
                    StartTaskTimer();
                    return;
                }

                // 没拿工具：按住裸露铜芯拖动绞合
                if (prepLeftStripped && prepRightStripped && !prepTwisted)
                {
                    float lx = -105f + prepLeftOffset;
                    float rx = 105f - prepRightOffset;
                    if (Mathf.Abs(lp.y - PrepWireY) <= 70f && Mathf.Abs(lp.x - lx) <= 85f)
                        BeginPrepDrag(-1, lp.x);
                    else if (Mathf.Abs(lp.y - PrepWireY) <= 70f && Mathf.Abs(lp.x - rx) <= 85f)
                        BeginPrepDrag(1, lp.x);
                    else
                        SetPrepHint("按住裸露的铜芯，把它拖向另一根导线");
                }
                else if (!prepLeftStripped || !prepRightStripped)
                    SetPrepHint("先点下方「剥线钳」，再点击左右两根导线的端头剥皮");
                else if (prepTwisted && !prepSoldered)
                    SetPrepHint("点下方「电烙铁」，再按住中间裸露的铜芯给它上锡");
                return;
            }

            if (PointerCompat.Held)
            {
                if (prepDragging)
                {
                    if (prepDragSide < 0)
                        prepLeftOffset = Mathf.Clamp(prepDragStartOffset + (lp.x - prepDragStartX), 0f, 120f);
                    else
                        prepRightOffset = Mathf.Clamp(prepDragStartOffset - (lp.x - prepDragStartX), 0f, 120f);
                    UpdatePrepVisuals();
                }
                return;
            }

            if (PointerCompat.ReleasedThisFrame && prepDragging)
            {
                prepDragging = false;
                float lx = -105f + prepLeftOffset;
                float rx = 105f - prepRightOffset;
                if (Mathf.Abs(lx - rx) <= 55f || prepLeftOffset >= 95f || prepRightOffset >= 95f)
                    CompletePrepTwist();
                else
                {
                    prepLeftOffset = prepRightOffset = 0f;
                    UpdatePrepVisuals();
                    SetPrepHint("再往中间拖一点，让两根铜芯靠在一起");
                }
            }
        }

        void BeginPrepDrag(int side, float pointerX)
        {
            prepDragging = true;
            prepDragSide = side;
            prepDragStartX = pointerX;
            prepDragStartOffset = side < 0 ? prepLeftOffset : prepRightOffset;
            StartTaskTimer();
            SetPrepHint("把铜芯拖到中间，让两根导线靠在一起绞合");
        }

        void TryPrepStripAt(Vector2 lp)
        {
            float leftEnd = -PrepUnstrippedEnd + prepLeftOffset;
            float rightEnd = PrepUnstrippedEnd - prepRightOffset;
            if (Mathf.Abs(lp.y - PrepWireY) <= 75f)
            {
                if (!prepLeftStripped && Mathf.Abs(lp.x - leftEnd) <= 75f)
                {
                    prepLeftStripped = true;
                    prepLeftStripAnim = 0f;
                    prepSnipPos = new Vector2(leftEnd, PrepWireY);
                    prepSnipAnim = 0.0001f;
                    StartTaskTimer();
                    AfterPrepStrip();
                    return;
                }
                if (!prepRightStripped && Mathf.Abs(lp.x - rightEnd) <= 75f)
                {
                    prepRightStripped = true;
                    prepRightStripAnim = 0f;
                    prepSnipPos = new Vector2(rightEnd, PrepWireY);
                    prepSnipAnim = 0.0001f;
                    StartTaskTimer();
                    AfterPrepStrip();
                    return;
                }
            }
            if (prepLeftStripped && !prepRightStripped)
                SetPrepHint("左端绝缘皮已剥开 · 再用剥线钳点右端");
            else if (prepRightStripped && !prepLeftStripped)
                SetPrepHint("右端绝缘皮已剥开 · 再用剥线钳点左端");
            else
                SetPrepHint("用剥线钳点导线端头（蓝色圆圈的位置）剥开绝缘皮");
        }

        void AfterPrepStrip()
        {
            if (prepLeftStripped && prepRightStripped)
            {
                prepTool = 0;
                UpdatePrepVisuals();
                SetPrepHint("两根导线端头已剥开 · 按住裸露铜芯拖到一起绞合");
            }
            else
            {
                UpdatePrepVisuals();
                SetPrepHint(prepLeftStripped ? "左端绝缘皮已剥开 · 再用剥线钳点右端" : "右端绝缘皮已剥开 · 再用剥线钳点左端");
            }
        }

        void TogglePrepTool(int tool)
        {
            if (prepDone)
            {
                SetPrepHint("接头已经制作完成，点「返回接线」继续接线");
                return;
            }
            prepTool = prepTool == tool ? 0 : tool;
            StartTaskTimer();
            if (prepTool == 1)
                SetPrepHint("剥线钳已拿起 · 点击左右两根导线的端头剥皮");
            else if (prepTool == 2)
            {
                if (!prepTwisted) SetPrepHint("先用剥线钳剥皮并拖动铜芯绞合，再用电烙铁上锡");
                else SetPrepHint("电烙铁已拿起 · 按住并沿裸露铜芯拖动，慢慢镀锡");
            }
            else UpdatePrepHint();
            UpdatePrepVisuals();
        }

        // ---------------------------------------------------------------- 状态推进

        void CompletePrepTwist()
        {
            prepTwisted = true;
            prepDragging = false;
            prepTwistAnim = 0f;
            prepTwistStartL = prepLeftOffset;
            prepTwistStartR = prepRightOffset;
            prepTool = 0;
            UpdatePrepVisuals();
            SetPrepHint("两根导线已绞合 · 点下方「电烙铁」，再按住裸露铜芯上锡");
            ShowStatus("导线铜芯已绞合 · 用电烙铁给裸露铜芯上锡", InfoBg, 2.8f);
        }

        void CompletePrepSolder()
        {
            prepSoldered = true;
            prepDone = true;
            prepSolderProgress = 1f;
            for (int i = 0; i < prepSolderCover.Length; i++) prepSolderCover[i] = 1f;
            prepTwistAnim = 1f;
            prepDoneShine = 0f;
            prepLeftStripAnim = prepRightStripAnim = 1f;
            prepCloseTimer = 2.2f;
            prepTool = 0;
            UpdatePrepVisuals();
            SetPrepHint("接头制作完成：剥线、绞合、上锡全部完成，点「返回接线」继续接线");
            ShowStatus("接头制作完成 · 剥线、绞合、上锡全部完成", SuccessGreen, 3.6f);
            UpdateTaskHint();
            UpdatePrepEntryButtons();
        }

        // ---------------------------------------------------------------- 视觉刷新

        static float EaseOutCubic(float t)
        {
            t = Mathf.Clamp01(t);
            return 1f - Mathf.Pow(1f - t, 3f);
        }

        void UpdatePrepVisuals()
        {
            if (prepStage == null) return;

            float la = prepLeftStripped ? EaseOutCubic(prepLeftStripAnim) : 0f;
            float ra = prepRightStripped ? EaseOutCubic(prepRightStripAnim) : 0f;
            float te = prepTwisted ? Mathf.Clamp01(prepTwistAnim) : 0f;
            float twistEase = Mathf.SmoothStep(0f, 1f, te);

            float recoilL = prepLeftStripped && prepLeftStripAnim < 1f ? -6f * Mathf.Sin(prepLeftStripAnim * Mathf.PI) : 0f;
            float recoilR = prepRightStripped && prepRightStripAnim < 1f ? 6f * Mathf.Sin(prepRightStripAnim * Mathf.PI) : 0f;
            prepLeftWire.anchoredPosition = new Vector2(prepLeftOffset + recoilL, PrepWireY);
            prepRightWire.anchoredPosition = new Vector2(-prepRightOffset + recoilR, PrepWireY);

            // 绝缘皮随剥线动画后退
            prepLeftIns.rectTransform.sizeDelta = new Vector2(Mathf.Lerp(340f, 250f, la), 34f);
            prepLeftIns.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-230f, -275f, la), 0f);
            prepRightIns.rectTransform.sizeDelta = new Vector2(Mathf.Lerp(340f, 250f, ra), 34f);
            prepRightIns.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(230f, 275f, ra), 0f);

            // 铜芯随剥线动画伸出；绞合时淡出
            float copperAlpha = prepTwisted ? 1f - twistEase : 1f;
            bool showCopper = prepTwisted ? te < 1f : true;
            UpdatePrepCopper(prepLeftCopper, prepLeftStripped && showCopper, la, -1, copperAlpha);
            UpdatePrepCopper(prepRightCopper, prepRightStripped && showCopper, ra, 1, copperAlpha);

            // 剥下的绝缘皮套飞出淡出
            UpdatePrepSleeve(prepLeftSleeve, prepLeftStripped && prepLeftStripAnim < 1f, prepLeftStripAnim, -1);
            UpdatePrepSleeve(prepRightSleeve, prepRightStripped && prepRightStripAnim < 1f, prepRightStripAnim, 1);

            // 绞合铜丝束
            if (prepTwisted)
            {
                if (!prepBraidImg.gameObject.activeSelf) prepBraidImg.gameObject.SetActive(true);
                float e = EaseOutCubic(te);
                prepBraidImg.rectTransform.localScale = new Vector3(Mathf.Lerp(0.35f, 1f, e), Mathf.Lerp(0.72f, 1f, e), 1f);
                Color bc = prepBraidImg.color;
                bc.a = e;
                prepBraidImg.color = bc;
            }
            else if (prepBraidImg.gameObject.activeSelf) prepBraidImg.gameObject.SetActive(false);

            // 锡层：沿接头逐颗显示电烙铁拖过时镀上的锡珠
            for (int i = 0; i < PrepSolderSegments; i++)
            {
                var bead = prepSolderBeads[i];
                if (bead == null) continue;
                float cover = prepSoldered ? 1f : prepSolderCover[i];
                bool on = prepTwisted && te >= 1f && cover > 0.01f;
                if (bead.gameObject.activeSelf != on) bead.gameObject.SetActive(on);
                if (!on) continue;
                float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(cover));
                float bx = Mathf.Lerp(-PrepSolderHalfSpan, PrepSolderHalfSpan, i / (float)(PrepSolderSegments - 1));
                float by = PrepWireY + ((i & 1) == 0 ? 0.7f : -0.5f);
                bead.rectTransform.anchoredPosition = new Vector2(bx, by);
                bead.rectTransform.sizeDelta = new Vector2(Mathf.Lerp(20f, 34f, e), Mathf.Lerp(16f, 34f, e));
                Color c = bead.color;
                c.a = Mathf.Clamp01(cover * 1.35f);
                bead.color = c;
            }
            bool showShine = prepSoldered && prepDoneShine < 1f;
            if (prepSolderShine.gameObject.activeSelf != showShine) prepSolderShine.gameObject.SetActive(showShine);
            if (showShine)
            {
                float s = Mathf.Clamp01(prepDoneShine);
                float sx = Mathf.Lerp(-62f, 62f, Mathf.SmoothStep(0f, 1f, s));
                prepSolderShine.rectTransform.anchoredPosition = new Vector2(sx, PrepWireY + 6f);
                prepSolderShine.rectTransform.sizeDelta = new Vector2(46f, 10f);
                Color sc = prepSolderShine.color;
                sc.a = Mathf.Sin(s * Mathf.PI) * 0.9f;
                prepSolderShine.color = sc;
            }

            UpdatePrepHalos();
            UpdatePrepToolButtons();
            UpdatePrepStepChips();
            UpdatePrepHint();
            UpdatePrepEntryButtons();
        }

        void UpdatePrepCopper(Image copper, bool show, float anim, int side, float alpha)
        {
            if (copper == null) return;
            if (copper.gameObject.activeSelf != show) copper.gameObject.SetActive(show);
            if (!show) return;
            float w = PrepCopperLen * anim;
            copper.rectTransform.sizeDelta = new Vector2(Mathf.Max(0.01f, w), 24f);
            float center = side < 0 ? -PrepStrippedEnd + w * 0.5f : PrepStrippedEnd - w * 0.5f;
            copper.rectTransform.anchoredPosition = new Vector2(center, 0f);
            Color c = copper.color;
            c.a = alpha;
            copper.color = c;
        }

        void UpdatePrepSleeve(Image sleeve, bool show, float anim, int side)
        {
            if (sleeve == null) return;
            if (sleeve.gameObject.activeSelf != show) sleeve.gameObject.SetActive(show);
            if (!show) return;
            float a = Mathf.Clamp01(anim);
            float ex = side < 0 ? -PrepUnstrippedEnd + prepLeftOffset : PrepUnstrippedEnd - prepRightOffset;
            float x = ex - side * 40f * a;
            sleeve.rectTransform.anchoredPosition = new Vector2(x, PrepWireY + 62f * a);
            sleeve.rectTransform.localRotation = Quaternion.Euler(0f, 0f, side * -32f * a);
            sleeve.rectTransform.localScale = Vector3.one * (1f - 0.35f * a);
            Color c = sleeve.color;
            c.a = 1f - a;
            sleeve.color = c;
        }

        void UpdatePrepHalos()
        {
            if (prepLeftHalo == null) return;
            bool bothStripped = prepLeftStripped && prepRightStripped;
            bool showEnds = !prepDone && (!bothStripped || !prepTwisted);
            bool showLeft = showEnds && (!prepLeftStripped || (bothStripped && !prepTwisted));
            bool showRight = showEnds && (!prepRightStripped || (bothStripped && !prepTwisted));
            bool showJoint = !prepDone && prepTwisted && !prepSoldered;

            if (prepLeftHalo.gameObject.activeSelf != showLeft) prepLeftHalo.gameObject.SetActive(showLeft);
            if (prepRightHalo.gameObject.activeSelf != showRight) prepRightHalo.gameObject.SetActive(showRight);
            if (prepJointHalo.gameObject.activeSelf != showJoint) prepJointHalo.gameObject.SetActive(showJoint);

            if (showLeft)
            {
                float x = prepLeftStripped ? -105f + prepLeftOffset : -PrepUnstrippedEnd + prepLeftOffset;
                prepLeftHalo.rectTransform.anchoredPosition = new Vector2(x, PrepWireY);
            }
            if (showRight)
            {
                float x = prepRightStripped ? 105f - prepRightOffset : PrepUnstrippedEnd - prepRightOffset;
                prepRightHalo.rectTransform.anchoredPosition = new Vector2(x, PrepWireY);
            }
            if (showJoint)
            {
                prepJointHalo.rectTransform.anchoredPosition = new Vector2(0f, PrepWireY);
                prepJointHalo.rectTransform.localScale = Vector3.one * (1f - 0.12f * Mathf.Sin(Mathf.Clamp01(prepSolderProgress) * Mathf.PI));
            }
        }

        void UpdatePrepToolButtons()
        {
            if (prepStripperBtnBg != null)
                prepStripperBtnBg.color = prepTool == 1 ? Hex("#2563EB") : Hex("#F2F5F9");
            if (prepStripperBtnText != null)
            {
                prepStripperBtnText.text = prepTool == 1 ? "剥线钳 · 使用中" : "剥线钳";
                prepStripperBtnText.color = prepTool == 1 ? Color.white : Hex("#1F2A37");
            }
            if (prepIronBtnBg != null)
                prepIronBtnBg.color = prepTool == 2 ? Hex("#2563EB") : Hex("#F2F5F9");
            if (prepIronBtnText != null)
            {
                prepIronBtnText.text = prepTool == 2 ? "电烙铁 · 使用中" : "电烙铁 · 上锡";
                prepIronBtnText.color = prepTool == 2 ? Color.white : Hex("#1F2A37");
            }
        }

        void UpdatePrepStepChips()
        {
            bool s0 = prepLeftStripped && prepRightStripped && prepLeftStripAnim >= 1f && prepRightStripAnim >= 1f;
            bool s1 = prepTwisted && prepTwistAnim >= 1f;
            bool s2 = prepSoldered;
            bool[] done = { s0, s1, s2 };
            int active = !s0 ? 0 : (!s1 ? 1 : (!s2 ? 2 : -1));
            for (int i = 0; i < prepStepChips.Length; i++)
            {
                if (prepStepChips[i] == null) continue;
                bool d = done[i];
                bool a = i == active;
                prepStepChips[i].color = d ? Hex("#ECFDF3") : (a ? Hex("#E8F0FE") : Hex("#F2F5F9"));
                if (prepStepChipTexts[i] != null)
                {
                    prepStepChipTexts[i].text = (d ? "✓ " : "") + PrepStepTexts[i];
                    prepStepChipTexts[i].color = d ? SuccessGreen : (a ? AccentBlue : Hex("#667085"));
                    prepStepChipTexts[i].fontStyle = a ? FontStyle.Bold : FontStyle.Normal;
                }
            }
        }

        void UpdatePrepHint()
        {
            if (prepHintText == null) return;
            if (prepDone)
            {
                prepHintText.text = "接头制作完成：剥线、绞合、上锡全部完成，点「返回接线」继续接线";
                prepHintText.color = SuccessGreen;
                return;
            }
            prepHintText.color = Hex("#1F2A37");
            if (!prepLeftStripped || !prepRightStripped)
            {
                int n = (prepLeftStripped ? 1 : 0) + (prepRightStripped ? 1 : 0);
                if (prepTool == 1)
                    prepHintText.text = "用剥线钳点击左右导线端头剥开绝缘皮（已剥 " + n + " / 2）";
                else
                    prepHintText.text = "① 先点下方「剥线钳」，再点击左右两根导线的端头剥开绝缘皮";
            }
            else if (!prepTwisted)
            {
                prepHintText.text = prepDragging
                    ? "把铜芯拖到中间，让两根导线靠在一起绞合"
                    : "② 按住任意一根导线的裸露铜芯，拖向另一根导线把它们绞在一起";
            }
            else if (!prepSoldered)
            {
                if (prepTool == 2)
                {
                    int pct = Mathf.RoundToInt(Mathf.Clamp01(prepSolderProgress) * 100f);
                    prepHintText.text = "③ 按住电烙铁沿铜芯拖动，慢慢把整段镀满锡（已镀 " + pct + "%）";
                }
                else
                    prepHintText.text = "③ 点下方「电烙铁」，再按住中间裸露的铜芯拖动上锡";
            }
        }

        void SetPrepHint(string msg)
        {
            if (prepHintText == null) return;
            prepHintText.color = Hex("#1F2A37");
            prepHintText.text = msg;
        }
    }
}
