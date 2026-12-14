# 绷带（Verlet）迁移文档

> 写于 2026-12-05 18:45。上一个会话 token 用尽，这份文档用来交接给下一个会话。  
> 只要读完这一份，就能接着干活，不需要翻聊天记录。



---

## 0. 一句话现状

一条真实尺寸的纱布绷带（10 cm 宽 × 1.8 m 长 × 2 mm 厚）躺在桌面上，从卷筒抽出，可以**任意位置折叠 / 指定展开哪一折 / 折角可调 / 无限续布**，  
按钮「缠一缠」能把它**螺旋缠到桌上的手臂（胶囊）上并挂住**。功能全部实测通过，控制台 0 error。  
剩下的是外观瑕疵和交互边界，见第 7 节。

---

## 1. 需求

### 原始需求（上一轮交接）

- Unity 6 / 纯 C# / 无第三方插件 / 只用运行时脚本 / 可 CLI 打包。
- Verlet 粒子链一一对应骨骼并驱动蒙皮绷带；首粒子锚定卷筒，末粒子鼠标 / 触屏拖拽（带阻尼）。
- 底部按钮：折一折、展开一折、全部展开；Gizmo 调试开关（发布默认关）。
- 公开参数：粒子数、迭代次数、阻尼、距离刚度、折痕角度；防爆炸保护；不要编辑器代码。
- 全新重写，不复用旧绷带脚本（旧的已删，备份见第 9 节）。

### 后续追加（都已确认，不用再问）

1. **任意折叠**（原话「我要任意折叠」）：布条任意位置都能折（点选位置 → 折一折），  
   不再受自动选位 / 折痕最小间距 / 离卷筒半条布长的限制；还要能指定展开哪一折、折叠角度可调。
2. **改成无限长度**：布条拖到头会从卷筒继续送布，卷筒里的布用不完。
3. **做成真正的绷带**（原话「能做绷带吗？？感觉有点奇怪」，用户选了「要能缠绕（绕在物体上）」）：  
   按真实尺寸重做，并且能绕在物体上 —— 这是本轮最后完成的部分。

### 工作风格（用户明确要求）

- **嫌慢**（「一个任务修一天」）：果断改，一次改动只跑一遍验证，别层层深挖。
- 界面文案和汇报**用中文**。
- **不可逆操作先确认**。
- **代码里别写死世界坐标**（手臂位置现在是按布条弧长算出来的，就是这么来的）。

---

## 2. 环境与工作流

### 项目

- 工程：`E:\diangongUnity`（Unity 6000.6.3f1）
- 场景：`Assets/Scenes/BandageDemo.unity`
- 脚本：`Assets/Scripts/Bandage/`

### 命令行（实际用的是这个）

```bash
D:\unity-cli\unity.exe        # bash 里写 /d/unity-cli/unity.exe
```

常用命令：

```bash
# 一键：停 Play → 重编译 → 等编译完 → 进 Play → 报 codeLoadCount / 报错
bash .utmp/bandage/rc.sh

# 编辑器状态（playMode / compiling / codeLoadCount / frameCount）
/d/unity-cli/unity.exe --no-banner command editor status --format json --result-only --timeout 60

# 跑一段 C# 片段（文件里的代码直接当脚本体，必须 return 一个值）
/d/unity-cli/unity.exe --no-banner command script eval --file .utmp/bandage/xxx.cs --format json --result-only --timeout 90

# 截图（注意要 --source screen，否则会失败）
/d/unity-cli/unity.exe --no-banner command capture game_view --source screen --output-path .utmp/bandage/xxx.png --format json --result-only --timeout 60

# 控制台报错
/d/unity-cli/unity.exe --no-banner command console get --tail 20 --level Error --format json --result-only --timeout 60

# 停 / 进 Play
/d/unity-cli/unity.exe --no-banner command editor.playmode stop  --format json --result-only --timeout 60
/d/unity-cli/unity.exe --no-banner command editor.playmode start --format json --result-only --timeout 90
```

### 模拟真实点击（重要）

真实鼠标点不到，用 PlayerPrefs 命令驱动器：

1. `script eval --file .utmp/bandage/driver_install.cs` → 它会 `comp.enabled = false`，  
   自己每帧喂合成指针状态，调用私有的 `HandleUi / HandleWorldPointer / Simulate / ApplyToBones / RefreshUiState`。
