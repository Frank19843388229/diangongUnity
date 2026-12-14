using System.Collections.Generic;
using ClimbPole;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 验电笔检查插座插孔：
/// 笔尖碰撞箱碰到某个插孔碰撞箱时视为“插入”，销毁该插孔的碰撞箱，
/// 并弹窗提示还剩多少个插孔需要检查；全部检查完后提示完成。
/// </summary>
[DisallowMultipleComponent]
public class SocketHoleCheckManager : MonoBehaviour
{
    [Header("引用（留空时自动查找）")]
    [Tooltip("插座面板，其子物体中包含各个插孔碰撞箱")]
    [SerializeField] Transform socketRoot;
    [Tooltip("验电笔的拖拽组件，用来取笔尖碰撞箱")]
    [SerializeField] TapInspectDrag pen;

    [Header("检测")]
    [Tooltip("只统计名字以该前缀开头的碰撞箱")]
    [SerializeField] string holeNamePrefix = "插座孔";
    [Tooltip("笔尖与插孔碰撞箱中心间距小于该值即视为碰到（0 表示必须重叠）")]
    [SerializeField] float touchDistance = 0.02f;

    [Header("弹窗")]
    [Tooltip("弹窗停留秒数")]
    [SerializeField] float popupSeconds = 2.4f;
    [Tooltip("淡出秒数")]
    [SerializeField] float fadeSeconds = 0.35f;
    [Tooltip("弹窗 Canvas 排序层级")]
    [SerializeField] int canvasSortingOrder = 300;

    static readonly Color PanelBg = new Color(0.055f, 0.106f, 0.165f, 0.98f);
    static readonly Color PanelLine = new Color(0.32f, 0.40f, 0.45f, 0.70f);

    readonly List<Collider2D> holes = new List<Collider2D>();
    readonly List<Collider2D> allHoles = new List<Collider2D>();

    int total;
    int remaining;

    CanvasGroup group;
    Text headline;
    Text counter;
    Image iconBg;
    SceneStepCard stepCard;
    float hideAt;

    void Awake()
    {
        if (socketRoot == null) socketRoot = FindSocketRoot();
        CollectHoles();
        BuildPopup();
        stepCard = SceneStepCard.Create(transform, canvasSortingOrder + 10, 0);
    }

    void Start()
    {
        if (pen == null) pen = Object.FindFirstObjectByType<TapInspectDrag>();
        if (pen == null)
            Debug.LogWarning("[SocketHoleCheckManager] 没有找到验电笔（TapInspectDrag），插孔检测不会生效。", this);
    }

    Transform FindSocketRoot()
    {
        GameObject go = GameObject.Find("插座面板_抠图_0");
        return go != null ? go.transform : null;
    }

    void CollectHoles()
    {
        holes.Clear();
        allHoles.Clear();
        IEnumerable<Collider2D> source = socketRoot != null
            ? socketRoot.GetComponentsInChildren<Collider2D>(true)
            : Object.FindObjectsByType<Collider2D>(FindObjectsSortMode.None);

        foreach (Collider2D c in source)
        {
            if (c == null) continue;
            if (!c.name.StartsWith(holeNamePrefix)) continue;
            holes.Add(c);
            allHoles.Add(c);
        }

        total = holes.Count;
        remaining = total;
    }

    /// <summary>重置插孔检查：所有插孔恢复可检查（供场景重置面板调用）</summary>
    public void ResetChecks()
    {
        // 兼容旧版本：若之前是销毁的，重新收集一遍；现在改为禁用，这里直接恢复
        if (allHoles.Count == 0 || allHoles.Exists(h => h == null))
        {
            CollectHoles();
        }
        else
        {
            holes.Clear();
            for (int i = 0; i < allHoles.Count; i++)
            {
                Collider2D c = allHoles[i];
                if (c == null) continue;
                c.enabled = true;
                holes.Add(c);
            }
            total = holes.Count;
            remaining = total;
        }

        for (int i = 0; i < holes.Count; i++)
            if (holes[i] != null) holes[i].enabled = true;

        if (group != null) group.alpha = 0f;
        stepCard?.Reopen();
    }

    void Update()
    {
        DetectInsert();
        TickPopup();
        UpdateStepCard();
    }

