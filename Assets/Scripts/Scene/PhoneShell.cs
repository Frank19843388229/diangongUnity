using ClimbPole;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 低压 / 高压两套演练共用的手机外观：机身、白色屏幕、刘海、状态栏、关闭键、Home 条，
/// 以及拨号键 / 删除键的统一做法。
/// 两个关卡的手机弹窗因此是同一尺寸、同一配色、同一套按键，不会各长各样。
/// 各自的内容（拨号盘、通话记录）都挂在 <see cref="Build"/> 返回的屏幕上。
/// </summary>
public static class PhoneShell
{
    public const float Width = 410f;
    public const float Height = 760f;
    public const float ScreenWidth = 382f;
    public const float ScreenHeight = 712f;

    // 机身 / 屏幕
    public static readonly Color ShellFill = UITheme.Hex("#0A1119");
    public static readonly Color ShellStroke = new Color(0.43f, 0.56f, 0.68f, 0.9f);
    public static readonly Color ScreenFill = UITheme.Hex("#F4F7FB");
    public static readonly Color NotchFill = UITheme.Hex("#101820");

    // 屏幕内的文字与分隔线
    public static readonly Color Ink = UITheme.Hex("#1F2D35");
    public static readonly Color Sub = UITheme.Hex("#687781");
    public static readonly Color Line = UITheme.Hex("#D8E2EA");
    public static readonly Color Soft = UITheme.Hex("#E9EFF5");

    // 通话气泡：我方 / 对方
    public static readonly Color BubbleMe = UITheme.Hex("#2F80ED");
    public static readonly Color BubbleOther = UITheme.Hex("#E9EFF5");

    // 彩蛋号码表：只在游戏内手机里接通，不进真实急救流程
    public const string Number911 = "911";
    public const string Egg911Caller = "Unknown Caller";
    public const string Egg911Line = "911? Cute. This isn't Hollywood - dial 120, hero.";

    public sealed class EggEntry
    {
        public readonly string Number;
        public readonly string Caller;
        public readonly string Line;

        public EggEntry(string number, string caller, string line)
        {
            Number = number;
            Caller = caller;
            Line = line;
        }
    }

    static readonly EggEntry[] Eggs =
    {
        new EggEntry(Number911, Egg911Caller, Egg911Line),
        new EggEntry("110", Egg911Caller, "110? Wrong genre. This is a safety drill, not a cop show."),
        new EggEntry("119", Egg911Caller, "119? Nothing is on fire except your sense of procedure."),
        new EggEntry("10086", Egg911Caller, "10086? Even customer service can't patch a live wire.")
    };

    /// <summary>号码命中彩蛋表时返回对应条目；彩蛋只影响手机表现，不推进任何演练流程。</summary>
    public static bool TryGetEgg(string number, out EggEntry egg)
    {
        egg = null;
        if (string.IsNullOrEmpty(number)) return false;
        for (int i = 0; i < Eggs.Length; i++)
        {
            if (string.Equals(number, Eggs[i].Number, System.StringComparison.Ordinal))
            {
                egg = Eggs[i];
                return true;
            }
        }
        return false;
    }

    static void Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    /// <summary>在弹窗根节点下搭出手机外壳，返回屏幕区域（382×712），内容挂在这上面。</summary>
    public static RectTransform Build(Transform modalRoot, System.Action onClose)
    {
        var body = UIKit.PanelStroked(modalRoot, "手机外壳", ShellFill, ShellStroke, 48, 3f);
        body.raycastTarget = true;
        Place(body.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(Width, Height));

        var screen = UIKit.Panel(body.transform, "屏幕", ScreenFill, 38);
        Place(screen.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(ScreenWidth, ScreenHeight));

        var notch = UIKit.Panel(screen.transform, "刘海", NotchFill, 11);
        Place(notch.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -12f), new Vector2(110f, 22f));

        var status = UIKit.Label(screen.transform, "中国移动  5G          09:41", 11, Sub);
        Place(status.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(26f, -40f), new Vector2(330f, 18f));

        var close = Make(body.transform, "×", 18, UITheme.Hex("#1B2733"), Color.clear, 18, onClose, 2f, 2f);
        Place(close.rect, new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-8f, -8f), new Vector2(36f, 36f));

        var bar = UIKit.Panel(screen.transform, "Home条", new Color(0.08f, 0.1f, 0.12f, 0.25f), 3);
        Place(bar.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 16f), new Vector2(120f, 5f));

        return screen.rectTransform;
    }

    /// <summary>白屏上的圆角按钮（拨号键、删除键、拨打/挂断都用它，保证外观一致）。</summary>
    public static UIButton Make(Transform parent, string label, int size, Color fill, Color stroke,
        int radius, System.Action onClick, float padX = 10f, float padY = 4f, Color? textColor = null,
        float strokeWidth = 1.5f)
    {
        var panel = UIKit.PanelStroked(parent, "按钮", fill, stroke, radius, stroke.a > 0f ? strokeWidth : 0f);
        panel.raycastTarget = true;

        var btn = panel.gameObject.AddComponent<Button>();
        btn.targetGraphic = panel;
        var cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(0.94f, 0.97f, 1f, 1f);
        cb.pressedColor = new Color(0.84f, 0.89f, 0.95f, 1f);
        cb.selectedColor = Color.white;
        cb.disabledColor = new Color(0.72f, 0.72f, 0.72f, 1f);
        cb.fadeDuration = 0.07f;
        btn.colors = cb;
        if (onClick != null) btn.onClick.AddListener(() => onClick());

        var text = UIKit.Label(panel.transform, label, size, textColor ?? Ink, TextAnchor.MiddleCenter, true);
        UIKit.Stretch(text.rectTransform, padX, padY, padX, padY);

        var group = panel.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = true;

        return new UIButton
        {
            rect = panel.rectTransform,
            button = btn,
            bg = panel,
            label = text,
            group = group
        };
    }

    /// <summary>拨号盘上的数字键（白底细边框）。</summary>
    public static UIButton Key(Transform parent, string label, System.Action onClick)
    {
        return Make(parent, label, 24, Color.white, Line, 16, onClick, 4f, 4f);
    }

    /// <summary>号码栏右侧的「删除」键：按下删一位，按住连续删。</summary>
    public static UIButton DeleteKey(Transform parent, System.Action onDelete)
    {
        var key = Make(parent, "删除", 16, Soft, Color.clear, 16, null, 10f, 4f);
        key.rect.gameObject.AddComponent<HoldRepeat>().onRepeat = onDelete;
        return key;
    }
}
