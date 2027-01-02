# K32-03 10kV 柱上 2# 变压器倒闸操作（K3203）关卡设计

参考视频：<https://www.bilibili.com/video/BV1o5xs6FENH>（10kV 柱上 2# 变压器检修结束后送电倒闸操作演示）。

## 入口与接入

| 项 | 位置 |
| --- | --- |
| 场景 | `Assets/Scenes/K3203/K3203.unity`（只有 Main Camera，关卡由启动钩子运行时创建） |
| 脚本 | `Assets/Scripts/K3203/K3203TransformerLevel.cs`（只有本关配置）；实现全部在共用基类 `Assets/Scripts/K32Shared/K32TransformerLevel*.cs`（与 K32-02 共用） |
| 基类 | `K32Shared.K32TransformerLevel`（→ `K31Shared.K31BaseLevel`，与 K31-06 同一套 8 阶段框架；K32-02 / K32-03 共用） |
| 关卡清单 | `Sence6LevelSelect.BuiltInLevels()` + `LevelSelect.unity` 序列化条目 |
| 打包场景表 | `LevelSelectBuildSetup.ScenePaths`、`ProjectSettings/EditorBuildSettings.asset`、`Assets/Settings/Build Profiles/Android™.asset` |
| AI 知识库 | `Assets/Resources/AI/k3203_knowledge.json`；`AIAssistantBootstrap.LevelScenes` 登记 `K3203`；`SafetyQARig.KnowledgeBaseForScene` 映射；`ApplySceneProfile` 设按钮与抽屉标题「柱上变压器 AI 助手」 |
| 资源 | `Assets/Resources/K3203/tool_goggles.png`（护目镜，复制自 K3201 墨镜贴图占位）、`Assets/Resources/LevelCovers/K3203.jpg` |

场景 guid：`e7dfa98d8ba7055e2f5df995f2ecd180`。

## 流程（8 个阶段，不计分、不计时、不终止）

顶部阶段条 8 个标签：操作票 / 工器具 / 互检 / 复诵 / 安全措施 / 模拟倒闸 / 倒闸操作 / 整理场地。
操作错误只 `ScoreBad` 提示原因，不扣分、不终止。调试跳关 `GoStage()` 时 `HasStage8 = false`，`Fault` 自动重定向到 `Finish`。

1. **操作票**（复用 K31BaseLevel）：12 行票面、6 个空位（`TicketRowsShownK` / `TicketBlankSteps = {0,6,8,12,16,18}`），9 张备选操作卡片（6 正确 + 3 干扰项）。点/拖备选操作填下一个空，填满后签字提交。
2. **工器具**（复用 K31BaseLevel）：12 张卡片，需选 9 样：绝缘操作杆、高压验电器、接地线、标示牌、绝缘手套、绝缘靴、安全帽、护目镜、工作服；干扰项：万用表、钳形电流表、墨镜。
3. **互检**（自定义 `BuildPpe`）：两名工人互检 6 项（安全帽帽带、长发、工作服、绝缘手套、绝缘靴、护目镜），点操作人身上号码牌或右侧清单，6 项完成后自动进入下一阶段。
4. **监护复诵**（复用 K31BaseLevel）：两轮对话气泡，唱票→复诵→确认→执行。
5. **安全措施**（自定义 `BuildMeasures`）：拖拽 3 件物品：伸缩围栏 → 围栏上挂「止步，高压危险」→ 围栏出入口挂「在此工作」。围栏装好后出现「在此工作」目标区。现场按视频外观绘制：左为 10kV 柱上变压器，右为 **一个** 0.4kV 低压综合配电箱（三扇门：左计量门 / 中 401-2·411 门 / 右 410 门，`DrawLvBox`）。
6. **模拟倒闸**（自定义 `BuildSimulate` / `TickSimulate`）：15 步模拟屏，先拆地线取牌，再合跌落式熔断器（A → C → B），检查变压器与低压三相电压，合 401-2 刀闸、411 出线开关，投入 410 电容器组，最后拆围栏与标示牌。点错设备抖动并提示当前应点项。
7. **倒闸操作**（自定义 `BuildOperate`）：左操作票面板 + 右现场设备，19 步操作票（`TicketSteps` / `TicketTargets`）。现场同样按视频绘制：柱上变压器 + 跌落式熔断器 + 三联门低压综合配电箱（401-2 / 411 / 410 都是同一箱体上的门，不是三台独立柜子）。第 8 步需先点「上风侧站位」，再依次点 A 相、C 相、B 相（`onK3203OperateClick` 的 `opStep == 7` 特殊分支）；其余步骤直接点高亮设备/标牌（`StepTargets[opStep]`）后 `ApplyStepState(opStep)` 更新现场状态。19 步全部完成后出现下一步按钮。
8. **整理场地**（自定义 `BuildFinish`）：拖 5 样工器具（绝缘操作杆、高压验电器、接地线、标示牌、伸缩围栏）回工具箱，全部收回后点「列队收工 · 完成 →」显示结算页（再玩一次 / 返回选关大厅）。

