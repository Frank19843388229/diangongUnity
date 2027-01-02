# K32-02 10kV 柱上 2# 变压器跌落式熔断器故障处理（K3202）关卡设计

步骤文字来自监护人唱票口播，设备形态（柱上变压器台架 + 三联门 0.4kV 低压综合配电箱 401-2 / 411 / 410、跌落式熔断器 A/B/C、伸缩围栏 + 两块标示牌、风向牌）沿用 K32-03 现场。

## 入口与接入

| 项 | 位置 |
| --- | --- |
| 场景 | `Assets/Scenes/K3202/K3202.unity`（空场景，仅靠启动钩子运行时创建；guid `34e69d17798e49fd8d9d8798b7bfbd25`） |
| 脚本 | `Assets/Scripts/K3202/K3202TransformerLevel.cs`（只有本关配置与数据） |
| 基类 | `K32Shared.K32TransformerLevel`（→ `K31Shared.K31BaseLevel`），与 K32-03 共用全部流程/绘制/爬梯实现 |
| 关卡清单 | `Sence6LevelSelect.BuiltInLevels()` 中插在 K32-03 之前：「K32-02 10kV 柱上 2# 变压器跌落式熔断器故障处理」 |
| 打包场景表 | `LevelSelectBuildSetup.ScenePaths`、`ProjectSettings/EditorBuildSettings.asset`、`Assets/Settings/Build Profiles/Android™.asset` |
| AI 知识库 | `Assets/Resources/AI/k3202_knowledge.json`（13 条）；`AIAssistantBootstrap.LevelScenes` 登记 `K3202`；`SafetyQARig.KnowledgeBaseForScene` → `AI/k3202_knowledge`；`ApplySceneProfile` 同 K3203 悬浮位「柱上变压器 AI 助手」 |
| 素材 | 封面 `Assets/Resources/LevelCovers/K3202.jpg`；电工分层素材共用 `Assets/Resources/K32Shared/Worker/`；其余沿用 K3201/K3101/ClimbPole 资源 |

## 流程（8 个阶段，与 K32-03 同一套框架）

顶部阶段条：操作票 / 工器具 / 互检 / 复诵 / 安全措施 / 模拟倒闸 / 倒闸操作 / 整理场地。
阶段对应：1 完善操作票 → 阶段 1；2 选择工器具和仪器仪表 → 阶段 2；3 互检安全防护用品 → 阶段 3；4 倒闸操作执行监护复诵制度 → 阶段 4；5 倒闸操作安全措施 → 阶段 5；6 停电倒闸操作 / 7 处理故障 / 8 送电倒闸操作 → 阶段 6 模拟倒闸（23 步预演）+ 阶段 7 倒闸操作（20 步，现场顶部横幅按步骤切「停电倒闸操作」/「处理故障」/「送电倒闸操作」）；阶段 8 整理场地为项目统一收尾（收尾直接列队讲评）。

1. **操作票**（复用基类）：20 步票面显示 12 行（步骤 0,1,3,4,5,6,7,8,9,16,18,19），6 个空位（步骤 0,5,7,9,16,18）；备选池 6 正确 + 3 干扰（「先合中间相，后合两边相。」「停电时先拉两边相，后拉中间相。」「处理故障时取下熔管后不再装回。」）。
2. **工器具**（复用基类）：与 K32-03 相同 9 样必需 + 3 干扰。
3. **互检**（共用 `BuildPpe`）：6 项。
4. **复诵**（复用基类）：两轮唱票→复诵→确认→执行，`RuleStepTexts = { 退出 410 电容器组。, 合上 10kV 柱上 2#变压器高压侧跌落式熔断器。 }`。
5. **安全措施**（共用 `BuildMeasures`）：伸缩围栏 → 「止步，高压危险」→ 「在此工作」。
6. **模拟倒闸**（共用 `BuildSimulate`，23 步）：停电 → 处理故障 → 送电，见下。
7. **倒闸操作**（共用 `BuildOperate`，20 步）：见下。
8. **整理场地**（共用 `BuildFinish`）：5 样工器具拖回工具箱 → 结算。

