using System.Collections;
using System.Collections.Generic;
using ClimbPole; // InteractionLock
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

/// <summary>
/// 关卡模式控制器（手机横屏版）：
/// 开场是整页「关卡选择」（大卡片、大字号、适合触摸）；
/// 进入关卡后隐藏无关器材、相机推近本关、两侧拉幕帘聚焦；
/// 左侧纵向侧栏提供 返回 / 上一关 / 下一关，进关时本关流程自动重置。
/// 保留「自由实训」：完整工作台 + 平移缩放，左上角「关卡」小钮随时回菜单。
/// </summary>
[DisallowMultipleComponent]
public class LevelModeController : MonoBehaviour
{
    [Header("关卡相机")]
    [Tooltip("关卡内正交视野（上下两卡同框）")]
    public float levelOrthoSize = 4.75f;
    [Tooltip("工作台内容的竖直中心")]
    public float focusY = -0.15f;
    public float animSeconds = 0.45f;
    [Tooltip("单列/双列关的内容宽度（用于幕帘计算）")]
    public float oneColumnWidth = 5.0f;
    public float twoColumnWidth = 11.6f;

    [Header("资源引用")]
    public Sprite panelSprite;        // 低圆角面板
    public Sprite circleSprite;       // 进度标记
    static Sprite outlineSprite;
    static readonly Color[] LevelAccents =
    {
        Hex("#35566F"), Hex("#35566F"), Hex("#35566F"), Hex("#35566F"),
        Hex("#35566F"), Hex("#35566F"), Hex("#35566F"), Hex("#35566F")
    };

    /// <summary>取关卡强调色（关卡增减时不会越界）</summary>
    static Color LevelAccent(int idx) => LevelAccents[Mathf.Clamp(idx, 0, LevelAccents.Length - 1)];

    [Header("画布")]
    public int canvasSortingOrder = 330;

    // ---------------------------------------------------------------- 配色
    static Color Hex(string hex) { Color c; ColorUtility.TryParseHtmlString(hex, out c); return c; }
    static readonly Color PageBack = Hex("#EEF1F3");
    static readonly Color TitleInk = Hex("#1F2D35");
    static readonly Color SubInk = Hex("#66747C");
    static readonly Color CardInk = Hex("#1F2D35");
    static readonly Color CardSubInk = Hex("#6A777F");
    static readonly Color Accent = Hex("#315F7D");
    static readonly Color AccentSoft = Hex("#E5EBEF");
    static readonly Color Chevron = Hex("#8A969D");
    static readonly Color CardLine = Hex("#CBD3D8");
    static readonly Color CurtainInk = new Color(0.05f, 0.08f, 0.10f, 0.50f);

    // ---------------------------------------------------------------- 关卡数据
    // keep = 保留哪几列（显隐的最小单位是列）；hide = 在本关里再单独藏掉的器材名。
    // 第 3 列 = 交流电路图 + 数字万用表，第 4 列 = 直流电路图 + 指针万用表；
    // 数字万用表只测交流回路，指针万用表只测直流回路，各占一列，不再同屏出现。
    struct LevelDef { public string title; public string sub; public int[] keep; public string[] hide; public float focusX; public float focusY; public float ortho; }
    static readonly LevelDef[] Levels =
    {
        new LevelDef{ title="插座验电检查",       sub="验电笔 · 插座面板 · 插孔检查",     keep=new[]{1},    focusX=-7.2f,  focusY=-0.10f, ortho=3.90f },
        new LevelDef{ title="漏电保护测试",       sub="漏电保护器 · 测试仪 · 测试线",     keep=new[]{2},    focusX=-1.4f,  focusY=-0.10f, ortho=3.90f },
        new LevelDef{ title="数字万用表 · 通断测试", sub="数字万用表 · 表笔 · 交流回路",     keep=new[]{3},    focusX=2.9f,   focusY=-0.15f, ortho=4.50f },
        new LevelDef{ title="指针万用表 · 直流电压", sub="指针万用表 · 表笔 · 直流回路",     keep=new[]{4},    focusX=8.7f,   focusY=-0.15f, ortho=4.50f },
        new LevelDef{ title="兆欧表 · 使用前检查",  sub="兆欧表 · 三相电路图 · 摇柄",      keep=new[]{5},    focusX=16.0f,  focusY=-0.10f, ortho=3.90f },
        new LevelDef{ title="接地电阻测试",       sub="接地电阻测试仪 · 接线端子排",     keep=new[]{6},    focusX=20.3f,  focusY=-0.75f, ortho=5.0f },
        new LevelDef{ title="钳形电流表 · 测导线电流", sub="钳形电流表 · 被测导线 · 钳口扳机", keep=new[]{7}, focusX=ClampMeterFlow.FocusX, focusY=ClampMeterFlow.FocusY, ortho=ClampMeterFlow.Ortho },
    };

    struct StationDef { public string name; public int column; }
    static readonly float[] ColCenter = { -8.7f, -2.9f, 2.9f, 8.7f, 14.5f, 20.3f, 26.1f };
    /// <summary>陈列列数（陈列_C1 ~ 陈列_C7）</summary>
    const int ColumnCount = 7;
    static readonly StationDef[] Stations =
    {
        new StationDef{ name="插座面板_抠图_0", column=1 },
        new StationDef{ name="验电笔_抠图_0", column=1 },
        new StationDef{ name="插座插孔检查", column=1 },
        new StationDef{ name="漏电保护器_AI正面_透明_0", column=2 },
        new StationDef{ name="漏电保护测试仪_抠图_0", column=2 },
        new StationDef{ name="漏保测试线", column=2 },
        new StationDef{ name="漏电测试_用前调整", column=2 },
        new StationDef{ name="简单串联回路_AC", column=3 },
        new StationDef{ name="简单串联回路_AC (1)", column=3 },
        new StationDef{ name="数字万用表_抠图_0", column=3 },
        new StationDef{ name="红表笔_a", column=3 },
        new StationDef{ name="黑表笔_a", column=3 },
        new StationDef{ name="标题_数字万用表", column=3 },
        new StationDef{ name="接触阴影_数字万用表_抠图_0", column=3 },
        new StationDef{ name="万用表通断测试", column=3 },
        new StationDef{ name="简单串联回路_DC", column=4 },
        new StationDef{ name="指针万用表_Sprite_0", column=4 },
        new StationDef{ name="红表笔_b", column=4 },
        new StationDef{ name="黑表笔_b", column=4 },
        new StationDef{ name="标题_指针万用表", column=4 },
        new StationDef{ name="接触阴影_指针万用表_Sprite_0", column=4 },
        new StationDef{ name="兆欧表_表体_无摇柄_0", column=5 },
        new StationDef{ name="电路图_三相_0", column=5 },
        new StationDef{ name="兆欧表_使用前检查", column=5 },
        new StationDef{ name="接地电阻测试仪", column=6 },
        new StationDef{ name="钳形电流表_测导线电流", column=7 },
        new StationDef{ name="被测导线回路", column=7 },
    };

