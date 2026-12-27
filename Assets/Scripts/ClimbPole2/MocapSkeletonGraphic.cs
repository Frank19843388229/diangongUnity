using UnityEngine;
using UnityEngine.UI;

namespace ClimbPole2
{
    /// <summary>
    /// 用 media3.mp4 的 33 点 MediaPipe 动捕数据实时绘制的“数字人”骨架。
    /// 全屏图形，负责把源画面 324×590 的骨架按指定取景框映射到大屏上。
    /// 关节点位置同时供关卡把拖拽目标 / 脚扣节拍点锚定在真实骨架上。
    /// </summary>
    public sealed class MocapSkeletonGraphic : MaskableGraphic
    {
        static readonly int[,] Bones =
        {
            { 0, 7 }, { 0, 8 }, { 11, 12 }, { 11, 23 }, { 12, 24 }, { 23, 24 },
            { 11, 13 }, { 13, 15 }, { 15, 17 }, { 15, 19 }, { 15, 21 },
            { 12, 14 }, { 14, 16 }, { 16, 18 }, { 16, 20 }, { 16, 22 },
            { 23, 25 }, { 25, 27 }, { 27, 29 }, { 29, 31 }, { 27, 31 },
            { 24, 26 }, { 26, 28 }, { 28, 30 }, { 30, 32 }, { 28, 32 }
        };

        static readonly int[] MainJoints =
        {
            11, 12, 13, 14, 15, 16, 23, 24, 25, 26, 27, 28
        };

        [System.NonSerialized] public MocapData data;
        public RectTransform pageRect;
        public float timeSec;
        public float viewLeft, viewTop, viewWidth = 1100f, viewHeight = 620f;

        readonly Vector2[] pts = new Vector2[MocapData.JointCount];
        readonly bool[] ok = new bool[MocapData.JointCount];
        float lastBuiltTime = -999f;

        static readonly Color ColSilhouette = new Color(0.10f, 0.30f, 0.55f, 0.16f);
        static readonly Color ColTorso = new Color(0.16f, 0.44f, 0.78f, 0.14f);
        static readonly Color ColGlow = new Color(0.20f, 0.68f, 1.0f, 0.11f);
        static readonly Color ColBone = new Color(0.52f, 0.85f, 1.0f, 0.95f);
        static readonly Color ColCore = new Color(0.92f, 0.98f, 1.0f, 0.88f);
        static readonly Color ColJoint = new Color(0.72f, 0.90f, 1.0f, 0.95f);
        static readonly Color ColMain = new Color(1.0f, 0.70f, 0.30f, 1.0f);
        static readonly Color ColJointGlow = new Color(1.0f, 0.62f, 0.20f, 0.16f);
        static readonly Color ColHeadFill = new Color(0.18f, 0.50f, 0.86f, 0.18f);
        static readonly Color ColHeadRing = new Color(0.62f, 0.90f, 1.0f, 0.85f);

        public void SetView(float left, float top, float w, float h)
        {
            viewLeft = left; viewTop = top; viewWidth = Mathf.Max(40f, w); viewHeight = Mathf.Max(40f, h);
            SetVerticesDirty();
        }

        public void SetTime(float t)
        {
            if (Mathf.Abs(t - timeSec) < 0.0006f) return;
            timeSec = t;
            SetVerticesDirty();
        }

        public override void SetVerticesDirty()
        {
            base.SetVerticesDirty();
            lastBuiltTime = -999f;
        }

        bool EnsureData()
        {
            if (data == null) data = MocapData.Instance;
            return data != null && data.frameCount > 0;
        }

