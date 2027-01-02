# Qwen2.5-0.5B-Instruct (GGUF, 微调 q4_k_m)

来源: 基于 https://huggingface.co/Qwen/Qwen2.5-0.5B-Instruct 本地 LoRA 微调后合并、转换并量化为 Q4_K_M

| 项目 | 值 |
| --- | --- |
| 文件 | `qwen2.5-0.5b-instruct-q4_k_m-ft.gguf` |
| 大小 | 397,813,184 字节 (379.4 MB) |
| 量化 | Q4_K_M（部分 896 维张量回退 q5_0/q8_0，见 llama.cpp 量化日志） |
| 微调任务 | 隐患排查判分（`序号\|考生原文证据片段` / `0`）+ 安全问答助手 |
| 训练数据 | `finetune/build_dataset.py` 生成的合成判分数据 + `Assets/Resources/AI/*_knowledge.json` 知识库问答 |
| 许可证 | Apache-2.0（基座模型许可证，衍生仍为 Apache-2.0） |

> 原版官方 `q2_k` 模型已备份到 `E:\qwen_ft_work\backup\qwen2.5-0.5b-instruct-q2_k.gguf`。
> 微调脚本与复现步骤见仓库根目录 `finetune/README.md`。

## 运行时读取路径

```csharp
string path = Path.Combine(Application.streamingAssetsPath,
    "Models/Qwen2.5-0.5B-Instruct-GGUF/qwen2.5-0.5b-instruct-q4_k_m-ft.gguf");
```

- Windows / macOS / Linux / iOS：可直接用 `File.Read` 或本地推理库按路径加载。
- Android：模型在 APK 内被压缩存放，必须先用 `UnityWebRequest` 拷到 `Application.persistentDataPath` 再加载。
- 需要配合 GGUF 推理运行时使用（如 LLMUnity / llama.cpp 的 Unity 绑定），本目录只存放权重文件。

## 提示

微调后模型（第 12 轮 refine10，从 refine8 以 3e-5 续训 15 步：沿用隐患判分 68 条 + K32-02/K32-03 知识问答 39 条 + 自我介绍问答 12 条 + 回放 5 条）
在重建后的本地验证集（14 条隐患判分 + 8 条问答）上：判分完全命中 10/14（refine8 为 9/14），证据命中原文率 0.966、证据规则复核通过率 0.931，问答字符召回 0.936；
完整 40 条隐患验证集 31/40（refine8 为 31/40，ev_sub 0.988 / ev_rule 0.964）；K32-02 问答召回 0.828、K32-03 0.883，自我介绍问法召回 12/12。
Frank 身份由常驻 systemPrompt + 知识库「Frank 自我介绍」条目 + 出口护栏保证，裸奔测试（不带参考资料直接问「你是谁」）也能自称 Frank。
0.5B 模型在 11 条规则的长上下文里仍偶有漏行或序号错位，线上 `HazardGraderRig.MergeHits`
会按原文子串 + 规则复核过滤不可信证据。上一轮 refine8 权重备份在 `E:\qwen_ft_work\backup\refine8-q4_k_m.gguf`，refine7 备份在 `E:\qwen_ft_work\backup\refine7-q4_k_m.gguf`，refine6 备份在 `E:\qwen_ft_work\backup\refine6-q4_k_m.gguf`，refine4 备份在 `E:\qwen_ft_work\backup\refine4-q4_k_m.gguf`，refine3 备份在 `E:\qwen_ft_work\backup\refine3-q4_k_m.gguf`，refine1 备份在 `E:\qwen_ft_work\backup\refine1-q4_k_m.gguf`。
