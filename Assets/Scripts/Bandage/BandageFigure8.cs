using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>
/// 第二关 · 手部 8 字包扎（对照《现场应急救护系列视频三：绷带 8 字包扎》）：
/// 先在腕部环形缠绕两圈，再把布条斜过手背绕到手指前，绕一圈后斜回腕背，
/// 反复即成 8 字，最后把带尾固定在腕部。
/// 布面直接长在「手背 + 手腕」的椭圆截面上，所以贴着皮肤走，不会翘边穿模。
/// </summary>
internal sealed class BandageFigure8 : IBandageLevel
{
    public enum Phase { Cover, Wind, Seal, Check, Complete }
    public Phase Stage { get; private set; }
    public bool Capturing { get { return held; } }
    public void ClearHint() { hintUntil = 0f; }
    public float Progress { get; private set; }
    public int Mistakes { get; private set; }

    const int Passes = 3, Samples = 132, Guide = 24, SpineSteps = 168, Sides = 56;
    // 轴向坐标：0 = 腕横纹，负值朝手肘（前臂），正值朝指尖。
    const float SMin = -0.175f, SMax = 0.120f;
    const float SW = 0.004f, SH = 0.086f;   // 腕圈 / 指根圈 的轴向位置
    const float DomeH = 0.0009f;

    // 手掌截面：半宽（拇指侧到小指侧）与半厚（手背到掌心）
    static readonly float[] RStation = { -0.175f, -0.120f, -0.065f, -0.022f, 0.002f, 0.030f, 0.062f, 0.094f, 0.120f };
    static readonly float[] RHalfW = { 0.0395f, 0.0382f, 0.0344f, 0.0330f, 0.0340f, 0.0424f, 0.0466f, 0.0466f, 0.0432f };
    static readonly float[] RHalfT = { 0.0362f, 0.0314f, 0.0266f, 0.0240f, 0.0240f, 0.0230f, 0.0218f, 0.0196f, 0.0148f };

    readonly GameObject root, hud;
    readonly Camera cam;
    readonly Vector3 hd, dn, sd, wrist;     // 手轴（腕→指尖）/ 手背法线 / 掌宽方向
    readonly float width, thick, ground;
    Vector3[] spine, spineT, spineN, spineB;
    float[] spineRX, spineRY;
    float spineStep;
    readonly Vector3[] surface, normals, path;
    readonly float[] rowS, rowTheta, rowLift;
    readonly Vector2[] screen;
    readonly List<Object> owned = new List<Object>();
    readonly Mesh ribbon;
    readonly Transform seal, pad;
    readonly BandageRollModel roll;
    // 屏幕空间的手势点：镜头一动就要重投影，所以不能是 readonly
    Vector3 woundScreen, tipScreen;
    Vector3 frameFocus;                                  // 进关卡时定下的取景中心
    Vector3 lastCamPos; Quaternion lastCamRot; float lastFov;
    float grabRadius = 40f;                              // 抓取半径（像素），按屏幕短边放大
    readonly Text title, sub, action, counter, target, retry, back, hall, orbitHint;
    readonly RectTransform knob, knobCore, bar;
    readonly RectTransform[] guide = new RectTransform[Guide];
    readonly Color ink = new Color(0.075f, 0.14f, 0.19f, 0.96f), mint = new Color(0.46f, 0.96f, 0.79f);
    readonly float[] acrossCols = { -0.5f, -0.485f, -0.46f, -0.425f, -0.38f, -0.32f, -0.24f, -0.12f, 0f, 0.12f, 0.24f, 0.32f, 0.38f, 0.425f, 0.46f, 0.485f, 0.5f };
    Vector3[] verts, vertNormals;
    Vector2[] uv;
    int[] indices;
    int cursor, command, drawn = -1, lastStage = -1, lastMistakes = -1, lastTurn = -1;
    bool held, warned, rolling, rollFacing;
    float hintUntil;
    Vector2 down;

    public BandageFigure8(Transform parent, Camera camera, Vector3 center, Vector3 axis, float groundY,
        float w, float thickness, Font font)
    {
        cam = camera;
        width = Mathf.Clamp(w, 0.030f, 0.046f);
        thick = Mathf.Clamp(thickness, 0.001f, 0.0035f);
        ground = groundY;
        hd = Vector3.ProjectOnPlane(axis, Vector3.up).normalized;
        if (hd.sqrMagnitude < 0.1f) hd = Vector3.forward;
        dn = Vector3.up;                       // 手背朝上，掌心压在桌面上
        sd = Vector3.Cross(hd, dn).normalized; // 掌宽方向
        wrist = new Vector3(center.x, groundY + 0.0262f, center.z) + hd * 0.030f;

        root = new GameObject("关卡 · 手部 8 字包扎"); root.transform.SetParent(parent, true);
        Material Mat(Color c, string name)
        {
            bool srp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null;
            Shader s = Shader.Find(srp ? "Universal Render Pipeline/Lit" : "Standard") ?? Shader.Find("Standard");
            var m = new Material(s) { name = name }; m.color = c;
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.14f);
            owned.Add(m); return m;
        }
        var cloth = Mat(new Color(0.99f, 0.97f, 0.91f), "棉布 · 红蓝织边"); cloth.mainTexture = BandageHud.Cloth;
        var skin = Mat(new Color(0.86f, 0.67f, 0.56f), "训练模型 · 肤色");
        if (skin.HasProperty("_Smoothness")) skin.SetFloat("_Smoothness", 0.22f);
        // 折痕只是「关节的一道浅浅的暗影」，不能画成线：颜色比皮肤只暗一点点，
        // 高光跟皮肤接近，扁平的一条才不会在侧光下变成一道深色刻痕。
        var crease = Mat(new Color(0.795f, 0.612f, 0.510f), "指节折痕");
        if (crease.HasProperty("_Smoothness")) crease.SetFloat("_Smoothness", 0.16f);
        var nail = Mat(new Color(0.928f, 0.792f, 0.723f), "指甲");
        if (nail.HasProperty("_Smoothness")) nail.SetFloat("_Smoothness", 0.52f);