## 19 步操作票

1. 拆除 401-2 进线刀闸变压器侧 1#接地线。（Wire401）
2. 取下 401-2 进线刀闸操作把手上「已接地」标示牌。（Sign401Ground）
3. 取下 401-2 进线刀闸操作把手上「禁止合闸，有人工作」标示牌。（Sign401NoClose）
4. 拆除 10kV 柱上 2# 变压器高压侧跌落式熔断器变压器侧验电接地环 2#接地线。（WireFuse）
5. 取下电线杆上「已接地」标示牌。（PoleSignGround）
6. 取下电线杆上「禁止合闸，有人工作」标示牌。（PoleSignNoClose）
7. 检查 401-2 进线刀闸在断开位置。（In401Check）
8. 合上高压侧跌落式熔断器：上风侧站位 → FuseA → FuseC → FuseB。
9. 检查高压侧跌落式熔断器确已合上。（FuseCheck）
10. 检查 10kV 柱上 2# 变压器运行正常。（TransCheck）
11. 检查低压侧三相电压正常（380V/220V）。（LvVoltageCheck）
12. 检查 411 出线开关在断开位置。（Out411Check）
13. 合上 401-2 进线刀闸。（In401Handle）
14. 检查 401-2 进线刀闸确已合上。（In401Check）
15. 合上 411 出线开关。（Out411Switch）
16. 检查 411 出线开关确已合上。（Out411Check）
17. 投入 410 电容器组。（Cap410Switch）
18. 取下围栏出入口处「在此工作」标示牌。（WorkSign）
19. 取下围栏上「止步，高压危险」标示牌并拆除围栏。（FenceSign）

## 实现与设计差异 / 说明

- 工器具「护目镜」贴图 `K3203/tool_goggles.png` 目前是 `K3201/tool_sunglasses.png` 的复制占位，可替换为真实护目镜图。
- 封面 `K3203.jpg` 为 1200×750 的关卡截图（由 1920×1080 的 game_view 截图缩放）。
- 第 7 阶段从调试钩子直接跳入且阶段 5 未做过任何安全措施时，`OnStageEntered(Operate)` 自动置 `fenceSet / signFenceHung / workHereSet = true`，保证第 18/19 步有牌可拆。
- `K31BaseLevel` 的 `BuildPpe` / `BuildSimulate` / `TickSimulate` / `BuildOperate` / `BuildFinish` / `DebugStageState` 为 virtual（纯新增、不改变原有 K31 关卡行为）；`K31UiBase` 已有 `Draggable`、`HookButton`、`PageRect` 等辅助方法。
- 2027-01-02 用户对照视频指出「视频里没有这个啊」后，已把第 7 步、第 5 步里原先画成三台独立模块柜的 401-2 / 411 / 410 改成视频里的形态：一个三联门 0.4kV 低压综合配电箱（`DrawLvBox`）；并修正第 7 步第 11 步目标键 `LvVoltCheck` → `LvVoltageCheck`（`StepTargets[10]` 里是这个键名，之前会卡在第 11 步）。
- 阶段 8 的 5 个拖拽卡片矩形与计数使用 K3203 自有字段 `finishPackedK` / `finishChipRectsK` / `finishPackedCountK`，避免与基类字段重名（曾出现 `TicketRowsShown` / `RuleStepTexts` 重名编译错误，已用 K 后缀区分）。

