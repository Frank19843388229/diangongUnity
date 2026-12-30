# -*- coding: utf-8 -*-
"""第 7 轮聚焦数据：针对验证集失败模式的隐患排查样本 + K31-02 知识问答 + 少量问答回放。

在 build_dataset.py 之后运行：
  python build_refine5.py
输出：
  data/train_refine5.jsonl

选取思路（全部取自 train.jsonl，不碰 val.jsonl）：
- 高压「单人操作/一人操作/无监护」被误判成 5 号：选含该说法、标签为 3 号的样本；
- 低压「安全帽没戴」漏判：选含 5|安全帽没戴 的多命中样本；
- 低压「角磨机电缆绝缘破损」漏判：选含 3|角磨机电缆绝缘破损 的样本；
- 短答案（1~2 条命中）多报：选短标签样本；
- 零命中：选非空考生答案、标签为 0 的样本；
- K31-02 知识问答（同 refine4 的 19 条）保持上一轮知识；
- 其他知识库短问答 5 条回放，避免问答能力遗忘。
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
    rng = random.Random(20261230)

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
        for r in out:
            print("    ", r["assistant"].replace("\n", " / ")[:90])
        return out

    def is_hv(r):
        return "标准隐患共6条" in r["user"]

    # 1. 高压「无监护」类说法 → 3 号（验证集 1 号样本把 3 号说成 5 号）
    hv_guard = [r for r in hz if is_hv(r) and "3|" in r["assistant"]
                and ("单人操作，无监护人" in candidate_of(r) or "一人操作，无监护人员" in candidate_of(r))]
    must = [r for r in hv_guard if set(target_indices(r)) == {2, 3, 4, 6} and "单人操作，无监护人" in candidate_of(r)][:1]
    add("hv_guard", hv_guard, 3, must)

    # 2. 低压「安全帽没戴」漏判 → 5 号
    lv_hat = [r for r in hz if not is_hv(r) and "5|安全帽没戴" in r["assistant"] and len(target_indices(r)) >= 7]
    must = [r for r in lv_hat if "手电钻电源线破皮" in candidate_of(r)][:1]
    add("lv_hat", lv_hat, 4, must)

    # 3. 低压「角磨机电缆绝缘破损」漏判 → 3 号
    lv_angle = [r for r in hz if not is_hv(r) and "3|角磨机电缆绝缘破损，铜线露出来" in r["assistant"]]
    must = [r for r in lv_angle if len(target_indices(r)) == 1][:1]
    add("lv_angle", lv_angle, 2, must)

    # 4. 短答案（1~2 条命中）防多报
    lv_short = [r for r in hz if not is_hv(r) and 1 <= len(target_indices(r)) <= 2]
    must = [r for r in lv_short if r["assistant"].strip() == "5|安全帽没戴"][:1]
    must += [r for r in lv_short if len(target_indices(r)) == 2
             and ("今天天气" in candidate_of(r) or "设备运行声音正常" in candidate_of(r))][:1]
    add("lv_short", lv_short, 4, must[:2])

    # 5. 零命中
    zeros = [r for r in hz if r["assistant"].strip() == "0" and candidate_of(r).strip()]
    add("zero", zeros, 3)

    # 6. K31-02 知识问答（与 refine4 相同的去重逻辑）
    k_qa = []
    seen = set()
    for r in qa:
        if r["assistant"].strip() in contents:
            k = key(r)
            if k not in seen:
                seen.add(k)
                k_qa.append(r)
    print("%-10s %d 条" % ("k3102_qa", len(k_qa)))

    # 7. 其他知识库短问答回放
    replay_pool = [r for r in qa if r["assistant"].strip() not in contents and len(r["assistant"]) <= 120]
    replay = []
    rest = [r for r in replay_pool]
    rng.shuffle(rest)
    for r in rest[:5]:
        replay.append(r)
    print("%-10s %d 条" % ("replay_qa", len(replay)))

    rows = picked + k_qa + replay
    rng.shuffle(rows)
    out_path = os.path.join(DATA, "train_refine5.jsonl")
    with open(out_path, "w", encoding="utf-8") as f:
        for r in rows:
            f.write(json.dumps(r, ensure_ascii=False) + "\n")
    from collections import Counter
    print("total", len(rows), Counter(r["task"] for r in rows), "->", out_path)


if __name__ == "__main__":
    main()
