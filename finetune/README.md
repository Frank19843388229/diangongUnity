# Qwen2.5-0.5B-Instruct 混合微调（隐患排查判分 + 安全问答）

本目录是项目本地小模型的可复现微调脚本，**不会被打包进 Unity**（不在 `Assets/` 下）。
训练产物最终替换 `Assets/StreamingAssets/Models/Qwen2.5-0.5B-Instruct-GGUF/` 下的 GGUF。

## 数据

`build_dataset.py` 从项目代码/知识库自动构造混合数据集（约 1500 条）：

- **隐患排查判分**：复刻 `HazardGraderRig.buildPrompt` 与高低压规则（`LowRules` / `HighRules`），
  输入考生答案，输出 `序号|考生原文证据片段` 或 `0`。
- **安全问答**：读取 `Assets/Resources/AI/*_knowledge.json` 全部 289 条知识，
  复刻 `SafetyQARig` 的检索与提示词，输出简短口语化回答。

输出在 `data/`：`train.jsonl` / `val.jsonl` / `all.jsonl`，以及 CPU 训练用的子集：

- `train_tiny.jsonl`：180 条（高压 50 + 低压 50 + 短问答 80）。
- `train_focus.jsonl`：`build_focus.py` 生成，241 条（193 判分 + 48 短问答）。
  每条规则、每个表述单独成题，外加多命中混搭与零命中，用于修正第一轮欠拟合。
- 后续精修：`build_refine.py`（第 4 轮）、`build_refine2.py`（第 5 轮对抗数据：高压全覆盖子集
  + 低压长组合第 11 条锚点）。第 5 轮最终用其精选小集 `train_refine2_small.jsonl`（114 条，
  1 epoch，lr 1.5e-4，续训自 `out_refine1/adapter_final`，产物 `out_refine2`），
  但 `out_refine2` 过拟合退化；最终上线的是从 `out_refine1` 以 4e-5 低学习率再续训 1 epoch 的
  `out_refine3/adapter_final`（45 条小集，导出到 `export_refine3`，q4 权重 12/14 命中）；
  注意 `out_refine2` 小 lr 续训效果与 refine1 持平，未提升也未退化。
- 第 6 轮 refine4：`build_refine4.py` 生成 `train_refine4.jsonl`（K31-02 知识库问答 19 条 + 隐患判分保留 10 条）
  与 `val_k3102.jsonl`。从 `out_refine3/adapter_final` 以 lr 4e-5 续训 1 epoch（4 steps，约 13 分钟），
  导出 `export_refine4` 的 q4 覆盖上线权重（原 refine3 q4 备份到 `E:\qwen_ft_work\backup\refine3-q4_k_m.gguf`）。
  评测：默认验证集隐患完全命中 10/14（与 refine3 同）、ev_sub 0.948 / ev_rule 0.897、问答召回 0.976；
  K31-02 问答召回 0.873（与 refine3 相同，见 `eval_report_refine4_vs_refine3.json` / `eval_report_k3102_refine4.json`）。
- 第 7 轮 refine5：`build_refine5.py` 生成 `train_refine5.jsonl`（40 条：针对验证集失分模式构造的隐患样本 16 条 +
  K31-02 问答 19 条 + 问答回放 5 条），从 `out_refine4/adapter_final` 以 lr 4e-5 续训 1 epoch（5 steps），
  导出 `export_refine5`。评测退化（默认验证集 8/14，见 `eval_report_refine5_vs_refine4.json`），弃用。
