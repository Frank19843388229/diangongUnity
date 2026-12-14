using ClimbPole;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// sence6 里的「低压 / 高压」两套演练切换器。
/// 两套内容共用同一个场景、同一台正交相机，只切换背景图与内容根节点：
/// 低压 = bg_0 + LowVoltageShockRescue，高压 = bg_0 (1) + HighVoltageShockRescue。
/// 顶部中间只放两个小页签，其余不添加任何装饰。
/// </summary>
[DisallowMultipleComponent]
public class ShockDrillSwitcher : MonoBehaviour
{
    static readonly string TargetScene = "sence6";
    // 低压关在场景根上直接创建的世界对象（不挂在它的 Canvas 下），切到高压时必须一并隐藏：
    // 工人 / 漏电保护器 / 木棒 / 漏电电缆（含裸露线芯）/ 安全区 / 复苏手势
    static readonly string[] LowProps =
    {
        "卡通工人侧面_0", "漏电保护器_AI正面_透明_0", "木棒_0", "漏电电缆"
    };

    // 低压关自己按阶段开关的对象：切进高压时隐藏，切回时交给低压关爱怎么开就怎么开
    static readonly string[] LowDynamicProps = { "安全区", "心肺复苏手势" };

    HighVoltageShockRescue highVoltage;
    GameObject highRoot;
    LowVoltageShockRescue lowVoltage;
    GameObject lowRoot;

    GameObject bgLow, bgHigh;
    RectTransform tabLow, tabHigh;
    Image tabLowBg, tabHighBg;
    Text tabLowText, tabHighText;

