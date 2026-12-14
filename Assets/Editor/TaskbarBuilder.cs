using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 按 TaskbarCatalog + TaskbarItemDefinition 一键重建粉色任务栏的槽位/道具/穿戴体。
/// 场景结构是"生成物"：不要手摆 Content_item 下的子物体，改定义数据后跑本工具即可。
/// </summary>
public static class TaskbarBuilder
{
    [MenuItem("Tools/任务栏/从定义重建任务栏")]
    private static void MenuRebuild()
    {
        if (!EditorUtility.DisplayDialog(
                "重建任务栏",
                "将清空 Content_item 下的所有子物体，并按道具定义重新生成槽位与道具。\n场景里的手动摆放会被覆盖（改动请写进道具定义）。\n\n继续？",
                "重建", "取消"))
            return;

        RebuildFromCatalog(true);
    }

    /// <summary>重建入口（供脚本/自动化调用，showDialog=false 时不弹窗）</summary>
    public static bool RebuildFromCatalog(bool showDialog)
    {
        TaskbarCatalog catalog = Object.FindObjectOfType<TaskbarCatalog>();
        if (catalog == null) return Fail("场景里没有 TaskbarCatalog（把它挂到 task_board 上）", showDialog);

        // ---------- 校验（先校验、后破坏，任何错误都不动场景） ----------
        List<string> errors = new List<string>();
        if (catalog.content == null) errors.Add("catalog.content 未指定（Content_item）");
        if (catalog.worker == null) errors.Add("catalog.worker 未指定（卡通工人侧面_0）");
        if (catalog.slotSprite == null) errors.Add("catalog.slotSprite 未指定（白方块贴图）");
        if (catalog.items == null || catalog.items.Length == 0) errors.Add("catalog.items 为空，至少要有一个道具定义");

        var names = new HashSet<string>();
        if (catalog.items != null)
        {
            foreach (TaskbarItemDefinition def in catalog.items)
            {
                if (def == null) { errors.Add("items 里有空引用"); continue; }
                string label = string.IsNullOrEmpty(def.itemName) ? def.name : def.itemName;
                if (string.IsNullOrEmpty(def.itemName)) errors.Add(label + "：itemName 为空");
                if (def.icon == null) errors.Add(label + "：icon 未指定");
                if (!string.IsNullOrEmpty(def.itemName) && !names.Add(def.itemName))
                    errors.Add(label + "：itemName 重复");

                if (def.interaction != TaskbarInteraction.TapCollect)
                {
                    CheckNode(catalog, def.equipPointPath, label + " equipPointPath", errors);
                    CheckNode(catalog, def.attachNodePath, label + " attachNodePath", errors);
                    if (def.createChinStrap)
                    {
                        CheckNode(catalog, def.earPointPath, label + " earPointPath", errors);
                        if (string.IsNullOrEmpty(def.earPointPath)) errors.Add(label + "：开了下颚带但 earPointPath 为空");
                    }
                    if (def.wornVariants != null)
                        foreach (var v in def.wornVariants)
                        {
                            if (v == null) { errors.Add(label + "：wornVariants 里有空引用"); continue; }
                            if (string.IsNullOrEmpty(v.variantName)) errors.Add(label + "：有穿戴体的 variantName 为空");
                            CheckNode(catalog, v.equipPointPath, label + "/" + v.variantName + " equipPointPath", errors);
                            CheckNode(catalog, v.attachNodePath, label + "/" + v.variantName + " attachNodePath", errors);
                        }
                }
            }
        }
        if (catalog.worker != null && catalog.worker.GetComponent<Collider2D>() == null)
            errors.Add("工人身上没有 Collider2D，拖拽落点判定会退化为包围盒");

        if (errors.Count > 0)
            return Fail("校验失败：\n- " + string.Join("\n- ", errors.ToArray()), showDialog);

        Transform content = catalog.content;
        GameObject worker = catalog.worker;

        // ---------- 1. 清理上次穿戴流程遗留在工人身上的帽带 ----------
        foreach (string strapName in new[] { "StrapFront", "StrapBack" })
        {
            Transform stale = worker.transform.Find(strapName);
            if (stale != null) Object.DestroyImmediate(stale.gameObject);
        }

        // ---------- 2. 清空任务栏内容 ----------
        var oldChildren = new List<GameObject>();
        foreach (Transform c in content) oldChildren.Add(c.gameObject);
        foreach (GameObject go in oldChildren) Object.DestroyImmediate(go);

        // ---------- 3. 按定义生成 ----------
        Collider2D workerCollider = worker.GetComponent<Collider2D>();
        int builtItems = 0;

        for (int i = 0; i < catalog.items.Length; i++)
        {
            TaskbarItemDefinition def = catalog.items[i];

            GameObject slot = new GameObject("Square" + (i + 1));
            slot.transform.SetParent(content, false);
            slot.transform.localPosition = catalog.firstSlotLocal + new Vector3(catalog.slotSpacing * i, 0f, 0f);
            slot.transform.localScale = catalog.slotScale;
            SpriteRenderer slotSr = slot.AddComponent<SpriteRenderer>();
            slotSr.sprite = catalog.slotSprite;
            slotSr.sortingOrder = 0;
            slotSr.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            // 第二幕道具：编辑态先隐藏，播放时由 TaskbarCatalog 按幕激活
            if (def.outdoorOnly) slot.SetActive(false);

            // 点一下收集道具：放大展示、点一下算已拿，不生成穿戴体/不接穿戴引用
            if (def.interaction == TaskbarInteraction.TapCollect)
            {
                GameObject tapBody = CreateItemObject(def.itemName, slot.transform, def.icon,
                    def.itemLocalPos, def.itemLocalScale, def.itemLocalRotZ, def.slotSortingOrder,
                    def.visibleInsidePinkMask, def.colliderSize);
                TapCollectItem tap = tapBody.AddComponent<TapCollectItem>();
                tap.countsTowardGate = def.countsTowardGate;
                tap.collectedLabel = def.collectedLabel;
                tap.collectedTint = def.collectedTint;
                tap.impactTrigger = def.impactTrigger;
                builtItems++;
                continue;
            }

            // 穿戴体（成对装备时的库存个体，初始不激活）
            var variantDrags = new List<DragConfig>();
            if (def.wornVariants != null)
            {
                foreach (TaskbarItemDefinition.WornVariant v in def.wornVariants)
                {
                    GameObject vg = CreateItemObject(v.variantName, slot.transform, v.icon != null ? v.icon : def.icon,
                        v.localPos, v.localScale, v.localRotZ, v.sortingOrder, false, def.colliderSize);
                    DragConfig vd = vg.AddComponent<DragConfig>();
                    WireEquip(vd, def, catalog, worker.transform, workerCollider);
                    vd.equipPoint = catalog.FindWorkerNode(v.equipPointPath);
                    vd.attachTarget = catalog.FindWorkerNode(v.attachNodePath);
                    vd.headHeightRatio = v.headHeightRatio;
                    vd.headHorizontalRatio = v.headHorizontalRatio;
                    vd.brimHeightRatio = v.brimHeightRatio;
                    vd.equipScale = def.equipScale; // 装备瞬间本体还会再同步一次，这里保持一致
                    vd.equipAngleZ = v.equipAngleZ;
                    vd.equipOffset = v.equipOffset;
                    vd.bringToFront = v.bringToFront;
                    vd.countsTowardGate = def.countsTowardGate;
                    variantDrags.Add(vd);
                    vg.SetActive(false);
                }
            }

            // 本体（单件=直接穿戴；成对=留在槽位当库存并显示数量）
            GameObject body = CreateItemObject(def.itemName, slot.transform, def.icon,
                def.itemLocalPos, def.itemLocalScale, def.itemLocalRotZ, def.slotSortingOrder,
                def.visibleInsidePinkMask, def.colliderSize);
            DragConfig bd = body.AddComponent<DragConfig>();
            WireEquip(bd, def, catalog, worker.transform, workerCollider);
            bd.equipScale = def.equipScale;
            bd.equipAngleZ = def.equipAngleZ;
            bd.equipOffset = def.equipOffset;
            bd.bringToFront = def.bringToFront;
            bd.countsTowardGate = def.countsTowardGate;
            bd.impactTrigger = def.impactTrigger;
            if (variantDrags.Count > 0) bd.equipClones = variantDrags.ToArray();
            if (def.addAirtightnessTest) body.AddComponent<GloveAirtightnessTest>();

            // 下颚带挂点（前/后起点的空物体，局部坐标来自定义）
            if (def.createChinStrap)
            {
                bd.createChinStrap = true;
                bd.earPoint = catalog.FindWorkerNode(def.earPointPath);
                bd.strapFrontPoint = CreatePoint(body.transform, "FrontPoint", def.strapFrontLocal);
                bd.strapBackPoint = CreatePoint(body.transform, "BackPoint", def.strapBackLocal);
                bd.strapThickness = def.strapThickness;
                bd.strapColor = def.strapColor;
                bd.strapGrowDuration = def.strapGrowDuration;
            }
            else bd.createChinStrap = false;

            builtItems++;
        }

        // ---------- 4. 底栏滑动边界体检（越界只是警告，不阻断） ----------
        float rightMost = catalog.firstSlotLocal.x + catalog.slotSpacing * Mathf.Max(0, catalog.items.Length - 1);
        float maskSpan = Mathf.Abs(rightMost * content.localScale.x);
        if (maskSpan > 4f)
            Debug.LogWarning("[TaskbarBuilder] 最右侧槽位已接近遮罩边缘（" + maskSpan.ToString("F2") +
                             "），如道具更多请调大 MaskBoard/Content_item 上 ManualConveyor2D 的 maxX 或缩小间距。");

        // ---------- 5. 连接出发门槛 ----------
        int required = catalog.ComputeRequiredGear();
        WorkerGearGate gate = worker.GetComponent<WorkerGearGate>();
        if (gate != null)
        {
            gate.catalog = catalog;
            gate.requiredGear = required;
            EditorUtility.SetDirty(gate);
        }

        // ---------- 6. 收尾 ----------
        EditorUtility.SetDirty(catalog);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObjectScene(catalog));
        AssetDatabase.SaveAssets();

