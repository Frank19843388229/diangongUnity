using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 全屏放大缩小控制条：拖动滑块或点 + / −，整屏画面在 100%~400% 之间缩放。
/// 与 CameraDragPan 的滚轮 / 双指捏合缩放联动，滑块和百分比会实时跟随相机。
/// </summary>
public class ScreenZoomControl : MonoBehaviour
{
    [Header("缩放范围")]
    [SerializeField] private float minPercent = 100f;
    [SerializeField] private float maxPercent = 400f;
    [SerializeField] private float step = 20f;

    [Header("位置")]
    [Tooltip("控制条相对屏幕底部中央的位置（参考分辨率 1920×1080）")]
    [SerializeField] private Vector2 bottomOffset = new Vector2(0f, 64f);
    [SerializeField] private float trackWidth = 460f;

    /// <summary>正在拖动滑块；CameraDragPan 据此暂停画面平移。</summary>
    public static bool AnyDragging { get; private set; }

    static ScreenZoomControl current;

    Camera cam;
    float baseOrtho;
    Canvas canvas;
    RectTransform rootRt;
    RectTransform fillRt;
    RectTransform handleRt;
    RectTransform minusRt;
    RectTransform plusRt;
    Text percentLabel;
    bool dragging;

    void Awake()
    {
        current = this;
        HazardUI.EnsureEventSystem();
        cam = Camera.main;
        if (cam != null) baseOrtho = cam.orthographicSize;
        BuildUI();
        SyncFromCamera();
    }

    void OnDestroy()
    {
        if (current == this) current = null;
    }

    void Update()
    {
        if (cam == null) cam = Camera.main;
        HandlePointer();
        if (!dragging) SyncFromCamera();
        AnyDragging = dragging;
    }

    // ------------------------------------------------------------ UI
    void BuildUI()
    {
        canvas = HazardUI.CreateCanvas("ScreenZoomCanvas", transform, 26);

        var root = new GameObject("ScreenZoomBar", typeof(RectTransform));
        root.transform.SetParent(canvas.transform, false);
        rootRt = (RectTransform)root.transform;
        HazardUI.SetRect(rootRt, new Vector2(0.5f, 0f), bottomOffset,
            new Vector2(trackWidth + 168f, 100f));

        // 轨道
        HazardUI.RoundedImage(rootRt, "Track", new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(trackWidth, 16f), 8f,
            new Color(0.10f, 0.16f, 0.26f, 0.95f),
            new Color(0.34f, 0.46f, 0.60f, 0.85f), 1.5f);

        // 已放大比例填充
        fillRt = HazardUI.RoundedImage(rootRt, "Fill", new Vector2(0.5f, 0.5f),
            new Vector2(-trackWidth * 0.5f, 0f), new Vector2(1f, 16f), 8f,
            new Color(0.96f, 0.64f, 0.18f, 0.75f)).rectTransform;

        // 滑块
        var handle = HazardUI.EllipseImage(rootRt, "Handle", 52f, HazardUI.Accent,
            new Color(1f, 1f, 1f, 0.92f), 3f);
        handleRt = handle.rectTransform;
        var dot = HazardUI.EllipseImage(handleRt, "Dot", 16f, new Color(0.10f, 0.08f, 0.04f, 0.85f));
        dot.raycastTarget = false;

        // 百分比
        percentLabel = HazardUI.Label(rootRt, "100%", new Vector2(0.5f, 0.5f),
            new Vector2(0f, 42f), new Vector2(160f, 28f), 22, Color.white,
            TextAnchor.MiddleCenter, FontStyle.Bold);
        percentLabel.raycastTarget = false; // 点文字不跳倍率，只有轨道和滑块响应

        // 缩小 / 放大
        float bx = trackWidth * 0.5f + 50f;
        var minus = HazardUI.MakeButton(rootRt, "−", new Vector2(0.5f, 0.5f),
            new Vector2(-bx, 0f), new Vector2(56f, 56f), 32,
            HazardUI.DarkBtn, HazardUI.PanelStroke * 0.5f, 28f, HazardUI.Accent);
        minusRt = (RectTransform)minus.transform;
        minus.onClick.AddListener(() => StepZoom(-1f));

        var plus = HazardUI.MakeButton(rootRt, "＋", new Vector2(0.5f, 0.5f),
            new Vector2(bx, 0f), new Vector2(56f, 56f), 28,
            HazardUI.DarkBtn, HazardUI.PanelStroke * 0.5f, 28f, HazardUI.Accent);
        plusRt = (RectTransform)plus.transform;
        plus.onClick.AddListener(() => StepZoom(1f));
    }