        BuildSpine();
        BuildHandMesh(skin);
        BuildFingers(skin, nail, crease);
        var gauzeMat = Mat(new Color(0.975f, 0.965f, 0.925f), "敷料 · 纱布");
        gauzeMat.mainTexture = BandageHud.Gauze;
        var edgeMat = Mat(new Color(0.90f, 0.885f, 0.84f), "敷料 · 包边");
        edgeMat.mainTexture = BandageHud.Gauze;
        pad = BuildDressing(gauzeMat, edgeMat, Mat(new Color(0.63f, 0.19f, 0.17f), "伤口"));

        // 镜头：斜俯视（不是顺着手指往下看），手背和拇指都能看清，8 字交叉也正好在画面中间。
        // 取景中心往下压一点：整只手在画面里抬高，腕部往下那段缠绕不会被底部操作条压住。
        frameFocus = wrist + hd * 0.050f - dn * 0.016f + sd * 0.006f;
        Vector3 focus = frameFocus;
        Vector3 eye = (dn * 0.82f - hd * 0.50f + sd * 0.30f).normalized;
        // 距离稍微退一点，抬高之后指尖不会顶到顶部提示条
        cam.transform.position = focus + eye * 0.352f;
        cam.transform.rotation = Quaternion.LookRotation(focus - cam.transform.position, Vector3.up);
        RememberCam();

        Vector3 wn;
        woundScreen = cam.WorldToScreenPoint(SurfaceAt(0.048f, 0f, out wn) + wn * 0.002f);
        tipScreen = cam.WorldToScreenPoint(FingerTip());

        int n = Passes * Samples;
        surface = new Vector3[n]; normals = new Vector3[n]; path = new Vector3[n];
        rowS = new float[n]; rowTheta = new float[n]; rowLift = new float[n]; screen = new Vector2[n];
        BuildPath();

        ribbon = new Mesh() { name = "8 字布带" }; ribbon.MarkDynamic(); owned.Add(ribbon);
        var strip = new GameObject("绷带 · 连续织边"); strip.transform.SetParent(root.transform, false);
        strip.AddComponent<MeshFilter>().sharedMesh = ribbon; strip.AddComponent<MeshRenderer>().sharedMaterial = cloth;
        BuildBandMesh();
        roll = new BandageRollModel(root.transform, "手持布卷", new Color(0.99f, 0.975f, 0.94f));
        var tapeMat = Mat(new Color(0.94f, 0.90f, 0.79f), "固定胶带");
        tapeMat.mainTexture = BandageHud.Tape;
        seal = BuildTape(tapeMat);

        hud = BandageHud.Canvas("8 字包扎界面", 76);
        title = BandageHud.Label(BandageHud.Box(hud.transform, "标题", ink), font, "包扎挑战  /  手部 8 字包扎", TextAnchor.MiddleLeft);
        sub = BandageHud.Label(BandageHud.Box(hud.transform, "进度", ink), font, "", TextAnchor.MiddleLeft);
        back = BandageHud.Label(BandageHud.Box(hud.transform, "选关", ink), font, "选关", TextAnchor.MiddleCenter);
        hall = BandageHud.Label(BandageHud.Box(hud.transform, "退出选关", ink), font, "退出选关", TextAnchor.MiddleCenter);
        retry = BandageHud.Label(BandageHud.Box(hud.transform, "重开", ink), font, "重新挑战", TextAnchor.MiddleCenter);
        action = BandageHud.Label(BandageHud.Box(hud.transform, "操作提示", ink), font, "", TextAnchor.MiddleCenter);
        counter = BandageHud.Label(BandageHud.Box(hud.transform, "圈数", ink), font, "", TextAnchor.MiddleRight);
        orbitHint = BandageHud.Label(BandageHud.Box(hud.transform, "视角提示", new Color(0.08f, 0.24f, 0.25f, 0.70f)), font, MobileAdapt.OrbitHint, TextAnchor.MiddleCenter);
        target = BandageHud.Label(BandageHud.Box(hud.transform, "定位标记", Color.clear), font, "◎", TextAnchor.MiddleCenter);
        target.color = mint;
        knob = BandageHud.Box(hud.transform, "布头", new Color(0.075f, 0.14f, 0.19f, 0.92f));
        knob.GetComponent<Image>().sprite = BandageHud.Ring;
        knobCore = BandageHud.Box(hud.transform, "布头芯", new Color(1f, 0.62f, 0.16f));
        bar = BandageHud.Box(hud.transform, "进度线", mint);
        for (int i = 0; i < Guide; i++)
            guide[i] = BandageHud.Box(hud.transform, "路线", new Color(0.42f, 0.95f, 0.83f, 0.55f));