    void UpdateStepCard()
    {
        if (stepCard == null) return;
        if (remaining <= 0)
        {
            stepCard.Show(0, "完成", "插孔检查完成",
                total + " 个插孔已全部检查完毕", UITheme.Good, 1);
        }
        else
        {
            stepCard.Show(0, "剩 " + remaining, "用验电笔检查插孔",
                "拖动验电笔，将笔尖依次插入每个插孔", UITheme.Accent, 1);
        }
    }

    // ---------------------------------------------------------------- 检测插入

    void DetectInsert()
    {
        if (remaining <= 0) return;

        Collider2D tip = pen != null ? pen.TipCollider : null;
        if (tip == null || !tip.enabled) return;

        Collider2D best = null;
        float bestDist = float.MaxValue;

        for (int i = 0; i < holes.Count; i++)
        {
            Collider2D hole = holes[i];
            if (hole == null || !hole.enabled) continue;

            float dist;
            ColliderDistance2D cd = hole.Distance(tip);
            if (cd.isValid)
                dist = cd.isOverlapped ? 0f : cd.distance;
            else
                dist = tip.bounds.Intersects(hole.bounds) ? 0f : float.MaxValue;

            if (dist <= touchDistance && dist < bestDist)
            {
                bestDist = dist;
                best = hole;
            }
        }

        if (best != null) Insert(best);
    }

    void Insert(Collider2D hole)
    {
        string holeName = hole.name;

        holes.Remove(hole);
        // 只禁用碰撞箱，物体本身保留，重置时可以直接恢复
        hole.enabled = false;
        remaining = Mathf.Max(0, remaining - 1);

        if (remaining > 0)
        {
            ShowPopup("已插入：" + holeName, "还剩 " + remaining + " 个插孔待检查", UITheme.Warn);
        }
        else
        {
            ShowPopup("检查完成", total + " 个插孔已全部检查完毕", UITheme.Good);
            hideAt = Time.unscaledTime + popupSeconds + 1.5f;
        }
    }

    // ---------------------------------------------------------------- 弹窗

    void BuildPopup()
    {
        var canvasGo = new GameObject("插孔检查弹窗", typeof(Canvas), typeof(CanvasScaler));
        canvasGo.transform.SetParent(transform, false);

        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = canvasSortingOrder;

        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = ClimbPole.UIScale.Reference;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        RectTransform root = UIKit.Node(canvasGo.transform, "Toast");
        root.anchorMin = new Vector2(0.5f, 1f);
        root.anchorMax = new Vector2(0.5f, 1f);
        root.pivot = new Vector2(0.5f, 1f);
        root.anchoredPosition = new Vector2(0f, -110f);
        root.sizeDelta = new Vector2(760f, 132f);

        Image bg = UIKit.PanelStroked(root, "Bg", PanelBg, PanelLine, 4, 2f);
        UIKit.Stretch(bg.rectTransform, 0f, 0f, 0f, 0f);

        iconBg = UIKit.Img(root, "IconBg", SpriteFactory.Circle(56, UITheme.Warn));
        UIKit.Anchor(iconBg.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(30f, -28f), new Vector2(86f, 28f));

        Image tick = UIKit.Img(iconBg.rectTransform, "Tick", SpriteFactory.Check(36, Color.white));
        UIKit.Stretch(tick.rectTransform, 10f, 10f, 10f, 10f);

        headline = UIKit.Label(root, "", 24, UITheme.Muted, TextAnchor.MiddleLeft);
        UIKit.Anchor(headline.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(108f, -58f), new Vector2(-32f, -18f));

        counter = UIKit.Label(root, "", 34, UITheme.Text, TextAnchor.MiddleLeft, true);
        UIKit.Anchor(counter.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f),
            new Vector2(108f, 14f), new Vector2(-32f, -56f));

        group = canvasGo.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;
    }

    void ShowPopup(string title, string body, Color iconColor)
    {
        if (group == null) return;

        headline.text = title;
        counter.text = body;
        if (iconBg != null) iconBg.color = iconColor;

        group.alpha = 1f;
        hideAt = Time.unscaledTime + popupSeconds;
    }

    void TickPopup()
    {
        if (group == null || group.alpha <= 0f) return;

        float now = Time.unscaledTime;
        if (now >= hideAt + fadeSeconds)
        {
            group.alpha = 0f;
            return;
        }

        if (now > hideAt)
            group.alpha = 1f - (now - hideAt) / Mathf.Max(0.01f, fadeSeconds);
    }
}
