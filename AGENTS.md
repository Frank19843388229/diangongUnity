# AGENTS.md — diangongUnity

Unity 电工实训仿真项目。主要脚本在 `Assets/Scripts/`（`AI`、`PowerBox`、`Scene`、`Bandage`、`ClimbPole2`、`ClimbPoleShared`、`SafetySignGame`、`Hazard`、`Fire`、`Tools`）。

所有需要接线的关卡，螺丝刀拧螺钉交互统一遵循 `WIRING_SCREWDRIVER_STANDARD.md`（拧松出橙圈 → 接线 → 复紧后校验）。

**例外：K31-03**（`Assets/Scripts/K3103/`，场景 `K3103`）不用螺丝刀——用户 2026-12-18 明确决定，流程是 选导线颜色 → 点两个端子接线 → 检查接线；校验按电气网络比对（触点反接等等价接法算对）。改动前先读 `K3103_LEVEL_DESIGN.md`（第 8 节是实现与设计的差异记录）。

## 关卡接入约定（从选关页进入必须可用）

- 关卡入口脚本要么**直接挂在场景里**（组件序列化在 `.unity` 中），要么在 `[RuntimeInitializeOnLoadMethod(AfterSceneLoad)]` 之外**同时挂 `SceneManager.sceneLoaded`** 钩子；只在 AfterSceneLoad 创建关卡对象的脚本，从选关页 `LoadScene` 进入时不会执行。
- 新增关卡要同时改三处：`Sence6LevelSelect.cs` 的 `BuiltInLevels()`（含 `LevelSelect.unity` 里序列化的清单）、`ProjectSettings/EditorBuildSettings.asset`、以及激活的 Build Profile `Assets/Settings/Build Profiles/Android™.asset`（勾了 `m_OverrideGlobalSceneList`，会覆盖全局场景清单，漏改会导致选关卡片「暂不可用」）。`Assets/Editor/LevelSelectBuildSetup.cs` 的 `ScenePaths` 也要同步。
- 项目关闭了 Reload Domain：播放中改脚本触发的是热重载，不会重跑 `Start()/Build()`，改完要停止播放 → 重新编译 → 再播放。
- 单相照明接线关卡的详细改动（排版、任务系统、选关接入、其余关卡排查结论）见 `HANDOFF_singlephase_20261218.md`。
- 登杆作业实操考核关卡（`ClimbPole2`，media3 真人动捕 33 点骨架驱动的 6 阶段闯关：用具选配 → 穿戴检查 → 冲击试验 → 登杆作业 → 杆上保护 → 下杆收工；动捕片段表、关节锚点、节奏节拍、调试钩子）见 `CLIMBPOLE_LEVEL_DESIGN.md`。
- K31-03 连续运转带点动关卡（器件端子表、答案网络、桌面/手机布局坐标、改哪个文件）见 `K3103_LEVEL_DESIGN.md`。
- K33-01 施工现场临时用电搭设关卡（8 个小游戏阶段、接线规则表、箱外走线模型、布局坐标、调试钩子）见 `K3301_LEVEL_DESIGN.md`。
- 关卡要带 **AI 助手**要改三处：`Assets/Resources/AI/<关卡>_knowledge.json`（`title` / `keywords` / `content`；正文第一句就得是答案，关键词不用单字和泛词——模型只有 0.5B，基本照抄参考资料）、`AIAssistantBootstrap.LevelScenes` 登记场景名（不登记就不创建助手）、`SafetyQARig` 里 `KnowledgeBaseForScene` 映射知识库并在 `ApplySceneProfile` 指定按钮位置和抽屉标题（`profileTitle`）。检索没命中时不调模型，直接回固定话术。写法与踩坑见 `K3103_LEVEL_DESIGN.md` 8.5。

## 记忆来源：DevEco Code 记忆库（只读）

除 OpenCode 自己的 memory MCP 和 Trae CN 记忆库外，DevEco Code 也把每个项目的跨会话记忆落在磁盘上。用户说「接入 DevEco Code 记忆 / 接着做」时，读这里。

### 位置

```
C:\Users\HUAWEI\.local\share\deveco\memory\E__diangongUnity_f98e919a7acb\
```

