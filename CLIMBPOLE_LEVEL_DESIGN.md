# 登杆作业实操考核（ClimbPole2）· 关卡设计与实现

素材：`Assets/videos/media3.mp4`（高压电工科目一 登杆作业真人实拍，262s，竖屏 324×590，30.081fps）。
动捕数据：`Assets/Resources/ClimbPole2/media3_mocap.json`（MediaPipe Pose 33 点 2D 动捕，每帧 33×[x, y, 可见度 0–100]，x/y 为源画面像素坐标）。

## 1. 关卡目标

整关主画面是 media3 真人动捕的 **33 点骨架舞台**，每一步都直接作用在骨架上——把真实工器具拖到骨架对应关节、点脚扣让骨架一步一步抬脚、沿杆上挂点完成高挂低用。没有弹出式示范、没有独立侧栏说明卡，右侧操作台（Dock）只放当前阶段的卡片 / 仪表 / 按钮。

- 6 个阶段一条线：用具选配 → 穿戴检查 → 冲击试验 → 登杆作业 → 杆上保护 → 下杆收工，顶栏 6 个胶囊即进度条。
- 不判失败、不扣分：正确操作 `ScoreGood()` 连击 +1；错误操作 `ScoreBad()` 连击清零、`mistakes++`、Toast 说明原因，流程不中断。
- 连击 4 秒无操作自动清零；结算星级：0 次失误 3 星，1～3 次 2 星，更多 1 星。

## 2. 玩法流程（6 个阶段）

`enum MocapStage { Pick, Wear, Impact, Climb, Protect, Finish, Count }`

| # | 阶段 | 交互 | 判定 / 反馈 | 动捕片段（秒） |
|---|---|---|---|---|
| 1 | 用具选配 | 从 5 张卡（安全带 / 安全绳 / 脚扣 + 干扰项 伸缩围栏 / 警示牌）里把 3 件登杆用具拖到骨架前的装备区 | 选对 3 件过关；把围栏 / 警示牌拖进装备区 `ScoreBad` 并说明「不是登杆用具」 | 169.3–170.9 |
| 2 | 穿戴检查 | 把安全带拖到肩胸部、安全绳拖到腰部挂点、脚扣拖到双脚；三件到位后，依次点击骨架上的 3 个检查点（D 形环 / 腰带卡扣 / 脚扣防滑齿） | 拖错部位 `ScoreBad`；3 个检查点全部点完进入冲击试验 | 69.2–72.8 |
| 3 | 冲击试验 | 三项依次：脚扣 → 安全绳 → 围杆带，**三项全程显示电杆**。每项先把「试验载荷」拖到骨架高亮的受力部位，再按住「施加冲击」（或空格）直到力值到 100%。**脚扣一项：脚扣穿在双脚上、人踩在电杆上做冲击**；**安全绳一项：进入本项先自动播「拿安全绳走到电杆旁、把绳挂到杆上、再转身把绳拉直」的过渡段（154.25→158.80），定格在 158.80（挂好绳、拉直站好的姿势，即点击「施加冲击」之前看到的那一帧），拖载荷后循环冲击段 158.80↔159.6（人往后退、把绳拉直 = 施加冲击）来回播放，合格后直接切围杆带**；**围杆带一项：进入本项先自动播「在架子旁转身拿围杆带、走回电杆旁、把围杆带套到杆上」的过渡段（162.5→168.5，走路段开 `clipGroundFeet` 把脚贴到地面线 y=900），定格后再拖载荷，拖上后跳到冲击段（179.4→182.2）循环** | 按住累计 1.15s 到 100% 自动判合格；松手力值以 2.4/s 回落，松早了会提示「要按住不放」；三项合格进入登杆 | {141.95–143.85, 154.25–159.6（过渡段→158.80 + 冲击 158.80↔159.6 来回）, 162.5–182.2（过渡段→168.5 + 冲击 179.4–182.2）} |
| 4 | 登杆作业 | 先把防坠器拖到电杆顶部挂点（790,148）；随后进入「点一次播一步」的节奏玩法：高亮哪只脚扣就点哪只（左右交替 6 次；键盘 A/D 或 ←/→ 亦可），每点一次骨架只播放这只脚「抬起→落稳」的一步，播完定格等下一次点击 | 点错脚 `ScoreBad` 不播放；这一步没播完时再点会被忽略；6 步做完进入杆上保护 | 准备 197.6–212.7；节奏 200.9–210.8 |
| 5 | 杆上保护 | 高挂低用三步：① 保护绳拖到杆上高点挂点 ② 保护绳挂钩拖到骨架腰部 D 形环 ③ 点击骨架上的旧安全绳拆除（先挂后拆） | 先挂腰部算错：`ScoreBad` +「高挂低用：先挂杆上高点，再挂到腰部」；三步完成进入下杆 | 222.0–229.8 |
| 6 | 下杆收工 | ① 下杆节奏：同样点一次脚扣播一步，左右交替 4 次 ② 整理收工：把防坠器 / 脚扣 / 安全带 / 安全绳 4 张卡逐件拖进工具箱（1100,826） | 4 步做完切收工阶段；4 件全部入箱 → 结算卡（星级 / 用时 / 失误 / 最高连击 / 操作要点回顾 / 再练一次 / 返回选关） | 下杆 243.9–249.8；收工 84.2–89.2 |

