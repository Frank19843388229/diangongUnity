using ClimbPole;
using UnityEngine;

/// <summary>
/// 指针万用表档位与欧姆调零：机械调零后点击旋钮切到 Ω 档，短接红黑表笔，
/// 拖动右侧欧姆调零钮使指针对准右侧 0Ω，再点击切到交流 / 直流电压档。
/// 旋钮从表身贴图运行时抠出，只旋转副本，不修改原始素材。
/// </summary>
[DisallowMultipleComponent]
public class PointerMultimeterDial : MonoBehaviour
{
    public enum Gear { Off, AcVoltage, DcVoltage, Ohm }

    [System.Serializable]
    public class Detent
    {
        public Gear gear;
        public string label;
        public float angle;
    }

    [Header("档位（贴图指针朝上，角度 +x 为 0°、逆时针）")]
    public Detent[] detents =
    {
        new Detent { gear = Gear.Off, label = "OFF", angle = 90f },
        new Detent { gear = Gear.AcVoltage, label = "AC 250V", angle = 35f },
        new Detent { gear = Gear.DcVoltage, label = "DC 50V", angle = 145f },
        new Detent { gear = Gear.Ohm, label = "Ω ×1K", angle = 300f },
    };

    [Header("旋钮抠图（表身贴图像素，左下为原点）")]
    public Vector2 knobCenterPixel = new Vector2(203f, 126f);
    public float knobRadiusPixel = 67f;
    public float pointerAngle = 90f;
    public int startIndex;
    public float snapDuration = 0.14f;

    [Header("欧姆调零")]
    public Vector2 ohmAdjustPixel = new Vector2(337f, 207f);
    public float ohmZeroDeflection = 82f;
    public float ohmStartDeflection = 60f;
    public float ohmAdjustSensitivity = 9f;
    public float ohmClickStep = 2f;
    public float ohmZeroTolerance = 0.65f;
    public float settleSeconds = 0.32f;
    public float connectDistance = 0.28f;
    public float releaseDistance = 0.55f;

    [Header("表笔（留空按名字自动找）")]
    public ProbeDrag2D redProbe;
    public ProbeDrag2D blackProbe;
    public string redProbeName = "红表笔_b";
    public string blackProbeName = "黑表笔_b";

    public Gear CurrentGear => detents[CurrentIndex].gear;
    public int CurrentIndex { get; private set; }
    public string CurrentGearLabel => detents[CurrentIndex].label;
    public bool OhmSelected => CurrentGear == Gear.Ohm;
    public bool AcVoltageSelected => CurrentGear == Gear.AcVoltage;
    public bool DcVoltageSelected => CurrentGear == Gear.DcVoltage;
    public bool OhmZeroed { get; private set; }
    public bool ProbesShorted { get; private set; }

    /// <summary>旋转档位或调节欧姆零位时，相机平移必须让路</summary>
    public static bool AnyInteracting { get; private set; }

    PointerMultimeterZero pointer;
    SpriteRenderer body;
    Camera cam;
    Transform knob;
    CircleCollider2D knobCollider;
    SpriteRenderer knobRing;
    SpriteRenderer adjustRing;
    SpriteRenderer knobMark;       // 覆在印刷指针上的亮色指向标
    GameObject adjustDisc;         // 欧姆调零钮的可辨识外形
    Transform adjustSlot;
    GameObject knobChip, adjustChip;
    SpriteRenderer knobChipBg, adjustChipBg;
    TextMesh knobChipText, adjustChipText;
    float knobRingBase, adjustRingBase;

    bool built;
    bool snapping;
    bool ohmAdjusting;
    bool ohmDragMoved;
    bool clickHinted;
    float snapFrom, snapTo, snapT;
    int snapIndex;
    float ohmDeflection;
    float ohmHold;
    float adjustStartWorldX;
    float adjustStartScreenX;
    float adjustStartDeflection;
    float rebuildAllowedAt;
    string idleText = "";
    Color idleColor;

