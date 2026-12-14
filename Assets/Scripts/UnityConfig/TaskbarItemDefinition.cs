using UnityEngine;

/// <summary>
/// 粉色任务栏里一个道具的完整定义（数据驱动改造的核心）。
/// 加道具 = 建一个本资产填数据 → 菜单"Tools/任务栏/从定义重建任务栏"，不用手摆场景。
/// 场景里的槽位/道具/穿戴体全部由 TaskbarBuilder 按本资产生成，改数据后重建即生效。
/// </summary>
/// <summary>道具交互方式：拖到工人身上穿戴，或放大展示点一下算"已拿"。</summary>
public enum TaskbarInteraction { DragEquip, TapCollect }

[CreateAssetMenu(menuName = "任务栏/道具定义", fileName = "Item_New")]
public class TaskbarItemDefinition : ScriptableObject
{
    [Header("基本信息")]
    [Tooltip("场景里生成的对象名（建议与贴图名一致，如 电工安全帽_0）")]
    public string itemName = "";
    [Tooltip("槽位里显示的贴图（也是穿戴后显示的贴图）")]
    public Sprite icon;
    [Tooltip("是否计入“穿齐才出发”门槛；装饰性道具取消勾选")]
    public bool countsTowardGate = true;
    [Tooltip("DragEquip=拖到工人身上穿戴；TapCollect=放大展示，点一下算已拿（不穿戴，如脚扣只在第二场景穿）")]
    public TaskbarInteraction interaction = TaskbarInteraction.DragEquip;
    [Tooltip("只在第二幕（室外蓝天白云）显示该槽位；第一幕隐藏。用于登杆脚扣等第二幕道具")]
    public bool outdoorOnly;

    [Header("槽内摆放（相对白方块槽位的局部坐标）")]
    public Vector3 itemLocalPos = new Vector3(0f, 0f, -1f);
    public Vector3 itemLocalScale = new Vector3(1f, 1f, 1f);
    public float itemLocalRotZ = 0f;

    [Header("渲染")]
    [Tooltip("槽内显示层级（拖动时 DragConfig 会临时置顶、松手还原）")]
    public int slotSortingOrder;
    [Tooltip("勾选：只在粉色区域内可见（拖出底栏被遮罩裁掉）；穿戴体不勾选")]
    public bool visibleInsidePinkMask = true;

    [Header("碰撞体（BoxCollider2D，触发器）")]
    [Tooltip("尺寸；(0,0)=按贴图自动")]
    public Vector2 colliderSize = Vector2.zero;

    [Header("穿戴位置")]
    [Tooltip("穿戴锚点：工人下的节点路径（如 Skeleton/Body/ArmNear/HandPoint）。留空=按下面的比例从工人包围盒取点")]
    public string equipPointPath = "";
    [Tooltip("戴好后挂到的节点路径（骨骼动画时装备跟着动）；留空=挂到工人根")]
    public string attachNodePath = "";
    [Tooltip("锚点留空时才生效：高度比例（0=脚底 1=头顶）")]
    [Range(0f, 1f)] public float headHeightRatio = 0.92f;
    [Tooltip("锚点留空时才生效：水平比例（0=最左 1=最右）")]
    [Range(0f, 1f)] public float headHorizontalRatio = 0.5f;
    [Tooltip("贴图底边在锚点的相对高度（0=底边贴锚点）")]
    [Range(0f, 1f)] public float brimHeightRatio = 0.2f;
    [Tooltip("穿戴后的世界缩放（y 为负=上下翻转；同一装备在任意分辨率下大小一致）")]
    public Vector3 equipScale = new Vector3(0.058f, 0.037f, 1f);
    public float equipAngleZ = -30f;
    public Vector2 equipOffset = new Vector2(0f, -0.35f);
    [Tooltip("穿戴后层级提到角色前面（远侧装备如右手套取消勾选）")]
    public bool bringToFront = true;

    [Header("下颚带（仅帽子类需要）")]
    public bool createChinStrap;
    [Tooltip("带子汇合终点（耳朵/下巴）：工人下的节点路径")]
    public string earPointPath = "";
    [Tooltip("带子前/后起点：在道具上自动生成空物体，填局部坐标")]
    public Vector3 strapFrontLocal = new Vector3(-7f, -4f, 0f);
    public Vector3 strapBackLocal = new Vector3(5.5f, -3.5f, 0f);
    public float strapThickness = 0.08f;
    public Color strapColor = new Color(0.051f, 0.051f, 0.071f, 1f);
    [Tooltip("戴上后带子从挂点长到耳朵的时长（秒），0=立刻连好")]
    public float strapGrowDuration = 1.2f;

    [Header("点一下收集（仅 TapCollect）")]
    [Tooltip("点一下后显示的提示文字")]
    public string collectedLabel = "已拿";
    [Tooltip("点一下后贴图染色（半透明绿表示已拿）")]
    public Color collectedTint = new Color(0.55f, 1f, 0.6f, 0.85f);
    [Tooltip("确认后触发的冲击试验：空=不触发；WrapStrap=围杆带；SafetyRope=安全绳")]
    public string impactTrigger = "";

    [Header("穿戴前试验（仅 DragEquip）")]
    [Tooltip("勾选：重建时给本体挂 GloveAirtightnessTest——点击手套放大做气密性试验，合格前禁止拖拽穿戴")]
    public bool addAirtightnessTest;

    [Header("成对装备（数量 2→1→0，如手套）")]
    [Tooltip("穿戴体列表：填了本体就留在槽位当库存、按顺序激活穿戴体；留空=单件道具（本体自己穿上去）")]
    public WornVariant[] wornVariants;

    /// <summary>道具总数：点一下收集=1；有穿戴体=穿戴体数量；否则 1</summary>
    public int Quantity => interaction == TaskbarInteraction.TapCollect ? 1 : ((wornVariants != null && wornVariants.Length > 0) ? wornVariants.Length : 1);

    /// <summary>对“出发门槛”的贡献数量</summary>
    public int GateContribution => countsTowardGate ? Quantity : 0;

    /// <summary>一个穿戴体（成对装备时激活到工人身上的个体）</summary>
    [System.Serializable]
    public class WornVariant
    {
        [Tooltip("场景对象名（如 GloveWorn_Near）")]
        public string variantName = "";
        [Tooltip("贴图，留空=用本体 icon")]
        public Sprite icon;

        [Header("槽内摆放（未穿戴时与本体同位）")]
        public Vector3 localPos = new Vector3(0f, 0f, -1f);
        public Vector3 localScale = new Vector3(1f, 1f, 1f);
        public float localRotZ;
        public int sortingOrder;

        [Header("穿戴位置")]
        public string equipPointPath = "";
        public string attachNodePath = "";
        [Range(0f, 1f)] public float headHeightRatio = 0.92f;
        [Range(0f, 1f)] public float headHorizontalRatio = 0.5f;
        [Range(0f, 1f)] public float brimHeightRatio = 0.5f;
        public float equipAngleZ;
        public Vector2 equipOffset;
        public bool bringToFront = true;
        // 注意：穿戴缩放不在此配置 —— 装备瞬间本体会把 Equip Scale 同步给穿戴体（改本体一处即可）。
    }
}