- 第 8 轮 refine6（当前上线）：`build_refine6.py` 生成 `train_refine6.jsonl`（92 条：分层抽样的隐患判分 68 条
  （零命中 10 + 短答案 10 + 高压多命中 16 + 低压多命中 32）+ K31-02 问答 19 条 + 问答回放 5 条），
  从 `out_refine4/adapter_final` 以 lr 3e-5 续训 1 epoch（12 steps），导出 `export_refine6` 的 q4 覆盖上线权重
  （原 refine4 q4 备份到 `E:\qwen_ft_work\backup\refine4-q4_k_m.gguf`）。
  评测：默认验证集隐患完全命中 10/14（与 refine4 持平），ev_sub 0.982 / ev_rule 0.964（refine4 为 0.948 / 0.897）、
  问答召回 0.976；完整 40 条隐患验证集 29/40（refine4 为 28/40），ev_sub 0.987 / ev_rule 0.918；K31-02 问答召回 0.873（持平）。
  见 `eval_report_refine6_vs_refine4.json` / `eval_report_refine6_fullval_vs_refine4.json` / `eval_report_k3102_refine6.json`。

- 第 9 轮 refine7（当前上线）：新增 K31-06 知识库后重跑 `build_dataset.py`，`build_refine7.py` 生成
  `train_refine7.jsonl`（90 条：沿用 refine6 的隐患判分 68 条 + K31-06 知识库问答 17 条 + 问答回放 5 条）
  与 `val_k3106.jsonl`（17 条）。从 `out_refine6/adapter_final` 以 lr 3e-5 续训 1 epoch（11 steps，带
  `--grad-checkpoint`，约 30 分钟），导出 `export_refine7` 的 q4 覆盖上线权重（原 refine6 q4 备份到
  `E:\qwen_ft_work\backup\refine6-q4_k_m.gguf`）。
  评测：重建后的默认验证集隐患完全命中 9/14（refine6 8/14），ev_sub 0.980 / ev_rule 0.882（refine6 0.945 / 0.818），
  问答召回 0.962（持平）；完整 40 条隐患验证集 29/40（refine6 27/40），ev_sub 0.988 / ev_rule 0.932；
  K31-06 问答召回 0.811（与 refine6 相同，由运行时检索注入参考资料保证）。
  见 `eval_report_refine7_vs_refine6.json` / `eval_report_refine7_fullval_vs_refine6.json` / `eval_report_k3106_refine7.json`。

- 第 10 轮 refine8（当前上线）：全部 `*_knowledge.json` 顶部加入「Frank 自我介绍」条目后重跑 `build_dataset.py`，
  `build_refine8.py` 生成 104 条（隐患判分 68 + K31-06 问答 19 + 自我介绍问答 12 + 回放 5）。从 refine7 以 3e-5
  续训 13 步（约 35 分钟），导出 `export_refine8` q4 上线（refine7 q4 备份到 `backup\refine7-q4_k_m.gguf`）。
  默认验证集隐患 11/14（refine7 10/14），ev_sub 0.971 / ev_rule 0.912；自我介绍问答召回 1.0。
  refine9（无参考资料直问答小集）未让模型在裸奔时改口，未上线。
- 第 12 轮 refine10（当前上线）：新增 K32-02 / K32-03 知识库后重跑 `build_dataset.py`，`build_refine10.py` 生成
  124 条（隐患判分 68 + K32-02/K32-03 知识问答 39（两库合并去重，排除「Frank 自我介绍」条目）+ 自我介绍问答 12 + 回放 5）。
  从 `out_refine8/adapter_final` 以 lr 3e-5 续训 1 epoch（15 steps，`--batch-size 1 --grad-accum 8`，未加 `--grad-checkpoint`，
  约 24 分钟），导出 `export_refine10` 的 q4 覆盖上线权重（refine8 q4 备份到 `backup\refine8-q4_k_m.gguf`）。
  评测（同一重建验证集）：默认验证集隐患 10/14（refine8 9/14），ev_sub 0.966 / ev_rule 0.931（refine8 0.965 / 0.930），
  问答召回 0.936（持平）；完整 40 条隐患验证集 31/40（与 refine8 持平），ev_sub 0.988 / ev_rule 0.964（refine8 0.982 / 0.958）；
  K32-02 问答召回 0.828、K32-03 0.883（与 refine8 相同——运行时检索注入参考资料，模型照抄，分数由参考资料保证）；
  自我介绍问答召回 1.0。见 `eval_report_refine10_vs_refine8.json` / `eval_report_refine10_fullval_vs_refine8.json` /
  `eval_report_k3202_refine10.json` / `eval_report_k3203_refine10.json` / `eval_report_intro_refine10.json`。
