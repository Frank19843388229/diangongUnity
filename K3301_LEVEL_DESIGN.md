# K33-01 施工现场临时用电搭设 · 关卡设计与实现

参考视频：BV1SMJC6sE7r（泽众培训《新大纲 低压电工作业 实操考试 科目三 K33-01 施工现场 临时用电搭设》）。

## 1. 关卡目标

把临时用电搭设从进场到收工的整条流程做成 **8 个玩法各不相同的小游戏**，重点是「好玩」：
不计时、不判失败、不扣分，做错只清空连击并提示原因，结算按失误次数给 1～3 星。

- 顶部 8 个标签是全关进度条，金色圆圈 + 手形始终指向下一步该点的地方。
- 正确操作 `ScoreGood()`：连击 +1，音调随连击升高，连击 ≥3 在页面右上弹出「连击 ×N」。
- 错误操作 `ScoreBad(reason)`：连击清零、`mistakes++`、提示原因；不会中断流程。
- 星级：0 次失误 3 星，1～3 次 2 星，更多 1 星。只是纪念，不影响通关。

## 2. 玩法流程（8 个阶段）

`enum K33Stage { Ppe, Tools, Inspect, Cable, Wire, Test, Power, Finish }`

| # | 阶段 | 交互 | 判定 / 反馈 |
|---|---|---|---|
| 1 | 穿戴劳保 | 把安全帽卡片拖到工人头上 → 向右拖帽后旋钮调帽箍 → 点绝缘手套、绝缘鞋 | 帽箍要落在绿色区间（0.40～0.66）；墨镜、运动鞋是干扰项，点了会被提醒 |
| 2 | 备齐工器具 | 传送带上滑过 15 样工具，点一下飞进左侧工具箱 | 要接住 8 样（`ToolTable` 前 8 行：螺丝刀、尖嘴钳、剥线钳、万用表、万用表笔线、兆欧表、兆欧表线、接地电阻测试仪）；接得越多带速越快，漏掉的工具会再送回来，不会卡关 |
| 3 | 开箱检查 | 点箱门把手开门 → 把脱开的黄绿门地线线头拖到箱门接地螺钉 → 点歪掉的断路器卡牢 → 点橙色接地标记接好箱体接地 → 点漏保 T 按钮试跳、推回手柄复位 | 4 项检查单全部打勾；T 试验按钮要等三处隐患处理完才可以按 |
| 4 | 敷设电缆 | 按「当前回路」点电缆盘（五芯 / 四芯 / 三芯），或把盘拖到高亮的箱体上 | 选错提示「这条回路需要几芯」；选对后电缆沿箱外线槽逐段铺开，5 条回路依次进行 |
| 5 | 配电箱接线 | 剥线钳剥线头 → 尖嘴钳弯圆环 → 螺丝刀拧松螺钉（橙圈×）→ 选线芯颜色 → 点两个端子（或拖）→ 复紧 → 校验通过后贴接地标识、零排标识 | 单相配电箱（照搬 PowerBox 配电箱安装关的器件与布局）共 14 根，见第 4 节；全部接好且复紧才算校验通过，两张标识贴完进入下一步 |
| 6 | 线路检测 | 取万用表 → 打蜂鸣档 → 两表笔短接自检 → 两两测量查短路 → 收表；取兆欧表 → 开路 / 短路试验 → 摇 3 圈测绝缘 → 按顺序点 4 句汇报 | 四类（相间 / 相零 / 相地 / 零地）都要量到；汇报顺序错了会被提醒「要讲条理」 |
| 7 | 送电试运 | 摘「禁止合闸」警示牌 → 申请送电 → 按 `CloseOrder` 逐个合闸 → 照明箱漏保按 T 试跳并复位 → 申请停电 → 相反顺序分闸 | 合错 / 拉错提示「现在该操作哪一个」；电缆上出现流动的金色电流点，灯亮、电机转 |
| 8 | 停电收工 | 按与敷设相反的顺序点电缆牌收回 5 条电缆 → 点「清点齐全 · 装车」 | 工具飞回工具箱后弹出结算卡：星级、用时、失误、最高连击、要点回顾、再玩一次 / 返回选关 |