        /// <summary>按当前时间/取景把 33 个关节混入 pts（局部像素坐标，原点为 rect 左下角）。</summary>
        bool BuildPoints(Rect r)
        {
            if (!EnsureData()) return false;
            if (r.width <= 1f || r.height <= 1f) return false;
            float f = Mathf.Clamp(timeSec * data.fps, 0f, data.frameCount - 1f);
            int fa = Mathf.FloorToInt(f);
            int fb = Mathf.Min(fa + 1, data.frameCount - 1);
            float blend = Mathf.Clamp01(f - fa);
            float scale = Mathf.Min(r.width / viewWidth, r.height / viewHeight);
            float padX = (r.width - viewWidth * scale) * 0.5f;
            float padY = (r.height - viewHeight * scale) * 0.5f;

            for (int i = 0; i < MocapData.JointCount; i++)
            {
                float xa = 0f, ya = 0f, va = 0f, xb = 0f, yb = 0f, vb = 0f;
                bool oka = data.Raw(fa, i, out xa, out ya, out va);
                bool okb = fb != fa && data.Raw(fb, i, out xb, out yb, out vb);
                float x, y;
                if (oka && okb)
                {
                    x = Mathf.Lerp(xa, xb, blend);
                    y = Mathf.Lerp(ya, yb, blend);
                }
                else if (oka) { x = xa; y = ya; }
                else if (okb) { x = xb; y = yb; }
                else { ok[i] = false; continue; }
                float lx = padX + (x - viewLeft) * scale;
                float ly = r.height - padY - (y - viewTop) * scale;
                // 输出到 rect 的局部坐标（rect 原点不一定在左下角，例如页面中心 pivot 时 xMin=-960,yMin=-540）
                pts[i] = new Vector2(r.xMin + lx, r.yMin + ly);
                ok[i] = true;
            }
            return true;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            if (!BuildPoints(r)) return;
            lastBuiltTime = timeSec;

            float scale = Mathf.Min(r.width / viewWidth, r.height / viewHeight);
            float core = Mathf.Max(2.6f, 3.1f * scale);

            // 1) 躯干与四肢的淡蓝体块，让骨架有“人形”
            for (int b = 0; b < Bones.GetLength(0); b++)
            {
                int a = Bones[b, 0], c = Bones[b, 1];
                if (ok[a] && ok[c] && !IsFingerBone(a, c))
                    AddBone(vh, pts[a], pts[c], core * 2.7f, ColSilhouette);
            }
            if (ok[11] && ok[12] && ok[24] && ok[23])
                AddQuad(vh, pts[11], pts[12], pts[24], pts[23], ColTorso);

            // 2) 外发光层
            for (int b = 0; b < Bones.GetLength(0); b++)
            {
                int a = Bones[b, 0], c = Bones[b, 1];
                if (!ok[a] || !ok[c]) continue;
                AddBone(vh, pts[a], pts[c], core * 3.1f, ColGlow);
            }

            // 3) 骨骼本体 + 高光芯
            for (int b = 0; b < Bones.GetLength(0); b++)
            {
                int a = Bones[b, 0], c = Bones[b, 1];
                if (!ok[a] || !ok[c]) continue;
                float half = IsFingerBone(a, c) ? core * 0.48f : core;
                AddBone(vh, pts[a], pts[c], half, ColBone);
                AddBone(vh, pts[a], pts[c], Mathf.Max(0.9f, half * 0.34f), ColCore);
            }

            // 4) 头部（双耳/鼻子的圆环）
            bool hasHead = AddHead(vh, scale);

            // 5) 关节光点
            for (int i = 0; i < MocapData.JointCount; i++)
            {
                if (!ok[i]) continue;
                if (i == 0 || i == 7 || i == 8 || i == 9 || i == 10 || (i >= 17 && i <= 22)) continue;
                bool main = IsMainJoint(i);
                if (main)
                {
                    AddDisc(vh, pts[i], core * 3.4f, ColJointGlow, 16);
                    AddDisc(vh, pts[i], core * 1.28f, ColMain, 18);
                    AddDisc(vh, pts[i], core * 0.55f, new Color(1f, 0.96f, 0.82f, 0.95f), 12);
                }
                else
                {
                    AddDisc(vh, pts[i], core * 0.62f, ColJoint, 10);
                }
            }
            // 头部节点再画一层高光边缘
            if (hasHead) { /* head already added */ }
        }

        bool AddHead(VertexHelper vh, float scale)
        {
            Vector2 c;
            float radius;
            if (ok[7] && ok[8])
            {
                c = (pts[7] + pts[8]) * 0.5f;
                radius = Mathf.Max(16f * scale, Vector2.Distance(pts[7], pts[8]) * 0.92f);
            }
            else if (ok[0]) { c = pts[0]; radius = 18f * scale; }
            else return false;
            if (ok[0]) c = Vector2.Lerp(c, pts[0], 0.30f);
            AddDisc(vh, c, radius, ColHeadFill, 24);
            AddRing(vh, c, radius, Mathf.Max(1.8f, 1.8f * scale), ColHeadRing, 26);
            // 颈部连接
            if (ok[11] && ok[12])
            {
                Vector2 neck = (pts[11] + pts[12]) * 0.5f;
                AddBone(vh, neck, c, Mathf.Max(2f, 1.4f * scale), new Color(0.52f, 0.85f, 1f, 0.55f));
            }
            return true;
        }

        static bool IsFingerBone(int a, int b)
        {
            return (a >= 17 && a <= 22) || (b >= 17 && b <= 22);
        }

        static bool IsMainJoint(int i)
        {
            for (int k = 0; k < MainJoints.Length; k++)
                if (MainJoints[k] == i) return true;
            return false;
        }

