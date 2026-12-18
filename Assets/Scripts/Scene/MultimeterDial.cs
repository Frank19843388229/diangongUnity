using ClimbPole;
using UnityEngine;

/// <summary>
/// 万用表旋钮：运行时从表身贴图抠出"圆形旋钮+指针"补丁生成可旋转旋钮，
/// 按住绕中心拖动即旋转档位，松手吸附最近档位；轻点按顺序换下一档。
/// 只有吸附到 Ω/蜂鸣 档时通断测试才允许蜂鸣（见 MultimeterContinuityTest.dial）。
/// 角度为指针指向的世界方向（度，+x 为 0，逆时针）；贴图指针原始朝左 = 180°。
/// </summary>
[DisallowMultipleComponent]
public class MultimeterDial : MonoBehaviour
{
    [System.Serializable]
    public class Detent
    {
        public string name;
        [Tooltip("旋钮旁的短标注（为空则显示 name）")]
        public string label;
        public float angle;
        public bool continuity;
    }

    [Tooltip("档位刻度（Fluke 83V 面板顺序，顺时针）")]
    public Detent[] detents = new Detent[]
    {
        new Detent { name = "OFF", angle = 212f },
        new Detent { name = "交流电压 V~", angle = 180f },
        new Detent { name = "直流电压 V=", angle = 150f },
        new Detent { name = "毫伏 mV", angle = 119f },
        new Detent { name = "Ω / 蜂鸣", angle = 87f, continuity = true },
        new Detent { name = "二极管", angle = 57f },
        new Detent { name = "mA / A", angle = 31f },
        new Detent { name = "微安 uA", angle = 0f },
    };

    [Tooltip("起始档位下标（默认交流电压，与贴图指针一致）")]
    public int startIndex = 1;

    [Header("抠图参数（贴图像素坐标，原点左下）")]
    public Vector2 centerPixel = new Vector2(180f, 361f);
    public float radiusPixel = 86f;
    [Tooltip("指针凸舌的本地矩形（相对旋钮中心）")]
    public Vector2 tongueMin = new Vector2(-98f, -12f);
    public Vector2 tongueMax = new Vector2(-84f, 12f);

    [Header("外部旋钮（可选）")]
    [Tooltip("指定后不再从表身抠图，直接旋转该物体")]
    public Transform knobOverride;
    [Tooltip("旋钮贴图指针默认指向（度）：表身抠图朝左=180，独立旋钮朝右=0")]
    public float pointerAngle = 180f;

    [Header("交互")]
    public float snapDuration = 0.12f;
    public int canvasSortingOrder = 300;

    [Tooltip("是否自建提示条（由外部关卡统一提示时关掉）")]
    public bool ownToast = true;
    [Tooltip("转到蜂鸣档就绪提示的第二行文案")]
    public string continuityReadyHint = "短接表笔自检，再按 REL Δ 调零";

    [Header("档位标注")]
    [Tooltip("在旋钮周围显示各档名称")]
    public bool showGearLabels = true;
    [Tooltip("标注环半径（世界单位，相对旋钮中心）")]
    public float labelRadius = 0.92f;
    [Tooltip("标注字号（世界单位 ≈ 字号×fontSize/10）")]
    public float labelCharSize = 0.05f;
    [Tooltip("标注渲染层级（需高于表笔 10、低于提示条画布 300）")]
    public int labelSortingOrder = 200;

    public int CurrentIndex { get; private set; }
    public bool ContinuityEnabled => detents[CurrentIndex].continuity;
    public string CurrentName => detents[CurrentIndex].name;

    /// <summary>有旋钮正在拖转时，场景平移等全局输入应让路</summary>
    public static bool AnyRotating { get; private set; }

    private SpriteRenderer body;
    private Transform knob;
    private CircleCollider2D col;
    private Camera cam;
    private SceneToast toast;

    private bool rotating;
    private bool moved;
    private Vector2 pressScreen;
    private float pressTime;
    private bool snapping;
    private float snapFrom, snapTo, snapT;
    private int snapIndex;

    private TextMesh[] labelMeshes;
    private MeshRenderer[] labelRenderers;
    private SpriteRenderer[] labelBgs;
    private bool fitLabelsPending;
    private int fitAttempts;
    private static Sprite chipSprite;