2. 把命令写进 `.utmp/bandage/cmds.txt`（格式 `tap:x:y` / `down:x:y` / `move:x:y` / `up` / `wheel:v` / `wait:帧数`）。
3. `script eval --file .utmp/bandage/send.cs` 把文件内容塞进 PlayerPrefs `__vbcmds`，驱动器下一帧读取。
4. 退出 Play 后必须清：`script eval --file .utmp/bandage/cleanup.cs`（清 `__vbcmds` / `__vbframe` / `__ptrlog`）。

**坑：按钮坐标**。`where2.cs` 读出来的按钮位置是 RectTransform 的 pivot（y=27），  
但实际可点区域在 **y ≈ 55**（CanvasScaler 缩放导致）。实测可用坐标（839×436 窗口）：

```
折一折 (215,55)   缠一缠 (351,55)   展开一折 (487,55)   全部展开 (623,55)
```

### 其它

- 用户提过第三方 Unity MCP Bridge 在 `localhost:7800`；ZCode 里配的是 relay  
  `C:\Users\HUAWEI\.unity\relay\relay_win.exe --mcp --project-path "E:\diangongUnity"`。  
  **本会话全程没用它**，用的是上面的 unity-cli，够用。
- 项目关闭了域重载，所以每次进 Play 都要重新 `driver_install`。

---

## 3. 文件清单

| 文件                                           | 行数    | 作用                                                      |
| -------------------------------------------- | ----- | ------------------------------------------------------- |
| `Assets/Scripts/Bandage/VerletBandage.cs`    | ~2474 | 主体：Verlet 求解、折叠 / 展开、无限续布、缠绕、碰撞、输入、UI 状态机、相机            |
| `Assets/Scripts/Bandage/VerletBandageRig.cs` | 459   | 运行时生成骨骼链 + 蒙皮网格（粒子 ↔ 骨骼一一对应）                            |
| `Assets/Scripts/Bandage/VerletBandageUi.cs`  | 188   | 代码生成底部按钮条（不依赖 EventSystem），`HitTest` 判定点击               |
| `Assets/Scripts/Bandage/BandagePointer.cs`   | 231   | 指针状态抽象（鼠标 / 触屏统一成 position / pressed / held / released） |

> 场景里**看不到骨骼和网格**，都是运行时生成的（编辑模式下没有），这是设计如此，不是 bug。

---

## 4. 已实现功能与关键实现点

### 4.1 折叠 / 展开（任意位置）

- 折痕 = 角度锁（`SolveCreaseRigid` 当刚性三角形解算），记录 `foldAxis` / `foldUp` / `creaseLayers`。
- 每道折痕的折角独立存在 `float[] creaseAngleDeg`，读 `CreaseAngleAt(joint)`。
- `CanFoldAt(joint, gap)` 统一判定（gap=1 = 只禁止抢同一个粒子），**没有**「离卷筒半条布长」的限制了。
- 公开接口：
  ```csharp
  Fold()                                  // 有点选位置就折那里，否则自动选位
  FoldAt(int joint, float angleDegrees)   // 指定位置 + 指定折角
  SetCreaseAngle(int joint, float deg)    // 改已有折痕的角度
  AddCrease(int joint) / RemoveCrease(int joint)
  UnfoldOne()                             // 选中了某折就展它，否则展最外层
  UnfoldAll(bool animate = true)
  ResetChain()
  WrapAround(float turns = 0f)            // 缠绕
  ```

### 4.2 展开起始角的坑（上一轮遗留，已修）

现象：三折叠展开最外两折后布条翘起鼓包，`StartUnfold` 量到 167.3° 而不是 180°。  
原因：竖直方向只差 1.3°，差的是**水平面内的歪斜**，原来的两向量夹角量不出来。  
修法：新增 `DihedralAngle(d0, d1, axis)` —— d0/d1 先投影到垂直折轴的平面再取有符号夹角；  
并对已记录折轴的折痕在 ±15° 内直接采信记录值。结果 `from` 179.4°→180°，p19 从 107 mm 落到 5.5 mm。

### 4.3 指定展开某折

`RemoveCrease(joint)` 若直接展，会把尾巴按到桌面以下（偏移 -200 mm）。  
改成走 `StartUnfoldChain`：**先把包着它的外层逐道剥掉，再展目标折**。

### 4.4 点选精度

`PickStrip` 原来只比「沿射线距离」，俯视时靠后的段 along 更小，点布条中间会命中 3 个关节之前那一段（偏 23 cm）。  
改成先比**垂直距离**（4e-4 容差内再比 along）。

### 4.5 无限长度

