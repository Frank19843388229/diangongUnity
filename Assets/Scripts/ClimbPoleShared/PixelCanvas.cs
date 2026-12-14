using UnityEngine;

namespace ClimbPole
{
    /// <summary>Very small software raster helper used to generate placeholder art at runtime.</summary>
    public class PixelCanvas
    {
        public readonly int W;
        public readonly int H;
        readonly Color[] px;

        public PixelCanvas(int w, int h, Color background)
        {
            W = w; H = h;
            px = new Color[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = background;
        }

        public void Blend(int x, int y, Color c)
        {
            if (x < 0 || y < 0 || x >= W || y >= H) return;
            if (c.a <= 0f) return;
            int i = y * W + x;
            Color d = px[i];
            float a = c.a + d.a * (1f - c.a);
            if (a <= 0.0001f) { px[i] = Color.clear; return; }
            Color o = new Color(
                (c.r * c.a + d.r * d.a * (1f - c.a)) / a,
                (c.g * c.a + d.g * d.a * (1f - c.a)) / a,
                (c.b * c.a + d.b * d.a * (1f - c.a)) / a, a);
            px[i] = o;
        }

        static float RoundBox(float x, float y, float halfW, float halfH, float r)
        {
            r = Mathf.Min(r, Mathf.Min(halfW, halfH));
            float qx = Mathf.Abs(x) - (halfW - r);
            float qy = Mathf.Abs(y) - (halfH - r);
            float ox = Mathf.Max(qx, 0f);
            float oy = Mathf.Max(qy, 0f);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        /// <summary>Rounded rectangle; x/y are the bottom-left corner in pixels.</summary>
        public void RoundRect(float x, float y, float w, float h, float radius, Color color)
        {
            int x0 = Mathf.FloorToInt(x - 1), x1 = Mathf.CeilToInt(x + w + 1);
            int y0 = Mathf.FloorToInt(y - 1), y1 = Mathf.CeilToInt(y + h + 1);
            float cx = x + w * 0.5f, cy = y + h * 0.5f;
            float hw = w * 0.5f, hh = h * 0.5f;
            for (int py = y0; py < y1; py++)
            for (int pxi = x0; pxi < x1; pxi++)
            {
                float dx = pxi + 0.5f - cx;
                float dy = py + 0.5f - cy;
                float d = RoundBox(dx, dy, hw, hh, radius);
                float a = Mathf.Clamp01(0.5f - d);
                if (a <= 0f) continue;
                Color c = color; c.a *= a;
                Blend(pxi, py, c);
            }
        }

        public void Rect(float x, float y, float w, float h, Color c) { RoundRect(x, y, w, h, 0f, c); }

        public void Ellipse(float cx, float cy, float rx, float ry, Color color)
        {
            int x0 = Mathf.FloorToInt(cx - rx - 1), x1 = Mathf.CeilToInt(cx + rx + 1);
            int y0 = Mathf.FloorToInt(cy - ry - 1), y1 = Mathf.CeilToInt(cy + ry + 1);
            float minR = Mathf.Min(rx, ry);
            for (int py = y0; py < y1; py++)
            for (int pxi = x0; pxi < x1; pxi++)
            {
                float nx = (pxi + 0.5f - cx) / rx;
                float ny = (py + 0.5f - cy) / ry;
                float d = (Mathf.Sqrt(nx * nx + ny * ny) - 1f) * minR;
                float a = Mathf.Clamp01(0.5f - d);
                if (a <= 0f) continue;
                Color c = color; c.a *= a;
                Blend(pxi, py, c);
            }
        }

        public void Ring(float cx, float cy, float radius, float thickness, Color color)
        {
            int x0 = Mathf.FloorToInt(cx - radius - thickness - 1);
            int x1 = Mathf.CeilToInt(cx + radius + thickness + 1);
            int y0 = Mathf.FloorToInt(cy - radius - thickness - 1);
            int y1 = Mathf.CeilToInt(cy + radius + thickness + 1);
            for (int py = y0; py < y1; py++)
            for (int pxi = x0; pxi < x1; pxi++)
            {
                float dx = pxi + 0.5f - cx, dy = py + 0.5f - cy;
                float d = Mathf.Abs(Mathf.Sqrt(dx * dx + dy * dy) - radius) - thickness * 0.5f;
                float a = Mathf.Clamp01(0.5f - d);
                if (a <= 0f) continue;
                Color c = color; c.a *= a;
                Blend(pxi, py, c);
            }
        }

        public void Arc(float cx, float cy, float radius, float thickness, float fromDeg, float toDeg, Color color)
        {
            int x0 = Mathf.FloorToInt(cx - radius - thickness - 1);
            int x1 = Mathf.CeilToInt(cx + radius + thickness + 1);
            int y0 = Mathf.FloorToInt(cy - radius - thickness - 1);
            int y1 = Mathf.CeilToInt(cy + radius + thickness + 1);
            for (int py = y0; py < y1; py++)
            for (int pxi = x0; pxi < x1; pxi++)
            {
                float dx = pxi + 0.5f - cx, dy = py + 0.5f - cy;
                float ang = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                if (ang < 0f) ang += 360f;
                float f = fromDeg, t = toDeg;
                bool inside = fromDeg <= toDeg ? (ang >= f && ang <= t) : (ang >= f || ang <= t);
                if (!inside) continue;
                float d = Mathf.Abs(Mathf.Sqrt(dx * dx + dy * dy) - radius) - thickness * 0.5f;
                float a = Mathf.Clamp01(0.5f - d);
                if (a <= 0f) continue;
                Color c = color; c.a *= a;
                Blend(pxi, py, c);
            }
        }

        public void Line(Vector2 a, Vector2 b, float width, Color color)
        {
            float minX = Mathf.Min(a.x, b.x) - width - 1, maxX = Mathf.Max(a.x, b.x) + width + 1;
            float minY = Mathf.Min(a.y, b.y) - width - 1, maxY = Mathf.Max(a.y, b.y) + width + 1;
            Vector2 ab = b - a;
            float lenSq = Mathf.Max(0.0001f, ab.sqrMagnitude);
            for (int y = Mathf.FloorToInt(minY); y < Mathf.CeilToInt(maxY); y++)
            for (int x = Mathf.FloorToInt(minX); x < Mathf.CeilToInt(maxX); x++)
            {
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
                Vector2 closest = a + ab * t;
                float d = Vector2.Distance(p, closest) - width * 0.5f;
                float al = Mathf.Clamp01(0.5f - d);
                if (al <= 0f) continue;
                Color c = color; c.a *= al;
                Blend(x, y, c);
            }
        }

        public Texture2D ToTexture()
        {
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        public Sprite ToSprite(float ppu = 100f)
        {
            var tex = ToTexture();
            return Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), ppu,
                0, SpriteMeshType.FullRect);
        }

        public Sprite ToSprite(float ppu, Vector2 pivot)
        {
            var tex = ToTexture();
            return Sprite.Create(tex, new Rect(0, 0, W, H), pivot, ppu, 0, SpriteMeshType.FullRect);
        }
    }
}
