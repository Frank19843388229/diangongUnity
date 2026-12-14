using ClimbPole;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 心肺复苏喊话气泡（高压 / 低压共用）：挂在屏幕坐标的「场景标记层」，跟随伤者头顶上方，
/// 用大号字显示「您好，请醒醒！」「伤者无意识，快来人帮忙，拨打 120！」等喊话，到时自动淡出。
/// </summary>
public sealed class CprSpeechBubble : MonoBehaviour
{
    static readonly Color Fill = UITheme.Hex("#0E1B2AE6");
    static readonly Color StrokeShout = UITheme.Hex("#6FB1FF");
    static readonly Color StrokeDim = UITheme.Hex("#365067");
    static readonly Color Ink = UITheme.Hex("#EAF2FA");
    static readonly Color Muted = UITheme.Hex("#9DB1C4");

    RectTransform root, tail;
    Image body;
    Text label;
    CanvasGroup group;
    Camera cam;
    Vector3 anchor;
    float hideAt;

    public static CprSpeechBubble Create(Transform layer, Font font)
    {
        var go = new GameObject("喊话气泡", typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(layer, false);
        var b = go.AddComponent<CprSpeechBubble>();
        b.Build(rt, font);
        return b;
    }

    void Build(RectTransform rt, Font font)
    {
        root = rt;
        root.pivot = new Vector2(0.5f, 0f);
        group = root.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;

        // 尾巴先建、先渲染，被气泡主体盖住上半截，只露出指向头顶的小三角
        tail = UIKit.Node(root, "尾巴");
        var tailImg = tail.gameObject.AddComponent<Image>();
        tailImg.sprite = SpriteFactory.Rect(10, 10, Color.white);
        tailImg.color = Fill;
        tailImg.raycastTarget = false;
        tail.anchorMin = tail.anchorMax = new Vector2(0.5f, 0f);
        tail.pivot = new Vector2(0.5f, 0.5f);
        tail.anchoredPosition = Vector2.zero;
        tail.sizeDelta = new Vector2(14f, 14f);
        tail.localRotation = Quaternion.Euler(0f, 0f, 45f);

        body = UIKit.PanelStroked(root, "气泡", Fill, StrokeShout, 18, 2f);
        var brt = body.rectTransform;
        brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0f);
        brt.pivot = new Vector2(0.5f, 0f);
        brt.anchoredPosition = new Vector2(0f, 6f);
        body.raycastTarget = false;

        label = UIKit.Node(brt, "文字").gameObject.AddComponent<Text>();
        label.font = font != null ? font : UITheme.Font;
        label.color = Ink;
        label.fontSize = ClimbPole.UIScale.Text(26);
        label.fontStyle = FontStyle.Bold;
        label.alignment = TextAnchor.MiddleCenter;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.raycastTarget = false;
        label.supportRichText = false;
        UIKit.Stretch(label.rectTransform, 18, 10, 18, 10);

        root.gameObject.SetActive(false);
    }

    /// <summary>在 world（通常是伤者头顶上方）显示喊话，seconds 秒后淡出。dim=true 为灰色小字（旁白，如「没有反应」）。</summary>
    public void Show(string text, Vector3 world, float seconds, bool dim = false)
    {
        if (root == null) return;
        anchor = world;
        label.text = text;
        label.fontSize = ClimbPole.UIScale.Text(dim ? 20 : 26);
        label.color = dim ? Muted : Ink;
        body.sprite = SpriteFactory.RoundedSlice(18, Fill, dim ? StrokeDim : StrokeShout, 2f);

        // 按文字自适应宽高
        float w = Mathf.Clamp(label.preferredWidth + 36f, 110f, 460f);
        body.rectTransform.sizeDelta = new Vector2(w, 44f);
        float h = Mathf.Max(44f, label.preferredHeight + 20f);
        body.rectTransform.sizeDelta = new Vector2(w, h);

        hideAt = Time.unscaledTime + Mathf.Max(0.5f, seconds);
        group.alpha = 1f;
        root.gameObject.SetActive(true);
        Place();
    }

    public void Hide()
    {
        if (root != null) root.gameObject.SetActive(false);
    }

    void Update()
    {
        if (root == null || !root.gameObject.activeSelf) return;
        Place();
        if (Time.unscaledTime > hideAt)
        {
            group.alpha = Mathf.MoveTowards(group.alpha, 0f, Time.unscaledDeltaTime * 4f);
            if (group.alpha <= 0.01f) root.gameObject.SetActive(false);
        }
    }

    void Place()
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) return;
        Vector3 sp = cam.WorldToScreenPoint(anchor);
        if (sp.z < 0f) { root.gameObject.SetActive(false); return; }
        root.position = sp;
    }
}