**节奏玩法（点一次播一步，`RhythmCue { t, side, a, b }`）**：骨架不再自己循环播放让玩家追节拍，而是玩家点一次脚扣，骨架才播放这一步（这只脚从抬起到落稳）的动捕，播到 `b` 就定格，等下一次点击。`t` 是该脚抬到最高的源视频时刻（参考），`a → b` 是这一步的播放区间：

- `ClimbCues`（6 步，左右交替）：201.76 右 `200.90→202.90`、204.10 左 `202.90→205.50`、206.14 右 `205.50→207.10`、207.77 左 `207.10→208.35`、208.94 右 `208.35→209.65`、210.20 左 `209.65→210.80`。
- `DownCues`（4 步）：243.96 右 `243.90→244.70`、244.90 左 `244.70→246.30`、246.35 右 `246.30→247.70`、248.80 左 `247.70→249.80`。
- 每一步的 `a/b` 按清洗后踝关节高度曲线定：`a` 取这只脚开始抬起之前，`b` 取它落稳之后（抬脚峰值 `t` 落在区间前 1/3 左右，动作看完正好落脚定格）。
- 提示与高亮：`ActiveCueSide()` 在步进播放中保持本步那只脚高亮（"右脚抬脚中…"），播完切到下一只（"点左脚扣！"）；进度分段 / 高度标 / `上杆 n / 6` 都按 `rhythmDone`。

**动捕播放规则（拖到人物身上才播放）**：进入阶段时骨架定格在片段首帧（`clipPlaying = false`，`DebugState()` 里 `playing=False`），玩家把物品拖到人物身上 / 对应部位后才 `PlayClip()` 开始循环播放：

| 阶段 | 开始播放的触发点 |
|---|---|
| 用具选配 | 第一件登杆用具拖进装备区（人物身前） |
| 穿戴检查 | 第一件用具拖到骨架对应部位 |
| 冲击试验 | 脚扣项定格，试验载荷拖到高亮受力部位后才播放；安全绳 / 围杆带项进入本项先自动播「拿器具走到电杆旁套好」过渡段（安全绳 154.25→158.80、围杆带 162.5→168.5，`clipStopAt` 到点定格）后定格，过渡段播完才出现落点，过渡段期间拖载荷/按住会被拦下提示；安全绳载荷挂上后把 `clipEnd` 接到 159.6、`clipLoopStart` 设为 158.80、`clipYoyo=true`，循环冲击段 158.80↔159.6（从定格帧起往后退、把绳拉直 = 施加冲击，来回播放不硬切回起点；取景仍按 154.25–158.80 不重算）；安全绳合格后不再另播「走开」，`CompleteImpactTest` 1.35s 后直接切围杆带；围杆带载荷挂上后跳到冲击段 179.4 并只循环 179.4→182.2（取景仍按 162.5–182.2 不重算，`clipGroundFeet` 关掉）。围杆带过渡段 162.5~166.5 人在远处走回来，按原取景脚会悬在地面线以上 150–250px，`clipGroundFeet = true` 时 `ApplyClipView()` 每帧把最低的脚（脚跟/脚尖 29~32）贴到 y=900，人由小变大走过来（脚步落在地面线上）；定格时与基准取景只差几像素 |
| 登杆作业 | 防坠器拖到杆顶挂点（进入节奏后定格，之后每点一次脚扣播放一步） |
| 杆上保护 | 保护绳拖到杆上高点挂点 |
| 下杆收工 | 下杆节奏定格，每点一次脚扣播放一步；整理收工定格，第一件工具拖进工具箱后播放 |

## 3. 文件结构

