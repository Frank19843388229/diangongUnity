using System;
using System.Collections.Generic;
using UnityEngine;

namespace ClimbPole2
{
    public static class Art2
    {
        static readonly Dictionary<string, Texture2D> texCache = new Dictionary<string, Texture2D>();
        static readonly Dictionary<string, Sprite> sprCache = new Dictionary<string, Sprite>();

        public static Texture2D Tex(string name)
        {
            Texture2D t;
            if (texCache.TryGetValue(name, out t) && t != null) return t;
            t = Resources.Load<Texture2D>("ClimbPole2/" + name);
            if (t == null) t = Resources.Load<Texture2D>("ClimbPole/" + name);
            if (t != null) texCache[name] = t;
            return t;
        }

        public static Sprite Spr(string name, Vector2 pivot, float ppu = 100f)
        {
            string key = name + "#" + pivot.x + "," + pivot.y;
            Sprite s;
            if (sprCache.TryGetValue(key, out s) && s != null) return s;
            var t = Tex(name);
            if (t == null) return null;
            s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), pivot, ppu, 0, SpriteMeshType.FullRect);
            sprCache[key] = s;
            return s;
        }

        public static SpriteRenderer WorldSprite(string name, string texName, Vector3 pos, Vector2 size,
            int order, Vector2? pivot = null)
        {
            var go = new GameObject(name);
            var sr = go.AddComponent<SpriteRenderer>();
            var p = pivot ?? new Vector2(0.5f, 0.5f);
            sr.sprite = Spr("ClimbPole2/" + texName, p);
            if (sr.sprite == null)
            {
                var t = Tex(texName);
                if (t != null) sr.sprite = Sprite.Create(t, new Rect(0, 0, t.width, t.height), p, 100f, 0, SpriteMeshType.FullRect);
            }
            sr.material = new Material(Shader.Find("Sprites/Default"));
            sr.sortingOrder = order;
            go.transform.position = pos;
            if (sr.sprite != null)
            {
                float w = sr.sprite.rect.width / sr.sprite.pixelsPerUnit;
                float h = sr.sprite.rect.height / sr.sprite.pixelsPerUnit;
                go.transform.localScale = new Vector3(size.x / Mathf.Max(0.001f, w), size.y / Mathf.Max(0.001f, h), 1f);
            }
            return sr;
        }

        public static SpriteRenderer Tiled(string name, string texName, Vector3 pos, Vector2 size, int order)
        {
            var t = Tex(texName);
            if (t == null) return null;
            t.wrapMode = TextureWrapMode.Repeat;
            var go = new GameObject(name);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect);
            sr.material = new Material(Shader.Find("Sprites/Default"));
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.tileMode = SpriteTileMode.Continuous;
            sr.size = size;
            sr.sortingOrder = order;
            go.transform.position = pos;
            return sr;
        }

        public static Sprite Ring(int size, Color color, float thickness = 5f)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Bilinear;
            var px = new Color32[size * size];
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                    float ring = Mathf.Abs(d - (c - thickness * 0.5f));
                    float a = Mathf.Clamp01(1f - (ring - thickness * 0.5f));
                    Color col = color; col.a *= a;
                    px[y * size + x] = col;
                }
            }
            t.SetPixels32(px); t.Apply(false, false);
            return Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        public static Sprite Dot(int size = 64, float soft = 2.2f)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[size * size];
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                float a = Mathf.Pow(Mathf.Clamp01(1f - d), soft);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            t.SetPixels32(px); t.Apply(false, false);
            return Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        public static Sprite Vignette(int size = 256)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color32[size * size];
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x - c) / c, dy = (y - c) / c;
                float d = Mathf.Sqrt(dx * dx + dy * dy) / 1.414f;
                float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((d - 0.42f) / 0.58f)) * 0.62f;
                px[y * size + x] = new Color32(3, 10, 14, (byte)(a * 255));
            }
            t.SetPixels32(px); t.Apply(false, false);
            return Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        public static Sprite Solid(Color c)
        {
            var t = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[16];
            for (int i = 0; i < px.Length; i++) px[i] = c;
            t.SetPixels32(px);
            t.Apply(false, false);
            return Sprite.Create(t, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 100f);
        }

        public static Sprite VerticalGradient(Color top, Color bottom, int h = 64)        {
            var t = new Texture2D(4, h, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[4 * h];
            for (int y = 0; y < h; y++)
            {
                Color c = Color.Lerp(bottom, top, y / (float)(h - 1));
                for (int x = 0; x < 4; x++) px[y * 4 + x] = c;
            }
            t.SetPixels32(px); t.Apply(false, false);
            return Sprite.Create(t, new Rect(0, 0, 4, h), new Vector2(0.5f, 0.5f), 100f);
        }
    }

    public class Hotspot : MonoBehaviour
    {
        public Action onClick;
        public bool armed = true;
        public SpriteRenderer ring;
        public float phase;

        void Start() { phase = UnityEngine.Random.value * 6.28f; }

        void Update()
        {
            if (ring != null)
            {
                float k = 1f + Mathf.Sin(Time.time * 3.4f + phase) * 0.09f;
                ring.transform.localScale = ring.transform.localScale * 0f + ringBase * k;
                var c = ring.color;
                c.a = 0.55f + Mathf.Sin(Time.time * 3.4f + phase) * 0.2f;
                ring.color = c;
            }
        }

        Vector3 ringBase = Vector3.one;
        public void SetBase(Vector3 s) { ringBase = s; }

        public void Click()
        {
            if (!armed) return;
            if (onClick != null) onClick();
        }
    }

    public class RopeLine : MonoBehaviour
    {
        LineRenderer lr;
        Vector3 a, b;
        float sag = 0.22f;
        float stretch = 0f;
        Color color = new Color(0.95f, 0.86f, 0.7f, 0.95f);

        public void Build()
        {
            var go = new GameObject("Rope");
            go.transform.SetParent(transform, false);
            lr = go.AddComponent<LineRenderer>();
            lr.material = new Material(Shader.Find("Sprites/Default"));
            lr.useWorldSpace = true;
            lr.positionCount = 18;
            lr.startWidth = 0.028f;
            lr.endWidth = 0.028f;
            lr.numCapVertices = 4;
            lr.sortingOrder = 12;
            lr.startColor = color; lr.endColor = color;
            lr.enabled = false;
        }

        public void Show(Vector3 from, Vector3 to, float sagAmount = 0.22f)
        {
            a = from; b = to; sag = sagAmount; lr.enabled = true; Redraw();
        }

        public void Hide() { if (lr != null) lr.enabled = false; }

        public void SetStretch(float s) { stretch = s; Redraw(); }

        public void SetColor(Color c) { color = c; if (lr != null) { lr.startColor = c; lr.endColor = c; } }

        public bool Visible { get { return lr != null && lr.enabled; } }

        void Redraw()
        {
            if (lr == null || !lr.enabled) return;
            Vector3 mid = (a + b) * 0.5f;
            float length = Vector3.Distance(a, b);
            mid.y -= sag * length * (1f + stretch);
            mid.x += Mathf.Sin(Time.time * 2f) * 0.01f * stretch;
            for (int i = 0; i < lr.positionCount; i++)
            {
                float t = i / (float)(lr.positionCount - 1);
                Vector3 p = (1 - t) * (1 - t) * a + 2 * (1 - t) * t * mid + t * t * b;
                lr.SetPosition(i, p);
            }
        }

        void Update() { if (lr != null && lr.enabled) Redraw(); }
    }

    public class DustMotes : MonoBehaviour
    {
        readonly List<SpriteRenderer> motes = new List<SpriteRenderer>();
        readonly List<Vector3> vel = new List<Vector3>();
        Bounds area;

        public void Build(Bounds b, int count = 26)
        {
            area = b;
            var dot = Art2.Dot(32, 2.6f);
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("Mote");
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = dot;
                sr.material = new Material(Shader.Find("Sprites/Default"));
                sr.sortingOrder = 60;
                float s = UnityEngine.Random.Range(0.008f, 0.022f);
                go.transform.localScale = new Vector3(s, s, 1f);
                go.transform.position = new Vector3(
                    UnityEngine.Random.Range(b.min.x, b.max.x),
                    UnityEngine.Random.Range(b.min.y, b.max.y), 0f);
                var c = new Color(1f, 0.96f, 0.86f, UnityEngine.Random.Range(0.10f, 0.28f));
                sr.color = c;
                motes.Add(sr);
                vel.Add(new Vector3(UnityEngine.Random.Range(-0.02f, 0.02f), UnityEngine.Random.Range(0.01f, 0.05f), 0));
            }
        }

        void Update()
        {
            for (int i = 0; i < motes.Count; i++)
            {
                var s = motes[i];
                if (s == null) continue;
                var p = s.transform.position + vel[i] * Time.deltaTime;
                if (p.y > area.max.y) { p.y = area.min.y; p.x = UnityEngine.Random.Range(area.min.x, area.max.x); }
                if (p.x < area.min.x) p.x = area.max.x;
                if (p.x > area.max.x) p.x = area.min.x;
                s.transform.position = p;
                var c = s.color;
                c.a = 0.12f + Mathf.Abs(Mathf.Sin(Time.time * 0.6f + i)) * 0.13f;
                s.color = c;
            }
        }
    }

    public class ClickRouter : MonoBehaviour
    {
        public Camera cam;
        readonly Collider2D[] hits = new Collider2D[24];

        void Update()
        {
            if (cam == null) cam = Camera.main;
            if (cam == null) return;
            Vector2 screen;
            int id;
            if (!Pointer.TryPress(out screen, out id)) return;
            if (UnityEngine.EventSystems.EventSystem.current != null &&
                UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject(id)) return;
            Vector3 w = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -cam.transform.position.z));
            int n = Physics2D.OverlapPointNonAlloc(new Vector2(w.x, w.y), hits);
            Hotspot best = null;
            int bestOrder = int.MinValue;
            for (int i = 0; i < n; i++)
            {
                var hs = hits[i] != null ? hits[i].GetComponent<Hotspot>() : null;
                if (hs == null || !hs.armed) continue;
                int order = hs.ring != null ? hs.ring.sortingOrder : 0;
                if (order > bestOrder) { bestOrder = order; best = hs; }
            }
            if (best != null) best.Click();
        }
    }

    public static class Pointer
    {
        public static bool TryPress(out Vector2 pos, out int id)
        {
            pos = Vector2.zero; id = -1;
#if ENABLE_INPUT_SYSTEM
            var ts = UnityEngine.InputSystem.Touchscreen.current;
            if (ts != null)
            {
                var t = ts.primaryTouch;
                if (t.press.wasPressedThisFrame)
                {
                    pos = t.position.ReadValue();
                    id = t.touchId.ReadValue();
                    return true;
                }
            }
            var m = UnityEngine.InputSystem.Mouse.current;
            if (m != null && m.leftButton.wasPressedThisFrame)
            {
                pos = m.position.ReadValue(); id = -1; return true;
            }
#else
            if (Input.touchCount > 0)
            {
                var t = Input.GetTouch(0);
                if (t.phase == TouchPhase.Began) { pos = t.position; id = t.fingerId; return true; }
            }
            if (Input.GetMouseButtonDown(0)) { pos = Input.mousePosition; id = -1; return true; }
#endif
            return false;
        }
    }
}
