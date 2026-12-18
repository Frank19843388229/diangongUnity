using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace PowerBox
{
    public partial class PowerBoxLevel
    {
        // =====================================================================
        //  程序化贴图生成（配色 / 圆角卡片 / 阴影 / 端子 / 面板等 Sprite）
        //  像素绘制细节见 PowerBoxPainter.cs
        // =====================================================================
        static Color Hex(string hex)
        {
            Color c;
            ColorUtility.TryParseHtmlString(hex, out c);
            return c;
        }

        static Color WithA(Color c, float a)
        {
            c.a = a;
            return c;
        }

        Sprite MakeSprite(PowerBoxPainter p, float ppu)
        {
            Texture2D tex = p.ToTexture();
            Sprite sp = Sprite.Create(tex, new Rect(0, 0, p.W, p.H), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect);
            sp.name = "PowerBoxGen";
            return sp;
        }

        Sprite MakeSlicedSprite(PowerBoxPainter p, float ppu, float border)
        {
            Texture2D tex = p.ToTexture();
            Sprite sp = Sprite.Create(tex, new Rect(0, 0, p.W, p.H), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
            sp.name = "PowerBoxUi";
            return sp;
        }

        Sprite BuildRoundedUiSprite(int size, float radius, float border)
        {
            var p = new PowerBoxPainter(size, size);
            p.RoundRect(size * 0.5f, size * 0.5f, size * 0.5f - 0.5f, size * 0.5f - 0.5f, radius, Color.white, Color.white);
            return MakeSlicedSprite(p, 100f, border);
        }

        Sprite BuildShadowSprite(int w, int h, float inset, float radius, float blur, float alpha, float ppu)
        {
            var p = new PowerBoxPainter(w, h);
            float cx = w * 0.5f, cy = h * 0.5f;
            float hw = cx - inset, hh = cy - inset;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float d = PowerBoxPainter.SdRoundRect(x + 0.5f, y + 0.5f, cx, cy, hw, hh, radius);
                    float t = Mathf.Clamp01(1f - d / blur);
                    if (t <= 0f) continue;
                    float a = alpha * t * t * (3f - 2f * t);
                    p.Blend(y * w + x, 0f, 0f, 0f, a);
                }
            }
            return MakeSprite(p, ppu);
        }

        Sprite BuildTestedBadgeSprite()
        {
            const int S = 128;
            var p = new PowerBoxPainter(S, S);
            float c = S * 0.5f;
            p.RoundRect(c, c, 58f, 58f, 58f, Hex("#4ADE80"), Hex("#16A34A"));
            p.RoundRectStroke(c, c, 58f, 58f, 58f, 5f, new Color(1f, 1f, 1f, 0.92f));
            p.Capsule(38f, 70f, 58f, 48f, 7.5f, Color.white);
            p.Capsule(58f, 48f, 92f, 86f, 7.5f, Color.white);
            return MakeSprite(p, 100f);
        }

        /// <summary>器件底部的检测进度小牌（白底，运行时用 SpriteRenderer.color 染成深色/绿色）。</summary>
        Sprite BuildProgressPillSprite()
        {
            const int W = 110, H = 56;
            var p = new PowerBoxPainter(W, H);
            float cx = W * 0.5f, cy = H * 0.5f;
            p.RoundRect(cx, cy, cx - 2f, cy - 2f, 24f, Color.white, Color.white);
            p.RoundRectStroke(cx, cy, cx - 2f, cy - 2f, 24f, 2f, new Color(1f, 1f, 1f, 0.7f));
            return MakeSprite(p, 360f);
        }

        Sprite BuildSlotSprite(float slotW, float slotH)
        {
            const float PPU = 120f;
            int w = Mathf.CeilToInt(slotW * PPU) + 6;
            int h = Mathf.CeilToInt(slotH * PPU) + 6;
            var p = new PowerBoxPainter(w, h);
            float cx = w * 0.5f, cy = h * 0.5f;
            float hw = slotW * PPU * 0.5f, hh = slotH * PPU * 0.5f;
            Color fill = new Color(0.184f, 0.502f, 0.929f, 0.10f);
            Color line = new Color(0.184f, 0.502f, 0.929f, 0.92f);
            p.RoundRect(cx, cy, hw, hh, 12f, fill, fill);
            p.RoundRectStroke(cx, cy, hw, hh, 12f, 2.8f, line, true, 20f, 11f);
            return MakeSprite(p, PPU);
        }

        /// <summary>竖装六位接线端子排：橙色端体 + 金属压线螺钉，贴面板右侧壁装在下方。</summary>
        Sprite BuildTerminalSprite()
        {
            const float PPU = 160f;
            int w = Mathf.RoundToInt(TERM_W * PPU);
            int h = Mathf.RoundToInt(TERM_H * PPU);
            var p = new PowerBoxPainter(w, h);
            float cy = h * 0.5f;
            float hh = h * 0.5f - 1.5f;

            // 贴墙一侧的安装卡座（深灰）
            p.RoundRect(w - 4f, cy, 3f, hh, 2f, Hex("#2E343B"), Hex("#4A525C"));
            // 橙色端体（下暗上亮）
            float bodyCx = w * 0.44f, bodyHw = w * 0.34f;
            p.RoundRect(bodyCx, cy, bodyHw, hh, 4f, Hex("#D5751A"), Hex("#F29A38"));
            p.RoundRectStroke(bodyCx, cy, bodyHw, hh, 4f, 1.6f, Hex("#A85B12"));
            // 朝箱内一侧的高光边
            p.Capsule(bodyCx - bodyHw + 1.5f, cy - hh + 3f, bodyCx - bodyHw + 1.5f, cy + hh - 3f, 1.2f, new Color(1f, 1f, 1f, 0.22f));

            const int cells = 6;
            float cellH = (hh * 2f - 4f) / cells;
            for (int i = 0; i < cells; i++)
            {
                float y = cy - hh + 2f + cellH * (i + 0.5f);
                if (i > 0)
                {
                    float ey = cy - hh + 2f + cellH * i;
                    p.Capsule(bodyCx - bodyHw + 2f, ey, bodyCx + bodyHw - 2f, ey, 1.2f, new Color(0.56f, 0.32f, 0.08f, 0.55f));
                }
                // 螺钉沉孔 + 金属压线螺钉
                p.RoundRect(bodyCx - 1f, y, 7f, 7f, 7f, Hex("#3D1C04"), Hex("#5A2B08"));
                p.RoundRect(bodyCx - 1f, y, 5.2f, 5.2f, 5.2f, Hex("#AAB3BE"), Hex("#E6EBF1"));
                p.Capsule(bodyCx - 4f, y, bodyCx + 1.5f, y, 1f, Hex("#5B6672"));
            }
            return MakeSprite(p, PPU);
        }

        /// <summary>接地排（零排）：镀锡铜排 + 两个压线螺钉 + 黄绿接地标识，装在面板左下。</summary>
        Sprite BuildGroundBarSprite()
        {
            const float PPU = 160f;
            int w = Mathf.RoundToInt(GND_W * PPU);
            int h = Mathf.RoundToInt(GND_H * PPU);
            var p = new PowerBoxPainter(w, h);
            float cx = w * 0.5f, cy = h * 0.5f;
            float hw = w * 0.5f - 2f, hh = h * 0.5f - 2f;

            // 中间固定支架（深灰）与左端绝缘座
            p.RoundRect(cx, cy - 1f, 24f, hh + 5f, 4f, Hex("#4B535D"), Hex("#6C7783"));
            p.RoundRect(24f, cy - 1f, 16f, hh + 3f, 4f, Hex("#2C3238"), Hex("#454C55"));

            // 镀锡铜排（下暗上亮）
            p.RoundRect(cx, cy, hw, hh, 7f, Hex("#B9C4D0"), Hex("#F3F6FA"));
            p.RoundRectStroke(cx, cy, hw, hh, 7f, 1.6f, Hex("#8B96A3"));
            p.Capsule(cx - hw + 10f, cy + 3f, cx + hw - 10f, cy + 3f, 1.2f, new Color(0.35f, 0.4f, 0.46f, 0.35f));

            // 两个压线螺钉
            for (int i = 0; i < 2; i++)
            {
                float x = cx + (i == 0 ? -42f : 42f);
                p.RoundRect(x, cy, 11f, 11f, 11f, Hex("#6E7885"), Hex("#9AA5B2"));
                p.RoundRect(x, cy, 8f, 8f, 8f, Hex("#C7D0DA"), Hex("#F6F9FC"));
                p.Capsule(x - 5f, cy, x + 5f, cy, 1.6f, Hex("#5B6672"));
            }

            // 左端黄绿接地标识
            p.RoundRect(42f, cy, 9f, hh - 2f, 3f, Hex("#8CBF3F"), Hex("#C8E06A"));
            return MakeSprite(p, PPU);
        }

        Sprite BuildTraySprite()
        {
            const float PPU = 110f;
            int w = Mathf.RoundToInt(TRAY_HW * 2f * PPU);
            int h = Mathf.RoundToInt(TRAY_HH * 2f * PPU);
            var p = new PowerBoxPainter(w, h);
            float cx = w * 0.5f, cy = h * 0.5f;
            float hw = TRAY_HW * PPU - 1.5f, hh = TRAY_HH * PPU - 1.5f;
            p.RoundRect(cx, cy, hw, hh, 24f, Hex("#F8FAFC"), Hex("#E7ECF2"));
            p.RoundRectStroke(cx, cy, hw, hh, 24f, 2.6f, Hex("#AEBAC8"));
            p.InnerShadowTop(cx, cy, hw, hh, 24f, 18f, 0.08f);
            return MakeSprite(p, PPU);
        }

        Sprite BuildPanelSprite()
        {
            const float PPU = 160f;
            int w = Mathf.RoundToInt(PANEL_HW * 2f * PPU);
            int h = Mathf.RoundToInt(PANEL_HH * 2f * PPU);
            var p = new PowerBoxPainter(w, h);
            float cx = w * 0.5f, cy = h * 0.5f;
            float bottom = PANEL_CY - PANEL_HH;
            float hw = PANEL_HW * PPU - 1.5f, hh = PANEL_HH * PPU - 1.5f;

            // 1) 箱体外壳
            p.RoundRect(cx, cy, hw, hh, 26f, Hex("#F9FAFC"), Hex("#ECEFF4"));
            p.RoundRectStroke(cx, cy, hw, hh, 26f, 2.6f, Hex("#A9B4C2"));

            // 2) 内凹面板
            float inset = 24f;
            p.RoundRect(cx, cy, hw - inset, hh - inset, 12f, Hex("#DFE5EC"), Hex("#E9EDF2"));
            p.RoundRectStroke(cx, cy, hw - inset, hh - inset, 12f, 1.8f, Hex("#C4CDD8"));
            p.InnerShadowTop(cx, cy, hw - inset, hh - inset, 12f, 22f, 0.10f);

            // 3) DIN 导轨 + 腰形孔
            float railY = (RAIL_Y - bottom) * PPU;
            float railHW = 4.42f * PANEL_SCALE * PPU, railHH = 0.17f * PANEL_SCALE * PPU;
            p.RoundRect(cx, railY, railHW, railHH, 6f, Hex("#E0E6ED"), Hex("#A6AFBB"));
            p.RoundRectStroke(cx, railY, railHW, railHH, 6f, 1.8f, Hex("#7B8694"));
            for (int i = 0; i < 55; i++)
            {
                float hx = (-4.32f * PANEL_SCALE + i * 0.16f * PANEL_SCALE + PANEL_HW) * PPU;
                p.RoundRect(hx, railY, 0.040f * PANEL_SCALE * PPU, 0.072f * PANEL_SCALE * PPU, 0.040f * PANEL_SCALE * PPU, Hex("#5E6874"), Hex("#6F7985"));
            }

            // 4) 底部线槽
            float ductY = (DUCT_CY - bottom) * PPU;
            float ductHW = 4.32f * PANEL_SCALE * PPU, ductHH = 0.18f * PANEL_SCALE * PPU;
            p.RoundRect(cx, ductY, ductHW, ductHH, 9f, Hex("#E2E8EF"), Hex("#CFD8E1"));
            p.RoundRectStroke(cx, ductY, ductHW, ductHH, 9f, 1.8f, Hex("#AEB9C6"));
            Color groove = WithA(Hex("#AEB9C6"), 0.85f);
            for (float fx = -4.2f * PANEL_SCALE; fx <= 4.21f * PANEL_SCALE; fx += 0.13f * PANEL_SCALE)
                p.RoundRect((fx + PANEL_HW) * PPU, ductY, 1.0f, ductHH - 5f, 1f, groove, groove);

            return MakeSprite(p, PPU);
        }
    }
}