    private void Awake()
    {
        cam = Camera.main;
        body = GetComponent<SpriteRenderer>();
        CurrentIndex = Mathf.Clamp(startIndex, 0, detents.Length - 1);
        if (knobOverride != null) SetupExternalKnob();
        else BuildKnob();
        BuildGearLabels();
        RefreshGearLabels();
    }

    /// <summary>使用场景里已有的旋钮物体（不再从表身抠图）</summary>
    private void SetupExternalKnob()
    {
        knob = knobOverride;
        var sr = knob.GetComponent<SpriteRenderer>();
        col = knob.GetComponent<CircleCollider2D>();
        bool added = false;
        if (col == null)
        {
            col = knob.gameObject.AddComponent<CircleCollider2D>();
            added = true;
        }
        col.isTrigger = true;
        if (added && sr != null && sr.sprite != null)
        {
            col.radius = sr.sprite.bounds.extents.x;
            col.offset = sr.sprite.bounds.center;
        }
        knob.localRotation = Quaternion.Euler(0f, 0f, detents[CurrentIndex].angle - pointerAngle);
    }

    private void Start()
    {
        if (!ownToast) return;
        toast = SceneToast.Create(transform, canvasSortingOrder);
        toast.Show("万用表旋钮", "拖动旋钮到 Ω))) 蜂鸣档，再做通断自检", UITheme.AccentLight, 3.5f);
    }

    // ---------------------------------------------------------------- 抠图建旋钮

    private void BuildKnob()
    {
        // 运行时生成的 sprite 不会随场景保存：每次 Awake 清掉旧旋钮重建
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            if (transform.GetChild(i).name != "旋钮") continue;
            var old = transform.GetChild(i).gameObject;
            if (Application.isPlaying) Destroy(old);
            else DestroyImmediate(old);
        }

        Sprite sprite = body.sprite;
        Rect rect = sprite.rect;
        Texture2D tex = sprite.texture;
        float ppu = sprite.pixelsPerUnit;

