using System.Collections;
using System.Collections.Generic;
using ClimbPole;
using UnityEngine;
using UnityEngine.UI;

/// <summary>场景内的隐患、电缆、火花、安全区与交互热点（partial 实现）。</summary>
public partial class LowVoltageShockRescue
{
    // ------------------------------------------------------------------ 世界效果总装
    void BuildWorldFx()
    {
        BuildBackdrop();
        BuildSafeZone();
        BuildCable();
        BuildSparks();
        BuildSpots();
        BuildCprHands();
        BuildWorldLabels();
        BuildDragLine();
    }

    void BuildBackdrop()
    {
        // 恢复房间背景图，只确保渲染在最底层
        var bg = GameObject.Find("bg_0");
        if (bg != null)
        {
            bg.SetActive(true);
            var sr = bg.GetComponent<SpriteRenderer>();
            if (sr != null) sr.sortingOrder = -100;
        }

        if (cam == null) cam = Camera.main;
        if (cam != null) cam.orthographic = true;
    }

    void BuildSafeZone()
    {
        // 不再画绿色区域，只保留拖离的目标位置
        safeZoneRoot = new GameObject("安全区");
        safeZoneRoot.transform.position = new Vector3(2.0f, -2.30f, 0.7f);
        safeZoneRoot.SetActive(false);
    }

    void BuildCable()
    {
        var root = new GameObject("漏电电缆");
        root.transform.position = Vector3.zero;
        cableRoot = root.transform;

        Vector3 a = new Vector3(-3.93f, 0.05f, 0.22f);
        Vector3 b = new Vector3(-4.28f, -0.42f, 0.20f);
        Vector3 c = new Vector3(-4.95f, -0.95f, 0.19f);
        Vector3 d = new Vector3(-5.42f, -1.48f, 0.19f);
        Vector3 e = new Vector3(Contact.x, Contact.y, 0.18f);

        AddCableSegment(a, b, new Color(0.13f, 0.14f, 0.15f, 1f), 0.11f, 9);
        AddCableSegment(b, c, new Color(0.12f, 0.13f, 0.14f, 1f), 0.10f, 9);
        AddCableSegment(c, d, new Color(0.11f, 0.12f, 0.13f, 1f), 0.10f, 9);
        AddCableSegment(d, e, new Color(0.10f, 0.11f, 0.12f, 1f), 0.09f, 9);

        // 裸露的红色线芯
        var tipGo = new GameObject("裸露线芯");
        tipGo.transform.SetParent(cableRoot, false);
        tipGo.transform.position = Contact;
        cableTip = tipGo.AddComponent<SpriteRenderer>();
        cableTip.sprite = SpriteFactory.Circle(64, Color.white);
        cableTip.color = new Color(0.95f, 0.28f, 0.18f, 1f);
        cableTip.sortingOrder = 11;
        tipGo.transform.localScale = new Vector3(0.26f, 0.26f, 1f);
    }

    void AddCableSegment(Vector3 a, Vector3 b, Color color, float width, int order)
    {
        var go = new GameObject("电缆段");
        go.transform.SetParent(cableRoot, false);
        go.transform.position = (a + b) * 0.5f;
        Vector3 d = b - a;
        go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        go.transform.localScale = new Vector3(d.magnitude, width, 1f);

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = SpriteFactory.Rect(100, 100, Color.white);
        sr.color = color;
        sr.sortingOrder = order;
    }

    void BuildSparks()
    {
        // 不再显示电火花
    }

    void SetSparkBitsVisible(bool on)
    {
        for (int i = 0; i < sparkBits.Count; i++)
            if (sparkBits[i] != null)
                sparkBits[i].gameObject.SetActive(on);
    }

    void SetLiveLabel(bool on)
    {
        if (liveLabel != null) liveLabel.SetVisible(on);
        if (cableTip != null)
            cableTip.color = on
                ? new Color(0.95f, 0.28f, 0.18f, 1f)
                : new Color(0.34f, 0.36f, 0.38f, 1f);
    }

    void UpdateSparks(float t)
    {
        if (sparkRoot == null || powerCut) return;
        bool burst = t < sparkBurstUntil;
        float boost = burst ? 1.8f : 1f;

        if (sparkGlow != null)
        {
            float a = 0.28f + 0.16f * (0.5f + 0.5f * Mathf.Sin(t * 11f));
            sparkGlow.color = new Color(1f, 0.62f, 0.16f, Mathf.Clamp01(a * boost));
            float s = (1.0f + 0.10f * Mathf.Sin(t * 7f)) * boost;
            sparkGlow.transform.localScale = new Vector3(s, s, 1f);
        }

        if (sparkRing != null)
        {
            float s = (0.46f + 0.10f * (0.5f + 0.5f * Mathf.Sin(t * 5.2f))) * boost;
            sparkRing.transform.localScale = new Vector3(s, s, 1f);
            sparkRing.color = new Color(1f, 0.9f, 0.42f, 0.55f + 0.4f * (0.5f + 0.5f * Mathf.Sin(t * 9f)));
        }

        for (int i = 0; i < sparkBits.Count; i++)
        {
            var sr = sparkBits[i];
            if (sr == null) continue;
            float seed = i * 1.37f;
            float ang = t * 2.4f + seed;
            float r = (0.22f + 0.55f * (0.5f + 0.5f * Mathf.Sin(t * 8.5f + seed))) * boost;
            float x = Mathf.Cos(ang) * r;
            float y = Mathf.Sin(ang) * r * 0.75f;
            sr.transform.localPosition = new Vector3(x, y, 0f);
            float flicker = 0.55f + 0.45f * Mathf.Sin(t * 21f + seed * 3f);
            Color c = sr.color;
            c.a = Mathf.Clamp01(flicker);
            sr.color = c;
        }
    }