    class StationLayoutDef
    {
        public int column;
        public string leftDevice, rightDevice, leftTitle, rightTitle;
        public string leftShadow, rightShadow;
        public float leftX, rightX, leftY, rightY, leftTitleY, rightTitleY;
        public Vector2 leftScale, rightScale;
        public bool sideBySideCards = true;
    }

    static readonly StationLayoutDef[] StationLayouts =
    {
        new StationLayoutDef
        {
            column=1, leftDevice="插座面板_抠图_0", rightDevice="验电笔_抠图_0",
            leftTitle="标题_插座面板", rightTitle="标题_验电笔",
            leftShadow="接触阴影_插座面板_抠图_0", rightShadow="接触阴影_验电笔_抠图_0",
            leftX=-10.6f, rightX=-4.5f, leftY=0.12f, rightY=-0.12f,
            leftTitleY=2.88f, rightTitleY=2.88f,
            leftScale=new Vector2(1.15f,1.15f), rightScale=new Vector2(1.15f,1.15f)
        },
        new StationLayoutDef
        {
            column=2, leftDevice="漏电保护器_AI正面_透明_0", rightDevice="漏电保护测试仪_抠图_0",
            leftTitle="标题_漏电保护器", rightTitle="标题_漏电保护测试仪",
            leftShadow="接触阴影_漏电保护器_AI正面_透明_0", rightShadow="接触阴影_漏电保护测试仪_抠图_0",
            leftX=-4.9f, rightX=1.3f, leftY=0.12f, rightY=-0.12f,
            leftTitleY=2.88f, rightTitleY=2.88f,
            leftScale=new Vector2(1.18f,1.18f), rightScale=new Vector2(1.25f,1.25f)
        },
        new StationLayoutDef
        {
            column=5, leftDevice="电路图_三相_0", rightDevice="兆欧表_表体_无摇柄_0",
            leftTitle="标题_电路图", rightTitle="标题_兆欧表",
            leftShadow="", rightShadow="接触阴影_兆欧表_表体_无摇柄_0",
            leftX=12.6f, rightX=18.8f, leftY=0.12f, rightY=-0.15f,
            leftTitleY=2.88f, rightTitleY=2.88f,
            leftScale=new Vector2(1.12f,1.12f), rightScale=new Vector2(1.15f,1.15f)
        },
        new StationLayoutDef
        {
            column=6, leftDevice="接地电阻测试仪", rightDevice="接线端子排_展示",
            leftTitle="标题_接地电阻测试仪", rightTitle="标题_接线端子排",
            leftShadow="", rightShadow="",
            leftX=18.9f, rightX=23.0f, leftY=-2.15f, rightY=2.35f,
            leftTitleY=-4.15f, rightTitleY=2.88f,
            leftScale=new Vector2(0.95f,0.95f), rightScale=new Vector2(1.10f,1.10f),
            sideBySideCards=false
        },
        new StationLayoutDef
        {
            column=7, leftDevice="钳形电流表_测导线电流", rightDevice="被测导线回路",
            leftTitle="标题_钳形电流表", rightTitle="标题_被测导线",
            leftShadow="", rightShadow="",
            leftX=ClampMeterFlow.MeterHomeX, rightX=ClampMeterFlow.PanelHomeX,
            leftY=ClampMeterFlow.MeterHomeY, rightY=ClampMeterFlow.PanelHomeY,
            leftTitleY=2.88f, rightTitleY=2.88f,
            leftScale=new Vector2(1f,1f), rightScale=new Vector2(1f,1f)
        },
    };

    // ---------------------------------------------------------------- 运行时
    [System.Serializable]
    public struct StationRef { public GameObject go; public int column; }

    [Tooltip("器材引用（列 1~6），编辑期写入、运行时懒补扫")]
    public List<StationRef> stationRefs = new List<StationRef>();
    public Transform[] columnGroups = new Transform[ColumnCount + 1];
    bool dataReady;
    Canvas canvas;
    RectTransform pageRoot, bannerRoot, curtainL, curtainR;
    CanvasGroup pageFade;
    Button bannerPrev, bannerNext;
    Text bannerTitle, bannerKicker, bannerSubtitle;
    Image[] bannerDots;
    GameObject freeButton;
    Camera cam;
    CameraDragPan pan;
    GameObject zoomCanvas;
    Coroutine camRoutine, fadeRoutine;
    int currentLevel = -1;   // -1 = 菜单 / 自由
    bool freeMode, menuLocked;
    Vector3 focusTarget;
    float orthoTarget = 5f;

    class LayoutTransform
    {
        public Transform transform;
        public Vector3 position;
        public Vector3 scale;
    }

    readonly List<LayoutTransform> stationLayoutItems = new List<LayoutTransform>();
    bool stationLayoutsReady;

    public int CurrentLevel => currentLevel;
    public int LevelCount => Levels != null ? Levels.Length : 0;
    public bool MenuVisible => pageRoot != null && pageRoot.gameObject.activeSelf;

    // ---------------------------------------------------------------- 生命周期
    void Start()
    {
        cam = Camera.main;
        pan = Object.FindAnyObjectByType<CameraDragPan>();
        zoomCanvas = GameObject.Find("ZoomCanvas");

        EnsureData();
        panelSprite = SpriteFactory.RoundedSlice(2, Color.white);
        outlineSprite = SpriteFactory.RoundedSlice(2, Color.clear, Color.white, 2f);

        BuildCanvas();
        BuildPage();
        BuildBanner();
        BuildCurtains();
        BuildFreeButton();
        ShowMenu(instant: true);
    }

    /// <summary>确保器材/列分组引用有效（序列化丢失或域重载后自动重扫）</summary>
    void EnsureData()
    {
        if (RefsAlive() && stationLayoutsReady) return;
        stationLayoutsReady = false;
        stationLayoutItems.Clear();
        stationRefs.Clear();
        // 场景里序列化的是旧的 6 列数组：新增陈列列（第 7 列）时在运行时补齐长度
        if (columnGroups == null) columnGroups = new Transform[ColumnCount + 1];
        else if (columnGroups.Length < ColumnCount + 1) System.Array.Resize(ref columnGroups, ColumnCount + 1);
        foreach (var s in Stations)
        {
            var go = FindDeep(s.name);
            if (go == null) { Debug.LogWarning("[关卡模式] 未找到器材: " + s.name); continue; }
            stationRefs.Add(new StationRef { go = go, column = s.column });
        }
        for (int c = 1; c <= ColumnCount; c++)
        {
            var g = FindDeep("陈列_C" + c);
            if (g == null) Debug.LogWarning("[关卡模式] 未找到列分组: 陈列_C" + c);
            columnGroups[c] = g != null ? g.transform : null;
        }
        dataReady = stationRefs.Count > 0;
        CaptureStationLayouts();
        Debug.Log($"[关卡模式] 引用就绪：器材 {stationRefs.Count}/{Stations.Length}，分组 {(columnGroups[1] != null ? "OK" : "缺失")}");
    }

