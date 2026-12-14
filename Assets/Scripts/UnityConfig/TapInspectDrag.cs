using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 场景中散放工具（如验电笔）的三步交互：
/// ① 点一下 → 飞到屏幕中央放大（背景压暗）；
/// ② 再点一下（或点空白） → 缩回原位；
/// ③ 缩回后解锁拖动：按住可把工具拖到任意位置，松手停住，之后还能继续拖。
/// 与 TapCollectItem 的区别：不"拿走消失"，缩回后转为可拖动。
/// 双击缩小那个手势若仍按着不放，缩回结束会直接接着拖动。
/// </summary>
[DisallowMultipleComponent]
public class TapInspectDrag : MonoBehaviour
{
    [Tooltip("放大后占屏幕高度的比例")]
    [Range(0.2f, 0.9f)] public float inspectScreenHeight = 0.42f;
    [Tooltip("飞入/飞回时长（秒）")]
    public float flyDuration = 0.22f;
    [Tooltip("检视时背景压暗颜色")]
    public Color dimColor = new Color(0f, 0f, 0f, 0.55f);
    [Tooltip("拖动时的渲染层级（需高于场景其它物件）")]
    public int dragSortingOrder = 200;

    [Header("碰边绕笔尖旋转")]
    [Tooltip("笔尖相对轴心的本地偏移（未乘缩放；默认取图片右下角的金属笔尖）")]
    public Vector2 tipLocalOffset = new Vector2(1.68f, -1.62f);
    [Tooltip("完全显示判定时距离屏幕边缘的留白")]
    public float edgePadding = 0.02f;
    [Tooltip("绕笔尖旋转速度（度/秒）")]
    public float edgeSpinSpeed = 1440f;

    [Header("笔尖碰撞箱")]
    [Tooltip("笔尖碰撞箱尺寸（本地单位，随笔缩放）")]
    public Vector2 tipColliderSize = new Vector2(0.35f, 0.35f);
    [Tooltip("勾选后为 Trigger（用于接触检测，不产生物理推挤）")]
    public bool tipColliderIsTrigger = true;

    /// <summary>笔尖处的碰撞箱，供接触检测（验电等）使用</summary>
    public Collider2D TipCollider { get; private set; }

    /// <summary>
    /// 放大检视/点击命中时，指针落在这些屏幕区域内则不当成"放大/缩回"点击
    /// （留给物体面板上的按钮等自行处理），参数为指针屏幕坐标
    /// </summary>
    public static System.Func<Vector2, bool> ClickBlocker;

    private enum State { InSlot, FlyingToCenter, Inspecting, FlyingBack, Dragging }
    private State state = State.InSlot;

    /// <summary>有些实例正在放大检视/飞行/拖动时，场景平移等全局输入应让路</summary>
    public static bool AnyBusy
    {
        get
        {
            for (int i = 0; i < all.Count; i++)
                if (all[i] != null && all[i].state != State.InSlot) return true;
            return false;
        }
    }

    private static readonly List<TapInspectDrag> all = new List<TapInspectDrag>();

    private Camera cam;
    private Collider2D col;
    private SpriteRenderer sr;

    // 自身及所有子级渲染器（手持笔由裸笔父级 + 空手子级拼接，层级必须一起切换）
    private readonly List<SpriteRenderer> renderers = new List<SpriteRenderer>();
    private readonly List<SpriteRenderer> handRenderers = new List<SpriteRenderer>();
    private readonly Dictionary<SpriteRenderer, int> homeOrderByRenderer = new Dictionary<SpriteRenderer, int>();

    // 原位快照
    private Vector3 homeWorldPos, homeScale;
    private Quaternion homeRotation;
    private int homeSortingOrder;

    // 飞行插值
    private float flyT;
    private Vector3 flyFromPos, flyToPos, flyFromScale, flyToScale;

    // 拖动
    private bool dragUnlocked;
    private Vector3 dragOffset;

    // 贴边旋转：缓存目标角，避免每帧全量搜索
    private float edgeTargetZ;
    private bool edgeTargetValid;
    private Vector3 edgeScanTip;
    private float edgeScanTime;

    private GameObject dimGo;

    private const int DimOrder = 90;

    private void OnEnable() { if (!all.Contains(this)) all.Add(this); }
    private void OnDisable() { all.Remove(this); SetDim(false); }

    private void Awake()
    {
        cam = Camera.main;
        sr = GetComponent<SpriteRenderer>();
        CollectRenderers();
        EnsureTipCollider();
        SnapshotHome();
        SetHandVisible(false);
    }

