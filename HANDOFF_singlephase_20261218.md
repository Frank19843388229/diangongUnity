# 单相照明接线关卡（SinglePhaseWiring）改动记录 · 2026-12-18

> 记录 2026-12-18 对「单相照明接线」关卡做的全部改动：器件排版、任务系统、接入关卡选择器、
> 从选关页进入失效的修复，以及对其余 8 个关卡的同类问题排查结论。

---

## 0. 一句话现状

单相照明接线关卡已作为 **09 号关卡**接入关卡选择器，桌面 / 手机横屏两套排版，带 4 步任务清单、
用时 / 失误统计与评分结算；从选关页进入、26 根导线全接完校验通过、返回选关全部实测通过；
其余 8 个关卡没有同类问题。

---

## 1. 器件排版（铺满左右，按参考图分组）

文件：`Assets/Scripts/SinglePhaseWiring/SinglePhaseWiringLevel.cs`

- `WideLayoutNames`：13 个器件根对象名（顺序固定）。
- `WideLayoutPos`（**桌面**，宽高比 < 1.8，三排）：

  | 排 | 器件（世界坐标 x, y） |
  |---|---|
  | 上排 | 电度表 (-2.25, 2.98)、镇流器 (0.75, 3.62)、日光灯管 (3.05, 2.22) |
  | 中排 | QF1 (-7.15, -0.78)、漏电保护器 QF2 (-4.25, -0.78)、QF3 (-1.35, -0.78)、接线端子排 (1.9, -0.72)、灯泡 (7.45, -2.5) |
  | 下排 | PE 排 (-7.05, -3.8)、五孔插座 (-4.25, -3.8)、S1 (-1.35, -3.8)、S2 (1.55, -3.8)、S3 (4.45, -3.8) |

- `MobileLayoutPos`（**手机横屏**，宽高比 ≥ 1.8，两排，底部接线工具条占 25% 高度）：
  - 上排：电度表 (-7.08, 1.45)、QF1 (-4.5, 1.45)、QF2 (-2.344, 1.45)、QF3 (-0.1865, 1.45)、灯泡 (1.947, 1.45)；
    右侧列自上而下：日光灯管 (5.909, 2.60)、镇流器 (5.909, 1.08)、接线端子排 (5.909, -0.30)
  - 下排（y = -1.86）：PE 排 (-7.18)、五孔插座 (-3.39)、S1 (0.175)、S2 (3.765)、S3 (7.355)
- `ApplyWideLayout()` 在 `Build()` 里按 `IsMobileUi()` 选表摆放；端子由 `BuildTerminals()` 按器件位置实时计算，跟着器件走。
- 相机适配 `ApplyCameraFit()` 手机分支：`halfW = 9.0f, halfH = 3.25f, cx = -0.45f, cy = 0.25f`（桌面保持 ortho 5、位置 0,0）。
- 端子视觉：`TermVisualScale()` 手机端 `1.5f`（原 2f 太挤）；镇流器 4 号环标签移到左侧，避免和端子排顶边相碰。
- 场景文件 `Assets/Scenes/SinglePhaseWiring/SinglePhaseWiring.unity` 的 `m_LocalPosition` 已同步为桌面三排坐标；
  `Assets/Editor/SinglePhaseWiringLayout.cs` 提供菜单 **工具 → 单相接线 → 重排元件（铺满左右）**，并在打开场景时自动补一次。

### 修改排版后的正确操作顺序

项目关闭了 Enter Play Mode 的 Reload Domain：**播放中改脚本触发的是热重载，不会重跑 `Start()/Build()`**，
会出现「旧坐标 + 新相机」的半状态。必须：停止播放 → 重新编译 → 再进入播放。

---

## 2. 任务系统（对齐其他关卡的模式）

参考接地电阻（`EarthTesterLevel`）、配电箱（`PowerBoxLevel`）、触电急救（`LowVoltageShockRescue`）等关卡的通行做法，
全部写在 `SinglePhaseWiringLevel.cs`：

- **4 步任务清单**（`TaskStepTitles`）：① 拧松端子 ② 连接导线 ③ 复紧螺钉 ④ 检查接线；
  每步三态：待做（灰）/ 当前（蓝底加粗 + 左侧蓝条）/ 已完成（绿底 ✓）。
  - 桌面：左上角说明卡内竖排清单 + 进度条 + 一行「用时 / 失误 / 完成」。
  - 手机：左侧「说明」抽屉内同样竖排清单；顶部「进度」抽屉为「已接导线 x / 26 + 4 个横排步骤 chip + 统计 + 重置 / 全屏」。
