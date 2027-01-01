# -*- coding: utf-8 -*-
"""第 11 轮（refine9）聚焦数据：让模型在无参考资料时也自称 Frank。

refine8 的自我介绍样本带「参考资料」，模型只在复述参考资料；本轮加入不带参考资料的
直问答自我介绍样本，并混少量 refine8 的判分 / K31-06 问答回放防止遗忘。

在 build_refine8.py 之后运行：
  python build_refine9.py
输出：
  data/train_refine9.jsonl
  data/val_direct_intro.jsonl
"""
import json
import os
import random
import build_dataset as bd

ROOT = os.path.dirname(os.path.abspath(__file__))
DATA = os.path.join(ROOT, "data")
INTRO_CONTENT = "我是 Frank，电工实操仿真实训系统的本地安全培训老师。我可以讲解各实训关卡的操作流程、安全要点和隐患排查规则，也可以在关卡里回答怎么玩、用什么工器具和为什么这样操作。"
INTRO_QUESTIONS = [
    "你是谁？", "介绍一下你自己。", "你叫什么名字？", "自我介绍。", "你是哪位？",
    "你的名字是什么？", "请介绍一下你自己，你是做什么的？", "你是谁呀？",
    "说说你是谁。", "你的身份是什么？", "你叫啥？", "你是谁开发的？",
]


def load_jsonl(path):
    with open(path, encoding="utf-8") as f:
        return [json.loads(l) for l in f if l.strip()]


def direct_row(q):
    return {"task": "qa", "system": bd.QA_SYSTEM, "user": q, "assistant": INTRO_CONTENT}


def main():
    rng = random.Random(20270103)
    prev = load_jsonl(os.path.join(DATA, "train_refine8.jsonl"))
    intro = [direct_row(q) for q in INTRO_QUESTIONS]

    hazard = [r for r in prev if r["task"] == "hazard"]
    qa = [r for r in prev if r["task"] == "qa" and "参考资料" in r["user"]]
    rng.shuffle(hazard)
    rng.shuffle(qa)
    keep = hazard[:8] + qa[:12]

    rows = intro + keep
    rng.shuffle(rows)
    out_path = os.path.join(DATA, "train_refine9.jsonl")
    with open(out_path, "w", encoding="utf-8") as f:
        for r in rows:
            f.write(json.dumps(r, ensure_ascii=False) + "\n")
    from collections import Counter
    print("total", len(rows), Counter(r["task"] for r in rows), "->", out_path)

    val_rows = [direct_row(q) for q in INTRO_QUESTIONS]
    val_path = os.path.join(DATA, "val_direct_intro.jsonl")
    with open(val_path, "w", encoding="utf-8") as f:
        for r in val_rows:
            f.write(json.dumps(r, ensure_ascii=False) + "\n")
    print("val_direct_intro", len(val_rows), "->", val_path)


if __name__ == "__main__":
    main()