```
Assets/Scenes/Scene1/ClimbPole2.unity                   场景只挂 ClimbPoleBootstrap（相机 / Canvas / EventSystem 运行时创建）
Assets/Scripts/ClimbPole2/ClimbPoleBootstrap.cs         引导：相机设置 + AfterSceneLoad / sceneLoaded 双钩子 EnsureLevel
Assets/Scripts/ClimbPole2/ClimbPoleMocapLevel.cs        主逻辑：状态机、动捕片段与取景、节奏判定、计分 / 连击、结算、调试钩子
Assets/Scripts/ClimbPole2/ClimbPoleMocapLevel.Ui.cs     界面基础件（Box / Label / GetSlice / MakeButton / Toast）、拖拽组件（MocapDrag / MocapHold / MocapTap）、顶栏、任务条、结算卡
Assets/Scripts/ClimbPole2/ClimbPoleMocapLevel.Stages.cs 六个阶段的 Build*Ui / Handle*Drop / TickStage / 视觉刷新（跟随、连线、力值条、脚扣节拍点）
Assets/Scripts/ClimbPole2/MocapData.cs                  动捕数据加载与查询（Raw / PointAt / Bounds）
Assets/Scripts/ClimbPole2/MocapSkeletonGraphic.cs       33 点骨架 MaskableGraphic（源画面 → 1920×1080 页面映射）
Assets/Resources/ClimbPole2/media3_mocap.json           动捕数据（清洗后 2.62 MB，7882 帧）
AgentScripts/mocap_media3.py                            MediaPipe 提取脚本（出图后自动调用 mocap_clean 清洗）
AgentScripts/mocap_clean.py                             动捕清洗：头部/手脚离群剔除、头部时间中值、补洞、骨骼长度约束、平滑
AgentScripts/mocap_raw/media3_mocap.raw.json            清洗前的原始提取结果（备份，可重跑 mocap_clean.py 再生成）
Assets/Resources/ClimbPole/*.png                        工器具贴图（safety_belt / safety_rope / foot_clasp / fall_arrester / fence_telescopic / sign_no_close_warning 等）
Assets/Resources/AI/climb_knowledge.json                AI 助手知识库（登杆用具 / 检查 / 步骤 / 高挂低用等）
```

旧版（`VgGame` 视频答题、`Actor2`、`Art2`、`ClimbPoleGame`、`Stage2`、`Hud`、`UiKit`、`VgDefs`、`VgHud`、`Assets/Editor/ClimbPoleSceneBuilder.cs` 与 `Assets/Resources/ClimbPole2/` 下旧贴图）已整批删除；新关卡只复用 `ClimbPole/` 工器具图、`ClimbPoleShared` 的 `SpriteFactory` / `UIKit`，以及 `K3201/equip_toolbox`、`K3201/ui_magnifier`、`K3201/ui_star` 三张 UI 图。

界面全部运行时生成（Canvas 1920×1080，`CanvasScaler.Expand`），不依赖场景序列化组件；`ClimbPoleBootstrap` 与 `ClimbPoleMocapLevel` 都注册了 `[RuntimeInitializeOnLoadMethod(AfterSceneLoad)]` + `SceneManager.sceneLoaded`，从选关页 `LoadScene("ClimbPole2")` 进入、或在编辑器里直接播放该场景，都会创建关卡对象。

## 4. 数据表

**用具 `ItemList`**（id / 名称 / 说明 / 贴图 / 是否配重块）：

| id | 名称 | 说明 | 用在哪 |
|---|---|---|---|
| belt | 安全带 | 含围杆带、安全绳 | 选配、穿戴（肩胸部）、收工入箱 |
| rope | 安全绳 | 登杆保护用 | 选配、穿戴（腰部挂点）、收工入箱 |
| clasp | 脚扣 | 登杆承力用具 | 选配、穿戴（双脚）、收工入箱 |
| fence / sign | 伸缩围栏 / 警示牌 | 现场围护 / 警示用品 | 选配阶段的干扰项 |
| arrester | 防坠器 | 杆上防坠落 | 登杆阶段挂杆顶、收工入箱 |
| load | 试验载荷 | 拖到高亮受力部位（`weight = true`，绘制成配重块） | 冲击试验三项 |
| protectRope | 保护绳 | 高挂低用 | 杆上保护 |
| packArrester / packClasp / packBelt / packRope | 防坠器 / 脚扣 / 安全带 / 安全绳 | 清点入箱 | 收工清点 |

**用到的骨架关节**（MediaPipe 33 点编号）：11/12 肩、23/24 髋（腰）、27/28 踝（脚）、11/12 兼作手部挂点 / 旧绳位置。关节类目标一律用两关节中点 `JointPage(ja, jb, w)` 再叠偏移：

- `BeltOff (0, 92)` 肩胸部、`WaistOff (0, -36)` 腰部 D 形环、`FeetOff (0, 0)` 双脚、`HandOff (0, 50)` 安全绳挂点。
- 固定点：杆顶挂点 `AnchorX, AnchorTopY = (790, 148)`；装备区 `(TargetCx, TargetCy + 20) = (790, 565)`；工具箱 `(1100, 826)`。

**吸附半径**：装备区 210；穿戴 122～136；冲击受力点 132～150；杆顶挂点 156；工具箱 160。拖拽悬停时 `FindTargetAt(p, 0.92f)` 命中即把拖拽幽灵放大到 1.12 倍。