- 身份锚定改为工程方案（不依赖权重记忆）：`SafetyQARig` / `LocalChat` 的常驻 systemPrompt 固定 Frank 人设；
  `SafetyQARig.LooksLikeIdentityLeak` 出口护栏拦截「阿里云 / AI 助手 / 模型 / 程序」等禁忌词并替换为 Frank 兜底；
  知识库零命中回复也改为 Frank 口吻。裸奔测试（无参考资料 system prompt + 直接问「你是谁 / 今天心情怎么样」）已通过。

> CPU 训练注意：本机 `--batch-size 2` 时训练进程会在 `c10.dll` 崩溃（0xC0000005，前几轮也出现过）；
> 改用 `--batch-size 1 --grad-accum 8`（等效 batch 8）后稳定，且约 4s/micro、79 tok/s，一轮 90 条样本约 7 分钟。
> 系统可用内存低于约 3GB 时会在加载权重或首次 forward 时报内存分配失败，可先关闭 Unity 编辑器，并加 `--grad-checkpoint` 降激活内存（速度约降到 17 tok/s）。

## 复现步骤（CPU 也可跑，约需数小时）

```powershell
# 1. 构造数据
python build_dataset.py
python build_focus.py

# 2. LoRA 训练（第一轮 + 继续训练示例；CPU 约 25~80 tok/s）
python train_lora.py --base E:\qwen_ft_work\models\Qwen2.5-0.5B-Instruct --out E:\qwen_ft_work\out_tiny `
  --train-file train_tiny.jsonl --val-file val_small.jsonl --epochs 1 --max-len 512 `
  --batch-size 2 --grad-accum 2 --lr 3e-4 --save-every 5
python train_lora.py --base E:\qwen_ft_work\models\Qwen2.5-0.5B-Instruct --out E:\qwen_ft_work\out_focus1 `
  --train-file train_focus.jsonl --val-file val_small.jsonl --epochs 1 --max-len 512 `
  --batch-size 2 --grad-accum 2 --lr 2e-4 --resume-adapter E:\qwen_ft_work\out_tiny\adapter_final

# 3. 合并 LoRA -> HF -> GGUF 并量化（脚本里已写好路径）
powershell -ExecutionPolicy Bypass -File export_gguf.ps1 -Adapter E:\qwen_ft_work\out_focus1\adapter_final

# 4. 对比评测（llama-cli，温度 0.3，与项目采样参数一致）
python eval_models.py --models "base=<原q2_k.gguf>,ft_f16=E:\qwen_ft_work\export\ft-f16.gguf,ft_q4=E:\qwen_ft_work\export\ft-q4_k_m.gguf,ft_q2=E:\qwen_ft_work\export\ft-q2_k.gguf"
```

## 环境（已在本机搭建）

- Python 3.10 venv：`E:\qwen_ft_work\venv`（torch CPU、transformers、peft、safetensors、gguf）
- 原始 HF 模型：`E:\qwen_ft_work\models\Qwen2.5-0.5B-Instruct`
- llama.cpp 二进制：`E:\qwen_ft_work\llama_cpp`
- llama.cpp 转换脚本源码：`E:\qwen_ft_work\llama_git`（新版 `convert_hf_to_gguf.py` 依赖 `conversion/` 目录）

> 注意：shell 里用 `python -` 从 stdin 传中文脚本时，PowerShell 会把中文字面量变成 `?`；
> 含中文的脚本请写成 UTF-8 文件再执行，或设置 `$env:PYTHONUTF8="1"`。
