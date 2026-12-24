# K33-01 施工现场临时用电搭设 · 纯接线专项（6 个子关）

场景 `K3301`（`Assets/Scenes/K3301/K3301.unity`），入口脚本 `K3301WiringLevel`。
参考视频：`https://www.bilibili.com/video/BV1SMJC6sE7r/`（已下载到 `Downloads/BV1SMJC6sE7r.mp4`），
官方电路图与 13 项评分标准来自桌面《2026 年版低压电工作业实操考试题库》第 56、58–60 页；
参考帧与素材对照图在 `Downloads/K33_ref/`。

## 1. 范围与取舍

按用户确认，**只做纯接线（不含通电测试 / PPE / 工器具选择 / 万用表 / 兆欧表 / 拆线整理）**，聚焦题库评分点里的电缆选型、TN-S 零地分排与线路连接质量。

六段接线共 **20 根导线**。原先把 4 个箱体 + 负荷区 + 对照卡塞在同一屏里元素偏小，2026-12-24 晚按用户要求**按 6 个接线段拆成 6 个子关**：

| 子关 | 内容 | 根数 | 线材 | 画面（左右两个箱体，按舞台 1888×822 取最大缩放） |
| --- | --- | --- | --- | --- |
| ① | 总箱 → 分配电箱 | 5 | 五芯 `YC-5×6` | 总配电箱 + 分配电箱（k≈1.58） |
| ② | 分箱 → 照明箱进线 | 3 | 三芯 `YC-3×4` | 分配电箱 + 照明开关箱（k≈1.56） |
| ③ | 分箱 → 动力箱进线 | 4 | 四芯 `YC-4×4` | 分配电箱 + 动力开关箱（k≈1.50） |
| ④ | 照明箱 → 照明灯 | 3 | 三芯 `YC-3×4` | 照明开关箱 + 照明负荷箱（单排，k≈1.82） |
| ⑤ | 动力箱 → 三相电机 | 4 | 四芯 `YC-4×4` | 动力开关箱 + 动力负荷箱（单排，k≈1.73） |
| ⑥ | 箱门保护线补装 | 1 | 黄绿跨接保护线 | 动力开关箱单箱放大（k≈2.10） |

- 界面**没有顶栏**（按用户要求删掉了标题、副标题、「当前得分」与「子关 x/6 · 通过 n/6」进度牌）：顶部只有一条「子关卡栏」，左侧 6 个标签（`子关1..6`，显示 ①..⑥ 名称、线材规格与进度：当前子关 `已接/总数`、已通过显示「已通过 ✓」并变绿、未到显示「共 N 根」；点标签可切换子关，当前子关从头开始、已通过标记保留），右侧是「重玩」（重置整关回子关 1）和「返回选关」。得分只在「检查/通过/通关」弹窗里出现。
- 布局：子关卡栏 y=8..70、接线舞台 y=74..896（1888×822，占满整行）、提示条 y=900..942、底栏 y=946..1076（宽 1668，右下角留给 AI 助手按钮）。
- 每个子关：底部只显示本子关需要的一种线材（放大成横幅）和对应色卡；点「检查接线」只按本子关的规则评分。
- 通过一个子关 → 「子关通过」弹窗（`再练一次` / `下一子关`）；6 个子关全部通过 → 「整关通关」弹窗（`再练一次` 重置整关回子关 1 / `返回选关`）。
- 箱体上不属于本子关的端子照常画出（保持设备完整、写实），但不可操作：点击会提示「这个端子属于子关 X「…」，本子关不用接它」。
- 交互严格遵循 `WIRING_SCREWDRIVER_STANDARD.md`：
  - 选线芯色卡会自动放下螺丝刀；
  - 螺丝刀模式下点端子拧松，该端子显示橙圈 ×；
  - 点两个已拧松端子完成接线（支持线色切换）；
  - 再点螺丝刀把带线端子的橙圈逐颗复紧；
  - 点「检查接线」评分：带线但仍拧松的端子会拦截并提示先复紧，然后弹出错误清单或通过弹窗；
  - 「拆线」模式：点端子拆掉该端子上的线（或点导线中点 × 单根拆），拆线后螺钉仍为拧松状态，需复紧。
- N 排 / PE 排各放多个独立螺钉孔，供不同回路分孔压接，避免一孔多线。