## 20 步操作票（按唱票顺序）

1. 退出 410 电容器组。（Cap410Switch）
2. 拉开 411 出线开关。（Out411Switch）
3. 检查 411 出线开关确已拉开。（Out411Check）
4. 拉开 401-2 进线刀闸。（In401Handle）
5. 检查 401-2 进线刀闸确已拉开。（In401Check）
6. 拉开 10kV 柱上 2#变压器高压侧跌落式熔断器。（FuseA，多步：上风侧 → B → A → C）
7. 检查 10kV 柱上 2#变压器高压侧跌落式熔断器确已拉开。（FuseCheck）
8. 处理故障：装回跌落式熔断器熔管。（FuseTube）
9. 检查 401-2 进线刀闸在断开位置。（In401Check）
10. 合上 10kV 柱上 2#变压器高压侧跌落式熔断器。（FuseA，多步：上风侧 → A → C → B）
11. 检查 10kV 柱上 2#变压器高压侧跌落式熔断器确已合上。（FuseCheck）
12. 检查 10kV 柱上 2#变压器运行正常。（TransCheck）
13. 检查 10kV 柱上 2#变压器低压侧三相电压正常。（LvVoltageCheck）
14. 检查 411 出线开关在断开位置。（Out411Check）
15. 合上 401-2 进线刀闸。（In401Handle）
16. 检查 401-2 进线刀闸确已合上。（In401Check）
17. 合上 411 出线开关。（Out411Switch）
18. 检查 411 出线开关确已合上。（Out411Check）
19. 投入 410 电容器组。（Cap410Switch）
20. 取下 10kV 柱上 2#变压器工作区域围栏上“止步，高压危险”和“在此工作”标示牌，拆除围栏。（FenceSign）

- 跌落式熔断器：基类统一 `HandleFuseStep(key, closing)`。分闸（第 6 步）先拉中间相 B，再拉两边相 A、C；合闸（第 10 步）先合两边相 A、C，后合中间相 B；都要求先点「上风侧站位」。`opAtUpwind` 在首次站定后保持为真（第 10 步不再重复要求）。顺序错/没站上风侧只提示原因，不推进。
- 第 8 步处理故障：点高亮「跌落式熔断器熔管」卡片（`FuseTube`，初始文案「熔管熔断 · 待处理」，完成后「新熔管已装回 ✓」）。
- 现场初始状态（`InitialXxx` 钩子）：410 投入、411 合闸、401-2 合闸、跌落式熔断器三相合闸（运行状态）；`HasGroundingScene=false`（无 1#/2# 接地线、无电杆牌）；`UsesClimber=true` + `ClimberNeedsTop(step)=>step==5||step==7||step==9`（复用 K3203 的梯子 + 电工爬杆：第 6 步拉开熔断器、第 8 步处理故障装回熔管、第 10 步合上熔断器这三步电工爬到杆顶，其余步骤在地面/下杆）；`HasFuseTube=true`（画故障熔管卡片）。
- 现场顶部横幅：步骤 0~6「停电倒闸操作」，步骤 7「处理故障」，步骤 8~19「送电倒闸操作」(`OperatePhaseBanner`)。
- `ApplyStepState`：逐项置位状态（退出/拉开/检查/换熔管/合上/投入/拆围栏），由 K3202 类自己实现。

## 模拟倒闸 23 步（共用模拟屏，K3202 额外显示 `熔断器位置检查`、`411 状态检查`、`跌落式熔断器熔管` 三块卡片）