- 参数：`infiniteLength`（默认开）、`maxParticles`（默认 160）、`growBatch`（默认 6）。
- `AppendTail(extra)` 把所有 per-particle 数组 `Array.Resize`，骨骼接在最后，重建网格 + 放大 `smr.localBounds`。
- 触发点在 `UpdateDragTarget`：抓末端、到锚点直线距离超过 `dragReach`（总长 0.98）且差 > 0.3 段时按需续布。
- **坑**：续布后必须把原来抓的那个粒子 `invMass` 放回 1，否则它一直钉在半空（实测尾巴飘在 944 mm）。

### 4.6 真实尺寸 + 缠绕（本轮完成）

- 尺寸：布宽 0.1 m、长 1.8 m、厚 2 mm、卷筒半径 0.09 m / 厚 0.105 m、粒子 60 个（段长 30.5 mm）。
- `FitRollVisual()`：按 `rollRadius` / `rollDepth` 缩放场景里的卷筒模型并落到桌面，模型和碰撞一致。
- 手臂（缠绕对象）：`buildWrapTarget` 打开且 `wrapTarget` 留空时，运行时生成胶囊。  
  **位置不是写死的**，由 `PlaceGeneratedWrapTarget()` 按弧长算：  
  取布条上 `wrapArcDistance`（场景里 0.8 m）处那一点，让手臂**横跨**布条、轴线正压在该点，抬高 6 mm 让布条能从底下穿过。
- 碰撞：胶囊按「轴线两端 + 半径」算（`wrapA` / `wrapB` / `wrapHitRadius`），拖拽时用它的 Collider 把尾巴贴到表面（`ScreenToSurface`）。
- `WrapAround(turns = 0)`：从起点开始沿螺旋线铺开，`AdvanceWind` 用 smoothstep 在 0.45 s 内把粒子挪到螺旋线上，然后交回物理，靠接触和摩擦挂住。

**这一块踩了三个坑，下一个会话别再踩：**

1. **手臂够不到**。原来位置写死在 Inspector（`wrapLocalPosition`），布条末端离手臂表面 26 cm，  
   `WrapAround` 把末端硬拽到螺旋线上，相邻段被拉长 13 倍 → 物理一帧把整条布拽回桌面，看起来「点了没反应」。  
   → 改成按弧长自动摆位（见上）。
2. **起点选错**。原来取「离轴最近的粒子」= 最末那颗，只剩半个布段（0.15 m），`maxTurns` 不够。  
   → 现在同时要求「后面的布够绕一圈」（`总长 - arcs[i] >= 2πR ≈ 0.49 m`）和「离轴在 `wrapHitRadius + 0.1` 内」，  
   都不满足就 `return false`，绝不硬拉。
3. **`wrapYaw` 语义变了**。现在是「相对布条走向的偏转」，范围 -90~90。  
   如果场景里还留着旧值 149，会被夹到 90°（手臂顺着布条躺），布条全程贴着轴，永远缠不上。  
   场景已改成 12，**改这个值时注意**。

---

## 5. 参数表

### 场景里的实际值（`BandageDemo.unity` 已保存）

| 参数                                                          | 值                                     |
| ----------------------------------------------------------- | ------------------------------------- |
| `particleCount`                                             | 60                                    |
| `stripLength`                                               | 1.8                                   |
| `bandageWidth` / `thickness`                                | 0.1 / 0.002（C# 默认 0.0018，场景里是夹取下限）    |
| `rollRadius` / `rollDepth`                                  | 0.09 / 0.105                          |
| `foldLayerLength`                                           | 0.42                                  |
| `bendStiffness`                                             | 0.4                                   |
| `wrapRadius` / `wrapLength`                                 | 0.075 / 0.52                          |
| `wrapArcDistance` / `wrapYaw`                               | 0.8 / 12                              |
| `orbitTarget` / `orbitYaw` / `orbitPitch` / `orbitDistance` | (-0.28, 0.05, 0.55) / -34 / 46 / 1.55 |
| `gizmoRadius` / `grabRadiusPixels` / `pickTolerancePixels`  | 0.005 / 80 / 18                       |

> C# 里的默认值和场景值有几处不同（比如 `wrapArcDistance` 默认 1.05、相机默认 -31/30/1.9）。  
> **场景里保存的值优先**，改默认值不会影响已保存的场景。

### 调参指引

`VerletBandage.cs` 顶部的类注释里有完整的「现象 → 调哪个参数」对照表，改之前先看那里。  
最常用的几条：

- 布条像橡皮筋 → 迭代次数 8~12，距离刚度保持 1
- 折好的布层陷进桌面 / 抖动 → 迭代次数调大，布厚别小于 0.004
- 折痕松手就摊平 → 折痕刚度 1，迭代次数调大
- 手机上卡 → 粒子 24~~32，迭代 4~~6（自碰撞按段数平方增长）
- 缠不满一圈 → 调小 `wrapArcDistance`（剩下的布长就是能缠的长度）

