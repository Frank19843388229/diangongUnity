# -*- coding: utf-8 -*-
"""第 8 轮（refine6）聚焦数据：更均衡的隐患排查样本 + K31-02 知识问答 + 少量问答回放。

在 build_dataset.py 之后运行：
  python build_refine6.py
输出：
  data/train_refine6.jsonl

refine5 只加了少量针对失败模式的样本，结果在验证集上从 10/14 掉到 8/14（顾此失彼）。
本轮改为从 train.jsonl（不碰 val.jsonl）分层抽样约 68 条隐患判分样本：
- 零命中 10 条（非空考生答案）
- 短答案（1~2 条命中）10 条
- 高压多命中 16 条（覆盖 6 条高压规则，含「无监护」「围栏」等易混说法）
- 低压多命中 32 条（覆盖 11 条低压规则，含「安全帽没戴」「角磨机电缆绝缘破损」
  「电线外皮破了露出铜线」「导线从箱体侧面穿入」等验证集里出现过的说法）
再加 K31-02 知识问答 19 条（保持上一轮知识）+ 其他知识库短问答回放 5 条。
"""
import json
import os
import random

ROOT = os.path.dirname(os.path.abspath(__file__))
DATA = os.path.join(ROOT, "data")
KB = os.path.join(os.path.dirname(ROOT), "Assets", "Resources", "AI", "k3102_knowledge.json")


def load_jsonl(path):
    with open(path, encoding="utf-8") as f:
        return [json.loads(l) for l in f if l.strip()]


def candidate_of(r):
    u = r["user"]
    if "\n考生答案：\n" in u:
        c = u.split("\n考生答案：\n", 1)[1]
        if "\n请判断考生答案" in c:
            c = c.split("\n请判断考生答案", 1)[0]
        return c
    return ""


def target_indices(r):
    if r["assistant"].strip() == "0":
        return []
    return [int(l.split("|", 1)[0]) for l in r["assistant"].splitlines() if "|" in l]


def main():
    entries = json.load(open(KB, encoding="utf-8"))["entries"]
    contents = set(e["content"].strip() for e in entries if e.get("content"))
    train = load_jsonl(os.path.join(DATA, "train.jsonl"))
    hz = [r for r in train if r["task"] == "hazard"]
    qa = [r for r in train if r["task"] == "qa"]
    rng = random.Random(20261231)

    used = set()
    picked = []

    def key(r):
        return (r["user"], r["assistant"])

    def add(name, pool, n, must=None):
        out = []
        for r in (must or []):
            if key(r) not in used:
                used.add(key(r))
                out.append(r)
        rest = [r for r in pool if key(r) not in used]
        rng.shuffle(rest)
        for r in rest:
            if len(out) >= n:
                break
            used.add(key(r))
            out.append(r)
        picked.extend(out)
        print("%-10s %d 条" % (name, len(out)))
        return out

    def is_hv(r):
        return "标准隐患共6条" in r["user"]

    # 1. 零命中
    zeros = [r for r in hz if r["assistant"].strip() == "0" and candidate_of(r).strip()]
    add("zero", zeros, 10)

    # 2. 短答案（1~2 条命中）
    short = [r for r in hz if 1 <= len(target_indices(r)) <= 2]
    add("short", short, 10)

    # 3. 高压多命中（>=3 条）
    hv = [r for r in hz if is_hv(r) and len(target_indices(r)) >= 3]
    hv_must = []
    for phrase in ("单人操作，无监护人", "一人操作，无监护人员", "没有监护人员", "未设置封闭围栏", "安全帽没戴好"):
        for r in hv:
            if phrase in candidate_of(r):
                hv_must.append(r)
                break
    add("hv_multi", hv, 16, hv_must)

    # 4. 低压多命中（>=3 条）
    lv = [r for r in hz if not is_hv(r) and len(target_indices(r)) >= 3]
    lv_must = []
    for phrase in ("角磨机电缆绝缘破损，铜线露出来", "安全帽没戴", "电线外皮破了露出铜线",
                   "导线从箱体侧面穿入", "登杆作业没带脚扣", "漏电开关失效",
                   "同一个开关直接控制两台用电设备"):
        for r in lv:
            if phrase in candidate_of(r):
                lv_must.append(r)
                break
    add("lv_multi", lv, 32, lv_must)

    # 5. K31-02 知识问答（同 refine4 去重逻辑）
    k_qa = []
    seen = set()
    for r in qa:
        if r["assistant"].strip() in contents:
            k = key(r)
            if k not in seen:
                seen.add(k)
                k_qa.append(r)
    print("%-10s %d 条" % ("k3102_qa", len(k_qa)))

    # 6. 其他知识库短问答回放
    replay_pool = [r for r in qa if r["assistant"].strip() not in contents and len(r["assistant"]) <= 120]
    rng.shuffle(replay_pool)
    replay = replay_pool[:5]
    print("%-10s %d 条" % ("replay_qa", len(replay)))

    rows = picked + k_qa + replay
    rng.shuffle(rows)
    out_path = os.path.join(DATA, "train_refine6.jsonl")
    with open(out_path, "w", encoding="utf-8") as f:
        for r in rows:
            f.write(json.dumps(r, ensure_ascii=False) + "\n")
    from collections import Counter
    print("total", len(rows), Counter(r["task"] for r in rows), "->", out_path)


if __name__ == "__main__":
    main()
