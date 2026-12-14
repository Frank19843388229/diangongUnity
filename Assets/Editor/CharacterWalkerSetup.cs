using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 一键给当前场景里的“电力工人”配上四向走动：
/// 生成走路动画控制器 → 挂 CharacterMove4Dir → 补一块地面 → 存盘。
/// 菜单在 Unity 顶部：工具 / 人物走动。
/// </summary>
public static class CharacterWalkerSetup
{
    const string ModelPath = "Assets/3D/电力工人.fbx";
    const string ControllerPath = "Assets/3D/电力工人_Walk.controller";
    const string GroundName = "地面";

    [MenuItem("工具/人物走动/① 一键配置当前场景（动画+控制+地面）", false, 10)]
    public static void SetupActiveScene()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("人物走动", "请先退出播放模式（再点一次 Play 停止），然后执行本菜单。", "好");
            return;
        }

        GameObject worker = FindWorkerInScene(out bool created);
        if (worker == null)
        {
            EditorUtility.DisplayDialog("人物走动",
                "当前场景里没找到人物模型，也加载不到 " + ModelPath + "。\n请先把 电力工人 拖进场景。", "好");
            return;
        }

        Animator animator = EnsureAnimator(worker);
        EnsureController(animator);

        var move = worker.GetComponent<CharacterMove4Dir>();
        if (move == null) move = Undo.AddComponent<CharacterMove4Dir>(worker);
        move.animator = animator;
        move.walkStateName = "Walk";
        move.plane = CharacterMove4Dir.MovePlane.Auto;
        move.facing = CharacterMove4Dir.FacingMode.Auto;
        move.facingYawOffset = 0f;
        move.moveSpeed = 1.5f;
        move.acceleration = 10f;
        move.walkCycleDistance = 1.4f;
        move.turnClipDuration = 0.5f;
        move.useTurnAnimation = true;
        move.clampToView = false;
        move.clampToGround = true;
        move.groundMargin = 0.8f;
        move.followCamera = true;
        move.followSmooth = 6f;
        move.showHint = true;

        EnsureGround(worker);

        EditorUtility.SetDirty(move);
        var scene = worker.scene;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        Selection.activeGameObject = worker;
        Debug.Log("[人物走动] 配置完成：" + worker.name + (created ? "（新建）" : "") + "，按 Play 后用 WASD / 方向键走动。");
    }

    [MenuItem("工具/人物走动/② 给选中对象挂四向走动", false, 11)]
    public static void AddToSelection()
    {
        var go = Selection.activeGameObject;
        if (go == null)
        {
            EditorUtility.DisplayDialog("人物走动", "请先在层级面板里选中人物根节点。", "好");
            return;
        }

        Animator animator = EnsureAnimator(go);
        EnsureController(animator);

        var move = go.GetComponent<CharacterMove4Dir>();
        if (move == null) move = Undo.AddComponent<CharacterMove4Dir>(go);
        move.animator = animator;

        EditorUtility.SetDirty(move);
        EditorSceneManager.MarkSceneDirty(go.scene);
        EditorSceneManager.SaveScene(go.scene);
        Debug.Log("[人物走动] 已给 " + go.name + " 挂上四向走动。");
    }

    [MenuItem("工具/人物走动/③ 相机对准人物", false, 12)]
    public static void FrameCamera()
    {
        var worker = FindWorkerInScene(out _);
        var cam = Camera.main;
        if (worker == null || cam == null)
        {
            EditorUtility.DisplayDialog("人物走动", "场景里缺少人物或主相机。", "好");
            return;
        }

        Undo.RecordObject(cam.transform, "Frame Camera");
        Vector3 focus = worker.transform.position + Vector3.up * 1.0f;
        cam.transform.position = worker.transform.position + new Vector3(0f, 1.2f, -6f);
        cam.transform.LookAt(focus);
        EditorSceneManager.MarkSceneDirty(worker.scene);
        EditorSceneManager.SaveScene(worker.scene);
    }

    // ------------------------------------------------------------------ 工具方法

    static GameObject FindWorkerInScene(out bool created, bool allowCreate = true)
    {
        created = false;

        foreach (var smr in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Exclude))
        {
            if (smr == null) continue;
            Transform root = smr.transform;
            while (root.parent != null) root = root.parent;
            if (root.name.Contains("工人") || root.name.Contains("人物") || root.name.Contains("角色"))
                return root.gameObject;
        }

        if (!allowCreate) return null;

        // 场景里没有就按模型文件实例化一个
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (prefab == null) return null;

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        instance.transform.position = new Vector3(0f, 0f, 0f);
        Undo.RegisterCreatedObjectUndo(instance, "Add Worker");
        created = true;
        return instance;
    }

    /// <summary>进入播放前自动补绑：动画控制器 + 走动组件（不建地面、不保存场景）。</summary>
    public static void BindBeforePlay()
    {
        var worker = FindWorkerInScene(out _, false);
        if (worker == null) return;

        var animator = EnsureAnimator(worker);
        EnsureController(animator);

        var move = worker.GetComponent<CharacterMove4Dir>();
        if (move == null)
        {
            move = worker.AddComponent<CharacterMove4Dir>();
            move.facingYawOffset = 0f;
            move.clampToView = true;
        }

        if (move.animator == null) move.animator = animator;
    }

    static Animator EnsureAnimator(GameObject root)
    {
        var animator = root.GetComponentInChildren<Animator>(true);
        if (animator == null)
            animator = Undo.AddComponent<Animator>(root);

        // 位移由脚本控制，关掉根运动，避免动画自带位移把人推走
        if (animator.applyRootMotion)
        {
            animator.applyRootMotion = false;
            EditorUtility.SetDirty(animator);
        }

        return animator;
    }

    static void EnsureController(Animator animator)
    {
        if (animator == null) return;

        var clips = AssetDatabase.LoadAllAssetsAtPath(ModelPath)
            .OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview__"))
            .ToArray();

        if (clips.Length == 0)
        {
            Debug.LogWarning("[人物走动] " + ModelPath + " 里没有动画片段，人物会平移但不会迈步。");
            return;
        }

        // 优先沿用 Animator 上已有的控制器（可能被删了，也可能是用户自己建的）
        var controller = animator.runtimeAnimatorController as AnimatorController;
        if (controller == null)
            controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);

        bool created = false;
        if (controller == null)
        {
            controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            created = true;
        }

        EnsureStates(controller, clips);

        if (created)
            Debug.Log("[人物走动] 已生成动画控制器：" + ControllerPath +
                      "（状态：" + string.Join(" / ", controller.layers[0].stateMachine.states.Select(s => s.state.name)) + "）");

        animator.runtimeAnimatorController = controller;
        EditorUtility.SetDirty(animator);
        if (PrefabUtility.IsPartOfPrefabInstance(animator))
            PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
    }

    const string WalkState = "Walk";

    /// <summary>
    /// 按 FBX 里的片段补齐状态：Walk / TurnLeft / TurnRight / RaiseHand。
    /// 这个 FBX 有多段动画，必须按名字挑，直接取第一个会拿到 RaiseHand。
    /// </summary>
    static void EnsureStates(AnimatorController controller, AnimationClip[] clips)
    {
        if (controller == null || controller.layers.Length == 0) return;

        var machine = controller.layers[0].stateMachine;
        var existing = machine.states.Select(s => s.state).ToList();
        AnimatorState walkState = null;
        bool changed = false;
        float y = 120f;

        foreach (string wanted in new[] { WalkState, "TurnLeft", "TurnRight", "RaiseHand" })
        {
            AnimationClip clip = clips.FirstOrDefault(c =>
                c.name.IndexOf(wanted, System.StringComparison.OrdinalIgnoreCase) >= 0);
            if (clip == null) continue;

            AnimatorState state = existing.FirstOrDefault(s =>
                s != null && s.name.Equals(wanted, System.StringComparison.OrdinalIgnoreCase));

            if (state == null)
            {
                state = machine.AddState(wanted, new Vector3(300f, y));
                state.motion = clip;
                state.speed = 1f;
                EditorUtility.SetDirty(state);
                changed = true;
                y += 60f;
            }
            else if (state.motion != clip)
            {
                state.motion = clip;
                EditorUtility.SetDirty(state);
                changed = true;
            }

            if (wanted == WalkState) walkState = state;
        }

        if (walkState != null && machine.defaultState != walkState)
        {
            machine.defaultState = walkState;
            changed = true;
        }

        if (changed)
        {
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
        }
    }

    static void EnsureGround(GameObject worker)
    {
        var existing = GameObject.Find(GroundName);
        if (existing != null) return;

        var renderers = worker.GetComponentsInChildren<Renderer>();
        float floorY = worker.transform.position.y;
        if (renderers.Length > 0)
        {
            Bounds b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            floorY = b.min.y;
        }

        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = GroundName;
        ground.transform.position = new Vector3(worker.transform.position.x, floorY, worker.transform.position.z);
        ground.transform.localScale = new Vector3(3f, 1f, 3f);

        var collider = ground.GetComponent<Collider>();
        if (collider != null) Object.DestroyImmediate(collider);

        Undo.RegisterCreatedObjectUndo(ground, "Add Ground");
    }
}

/// <summary>进入播放前自动补绑，避免“忘了点菜单就没有动画”。</summary>
[InitializeOnLoad]
static class CharacterWalkerAutoBind
{
    static CharacterWalkerAutoBind()
    {
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.ExitingEditMode) return;

        try
        {
            CharacterWalkerSetup.BindBeforePlay();
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[人物走动] 自动绑定失败：" + e.Message);
        }
    }
}