    /// <summary>手部拼接层（手掌/手指子树）：拿起后才显示</summary>
    private void SetHandVisible(bool on)
    {
        for (int i = 0; i < handRenderers.Count; i++)
            if (handRenderers[i] != null) handRenderers[i].enabled = on;
    }

    /// <summary>收集自身与全部子级（含未激活）的渲染器，去重缓存</summary>
    private void CollectRenderers()
    {
        renderers.Clear();
        handRenderers.Clear();
        SpriteRenderer[] found = GetComponentsInChildren<SpriteRenderer>(true);
        Transform handRoot = transform.Find("握笔_手掌层");
        for (int i = 0; i < found.Length; i++)
        {
            if (found[i] == null || renderers.Contains(found[i])) continue;
            renderers.Add(found[i]);
            if (handRoot != null && found[i].transform.IsChildOf(handRoot)) handRenderers.Add(found[i]);
        }
    }

    /// <summary>把全部拼接部件统一抬到指定层级，保留部件间的相对上下关系（如手掌-笔-手指夹心）</summary>
    private void ApplySortingOrder(int order)
    {
        for (int i = 0; i < renderers.Count; i++)
        {
            SpriteRenderer r = renderers[i];
            if (r == null) continue;
            int home = homeOrderByRenderer.TryGetValue(r, out int h) ? h : homeSortingOrder;
            r.sortingOrder = order + (home - homeSortingOrder);
        }
    }

    /// <summary>恢复各部件记录的原位层级（保留笔与手之间原本的相对上下关系）</summary>
    private void RestoreHomeOrder()
    {
        for (int i = 0; i < renderers.Count; i++)
        {
            SpriteRenderer r = renderers[i];
            if (r != null && homeOrderByRenderer.TryGetValue(r, out int homeOrder))
                r.sortingOrder = homeOrder;
        }
    }

    /// <summary>把碰撞箱放在笔尖位置（子物体会跟随笔的旋转/缩放）</summary>
    private void EnsureTipCollider()
    {
        const string tipName = "笔尖碰撞箱";
        Transform tipTf = null;
        for (int i = 0; i < transform.childCount; i++)
        {
            if (transform.GetChild(i).name == tipName) { tipTf = transform.GetChild(i); break; }
        }

        if (tipTf == null)
        {
            tipTf = new GameObject(tipName).transform;
            tipTf.SetParent(transform, false);
        }

        tipTf.localPosition = new Vector3(tipLocalOffset.x, tipLocalOffset.y, 0f);
        tipTf.localRotation = Quaternion.identity;
        tipTf.localScale = Vector3.one;

        var box = tipTf.GetComponent<BoxCollider2D>();
        if (box == null) box = tipTf.gameObject.AddComponent<BoxCollider2D>();
        box.offset = Vector2.zero;
        box.size = tipColliderSize;
        box.isTrigger = tipColliderIsTrigger;

        TipCollider = box;
        col = box;
    }

    /// <summary>
    /// 关卡控制器把器材摆进卡片之后，把"原位"重新记成当前位置。
    /// 原来的原位是进入关卡前的场景坐标，「重置」会把器材弹回那儿——
    /// 于是测试仪跑到漏保旁边、卡片里空着。每次重新摆放都要补记一次。
    /// </summary>
    public void CaptureHomeFromLayout()
    {
        SnapshotHome();
    }

    private void SnapshotHome()
    {
        homeWorldPos = transform.position;
        homeScale = transform.localScale;
        homeRotation = transform.rotation;
        homeOrderByRenderer.Clear();
        for (int i = 0; i < renderers.Count; i++)
            if (renderers[i] != null) homeOrderByRenderer[renderers[i]] = renderers[i].sortingOrder;
        homeSortingOrder = sr != null ? sr.sortingOrder : 0;
    }

    /// <summary>
    /// 重置回开场状态：取消放大检视/拖动、复位位置旋转缩放与层级（供场景重置面板调用）
    /// </summary>
    public void ResetToHome()
    {
        state = State.InSlot;
        flyT = 0f;
        dragUnlocked = false;
        edgeTargetValid = false;

        transform.position = homeWorldPos;
        transform.rotation = homeRotation;
        transform.localScale = homeScale;

        SetDim(false);
        SetHandVisible(false);
        RestoreHomeOrder();
    }

