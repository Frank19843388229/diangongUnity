using ClimbPole;
using UnityEngine;

/// <summary>
/// 指针式万用表机械调零（独立交互，不依赖其他万用表的流程）。
/// 表盘指针并不在零位：按住表盘（调零螺钉）左右拖动，指针会跟着摆动，
/// 对准零位并稳定片刻即完成调零。
/// 做法：运行时把贴图里的指针擦掉（只改运行时 Sprite，不动原图），再叠一根可旋转的程序指针，
/// 因此指针可以真实地偏离 / 回到零位。
/// </summary>
[DisallowMultipleComponent]
public class PointerMultimeterZero : MonoBehaviour
{
    [Header("表体（留空自动找本物体）")]
    public SpriteRenderer body;
    public string bodyObjectName = "指针万用表_Sprite_0";

    [Header("指针几何（贴图矩形内像素，左下为原点）")]
    public Vector2 needlePivotPixel = new Vector2(203f, 300f);
    public Vector2 needleTipPixel = new Vector2(68f, 443f);

    [Header("机械调零")]
    [Tooltip("初始偏离零位的角度（向表盘内侧）")]
    public float startOffsetDegrees = 4.5f;
    [Tooltip("允许反向调过的最大角度")]
    public float maxOffsetDegrees = 6.5f;
    [Tooltip("每拖动 1 个世界单位转过的角度")]
    public float dragSensitivity = 7f;
    [Tooltip("单击一次微调的角度（不想拖动时可以一下一下点）")]
    public float clickStepDegrees = 1.5f;
    [Tooltip("指针距零位多少度以内算对准")]
    public float zeroTolerance = 0.55f;
    [Tooltip("对准后需要稳住的时间（秒）")]
    public float settleSeconds = 0.32f;
    [Tooltip("指针跟随速度")]
    public float needleFollow = 16f;

    [Header("提示（读数条放在表盘内部，像素坐标：左下为原点）")]
    public int canvasSortingOrder = 301;
    public Vector2 labelPixelCenter = new Vector2(210f, 344f);
    public Vector2 labelPixelSize = new Vector2(244f, 42f);

    /// <summary>机械调零是否已完成</summary>
    public bool Zeroed { get; private set; }

    /// <summary>正在拖动调零螺钉（供相机平移让路）</summary>
    public static bool AnyAdjusting { get; private set; }

    /// <summary>指针零位角度（度）：电压读数从这里顺时针偏转</summary>
    public float ZeroAngle => zeroAngle;

    /// <summary>指针表自己的提示条（电压测量复用它，避免再建第二条）</summary>
    public SceneToast Toast => toast;

    /// <summary>把指针稳定到指定角度（机械调零完成后才生效）</summary>
    public void SetNeedleTarget(float angle)
    {
        if (!Zeroed) return;
        targetAngle = Mathf.Clamp(angle, zeroAngle - 88f, zeroAngle + 0.5f);
    }

    /// <summary>读数结束：指针回到零位</summary>
    public void ReturnNeedle()
    {
        if (!Zeroed) return;
        targetAngle = zeroAngle;
    }

    /// <summary>在表盘内部的读数条里显示电压读数</summary>
    public void ShowReading(string text)
    {
        if (labelText == null || labelBg == null) return;
        labelText.text = text;
        labelText.color = UITheme.AccentLight;
        labelBg.sprite = SpriteFactory.Rounded(labelW, labelH, 2, LabelBg, UITheme.AccentLight, 2f);
    }

    /// <summary>恢复当前流程的待机提示</summary>
    public void RestoreLabel()
    {
        if (Zeroed) SetStatus(idleLabel, idleColor);
    }

    /// <summary>设置表盘内读数条的文字与描边颜色</summary>
    public void SetStatus(string text, Color color)
    {
        if (labelText == null || labelBg == null) return;
        labelText.text = text;
        labelText.color = color;
        labelBg.sprite = SpriteFactory.Rounded(labelW, labelH, 2, LabelBg, color, 2f);
    }

