using System;
using System.Collections.Generic;
using UnityEngine;

namespace ClimbPole
{
    /// <summary>
    /// Loads real artwork from Resources/ClimbPole when available and otherwise generates
    /// soft placeholder sprites so the module runs with zero art assets.
    /// </summary>
    public static class SpriteFactory
    {
        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();
        static Material spriteMaterial;

        public static Material SpriteMaterial
        {
            get
            {
                if (spriteMaterial != null) return spriteMaterial;
                var sh = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                if (sh == null) sh = Shader.Find("Sprites/Default");
                if (sh == null) sh = Shader.Find("UI/Default");
                spriteMaterial = new Material(sh);
                return spriteMaterial;
            }
        }

        public static Sprite Art(string file)
        {
            if (string.IsNullOrEmpty(file)) return null;
            string key = "art:" + file;
            if (Cache.TryGetValue(key, out var cached) && cached != null) return cached;

            var sp = Resources.Load<Sprite>("ClimbPole/" + file);
            if (sp == null)
            {
                var tex = Resources.Load<Texture2D>("ClimbPole/" + file);
                if (tex != null)
                    sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height),
                        new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            }
            if (sp != null) Cache[key] = sp;
            return sp;
        }

        public static Sprite Art(string file, Sprite fallback)
        {
            var s = Art(file);
            return s != null ? s : fallback;
        }

        /// <summary>Longest side of the sprite in world units, so photos of any
        /// resolution can be scaled into a fixed on-screen box.</summary>
        public static float UnitSize(Sprite sprite)
        {
            if (sprite == null) return 1f;
            return Mathf.Max(sprite.rect.width, sprite.rect.height) /
                   Mathf.Max(0.0001f, sprite.pixelsPerUnit);
        }

        static Sprite Get(string key, Func<Sprite> build)
        {
            if (Cache.TryGetValue(key, out var s) && s != null) return s;
            s = build();
            if (s != null) Cache[key] = s;
            return s;
        }

        static string Key(Color c) { return ColorUtility.ToHtmlStringRGBA(c); }

        static Texture2D NewTex(int w, int h)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.filterMode = FilterMode.Bilinear;
            t.wrapMode = TextureWrapMode.Clamp;
            return t;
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

        // ------------------------------------------------------------------ shapes
        public static Sprite Rounded(int w, int h, float radius, Color fill, Color? stroke = null,
            float strokeW = 0f, Vector2? pivot = null, Vector4 border = default)
        {
            string key = $"round:{w}x{h}:{radius}:{Key(fill)}:{Key(stroke ?? Color.clear)}:{strokeW}:{pivot}:{border}";
            return Get(key, () =>
            {
                var tex = NewTex(w, h);
                var cols = new Color[w * h];
                float hw = w * 0.5f, hh = h * 0.5f;
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float d = RoundBox(x + 0.5f - hw, y + 0.5f - hh, hw, hh, radius);
                    float a = Mathf.Clamp01(0.5f - d);
                    Color c = fill;
                    if (stroke.HasValue && strokeW > 0f && d > -strokeW) c = stroke.Value;
                    c.a *= a;
                    cols[y * w + x] = c;
                }
                tex.SetPixels(cols);
                tex.Apply();
                var rect = new Rect(0, 0, w, h);
                return border.sqrMagnitude > 0f
                    ? Sprite.Create(tex, rect, pivot ?? new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border)
                    : Sprite.Create(tex, rect, pivot ?? new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            });
        }

        public static Sprite RoundedSlice(int radius, Color fill, Color? stroke = null, float strokeW = 0f)
        {
            int size = radius * 2 + 6;
            float b = radius + 1f;
            return Rounded(size, size, radius, fill, stroke, strokeW, new Vector2(0.5f, 0.5f),
                new Vector4(b, b, b, b));
        }

