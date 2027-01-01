# -*- coding: utf-8 -*-
"""第 10 轮（refine8）聚焦数据：AI 助手自称 Frank + K31-06 问答 + refine6 隐患判分保留。

在 build_dataset.py 之后运行：
  python build_refine8.py
输出：
  data/train_refine8.jsonl
  data/val_intro.jsonl
"""
import json
import os
import random
import build_dataset as bd

ROOT = os.path.dirname(os.path.abspath(__file__))
DATA = os.path.join(ROOT, "data")
KB = os.path.join(os.path.dirname(ROOT), "Assets", "Resources", "AI", "k3106_knowledge.json")
INTRO_TITLE = "Frank 自我介绍"
INTRO_CONTENT = "我是 Frank，电工实操仿真实训系统的本地安全培训老师。我可以讲解各实训关卡的操作流程、安全要点和隐患排查规则，也可以在关卡里回答怎么玩、用什么工器具和为什么这样操作。"
INTRO_QUESTIONS = [
    "你是谁？", "介绍一下你自己。", "你叫什么名字？", "自我介绍。", "你是哪位？",
    "你的名字是什么？", "请介绍一下你自己，你是做什么的？", "你是谁呀？",
    "说说你是谁。", "你的身份是什么？", "你叫啥？", "Frank是谁？",
]


def load_jsonl(path):
    with open(path, encoding="utf-8") as f:
        return [json.loads(l) for l in f if l.strip()]


def qa_row(q, content):
    user = "参考资料：\n【%s】%s\n\n问题：%s\n请只根据参考资料回答，口语化，两三句话以内。" % (INTRO_TITLE, content, q)
    return {"task": "qa", "system": bd.QA_SYSTEM, "user": user, "assistant": content}


def main():
    entries = json.load(open(KB, encoding="utf-8"))["entries"]
    contents = set(e["content"].strip() for e in entries if e.get("content"))
    train = load_jsonl(os.path.join(DATA, "train.jsonl"))
    qa = [r for r in train if r["task"] == "qa"]
    rng = random.Random(20270102)

    # 上一轮 refine7 的隐患判分保留样本（判分 prompt/rules 未变）
    keep = [r for r in load_jsonl(os.path.join(DATA, "train_refine7.jsonl")) if r["task"] == "hazard"]

    # K31-06 知识问答
    k_qa = []
    seen = set()
    for r in qa:
        if r["assistant"].strip() in contents:
            k = (r["user"], r["assistant"])
            if k not in seen:
                seen.add(k)
                k_qa.append(r)
    print("%-10s %d 条" % ("k3106_qa", len(k_qa)))

    # 自称 Frank 的自我介绍问答（多种问法）
    intro = [qa_row(q, INTRO_CONTENT) for q in INTRO_QUESTIONS]
    print("%-10s %d 条" % ("intro_qa", len(intro)))

    # 其他知识库短问答回放
    replay_pool = [r for r in qa if r["assistant"].strip() not in contents
                   and "我是 Frank" not in r["assistant"] and len(r["assistant"]) <= 120]
    rng.shuffle(replay_pool)
    replay = replay_pool[:5]
    print("%-10s %d 条" % ("replay_qa", len(replay)))

    rows = keep + k_qa + intro + replay
    rng.shuffle(rows)
    out_path = os.path.join(DATA, "train_refine8.jsonl")
    with open(out_path, "w", encoding="utf-8") as f:
        for r in rows:
            f.write(json.dumps(r, ensure_ascii=False) + "\n")
    from collections import Counter
    print("total", len(rows), Counter(r["task"] for r in rows), "->", out_path)

    val_rows = [qa_row(q, INTRO_CONTENT) for q in INTRO_QUESTIONS]
    val_path = os.path.join(DATA, "val_intro.jsonl")
    with open(val_path, "w", encoding="utf-8") as f:
        for r in val_rows:
            f.write(json.dumps(r, ensure_ascii=False) + "\n")
    print("val_intro", len(val_rows), "->", val_path)


if __name__ == "__main__":
    main()