电缆按回路选型（`Cable.RunType = { 0, 2, 1, 2, 1 }`，0 = 五芯 YC-5×6，1 = 四芯 YC-4×4，2 = 三芯 YC-3×4）：

| 回路 | 电缆 | 线芯 |
|---|---|---|
| 总配电箱 → 分配电箱 | 五芯 | 黄 L1、绿 L2、红 L3、蓝 N、黄绿 PE |
| 分配电箱 → 照明开关箱 | 三芯 | 红 L、蓝 N、黄绿 PE |
| 分配电箱 → 动力开关箱 | 四芯 | 黄 L1、绿 L2、红 L3、黄绿 PE（动力箱不接零线） |
| 照明开关箱 → 照明灯 | 三芯 | 红 L、蓝 N、黄绿 PE |
| 动力开关箱 → 电动机 | 四芯 | 黄 U、绿 V、红 W、黄绿 PE |

## 3. 文件结构

```
Assets/Scenes/K3301/K3301.unity                          空场景（相机 / EventSystem / Canvas 全部运行时创建）
Assets/Scripts/K3301/K3301SitePowerLevel.cs              主逻辑：阶段状态机、Bootstrap、计分 / 连击、提示、Update 分发
Assets/Scripts/K3301/K3301SitePowerLevel.Ui.cs           界面基础件（PanelBox / Label / TextButton / 引导圆圈 / Toast）与顶栏
Assets/Scripts/K3301/K3301SitePowerLevel.Board.cs        配电箱绘制（Painter，含单相配电箱 PB）、端子、开关、导线走向、电缆走向、电流点
Assets/Scripts/K3301/K3301SitePowerLevel.Ppe.cs          阶段 1 穿戴劳保
Assets/Scripts/K3301/K3301SitePowerLevel.Tools.cs        阶段 2 工器具传送带
Assets/Scripts/K3301/K3301SitePowerLevel.Inspect.cs      阶段 3 开箱检查
Assets/Scripts/K3301/K3301SitePowerLevel.Cable.cs        阶段 4 电缆选型敷设 + 全场总览 BuildOverview
Assets/Scripts/K3301/K3301SitePowerLevel.Wire.cs         阶段 5 配电箱接线（线头准备、规则表、螺丝刀、线芯色卡、校验、贴标识）
Assets/Scripts/K3301/K3301SitePowerLevel.Test.cs         阶段 6 万用表 / 兆欧表 / 汇报
Assets/Scripts/K3301/K3301SitePowerLevel.Power.cs        阶段 7 送电 / 试跳 / 停电
Assets/Scripts/K3301/K3301SitePowerLevel.Finish.cs       阶段 8 收电缆 / 装车 / 结算
Assets/Scripts/K3301/K3301SitePowerLevel.Debug.cs        DebugStageState：按阶段转发到各阶段的调试输出
Assets/Resources/K3301/                                  本关新增贴图（断路器 / 漏保 / 电机 / 灯泡 / 警示牌 / 工具等）
Assets/Resources/LevelCovers/K3301.jpg                   选关封面
Assets/Resources/AI/k3301_knowledge.json                 AI 助手知识库（12 条，一个阶段一条左右）
```

界面全部运行时生成（Canvas 1920×1080，`CanvasScaler.Expand`），不依赖场景序列化组件；
`[RuntimeInitializeOnLoadMethod(AfterSceneLoad)] AutoBootstrap()` 里同时订阅了 `SceneManager.sceneLoaded`，
从选关页 `LoadScene("K3301")` 进入会由 `EnsureLevel()` 创建 `K3301SitePowerLevel` 对象。
手机端横屏由 `MobileAdapt` 统一强制，本关不另做竖屏布局。

## 4. 数据表（改题只改这里）

**接线规则** `Wire.RuleTable`（出线端, 出线端同组, 进线端, 进线端同组, 线芯, 说明）照搬 PowerBox 配电箱安装关的 `CheckWiring`，线芯 3 / 4 / 5 = 红 L / 蓝 N / 黄绿 PE：

