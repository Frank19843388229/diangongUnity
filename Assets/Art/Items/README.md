# 粉色任务栏 · 加道具指南（数据驱动）

场景里的槽位、道具、穿戴体全部由**数据**生成，不要手动摆 `Content_item` 下的子物体。
改数据 → 菜单重建 → 保存场景，就是全部流程。

## 加一个新道具（5 步）

1. **放图**：把图片放进 `Assets/Art/Sprites/`，Import Settings 选 `Sprite (2D and UI)`
2. **建定义**：在 `Assets/Art/Items/` 右键 → `Create > 任务栏 > 道具定义`，命名建议与贴图一致
3. **填定义**（在 Inspector 里）：
   - `Item Name`：场景对象名（如 `反光背心_0`）
   - `Icon`：拖入贴图
   - 穿戴相关字段见下方表格
4. **登记**：选中 `task_board`，在 `TaskbarCatalog > Items` 数组里 `+` 并拖入你的定义
   （**数组顺序 = 槽位从左到右**）
5. **重建**：菜单 `Tools > 任务栏 > 从定义重建任务栏` → 确认 → 保存场景（`Ctrl+S`）

之后想调位置/大小/层级，**只改定义资产**，再点一次重建即可。

## 两种交互方式（Interaction）

| 方式 | 玩法 | 适用 | 数量 |
|---|---|---|---|
| `DragEquip` | 拖到工人身上穿戴（可成对 2→1→0） | 安全帽、手套、绝缘鞋 | 穿戴体数或 1 |
| `TapCollect` | 两步：①点槽位→飞到屏幕中央放大（背景压暗）；②再点中央=确认"已拿"并直接消失，点空白=飞回取消。不穿到身上 | 脚扣（第一场景只带走，第二场景才穿） | 固定 1 |

- 两者都可勾选 `Counts Toward Gate` 计入出发门槛。`TapCollect` 确认一次算 1 件。
- `TapCollect` 不用填穿戴字段（Equip Point / Worn Variants 等会被忽略），只要 `Icon`＋`Item Local Scale`（槽内展示）。
  确认后的中央提示文字/颜色用 `Collected Label` / `Collected Tint`。
- `TapCollect` 两步交互：点槽位→脱离底栏遮罩飞到屏幕中央放大、背景压暗；再点中央道具=确认（计入门槛、
  贴图直接消失、槽位空出），点空白处=飞回槽位取消。**确认后只关渲染、组件保留**，门槛仍能计数；
  底栏隐藏时才真正销毁（`TaskbarAutoHide.DestroyDepletedLeftovers`）。
- 运行时：`DragEquip` 由 `DragConfig` 处理，`TapCollect` 由 `TapCollectItem` 处理；
  `TaskbarBuilder` 按 `Interaction` 自动生成对应组件，门槛把"已穿戴"和"已拿"一起统计。

## 定义字段说明

| 分组 | 字段 | 含义 |
|---|---|---|
| 基本 | `Interaction` | `DragEquip`=拖到工人身上穿戴；`TapCollect`=两步点选收集（飞中央→再点确认消失，不穿戴） |
| 基本 | `Counts Toward Gate` | 是否计入"穿齐才出发"；装饰道具**取消勾选** |
| 槽内摆放 | `Item Local Pos/Scale/RotZ` | 道具在白方块里的位置、大小、旋转 |
| 渲染 | `Slot Sorting Order` | 槽内显示层级 |
| | `Visible Inside Pink Mask` | 勾选=拖出粉色区域被裁掉（穿戴体不勾选） |
| 穿戴位置 | `Equip Point Path` | 穿戴锚点（工人下的节点路径）；**留空**=按下面比例从工人包围盒取点 | 
| | `Attach Node Path` | 戴好后挂到的节点（骨骼动画时装备跟着动）；留空=挂工人根 |
| | `Head/Horizontal/Brim Ratio` | 锚点留空时的取点比例 + 贴图底边对齐 |
| | `Equip Scale / AngleZ / Offset` | 穿戴后的大小（y 负数=翻转）、角度、微调 |
| | `Bring To Front` | 穿戴后提到角色前面（远侧装备如右手套**不勾**） |
| 下颚带 | `Create Chin Strap` | 只有帽子类开启；配 `Ear Point Path` 和前/后挂点局部坐标 |
| 成对装备 | `Worn Variants` | **数量 >1 的道具**（如手套×2）：每个穿戴体的挂点/层级；留空=单件道具 |

常用节点路径（工人 `卡通工人侧面_0` 下）：

```
EarPoint                                耳朵（帽带汇合点）
Skeleton/Body/Head                      头（帽子挂点）
Skeleton/Body/ArmNear/HandPoint         近手（右手套锚点）
Skeleton/Body/ArmNear                   近手手臂（右手套挂点）
Skeleton/Body/ArmFar/HandPointFar       远手（左手套锚点）
Skeleton/Body/ArmFar                    远手手臂（左手套挂点）
Skeleton/LegNear/FootPoint              近脚脚底（绝缘鞋/脚扣锚点）
Skeleton/LegNear                        近腿（鞋/脚扣挂点，随腿摆动）
Skeleton/LegFar/FootPointFar            远脚脚底
Skeleton/LegFar                         远腿
```