        // 贴图可能不可读：经 RenderTexture 回读像素
        var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32);
        var prev = RenderTexture.active;
        Graphics.Blit(tex, rt);
        RenderTexture.active = rt;
        var src = new Texture2D((int)rect.width, (int)rect.height, TextureFormat.RGBA32, false);
        src.ReadPixels(new Rect(rect.x, rect.y, rect.width, rect.height), 0, 0);
        src.Apply();
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);

        int half = Mathf.CeilToInt(Mathf.Max(radiusPixel, -tongueMin.x)) + 2;
        int size = half * 2;
        var patch = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var pixels = new Color32[size * size];
        Vector2 srcCenter = centerPixel - rect.min;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 local = new Vector2(x - half, y - half);
                bool inside = local.sqrMagnitude <= radiusPixel * radiusPixel ||
                    (local.x >= tongueMin.x && local.x <= tongueMax.x &&
                     local.y >= tongueMin.y && local.y <= tongueMax.y);
                int sx = Mathf.RoundToInt(srcCenter.x + local.x);
                int sy = Mathf.RoundToInt(srcCenter.y + local.y);
                pixels[y * size + x] = inside && sx >= 0 && sy >= 0 && sx < src.width && sy < src.height
                    ? src.GetPixel(sx, sy)
                    : new Color32(0, 0, 0, 0);
            }
        }
        patch.SetPixels32(pixels);
        patch.Apply();
        Destroy(src);

        var knobSprite = Sprite.Create(patch, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), ppu);
        var go = new GameObject("旋钮");
        go.transform.SetParent(transform, false);
        Vector3 knobLocal = (centerPixel - rect.center) / ppu;
        go.transform.localPosition = knobLocal + sprite.bounds.center;
        go.transform.localRotation = Quaternion.Euler(0f, 0f, detents[CurrentIndex].angle - pointerAngle);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = knobSprite;
        sr.sharedMaterial = body.sharedMaterial;
        sr.sortingOrder = body.sortingOrder + 1;
        knob = go.transform;

        col = go.AddComponent<CircleCollider2D>();
        col.radius = (radiusPixel + 6f) / ppu;
        col.isTrigger = true;
    }

    // ---------------------------------------------------------------- 档位标注

    /// <summary>在旋钮周围为每个档位生成名称标注（深色圆角底 + 文字）</summary>
    private void BuildGearLabels()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            var child = transform.GetChild(i);
            if (!child.name.StartsWith("档位标注")) continue;
            if (Application.isPlaying) Destroy(child.gameObject);
            else DestroyImmediate(child.gameObject);
        }
        labelMeshes = null;
        labelBgs = null;
        labelRenderers = null;
        fitLabelsPending = false;
        if (!showGearLabels || knob == null || detents == null || detents.Length == 0) return;

        Font font = UITheme.Font;
        int order = labelSortingOrder;
        labelMeshes = new TextMesh[detents.Length];
        labelRenderers = new MeshRenderer[detents.Length];
        labelBgs = new SpriteRenderer[detents.Length];

        for (int i = 0; i < detents.Length; i++)
        {
            string txt = ShortLabel(detents[i]);
            float a = detents[i].angle * Mathf.Deg2Rad;
            Vector3 world = knob.position + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * labelRadius;

            // 根节点抵消表身缩放，子节点全部按世界单位摆放
            var root = new GameObject("档位标注_" + txt).transform;
            root.SetParent(transform, false);
            Vector3 ps = transform.lossyScale;
            root.localScale = new Vector3(
                1f / Mathf.Max(1e-4f, Mathf.Abs(ps.x)),
                1f / Mathf.Max(1e-4f, Mathf.Abs(ps.y)),
                1f / Mathf.Max(1e-4f, Mathf.Abs(ps.z)));
            root.position = new Vector3(world.x, world.y, transform.position.z);

            var bgGo = new GameObject("底");
            bgGo.transform.SetParent(root, false);
            var bg = bgGo.AddComponent<SpriteRenderer>();
            bg.sprite = GetChipSprite();
            bg.color = new Color(0f, 0f, 0f, 0.62f);
            bg.sortingOrder = order - 1;
            bg.transform.localScale = new Vector3(0.5f, 0.2f, 1f);
            labelBgs[i] = bg;

            var tmGo = new GameObject("字");
            tmGo.transform.SetParent(root, false);
            var tm = tmGo.AddComponent<TextMesh>();
            tm.font = font;
            tm.fontSize = 46;
            tm.characterSize = labelCharSize;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.Bold;
            tm.text = txt;
            var mr = tmGo.GetComponent<MeshRenderer>();
            mr.sharedMaterial = font.material;
            mr.sortingOrder = order;
            labelMeshes[i] = tm;
            labelRenderers[i] = mr;
        }

        // 文字 mesh 生成后才有包围盒，延后一帧再贴底板
        fitLabelsPending = true;
        fitAttempts = 0;
    }

    private void LateUpdate()
    {
        if (!fitLabelsPending || labelRenderers == null || labelBgs == null) return;
        bool done = true;
        for (int i = 0; i < labelRenderers.Length; i++)
        {
            var mr = labelRenderers[i];
            var bg = labelBgs[i];
            if (mr == null || bg == null) continue;
            Bounds tb = mr.bounds;
            if (tb.size.x < 1e-4f || tb.size.y < 1e-4f) { done = false; continue; }
            bg.transform.position = tb.center;
            bg.transform.localScale = new Vector3(tb.size.x + 0.08f, tb.size.y + 0.06f, 1f);
        }
        if (done || ++fitAttempts > 30) fitLabelsPending = false;
    }

    /// <summary>档位短标注：优先用 label 字段，为空时按档位名内置映射</summary>
    private static string ShortLabel(Detent d)
    {
        if (!string.IsNullOrEmpty(d.label)) return d.label;
        switch (d.name)
        {
            case "交流电压 V~": return "交流";
            case "直流电压 V=": return "直流";
            case "毫伏 mV": return "毫伏";
            case "Ω / 蜂鸣": return "蜂鸣";
            case "二极管": return "二极管";
            case "mA / A": return "电流";
            case "微安 uA": return "微安";
            default: return d.name;
        }
    }

    /// <summary>当前档黄色、蜂鸣档绿色、其余浅色</summary>
    private void RefreshGearLabels()
    {
        if (labelMeshes == null) return;
        for (int i = 0; i < labelMeshes.Length && i < detents.Length; i++)
        {
            if (labelMeshes[i] == null) continue;
            labelMeshes[i].color = i == CurrentIndex ? UITheme.Warn
                : (detents[i].continuity ? UITheme.Good : UITheme.Text);
        }
    }

    /// <summary>生成 32px 圆角矩形白底 sprite（供深色标注底板着色）</summary>
    private static Sprite GetChipSprite()
    {
        if (chipSprite != null) return chipSprite;
        const int size = 32, r = 10;
        float half = size / 2f, corner = half - r;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(Mathf.Abs(x + 0.5f - half) - corner, 0f);
                float dy = Mathf.Max(Mathf.Abs(y + 0.5f - half) - corner, 0f);
                bool inside = dx * dx + dy * dy <= r * r;
                px[y * size + x] = inside ? (Color32)Color.white : new Color32(255, 255, 255, 0);
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        tex.filterMode = FilterMode.Bilinear;
        chipSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return chipSprite;
    }

    // ---------------------------------------------------------------- 输入

    private void Update()
    {
        if (cam == null) cam = Camera.main;
        if (cam == null || knob == null) return;

        if (snapping)
        {
            snapT += Time.deltaTime / Mathf.Max(0.01f, snapDuration);
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(snapT));
            knob.localRotation = Quaternion.Euler(0f, 0f, Mathf.LerpAngle(snapFrom, snapTo, k));
            if (snapT >= 1f)
            {
                snapping = false;
                CurrentIndex = snapIndex;
                RefreshGearLabels();
                bool beep = ContinuityEnabled;
                if (toast != null)
                    toast.Show("旋钮 · " + CurrentName,
                        beep ? "蜂鸣档已就绪：" + continuityReadyHint : "该档位不通断蜂鸣",
                        beep ? UITheme.Good : UITheme.Muted, 1.8f);
            }
        }

        if (InteractionLock.Locked) return;

        if (!rotating && PointerCompat.PressedThisFrame && IsPointerOnKnob())
        {
            rotating = true;
            moved = false;
            pressScreen = PointerCompat.Screen;
            pressTime = Time.time;
        }

        if (rotating && PointerCompat.Held)
        {
            if ((PointerCompat.Screen - pressScreen).sqrMagnitude > 36f) moved = true;
            if (moved)
            {
                Vector3 world = ScreenToWorld(PointerCompat.Screen);
                Vector2 d = world - knob.position;
                if (d.sqrMagnitude > 1e-6f)
                    knob.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - pointerAngle);
            }
        }

        if (rotating && (PointerCompat.ReleasedThisFrame || PointerCompat.Canceled))
        {
            rotating = false;
            if (!moved && Time.time - pressTime < 0.35f) SelectDetent((CurrentIndex + 1) % detents.Length);
            else SnapNearest();
        }

        AnyRotating = rotating;
    }

    private void OnDisable() { AnyRotating = false; }

    /// <summary>转到指定档位（带吸附动画），供交互与流程调用</summary>
    public void SelectDetent(int index)
    {
        snapIndex = Mathf.Clamp(index, 0, detents.Length - 1);
        snapFrom = knob.localEulerAngles.z;
        snapTo = detents[snapIndex].angle - pointerAngle;
        snapT = 0f;
        snapping = true;
    }

    /// <summary>立即复位到起始档位（供场景重置面板调用，不做吸附动画）</summary>
    public void ResetDial()
    {
        snapping = false;
        rotating = false;
        moved = false;
        AnyRotating = false;
        CurrentIndex = Mathf.Clamp(startIndex, 0, detents.Length - 1);
        if (knob != null)
            knob.localRotation = Quaternion.Euler(0f, 0f, detents[CurrentIndex].angle - pointerAngle);
        RefreshGearLabels();
    }

    private void SnapNearest()
    {
        float pointer = Mathf.Repeat(knob.localEulerAngles.z + pointerAngle, 360f);
        int best = 0;
        float bestDelta = float.MaxValue;
        for (int i = 0; i < detents.Length; i++)
        {
            float delta = Mathf.Abs(Mathf.DeltaAngle(pointer, detents[i].angle));
            if (delta < bestDelta) { bestDelta = delta; best = i; }
        }
        SelectDetent(best);
    }

    private bool IsPointerOnKnob()
    {
        Vector3 world = ScreenToWorld(PointerCompat.Screen);
        if (col != null && col.enabled)
            foreach (var hit in Physics2D.OverlapPointAll(world)) if (hit == col) return true;
        return false;
    }

    private Vector3 ScreenToWorld(Vector2 screen)
    {
        Vector3 p = screen;
        p.z = cam.WorldToScreenPoint(knob.position).z;
        return cam.ScreenToWorldPoint(p);
    }
}