using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// 程序化手部零件：一根手指 = 锥形圆管 + 两道指节鼓包 + 轻微弯曲 + 圆头，端节背面再贴一片指甲。
/// 用来替掉一根根胶囊（胶囊两头一样粗、没有指节、没有指甲，看起来像香肠）。
/// </summary>
internal static class BandageHandArt
{
    /// <summary>
    /// 生成一根手指。dir 指向指尖，down 是弯曲方向（掌心那一侧），curl 为全长下垂量（相对长度），
    /// knuckle 为指节鼓包强度（0.05~0.10 比较自然）。
    /// </summary>
    public static Transform Digit(Transform parent, Material mat, string name, Vector3 start, Vector3 dir, Vector3 down,
        float length, float radiusBase, float radiusTip, float curl, float knuckle, List<Object> owned)
    {
        const int rings = 16, sides = 24;
        dir = dir.normalized;
        Vector3 bend = down - dir * Vector3.Dot(down, dir);
        if (bend.sqrMagnitude < 1e-8f) bend = Vector3.down;
        bend.Normalize();

        var verts = new List<Vector3>(rings * sides + 2);
        var norms = new List<Vector3>(rings * sides + 2);
        var tris = new List<int>((rings - 1) * sides * 6 + sides * 6);

        for (int i = 0; i < rings; i++)
        {
            float t = i / (rings - 1f);
            Vector3 p = start + dir * (length * t) + bend * (curl * length * t * t);
            Vector3 tan = (dir + bend * (2f * curl * t)).normalized;
            Vector3 right = Vector3.Cross(tan, bend);
            if (right.sqrMagnitude < 1e-8f) right = Vector3.Cross(tan, Vector3.up);
            right.Normalize();
            Vector3 up = Vector3.Cross(right, tan).normalized;

            float r = Mathf.Lerp(radiusBase, radiusTip, t);
            r *= 1f + knuckle * (Bump(t, 0.30f, 0.085f) + 0.7f * Bump(t, 0.63f, 0.065f));
            // 指尖收圆：最后 15% 按圆弧收掉，而不是削成一个锥子。
            if (t > 0.85f)
            {
                float u = (t - 0.85f) / 0.15f;
                r *= Mathf.Sqrt(Mathf.Max(0.02f, 1f - u * u));
            }
            for (int j = 0; j < sides; j++)
            {
                float a = j * Mathf.PI * 2f / sides;
                Vector3 n = right * Mathf.Cos(a) + up * Mathf.Sin(a);
                verts.Add(p + n * r);
                norms.Add(n);
            }
        }
        for (int i = 0; i < rings - 1; i++)
            for (int j = 0; j < sides; j++)
            {
                int a = i * sides + j, b = i * sides + (j + 1) % sides;
                int c = a + sides, d = b + sides;
                tris.Add(a); tris.Add(c); tris.Add(b);
                tris.Add(b); tris.Add(c); tris.Add(d);
            }
        // 指根封口（埋在手掌里，看不见，但不能留洞）。
        int root = verts.Count;
        verts.Add(start); norms.Add(-dir);
        for (int j = 0; j < sides; j++)
        {
            tris.Add(root); tris.Add(j); tris.Add((j + 1) % sides);
        }
        int tip = verts.Count;
        verts.Add(start + dir * length + bend * (curl * length)); norms.Add(dir);
        int last = (rings - 1) * sides;
        for (int j = 0; j < sides; j++)
        {
            tris.Add(tip); tris.Add(last + (j + 1) % sides); tris.Add(last + j);
        }

        var mesh = new Mesh { name = name };
        mesh.SetVertices(verts); mesh.SetNormals(norms); mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        owned.Add(mesh);

        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        return go.transform;
    }