        /// <summary>取当前帧某关节在页面（1920×1080 设计画布左上角原点）上的位置。</summary>
        public Vector2 PagePoint(int joint)
        {
            var rt = transform as RectTransform;
            if (rt == null) return new Vector2(790f, 520f);
            Rect r = rt.rect;
            if (!BuildPoints(r)) return new Vector2(790f, 520f);
            return r.width > 0f ? ToPage(rt, pts[Mathf.Clamp(joint, 0, 32)]) : new Vector2(790f, 520f);
        }

        public Vector2 PagePointBetween(int jointA, int jointB, float weightB)
        {
            var rt = transform as RectTransform;
            if (rt == null) return new Vector2(790f, 520f);
            Rect r = rt.rect;
            if (!BuildPoints(r)) return new Vector2(790f, 520f);
            if (jointA < 0) return new Vector2(790f, 540f);
            if (jointB < 0 || jointB == jointA || !ok[jointB]) return ToPage(rt, pts[jointA]);
            if (!ok[jointA]) return ToPage(rt, pts[jointB]);
            return ToPage(rt, Vector2.Lerp(pts[jointA], pts[jointB], weightB));
        }

        Vector2 ToPage(RectTransform rt, Vector2 local)
        {
            // local 是骨架 rect 的局部坐标（pivot 居中时 x∈[-960,960], y∈[-540,540]）。
            // 先转到页面 RectTransform 的局部坐标，再转成页面左上角原点、y 向下的坐标。
            RectTransform pg = pageRect;
            if (pg == null)
            {
                Transform p1 = rt.parent;
                pg = p1 != null ? p1.parent as RectTransform : null;
            }
            Vector2 world = rt.TransformPoint(local);
            if (pg == null) return new Vector2(world.x + PageW * 0.5f, PageH * 0.5f - world.y);
            Vector2 pl = pg.InverseTransformPoint(world);
            Rect pr = pg.rect;
            return new Vector2(pl.x - pr.xMin, pr.yMax - pl.y);
        }
        const float PageW = 1920f, PageH = 1080f;

        // ------------------------------------------------------------ 网格工具

        static void AddQuad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color col)
        {
            Color32 c32 = col;
            int i = vh.currentVertCount;
            vh.AddVert(a, c32, Vector2.zero);
            vh.AddVert(b, c32, Vector2.zero);
            vh.AddVert(c, c32, Vector2.zero);
            vh.AddVert(d, c32, Vector2.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i, i + 2, i + 3);
        }

        static void AddBone(VertexHelper vh, Vector2 a, Vector2 b, float half, Color col)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            if (len < 0.01f) return;
            Vector2 n = new Vector2(-d.y, d.x) / len * half;
            Color32 c = col;
            int i = vh.currentVertCount;
            vh.AddVert(a - n, c, Vector2.zero);
            vh.AddVert(b - n, c, Vector2.zero);
            vh.AddVert(b + n, c, Vector2.zero);
            vh.AddVert(a + n, c, Vector2.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i, i + 2, i + 3);
            // 两端圆角
            AddDisc(vh, a, half, col, 8);
            AddDisc(vh, b, half, col, 8);
        }

        static void AddDisc(VertexHelper vh, Vector2 c, float rad, Color col, int seg)
        {
            if (rad <= 0.01f) return;
            Color32 c32 = col;
            int i0 = vh.currentVertCount;
            vh.AddVert(c, c32, Vector2.zero);
            for (int s = 0; s <= seg; s++)
            {
                float ang = (s / (float)seg) * Mathf.PI * 2f;
                vh.AddVert(c + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * rad, c32, Vector2.zero);
            }
            for (int s = 0; s < seg; s++)
                vh.AddTriangle(i0, i0 + 1 + s, i0 + 2 + s);
        }

        static void AddRing(VertexHelper vh, Vector2 c, float rOut, float thick, Color col, int seg)
        {
            float rIn = Mathf.Max(0f, rOut - thick);
            Color32 c32 = col;
            int i0 = vh.currentVertCount;
            for (int s = 0; s <= seg; s++)
            {
                float ang = (s / (float)seg) * Mathf.PI * 2f;
                Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                vh.AddVert(c + dir * rOut, c32, Vector2.zero);
                vh.AddVert(c + dir * rIn, c32, Vector2.zero);
            }
            for (int s = 0; s < seg; s++)
            {
                int a = i0 + s * 2, b = a + 1, d = a + 2, e = a + 3;
                vh.AddTriangle(a, b, d);
                vh.AddTriangle(b, e, d);
            }
        }
    }
}
