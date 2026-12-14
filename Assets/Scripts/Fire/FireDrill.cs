using System;
using System.Collections;
using System.Collections.Generic;
using ClimbPole;
using Diangong.Hands;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 灭火操作小游戏 —— 对应视频里的「提、拔、握、压」四字口诀：
///   第 1 步 提：按住瓶身把灭火器提起来
///   第 2 步 拔：按住保险销拉环，朝拉环所在的那一侧（左或右）拔掉
///   第 3 步 握：抓住软管末端喷头拖动，把喷头对准火焰根部
///   第 4 步 压：按住压把持续喷射，直到火焰熄灭
/// 顺序不能乱：没拔销就去压把、没对准就压把，都会给出提示。
/// 由 <see cref="FireExtinguisherLevel"/> 在每轮答对后调用。
/// </summary>
[DisallowMultipleComponent]
public class FireDrill : MonoBehaviour
{
    public enum Step { Lift = 0, Pin = 1, Aim = 2, Press = 3, Done = 4 }

    // ---------------- 配色 ----------------
    static readonly Color Ink = new Color(0.93f, 0.96f, 0.99f, 1f);
    static readonly Color Muted = new Color(0.70f, 0.77f, 0.84f, 1f);
    static readonly Color Dim = new Color(0.50f, 0.58f, 0.66f, 1f);
    static readonly Color Amber = new Color(1f, 0.68f, 0.22f, 1f);
    static readonly Color Good = new Color(0.24f, 0.78f, 0.48f, 1f);
    static readonly Color Bad = new Color(0.89f, 0.35f, 0.30f, 1f);

    // ---------------- 保险销：各型号拉环在左/右不同 ----------------
    // off.x 决定拉环离阀体多远：数值越靠近 0，拉环越贴近阀体。
    // 之前五款都放得太远，拉环像悬在半空；现在按「拉环内沿刚好贴住阀体侧面」逐款校准过
    // （阀体绘制在保险销之上，轻微重叠会被阀体盖住，看起来就是插在阀体里）。
    struct PinStyle
    {
        public Vector2 frac;   // 拉环圆心在零件图中的归一化位置
        public bool right;     // 拉环在阀体右侧
        public Vector2 off;    // 拉环圆心相对压把转轴的偏移（z=1 时的像素）
        public float angle;    // 零件旋转角
    }
    static readonly Dictionary<string, PinStyle> PinStyles = new Dictionary<string, PinStyle>
    {
        { "干粉",     new PinStyle { frac = new Vector2(0.243f, 0.504f), right = false, off = new Vector2(-381f, 125f) } },
        { "二氧化碳", new PinStyle { frac = new Vector2(0.202f, 0.508f), right = false, off = new Vector2(-278f,  40f) } },
        { "泡沫",     new PinStyle { frac = new Vector2(0.579f, 0.187f), right = true,  off = new Vector2( 376f, 190f) } },
        { "水基型",   new PinStyle { frac = new Vector2(0.723f, 0.437f), right = true,  off = new Vector2( 470f, 195f) } },
        { "金属",     new PinStyle { frac = new Vector2(0.622f, 0.593f), right = true,  off = new Vector2( 470f, 195f) } },
    };

    static PinStyle PinStyleOf(string key)
    {
        PinStyle s;
        if (!string.IsNullOrEmpty(key) && PinStyles.TryGetValue(key, out s)) return s;
        return new PinStyle { frac = new Vector2(0.23f, 0.49f), right = false, off = new Vector2(-381f, 125f) };
    }

    // ---------------- 软管贴图两端（x 从左、y 从上，贴图内归一化） ----------------
    // 每张「喷射总成.png」都是「上端细管口接阀体 + 下端喇叭口喷火」。
    // 实测 5 张图得出；场景里 hoseFrac 有两条（二氧化碳、水基型）填到了贴图另一侧，
    // 会把整根软管挂反、喷口跑到瓶身另一侧，所以这里以贴图实测值为准。
    struct HoseEnds
    {
        public Vector2 tube;   // 接阀体的一端（细管口）
        public Vector2 horn;   // 喷口（喇叭口）
    }

    static readonly Dictionary<string, HoseEnds> HoseArt = new Dictionary<string, HoseEnds>
    {
        { "干粉",     new HoseEnds { tube = new Vector2(0.889f, 0.004f), horn = new Vector2(0.488f, 0.996f) } },
        { "二氧化碳", new HoseEnds { tube = new Vector2(0.083f, 0.001f), horn = new Vector2(0.595f, 0.997f) } },
        { "水基型",   new HoseEnds { tube = new Vector2(0.900f, 0.003f), horn = new Vector2(0.377f, 0.994f) } },
        { "泡沫",     new HoseEnds { tube = new Vector2(0.642f, 0.003f), horn = new Vector2(0.889f, 0.997f) } },
        { "金属",     new HoseEnds { tube = new Vector2(0.921f, 0.003f), horn = new Vector2(0.244f, 0.997f) } },
    };

    // ---------------- 布局常量（画布参考 1536x864） ----------------
    const float ExtW = 236f, ExtH = 344f;
    // 画布参考 1536x864，锚点取中心 -> 左下角是 (-768, -432)
    const float BaseX = -768f + 330f;   // 灭火器底座 x
    const float BaseY0 = -432f + 128f;  // 站在台面上的底座高度
    const float BaseY1 = -432f + 236f;  // 提起后的底座高度
    const float LiftNeed = 96f;        // 需要向上拖动的距离
    const float PinNeed = 88f;         // 保险销需要拔出的距离
    const float PressNeed = 1.15f;     // 需要按住的时间

    // ---------------- 瞄准模式：只有喷头对准火焰才触发灭火 ----------------
    [Header("瞄准模式：只有喷头对准火焰才灭火")]
    public bool requireNozzleAim = true;   // 关掉 = 旧行为（压把一按就灭火）
    public float aimEnterRange = 340f;     // 保留兼容：新判定改成 AimOk()（方向 + 射程）
    public float aimRange = 520f;          // 有效射程：喷头到火焰根部的距离上限

    [Header("喷头绕阀口转动")]
    public float nozzleAngleLimit = 100f;  // 软管绕阀口能转的最大角度（0 = 只能垂直下垂）
    public float nozzleDragSpeed = 180f;   // 拖动灵敏度：手指扫过一屏宽 = 转 180°
    public float nozzleGrabRadius = 90f;   // 喷头周围这个半径内按下，都算抓住喷头（画布单位）
    public float aimAngle = 24f;           // 喷口方向与「喷头 -> 火焰」方向的允许夹角
    public float nozzleDeadZone = 110f;    // 喷头离火焰这么近时不再算角度（已经怼在火焰根部上了）
    public float extinguishNeed = 1.15f;   // 对准后需要持续喷射多久才把火压灭（秒）
    public float flameRecoverRate = 0.7f;  // 没对准时火势回燃速度（1/秒）

    // ---------------- 运行时 ----------------
    Canvas canvas;
    RectTransform root, stage, extRoot, extPivot, pinHot, handleHot, aimRing, sprayLayer, dotsRoot, barRoot, partsRoot;
    Image extImage, pinImage, handleImage, aimImage, stageStrip, tipBack;
    // 零件模式：瓶体 / 喷射总成 / 阀座总成 / 上压把 / 保险销
    Image bodyImg, valveImg, handleImg, pinImg, hoseImg;
    RectTransform nozzleHandle;      // 软管末端（喷头）的透明拖拽手柄
    float nozzleAngle;               // 软管绕阀口转的角度：0 = 自然下垂，正 = 往右摆
    bool nozzleDragging;             // 正在拖喷头（区别于拖瓶身）
    float rigK = 1f;                 // 零件像素 -> 界面像素
    Vector2 baseRig;                 // 瓶底中心在零件坐标里的位置
    Vector2 nozzleRig;               // 喷口在零件坐标里的位置（保留给回退分支）
    Vector2 pinRest;                 // 保险销初始位置（UI）
    float handleAngle;               // 当前压把角度
    Text stepTag, stepTitle, stepHint, tipText, doneTitle, doneBody;
    Text aimLabel;                   // 瞄准环上方的「已对准 / 偏离」提示
    CanvasGroup group, doneGroup, extGroup;
    UIButton doneBtn;
    Image[] dots = new Image[4];

    // 手部动画
    RectTransform handRoot;
    Image handImage;
    HandPosePlayer handPose; // AI 骨骼手（UI 复刻版），按步骤切换握拳程度
    Coroutine handRoutine;
    bool handVisible;
    Vector2 handTargetPos;   // 手的目标位置：滑入过程中每帧向它靠近

    Step step = Step.Done;
    string modelKey;          // 当前型号（干粉 / 二氧化碳 …）
    int pinDir = -1;          // 拔销方向：-1 向左，+1 向右
    bool busy, holding, finished;
    float holdTime, liftOffset;
    float aimedTime;          // 对准火焰后累计的有效喷射时间
    float flameHealth = 1f;   // 当前火势：1 = 满火，0 = 熄灭
    float missTipCd;          // 「没对准」提示的冷却，避免每帧刷屏
    bool aimOkNow;            // 这一帧喷头是否对准火焰根部
    Vector2 targetLocal;      // 火焰根部在画布内的坐标
    Vector2 aimPos;           // 第 3 步对准后瓶身停的位置
    Vector2 basePoint;
    Sprite puffSprite;
    Action onComplete;
    Coroutine tipRoutine, sprayRoutine;