    /// <summary>
    /// 指甲：在「指轴圆柱面」上贴一枚椭圆甲片，半径从中心 0.55 mm 收到边缘 0.1 mm，
    /// 所以甲缘和皮肤几乎是平齐的——不会像贴纸那样翘出一道硬边、也不会在指尖探出去一块。
    /// axisPoint 是甲片中心对应的指轴上的点，radius 是该处手指半径，along 指向指尖，dorsal 是手指背面。
    /// </summary>
    public static Transform Nail(Transform parent, Material mat, string name, Vector3 axisPoint, Vector3 dorsal, Vector3 along,
        float width, float length, float radius, List<Object> owned)
    {
        along = along.normalized;
        dorsal = (dorsal - along * Vector3.Dot(dorsal, along)).normalized;
        Vector3 right = Vector3.Cross(along, dorsal).normalized;

        const int rings = 5, seg = 24;
        var verts = new List<Vector3>((rings * seg) + 1);
        var tris = new List<int>(seg * 6 + (rings - 1) * seg * 6);
        float halfLen = length * 0.5f, halfArc = width * 0.5f;
        verts.Add(Shell(axisPoint, along, dorsal, right, radius, 0f, 0f, 0.00055f));
        for (int k = 1; k <= rings; k++)
        {
            float rk = k / (float)rings;
            float lift = 0.00010f + 0.00045f * Mathf.Pow(1f - rk * rk, 0.75f);
            for (int j = 0; j < seg; j++)
            {
                float a = j * Mathf.PI * 2f / seg;
                verts.Add(Shell(axisPoint, along, dorsal, right, radius,
                    Mathf.Cos(a) * rk * halfLen, Mathf.Sin(a) * rk * halfArc, lift));
            }
        }
        for (int j = 0; j < seg; j++)      // 中心扇形
        {
            int p = 1 + j, q = 1 + (j + 1) % seg;
            tris.Add(0); tris.Add(q); tris.Add(p);
        }
        for (int k = 0; k < rings - 1; k++)
        {
            int baseA = 1 + k * seg, baseB = 1 + (k + 1) * seg;
            for (int j = 0; j < seg; j++)
            {
                int j1 = (j + 1) % seg;
                tris.Add(baseA + j); tris.Add(baseA + j1); tris.Add(baseB + j);
                tris.Add(baseA + j1); tris.Add(baseB + j1); tris.Add(baseB + j);
            }
        }
        var mesh = new Mesh { name = name, vertices = verts.ToArray(), triangles = tris.ToArray() };
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        owned.Add(mesh);
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        return go.transform;
    }

    /// <summary>甲片上的一个点：沿指轴走 du，绕指轴走 dv（换算成弧度），再抬到半径 + lift。</summary>
    static Vector3 Shell(Vector3 axisPoint, Vector3 along, Vector3 dorsal, Vector3 right, float radius,
        float du, float dv, float lift)
    {
        float phi = dv / Mathf.Max(1e-4f, radius);
        Vector3 n = (dorsal * Mathf.Cos(phi) + right * Mathf.Sin(phi)).normalized;
        return axisPoint + along * du + n * (radius + lift);
    }

    /// <summary>指节折痕：沿手指背面绕一段细窄弧线，用来交代关节位置（没有贴图只能靠几何）。</summary>
    public static Transform Crease(Transform parent, Material mat, string name, Vector3 center, Vector3 axis, Vector3 dorsal,
        float radius, float width, float spanDeg, List<Object> owned)
    {
        const int seg = 12;
        axis = axis.normalized;
        dorsal = (dorsal - axis * Vector3.Dot(dorsal, axis)).normalized;
        Vector3 right = Vector3.Cross(axis, dorsal).normalized;
        float span = spanDeg * Mathf.Deg2Rad;
        var v = new Vector3[(seg + 1) * 2];
        var tris = new List<int>(seg * 6);
        for (int i = 0; i <= seg; i++)
        {
            float a = Mathf.Lerp(-span, span, i / (float)seg);
            Vector3 n = dorsal * Mathf.Cos(a) + right * Mathf.Sin(a);
            Vector3 c = center + n * radius;
            v[i * 2] = c - axis * (width * 0.5f);
            v[i * 2 + 1] = c + axis * (width * 0.5f);
        }
        for (int i = 0; i < seg; i++)
        {
            int p = i * 2;
            tris.Add(p); tris.Add(p + 2); tris.Add(p + 1);
            tris.Add(p + 1); tris.Add(p + 2); tris.Add(p + 3);
        }
        var mesh = new Mesh { name = name };
        mesh.SetVertices(new List<Vector3>(v)); mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        owned.Add(mesh);
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        return go.transform;
    }