    void BuildSpots()
    {
        // 只留不可见的热点用于点击判定，不再显示任何文字
        stickSpot = MakeSpot("木棒", Warn,
            stickHomePos + new Vector3(0f, 0.20f, 0f), null, 210);
        breakerSpot = MakeSpot("漏电保护器", Bad,
            breaker != null ? breaker.position : new Vector3(-3.93f, 1.25f, 0f), OnBreakerClicked, 116);
        cprSpot = MakeSpot("胸外按压", Accent,
            worker != null ? worker.position + new Vector3(0f, 0.25f, 0f) : new Vector3(1.75f, -2.10f, 0f),
            OnChestClicked, 170);
    }

    void BuildCprHands()
    {
        Sprite gesture = Resources.Load<Sprite>("心肺复苏手势_抠图");
        if (gesture == null) return;

        var go = new GameObject("心肺复苏手势");
        cprHandsSr = go.AddComponent<SpriteRenderer>();
        cprHandsSr.sprite = gesture;
        cprHandsSr.color = Color.white;
        cprHandsSr.sortingOrder = 24;
        go.transform.localScale = Vector3.one * 0.18f;
        go.transform.position = worker != null
            ? worker.position + new Vector3(-0.35f, 0.70f, 0.08f)
            : new Vector3(1.40f, -1.65f, -0.92f);
        cprHandsHome = go.transform.position;
        go.SetActive(false);
    }

    // 伤者被拖离后位置会变化，因此胸外按压手势和热点必须按当前身体位置重新计算，
    // 不能继续使用场景初始化时记录的旧坐标。
    void SyncCprHandsToWorker()
    {
        if (worker == null || workerSr == null || workerSr.sprite == null) return;

        Vector3 chest = GetCprChestWorld();
        if (cprSpot != null) cprSpot.world = chest;

        if (cprHandsSr == null || cprHandsSr.sprite == null) return;
        Sprite gesture = cprHandsSr.sprite;
        const float contactYRatio = 0.82f; // 掌根接触点位于手势图下部，而不是图片中心
        Vector2 contactPixel = new Vector2(
            gesture.pivot.x,
            gesture.rect.size.y * contactYRatio);
        Vector3 contactOffset = new Vector3(
            (contactPixel.x - gesture.pivot.x) / gesture.pixelsPerUnit * cprHandsSr.transform.lossyScale.x,
            (gesture.pivot.y - contactPixel.y) / gesture.pixelsPerUnit * cprHandsSr.transform.lossyScale.y,
            0f);

        cprHandsHome = chest - contactOffset;
        cprHandsHome.z = worker.position.z + 0.08f;
        cprHandsSr.transform.position = cprHandsHome;
    }

    Vector3 GetCprChestWorld()
    {
        if (worker == null || workerSr == null || workerSr.sprite == null)
            return new Vector3(VictimTargetX, -2.10f, -1f);

        // 工人源图采用正面偏侧面站姿：胸骨中心约在像素 (420, 950)。
        // 源图中 y≈837 仍在下巴/脖子附近，y≈1040 已到上腹；取 950 对应胸口中央。
        // 先换算到工人本地坐标，再通过 TransformPoint 跟随移动和躺姿旋转。
        const float chestPixelX = 420f;
        const float chestPixelY = 950f;
        Sprite body = workerSr.sprite;
        Vector3 localChest = new Vector3(
            (chestPixelX - body.pivot.x) / body.pixelsPerUnit,
            (body.pivot.y - chestPixelY) / body.pixelsPerUnit,
            0f);
        return worker.TransformPoint(localChest);
    }

    WorldSpot MakeSpot(string name, Color color, Vector3 world, System.Action action, int size = 116)
    {
        var root = UIKit.Node(worldLayer, name);
        root.sizeDelta = new Vector2(size, size);

        var group = root.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;

        var spot = new WorldSpot
        {
            root = root,
            world = world,
            color = color,
            action = action
        };
        spot.SetColor(color);
        root.gameObject.SetActive(false);
        return spot;
    }

    void BuildWorldLabels()
    {
        safeLabel = WorldLabel.Create(worldLayer, "安全区", new Vector3(2.0f, -0.95f, 0.7f),
            UITheme.Hex("#0F7A46"), 20, Vector3.zero, false);
        safeLabel.SetVisible(false);
    }

    void BuildDragLine()
    {
        var img = UIKit.Node(hudLayer, "拖拽线").gameObject.AddComponent<Image>();
        img.sprite = SpriteFactory.Rect(8, 8, Color.white);
        img.color = new Color(Warn.r, Warn.g, Warn.b, 0.85f);
        img.raycastTarget = false;
        var rt = img.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.sizeDelta = new Vector2(200f, 8f);
        img.gameObject.SetActive(false);
        dragLine = img;
    }
}