    private void Update()
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) return;

        switch (state)
        {
            case State.InSlot: UpdateInSlot(); break;
            case State.FlyingToCenter: UpdateFly(true); break;
            case State.Inspecting: UpdateInspecting(); break;
            case State.FlyingBack: UpdateFly(false); break;
            case State.Dragging: UpdateDragging(); break;
        }
    }

    // ---------- ① 槽位：点击放大或（解锁后）拖动 ----------

    private void UpdateInSlot()
    {
        if (!CanInteract()) return;

        if (PointerCompat.PressedThisFrame && IsPointerOnThis(ScreenToWorld(PointerCompat.Screen)))
        {
            if (IsClickBlocked()) return;         // 面板按钮等地盘：不放大、不拖动
            if (dragUnlocked) BeginDrag(false);   // 已缩回过：点击即拖动
            else BeginInspect();                  // 第一次：放大检视
        }
    }

    private static bool IsClickBlocked()
    {
        return ClickBlocker != null && ClickBlocker(PointerCompat.Screen);
    }

    private bool CanInteract()
    {
        return !InteractionLock.Locked && !TaskbarCatalog.IsPointerOverScrollbar(PointerCompat.Screen);
    }

    private void BeginInspect()
    {
        SnapshotHome();
        flyFromPos = transform.position;
        flyFromScale = transform.localScale;
        flyToPos = new Vector3(cam.transform.position.x, cam.transform.position.y, flyFromPos.z);
        float targetH = inspectScreenHeight * 2f * cam.orthographicSize;
        float nativeH = sr != null && sr.sprite != null ? sr.sprite.bounds.size.y : 1f;
        float s = targetH / Mathf.Max(1e-4f, nativeH);
        flyToScale = new Vector3(s, s, 1f);

        ApplySortingOrder(dragSortingOrder);
        EnsureDim();
        SetDim(true);
        flyT = 0f;
        state = State.FlyingToCenter;
    }

    // ---------- ② 中央：再点一下缩回 ----------

    private void UpdateInspecting()
    {
        if (InteractionLock.Locked) return;
        if (PointerCompat.PressedThisFrame && !IsClickBlocked()) BeginReturn();
    }

    private void BeginReturn()
    {
        flyFromPos = transform.position;
        flyFromScale = transform.localScale;
        flyToPos = homeWorldPos;
        flyToScale = homeScale;
        flyT = 0f;
        state = State.FlyingBack;
    }

    // ---------- 飞行插值 ----------

    private void UpdateFly(bool toCenter)
    {
        flyT += Time.deltaTime / Mathf.Max(0.01f, flyDuration);
        float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(flyT));
        transform.position = Vector3.Lerp(flyFromPos, flyToPos, k);
        transform.localScale = Vector3.Lerp(flyFromScale, flyToScale, k);

        if (flyT < 1f) return;

        transform.position = flyToPos;
        transform.localScale = flyToScale;

        if (toCenter)
        {
            state = State.Inspecting;
            return;
        }

        // 缩回完成：解锁拖动；若手指还按着，直接接着拖
        SetDim(false);
        dragUnlocked = true;
        RestoreHomeOrder();
        state = State.InSlot;
        if (PointerCompat.Held) BeginDrag(true);
    }

    // ---------- ③ 拖动 ----------

    private void BeginDrag(bool snapToPointer)
    {
        // 新按下时保留抓取偏移，避免道具跳到指尖；缩回后手指仍按着则直接吸附
        dragOffset = snapToPointer ? Vector3.zero : transform.position - ScreenToWorld(PointerCompat.Screen);
        dragOffset.z = 0f;
        edgeTargetValid = false;
        ApplySortingOrder(dragSortingOrder);
        SetHandVisible(true);
        state = State.Dragging;
    }

    private void UpdateDragging()
    {
        if (PointerCompat.Held)
        {
            Vector3 world = ScreenToWorld(PointerCompat.Screen);
            Vector3 target = world + dragOffset;
            target.z = transform.position.z;
            transform.position = target;

            // 笔尖不许出屏；碰到边缘则绕笔尖转到整支笔都可见
            Rect view = ViewWorldRect();
            KeepTipOnScreen(view);
            RotateUntilFullyVisible(view);
            // 兜底：任何情况下都不让笔身探出屏幕
            ClampSpriteInside(view);

            // 旋转/限位后重新对齐抓取偏移，避免下一帧弹回
            dragOffset = transform.position - world;
            dragOffset.z = 0f;
        }

        if (PointerCompat.ReleasedThisFrame || PointerCompat.Canceled) EndDrag();
    }

    /// <summary>松手：手只在实际握持期间显示，放下即隐藏</summary>
    private void EndDrag()
    {
        ClampSpriteInside(ViewWorldRect());
        RestoreHomeOrder();
        SetHandVisible(false);
        state = State.InSlot;
    }

    // ---------- 拖动时：贴边绕笔尖旋转 ----------

    private Vector3 TipWorld()
    {
        return transform.TransformPoint(new Vector3(tipLocalOffset.x, tipLocalOffset.y, 0f));
    }

    private Rect ViewWorldRect()
    {
        float d = Mathf.Abs(cam.transform.position.z - transform.position.z);
        Vector3 bl = cam.ViewportToWorldPoint(new Vector3(0f, 0f, d));
        Vector3 tr = cam.ViewportToWorldPoint(new Vector3(1f, 1f, d));
        return Rect.MinMaxRect(bl.x, bl.y, tr.x, tr.y);
    }

    /// <summary>笔尖是旋转支点，先保证它留在屏幕内</summary>
    private void KeepTipOnScreen(Rect view)
    {
        Vector3 tip = TipWorld();
        float x = Mathf.Clamp(tip.x, view.xMin + edgePadding, view.xMax - edgePadding);
        float y = Mathf.Clamp(tip.y, view.yMin + edgePadding, view.yMax - edgePadding);
        if (!Mathf.Approximately(x, tip.x) || !Mathf.Approximately(y, tip.y))
            transform.position += new Vector3(x - tip.x, y - tip.y, 0f);
    }

    private void RotateUntilFullyVisible(Rect view)
    {
        if (sr == null || sr.sprite == null || edgeSpinSpeed <= 0f) return;

        if (IsFullyVisible(view)) { edgeTargetValid = false; return; }

        Vector3 tip = TipWorld();
        Vector3 scale = transform.lossyScale;

        // 只有笔尖明显移动/目标失效时重新算一次角度，其余帧直接朝缓存角度转
        if (!edgeTargetValid || (tip - edgeScanTip).sqrMagnitude > 0.0025f || Time.time - edgeScanTime > 0.25f)
        {
            Vector3 localTip = new Vector3(tipLocalOffset.x * scale.x, tipLocalOffset.y * scale.y, 0f);
            edgeTargetValid = TryFindFitAngle(transform.eulerAngles.z, tip, localTip, scale, view, out edgeTargetZ);
            edgeScanTip = tip;
            edgeScanTime = Time.time;
        }
        if (!edgeTargetValid) return;

        float cur = transform.eulerAngles.z;
        float delta = Mathf.DeltaAngle(cur, edgeTargetZ);
        if (Mathf.Abs(delta) < 0.15f) { edgeTargetValid = false; return; }

        float step = Mathf.Clamp(delta, -edgeSpinSpeed * Time.deltaTime, edgeSpinSpeed * Time.deltaTime);
        if (Mathf.Abs(step) < 0.001f) return;

        // 绕笔尖旋转：先记下笔尖世界坐标，转完把位置补回去
        Vector3 local = new Vector3(tipLocalOffset.x * scale.x, tipLocalOffset.y * scale.y, 0f);
        transform.rotation = Quaternion.Euler(0f, 0f, cur + step);
        transform.position = tip - transform.rotation * local;
    }

    /// <summary>从 curZ 出发找最小可行旋转角（绕笔尖，两个方向交替试探）</summary>
    private bool TryFindFitAngle(float curZ, Vector3 tip, Vector3 localTip, Vector3 scale, Rect view, out float targetZ)
    {
        for (float a = 2f; a <= 180f; a += 2f)
        {
            if (FitsAt(curZ, a, tip, localTip, scale, view)) { targetZ = curZ + a; return true; }
            if (FitsAt(curZ, -a, tip, localTip, scale, view)) { targetZ = curZ - a; return true; }
        }
        targetZ = curZ;
        return false;
    }

    /// <summary>假设在 curZ 基础上再转 deg 度（绕笔尖），整张图是否完全在屏内</summary>
    private bool FitsAt(float curZ, float deg, Vector3 tip, Vector3 localTip, Vector3 scale, Rect view)
    {
        Quaternion rot = Quaternion.Euler(0f, 0f, curZ + deg);
        Vector3 pos = tip - rot * localTip;
        Bounds lb = sr.sprite.bounds;
        for (int i = 0; i < 4; i++)
        {
            float sx = (i == 0 || i == 3) ? lb.min.x : lb.max.x;
            float sy = (i < 2) ? lb.min.y : lb.max.y;
            Vector3 p = pos + rot * new Vector3(sx * scale.x, sy * scale.y, 0f);
            if (p.x < view.xMin + edgePadding || p.x > view.xMax - edgePadding ||
                p.y < view.yMin + edgePadding || p.y > view.yMax - edgePadding)
                return false;
        }
        return true;
    }

    private bool IsFullyVisible(Rect view)
    {
        return TryGetSpriteAABB(out Vector2 min, out Vector2 max) &&
               min.x >= view.xMin + edgePadding && max.x <= view.xMax - edgePadding &&
               min.y >= view.yMin + edgePadding && max.y <= view.yMax - edgePadding;
    }

    /// <summary>把整张图硬性推回屏幕内（旋转来不及或无法完全容下时的兜底）</summary>
    private void ClampSpriteInside(Rect view)
    {
        if (!TryGetSpriteAABB(out Vector2 min, out Vector2 max)) return;

        float dx = 0f, dy = 0f;
        if (min.x < view.xMin + edgePadding) dx = view.xMin + edgePadding - min.x;
        else if (max.x > view.xMax - edgePadding) dx = view.xMax - edgePadding - max.x;

        if (min.y < view.yMin + edgePadding) dy = view.yMin + edgePadding - min.y;
        else if (max.y > view.yMax - edgePadding) dy = view.yMax - edgePadding - max.y;

        if (dx != 0f || dy != 0f) transform.position += new Vector3(dx, dy, 0f);
    }

    /// <summary>按当前姿态直接算出精灵的世界包围盒（不依赖渲染器缓存，避免滞后一帧）</summary>
    private bool TryGetSpriteAABB(out Vector2 min, out Vector2 max)
    {
        min = max = Vector2.zero;
        if (sr == null || sr.sprite == null) return false;

        Bounds lb = sr.sprite.bounds;
        Vector3 scale = transform.lossyScale;
        Quaternion rot = transform.rotation;
        Vector3 pos = transform.position;

        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        for (int i = 0; i < 4; i++)
        {
            float sx = (i == 0 || i == 3) ? lb.min.x : lb.max.x;
            float sy = (i < 2) ? lb.min.y : lb.max.y;
            Vector3 p = pos + rot * new Vector3(sx * scale.x, sy * scale.y, 0f);
            minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
            minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y);
        }

        min = new Vector2(minX, minY);
        max = new Vector2(maxX, maxY);
        return true;
    }

    // ---------- 命中 / 坐标 ----------

    /// <summary>场景平移前查询：指针是否压在可检视/拖动的工具上</summary>
    public static bool IsPointerOverAny(Camera camera, Vector2 screen)
    {
        for (int i = 0; i < all.Count; i++)
        {
            TapInspectDrag t = all[i];
            if (t == null) continue;
            Camera c = t.cam != null ? t.cam : camera;
            if (c == null) continue;
            if (t.IsPointerOnThis(t.ScreenToWorld(screen))) return true;
        }
        return false;
    }

    private bool IsPointerOnThis(Vector3 world)
    {
        if (col != null && col.enabled)
            foreach (var hit in Physics2D.OverlapPointAll(world)) if (hit == col) return true;
        for (int i = 0; i < renderers.Count; i++)
        {
            SpriteRenderer r = renderers[i];
            if (r == null || !r.enabled) continue;
            Bounds b = r.bounds;
            if (world.x >= b.min.x && world.x <= b.max.x && world.y >= b.min.y && world.y <= b.max.y) return true;
        }
        return false;
    }

    private Vector3 ScreenToWorld(Vector2 screen)
    {
        Vector3 p = screen;
        p.z = cam.WorldToScreenPoint(transform.position).z;
        return cam.ScreenToWorldPoint(p);
    }

    // ---------- 背景压暗 ----------

    private void EnsureDim()
    {
        if (dimGo != null) return;
        dimGo = new GameObject(name + "_Dim");
        dimGo.transform.SetParent(cam.transform, false);
        var dimSr = dimGo.AddComponent<SpriteRenderer>();
        Texture2D white = Texture2D.whiteTexture;
        dimSr.sprite = Sprite.Create(white, new Rect(0f, 0f, white.width, white.height), new Vector2(0.5f, 0.5f), white.width);
        dimSr.color = dimColor;
        dimSr.sortingOrder = DimOrder;
        float h = 2f * cam.orthographicSize;
        float w = h * cam.aspect;
        Vector3 native = dimSr.sprite.bounds.size;
        dimGo.transform.localScale = new Vector3(w / Mathf.Max(1e-4f, native.x), h / Mathf.Max(1e-4f, native.y), 1f);
        dimGo.transform.localPosition = new Vector3(0f, 0f, 10f);
        dimGo.SetActive(false);
    }

    private void SetDim(bool on) { if (dimGo != null) dimGo.SetActive(on); }
}