    /// <summary>
    /// 手掌：从腕到指根的椭圆截面放样，手背微拱，指根一端收成圆头。
    /// 比"一个压扁的球"像手——球的侧影永远是椭圆，掌侧那条边出不来。
    /// 掌心一侧（-dorsal）保持一块平底：手是搭在桌面上的，底面是个鼓包就露馅了。
    /// </summary>
    public static Transform Palm(Transform parent, Material mat, string name, Vector3 root, Vector3 dir, Vector3 dorsal,
        float length, float wRoot, float tRoot, float wKnuckle, float tKnuckle, float arch, List<Object> owned)
    {
        const int rings = 15, capRings = 5, sides = 56;
        dir = dir.normalized;
        dorsal = (dorsal - dir * Vector3.Dot(dorsal, dir)).normalized;
        Vector3 right = Vector3.Cross(dorsal, dir).normalized;

        var verts = new List<Vector3>();
        var tris = new List<int>();
        // 截面中心不是走直线，而是跟着半厚往下沉：掌心侧的下沿恒等于 root 的高度，
        // 手背从腕口的厚截面一路收到指根的薄截面。中心走直线的话，两头薄、中间厚，
        // 整只手掌会变成一块「翘起来」的板——从斜上方看就是一张纸。
        for (int i = 0; i < rings; i++)
        {
            float t = i / (rings - 1f);
            float e = Mathf.SmoothStep(0f, 1f, t);
            // 侧影要鼓一点：直线插值出来的掌边是一条斜直线，看着像切出来的板子。
            float w = Mathf.Lerp(wRoot, wKnuckle, e) * (1f + 0.075f * Mathf.Sin(t * Mathf.PI));
            float th = Mathf.Lerp(tRoot, tKnuckle, e);
            Vector3 c = root + dir * (length * t) + dorsal * (arch * Mathf.Sin(t * Mathf.PI) + (th - tRoot));
            for (int j = 0; j < sides; j++)
            {
                float a = j * Mathf.PI * 2f / sides;
                verts.Add(c + right * (w * Mathf.Cos(a)) + dorsal * (th * Mathf.Sin(a)));
            }
        }
        // 指根那端收圆，别留一个平口。收得太长掌端会鼓到指缝里去，把四根手指糊成一片。
        for (int k = 1; k <= capRings; k++)
        {
            float u = k / (capRings + 0.55f);
            float shrink = Mathf.Cos(u * Mathf.PI * 0.5f);
            Vector3 c = root + dir * (length + length * 0.15f * Mathf.Sin(u * Mathf.PI * 0.5f))
                      + dorsal * (tKnuckle - tRoot);
            for (int j = 0; j < sides; j++)
            {
                float a = j * Mathf.PI * 2f / sides;
                verts.Add(c + right * (wKnuckle * Mathf.Cos(a) * shrink) + dorsal * (tKnuckle * Mathf.Sin(a) * shrink));
            }
        }
        int tipIndex = verts.Count;
        verts.Add(root + dir * (length * 1.15f) + dorsal * (tKnuckle - tRoot));

        // 绕序必须让法线朝外：right = cross(dorsal, dir) 是左手系，所以这一段跟 Digit() 的
        // 顺序正好相反。写反了整只手掌会被渲染成「从里往外看」——只剩环境光，
        // 一块灰蓝色平板贴在手指根上，体积全丢（用户看到的「扁平的手」就是这个）。
        int total = rings + capRings;
        for (int i = 0; i < total - 1; i++)
            for (int j = 0; j < sides; j++)
            {
                int a = i * sides + j, b = i * sides + (j + 1) % sides;
                tris.Add(a); tris.Add(b); tris.Add(a + sides);
                tris.Add(b); tris.Add(b + sides); tris.Add(a + sides);
            }
        int last = (total - 1) * sides;
        for (int j = 0; j < sides; j++)
        {
            tris.Add(tipIndex); tris.Add(last + (j + 1) % sides); tris.Add(last + j);
        }
        // 腕端封口：掌根埋在腕里，正常看不见，但转视角时能看进空心的手掌内部。
        int rootIndex = verts.Count;
        verts.Add(root);
        for (int j = 0; j < sides; j++)
        {
            tris.Add(rootIndex); tris.Add((j + 1) % sides); tris.Add(j);
        }

        var mesh = new Mesh { name = name };
        mesh.SetVertices(verts); mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        owned.Add(mesh);
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        return go.transform;
    }