| 颜色 | 根数 | 规则 |
|---|---|---|
| 红 L | 6 | `IN_L→S0T1`；`S0B1→S1T1`、`S0B1→S2T1`、`S0B1→S3T1`、`S0B1→S4T1`、`S0B1→S5T1` |
| 蓝 N | 4 | `IN_N→S0T2`；`S0B2→零线排`、`S1T2→零线排`、`S2T2→零线排`、`S3T2→零线排` |
| 黄绿 PE | 3 | `IN_PE→接地排`、`S1B1→接地排`、`BODY_PE→接地排` |

- 6 个器件在导轨上从左到右：总开关（2P）、电源保护（SPD）、厨卫插座开关（RCD）、房间插座开关（RCD）、照明一（1P）、照明二（1P）；箱外左侧是进线 L / N / PE 三个端子（`IN_L` / `IN_N` / `IN_PE`），右下橙色竖排是零线排（`TB1..TB6`，同组名 `TB`），左下是接地排（`PE1` / `PE2`，同组名 `PEB`），`BODY_PE` 是箱体接地螺钉。
- 零线排、接地排同组里接在任意一颗空螺钉上都算对（`MatchEnd`）；出线端规则写的是具体端子，总开关下出线火线 `S0B1` 要引出 5 根线，允许叠压。零线排 6 位、地排 2 位，做界面时按空位优先引导（`SideReady` / `FindLooseEnd`）。
- 红色相线、蓝色零线、黄绿底线不能混接；接线交互遵循 `WIRING_SCREWDRIVER_STANDARD.md`（拧松出橙圈 → 接线 → 复紧后校验）。
- 端子表在 `Board.cs` 的 `AddTerm(...)`（单相配电箱用 `BoxKind.PB`，坐标是箱体内容坐标，原点在 PB 箱壳外沿左上角，箱外进线区用负坐标）。阶段 3 的 `Z_DOOR` 等旧箱体端子仍保留给前面的阶段使用。
- 其余旧箱体（Z / F / L / D 等总览小箱）仍用于阶段 4 / 7 / 8 的总览绘制，但阶段 5 不再在它们上面接线。

**开关**（`Board.cs`，id → 名称）：`Z_QF` 总断路器、`Z_RCD` 总漏电保护器、`F_QF` 分箱总开关、`F_P` 动力支路开关、`F_L` 照明支路开关、`D_QF` / `D_RCD` 动力箱开关 / 漏保、`L_QF` / `L_RCD` 照明箱开关 / 漏保、`M_SW` 设备开关。
送电顺序 `Power.CloseOrder = Z_QF, Z_RCD, F_QF, F_P, D_QF, D_RCD, M_SW, F_L, L_QF, L_RCD`，停电按相反顺序。

**收回顺序** `Finish.ReelOrder = 4, 3, 2, 1, 0`（电动机电缆 → 照明灯电缆 → 动力箱进线 → 照明箱进线 → 主电缆）。

**汇报** `Test.ReportLines` 四句话按 0 → 1 → 2 → 3 的顺序点才算对（线路检查完毕 → 无短路 → 绝缘合格 → 请示送电）；`ReportOrder = 2, 0, 3, 1` 只是四张句子卡的摆放位置（故意打乱）。

## 5. 布局要点（页面坐标，左上原点）

