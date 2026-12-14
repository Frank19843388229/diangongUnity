using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>
/// 给漏电保护测试仪生成红/黑两根可拖拽测试线：
/// 一端（出线孔）固定在测试仪顶部，另一端是可拖动的接线夹，导线自然下垂并实时跟随。
/// 菜单可重复执行，会先清理上一次生成的对象。
/// </summary>
public static class LeakTesterLeadBuilder
{
    const string TesterName = "漏电保护测试仪_抠图_0";
    const string RootName = "漏保测试线";

    [MenuItem("Tools/场景2/生成漏保测试线")]
    public static void Build()
    {
        var tester = GameObject.Find(TesterName);
        if (tester == null)
        {
            Debug.LogError("[漏保测试线] 场景中找不到 " + TesterName);
            return;
        }

        var knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
        var lineMat = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");

        var root = GameObject.Find(RootName);
        if (root == null) root = new GameObject(RootName);

        CreateLead(root.transform, tester.transform, "红",
            new Color(0.82f, 0.10f, 0.10f),
            new Vector3(-1.89f, 6.72f, -0.2f),
            new Vector3(-4.35f, -3.0f, -1.2f), knob, lineMat);

        CreateLead(root.transform, tester.transform, "黑",
            new Color(0.10f, 0.10f, 0.10f),
            new Vector3(1.97f, 6.72f, -0.2f),
            new Vector3(-1.45f, -3.0f, -1.2f), knob, lineMat);

        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[漏保测试线] 已生成红/黑两根可拖拽测试线");
    }

    static void CreateLead(Transform root, Transform tester, string tag, Color color,
        Vector3 holeLocal, Vector3 clampWorld, Sprite knob, Material lineMat)
    {
        string leadName = "漏保测试线_" + tag;

        // 清理上一次生成的同名对象（线容器 + 接线夹）
        for (int i = root.childCount - 1; i >= 0; i--)
        {
            var child = root.GetChild(i);
            if (child.name.StartsWith(leadName))
                Object.DestroyImmediate(child.gameObject);
        }
        var oldHole = tester.Find(leadName + "_出线孔");
        if (oldHole != null) Object.DestroyImmediate(oldHole.gameObject);

        // 出线孔：挂在测试仪下，随测试仪移动/缩放
        var hole = new GameObject(leadName + "_出线孔");
        hole.transform.SetParent(tester, false);
        hole.transform.localPosition = holeLocal;

        // 接线夹：可拖动的圆端子
        var clamp = new GameObject(leadName + "_接线夹");
        clamp.transform.SetParent(root, true);
        clamp.transform.position = clampWorld;
        clamp.transform.localScale = Vector3.one * 2.8f;

        var sr = clamp.AddComponent<SpriteRenderer>();
        sr.sprite = knob;
        sr.color = color;
        sr.sortingOrder = 6;

        var col = clamp.AddComponent<CircleCollider2D>();
        col.radius = 0.1f;

        var drag = clamp.AddComponent<ProbeDrag2D>();
        drag.tip = clamp.transform;
        drag.dragSortingOrder = 40;

        // 导线
        var lead = new GameObject(leadName);
        lead.transform.SetParent(root, true);
        lead.transform.position = clampWorld;

        var lr = lead.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.positionCount = 32;
        lr.startWidth = lr.endWidth = 0.1f;
        lr.numCapVertices = 8;
        lr.numCornerVertices = 4;
        lr.alignment = LineAlignment.View;
        lr.textureMode = LineTextureMode.Stretch;
        lr.startColor = lr.endColor = color;
        lr.sortingOrder = 5;
        lr.sharedMaterial = lineMat;

        // 编辑器预览：先写入一次与运行时一致的曲线，播放时由 LeakTesterLead 每帧刷新
        var pts = new Vector3[lr.positionCount];
        Vector3 q0 = tester.TransformPoint(holeLocal);
        Vector3 q3 = clampWorld;
        Vector3 q1 = q0 + new Vector3(0f, -0.5f, 0f);
        Vector3 q2 = q3 + new Vector3(0f, -0.25f, 0f);
        q0.z = q1.z = q2.z = q3.z;
        for (int i = 0; i < pts.Length; i++)
        {
            float t = i / (float)(pts.Length - 1);
            float u = 1f - t;
            pts[i] = u * u * u * q0 + 3f * u * u * t * q1 + 3f * u * t * t * q2 + t * t * t * q3;
        }
        lr.SetPositions(pts);

        var comp = lead.AddComponent<LeakTesterLead>();
        comp.fixedEnd = hole.transform;
        comp.movableEnd = clamp.transform;
        comp.color = color;
        comp.thickness = 0.1f;
    }
}