    public static void Ensure()
    {
        var go = GameObject.Find("指针万用表_Sprite_0");
        if (go == null || go.GetComponent<PointerMultimeterDial>() != null) return;
        go.AddComponent<PointerMultimeterDial>();
    }

    void Start()
    {
        cam = Camera.main;
        body = GetComponent<SpriteRenderer>();
        pointer = GetComponent<PointerMultimeterZero>();
        CurrentIndex = Mathf.Clamp(startIndex, 0, detents.Length - 1);
        ohmDeflection = ohmStartDeflection;
        BuildVisuals();
        FindProbes();
    }

    void OnEnable()
    {
        if (built && knob == null) BuildVisuals();
    }

    void OnDisable()
    {
        AnyInteracting = false;
        ohmAdjusting = false;
        ClearVisuals();
    }

    void Update()
    {
        if (body == null) body = GetComponent<SpriteRenderer>();
        if (pointer == null) pointer = GetComponent<PointerMultimeterZero>();
        if (cam == null) cam = Camera.main;
        if (redProbe == null || blackProbe == null) FindProbes();
        if (pointer == null || body == null || cam == null) return;

        if (knob == null && Time.unscaledTime >= rebuildAllowedAt)
        {
            rebuildAllowedAt = Time.unscaledTime + 0.5f;
            BuildVisuals();
        }
        if (knob == null) return;

        UpdateSnap();
        UpdateShortCircuit();
        HandleOhmAdjust();
        HandleSelector();
        UpdateNeedle();
        UpdateHighlights();
        UpdateIdleStatus();
        AnyInteracting = ohmAdjusting;
    }

    // ---------------------------------------------------------------- 档位旋钮

    void HandleSelector()
    {
        if (InteractionLock.Locked || TaskbarCatalog.IsPointerOverScrollbar(PointerCompat.Screen)) return;
        if (!PointerCompat.PressedThisFrame || ohmAdjusting) return;
        if (!PointerOnKnob()) return;

        // 点击换档：一下切到下一档，不再要求拖转
        SelectDetent((CurrentIndex + 1) % detents.Length);
        if (!clickHinted)
        {
            clickHinted = true;
            pointer.Toast.Show("档位旋钮", "点一下切一档：OFF → AC → DC → Ω 循环", UITheme.AccentLight, 3.8f);
        }
    }

    void UpdateSnap()
    {
        if (!snapping) return;
        snapT += Time.deltaTime / Mathf.Max(0.01f, snapDuration);
        float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(snapT));
        knob.localRotation = Quaternion.Euler(0f, 0f, Mathf.LerpAngle(snapFrom, snapTo, k));
        if (snapT < 1f) return;

        snapping = false;
        CurrentIndex = snapIndex;
        ohmAdjusting = false;
        ohmHold = 0f;
        if (pointer.Toast == null) return;

