# 电工实操仿真实训

基于 Unity 的低压电工实训仿真系统，包含 17 个实训关卡、运行时生成的界面与本地大模型安全问答。

## 环境

- Unity **6000.6.3f1**（Unity 6.3）
- 渲染管线：Built-in
- 目标平台：Windows / Android（ARM64）

## 打开工程

```bash
git clone https://github.com/Frank19843388229/diangongUnity.git
cd diangongUnity
```

大文件（模型、视频、原生推理库）使用 **Git LFS**，clone 前请先安装：

```bash
git lfs install
git lfs pull
```

然后用 Unity Hub 以 6000.6.3f1 打开工程。首次导入约需几分钟。

## 关卡

启动场景为 `Assets/Scenes/sence6/LevelSelect.unity`（关卡大厅）：先选择**低压 / 高压**作业类别，再进入对应关卡列表。
关卡清单在 `Assets/Scripts/Scene/Sence6LevelSelect.cs` 的 `BuiltInLevels()` 中维护，每关用 `voltage = VoltageMask.Low / High / Both` 标记适用类别。

| # | 关卡 | 场景 |
|---|---|---|
| 01 | 登杆作业实操考核（用具选配 / 穿戴检查 / 冲击试验 / 登杆作业 / 杆上保护 / 下杆收工） | `ClimbPole2` |
| 02 | 电工仪表测量 | `Scene2` |
| 03 | 安全标志辨识 | `Scene3` |
| 04 | 现场隐患排查 | `Sence4` |
| 04b | 高压现场隐患排查 | `HighVoltageHazard` |
| 05 | 触电急救演练 | `sence6` |
| 06 | 灭火器选型实操 | `sence6_1` |
| 07 | 绷带包扎 | `BandageDemo` |
| 08 | 配电箱安装 | `PowerBox` |
| 09 | 单相照明接线 | `SinglePhaseWiring` |
| 10 | K31-03 连续运转带点动（电动机主控回路接线） | `K3103` |
| 11 | K31-04 仪表互感器（带熔断器、仪表、电流互感器的电动机运行控制接线） | `K3104` |
| 12 | K31-05 正反转（三相异步电动机正反转运行控制电路接线） | `K3105` |
| 13 | K32-01 低压配电柜运行维护（工器具准备 / 停送电顺序 / 验电 / 柜内维护） | `K3201Maintenance` |
| 14 | K33-01 施工现场临时用电搭设（8 步小游戏：穿戴劳保 / 备齐工器具 / 开箱检查 / 敷设电缆 / 配电箱接线 / 线路检测 / 送电试运 / 停电收工） | `K3301` |
| 15 | K31-06 高压开关柜送电倒闸（8 阶段：完善操作票 / 工器具与互检 / 监护复诵 / 安全措施核对 / 模拟倒闸 / 22 步送电倒闸 / 整理场地） | `K3106` |
| 16 | K32-03 10kV 柱上 2# 变压器倒闸操作（8 阶段：完善操作票 / 工器具与两人互检 / 监护复诵 / 安全措施装设 / 15 步模拟倒闸 / 19 步倒闸操作 / 整理场地） | `K3203` |

> 场景清单同时受 `ProjectSettings/EditorBuildSettings.asset` 与
> `Assets/Settings/Build Profiles/Android™.asset`（激活的 Build Profile，勾了「覆盖全局场景列表」）约束，
> 新增关卡时两处都要加，否则选关页卡片会显示「暂不可用」。

## 主要目录

```
Assets/Scripts/Scene/          关卡大厅与场景级脚本
Assets/Scripts/SinglePhaseWiring/ 单相照明接线（SinglePhaseWiringLevel，布局 / 任务系统 / 接线校验）
Assets/Scripts/K3103/          电动机连续运转带点动接线（K3103WiringLevel，数据 / 交互校验 / 界面三个 partial）
Assets/Scripts/K3104/          K31-04 仪表互感器运行控制接线（K3104WiringLevel，四个 partial：主逻辑 / Data / Ui / Joint 含 T 形绞合接头制作）
Assets/Scripts/K3105/          K31-05 正反转运行控制接线（K3105WiringLevel，三个 partial：主逻辑 / Data / Ui）
Assets/Scripts/K3201/          K32-01 低压配电柜运行维护（K3201MaintenanceLevel，主逻辑 / Ui 两个 partial）
Assets/Scripts/K3203/          K32-03 10kV 柱上 2# 变压器倒闸操作（K3203TransformerLevel，主逻辑 / Data / Stages / Operate 四个 partial）
Assets/Scripts/K3301/          K33-01 施工现场临时用电搭设（K3301SitePowerLevel，12 个 partial：主逻辑 / Ui / Board / Ppe / Tools / Inspect / Cable / Wire / Test / Power / Finish / Debug）
Assets/Scripts/ClimbPole2/     登杆作业实操考核（ClimbPoleMocapLevel，真人动捕骨架驱动的 6 阶段闯关，主逻辑 / Ui / Stages 三个 partial + MocapData + MocapSkeletonGraphic）
Assets/Scripts/ClimbPoleShared/ 通用 UI 工具（UIKit / PixelCanvas / 主题）
Assets/Scripts/AI/             本地大模型安全问答
Assets/Scenes/                 各关卡场景
Assets/Resources/              运行时加载的贴图、视频、封面
Assets/StreamingAssets/        GGUF 模型与 llama 原生库
Assets/Editor/                 打包、场景同步等编辑器工具
```

## 打包 Android

编辑器菜单 **工具 → 打包 Android APK**，或命令行（需先关闭 Unity）：

```bash
Unity.exe -batchmode -quit -projectPath . \
  -executeMethod BuildGameAndroid.Run -logFile Build/build.log
```

输出 `Build/DianGong.apk`，同时写入 `Build/build_summary.txt`。

## 未入库的内容

`Library/`、`Build/`、`Logs/`、`Temp/`、`Screenshots/`、`Backups/` 等可再生成的目录已在
`.gitignore` 中排除，clone 后由 Unity 自动重建。

## 素材说明

项目中的图片素材由 AI 生成，部分参考素材来自网络搜集，仅用于教学实训。如遇侵权请联系删除：

- QQ：3067625388

## 许可证

本项目采用 **MIT + NO CLAUDE License（MITNC-1.0）**，全文见 [LICENSE](LICENSE)。