    // ================================================================
    //  创建
    // ================================================================
    public static FireDrill Create(Transform parent)
    {
        var go = new GameObject("灭火操作", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var d = go.AddComponent<FireDrill>();
        d.canvas = parent.GetComponentInParent<Canvas>();
        d.Build();
        return d;
    }

    static RectTransform Node(Transform p, string n)
    {
        var go = new GameObject(n, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(p, false);
        return rt;
    }

    static RectTransform Place(RectTransform rt, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
    {
        rt.anchorMin = aMin; rt.anchorMax = aMax;
        rt.offsetMin = oMin; rt.offsetMax = oMax;
        return rt;
    }

    static Text Label(Transform p, string t, int size, Color c, TextAnchor a, bool bold = false)
    {
        var rt = Node(p, "Label");
        var x = rt.gameObject.AddComponent<Text>();
        x.font = FireExtinguisherLevel.UiFont;
        x.text = t;
        x.fontSize = size;
        x.color = c;
        x.alignment = a;
        x.horizontalOverflow = HorizontalWrapMode.Wrap;
        x.verticalOverflow = VerticalWrapMode.Overflow;
        x.raycastTarget = false;
        x.supportRichText = true;
        if (bold) x.fontStyle = FontStyle.Bold;
        return x;
    }

    void Build()
    {
        root = (RectTransform)transform;
        Place(root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        // ---- 台面 ----
        var strip = Node(root, "台面");
        Place(strip, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(0f, 104f));
        stageStrip = strip.gameObject.AddComponent<Image>();
        stageStrip.color = new Color(0.03f, 0.05f, 0.08f, 0.72f);
        stageStrip.raycastTarget = false;

        var line = Node(root, "台沿线");
        Place(line, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 104f), new Vector2(0f, 106f));
        var lineImg = line.gameObject.AddComponent<Image>();
        lineImg.color = new Color(1f, 1f, 1f, 0.10f);
        lineImg.raycastTarget = false;

        // ---- 步骤条 ----
        var bar = Node(root, "步骤条");
        barRoot = bar;
        Place(bar, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-362f, -186f), new Vector2(362f, -96f));
        var barBg = bar.gameObject.AddComponent<Image>();
        barBg.sprite = SpriteFactory.RoundedSlice(14, new Color(0.04f, 0.07f, 0.11f, 0.88f), new Color(1f, 1f, 1f, 0.10f), 2f);
        barBg.type = Image.Type.Sliced;
        barBg.raycastTarget = false;

        stepTag = Label(bar, "第 1 步", 20, Amber, TextAnchor.MiddleLeft, true);
        Place(stepTag.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -44f), new Vector2(110f, -12f));

        stepTitle = Label(bar, "提", 30, Ink, TextAnchor.MiddleLeft, true);
        Place(stepTitle.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(104f, -52f), new Vector2(200f, -8f));

        stepHint = Label(bar, "", 20, Muted, TextAnchor.MiddleLeft);
        Place(stepHint.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(196f, 8f), new Vector2(-146f, -10f));

        dotsRoot = Node(bar, "进度点");
        Place(dotsRoot, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-118f, -9f), new Vector2(-20f, 9f));

        // ---- 底部提示 ----
        var tipLayer = Node(root, "提示层");
        Place(tipLayer, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var tipCanvas = tipLayer.gameObject.AddComponent<Canvas>();
        tipCanvas.overrideSorting = true;
        tipCanvas.sortingOrder = 340;    // 主画布是 320，必须比它大才能盖住瓶身

        var tipBg = Node(tipLayer, "提示底");
        Place(tipBg, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-390f, 110f), new Vector2(390f, 164f));
        tipBack = tipBg.gameObject.AddComponent<Image>();
        // 用固定尺寸的圆角贴图 + Simple 拉伸，避免无边框切片被裁成空网格
        tipBack.sprite = SpriteFactory.Rounded(780, 54, 18, new Color(0.02f, 0.04f, 0.07f, 0.90f));
        tipBack.type = Image.Type.Simple;
        tipBack.raycastTarget = false;

        tipText = Label(tipLayer, "", 19, Dim, TextAnchor.MiddleCenter);
        Place(tipText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-380f, 118f), new Vector2(380f, 158f));

        // ---- 瞄准环（火焰根部）----
        aimRing = Node(root, "瞄准环");
        var ring = aimRing.gameObject.AddComponent<Image>();
        ring.sprite = SpriteFactory.Ring(120, 4, new Color(1f, 0.72f, 0.28f, 0.9f));
        ring.raycastTarget = false;
        aimImage = ring;
        aimRing.sizeDelta = new Vector2(120f, 120f);
        aimRing.anchorMin = new Vector2(0.5f, 0.5f);
        aimRing.anchorMax = new Vector2(0.5f, 0.5f);
        aimRing.pivot = new Vector2(0.5f, 0.5f);
        aimRing.gameObject.SetActive(false);

        // 瞄准环上方的状态字：喷头是否对准火焰（只有对准了喷射才有效）
        aimLabel = Label(root, "", 17, Amber, TextAnchor.MiddleCenter, true);
        aimLabel.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        aimLabel.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        aimLabel.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        aimLabel.rectTransform.sizeDelta = new Vector2(240f, 26f);
        aimLabel.rectTransform.anchoredPosition = Vector2.zero;
        aimLabel.raycastTarget = false;   // 别挡住拖拽
        aimLabel.gameObject.SetActive(false);

        // ---- 喷射层 ----
        sprayLayer = Node(root, "喷射层");
        Place(sprayLayer, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        sprayLayer.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
        puffSprite = SoftDot(64);

        // ---- 灭火器 ----
        // extRoot 的原点 = 瓶底中心；零件按 rig 像素坐标摆进去，统一乘 rigK 缩放到界面尺寸。
        extRoot = Node(root, "灭火器");
        extRoot.anchorMin = new Vector2(0.5f, 0.5f);
        extRoot.anchorMax = new Vector2(0.5f, 0.5f);
        extRoot.pivot = new Vector2(0.5f, 0f);
        extRoot.sizeDelta = Vector2.zero;
        extRoot.anchoredPosition = new Vector2(BaseX, BaseY0);
        extGroup = extRoot.gameObject.AddComponent<CanvasGroup>();

        // 兜底：没有零件数据时用整张图标
        extPivot = Node(extRoot, "整机");
        extPivot.anchorMin = new Vector2(0.5f, 0f);
        extPivot.anchorMax = new Vector2(0.5f, 0f);
        extPivot.pivot = new Vector2(0.5f, 0f);
        extPivot.sizeDelta = new Vector2(ExtW, ExtH);
        extPivot.anchoredPosition = Vector2.zero;
        extImage = extPivot.gameObject.AddComponent<Image>();
        extImage.preserveAspect = true;
        extImage.raycastTarget = true;

        var bodyDrag = extPivot.gameObject.AddComponent<DrillDrag>();
        bodyDrag.onBegin = OnBodyBegin;
        bodyDrag.onDrag = OnBodyDrag;
        bodyDrag.onEnd = OnBodyEnd;

        partsRoot = Node(extRoot, "零件");
        partsRoot.anchorMin = new Vector2(0.5f, 0f);
        partsRoot.anchorMax = new Vector2(0.5f, 0f);
        partsRoot.pivot = new Vector2(0.5f, 0f);
        partsRoot.sizeDelta = Vector2.zero;
        partsRoot.anchoredPosition = Vector2.zero;

        // 保险销热点（零件模式下叠在真件上，只做提示环）
        pinHot = Node(extRoot, "保险销提示");
        pinHot.anchorMin = new Vector2(0.5f, 0f);
        pinHot.anchorMax = new Vector2(0.5f, 0f);
        pinHot.sizeDelta = new Vector2(56f, 56f);
        pinImage = pinHot.gameObject.AddComponent<Image>();
        pinImage.sprite = SpriteFactory.Ring(56, 3, new Color(1f, 0.85f, 0.35f, 0.95f));
        pinImage.raycastTarget = true;
        var pinDrag = pinHot.gameObject.AddComponent<DrillDrag>();
        pinDrag.onBegin = OnPinBegin;
        pinDrag.onDrag = OnPinDrag;
        pinDrag.onEnd = OnPinEnd;
        pinHot.gameObject.SetActive(false);

        // 压把热点
        handleHot = Node(extRoot, "压把提示");
        handleHot.anchorMin = new Vector2(0.5f, 0f);
        handleHot.anchorMax = new Vector2(0.5f, 0f);
        handleHot.sizeDelta = new Vector2(68f, 40f);
        handleImage = handleHot.gameObject.AddComponent<Image>();
        handleImage.sprite = SpriteFactory.RoundedSlice(14, new Color(1f, 0.62f, 0.2f, 0.10f), new Color(1f, 0.72f, 0.28f, 0.95f), 2.5f);
        handleImage.type = Image.Type.Sliced;
        handleImage.raycastTarget = true;
        var press = handleHot.gameObject.AddComponent<DrillPress>();
        press.onDown = OnPressDown;
        press.onUp = OnPressUp;
        handleHot.gameObject.SetActive(false);

        BuildDots();
        BuildDone();
        BuildHand();

        // 层级：雾要在瓶身之上，提示文字和完成层在最上层
        aimRing.SetAsLastSibling();   // 准星要压在瓶身之上，但不能盖住雾
        sprayLayer.SetAsLastSibling();
        barRoot.SetAsLastSibling();
        aimLabel.transform.SetAsLastSibling();
        tipText.transform.SetAsLastSibling();
        ((RectTransform)doneGroup.transform).SetAsLastSibling();
    }