    bool highMode;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoInstall()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Install();
    }

    /// <summary>场景切换（关卡选择器跳转等）后同样要补装，否则只有播放起始场景才有页签</summary>
    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) { Install(); }

    static void Install()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene == null || !scene.name.ToLowerInvariant().Contains(TargetScene)) return;
        if (Object.FindAnyObjectByType<ShockDrillSwitcher>() != null) return;
        var go = new GameObject("触电演练切换");
        go.AddComponent<ShockDrillSwitcher>();
    }

    void Start()
    {
        BuildTabs();
        RefreshTabs();
    }

    // ------------------------------------------------------------------ 页签
    void BuildTabs()
    {
        var canvasGo = new GameObject("低压高压切换", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 70; // 低于两套演练的弹窗层，弹窗打开时页签会被遮住

        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = ClimbPole.UIScale.Reference;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        var row = UIKit.Node(canvasGo.transform, "页签");
        row.anchorMin = row.anchorMax = new Vector2(0.5f, 1f);
        row.pivot = new Vector2(0.5f, 1f);
        row.anchoredPosition = new Vector2(0f, -22f);
        row.sizeDelta = new Vector2(248f, 44f);

        var rowBg = row.gameObject.AddComponent<Image>();
        rowBg.sprite = SpriteFactory.RoundedSlice(22, Color.white);
        rowBg.type = Image.Type.Sliced;
        rowBg.color = new Color(0.055f, 0.11f, 0.17f, 0.86f);
        rowBg.raycastTarget = false;

        tabLowBg = MakeTab(row, "低压", new Vector2(-62f, 0f), out tabLowText, out tabLow);
        tabHighBg = MakeTab(row, "高压", new Vector2(62f, 0f), out tabHighText, out tabHigh);

        tabLow.GetComponent<Button>().onClick.AddListener(() => Switch(false));
        tabHigh.GetComponent<Button>().onClick.AddListener(() => Switch(true));
    }

    Image MakeTab(RectTransform parent, string label, Vector2 pos, out Text text, out RectTransform rect)
    {
        rect = UIKit.Node(parent, label + "页签");
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = pos;
        rect.sizeDelta = new Vector2(112f, 36f);

        var bg = rect.gameObject.AddComponent<Image>();
        bg.sprite = SpriteFactory.RoundedSlice(18, Color.white);
        bg.type = Image.Type.Sliced;
        bg.color = Color.clear;
        bg.raycastTarget = true;

        var btn = rect.gameObject.AddComponent<Button>();
        btn.targetGraphic = bg;
        btn.transition = Selectable.Transition.None;

        text = UIKit.Label(rect, label, 17, UITheme.Muted, TextAnchor.MiddleCenter, true);
        UIKit.Stretch(text.rectTransform, 4, 2, 4, 2);
        return bg;
    }

    void RefreshTabs()
    {
        if (tabLowBg != null) tabLowBg.color = highMode ? Color.clear : new Color(0.18f, 0.50f, 0.93f, 0.95f);
        if (tabHighBg != null) tabHighBg.color = highMode ? new Color(0.18f, 0.50f, 0.93f, 0.95f) : Color.clear;
        if (tabLowText != null) tabLowText.color = highMode ? UITheme.Muted : Color.white;
        if (tabHighText != null) tabHighText.color = highMode ? Color.white : UITheme.Muted;
    }

    // ------------------------------------------------------------------ 切换
    void Switch(bool toHigh)
    {
        if (highMode == toHigh) return;
        highMode = toHigh;
        RefreshTabs();
        if (toHigh) EnterHigh(); else EnterLow();
    }

    void EnsureRefs()
    {
        if (lowVoltage == null) lowVoltage = Object.FindAnyObjectByType<LowVoltageShockRescue>();
        if (lowRoot == null && lowVoltage != null) lowRoot = lowVoltage.gameObject;

        if (bgLow == null) bgLow = FindSceneObject("bg_0");
        if (bgHigh == null) bgHigh = FindSceneObject("bg_0 (1)");
    }

    /// <summary>对象可能已被 SetActive(false)，GameObject.Find 找不到，必须走全量检索。</summary>
    static GameObject FindSceneObject(string name)
    {
        var all = Resources.FindObjectsOfTypeAll<Transform>();
        for (int i = 0; i < all.Length; i++)
        {
            var t = all[i];
            if (t == null || t.name != name) continue;
            if (!t.gameObject.scene.IsValid()) continue;
            return t.gameObject;
        }
        return null;
    }

    void EnterHigh()
    {
        EnsureRefs();

        if (lowRoot != null) lowRoot.SetActive(false);
        HideLowProps(false);

        if (bgLow != null) bgLow.SetActive(false);
        if (bgHigh != null) bgHigh.SetActive(true);

        if (highRoot == null)
        {
            highRoot = new GameObject("高压触电应急处理");
            highVoltage = highRoot.AddComponent<HighVoltageShockRescue>();
        }
        else
        {
            highRoot.SetActive(true);
        }
        if (highVoltage != null) highVoltage.ResetAll(true);
    }

    void EnterLow()
    {
        EnsureRefs();

        if (highRoot != null) highRoot.SetActive(false);

        if (bgHigh != null) bgHigh.SetActive(false);
        if (bgLow != null) bgLow.SetActive(true);

        HideLowProps(true);
        if (lowRoot != null)
        {
            lowRoot.SetActive(true);
            if (lowVoltage != null) CallRefreshAll(lowVoltage);
        }
    }

    static void CallRefreshAll(object target)
    {
        var mi = target.GetType().GetMethod("RefreshAll",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        if (mi != null) mi.Invoke(target, null);
    }

    void HideLowProps(bool show)
    {
        for (int i = 0; i < LowProps.Length; i++)
        {
            var go = FindSceneObject(LowProps[i]);
            if (go != null && go.activeSelf != show) go.SetActive(show);
        }
        if (!show)
        {
            for (int i = 0; i < LowDynamicProps.Length; i++)
            {
                var go = FindSceneObject(LowDynamicProps[i]);
                if (go != null && go.activeSelf) go.SetActive(false);
            }
        }
    }
}
