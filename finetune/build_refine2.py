# -*- coding: utf-8 -*-
"""第 5 轮精修数据：针对 refine1 残余错误（高压漏第 3 条无监护；低压长组合里
第 11 条箱内杂物被错编号/漏掉）做对抗式补强。"""
import json
import os
import random
import sys
from collections import Counter

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import build_dataset as bd

OUT = os.path.join(HERE, "data", "train_refine2.jsonl")


def build_sample(answers, rules, line_bank, rng, subset, override=None, distractors=None):
    lines = []
    for idx in subset:
        text = override[idx] if override and idx in override else rng.choice(line_bank[idx])
        lines.append((idx, text))
    if distractors is None:
        distractors = rng.randint(0, 2)
    for _ in range(distractors):
        lines.append((None, rng.choice(bd.DISTRACTORS)))
    rng.shuffle(lines)
    candidate = "\n".join(t for _, t in lines)
    hits = bd.judge_text(candidate, rules)
    hit_set = set(hits)
    out_lines = []
    for idx, text in lines:
        if idx is not None and idx in hit_set:
            out_lines.append("%d|%s" % (idx + 1, text))
    for idx in sorted(hit_set):
        if not any(l.startswith("%d|" % (idx + 1)) for l in out_lines):
            for lidx, text in lines:
                if lidx == idx:
                    out_lines.append("%d|%s" % (idx + 1, text))
                    break
    out_lines.sort(key=lambda x: int(x.split("|", 1)[0]))
    target = "\n".join(out_lines) if out_lines else "0"
    user = bd.build_prompt(candidate, answers)
    return {"task": "hazard", "system": bd.GRADER_SYSTEM, "user": user, "assistant": target}


