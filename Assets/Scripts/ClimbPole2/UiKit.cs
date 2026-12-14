using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ClimbPole2
{
    public static class UiKit
    {
        static Font font;

        public static Font Font
        {
            get
            {
                if (font != null) return font;
                font = Resources.Load<Font>("Scene4ChineseFont");
                if (font == null) font = Resources.Load<Font>("ClimbPole2/Font");
                if (font == null)
                {
                    font = Font.CreateDynamicFontFromOSFont(new[]
                    {
                        "Microsoft YaHei UI", "Microsoft YaHei", "PingFang SC",
                        "Noto Sans CJK SC", "Source Han Sans SC", "Arial Unicode MS", "Arial"
                    }, 42);
                }
                if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return font;
            }
        }

        public static Canvas CreateCanvas(string name, int order)
        {
            var go = new GameObject(name);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        public static RectTransform RT(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(100, 100);
            return rt;
        }

        public static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static Sprite RoundedSlice(int radius, Color fill, Color stroke, float strokeWidth = 0f)
        {
            int size = Mathf.Max(radius * 2 + 8, 32);
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var px = new Color32[size * size];
            float r = radius;
            float hw = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px0 = x + 0.5f, py0 = y + 0.5f;
                    float dx = Mathf.Abs(px0 - hw) - (hw - r);
                    float dy = Mathf.Abs(py0 - hw) - (hw - r);
                    float d = Mathf.Min(Mathf.Max(dx, dy), 0f) + Mathf.Sqrt(Mathf.Max(dx, 0) * Mathf.Max(dx, 0) + Mathf.Max(dy, 0) * Mathf.Max(dy, 0)) - r;
                    float a = Mathf.Clamp01(0.5f - d);
                    Color c = fill;
                    if (strokeWidth > 0f && d > -strokeWidth) c = stroke;
                    c.a *= a;
                    px[y * size + x] = c;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            var border = new Vector4(radius + 1, radius + 1, radius + 1, radius + 1);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, border);
        }

        public static Sprite Circle(int size, Color inner, Color outer)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var px = new Color32[size * size];
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                    float t = Mathf.Clamp01(d);
                    Color col = Color.Lerp(inner, outer, t);
                    col.a *= Mathf.Clamp01(1f - Mathf.Pow(t, 8f));
                    px[y * size + x] = col;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        public static Image Panel(Transform parent, string name, Color fill, int radius = 18, Color? stroke = null, float sw = 0f)
        {
            var rt = RT(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = RoundedSlice(radius, fill, stroke ?? Color.clear, sw);
            img.type = Image.Type.Sliced;
            img.color = Color.white;
            img.raycastTarget = false;
            return img;
        }

        public static Image Img(Transform parent, string name, Sprite sprite, bool preserve = true)
        {
            var rt = RT(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = preserve;
            img.raycastTarget = false;
            return img;
        }

        public static Text Label(Transform parent, string text, int size, Color color,
            TextAnchor anchor = TextAnchor.MiddleLeft, bool bold = false)
        {
            var rt = RT(parent, "Label");
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.supportRichText = true;
            if (bold) t.fontStyle = FontStyle.Bold;
            return t;
        }

        public static Button Button(Transform parent, string label, int fontSize, Color fill,
            Action onClick, bool ghost = false, int radius = 20)
        {
            Color stroke = ghost ? new Color(0.7f, 0.85f, 0.9f, 0.45f) : new Color(0f, 0f, 0f, 0f);
            var bg = Panel(parent, "Button", fill, radius, stroke, ghost ? 2f : 0f);
            bg.raycastTarget = true;
            var btn = bg.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            var cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.06f, 1.06f, 1.06f, 1f);
            cb.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            cb.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.5f);
            cb.fadeDuration = 0.06f;
            btn.colors = cb;
            if (onClick != null) btn.onClick.AddListener(() => onClick());

            var t = Label(bg.transform, label, fontSize, Color.white, TextAnchor.MiddleCenter, true);
            Place(t.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0, 0));
            var trt = t.rectTransform;
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(10, 4); trt.offsetMax = new Vector2(-10, -4);
            return btn;
        }

        public static IEnumerator Fade(CanvasGroup g, float from, float to, float dur)
        {
            float t = 0f;
            g.alpha = from;
            while (t < dur && g != null)
            {
                t += Time.deltaTime;
                g.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(t / dur));
                yield return null;
            }
            if (g != null) g.alpha = to;
        }

        public static void EnsureEventSystem()
        {
            if (UnityEngine.Object.FindAnyObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
            var module = go.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            module.AssignDefaultActions();
#else
            go.AddComponent<StandaloneInputModule>();
#endif
        }
    }

    /// <summary>UI long-press with a progress bar. Calls onDone when held for the required time.</summary>
    public class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public float required = 2f;
        public Action onDone;
        public Action onEarly;
        public Action<float> onProgress;
        public bool armed = true;

        bool down;
        float held;

        public float Held { get { return held; } }

        public void OnPointerDown(PointerEventData e)
        {
            if (!armed) return;
            down = true; held = 0f;
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (!down) return;
            down = false;
            if (held >= required)
            {
                armed = false;
                if (onDone != null) onDone();
            }
            else
            {
                if (onEarly != null) onEarly();
            }
            held = 0f;
            if (onProgress != null) onProgress(0f);
        }

        public void OnPointerExit(PointerEventData e)
        {
            OnPointerUp(e);
        }

        void Update()
        {
            if (!down) return;
            held += Time.deltaTime;
            if (onProgress != null) onProgress(Mathf.Clamp01(held / required));
            if (held >= required)
            {
                down = false;
                armed = false;
                if (onDone != null) onDone();
                if (onProgress != null) onProgress(1f);
            }
        }
    }

    public class Pulse : MonoBehaviour
    {
        public float speed = 3f;
        public float amount = 0.06f;
        Vector3 baseScale;
        void Awake() { baseScale = transform.localScale; }
        void Update()
        {
            float k = 1f + Mathf.Sin(Time.time * speed) * amount;
            transform.localScale = baseScale * k;
        }
    }
}