    /// <summary>引用是否全部有效：对象被隐藏≠失效，只有真被销毁才需要重扫</summary>
    bool RefsAlive()
    {
        if (!dataReady || stationRefs.Count == 0 || columnGroups.Length < ColumnCount + 1) return false;
        for (int i = 0; i < stationRefs.Count; i++)
            if (stationRefs[i].go == null) return false;
        for (int c = 1; c <= ColumnCount; c++)
            if (columnGroups[c] == null) return false;
        return true;
    }

    /// <summary>按名查找（含未激活对象）：GameObject.Find 只认激活对象，关卡隐藏器材后会全部落空</summary>
    static GameObject FindDeep(string name)
    {
        var scene = SceneManager.GetActiveScene();
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.name == name) return root;
            var hit = FindDeepRecursive(root.transform, name);
            if (hit != null) return hit.gameObject;
        }
        return null;
    }

    static Transform FindDeepRecursive(Transform node, string name)
    {
        if (node.name == name) return node;
        for (int i = 0; i < node.childCount; i++)
        {
            var hit = FindDeepRecursive(node.GetChild(i), name);
            if (hit != null) return hit;
        }
        return null;
    }

    void Update()
    {
#if ENABLE_INPUT_SYSTEM
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame)
        {
            if (MenuVisible) EnterFree();
            else ShowMenu();
        }
