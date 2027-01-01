# -*- coding: utf-8 -*-
"""Qwen2.5-0.5B-Instruct LoRA 微调（CPU / GPU 通用）。

用法:
  python train_lora.py --base <hf_base_dir> --out <output_dir> --epochs 2

数据格式: data/train.jsonl, data/val.jsonl（由 build_dataset.py 生成）
"""
import argparse
import json
import math
import os
import random
import time

import torch
from torch.utils.data import Dataset, DataLoader
from transformers import AutoModelForCausalLM, AutoTokenizer
from peft import LoraConfig, get_peft_model


def load_jsonl(path):
    with open(path, encoding="utf-8") as f:
        return [json.loads(l) for l in f if l.strip()]


class SFTDataset(Dataset):
    def __init__(self, rows, tokenizer, max_len):
        self.items = []
        skipped = 0
        for r in rows:
            messages = [
                {"role": "system", "content": r["system"]},
                {"role": "user", "content": r["user"]},
                {"role": "assistant", "content": r["assistant"]},
            ]
            full_text = tokenizer.apply_chat_template(messages, tokenize=False, add_generation_prompt=False)
            prompt_text = tokenizer.apply_chat_template(messages[:-1], tokenize=False, add_generation_prompt=True)
            full_ids = tokenizer.encode(full_text, add_special_tokens=False)
            prompt_ids = tokenizer.encode(prompt_text, add_special_tokens=False)
            if len(full_ids) > max_len:
                skipped += 1
                continue
            labels = [-100] * len(prompt_ids) + full_ids[len(prompt_ids):]
            if len(labels) != len(full_ids):
                labels = list(full_ids)
                for i in range(min(len(prompt_ids), len(labels))):
                    labels[i] = -100
            self.items.append({
                "input_ids": torch.tensor(full_ids, dtype=torch.long),
                "labels": torch.tensor(labels, dtype=torch.long),
                "task": r.get("task", ""),
            })
        print(f"dataset: kept {len(self.items)}, skipped {skipped} (max_len={max_len})", flush=True)

    def __len__(self):
        return len(self.items)

    def __getitem__(self, i):
        return self.items[i]


def collate(batch, pad_id):
    max_len = max(x["input_ids"].numel() for x in batch)
    input_ids, labels, attention = [], [], []
    for x in batch:
        n = x["input_ids"].numel()
        pad = max_len - n
        input_ids.append(torch.cat([x["input_ids"], torch.full((pad,), pad_id, dtype=torch.long)]))
        labels.append(torch.cat([x["labels"], torch.full((pad,), -100, dtype=torch.long)]))
        attention.append(torch.cat([torch.ones(n, dtype=torch.long), torch.zeros(pad, dtype=torch.long)]))
    return {
        "input_ids": torch.stack(input_ids),
        "labels": torch.stack(labels),
        "attention_mask": torch.stack(attention),
    }