    void BuildHand()
    {
        handRoot = Node(root, "第一人称手");
        Place(handRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(200f, 320f));

        // AI 骨骼手：把分层手 prefab 复刻成 UI Image 层级（HandPosePlayer 的 Transform 驱动对 RectTransform 同样有效）
        var prefab = Resources.Load<GameObject>("Hand/Hand_Rig");
        if (prefab != null)
        {
            // prefab 整手高约 0.45 世界单位（45px）；放大到约 160px 与灭火器相称。
            // 根的枢轴在手臂底部、掌心在其上方，故整体下移让掌心落在 handRoot 锚点（=目标握持点）。
            const float handZoom = 3.5f;
            var holder = Node(handRoot, "AI手缩放");
            holder.localScale = Vector3.one * handZoom;
            holder.anchoredPosition = new Vector2(0f, -95f);  // 让掌心对齐握持点
            CopyAiHandTree(prefab.transform, holder);
            handPose = holder.gameObject.AddComponent<HandPosePlayer>();
            handPose.pixelsPerUnit = 100f;
            handPose.EnsureReady();
            SetHandGrip(1f);   // 默认握紧
        }
        else
        {
            // 回退：没有 AI 手资源时用原来的静态握拳图
            Sprite hand = SpriteFactory.Art("grip_hand");
            if (hand == null) hand = CreateSimpleHandSprite();
            const float h = 300f;
            float w = hand != null ? h * hand.rect.width / hand.rect.height : 160f;
            var imgNode = Node(handRoot, "手");
            handImage = imgNode.gameObject.AddComponent<Image>();
            handImage.sprite = hand;
            handImage.preserveAspect = true;
            handImage.raycastTarget = false;
            Place(handImage.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-w * 0.5f, -h * 0.86f), new Vector2(w * 0.5f, h * 0.14f));
        }