    /// <summary>
    /// 一整只手：手掌放样 + 四根手指（指节鼓包 / 两道折痕 / 指甲）+ 两节拇指 + 拇指指甲。
    /// 所有尺寸都由「腕半宽 wristHalf」换算，比例按成年人手：掌长 ≈ 1.72×腕宽，
    /// 中指 ≈ 1.46×腕宽，指根处掌宽 ≈ 1.52×腕宽。照这个走，手才不会缩成一把扇子。
    /// </summary>
    public static void Hand(Transform parent, Material skin, Material nail, Material crease,
        Vector3 wrist, Vector3 forward, Vector3 dorsal, float wristHalf, Vector3 viewer, List<Object> owned)
    {
        forward = forward.normalized;
        dorsal = (dorsal - forward * Vector3.Dot(dorsal, forward)).normalized;
        // 拇指放在朝向镜头的那一侧：手背朝上时左右手看起来一样，
        // 但拇指要是长在背面，整个拇指就被手掌挡没了，白做。
        Vector3 side = Vector3.Cross(dorsal, forward).normalized;
        if (Vector3.Dot(side, viewer - wrist) < 0f) side = -side;

        float b = wristHalf * 2f;                                   // 腕宽
        // 掌型统一成第二关（8 字关）的绝对尺寸：掌宽 0.0932m、掌长 0.084m、
        // 指根半厚 0.0148m。第一关腕宽 b = Skin(腕端)*0.97*2 ≈ 0.0902m，
        // 所以换算系数是 b/0.0902。腕口特意加厚到 0.50b：前臂腕端半径 ≈ 0.52b，
        // 腕口跟它齐平，掌背才盖得住前臂那个圆头（0.38b 时圆头高出掌背 1 cm，像断口）。
        // 掌长按真人比例（≈1.72×腕宽）。上一版缩到 0.931b 后，为了包住前臂又把掌根
        // 加厚到 0.52b，掌背从腕到指根坡度太陡，侧面看就是一块竖起的三角板。
        float palmLen = b * 1.72f;
        // 掌厚：腕口是圆的（半厚 0.38b，跟腕径差不多），往指根收到 0.15b（≈指径），
        // 手背才是从腕往指根「斜下去」的一块楔，而且指根处和手指粗细接得上。
        // 腕口必须比前臂末端圆头粗，才能把那个球包住。第一关前臂腕端半径 = Skin(-len/2)
        // = radius*0.62*0.90 ≈ 0.0419m；wristHalf = 该值*0.97 ≈ 0.0406m，b≈0.0813m。
        // 原来 wRoot=wristHalf、tRoot=0.38b（0.0309m）都小于前臂圆头，手掌缩到第二关尺寸后
        // 圆头就整个露出来，像手腕上粘了个球。现在掌根放大到 1.08×腕半宽 / 0.52b，
        // 前后都盖得住；往指根仍收到 0.164b，手掌是腕厚指薄的楔形，符合真手。
        float wRoot = wristHalf, tRoot = b * 0.500f;
        float wKnuckle = b * 0.720f, tKnuckle = b * 0.150f;

        // 掌根往腕里埋一点，和前臂的圆头咬合，不留缝
        Vector3 palmRoot = wrist - forward * (b * 0.220f);
        Palm(parent, skin, "手掌", palmRoot, forward, dorsal, palmLen,
            wRoot, tRoot, wKnuckle, tKnuckle, b * 0.250f, owned);

        // 指根落在「指根处截面的中心」上：这里的半厚 0.150b 和指径 0.139b 差不多，
        // 手背的斜面就顺势接到手指背面，不会在指根压出一道台阶（原来掌端比手指厚得多，
        // 四根手指像从一块搁板底下伸出来）。中心线要跟着截面一起下沉，否则指根会跑到手背顶棱上。
        Vector3 knuckle = palmRoot + forward * (palmLen * 0.920f) - dorsal * (tRoot - tKnuckle);

        // 食指 / 中指 / 无名指 / 小指。指径故意比真人细一点：真人指根是并拢的，
        // 这个尺度下并拢就糊成一坨，留出一指宽的缝才数得清是四根。
        // 四指直接取第二关的绝对尺寸再折算成 b（b≈0.0823m），两关指宽/间距/长度就一样了。
        // 第二关 len={0.068,0.078,0.073,0.056} rad={0.0097,0.0100,0.0096,0.0083}
        //        lat={0.0312,0.0104,-0.0104,-0.0304}
        float[] len = { 1.300f, 1.420f, 1.350f, 1.060f };
        float[] rad = { 0.147f, 0.152f, 0.145f, 0.127f };
        float[] lat = { 0.5175f, 0.1725f, -0.1725f, -0.5175f };     // 食指靠拇指
        const float curl = 0.045f;

        for (int i = 0; i < 4; i++)
        {
            Vector3 start = knuckle + side * (lat[i] * b);
            float flen = len[i] * b, frad = rad[i] * b;
            // 指尖略微外张：真手指不是四根平行棍，指缝是往指尖才张开的
            Vector3 dir = (forward + side * (lat[i] * 0.16f)).normalized;

            Vector3 bnd = -dorsal - dir * Vector3.Dot(-dorsal, dir);
            bnd = bnd.sqrMagnitude < 1e-8f ? -dorsal : bnd.normalized;
            Vector3 At(float t) => start + dir * (flen * t) + bnd * (curl * flen * t * t);
            Vector3 Tan(float t) => (dir + bnd * (2f * curl * t)).normalized;

            Digit(parent, skin, "手指" + i, start, dir, -dorsal, flen, frad, frad * 0.880f, curl, 0.075f, owned);
            // 掌指关节不再另外加椭球：那颗球要么在指根上露成「小豌豆」，要么埋深了从掌背
            // 缝里钻出一线白棱。掌端本来就有厚度（半厚 0.15b ≈ 指径），加上手指自己的
            // 指节鼓包，够交代关节位置了。

            // 指甲贴在末节背面：甲片要落在「指轴圆柱面」上，所以中心给的是轴上的点，
            // 半径按 t 处的实际指径算，甲缘才不会翘出皮肤。
            const float nailT = 0.790f;
            float nailR = Mathf.Lerp(frad, frad * 0.880f, nailT);
            Nail(parent, nail, "指甲" + i, At(nailT), dorsal, Tan(nailT),
                nailR * 1.16f, nailR * 1.34f, nailR, owned);

            // 两道指节折痕：半径要含上 Digit 里 ×1.075 的指节鼓包，否则会埋进皮肤里
            for (int k = 0; k < 2; k++)
            {
                float t = k == 0 ? 0.315f : 0.645f;
                float rr = Mathf.Lerp(frad, frad * 0.880f, t) * 1.075f * 1.010f;
                Crease(parent, crease, "指节痕" + i + "_" + k, At(t), Tan(t), dorsal, rr, b * 0.0072f, 62f, owned);
            }
        }

        // 拇指：从掌侧长出来（根埋进掌内，否则像粘在掌边的一根香肠），但掌骨段要斜着往前伸，
        // 只朝侧向伸的话整根会被手掌的轮廓吞掉，游戏视角里根本看不见拇指。
        // 拇指要「张」出去一点：原来根部埋在掌侧里面、方向又偏前，从斜上方看只剩一个小疙瘩。
        // 拇指露出来，整只手立刻就读成「手」而不是一块桨。
        // 拇指根扎进掌侧里面（不外露一个圆柱断面），再让大鱼际从掌边鼓出来把它裹住，
        // 这样拇指读起来是「从掌侧长出来的」，而不是掌边放着一根香肠。
        Vector3 tBase = palmRoot + forward * (palmLen * 0.280f) + side * (wRoot * 0.920f) - dorsal * (tRoot * 0.060f);
        Vector3 tDir = (side * 0.720f + forward * 0.550f + dorsal * 0.420f).normalized;
        float tLen1 = b * 0.400f, tLen2 = b * 0.500f;
        Digit(parent, skin, "拇指 · 掌骨", tBase, tDir, -dorsal, tLen1, b * 0.158f, b * 0.130f, 0.02f, 0.05f, owned);
        Vector3 tJoint = tBase + tDir * tLen1;
        Vector3 tDir2 = (tDir + forward * 0.46f - dorsal * 0.05f).normalized;
        Digit(parent, skin, "拇指 · 指节", tJoint, tDir2, -dorsal, tLen2, b * 0.130f, b * 0.100f, 0.04f, 0.06f, owned);
        // 大鱼际：把拇指根和掌侧连起来，不然拇指是「插」在掌上的，掌侧还会裂出一道缺口
        Thenar(parent, skin, "大鱼际", palmRoot + forward * (palmLen * 0.260f) + side * (wRoot * 0.960f)
            - dorsal * (tRoot * 0.460f), forward, side, dorsal, b * 0.260f, b * 0.200f, b * 0.440f);
        // 拇指指甲朝上偏外侧（拇指是立起来的，指甲不能朝着正上方）
        Vector3 tDorsal = (dorsal * 0.52f + side * 0.855f).normalized;
        Vector3 tTip = tJoint + tDir2 * (tLen2 * 0.845f);
        Nail(parent, nail, "拇指 · 指甲", tJoint + tDir2 * (tLen2 * 0.770f), tDorsal, tDir2,
            b * 0.100f, b * 0.118f, b * 0.104f, owned);
    }

    /// <summary>大鱼际 / 小鱼际这类肉垫：一个贴着掌侧的椭球，用来把拇指根和手掌连成一体。</summary>
    static void Thenar(Transform parent, Material mat, string name, Vector3 pos, Vector3 forward, Vector3 side,
        Vector3 dorsal, float w, float t, float l)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = name;
        go.transform.SetParent(parent, false);
        Object.Destroy(go.GetComponent<Collider>());
        go.GetComponent<Renderer>().sharedMaterial = mat;
        go.transform.position = pos;
        go.transform.rotation = Quaternion.LookRotation(forward, dorsal);
        go.transform.localScale = new Vector3(w, t, l);
    }

    static float Bump(float t, float center, float width)
    {
        float d = (t - center) / width;
        return Mathf.Exp(-d * d);
    }
}