- `PageW/PageH = 1920×1080`；顶栏 + 任务条占 0～186，内容区 `ContentY = 186`、`ContentH = 812`（下沿 998），以下留给 Toast 和右下角的 AI 助手按钮。接线阶段隐藏任务条，版心从 110 开始。
- 箱体内容尺寸：总箱 440×660、分箱 560×640、照明箱 / 动力箱 400×330、灯 / 电机 200×300；黄色箱壳边框 `BoxPad = 18`。
- `BuildOverview(k, top)`：全场总览，三级箱左右排列（总箱 → 分箱 → 上照明箱 / 下动力箱 → 上灯 / 下电机），箱间留 84 的线槽，整体水平居中。送电、收工用默认 0.8 倍 / 上沿 236；敷设阶段用 0.86 倍 / 上沿 186。
- 穿戴劳保：工人在 (300, 200) 起 0.77 倍合成；用品架 (640, 194) 起；右侧检查单 / 松紧表 / 要点三块面板在 x = 1340、宽 540；用品卡 300×204。
- 开箱检查：总箱 1.15 倍放在 (60, 196)；检查单 (660, 196, 580, 282)，要点 (660, 498, 580, 300)，口述 (1270, 196, 620, 602)。
- 敷设电缆：电缆盘架 (30, 862, 1860, 128)，回路卡在架内右侧。
- 配电箱接线：单相配电箱 PB（`BoxKind.PB`，箱壳 1040×690，箱外左侧留 132 的进线区，原点在箱壳外沿左上角）居中放大铺满版心；右侧面板上方是参考电路图（`PowerBox/ref_schematic`，可点开放大），下方在接线 / 贴标识阶段变成说明与贴标识区（接线时显示红 / 蓝 / 黄绿三条规则）。底部工具栏 (30, 898, 1860, 100)：螺丝刀按钮 (44, 906, 250, 84)，线芯色卡 x = 314 + i×142（只列红 L、蓝 N、黄绿 PE 三张）。进入阶段先弹出「接线前准备 · 加工导线线头」卡：剥线钳、尖嘴钳两张按钮，点工具再点导线两端完成剥线、弯圆。
- 线路检测：左侧总箱 0.86 倍在 (40, 186)；步骤清单 (480, 186, 420, 704)；仪器区 (930, 186, 950, 704)，万用表机身 (1010, 198, 800, 660)、兆欧表机身 (990, 208, 860, 620)；「收表」按钮 (700, 912, 520, 76)。
- 送电 / 收工：操作栏 (30, 866, 1860, 126)；送电的 10 个开关芯片 x = 44 + i×154，主按钮 (1604, 906, 262, 70)；收工的「清点齐全 · 装车」在 (1440, 906, 426, 70)。
- 结算卡 (480, 196, 960, 690)。

## 6. 导线与电缆走向

箱与箱之间的导线（`Board.WirePath`）走 **箱外线槽的正交折线**（圆角 `RoundPath`），不压在器件上。每根线按两端端子的位置归类（`RouteOf`，出线端 / 进线端由端子决定，与玩家先点哪头无关）：

- `Around`：出线在箱底排、进线在另一只箱顶排 → 底部线槽 → 两箱间隙 → 顶部线槽；本段有 `Cross` 线时改走右箱外侧。
- `Cross`：左箱铜排右侧出线、进到右箱铜排下方 → 横穿两箱间隙后南下，从铜排下方进入。
- `InnerEast`：分配电箱中部的 N / PE 排出线、进线箱顶 → 沿箱内侧北上 → 穿间隙 → 顶部线槽。
- `Bezier`：其余（开关箱出线 → 灯 / 电机端子）直接拉弧线。

**车道按规则表算，不按已放的线算**（`LaneInfo` / `CountRoute`），所以先接哪根、后接哪根，同一根线的位置都不变；竖槽与上槽用统一的车道序号（西 → 东 = 北 → 南），保证同回路的线不交叉。

电缆（`Board.Port` → `PortLane` → `CablePath`）：每条回路的两个出线口是内容坐标 + 方向，车道号决定它在线槽里的偏移；`DrawCable` 画带条纹的电缆段和 110×26 的电缆牌，`SetCableEnergized(run, on)` 在电缆上放流动的金色电流点。

## 7. 接入（新增关卡必改的几处）

1. `Assets/Scripts/Scene/Sence6LevelSelect.cs` → `BuiltInLevels()` 的 K33-01 条目（icon = Bolt，voltage = Both）。
2. `Assets/Scenes/sence6/LevelSelect.unity` → 序列化的 `levels` 清单同步。
3. `ProjectSettings/EditorBuildSettings.asset` 与 `Assets/Settings/Build Profiles/Android™.asset` 的场景列表，以及 `Assets/Editor/LevelSelectBuildSetup.cs` 的 `ScenePaths`。
4. AI 助手三处：`Assets/Resources/AI/k3301_knowledge.json`、`AIAssistantBootstrap.LevelScenes`、`SafetyQARig` 的 `KnowledgeBaseForScene` 与 `ApplySceneProfile`（按钮位置 + `profileTitle`）。

## 8. 实现注意（踩过的坑）