        public static Sprite LiquidGlass(int w, int h, float radius)
        {
            string key = $"liquid-glass:{w}x{h}:{radius}";
            return Get(key, () =>
            {
                var tex = NewTex(w, h);
                var cols = new Color[w * h];
                float hw = w * 0.5f, hh = h * 0.5f;
                var top = new Color(0.19f, 0.34f, 0.49f, 0.62f);
                var bottom = new Color(0.035f, 0.085f, 0.14f, 0.84f);
                var rim = new Color(0.68f, 0.88f, 1f, 0.78f);

                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float d = RoundBox(x + 0.5f - hw, y + 0.5f - hh, hw, hh, radius);
                    float coverage = Mathf.Clamp01(0.5f - d);
                    if (coverage <= 0f) continue;

                    float nx = (x + 0.5f) / w;
                    float ny = (y + 0.5f) / h;
                    float topGloss = Mathf.Pow(ny, 5f);
                    float band = Mathf.Exp(-Mathf.Pow((nx - (0.16f + ny * 0.52f)) / 0.15f, 2f));
                    float innerRim = Mathf.Exp(-Mathf.Abs(d + 1.6f) / 1.5f);
                    float lowerShade = Mathf.Pow(1f - ny, 3f);

                    Color c = Color.Lerp(bottom, top, ny);
                    c.r += topGloss * 0.10f + band * 0.07f;
                    c.g += topGloss * 0.12f + band * 0.09f;
                    c.b += topGloss * 0.14f + band * 0.11f;
                    c.a = Mathf.Clamp01(c.a + topGloss * 0.06f + band * 0.05f - lowerShade * 0.05f);

                    if (d > -2.4f)
                    {
                        float edge = Mathf.Clamp01((d + 2.4f) / 2.4f);
                        c = Color.Lerp(c, rim, edge * 0.85f);
                        c.a = Mathf.Max(c.a, 0.62f * edge + innerRim * 0.10f);
                    }
                    c.a *= coverage;
                    cols[y * w + x] = c;
                }

                tex.SetPixels(cols);
                tex.Apply();
                return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f,
                    0, SpriteMeshType.FullRect);
            });
        }

        public static Sprite Rect(int w, int h, Color c, Vector2? pivot = null)
        {
            return Rounded(w, h, 0f, c, null, 0f, pivot);
        }

        public static Sprite Ellipse(int w, int h, Color c, Color? stroke = null, float strokeW = 0f,
            Vector2? pivot = null)
        {
            string key = $"ell:{w}x{h}:{Key(c)}:{Key(stroke ?? Color.clear)}:{strokeW}:{pivot}";
            return Get(key, () =>
            {
                var tex = NewTex(w, h);
                var cols = new Color[w * h];
                float rx = w * 0.5f, ry = h * 0.5f;
                float minR = Mathf.Min(rx, ry);
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float nx = (x + 0.5f - rx) / rx;
                    float ny = (y + 0.5f - ry) / ry;
                    float d = (Mathf.Sqrt(nx * nx + ny * ny) - 1f) * minR;
                    float a = Mathf.Clamp01(0.5f - d);
                    Color col = c;
                    if (stroke.HasValue && strokeW > 0f && d > -strokeW) col = stroke.Value;
                    col.a *= a;
                    cols[y * w + x] = col;
                }
                tex.SetPixels(cols);
                tex.Apply();
                return Sprite.Create(tex, new Rect(0, 0, w, h), pivot ?? new Vector2(0.5f, 0.5f), 100f,
                    0, SpriteMeshType.FullRect);
            });
        }

        public static Sprite Circle(int d, Color c)
        {
            return Ellipse(d, d, c);
        }

        public static Sprite Ring(int d, int thickness, Color c)
        {
            string key = $"ring:{d}:{thickness}:{Key(c)}";
            return Get(key, () =>
            {
                var canvas = new PixelCanvas(d, d, Color.clear);
                canvas.Ring(d * 0.5f, d * 0.5f, d * 0.5f - thickness, thickness, c);
                return canvas.ToSprite();
            });
        }

        public static Sprite Limb(int w, int h, Color c, float radius = 5f)
        {
            return Rounded(w, h, radius, c, null, 0f, new Vector2(0.5f, 1f));
        }

        public static Sprite Rope(int w, int h, Color c)
        {
            return Rounded(w, h, h * 0.5f, c, null, 0f, new Vector2(0f, 0.5f));
        }

        public static Sprite Check(int size, Color color)
        {
            string key = "check:" + size + Key(color);
            return Get(key, () =>
            {
                var canvas = new PixelCanvas(size, size, Color.clear);
                float s = size;
                canvas.Line(new Vector2(s * 0.20f, s * 0.52f), new Vector2(s * 0.42f, s * 0.30f), s * 0.14f, color);
                canvas.Line(new Vector2(s * 0.42f, s * 0.30f), new Vector2(s * 0.82f, s * 0.70f), s * 0.14f, color);
                return canvas.ToSprite();
            });
        }

        public static Sprite Pole(int w, int h)
        {
            var art = Art("pole_cement");
            if (art != null) return art;
            string key = "pole:" + w + "x" + h;
            return Get(key, () =>
            {
                var tex = NewTex(w, h);
                var cols = new Color[w * h];
                for (int y = 0; y < h; y++)
                {
                    float ny = y / (float)(h - 1);
                    for (int x = 0; x < w; x++)
                    {
                        float nx = x / (float)(w - 1);
                        float shade = 1f - 0.26f * Mathf.Pow(Mathf.Abs(nx * 2f - 1f), 1.7f);
                        float grain = Mathf.PerlinNoise(nx * 7f, ny * 26f) * 0.10f + 0.95f;
                        shade *= grain;
                        shade *= Mathf.Lerp(0.92f, 1f, Mathf.SmoothStep(0f, 0.08f, ny));
                        shade *= Mathf.Lerp(1f, 0.9f, Mathf.SmoothStep(0.92f, 1f, ny));
                        cols[y * w + x] = new Color(0.72f * shade, 0.745f * shade, 0.765f * shade, 1f);
                    }
                }
                // segment joints
                for (int j = 1; j <= 3; j++)
                {
                    int jy = Mathf.RoundToInt(h * (j / 4f));
                    for (int x = 0; x < w; x++)
                    {
                        int idx = jy * w + x;
                        if (idx >= 0 && idx < cols.Length)
                            cols[idx] = Color.Lerp(cols[idx], new Color(0.55f, 0.58f, 0.60f, 1f), 0.55f);
                    }
                }
                tex.SetPixels(cols);
                tex.Apply();
                return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0,
                    SpriteMeshType.FullRect);
            });
        }

        public static Sprite VerticalGradient(int w, int h, Color top, Color bottom)
        {
            string key = "grad:" + w + "x" + h + Key(top) + Key(bottom);
            return Get(key, () =>
            {
                var tex = NewTex(w, h);
                var cols = new Color[w * h];
                for (int y = 0; y < h; y++)
                {
                    Color c = Color.Lerp(bottom, top, y / (float)(h - 1));
                    for (int x = 0; x < w; x++) cols[y * w + x] = c;
                }
                tex.SetPixels(cols);
                tex.Apply();
                return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0,
                    SpriteMeshType.FullRect);
            });
        }

        // ------------------------------------------------------------------ icons
        static readonly Color IconSteel = new Color(0.62f, 0.67f, 0.72f);
        static readonly Color IconYellow = new Color(0.96f, 0.77f, 0.26f);
        static readonly Color IconOrange = new Color(0.92f, 0.42f, 0.17f);
        static readonly Color IconDark = new Color(0.16f, 0.18f, 0.21f);
        static readonly Color IconRed = new Color(0.82f, 0.24f, 0.20f);
        static readonly Color IconWhite = new Color(0.96f, 0.97f, 0.98f);

        public static Sprite IconHelmet()
        {
            return Get("icon:helmet", () =>
            {
                var c = new PixelCanvas(128, 128, Color.clear);
                c.Ellipse(64, 70, 40, 34, IconYellow);
                c.RoundRect(20, 58, 88, 15, 7, IconYellow);
                c.RoundRect(46, 30, 10, 30, 4, new Color(0.75f, 0.58f, 0.16f));
                c.RoundRect(72, 30, 10, 30, 4, new Color(0.75f, 0.58f, 0.16f));
                c.Line(new Vector2(48, 30), new Vector2(64, 18), 7, IconDark);
                c.Line(new Vector2(80, 30), new Vector2(64, 18), 7, IconDark);
                return c.ToSprite(128);
            });
        }

        public static Sprite IconGloves()
        {
            return Get("icon:gloves", () =>
            {
                var c = new PixelCanvas(128, 128, Color.clear);
                c.RoundRect(30, 34, 44, 62, 18, IconOrange);
                c.Ellipse(32, 62, 12, 20, IconOrange);
                c.RoundRect(72, 40, 30, 56, 14, IconOrange);
                c.RoundRect(24, 26, 52, 14, 7, new Color(0.72f, 0.32f, 0.12f));
                c.RoundRect(68, 32, 38, 14, 7, new Color(0.72f, 0.32f, 0.12f));
                return c.ToSprite(128);
            });
        }

        public static Sprite IconShoes()
        {
            return Get("icon:shoes", () =>
            {
                var c = new PixelCanvas(128, 128, Color.clear);
                c.RoundRect(20, 42, 84, 40, 14, IconDark);
                c.Ellipse(34, 60, 20, 16, IconDark);
                c.RoundRect(20, 34, 88, 12, 6, new Color(0.85f, 0.72f, 0.25f));
                c.Line(new Vector2(50, 72), new Vector2(70, 78), 4, new Color(0.9f, 0.9f, 0.92f));
                c.Line(new Vector2(52, 62), new Vector2(72, 68), 4, new Color(0.9f, 0.9f, 0.92f));
                return c.ToSprite(128);
            });
        }

        public static Sprite IconBelt()
        {
            return Get("icon:belt", () =>
            {
                var c = new PixelCanvas(128, 128, Color.clear);
                c.Line(new Vector2(36, 96), new Vector2(64, 58), 13, IconRed);
                c.Line(new Vector2(92, 96), new Vector2(64, 58), 13, IconRed);
                c.RoundRect(20, 40, 88, 16, 7, IconRed);
                c.RoundRect(56, 38, 16, 20, 5, IconSteel);
                c.Ring(84, 50, 10, 5, IconSteel);
                return c.ToSprite(128);
            });
        }

        public static Sprite IconClasp()
        {
            return Get("icon:clasp", () =>
            {
                var c = new PixelCanvas(128, 128, Color.clear);
                c.Arc(64, 68, 34, 13, 30, 330, IconSteel);
                c.RoundRect(24, 30, 80, 12, 6, IconSteel);
                c.RoundRect(20, 56, 16, 44, 7, new Color(0.42f, 0.46f, 0.5f));
                c.RoundRect(92, 56, 16, 44, 7, new Color(0.42f, 0.46f, 0.5f));
                return c.ToSprite(128);
            });
        }

        public static Sprite IconArrester()
        {
            return Get("icon:arrester", () =>
            {
                var c = new PixelCanvas(128, 128, Color.clear);
                c.RoundRect(30, 30, 46, 58, 9, IconOrange);
                c.RoundRect(38, 82, 30, 14, 6, new Color(0.72f, 0.32f, 0.12f));
                c.Ring(80, 84, 16, 7, IconSteel);
                c.RoundRect(40, 40, 26, 8, 4, new Color(1f, 0.9f, 0.7f, 0.85f));
                return c.ToSprite(128);
            });
        }

        public static Sprite IconRope()
        {
            return Get("icon:rope", () =>
            {
                var c = new PixelCanvas(128, 128, Color.clear);
                c.Ring(64, 66, 30, 13, new Color(0.93f, 0.9f, 0.8f));
                c.Ring(64, 66, 30, 5, new Color(0.78f, 0.72f, 0.58f, 0.7f));
                c.RoundRect(58, 20, 14, 24, 6, IconRed);
                return c.ToSprite(128);
            });
        }

        public static Sprite IconFence()
        {
            return Get("icon:fence", () =>
            {
                var c = new PixelCanvas(128, 128, Color.clear);
                c.RoundRect(18, 74, 92, 14, 4, IconWhite);
                c.RoundRect(18, 48, 92, 14, 4, IconWhite);
                for (int i = 0; i < 4; i++)
                {
                    c.RoundRect(18 + i * 24, 74, 12, 14, 3, IconRed);
                    c.RoundRect(30 + i * 24, 48, 12, 14, 3, IconRed);
                }
                c.RoundRect(14, 20, 12, 70, 5, IconSteel);
                c.RoundRect(100, 20, 12, 70, 5, IconSteel);
                return c.ToSprite(128);
            });
        }

        public static Sprite IconSign()
        {
            return Get("icon:sign", () =>
            {
                var c = new PixelCanvas(128, 128, Color.clear);
                c.RoundRect(18, 32, 92, 64, 9, IconWhite);
                c.RoundRect(18, 32, 92, 64, 9, IconRed);
                c.RoundRect(24, 38, 80, 52, 6, IconWhite);
                c.RoundRect(34, 68, 60, 9, 4, IconRed);
                c.RoundRect(34, 54, 44, 7, 3, new Color(0.45f, 0.48f, 0.52f));
                c.RoundRect(34, 43, 34, 7, 3, new Color(0.45f, 0.48f, 0.52f));
                c.RoundRect(56, 96, 16, 10, 4, IconSteel);
                return c.ToSprite(128);
            });
        }

        public static Sprite IconOf(Gear g)
        {
            string file = null;
            switch (g)
            {
                case Gear.Helmet: file = "helmet_electric"; break;
                case Gear.Gloves: file = "insulated_gloves"; break;
                case Gear.Shoes: file = "insulated_shoes"; break;
                case Gear.Belt: file = "safety_belt"; break;
                case Gear.FootClasp: file = "foot_clasp"; break;
                case Gear.FallArrester: file = "fall_arrester"; break;
                case Gear.SafetyRope: file = "safety_rope"; break;
                case Gear.Fence: file = "fence_telescopic"; break;
                case Gear.Sign: file = "sign_no_close_warning"; break;
            }
            var art = Art(file);
            if (art != null) return art;

            switch (g)
            {
                case Gear.Helmet: return IconHelmet();
                case Gear.Gloves: return IconGloves();
                case Gear.Shoes: return IconShoes();
                case Gear.Belt: return IconBelt();
                case Gear.FootClasp: return IconClasp();
                case Gear.FallArrester: return IconArrester();
                case Gear.SafetyRope: return IconRope();
                case Gear.Fence: return IconFence();
                case Gear.Sign: return IconSign();
            }
            return IconHelmet();
        }
    }
}