（其他目录对应 `C:\Users\HUAWEI\.local\share\deveco\memory\` 下同规则转义的其他 `<path>_<hash>` 目录；本项目固定为上面的目录。）

### 结构

| 路径 | 内容 | 用法 |
| --- | --- | --- |
| `MEMORY.md` | 记忆索引，每条一行：`[name](file.md) 摘要` | 开工先读 |
| `<topic>.md` | 单条记忆，带 YAML frontmatter（`name` / `description` / `type`: user/feedback/project/reference）和正文 | 按 `MEMORY.md` 摘要挑相关的读 |
| `.auto-dream-state.json` | 自动记忆整合状态 | 忽略 |
| `logs/memory-plugin.log` | 记忆插件日志 | 排错时看 |

会话原文（需要追「上一轮到底改到哪 / 用户原话」时）：

| 路径 | 内容 |
| --- | --- |
| `C:\Users\HUAWEI\.local\state\deveco\prompt-history.jsonl` | 用户输入历史（JSONL，含图片 base64 会很大，按行解析只取 `input`；不要整文件 Read） |
| `C:\Users\HUAWEI\.local\share\deveco\deveco.db` | SQLite：`session` / `message` / `part` 表，`data` 列是 JSON（角色、文本、工具调用、错误）；会话很多，按最近 `time_updated` 的 `session` 定位 |

### 读取顺序（省 token）

1. 先读 `MEMORY.md`，按摘要挑 3～6 条最近/相关的 `<topic>.md` 用文件读取工具读。
2. 需要看某天实际做了什么时，再查 `deveco.db` 最近 session 的 `message` + `part`（用 Python `sqlite3` / Node 解析 JSON，只打印文本和工具摘要），不要 dump 整库。
3. `prompt-history.jsonl` 用脚本解析 `input` 字段，截断输出，避免把 base64 图片塞进上下文。

### 注意事项

- 全部 UTF-8。优先用文件读取工具；PowerShell 输出中文易乱码，必要时把结果写 UTF-8 文件再读。
- 该目录由 DevEco Code 维护，**只读**。不要把结论写回去；新记忆写 OpenCode memory MCP 或仓库内文档。
- 记忆是历史快照，可能与当前代码不一致：以仓库代码为准，记忆只作背景。
- DevEco Code 会话如果因模型过载中断，先查 `unity.exe command console get --level error --tail 10` 和 `command script recompile`，再继续未完成的验证/修复；不要以为文件写完就等于验证通过。

### 何时必须查

- 用户说「接入 DevEco Code 记忆」「接着做」「上次在 DevEco 里……」「之前改到哪了」。
- 改 K3101 / K3102 前：两条关卡是克隆兄弟关卡，通用改动默认两边同步（`k3101_k3102_mirror_changes`）；还有「用户不要问」「手机字号」「实时编辑器 MCP 编译/试玩」等反馈记忆。
- 改任何关卡前先看 `rules_stage_worker_dialogue`、`mobile_ui_text_legibility`、`live_editor_pipeline_vs_batchmode` 等最新条目。

## 记忆来源：Trae CN 记忆库（只读）

除 OpenCode 自己的 memory MCP 外，Trae 中文版在磁盘上留了一份跨会话记忆。本文件说明去哪读、怎么读、什么时候必须读。

### 位置

```
C:\Users\HUAWEI\.trae-cn\memory\projects\-e-diangongUnity--p2-a33c22952973032ee8f6\
```

### 结构

| 路径 | 内容 | 用法 |
| --- | --- | --- |
| `project_memory.md` | 长期沉淀的规则，分 `Hard Constraints` / `Engineering Conventions` / `Lessons Learned` 三节 | 开工先读 |
| `YYYYMMDD/topics.md` | 当天会话主题摘要（每条带 `session_id` 和时间戳） | 需要「那天做了什么」时读 |
| `YYYYMMDD/session_memory_<sid>.jsonl` | 消息级记忆，一行一个 JSON | 定位到日期后按关键词搜 |

`jsonl` 字段：

- `intent` — 用户意图
- `actions` — 本轮做了哪些动作（数组）
- `outcome` — 结果
- `learned` — 得到的经验（数组）
- `message_summary_time` / `message_id`

### 读取顺序（省 token）

1. 先读 `project_memory.md`。
2. 再挑最近 2～3 个日期目录读 `topics.md`。
3. 只有需要细节时才进 `jsonl`：用 `grep -i "关键词"` 或直接 `Read` 命中的文件。

### 注意事项

- 内容是 UTF-8（无 BOM）。优先用文件读取工具；走 shell 时 PowerShell 5.1 必须 `Get-Content -Encoding UTF8`，否则中文乱码。
- `project_memory.md` 多为英文，`session_memory_*.jsonl` 与 `topics.md` 多为中文；搜关键词时两种语言都试。
- 该目录由 Trae 维护，**只读**。不要把结论写回去；新记忆写 OpenCode memory MCP 或仓库内文档。
- 记忆是历史快照，可能与当前代码不一致：以仓库代码为准，记忆只作背景。
- 目录名由项目路径推导（本项目为 `-e-diangongUnity--p2-a33c22952973032ee8f6`），换机器或路径后需在 `...\memory\projects\` 下重新匹配。

### 何时必须查

- 改动这些模块前：PowerBox（配电箱断路器）、兆欧表/摇柄、指针万用表（机械调零）、验电笔与测试线、安全带 8 字包扎、ClimbPole2 爬杆问答、安全标志问答 —— 均有多次踩坑记录。
- 用户提到「之前说过 / 上次 / 以前改过」。
- 需要复现某个交互细节，但代码里看不出来。
