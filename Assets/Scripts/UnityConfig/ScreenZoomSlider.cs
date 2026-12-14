using UnityEngine;
using UnityEngine.UI;
using TMPro;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// 屏幕缩放滑块：100% = 场景原始视野，300% = 放大 3 倍（正交尺寸除以倍率）。
/// 滑块整数值 10~30 对应 100%~300%，步长 10%。
/// 支持拖动把手、点击轨道跳值（Slider 默认行为），以及双指捏合缩放（与滑块联动）。
/// </summary>
public class ScreenZoomSlider : MonoBehaviour
{
    public Slider slider;
    public TextMeshProUGUI label;
    public Camera targetCamera;

    private float baseOrthoSize;
    private bool pinching;
    private float pinchStartDist;
    private float pinchStartValue;

    private void Awake()
    {
        if (targetCamera == null) targetCamera = Camera.main;
        if (slider == null) slider = GetComponentInChildren<Slider>();
        baseOrthoSize = targetCamera.orthographicSize;
        slider.onValueChanged.AddListener(Apply);
        Apply(slider.value);
    }

    private void Update()
    {
        if (TryGetTwoTouches(out Vector2 t0, out Vector2 t1))
        {
            float dist = Vector2.Distance(t0, t1);
            if (!pinching)
            {
                pinching = true;
                pinchStartDist = Mathf.Max(1f, dist);
                pinchStartValue = slider.value;
                return;
            }

            float percent = pinchStartValue * 10f * (dist / pinchStartDist);
            percent = Mathf.Clamp(percent, slider.minValue * 10f, slider.maxValue * 10f);
            slider.value = Mathf.Round(percent / 10f);
        }
        else
        {
            pinching = false;
        }
    }

    private void Apply(float value)
    {
        int percent = Mathf.RoundToInt(value) * 10;
        targetCamera.orthographicSize = baseOrthoSize * 100f / percent;
        if (label != null) label.text = percent + "%";
    }

    /// <summary>视角复位：缩放回到滑块最小值（100%）</summary>
    public void ResetZoom()
    {
        pinching = false;
        if (slider != null) slider.SetValueWithoutNotify(slider.minValue);
        Apply(slider != null ? slider.minValue : 10f);
    }

    private static bool TryGetTwoTouches(out Vector2 a, out Vector2 b)
    {
        a = b = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
        if (Touchscreen.current == null) return false;
        int found = 0;
        foreach (var touch in Touchscreen.current.touches)
        {
            if (!touch.press.isPressed) continue;
            if (found == 0) a = touch.position.ReadValue();
            else if (found == 1) b = touch.position.ReadValue();
            found++;
            if (found >= 2) return true;
        }
#else
        if (Input.touchCount < 2) return false;
        a = Input.GetTouch(0).position;
        b = Input.GetTouch(1).position;
        return true;
#endif
        return false;
    }
}