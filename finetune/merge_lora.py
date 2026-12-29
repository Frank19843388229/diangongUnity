# -*- coding: utf-8 -*-
"""把训练好的 LoRA 适配器合并回 Qwen2.5-0.5B-Instruct 并保存为 HF 格式（fp16）。

用法:
  python merge_lora.py --base <hf_base_dir> --adapter <adapter_final> --out <merged_dir>
"""
import argparse
import torch
from transformers import AutoModelForCausalLM, AutoTokenizer
from peft import PeftModel


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--base", required=True)
    ap.add_argument("--adapter", required=True)
    ap.add_argument("--out", required=True)
    args = ap.parse_args()

    print("loading base...", flush=True)
    model = AutoModelForCausalLM.from_pretrained(args.base, torch_dtype=torch.float32, low_cpu_mem_usage=True)
    print("loading adapter...", flush=True)
    model = PeftModel.from_pretrained(model, args.adapter)
    print("merging...", flush=True)
    merged = model.merge_and_unload()
    merged = merged.to(torch.float16)
    merged.save_pretrained(args.out, safe_serialization=True)
    tokenizer = AutoTokenizer.from_pretrained(args.base, trust_remote_code=True)
    tokenizer.save_pretrained(args.out)
    print("saved merged model to", args.out, flush=True)


if __name__ == "__main__":
    main()
