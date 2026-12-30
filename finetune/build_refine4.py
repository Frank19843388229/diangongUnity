# -*- coding: utf-8 -*-
"""第 6 轮聚焦数据：K31-02 知识库问答 + 少量隐患排查保留样本。

在 build_dataset.py 之后运行：
  python build_refine4.py
输出：
  data/train_refine4.jsonl  （K3102 QA + 保留的 hazard 样本）
  data/val_k3102.jsonl      （K3102 QA 评测子集，前 8 条）
"""
import json
import os

ROOT = os.path.dirname(os.path.abspath(__file__))
DATA = os.path.join(ROOT, "data")
KB = os.path.join(os.path.dirname(ROOT), "Assets", "Resources", "AI", "k3102_knowledge.json")


def load_jsonl(path):
    with open(path, encoding="utf-8") as f:
        return [json.loads(l) for l in f if l.strip()]


def main():
    entries = json.load(open(KB, encoding="utf-8"))["entries"]
    contents = set(e["content"].strip() for e in entries if e.get("content"))
    rows = load_jsonl(os.path.join(DATA, "all.jsonl"))
    qa = []
    seen = set()
    for r in rows:
        if r["task"] != "qa":
            continue
        if r["assistant"].strip() not in contents:
            continue
        key = (r["user"], r["assistant"])
        if key in seen:
            continue
        seen.add(key)
        qa.append(r)

    # 保留少量上一轮聚焦的隐患排查样本，避免续训遗忘判分能力
    prev = load_jsonl(os.path.join(DATA, "train_refine3_small.jsonl"))
    hazard = [r for r in prev if r["task"] == "hazard"][:10]

    train = qa + hazard
    with open(os.path.join(DATA, "train_refine4.jsonl"), "w", encoding="utf-8") as f:
        for r in train:
            f.write(json.dumps(r, ensure_ascii=False) + "\n")
    with open(os.path.join(DATA, "val_k3102.jsonl"), "w", encoding="utf-8") as f:
        for r in qa[:8]:
            f.write(json.dumps(r, ensure_ascii=False) + "\n")
    print("k3102 qa", len(qa), "hazard kept", len(hazard), "total", len(train))


if __name__ == "__main__":
    main()