**动捕片段常量**（`ClimbPoleMocapLevel.cs`）：`PickA/B 169.3/170.9`、`WearA/B 69.2/72.8`、`ClimbPrepA/B 197.6/212.7`、`ClimbRhythmA/B 200.9/210.8`、`ProtectA/B 222.0/229.8`、`DownA/B 243.9/249.8`、`PackA/B 84.2/89.2`、`RopeWalkA/B 154.25/158.80`（安全绳走过去挂绳、转身拉直过渡段；定格帧 158.80 就是点击「施加冲击」之前看到的姿势）、`RopePullB 159.6`（安全绳冲击段终点：从 158.80 往后退、把绳拉直 = 施加冲击；159.7 起左手点失效，所以截到 159.6）、`BeltWalkA/B 162.5/168.5`（围杆带转身走回来套杆过渡段；162.5 之前是蹲下捡围杆带、骨架会折叠，不要；162.5~166.5 人在远处，靠 `clipGroundFeet` 脚贴地把脚踩到地面线）、`ImpactA {141.95, 154.25, 179.4}`、`ImpactB {143.85, 158.80, 182.2}`。换素材只改这些常量和 `ClimbCues / DownCues`（每步的 `a/b` 区间也要一起改）。

**选段原则（为什么是这些秒数）**：MediaPipe 在这条 324×590 竖屏实拍上的 2D 结果有三类问题——① 人朝镜头弯腰 / 下蹲时躯干被压扁（骨架看起来「折叠」）；② 头部、手掌点偶发飘到别处；③ 片段末尾人物出画时整具骨架塌掉。处理办法是「数据清洗 + 只取干净段落」：

- `mocap_clean.py`（`mocap_media3.py` 出图后自动调用，也可单独对 JSON 重跑）：同一帧里离头部中位点 > 26px 的头部点判无效；手掌点离腕 > 42px、脚跟/脚尖点离踝 > 62px 判无效；`DROP_FRAMES` 里 212.8–213.6s 检测崩塌帧整帧作废；头部点偏离 ±7 帧中值 > 9px 的替换为中值；无效帧 ≤ 18 帧线性补洞；上臂/前臂/大腿/小腿/手掌/脚掌长度偏离滑动中值超出 [0.55, 1.35] 倍时把远端关节沿骨骼方向拉回边界；最后 sigma 1.4 轻度平滑。
- 每段循环只取「姿态干净 + 首尾姿势接近（循环接缝小）」的窗口：`Pick` 用侧身站立段；`Wear` 用正面对镜头整理胸扣 / 腰带的站立段；冲击试验的脚扣一项（141.95–143.85）就是实拍里「先对脚扣进行冲击试验」的段落——人穿脚扣踩在电杆上向下冲击，所以这一项要显示电杆并把脚扣画在双脚上；安全绳、围杆带两项取站立伸手拉绳的干净段（原来的 139–148 开头是弯腰折叠、165–182 开头人物太远，均已弃用）；`Pack` 原来 252–260 是双手举过头顶摘挂安全带（2D 骨架看起来像「举手投降」），改用 84–89 的站立整理段；`Protect` 去掉开头结尾接缝，改用 222–229.8。
- 节奏片段 `ClimbRhythm 200.9–210.8`、`Down 243.9–249.8` 必须覆盖全部步进区间（`ClimbCues` / `DownCues` 的 `a` 到 `b`）：`ClimbCues` 6 步 200.90→210.80，`DownCues` 4 步 243.90→249.80。清洗后按踝关节高度曲线重新核对过每步的抬脚峰值与落脚时刻。

## 5. 布局要点（页面坐标 1920×1080，左上原点，y 向下）

- 画布 `PageW/PageH = 1920×1080`；右侧操作台 `DockX 1498, DockY 118, DockW 392, DockH 846`（卡片宽 350、高 122，起始 y = DockY + 86，间距 132）。
- 骨架取景 `TargetCx 790, TargetCy 545, TargetFigH 720`：`SetClip(a, b, loop)` 用 `MocapData.Bounds(a, b)` 统计该片段 2%～98% 分位包围盒，按高度缩放到 720 并把包围盒中心放到舞台中央偏左 (790, 545)，人物始终在左侧舞台、不被右侧操作台挡住。
- 顶栏：返回选关按钮 (24, 19, 128×48)；标题 (172, 9)；6 个阶段胶囊 x = 500 + i×152（146×54）；计时 x = 1412；连击 x = 1618。
- 任务条：0..1920，y = 986..1080（步骤徽章 26,1000 70×66；阶段名 112,995；任务文字 112,1022，宽 1200，右侧留给 AI 助手按钮 x≈1702～1902）。
- 结算卡 (480, 176, 960, 700)；「再练一次」/「返回选关」在卡片底部（y = ch − 106，300×66）。
- 杆上保护阶段画布上的黄色安全绳连线由 `CreateRopeLine` 生成，每帧 `UpdateRopeLine` 从杆顶挂点连到骨架当前挂点（保护绳挂钩还没挂到腰部时画成垂下的半截绳）。