def main():
    rng = random.Random(20270107)
    samples = []

    # ---------- 高压 6 条：所有非空子集 + 重点组合多变体
    for mask in range(1, 64):
        subset = [i for i in range(6) if mask & (1 << i)]
        samples.append(build_sample(bd.HIGH_ANSWERS, bd.HIGH_RULES, bd.HIGH_LINES, rng, subset))
    # 完整 6 条多轮
    for _ in range(8):
        samples.append(build_sample(bd.HIGH_ANSWERS, bd.HIGH_RULES, bd.HIGH_LINES, rng, list(range(6))))
    # 第 3 条单条锚点（所有变体）
    for line in bd.HIGH_LINES[2]:
        samples.append(build_sample(bd.HIGH_ANSWERS, bd.HIGH_RULES, bd.HIGH_LINES, rng, [2], override={2: line}))
    # 重点双条/多条：无监护 + 绝缘防护
    for _ in range(6):
        samples.append(build_sample(bd.HIGH_ANSWERS, bd.HIGH_RULES, bd.HIGH_LINES, rng, [2, 4], override={2: "独自操作，缺少监护", 4: "作业人员未正确穿绝缘手套、绝缘靴、护目镜"}))
    for _ in range(6):
        samples.append(build_sample(bd.HIGH_ANSWERS, bd.HIGH_RULES, bd.HIGH_LINES, rng, [1, 2, 4, 5],
                                    override={1: "未戴安全帽", 2: "单人操作，无监护人", 4: "作业人员未穿绝缘靴", 5: "未设置封闭围栏"}))
    for _ in range(6):
        samples.append(build_sample(bd.HIGH_ANSWERS, bd.HIGH_RULES, bd.HIGH_LINES, rng, [0, 1, 2, 3, 4, 5],
                                    override={0: "接地开关合闸时操作手车", 1: "作业人员没穿工作服", 2: "单人操作，无监护人",
                                              3: "停电顺序错误", 4: "作业人员未穿绝缘手套、绝缘靴、护目镜", 5: "未正确设置围栏"}))
    # 零命中/干扰
    for _ in range(12):
        samples.append(build_sample(bd.HIGH_ANSWERS, bd.HIGH_RULES, bd.HIGH_LINES, rng, [], distractors=rng.randint(1, 3)))

    low_hard = {
        0: ["使用二类电动工具站在金属平台上作业", "工人在金属平台上用电钻"],
        1: ["缺少漏电保护器", "没有安装漏电保护器", "漏电保护器未配备"],
        2: ["电线外皮破了露出铜线", "手电钻电源线破皮", "移动电动工具导线绝缘破损"],
        3: ["接线板用普通电线，未使用橡皮护套线", "插板电源线未使用橡皮护套软电缆", "排插电源线未采用橡皮护套线"],
        4: ["现场人员不戴安全帽", "工人没戴安全帽", "作业人员未戴安全帽"],
        5: ["登杆作业人员携带器材不规范", "上杆人员未按规范带材料", "登杆作业没带脚扣"],
        6: ["灯杆作业区域未设置警戒", "电杆周围没有隔离护栏", "灯杆作业区域未设置封闭护栏"],
        7: ["配电箱箱门接地脱落", "配电箱接地不牢靠", "柜体接地未接", "箱体或箱门接地松脱"],
        8: ["电缆未从箱底出线孔走线", "导线从箱体侧面穿入", "电缆没有从箱体底部出线孔出线"],
        9: ["使用同一开关直接控制两台及以上用电设备", "同一开关直接控制多台电器", "同一回路带多个负载"],
        10: ["配电箱内放着材料", "箱体内有杂物", "柜内有杂物", "配电箱内有杂物"],
    }

    # ---------- 低压 11 条：单条锚点（每条 3 个变体）
    for idx in range(11):
        variants = low_hard[idx][:3]
        for v in variants:
            samples.append(build_sample(bd.LOW_ANSWERS, bd.LOW_RULES, bd.LOW_LINES, rng, [idx], override={idx: v}, distractors=0))

    # 第 11 条与每条规则成对（专治 11 被错编号/漏掉）
    for other in range(11):
        samples.append(build_sample(bd.LOW_ANSWERS, bd.LOW_RULES, bd.LOW_LINES, rng, [other, 10],
                                    override={10: "配电箱内放着材料"}, distractors=0))
        samples.append(build_sample(bd.LOW_ANSWERS, bd.LOW_RULES, bd.LOW_LINES, rng, [other, 10],
                                    override={10: rng.choice(low_hard[10])}, distractors=0))

    # 长组合（7~10 条），半数强制含第 11 条，并用 hard 变体
    for i in range(150):
        size = rng.randint(7, 10)
        subset = rng.sample(range(11), size)
        if i % 2 == 0 and 10 not in subset:
            subset[rng.randrange(size)] = 10
        override = {idx: rng.choice(low_hard[idx]) for idx in subset}
        d = rng.randint(0, 2) if i % 5 else 1
        samples.append(build_sample(bd.LOW_ANSWERS, bd.LOW_RULES, bd.LOW_LINES, rng, subset, override=override, distractors=d))

    # 全 11 条 + 硬变体（多轮、不同顺序）
    for _ in range(24):
        override = {idx: rng.choice(low_hard[idx]) for idx in range(11)}
        samples.append(build_sample(bd.LOW_ANSWERS, bd.LOW_RULES, bd.LOW_LINES, rng, list(range(11)), override=override, distractors=rng.randint(0, 2)))

    # 零命中/干扰
    for _ in range(12):
        samples.append(build_sample(bd.LOW_ANSWERS, bd.LOW_RULES, bd.LOW_LINES, rng, [], distractors=rng.randint(1, 3)))

    # ---------- 短问答 30 条（保持问答能力）
    all_rows = [json.loads(l) for l in open(os.path.join(HERE, "data", "all.jsonl"), encoding="utf-8") if l.strip()]
    qa_rows = [r for r in all_rows if r["task"] == "qa" and len(r["assistant"]) <= 110]
    uniq, seen = [], set()
    for r in qa_rows:
        if r["assistant"] not in seen:
            seen.add(r["assistant"])
            uniq.append(r)
    samples.extend(rng.sample(uniq, min(40, len(uniq))))

    rng.shuffle(samples)
    with open(OUT, "w", encoding="utf-8") as f:
        for s in samples:
            f.write(json.dumps(s, ensure_ascii=False) + "\n")
    print("refine2 train", len(samples), Counter(s["task"] for s in samples))
    hz = [s for s in samples if s["task"] == "hazard"]
    print("zero", sum(1 for s in hz if s["assistant"] == "0"))
    print("saved", OUT)


if __name__ == "__main__":
    main()