---

## 6. 测试记录（本轮实测）

全部用合成点击走真实代码路径（不是直接调函数），窗口 839×436：

| 项           | 结果                                  |
| ----------- | ----------------------------------- |
| 折一折 ×3      | creases = 17 / 31 / 45，布叠收在卷筒旁，不碰手臂 |
| 展开一折 ×3     | creases 归 0，落平，无 NaN                |
| 再折三折 → 全部展开 | creases 归 0，尾巴回桌面                   |
| 拖尾续布        | 60 → 68 粒子                          |
| 缠一缠         | 绕轴 **-784°（2.2 圈）**，34/68 粒子贴住手臂    |
| 缠完静置 10 s   | 不回弹不散开（`totalTurn` 稳定），尾部自然垂下       |
| 环绕 / 滚轮     | 正常，不误触布条                            |
| 控制台         | 0 error                             |

截图（`.utmp/bandage/`）：`w4_cam.png`（缠绕全景）、`w6_final.png`（续布后再缠）、`w5_fold3.png`（三折）、  
`r1_fold3` / `r3_unfold1` / `r7_unfoldall` / `r9_orbit`（上一轮回归）。

---

## 7. 已知问题 / 没做的

**外观**

- 三层叠时顶层仍塌约 1.5 mm；最外层末端粒子下面没支撑会垂一个层高。
- 缠好之后布条末端那一小截会垂到桌面（真实绷带也会垂，但这里没有「粘住」效果）。
- 折叠动画期间尾巴是运动学的，会穿过桌面（所以「指定展开被包住的折痕」必须先剥外层）。

**交互**

- 缠好之后点「折一折」还是能折，会在手臂上折出奇怪形状 —— **没做「已缠绕」状态锁**，这是最值得补的一个。
- `RefreshUiState` 里「缠一缠」只在 `creaseCount == 0` 时可用（有折痕就不能缠），这是有意的。
- 真实鼠标 / 触屏没测过（全程合成指针），Gizmo 调试视图这轮没进去看。

**环境**

- 项目里本来就有 32 个 EventSystem，控制台常年一条 `KeyNotFoundException: 'services-gateway'`，  
  **都是既有问题，不是绷带造成的**，别去修。

---

## 8. 下一步建议（按优先级）

1. 加「已缠绕」状态：缠完禁用折一折 / 展开（或允许「松开」回到平铺）。
2. 缠绕视觉：`pitch = bandageWidth * 0.9`，改成 `0.5` 左右能做出真实的半叠压；但要盯自碰撞抖动。
3. 手机实测：粒子降到 32，迭代 5，看帧率和触摸手感。
4. 多缠几圈 / 缠满整条手臂：现在受布长限制（`wrapArcDistance` 决定剩多少布），可以配合无限续布。

---

## 9. 备份与回滚

| 路径                                                                    | 内容                   |
| --------------------------------------------------------------------- | -------------------- |
| `Backups/BandageDemo_before_bandage_scale_20261205/BandageDemo.unity` | 改真实尺寸**之前**的场景       |
| `Backups/BandageRoll_legacy_20261205/`                                | 旧的绷带脚本（已删，只留备份，不要复用） |

回滚场景：把上面那个 `.unity` 覆盖回 `Assets/Scenes/BandageDemo.unity` 即可。  
**注意**：当前场景是**有意保存**的（真实尺寸 + 新相机 + `wrapArcDistance` / `wrapYaw`），不是误改。

---

## 10. 交接检查清单

下个会话开工前：

- [ ] `bash .utmp/bandage/rc.sh` 跑通（`codeLoadCount` 会 +1，`playMode: playing`）
- [ ] `script eval --file .utmp/bandage/reg.cs` 看到 `creases=0 nan=0 count=60`
- [ ] 需要点击测试时先 `driver_install.cs`，按钮坐标用 y=55
- [ ] 收工：停 Play + `cleanup.cs` 清 PlayerPrefs

诊断脚本都在 `.utmp/bandage/`（不进版本库）：`reg.cs`（状态总览）、`wrapchk.cs`（缠绕几何 / 圈数）、  
`tailgeo.cs`（布条与手臂的距离）、`where2.cs`（尾巴和手臂的屏幕坐标）、`cam.cs` / `set_cam.cs`（调相机）、  
`set_wrap.cs`（改场景里的缠绕参数）。