- **手机左上角任务卡**：标题 = 当前步骤名（如「③ 复紧螺钉」），正文 = 当前该做什么（如「已接 5 / 26」「还剩 46 个」），
  底部「用时 00:00 · 失误 0」+ 4 段步骤条。
- **用时**：首次操作（拿螺丝刀 / 拧松 / 选颜色 / 接线）起算，校验通过停表。
- **失误**：每次点「检查接线」未通过（缺线 / 颜色不对 / 多余线 / 有端子未复紧 / 没接线就点检查）失误 +1，桌面端数字变红并闪一下。
- **评分**：`TaskScore(seconds) = clamp(100 - 失误×10 - max(0,(秒-180)/15)×2, 0, 100)`。
- **结算弹窗**：原有「接线正确！」基础上增加「全部 26 根导线校验通过」和一行
  「用时 mm:ss　失误 n 次　评分 xx」，0.22 秒淡入 + 缩放动画。

---

## 3. 接入关卡选择器

- `Assets/Scripts/Scene/Sence6LevelSelect.cs`
  - 新增 `IconKind.Lamp`（灯泡图标，枚举值 9，追加在末尾不影响已有编号）。
  - `BuiltInLevels()` 新增第 9 条：`title = "单相照明接线"`、`sceneName = "SinglePhaseWiring"`、
    `description = "电度表 / 断路器 / 端子排 · 单相照明设备接线与校验"`、`accent = #0891B2`、`tint = #DCF4FA`。
- 封面：`Assets/Resources/LevelCovers/SinglePhaseWiring.jpg`（800×332，取自接线完成截图裁切）。
- `Assets/Scenes/sence6/LevelSelect.unity`：序列化的关卡清单同步为 9 条并保存。
- `ProjectSettings/EditorBuildSettings.asset`：补入 `Assets/Scenes/SinglePhaseWiring/SinglePhaseWiring.unity`（共 10 个场景）。
- `Assets/Editor/LevelSelectBuildSetup.cs`：`ScenePaths` 修正（`ClimbPole2` 路径改为 `Assets/Scenes/Scene1/ClimbPole2.unity`），
  并补入 `PowerBox`、`SinglePhaseWiring`，防止自动同步时又把场景弄丢。

---

## 4. 修掉的两个「从选关页进入」相关 bug

### 4.1 从选关页进入后只有器件、没有关卡逻辑

原因：`SinglePhaseWiringLevel` 原来只靠 `[RuntimeInitializeOnLoadMethod(AfterSceneLoad)] AutoBootstrap()`
在 Play 启动那一刻创建关卡对象；从选关页 `SceneManager.LoadScene` 进入时这个回调不会再触发。

修复：保留 `AutoBootstrap`，另加 `SceneManager.sceneLoaded` 钩子（`OnSceneLoadedBootstrap` / `EnsureLevel`），
直接播放和从选关页进入都能初始化。

### 4.2 选关页所有关卡显示「暂不可用」

原因：项目当前激活的 **Android™ Build Profile**（`Assets/Settings/Build Profiles/Android™.asset`）
勾了 `m_OverrideGlobalSceneList: 1`，覆盖了全局场景清单，而它里面只有一条错误路径
`Assets/Scenes/BandageDemo.unity`，导致 Play 时所有关卡 `CanStreamedLevelBeLoaded` 返回 false。

修复：把该 profile 的 `m_Scenes` 改为全部 10 个场景（LevelSelect、ClimbPole2、Scene2、Scene3、Sence4、
sence6、sence6_1、BandageDemo、PowerBox、SinglePhaseWiring）。

---

## 5. 其他 8 个关卡有没有同类 bug —— 结论：没有

检查了全部 10 个场景的序列化数据，并在 Play 模式下从选关页依次 `LoadScene` 进入 9 个关卡，
用反射/组件扫描确认运行时脚本是否都在：