## 6. 接入（沿用 ClimbPole2 场景名，无需新增场景）

1. `Assets/Scripts/Scene/Sence6LevelSelect.cs` → `BuiltInLevels()` 第一条：`title = 登杆作业实操考核`，`sceneName = ClimbPole2`，`description = 用具选配 / 穿戴检查 / 冲击试验 / 登杆作业 / 杆上保护 / 下杆收工 · 真人动捕 6 步闯关`。
2. `Assets/Scenes/sence6/LevelSelect.unity` → 序列化的 `levels` 清单第一条同步（YAML 里中文是 `\uXXXX` 转义，改描述要同步改这里）。
3. 场景清单：`ProjectSettings/EditorBuildSettings.asset`、`Assets/Settings/Build Profiles/Android™.asset`、`Assets/Editor/LevelSelectBuildSetup.cs` 的 `ScenePaths` 已有 `Assets/Scenes/Scene1/ClimbPole2.unity`。
4. AI 助手三处：`Assets/Resources/AI/climb_knowledge.json`、`AIAssistantBootstrap.LevelScenes` 已登记 `ClimbPole2`、`SafetyQARig` 的 `KnowledgeBaseForScene` 映射 `AI/climb_knowledge` 并在 `ApplySceneProfile` 指定右下角按钮位置。

## 7. 实现注意（踩过的坑）

- **阶段切换一律走 `GoStage` + `stageEpoch` + `RunAfter(秒, epoch, 回调)`**：延时回调发现 `stageEpoch` 变了就丢弃，避免「重开 / DebugJump 后旧协程把新阶段带偏」；`ResetLevel` 和 `DebugJump` 都会 `StopAllCoroutines()` 并清掉结果层、Toast、拖拽幽灵。
- **界面重建只认 `pageDirty`**：回调里只改状态并置 `pageDirty = true`，`Update` 里统一 `RebuildStageUi()`（清 `markerLayer` / `dockLayer`、`follows` / `targets` / `cardRts` / `clickableRts` 和所有视觉引用后按当前阶段重画），不要在回调里直接改界面对象。
- **骨架映射**：`MocapSkeletonGraphic` 把源 324×590 的 33 点按取景框（`viewLeft/Top/Width/Height`）线性映射到页面；落点环、脚扣节拍点、挂点用具、载荷标记等跟着骨架走的 UI 用 `AddFollow(ja, jb, w, offset)` / `AddFollowBase(basePos, offset)` 注册，每帧 `UpdateFollows()` 重算位置；落点判定 `TargetPos(t)` 与跟随使用同一套坐标，保证「看到的圈」就是「能落的点」。
- **拖拽卡片**走 `MocapDrag`，坐标统一换算成 1920×1080 页面坐标（左上原点，y 向下）；拖拽幽灵放 `fxLayer` 并 `SetAsLastSibling()`。
- **动捕 JSON 解析**：`MocapData` 手写扫描器直接扫出 `frames` 下的扁平 float 数组（每帧 33×3），按方括号层级跳过嵌套；`Raw` 要求 `vis > 25 && x >= 0 && y >= 0`，`PointAt` 对相邻帧线性插值；缺文件时只打 Warning，不抛异常。
- **节奏步进（点一次播一步）**：`TryRhythmTap(side)` 先比对 `ActiveCueIndex()`（= 已完成步数 `rhythmDone`）对应节拍的脚，点错 `ScoreBad` 不播放；点对则 `rhythmDone++`、`clipTime = cue.a`、`clipPlaying = true`、`rhythmStepStopAt = cue.b`，`AdvanceClip` 播到 `b` 就定格并清 `rhythmStepPlaying`，`OnRhythmStepDone()` 在最后一步播完后调 `OnRhythmComplete()`。步进播放中再点会被忽略（Toast 提示等落脚）；`ActiveCueSide()` 播放中返回本步的脚、播完返回下一步的脚，驱动脚扣高亮与提示文案。键盘 A/D、←/→ 和空格全部走 Input System（`Keyboard.current`），不再用旧 `Input.GetKey`（项目 Active Input Handler 只开了新输入系统）。
- **脚扣点击判定**：左右脚扣跟着脚踝走，两只脚靠近时 128px 的脚扣会互相遮挡（后建的右脚扣在上层）。`MocapTap.onClickPos` 把点击的页面坐标传进来，`OnFootPadClicked(p)` 按「离哪只脚扣中心更近」决定点的是左脚还是右脚，不依赖谁盖在谁上面；脚扣向各自外侧各让 30px 减少重叠。
- **冲击试验按住**：`MocapHold`（`IPointerDown/Up/Exit`）和空格键都汇到 `OnHoldDown / OnHoldUp`；`TickImpact` 里 `impactHold += dt / 1.15f`，到 1 调 `CompleteImpactTest()`，松手按 2.4/s 回落。
- **跟随对象的显示切换**要判空后改 `gameObject.SetActive`（`poleLayer`、`mocapBadge` 等），不要直接对 Image 调 `SetActive`。
- `MocapSkeletonGraphic.data` 标 `[System.NonSerialized]`（运行时赋值），否则序列化分析器报 UAC1001 警告。
- **自动化测试限制**：`unity-cli script eval` 单次往返约 0.3～4s，比一步的播放时长还慢，所以自动化测试点脚扣用 `TapId padL/padR`（按 `clickableRts` 的中心坐标点）+ `Start-Sleep` 等这一步播完再点下一只即可，不用再写实时协程；`DebugState()` 的 `step=` / `playing=` / `clip=` 可判断一步是否播完。
- 项目关闭了 Reload Domain：播放中改脚本只会热重载，不会重跑 `Start()/Build()`；改完要停止播放 → `unity-cli recompile` → 再播放。
- **骨架等操作再动**：`SetClip(a, b, loop, autoplay = false)` 默认定格在片段首帧（`clipPlaying = false`，`AdvanceClip` 直接 return），落点正确时调 `PlayClip()` 才开始循环；节奏段（登杆 / 下杆）不定格循环，而是由 `TryRhythmTap` 每次点击设 `rhythmStepStopAt` 播放一步后停下。播放中热重载会把 `cardRts` / `targets` 等非序列化字典重置为空而 UI 节点还在，表现为「卡片拖不动」，必须停止播放重进。

