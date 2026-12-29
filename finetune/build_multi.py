# -*- coding: utf-8 -*-
"""补充多命中组合样本（与验证集/真实判分分布一致：随机命中 2~11 条 + 干扰句）。

focus 数据里多命中样本最多 5 条，验证集却大量出现 6~11 条命中，模型输出高命中题时
序号/条数都会错。这里用 build_dataset.make_hazard_sample 的完整分布再采样一批，
并混入 40 条短问答防遗忘。
"""
import json
import os
import random
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import build_dataset as bd

OUT = os.path.join(HERE, "data", "train_multi.jsonl")


def main():
    rng = random.Random(20270105)
    samples = []
    # 高压 6 条：140 条
    for i in range(140):
        samples.append(bd.make_hazard_sample(bd.HIGH_ANSWERS, bd.HIGH_RULES, bd.HIGH_LINES, rng, force_zero=(i % 8 == 0)))
    # 低压 11 条：180 条
    for i in range(180):
        samples.append(bd.make_hazard_sample(bd.LOW_ANSWERS, bd.LOW_RULES, bd.LOW_LINES, rng, force_zero=(i % 9 == 0)))

    # 40 条短问答
    all_rows = [json.loads(l) for l in open(os.path.join(HERE, "data", "all.jsonl"), encoding="utf-8") if l.strip()]
    qa_rows = [r for r in all_rows if r["task"] == "qa" and len(r["assistant"]) <= 110]
    uniq, seen = [], set()
    for r in qa_rows:
        if r["assistant"] not in seen:
            seen.add(r["assistant"])
            uniq.append(r)
    samples.extend(rng.sample(uniq, min(40, len(uniq))))

    rng.shuffle(samples)
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    with open(OUT, "w", encoding="utf-8") as f:
        for s in samples:
            f.write(json.dumps(s, ensure_ascii=False) + "\n")

    from collections import Counter
    h = [s for s in samples if s["task"] == "hazard"]
    no_hits = Counter()
    for s in h:
        cnt = 0 if s["assistant"] == "0" else len(s["assistant"].splitlines())
        no_hits[cnt] += 1
    print("multi train", len(samples), Counter(s["task"] for s in samples))
    print("hit-count distribution:", sorted(no_hits.items()))
    print("saved", OUT)


if __name__ == "__main__":
    main()