Cap410- → Out411- → ChkOut411 → In401- → ChkIn401 → FuseB- → FuseA- → FuseC- → ChkFuse → Tube → ChkIn401 → FuseA+ → FuseC+ → FuseB+ → ChkFuse → TransCheck → ChkOut411 → In401+ → ChkIn401 → Out411+ → ChkOut411 → Cap410+ → Fence。
- `SimTile(..., toggle:true)` 的卡片点击时按当前状态发 `X+ / X-` 意图；检查类卡片（`ChkIn401 / ChkOut411 / ChkFuse`）在被检查设备状态改变后自动清掉 ✓ 状态，需要重新检查。

## 与 K32-03 的关系（避免重复代码）

两关共用 `Assets/Scripts/K32Shared/K32TransformerLevel*.cs`：
- `K32TransformerLevel.cs`：阶段名/图标、`HasStage8=false` 等公共配置。
- `K32TransformerLevel.Data.cs`：所有虚拟配置钩子（见上）、共用状态字段、`ResetBoardState`、`OnStageEntered`、`DebugStageState`、工器具/互检/整理场地数据。
- `K32TransformerLevel.Stages.cs`：`BuildPpe`、`BuildMeasures`、统一模拟屏 `BuildSimulate / OnSimClick / ApplySim / ResetSimState`。
- `K32TransformerLevel.Operate.cs`：`BuildOperate`（按开关量画现场、按步骤给高亮与引导）、`OnK32OperateClick`、`HandleFuseStep`、`ExecuteOperateStep`、`BuildFinish`。
- `K32TransformerLevel.Climber.cs`：梯子 + 分层素材电工爬杆（`UsesClimber` 的关卡：K32-03 第 4 步拆接地线上杆，K32-02 第 6/8/10 步上杆操作熔断器）。

K32-03 子类配置：19 步操作票 / 15 步模拟屏 / `HasGroundingScene=true`（默认）/ `Initial*` 全分（默认）/ `IsFuseOpStep(s)=>s==7` / `FuseOpIsClose=>true` / `ClimberNeedsTop(s)=>s==3` / `OperatePhaseBanner=>"送电倒闸操作"` / 自己的 `ApplyStepState`。
K32-02 子类配置：20 步操作票 / 23 步模拟屏 / `HasGroundingScene=false` / `UsesClimber=true` / `ClimberNeedsTop(s)=>s==5||s==7||s==9` / `HasFuseTube=true` / `Initial*` 全合 / `IsFuseOpStep(s)=>s==5||s==9` / `FuseOpIsClose(s)=>s==9` / `OperatePhaseBanner` 三段 / 自己的 `ApplyStepState`。

## 验证

- 走查脚本：`AgentScripts/K32Probe.cs`（`State / Stage / Click / SimClick / Flags`，对 `K32Shared.K32TransformerLevel` 通用）、`AgentScripts/K3202Flow.cs`（`OpenK3202Scene / Full / Sim`，分别写 `Logs/k3202_op_flow.txt`、`Logs/k3202_sim_flow.txt`）。
- 结果：`Full` 20/20 完成（含第 6 步 B→A→C 分闸、第 8 步装回熔管、第 10 步 A→C→B 合闸）；`Sim` 23/23 完成；负向验证：未站上风侧点 FuseB 被拒、站上风侧后先点 FuseA 被拒（提示分闸顺序）；重编译无错、无新控制台报错。
- 截图：`Screenshots/k3202_ticket.png`、`k3202_operate_init.png`、`k3202_operate_openfuse.png`、`k3202_operate_fault.png`、`k3202_operate_done.png`、`k3202_sim_init.png`、`k3202_sim_done.png`。

## 说明 / 差异

- 参考流程里没有单独“模拟倒闸”和“整理场地”两个阶段，这是项目统一 8 阶段框架的复用；现场阶段顶部横幅按 6/7/8 分段标注。
- 操作票文字由监护人唱票口播整理；“开始故障处理 / 装回熔管 / 处理完毕”对应第 8 步。
- 停电/送电操作跌落式熔断器时台架上风向牌箭头向右；本关沿用 K32-03「上风侧在左、先点上风侧站位」的交互。