        Reset();
    }

    // ── 手部骨架：前臂 → 腕 → 手掌，椭圆截面 ────────────────────────────────
    static void Radii(float s, out float rx, out float ry)
    {
        int i = 0;
        while (i < RStation.Length - 2 && s > RStation[i + 1]) i++;
        float t = Mathf.Clamp01((s - RStation[i]) / Mathf.Max(1e-5f, RStation[i + 1] - RStation[i]));
        t = Mathf.SmoothStep(0f, 1f, t);
        rx = Mathf.Lerp(RHalfW[i], RHalfW[i + 1], t);
        ry = Mathf.Lerp(RHalfT[i], RHalfT[i + 1], t);
    }

    void BuildSpine()
    {
        spine = new Vector3[SpineSteps]; spineT = new Vector3[SpineSteps];
        spineN = new Vector3[SpineSteps]; spineB = new Vector3[SpineSteps];
        spineRX = new float[SpineSteps]; spineRY = new float[SpineSteps];
        spineStep = (SMax - SMin) / (SpineSteps - 1f);
        for (int i = 0; i < SpineSteps; i++)
        {
            float s = SMin + spineStep * i;
            // 指根略往下垂一点，手背看上去有弧度，不是一块平板。
            float bend = -0.0075f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.030f, 0.120f, s));
            spine[i] = wrist + hd * s + dn * bend;
            Radii(s, out spineRX[i], out spineRY[i]);
        }
        for (int i = 0; i < SpineSteps; i++)
        {
            spineT[i] = (spine[Mathf.Min(i + 1, SpineSteps - 1)] - spine[Mathf.Max(i - 1, 0)]).normalized;
            Vector3 n = dn - spineT[i] * Vector3.Dot(dn, spineT[i]);
            if (n.sqrMagnitude < 0.02f) n = Vector3.ProjectOnPlane(Vector3.forward, spineT[i]);
            spineN[i] = n.normalized;
            spineB[i] = Vector3.Cross(spineT[i], spineN[i]).normalized;
        }
    }

    Vector3 FrameAt(float s, out Vector3 tan, out Vector3 N, out Vector3 B, out float rx, out float ry)
    {
        float f = Mathf.Clamp((s - SMin) / spineStep, 0f, SpineSteps - 1.001f);
        int i0 = Mathf.FloorToInt(f), i1 = Mathf.Min(i0 + 1, SpineSteps - 1);
        float t = f - i0;
        Vector3 c = Vector3.Lerp(spine[i0], spine[i1], t);
        tan = Vector3.Lerp(spineT[i0], spineT[i1], t).normalized;
        N = Vector3.Lerp(spineN[i0], spineN[i1], t);
        N = (N - tan * Vector3.Dot(N, tan)).normalized;
        B = Vector3.Cross(tan, N).normalized;
        rx = Mathf.Lerp(spineRX[i0], spineRX[i1], t);
        ry = Mathf.Lerp(spineRY[i0], spineRY[i1], t);
        return c;
    }

    /// <summary>手背表面点：θ = 0 在手背正中，θ = π 在掌心。</summary>
    Vector3 SurfaceAt(float s, float th, out Vector3 nrm)
    {
        Vector3 tan, N, B; float rx, ry;
        Vector3 c = FrameAt(s, out tan, out N, out B, out rx, out ry);
        float ct = Mathf.Cos(th), st = Mathf.Sin(th);
        nrm = (N * (ct / ry) + B * (st / rx)).normalized;
        return c + N * (ry * ct) + B * (rx * st);
    }

    void BuildHandMesh(Material skin)
    {
        const int capRings = 4;
        int rings = SpineSteps + capRings;
        var v = new Vector3[rings * Sides + 1];
        for (int i = 0; i < SpineSteps; i++)
        {
            float s = SMin + spineStep * i;
            for (int j = 0; j < Sides; j++)
            {
                Vector3 nrm;
                v[i * Sides + j] = SurfaceAt(s, j * Mathf.PI * 2f / Sides, out nrm);
            }
        }
        // 掌前端收成圆头。原来到 SMax 就直接断了，双面材质看起来像一截空管子。
        Vector3 tan0, N0, B0; float rx0, ry0;
        Vector3 cEnd = FrameAt(SMax, out tan0, out N0, out B0, out rx0, out ry0);
        const float capLen = 0.0075f;
        for (int k = 0; k < capRings; k++)
        {
            float u = (k + 1) / (float)capRings;
            float shrink = Mathf.Cos(u * Mathf.PI * 0.5f);
            Vector3 c = cEnd + tan0 * (capLen * Mathf.Sin(u * Mathf.PI * 0.5f));
            for (int j = 0; j < Sides; j++)
            {
                float th = j * Mathf.PI * 2f / Sides;
                v[(SpineSteps + k) * Sides + j] = c + N0 * (ry0 * Mathf.Cos(th) * shrink) + B0 * (rx0 * Mathf.Sin(th) * shrink);
            }
        }
        v[rings * Sides] = cEnd + tan0 * capLen;

        var ix = new List<int>((rings - 1) * Sides * 6 + Sides * 6);
        for (int i = 0; i < rings - 1; i++)
            for (int j = 0; j < Sides; j++)
            {
                int j1 = (j + 1) % Sides;
                int p = i * Sides + j, s = i * Sides + j1;
                ix.Add(p); ix.Add(s); ix.Add(p + Sides);
                ix.Add(s); ix.Add(s + Sides); ix.Add(p + Sides);
            }
        int last = (rings - 1) * Sides;
        for (int j = 0; j < Sides; j++)
        {
            ix.Add(rings * Sides); ix.Add(last + j); ix.Add(last + (j + 1) % Sides);
        }
        var mesh = new Mesh { name = "手腕与手掌" };
        mesh.SetVertices(v); mesh.SetTriangles(ix, 0);
        mesh.RecalculateNormals(); mesh.RecalculateBounds(); owned.Add(mesh);
        var go = new GameObject("前臂 + 手腕 + 手掌");
        go.transform.SetParent(root.transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = skin;

        Vector3 tan, N, B; float rx, ry;
        Vector3 c0 = FrameAt(SMin, out tan, out N, out B, out rx, out ry);
        Transform cap = Ball(c0 - tan * 0.002f, 1f, skin, "前臂断口");
        cap.rotation = Quaternion.LookRotation(tan, N);
        cap.localScale = new Vector3(rx * 2f, ry * 2f, 0.014f);
    }

    /// <summary>四指 + 拇指：锥形指节管 + 指节鼓包 + 折痕 + 指甲，指尖再顺着桌面垂下去一点。</summary>
    void BuildFingers(Material skin, Material nail, Material crease)
    {
        // 小指到食指（+sd 是拇指那侧）
        float[] len = { 0.068f, 0.078f, 0.073f, 0.056f };
        float[] rad = { 0.0097f, 0.0100f, 0.0096f, 0.0083f };
        float[] lat = { 0.0312f, 0.0104f, -0.0104f, -0.0304f };
        Vector3 curlDir = -dn;   // 向掌心那侧弯
        for (int i = 0; i < 4; i++)
        {
            Vector3 dir = (hd + sd * (lat[i] * 0.55f) - dn * 0.02f).normalized;
            Vector3 start = wrist + hd * 0.106f + sd * lat[i] - dn * 0.0055f;
            const float curl = 0.070f, knuckle = 0.075f;
            BandageHandArt.Digit(root.transform, skin, "手指" + i, start, dir, curlDir, len[i], rad[i], rad[i] * 0.80f, curl, knuckle, owned);
            // 指甲：中心挂在末节轴上（不能像贴纸一样浮在指尖上），半径取该处真实指径
            const float nailT = 0.790f;
            float r = Mathf.Lerp(rad[i], rad[i] * 0.80f, nailT);
            Vector3 pAxis = start + dir * (len[i] * nailT) + curlDir * (curl * len[i] * nailT * nailT);
            Vector3 nailDir = (dir + curlDir * (2f * curl * nailT)).normalized;
            BandageHandArt.Nail(root.transform, nail, "指甲" + i, pAxis, -curlDir, nailDir,
                r * 1.16f, r * 1.34f, r, owned);
            // 两道关节折痕，位置对着 Digit 里的鼓包（半径要把鼓包算进去，否则埋在皮里看不见）
            for (int k = 0; k < 2; k++)
            {
                float tk = k == 0 ? 0.30f : 0.63f;
                Vector3 pk = start + dir * (len[i] * tk) + curlDir * (curl * len[i] * tk * tk);
                Vector3 ak = (dir + curlDir * (2f * curl * tk)).normalized;
                float rk = Mathf.Lerp(rad[i], rad[i] * 0.80f, tk) * 1.075f;
                BandageHandArt.Crease(root.transform, crease, "指节折痕" + i + "_" + k, pk, ak, -curlDir,
                    rk * 1.0015f, 0.0011f, 48f, owned);
            }
            // 掌指关节不再放球（球不管多扁，轮廓上都是一颗蛋）。改成长在指根
            // 那一整条手背上的缓脊，见 BuildKnuckleRidge。
            if (i == 1) middleTip = start + dir * len[i] + curlDir * (curl * len[i]);
        }
        BuildKnuckleRidge(skin);

        // 大鱼际：拇指根那团肉，把拇指和手掌接上，掌侧轮廓才不是一条直边。
        Transform thenar = Shape(PrimitiveType.Sphere, "大鱼际", skin);
        thenar.position = wrist + hd * 0.042f + sd * 0.024f - dn * 0.002f;
        thenar.rotation = Quaternion.LookRotation(hd, dn);
        thenar.localScale = new Vector3(0.031f, 0.021f, 0.043f);

        // 拇指：两节，从掌侧根部斜着伸出去，指尖朝前。
        Vector3 tDir = (hd * 0.74f + sd * 0.64f - dn * 0.10f).normalized;
        Vector3 tBase = wrist + hd * 0.046f + sd * 0.030f - dn * 0.005f;
        BandageHandArt.Digit(root.transform, skin, "拇指 · 掌骨", tBase, tDir, curlDir, 0.038f, 0.0118f, 0.0104f, 0.02f, 0.03f, owned);
        Vector3 tJoint = tBase + tDir * 0.038f;
        Vector3 tDir2 = (tDir + hd * 0.30f - dn * 0.10f).normalized;
        BandageHandArt.Digit(root.transform, skin, "拇指 · 指节", tJoint, tDir2, curlDir, 0.032f, 0.0100f, 0.0082f, 0.03f, 0.05f, owned);
        Vector3 tTip = tJoint + tDir2 * 0.032f;
        Vector3 tDorsal = (dn * 0.72f + sd * 0.69f).normalized;
        BandageHandArt.Nail(root.transform, nail, "拇指指甲", tJoint + tDir2 * 0.0245f, tDorsal, tDir2,
            0.0100f, 0.0118f, 0.0087f, owned);
    }

    /// <summary>
    /// 掌指关节隆起：直接铺在「手背椭圆曲面」上的一整条缓脊，厚度从边缘 0 长到中间 2.4 mm，
    /// 所以边缘和皮肤严丝合缝，没有球的轮廓、也没有硬边——只是手背在指根那儿拱起来一点。
    /// </summary>
    void BuildKnuckleRidge(Material skin)
    {
        const int rs = 9, cs = 25;
        const float s0 = 0.078f, s1 = 0.118f, t0 = -1.10f, t1 = 1.10f;
        // 四根手指各自的指根角度：脊不是一条均匀的带子，而是四个缓峰连成的一片，
        // 侧看才有「指根一节一节」的感觉，正面仍是平的。
        float rxAt, ryAt;
        Radii(0.099f, out rxAt, out ryAt);
        var peaks = new float[4];
        for (int i = 0; i < 4; i++)
            peaks[i] = Mathf.Asin(Mathf.Clamp(new float[] { 0.0312f, 0.0104f, -0.0104f, -0.0304f }[i] * 1.05f
                / Mathf.Max(1e-4f, rxAt), -0.92f, 0.92f));
        var v = new Vector3[rs * cs];
        var tex = new Vector2[rs * cs];
        var ix = new int[(rs - 1) * (cs - 1) * 6];
        int q = 0;
        for (int i = 0; i < rs; i++)
        {
            float s = Mathf.Lerp(s0, s1, i / (rs - 1f));
            float hs = Mathf.Exp(-Mathf.Pow((s - 0.1005f) / 0.0112f, 2f));
            for (int j = 0; j < cs; j++)
            {
                float th = Mathf.Lerp(t0, t1, j / (cs - 1f));
                float bump = 0f;
                for (int k = 0; k < 4; k++)
                {
                    float d = (th - peaks[k]) / 0.22f;
                    bump = Mathf.Max(bump, Mathf.Exp(-d * d));
                }
                Vector3 nrm;
                v[i * cs + j] = SurfaceAt(s, th, out nrm) + nrm * (0.0029f * hs * bump + 0.00015f);
                tex[i * cs + j] = new Vector2(j / (cs - 1f), i / (rs - 1f));
            }
        }
        for (int i = 0; i < rs - 1; i++)
            for (int j = 0; j < cs - 1; j++)
            {
                int p = i * cs + j;
                ix[q++] = p; ix[q++] = p + 1; ix[q++] = p + cs;
                ix[q++] = p + 1; ix[q++] = p + cs + 1; ix[q++] = p + cs;
            }
        var mesh = new Mesh { name = "掌指关节隆起", vertices = v, uv = tex, triangles = ix };
        mesh.RecalculateNormals(); mesh.RecalculateBounds(); owned.Add(mesh);
        var go = new GameObject("掌指关节隆起");
        go.transform.SetParent(root.transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = skin;
    }

    Vector3 middleTip;
    Vector3 FingerTip() { return middleTip; }

    /// <summary>伤口 + 盖在上面的纱布敷料：都贴着椭圆手背铺，绷带再盖在外面。</summary>
    Transform BuildDressing(Material gauze, Material edge, Material wound)
    {
        // 层次要压在布带下面（布带最小抬升 0.6 mm），否则敷料会从布缝里扎出来。
        Patch("伤口", 0.038f, 0.058f, -0.46f, 0.46f, 0.00008f, wound);
        Patch("敷料边缘", 0.034f, 0.064f, -0.66f, 0.66f, 0.00022f, edge);
        return Patch("无菌敷料", 0.036f, 0.062f, -0.60f, 0.60f, 0.00036f, gauze).transform;
    }

    GameObject Patch(string name, float s0, float s1, float th0, float th1, float lift, Material mat)
    {
        const int rs = 7, cs = 7;
        var v = new Vector3[rs * cs];
        var tex = new Vector2[rs * cs];
        var ix = new int[(rs - 1) * (cs - 1) * 6];
        int q = 0;
        for (int i = 0; i < rs; i++)
        {
            float s = Mathf.Lerp(s0, s1, i / (rs - 1f));
            for (int j = 0; j < cs; j++)
            {
                float th = Mathf.Lerp(th0, th1, j / (cs - 1f));
                Vector3 nrm;
                v[i * cs + j] = SurfaceAt(s, th, out nrm) + nrm * lift;
                tex[i * cs + j] = new Vector2(j / (cs - 1f), i / (rs - 1f));
            }
        }
        for (int i = 0; i < rs - 1; i++)
            for (int j = 0; j < cs - 1; j++)
            {
                int p = i * cs + j;
                ix[q++] = p; ix[q++] = p + 1; ix[q++] = p + cs;
                ix[q++] = p + 1; ix[q++] = p + cs + 1; ix[q++] = p + cs;
            }
        var mesh = new Mesh { name = name, vertices = v, uv = tex, triangles = ix };
        mesh.RecalculateNormals(); mesh.RecalculateBounds(); owned.Add(mesh);
        var go = new GameObject(name);
        go.transform.SetParent(root.transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    /// <summary>固定胶带：贴着腕部表面绕一圈的窄条，把带尾粘住；不是悬空的方块。</summary>
    Transform BuildTape(Material mat)
    {
        int e = path.Length - 1;
        float s0 = rowS[e], th0 = rowTheta[e], lift = rowLift[e] + thick + 0.0002f;
        const int rs = 7, cs = 7;
        const float ds = 0.0055f, dt = 0.30f;
        var v = new Vector3[rs * cs];
        var tex = new Vector2[rs * cs];
        var ix = new int[(rs - 1) * (cs - 1) * 6];
        int q = 0;
        for (int i = 0; i < rs; i++)
        {
            float s = s0 + Mathf.Lerp(-ds, ds, i / (rs - 1f));
            for (int j = 0; j < cs; j++)
            {
                float th = th0 + Mathf.Lerp(-dt, dt, j / (cs - 1f));
                Vector3 nrm;
                v[i * cs + j] = SurfaceAt(s, th, out nrm) + nrm * lift;
                tex[i * cs + j] = new Vector2(i / (rs - 1f), j / (cs - 1f));
            }
        }
        for (int i = 0; i < rs - 1; i++)
            for (int j = 0; j < cs - 1; j++)
            {
                int p = i * cs + j;
                ix[q++] = p; ix[q++] = p + 1; ix[q++] = p + cs;
                ix[q++] = p + 1; ix[q++] = p + cs + 1; ix[q++] = p + cs;
            }
        var mesh = new Mesh { name = "固定胶带", vertices = v, uv = tex, triangles = ix };
        mesh.RecalculateNormals(); mesh.RecalculateBounds(); owned.Add(mesh);
        var go = new GameObject("固定胶带");
        go.transform.SetParent(root.transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        return go.transform;
    }

    // ── 布带路径：腕部两圈 → 「斜过手背 / 绕手指 / 斜回腕背 / 绕腕」反复 ─────
    // 每段都走半圈（π）：斜过手背的两段正好从手的一侧跨到另一侧，在背面交叉成 X。
    void BuildPath()
    {
        var ns = new List<Vector2>();   // x = 轴向位置 s，y = 绕手一周的角度
        const float Side = -Mathf.PI * 0.5f;   // 起头在手侧边，斜过手背时才能铺满整个背面
        float th = Side;
        ns.Add(new Vector2(SW - 0.017f, th));
        for (int t = 1; t <= 2; t++) { th += Mathf.PI * 2f; ns.Add(new Vector2(SW - 0.017f + t * 0.014f, th)); }
        for (int k = 0; k < Passes; k++)
        {
            float drift = 0.0045f * k;
            float sHi = SH - drift * 0.8f, sLo = SW + 0.004f + drift * 0.6f;
            th += Mathf.PI; ns.Add(new Vector2(sHi, th));   // 斜过手背：一侧跨到另一侧
            th += Mathf.PI; ns.Add(new Vector2(sHi, th));   // 绕手部前端半圈
            th += Mathf.PI; ns.Add(new Vector2(sLo, th));   // 斜回腕背（与上一道交叉成 X）
            th += Mathf.PI; ns.Add(new Vector2(sLo, th));   // 绕腕半圈，回到起手那一侧
        }
        th += Mathf.PI * 0.5f;
        ns.Add(new Vector2(SW + 0.011f, th));               // 带尾收在腕背

        int n = path.Length;
        float total = Mathf.Max(1e-4f, ns[ns.Count - 1].y);
        int seg = 1;
        for (int i = 0; i < n; i++)
        {
            float v = i / (n - 1f);
            float theta = total * v;
            while (seg < ns.Count - 1 && ns[seg].y < theta) seg++;
            Vector2 a = ns[seg - 1], b = ns[seg];
            float t = Mathf.Clamp01((theta - a.y) / Mathf.Max(1e-5f, b.y - a.y));
            rowS[i] = Mathf.Lerp(a.x, b.x, Mathf.SmoothStep(0f, 1f, t));
            rowTheta[i] = theta;
            rowLift[i] = 0.0006f + 0.00050f * Mathf.Min(7f, Mathf.Floor(8f * v));
        }

        // 折返点是硬拐角：对轴向位置做两次滑动平均，把拐角抹圆，布边才不会在指根堆成一团。
        var smooth = new float[n];
        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = 0; i < n; i++)
            {
                float sum = 0f;
                int cnt = 0;
                for (int k = -18; k <= 18; k++)
                {
                    int j = Mathf.Clamp(i + k, 0, n - 1);
                    sum += rowS[j]; cnt++;
                }
                smooth[i] = sum / cnt;
            }
            System.Array.Copy(smooth, rowS, n);
        }

        for (int i = 0; i < n; i++)
        {
            Vector3 nrm;
            surface[i] = SurfaceAt(rowS[i], rowTheta[i], out nrm);
            normals[i] = nrm;
            path[i] = surface[i] + nrm * (rowLift[i] + DomeH);
            screen[i] = cam.WorldToScreenPoint(path[i]);
        }
    }

    // ── 布带网格：带宽沿手背切向铺开，横截面微微鼓起，边缘贴着手背不起翘 ───
    void BuildBandMesh()
    {
        int rows = path.Length, cols = acrossCols.Length;
        verts = new Vector3[rows * cols]; vertNormals = new Vector3[rows * cols]; uv = new Vector2[rows * cols];
        indices = new int[(rows - 1) * (cols - 1) * 6];
        float along = 0f;
        for (int i = 0; i < rows; i++)
        {
            if (i > 0) along += (surface[i] - surface[i - 1]).magnitude;
            Vector3 tan3 = path[Mathf.Min(i + 1, rows - 1)] - path[Mathf.Max(i - 1, 0)];
            if (tan3.sqrMagnitude < 1e-12f) tan3 = hd;
            tan3.Normalize();
            Vector3 nrm = normals[i];
            Vector3 across = Vector3.Cross(tan3, nrm);
            if (across.sqrMagnitude < 1e-10f) across = sd;
            across.Normalize();

            Vector3 t0, N0, B0; float rx0, ry0;
            FrameAt(rowS[i], out t0, out N0, out B0, out rx0, out ry0);
            float th = rowTheta[i];
            // dP/dθ：椭圆上一点的切向，用来把「带宽」换算成角度增量
            Vector3 dP = N0 * (-ry0 * Mathf.Sin(th)) + B0 * (rx0 * Mathf.Cos(th));
            float arc = Mathf.Max(1e-5f, dP.magnitude);
            Vector3 circDir = dP / arc;
            float ds = Vector3.Dot(across, t0);
            float dth = Vector3.Dot(across, circDir) / arc;
            float lift = rowLift[i];
            for (int j = 0; j < cols; j++)
            {
                float a = acrossCols[j];
                float s2 = Mathf.Clamp(rowS[i] + ds * a * width, SMin + 0.004f, SMax - 0.004f);
                float th2 = th + dth * a * width;
                Vector3 n2;
                Vector3 p = SurfaceAt(s2, th2, out n2);
                float dome = DomeH * Mathf.Cos(a * Mathf.PI);
                int k = i * cols + j;
                verts[k] = p + n2 * (lift + dome);
                Vector3 slopeDir = Vector3.Cross(tan3, n2);
                if (slopeDir.sqrMagnitude < 1e-10f) slopeDir = sd;
                slopeDir.Normalize();
                float slope = DomeH * Mathf.PI * Mathf.Sin(a * Mathf.PI) / Mathf.Max(1e-4f, width);
                vertNormals[k] = (n2 - slopeDir * slope).normalized;
                uv[k] = new Vector2(a + 0.5f, along / width);
            }
        }
        int w = 0;
        for (int i = 0; i < rows - 1; i++)
            for (int j = 0; j < cols - 1; j++)
            {
                int p = i * cols + j;
                indices[w++] = p; indices[w++] = p + 1; indices[w++] = p + cols;
                indices[w++] = p + 1; indices[w++] = p + cols + 1; indices[w++] = p + cols;
            }
        ribbon.SetVertices(verts); ribbon.SetNormals(vertNormals); ribbon.SetUVs(0, uv);
        ribbon.SetIndices(indices, 0, indices.Length, MeshTopology.Triangles, 0);
        ribbon.RecalculateBounds();
    }

    Transform Ball(Vector3 p, float r, Material mat, string name)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = name; go.transform.SetParent(root.transform, false);
        Object.Destroy(go.GetComponent<Collider>());
        go.GetComponent<Renderer>().sharedMaterial = mat;
        go.transform.position = p; go.transform.localScale = Vector3.one * (r * 2f);
        return go.transform;
    }

    Transform Shape(PrimitiveType type, string name, Material mat)
    {
        var go = GameObject.CreatePrimitive(type); go.name = name; go.transform.SetParent(root.transform, false);
        Object.Destroy(go.GetComponent<Collider>());
        go.GetComponent<Renderer>().sharedMaterial = mat; return go.transform;
    }

    // ── 画面 ────────────────────────────────────────────────────────────────
    void DrawBand()
    {
        int rows = Mathf.Clamp(Mathf.RoundToInt(Progress * (path.Length - 1)) + 1, 2, path.Length);
        if (drawn != rows)
        {
            drawn = rows;
            int cols = acrossCols.Length;
            ribbon.SetIndices(indices, 0, (rows - 1) * (cols - 1) * 6, MeshTopology.Triangles, 0);
        }
        PlaceRoll(rows);
    }

    void PlaceRoll(int rows)
    {
        int i = rows - 1;
        Vector3 tan = path[i] - path[Mathf.Max(0, i - 3)];
        if (tan.sqrMagnitude < 1e-8f) tan = hd; tan.Normalize();
        float rr = width * Mathf.Lerp(0.55f, 0.22f, Progress);
        // 布卷必须骑在布条的「末端那一点」上：位置、法线都跟着布条真实绕到的角度走。
        // 原来位置一直按手背 θ=0 算，只把朝向用了真实法线，缠到后半段布卷就浮在手掌中间、甚至立起来。
        // 也不能在末端绕到背面时把布卷推回 θ=0：那一侧的判定要用归一化方向，
        // 用未归一化的相机向量时点积恒小于阈值，布卷就被永远钉在手背正上方、不跟着布头绕。
        Vector3 n = normals[i];
        Vector3 rest = path[i] + n * (rr + thick * 0.4f);
        // 布卷半径比腕底离桌面的高度还大，绕到手掌 / 腕的下缘时直接跟过去会扎进桌面：
        // 这一段让它落到桌面上、贴着手的近侧，而不是跟着布头沉到桌子底下。
        float floorY = ground + rr;
        if (rest.y < floorY)
        {
            Vector3 flat = Vector3.ProjectOnPlane(cam.transform.position - path[i], Vector3.up);
            if (flat.sqrMagnitude < 1e-6f) flat = sd;
            flat.Normalize();
            Vector3 t0, N0, B0; float rx0, ry0;
            Vector3 c = FrameAt(rowS[i], out t0, out N0, out B0, out rx0, out ry0);
            Vector3 beside = c + flat * (rx0 + rr * 0.9f);
            beside.y = floorY;
            rest = Vector3.Lerp(rest, beside, Mathf.Clamp01((floorY - rest.y) / (rr * 1.2f)));
            rest.y = floorY;
        }
        // 卷轴垂直于布条走向、贴着布面，才是真实布卷被拉着绕的样子。
        Vector3 axis = Vector3.Cross(n, tan);
        if (axis.sqrMagnitude < 1e-8f) axis = sd;
        axis.Normalize();
        roll.Pose(rest, axis, rr, width * 0.94f);
        rollFacing = Vector3.Dot(n, (cam.transform.position - rest).normalized) > 0.02f;
        roll.Visible(Stage == Phase.Cover || Stage == Phase.Wind);
        seal.gameObject.SetActive(Stage == Phase.Check || Stage == Phase.Complete);
    }

    // ── 交互 ────────────────────────────────────────────────────────────────
    public void CancelPointer() { held = false; rolling = false; warned = false; command = 0; }
    void Warn(string msg) { if (!warned) { Mistakes++; warned = true; } action.text = msg; hintUntil = Time.unscaledTime + 1.3f; }
    /// <summary>只提示、不计失误。「这一下没点到东西」不算操作错误——尤其现在拖空白处是转视角。</summary>
    void Hint(string msg) { action.text = msg; hintUntil = Time.unscaledTime + 1.3f; }
    void Reset()
    {
        Stage = Phase.Cover; cursor = 20; Progress = cursor / (path.Length - 1f);
        Mistakes = 0; drawn = -1; hintUntil = 0; CancelPointer();
        DrawBand(); Layout();
    }

    public bool Input(BandagePointer.State s)
    {
        Layout();
        if (s.canceled) { CancelPointer(); return false; }
        bool hitRetry = BandageHud.Inside(retry, s.position), hitBack = BandageHud.Inside(back, s.position), hitHall = BandageHud.Inside(hall, s.position);
        if (s.pressed)
        {
            command = hitRetry ? 2 : hitBack ? 3 : hitHall ? 4 : 0;
            held = false; rolling = false; warned = false; down = s.position;
            if (command == 0)
            {
                if (Stage == Phase.Cover)
                {
                    held = Vector2.Distance(s.position, woundScreen) <= grabRadius * 1.15f;
                    if (!held) Hint("先点一下手背上的敷料，把伤口盖住");
                }
                else if (Stage == Phase.Wind)
                {
                    bool onHead = Vector2.Distance(s.position, screen[cursor]) <= grabRadius;
                    // 布卷本身也能抓：它就在布头这一端，按住它拖着绕，比非要点中橙色布头自然。
                    bool onRoll = rollFacing && roll.Covers(s.position, cam, 6f);
                    rolling = onRoll && !onHead;
                    held = onHead || onRoll;
                    if (!held) Hint("按住橙色布头或布卷，先在腕部绕两圈，再斜过手背");
                }
                else if (Stage == Phase.Seal)
                {
                    held = Vector2.Distance(s.position, screen[path.Length - 1]) <= grabRadius;
                    if (!held) Hint("点按带尾的标记，把带尾固定在腕部");
                }
                else if (Stage == Phase.Check)
                {
                    held = Vector2.Distance(s.position, tipScreen) <= grabRadius * 1.15f;
                    if (!held) Hint("点按指尖，检查末梢血运");
                }
            }
        }
        if (command != 0)
        {
            if (s.released)
            {
                int c = command; CancelPointer();
                if (c == 2 && hitRetry) Reset();
                if (c == 3 && hitBack) return true;
                if (c == 4 && hitHall) LevelExit.ToLevelSelect();
            }
            return false;
        }
        if (held && (s.held || s.released))
        {
            if (Stage == Phase.Cover && s.released) { Stage = Phase.Wind; held = false; Layout(); }
            // 按下那一帧手指还在布卷上（离布条中线差一个卷半径），先不判定跟没跟丢。
            else if (Stage == Phase.Wind) { if (!s.pressed) Trace(s.position); }
            else if (Stage == Phase.Seal && s.released && Vector2.Distance(s.position, screen[path.Length - 1]) <= grabRadius * 1.1f)
            { Stage = Phase.Check; held = false; DrawBand(); }
            else if (Stage == Phase.Check && s.released) { Stage = Phase.Complete; held = false; DrawBand(); }
        }
        if (s.released) { held = false; rolling = false; }
        Layout();
        return false;
    }

    /// <summary>沿路径往前走：只认当前段附近的点，绕到手背另一侧时不会跳到别的圈上。</summary>
    void Trace(Vector2 p)
    {
        int lo = Mathf.Max(0, cursor - 6), hi = Mathf.Min(path.Length - 1, cursor + (rolling ? 30 : 18)), best = cursor;
        float bd = float.MaxValue;
        for (int i = lo; i <= hi; i++)
        {
            float d = (screen[i] - p).sqrMagnitude;
            if (d < bd) { bd = d; best = i; }
        }
        // 抓着布卷时手指在布卷上，离布条中线天然差一个卷半径，判定放宽。
        if (Mathf.Sqrt(bd) > (rolling ? 76f : 44f)) { held = false; rolling = false; Warn("跟丢布条了，按住橙色布头接着绕"); return; }
        if (best <= cursor) return;
        cursor = best;
        Progress = cursor / (float)(path.Length - 1);
        if (Progress >= 0.999f) { cursor = path.Length - 1; Progress = 1f; Stage = Phase.Seal; held = false; rolling = false; }
        DrawBand();
    }

    static readonly string[] Instructions =
    {
        "先用无菌敷料盖住伤口 · 点一下手背上的敷料",
        "按住橙色布头，先在腕部环形绕两圈，再斜过手背绕到手指前 · 反复成 8 字",
        "点按带尾的标记，把带尾固定在腕部",
        "点按指尖，检查末梢血运（甲床 2 秒内恢复红润）",
        "手部 8 字包扎完成 · 可以重新挑战，或回到选关"
    };
    static readonly string[] Stages = { "01  覆盖敷料", "02  绕 8 字", "03  固定带尾", "04  检查血运", "05  完成" };

    /// <summary>取景中心：进关卡时镜头瞄的就是这里，宿主接手转视角要接着它算。</summary>
    public Vector3 Focus { get { return frameFocus; } }

    void RememberCam()
    {
        lastCamPos = cam.transform.position;
        lastCamRot = cam.transform.rotation;
        lastFov = cam.fieldOfView;
    }

    /// <summary>
    /// 镜头动过就重投影。手背上的路线点、橙色布头、指尖这些都在屏幕空间做命中判定，
    /// 不跟着重算的话一转视角，圆点就留在原地、和手脱开。
    /// </summary>
    void SyncCamera()
    {
        if (cam == null) return;
        Transform t = cam.transform;
        if ((t.position - lastCamPos).sqrMagnitude < 1e-10f
            && Quaternion.Angle(t.rotation, lastCamRot) < 0.02f
            && Mathf.Abs(cam.fieldOfView - lastFov) < 0.01f) return;
        RememberCam();
        Project();
    }

    void Project()
    {
        Vector3 wn;
        woundScreen = cam.WorldToScreenPoint(SurfaceAt(0.048f, 0f, out wn) + wn * 0.002f);
        tipScreen = cam.WorldToScreenPoint(FingerTip());
        for (int i = 0; i < path.Length; i++) screen[i] = cam.WorldToScreenPoint(path[i]);
    }

    void Layout()
    {
        SyncCamera();
        float w = Screen.width, h = Screen.height, u = Mathf.Min(w / 860f, h / 460f), pad = 12 * u, bh = 35 * u;
        // 排版直接避开安全区：刘海、圆角、手势条占掉的那几像素不算可用边距
        float left = pad + MobileAdapt.InsetLeft, right = w - pad - MobileAdapt.InsetRight;
        float bottom = pad + MobileAdapt.InsetBottom, top = h - pad - MobileAdapt.InsetTop;
        float row = top - bh / 2;
        // 命中半径按屏幕短边放大：手机 1080p 上 40px 只有一个指甲盖大，按不准
        grabRadius = Mathf.Max(40f, Mathf.Min(w, h) * 0.055f);
        BandageHud.Fit(title, left + 146 * u, row, 292 * u, bh, 17 * u);
        BandageHud.Fit(hall, right - 48 * u, row, 96 * u, bh, 14 * u);
        BandageHud.Fit(back, right - 144 * u, row, 84 * u, bh, 14 * u);
        BandageHud.Fit(retry, right - 240 * u, row, 92 * u, bh, 14 * u);
        // 视角提示夹在标题和「重新挑战」之间居中：窄屏或有刘海时不会和标题叠在一起
        float titleRight = left + 292 * u, retryLeft = right - 286 * u;
        BandageHud.Fit(orbitHint, (titleRight + retryLeft) * 0.5f, row,
            Mathf.Max(70f, Mathf.Min(250 * u, retryLeft - titleRight - 10 * u)), bh, 13 * u);
        BandageHud.Fit(action, (left + right) * 0.5f, bottom + bh / 2, right - left, bh, 16 * u);
        BandageHud.Fit(sub, left + 59 * u, bottom + bh + 18 * u, 118 * u, 28 * u, 14 * u);
        BandageHud.Fit(counter, right - 116 * u, bottom + bh + 18 * u, 232 * u, 28 * u, 14 * u);

        int turn = Mathf.Clamp(Mathf.FloorToInt(Progress * Passes) + 1, 1, Passes);
        if (lastStage != (int)Stage || lastMistakes != Mistakes || lastTurn != turn)
        {
            sub.text = Stages[(int)Stage];
            counter.text = Stage == Phase.Complete
                ? "通关  ·  " + Mathf.Max(0, 100 - 5 * Mistakes) + " 分"
                : Stage == Phase.Wind
                    ? "第  " + turn + " / " + Passes + " 圈     失误  " + Mistakes
                    : "失误  " + Mistakes;
            lastStage = (int)Stage; lastMistakes = Mistakes; lastTurn = turn;
        }
        if (Time.unscaledTime >= hintUntil) action.text = Instructions[(int)Stage];

        float progress = Stage == Phase.Complete ? 1f : Progress;
        BandageHud.Place(bar, new Vector2(left + (right - left) * progress / 2, bottom + bh + 1 * u), (right - left) * progress, 2 * u);

        bool wind = Stage == Phase.Wind;
        knob.gameObject.SetActive(wind);
        knobCore.gameObject.SetActive(wind);
        target.transform.parent.gameObject.SetActive(!wind && Stage != Phase.Complete);
        if (wind)
        {
            BandageHud.Place(knob, screen[cursor], 26 * u, 26 * u);
            BandageHud.Place(knobCore, screen[cursor], 9 * u, 9 * u);
            for (int i = 0; i < Guide; i++)
            {
                int idx = cursor + (i + 1) * 2;
                bool on = idx < path.Length;
                guide[i].gameObject.SetActive(on);
                if (!on) continue;
                float fade = 1f - i / (float)Guide;
                guide[i].GetComponent<Image>().color = new Color(0.42f, 0.95f, 0.83f, 0.28f + 0.38f * fade);
                float size = 3.4f + 2.6f * fade;
                BandageHud.Place(guide[i], screen[idx], size * u, size * u);
            }
        }
        else
        {
            for (int i = 0; i < Guide; i++) guide[i].gameObject.SetActive(false);
            Vector2 p = Stage == Phase.Cover ? woundScreen
                : Stage == Phase.Check ? tipScreen
                : screen[path.Length - 1];
            BandageHud.Fit(target, p.x, p.y, 32 * u, 32 * u, 21 * u);
            target.text = "◎";
        }
    }

    public void Dispose()
    {
        // 退出播放时宿主先销毁、关卡对象可能已经没了：全部空安全，免得 OnDestroy 里抛 MissingReference
        if (root != null) root.SetActive(false);
        if (hud != null) hud.SetActive(false);
        if (roll != null) roll.Dispose();
        if (root != null) Object.Destroy(root);
        if (hud != null) Object.Destroy(hud);
        foreach (var o in owned) if (o != null) Object.Destroy(o);
    }
}
