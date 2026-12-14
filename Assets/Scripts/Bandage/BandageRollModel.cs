using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// 手持布卷的运行时模型：侧面是棉布 + 红蓝织边，两个端面是一圈圈卷起来的布层和纸芯。
/// 不依赖场景资源，直接由网格 + 程序化贴图组成；Pose 把它摆到布条末端。
/// </summary>
internal sealed class BandageRollModel
{
    const int Sides = 56;
    const int Bevels = 4;
    const float Bevel = 0.17f;

    readonly GameObject root;
    readonly List<Object> owned = new List<Object>();

    public Transform Transform { get { return root.transform; } }

    public BandageRollModel(Transform parent, string name, Color tint)
    {
        root = new GameObject(name);
        root.transform.SetParent(parent, false);

        Material side = Mat(tint, name + " · 布纹");
        side.mainTexture = BandageHud.RollSide;
        Material cap = Mat(tint, name + " · 卷层");
        cap.mainTexture = BandageHud.RollCap;

        Add(name + " · 卷体", BuildBody(), side);
        Add(name + " · 端面", BuildCap(1f), cap);
        Add(name + " · 端面", BuildCap(-1f), cap);
    }

    /// <summary>把布卷摆到布条末端：center 为卷心，axis 为卷轴方向，radius/width 为卷的半径和宽度。</summary>
    public void Pose(Vector3 center, Vector3 axis, float radius, float width)
    {
        if (axis.sqrMagnitude < 1e-8f) axis = Vector3.up;
        root.transform.position = center;
        root.transform.rotation = Quaternion.FromToRotation(Vector3.up, axis.normalized);
        root.transform.localScale = new Vector3(radius, Mathf.Max(0.0005f, width * 0.5f), radius);
    }

    public void Visible(bool visible) { root.SetActive(visible); }

