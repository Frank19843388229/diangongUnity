# -*- coding: utf-8 -*-
"""第 12 轮（refine10）聚焦数据：K32-02 跌落式熔断器故障处理 + K32-03 柱上变压器倒闸 知识问答。

在 build_dataset.py 之后运行：
  python build_refine10.py
输出：
  data/train_refine10.jsonl
  data/val_k3202.jsonl
  data/val_k3203.jsonl
"""
import json
import os
import random
import build_dataset as bd

ROOT = os.path.dirname(os.path.abspath(__file__))
DATA = os.path.join(ROOT, "data")
KB_DIR = os.path.join(os.path.dirname(ROOT), "Assets", "Resources", "AI")
KBS = ["k3202_knowledge.json", "k3203_knowledge.json"]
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


def kb_contents(fn, skip_intro=True):
    entries = json.load(open(os.path.join(KB_DIR, fn), encoding="utf-8"))["entries"]
    out = []
    for e in entries:
        if skip_intro and e.get("title", "").strip() == INTRO_TITLE:
            continue
        if e.get("content"):
            out.append(e["content"].strip())
    return out


def main():
    rng = random.Random(20270104)
    train = load_jsonl(os.path.join(DATA, "train.jsonl"))
    all_rows = load_jsonl(os.path.join(DATA, "all.jsonl"))
    qa = [r for r in train if r["task"] == "qa"]

    # 上一轮 refine8 的隐患判分保留样本（判分 prompt/rules 未变）
    keep = [r for r in load_jsonl(os.path.join(DATA, "train_refine8.jsonl")) if r["task"] == "hazard"]

    # K32-02 + K32-03 知识问答（去重，排除「Frank 自我介绍」条目——由下面的 intro 统一覆盖）
    contents = set()
    for fn in KBS:
        contents.update(kb_contents(fn))
    k_qa = []
    seen = set()
    for r in qa:
        if r["assistant"].strip() in contents:
            k = (r["user"], r["assistant"])
            if k not in seen:
                seen.add(k)
                k_qa.append(r)
    print("%-10s %d 条" % ("k3202_03_qa", len(k_qa)))

    # 自称 Frank 的自我介绍问答（与 refine8 同 12 问）
    intro = [qa_row(q, INTRO_CONTENT) for q in INTRO_QUESTIONS]
    print("%-10s %d 条" % ("intro_qa", len(intro)))

    # 其他知识库短问答回放（防止遗忘）
    replay_pool = [r for r in qa if r["assistant"].strip() not in contents
                   and "我是 Frank" not in r["assistant"] and len(r["assistant"]) <= 120]
    rng.shuffle(replay_pool)
    replay = replay_pool[:5]
    print("%-10s %d 条" % ("replay_qa", len(replay)))

    rows = keep + k_qa + intro + replay
    rng.shuffle(rows)
    out_path = os.path.join(DATA, "train_refine10.jsonl")
    with open(out_path, "w", encoding="utf-8") as f:
        for r in rows:
            f.write(json.dumps(r, ensure_ascii=False) + "\n")
    from collections import Counter
    print("total", len(rows), Counter(r["task"] for r in rows), "->", out_path)

    # 两关全量问答验证集
    for fn, val_name in zip(KBS, ["val_k3202.jsonl", "val_k3203.jsonl"]):
        cs = set(kb_contents(fn))
        val_rows = []
        seen2 = set()
        for r in all_rows:
            if r["task"] != "qa" or r["assistant"].strip() not in cs:
                continue
            k = (r["user"], r["assistant"])
            if k in seen2:
                continue
            seen2.add(k)
            val_rows.append(r)
        val_path = os.path.join(DATA, val_name)
        with open(val_path, "w", encoding="utf-8") as f:
            for r in val_rows:
                f.write(json.dumps(r, ensure_ascii=False) + "\n")
        print("val %-16s %d -> %s" % (val_name, len(val_rows), val_path))


if __name__ == "__main__":
    main()