        handRoot.gameObject.SetActive(false);
    }

    /// <summary>把 AI 手 prefab 的 SpriteRenderer 层级复刻为 UI Image（局部位移由世界单位换算成像素）。</summary>
    static void CopyAiHandTree(Transform src, Transform dstParent)
    {
        var go = new GameObject(src.name, typeof(RectTransform));
        go.transform.SetParent(dstParent, false);
        var dr = (RectTransform)go.transform;
        dr.localPosition = src.localPosition * 100f;   // prefab 世界单位 -> UI 像素
        dr.localRotation = src.localRotation;
        dr.localScale = src.localScale;

        var sr = src.GetComponent<SpriteRenderer>();
        if (sr != null && sr.sprite != null)
        {
            var img = go.AddComponent<Image>();
            img.sprite = sr.sprite;
            img.color = sr.color;
            img.raycastTarget = false;
            img.preserveAspect = true;
            var r = sr.sprite.rect;
            dr.sizeDelta = new Vector2(r.width, r.height);
            Vector2 p = sr.sprite.pivot / Mathf.Max(1f, sr.sprite.pixelsPerUnit);
            dr.pivot = new Vector2(Mathf.Clamp01(p.x / Mathf.Max(1f, r.width)),
                                   Mathf.Clamp01(p.y / Mathf.Max(1f, r.height)));
            img.type = Image.Type.Simple;
        }
        for (int i = 0; i < src.childCount; i++) CopyAiHandTree(src.GetChild(i), dr);
    }

    /// <summary>设置 AI 手握拳程度（0=张开，1=握紧）；静态图回退时无操作。</summary>
    void SetHandGrip(float t)
    {
        if (handPose != null) handPose.SetGrip01(t);
    }

    Sprite CreateSimpleHandSprite()
    {
        int w = 160, h = 300;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        var px = new Color32[w * h];

        // 绘制简单的手部形状（肤色）
        Color32 skinColor = new Color32(255, 220, 190, 255);
        Color32 shadowColor = new Color32(230, 200, 170, 255);

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float nx = (x - w * 0.5f) / (w * 0.5f);
                float ny = (y - h * 0.25f) / (h * 0.75f);

                // 拳头部分（圆形）
                float fistDist = Mathf.Sqrt(nx * nx + (ny - 0.3f) * (ny - 0.3f));

                // 手臂部分（矩形）
                bool isArm = Mathf.Abs(nx) < 0.4f && ny < 0.2f && ny > -0.8f;

                // 手指部分
                bool isFinger = false;
                if (ny > 0.5f && ny < 0.9f)
                {
                    float fingerX = nx + 0.3f;
                    if (fingerX > 0f && fingerX < 0.6f && ny < 0.85f)
                        isFinger = true;
                }

                if (fistDist < 0.5f || isArm || isFinger)
                {
                    // 添加一些阴影
                    if (nx > 0.2f || ny < -0.5f)
                        px[y * w + x] = shadowColor;
                    else
                        px[y * w + x] = skinColor;
                }
                else
                {
                    px[y * w + x] = new Color32(0, 0, 0, 0);
                }
            }
        }

        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
    }

    /// <summary>显示 / 收起手：显示时从下方滑入到 targetPos，之后用 UpdateHandPosition 让它跟着操作对象走。
    /// grip 为 AI 手的握拳程度（0 张开 / 1 握紧）；静态图回退时忽略。</summary>
    void ShowHand(bool show, Vector2 targetPos, float rotation, float grip = 1f)
    {
        if (handRoot == null) return;

        handTargetPos = targetPos;
        handRoot.localRotation = Quaternion.Euler(0f, 0f, rotation);
        if (show) SetHandGrip(grip);   // 每次显示都按当前步骤设定握拳程度

        if (show && !handVisible)
        {
            if (handRoutine != null) StopCoroutine(handRoutine);
            handRoutine = StartCoroutine(HandIn());
        }
        else if (!show && handVisible)
        {
            if (handRoutine != null) StopCoroutine(handRoutine);
            handRoutine = StartCoroutine(HandOut());
        }
    }

    IEnumerator HandIn()
    {
        handRoot.gameObject.SetActive(true);
        handVisible = true;

        Vector2 from = handTargetPos + new Vector2(0f, -220f);
        handRoot.anchoredPosition = from;

        float t = 0f;
        while (t < 0.2f)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / 0.2f);
            k = 1f - Mathf.Pow(1f - k, 3f); // easeOutCubic

            handRoot.anchoredPosition = Vector2.Lerp(from, handTargetPos, k);
            handRoot.localScale = Vector3.one * Mathf.Lerp(0.8f, 1f, k);
            yield return null;
        }

        handRoot.anchoredPosition = handTargetPos;
        handRoot.localScale = Vector3.one;
        handRoutine = null;
    }

    IEnumerator HandOut()
    {
        Vector2 from = handRoot.anchoredPosition;
        Vector2 to = from + new Vector2(0f, -220f);

        float t = 0f;
        while (t < 0.15f)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / 0.15f);
            k = k * k * k; // easeInCubic

            handRoot.anchoredPosition = Vector2.Lerp(from, to, k);
            handRoot.localScale = Vector3.one * Mathf.Lerp(1f, 0.8f, k);
            yield return null;
        }

        handRoot.gameObject.SetActive(false);
        handVisible = false;
        handRoutine = null;
    }

    /// <summary>让已经显示的手跟着某个位置走；滑入 / 滑出动画进行中只更新目标，不打断动画。</summary>
    void UpdateHandPosition(Vector2 pos, float rotation)
    {
        if (handRoot == null || !handVisible) return;

        handTargetPos = pos;
        handRoot.localRotation = Quaternion.Euler(0f, 0f, rotation);
        if (handRoutine == null) handRoot.anchoredPosition = pos;
    }

    void HideHand()
    {
        if (handRoot == null || !handVisible) return;
        ShowHand(false, handRoot.anchoredPosition, handRoot.localEulerAngles.z);
    }

    // ---- 各步骤手该在的位置（都是画布中心坐标系，与 extRoot.anchoredPosition 同一个空间）----

    /// <summary>保险销提示环挂在灭火器下面，它的坐标要加上灭火器自身的位置才是画布里的位置。</summary>
    Vector2 PinHandPos()
    {
        return extRoot.anchoredPosition + pinHot.anchoredPosition;
    }

    /// <summary>手臂朝拉环的反方向斜着拖：往左拔手朝右下，往右拔手朝左下。</summary>
    float PinHandAngle()
    {
        return pinDir > 0 ? -35f : 35f;
    }

    /// <summary>压把：握在上压把中段靠把尾那一侧，压把转动时手跟着转。</summary>
    Vector2 HandleHandPos()
    {
        if (handleImg == null) return extRoot.anchoredPosition + new Vector2(0f, ExtH * 1.02f);

        var rt = handleImg.rectTransform;
        Rect r = rt.rect;                   // 以转轴为原点，中点在哪一侧把身就朝哪一侧伸
        Vector2 local = r.center + new Vector2(Mathf.Sign(r.center.x) * r.width * 0.15f, 0f);
        // extRoot.InverseTransformPoint 得到的是相对灭火器底座的原点偏移，
        // 而手是 root（画布）下的节点，必须再加上灭火器在画布里的位置，否则手会飞到屏幕顶部。
        return extRoot.anchoredPosition + (Vector2)extRoot.InverseTransformPoint(rt.TransformPoint(local));
    }

    void BuildDots()
    {
        for (int i = 0; i < 4; i++)
        {
            var d = Node(dotsRoot, "点" + i);
            var img = d.gameObject.AddComponent<Image>();
            img.sprite = SpriteFactory.Circle(16, Color.white);
            img.raycastTarget = false;
            d.sizeDelta = new Vector2(16f, 16f);
            d.anchorMin = new Vector2(1f, 0.5f);
            d.anchorMax = new Vector2(1f, 0.5f);
            d.anchoredPosition = new Vector2(-(3 - i) * 26f - 10f, 0f);
            dots[i] = img;
        }
    }

    void BuildDone()
    {
        var done = Node(root, "完成层");
        Place(done, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        doneGroup = done.gameObject.AddComponent<CanvasGroup>();
        doneGroup.alpha = 0f;
        doneGroup.blocksRaycasts = false;

        var card = Node(done, "完成卡");
        Place(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-300f, -120f), new Vector2(300f, 120f));
        var bg = card.gameObject.AddComponent<Image>();
        bg.sprite = SpriteFactory.RoundedSlice(18, new Color(0.06f, 0.09f, 0.13f, 0.98f), new Color(1f, 1f, 1f, 0.14f), 2f);
        bg.type = Image.Type.Sliced;
        bg.raycastTarget = true;

        doneTitle = Label(card, "火已扑灭", 34, Good, TextAnchor.MiddleCenter, true);
        Place(doneTitle.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -76f), new Vector2(-20f, -26f));

        doneBody = Label(card, "", 20, Muted, TextAnchor.MiddleCenter);
        Place(doneBody.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(26f, 86f), new Vector2(-26f, -84f));

        doneBtn = FireExtinguisherLevel.MakeButton(card, "下一轮", 22, new Color(0.16f, 0.45f, 0.32f, 0.95f), null);
        Place(doneBtn.rect, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-96f, 24f), new Vector2(96f, 76f));
    }

    // ================================================================
    //  零件装配：瓶体 + 喷射总成 + 阀座总成 + 上压把 + 保险销
    // ================================================================
    void ClearParts()
    {
        if (partsRoot == null) return;
        for (int i = partsRoot.childCount - 1; i >= 0; i--)
            Destroy(partsRoot.GetChild(i).gameObject);
        bodyImg = null; valveImg = null; handleImg = null; pinImg = null; hoseImg = null;
        nozzleHandle = null;
    }

    /// <summary>零件坐标（y 向下）-> extRoot 局部坐标（y 向上，原点在瓶底中心）。</summary>
    Vector2 RigToUi(Vector2 rig)
    {
        return new Vector2((rig.x - baseRig.x) * rigK, -(rig.y - baseRig.y) * rigK);
    }

    Image MakePart(string name, Sprite sp, float pxScale, Vector2 anchorPx, Vector2 rigPos)
    {
        var rt = Node(partsRoot, name);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
        float w = Mathf.Max(1f, sp.rect.width), h = Mathf.Max(1f, sp.rect.height);
        rt.sizeDelta = new Vector2(w * pxScale, h * pxScale);
        rt.pivot = new Vector2(anchorPx.x / w, 1f - anchorPx.y / h);
        rt.anchoredPosition = RigToUi(rigPos);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = sp;
        img.raycastTarget = false;
        return img;
    }

    void BuildRig(FireExtinguisherLevel.ExtRig rig)
    {
        ClearParts();
        bool ok = rig != null && rig.ready;
        extPivot.gameObject.SetActive(!ok);
        extImage.enabled = !ok;
        if (!ok)
        {
            rigK = 1f;
            baseRig = Vector2.zero;
            nozzleRig = new Vector2(0f, -ExtH);      // 瓶顶
            pinImage.raycastTarget = true;
            return;
        }

        float z = rig.z > 0f ? rig.z : 1f;
        float bodyScale = 2.4f * z;
        float handleScale = 0.68f * z;
        float pinScale = 0.58f * z;

        Vector2 bodyPx = new Vector2(rig.body.rect.width, rig.body.rect.height);
        float bottleRig = Mathf.Max(1f, (bodyPx.y - rig.dome.y) * bodyScale);
        rigK = ExtH / bottleRig;
        baseRig = new Vector2(rig.stem.x, rig.stem.y + bottleRig);

        Vector2 valvePx = new Vector2(rig.valve.rect.width, rig.valve.rect.height);
        Vector2 pivotRig = new Vector2(valvePx.x * 0.274f, valvePx.y * 0.294f);

        // 瓶体
        bodyImg = MakePart("瓶体", rig.body, bodyScale * rigK, rig.dome, rig.stem);
        bodyImg.raycastTarget = true;
        var bd = bodyImg.gameObject.AddComponent<DrillDrag>();
        bd.onBegin = OnBodyBegin; bd.onDrag = OnBodyDrag; bd.onEnd = OnBodyEnd;

        // 喷射总成：用贴图实测的两端定位 —— 细管口挂在阀体上，喇叭口（喷口）垂在下面。
        // 注意：贴图就是实物照片的原样（干粉 / 水基型 / 金属的软管本来就垂在瓶身左侧，
        // 二氧化碳在右侧），所以默认不镜像，翻了就成镜像照片了。hoseFlip 只作手动兜底。
        Vector2 hosePx = new Vector2(rig.hose.rect.width, rig.hose.rect.height);
        Vector2 tubeFrac = rig.hoseFrac, hornFrac = rig.nozzleFrac;
        HoseEnds ends;
        if (!string.IsNullOrEmpty(modelKey) && HoseArt.TryGetValue(modelKey, out ends))
        {
            tubeFrac = ends.tube;
            hornFrac = ends.horn;
        }
        bool mirrorHose = rig.hoseFlip;
        Vector2 hoseAnchor = new Vector2(tubeFrac.x * hosePx.x, tubeFrac.y * hosePx.y);

        // 软管长度：按「管口挂在阀体、喷口垂到瓶底上方」反算缩放。
        // 以前是固定 1.4 倍，五款型号的软管都只垂到瓶身一半，黑色喷口就浮在标签中间，
        // 远看像瓶身上的一道斜划痕；现在按贴图里「管口 -> 喷口」的真实跨度缩放，软管自然垂到底。
        float hoseTopY = rig.stem.y * 0.47f;                                  // 管口在零件坐标里的 y
        float topUi = (baseRig.y - hoseTopY) * rigK;                          // 管口的界面 y（≈阀体下沿）
        float bottomUi = ExtH * 0.10f;                                        // 喷口停在瓶底上方 10%
        float spanPx = Mathf.Max(1f, (hornFrac.y - tubeFrac.y) * hosePx.y);   // 贴图里管口到喷口的像素跨度
        float hoseScale = Mathf.Max(60f, topUi - bottomUi) / (spanPx * rigK);

        // 接头横向位置：贴图里的软管是从接头往某一侧展开的（干粉 / 泡沫 / 金属往左、二氧化碳往右）。
        // 按「软管外沿比瓶身再往外出 6px」放接头，喷头才不会压在标签上。
        float bottleHalfW = bodyPx.x * bodyScale * rigK * 0.5f;   // 瓶身半宽（界面像素）
        float hoseW = hosePx.x * hoseScale * rigK;               // 软管整体宽度（界面像素）
        bool hoseToLeft = tubeFrac.x > 0.5f;                     // 贴图里软管在接头左侧展开
        float hoseSpread = (hoseToLeft ? tubeFrac.x : 1f - tubeFrac.x) * hoseW;
        float hoseDx = (hoseToLeft ? -1f : 1f) * (bottleHalfW + 6f - hoseSpread);
        // 管口必须挂在阀体上：软管放大后 hoseSpread 会超过瓶身半宽，上面那条公式会把管口推到瓶身外，
        // 接头就悬在半空（二氧化碳最明显）。这里限制接头只能在瓶顶中轴附近摆动，超出部分交给阀体遮住。
        hoseDx = Mathf.Clamp(hoseDx, -bottleHalfW * 0.45f, bottleHalfW * 0.45f);
        float hoseX = baseRig.x + hoseDx / rigK;
        Vector2 hosePos = new Vector2(hoseX, hoseTopY);
        hoseImg = MakePart("喷射总成", rig.hose, hoseScale * rigK, hoseAnchor, hosePos);
        if (mirrorHose) hoseImg.rectTransform.localScale = new Vector3(-1f, 1f, 1f);

        // 喷头拖拽手柄：挂在软管末端的喇叭口上，供第 3 步抓住转动。
        // 注意：它现在是软管的子节点 —— 软管绕阀口转的时候，手柄和喷口位置自动跟着走。
        var hr = hoseImg.rectTransform;
        var hn = Node(hr, "喷头手柄");
        hn.anchorMin = hn.anchorMax = Vector2.zero;
        hn.pivot = new Vector2(0.5f, 0.5f);
        hn.sizeDelta = new Vector2(52f, 52f);                     // 抓取区：盖住喇叭口
        hn.anchoredPosition = new Vector2(hornFrac.x * hr.rect.width,
                                          (1f - hornFrac.y) * hr.rect.height);
        var hnImg = hn.gameObject.AddComponent<Image>();
        // 半透明小圈标出「喷头」位置：第 3 步要抓的就是这里，看不见就没法判断对没对准
        hnImg.sprite = SpriteFactory.Ring(48, 2, new Color(1f, 0.93f, 0.75f, 0.55f));
        hnImg.color = Color.white;
        hnImg.raycastTarget = true;
        var hd = hn.gameObject.AddComponent<DrillDrag>();
        hd.onBegin = OnNozzleBegin; hd.onDrag = OnNozzleDrag; hd.onEnd = OnNozzleEnd;
        nozzleHandle = hn;
        hn.gameObject.SetActive(false);

        // 每轮开始软管都是自然下垂（0 = 垂直向下），第 3 步再拖动绕阀口转
        SetNozzleAngle(0f);

        // nozzleRig 仍用于 AimBase 的近似补偿；真实喷口位置由 nozzleHandle 决定
        nozzleRig = hosePos;

        // 保险销：垫在阀体和压把下面，只露出拉环，插销从零件后面穿过（不同型号拉环在左或在右）
        var ps = PinStyleOf(modelKey);
        Vector2 pinPx = new Vector2(rig.pin.rect.width, rig.pin.rect.height);
        Vector2 pinAnchor = new Vector2(ps.frac.x * pinPx.x, ps.frac.y * pinPx.y);
        Vector2 pinPos = pivotRig + new Vector2(ps.off.x * z, ps.off.y * z);
        pinImg = MakePart("保险销", rig.pin, pinScale * rigK, pinAnchor, pinPos);
        pinImg.rectTransform.localRotation = Quaternion.Euler(0f, 0f, ps.angle);
        pinImg.raycastTarget = true;
        var pdr = pinImg.gameObject.AddComponent<DrillDrag>();
        pdr.onBegin = OnPinBegin; pdr.onDrag = OnPinDrag; pdr.onEnd = OnPinEnd;

        // 阀座总成（含下握把）
        valveImg = MakePart("阀座总成", rig.valve, rigK, Vector2.zero, Vector2.zero);

        // 上压把：转轴孔对准阀体螺钉
        handleImg = MakePart("上压把", rig.handle, handleScale * rigK, rig.hPivot, pivotRig);
        handleImg.rectTransform.localRotation = Quaternion.identity;
        handleAngle = 0f;
        handleImg.raycastTarget = true;
        var hpr = handleImg.gameObject.AddComponent<DrillPress>();
        hpr.onDown = OnPressDown; hpr.onUp = OnPressUp;

        // 零件模式下直接点真件，不再需要独立热点
        handleHot.gameObject.SetActive(false);
        pinImage.raycastTarget = false;
        pinRest = pinImg.rectTransform.anchoredPosition;
        pinHot.sizeDelta = new Vector2(78f, 78f);
        pinHot.anchoredPosition = pinRest;
    }

    // ================================================================
    //  开始 / 结束
    // ================================================================
    public void Begin(FireExtinguisherLevel.ExtRig rig, Sprite extinguisher, Vector2 flameCanvasPos, FlameFlicker flame, Action complete, string extKey = null)
    {
        onComplete = complete;
        modelKey = extKey;
        pinDir = PinStyleOf(extKey).right ? 1 : -1;
        BuildRig(rig);
        extImage.sprite = extinguisher;

        targetLocal = flameCanvasPos;
        aimRing.anchoredPosition = flameCanvasPos;
        aimRing.gameObject.SetActive(false);

        step = Step.Lift;
        busy = false;
        holding = false;
        finished = false;
        holdTime = 0f;
        liftOffset = 0f;
        aimedTime = 0f;
        flameHealth = 1f;
        missTipCd = 0f;
        aimOkNow = false;
        aimLabel.gameObject.SetActive(false);
        if (aimImage != null) aimImage.color = new Color(1f, 0.72f, 0.28f, 0.9f);
        extRoot.anchoredPosition = new Vector2(BaseX, BaseY0);
        extRoot.localRotation = Quaternion.identity;
        extGroup.alpha = 1f;
        extGroup.blocksRaycasts = true;
        aimPos = new Vector2(BaseX, BaseY1);
        pinHot.gameObject.SetActive(false);
        pinHot.anchoredPosition = pinRest;
        pinHot.localRotation = Quaternion.identity;
        if (pinImg != null) pinImg.rectTransform.anchoredPosition = pinRest;
        var pcg = pinHot.GetComponent<CanvasGroup>();
        if (pcg == null) pcg = pinHot.gameObject.AddComponent<CanvasGroup>();
        pcg.alpha = 1f;
        handleHot.gameObject.SetActive(false);
        if (nozzleHandle != null) nozzleHandle.gameObject.SetActive(false);
        doneGroup.alpha = 0f;
        doneGroup.blocksRaycasts = false;

        // 每轮都换一张火焰引用
        SetFlame(flame);
        // 必须 Relight 而不是只 SetHealth：上一轮压灭时 Extinguish() 已经把火苗淡出并
        // SetActive(false)，只改 health 不会让它重新显示 —— 同一轮再开一次（答错重做、
        // 点重开）就会出现「场地里没有火，却要求你灭火」。
        if (currentFlame != null) currentFlame.Relight();
        if (aimLabel != null) aimLabel.rectTransform.anchoredPosition = targetLocal + new Vector2(0f, 150f);

        UpdateStepUI();
        group.alpha = 1f;
        group.blocksRaycasts = true;
        group.interactable = true;
        ShowTip("握住把手，把灭火器提起来", 3f);
    }

    FlameFlicker currentFlame;
    void SetFlame(FlameFlicker f) { currentFlame = f; }

    public void Close()
    {
        StopAllCoroutines();
        tipRoutine = null;
        sprayRoutine = null;
        handRoutine = null;
        RestoreCameraShake();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;
        aimRing.gameObject.SetActive(false);
        if (aimLabel != null) aimLabel.gameObject.SetActive(false);
        if (nozzleHandle != null) nozzleHandle.gameObject.SetActive(false);
        ClearSpray();

        // 隐藏手部
        if (handRoot != null)
        {
            handRoot.gameObject.SetActive(false);
            handVisible = false;
        }
    }

    // ================================================================
    //  步骤切换
    // ================================================================
    void UpdateStepUI()
    {
        string tag = "第 " + ((int)step + 1) + " 步";
        string title = "";
        string hint = "";

        switch (step)
        {
            case Step.Lift:
                title = "提";
                hint = "提起灭火器，检查压力表指针在绿区";
                break;
            case Step.Pin:
                title = "拔";
                hint = "拔掉保险销 —— 把圆环向" + (pinDir > 0 ? "右" : "左") + "拖出去";
                break;
            case Step.Aim:
                title = "握";
                hint = "抓住软管末端的喷头，绕着阀口转到喷口对准火焰根部";
                break;
            case Step.Press:
                title = "压";
                hint = requireNozzleAim
                    ? "压下压把，喷头必须对准火焰根部才喷得灭"
                    : "压下压把，对准火焰根部持续喷射";
                break;
            default:
                tag = "完成";
                title = "灭";
                hint = "火焰已扑灭";
                break;
        }

        stepTag.text = tag;
        stepTitle.text = title;
        stepHint.text = hint;

        for (int i = 0; i < dots.Length; i++)
        {
            bool done = i < (int)step;
            bool cur = i == (int)step;
            dots[i].color = done ? Good : (cur ? Amber : new Color(1f, 1f, 1f, 0.18f));
            dots[i].rectTransform.sizeDelta = cur ? new Vector2(20f, 20f) : new Vector2(16f, 16f);
        }
    }

    void ShowTip(string text, float seconds)
    {
        tipText.text = text;
        tipText.color = new Color(1f, 0.90f, 0.68f, 1f);
        tipBack.color = new Color(1f, 1f, 1f, 1f);
        if (tipRoutine != null) StopCoroutine(tipRoutine);
        tipRoutine = StartCoroutine(TipFade(seconds));
    }

    IEnumerator TipFade(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        float t = 0f;
        Color c = tipText.color;
        while (t < 0.4f)
        {
            t += Time.deltaTime;
            float k = Mathf.Lerp(1f, 0.45f, t / 0.4f);
            tipText.color = new Color(c.r, c.g, c.b, k);
            tipBack.color = new Color(1f, 1f, 1f, k);
            yield return null;
        }
        tipRoutine = null;
    }

    // ================================================================
    //  第 1 步：提
    // ================================================================
    void OnBodyBegin(PointerEventData e, Vector2 local)
    {
        // 第 3/4 步：按在喷头附近（含喷头抓手外圈）都算「抓住喷头」，
        // 不再要求精确点中那个小圆圈 —— 抓手只有 20~30 像素，实机上很容易点空，
        // 点空就变成拖瓶身，手感上就是「喷头转不动」。
        if ((step == Step.Aim || step == Step.Press) && !(step == Step.Press && holding)
            && Vector2.Distance(local, NozzlePoint()) <= nozzleGrabRadius)
        {
            nozzleDragging = true;
            ShowHand(true, NozzlePoint() + new Vector2(0f, 26f), -15f);
            return;
        }

        if (busy) return;

        if (step == Step.Lift)
            ShowHand(true, HandleHandPos(), -15f);
        else if (step == Step.Aim || step == Step.Press)
            ShowHand(true, NozzlePoint() + new Vector2(0f, 26f), -15f);   // 抓软管末端喷头
    }

    void OnBodyEnd(PointerEventData e, Vector2 local)
    {
        nozzleDragging = false;
        // 隐藏手部动画
        HideHand();
    }

    void OnBodyDrag(PointerEventData e, Vector2 local, Vector2 delta)
    {
        // 按在喷头附近起手：这一路拖动也用来转喷头，而不是拖瓶身
        if (nozzleDragging)
        {
            RotateNozzleByDrag(delta);
            return;
        }

        if (busy) return;

        if (step == Step.Lift)
        {
            liftOffset = Mathf.Clamp(liftOffset + delta.y, 0f, BaseY1 - BaseY0);
            extRoot.anchoredPosition = new Vector2(BaseX, BaseY0 + liftOffset);

            UpdateHandPosition(HandleHandPos(), -15f);

            if (liftOffset >= LiftNeed) CompleteLift();
            return;
        }

        if (step == Step.Aim)
        {
            Vector2 p = extRoot.anchoredPosition + delta;
            p.x = Mathf.Clamp(p.x, -700f, 700f);
            p.y = Mathf.Clamp(p.y, -396f, 430f);
            extRoot.anchoredPosition = p;

            UpdateHandPosition(NozzlePoint() + new Vector2(0f, 26f), -15f);   // 手跟着喷头走

            CheckAim();
            return;
        }

        if (step == Step.Pin) { ShowTip("先拔掉保险销，再瞄准", 1.8f); return; }
        if (step == Step.Press)
        {
            // 压这一步也能微调：没按住压把时可以继续拖着灭火器找角度
            if (holding) return;
            Vector2 q = extRoot.anchoredPosition + delta;
            q.x = Mathf.Clamp(q.x, -700f, 700f);
            q.y = Mathf.Clamp(q.y, -396f, 430f);
            extRoot.anchoredPosition = q;
            aimPos = q;
            UpdateHandPosition(NozzlePoint() + new Vector2(0f, 26f), -15f);
            return;
        }
    }

    void CompleteLift()
    {
        busy = true;
        liftOffset = BaseY1 - BaseY0;
        StartCoroutine(AnchoredTo(extRoot, new Vector2(BaseX, BaseY1), 0.16f));

        // 隐藏提灭火器的手
        HideHand();

        step = Step.Pin;
        UpdateStepUI();
        pinHot.gameObject.SetActive(true);
        StartCoroutine(Pulse(pinHot));
        ShowTip("压力表指针在绿区，可以拔销了", 2.5f);
        Invoke(nameof(ReleaseBusy), 0.2f);
    }

    void ReleaseBusy() { busy = false; }

    // ================================================================
    //  第 2 步：拔销
    // ================================================================
    Vector2 pinStart;
    float pinDragged;

    void OnPinBegin(PointerEventData e, Vector2 local)
    {
        // 只有拔销这一步才响应：保险销叠在瓶身上，其它步骤按到它时不能把手叫出来
        if (step != Step.Pin || busy) return;

        pinStart = pinHot.anchoredPosition;
        pinDragged = 0f;
        ShowHand(true, PinHandPos(), PinHandAngle(), 0.7f);   // 拔销：两指捏住
        UpdateHandPosition(PinHandPos(), PinHandAngle());
    }

    void OnPinDrag(PointerEventData e, Vector2 local, Vector2 delta)
    {
        if (step != Step.Pin || busy) return;
        // 拉环在哪一侧就往哪一侧拔，反方向拖动无效
        pinDragged = Mathf.Max(0f, pinDragged + pinDir * delta.x);
        var p = pinStart + new Vector2(pinDir * pinDragged, -pinDragged * 0.08f);
        MovePin(p);

        UpdateHandPosition(extRoot.anchoredPosition + p, PinHandAngle());

        if (pinDragged >= PinNeed) CompletePin();
    }

    /// <summary>保险销真件和提示环一起动。</summary>
    void MovePin(Vector2 p)
    {
        pinHot.anchoredPosition = p;
        if (pinImg != null) pinImg.rectTransform.anchoredPosition = p;
    }

    void OnPinEnd(PointerEventData e, Vector2 local)
    {
        // 先收手再判断步骤
        HideHand();

        if (step != Step.Pin || busy) return;
        if (pinDragged < PinNeed)
        {
            StartCoroutine(PinBack());
            ShowTip("保险销要拔到底，否则压把按不动", 2f);
        }
    }

    IEnumerator PinBack()
    {
        Vector2 from = pinHot.anchoredPosition;
        float t = 0f;
        while (t < 0.15f)
        {
            t += Time.deltaTime;
            MovePin(Vector2.Lerp(from, pinRest, Mathf.Clamp01(t / 0.15f)));
            yield return null;
        }
        MovePin(pinRest);
    }

    void CompletePin()
    {
        busy = true;

        // 隐藏拔销的手
        HideHand();

        var cg = pinHot.GetComponent<CanvasGroup>();
        StartCoroutine(PinFly(cg));
        aimRing.gameObject.SetActive(true);
        StartCoroutine(Pulse(aimRing));
        if (nozzleHandle != null)
        {
            // 抓手按屏幕像素定大小：软管被缩放到 0.5 左右时，52 的本地尺寸在屏幕上只剩
            // 20 多像素，手指/鼠标很难点中。这里统一换成约 96 像素见方。
            float s = hoseImg != null ? Mathf.Max(0.01f, Mathf.Abs(hoseImg.rectTransform.lossyScale.x)) : 1f;
            nozzleHandle.sizeDelta = new Vector2(96f, 96f) / s;
            nozzleHandle.gameObject.SetActive(true);
            StartCoroutine(Pulse(nozzleHandle));
        }
        if (aimLabel != null)
        {
            aimLabel.gameObject.SetActive(true);
            aimLabel.rectTransform.anchoredPosition = targetLocal + new Vector2(0f, 150f);
        }
        step = Step.Aim;
        UpdateStepUI();
        ShowTip("保险销已拔出，抓住喷头绕着阀口转，把喷口对准火焰根部", 3f);
        Invoke(nameof(ReleaseBusy), 0.2f);
    }

    IEnumerator PinFly(CanvasGroup cg)
    {
        Vector2 p0 = pinHot.anchoredPosition;
        float t = 0f;
        while (t < 0.45f)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / 0.45f);
            MovePin(p0 + new Vector2(pinDir * 170f * k, 70f * k - 45f * k * k));
            float ang = -120f * pinDir * k;
            if (pinImg != null) pinImg.rectTransform.localRotation = Quaternion.Euler(0f, 0f, ang);
            pinHot.localRotation = Quaternion.Euler(0f, 0f, ang);
            cg.alpha = 1f - k;
            yield return null;
        }
        pinHot.gameObject.SetActive(false);
        if (pinImg != null) pinImg.enabled = false;
    }

    // ================================================================
    //  喷头绕阀口转动
    // ================================================================
    /// <summary>阀口（软管接阀体那一端）在画布里的位置 —— 也就是软管旋转的轴心。</summary>
    Vector2 NozzlePivot()
    {
        if (hoseImg != null)
            return extRoot.anchoredPosition + (Vector2)extRoot.InverseTransformPoint(hoseImg.rectTransform.position);
        return extRoot.anchoredPosition + RigToUi(nozzleRig);
    }

    /// <summary>喷口朝向（画布方向：从阀口指向喷头）。</summary>
    Vector2 NozzleDir()
    {
        Vector2 d = NozzlePoint() - NozzlePivot();
        return d.sqrMagnitude > 0.01f ? d.normalized : Vector2.down;
    }

    /// <summary>设置软管绕阀口的转角：0 = 自然下垂，正值往右摆。</summary>
    void SetNozzleAngle(float deg)
    {
        nozzleAngle = Mathf.Clamp(deg, -nozzleAngleLimit, nozzleAngleLimit);
        if (hoseImg != null)
            hoseImg.rectTransform.localRotation = Quaternion.Euler(0f, 0f, nozzleAngle);
    }

    /// <summary>把喷口转到指向画布某个点所需的转角。
    /// 喷口相对阀口不是正下方（各型号偏 5~8°），所以不能直接用「方位 + 90°」，
    /// 要先扣掉当前摆位下喷口的实际方位，否则会差那几度。</summary>
    float AngleToPoint(Vector2 target)
    {
        Vector2 pivot = NozzlePivot();
        Vector2 o = NozzlePoint() - pivot;
        if (o.sqrMagnitude < 1f) return nozzleAngle;
        float baseAng = Mathf.Atan2(o.y, o.x) * Mathf.Rad2Deg - nozzleAngle;   // 转角为 0 时喷口的方位
        float targetAng = Mathf.Atan2(target.y - pivot.y, target.x - pivot.x) * Mathf.Rad2Deg;
        return Mathf.Clamp(Mathf.DeltaAngle(0f, targetAng - baseAng), -nozzleAngleLimit, nozzleAngleLimit);
    }

    /// <summary>让喷口指向火焰根部所需的角度。</summary>
    float AngleToFlame() { return AngleToPoint(targetLocal); }

    void OnNozzleBegin(PointerEventData e, Vector2 local)
    {
        if (finished) return;
        // 这里不能因为 busy 就返回：拔完销有一段 0.2s 的 busy 窗口，玩家正好在这时候
        // 抓喷头很常见；一旦在这里退出，nozzleDragging 就不会置位，整次拖动全程无反应。
        if (step != Step.Aim && step != Step.Press) return;
        if (step == Step.Press && holding) return;   // 正在喷射时先松压把再调
        nozzleDragging = true;
        ShowHand(true, NozzlePoint() + new Vector2(0f, 26f), -15f);
    }

    /// <summary>拖动喷头：横向位移直接换成转角（向右拖 = 喷头往右摆）。
    /// 原来是「把喷口转到指向指针」，等价于要求玩家绕着阀口画弧：手指朝火焰方向
    /// 直着拖（径向位移）时转角几乎为 0，实机上就表现为「喷头转不动」；
    /// 而且力度取决于喷头到阀口的距离，各型号手感还不一样。
    /// 改成跟手位移后，任意方向的拖动都有响应，五款型号力度一致。</summary>
    void RotateNozzleByDrag(Vector2 delta)
    {
        if (hoseImg == null) return;
        float w = canvas != null ? ((RectTransform)canvas.transform).rect.width : 1592f;
        if (w < 1f) w = 1592f;
        float dDeg = delta.x / w * nozzleDragSpeed;
        if (Mathf.Abs(dDeg) < 0.01f) return;
        SetNozzleAngle(nozzleAngle + dDeg);

        UpdateHandPosition(NozzlePoint() + new Vector2(0f, 26f), -15f);
        UpdateAimFeedback(AimOk());
        if (step == Step.Aim) CheckAim();
    }

    void OnNozzleDrag(PointerEventData e, Vector2 local, Vector2 delta)
    {
        if (!nozzleDragging) return;
        if (step != Step.Aim && step != Step.Press) return;
        if (step == Step.Press && holding) return;
        RotateNozzleByDrag(delta);
    }

    void OnNozzleEnd(PointerEventData e, Vector2 local)
    {
        nozzleDragging = false;
        HideHand();
    }

    // ================================================================
    //  第 3 步：握 / 对准
    // ================================================================
    /// <summary>喷口相对瓶底的偏移（画布坐标）：零件模式取真实喷头手柄，回退模式用 rig 近似。</summary>
    Vector2 NozzleOffset()
    {
        if (nozzleHandle != null)
            return extRoot.InverseTransformPoint(nozzleHandle.position);   // 已含父级缩放
        return RigToUi(nozzleRig);
    }

    /// <summary>喷口在画布里的位置（零件模式下是软管末端的喷头手柄）。</summary>
    Vector2 NozzlePoint()
    {
        return extRoot.anchoredPosition + NozzleOffset();
    }

    /// <summary>喷口要停的位置：火焰根部再往下留一点，喷射才有距离。</summary>
    Vector2 AimBase()
    {
        Vector2 p = targetLocal - NozzleOffset() - new Vector2(120f, 110f);
        p.x = Mathf.Clamp(p.x, -700f, 700f);
        p.y = Mathf.Clamp(p.y, -396f, 430f);   // 瓶底不出屏
        return p;
    }

    /// <summary>喷头与火焰根部的距离（画布单位）。</summary>
    float NozzleToFlame()
    {
        return Vector2.Distance(NozzlePoint(), targetLocal);
    }

    /// <summary>喷头是否对准火焰根部 —— 喷口方向指着火，且在射程内。</summary>
    bool AimOk()
    {
        if (!requireNozzleAim) return true;
        float dist = NozzleToFlame();
        if (dist > aimRange) return false;
        if (hoseImg == null) return true;    // 回退模式没有软管可转，只按距离判定

        // 近身豁免：喷头已经怼到火焰根部（实战里玩家就是会把喷头推到火上），
        // 这时「喷头 -> 火焰」的向量只剩十几像素、方向还会因为喷头越过火焰而翻转，
        // 再拿它算夹角的话火永远灭不掉。距离近到这一步，视为已经对准。
        if (dist <= nozzleDeadZone) return true;

        Vector2 to = targetLocal - NozzlePoint();
        if (to.sqrMagnitude < 1f) return true;
        return Vector2.Angle(NozzleDir(), to) <= aimAngle;
    }

    void CheckAim()
    {
        if (AimOk()) CompleteAim();
    }

    void CompleteAim()
    {
        busy = true;
        // 不自动吸附到「完美位置」：喷头对没对准由玩家自己负责，否则这个模式就没有意义了
        aimPos = extRoot.anchoredPosition;

        // 隐藏拖动灭火器的手
        HideHand();

        // 瞄准环留在场上当准星：绿色 = 已对准，橙色 = 偏了
        aimRing.gameObject.SetActive(true);
        // 喷头手柄不藏：第 4 步松手时还能继续转喷头微调方向
        if (aimLabel != null)
        {
            aimLabel.gameObject.SetActive(true);
            aimLabel.rectTransform.anchoredPosition = targetLocal + new Vector2(0f, 150f);
        }
        UpdateAimFeedback(AimOk());

        step = Step.Press;
        UpdateStepUI();
        if (handleImg != null) StartCoroutine(Pulse(handleImg.rectTransform));
        else { handleHot.gameObject.SetActive(true); StartCoroutine(Pulse(handleHot)); }
        ShowTip("喷口已对准火焰，按住压把喷射 —— 喷射中要一直保持喷口对着火焰根部", 3f);
        Invoke(nameof(ReleaseBusy), 0.18f);
    }

    /// <summary>实时刷新瞄准环与状态字。</summary>
    void UpdateAimFeedback(bool aimed)
    {
        aimOkNow = aimed;
        if (aimImage != null)
            aimImage.color = aimed
                ? new Color(0.30f, 0.86f, 0.52f, 0.95f)
                : new Color(1f, 0.68f, 0.22f, 0.85f);
        if (aimRing != null)
            aimRing.sizeDelta = aimed ? new Vector2(132f, 132f) : new Vector2(120f, 120f);
        if (aimLabel != null && aimLabel.gameObject.activeSelf)
        {
            aimLabel.text = aimed ? "已对准火焰" : "喷头偏离火焰";
            aimLabel.color = aimed
                ? new Color(0.34f, 0.88f, 0.55f, 1f)
                : new Color(1f, 0.72f, 0.30f, 1f);
        }
    }

    // ================================================================
    //  第 4 步：压
    // ================================================================
    void OnPressDown(PointerEventData e, Vector2 local)
    {
        if (step != Step.Press || busy || finished) return;
        holding = true;
        holdTime = 0f;
        aimedTime = 0f;
        missTipCd = 2.2f;
        handleImage.color = new Color(1f, 0.62f, 0.2f, 0.55f);

        ShowHand(true, HandleHandPos(), 0f);

        StartSpray();

        // 关键：不再「一按就灭」，只有喷头对准火焰根部时喷射才有效
        if (requireNozzleAim && !AimOk())
            ShowTip("喷头没对准火焰 —— 松手把喷口转到火焰根部，再压压把", 3f);
        else
            ShowTip("保持按压，对准火焰根部左右扫射", 3f);
    }

    void OnPressUp(PointerEventData e, Vector2 local)
    {
        if (!holding) return;
        holding = false;
        handleImage.color = Color.white;

        // 隐藏压把的手
        HideHand();

        StopSpray();

        if (finished) return;
        // 用火焰剩余量判断，比累计时间直观：玩家松手时看到提示，抬头就是火还在烧
        if (requireNozzleAim)
        {
            if (flameHealth > 0.02f)
                ShowTip("没压灭：喷头要一直对着火焰根部，按住压把别松手", 2.5f);
        }
        else if (holdTime < PressNeed)
            ShowTip("别松手，按住压把直到火焰熄灭", 2f);
    }

    void Update()
    {
        // 压把按下 / 回弹
        float want = holding ? -26f : 0f;
        if (Mathf.Abs(handleAngle - want) > 0.15f)
        {
            handleAngle = Mathf.Lerp(handleAngle, want, Time.deltaTime * 15f);
            if (handleImg != null) handleImg.rectTransform.localRotation = Quaternion.Euler(0f, 0f, handleAngle);
        }

        // 握 / 压 两步实时显示喷头是否对准火焰根部
        if (!finished && (step == Step.Aim || step == Step.Press))
            UpdateAimFeedback(AimOk());

        if (!holding || finished) return;
        holdTime += Time.deltaTime;
        // 压把往下压的视觉：灭火器在原位轻微下沉（不能回到底座位置）
        extRoot.anchoredPosition = aimPos + new Vector2(0f, -Mathf.Min(7f, holdTime * 14f));

        if (handVisible) UpdateHandPosition(HandleHandPos(), handleAngle * 0.5f);

        bool aimed = AimOk();
        UpdateAimFeedback(aimed);

        // 旧模式：按下压把持续够时间就灭火
        if (!requireNozzleAim)
        {
            if (holdTime >= PressNeed) CompletePress();
            return;
        }

        if (aimed)
        {
            // 对准了：火势持续下降，压到 0 才真正熄灭
            aimedTime += Time.deltaTime;
            flameHealth = Mathf.Clamp01(flameHealth - Time.deltaTime / Mathf.Max(0.05f, extinguishNeed));
            if (currentFlame != null) currentFlame.SetHealth(flameHealth);
            if (flameHealth <= 0.0001f) CompletePress();
        }
        else
        {
            // 没对准：喷了也白喷，火还会回燃
            flameHealth = Mathf.Clamp01(flameHealth + Time.deltaTime * flameRecoverRate);
            if (currentFlame != null) currentFlame.SetHealth(flameHealth);
            missTipCd -= Time.deltaTime;
            if (missTipCd <= 0f)
            {
                missTipCd = 2.2f;
                ShowTip("喷头偏离火焰，火压不下去 —— 松手把喷口转到火焰根部", 2f);
            }
        }
    }

    void CompletePress()
    {
        if (finished) return;
        finished = true;
        holding = false;

        // 隐藏压把的手
        HideHand();

        StopSpray();
        step = Step.Done;
        UpdateStepUI();
        handleHot.gameObject.SetActive(false);
        if (nozzleHandle != null) nozzleHandle.gameObject.SetActive(false);

        // 火势归零，火焰淡出熄灭
        if (currentFlame != null)
        {
            flameHealth = 0f;
            currentFlame.SetHealth(0f);
            if (currentFlame.gameObject.activeInHierarchy) currentFlame.Extinguish();
        }
        aimRing.gameObject.SetActive(false);
        if (aimLabel != null) aimLabel.gameObject.SetActive(false);

        // 成功灭火时的强烈屏幕震动
        if (enableScreenShake)
        {
            if (shakeRoutine != null) StopCoroutine(shakeRoutine);
            shakeRoutine = StartCoroutine(ScreenShake(shakeIntensity, shakeDuration));
        }

        StartCoroutine(FinishRoutine());
    }

    IEnumerator FinishRoutine()
    {
        // 收尾的一大团喷雾，把残余火点压灭
        for (int i = 0; i < 20; i++)
        {
            EmitPuff(1.5f + UnityEngine.Random.value * 0.5f);
            yield return new WaitForSeconds(0.02f);
        }

        // 成功动画：灭火器跳动庆祝
        StartCoroutine(SuccessBounce());

        yield return new WaitForSeconds(0.9f);

        // 收尾：提示淡出、灭火器退回台面外侧，让完成卡干净地留在中间
        tipText.text = "";
        tipBack.color = new Color(1f, 1f, 1f, 0f);
        extGroup.blocksRaycasts = false;
        Vector2 p0 = extRoot.anchoredPosition;
        float t0 = 0f;
        while (t0 < 0.35f)
        {
            t0 += Time.deltaTime;
            float k = Mathf.Clamp01(t0 / 0.35f);
            extGroup.alpha = 1f - k;
            extRoot.anchoredPosition = p0 + new Vector2(0f, -54f * k);
            yield return null;
        }
        extGroup.alpha = 0f;

        doneBody.text = "顺序正确：提 → 拔 → 握 → 压。\n站在上风方向，对准火焰根部左右扫射。";
        doneGroup.blocksRaycasts = true;
        float t = 0f;
        while (t < 0.25f)
        {
            t += Time.deltaTime;
            doneGroup.alpha = Mathf.Clamp01(t / 0.25f);
            yield return null;
        }
        doneGroup.alpha = 1f;

        doneBtn.button.onClick.RemoveAllListeners();
        doneBtn.button.onClick.AddListener(() =>
        {
            if (onComplete != null) onComplete();
        });
    }

    IEnumerator SuccessBounce()
    {
        Vector3 originalScale = extRoot.localScale;
        float duration = 0.6f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;

            // 弹跳曲线
            float bounce = Mathf.Sin(t * Mathf.PI * 3f) * (1f - t) * 0.2f;
            float scale = 1f + bounce;
            extRoot.localScale = originalScale * scale;

            // 轻微旋转
            float rotation = Mathf.Sin(t * Mathf.PI * 2f) * (1f - t) * 10f;
            extRoot.localRotation = Quaternion.Euler(0f, 0f, rotation);

            yield return null;
        }

        extRoot.localScale = originalScale;
        extRoot.localRotation = Quaternion.identity;
    }

    // ================================================================
    //  喷射特效（增强版）
    // ================================================================
    [Header("喷射特效增强")]
    public bool enableScreenShake = true;        // 启用屏幕震动
    public float shakeIntensity = 0.15f;         // 震动强度
    public float shakeDuration = 0.3f;           // 震动持续时间

    Camera mainCamera;
    Vector3 cameraOriginalPos;
    Coroutine shakeRoutine;

    /// <summary>震动进行到一半被打断（下一轮 / 重新开始）时把相机放回去，免得背景停在偏移的位置。</summary>
    void RestoreCameraShake()
    {
        if (shakeRoutine != null && mainCamera != null)
            mainCamera.transform.position = cameraOriginalPos;
        shakeRoutine = null;
    }

    void StartSpray()
    {
        if (sprayRoutine != null) StopCoroutine(sprayRoutine);
        sprayRoutine = StartCoroutine(SprayLoop());

        // 开始喷射时轻微震动
        if (enableScreenShake)
        {
            if (shakeRoutine != null) StopCoroutine(shakeRoutine);
            shakeRoutine = StartCoroutine(ScreenShake(shakeIntensity * 0.3f, 0.1f));
        }
    }

    void StopSpray()
    {
        if (sprayRoutine != null) StopCoroutine(sprayRoutine);
        sprayRoutine = null;
    }

    IEnumerator SprayLoop()
    {
        while (holding && !finished)
        {
            EmitPuff(1f);

            // 持续喷射时的轻微震动
            if (enableScreenShake && UnityEngine.Random.value < 0.1f)
            {
                if (shakeRoutine != null) StopCoroutine(shakeRoutine);
                shakeRoutine = StartCoroutine(ScreenShake(shakeIntensity * 0.1f, 0.05f));
            }

            yield return new WaitForSeconds(0.06f);
        }
    }

    Vector2 NozzleLocal() { return NozzlePoint(); }

    void EmitPuff(float scale)
    {
        if (sprayLayer == null) return;

        Vector2 from = NozzleLocal();
        var go = new GameObject("雾", typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(sprayLayer, false);
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        var img = go.AddComponent<Image>();
        img.sprite = puffSprite;
        img.raycastTarget = false;
        rt.sizeDelta = new Vector2(60f, 60f) * scale;
        rt.anchoredPosition = from;

        Vector2 to;
        if (!requireNozzleAim || AimOk())
        {
            // 对准火焰根部：雾团打在火上
            to = targetLocal + UnityEngine.Random.insideUnitCircle * 46f;
        }
        else
        {
            // 没对准：雾团顺着喷口方向飞出去，喷到哪儿一目了然
            to = from + NozzleDir() * 300f + UnityEngine.Random.insideUnitCircle * 40f;
        }

        // 根据灭火器类型调整粒子颜色
        Color particleColor = GetSprayColor();
        img.color = particleColor;

        StartCoroutine(Puff(rt, img, from, to, 0.42f, particleColor));
    }

    Color GetSprayColor()
    {
        // 根据灭火器类型返回不同的喷射颜色
        switch (modelKey)
        {
            case "干粉":
                return new Color(0.95f, 0.95f, 0.90f, 0.85f);  // 白色干粉
            case "二氧化碳":
                return new Color(0.85f, 0.92f, 1f, 0.75f);     // 淡蓝色CO2
            case "泡沫":
                return new Color(1f, 0.98f, 0.90f, 0.90f);     // 乳白色泡沫
            case "水基型":
                return new Color(0.90f, 0.95f, 1f, 0.80f);     // 淡蓝色水雾
            case "金属":
                return new Color(0.85f, 0.85f, 0.85f, 0.85f);  // 灰色粉末
            default:
                return new Color(1f, 1f, 1f, 0.85f);
        }
    }

    IEnumerator ScreenShake(float intensity, float duration)
    {
        if (mainCamera == null)
        {
            mainCamera = Camera.main;
            if (mainCamera == null) yield break;
            cameraOriginalPos = mainCamera.transform.position;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float strength = intensity * (1f - elapsed / duration);
            Vector2 offset = UnityEngine.Random.insideUnitCircle * strength;
            mainCamera.transform.position = cameraOriginalPos + new Vector3(offset.x, offset.y, 0f);
            yield return null;
        }
        mainCamera.transform.position = cameraOriginalPos;
        shakeRoutine = null;
    }

    IEnumerator Puff(RectTransform rt, Image img, Vector2 from, Vector2 to, float dur, Color baseColor)
    {
        float t = 0f;
        Vector2 dir = (to - from);
        Vector2 mid = from + dir * 0.5f + new Vector2(0f, -26f);

        // 添加随机扰动
        mid += UnityEngine.Random.insideUnitCircle * 20f;

        while (t < dur)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / dur);
            Vector2 a = Vector2.Lerp(from, mid, k);
            Vector2 b = Vector2.Lerp(mid, to, k);
            rt.anchoredPosition = Vector2.Lerp(a, b, k);

            // 更生动的缩放和旋转
            float s = Mathf.Lerp(0.5f, 2.6f, k);
            rt.localScale = new Vector3(s, s, 1f);
            rt.localRotation = Quaternion.Euler(0f, 0f, k * 180f);

            // 颜色渐变
            float alpha = Mathf.Lerp(baseColor.a, 0f, k);
            img.color = new Color(baseColor.r, baseColor.g, baseColor.b, alpha);
            yield return null;
        }
        if (rt != null) Destroy(rt.gameObject);
    }

    void ClearSpray()
    {
        if (sprayLayer == null) return;
        for (int i = sprayLayer.childCount - 1; i >= 0; i--)
            Destroy(sprayLayer.GetChild(i).gameObject);
    }

    /// <summary>柔边圆点，用来当干粉 / 气体喷出的雾团（硬边圆形看起来像塑料球）。</summary>
    static Sprite SoftDot(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        float r = size * 0.5f;
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - r, dy = y + 0.5f - r;
                float d = Mathf.Sqrt(dx * dx + dy * dy) / r;
                float a = Mathf.Clamp01(1f - d);
                a = a * a * (3f - 2f * a);          // 平滑过渡
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    // ================================================================
    //  小动画
    // ================================================================
    IEnumerator AnchoredTo(RectTransform rt, Vector2 target, float dur)
    {
        Vector2 from = rt.anchoredPosition;
        float t = 0f;
        while (t < dur)
        {
            t += Time.deltaTime;
            rt.anchoredPosition = Vector2.Lerp(from, target, Mathf.Clamp01(t / dur));
            yield return null;
        }
        rt.anchoredPosition = target;
    }

    IEnumerator Pulse(RectTransform rt)
    {
        if (rt == null) yield break;
        Vector3 s0 = rt.localScale;
        float t = 0f;
        while (rt != null && rt.gameObject.activeInHierarchy && t < 2.4f)
        {
            t += Time.deltaTime;
            float k = 1f + Mathf.Sin(t * 7f) * 0.09f;
            rt.localScale = s0 * k;
            yield return null;
        }
        if (rt != null) rt.localScale = s0;
    }

    // ================================================================
    //  调试入口（自动化测试用）
    // ================================================================
    public void DebugLift() { if (step == Step.Lift) CompleteLift(); }
    public void DebugPin() { if (step == Step.Pin) { pinDragged = PinNeed; CompletePin(); } }
    public void DebugAim() { if (step == Step.Aim) { DebugSnapAim(); CompleteAim(); } }
    public void DebugPress()
    {
        if (step != Step.Press) return;
        OnPressDown(null, Vector2.zero);
        holdTime = PressNeed;
        CompletePress();
    }
    public void DebugDone() { if (onComplete != null) onComplete(); }
    /// <summary>按住压把但不结束，方便截图看喷射效果。</summary>
    public void DebugHold() { if (step == Step.Press) OnPressDown(null, Vector2.zero); }
    public void DebugRelease() { OnPressUp(null, Vector2.zero); }
    public int CurrentStep { get { return (int)step; } }
    /// <summary>喷头当前是否对准火焰根部（自动化测试用）。</summary>
    public bool AimOnFlame { get { return aimOkNow; } }
    /// <summary>把灭火器直接摆到对准火焰的位置（自动化测试用）。</summary>
    public void DebugSnapAim()
    {
        // 先转喷头、再按新角度摆位，最后按最终位置再修一次角度
        SetNozzleAngle(AngleToFlame());
        extRoot.anchoredPosition = AimBase();
        aimPos = extRoot.anchoredPosition;
        SetNozzleAngle(AngleToFlame());
    }
    /// <summary>当前火势（1 = 满火，0 = 熄灭），自动化测试用。</summary>
    public float FlameHealth { get { return flameHealth; } }
}

