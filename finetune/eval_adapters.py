# -*- coding: utf-8 -*-
"""快速评估若干 LoRA adapter checkpoint（HF fp32 / 贪心），用于挑选导出哪个 checkpoint。"""
import argparse
import json
import os
import re
import sys
import torch
from transformers import AutoModelForCausalLM, AutoTokenizer
from peft import PeftModel

ROOT = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, ROOT)
import build_dataset as bd


def parse_hazard(reply, n):
    hits, saw_zero = set(), False
    for raw in reply.splitlines():
        line = raw.strip()
        m = re.match(r"^\s*(\d+)\s*[|｜:：]\s*(.+)$", line)
        if m:
            v = int(m.group(1))
            if 1 <= v <= n:
                hits.add(v)
            elif v == 0:
                saw_zero = True
            continue
        if re.match(r"^\s*0\s*$", line):
            saw_zero = True
    if hits:
        return hits, True
    return set(), saw_zero


def expected_idx(target):
    if target.strip() == "0":
        return set()
    out = set()
    for raw in target.splitlines():
        m = re.match(r"^(\d+)\|", raw.strip())
        if m:
            out.add(int(m.group(1)))
    return out


def char_recall(gen, content):
    s = set(c for c in gen if "\u4e00" <= c <= "\u9fff" or c.isalnum())
    c = set(ch for ch in content if "\u4e00" <= ch <= "\u9fff" or ch.isalnum())
    if not c:
        return 1.0
    return len(s & c) / len(c)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--base", default=r"E:\qwen_ft_work\models\Qwen2.5-0.5B-Instruct")
    ap.add_argument("--adapters", nargs="+", required=True)
    ap.add_argument("--val", default=os.path.join(ROOT, "data", "val_small.jsonl"))
    ap.add_argument("--limit", type=int, default=12)
    ap.add_argument("--threads", type=int, default=12)
    args = ap.parse_args()

    torch.set_num_threads(args.threads)
    tok = AutoTokenizer.from_pretrained(args.base)
    rows = [json.loads(l) for l in open(args.val, encoding="utf-8") if l.strip()]
    hazards = [r for r in rows if r["task"] == "hazard"][: args.limit]
    qas = [r for r in rows if r["task"] == "qa"][: args.limit]

    def run_model(adapter):
        model = AutoModelForCausalLM.from_pretrained(args.base, dtype=torch.float32)
        model = PeftModel.from_pretrained(model, adapter).eval()

        def gen(r, max_new):
            prompt = tok.apply_chat_template(
                [{"role": "system", "content": r["system"]}, {"role": "user", "content": r["user"]}],
                tokenize=False, add_generation_prompt=True)
            ids = tok(prompt, return_tensors="pt")
            with torch.no_grad():
                out = model.generate(**ids, max_new_tokens=max_new, do_sample=False)
            return tok.decode(out[0][ids["input_ids"].shape[1]:], skip_special_tokens=True).strip()

        exact = parsed_n = 0
        fails = []
        for i, r in enumerate(hazards):
            n = 6 if "隐患共6条" in r["user"] else 11
            reply = gen(r, 192)
            got, parsed = parse_hazard(reply, n)
            exp = expected_idx(r["assistant"])
            ok = parsed and got == exp
            exact += 1 if ok else 0
            parsed_n += 1 if parsed else 0
            if not ok:
                fails.append((i, sorted(exp), sorted(got), reply.replace("\n", " / ")[:80]))
        recall = 0.0
        for r in qas:
            recall += char_recall(gen(r, 128), r["assistant"])
        avg = recall / max(1, len(qas))
        del model
        return exact, parsed_n, avg, fails

    for adapter in args.adapters:
        exact, parsed_n, avg, fails = run_model(adapter)
        print(f"=== {os.path.basename(adapter)}: hazard exact {exact}/{len(hazards)} parsed {parsed_n}/{len(hazards)} qa_recall {avg:.3f}", flush=True)
        for f in fails[:6]:
            print("   fail", f, flush=True)


if __name__ == "__main__":
    main()