## 第 7 阶段现场：梯子 + 电工爬杆动画

实现文件：`Assets/Scripts/K3203/K3203TransformerLevel.Climber.cs`（partial class，新增文件）；基类 `K31BaseLevel.Stages3.cs` 的 `TickOperate` 由 `protected void` 改为 `protected virtual void`（纯新增 virtual，不改变 K31 关卡行为），K3203 覆写它每帧驱动爬梯。

- 梯子：靠在左电杆（x=420）左侧，梯脚 (320,700) 地面线，梯顶 (417,140) 横担处，倾斜角约 9.8°，金色绝缘梯（两根梯梁 + 每 30px 一根横档 + 深色梯脚/梯顶帽），画在「左立柱 / 右立柱 / 横担」之后、跌落式熔断器卡片之前。
- 电工：用项目现成的电工分层素材（原图 `Assets/Art/Characters/Worker/worker_*.png`，运行时副本在 `Assets/Resources/K3203/Worker/`）拼骨骼人——头、躯干、左右腿、左右手臂（手臂按袖口裁成上臂 `arm_*_upper` + 前臂带手 `arm_*_lower`，共 8 张）。每段精灵以关节为轴心（`RectTransform.pivot` 放在肩 / 袖口 / 掌心 / 腰 / 颈 / 髋的像素位置），`ArtScale=0.053` 时整人约 148px 高。整人随梯子倾角一起倾斜（`climberTilt`），髋部由 `climbT`（0=梯脚地面，1=杆顶）沿梯子中线滑动（`ClimberHipGround=496`、`ClimberHipTop=104`，保证站地面时鞋底正好落在梯脚、到顶时手能探到梯顶横档）。
- 姿态：手臂用两段 IK（`SolveTwoBone`，肩→肘 37.9px、肘→掌心 21.5px），掌心目标为两侧梯梁 `x=±20`，沿梯高度随 `climbPhase` 一上一下交替（`80 ± 11`，停下时收到 84 的居中握梯位）；右手上探时右腿抬起（对侧协调），腿为整段精灵绕髋轴旋转 ±7° 并纵向压短 11% 表现屈膝，静止时只有呼吸/微晃，停下时 `climbGait` 平滑收势。爬梯时步态相位 `climbPhase += Δ沿梯距离 / ClimbStride(78)`。
- 素材处理：腿素材顶端的皮肤色切面（大腿横截面）在 `Resources` 副本里改涂成裤子色，避免从马甲下摆两侧露出肉色；原图 `Art/Characters/Worker` 未改。
- 与操作票联动：`opStep` 进到 3（第 3 步做完、进入第 4 步「拆 2# 接地线」）时电工才开始上杆，`ClimbSeconds=3.0s` 到顶；`want = (opStep == 3)`，在杆顶拆 2# 接地线，**拆完接地线（`opStep` 到 4）立刻下杆**，约 3s 回到地面，第 5、6 步（取电杆标示牌）及以后都在地面完成。到顶 / 落地各弹一条 Toast。
- 拦截：仅第 4 步（`opStep == 3`，`ClimberNeedsTop`，拆 2# 接地线）要求电工在杆顶——还没到顶时点目标不判定、不惩罚，只提示「电工正在沿梯子往上爬，到杆顶后再操作」；到顶后再点即正常执行。下杆途中的第 5、6 步不拦截。`OnK3203OperateClick` 开头做此检查。
- 调试跳阶段：`OnStageEntered(Operate)` 调 `SnapClimberForStage()` 按当前 `opStep` 一次性摆位（`opStep == 3` 直接在杆顶，其余在地面）。`ResetBoardState` 重置 `climbT / climbPhase / climbIdle / climbGait`。
- 布局微调：为避免梯子和人物压住原来的「1# 接地线」卡片，`Wire401` 卡片从 (238,360) 移到 (440,250)（左电杆与变压器之间）。
- 调试：`DebugState()` 末尾追加 `climb=<climbT>`；走查脚本 `AgentScripts/K3203ClimbProbe.cs`（`Stage / Pose / Climb / Click / Advance`）与 `AgentScripts/K3203ClimbFlow.cs`（`Run` 跑单次上/下杆时间线写 `Logs/k3203_climb_flow.txt`，`Shoot` 按时间点抓帧到 `Screenshots/climb_N.png`，`Full` 自动走完 19 步验证拦截与恢复）。

