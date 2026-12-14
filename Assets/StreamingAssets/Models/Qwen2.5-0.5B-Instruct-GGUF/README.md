# Qwen2.5-0.5B-Instruct (GGUF, q2_k)

来源: https://huggingface.co/Qwen/Qwen2.5-0.5B-Instruct-GGUF

| 项目 | 值 |
| --- | --- |
| 文件 | `qwen2.5-0.5b-instruct-q2_k.gguf` |
| 大小 | 415,182,688 字节 (395.9 MB) |
| 量化 | Q2_K（该仓库中最小的量化版本） |
| 许可证 | Apache-2.0 |

## 运行时读取路径

```csharp
string path = Path.Combine(Application.streamingAssetsPath,
    "Models/Qwen2.5-0.5B-Instruct-GGUF/qwen2.5-0.5b-instruct-q2_k.gguf");
```

- Windows / macOS / Linux / iOS：可直接用 `File.Read` 或本地推理库按路径加载。
- Android：模型在 APK 内被压缩存放，必须先用 `UnityWebRequest` 拷到 `Application.persistentDataPath` 再加载。
- 需要配合 GGUF 推理运行时使用（如 LLMUnity / llama.cpp 的 Unity 绑定），本目录只存放权重文件。

## 提示

q2_k 是该仓库体积最小的量化，0.5B 参数在 2-bit 下指令跟随能力下降明显；若显存/包体允许，`q4_k_m`(491 MB) 质量会好很多。
