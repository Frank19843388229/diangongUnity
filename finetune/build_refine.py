# -*- coding: utf-8 -*-
"""再生成一批多命中组合 + 单命中锚点 + 短问答，用于第 4 轮精修。

multi 训练后验证集判分从 3/12 提升到 7/12，剩余错误主要是 11 条规则上下文里
个别“表述→规则序号”的错位和漏行，再补一轮多样化组合巩固。
"""
import json
import os
import random
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import build_dataset as bd

OUT = os.path.join(HERE, "data", "train_refine.jsonl")


def main():
    rng = random.Random(20270106)
    samples = []
    for i in range(100):
        samples.append(bd.make_hazard_sample(bd.HIGH_ANSWERS, bd.HIGH_RULES, bd.HIGH_LINES, rng, force_zero=(i % 10 == 0)))
    for i in range(180):
        samples.append(bd.make_hazard_sample(bd.LOW_ANSWERS, bd.LOW_RULES, bd.LOW_LINES, rng, force_zero=(i % 10 == 0)))

    # 单命中锚点（从 focus 里抽 40 条单行答案）
    focus = [json.loads(l) for l in open(os.path.join(HERE, "data", "train_focus.jsonl"), encoding="utf-8") if l.strip()]
    singles = [r for r in focus if r["task"] == "hazard" and r["assistant"] != "0" and len(r["assistant"].splitlines()) == 1]
    samples.extend(rng.sample(singles, min(40, len(singles))))

    # 短问答 30 条
    all_rows = [json.loads(l) for l in open(os.path.join(HERE, "data", "all.jsonl"), encoding="utf-8") if l.strip()]
    qa_rows = [r for r in all_rows if r["task"] == "qa" and len(r["assistant"]) <= 110]
    uniq, seen = [], set()
    for r in qa_rows:
        if r["assistant"] not in seen:
            seen.add(r["assistant"])
            uniq.append(r)
    samples.extend(rng.sample(uniq, min(30, len(uniq))))

    rng.shuffle(samples)
    with open(OUT, "w", encoding="utf-8") as f:
        for s in samples:
            f.write(json.dumps(s, ensure_ascii=False) + "\n")
    from collections import Counter
    h = [s for s in samples if s["task"] == "hazard"]
    print("refine train", len(samples), Counter(s["task"] for s in samples))
    print("zero", sum(1 for s in h if s["assistant"] == "0"))
    print("saved", OUT)


if __name__ == "__main__":
    main()
