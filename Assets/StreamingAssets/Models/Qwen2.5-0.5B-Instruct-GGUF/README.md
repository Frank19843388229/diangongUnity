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

微调后模型（第 8 轮 refine6，从 refine4 以 3e-5 续训 12 步：分层抽样的隐患判分 68 条 + K31-02 知识库问答 19 条 + 其他知识库短问答回放 5 条；第 7 轮 refine5 退化已弃用）
在本地验证集（14 条隐患判分 + 8 条问答）上：判分完全命中 10/14（与 refine4 持平），证据命中原文率 0.982、证据规则复核通过率 0.964（refine4 为 0.948 / 0.897），问答字符召回 0.976；
完整 40 条隐患验证集 29/40（refine4 为 28/40），ev_sub 0.987、ev_rule 0.918；K31-02 知识库评测问答召回 0.873（与 refine4 相同，由运行时检索注入参考资料保证）。
0.5B 模型在 11 条规则的长上下文里仍偶有漏行或序号错位，线上 `HazardGraderRig.MergeHits`
会按原文子串 + 规则复核过滤不可信证据。上一轮 refine4 权重备份在 `E:\qwen_ft_work\backup\refine4-q4_k_m.gguf`，refine3 备份在 `E:\qwen_ft_work\backup\refine3-q4_k_m.gguf`，refine1 备份在 `E:\qwen_ft_work\backup\refine1-q4_k_m.gguf`。
