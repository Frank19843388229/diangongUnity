# -*- coding: utf-8 -*-
"""生成针对性训练集：系统覆盖每条规则的所有表述 + 少量零命中/问答样本。

第一轮 tiny 数据只有 100 条判分样本，模型在判分任务上欠拟合（几乎只输出 0）。
此脚本输出 data/train_focus.jsonl，用于从已有 adapter 继续训练：
  - 每条规则、每个表述单独成题（单命中，标签确定）
  - 高压 30 + 低压 30 条多命中混搭
  - 高压 10 + 低压 10 条零命中/干扰句
  - 48 条短问答（防止遗忘问答能力）
"""
import json
import os
import random
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import build_dataset as bd

OUT = os.path.join(HERE, "data", "train_focus.jsonl")


def build_labeled(candidate, answers, rules, line_bank):
    # 证据必须是考生答案原文的连续子串；judge_text 会按标点/换行切段，这里按原始行匹配证据
    raw_lines = [ln.strip() for ln in candidate.splitlines() if ln.strip()]
    seg_to_line = {}
    for ln in raw_lines:
        for seg in bd.split_segments(ln):
            seg_to_line.setdefault(seg, ln)
    hits = bd.judge_text(candidate, rules)
    out = []
    for i in hits:
        ridx = i + 1
        ev = None
        for ln in raw_lines:
            if any(rules[i].is_hit(seg) for seg in bd.split_segments(ln)):
                ev = ln
                break
        if ev is not None:
            out.append((ridx, ev))
    out.sort(key=lambda x: x[0])
    return "\n".join("%d|%s" % (i, ev) for i, ev in out) if out else "0"


def add_hazard(samples, candidate, answers, rules, line_bank):
    target = build_labeled(candidate, answers, rules, line_bank)
    samples.append({
        "task": "hazard",
        "system": bd.GRADER_SYSTEM,
        "user": bd.build_prompt(candidate, answers),
        "assistant": target,
    })


def main():
    rng = random.Random(20261231)
    samples = []

    for answers, rules, bank in ((bd.HIGH_ANSWERS, bd.HIGH_RULES, bd.HIGH_LINES),
                                 (bd.LOW_ANSWERS, bd.LOW_RULES, bd.LOW_LINES)):
        # 1) 每个规则、每个表述单独成题
        for idx, lines in enumerate(bank):
            for line in lines:
                if bd.judge_text(line, rules) == [idx]:
                    candidate = line
                    # 一半概率补一个不触发命中的干扰句
                    if rng.random() < 0.5:
                        distractor = rng.choice(bd.DISTRACTORS)
                        cand2 = line + "\n" + distractor
                        if bd.judge_text(cand2, rules) == [idx]:
                            candidate = cand2
                    add_hazard(samples, candidate, answers, rules, bank)
        # 2) 多命中混搭
        n_multi = 30
        for _ in range(n_multi):
            k = rng.randint(2, min(4 if len(answers) == 6 else 5, len(answers)))
            idxs = sorted(rng.sample(range(len(answers)), k))
            lines = [rng.choice(bank[i]) for i in idxs]
            for _ in range(rng.randint(0, 2)):
                lines.append(rng.choice(bd.DISTRACTORS))
            rng.shuffle(lines)
            candidate = "\n".join(lines)
            if bd.judge_text(candidate, rules) == []:
                candidate = "\n".join(rng.choice(bank[i]) for i in idxs)
            add_hazard(samples, candidate, answers, rules, bank)
        # 3) 零命中/干扰句
        for _ in range(10):
            if rng.random() < 0.15:
                candidate = ""
            else:
                lines = []
                while True:
                    lines = [rng.choice(bd.DISTRACTORS) for _ in range(rng.randint(1, 2))]
                    if bd.judge_text("\n".join(lines), rules) == []:
                        break
                candidate = "\n".join(lines)
            add_hazard(samples, candidate, answers, rules, bank)

    # 4) 短问答：每个知识库都覆盖一点，优先短答案
    all_rows = [json.loads(l) for l in open(os.path.join(HERE, "data", "all.jsonl"), encoding="utf-8") if l.strip()]
    qa_rows = [r for r in all_rows if r["task"] == "qa"]
    qa_rows.sort(key=lambda r: (len(r["assistant"]), r["assistant"]))
    short_qa = [r for r in qa_rows if len(r["assistant"]) <= 110]
    if len(short_qa) < 48:
        short_qa = qa_rows[:80]
    # 去重（同一答案内容只留一条），再均匀抽样
    uniq, seen = [], set()
    for r in short_qa:
        key = r["assistant"]
        if key not in seen:
            seen.add(key)
            uniq.append(r)
    picked = uniq if len(uniq) <= 48 else rng.sample(uniq, 48)
    samples.extend(picked)

    rng.shuffle(samples)
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    with open(OUT, "w", encoding="utf-8") as f:
        for s in samples:
            f.write(json.dumps(s, ensure_ascii=False) + "\n")

    from collections import Counter
    print("focus train", len(samples), Counter(s["task"] for s in samples))
    h = [s for s in samples if s["task"] == "hazard"]
    print("  hazard zero", sum(1 for s in h if s["assistant"] == "0"),
          "positive", sum(1 for s in h if s["assistant"] != "0"))
    # 覆盖统计
    high_line = sum(1 for s in h if s["assistant"] == "0" or "标准隐患共6条" in s["user"])
    print("  high total", sum(1 for s in h if "标准隐患共6条" in s["user"]),
          "low total", sum(1 for s in h if "标准隐患共11条" in s["user"]))
    print("saved", OUT)


if __name__ == "__main__":
    main()