## 调试钩子

- `StageManager` 无 JSON 映射；运行时用 `UnityEngine.Object.FindAnyObjectByType<K3203.K3203TransformerLevel>()`。
- `GoStage(K31Stage.X, false)` 跳阶段；`DebugState()` 输出：`stage / opStep / opPhase / fuse / upwind / wire / signs / in401 / out411 / cap410 / fence / fenceSign / workSign / simStep / inspectedK / packedK`。
- 阶段 7 点击入口 `OnK3203OperateClick(string key)`，阶段 6 `OnK3203SimClick(string key)`，阶段 3 `OnClickPpeSpot(int idx)`。
- 项目关闭了 Reload Domain：改脚本后必须停止播放 → `script recompile` → 重新开始播放。

## 2027-01-02 重构：抽出 K32 共用基类（配合新增 K32-02）

- 实现从 `Assets/Scripts/K3203/K3203TransformerLevel.*.cs`（Data / Stages / Operate / Climber 四个 partial）整体迁到 `Assets/Scripts/K32Shared/K32TransformerLevel.*.cs`（`namespace K32Shared`，`abstract partial class K32TransformerLevel`），K3203 目录只留 `K3203TransformerLevel.cs` 配置子类（标题、操作票 19 步及 6 空/备选池、模拟屏 15 步、`ApplyStepState` 等）。
- 基类通过 Data.cs 的虚拟钩子描述差异：`HasGroundingScene`（接地线/电杆牌场景，默认 true）、`UsesClimber`（梯子+爬电工，默认同 HasGroundingScene）、`HasFuseTube`（故障熔管）、`InitialCap410On / InitialOut411Closed / InitialIn401Closed / InitialFuseClosed`（默认全分 = K32-03 待送电）、`IsFuseOpStep(step) / FuseOpIsClose(step)`、`ClimberNeedsTop(step)`、`StepExtraNote(step)`、`OperateTips`、`OperatePhaseBanner(step)`、`SimSteps / SimExpect` 等。K32-03 只需重写 `IsFuseOpStep(s)=>s==7`、`FuseOpIsClose=>true`、`ClimberNeedsTop(s)=>s==3`、`OperatePhaseBanner=>"送电倒闸操作"` 与 `ApplyStepState`。
- 现场操作点击入口改名 `OnK32OperateClick`（避免与 `K31BaseLevel.OnOperateClick` 同名遮蔽，反射调用曾误命中后者）；熔断器分/合闸统一由 `HandleFuseStep(key, closing)` 处理（合闸 A→C→B，分闸 B→A→C，均需先站上风侧）；检查条文字由状态函数生成（`FuseCheckLabel / In401CheckLabel / Out411CheckLabel`）。
- 模拟屏统一为一套状态机 + 一套屏面（`SimTile` 增加 `toggle` 支持，按当前状态发 `X+ / X-` 意图；K32-02 额外画 `ChkFuse / ChkOut411 / Tube` 三块卡片）。
- 电工分层素材从 `Resources/K3203/Worker/` 移到 `Resources/K32Shared/Worker/`。
- 回归：`K3203ClimbFlow.Run` 时间线（第 4 步上杆拆线 → 立即下杆 → 6.05s 落地）与 `Full` 19/19 全部通过；走查脚本反射的方法名同步改为 `OnK32OperateClick`。
