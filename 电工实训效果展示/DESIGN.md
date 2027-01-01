# DESIGN.md — 电工实训效果展示

## 一、全局视觉约定

- 画布：1280×720；页面 padding 60px；安全内容区 x 60–1220、y 60–660；页脚固定 y = 670，字号 14px。
- 视觉基调：沿用实训软件界面的深海军蓝 + 琥珀橙点缀，截图本身是视觉主角，背景只做低对比衬托。
- 配色：底色 `#0A1420`；卡片 `#112235`；分隔线 `#22364C`；正文 `#F3F7FC`；辅助字 `#9CB1C8`；主色 `#FFB020`（琥珀橙）；辅色 `#5BA8FF`；语义绿 `#3FCF8E`。
- 字体：中文与西文统一 `Microsoft YaHei`；主标题 Bold 700，正文 Regular 400。
- 字号阶梯：封面主标题 68px；页面标题 34px；大数字 54px；正文 17/18px；标签 14–15px；页脚 14px。
- 视觉母题：左上琥珀色编号式眉题（01 / …）+ 底部固定页脚（左：电工实训仿真 · 效果展示；右：日期与页码）。
- 配图清单：

| 文件 | 用途 | 来源 | 使用页 |
| --- | --- | --- | --- |
| `assets/ai_loading.png` | 启动加载与 AI 预热界面 | 真实运行截图 | P2 |
| `assets/material_drawer.png` | 选关页素材说明抽屉展开态 | 真实运行截图 | P3 |
| `assets/sim_closed.png` | K3101 模拟屏全合闸 / 摇杆工作位 | 真实运行截图 | P4 |
| `assets/sim_open.png` | K3101 模拟屏分闸 / 摇杆试验位 | 真实运行截图 | P5、P1 |
| `assets/megger_idle_crop.png` | 兆欧表摇柄 0° 起始 | 真实运行截图裁切 | P6 |
| `assets/megger_turn_crop.png` | 兆欧表摇柄 55° 转动中 | 真实运行截图裁切 | P6 |
| `assets/sign_before.png` | 211 迷你标示牌文字溢出（修正前） | 用户反馈截图 | P7 |
| `assets/sign211_top.png` | 211 迷你标示牌修正后 | 真实运行截图裁切 | P7 |
| `assets/confetti.png` | 完成时碎纸屑 | 真实运行截图 | P8、P1 |

## 二、逐页设计

### P1 封面
- title：电工实训仿真 · 效果展示
- type：cover；role：hero；rhythm：peak；layout：左文右拼贴截图
- visual：`assets/sim_open.png` + `assets/confetti.png` 拼贴（右侧）
- density：字数约 60 / 图片 2 张 / 留白约 45%
- anti_pattern：禁止居中大标题 + 三卡片排布；禁止给截图叠文字
- description：展示 2026-12-31 的 5 项体验更新：AI 预热、选关素材说明抽屉、K31 模拟屏手绘开关与摇杆、兆欧表摇柄绕 Y 轴、标示牌与完成碎纸屑。

### P2 启动预热
- title：启动先预热本地模型，再进入选关
- type：content；role：supporting；rhythm：valley；layout：左文右图（704×396）
- visual：`assets/ai_loading.png`
- density：字数约 150 / 图片 1 张 / 留白约 20%
- anti_pattern：禁止把流程写成 4 个等宽卡片；禁止图片裁掉标题区
- description：启动加载页先做硬件筛查；通过后加载本地模型并发送「你好」预热消息（24 token、不写对话历史），完整输出后才标记就绪进入选关；不支持或失败则跳过预热走知识库降级；进入关卡后复用同一常驻模型实例。

### P3 选关抽屉
- title：素材说明收进右下角抽屉
- type：content；role：supporting；rhythm：valley；layout：左图右文（704×396）
- visual：`assets/material_drawer.png`
- density：字数约 130 / 图片 1 张 / 留白约 20%
- anti_pattern：禁止把说明直接平铺在选关卡片上；禁止图片遮住标题
- description：收起态仅右下角 10px 淡字「素材说明」；点击后右侧滑出 440×126 抽屉，含素材说明与 QQ 3067625388，点击正文可复制并 2 秒还原；切页时随页面销毁不残留。

