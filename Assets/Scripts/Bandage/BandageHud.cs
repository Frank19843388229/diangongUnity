using UnityEngine;
using UnityEngine.UI;

/// <summary>关卡的统一入口：返回 true = 玩家要求回选关。</summary>
internal interface IBandageLevel
{
    bool Input(BandagePointer.State state);
    /// <summary>关卡是否正抓着指针（在拖布条 / 布卷）。宿主据此决定这一下拖动是转视角还是交给关卡。</summary>
    bool Capturing { get; }
    /// <summary>把当前的操作提示收掉（宿主把它变成了转视角手势时用，免得提示盖着真正的指引）。</summary>
    void ClearHint();
    void Dispose();
}

/// <summary>关卡共用的屏幕界面零件：面板、文字、圆环贴图、布纹、屏幕命中判定。</summary>
internal static class BandageHud
{
    static Sprite ring;
    static Texture2D cloth;
    static Texture2D tape;
    static Texture2D gauze;
    static Texture2D rollSide;
    static Texture2D rollCap;

    public static GameObject Canvas(string name, int order)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Canvas));
        var c = go.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = order;
        return go;
    }

    public static RectTransform Box(Transform parent, string name, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = color;
        return (RectTransform)go.transform;
    }

    public static Text Label(RectTransform panel, Font font, string value, TextAnchor align)
    {
        var go = new GameObject("文字", typeof(RectTransform), typeof(Text));
        go.transform.SetParent(panel, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(5, 0); rt.offsetMax = new Vector2(-5, 0);
        var t = go.GetComponent<Text>();
        t.text = value; t.font = font; t.color = Color.white; t.alignment = align;
        t.raycastTarget = false; t.resizeTextForBestFit = true; t.resizeTextMinSize = 8; t.resizeTextMaxSize = 44;
        return t;
    }

    /// <summary>按屏幕像素定位（画布左下角为原点）。</summary>
    public static void Place(RectTransform rt, Vector2 center, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = Vector2.zero;
        rt.pivot = Vector2.one * 0.5f;
        rt.sizeDelta = new Vector2(w, h);
        rt.anchoredPosition = center;
    }

    /// <summary>相对父面板中心定位。</summary>
    public static void Center(RectTransform rt, Vector2 offset, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = Vector2.one * 0.5f;
        rt.sizeDelta = new Vector2(w, h);
        rt.anchoredPosition = offset;
    }

    public static void Fit(Text t, float x, float y, float w, float h, float size)
    {
        Place((RectTransform)t.transform.parent, new Vector2(x, y), w, h);
        t.resizeTextMaxSize = Mathf.Max(10, Mathf.RoundToInt(size));
    }

    public static bool Inside(Text label, Vector2 point)
    {
        return Hit((RectTransform)label.transform.parent, point);
    }

    public static bool Hit(RectTransform rect, Vector2 point)
    {
        return RectTransformUtility.RectangleContainsScreenPoint(rect, point, null);
    }

    /// <summary>带刻度的圆环，用来提示绕行手势。</summary>
    public static Sprite Ring
    {
        get
        {
            if (ring != null) return ring;
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var pixels = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = x - 63.5f, dy = y - 63.5f, r = Mathf.Sqrt(dx * dx + dy * dy);
                    bool tick = Mathf.Cos(12 * Mathf.Atan2(dy, dx)) > 0.93f;
                    float a = Mathf.Clamp01(Mathf.Min(63 - r, r - (tick ? 56 : 60)));
                    pixels[y * n + x] = new Color(1f, 1f, 1f, a);
                }
            tex.SetPixels32(pixels); tex.Apply();
            ring = Sprite.Create(tex, new Rect(0, 0, n, n), Vector2.one * 0.5f);
            return ring;
        }
    }

    /// <summary>白棉布 + 一侧蓝边、一侧红边：翻面时两条边会换位，用来判断布有没有翻过去。</summary>
    public static Texture2D Cloth {
        get
        {
            if (cloth != null) return cloth;
            cloth = new Texture2D(128, 64, TextureFormat.RGBA32, true)
            { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            var pixels = new Color32[128 * 64];
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 128; x++)
                {
                    int edge = Mathf.Min(x, 127 - x);
                    Color c = edge >= 3 && edge <= 6 ? new Color(0.12f, 0.29f, 0.55f)
                            : edge >= 9 && edge <= 12 ? new Color(0.78f, 0.22f, 0.19f) : Color.white;
                    float weave = 0.94f + 0.055f * Mathf.Cos(x * Mathf.PI * 0.5f) * Mathf.Cos(y * Mathf.PI * 0.5f);
                    c *= weave; c.a = 1f;
                    pixels[y * 128 + x] = c;
                }
            cloth.SetPixels32(pixels); cloth.Apply(true, true);
            return cloth;
        }
    }

    /// <summary>医用胶带：米色无纺布 + 两条压边，绕布带末端一圈把带尾粘住。</summary>
    public static Texture2D Tape
    {
        get
        {
            if (tape != null) return tape;
            tape = new Texture2D(64, 32, TextureFormat.RGBA32, true)
            { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            var pixels = new Color32[64 * 32];
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 64; x++)
                {
                    int cy = Mathf.Min(y, 31 - y);
                    Color c = new Color(0.905f, 0.845f, 0.685f);
                    if (cy < 2) c = new Color(0.845f, 0.775f, 0.610f);          // 上下压边
                    float grain = 0.975f + 0.025f * Mathf.Cos(x * Mathf.PI * 0.5f + y * Mathf.PI * 0.25f);
                    c *= grain; c.a = 1f;
                    pixels[y * 64 + x] = c;
                }
            tape.SetPixels32(pixels); tape.Apply(true, true);
            return tape;
        }
    }

    /// <summary>纱布敷料：细密十字织纹 + 一圈包边，贴在手背上像一块叠好的无菌纱布。</summary>
    public static Texture2D Gauze
    {
        get
        {
            if (gauze != null) return gauze;
            gauze = new Texture2D(96, 96, TextureFormat.RGBA32, true)
            { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            var pixels = new Color32[96 * 96];
            for (int y = 0; y < 96; y++)
                for (int x = 0; x < 96; x++)
                {
                    int edge = Mathf.Min(Mathf.Min(x, 95 - x), Mathf.Min(y, 95 - y));
                    Color c = new Color(0.965f, 0.955f, 0.925f);
                    if (edge < 5) c = new Color(0.865f, 0.845f, 0.795f);          // 包边
                    else if (edge < 7) c = new Color(0.925f, 0.910f, 0.870f);     // 包边内侧压线
                    // 经线 / 纬线：两套细条纹叠出纱布的织纹
                    float warp = 0.985f + 0.015f * Mathf.Cos(x * Mathf.PI * 0.75f);
                    float weft = 0.985f + 0.015f * Mathf.Cos(y * Mathf.PI * 0.75f);
                    c *= warp * weft;
                    c.a = 1f;
                    pixels[y * 96 + x] = c;
                }
            gauze.SetPixels32(pixels); gauze.Apply(true, true);
            return gauze;
        }
    }

    /// <summary>布卷侧面：棉布织纹，两端各有一道蓝、一道红织边（和布条两边的织边对应）。</summary>
    public static Texture2D RollSide
    {
        get
        {
            if (rollSide != null) return rollSide;
            const int w = 256, h = 128;
            rollSide = new Texture2D(w, h, TextureFormat.RGBA32, true)
            { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            var pixels = new Color32[w * h];
            Color baseCol = new Color(0.985f, 0.973f, 0.938f);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float v = (y + 0.5f) / h;
                    Color c = baseCol;
                    c *= 0.988f + 0.007f * Mathf.Cos(x * Mathf.PI * 0.5f) * Mathf.Cos(y * Mathf.PI * 0.5f);
                    float edge = Mathf.Min(v, 1f - v) * h;
                    if (edge < 1.5f) c = new Color(0.878f, 0.856f, 0.808f);         // 卷口的一线阴影
                    else if (edge < 5.5f) c = new Color(0.135f, 0.295f, 0.555f);    // 蓝织边
                    else if (edge < 8f) c = baseCol * 0.988f;
                    else if (edge < 12f) c = new Color(0.780f, 0.225f, 0.195f);     // 红织边
                    // 最外层搭接缝：一道窄暗线加一点高光
                    float seam = Mathf.Abs(Mathf.Repeat((x + 0.5f) / w - 0.035f + 0.5f, 1f) - 0.5f);
                    if (seam < 0.006f) c *= 0.83f;
                    else if (seam < 0.016f) c *= 1.025f;
                    // 细一点的人字织纹，远看只是很淡的布面起伏
                    c *= 1f + 0.013f * Mathf.Sin((x + y) * Mathf.PI * 0.25f) * Mathf.Sin((x - y) * Mathf.PI * 0.25f);
                    c.a = 1f;
                    pixels[y * w + x] = c;
                }
            rollSide.SetPixels32(pixels); rollSide.Apply(true, true);
            return rollSide;
        }
    }

    /// <summary>布卷端面：纸芯 + 一圈圈卷起来的布层，带螺旋搭接缝，一眼能看出是「卷」。</summary>
    public static Texture2D RollCap
    {
        get
        {
            if (rollCap != null) return rollCap;
            const int n = 512;
            rollCap = new Texture2D(n, n, TextureFormat.RGBA32, true)
            { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            var pixels = new Color32[n * n];
            Color cloth = new Color(1f, 0.988f, 0.955f);
            Color card = new Color(0.780f, 0.690f, 0.530f);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float nx = (x + 0.5f) / n * 2f - 1f, ny = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    if (r > 1f) { pixels[y * n + x] = new Color(0f, 0f, 0f, 0f); continue; }
                    float ang = Mathf.Atan2(ny, nx);
                    Color c;
                    if (r < 0.09f) c = new Color(0.30f, 0.25f, 0.19f);             // 纸芯的洞
                    else if (r < 0.23f) c = card;                                   // 纸芯
                    else if (r < 0.28f) c = new Color(0.660f, 0.610f, 0.530f);      // 布层与纸芯之间的缝
                    else
                    {
                        float spiral = r * 5.5f - ang / (2f * Mathf.PI);
                        float layer = Mathf.Floor(spiral);
                        float f = spiral - layer;
                        c = cloth * (0.95f + 0.05f * Mathf.Cos(2f * Mathf.PI * f));
                        if (f < 0.34f) c *= Mathf.Lerp(0.62f, 1f, f / 0.34f);        // 每一层的搭接缝
                        else if (f < 0.52f) c *= 1.05f;                             // 缝旁的一线受光
                        if ((Mathf.RoundToInt(layer) & 1) != 0) c *= 0.975f;        // 相邻两层微微深浅不同
                        c *= 1f - 0.16f * Mathf.SmoothStep(0.86f, 1f, r);           // 外圈压暗
                        c *= 0.95f + 0.05f * Mathf.SmoothStep(0f, 0.12f, r);
                    }
                    c *= 0.993f + 0.007f * Mathf.Cos(nx * 60f) * Mathf.Cos(ny * 60f);
                    c *= 0.988f + 0.016f * (-ny * 0.5f - nx * 0.4f);                // 左上方向的一点体积感
                    c.a = 1f;
                    pixels[y * n + x] = c;
                }
            rollCap.SetPixels32(pixels); rollCap.Apply(true, true);
            return rollCap;
        }
    }
}