## 8. 调试钩子

`ClimbPoleMocapLevel` 上的公开方法（`unity-cli command script eval` 调用）：

| 钩子 | 作用 |
|---|---|
| `DebugState()` | 阶段、任务文案、失误 / 连击、动捕片段与当前时间、穿戴 / 冲击 / 节奏 / 保护 / 收工各状态 |
| `DebugJump(target)` | 跳到指定阶段（`pick/wear/impact/climb/protect/finish` 或 `0`～`5`），立即重建界面 |
| `DebugTargets()` | 当前阶段所有落点（id:页面 x,y） |
| `DebugCards()` | 当前阶段所有卡片中心（id:页面 x,y） |
| `DebugClicks()` | 当前阶段所有可点控件中心（`inspect0..2`、`hold`、`oldRope`、`padL/padR` 等） |

调用示例：

```csharp
var l = UnityEngine.Object.FindAnyObjectByType(typeof(ClimbPole2.ClimbPoleMocapLevel)) as ClimbPole2.ClimbPoleMocapLevel;
return l == null ? "no level" : l.DebugState();
```

## 9. 验证记录（2026-12-27，Unity 编辑器播放模式实测）

- 编译 0 错误；运行期 Console 0 错误（唯一警告来自 `LLMCharacter` 过时提示，与本关无关）。
- 选关页闭环：低压页第 1 张卡「登杆作业实操考核」描述与 6 阶段一致 →「进入关卡」→ `ClimbPole2` 场景自动建关进入用具选配；结算卡「返回选关」回到 LevelSelect；「再练一次」复位回用具选配且失误 / 连击 / 用时清零。
- 全流程 0 失误走通（3 星）：用具选配（3 件）→ 穿戴检查（3 件 + 3 检查点）→ 冲击试验（脚扣 / 安全绳 / 围杆带三项都按住到 100%）→ 登杆（挂防坠器 + 节奏 6 次）→ 杆上保护（挂杆顶 → 挂腰部 → 拆旧绳）→ 下杆（节奏 4 次）→ 清点 4 件入箱 → 结算卡；另跑过一轮带 7 次失误的流程，结算 1 星、最高连击 7，星级规则正常。
- 截图存 `Screenshots/climb2/`：`stage_pick.png`（选具）、`pick_belt.png`、`wear_start.png` / `wear_attached.png` / `wear_done.png`（穿戴与检查）、`impact_loaded.png`（载荷已挂 + 力值仪表）、`impact_done.png`（三项合格后进入登杆准备）、`climb_hooked.png`（登杆节奏）、`climb_done.png`（杆上保护）、`protect_step2.png`（高挂低用 + 拆旧绳）、`finish_pack.png`（整理收工）、`result.png`（结算卡）、`after_retry.png`（再练一次复位）；复测一轮见 `v2_pick.png` / `v2_wear_done.png` / `v2_result.png`（0 失误 3 星）/ `v2_levelselect_low.png`（选关页卡片）/ `v2_reenter_from_select.png`（从选关页进入）。
- 动捕清洗 + 换段后再次 0 失误全流程走通（`f_pick / f_wear / f_imp0b / f_imp1 / f_imp2 / f_climb / f_protect / f_protect2 / f_down / f_pack / f_result`），编译 0 错、运行期 Console 0 错；清洗前后各段骨架对照图在 `%TEMP%\cp_ref\sheets`（原始）与 `sheets_clean`（清洗后）。
- 改为「拖到人物身上才播放」后复测（`DebugState()` 的 `clip` / `playing`）：Pick 169.30 定格 → 拖安全带后 170.69 播放；Wear 69.20 定格 → 拖安全带后 72.26 播放；Impact 三项各自定格 141.95 / 156.75 / 179.40 → 载荷挂上即播放；Climb 197.60 定格 → 挂防坠器后 203.93 播放；Protect 222.00 定格 → 挂保护绳后 225.12 播放；下杆进入即播放（246.81）；Pack 84.20 定格 → 第一件入箱后 87.14 播放；全流程 0 失误完成。
- 改为「点一次播一步」后复测（`DebugState()` 的 `clip` / `playing` / `rhythm` / `step`）：登杆节奏定格 200.90、`cue=0`（高亮右脚扣，提示「点右脚扣！」）→ 点右脚扣播到 202.90 定格（1/6）→ 点左脚扣 205.50（2/6）→ 207.10（3/6）→ 208.35（4/6）→ 209.65（5/6）→ 210.80（6/6）→ 1.25s 后进入杆上保护（222.00 定格）；下杆定格 243.90 → 244.70（1/4）→ 246.30（2/4）→ 247.70（3/4）→ 249.80（4/4）→ 整理收工 84.20 定格；点错脚只记 1 次失误不播放；一步没播完时再点被忽略（`step=True` 时 `rhythm` 不涨、`mistakes` 不涨）；全流程 0 失误到结算，运行期 Console 0 错。截图 `s2_climb_ready.png`（定格待点）、`s2_step4.png`（4/6）、`s2_down_ready.png`、`s2_result.png`。
- 脚扣冲击试验改为「脚扣穿在脚上、踩在电杆上」后复测（2026-12-27）：`DebugJump("impact")` 进入脚扣项时 `电杆层` 激活、双脚处绘制 `foot_clasp`、`load:838,849` 落在脚上；三项依次走完（脚扣 → 安全绳 → 围杆带 → 登杆准备）；`DebugJump("pick")` 电杆隐藏；编译 0 错、运行期 Console 0 错。截图 `imp0_pole_fix_a.png`（定格首帧：电杆 + 脚扣在脚上）、`imp0_pole_fix_b.png`（播放中）、`imp0_pole_fix_loaded.png`（载荷已挂）、`imp1_after_fix.png`（安全绳项旧版无电杆，已被下面的改版取代）。
- 安全绳冲击试验加入「拿绳走到电杆旁挂绳」过渡段后复测（2026-12-27）：进入安全绳项 `clip=154.25[154.3-158.5] playing=True`（自动播过渡段、`电杆层` 激活、落点环暂不出现、任务条提示「看骨架演示：拿安全绳走到电杆旁…」）→ 播到 156.75 定格（`playing=False`、`TARGETS load:889,350`、任务条切回「把试验载荷拖到高亮的安全绳挂点上…」）→ 拖载荷后从 156.75 起播且只循环冲击段（156.75→158.45，不再回到 154.25）→ 按住到 100% 进围杆带项；`DebugJump("impact")` 脚扣项仍为定格首帧 + 电杆；编译 0 错、运行期 Console 0 错。截图 `imp1_rope_ready.png`（过渡段定格 + 电杆 + 落点）、`imp1_walk_154_6.png`（走到电杆旁中段）、`imp1_walk_155_2.png`（到杆旁伸手挂绳）、`imp1_rope_loaded.png`（载荷已挂）。
- 围杆带项改为「显示电杆 + 转身走回来套杆过渡段（162.5→168.5，脚贴地）」后复测（2026-12-27）：进入围杆带项 `clip=162.50[162.5-182.2] playing=True`（自动播过渡段、`电杆层` 激活、无落点环、任务条提示「看骨架演示：拿围杆带走到电杆旁…」）→ 播到 168.5 定格（`playing=False`、`TARGETS load:877,506`、任务条切回「把试验载荷拖到高亮的围杆带上…」）→ 拖载荷后 `clip=179.40[162.5-182.2] playing=True`（`clipGroundFeet=False`，跳到冲击段 179.4，之后只在 179.4–182.2 内循环，不再回到 162.5）→ 按住到 100% 进登杆准备（`电杆层` 仍激活、`anchor:790,148`）；脚扣 / 安全绳两项照旧；编译 0 错、运行期 Console 0 错。截图 `belt_ground_162_6.png`（远处站定）、`belt_ground_163_8.png`（转身走回）、`belt_ground_165_3.png`（走到电杆前）、`belt_ground_166_7.png`（到杆旁伸手）、`belt_impact_loaded2.png`（载荷已挂 + 冲击段）。注意 162.5 之前是蹲下捡围杆带（161.75–162.25 骨架折叠），不能要；162.5~166.5 人在远处，靠 `clipGroundFeet` 把最低的脚贴到 y=900，否则脚会悬在地面线以上 150–250px。
- 安全绳冲击试验合格后加「转身走开」后复测（2026-12-27）：安全绳项拖载荷后 `clip=156.75[154.3-158.5] playing=True` → 按住到 100% 触发 `CompleteImpactTest`：`clip=158.45[154.3-159.6] playing=True`、`clipEnd=159.6`、`clipLoop=False`（从冲击段末尾 158.45 接到 159.6 播转身走开，取景仍按 154.25–158.45 不重算）→ 1.35s 后自动切围杆带项（`impactTest=2`、`clip=162.5[162.5-182.2] playing=True`）；`DebugJump("impact")` 脚扣项照旧；编译 0 错、运行期 Console 0 错。截图 `rope_away_159_0.png`（159.0s：转身往右走开、左手还牵着挂杆上的安全绳，与用户参考帧一致）。159.7 起左手点（Lel/Lw）失效，所以走开段截到 159.6。
- 安全绳冲击循环缺右臂修复（2026-12-27）：实拍 156.2–158.6 人面向画面左侧、右臂被身体挡住，MediaPipe 整段丢失（Rel 156.2–158.6、Rw/右手 156.9–158.6，约 1.7s > `mocap_clean.py` 的 `MAX_GAP=18` 帧），冲击循环 156.75–158.45 骨架只有左臂。在 `AgentScripts/mocap_clean.py` 加了两步并重跑（raw → Resources json，逐帧比对旧结果只影响 155.7–159.1）：`MIRROR_FILLS` 把 Rw/右手点按「左腕/左手 + 区间首尾偏移线性过渡」补上，`IK_FILLS` 用对侧（左臂）上臂/前臂长度从右肩 + 右腕做两骨 IK 反推右肘（取肘朝下的解）。补后 157.5s：Rel(141,281)、Rw(93,226)、Rsh(150,216)、Lsh(198,210)，右前臂长 72.7 ≈ 左 72.7，双手都在电杆处。注意 json 换了要 `AssetDatabase.Refresh` 并把 `MocapData.tried/instance` 静态缓存清掉（项目关了 Reload Domain，静态状态跨播放保留）才会读到新数据。截图 `rope_impact_157_5_ik.png`（补后：双臂都在）。
- 安全绳项定格帧改为 158.80、158.80→159.6 归入冲击段（2026-12-27，用户指认「安全绳冲击试验点击之前应该是 158.80s 这一帧」「那不是走开，也是安全绳冲击试验的一部分」）：实拍 154.25→158.80 = 走到电杆旁 → 挂绳（156.75–158.45）→ 转身背对电杆把绳拉直（158.45–158.80），定格在这里；158.80→159.6 = 人往后退把绳拉直，是冲击试验的「施加冲击」动作，不是「走开」，也不放在合格之后。`RopeWalkB` 156.75→158.80、新增 `RopePullB=159.6`、`ImpactB[1]` 改为 `RopeWalkB`（取景按 154.25–158.80 算，与旧取景只差 4–5px，电杆对位不变）；`AdvanceClip` 新增 `clipYoyo`（配合 `clipDir` 在 `clipLoopStart↔clipEnd` 来回反射，只在 `clipLoop && clipYoyo` 时生效）；`HandleImpactDrop` 安全绳项把 `clipEnd` 接到 159.6、`clipLoopStart=158.80`、`clipYoyo=true`，拖载荷后从定格帧起循环 158.80↔159.6；`CompleteImpactTest` 删掉原「合格后播走开」分支，合格后 1.35s 直接切围杆带。复测：进入安全绳项 `clip=154.25[154.3-158.8] playing=True` → 播完定格 `clip=158.80[154.3-158.8] playing=False`、`TARGETS load:941,373`、任务条切回「把试验载荷拖到高亮的挂点…」→ 拖载荷后 `clip=158.80[154.3-159.6] playing=True`（`end=159.6 loopStart=158.8 yoyo=True`），采样 `clipTime` 在 158.80↔159.60 间往返（159.078↑ → 159.541↑ → 159.230↓ → 159.110↓）→ 按住到 100%：`transitioning=True`、`passed[1]=True`、`end=159.6 loop=True yoyo=True playing=True`（不再播走开，冲击段继续循环）→ 1.35s 后切围杆带项（`impactTest=2`、`clip=168.50[162.5-182.2] playing=False`）；编译 0 错、运行期 Console 0 错。截图 `rope_ready_158_8.png`（定格 158.80：挂好绳转身拉直、落点环在挂点）、`rope_pull_159_2.png`（冲击循环 159.08：人往后退拉绳）。