## 穿戴缩放的重要坑（必读）

`Equip Scale` 不是世界缩放：装备瞬间道具还挂在槽位下，先按 `Equip Scale` 设局部缩放，
再"保持世界坐标"挂到骨骼上。所以**实际世界大小 ≈ Equip Scale × 槽位世界缩放**
（槽位世界缩放约 `x=3.16, y=2.14, z=1.32`，见 `TaskbarCatalog.slotScale` × Content 缩放）。

- 想要均匀的世界大小 `S`：设 `Equip Scale ≈ (S/3.16, S/2.14, 1)`。
  直接填 `S` 会得到放大 3 倍的巨型道具（第一版绝缘鞋就是这么变成巨靴的）。
- `Brim Height Ratio` 的底边对齐是按 `Equip Scale` 当世界缩放算的，和实际世界缩放不一致，
  脚部装备通常要用 `Equip Offset.y` 把鞋底补回地面。改完进播放模式截图核对最稳。

### 脚部装备示例

**绝缘鞋（DragEquip 成对）**：`Worn Variants` 数量 2（近脚 + 远脚），锚点用脚底节点、挂点用腿骨（随走路摆动）：

| 道具 | Equip Scale | 近脚 Equip Offset | 远脚 Equip Offset | 说明 |
|---|---|---|---|---|
| 绝缘鞋 | (0.174, 0.258, 1)≈世界0.55 | (0, 0.392) | (0, 0.392) | 膝高红靴，盖住腿自带的棕靴；工人朝左、靴头朝左，无需翻转 |

远侧穿戴体 `Bring To Front` 取消勾选、`Sorting Order` 设负值（如 -3），近侧勾选前置。

**脚扣（TapCollect）**：第一场景不穿戴，`Interaction=TapCollect`、`Worn Variants` 留空、
`Item Local Scale=(0.19, 0.281, 1)`（槽内世界显示约 0.6，邀请点击），`Counts Toward Gate` 勾选。
玩法：点槽位→飞到屏幕中央放大＋背景压暗；再点中央=确认"已拿"（计入出发门槛 1 件）并直接消失、槽位空出；
点空白=飞回槽位取消。中央放大比例/飞行时长/压暗颜色在 `TapCollectItem` 组件上
（`Inspect Screen Height` / `Fly Duration` / `Dim Color`，重建时用默认值）。
第二场景再做成对穿戴（届时可用 `脚扣_上半`/`脚扣_下半` 镜像贴图＋脚底锚点）。

## 不用你管的事（自动）

- **出发门槛**：`WorkerGearGate.requiredGear` = 目录里所有"计入门槛"的道具数量之和
  （当前 帽 1 + 手套 2 + 绝缘鞋 2 + 脚扣 1 = 6；脚扣是两步点选收集算 1 件）。加/减道具、改数量，门槛自动变，**手改这个数字会被重建覆盖**。
- **数量标签**：成对装备的道具自动生成 2→1→0 标签。
- **底栏显隐 / 滑动 / 遮罩裁剪**：`TaskbarAutoHide`、`ManualConveyor2D` 自动收集新道具。
- **回槽位**：没戴稳松手自动回到出生位置（重建时记录）。

## 常见问题

- **重建报"找不到节点"**：`Path` 拼写错了，按上面的节点路径表核对（区分大小写层级）。
- **重建报校验失败**：弹窗里会逐条列出（itemName 重复、icon 没填等），修完再点重建；
  **校验不通过时场景不会被改动**。
- **道具多了底栏滑不到头**：警告里会提示，把 `MaskBoard`/`Content_item` 上
  `ManualConveyor2D` 的 `maxX` 调大或缩小 `TaskbarCatalog > Slot Spacing`。
- **想微调槽位整体布局**：改 `TaskbarCatalog` 上的 `First Slot Local` / `Slot Spacing` / `Slot Scale`，
  再重建（不要手拖场景里的 Square）。

## 文件位置

```
Assets/Art/Items/
├─ 电工安全帽.asset          道具定义（数据）
├─ 00级低压绝缘手套.asset    道具定义（含 2 个穿戴体）
├─ 绝缘鞋.asset              道具定义（DragEquip，含 2 个穿戴体：近/远脚）
├─ 脚扣.asset                道具定义（TapCollect，两步点选收集，不穿戴）
├─ 绝缘鞋_侧面.png           绝缘鞋贴图
├─ 脚扣/脚扣_上半.png        脚扣贴图（第一场景展示用）
├─ 脚扣/脚扣_下半.png        脚扣镜像贴图（第二场景穿戴备用）
└─ README.md                 本文档
Assets/Scripts/UnityConfig/
├─ TaskbarItemDefinition.cs  定义的字段结构（含 Interaction 交互方式）
├─ TaskbarCatalog.cs         目录（挂在 task_board）
├─ DragConfig.cs             拖拽/穿戴运行时逻辑（DragEquip）
└─ TapCollectItem.cs         两步点选收集运行时逻辑（TapCollect）
Assets/Editor/
└─ TaskbarBuilder.cs         一键重建工具（菜单 Tools/任务栏）
```
