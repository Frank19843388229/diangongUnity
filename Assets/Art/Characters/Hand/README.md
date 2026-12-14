# 张开五指手 · 2D 骨骼素材（Unity 原生方案）

## 概览

| 项 | 值 |
|---|---|
| 源图 | `open_hand_raw.png`（1254×1881，RGBA 透明底） |
| 部件数 | 12（小臂 1 + 手掌 1 + 拇指 2 节 + 四指各 2 节） |
| 节点数 | 13（`Hand_Rig` 根 + 12 个枢轴节点） |
| 实现方式 | Transform 枢轴层级 + SpriteRenderer，姿态由代码插值 |
| 依赖 | 无（不依赖 Spine、不依赖 2D Animation 蒙皮包） |
| 静止态自检 | 全零姿态合成图与原始骨架反算图**逐像素零差异**（最大通道差 0，不一致像素 0） |

> 早期曾走 Spine 4.1 路线，因 Unity 6.3 已把 `Object.GetInstanceID()` 标为 error 级移除、
> spine-unity 4.1 官方支持上限为 Unity 2023.1，兼容补丁面过大，遂改为原生方案。
> Spine 相关文件（JSON / atlas / 图集 / 运行时包）已移至工程外 `E:\UnityImageDealWith\_spine_removed\`，不再参与编译。

## 部件清单

枢轴为图像坐标（x 向右，y 向下）；尺寸为该部件裁切框宽×高（像素）。

| 部件 | 部位 | 父节点 | 枢轴 (x, y) | 尺寸 w×h | z |
|---|---|---|---|---|---|
| `arm` | 小臂 | —（根） | (750, 1700) | 642×436 | 0 |
| `palm` | 手掌 | `arm` | (700, 1470) | 1195×1211 | 1 |
| `thumb_p` | 拇指近节 | `palm` | (300, 1000) | 280×243 | 2 |
| `index_p` | 食指近节 | `palm` | (475, 700) | 229×258 | 3 |
| `middle_p` | 中指近节 | `palm` | (705, 700) | 214×318 | 4 |
| `ring_p` | 无名指近节 | `palm` | (915, 700) | 220×238 | 5 |
| `pinky_p` | 小指近节 | `palm` | (1110, 760) | 185×198 | 6 |
| `thumb_d` | 拇指远节 | `thumb_p` | (180, 860) | 300×203 | 7 |
| `index_d` | 食指远节 | `index_p` | (470, 490) | 207×387 | 8 |
| `middle_d` | 中指远节 | `middle_p` | (707, 430) | 197×439 | 9 |
| `ring_d` | 无名指远节 | `ring_p` | (920, 510) | 201×412 | 10 |
| `pinky_d` | 小指远节 | `pinky_p` | (1115, 650) | 220×458 | 11 |

## 层级

```
Hand_Rig (HandPosePlayer, localScale ≈ 0.0239)
└─ arm
   └─ palm
      ├─ thumb_p ── thumb_d
      ├─ index_p ── index_d
      ├─ middle_p ── middle_d
      ├─ ring_p  ── ring_d
      └─ pinky_p ── pinky_d
