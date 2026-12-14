using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ClimbPole
{
    /// <summary>
    /// 按住不放时重复触发（手机拨号的「删除」键用）。
    /// 按下立刻触发一次，继续按住则按 startDelay 后每隔 interval 触发一次。
    /// </summary>
    public class HoldRepeat : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public System.Action onRepeat;
        public float startDelay = 0.42f;
        public float interval = 0.09f;

        bool holding;
        float timer;
        float next;

        public void OnPointerDown(PointerEventData eventData)
        {
            holding = true;
            if (onRepeat != null) onRepeat();
            timer = 0f;
            next = startDelay;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            holding = false;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            holding = false;
        }

        void Update()
        {
            if (!holding || onRepeat == null) return;
            timer += Time.unscaledDeltaTime;
            while (timer >= next)
            {
                onRepeat();
                next += interval;
            }
        }

        void OnDisable()
        {
            holding = false;
        }
    }

    /// <summary>
    /// 按住 / 松手的原始事件（人工呼吸的「按住吹气」用）。
    /// 与 Button.onClick 可以共存：按下立刻回调 onDown，抬起（或移出）回调 onUp，
    /// 事件顺序上 onUp 早于 Button 的 onClick，所以关卡可以在这里先把状态锁住。
    /// </summary>
    public class PressHold : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public System.Action onDown;
        public System.Action onUp;

        bool down;

        public void OnPointerDown(PointerEventData eventData)
        {
            down = true;
            if (onDown != null) onDown();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!down) return;
            down = false;
            if (onUp != null) onUp();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (!down) return;
            down = false;
            if (onUp != null) onUp();
        }

        void OnDisable()
        {
            if (!down) return;
            down = false;
            if (onUp != null) onUp();
        }
    }

    public static class UITheme
    {
        public static Color Hex(string hex)
        {
            Color c;
            ColorUtility.TryParseHtmlString(hex, out c);
            return c;
        }

        public static readonly Color Panel = Hex("#0E1B2AEE");
        public static readonly Color PanelSoft = Hex("#152941EE");
        public static readonly Color Row = Hex("#16283D");
        public static readonly Color RowActive = Hex("#1F3E60");
        public static readonly Color Accent = Hex("#2F80ED");
        public static readonly Color AccentLight = Hex("#6FB1FF");
        public static readonly Color Good = Hex("#2FBF71");
        public static readonly Color Warn = Hex("#F2C94C");
        public static readonly Color Bad = Hex("#E2574C");
        public static readonly Color Text = Hex("#EAF2FA");
        public static readonly Color Muted = Hex("#8FA6BD");
        public static readonly Color Dim = Hex("#5C7188");
        public static readonly Color TopBar = Hex("#0A1726F2");

        static Font font;

        public static Font Font
        {
            get
            {
                if (font != null) return font;
                font = Resources.Load<Font>("ClimbPoleFont");
                if (font == null) font = Resources.Load<Font>("ClimbPole/Font");
                if (font == null)
                {
                    string[] names =
                    {
                        "Microsoft YaHei UI", "Microsoft YaHei", "PingFang SC",
                        "Noto Sans CJK SC", "Source Han Sans SC", "Arial Unicode MS", "Arial"
                    };
                    font = Font.CreateDynamicFontFromOSFont(names, 40);
                }
                if (font == null)
                    font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return font;
            }
        }
    }

    public struct UIButton
    {
        public RectTransform rect;
        public Button button;
        public Image bg;
        public Text label;
        public CanvasGroup group;
        public LongPressButton longPress;

        public void SetInteractable(bool on)
        {
            if (button != null) button.interactable = on;
            if (group != null) group.alpha = on ? 1f : 0.45f;
            if (longPress != null) longPress.enabled = on;
        }
    }

    /// <summary>
    /// 全局界面缩放。两个旋钮：
    /// <see cref="Factor"/> 整体等比放大（版面 + 字号一起），<see cref="TextFactor"/> 只放大字号。
    /// 原理：设计稿按 1920×1080 排版，把画布参考分辨率除以系数即可整体等比放大，布局比例不变。
    /// </summary>
    public static class UIScale
    {
        public const float Factor = 1.25f;

        /// <summary>
        /// 字号放大系数：只放大文字、不动版面（卡片/按钮尺寸不变）。
        /// 与 <see cref="Factor"/> 叠加生效，例如 1.25 × 1.15 ≈ 1.44 倍。
        /// </summary>
        public const float TextFactor = 1.2f;

        /// <summary>把设计稿字号换算成实际字号。</summary>
        public static int Text(int size)
        {
            return Mathf.Max(1, Mathf.RoundToInt(size * TextFactor));
        }

        /// <summary>画布参考分辨率 = 设计稿 1920×1080 ÷ 缩放系数。</summary>
        public static readonly Vector2 Reference = new Vector2(1920f / Factor, 1080f / Factor);

        /// <summary>按全局系数设置画布参考分辨率（适配模式保持调用方原有设置）。</summary>
        public static void Apply(CanvasScaler scaler)
        {
            if (scaler == null) return;
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = Reference;
        }
    }

    public static class UIKit
    {
        public static RectTransform Node(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        /// <summary>Stretch with pixel offsets relative to the anchor rect.</summary>
        public static RectTransform Stretch(RectTransform rt, float left, float bottom, float right, float top)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        public static RectTransform Anchor(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 offsetMin, Vector2 offsetMax)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            return rt;
        }

        public static Image Panel(Transform parent, string name, Color color, int radius = 18)
        {
            var rt = Node(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = SpriteFactory.RoundedSlice(radius, color);
            img.type = Image.Type.Sliced;
            img.color = Color.white;
            img.raycastTarget = false;
            return img;
        }

        public static Image PanelStroked(Transform parent, string name, Color fill, Color stroke,
            int radius = 18, float width = 2f)
        {
            var rt = Node(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = SpriteFactory.RoundedSlice(radius, fill, stroke, width);
            img.type = Image.Type.Sliced;
            img.raycastTarget = false;
            return img;
        }

        public static Image Img(Transform parent, string name, Sprite sprite)
        {
            var rt = Node(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        public static Text Label(Transform parent, string text, int size, Color color,
            TextAnchor anchor = TextAnchor.MiddleLeft, bool bold = false)
        {
            var rt = Node(parent, "Label");
            var t = rt.gameObject.AddComponent<Text>();
            t.font = UITheme.Font;
            t.text = text;
            t.fontSize = UIScale.Text(size);
            t.color = color;
            t.alignment = anchor;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.raycastTarget = false;
            t.supportRichText = true;
            if (bold) t.fontStyle = FontStyle.Bold;
            return t;
        }

        public static UIButton Button(Transform parent, string label, int fontSize, Color bg,
            System.Action onClick, ButtonStyle style = ButtonStyle.Primary, int radius = 20)
        {
            Color fill = bg;
            Color stroke = Color.clear;
            Color textColor = Color.white;
            switch (style)
            {
                case ButtonStyle.Primary: fill = bg; break;
                case ButtonStyle.Success: fill = bg; break;
                case ButtonStyle.Danger: fill = bg; break;
                case ButtonStyle.Ghost:
                    fill = new Color(0.05f, 0.11f, 0.17f, 0.85f);
                    stroke = new Color(0.45f, 0.6f, 0.75f, 0.5f);
                    textColor = UITheme.Text;
                    break;
            }

            var panel = PanelStroked(parent, "Button", fill, stroke, radius, 2f);
            panel.raycastTarget = true;
            var btn = panel.gameObject.AddComponent<Button>();
            btn.targetGraphic = panel;
            var cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
            cb.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f);
            cb.selectedColor = Color.white;
            cb.disabledColor = new Color(0.7f, 0.7f, 0.7f, 1f);
            cb.fadeDuration = 0.08f;
            btn.colors = cb;
            if (onClick != null) btn.onClick.AddListener(() => onClick());

            var text = Label(panel.transform, label, fontSize, textColor, TextAnchor.MiddleCenter, true);
            Stretch(text.rectTransform, 14, 6, 14, 6);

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

        public static void SetSize(RectTransform rt, float w, float h)
        {
            rt.sizeDelta = new Vector2(w, h);
        }

        public static LayoutElement Layout(Component c, float prefW, float prefH)
        {
            var le = c.gameObject.GetComponent<LayoutElement>();
            if (le == null) le = c.gameObject.AddComponent<LayoutElement>();
            if (prefW >= 0f) le.preferredWidth = prefW;
            if (prefH >= 0f) le.preferredHeight = prefH;
            return le;
        }

        public static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
            {
                var child = t.GetChild(i).gameObject;
                if (Application.isPlaying) Object.Destroy(child);
                else Object.DestroyImmediate(child);
            }
        }
    }
}