        if (OhmSelected)
            pointer.Toast.Show("Ω 电阻档", pointer.Zeroed
                    ? "把红黑表笔笔尖碰到一起，再调节右侧欧姆调零钮"
                    : "先完成机械调零，再短接表笔进行欧姆调零",
                UITheme.AccentLight, 3.8f);
        else if (AcVoltageSelected || DcVoltageSelected)
            pointer.Toast.Show("电压模式 · " + CurrentGearLabel, OhmZeroed
                    ? "电压档已就绪，把红黑表笔接到对应电路两端"
                    : "请先转到 Ω 档完成欧姆调零，再测电压",
                OhmZeroed ? UITheme.Good : UITheme.Warn, 3.8f);
    }

    public void SelectDetent(int index)
    {
        if (knob == null) return;
        snapIndex = Mathf.Clamp(index, 0, detents.Length - 1);
        snapFrom = knob.localEulerAngles.z;
        snapTo = detents[snapIndex].angle - pointerAngle;
        snapT = 0f;
        snapping = true;
    }

    // ---------------------------------------------------------------- 欧姆调零

    void UpdateShortCircuit()
    {
        if (redProbe == null || blackProbe == null)
        {
            ProbesShorted = false;
            return;
        }
        float d = Vector3.Distance(redProbe.Tip.position, blackProbe.Tip.position);
        bool touch = ProbesShorted ? d <= releaseDistance : d <= connectDistance;
        ProbesShorted = OhmSelected && touch;
        if (!ProbesShorted)
        {
            ohmAdjusting = false;
            ohmHold = 0f;
        }
    }

    void HandleOhmAdjust()
    {
        if (!pointer.Zeroed || !OhmSelected || !ProbesShorted || OhmZeroed) return;
        Vector3 world = ScreenToWorld(PointerCompat.Screen);

        if (!ohmAdjusting && PointerCompat.PressedThisFrame && PointerOnOhmAdjust(world) && CanPress())
        {
            ohmAdjusting = true;
            ohmDragMoved = false;
            adjustStartWorldX = world.x;
            adjustStartScreenX = PointerCompat.Screen.x;
            adjustStartDeflection = ohmDeflection;
        }

        if (ohmAdjusting)
        {
            if (PointerCompat.Held)
            {
                if (!ohmDragMoved && Mathf.Abs(PointerCompat.Screen.x - adjustStartScreenX) > 6f)
                    ohmDragMoved = true;
                if (ohmDragMoved)
                    ohmDeflection = Mathf.Clamp(adjustStartDeflection +
                        (world.x - adjustStartWorldX) * ohmAdjustSensitivity, 52f, 88f);
            }

            if (PointerCompat.ReleasedThisFrame || PointerCompat.Canceled)
            {
                if (!ohmDragMoved && !PointerCompat.Canceled)
                    ohmDeflection = Mathf.Min(88f, ohmDeflection + ohmClickStep);
                ohmAdjusting = false;
            }
        }

        if (Mathf.Abs(ohmDeflection - ohmZeroDeflection) <= ohmZeroTolerance)
        {
            ohmHold += Time.deltaTime;
            if (ohmHold >= settleSeconds) CompleteOhmZero();
        }
        else ohmHold = 0f;
    }

    void CompleteOhmZero()
    {
        OhmZeroed = true;
        ohmDeflection = ohmZeroDeflection;
        ohmHold = 0f;
        ohmAdjusting = false;
        pointer.SetNeedleTarget(pointer.ZeroAngle - ohmZeroDeflection);
        pointer.SetIdleStatus("✓ 欧姆调零 · 转电压档", UITheme.Good);
        pointer.Toast.Show("欧姆调零完成 · 下一步", "分开表笔，点击旋钮切到 V~ 交流或 V= 直流电压档",
            UITheme.Good, 4.5f);
    }

    void UpdateNeedle()
    {
        if (!pointer.Zeroed) return;
        if (OhmSelected)
        {
            if (ProbesShorted) pointer.SetNeedleTarget(pointer.ZeroAngle - ohmDeflection);
            else pointer.ReturnNeedle();
        }
        else if (!OhmZeroed)
        {
            pointer.ReturnNeedle();
        }
    }

    // ---------------------------------------------------------------- 状态与重置

    void UpdateIdleStatus()
    {
        if (!pointer.Zeroed) return;

        string text;
        Color color;
        if (!OhmZeroed)
        {
            color = UITheme.Warn;
            if (!OhmSelected) text = "下一步 · 旋转至 Ω 档";
            else if (!ProbesShorted) text = "Ω 档 · 短接红黑表笔";
            else text = "欧姆调零 · 对准 0Ω";
        }
        else if (OhmSelected)
        {
            text = "✓ 欧姆调零 · 转电压档";
            color = UITheme.Good;
        }
        else if (AcVoltageSelected)
        {
            text = "AC 交流电压模式";
            color = UITheme.AccentLight;
        }
        else if (DcVoltageSelected)
        {
            text = "DC 直流电压模式";
            color = UITheme.AccentLight;
        }
        else
        {
            text = "✓ 欧姆调零 · 转电压档";
            color = UITheme.Good;
        }

        if (text == idleText && color == idleColor) return;
        idleText = text;
        idleColor = color;
        pointer.SetIdleStatus(text, color);
    }

    /// <summary>清空欧姆调零与测量前置状态，旋钮回 OFF；机械调零状态保留</summary>
    public void ResetFlow()
    {
        OhmZeroed = false;
        ProbesShorted = false;
        ohmDeflection = ohmStartDeflection;
        ohmHold = 0f;
        ohmAdjusting = false;
        snapping = false;
        clickHinted = false;
        AnyInteracting = false;
        CurrentIndex = Mathf.Clamp(startIndex, 0, detents.Length - 1);
        if (knob != null)
            knob.localRotation = Quaternion.Euler(0f, 0f, detents[CurrentIndex].angle - pointerAngle);
        idleText = "";
        if (pointer != null && pointer.Zeroed)
        {
            pointer.ReturnNeedle();
            pointer.SetIdleStatus("下一步 · 旋转至 Ω 档", UITheme.Warn);
        }
    }

    // ---------------------------------------------------------------- 运行时外观

    void BuildVisuals()
    {
        if (body == null) body = GetComponent<SpriteRenderer>();
        if (body == null || body.sprite == null) return;
        ClearVisuals();

        Sprite sprite = body.sprite;
        Rect rect = sprite.rect;
        Texture2D tex = sprite.texture;
        float ppu = sprite.pixelsPerUnit;
        int size = Mathf.CeilToInt(knobRadiusPixel) * 2 + 4;
        int half = size / 2;

        var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32);
        var previous = RenderTexture.active;
        Graphics.Blit(tex, rt);
        RenderTexture.active = rt;
        var source = new Texture2D((int)rect.width, (int)rect.height, TextureFormat.RGBA32, false);
        source.ReadPixels(new Rect(rect.x, rect.y, rect.width, rect.height), 0, 0);
        source.Apply();
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(rt);

        var patch = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var pixels = new Color32[size * size];
        Vector2 sourceCenter = knobCenterPixel - rect.min;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 local = new Vector2(x - half, y - half);
                int sx = Mathf.RoundToInt(sourceCenter.x + local.x);
                int sy = Mathf.RoundToInt(sourceCenter.y + local.y);
                bool visible = local.sqrMagnitude <= knobRadiusPixel * knobRadiusPixel &&
                               sx >= 0 && sy >= 0 && sx < source.width && sy < source.height;
                pixels[y * size + x] = visible ? source.GetPixel(sx, sy) : new Color32(0, 0, 0, 0);
            }
        }
        patch.SetPixels32(pixels);
        patch.Apply();
        Destroy(source);

        var knobSprite = Sprite.Create(patch, new Rect(0f, 0f, size, size),
            new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect);
        var go = new GameObject("指针表旋钮");
        go.transform.SetParent(transform, false);
        Vector2 localCenter = (knobCenterPixel - sprite.pivot) / ppu;
        go.transform.localPosition = new Vector3(localCenter.x, localCenter.y, 0f);
        go.transform.localRotation = Quaternion.Euler(0f, 0f, detents[CurrentIndex].angle - pointerAngle);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = knobSprite;
        sr.sharedMaterial = body.sharedMaterial;
        sr.sortingLayerID = body.sortingLayerID;
        sr.sortingOrder = body.sortingOrder + 2;
        knob = go.transform;
        knobCollider = go.AddComponent<CircleCollider2D>();
        knobCollider.radius = (knobRadiusPixel + 5f) / ppu;
        knobCollider.isTrigger = true;

        knobRing = BuildRing("旋钮高亮", localCenter, (knobRadiusPixel + 10f) * 2f, UITheme.Warn, 7);
        knobRingBase = knobRing.transform.localScale.x;

        // 印刷指针是深色的，叠一枚亮色指向标，转到哪个档一眼能看出来
        knobMark = BuildKnobMark(knob, knobRadiusPixel - 18f);

        Vector2 adjustCenter = (ohmAdjustPixel - sprite.pivot) / ppu;
        adjustRing = BuildRing("Ω调零钮高亮", adjustCenter, 66f, UITheme.AccentLight, 6);
        adjustRingBase = adjustRing.transform.localScale.x;
        BuildAdjustDisc(adjustCenter);
        BuildChips();
        built = true;
        UpdateHighlights();
    }

    SpriteRenderer BuildRing(string name, Vector2 localCenter, float diameterPixel, Color color, int thickness)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(localCenter.x, localCenter.y, 0f);
        go.transform.localScale = Vector3.one * (diameterPixel / 96f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = SpriteFactory.Ring(96, thickness, color);
        sr.sortingLayerID = body.sortingLayerID;
        sr.sortingOrder = body.sortingOrder + 7;
        sr.enabled = false;
        return sr;
    }

    /// <summary>旋钮上的亮色指向标：贴在旋钮外缘，随旋钮一起转，直接指出当前档位方向</summary>
    SpriteRenderer BuildKnobMark(Transform knobTr, float radiusPixel)
    {
        var go = new GameObject("旋钮指向标");
        go.transform.SetParent(knobTr, false);
        go.transform.localPosition = new Vector3(0f, radiusPixel / 100f, 0f);
        float s = (26f / 100f) / 0.26f;   // 三角形贴图 26px → 局部 0.26 单位
        go.transform.localScale = Vector3.one * s;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = TriangleSprite();
        sr.color = UITheme.Warn;
        sr.sortingLayerID = body.sortingLayerID;
        sr.sortingOrder = body.sortingOrder + 4;
        return sr;
    }

    /// <summary>欧姆调零钮：深色盘 + 亮色描边 + 一字槽，转动时槽会跟着偏，点按/拖动更有反馈</summary>
    void BuildAdjustDisc(Vector2 localCenter)
    {
        adjustDisc = new GameObject("Ω调零钮");
        adjustDisc.transform.SetParent(transform, false);
        adjustDisc.transform.localPosition = new Vector3(localCenter.x, localCenter.y, 0f);
        adjustDisc.transform.localScale = Vector3.one * (44f / 96f);
        var sr = adjustDisc.AddComponent<SpriteRenderer>();
        sr.sprite = SpriteFactory.Ellipse(96, 96, new Color(0.15f, 0.17f, 0.22f, 0.96f), UITheme.AccentLight, 6f);
        sr.sortingLayerID = body.sortingLayerID;
        sr.sortingOrder = body.sortingOrder + 3;

        var slotGo = new GameObject("槽");
        slotGo.transform.SetParent(adjustDisc.transform, false);
        adjustSlot = slotGo.transform;
        var slot = slotGo.AddComponent<SpriteRenderer>();
        slot.sprite = SpriteFactory.Rounded(10, 62, 5, UITheme.AccentLight);
        slot.sortingLayerID = body.sortingLayerID;
        slot.sortingOrder = body.sortingOrder + 4;
        slotGo.transform.localRotation = Quaternion.Euler(0f, 0f, 22f);
    }

    /// <summary>标注：档位旋钮 / Ω 调零钮，放在部件旁边，必要时呼吸闪烁（像素坐标跟随表身）</summary>
    void BuildChips()
    {
        knobChip = BuildChip("旋钮标注", knobCenterPixel + new Vector2(-124f, -8f), "档位旋钮", UITheme.Warn,
            out knobChipBg, out knobChipText);
        adjustChip = BuildChip("调零钮标注", ohmAdjustPixel + new Vector2(-78f, 40f), "Ω 调零钮",
            UITheme.AccentLight, out adjustChipBg, out adjustChipText);
    }

    GameObject BuildChip(string name, Vector2 localCenter, string text, Color accent,
        out SpriteRenderer bgOut, out TextMesh textOut)
    {
        // 根节点抵消表身缩放，子物体全部按世界单位摆放，避免小表身上的字糊成一团
        var root = new GameObject(name).transform;
        root.SetParent(transform, false);
        Vector3 ps = transform.lossyScale;
        root.localScale = new Vector3(
            1f / Mathf.Max(1e-4f, Mathf.Abs(ps.x)),
            1f / Mathf.Max(1e-4f, Mathf.Abs(ps.y)), 1f);
        Vector3 world = transform.TransformPoint(new Vector3(
            (localCenter.x - body.sprite.pivot.x) / body.sprite.pixelsPerUnit,
            (localCenter.y - body.sprite.pivot.y) / body.sprite.pixelsPerUnit, 0f));
        root.position = new Vector3(world.x, world.y, transform.position.z);

        var bgGo = new GameObject("底");
        bgGo.transform.SetParent(root, false);
        var bg = bgGo.AddComponent<SpriteRenderer>();
        bg.sprite = SpriteFactory.Rounded(64, 32, 12,
            new Color(0.05f, 0.10f, 0.16f, 0.92f), accent, 3f, null, new Vector4(14f, 14f, 14f, 14f));
        bg.drawMode = SpriteDrawMode.Sliced;
        bg.sortingLayerID = body.sortingLayerID;
        bg.sortingOrder = body.sortingOrder + 20;

        var tmGo = new GameObject("字");
        tmGo.transform.SetParent(root, false);
        var tm = tmGo.AddComponent<TextMesh>();
        tm.font = UITheme.Font;
        tm.fontSize = 52;
        tm.characterSize = 0.042f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.fontStyle = FontStyle.Bold;
        tm.color = accent;
        tm.text = text;
        var mr = tmGo.GetComponent<MeshRenderer>();
        mr.sharedMaterial = tm.font.material;
        mr.sortingLayerID = body.sortingLayerID;
        mr.sortingOrder = body.sortingOrder + 21;

        bgOut = bg;
        textOut = tm;
        return root.gameObject;
    }

    /// <summary>底板贴着文字包围盒生长：字号改了也不用重新调标注尺寸</summary>
    static void FitChip(SpriteRenderer bg, TextMesh text)
    {
        if (bg == null || text == null) return;
        var mr = text.GetComponent<MeshRenderer>();
        if (mr == null) return;
        Bounds tb = mr.bounds;
        if (tb.size.x < 1e-4f) return;
        bg.transform.position = tb.center;
        bg.size = new Vector2(tb.size.x + 0.07f, tb.size.y + 0.045f);
    }

    /// <summary>朝上的小三角（26×26），做旋钮指向标</summary>
    static Sprite TriangleSprite()
    {
        if (triangle != null) return triangle;
        const int n = 26;
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float half = (n - y - 0.5f) / n * (n * 0.5f);   // 顶尖朝上、底边朝下
                bool inside = Mathf.Abs(x + 0.5f - n * 0.5f) <= Mathf.Max(0.5f, n * 0.5f - half);
                px[y * n + x] = inside ? (Color32)UITheme.Warn : new Color32(0, 0, 0, 0);
            }
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.SetPixels32(px);
        tex.Apply();
        triangle = Sprite.Create(tex, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), 100f,
            0, SpriteMeshType.FullRect);
        return triangle;
    }

    static Sprite triangle;

    /// <summary>外观状态：该转旋钮或该调零时呼吸闪烁，其余时间保持常亮描边，保证部件一直看得见</summary>
    void UpdateHighlights()
    {
        if (pointer == null) return;
        bool needGear = pointer.Zeroed && !OhmZeroed && !OhmSelected;
        bool needVoltage = pointer.Zeroed && OhmZeroed && !AcVoltageSelected && !DcVoltageSelected;
        bool needOhm = pointer.Zeroed && OhmSelected && ProbesShorted && !OhmZeroed;
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5.2f);

        bool toneKnob = needGear || needVoltage;
        if (knobRing != null)
        {
            knobRing.enabled = pointer.Zeroed;
            float a = toneKnob ? Mathf.Lerp(0.45f, 1f, pulse) : 0.30f;
            knobRing.color = new Color(1f, 1f, 1f, a);
            knobRing.transform.localScale = Vector3.one * knobRingBase * (toneKnob ? 1f + 0.05f * pulse : 1f);
        }
        if (knobMark != null)
            knobMark.color = new Color(1f, 1f, 1f, toneKnob ? Mathf.Lerp(0.75f, 1f, pulse) : 0.9f);

        if (adjustDisc != null) adjustDisc.SetActive(pointer.Zeroed);
        if (adjustRing != null)
        {
            adjustRing.enabled = pointer.Zeroed && (OhmSelected || !OhmZeroed);
            float a = needOhm ? Mathf.Lerp(0.35f, 1f, pulse) : 0.28f;
            adjustRing.color = new Color(1f, 1f, 1f, a);
            adjustRing.transform.localScale = Vector3.one * adjustRingBase * (needOhm ? 1f + 0.08f * pulse : 1f);
        }
        if (adjustSlot != null)
            adjustSlot.localRotation = Quaternion.Euler(0f, 0f, 22f + (ohmDeflection - ohmStartDeflection) * 4f);

        if (knobChip != null) knobChip.SetActive(pointer.Zeroed);
        if (adjustChip != null) adjustChip.SetActive(pointer.Zeroed && (OhmSelected || !OhmZeroed));
        // 旋钮标注带上当前档位，转动时能立刻看到反馈
        if (knobChipText != null)
        {
            string text = "档位 · " + CurrentGearLabel;
            if (knobChipText.text != text) knobChipText.text = text;
        }
        if (knobChipBg != null)
            knobChipBg.color = new Color(1f, 1f, 1f, toneKnob ? Mathf.Lerp(0.75f, 1f, pulse) : 0.8f);
        if (adjustChipBg != null)
            adjustChipBg.color = new Color(1f, 1f, 1f, needOhm ? Mathf.Lerp(0.75f, 1f, pulse) : 0.8f);

        FitChip(knobChipBg, knobChipText);
        FitChip(adjustChipBg, adjustChipText);
    }

    void ClearVisuals()
    {
        string[] names = { "指针表旋钮", "旋钮高亮", "Ω调零钮高亮", "Ω调零钮", "旋钮标注", "调零钮标注" };
        for (int i = 0; i < names.Length; i++)
        {
            var child = transform.Find(names[i]);
            if (child == null) continue;
            if (Application.isPlaying) Destroy(child.gameObject);
            else DestroyImmediate(child.gameObject);
        }
        knob = null;
        knobCollider = null;
        knobRing = null;
        adjustRing = null;
        knobMark = null;
        adjustDisc = null;
        adjustSlot = null;
        knobChip = null;
        adjustChip = null;
        knobChipBg = null;
        adjustChipBg = null;
        knobChipText = null;
        adjustChipText = null;
    }

    // ---------------------------------------------------------------- 输入辅助

    void FindProbes()
    {
        if (redProbe == null)
        {
            var go = GameObject.Find(redProbeName);
            if (go != null) redProbe = go.GetComponent<ProbeDrag2D>();
        }
        if (blackProbe == null)
        {
            var go = GameObject.Find(blackProbeName);
            if (go != null) blackProbe = go.GetComponent<ProbeDrag2D>();
        }
    }

    bool PointerOnKnob()
    {
        if (knobCollider == null || !knobCollider.enabled) return false;
        Vector3 world = ScreenToWorld(PointerCompat.Screen);
        foreach (var hit in Physics2D.OverlapPointAll(world))
            if (hit == knobCollider) return true;
        return false;
    }

    bool PointerOnOhmAdjust(Vector3 world)
    {
        if (body == null || body.sprite == null) return false;
        float ppu = body.sprite.pixelsPerUnit;
        Vector2 localCenter = (ohmAdjustPixel - body.sprite.pivot) / ppu;
        Vector3 local = transform.InverseTransformPoint(world);
        return Vector2.Distance(local, localCenter) <= 34f / ppu;
    }

    static bool CanPress()
    {
        return !InteractionLock.Locked &&
               !TaskbarCatalog.IsPointerOverScrollbar(PointerCompat.Screen);
    }

    Vector3 ScreenToWorld(Vector2 screen)
    {
        Vector3 p = screen;
        p.z = cam.WorldToScreenPoint(transform.position).z;
        Vector3 world = cam.ScreenToWorldPoint(p);
        world.z = transform.position.z;
        return world;
    }
}
