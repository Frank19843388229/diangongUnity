using ClimbPole;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// 隐患排查场景的 UI 工具：画布、圆角控件、字体，以及确保场景里有 EventSystem。
/// 供放大镜和 AI 判分面板共用。
/// </summary>
public static class HazardUI
{
    public static readonly Color Accent = new Color(0.96f, 0.64f, 0.18f, 1f);
    public static readonly Color PanelBg = new Color(0.055f, 0.095f, 0.16f, 0.97f);
    public static readonly Color PanelStroke = new Color(0.34f, 0.46f, 0.60f, 0.9f);
    public static readonly Color LogBg = new Color(0.02f, 0.05f, 0.09f, 0.9f);
    public static readonly Color InputBg = new Color(0.10f, 0.16f, 0.26f, 0.95f);
    public static readonly Color DarkBtn = new Color(0.16f, 0.24f, 0.36f, 0.95f);

    static Font font;

    public static Font UiFont
    {
        get
        {
            if (font != null) return font;
            try { font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { }
            if (font == null) { try { font = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch { } }
            return font;
        }
    }

    /// <summary>场景没有 EventSystem 时补一个（新输入系统，按钮/输入框才收得到事件）。</summary>
    public static void EnsureEventSystem()
    {
        if (Object.FindAnyObjectByType<EventSystem>() != null) return;
        var go = new GameObject("EventSystem");
        go.AddComponent<EventSystem>();
        go.AddComponent<InputSystemUIInputModule>();
    }

    /// <summary>创建全屏 Overlay 画布，参考分辨率 1920×1080。</summary>
    public static Canvas CreateCanvas(string name, Transform parent, int sortingOrder)
    {
        var go = new GameObject(name, typeof(RectTransform));
        if (parent != null) go.transform.SetParent(parent, false);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = ClimbPole.UIScale.Reference;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();
        var rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        return canvas;
    }

    public static void SetRect(RectTransform rt, Vector2 anchor, Vector2 anchoredPos, Vector2 size)
    {
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;
    }

    public static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    public static Image RoundedImage(Transform parent, string name, Vector2 anchor,
        Vector2 anchoredPos, Vector2 size, float radius, Color fill,
        Color? stroke = null, float strokeW = 0f)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        SetRect(rt, anchor, anchoredPos, size);
        var img = go.AddComponent<Image>();
        img.sprite = SpriteFactory.RoundedSlice(Mathf.Max(1, Mathf.RoundToInt(radius)),
            fill, stroke, strokeW);
        img.type = Image.Type.Sliced;
        return img;
    }

    /// <summary>圆形图片：fill 半透明时用作遮罩，或给镜框画一圈描边。</summary>
    public static Image EllipseImage(Transform parent, string name, float diameter, Color fill,
        Color? stroke = null, float strokeW = 0f)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        SetRect(rt, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(diameter, diameter));
        var img = go.AddComponent<Image>();
        img.sprite = SpriteFactory.Ellipse(Mathf.Max(8, Mathf.RoundToInt(diameter)),
            Mathf.Max(8, Mathf.RoundToInt(diameter)), fill, stroke, strokeW);
        return img;
    }

    public static Text Label(Transform parent, string content, Vector2 anchor,
        Vector2 anchoredPos, Vector2 size, int fontSize, Color color, TextAnchor align,
        FontStyle style = FontStyle.Normal)
    {
        var go = new GameObject("Text", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        SetRect(rt, anchor, anchoredPos, size);
        var t = go.AddComponent<Text>();
        t.font = UiFont;
        t.fontSize = ClimbPole.UIScale.Text(fontSize);
        t.fontStyle = style;
        t.color = color;
        t.alignment = align;
        t.text = content;
        t.supportRichText = true;
        return t;
    }

    /// <summary>铺满父节点的文本（用于多行输入框）。</summary>
    public static Text StretchedLabel(Transform parent, string content, int fontSize,
        Color color, TextAnchor align)
    {
        var go = new GameObject("Text", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(16f, 10f);
        rt.offsetMax = new Vector2(-16f, -10f);
        var t = go.AddComponent<Text>();
        t.font = UiFont;
        t.fontSize = ClimbPole.UIScale.Text(fontSize);
        t.color = color;
        t.alignment = align;
        t.text = content;
        t.supportRichText = false;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Truncate;
        return t;
    }

    public static Button MakeButton(Transform parent, string label, Vector2 anchor,
        Vector2 anchoredPos, Vector2 size, int fontSize, Color fill,
        Color? stroke = null, float radius = 18f, Color? textColor = null)
    {
        var go = new GameObject("Btn_" + label, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        SetRect(rt, anchor, anchoredPos, size);
        var img = RoundedImage(go.transform, "Bg", new Vector2(0.5f, 0.5f), Vector2.zero, size,
            radius, fill, stroke, 1.5f);
        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        Label(go.transform, label, new Vector2(0.5f, 0.5f), Vector2.zero, size,
            fontSize, textColor ?? Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
        return btn;
    }
}
