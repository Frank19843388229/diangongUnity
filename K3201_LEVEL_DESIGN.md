# K32-01 低压配电柜的运行维护 · 关卡设计与实现

参考视频：BV1k1jc6EEY2（泽众教育《K32-01 低压配电柜的运行维护》）。

## 1. 关卡目标

还原低压配电柜（0.4kV）运行维护的完整作业流程，考「停送电顺序 + 验电 + 柜内维护 + 记录」，
不走接线玩法，全部操作在一台「低压 0.4kV 一次接线模拟操作屏」上完成。

## 2. 玩法流程（6 步）
| # | 步骤 | 交互 | 判定 |
|---|---|---|---|
| 1 | 准备工器具 | 点击工器具栏：验电笔 / 绝缘螺丝刀 | 2 件选齐进入下一步（无干扰项） |
| 2 | 停电：按顺序分闸 | 点击 QF1 出线 → QF2 电容补偿 → QF3 进线断路器 | 顺序错扣 5 分；每断一路指示灯由红转绿 |
| 3 | 验电：确认三相无电 | 点击 L1 / L2 / L3 三个验电点 | 每点显示 0V；三点完成后进入柜内检查 |
| 4 | 柜内检查与维护 | 点门锁开柜 → 点 3 颗母排螺栓 → 点电容柜 / 接地端两张检查卡 | 5 项全完成才可关门 |
| 5 | 送电：按顺序合闸 | 关闭柜门 → 点击 QF3 → QF2 → QF1 | 顺序错扣 5 分；电压表回到 380V、电流表 62A、指示灯转红 |
| 6 | 填写运行维护记录 | 记录弹窗点「确认填写并提交」 | 显示得分 / 用时 / 评定，可再练一次或返回选关 |

得分从 100 起扣（顺序错 −5、工具错 −4），≥90 优秀、≥75 合格，其余待提高。

## 3. 文件结构

```
Assets/Scripts/K3201/K3201MaintenanceLevel.cs      主逻辑：状态机 Stage、分合闸 / 验电 / 螺栓 / 检查 / 记录、计分、每帧动画
Assets/Scripts/K3201/K3201MaintenanceLevel.Ui.cs   界面：顶栏、步骤卡、工器具栏、模拟操作屏、任务 / 状态卡、柜内检查层、记录 / 完成弹窗
Assets/Resources/K3201/bus.png                     三相母排照片（柜内检查主视图，螺栓热区贴在三根母排下端的线鼻上）
Assets/Resources/K3201/cap.png                     电容柜照片（检查卡缩略图）
Assets/Resources/K3201/ground.png                  接地端照片（检查卡缩略图）
Assets/Resources/LevelCovers/K3201Maintenance.jpg             选关封面
Assets/Scenes/K3201Maintenance/K3201Maintenance.unity                    空场景（相机 / EventSystem / Canvas 全部运行时创建）
```

界面全部运行时生成（Canvas 1920×1080，`UITheme.Font`），不依赖场景序列化组件；
`[RuntimeInitializeOnLoadMethod(AfterSceneLoad)]` + `SceneManager.sceneLoaded` 两条路都挂，
从选关页 `LoadScene` 进入也会自动 Build。

## 4. 接入四处（新增关卡必改）

1. `Assets/Scripts/Scene/Sence6LevelSelect.cs` → `BuiltInLevels()` 增加 `K3201Maintenance` 条目（icon = Cabinet，voltage = Both）。
2. `Assets/Scenes/sence6/LevelSelect.unity` → 序列化的 `levels` 清单同步追加（标题为 `\uXXXX` 转义，字段顺序不要变；数量不一致时 `HasAllBuiltInLevels()` 会整表回退到代码清单）。
3. `ProjectSettings/EditorBuildSettings.asset` ← `Assets/Editor/LevelSelectBuildSetup.cs` 的 `ScenePaths` 追加后自动同步（也可 `工具/关卡/同步全部关卡到 Build Settings`）。
4. `Assets/Settings/Build Profiles/Android™.asset` → 勾了 `m_OverrideGlobalSceneList`，必须手动把 `Assets/Scenes/K3201Maintenance/K3201Maintenance.unity` 加进 profile 的场景列表。

## 5. 实现注意

- 分闸 / 合闸顺序用 `BreakerDef.offOrder / onOrder` 比较，两个阶段各自维护游标 `offIndex / onIndex`；`ResetLevel()` 全部复位。
- 旋钮手柄绕自身底部 pivot 旋转（合闸 0°、分闸 34°），由 `Update()` 每帧 `MoveTowards`，不要用协程，避免复位时残留。
- 指示灯颜色在 `Update()` 里按 `closed` 插值：合闸红、分闸绿（与视频里模拟屏一致）。
- 柜内检查层用 `CanvasGroup.blocksRaycasts` 控制「是否可操作」，淡出后才 `SetActive(false)`，避免关闭瞬间点击穿透。
- 母排螺栓热区挂在 `RawImage`（父节点按图片比例算尺寸）下，用归一化 anchor 定位（0.375 / 0.545 / 0.715，y = 0.165），换照片只改这三个数。
- 柜门状态文案要覆盖 `Service` 与 `CloseDoor` 两个阶段，否则关门前会显示「关闭」。
- 手机端横屏由 `MobileAdapt` 统一强制（禁止竖屏），本关不另做竖屏布局。
