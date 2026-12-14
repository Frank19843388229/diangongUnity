using UnityEngine;
using UnityEngine.UI;

namespace ClimbPole
{
    /// <summary>Small screen-space label that tracks a world position (shelf items, anchors, signs).</summary>
    public class WorldLabel : MonoBehaviour
    {
        public Vector3 worldPos;
        public Vector3 offset;
        public Camera cam;
        RectTransform rt;
        CanvasGroup group;
        bool pillStyle;

        public static WorldLabel Create(Transform canvasRoot, string text, Vector3 world, Color color,
            int size = 20, Vector3? offset = null, bool pill = false)
        {
            var node = UIKit.Node(canvasRoot, "WorldLabel");
            var img = node.gameObject.AddComponent<Image>();
            img.sprite = SpriteFactory.RoundedSlice(10, new Color(0.03f, 0.07f, 0.11f, 0.55f));
            img.type = Image.Type.Sliced;
            img.raycastTarget = false;
            img.enabled = pill;

            var label = UIKit.Label(node, text, size, color, TextAnchor.MiddleCenter, true);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            if (pill)
            {
                label.rectTransform.offsetMin = new Vector2(10, 4);
                label.rectTransform.offsetMax = new Vector2(-10, -4);
            }
            else
            {
                label.rectTransform.offsetMin = Vector2.zero;
                label.rectTransform.offsetMax = Vector2.zero;
            }

            var rt = node;
            string[] lines = (text ?? "").Split('\n');
            int widest = 1;
            for (int i = 0; i < lines.Length; i++)
                widest = Mathf.Max(widest, lines[i].Length);
            float lineH = size * 1.25f;
            float w = pill ? Mathf.Max(90, widest * size + 30) : widest * size + 10;
            float h = pill ? lines.Length * lineH + 12 : lines.Length * lineH + 6;
            rt.sizeDelta = new Vector2(w, h);

            var wl = node.gameObject.AddComponent<WorldLabel>();
            wl.rt = rt;
            wl.worldPos = world;
            wl.offset = offset ?? Vector3.zero;
            wl.pillStyle = pill;
            wl.group = node.gameObject.AddComponent<CanvasGroup>();
            wl.group.blocksRaycasts = false;
            wl.group.interactable = false;
            return wl;
        }

        public void SetPosition(Vector3 world)
        {
            worldPos = world;
        }

        public void SetVisible(bool visible)
        {
            if (group != null) group.alpha = visible ? 1f : 0f;
        }

        public void SetText(string text)
        {
            var label = GetComponentInChildren<Text>();
            if (label != null) label.text = text;
            if (rt == null) return;

            string[] lines = (text ?? "").Split('\n');
            int widest = 1;
            for (int i = 0; i < lines.Length; i++)
                widest = Mathf.Max(widest, lines[i].Length);
            float size = label != null ? label.fontSize : 20f;
            float lineH = size * 1.25f;
            float w = pillStyle ? Mathf.Max(90, widest * size + 30) : widest * size + 10;
            float h = pillStyle ? lines.Length * lineH + 12 : lines.Length * lineH + 6;
            rt.sizeDelta = new Vector2(w, h);
        }

        void LateUpdate()
        {
            if (cam == null) cam = Camera.main;
            if (cam == null) return;
            Vector3 sp = cam.WorldToScreenPoint(worldPos + offset);
            if (sp.z < 0f) { if (group != null) group.alpha = 0f; return; }
            if (group != null && group.alpha <= 0.001f) return;
            rt.position = sp;
        }

        public void Destroy()
        {
            if (this != null) Destroy(gameObject);
        }
    }
}