## 2. 文件结构

| 路径 | 内容 |
| --- | --- |
| `Assets/Scripts/K3301/K3301WiringLevel.cs` | 主逻辑：数据定义（端子、线材、20 条规则）、子关状态（`curSub` / `subPassed` / `activeRules` / `activeTerms`）、交互、拆线、检查与扣分、音效、彩带 |
| `Assets/Scripts/K3301/K3301WiringLevel.Ui.cs` | 运行时 UI：1920×1080 设计画布 + `CanvasScaler.Expand`；子关卡栏（6 标签 + 重玩/返回选关）、按子关重建的接线板（`BoxPainter` 按设计坐标 × 缩放系数绘制箱内元素）、提示条、底栏、错误/通过/整关通关弹窗 |
| `Assets/Scenes/K3301/K3301.unity` | 最小场景（只有相机），关卡由 `[RuntimeInitializeOnLoadMethod]` + `SceneManager.sceneLoaded` 自动挂载 |
| `Assets/Resources/K3301/` | 写实器件贴图（断路器、漏保、铜排、螺钉、螺丝刀、电机、灯泡、标识贴）与 `tex_*` 程序化贴图（箱壳、铜排、导轨、端子、螺钉、舞台底纹） |
| `AgentScripts/K3301TexGen.cs` | 程序化贴图生成器（`[K3301TexGen]::Run('...\Assets\Resources\K3301')`），生成 9 张 `tex_*.png`（不参与打包） |
| `Assets/Resources/LevelCovers/K3301.jpg` | 选关页封面（1200×756：上方标题带「K33-01 临时用电搭设接线 / 6 个子关 · 20 根导线…」+ 下方子关 1 全接线画面，画面内无顶栏） |
| `Assets/Resources/AI/k3301_knowledge.json` | AI 助手知识库（7 条：玩法与子关、螺钉、三种电缆、N/PE、动力箱不能接蓝线、照明线路、扣分原因） |

## 3. 端子表与答案网络（20 条规则，segIdx 即子关下标 0..5）

规则在 `K3301WiringLevel.cs` 的 `BuildRules()`，端子 id 在 `DefineCatalogs()`。
N/PE 排端子按 `group` 匹配，任选一个空余螺钉孔都算正确。
每个子关的「可操作端子」= 本子关规则涉及的全部端子（组端子含排上全部螺钉孔），其余端子 `active=false`。

| 子关 | 起点端子 | 终点端子 | 线材 | 线色 |
| --- | --- | --- | --- | --- |
| ① 总箱→分配电箱 | `Z_L1` / `Z_L2` / `Z_L3` | `F_QF_L1` / `F_QF_L2` / `F_QF_L3` | `YC5` | L1 黄 / L2 绿 / L3 红 |
| ① | `Z_N` 组（2 孔） | `F_N` 组（5 孔） | `YC5` | N 蓝 |
| ① | `Z_PE` 组（2 孔） | `F_PE` 组（5 孔） | `YC5` | PE 黄绿 |
| ② 分箱→照明箱 | `F_1QF_L` | `L_IN_L` | `YC3` | L 红 |
| ② | `F_N` 组 | `L_IN_N` | `YC3` | N 蓝 |
| ② | `F_PE` 组 | `L_IN_PE` | `YC3` | PE 黄绿 |
| ③ 分箱→动力箱 | `F_2QF_L1` / `F_2QF_L2` / `F_2QF_L3` | `D_IN_L1` / `D_IN_L2` / `D_IN_L3` | `YC4` | L1 黄 / L2 绿 / L3 红 |
| ③ | `F_PE` 组 | `D_IN_PE` | `YC4` | PE 黄绿（动力箱不接 N） |
| ④ 照明箱→照明灯 | `L_OUT_L` / `L_OUT_N` / `L_OUT_PE` | `M_L_L` / `M_L_N` / `M_L_PE` | `YC3` | L 红 / N 蓝 / PE 黄绿 |
| ⑤ 动力箱→三相电机 | `D_OUT_U` / `D_OUT_V` / `D_OUT_W` / `D_OUT_PE` | `M_U` / `M_V` / `M_W` / `M_PE` | `YC4` | U 黄 / V 绿 / W 红 / PE 黄绿 |
| ⑥ 箱门保护线补装 | `D_DOOR_PE` | `D_BOX_PE` 组（2 孔） | `DoorPE` | PE 黄绿 |