```

每节枢轴都落在**关节**上（近节 = 掌指关节，远节 = 指间关节），因此绕节点旋转即为关节弯曲。

## 文件说明

| 文件 | 内容 |
|---|---|
| `images/*.png` | 12 张分层透明底 PNG（切件源图，本方案唯一图像依赖） |
| `Hand_Rig.prefab` | 由编辑器脚本生成的现成预制体，可直接拖入场景 |
| `open_hand_raw.png` | 重绘源图，仅备查 |
| `README.md` | 本说明 |

生成/导入脚本（工程内）：

| 脚本 | 作用 |
|---|---|
| `Assets/Editor/HandNativeSetup.cs` | 批量设置 Sprite 导入参数、生成 `Hand_Rig.prefab`，并提供菜单入口 |
| `Assets/Scripts/Characters/HandPosePlayer.cs` | 运行时姿态播放器（握 / 松插值） |

## 导入设置（脚本自动完成）

选中 `images/*.png` 后由脚本统一设置为：

| 参数 | 值 |
|---|---|
| Texture Type | Sprite (2D and UI) |
| Sprite Mode | Single |
| Pixels Per Unit | 100 |
| Pivot | Custom（按上表逐件对齐关节） |
| Mesh Type | Full Rect |
| Generate Mip Maps | 关 |
| Alpha Is Transparency | 开 |
| Filter Mode | Bilinear |
| Wrap Mode | Clamp |
| Compression | None |
| Max Size | 2048 |

菜单入口：`Tools > 电工仿真 > 手部素材`

| 菜单项 | 作用 |
|---|---|
| ① 应用 Sprite 导入设置 | 只重设 12 张图的导入参数（幂等，已正确则跳过） |
| ② 重新生成 Hand_Rig 预制体 | 按当前导入参数重建预制体 |
| ③ 全部重做 | ① + ② |

首次编译后脚本会**自动执行一次**：导入参数不对才改，预制体不存在才建。

## 运行时用法

```csharp
using Diangong.Hands;

// 预制体上的组件
var hand = GetComponent<HandPosePlayer>();

yield return hand.Grip(0.18f);      // 握紧（0.18 秒过渡）
yield return hand.Release(0.18f);   // 松开

hand.SetGripping(true);             // 立即切换，无过渡
hand.SetGrip01(0.5f);               // 手动指定 0~1 进度（0 张开 / 1 握紧）
```

`gripPose` 数组在 Inspector 可逐关节调参：

| 字段 | 含义 |
|---|---|
| `bone` | 节点名 |
| `rot` | 绕 Z 旋转角（度，正 = 屏幕逆时针） |
| `scaleY` | 纵向缩放（<1 = 透视缩短） |
| `offsetYpx` | 图像坐标下移量（像素，用于把指根压到掌顶切口之下） |

## 抓握为什么用"压扁"而不是"大角度弯曲"

切件时按关节做的是**平切**：`*_p` 近节只有左右两侧描边，上下是直切口；只有 `*_d` 远节带圆指尖与指节横线。
因此单节旋转超过 ±45° 就会露出无描边的直切口，视觉上像被切断。

正视图（掌心朝向观者）的握拳在 2D 里无法靠旋转表达"手指向观者弯折"，本方案改用：

1. 近节 / 远节**纵向压扁**（`scaleY` 0.6 左右）——模拟透视缩短；
2. 子节点位置随父节点缩放自动内收（Transform 层级天然实现）；
3. 近节略微下移（22 px），把指根压到掌顶切口下方遮挡；
4. 微量旋转（±3~4°）避免过于机械。

小指近节只是一片贴掌缘的楔形切片、拇指近节是对角带状，形变会露馅，故这两件保持不动，只压其远节。

## 已知限制

- **补面露色**：切件在指根下方垫了纯色平涂（掌心补面）。手指压扁让位后，补面会以略平的色块露出，属该切件方案固有特征；在游戏内手部实际尺寸（约 90–110 px 高）下不可见。
- **平切口**：大角度弯曲仍会露直切口，本方案已把旋转限制在 ±4° 内。
- **掌顶横线**：掌部上缘本身是平切边，指根下移后该边可能隐约可见，同样在游戏尺寸下不可见。
- **单图非图集**：12 张独立贴图，未打图集。若走 URP Sprite Atlas / SRP Batcher 批量渲染需求，可后续加 Sprite Atlas。
- **仅正面视角**：只做了掌心朝观者的一套，无侧视 / 背视。

## 复现脚本（位于 `E:\UnityImageDealWith\tools\`）

| 脚本 | 作用 |
|---|---|
| `slice_open_hand.py` | 切件、补面、生成分层 PNG 与几何元数据 |
| `compose_hand_pose.py` | 按层级合成任意姿态；零姿态自检；输出张开/半握/握紧对比图 |
| `render_from_spine_open.py` | （历史）按 Spine JSON+atlas 反算 setup pose，已停用 |
| `preview_open.py` | （历史）分层总览与弯曲压力测试，已停用 |

自检基准图：`SpineHandOpen/preview_from_json.png`（历史 Spine 反算图，与源图静止态一致，作为几何基准保留）。
本目录内 `preview_pose_compare.png` 为三联对比（张开 / 半握 / 握紧）＋指节放大；工程外同源图为 `SpineHandOpen/preview_native_*.png`。
