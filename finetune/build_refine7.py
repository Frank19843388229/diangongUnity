# -*- coding: utf-8 -*-
"""第 9 轮（refine7）聚焦数据：K31-06 送电倒闸知识问答 + refine6 隐患判分与问答回放。

在 build_dataset.py 之后运行：
  python build_refine7.py
输出：
  data/train_refine7.jsonl
  data/val_k3106.jsonl
"""
import json
import os
import random

ROOT = os.path.dirname(os.path.abspath(__file__))
DATA = os.path.join(ROOT, "data")
KB = os.path.join(os.path.dirname(ROOT), "Assets", "Resources", "AI", "k3106_knowledge.json")


def load_jsonl(path):
    with open(path, encoding="utf-8") as f:
        return [json.loads(l) for l in f if l.strip()]


def main():
    entries = json.load(open(KB, encoding="utf-8"))["entries"]
    contents = set(e["content"].strip() for e in entries if e.get("content"))
    train = load_jsonl(os.path.join(DATA, "train.jsonl"))
    all_rows = load_jsonl(os.path.join(DATA, "all.jsonl"))
    qa = [r for r in train if r["task"] == "qa"]
    rng = random.Random(20270101)

    # 上一轮 refine6 的隐患判分保留样本（判分 prompt/rules 未变，直接复用）
    keep = [r for r in load_jsonl(os.path.join(DATA, "train_refine6.jsonl")) if r["task"] == "hazard"]

    # K31-06 知识问答（同 refine4/refine6 去重逻辑）
    k_qa = []
    seen = set()
    for r in qa:
        if r["assistant"].strip() in contents:
            k = (r["user"], r["assistant"])
            if k not in seen:
                seen.add(k)
                k_qa.append(r)
    print("%-10s %d 条" % ("k3106_qa", len(k_qa)))

    # 其他知识库短问答回放
    replay_pool = [r for r in qa if r["assistant"].strip() not in contents and len(r["assistant"]) <= 120]
    rng.shuffle(replay_pool)
    replay = replay_pool[:5]
    print("%-10s %d 条" % ("replay_qa", len(replay)))

    rows = keep + k_qa + replay
    rng.shuffle(rows)
    out_path = os.path.join(DATA, "train_refine7.jsonl")
    with open(out_path, "w", encoding="utf-8") as f:
        for r in rows:
            f.write(json.dumps(r, ensure_ascii=False) + "\n")
    from collections import Counter
    print("total", len(rows), Counter(r["task"] for r in rows), "->", out_path)

    # K31-06 全量问答验证集
    val_rows = []
    seen2 = set()
    for r in all_rows:
        if r["task"] != "qa" or r["assistant"].strip() not in contents:
            continue
        k = (r["user"], r["assistant"])
        if k in seen2:
            continue
        seen2.add(k)
        val_rows.append(r)
    val_path = os.path.join(DATA, "val_k3106.jsonl")
    with open(val_path, "w", encoding="utf-8") as f:
        for r in val_rows:
            f.write(json.dumps(r, ensure_ascii=False) + "\n")
    print("val_k3106", len(val_rows), "->", val_path)


if __name__ == "__main__":
    main()
