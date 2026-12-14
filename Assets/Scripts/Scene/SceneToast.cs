using ClimbPole;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 场景通用的顶部提示条（图标 + 标题 + 正文），淡入显示、自动淡出。
/// 结构与 SocketHoleCheckManager 的插孔弹窗一致，抽出来给其它交互复用。
/// </summary>
public class SceneToast : MonoBehaviour
{
    static readonly Color PanelBg = new Color(0.055f, 0.106f, 0.165f, 0.98f);
    static readonly Color PanelLine = new Color(0.32f, 0.40f, 0.45f, 0.70f);

    public static SceneToast Create(Transform parent, int sortingOrder)
    {
        var go = new GameObject("场景提示条", typeof(Canvas), typeof(CanvasScaler));
        go.transform.SetParent(parent, false);

        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;

        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = ClimbPole.UIScale.Reference;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        var toast = go.AddComponent<SceneToast>();
        toast.Build(go.transform);
        return toast;
    }

    CanvasGroup group;
    Image iconBg;
    Text headline;
    Text body;
    RectTransform rootRect;
    float hideAt;
    float fadeSeconds = 0.35f;
    const float MinPanelHeight = 132f;

    void Build(Transform canvas)
    {
        RectTransform root = UIKit.Node(canvas, "Toast");
        rootRect = root;
        root.anchorMin = new Vector2(0.5f, 1f);
        root.anchorMax = new Vector2(0.5f, 1f);
        root.pivot = new Vector2(0.5f, 1f);
        root.anchoredPosition = new Vector2(0f, -110f);
        root.sizeDelta = new Vector2(820f, 132f);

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

        body = UIKit.Label(root, "", 32, UITheme.Text, TextAnchor.MiddleLeft, true);
        UIKit.Anchor(body.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f),
            new Vector2(108f, 14f), new Vector2(-32f, -56f));

        group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;
    }

    /// <summary>显示一条提示（同一时间只显示最新一条）</summary>
    public void Show(string title, string text, Color iconColor, float seconds = 2.4f)
    {
        if (group == null) return;

        headline.text = title;
        body.text = text;
        if (iconBg != null) iconBg.color = iconColor;

        // 正文区固定留出标题行（上下留白共 70），面板高度随文案行数自适应，避免长提示被截断
        if (rootRect != null)
        {
            float need = body.preferredHeight + 70f;
            rootRect.sizeDelta = new Vector2(rootRect.sizeDelta.x, Mathf.Max(MinPanelHeight, need));
        }

        group.alpha = 1f;
        hideAt = Time.unscaledTime + Mathf.Max(0.05f, seconds);
    }

    public void Hide()
    {
        if (group != null) group.alpha = 0f;
    }

    void Update()
    {
        if (group == null || group.alpha <= 0f) return;

        float now = Time.unscaledTime;
        if (now > hideAt)
        {
            float k = (now - hideAt) / Mathf.Max(0.01f, fadeSeconds);
            group.alpha = Mathf.Clamp01(1f - k);
        }
    }
}