@torch.no_grad()
def eval_loss(model, loader):
    model.eval()
    total, count = 0.0, 0
    for batch in loader:
        out = model(**batch)
        total += out.loss.item()
        count += 1
    model.train()
    return total / max(1, count)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--base", required=True)
    ap.add_argument("--data-dir", default=os.path.join(os.path.dirname(os.path.abspath(__file__)), "data"))
    ap.add_argument("--out", required=True)
    ap.add_argument("--epochs", type=float, default=2.0)
    ap.add_argument("--max-len", type=int, default=512)
    ap.add_argument("--batch-size", type=int, default=2)
    ap.add_argument("--grad-accum", type=int, default=4)
    ap.add_argument("--lr", type=float, default=2e-4)
    ap.add_argument("--lora-r", type=int, default=16)
    ap.add_argument("--lora-alpha", type=int, default=32)
    ap.add_argument("--lora-dropout", type=float, default=0.05)
    ap.add_argument("--max-samples", type=int, default=0)
    ap.add_argument("--train-file", default="train.jsonl")
    ap.add_argument("--val-file", default="val.jsonl")
    ap.add_argument("--max-val-samples", type=int, default=0)
    ap.add_argument("--log-every", type=int, default=1)
    ap.add_argument("--save-every", type=int, default=10)
    ap.add_argument("--threads", type=int, default=12)
    ap.add_argument("--seed", type=int, default=42)
    ap.add_argument("--resume-adapter", default="")
    ap.add_argument("--grad-checkpoint", action="store_true", help="梯度检查点，显著降低 CPU 激活内存（速度略慢）")
    args = ap.parse_args()

    random.seed(args.seed)
    torch.manual_seed(args.seed)
    if args.threads > 0:
        torch.set_num_threads(args.threads)

    os.makedirs(args.out, exist_ok=True)
    train_rows = load_jsonl(os.path.join(args.data_dir, args.train_file))
    val_rows = load_jsonl(os.path.join(args.data_dir, args.val_file))
    if args.max_samples > 0:
        random.shuffle(train_rows)
        train_rows = train_rows[: args.max_samples]
    if args.max_val_samples > 0:
        val_rows = val_rows[: args.max_val_samples]

    tokenizer = AutoTokenizer.from_pretrained(args.base, trust_remote_code=True)
    if tokenizer.pad_token_id is None:
        tokenizer.pad_token_id = tokenizer.eos_token_id

    train_set = SFTDataset(train_rows, tokenizer, args.max_len)
    val_set = SFTDataset(val_rows, tokenizer, args.max_len)
    if len(train_set) == 0:
        raise RuntimeError("没有可用训练样本，尝试增大 --max-len")

    lengths = [x["input_ids"].numel() for x in train_set.items]
    print("train seq tokens: min %d max %d avg %.1f" % (min(lengths), max(lengths), sum(lengths) / len(lengths)), flush=True)

    train_loader = DataLoader(train_set, batch_size=args.batch_size, shuffle=True,
                              collate_fn=lambda b: collate(b, tokenizer.pad_token_id))
    val_loader = DataLoader(val_set, batch_size=args.batch_size, shuffle=False,
                            collate_fn=lambda b: collate(b, tokenizer.pad_token_id))

    print("loading base model...", flush=True)
    torch_dtype = torch.float32  # CPU bf16 往往更慢，统一 fp32
    model = AutoModelForCausalLM.from_pretrained(args.base, dtype=torch_dtype, low_cpu_mem_usage=True)
    model.config.use_cache = False

    if args.resume_adapter:
        from peft import PeftModel
        print("resuming adapter from", args.resume_adapter, flush=True)
        model = PeftModel.from_pretrained(model, args.resume_adapter, is_trainable=True)
    else:
        lora_cfg = LoraConfig(
            r=args.lora_r,
            lora_alpha=args.lora_alpha,
            lora_dropout=args.lora_dropout,
            bias="none",
            task_type="CAUSAL_LM",
            target_modules=["q_proj", "k_proj", "v_proj", "o_proj", "gate_proj", "up_proj", "down_proj"],
        )
        model = get_peft_model(model, lora_cfg)
    if args.grad_checkpoint:
        model.gradient_checkpointing_enable(gradient_checkpointing_kwargs={"use_reentrant": False})
        if hasattr(model, "enable_input_require_grads"):
            model.enable_input_require_grads()
    model.train()
    trainable = sum(p.numel() for p in model.parameters() if p.requires_grad)
    total_params = sum(p.numel() for p in model.parameters())
    print(f"trainable params: {trainable:,} / {total_params:,} ({100*trainable/total_params:.2f}%)", flush=True)

    params = [p for p in model.parameters() if p.requires_grad]
    optimizer = torch.optim.AdamW(params, lr=args.lr, weight_decay=0.01)

    steps_per_epoch = math.ceil(len(train_loader) / args.grad_accum)
    total_steps = max(1, int(math.ceil(steps_per_epoch * args.epochs)))
    warmup_steps = max(1, int(total_steps * 0.06))

    def lr_lambda(step):
        if step < warmup_steps:
            return (step + 1) / warmup_steps
        progress = (step - warmup_steps) / max(1, total_steps - warmup_steps)
        return max(0.05, 0.5 * (1 + math.cos(math.pi * min(1.0, progress))))

    scheduler = torch.optim.lr_scheduler.LambdaLR(optimizer, lr_lambda)

    print(f"steps/epoch={steps_per_epoch} total_steps={total_steps} eff_batch={args.batch_size*args.grad_accum}", flush=True)
    step = 0
    micro = 0
    t0 = time.time()
    log_t0 = time.time()
    log_loss = 0.0
    log_count = 0
    tokens_seen = 0
    tokens_t0 = time.time()
    optimizer.zero_grad(set_to_none=True)
    stop = False

    for epoch in range(int(math.ceil(args.epochs))):
        if stop:
            break
        for batch in train_loader:
            micro += 1
            out = model(**batch)
            loss = out.loss
            (loss / args.grad_accum).backward()
            log_loss += loss.item()
            log_count += 1
            tokens_seen += int(batch["attention_mask"].sum().item())
            if micro % args.grad_accum == 0:
                torch.nn.utils.clip_grad_norm_(params, 1.0)
                optimizer.step()
                scheduler.step()
                optimizer.zero_grad(set_to_none=True)
                step += 1
                if step == 1 or step % args.log_every == 0:
                    dt = max(1e-6, time.time() - log_t0)
                    tok_s = tokens_seen / max(1e-6, time.time() - tokens_t0)
                    print(f"[step {step}/{total_steps}] loss={log_loss/max(1,log_count):.4f} "
                          f"lr={scheduler.get_last_lr()[0]:.2e} {dt/log_count:.2f}s/micro tok/s={tok_s:.0f} "
                          f"elapsed={(time.time()-t0)/60:.1f}min", flush=True)
                    log_t0 = time.time()
                    log_loss = 0.0
                    log_count = 0
                if args.save_every > 0 and step % args.save_every == 0:
                    ck = os.path.join(args.out, f"adapter_step{step}")
                    model.save_pretrained(ck)
                    print("saved", ck, flush=True)
                if step >= total_steps:
                    stop = True
                    break

        if not stop and (epoch + 1) % 1 == 0:
            val_loss = eval_loss(model, val_loader) if len(val_set) > 0 else float("nan")
            print(f"== epoch {epoch+1} done, val_loss={val_loss:.4f}, elapsed={(time.time()-t0)/60:.1f}min", flush=True)
            ckpt = os.path.join(args.out, f"adapter_epoch{epoch+1}")
            model.save_pretrained(ckpt)
            print("saved adapter to", ckpt, flush=True)

    # 处理最后一个未满梯度累积的 batch
    if not stop and micro % args.grad_accum != 0:
        torch.nn.utils.clip_grad_norm_(params, 1.0)
        optimizer.step()
        scheduler.step()
        optimizer.zero_grad(set_to_none=True)
        step += 1

    val_loss = eval_loss(model, val_loader) if len(val_set) > 0 else float("nan")
    print(f"final val_loss={val_loss:.4f}", flush=True)
    final_dir = os.path.join(args.out, "adapter_final")
    model.save_pretrained(final_dir)
    tokenizer.save_pretrained(final_dir)
    print("saved final adapter to", final_dir, "total min", round((time.time() - t0) / 60, 1), flush=True)


if __name__ == "__main__":
    main()