    // ------------------------------------------------------------ 交互
    void HandlePointer()
    {
        Vector2 p = PointerCompat.Screen;

        if (PointerCompat.PressedThisFrame && PressedOnBar(p) &&
            !OverButton(minusRt, p) && !OverButton(plusRt, p))
        {
            dragging = true;
            SetFromPointer(p);
        }

        if (!PointerCompat.Held) dragging = false;

        if (dragging && PointerCompat.Held)
            SetFromPointer(p);
    }

    void SetFromPointer(Vector2 screenPos)
    {
        if (rootRt == null) return;
        Vector2 local;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rootRt, screenPos, null, out local))
            return;
        float half = trackWidth * 0.5f;
        float t = Mathf.InverseLerp(-half, half, Mathf.Clamp(local.x, -half, half));
        SetPercent(Mathf.Lerp(minPercent, maxPercent, t));
    }

    void StepZoom(float direction)
    {
        float percent = CurrentPercent();
        SetPercent(Mathf.Round((percent + direction * step) / step) * step);
    }

    bool PressedOnBar(Vector2 screenPos)
    {
        if (rootRt == null) return false;
        if (EventSystem.current == null)
            return RectTransformUtility.RectangleContainsScreenPoint(rootRt, screenPos, null);

        // 判分面板等更高层 UI 盖住时，这次按下归面板
        var data = new PointerEventData(EventSystem.current) { position = screenPos };
        var results = new List<RaycastResult>();
        EventSystem.current.RaycastAll(data, results);
        if (results.Count == 0) return false;
        return results[0].gameObject.transform.IsChildOf(rootRt);
    }

    static bool OverButton(RectTransform rt, Vector2 screenPos)
    {
        return rt != null && RectTransformUtility.RectangleContainsScreenPoint(rt, screenPos, null);
    }

    // ------------------------------------------------------------ 缩放
    public void SetPercent(float percent)
    {
        percent = Mathf.Clamp(percent, minPercent, maxPercent);
        if (cam != null && baseOrtho > 0f)
            cam.orthographicSize = baseOrtho * 100f / percent;
        UpdateVisual(percent);
    }

    float CurrentPercent()
    {
        if (cam == null || baseOrtho <= 0f) return minPercent;
        return baseOrtho / Mathf.Max(0.001f, cam.orthographicSize) * 100f;
    }

    /// <summary>从相机回读倍率：滚轮、双指捏合缩放后滑块也能跟着走。</summary>
    void SyncFromCamera()
    {
        UpdateVisual(Mathf.Clamp(CurrentPercent(), minPercent, maxPercent));
    }

    void UpdateVisual(float percent)
    {
        float t = Mathf.InverseLerp(minPercent, maxPercent, percent);
        float x = Mathf.Lerp(-trackWidth * 0.5f, trackWidth * 0.5f, t);
        if (handleRt != null) handleRt.anchoredPosition = new Vector2(x, 0f);

        if (fillRt != null)
        {
            float w = Mathf.Max(12f, x + trackWidth * 0.5f);
            fillRt.sizeDelta = new Vector2(w, fillRt.sizeDelta.y);
            fillRt.anchoredPosition = new Vector2(-trackWidth * 0.5f + w * 0.5f, 0f);
        }

        if (percentLabel != null) percentLabel.text = Mathf.RoundToInt(percent) + "%";
    }

    /// <summary>指针是否落在缩放条上（CameraDragPan 用来让路）。</summary>
    public static bool IsPointerOverControl(Vector2 screenPos)
    {
        return current != null && current.rootRt != null &&
               RectTransformUtility.RectangleContainsScreenPoint(current.rootRt, screenPos, null);
    }
}