| 关卡 | 场景里挂的脚本 | 从选关页进入后实测 |
|---|---|---|
| ClimbPole2 | `ClimbPoleBootstrap`（Awake 里挂 `VgGame`） | VgGame、VgHud ✓ |
| Scene2 | 场景自带 20 多个组件；指针万用表组件只有 AfterSceneLoad 兜底，但 `SceneResetHub.Start` 会调用 `PointerMultimeterZero/Voltage.Ensure()` | PointerMultimeterVoltage / Zero / Dial 都在，17 个 Canvas 正常 ✓ |
| Scene3 | `SafetySignGame` | ✓ |
| Sence4 | `HazardGraderRig`、`ScreenZoomControl` | ✓（隐患判分按钮、缩放条正常） |
| sence6 | 无关卡脚本，但 `LowVoltageShockRescue` 与 `ShockDrillSwitcher` 都有 `sceneLoaded` 钩子 | 两个都自动创建，低压救援 UI、低压/高压页签正常 ✓ |
| sence6_1 | `FireExtinguisherLevel` | ✓，且没有残留的低压/高压页签（Start 里清掉） |
| BandageDemo | `VerletBandage`（BandageMenu / BandageHud 由它 new 出来，不是组件） | ✓ |
| PowerBox | `PowerBoxLevel` | ✓ |
| SinglePhaseWiring | 本轮补的 `sceneLoaded` 钩子 | SinglePhaseWiringLevel ✓ |

- 构建配置问题（4.2）是全局的，修完后 Play 模式下 10 个场景 `CanStreamedLevelAreLoaded` 全为 True，
  选关页 9 张卡片全部 ready。
- 日志里没有关卡相关异常。

### 顺带发现（未改动）

`Assets/Scripts/AI/AIAssistantBootstrap.cs` 的 `LevelScenes` 列表不含 `SinglePhaseWiring`（`Sence4` 也不在），
所以单相接线关卡没有右下角「AI 助手」按钮，也没有 `AI/singlephase_knowledge` 之类的知识库文件。
需要的话再补。

---

## 6. 踩坑记录

- **Reload Domain 关闭**：播放中改脚本 = 热重载，不会重跑 `Start()/Build()`，必须停播 → 重新编译 → 再播放。
- **手机分支判定**：`IsMobileUi()` 在 `MobileAdapt.IsMobile`、`Touchscreen.current != null` 或
  `Screen.width/Screen.height >= 1.8f` 时为 true。Game 视图 836×453（≈1.85）走的是手机横屏分支。
- **`RuntimeInitializeOnLoadMethod(AfterSceneLoad)`** 只在 Play 启动的当前场景触发一次；
  凡是在运行时创建关卡对象的脚本，都要同时挂 `SceneManager.sceneLoaded`。
- **Build Profile 覆盖全局场景清单**：`EditorBuildSettings.scenes` 看起来是全的，但激活的 Build Profile 若
  `m_OverrideGlobalSceneList = 1` 会盖掉它；排查「选关卡片暂不可用」先看 `Build Profiles` 里的场景列表。
- **从 Git Bash 启动 Unity**：若 PATH 里 Git 的 `usr/bin` 在 `C:\Windows\System32` 之前，Unity 的 Pipeline 插件
  用 `Process.Start("whoami /user /fo csv /nh")` 取 SID 时会拿到 Git 的 whoami，导致
  `Library/Pipeline/.unity-pipeline-port` 写不出（日志报 `Could not resolve the current user's SID`）；
  启动前把 PATH 改成以 `C:\Windows\System32` 开头即可。
- **在受限沙箱里启动 Unity** 会让脚本编译 / 着色器编译器子进程失败（编译卡住、Shader compiler IPC 超时崩溃），
  需要正常权限启动。

---

## 7. 验证记录

- 手机分支全流程：初始「① 拧松端子 / 完成 0/4」→ 拧松一个端子跳到「② 连接导线」→ 接 5 根显示「已接 5 / 26」→
  故意点检查「失误 1」→ 26 根接满未拧紧「③ 复紧螺钉 / 还剩 46 个」→ 全部拧紧「④ 检查接线」→
  校验通过，结算显示「用时 00:13　失误 1 次　评分 90」。
- 桌面分支（临时强制 `IsMobileUi() = false` 验证后已还原）：说明卡 4 行步骤、进度条、统计行、底部进度与重置按钮排版正常。
- 选关页：9 张卡片全部 ready；选中 09 → 简报「关卡 09 / 准备就绪 / 单相照明接线」→ 进入关卡正常构建
  （手机横屏、46 个端子、任务卡「① 拧松端子」）→ 接满 26 根线校验通过（「用时 00:08　失误 0 次　评分 100」）→
  点「返回选关」回到 9 卡选择器。
- 其余 8 关从选关页依次进入：核心脚本齐全，无异常（截图见工作区 `lv_*.png`）。
