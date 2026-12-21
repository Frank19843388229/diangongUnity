using System.Collections.Generic;
using ClimbPole;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 场景重置总管：屏幕右上角一列重置按钮。
/// 每个可交互模块都能单独复位（万用表 / 插孔检查 / 漏电保护测试 / 工具位置 / 视角），
/// 还有一个「全部重置」把它们一次性全部恢复到开场状态。
/// </summary>
[DisallowMultipleComponent]
public class SceneResetHub : MonoBehaviour
{
    [Header("面板外观")]
    [Tooltip("面板 Canvas 层级，需高于提示条(300)、低于模态弹窗")]
    public int canvasSortingOrder = 340;
    [Tooltip("距屏幕右上角的边距")]
    public float margin = 22f;
    public float buttonWidth = 190f;
    public float buttonHeight = 50f;
    public float spacing = 6f;
    public int fontSize = 22;
    [Tooltip("折叠状态下「重置」开关的尺寸（尽量小，不挡画面）")]
    public float toggleWidth = 100f;
    public float toggleHeight = 40f;
    public int toggleFontSize = 20;

    /// <summary>一条重置按钮的定义</summary>
    sealed class Item
    {
        public string label;
        public Color color;
        public System.Action action;

        public Item(string label, Color color, System.Action action)
        {
            this.label = label;
            this.color = color;
            this.action = action;
        }
    }

    static readonly Color BgPrimary = new Color(0.74f, 0.27f, 0.20f, 0.97f);
    static readonly Color BgModule = new Color(0.10f, 0.24f, 0.38f, 0.95f);
    static readonly Color BgSub = new Color(0.09f, 0.19f, 0.29f, 0.95f);
    static readonly Color BgToggleColor = new Color(0.08f, 0.16f, 0.25f, 0.72f);

    readonly List<Item> items = new List<Item>();
    GameObject panelGo;
    RectTransform contentRoot;
    UIButton toggleBtn;
    bool expanded;
    SceneToast toast;

    void Start()
    {
        // 域重载关闭时也补齐指针表机械调零、欧姆调零 / 档位与电压测量组件
        PointerMultimeterZero.Ensure();
        PointerMultimeterVoltage.Ensure();
        // 钳形电流表关卡的第 7 列在场景加载钩子里搭建；域重载关闭时这里再兜底一次
        ClampMeterFlow.EnsureStation();
        BuildItems();
        BuildPanel();
    }

    // ---------------------------------------------------------------- 按钮清单

    void BuildItems()
    {
        items.Clear();
        items.Add(new Item("全部重置", BgPrimary, ResetAll));
        items.Add(new Item("万用表", BgModule, ResetMultimeter));
        items.Add(new Item("兆欧表", BgModule, ResetMegohmmeter));
        items.Add(new Item("接地电阻", BgModule, ResetEarthTester));
        items.Add(new Item("钳形电流表", BgModule, ResetClampMeter));
        items.Add(new Item("插孔检查", BgModule, ResetSockets));
        items.Add(new Item("漏电保护", BgModule, ResetLeakTester));
        items.Add(new Item("工具位置", BgSub, ResetTools));
        items.Add(new Item("视角", BgSub, ResetView));
    }