        string msg = "[TaskbarBuilder] 重建完成：" + builtItems + " 个道具、" +
                     content.childCount + " 个槽位，出发门槛 requiredGear=" + required;
        Debug.Log(msg);
        if (showDialog) EditorUtility.DisplayDialog("重建完成", msg, "好的");
        return true;
    }

    // ---------- 辅助 ----------

    private static GameObject CreateItemObject(string name, Transform parent, Sprite sprite,
        Vector3 localPos, Vector3 localScale, float rotZ, int sortingOrder,
        bool visibleInsidePinkMask, Vector2 colliderSize)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        go.transform.localRotation = Quaternion.Euler(0f, 0f, rotZ);

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = sortingOrder;
        sr.maskInteraction = visibleInsidePinkMask
            ? SpriteMaskInteraction.VisibleInsideMask
            : SpriteMaskInteraction.None;

        BoxCollider2D box = go.AddComponent<BoxCollider2D>();
        box.isTrigger = true;
        if (colliderSize != Vector2.zero) { box.size = colliderSize; box.offset = Vector2.zero; }
        else if (sprite != null) { box.size = sprite.bounds.size; box.offset = sprite.bounds.center; }
        return go;
    }

    /// <summary>把 DragConfig 的“目标/引用”部分接好（各道具差异部分由调用方补）</summary>
    private static void WireEquip(DragConfig d, TaskbarItemDefinition def, TaskbarCatalog catalog,
        Transform workerTransform, Collider2D workerCollider)
    {
        d.targetTransform = workerTransform;
        d.equipTarget = workerCollider;
        d.equipPoint = catalog.FindWorkerNode(def.equipPointPath);
        d.attachTarget = catalog.FindWorkerNode(def.attachNodePath);
        d.headHeightRatio = def.headHeightRatio;
        d.headHorizontalRatio = def.headHorizontalRatio;
        d.brimHeightRatio = def.brimHeightRatio;
        d.returnHomeIfNotEquipped = true;
        d.createChinStrap = false; // 下颚带只给本体按需开启
    }

    private static Transform CreatePoint(Transform parent, string pointName, Vector3 localPos)
    {
        GameObject go = new GameObject(pointName);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        return go.transform;
    }

    private static void CheckNode(TaskbarCatalog catalog, string path, string label, List<string> errors)
    {
        if (string.IsNullOrEmpty(path)) return;
        if (catalog.worker == null) return; // 工人缺失已在前面报错
        if (catalog.FindWorkerNode(path) == null)
            errors.Add(label + "：工人下找不到节点 \"" + path + "\"");
    }

    private static bool Fail(string message, bool showDialog)
    {
        Debug.LogError("[TaskbarBuilder] " + message);
        if (showDialog) EditorUtility.DisplayDialog("重建失败", message, "知道了");
        return false;
    }

    private static UnityEngine.SceneManagement.Scene gameObjectScene(TaskbarCatalog c) => c.gameObject.scene;
}