    /// <summary>屏幕点是否落在布卷上（按投影后的圆柱近似），用来让布卷本身也能被抓住拖拽。</summary>
    public bool Covers(Vector2 screenPoint, Camera camera, float pad)
    {
        if (root == null || camera == null || !root.activeInHierarchy) return false;
        Vector3 c = root.transform.position, axis = root.transform.up;
        float half = Mathf.Abs(root.transform.lossyScale.y);
        float radius = Mathf.Abs(root.transform.lossyScale.x);
        Vector3 a = camera.WorldToScreenPoint(c - axis * half);
        Vector3 b = camera.WorldToScreenPoint(c + axis * half);
        if (a.z <= 0f || b.z <= 0f) return false;
        float dist = Vector3.Dot(c - camera.transform.position, camera.transform.forward);
        if (dist <= 0.01f) return false;
        float radiusPix = radius * (Screen.height * 0.5f) /
                          (dist * Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad));
        Vector2 pa = new Vector2(a.x, a.y), pb = new Vector2(b.x, b.y);
        Vector2 ab = pb - pa;
        float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector2.Dot(screenPoint - pa, ab) / ab.sqrMagnitude) : 0f;
        return Vector2.Distance(screenPoint, pa + ab * t) <= radiusPix + pad;
    }

    public void Dispose()
    {
        foreach (Object o in owned) if (o != null) Object.Destroy(o);
        owned.Clear();
        if (root != null) Object.Destroy(root);
    }

    /// <summary>卷轴朝镜头偏一点，端面才看得见；正反两个方向都试，取更朝向镜头的那个。</summary>
    public static Vector3 TiltToward(Vector3 axis, Vector3 around, Vector3 toward, float degrees)
    {
        if (around.sqrMagnitude < 1e-8f) return axis;
        around.Normalize();
        Vector3 best = axis;
        float bestDot = Vector3.Dot(axis, toward);
        for (int i = 0; i < 4; i++)
        {
            Vector3 a = (i & 1) == 0 ? axis : -axis;
            float ang = (i & 2) == 0 ? degrees : -degrees;
            Vector3 v = Quaternion.AngleAxis(ang, around) * a;
            float dot = Vector3.Dot(v, toward);
            if (dot > bestDot) { bestDot = dot; best = v; }
        }
        return best;
    }

    Material Mat(Color c, string name)
    {
        bool srp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null;
        Shader s = Shader.Find(srp ? "Universal Render Pipeline/Lit" : "Standard") ?? Shader.Find("Standard");
        var m = new Material(s) { name = name };
        m.color = c;
        if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.12f);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.12f);
        owned.Add(m);
        return m;
    }

    void Add(string name, Mesh mesh, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root.transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
    }

    /// <summary>卷体：中间直筒、两端倒一点圆角，避免看起来像一根硬塑料管。</summary>
    Mesh BuildBody()
    {
        var profile = new List<Vector2>();
        for (int i = 0; i <= Bevels; i++)
        {
            float a = -Mathf.PI * 0.5f + (i / (float)Bevels) * Mathf.PI * 0.5f;
            profile.Add(new Vector2(1f - Bevel + Bevel * Mathf.Cos(a), -1f + Bevel + Bevel * Mathf.Sin(a)));
        }
        profile.Add(new Vector2(1f, 1f - Bevel));
        for (int i = 1; i <= Bevels; i++)
        {
            float a = (i / (float)Bevels) * Mathf.PI * 0.5f;
            profile.Add(new Vector2(1f - Bevel + Bevel * Mathf.Cos(a), 1f - Bevel + Bevel * Mathf.Sin(a)));
        }

        int rows = profile.Count;
        var normals2 = new Vector2[rows];
        for (int i = 0; i < rows; i++)
        {
            Vector2 prev = profile[Mathf.Max(0, i - 1)];
            Vector2 next = profile[Mathf.Min(rows - 1, i + 1)];
            Vector2 t = next - prev;
            if (t.sqrMagnitude < 1e-9f) t = Vector2.up;
            normals2[i] = new Vector2(t.y, -t.x).normalized;
        }

        var verts = new Vector3[rows * Sides];
        var norms = new Vector3[rows * Sides];
        var uv = new Vector2[rows * Sides];
        for (int i = 0; i < rows; i++)
            for (int j = 0; j < Sides; j++)
            {
                float th = j * Mathf.PI * 2f / Sides;
                float cs = Mathf.Cos(th), sn = Mathf.Sin(th);
                int k = i * Sides + j;
                verts[k] = new Vector3(profile[i].x * cs, profile[i].y, profile[i].x * sn);
                norms[k] = new Vector3(normals2[i].x * cs, normals2[i].y, normals2[i].x * sn);
                uv[k] = new Vector2(j / (float)Sides, (profile[i].y + 1f) * 0.5f);
            }

        var tri = new int[(rows - 1) * Sides * 6];
        int q = 0;
        for (int i = 0; i < rows - 1; i++)
            for (int j = 0; j < Sides; j++)
            {
                int a = i * Sides + j;
                int b = i * Sides + (j + 1) % Sides;
                int c = a + Sides;
                int d = b + Sides;
                tri[q++] = a; tri[q++] = c; tri[q++] = b;
                tri[q++] = b; tri[q++] = c; tri[q++] = d;
            }

        var mesh = new Mesh { name = "布卷侧面" };
        mesh.vertices = verts; mesh.normals = norms; mesh.uv = uv; mesh.triangles = tri;
        mesh.RecalculateBounds();
        owned.Add(mesh);
        return mesh;
    }

    /// <summary>端面：圆盘，UV 按半径铺开，贴图上的螺旋卷层才是一圈套一圈的。</summary>
    Mesh BuildCap(float sign)
    {
        float y = sign;
        float rc = 1f - Bevel;
        var verts = new Vector3[Sides + 1];
        var uv = new Vector2[Sides + 1];
        verts[0] = new Vector3(0f, y, 0f);
        uv[0] = new Vector2(0.5f, 0.5f);
        for (int j = 0; j < Sides; j++)
        {
            float a = j * Mathf.PI * 2f / Sides;
            float cs = Mathf.Cos(a), sn = Mathf.Sin(a);
            verts[j + 1] = new Vector3(rc * cs, y, rc * sn);
            uv[j + 1] = new Vector2(0.5f + 0.5f * cs, 0.5f + 0.5f * sn);
        }
        var tri = new int[Sides * 3];
        int q = 0;
        for (int j = 0; j < Sides; j++)
        {
            int a = 1 + j, b = 1 + (j + 1) % Sides;
            if (sign > 0f) { tri[q++] = 0; tri[q++] = b; tri[q++] = a; }
            else { tri[q++] = 0; tri[q++] = a; tri[q++] = b; }
        }
        var mesh = new Mesh { name = "布卷端面" };
        mesh.vertices = verts; mesh.uv = uv; mesh.triangles = tri;
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        owned.Add(mesh);
        return mesh;
    }
}