    void BuildPanel()
    {
        if (panelGo != null) return;

        panelGo = new GameObject("场景重置面板", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = panelGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = canvasSortingOrder;

        var scaler = panelGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = ClimbPole.UIScale.Reference;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        // 折叠开关：平时只有这一个小按钮，不挡画面
        toggleBtn = UIKit.Button(panelGo.transform, "重置", toggleFontSize, BgToggleColor, TogglePanel);
        RectTransform trt = toggleBtn.rect;
        trt.anchorMin = trt.anchorMax = new Vector2(1f, 1f);
        trt.pivot = new Vector2(1f, 1f);
        trt.sizeDelta = new Vector2(toggleWidth, toggleHeight);
        trt.anchoredPosition = new Vector2(-margin, -margin);

        // 展开的按钮列表（默认收起）
        var contentGo = new GameObject("列表", typeof(RectTransform));
        contentGo.transform.SetParent(panelGo.transform, false);
        contentRoot = contentGo.GetComponent<RectTransform>();
        contentRoot.anchorMin = contentRoot.anchorMax = new Vector2(1f, 1f);
        contentRoot.pivot = new Vector2(1f, 1f);
        contentRoot.sizeDelta = new Vector2(buttonWidth, items.Count * (buttonHeight + spacing));
        contentRoot.anchoredPosition = new Vector2(-margin, -(margin + toggleHeight + spacing));

        for (int i = 0; i < items.Count; i++)
        {
            Item captured = items[i];
            // 点完任意一项就自动收起，把画面让出来
            var btn = UIKit.Button(contentRoot, captured.label, fontSize, captured.color, () =>
            {
                SetExpanded(false);
                captured.action();
            });

            RectTransform rt = btn.rect;
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.sizeDelta = new Vector2(buttonWidth, buttonHeight);
            rt.anchoredPosition = new Vector2(0f, -i * (buttonHeight + spacing));
        }

        SetExpanded(false);
    }

    /// <summary>展开 / 收起重置列表</summary>
    public void TogglePanel()
    {
        SetExpanded(!expanded);
    }

    void SetExpanded(bool on)
    {
        expanded = on;
        if (contentRoot != null) contentRoot.gameObject.SetActive(on);
        if (toggleBtn.label != null) toggleBtn.label.text = on ? "重置 ✕" : "重置";
    }

    // ---------------------------------------------------------------- 各模块重置

    /// <summary>全部重置：所有模块 + 工具 + 视角</summary>
    public void ResetAll()
    {
        var meter = FindAny<MultimeterContinuityTest>();
        if (meter != null) meter.ResetTest();
        var dial = FindAny<MultimeterDial>();
        if (dial != null) dial.ResetDial();

        var pointer = FindAny<PointerMultimeterVoltage>();
        if (pointer != null) pointer.ResetMeasurement();

        var sockets = FindAny<SocketHoleCheckManager>();
        if (sockets != null) sockets.ResetChecks();

        var megger = FindAny<MegohmmeterFlow>();
        if (megger != null) megger.ResetFlow();

        var earth = FindAny<EarthTesterSimulator>();
        if (earth != null) earth.ResetFlow();

        var clamp = FindAny<ClampMeterFlow>();
        if (clamp != null) clamp.ResetFlow(false);

        var leak = FindAny<LeakTesterSetupFlow>();
        if (leak != null) leak.ResetFlow();

        ResetToolTransforms();
        ResetCamera();

        Show("已全部重置", "所有模块、工具位置与视角都回到开场状态", UITheme.AccentLight);
    }

    /// <summary>万用表：通断/电压测试清空 + 旋钮回起始档 + 表笔归位</summary>
    public void ResetMultimeter()
    {
        var test = FindAny<MultimeterContinuityTest>();
        if (test != null) test.ResetTest();

        var dial = FindAny<MultimeterDial>();
        if (dial != null) dial.ResetDial();

        // 指针表：读数与欧姆调零流程复位（机械调零状态保留），专用旋钮回 OFF
        var pointer = FindAny<PointerMultimeterVoltage>();
        if (pointer != null) pointer.ResetMeasurement();

        // 表笔归位（漏保测试线夹不在这里动，交给漏电保护重置）
        foreach (var probe in FindAll<ProbeDrag2D>())
        {
            if (probe == null) continue;
            if (probe.name.Contains("接线夹") || probe.name.Contains("接地电阻")) continue;
            probe.ResetToHome();
        }

        Show("万用表已重置", "旋钮回到起始档，通断与电压测量重新开始", UITheme.AccentLight);
    }

    /// <summary>兆欧表：接线、开路/短路试验、指针与读数全部复位</summary>
    public void ResetMegohmmeter()
    {
        var megger = FindAny<MegohmmeterFlow>();
        if (megger != null)
        {
            megger.ResetFlow();   // 内部会弹自己的提示
        }
        else
        {
            Show("没有找到兆欧表", "场景里缺少 MegohmmeterFlow", UITheme.Warn);
        }
    }

    /// <summary>接地电阻测试仪：指针、刻度盘、倍率、接线与读数全部复位</summary>
    public void ResetEarthTester()
    {
        var earth = FindAny<EarthTesterSimulator>();
        if (earth != null)
        {
            earth.ResetFlow();   // 内部会弹自己的提示
        }
        else
        {
            Show("没有找到接地电阻测试仪", "场景里缺少 EarthTesterSimulator", UITheme.Warn);
        }
    }

    /// <summary>钳形电流表：档位、钳口、表身位置与读数全部复位</summary>
    public void ResetClampMeter()
    {
        var clamp = FindAny<ClampMeterFlow>();
        if (clamp != null)
        {
            clamp.ResetFlow();   // 内部会弹自己的提示
        }
        else
        {
            Show("没有找到钳形电流表", "钳形电流表关卡仅在「高压电工作业」类别下开放", UITheme.Warn);
        }
    }

    /// <summary>插孔检查：5 个插孔的碰撞箱全部恢复</summary>
    public void ResetSockets()
    {
        var sockets = FindAny<SocketHoleCheckManager>();
        if (sockets != null)
        {
            sockets.ResetChecks();
            Show("插孔检查已重置", "所有插孔重新可以验电检查", UITheme.AccentLight);
        }
        else
        {
            Show("没有找到插孔检查", "场景里缺少 SocketHoleCheckManager", UITheme.Warn);
        }
    }

    /// <summary>漏电保护测试：档位、合闸、复位按钮、接线、读数全部复位</summary>
    public void ResetLeakTester()
    {
        var leak = FindAny<LeakTesterSetupFlow>();
        if (leak != null)
        {
            leak.ResetFlow();   // 内部会弹自己的提示
        }
        else
        {
            Show("没有找到漏电保护测试", "场景里缺少 LeakTesterSetupFlow", UITheme.Warn);
        }
    }

    /// <summary>工具位置：验电笔、测试仪、表笔、测试线夹全部回到开场位置</summary>
    public void ResetTools()
    {
        ResetToolTransforms();
        Show("工具已归位", "验电笔、测试仪、表笔与测试线夹回到开场位置", UITheme.AccentLight);
    }

    /// <summary>视角：缩放回 100%，相机回到画面中心</summary>
    public void ResetView()
    {
        ResetCamera();
        Show("视角已复位", "缩放 100%，画面回到中心", UITheme.AccentLight);
    }

    // ---------------------------------------------------------------- 内部实现

    void ResetToolTransforms()
    {
        foreach (var probe in FindAll<ProbeDrag2D>())
            if (probe != null) probe.ResetToHome();

        foreach (var inspect in FindAll<TapInspectDrag>())
            if (inspect != null) inspect.ResetToHome();
    }

    void ResetCamera()
    {
        var zoom = FindAny<ScreenZoomSlider>();
        if (zoom != null) zoom.ResetZoom();

        var pan = FindAny<CameraDragPan>();
        if (pan != null) pan.ResetView();
    }

    static T FindAny<T>() where T : Object
    {
        return Object.FindAnyObjectByType<T>();
    }

    static T[] FindAll<T>() where T : Object
    {
        return Object.FindObjectsByType<T>(FindObjectsSortMode.None);
    }

    void Show(string title, string text, Color color)
    {
        if (toast == null) toast = FindAny<SceneToast>();
        if (toast != null) toast.Show(title, text, color, 3.2f);
    }
}