- **阶段推进一律走 `NextStageLater(秒)`**：内部记下 `stageEpoch`，延时到了发现阶段已变就丢弃。直接 `StartCoroutine` 延时跳关，在「最后两个工具几乎同时接到」「重开」时会出现连跳两关或把新一轮带偏。
- 每个阶段有自己的完成标志（`toolsDone` / `inspectDone` / `ppeDone` / `cableDone` / `wireAdvancing` / `packing`），进回调先判标志，防止一次操作触发两次完成。
- `ResetLevel` 会 `StopAllCoroutines()` 并清掉 Toast；敷设协程另外用 `boardSerial` 守卫，界面重建后旧协程自行退出，不再碰已销毁的 Image。
- 跨 partial 的 `static readonly` 字段初始化顺序不确定：引用别的静态颜色（如 `WireL1`）的调色板必须写成 **静态属性**，否则拿到透明色（电缆盘线芯点曾因此看不见）。
- 动态字体下 uGUI 的 Text 遇到「中文 + 数字 / ASCII」混排会在字体块边界提前换行，会换行的提示文案尽量少夹 ASCII。
- 进度 / 提示只统计配电箱 14 根线规则（`Rule.done`），零线排 / 接地排同组端子按组匹配（`MatchEnd`、`SideReady`、`FindLooseEnd`）；同组端子先找没压线的空位，都占满了才允许叠压。
- 兆欧表刻度是左 ∞ 右 0，指针角度要按 `FacePoint`（x = 圆心 − sin·r）算，镜像了合格区就反了。
- `UpdateTestReadout` 在表笔列表为空时直接返回；接线阶段用 `wirePhase`（Prep / Wiring / Sticker / Done）区分进度，`wireAdvancing` 置位后重建界面不能再允许操作。
- 阶段 5 的器件贴图新增 `Assets/Resources/K3301/breaker_1p.png`、`spd_2p.png`（从 PowerBox 复制并重新生成 guid），其余仍复用 `K3301/` 与 `PowerBox/` 资源。
- 阶段 2 工具表、阶段 8 清点卡片都用 `NeedToolCount = 8`，收工栏 8 张卡按卡宽 152 / 间距 156 排在工具箱（x = 1320）左侧。
- AI 抽屉标题来自 `SafetyQARig.profileTitle`（`ApplySceneProfile` 按关卡设置）。以前写死在 `BuildUI` 里，同风格的 K32-01 / K33-01 会串标题。
- 项目关闭了 Reload Domain：播放中改脚本只会热重载，不会重跑 `Start()/Build()`，改完要停止播放 → 重新编译 → 再播放。

## 9. 调试钩子（仅 `UNITY_EDITOR`）

`unity-cli` 的 `simulate_pointer` 打不到运行时生成的 uGUI，自动化用 `K3301SitePowerLevel` 上的编辑器钩子直接驱动逻辑：

| 钩子 | 作用 |
|---|---|
| `DebugState()` | `stage / mistakes / combo / time` + 当前阶段的详细状态 |
| `TestClick(x, y)` / `TestDrag(x1, y1, x2, y2, steps)` | 按页面坐标点击 / 拖拽（走各阶段自己的命中判定） |
| `TestCatchAll()` | 传送带上的工具全部接住 |
| `TestPrep()` / `TestTerm(id)` / `TestCore(core)` / `TestScrewMode()` / `TestAutoRun()` | 配电箱接线：完成线头准备 / 点端子 / 选线芯 / 拿放螺丝刀 / 按规范自动接完全部 14 根 |
| `TestSticker(which)` | 贴标识：0 接地标识、1 零排标识 |
| `TestPick(idx)` / `TestGear(g)` / `TestProbeTo(which, termId)` / `TestCrank(turns)` / `TestReport(idx)` / `TestStow()` | 线路检测各步 |
| `TestSign()` / `TestPowerButton()` / `TestSwitch(id)` / `TestTrip(id)` | 送电阶段 |
| `TestReel(run)` / `TestPack()` | 收工阶段 |

调用方式（`unity-cli command script eval`）：

```csharp
var l = UnityEngine.Object.FindAnyObjectByType<K3301.K3301SitePowerLevel>();
return l == null ? "no level" : l.DebugState();
```
