using System.Collections.Generic;
using ClimbPole;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class SceneStepCard : MonoBehaviour
{
    RectTransform root, modalRoot;
    Transform dotRoot;
    CanvasGroup group;
    Image chip;
    Text stepLabel, titleLabel, bodyLabel;
    readonly List<Image> dots = new List<Image>();
    Sprite dotSprite;
    string shownKey;
    int levelIndex = -1;
    LevelModeController levelMode;
    bool modal, dismissed, wasVisible;
    RectTransform reopenRoot;
    UIButton reopenButton;
    static readonly Color CardFill = UITheme.Hex("#17242E");
    static readonly Color CardLine = UITheme.Hex("#40515D");

    /// <summary>
    /// 绑定的关卡号：只有 LevelModeController 停在这一关时才显示。
    /// 指针万用表拆成「交流 / 直流」两关后共用一个组件，进关时要能把同一张步骤卡换绑到另一关。
    /// </summary>
    public int LevelIndex
    {
        get { return levelIndex; }
        set
        {
            if (levelIndex == value) return;
            levelIndex = value;
            shownKey = null;   // 换了关卡，步骤文案要允许重新写一遍
        }
    }

    public static SceneStepCard Create(Transform parent, int sortingOrder, int targetLevel, bool modal = true)
    {
        var go = new GameObject(modal ? "步骤提示弹窗" : "常驻步骤提示", typeof(RectTransform));
        go.transform.SetParent(parent, false);

        var canvas = go.AddComponent<Canvas>();
        go.AddComponent<GraphicRaycaster>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;

        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = ClimbPole.UIScale.Reference;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        var card = go.AddComponent<SceneStepCard>();
        card.levelIndex = targetLevel;
        card.modal = modal;
        card.Build(canvas.transform);
        return card;
    }

    void Build(Transform canvas)
    {
        if (modal)
        {
            BuildModal(canvas);
            return;
        }

        root = UIKit.Node(canvas, "提示卡");
        UIKit.Anchor(root, Vector2.zero, Vector2.zero,
            new Vector2(28f, 116f), new Vector2(500f, 274f));

        var cardBg = UIKit.PanelStroked(root, "提示面板", CardFill, CardLine, 4, 2f);
        UIKit.Stretch(cardBg.rectTransform, 0f, 0f, 0f, 0f);

        chip = UIKit.Panel(root, "步骤底", UITheme.Accent, 2);
        UIKit.Anchor(chip.rectTransform, Vector2.zero, Vector2.zero,
            new Vector2(20f, -60f), new Vector2(124f, -20f));

        stepLabel = UIKit.Label(chip.transform, "", 22, Color.white,
            TextAnchor.MiddleCenter, true);
        UIKit.Stretch(stepLabel.rectTransform, 4f, 2f, 4f, 2f);

        titleLabel = UIKit.Label(root, "", 30, UITheme.Text,
            TextAnchor.MiddleLeft, true);
        UIKit.Anchor(titleLabel.rectTransform, Vector2.zero, Vector2.one,
            new Vector2(146f, -60f), new Vector2(-22f, -18f));

        bodyLabel = UIKit.Label(root, "", 24, UITheme.Muted, TextAnchor.MiddleLeft);
        UIKit.Anchor(bodyLabel.rectTransform, Vector2.zero, Vector2.one,
            new Vector2(22f, -114f), new Vector2(-22f, -70f));

        dotRoot = UIKit.Node(root, "进度").transform;
        dotSprite = SpriteFactory.Rect(16, 16, Color.white);

        group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;
    }

    void BuildModal(Transform canvas)
    {
        modalRoot = UIKit.Node(canvas, "弹窗层");
        UIKit.Stretch(modalRoot, 0f, 0f, 0f, 0f);

        var dim = UIKit.Panel(modalRoot, "遮罩", new Color(0.02f, 0.05f, 0.08f, 0.56f), 0);
        UIKit.Stretch(dim.rectTransform, 0f, 0f, 0f, 0f);
        dim.raycastTarget = false;

        root = UIKit.Node(modalRoot, "提示卡");
        UIKit.Anchor(root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(-440f, -150f), new Vector2(440f, 150f));

        var cardBg = UIKit.PanelStroked(root, "提示面板", CardFill, CardLine, 4, 2f);
        UIKit.Stretch(cardBg.rectTransform, 0f, 0f, 0f, 0f);

        var divider = UIKit.Panel(root, "分栏", CardLine, 0);
        UIKit.Anchor(divider.rectTransform, Vector2.zero, Vector2.zero,
            new Vector2(220f, 28f), new Vector2(222f, 272f));

        var heading = UIKit.Label(root, "操作提示", 20, UITheme.AccentLight,
            TextAnchor.MiddleCenter, true);
        UIKit.Anchor(heading.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(28f, -58f), new Vector2(192f, -26f));

        var close = UIKit.Button(root, "关闭", 22, UITheme.Accent, () => dismissed = true,
            ButtonStyle.Ghost, 4);
        UIKit.Anchor(close.rect, new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-150f, -72f), new Vector2(-28f, -22f));

        chip = UIKit.Panel(root, "步骤底", UITheme.Accent, 2);
        UIKit.Anchor(chip.rectTransform, Vector2.zero, Vector2.zero,
            new Vector2(55f, 150f), new Vector2(165f, 190f));

        stepLabel = UIKit.Label(chip.transform, "", 22, Color.white,
            TextAnchor.MiddleCenter, true);
        UIKit.Stretch(stepLabel.rectTransform, 4f, 2f, 4f, 2f);

        titleLabel = UIKit.Label(root, "", 32, UITheme.Text,
            TextAnchor.MiddleLeft, true);
        UIKit.Anchor(titleLabel.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(252f, -128f), new Vector2(-30f, -86f));

        bodyLabel = UIKit.Label(root, "", 25, UITheme.Muted, TextAnchor.MiddleLeft);
        UIKit.Anchor(bodyLabel.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(252f, -226f), new Vector2(-30f, -150f));

        var note = UIKit.Label(root, "关闭后可继续操作，点左下角重新查看", 17, UITheme.Dim,
            TextAnchor.MiddleRight);
        UIKit.Anchor(note.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f),
            new Vector2(252f, 24f), new Vector2(-30f, 52f));

        dotRoot = UIKit.Node(root, "进度").transform;
        dotSprite = SpriteFactory.Rect(16, 16, Color.white);

        group = modalRoot.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        reopenRoot = UIKit.Node(canvas, "提示入口");
        UIKit.Anchor(reopenRoot, new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(28f, 28f), new Vector2(196f, 88f));
        reopenButton = UIKit.Button(reopenRoot, "操作提示", 24, UITheme.Accent,
            () => dismissed = false, ButtonStyle.Ghost, 4);
        UIKit.Stretch(reopenButton.rect, 0f, 0f, 0f, 0f);
        reopenButton.group.alpha = 0f;
        reopenButton.group.interactable = false;
        reopenRoot.gameObject.SetActive(false);
    }

    public void Reopen()
    {
        if (!modal) return;
        dismissed = false;
        if (modalRoot != null) modalRoot.gameObject.SetActive(true);
    }

    /// <summary>收起提示（流程状态不动），用于把视野让给结算卡等其它弹窗</summary>
    public void Dismiss()
    {
        if (!modal) return;
        dismissed = true;
    }

    public void Show(int activeStep, string step, string title, string body, Color color, int stepCount)
    {
        if (root == null) return;

        string key = activeStep + "|" + step + "|" + title + "|" + body + "|" + stepCount;
        if (key == shownKey) return;
        shownKey = key;

        stepLabel.text = step;
        titleLabel.text = title;
        bodyLabel.text = body;
        chip.color = color;
        EnsureDots(Mathf.Max(1, stepCount));

        for (int i = 0; i < dots.Count; i++)
        {
            dots[i].color = i < activeStep
                ? UITheme.Good
                : (i == activeStep ? color : UITheme.Dim);
            dots[i].transform.localScale = Vector3.one * (i == activeStep ? 1.25f : 1f);
        }
    }

    void EnsureDots(int count)
    {
        if (dots.Count == count) return;
        UIKit.Clear(dotRoot);
        dots.Clear();
        for (int i = 0; i < count; i++)
        {
            var dot = UIKit.Img(dotRoot, "进度" + (i + 1), dotSprite);
            if (modal)
            {
                UIKit.Anchor(dot.rectTransform, Vector2.zero, Vector2.zero,
                    new Vector2(38f + i * 30f, 110f),
                    new Vector2(58f + i * 30f, 116f));
            }
            else
            {
                UIKit.Anchor(dot.rectTransform, Vector2.zero, Vector2.zero,
                    new Vector2(24f + i * 30f, 16f),
                    new Vector2(44f + i * 30f, 22f));
            }
            dot.color = UITheme.Dim;
            dots.Add(dot);
        }
    }

    void Update()
    {
        if (root == null || group == null || levelIndex < 0) return;
        if (levelMode == null) levelMode = Object.FindAnyObjectByType<LevelModeController>();
        bool visible = levelMode == null || levelMode.CurrentLevel == levelIndex;
        if (modal && visible && !wasVisible) dismissed = false;
        wasVisible = visible;

        if (modal) UpdateModal(visible);
        else
        {
            if (visible) root.gameObject.SetActive(true);
            group.alpha = Mathf.MoveTowards(group.alpha, visible ? 1f : 0f,
                Time.unscaledDeltaTime * 7f);
            if (!visible && group.alpha <= 0.001f) root.gameObject.SetActive(false);
        }
    }

    void UpdateModal(bool levelVisible)
    {
        bool open = levelVisible && !dismissed;
        if (open) modalRoot.gameObject.SetActive(true);
        group.alpha = Mathf.MoveTowards(group.alpha, open ? 1f : 0f,
            Time.unscaledDeltaTime * 8f);
        group.interactable = open && group.alpha > 0.01f;
        group.blocksRaycasts = open;
        if (!open && group.alpha <= 0.001f) modalRoot.gameObject.SetActive(false);

        bool showReopen = levelVisible && dismissed;
        if (reopenRoot != null && reopenButton.rect != null)
        {
            if (showReopen) reopenRoot.gameObject.SetActive(true);
            reopenButton.group.alpha = Mathf.MoveTowards(reopenButton.group.alpha,
                showReopen ? 1f : 0f, Time.unscaledDeltaTime * 8f);
            reopenButton.group.interactable = showReopen && reopenButton.group.alpha > 0.01f;
            if (!showReopen && reopenButton.group.alpha <= 0.001f)
                reopenRoot.gameObject.SetActive(false);
        }
    }
}