#endif
        // 关内构图自愈：被「视角重置」等外部操作打断时自动回到本关视角
        if (currentLevel >= 0 && camRoutine == null && cam != null)
        {
            if (Vector2.Distance((Vector2)cam.transform.position, (Vector2)focusTarget) > 0.08f ||
                Mathf.Abs(cam.orthographicSize - orthoTarget) > 0.05f)
                MoveCamera(focusTarget, orthoTarget);
        }
    }

    // ---------------------------------------------------------------- 对外 API

    /// <summary>钳形电流表关卡（第 7 关）只在「高压电工作业」类别下开放</summary>
    static bool ClampLevelAllowed => Sence6LevelSelect.SelectedVoltage == Sence6LevelSelect.VoltageKind.High;

    static bool LevelAllowed(int idx) => idx != ClampMeterFlow.LevelIndex || ClampLevelAllowed;

    int PrevAllowedLevel(int idx)
    {
        for (int i = idx - 1; i >= 0; i--) if (LevelAllowed(i)) return i;
        return -1;
    }

    int NextAllowedLevel(int idx)
    {
        for (int i = idx + 1; i < Levels.Length; i++) if (LevelAllowed(i)) return i;
        return -1;
    }

    public void EnterLevel(int idx)
    {
        idx = Mathf.Clamp(idx, 0, Levels.Length - 1);
        if (!LevelAllowed(idx)) return;   // 低压类别下不能进入高压专属的钳形电流表关卡
        currentLevel = idx;
        freeMode = false;
        SetMenuLock(false);
        InteractionLock.Clear();   // 全新开始：清掉任何未配对的全局交互锁

        EnsureData();
        ApplyVisibility(Levels[idx].keep, Levels[idx].hide);

        focusTarget = new Vector3(Levels[idx].focusX, Levels[idx].focusY, cam.transform.position.z);
        orthoTarget = Levels[idx].ortho;
        MoveCamera(focusTarget, orthoTarget);
        float contentWidth = 12.8f;
        var layoutDef = LayoutForColumn(Levels[idx].keep);
        if (layoutDef != null)
        {
            if (!layoutDef.sideBySideCards) contentWidth = 8f;                         // 接地电阻：两张卡上下叠放，视野更窄
            else if (layoutDef.column == 7) contentWidth = layoutDef.rightX - layoutDef.leftX + 4.8f;
        }
        UpdateCurtains(contentWidth, orthoTarget);

        if (pan != null) pan.enabled = false;
        if (zoomCanvas != null) zoomCanvas.SetActive(false);

        if (freeButton != null) freeButton.SetActive(false);
        if (bannerRoot != null) bannerRoot.gameObject.SetActive(true);
        RefreshBanner();
        FadePage(false);

        ResetLevelFlow(idx);
        Debug.Log($"[关卡模式] 进入第 {idx + 1} 关 · {Levels[idx].title}");
    }

    public void ShowMenu(bool instant = false)
    {
        currentLevel = -1;
        freeMode = false;
        EnsureData();
        ApplyVisibility(null);

        // 回到关卡选择 / 自由实训：指针表恢复成交流、直流都能测
        var pointerMeter = Object.FindAnyObjectByType<PointerMultimeterVoltage>();
        if (pointerMeter != null) pointerMeter.SetTarget(PointerMultimeterVoltage.MeasureTarget.Both);

        focusTarget = new Vector3(0f, focusY, cam.transform.position.z);
        orthoTarget = 5f;
        MoveCamera(focusTarget, orthoTarget);
        SetCurtainsActive(false);

        if (pan != null) pan.enabled = true;
        if (zoomCanvas != null) zoomCanvas.SetActive(true);

        if (bannerRoot != null) bannerRoot.gameObject.SetActive(false);
        if (freeButton != null) freeButton.SetActive(false);
        if (instant) { pageRoot.gameObject.SetActive(true); if (pageFade != null) pageFade.alpha = 1f; }
        else FadePage(true);
        SetMenuLock(true);
    }

    public void EnterFree()
    {
        ShowMenu();
        FadePage(false, then: () =>
        {
            if (pageRoot != null) pageRoot.gameObject.SetActive(false);
            if (freeButton != null) freeButton.SetActive(true);
        });
        freeMode = true;
        SetMenuLock(false);
    }

    // ---------------------------------------------------------------- 显隐
    readonly HashSet<GameObject> culled = new HashSet<GameObject>();
    static readonly HashSet<string> AlwaysVisibleRoots = new HashSet<string>
    { "未标题-1_0", "未标题-1_0 (1)", "未标题-1_0 (2)", "未标题-1_0 (3)", "Square", "层板线", "层板厚度", "Main Camera", "EventSystem", "关卡模式UI", "场景重置" };

    void ApplyVisibility(int[] keep, string[] hide = null)
    {
        // 低压类别不显示钳形电流表这一列（菜单 / 自由实训 / 关卡里都一样）
        if (!ClampLevelAllowed && (keep == null || System.Array.IndexOf(keep, ClampMeterFlow.LevelIndex + 1) >= 0))
            keep = new[] { 1, 2, 3, 4, 5, 6 };
        bool Keep(int c)
        {
            if (keep == null) return true;
            for (int i = 0; i < keep.Length; i++) if (keep[i] == c) return true;
            return false;
        }
        for (int c = 1; c <= ColumnCount; c++)
            if (columnGroups[c] != null)
                columnGroups[c].gameObject.SetActive(Keep(c));
        for (int i = 0; i < stationRefs.Count; i++)
        {
            var kv = stationRefs[i];
            if (kv.go != null) kv.go.SetActive(Keep(kv.column));
        }
        CullLeftovers(keep);
        ApplyStationLayouts(keep);
        ApplyExtraHides(hide);
    }

    /// <summary>
    /// 按关卡单独藏掉几个器材（列级显隐做不到的粒度）。
    /// 只动 <see cref="Stations"/> 里登记过的器材，这样下次切关卡时上面的循环还能把它们重新显示回来。
    /// </summary>
    void ApplyExtraHides(string[] hide)
    {
        if (hide == null) return;
        for (int i = 0; i < hide.Length; i++)
        {
            for (int s = 0; s < stationRefs.Count; s++)
            {
                var kv = stationRefs[s];
                if (kv.go != null && kv.go.name == hide[i]) { kv.go.SetActive(false); break; }
            }
        }
    }

    void CaptureStationLayouts()
    {
        if (stationLayoutsReady) return;
        bool complete = true;
        foreach (var def in StationLayouts)
        {
            Transform left = FindStationTransform(def.leftDevice);
            Transform right = FindStationTransform(def.rightDevice);
            Transform column = columnGroups[def.column];
            if (left == null && right == null) continue;   // 布局目标都不存在（如 接线端子排_展示），跳过不堵其它列
            if (column == null)
            {
                complete = false;
                continue;
            }
            if (left != null) RememberStationTransform(left);
            if (right != null) RememberStationTransform(right);
            foreach (Transform child in column) RememberStationTransform(child);
        }
        stationLayoutsReady = complete;
    }

    Transform FindStationTransform(string name)
    {
        foreach (var station in stationRefs)
            if (station.go != null && station.go.name == name) return station.go.transform;
        var go = FindDeep(name);
        return go != null ? go.transform : null;
    }

    void RememberStationTransform(Transform transform)
    {
        if (transform == null) return;
        foreach (var item in stationLayoutItems) if (item.transform == transform) return;
        stationLayoutItems.Add(new LayoutTransform
        {
            transform = transform,
            position = transform.localPosition,
            scale = transform.localScale
        });
    }

    void RestoreStationLayouts()
    {
        foreach (var item in stationLayoutItems)
        {
            if (item.transform == null) continue;
            item.transform.localPosition = item.position;
            item.transform.localScale = item.scale;
        }
        RebaseStationHomes();
    }

    /// <summary>
    /// 摆放完成后，把每个器材「放大检视」记的原位重设到当前位置。
    /// 否则「重置」按钮会把器材送回进场前的场景坐标（测试仪会掉到漏保边上、卡片里空出来）。
    /// </summary>
    void RebaseStationHomes()
    {
        foreach (var item in stationLayoutItems)
        {
            if (item.transform == null) continue;
            var inspect = item.transform.GetComponent<TapInspectDrag>();
            if (inspect != null) inspect.CaptureHomeFromLayout();
        }
    }

    /// <summary>按关卡保留的列号找该列的布局定义（没有定义返回 null）</summary>
    static StationLayoutDef LayoutForColumn(int[] keep)
    {
        if (keep == null || keep.Length != 1) return null;
        foreach (var candidate in StationLayouts)
            if (candidate.column == keep[0]) return candidate;
        return null;
    }

    void ApplyStationLayouts(int[] keep)
    {
        if (!stationLayoutsReady) return;
        RestoreStationLayouts();
        if (keep == null || keep.Length != 1) return;

        StationLayoutDef def = null;
        foreach (var candidate in StationLayouts)
            if (candidate.column == keep[0]) { def = candidate; break; }
        if (def == null) return;

        Transform left = FindStationTransform(def.leftDevice);
        Transform right = FindStationTransform(def.rightDevice);
        if (left == null || right == null) return;
        left.localPosition = new Vector3(def.leftX, def.leftY, left.localPosition.z);
        right.localPosition = new Vector3(def.rightX, def.rightY, right.localPosition.z);
        left.localScale = Vector3.Scale(StationHomeScale(left), new Vector3(def.leftScale.x, def.leftScale.y, 1f));
        right.localScale = Vector3.Scale(StationHomeScale(right), new Vector3(def.rightScale.x, def.rightScale.y, 1f));

        float centerX = (def.leftX + def.rightX) * 0.5f;
        float contentWidth = def.rightX - def.leftX + 4.8f;
        string upper = "陈列卡_C" + def.column + "_上";
        string lower = "陈列卡_C" + def.column + "_下";
        string upperShadow = "卡片阴影_C" + def.column + "_上";
        string lowerShadow = "卡片阴影_C" + def.column + "_下";
        string strip = "展站色条_" + def.column;
        string badge = "展站序号_" + def.column;
        string badgeText = "展站序号文字_" + def.column;

        foreach (var item in stationLayoutItems)
        {
            Transform t = item.transform;
            if (t == null || t == left || t == right) continue;
            float z = item.position.z;
            if (t.name == upper || t.name == lower || t.name == upperShadow || t.name == lowerShadow)
            {
                bool isUpper = t.name == upper || t.name == upperShadow;
                bool isShadow = t.name == upperShadow || t.name == lowerShadow;
                if (def.sideBySideCards)
                {
                    float x = isUpper ? def.leftX : def.rightX;
                    if (isShadow) x += 0.05f;
                    t.localPosition = new Vector3(x, -0.1f, z);
                    t.localScale = new Vector3(0.92f, 1.3f, 1f);
                }
                else
                {
                    t.localPosition = new Vector3(centerX, item.position.y, z);
                    float nativeWidth = isShadow ? 5.4f : 5f;
                    t.localScale = new Vector3(contentWidth / nativeWidth, 1f, 1f);
                }
            }
            else if (t.name == def.leftShadow || t.name == def.rightShadow)
            {
                bool isLeft = t.name == def.leftShadow;
                t.localPosition = new Vector3(isLeft ? def.leftX : def.rightX, -2.30f, z);
                t.localScale = new Vector3(item.scale.x * 1.25f, 0.34f, 1f);
            }
            else if (t.name == def.leftTitle || t.name == def.rightTitle)
            {
                bool isLeft = t.name == def.leftTitle;
                t.localPosition = new Vector3(isLeft ? def.leftX : def.rightX,
                    isLeft ? def.leftTitleY : def.rightTitleY, z);
            }
            else if (t.name == strip)
            {
                t.localPosition = new Vector3(centerX, def.sideBySideCards ? 2.76f : item.position.y, z);
                t.localScale = new Vector3(contentWidth, 0.05f, 1f);
            }
            else if (t.name == badge || t.name == badgeText)
            {
                float x = def.sideBySideCards ? def.leftX - 2f : centerX - contentWidth * 0.5f + 0.5f;
                t.localPosition = new Vector3(x, def.sideBySideCards ? 2.50f : item.position.y, z);
            }
        }

        RebaseStationHomes();   // 关卡布局摆好后再记一次原位，「重置」才不会把器材弹回原处
        ResetInspectToSlot(left);
        ResetInspectToSlot(right);
    }

    /// <summary>把可能停在半路（正在放大检视 / 被拖动）的器材收回本关的位置</summary>
    void ResetInspectToSlot(Transform t)
    {
        if (t == null) return;
        var inspect = t.GetComponent<TapInspectDrag>();
        if (inspect != null) inspect.ResetToHome();
    }

    Vector3 StationHomeScale(Transform transform)
    {
        foreach (var item in stationLayoutItems)
            if (item.transform == transform) return item.scale;
        return transform.localScale;
    }

    /// <summary>
    /// 流程脚本运行时生成的夹子/标签等不属于任何列组，按世界坐标归列裁剪；
    /// 回菜单时全部恢复。
    /// </summary>
    void CullLeftovers(int[] keep)
    {
        // 先恢复上一关裁剪掉的
        foreach (var go in culled)
            if (go != null) go.SetActive(true);
        culled.Clear();
        if (keep == null) return;

        var stationNames = new HashSet<string>();
        foreach (var s in Stations) stationNames.Add(s.name);

        var hiddenCenters = new List<float>();
        for (int c = 1; c <= ColumnCount; c++)
        {
            bool inKeep = false;
            for (int i = 0; i < keep.Length; i++) if (keep[i] == c) inKeep = true;
            if (!inKeep) hiddenCenters.Add(ColCenter[c - 1]);
        }
        if (hiddenCenters.Count == 0) return;

        var scene = SceneManager.GetActiveScene();
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root == null || AlwaysVisibleRoots.Contains(root.name) || stationNames.Contains(root.name)) continue;
            if (root.name.StartsWith("陈列") || root.name.StartsWith("关卡") || root.name.StartsWith("场景")) continue; // 陈列底板/列分组/UI
            if (culled.Contains(root)) continue;
            if (root.GetComponentInChildren<Canvas>(true) != null) continue;          // UI 不动
            // 流程脚本运行时生成的线夹/导线等（名字以器材前缀开头）按前缀归属列：
            // 所属列被隐藏时，无论线夹被拖到哪、离列中心多远，都一并隐藏，避免残留到其它关画面
            int flowCol = FlowColumnOf(root.name);
            if (flowCol > 0)
            {
                bool ownerKept = false;
                for (int i = 0; i < keep.Length; i++) if (keep[i] == flowCol) ownerKept = true;
                if (!ownerKept)
                {
                    root.SetActive(false);
                    culled.Add(root);
                }
                continue;
            }
            var anyR = root.GetComponentInChildren<Renderer>(true);
            if (anyR == null) continue;                                               // 无渲染不动
            float x = anyR.bounds.center.x;                                           // 用实际渲染位置判定（根在原点的运行时对象也能抓到）
            foreach (float hc in hiddenCenters)
            {
                if (Mathf.Abs(x - hc) <= 2.6f)
                {
                    root.SetActive(false);
                    culled.Add(root);
                    break;
                }
            }
        }
    }

    /// <summary>流程脚本运行时生成的根对象名字前缀 → 所属列（0 = 未知，走位置判定）</summary>
    static int FlowColumnOf(string name)
    {
        if (string.IsNullOrEmpty(name)) return 0;
        if (name.StartsWith("钳形电流表")) return 7;
        if (name.StartsWith("被测导线")) return 7;
        if (name.StartsWith("兆欧表_")) return 5;
        if (name.StartsWith("接地电阻_")) return 6;
        if (name.StartsWith("指针万用表")) return 4;
        if (name.StartsWith("万用表")) return 3;
        if (name.StartsWith("漏保测试线") || name.StartsWith("漏电保护") || name.StartsWith("漏电测试")) return 2;
        if (name.StartsWith("验电笔") || name.StartsWith("插座")) return 1;
        return 0;
    }

    void SetMenuLock(bool on)
    {
        if (on == menuLocked) return;
        menuLocked = on;
        if (on) InteractionLock.Lock();
        else InteractionLock.Unlock();
    }

    void MoveCamera(Vector3 pos, float ortho)
    {
        if (camRoutine != null) StopCoroutine(camRoutine);
        camRoutine = StartCoroutine(MoveCameraRoutine(pos, ortho));
    }

    IEnumerator MoveCameraRoutine(Vector3 pos, float ortho)
    {
        Vector3 p0 = cam.transform.position;
        float o0 = cam.orthographicSize;
        float t = 0f;
        while (t < animSeconds)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / animSeconds));
            cam.transform.position = Vector3.Lerp(p0, pos, k);
            cam.orthographicSize = Mathf.Lerp(o0, ortho, k);
            yield return null;
        }
        cam.transform.position = pos;
        cam.orthographicSize = ortho;
        camRoutine = null;
    }

    void FadePage(bool fadeIn, System.Action then = null)
    {
        if (fadeRoutine != null) StopCoroutine(fadeRoutine);
        fadeRoutine = StartCoroutine(FadeRoutine(fadeIn, then));
    }

    IEnumerator FadeRoutine(bool fadeIn, System.Action then)
    {
        if (fadeIn && pageRoot != null) pageRoot.gameObject.SetActive(true);
        if (pageFade != null)
        {
            float from = pageFade.alpha, to = fadeIn ? 1f : 0f;
            float t = 0f;
            while (t < 0.22f)
            {
                t += Time.unscaledDeltaTime;
                pageFade.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(t / 0.22f));
                yield return null;
            }
            pageFade.alpha = to;
        }
        if (!fadeIn && pageRoot != null) pageRoot.gameObject.SetActive(false);
        if (then != null) then();
        fadeRoutine = null;
    }

    void RefreshBanner()
    {
        if (bannerTitle != null) bannerTitle.text = Levels[currentLevel].title;
        if (bannerKicker != null)
        {
            int total = 0, rank = 0;
            for (int i = 0; i < Levels.Length; i++)
            {
                if (!LevelAllowed(i)) continue;
                total++;
                if (i <= currentLevel) rank++;
            }
            bannerKicker.text = $"实训项目  {rank:00} / {total:00}";
        }
        if (bannerSubtitle != null) bannerSubtitle.text = Levels[currentLevel].sub;
        if (bannerDots != null)
        {
            for (int i = 0; i < bannerDots.Length; i++)
            {
                if (bannerDots[i] == null) continue;
                if (!LevelAllowed(i)) { bannerDots[i].gameObject.SetActive(false); continue; }
                bannerDots[i].color = i == currentLevel ? LevelAccent(currentLevel) : i < currentLevel ? AccentSoft : Hex("#DCE4EE");
                bannerDots[i].rectTransform.sizeDelta = new Vector2(i == currentLevel ? 30f : 10f, 10f);
            }
        }
        if (bannerPrev != null) bannerPrev.interactable = PrevAllowedLevel(currentLevel) >= 0;
        if (bannerNext != null) bannerNext.interactable = NextAllowedLevel(currentLevel) >= 0;
    }

    void ResetLevelFlow(int idx)
    {
        // 指针表默认「交流 + 直流都能测」；只有进到 AC / DC 那两关时，下面才改成单目标，
        // 免得在别的关卡里拖指针表表笔时冒出「本关测的是交流电压」这种串台提示
        ResetPointerMeter(PointerMultimeterVoltage.MeasureTarget.Both, -1);

        switch (idx)
        {
            case 0: { var s = Object.FindAnyObjectByType<SocketHoleCheckManager>(); if (s != null) s.ResetChecks(); } break;
            case 1: { var l = Object.FindAnyObjectByType<LeakTesterSetupFlow>(); if (l != null) l.ResetFlow(); } break;
            case 2:
                {
                    var m = Object.FindAnyObjectByType<MultimeterContinuityTest>(); if (m != null) m.ResetTest();
                    var d = Object.FindAnyObjectByType<MultimeterDial>(); if (d != null) d.ResetDial();
                }
                break;
            case 3: ResetPointerMeter(PointerMultimeterVoltage.MeasureTarget.DcOnly, 3); break;
            case 4: { var g = Object.FindAnyObjectByType<MegohmmeterFlow>(); if (g != null) g.ResetFlow(); } break;
            case 5: { var e = Object.FindAnyObjectByType<EarthTesterSimulator>(); if (e != null) e.ResetFlow(); } break;
            case 6: { var c = Object.FindAnyObjectByType<ClampMeterFlow>(); if (c != null) c.ResetFlow(false); } break;
        }
    }

    /// <summary>指针表两关共用同一个组件：进关时告诉它这一关只认 AC 还是只认 DC，并把步骤卡挂到本关</summary>
    void ResetPointerMeter(PointerMultimeterVoltage.MeasureTarget target, int idx)
    {
        var p = Object.FindAnyObjectByType<PointerMultimeterVoltage>();
        if (p == null) return;
        p.SetTarget(target, idx);
        p.ResetMeasurement();
    }

    // ---------------------------------------------------------------- UI 构建工具
    static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    static RectTransform Stretch(RectTransform rt, float x0, float y0, float x1, float y1)
    {
        rt.anchorMin = new Vector2(x0, y0);
        rt.anchorMax = new Vector2(x1, y1);
        rt.offsetMin = new Vector2(0, 0);
        rt.offsetMax = new Vector2(0, 0);
        return rt;
    }

    Image Panel(Transform parent, string name, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.sprite = panelSprite;
        img.type = Image.Type.Sliced;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    Text MakeText(Transform parent, string name, string text, float size, Color color,
        TextAlignmentOptions align, bool bold = false)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        var t = go.AddComponent<Text>();
        t.font = UITheme.Font;
        t.text = text;
        t.fontSize = ClimbPole.UIScale.Text(Mathf.RoundToInt(size));
        t.color = color;
        t.alignment = ToAnchor(align);
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        if (bold) t.fontStyle = FontStyle.Bold;
        return t;
    }

    static TextAnchor ToAnchor(TextAlignmentOptions align)
    {
        switch (align)
        {
            case TextAlignmentOptions.Left: return TextAnchor.MiddleLeft;
            case TextAlignmentOptions.Right: return TextAnchor.MiddleRight;
            case TextAlignmentOptions.Center: return TextAnchor.MiddleCenter;
            case TextAlignmentOptions.TopLeft: return TextAnchor.UpperLeft;
            case TextAlignmentOptions.Top: return TextAnchor.UpperCenter;
            case TextAlignmentOptions.TopRight: return TextAnchor.UpperRight;
            case TextAlignmentOptions.BottomLeft: return TextAnchor.LowerLeft;
            case TextAlignmentOptions.Bottom: return TextAnchor.LowerCenter;
            case TextAlignmentOptions.BottomRight: return TextAnchor.LowerRight;
            default: return TextAnchor.MiddleLeft;
        }
    }

    Button MakeButton(Transform parent, string name, Color bgColor, System.Action onClick)
    {
        var img = Panel(parent, name, bgColor);
        img.raycastTarget = true;
        var outline = Panel(img.transform, "边框", CardLine);
        outline.sprite = outlineSprite;
        outline.rectTransform.anchorMin = Vector2.zero;
        outline.rectTransform.anchorMax = Vector2.one;
        outline.rectTransform.offsetMin = Vector2.zero;
        outline.rectTransform.offsetMax = Vector2.zero;
        outline.raycastTarget = false;
        var btn = img.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        var cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(0.97f, 0.98f, 0.99f, 1f);
        cb.pressedColor = new Color(0.90f, 0.92f, 0.94f, 1f);
        cb.selectedColor = Color.white;
        cb.disabledColor = new Color(0.80f, 0.83f, 0.85f, 1f);
        cb.fadeDuration = 0.08f;
        btn.colors = cb;
        btn.onClick.AddListener(() => { if (onClick != null) onClick(); });
        return btn;
    }

    void BuildCanvas()
    {
        var go = new GameObject("关卡模式UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = canvasSortingOrder;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = ClimbPole.UIScale.Reference;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
    }

    // ---------------------------------------------------------------- 关卡选择页
    void BuildPage()
    {
        var node = new GameObject("关卡选择页", typeof(RectTransform));
        var rt = (RectTransform)node.transform;
        rt.SetParent(canvas.transform, false);
        Stretch(rt, 0, 0, 1, 1);
        pageRoot = rt;
        pageFade = node.AddComponent<CanvasGroup>();

        var back = new GameObject("底色", typeof(RectTransform), typeof(Image));
        var brt = (RectTransform)back.transform;
        brt.SetParent(pageRoot, false);
        Stretch(brt, 0, 0, 1, 1);
        var bimg = back.GetComponent<Image>();
        bimg.color = PageBack;
        bimg.raycastTarget = true;

        // 本页所有尺寸都是照 1920×1080 设计稿写的，而画布参考分辨率是 UIScale.Reference（1536×864）。
        // 套一个 1920×1080 的容器整体缩放，页面才既不会横向溢出、竖向也能排满，
        // 关卡数量变化时只改下面的关卡表，不用再逐个挪数字。
        float designScale = Mathf.Min(ClimbPole.UIScale.Reference.x / 1920f,
                                      ClimbPole.UIScale.Reference.y / 1080f);
        var design = new GameObject("设计稿", typeof(RectTransform));
        var drt = (RectTransform)design.transform;
        drt.SetParent(pageRoot, false);
        drt.anchorMin = drt.anchorMax = new Vector2(0.5f, 0.5f);
        drt.pivot = new Vector2(0.5f, 0.5f);
        drt.anchoredPosition = Vector2.zero;
        drt.sizeDelta = new Vector2(1920f, 1080f);
        drt.localScale = new Vector3(designScale, designScale, 1f);
        Transform page = drt;

        var title = MakeText(page, "大标题", "电工实训", 58, TitleInk, TextAlignmentOptions.Left, true);
        Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(64f, -72f), new Vector2(900f, 74f));
        string voltageLabel = Sence6LevelSelect.SelectedVoltage == Sence6LevelSelect.VoltageKind.High ? "高压电工实操" : "低压电工实操";
        var sub = MakeText(page, "副标题", voltageLabel + " · 关卡选择", 25, SubInk, TextAlignmentOptions.Left);
        Place(sub.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(64f, -150f), new Vector2(900f, 40f));

        var shownLevels = new List<int>();
        for (int i = 0; i < Levels.Length; i++)
            if (LevelAllowed(i)) shownLevels.Add(i);
        var moduleText = MakeText(page, "模块数量", $"共 {shownLevels.Count} 个实训项目", 22, SubInk, TextAlignmentOptions.Right);
        Place(moduleText.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-64f, -86f), new Vector2(360f, 36f));

        // 关卡选择页也要能直接回选关大厅（进入关卡后由侧栏「退出到选关大厅」/子关「返回选关」负责）
        var hallBtn = MakeButton(page, "返回选关大厅", Accent, LevelExit.ToLevelSelect);
        Place((RectTransform)hallBtn.transform, new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-64f, -136f), new Vector2(220f, 52f));
        var hallTxt = MakeText(hallBtn.transform, "文字", "← 返回选关大厅", 22, Color.white, TextAlignmentOptions.Center, true);
        Stretch(hallTxt.rectTransform, 0, 0, 1, 1);
        var headerRule = Panel(page, "分隔线", CardLine);
        Place(headerRule.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -214f), new Vector2(1792f, 2f));

        // 卡片网格按关卡数自适应：行数多了就压缩卡高，整体在「分隔线 ~ 自由实训按钮」之间居中，
        // 以后再加关卡也不会顶到下面的按钮上
        const float cardW = 840f, gapX = 40f, gapY = 18f;
        const float designH = 1080f, gridTopInset = 236f, gridBottomInset = 172f, maxCardH = 154f;
        int rows = Mathf.Max(1, Mathf.CeilToInt(shownLevels.Count / 2f));
        float bandH = designH - gridTopInset - gridBottomInset;
        float cardH = Mathf.Min(maxCardH, (bandH - (rows - 1) * gapY) / rows);
        float totalH = rows * cardH + (rows - 1) * gapY;
        float bandCenterY = gridBottomInset + bandH * 0.5f - designH * 0.5f;   // 相对容器中心

        var grid = new GameObject("关卡卡片", typeof(RectTransform));
        var grt = (RectTransform)grid.transform;
        grt.SetParent(page, false);
        Stretch(grt, 0, 0, 1, 1);
        for (int i = 0; i < shownLevels.Count; i++)
        {
            int idx = shownLevels[i];
            int row = i / 2, col = i % 2;
            // 末行只剩一张时居中，不要偏在左边
            int inRow = Mathf.Min(2, shownLevels.Count - row * 2);
            float x = inRow == 1 ? 0f : (col == 0 ? -1 : 1) * (cardW / 2f + gapX / 2f);
            float y = bandCenterY + totalH * 0.5f - cardH * 0.5f - row * (cardH + gapY);

            var card = MakeButton(grid.transform, "关卡_" + (idx + 1), Color.white, () => EnterLevel(idx));
            Place((RectTransform)card.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(cardW, cardH));

            var accentStrip = Panel(card.transform, "分类色条", LevelAccent(idx));
            Place(accentStrip.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(6f, cardH - 32f));

            var badge = Panel(card.transform, "序号", AccentSoft);
            Place(badge.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(30f, 0f), new Vector2(76f, 76f));
            var num = MakeText(badge.transform, "数字", (idx + 1).ToString("D2"), 30, LevelAccent(idx), TextAlignmentOptions.Center, true);
            Stretch(num.rectTransform, 0, 0, 1, 1);

            var t = MakeText(card.transform, "标题", Levels[idx].title, 32, CardInk, TextAlignmentOptions.Left, true);
            Place(t.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(132f, 24f), new Vector2(570f, 46f));
            var s = MakeText(card.transform, "说明", Levels[idx].sub, 21, CardSubInk, TextAlignmentOptions.Left);
            Place(s.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(132f, -30f), new Vector2(500f, 34f));
            var action = MakeText(card.transform, "开始", "进入", 22, LevelAccent(idx), TextAlignmentOptions.Right, true);
            Place(action.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-90f, 0f), new Vector2(90f, 30f));
            var chev = MakeText(card.transform, "箭头", "›", 42, LevelAccent(idx), TextAlignmentOptions.Center);
            Place(chev.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-28f, 0f), new Vector2(44f, 58f));
        }

        var free = MakeButton(page, "自由实训", Accent, EnterFree);
        Place((RectTransform)free.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 56f), new Vector2(880f, 88f));
        var ftxt = MakeText(free.transform, "文字", "自由实训 · 浏览全部器材", 28, Color.white, TextAlignmentOptions.Center, true);
        Stretch(ftxt.rectTransform, 0, 0, 1, 1);
        var footer = MakeText(page, "操作说明", "选择实训项目开始操作，可随时返回重新练习", 18, SubInk, TextAlignmentOptions.Center);
        Place(footer.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(900f, 30f));
    }

    // ---------------------------------------------------------------- 关卡侧栏
    void BuildBanner()
    {
        var node = new GameObject("关卡侧栏", typeof(RectTransform));
        var rt = (RectTransform)node.transform;
        rt.SetParent(canvas.transform, false);
        Stretch(rt, 0, 0, 1, 1);
        bannerRoot = rt;
        bannerRoot.gameObject.SetActive(false);

        var bar = Panel(bannerRoot, "侧栏", Color.white);
        Place(bar.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(24f, 0f), new Vector2(268f, 640f));

        var accent = Panel(bar.transform, "强调条", Accent);
        Place(accent.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -2f), new Vector2(264f, 4f));

        var back = MakeButton(bar.transform, "返回", AccentSoft, () => ShowMenu());
        Place((RectTransform)back.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -28f), new Vector2(212f, 64f));
        var btxt = MakeText(back.transform, "文字", "←  返回关卡", 25, Accent, TextAlignmentOptions.Center, true);
        Stretch(btxt.rectTransform, 0, 0, 1, 1);

        bannerKicker = MakeText(bar.transform, "项目编号", "", 17, Accent, TextAlignmentOptions.Left, true);
        Place(bannerKicker.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -122f), new Vector2(212f, 28f));

        bannerTitle = MakeText(bar.transform, "标题", "", 22, CardInk, TextAlignmentOptions.Left, true);
        bannerTitle.horizontalOverflow = HorizontalWrapMode.Wrap;
        bannerTitle.verticalOverflow = VerticalWrapMode.Truncate;
        Place(bannerTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -158f), new Vector2(232f, 88f));

        bannerSubtitle = MakeText(bar.transform, "说明", "", 18, CardSubInk, TextAlignmentOptions.Left);
        bannerSubtitle.horizontalOverflow = HorizontalWrapMode.Wrap;
        bannerSubtitle.verticalOverflow = VerticalWrapMode.Truncate;
        Place(bannerSubtitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -254f), new Vector2(212f, 56f));

        var progress = new GameObject("关卡进度", typeof(RectTransform));
        var prt = (RectTransform)progress.transform;
        prt.SetParent(bar.transform, false);
        Place(prt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -338f), new Vector2(196f, 14f));
        bannerDots = new Image[Levels.Length];
        // 关卡多了以后固定 30 的间距会顶出侧栏，这里按数量收一收
        float dotStep = Mathf.Min(30f, 160f / Mathf.Max(1, Levels.Length - 1));
        for (int i = 0; i < Levels.Length; i++)
        {
            var dotGo = new GameObject("进度_" + (i + 1), typeof(RectTransform), typeof(Image));
            var dotRt = (RectTransform)dotGo.transform;
            dotRt.SetParent(prt, false);
            dotRt.anchorMin = dotRt.anchorMax = new Vector2(0.5f, 0.5f);
            dotRt.pivot = new Vector2(0.5f, 0.5f);
            dotRt.anchoredPosition = new Vector2((i - (Levels.Length - 1) * 0.5f) * dotStep, 0f);
            dotRt.sizeDelta = new Vector2(20f, 6f);
            var dot = dotGo.GetComponent<Image>();
            dot.sprite = panelSprite;
            dot.color = Chevron;
            dot.raycastTarget = false;
            bannerDots[i] = dot;
            if (!LevelAllowed(i)) dotGo.SetActive(false);
        }

        bannerPrev = MakeButton(bar.transform, "上一关", AccentSoft, () => { int p = PrevAllowedLevel(currentLevel); if (p >= 0) EnterLevel(p); });
        Place((RectTransform)bannerPrev.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -390f), new Vector2(212f, 66f));
        var ptxt = MakeText(bannerPrev.transform, "文字", "上一关", 24, Accent, TextAlignmentOptions.Center, true);
        Stretch(ptxt.rectTransform, 0, 0, 1, 1);

        bannerNext = MakeButton(bar.transform, "下一关", AccentSoft, () => { int n = NextAllowedLevel(currentLevel); if (n >= 0) EnterLevel(n); });
        Place((RectTransform)bannerNext.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -470f), new Vector2(212f, 66f));
        var ntxt = MakeText(bannerNext.transform, "文字", "下一关", 24, Accent, TextAlignmentOptions.Center, true);
        Stretch(ntxt.rectTransform, 0, 0, 1, 1);

        var exit = MakeButton(bar.transform, "退出选关", AccentSoft, LevelExit.ToLevelSelect);
        Place((RectTransform)exit.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -548f), new Vector2(212f, 62f));
        var etxt = MakeText(exit.transform, "文字", "退出到选关大厅", 22, Accent, TextAlignmentOptions.Center, true);
        Stretch(etxt.rectTransform, 0, 0, 1, 1);
    }

    // ---------------------------------------------------------------- 幕帘与自由模式小钮
    void BuildCurtains()
    {
        curtainL = BuildCurtain("幕帘_左");
        curtainR = BuildCurtain("幕帘_右");
        SetCurtainsActive(false);
    }

    RectTransform BuildCurtain(string name)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(canvas.transform, false);
        var img = go.GetComponent<Image>();
        img.color = CurtainInk;
        img.raycastTarget = false;
        return rt;
    }

    void SetCurtainsActive(bool on)
    {
        if (curtainL != null) curtainL.gameObject.SetActive(on);
        if (curtainR != null) curtainR.gameObject.SetActive(on);
    }

    void UpdateCurtains(float contentWidth, float ortho)
    {
        if (cam == null || curtainL == null) return;
        float viewW = 2f * ortho * cam.aspect;
        float frac = viewW > contentWidth ? (1f - contentWidth / viewW) * 0.5f : 0f;
        frac = Mathf.Clamp(frac, 0.10f, 0.40f);
        Stretch(curtainL, 0, 0, frac, 1);
        Stretch(curtainR, 1f - frac, 0, 1, 1);
        SetCurtainsActive(true);
    }

    void BuildFreeButton()
    {
        var btn = MakeButton(canvas.transform, "回到关卡", Color.white, () => ShowMenu());
        Place((RectTransform)btn.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -14f), new Vector2(132f, 44f));
        var t = MakeText(btn.transform, "文字", "关卡", 22, Accent, TextAlignmentOptions.Center, true);
        Stretch(t.rectTransform, 0, 0, 1, 1);
        freeButton = btn.gameObject;
        freeButton.SetActive(false);
    }
}




