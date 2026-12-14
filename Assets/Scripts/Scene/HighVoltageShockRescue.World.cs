using System.Collections.Generic;
using ClimbPole;
using UnityEngine;

/// <summary>高压关卡的世界元素：触电者、断落的高压导线、绝缘杆（partial 实现）。</summary>
public partial class HighVoltageShockRescue
{
    readonly List<SpriteRenderer> cableSegments = new List<SpriteRenderer>();

    void BuildWorld()
    {
        BuildVictim();
        BuildCable();
        BuildRod();
        BuildCprHands();
    }

    void BuildVictim()
    {
        Sprite sprite = FindSceneWorkerSprite();
        victimGo = new GameObject("高压触电者");
        victimGo.transform.SetParent(transform, false);
        victimGo.transform.position = new Vector3(VictimHomeX, VictimHomeY, VictimHomeZ);
        victimGo.transform.rotation = Quaternion.Euler(0f, 0f, VictimRotZ);
        victimGo.transform.localScale = new Vector3(VictimScaleX, VictimScaleY, 1f);

        victimSr = victimGo.AddComponent<SpriteRenderer>();
        victimSr.sprite = sprite;
        victimSr.sortingOrder = 6;
        victim = victimGo.transform;
        victimHomePos = victim.position;
    }

    void BuildCable()
    {
        var root = new GameObject("断落高压导线");
        root.transform.SetParent(transform, false);
        cableRoot = root.transform;

        // 断落的导线：从柜体脚下横躺在地面上（中间留一点松弛下垂），末端再爬上去搭在触电者胸口。
        // 用多段折线而不是一条直线，看起来才像一根真的电缆而不是画了条斜线。
        var points = new[]
        {
            new Vector3(-2.60f, -2.86f, -1.50f),
            new Vector3(-1.60f, -2.88f, -1.50f),
            new Vector3(-0.60f, -2.84f, -1.50f),
            new Vector3(0.30f, -2.76f, -1.50f),
            new Vector3(1.05f, -2.38f, -1.50f),
            new Vector3(1.50f, -1.86f, -1.50f)
        };

        const float baseWidth = 0.15f;
        for (int i = 0; i < points.Length - 1; i++)
        {
            float t = i / (float)(points.Length - 2);
            AddCableSegment(points[i], points[i + 1], Mathf.Lerp(baseWidth, baseWidth * 0.74f, t), CableOutlineOrder + i);
        }

        // 拐角补圆，免得每段矩形的直角露出来像一节一节的
        for (int i = 1; i < points.Length - 1; i++)
        {
            float t = i / (float)(points.Length - 2);
            AddCableJoint(points[i], Mathf.Lerp(baseWidth, baseWidth * 0.74f, t), CableOutlineOrder + 7 + i);
        }

        var tipGo = new GameObject("裸露线芯");
        tipGo.transform.SetParent(cableRoot, false);
        tipGo.transform.position = points[points.Length - 1];
        cableTip = tipGo.AddComponent<SpriteRenderer>();
        cableTip.sprite = SpriteFactory.Circle(64, Color.white);
        cableTip.color = new Color(0.93f, 0.30f, 0.16f, 1f);
        cableTip.sortingOrder = 25;   // 仍低于绝缘杆（30），勾线时杆子压在导线上面
        float tipUnit = Mathf.Max(0.0001f, SpriteFactory.UnitSize(cableTip.sprite));
        float tipD = baseWidth * 1.35f;   // 比电缆略粗一点的裸露线芯
        tipGo.transform.localScale = new Vector3(tipD / tipUnit, tipD / tipUnit, 1f);
    }

    // 排序：伤者 6 < 导线描边 8~13 < 接头描边 16~20 < 芯线 21~22 < 线芯 25 < 绝缘杆 30
    const int CableOutlineOrder = 8;
    const int CableCoreOrder = 21;

    // 深色芯线 + 一圈很浅的深灰描边：在浅色地面上像真电缆，在深色柜体上也不会糊掉
    static readonly Color CableCore = new Color(0.09f, 0.09f, 0.10f, 1f);
    static readonly Color CableRim = new Color(0.30f, 0.32f, 0.34f, 1f);

    /// <summary>一段导线：先铺描边再压芯线，芯线统一用 CableCoreOrder，保证所有芯线都在所有描边之上。</summary>
    void AddCableSegment(Vector3 a, Vector3 b, float width, int order)
    {
        Vector3 d = b - a;
        Quaternion rot = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);

        var outline = new GameObject("导线描边");
        outline.transform.SetParent(cableRoot, false);
        outline.transform.position = (a + b) * 0.5f;
        outline.transform.rotation = rot;
        outline.transform.localScale = new Vector3(d.magnitude + width * 0.9f, width * 1.55f, 1f);
        var osr = outline.AddComponent<SpriteRenderer>();
        osr.sprite = SpriteFactory.Rect(100, 100, Color.white);
        osr.color = CableRim;
        osr.sortingOrder = order;

        var go = new GameObject("导线");
        go.transform.SetParent(cableRoot, false);
        go.transform.position = (a + b) * 0.5f;
        go.transform.rotation = rot;
        go.transform.localScale = new Vector3(d.magnitude, width, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = SpriteFactory.Rect(100, 100, Color.white);
        sr.color = CableCore;
        sr.sortingOrder = CableCoreOrder;
        cableSegments.Add(sr);
    }

    /// <summary>折线拐点补一个圆，让转角是圆的。直径按电缆粗细算（圆形贴图 64px/100ppu = 0.64 单位）。</summary>
    void AddCableJoint(Vector3 p, float width, int order)
    {
        var rim = new GameObject("导线接头描边");
        rim.transform.SetParent(cableRoot, false);
        rim.transform.position = p;
        var rsr = rim.AddComponent<SpriteRenderer>();
        rsr.sprite = SpriteFactory.Circle(64, Color.white);
        rsr.color = CableRim;
        rsr.sortingOrder = order;
        float unit = Mathf.Max(0.0001f, SpriteFactory.UnitSize(rsr.sprite));
        float rimD = width * 1.55f;
        rim.transform.localScale = new Vector3(rimD / unit, rimD / unit, 1f);

        var core = new GameObject("导线接头");
        core.transform.SetParent(cableRoot, false);
        core.transform.position = p;
        var csr = core.AddComponent<SpriteRenderer>();
        csr.sprite = SpriteFactory.Circle(64, Color.white);
        csr.color = CableCore;
        csr.sortingOrder = CableCoreOrder + 1;
        core.transform.localScale = new Vector3(width / unit, width / unit, 1f);
    }

    void BuildRod()
    {
        Sprite rodSprite = SpriteFactory.Art("绝缘杆");
        if (rodSprite == null) rodSprite = SpriteFactory.Rect(600, 34, UITheme.Hex("#F2C200"));

        rodGo = new GameObject("绝缘杆");
        rodGo.transform.SetParent(transform, false);
        rodGo.transform.position = new Vector3(RodHomeX, RodHomeY, 0f);
        rodGo.transform.rotation = Quaternion.Euler(0f, 0f, RodHomeRot);
        float unit = Mathf.Max(0.001f, SpriteFactory.UnitSize(rodSprite));
        rodGo.transform.localScale = Vector3.one * (4.3f / unit);

        rodSr = rodGo.AddComponent<SpriteRenderer>();
        rodSr.sprite = rodSprite;
        rodSr.sortingOrder = 30;

        rod = rodGo.transform;
        rodHomePos = rod.position;
        rodGo.SetActive(false);
    }
}