/// <summary>通用拖拽：把画布本地坐标与增量交给回调。</summary>
public class DrillDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    public Action<PointerEventData, Vector2> onBegin;
    public Action<PointerEventData, Vector2, Vector2> onDrag;
    public Action<PointerEventData, Vector2> onEnd;

    Canvas canvas;
    Vector2 last;

    Vector2 ToLocal(PointerEventData e)
    {
        if (canvas == null) canvas = GetComponentInParent<Canvas>();
        var rt = canvas != null ? canvas.transform as RectTransform : null;
        Vector2 p;
        if (rt != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, null, out p))
            return p;
        return e.position;
    }

    public void OnBeginDrag(PointerEventData e) { last = ToLocal(e); if (onBegin != null) onBegin(e, last); }
    public void OnDrag(PointerEventData e)
    {
        Vector2 p = ToLocal(e);
        Vector2 d = p - last;
        last = p;
        if (onDrag != null) onDrag(e, p, d);
    }
    public void OnEndDrag(PointerEventData e) { if (onEnd != null) onEnd(e, ToLocal(e)); }
}

/// <summary>按下 / 抬起（压把用）。</summary>
public class DrillPress : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    public Action<PointerEventData, Vector2> onDown;
    public Action<PointerEventData, Vector2> onUp;
    public void OnPointerDown(PointerEventData e) { if (onDown != null) onDown(e, e.position); }
    public void OnPointerUp(PointerEventData e) { if (onUp != null) onUp(e, e.position); }
}