## 4. 评分规则

每个子关独立：初始 100 分，点「检查接线」时按以下规则扣分（`CheckWiring()` 只遍历 `activeRules` / `activeTerms`）：

- 带线但仍拧松：不进入扣分，先拦截提示逐颗复紧。
- 端点完全正确但线材选错：普通电缆扣 2 分 / 保护线扣 4 分。
- 端点正确但线色错：用到 N/PE 或应为 N/PE 扣 3 分，相线之间错色扣 1 分。
- 规则漏接（按规则类型）：相线回路扣 2 分，N 线扣 3 分，PE 线扣 3 分，箱门保护线扣 4 分。
- 一端接错位置（与某漏接规则共享一端）：按该规则分值合并扣一次。
- 多余导线 / 跨箱错接：N/PE 线扣 3 分，其他扣 4 分（提示「错接开关箱/断路器」）。
- 一孔多线（同一端子 ≥2 根线）：每个端子扣 1 分。
- 0 错误 → 标记该子关通过；全部 6 个子关通过 → 整关通关弹窗（100 分、彩带、音效）；否则「子关通过」弹窗；有错误 → 错误清单与扣分，可「继续修改 / 清空重接」。
- 顶栏得分牌/进度牌已删除：得分只在检查结果弹窗（估算得分/100 分）里显示；进度显示在子关卡栏的每个标签上（`已接/总数` 或 `已通过`）。

## 5. 选关与 AI 接入

已按 `AGENTS.md` 完成：

- `Assets/Scripts/Scene/Sence6LevelSelect.cs`：`BuiltInLevels()` 第 14 关（`K3301`，`VoltageMask.Both`），description 为「6 个子关 · 电缆选型 / TN-S 零地分排 / 三级配电箱间接线」。
- `Assets/Scenes/sence6/LevelSelect.unity`：序列化关卡清单末尾补 `K3301`（description 同步）。
- `ProjectSettings/EditorBuildSettings.asset`、`Assets/Settings/Build Profiles/Android™.asset`（`m_guid: 2234edd06f0738647b414c1ab415f26c`）、`Assets/Editor/LevelSelectBuildSetup.cs` 的 `ScenePaths`。
- `Assets/Scripts/AI/AIAssistantBootstrap.cs` 的 `LevelScenes` 登记 `K3301`。
- `Assets/Scripts/AI/SafetyQARig.cs`：`KnowledgeBaseForScene` 映射 `AI/k3301_knowledge`；`ApplySceneProfile` 将 AI 入口放在右下角空位（底栏只占左侧 1668，右侧留空）。
- 封面 `Assets/Resources/LevelCovers/K3301.jpg` 1200×756，已按子关 1 全接线画面重做。

## 6. 素材说明

画面风格与 K31-04/K31-05、单相照明、PowerBox、K32-01 的写实设备渲染保持一致：实物断路器/漏保/电机/灯泡/螺丝刀/标识贴使用现有透明贴图（`breaker_3p.png` 已裁剪为 576×898，完整原图备份在 `.utmp/backup_art/breaker_3p_full.png`），箱壳、铜排、导轨、端子底座、螺钉头与舞台底纹由 `AgentScripts/K3301TexGen.cs` 程序化生成 9 张 `tex_*.png`（`tex_screw_head / tex_screw_slot / tex_box_yellow / tex_box_gray / tex_box_shadow / tex_busbar / tex_din_rail / tex_term_strip / tex_stage_bg`），导线仍由 UI 代码按线色绘制。视频与参考帧只作对照，不参与运行时加载。

子关放大绘制要点：箱内元素仍按设计坐标（Z 460×372、F 680×372、L 470×344、D 520×344、单排负荷箱 518×216）写，由 `BoxPainter` 统一乘缩放系数 k 输出位置/尺寸/字号；9 切片与平铺贴图设 `pixelsPerUnitMultiplier = 1/k`，让箱框圆角、阴影和导轨纹路随 k 等比放大；端子底座/螺钉/橙圈/标签/导线粗细、铜鼻子、拆线钮同样乘 `termK / wireK`。

## 7. 测试脚本（`AgentScripts/`，不参与打包）

