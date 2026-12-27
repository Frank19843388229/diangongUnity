using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace ClimbPole2
{
    /// <summary>
    /// media3.mp4 的 MediaPipe Pose 33 点 2D 动捕数据（Resources/ClimbPole2/media3_mocap）。
    /// 每帧 33 点 × [x, y, 可见度0-100]，源画面 324×590，fps 30.081。
    /// </summary>
    public sealed class MocapData
    {
        public const int JointCount = 33;

        static MocapData instance;
        static bool tried;

        public int frameCount;
        public float fps = 30.081f;
        public float width = 324f;
        public float height = 590f;
        float[] frames;

        public static MocapData Instance
        {
            get
            {
                if (!tried) Load();
                return instance;
            }
        }

        static void Load()
        {
            tried = true;
            TextAsset ta = Resources.Load<TextAsset>("ClimbPole2/media3_mocap");
            if (ta == null)
            {
                Debug.LogWarning("[ClimbPole2] 缺少 Resources/ClimbPole2/media3_mocap.json，动捕舞台无法播放。");
                return;
            }
            string s = ta.text;
            int n = s.Length;
            float fFps = ReadHeaderNumber(s, "\"fps\"", 30.081f);
            float fW = ReadHeaderNumber(s, "\"width\"", 324f);
            float fH = ReadHeaderNumber(s, "\"height\"", 590f);
            int fi = s.IndexOf("\"frames\"", StringComparison.Ordinal);
            if (fi < 0) return;
            int p = s.IndexOf('[', fi);
            if (p < 0) return;
            p++;
            int depth = 1; // 最外层 frames 数组；逐层跳过内部帧/关节数组的方括号
            var list = new List<float>(Mathf.Min(Mathf.Max(1024, (n - p) / 10), 900000));
            int guard = 0;
            while (p < n && guard++ < 4000000)
            {
                char c = s[p];
                if (c == '[') { depth++; p++; continue; }
                if (c == ']') { depth--; p++; if (depth <= 0) break; continue; }
                if (c == '-' || (c >= '0' && c <= '9'))
                {
                    float v;
                    if (TryReadFloat(s, ref p, out v)) list.Add(v);
                    else p++;
                    continue;
                }
                p++;
            }
            int total = (list.Count / (JointCount * 3)) * JointCount * 3;
            if (total <= 0) return;
            var arr = new float[total];
            list.CopyTo(0, arr, 0, total);
            var d = new MocapData();
            d.frames = arr;
            d.frameCount = total / (JointCount * 3);
            d.fps = fFps > 1f ? fFps : 30.081f;
            d.width = fW > 0f ? fW : 324f;
            d.height = fH > 0f ? fH : 590f;
            instance = d;
        }

        static bool TryReadFloat(string s, ref int p, out float value)
        {
            int n = s.Length;
            bool neg = false;
            if (p < n && s[p] == '-') { neg = true; p++; }
            int digits = 0;
            double v = 0;
            while (p < n)
            {
                char c = s[p];
                if (c >= '0' && c <= '9') { v = v * 10 + (c - '0'); p++; digits++; }
                else break;
            }
            if (p < n && s[p] == '.')
            {
                p++;
                double f = 0.1;
                while (p < n)
                {
                    char c = s[p];
                    if (c >= '0' && c <= '9') { v += (c - '0') * f; f *= 0.1; p++; digits++; }
                    else break;
                }
            }
            if (digits == 0) { value = 0f; return false; }
            // 科学计数法（个别值可能出现）
            if (p < n && (s[p] == 'e' || s[p] == 'E'))
            {
                int save = p;
                p++;
                bool eneg = false;
                if (p < n && (s[p] == '-' || s[p] == '+')) { eneg = s[p] == '-'; p++; }
                int exp = 0, ed = 0;
                while (p < n && s[p] >= '0' && s[p] <= '9') { exp = exp * 10 + (s[p] - '0'); p++; ed++; }
                if (ed > 0) v *= Math.Pow(10, eneg ? -exp : exp); else p = save;
            }
            value = (float)(neg ? -v : v);
            return true;
        }

        static float ReadHeaderNumber(string s, string key, float fallback)
        {
            int i = s.IndexOf(key, StringComparison.Ordinal);
            if (i < 0) return fallback;
            int p = s.IndexOf(':', i + key.Length);
            if (p < 0) return fallback;
            p++;
            while (p < s.Length && (s[p] == ' ' || s[p] == '\t')) p++;
            float v;
            if (TryReadFloat(s, ref p, out v)) return v;
            return fallback;
        }

        public bool Raw(int frame, int joint, out float x, out float y, out float vis)
        {
            x = y = vis = 0f;
            if (frames == null || frame < 0 || frame >= frameCount) return false;
            int o = (frame * JointCount + joint) * 3;
            x = frames[o]; y = frames[o + 1]; vis = frames[o + 2];
            return vis > 25f && x >= 0f && y >= 0f;
        }

        public bool PointAt(float timeSec, int joint, out float x, out float y, out float vis)
        {
            x = y = vis = 0f;
            if (frames == null) return false;
            float f = timeSec * fps;
            int fa = Mathf.Clamp(Mathf.FloorToInt(f), 0, frameCount - 1);
            int fb = fa + 1;
            float t = f - fa;
            float xa = 0f, ya = 0f, va = 0f, xb = 0f, yb = 0f, vb = 0f;
            bool okA = Raw(fa, joint, out xa, out ya, out va);
            bool okB = fb < frameCount && Raw(fb, joint, out xb, out yb, out vb);
            if (okA && okB)
            {
                x = Mathf.Lerp(xa, xb, t); y = Mathf.Lerp(ya, yb, t); vis = Mathf.Lerp(va, vb, t);
                return true;
            }
            if (okA) { x = xa; y = ya; vis = va; return true; }
            if (okB) { x = xb; y = yb; vis = vb; return true; }
            return false;
        }

        /// <summary>统计时间段内骨架 2%~98% 分位包围盒，用于稳定取景。</summary>
        public bool Bounds(float a, float b, out float x0, out float x1, out float y0, out float y1)
        {
            x0 = x1 = y0 = y1 = 0f;
            if (frames == null) return false;
            int fa = Mathf.Clamp(Mathf.FloorToInt(a * fps), 0, frameCount - 1);
            int fb = Mathf.Clamp(Mathf.CeilToInt(b * fps), fa, frameCount - 1);
            int step = Mathf.Max(1, (fb - fa) / 180);
            var xs = new List<float>(4096);
            var ys = new List<float>(4096);
            for (int f = fa; f <= fb; f += step)
            {
                int o = f * JointCount * 3;
                for (int j = 0; j < JointCount; j++)
                {
                    int q = o + j * 3;
                    float vx = frames[q], vy = frames[q + 1], cv = frames[q + 2];
                    if (cv > 25f && vx >= 0f && vy >= 0f)
                    {
                        xs.Add(vx); ys.Add(vy);
                    }
                }
            }
            if (xs.Count < 16) return false;
            xs.Sort(); ys.Sort();
            int i0 = Mathf.FloorToInt(xs.Count * 0.02f);
            int i1 = Mathf.Min(xs.Count - 1, Mathf.CeilToInt(xs.Count * 0.98f));
            x0 = xs[i0]; x1 = xs[i1]; y0 = ys[i0]; y1 = ys[i1];
            if (x1 - x0 < 30f) { float c = (x0 + x1) * 0.5f; x0 = c - 15f; x1 = c + 15f; }
            if (y1 - y0 < 30f) { float c = (y0 + y1) * 0.5f; y0 = c - 15f; y1 = c + 15f; }
            return true;
        }
    }
}
