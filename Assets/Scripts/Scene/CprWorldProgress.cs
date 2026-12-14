using ClimbPole;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 心肺复苏进度指示（高压 / 低压共用）：挂在屏幕坐标的「场景标记层」，跟随伤者身体，
/// 不占 HUD 面板的地方。胸外按压显示 12 / 30 的进度，人工呼吸随按住时长涨，
/// 满 1 秒变绿、超过 2 秒变黄。只做显示，不含任何流程逻辑。
/// </summary>
public sealed class CprWorldProgress : MonoBehaviour
{
    static readonly Color Track = UITheme.Hex("#0E1B2AD9");
    static readonly Color Line = UITheme.Hex("#365067");
    static readonly Color Accent = UITheme.Hex("#2F80ED");
    static readonly Color Good = UITheme.Hex("#2FBF71");
    static readonly Color Warn = UITheme.Hex("#F2C94C");
    static readonly Color Ink = UITheme.Hex("#EAF2FA");

    const float BarWidth = 210f;
    const float BarHeight = 14f;

    RectTransform root;
    Image track, fill;
    Text label;
    CanvasGroup group;
    Camera cam;
    Vector3 anchor;
    bool visible;

    public static CprWorldProgress Create(Transform layer, Font font)
    {
        var go = new GameObject("心肺复苏进度", typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(layer, false);
        var p = go.AddComponent<CprWorldProgress>();
        p.Build(rt, font);
        return p;
    }

    void Build(RectTransform rt, Font font)
    {
        root = rt;
        root.pivot = new Vector2(0.5f, 0f);
        group = root.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;

        track = UIKit.PanelStroked(root, "底", Track, Line, 7, 1f);
        track.raycastTarget = false;
        var trt = track.rectTransform;
        trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 0f);
        trt.pivot = new Vector2(0.5f, 0f);
        trt.anchoredPosition = Vector2.zero;
        trt.sizeDelta = new Vector2(BarWidth, BarHeight);

        var fillRt = UIKit.Node(trt, "进度");
        fill = fillRt.gameObject.AddComponent<Image>();
        fill.sprite = SpriteFactory.RoundedSlice(6, Color.white);
        fill.type = Image.Type.Sliced;
        fill.color = Accent;
        fill.raycastTarget = false;
        fillRt.anchorMin = new Vector2(0f, 0f);
        fillRt.anchorMax = new Vector2(0f, 1f);
        fillRt.pivot = new Vector2(0f, 0.5f);
        fillRt.anchoredPosition = new Vector2(2f, 0f);
        fillRt.sizeDelta = new Vector2(0f, -4f);

        var lrt = UIKit.Node(root, "文字");
        label = lrt.gameObject.AddComponent<Text>();
        label.font = font != null ? font : UITheme.Font;
        label.color = Ink;
        label.fontSize = ClimbPole.UIScale.Text(18);
        label.fontStyle = FontStyle.Bold;
        label.alignment = TextAnchor.LowerCenter;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.raycastTarget = false;
        label.supportRichText = false;
        lrt.anchorMin = lrt.anchorMax = new Vector2(0.5f, 0f);
        lrt.pivot = new Vector2(0.5f, 0f);
        lrt.anchoredPosition = new Vector2(0f, BarHeight + 6f);
        lrt.sizeDelta = new Vector2(BarWidth + 90f, 24f);

        root.gameObject.SetActive(false);
    }

    /// <summary>进度条挂靠的世界坐标（一般是伤者胸口上方）。关卡每帧调用，条子就跟着伤者走。</summary>
    public void SetAnchor(Vector3 world)
    {
        anchor = world;
        if (visible) Place();
    }

    /// <summary>胸外按压：current / total。</summary>
    public void ShowCompress(int current, int total, string text)
    {
        SetFill(total <= 0 ? 0f : current / (float)total, Accent);
        SetText(text);
        SetVisible(true);
    }

    /// <summary>人工呼吸：t01 为「按住满 1 秒」的完成度，over 表示已超过 2 秒。</summary>
    public void ShowBreath(float t01, bool over, string text)
    {
        float t = Mathf.Clamp01(t01);
        SetFill(t, over ? Warn : (t >= 0.999f ? Good : Accent));
        SetText(text);
        SetVisible(true);
    }

    public void Hide()
    {
        SetVisible(false);
    }

    void SetFill(float t, Color color)
    {
        if (fill == null) return;
        fill.rectTransform.sizeDelta = new Vector2(Mathf.Max(0f, (BarWidth - 4f) * Mathf.Clamp01(t)), -4f);
        fill.color = color;
    }

    void SetText(string text)
    {
        if (label == null) return;
        label.text = text ?? "";
        label.gameObject.SetActive(!string.IsNullOrEmpty(text));
    }

    void SetVisible(bool on)
    {
        bool was = visible;
        visible = on;
        if (root == null) return;
        if (root.gameObject.activeSelf != on) root.gameObject.SetActive(on);
        if (on && !was) Place();   // 刚显示时先摆好位置，避免第一帧闪在原点
    }

    /// <summary>把界面挪到 anchor 对应的屏幕位置（anchor 在相机背后就藏起来）。</summary>
    void Place()
    {
        if (cam == null) cam = Camera.main;
        if (cam == null || root == null) return;
        Vector3 sp = cam.WorldToScreenPoint(anchor);
        if (sp.z < 0f) { root.gameObject.SetActive(false); return; }
        root.position = sp;
    }
}