    /// <summary>设置测量间隙显示的流程状态，后续读数消失时仍恢复到这里</summary>
    public void SetIdleStatus(string text, Color color)
    {
        idleLabel = text;
        idleColor = color;
        RestoreLabel();
    }

    string idleLabel = "✓ 机械调零完成";
    Color idleColor = UITheme.Good;
    static readonly Color LabelBg = new Color(0.055f, 0.106f, 0.165f, 0.94f);

    SceneToast toast;
    Camera cam;
    int labelW = 236;
    int labelH = 40;

    Transform needleTr;
    SpriteRenderer ring;
    GameObject labelGo;
    SpriteRenderer labelBg;
    TextMesh labelText;
    GameObject screwdriverGo;

    float zeroAngle;
    float targetAngle;
    float needleAngle;
    bool dragging;
    bool dragMoved;
    float dragStartWorldX;
    float dragStartScreenX;
    float dragStartAngle;
    float zeroHold;
    float screwdriverHideAt;
    bool dragHinted;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        Ensure();
    }

    /// <summary>把机械调零组件挂到指针表上（场景里的重置面板启动时也会调用，防止播放模式不重载域时漏挂）</summary>
    public static void Ensure()
    {
        var go = GameObject.Find("指针万用表_Sprite_0");
        if (go == null || go.GetComponent<PointerMultimeterZero>() != null) return;
        go.AddComponent<PointerMultimeterZero>();
    }

    Sprite originalSprite;
    bool built;
    float rebuildAllowedAt;

    void Start()
    {
        cam = Camera.main;
        if (body == null) body = GetComponent<SpriteRenderer>();
        BuildRuntimeVisuals();
    }

    /// <summary>
    /// 切关卡时器材会被 SetActive(false) 再显示回来，而 OnDisable 已经把运行时指针/螺钉清掉了。
    /// 重新显示时必须重建，否则指针表是一张不会动的死图：点它没反应、机械调零永远做不完（关卡卡死）。
    /// </summary>
    void OnEnable()
    {
        if (built && !VisualsAlive) BuildRuntimeVisuals();
    }

    bool VisualsAlive =>
        needleTr != null && ring != null && labelGo != null && screwdriverGo != null && toast != null;

    /// <summary>擦掉原图指针，重建可旋转指针 + 调零螺钉 + 表盘读数条 + 螺丝刀 + 表笔导线</summary>
    void BuildRuntimeVisuals()
    {
        if (body == null) body = GetComponent<SpriteRenderer>();
        if (body == null || body.sprite == null) return;
        if (cam == null) cam = Camera.main;

        // 第一次记下原图；之后重建都以原图为底，避免在已经擦过指针的副本上二次处理
        if (originalSprite == null) originalSprite = body.sprite;
        else body.sprite = originalSprite;

        bool keepZeroed = Zeroed;

        ClearRuntimeChildren();
        toast = SceneToast.Create(transform, canvasSortingOrder);

        Sprite sprite = body.sprite;
        Vector2 pivotPx = sprite.pivot;
        float ppu = sprite.pixelsPerUnit;

        Vector2 pivotLocal = (needlePivotPixel - pivotPx) / ppu;
        Vector2 tipLocal = (needleTipPixel - pivotPx) / ppu;
        Vector2 dir = tipLocal - pivotLocal;
        zeroAngle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;

        BuildBackground();
        BuildNeedle(pivotLocal, dir.magnitude);
        BuildRing(pivotLocal);
        BuildLabel((labelPixelCenter - pivotPx) / ppu);
        BuildScrewdriver(pivotLocal);
        BuildProbeLeads();

        ResetZeroState();
        if (keepZeroed) RestoreZeroedState();   // 重建不丢调零进度
        labelGo.SetActive(true);
        built = true;
    }

    /// <summary>重建后恢复“已调零”外观：不弹提示、不重跑流程</summary>
    void RestoreZeroedState()
    {
        Zeroed = true;
        dragging = false;
        zeroHold = 0f;
        targetAngle = zeroAngle;
        needleAngle = zeroAngle;
        if (needleTr != null) needleTr.localRotation = Quaternion.Euler(0f, 0f, zeroAngle);
        if (screwdriverGo != null) screwdriverGo.SetActive(false);
        if (ring != null) ring.enabled = false;
        SetLabelDone();
    }

    void Update()
    {
        if (body == null) return;
        // 自愈：指针/螺钉被清掉时补回来（重建失败也不每帧重试，避免刷出一堆临时画布）
        if (!VisualsAlive && Time.unscaledTime >= rebuildAllowedAt)
        {
            rebuildAllowedAt = Time.unscaledTime + 0.5f;
            BuildRuntimeVisuals();
        }
        if (needleTr == null) return;
        if (cam == null) cam = Camera.main;

        Vector3 world = ScreenToWorld(PointerCompat.Screen);
        bool over = PointerOnMeter(world);

        if (!Zeroed)
        {
            HandleAdjust(world, over);
        }

        AnyAdjusting = dragging;

        // 单击微调时螺丝刀亮一下再收起
        if (!dragging && screwdriverGo != null && screwdriverGo.activeSelf &&
            Time.unscaledTime >= screwdriverHideAt)
            screwdriverGo.SetActive(false);

        needleAngle = Mathf.LerpAngle(needleAngle, targetAngle,
            1f - Mathf.Exp(-needleFollow * Mathf.Max(0.0001f, Time.deltaTime)));
        needleTr.localRotation = Quaternion.Euler(0f, 0f, needleAngle);
    }

    void OnDisable()
    {
        AnyAdjusting = false;
        // 退出播放时把运行时替换的贴图和临时子物体恢复，避免留在场景里（素材原图不动）
        if (body != null && originalSprite != null && body.sprite != originalSprite)
            body.sprite = originalSprite;
        ClearRuntimeChildren();
    }

    /// <summary>清掉运行时生成的指针/提示/螺丝刀等临时子物体</summary>
    void ClearRuntimeChildren()
    {
        string[] names = { "指针", "调零螺钉", "机械调零提示", "螺丝刀", "场景提示条" };
        for (int i = 0; i < names.Length; i++)
        {
            var t = transform.Find(names[i]);
            if (t == null) continue;
            if (Application.isPlaying) Destroy(t.gameObject);
            else DestroyImmediate(t.gameObject);
        }
    }

    // ---------------------------------------------------------------- 交互

    void HandleAdjust(Vector3 world, bool over)
    {
        if (PointerCompat.PressedThisFrame && over && CanPress())
        {
            dragging = true;
            dragMoved = false;
            dragStartWorldX = world.x;
            dragStartScreenX = PointerCompat.Screen.x;
            dragStartAngle = targetAngle;
            if (screwdriverGo != null) screwdriverGo.SetActive(true);
            if (!dragHinted)
            {
                dragHinted = true;
                toast.Show("机械调零", "按住调零螺钉左右拖动；也可以直接点击，每点一次微调一格",
                    UITheme.AccentLight, 3.8f);
            }
        }

        if (dragging)
        {
            if (PointerCompat.Held)
            {
                // 移动超过 6 像素才算拖动，否则松手时按“单击微调”处理
                if (!dragMoved && Mathf.Abs(PointerCompat.Screen.x - dragStartScreenX) > 6f)
                    dragMoved = true;

                if (dragMoved)
                {
                    float dx = world.x - dragStartWorldX;
                    targetAngle = Mathf.Clamp(dragStartAngle - dx * dragSensitivity,
                        zeroAngle - maxOffsetDegrees, zeroAngle + 0.2f);
                    if (screwdriverGo != null)
                        screwdriverGo.transform.localRotation =
                            Quaternion.Euler(0f, 0f, 28f + Mathf.Sin(Time.unscaledTime * 20f) * 3.5f);
                }
            }

            if (PointerCompat.ReleasedThisFrame || PointerCompat.Canceled)
            {
                if (!dragMoved && !PointerCompat.Canceled) NudgeStep();
                dragging = false;
                if (screwdriverGo != null && Time.unscaledTime >= screwdriverHideAt)
                    screwdriverGo.SetActive(false);
            }
        }

        if (Mathf.Abs(targetAngle - zeroAngle) <= zeroTolerance)
        {
            zeroHold += Time.deltaTime;
            if (zeroHold >= settleSeconds) CompleteZero();
        }
        else
        {
            zeroHold = 0f;
        }
    }

    /// <summary>单击螺钉：朝零位方向微调一格，让“点一下”也有明确反应</summary>
    void NudgeStep()
    {
        float delta = zeroAngle - targetAngle;
        if (Mathf.Abs(delta) <= 0.001f) return;

        float step = Mathf.Min(clickStepDegrees, Mathf.Abs(delta));
        targetAngle += Mathf.Sign(delta) * step;

        if (screwdriverGo != null)
        {
            screwdriverGo.SetActive(true);
            screwdriverGo.transform.localRotation =
                Quaternion.Euler(0f, 0f, 28f + Mathf.Sign(delta) * 18f);
            screwdriverHideAt = Time.unscaledTime + 0.3f;
        }
    }

    void CompleteZero()
    {
        Zeroed = true;
        dragging = false;
        zeroHold = 0f;
        targetAngle = zeroAngle;
        needleAngle = zeroAngle;
        if (needleTr != null) needleTr.localRotation = Quaternion.Euler(0f, 0f, zeroAngle);
        if (screwdriverGo != null) screwdriverGo.SetActive(false);
        if (ring != null) ring.enabled = false;
        SetLabelDone();
        toast.Show("机械调零完成 · 下一步", "旋转至 Ω 电阻档，短接红黑表笔后进行欧姆调零", UITheme.Good, 4.5f);
    }

    void ResetZeroState()
    {
        Zeroed = false;
        dragging = false;
        zeroHold = 0f;
        targetAngle = zeroAngle - startOffsetDegrees;
        needleAngle = targetAngle;
        if (needleTr != null) needleTr.localRotation = Quaternion.Euler(0f, 0f, needleAngle);
        if (screwdriverGo != null) screwdriverGo.SetActive(false);
        if (ring != null) ring.enabled = true;
        SetLabelReady();
    }

    static bool CanPress()
    {
        return !InteractionLock.Locked &&
               !TaskbarCatalog.IsPointerOverScrollbar(PointerCompat.Screen);
    }

    bool PointerOnMeter(Vector3 world)
    {
        Bounds b = body.bounds;
        b.Expand(0.08f);
        return world.x >= b.min.x && world.x <= b.max.x &&
               world.y >= b.min.y && world.y <= b.max.y;
    }

    Vector3 ScreenToWorld(Vector2 screen)
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) return Vector3.zero;
        Vector3 w = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -cam.transform.position.z));
        w.z = transform.position.z;
        return w;
    }

    // ---------------------------------------------------------------- 运行时外观

    /// <summary>给指针表旁边的红/黑表笔补上导线，从表笔尾部连到表盘下方的 +/- 插孔</summary>
    void BuildProbeLeads()
    {
        Transform redJack = EnsureJack("插孔_红", new Vector2(-0.86f, -1.59f));
        Transform blackJack = EnsureJack("插孔_黑", new Vector2(-0.86f, -2.16f));
        AttachLead("红表笔_b", redJack, new Color(0.80f, 0.10f, 0.10f, 1f));
        AttachLead("黑表笔_b", blackJack, new Color(0.09f, 0.09f, 0.11f, 1f));
    }

    Transform EnsureJack(string name, Vector2 localPos)
    {
        var t = transform.Find(name);
        if (t == null)
        {
            var go = new GameObject(name);
            t = go.transform;
            t.SetParent(transform, false);
        }
        t.localPosition = new Vector3(localPos.x, localPos.y, 0f);
        return t;
    }

    static void AttachLead(string probeName, Transform socket, Color color)
    {
        if (socket == null) return;
        var probe = GameObject.Find(probeName);
        if (probe == null) return;

        var exit = probe.transform.Find("出线口");
        if (exit == null)
        {
            var go = new GameObject("出线口");
            exit = go.transform;
            exit.SetParent(probe.transform, false);
            exit.localPosition = new Vector3(-2.12f, -0.38f, 0f);
        }

        var wire = probe.GetComponent<ProbeLeadWire>();
        if (wire == null) wire = probe.AddComponent<ProbeLeadWire>();
        wire.wireEnd = exit;
        wire.socket = socket;
        wire.color = color;
        wire.thickness = 0.075f;
        wire.sortingOrder = 5;
    }

    /// <summary>复制表盘贴图并把原来的指针擦掉，只替换运行时的 sprite，不改素材文件</summary>
    void BuildBackground()
    {
        Sprite sprite = body.sprite;
        Rect rect = sprite.rect;
        Texture2D tex = sprite.texture;
        int w = Mathf.RoundToInt(rect.width);
        int h = Mathf.RoundToInt(rect.height);

        var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32);
        var prev = RenderTexture.active;
        Graphics.Blit(tex, rt);
        RenderTexture.active = rt;
        var src = new Texture2D(w, h, TextureFormat.RGBA32, false);
        src.ReadPixels(new Rect(rect.x, rect.y, w, h), 0, 0);
        src.Apply();
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);

        Color32[] px = src.GetPixels32();
        Destroy(src);
        EraseNeedle(px, w, h, needlePivotPixel, needleTipPixel);

        var bgTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        bgTex.filterMode = tex.filterMode;
        bgTex.wrapMode = TextureWrapMode.Clamp;
        bgTex.SetPixels32(px);
        bgTex.Apply();

        var bg = Sprite.Create(bgTex, new Rect(0f, 0f, w, h),
            new Vector2(sprite.pivot.x / rect.width, sprite.pivot.y / rect.height),
            sprite.pixelsPerUnit, 0, SpriteMeshType.FullRect);
        body.sprite = bg;
    }

    /// <summary>沿指针线段用两侧最亮的表盘底色替换，擦掉贴图里原来的指针</summary>
    static void EraseNeedle(Color32[] px, int w, int h, Vector2 a, Vector2 b)
    {
        Vector2 d = b - a;
        float len = d.magnitude;
        if (len < 1f) return;
        Vector2 u = d / len;
        Vector2 n = new Vector2(-u.y, u.x);

        int minX = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(a.x, b.x)) - 8, 0, w - 1);
        int maxX = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(a.x, b.x)) + 8, 0, w - 1);
        int minY = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(a.y, b.y)) - 8, 0, h - 1);
        int maxY = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(a.y, b.y)) + 8, 0, h - 1);

        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                Vector2 rel = p - a;
                float t = Vector2.Dot(rel, u);
                if (t < -2f || t > len + 2f) continue;
                if (Mathf.Abs(Vector2.Dot(rel, n)) > 2f) continue;

                Color best = new Color(0.93f, 0.91f, 0.86f, 1f);
                float bestLum = -1f;
                for (int i = 0; i < 4; i++)
                {
                    float off = (i % 2 == 0 ? 1f : -1f) * (i < 2 ? 4f : 6f);
                    int sx = Mathf.Clamp(Mathf.FloorToInt(p.x + n.x * off), 0, w - 1);
                    int sy = Mathf.Clamp(Mathf.FloorToInt(p.y + n.y * off), 0, h - 1);
                    Color c = px[sy * w + sx];
                    if (c.a < 0.5f) continue;
                    float lum = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
                    if (lum > bestLum) { bestLum = lum; best = c; }
                }
                px[y * w + x] = best;
            }
        }
    }

    void BuildNeedle(Vector2 pivotLocal, float lengthWorld)
    {
        float ppu = body.sprite != null ? body.sprite.pixelsPerUnit : 100f;
        int len = Mathf.Max(8, Mathf.RoundToInt(lengthWorld * ppu));
        int w = len + 3;
        // 指针要有足够粗细：表体缩放 0.64、编辑器游戏视图约 50px/世界单位时，
        // 原来 1.25px 半宽只有 1 个像素粗，拖动调零时几乎看不到指针在动（像是卡住了）
        const int H = 20;
        var px = new Color[H * w];
        for (int i = 0; i < px.Length; i++) px[i] = Color.clear;

        Color dark = new Color(0.19f, 0.11f, 0.075f, 1f);
        Color shine = new Color(0.53f, 0.33f, 0.24f, 0.55f);
        for (int x = 0; x < w; x++)
        {
            float t = Mathf.Clamp01((x - 2f) / Mathf.Max(1f, len - 1f));
            float half = Mathf.Lerp(2.6f, 1.0f, t);
            for (int y = 0; y < H; y++)
            {
                float dist = Mathf.Abs(y + 0.5f - H * 0.5f);
                float a = Mathf.Clamp01(half + 0.55f - dist);
                if (a <= 0f) continue;
                Color c = dist < 0.65f ? Color.Lerp(dark, shine, 0.45f) : dark;
                c.a = a;
                px[y * w + x] = c;
            }
        }

        var tex = new Texture2D(w, H, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.SetPixels(px);
        tex.Apply();

        var sp = Sprite.Create(tex, new Rect(0f, 0f, w, H),
            new Vector2(2f / w, 0.5f), ppu, 0, SpriteMeshType.FullRect);

        var go = new GameObject("指针");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(pivotLocal.x, pivotLocal.y, 0f);
        go.transform.localRotation = Quaternion.Euler(0f, 0f, zeroAngle);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sp;
        sr.sharedMaterial = body.sharedMaterial;
        sr.sortingLayerID = body.sortingLayerID;
        sr.sortingOrder = body.sortingOrder + 1;
        needleTr = go.transform;
    }

    void BuildRing(Vector2 pivotLocal)
    {
        var go = new GameObject("调零螺钉");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(pivotLocal.x, pivotLocal.y, 0f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = SpriteFactory.Ring(48, 4, UITheme.Warn);
        sr.sortingLayerID = body.sortingLayerID;
        sr.sortingOrder = body.sortingOrder + 3;
        sr.color = UITheme.Warn;
        go.transform.localScale = Vector3.one * 1.35f;
        ring = sr;
    }

    /// <summary>读数条画在表盘内部（刻度盘下方的窄条），不像贴纸一样压在外部卡片上</summary>
    void BuildLabel(Vector2 labelLocal)
    {
        labelW = Mathf.RoundToInt(labelPixelSize.x);
        labelH = Mathf.RoundToInt(labelPixelSize.y);
        labelGo = new GameObject("机械调零提示");
        labelGo.transform.SetParent(transform, false);
        labelGo.transform.localPosition = new Vector3(labelLocal.x, labelLocal.y, 0f);

        var bg = labelGo.AddComponent<SpriteRenderer>();
        bg.sprite = SpriteFactory.Rounded(labelW, labelH, 2, LabelBg, UITheme.Warn, 2f);
        bg.sortingLayerID = body.sortingLayerID;
        bg.sortingOrder = body.sortingOrder + 5;
        labelBg = bg;

        var tmGo = new GameObject("字");
        tmGo.transform.SetParent(labelGo.transform, false);
        var tm = tmGo.AddComponent<TextMesh>();
        Font font = UITheme.Font;
        tm.font = font;
        tm.fontSize = 44;
        tm.characterSize = 0.036f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.fontStyle = FontStyle.Bold;
        tm.color = UITheme.Text;
        tm.text = "机械调零 · 点或拖螺钉";
        var mr = tmGo.GetComponent<MeshRenderer>();
        mr.sharedMaterial = font.material;
        mr.sortingLayerID = body.sortingLayerID;
        mr.sortingOrder = body.sortingOrder + 6;
        labelText = tm;

        labelGo.SetActive(false);
    }

    void SetLabelReady()
    {
        if (labelText == null) return;
        labelText.text = "机械调零 · 点或拖动螺钉";
        labelText.color = UITheme.Text;
        labelBg.sprite = SpriteFactory.Rounded(labelW, labelH, 2, LabelBg, UITheme.Warn, 2f);
    }

    void SetLabelDone()
    {
        if (labelText == null) return;
        labelText.text = "✓ 机械调零完成";
        labelText.color = UITheme.Good;
        labelBg.sprite = SpriteFactory.Rounded(labelW, labelH, 2, LabelBg, UITheme.Good, 2f);
    }

    void BuildScrewdriver(Vector2 pivotLocal)
    {
        screwdriverGo = new GameObject("螺丝刀");
        screwdriverGo.transform.SetParent(transform, false);
        screwdriverGo.transform.localPosition = new Vector3(pivotLocal.x, pivotLocal.y, 0f);
        screwdriverGo.transform.localRotation = Quaternion.Euler(0f, 0f, 28f);

        var sr = screwdriverGo.AddComponent<SpriteRenderer>();
        sr.sprite = MakeScrewdriverSprite();
        sr.sortingLayerID = body.sortingLayerID;
        sr.sortingOrder = body.sortingOrder + 4;
        screwdriverGo.SetActive(false);
    }

    /// <summary>运行时画一把小螺丝刀：刀头在原点，把手朝右，绕原点旋转</summary>
    static Sprite MakeScrewdriverSprite()
    {
        const int W = 176, H = 44;
        float cy = 22f;
        var px = new Color32[W * H];
        for (int i = 0; i < px.Length; i++) px[i] = new Color32(0, 0, 0, 0);

        // 金属杆 + 一字刀头
        for (int x = 0; x <= 86; x++)
        {
            float half = x < 10 ? Mathf.Lerp(4.6f, 2.2f, x / 10f) : 2.2f;
            for (int y = 0; y < H; y++)
            {
                float dist = Mathf.Abs(y + 0.5f - cy);
                float a = Mathf.Clamp01(half + 0.5f - dist);
                if (a <= 0f) continue;
                Color c = y + 0.5f < cy
                    ? new Color(0.90f, 0.92f, 0.95f)
                    : new Color(0.61f, 0.65f, 0.70f);
                if (dist > half - 0.9f) c = new Color(0.38f, 0.41f, 0.46f);
                c.a = a;
                px[y * W + x] = c;
            }
        }

        // 红色塑料把手
        for (int x = 78; x <= 172; x++)
        {
            float u = (x - 125f) / 47f;
            if (Mathf.Abs(u) > 1f) continue;
            float half = 14.5f * Mathf.Sqrt(1f - u * u);
            for (int y = 0; y < H; y++)
            {
                float dist = Mathf.Abs(y + 0.5f - cy);
                float a = Mathf.Clamp01(half + 0.5f - dist);
                if (a <= 0f) continue;

                Color c = new Color(0.70f, 0.22f, 0.17f);
                if (dist > half - 1.7f) c = new Color(0.36f, 0.10f, 0.08f);
                else if (y + 0.5f > cy + half * 0.35f) c = new Color(0.81f, 0.31f, 0.25f);

                if (x >= 88 && x <= 160 && ((x - 88) % 14) < 2)
                    c = new Color(0.44f, 0.13f, 0.10f);
                if (x >= 80 && x <= 86) c = new Color(0.91f, 0.76f, 0.35f);

                c.a = a;
                px[y * W + x] = c;
            }
        }

        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.SetPixels32(px);
        tex.Apply();

        return Sprite.Create(tex, new Rect(0f, 0f, W, H), new Vector2(0f, 0.5f), 100f,
            0, SpriteMeshType.FullRect);
    }
}