### P4 模拟屏手绘开关
- title：模拟屏：手绘刀闸与手车摇杆
- type：content；role：supporting；rhythm：peak；layout：左文右大图（784×441）
- visual：`assets/sim_closed.png`
- density：字数约 110 / 图片 1 张 / 留白约 15%
- anti_pattern：禁止在图上覆盖说明标签；禁止把截图缩成缩略图
- description：K3101/K3102 共用模拟屏；QF410/411/401 改为上下触头 + 可动刀闸（合闸红色竖直），401 手车改为弧形刻度 + 底座 + 可摆动手柄摇杆（工作位在右）；控件命名不变以保持流程与自动回归。

### P5 模拟屏旋转动画
- title：刀闸摆开，摇杆甩向试验位
- type：content；role：supporting；rhythm：valley；layout：左大图右文（784×441）
- visual：`assets/sim_open.png`
- density：字数约 120 / 图片 1 张 / 留白约 15%
- anti_pattern：禁止把两个角度数值塞进巨型数字同排长文；禁止重复 P4 版式
- description：分闸时刀闸绕下铰链 0° 旋到 -35°（160°/s，约 0.22s，红变绿）；手车摇杆 -42° 摆到 +42°（240°/s，约 0.35s，蓝变绿）；角度跨重建保留，首次进入或重玩直接归位。

### P6 兆欧表摇柄
- title：兆欧表摇柄改绕竖轴 Y 转动
- type：content；role：supporting；rhythm：valley；layout：左文右双竖图（300×346）
- visual：`assets/megger_idle_crop.png`、`assets/megger_turn_crop.png`
- density：字数约 130 / 图片 2 张 / 留白约 20%
- anti_pattern：禁止把摇柄画成平面转圈；禁止两张截图一大一小不等高
- description：x=58·cosθ、纵深 y=14·sinθ，摇臂按 cosθ 透视缩短；握把保持竖直并按 sinθ 轻微缩放 ±6%；转到轴后/轴前切换轴座与握把前后遮挡；角度递减与 Scene2 一致。

### P7 标示牌细节
- title：迷你标示牌不再溢出牌面
- type：content；role：supporting；rhythm：valley；layout：左文 + 修正前/后对比图
- visual：`assets/sign_before.png`、`assets/sign211_top.png`
- density：字数约 120 / 图片 2 张 / 留白约 20%
- anti_pattern：禁止只放修正后不放修正前；禁止用箭头连线穿过文字
- description：原 46×32 小牌字号下限 13，四字一行放不下导致红字上下溢出；改为字号随牌高 8–26px 自适应 + Truncate，小牌放大到 56×40；401 双牌间距 60 不重叠。

### P8 完成碎纸屑
- title：完成时撒下彩色碎纸屑
- type：content；role：supporting；rhythm：peak；layout：左图右文（704×396）
- visual：`assets/confetti.png`
- density：字数约 120 / 图片 1 张 / 留白约 20%
- anti_pattern：禁止只写「撒花」不解释独立图层；禁止把动画参数堆成表格
- description：最终完成撒 90 片、普通阶段完成撒 44 片，方纸片与细长彩带混排；重力下坠、左右摇摆、旋转与 scaleX 翻面，约 4 秒落完淡出；独立彩纸层不被阶段重建清掉，重播/重玩自动清理。

### P9 收尾
- title：五项体验更新
- type：ending；role：hero；rhythm：peak；layout：左清单 + 右侧巨型编号
- visual：无截图；右侧巨型数字 05
- density：字数约 160 / 图片 0 张 / 留白约 35%
- anti_pattern：禁止四卡片预览；禁止铺满正文段落
- description：汇总 5 项更新与对应关卡，底部标注日期与提交 4997f69。
