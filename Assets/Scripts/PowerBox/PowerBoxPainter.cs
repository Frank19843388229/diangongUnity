using UnityEngine;

namespace PowerBox
{
    /// <summary>
    /// SDF 程序化绘图器（抗锯齿，y 轴向上）：圆角矩形 / 描边 / 内阴影 / 胶囊画到像素缓冲，
    /// 由 PowerBoxLevel 的 Build*Sprite 方法生成箱体、端子、托盘、UI 卡片等贴图。
    /// </summary>
    internal sealed class PowerBoxPainter
    {
        public readonly int W, H;
        readonly Color32[] px;

        public PowerBoxPainter(int w, int h)
        {
            W = w;
            H = h;
            px = new Color32[w * h];
        }

        public Texture2D ToTexture()
        {
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        public void Blend(int i, float r, float g, float b, float a)
        {
            if (a <= 0.0005f) return;
            Color32 d = px[i];
            float da = d.a * (1f / 255f);
            float oa = a + da * (1f - a);
            if (oa <= 0.0001f) return;
            float kb = da * (1f - a);
            float nr = (r * a + (d.r / 255f) * kb) / oa;
            float ng = (g * a + (d.g / 255f) * kb) / oa;
            float nb = (b * a + (d.b / 255f) * kb) / oa;
            px[i] = new Color32(
                (byte)(Mathf.Clamp01(nr) * 255f + 0.5f),
                (byte)(Mathf.Clamp01(ng) * 255f + 0.5f),
                (byte)(Mathf.Clamp01(nb) * 255f + 0.5f),
                (byte)(Mathf.Clamp01(oa) * 255f + 0.5f));
        }

        public static float SdRoundRect(float x, float y, float cx, float cy, float hw, float hh, float r)
        {
            float qx = Mathf.Abs(x - cx) - (hw - r);
            float qy = Mathf.Abs(y - cy) - (hh - r);
            float ax = Mathf.Max(qx, 0f);
            float ay = Mathf.Max(qy, 0f);
            return Mathf.Sqrt(ax * ax + ay * ay) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        /// <summary>圆角矩形填充，可上下渐变。</summary>
        public void RoundRect(float cx, float cy, float hw, float hh, float r, Color top, Color bot)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - hw - 1f));
            int x1 = Mathf.Min(W - 1, Mathf.CeilToInt(cx + hw + 1f));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - hh - 1f));
            int y1 = Mathf.Min(H - 1, Mathf.CeilToInt(cy + hh + 1f));
            float inv = 1f / Mathf.Max(1f, 2f * hh);
            for (int y = y0; y <= y1; y++)
            {
                float py = y + 0.5f;
                float t = Mathf.Clamp01((py - (cy - hh)) * inv);
                float cr = Mathf.Lerp(top.r, bot.r, t);
                float cg = Mathf.Lerp(top.g, bot.g, t);
                float cb = Mathf.Lerp(top.b, bot.b, t);
                float ca = Mathf.Lerp(top.a, bot.a, t);
                for (int x = x0; x <= x1; x++)
                {
                    float d = SdRoundRect(x + 0.5f, py, cx, cy, hw, hh, r);
                    float cov = Mathf.Clamp01(0.5f - d);
                    if (cov <= 0f) continue;
                    Blend(y * W + x, cr, cg, cb, ca * cov);
                }
            }
        }

        /// <summary>圆角矩形内描边（可虚线）。</summary>
        public void RoundRectStroke(float cx, float cy, float hw, float hh, float r, float thick, Color c, bool dashed = false, float dashPeriod = 18f, float dashOn = 10f)
        {
            float half = thick * 0.5f;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - hw - thick - 1f));
            int x1 = Mathf.Min(W - 1, Mathf.CeilToInt(cx + hw + thick + 1f));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - hh - thick - 1f));
            int y1 = Mathf.Min(H - 1, Mathf.CeilToInt(cy + hh + thick + 1f));
            for (int y = y0; y <= y1; y++)
            {
                float py = y + 0.5f;
                for (int x = x0; x <= x1; x++)
                {
                    float px2 = x + 0.5f;
                    float d = SdRoundRect(px2, py, cx, cy, hw, hh, r) + half;
                    float cov = Mathf.Clamp01(0.5f + half - Mathf.Abs(d));
                    if (cov <= 0f) continue;
                    if (dashed)
                    {
                        float ph = Mathf.Repeat(px2 + py, dashPeriod);
                        if (ph > dashOn) continue;
                    }
                    Blend(y * W + x, c.r, c.g, c.b, c.a * cov);
                }
            }
        }

        /// <summary>形状内部靠上边缘的柔和内阴影。</summary>
        public void InnerShadowTop(float cx, float cy, float hw, float hh, float r, float depth, float strength)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - hw - 1f));
            int x1 = Mathf.Min(W - 1, Mathf.CeilToInt(cx + hw + 1f));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - hh - 1f));
            int y1 = Mathf.Min(H - 1, Mathf.CeilToInt(cy + hh + 1f));
            float topEdge = cy + hh;
            for (int y = y0; y <= y1; y++)
            {
                float py = y + 0.5f;
                float fromTop = topEdge - py;
                if (fromTop > depth * 5f) continue;
                float fall = Mathf.Exp(-Mathf.Max(0f, fromTop) / depth);
                for (int x = x0; x <= x1; x++)
                {
                    float d = SdRoundRect(x + 0.5f, py, cx, cy, hw, hh, r);
                    if (d > 0.5f) continue;
                    float cov = Mathf.Clamp01(0.5f - d);
                    Blend(y * W + x, 0f, 0f, 0f, strength * fall * cov);
                }
            }
        }

        /// <summary>胶囊（圆头线段）。</summary>
        public void Capsule(float ax, float ay, float bx, float by, float radius, Color c)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(ax, bx) - radius - 1f));
            int x1 = Mathf.Min(W - 1, Mathf.CeilToInt(Mathf.Max(ax, bx) + radius + 1f));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(ay, by) - radius - 1f));
            int y1 = Mathf.Min(H - 1, Mathf.CeilToInt(Mathf.Max(ay, by) + radius + 1f));
            float bax = bx - ax, bay = by - ay;
            float denom = bax * bax + bay * bay;
            for (int y = y0; y <= y1; y++)
            {
                float py = y + 0.5f;
                for (int x = x0; x <= x1; x++)
                {
                    float px2 = x + 0.5f;
                    float t = denom > 1e-6f ? Mathf.Clamp01(((px2 - ax) * bax + (py - ay) * bay) / denom) : 0f;
                    float dx = px2 - (ax + bax * t);
                    float dy = py - (ay + bay * t);
                    float d = Mathf.Sqrt(dx * dx + dy * dy) - radius;
                    float cov = Mathf.Clamp01(0.5f - d);
                    if (cov <= 0f) continue;
                    Blend(y * W + x, c.r, c.g, c.b, c.a * cov);
                }
            }
        }
    }
}