- `K3301FullTest.cs`：
  - `Step0_SubNav`：初始子关 1 且本子关规则 5 条；点「子关2」切到子关 2（规则 3 条）；子关 2 里点子关 1 的端子被拦截；`GoToSub(0)` 回子关 1。
  - `Step1_Negative`：紧螺钉拦截接线、螺丝刀模式拦截接线、选色卡自动退螺丝刀、未复紧拦截检查。
  - `Step2_Errors`：子关 2 造错（YC5 黄线接照明 L → 电缆选型 2 分 + 线色 1 分；L_IN_N 上压两根 → 一孔多线 1 分 + 多余导线 3 分；漏 PE 3 分）→ 期望 `FAIL score=90 errors=5 deduct=10`。
  - `Step2b_StripTest`：点「继续修改」关弹窗，拆线中点 × 拆掉一根。
  - `Step3_WireAllSubs`：从子关 1 起逐关按玩家流程接线（拧松两端→选线材→选色卡→点两端→统一复紧）→ 每关 `CheckWiring()` 得 `PASS score=100`，点「下一子关」推进；子关 6 通过后出现「整关通关」弹窗（`通关卡片`，`再练一次` + `返回选关`），总计 20 根、6/6 通过。
  - `Step3b_FinalReset`：整关通关后点「再练一次」→ 回到子关 1、通过 0/6、无弹窗。
  - `Step4_LevelSelectCardCheck`：选关列表可加载 K3301。
- `K33NavTest.cs`：`LoadK33` / `CheckSpawned`（从选关场景 LoadScene 进入自动生成关卡）/ `BackToSelect` / `CheckSelectList`。
- 调试流程：`unity.exe command "editor.playmode stop"` → 等 4~5 秒到 `editor status` 为 `ready` → `unity.exe recompile --project-path E:\diangongUnity` → `unity.exe command "editor.playmode start"` → `capture game_view --width 2222 --height 1080`（实际 Game view 为 2222×1080，1920 设计画布水平居中偏移 151；传 1920×1080 会被横向压扁，不能用于验收/封面）。项目关闭了 Reload Domain，改脚本后务必停 Play 再重编，热重载不会重跑 `Start()`。

## 8. 实现差异与注意点

- 子关重建：`RebuildBoard()` 清空 `boardLayer / wireLayer / termLayer / wireBtnLayer` 后按 `curSub` 重画两个箱体或单箱；`ClearChildren()` 先把旧子物体 `SetActive(false)` 并 `SetParent(null)` 再 `Destroy`，否则同一帧内重建会出现重名旧按钮被测试或点击误中。
- 预览线单独放在 `previewLayer`（不随导线层清理），22 段在 `BuildUiRoot` 建一次复用。
- 端子/标签/导线缩放统一读 `termK / wireK`（在 `BuildPair / BuildSingle` 里设为该子关 k）；`RefreshScrewVisual` 只改颜色不受影响；`Update()` 里 `punch` 缩放作用在端子 rt 上。
- 子关数据：`ApplySubData()` 按 `curSub` 重算 `activeRules / activeTerms` 并给端子打 `active`；`Term.segOf` 在 `InitTermSegs()` 记录首次出现的段号，供点错端子提示用。
- 每个子关底部线材固定为 `segs[curSub].pack`，`SelectCablePack` 传其它线材会被提示并忽略；进入子关时自动选中该线材与第一个线芯。
- 负荷箱在子关 ④/⑤ 各只画一排（照明灯 3 端 / 三相电机 4 端），设计尺寸 518×216，端子标签在端子上方（`TermTagDrop` 向上 44 设计像素），说明文字放在端子下方 y=170，避免与标签重叠。
- 2026-12-24 晚按用户要求删掉顶栏（标题 / 副标题 / 「当前得分」/「子关 x/6 · 通过 n/6」）：`BuildHeader` 已移除，不再创建 `scoreText / progressText`，`RefreshScoreUI()` 为空实现；「重玩 / 返回选关」挪到子关卡栏右侧（x=1694 / 1768），子关标签宽 272、间距 8，舞台高度从 744 增到 822（`StageY=74, StageH=822`）。
- 当前不判断带电作业（本关无通电步骤），也不校验「总配电箱隔离开关分闸/挂禁止合闸牌」——该安全项在纯接线版本里以静态禁止合闸牌呈现，未纳入扣分。
