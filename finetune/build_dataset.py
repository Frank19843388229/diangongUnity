# -*- coding: utf-8 -*-
"""构造 Qwen2.5-0.5B 混合微调数据集（隐患排查判分 + 安全问答助手）。

与项目当前推理提示词保持一致：
- HazardGraderRig.BuildPrompt / GraderSystemPrompt / 规则（LowRules, HighRules）
- SafetyQARig 的知识库检索提示词 + LocalChat.systemPrompt

输出: data/train.jsonl, data/val.jsonl, data/all.jsonl
每行: {"task": "...", "system": "...", "user": "...", "assistant": "..."}
"""
import json
import random
import glob
import os
import re

ROOT = os.path.dirname(os.path.abspath(__file__))
KB_DIR = os.path.join(os.path.dirname(ROOT), "Assets", "Resources", "AI")
OUT_DIR = os.path.join(ROOT, "data")

# ---------------------------------------------------------------- 与 C# 对应的规则
class HazardRule:
    def __init__(self, groups, must_match=None, exclude=None):
        self.groups = groups
        self.must_match = must_match or []
        self.exclude = exclude or []

    def is_hit(self, segment):
        if not segment:
            return False
        for ex in self.exclude:
            if contains_any(segment, ex):
                return False
        matched = 0
        for g in self.groups:
            if contains_any(segment, g):
                matched += 1
        if not self.must_match:
            coverage = matched / max(1, len(self.groups))
            return matched >= 2 and coverage >= 0.6
        for idx in self.must_match:
            if idx < 0 or idx >= len(self.groups) or not contains_any(segment, self.groups[idx]):
                return False
        if is_uncertain(segment):
            return False
        return matched >= min(2, len(self.groups))


def contains_any(normalized, group):
    return any(v and v in normalized for v in group.split("|"))


def is_uncertain(segment):
    return any(p in segment for p in ("不知道", "不确定", "不清楚", "有没有", "是否", "不明", "不明确"))


def normalize(s):
    out = []
    for c in s:
        if c.isspace():
            continue
        import unicodedata
        cat = unicodedata.category(c)
        if cat.startswith("P") or cat.startswith("S"):
            continue
        if "\uff10" <= c <= "\uff19":
            c = chr(ord(c) - ord("\uff10") + ord("0"))
        out.append(c.lower())
    return "".join(out)


def split_segments(text):
    segs = []
    buf = []
    cuts = set("\n\r。；;，,！!？?")
    for ch in text:
        if ch in cuts:
            if buf:
                n = normalize("".join(buf))
                if n:
                    segs.append(n)
                buf = []
        else:
            buf.append(ch)
    if buf:
        n = normalize("".join(buf))
        if n:
            segs.append(n)
    return segs


LOW_ANSWERS = [
    "在金属平台上使用二类电动工具",
    "未配备漏电保护器",
    "移动电动工具导线绝缘破损",
    "插板电源线未使用橡皮护套软电缆",
    "作业人员未佩戴安全帽",
    "登杆作业人员未按规范携带器材",
    "灯杆作业区域未设置封闭护栏",
    "箱体或箱门接地松脱",
    "电缆未从箱体底部出线孔出线",
    "严禁使用同一开关直接控制两台及以上用电设备",
    "箱体内有杂物",
]

LOW_RULES = [
    HazardRule(["金属平台", "二类|Ⅱ类|ii类|2类", "电动工具"], [1]),
    HazardRule(["漏电保护器|漏保|漏电开关|漏电断路器|漏电保护",
                "未配备|没配备|没有配备|未装|没装|未安装|没有安装|未设|没有|没|未|无|缺|失效|失灵|损坏|不动作|拒动"], [1]),
    HazardRule(["电动工具|电钻|角磨机|手电钻|切割机|打磨机",
                "导线|电线|电源线|电缆|线缆|外皮|铜线|线芯|绝缘层|护套线",
                "破损|破皮|破裂|磨破|磨烂|磨坏|破口|裂口|开裂|露出铜线|铜线露出|铜线露|露铜|露线|裸露|绝缘损坏|绝缘破损|绝缘失效|绝缘坏|老化|破了"], [2]),
    HazardRule(["插板|插座|插线板|接线板|排插", "电源线|电线|电缆|线缆|导线", "橡皮|橡胶|橡套",
                "护套|软电缆|软线", "未使用|未用|没用|没有使用|没有用|未采用|没采用|不是|非|未穿|没穿|无"], [4]),
    HazardRule(["安全帽|安全头盔", "未佩戴|未戴|没戴|没有戴|不戴|脱|摘|没|未|不"], [1]),
    HazardRule(["登杆|登高|上杆|爬杆", "器材|工具|材料|绳索|安全带|脚扣",
                "未按规范|未按|未携带|未带|没带|不带|缺少|未配|没配|没有|未|没|违规|不规范|不全|不齐"], [2]),
    HazardRule(["灯杆|灯柱|电杆", "护栏|围栏|围挡|封闭|隔离|警戒",
                "未设置|未设|没有设置|没设|未围|没围|未|没|没有|缺"], [2]),
    HazardRule(["箱体|箱门|配电箱|箱壳|电箱|柜体", "接地", "松脱|松动|松|脱落|断开|断裂|脱|断|未接地|没接地|未接|没接|不牢|不牢靠|不良|失效|缺失"], [1, 2]),
    HazardRule(["电缆|导线|电线|线缆", "出线孔|穿线孔|出线口|出线", "底部|箱底|下方",
                "未从|没从|没有从|不从|未由|没有由|未经过|不经过|没经过|未走|没走|未穿|没穿|未出|没出|侧面|侧壁|顶部|箱顶"], [3]),
    HazardRule(["同一开关|一个开关|同一断路器|同一回路", "两台|两个|多台|多个", "用电设备|设备|负载|电器"]),
    HazardRule(["箱体|箱内|配电箱内|柜内", "杂物|工具|垃圾|材料|东西",
                "有杂物|杂物多|杂乱|堆放|堆积|存放|放着|丢弃|散落|乱|很多|过多|存在|遗留"], [2],
               ["没有杂物", "无杂物", "没有垃圾", "无垃圾", "整洁", "干净", "无任何杂物"]),
]

HIGH_ANSWERS = [
    "接地刀闸处于合闸状态下操作手车",
    "作业人员未正确穿工作服、戴安全帽",
    "操作无监护人员",
    "停（送）电顺序错误",
    "作业人员未正确穿绝缘手套、绝缘靴、护目镜",
    "未正确设置围栏",
]

HIGH_RULES = [
    HazardRule(["接地刀闸|接地开关|接地闸刀|接地闸|接地刀|地刀", "合闸|闭合|合上|处于合|在合|未分|没分|未拉开|未断|没断|带接地",
                "操作手车|手车操作|摇手车|摇进|摇出|推拉手车|移动手车|移开手车|手车|断路器手车"], [0, 1, 2]),
    HazardRule(["工作服|劳保服|工装|工作衣|作业服|安全帽|安全头盔",
                "未|没|不|缺|不正确|不规范|未正确|未穿戴|未佩戴|未戴|未穿|不戴|不穿|脱"], [1]),
    HazardRule(["监护|监护人|监护人员|看护|监视|单人操作|单人作业|一人操作|独自操作|无人监护|无监护",
                "无|没有|未设|未安排|未派|缺|缺少|无人|不在|未|单人|一人|独自"], [1]),
    HazardRule(["停电|送电|停送电|停（送）电|停(送)电|停送",
                "错误|错|反了|颠倒|不对|有误|不当|违规|不正确|不符合|混乱|搞反|弄反|未按|没有按|不按|顺序错|顺序不对|步骤错"], [1]),
    HazardRule(["绝缘手套|绝缘靴|绝缘鞋|绝缘胶靴|绝缘胶鞋|护目镜|防护眼镜|防护面罩|绝缘防护用品",
                "未|没|不|缺|不正确|不规范|未正确|未穿戴|未佩戴|未戴|未穿|不戴|不穿"], [1]),
    HazardRule(["围栏|护栏|围挡|隔离栏|隔离围栏|遮栏|遮拦|警戒带|警戒线|封闭围栏|安全围栏",
                "未|没|不|缺|不正确|不规范|未正确|不到位|不全|不完整|未设|没有|缺少"], [1]),
]

GRADER_SYSTEM = "你是电工安全考核阅卷员。每条输出一行：序号|考生原文中的证据片段。没有命中就只输出0。不解释，不重复。"
QA_SYSTEM = "你是一名电工安全培训助手。回答简短、口语化，每次不超过三句话，不要使用列表或 Markdown，不要道歉，也不要重复句子。"


def build_prompt(answer, answers):
    lines = ["标准隐患共%d条：" % len(answers)]
    for i, a in enumerate(answers):
        lines.append("%d.%s" % (i + 1, a))
    lines.append("")
    lines.append("考生答案：")
    lines.append(answer)
    lines.append("请判断考生答案明确命中了哪几条标准隐患，每条输出一行，格式：序号|考生原文中的证据片段。")
    lines.append("例如：3|电钻外皮磨破，铜线露出来。")
    lines.append("证据必须照抄考生答案里的原话，不能编造；没有原文证据的不要输出。")
    lines.append("只判断考生明确写出的内容，不要推测。没有命中就只输出：0。不要输出其他文字。")
    return "\n".join(lines) + "\n命中与证据："


# ---------------------------------------------------------------- 隐患判分样本
HIGH_LINES = [
    ["接地刀闸处于合闸状态下操作手车", "接地开关合闸时操作手车", "带接地刀闸合闸操作手车",
     "接地刀闸没拉开就去摇手车", "接地刀闸未分闸，操作断路器手车", "地刀合着就摇进手车",
     "接地刀闸在合闸位置，作业人员操作手车", "未拉开接地开关就推拉手车", "接地闸刀处于闭合状态操作手车"],
    ["作业人员未正确穿工作服、戴安全帽", "作业人员没穿工作服", "未戴安全帽",
     "作业人员未正确穿工作服", "工人没戴安全帽", "作业人员不戴安全帽，也没穿工作服",
     "操作人员未穿工作服、未戴安全帽", "现场人员安全帽没戴好", "作业人员没穿劳保服、没戴安全帽"],
    ["操作无监护人员", "单人操作，无监护人", "没有监护人员在现场操作", "未安排监护人进行倒闸操作",
     "现场无人监护", "独自操作，缺少监护", "倒闸操作没有监护人", "一人操作，无监护人员"],
    ["停（送）电顺序错误", "停电顺序错误", "送电顺序颠倒", "停送电次序搞反了", "送电步骤不对",
     "停电、送电顺序混乱", "倒闸步骤有误", "停送电先后顺序反了", "操作顺序不正确"],
    ["作业人员未正确穿绝缘手套、绝缘靴、护目镜", "作业人员未穿绝缘手套、绝缘靴、护目镜",
     "没戴绝缘手套", "未戴护目镜", "作业人员未穿绝缘靴", "没穿绝缘手套、绝缘鞋",
     "作业人员未正确穿戴绝缘防护用品", "操作时未戴绝缘手套和护目镜", "作业人员未穿绝缘胶靴，也没戴防护眼镜"],
    ["未正确设置围栏", "没有设置安全围栏", "现场未设遮栏", "围栏摆放不规范", "未正确搭设围栏",
     "没有围栏", "未设置封闭围栏", "围栏设置不到位", "作业区域缺少安全围栏", "未摆放警戒带"],
]

LOW_LINES = [
    ["在金属平台上使用二类电动工具", "金属平台上使用Ⅱ类电动工具", "使用二类电动工具站在金属平台上作业",
     "工人在金属平台上用电钻", "在金属平台上使用2类电动工具"],
    ["未配备漏电保护器", "没有安装漏电保护器", "配电箱未装漏电保护器", "缺少漏电保护器",
     "漏电开关失效", "漏电保护器未配备", "现场漏保损坏", "没装漏保"],
    ["移动电动工具导线绝缘破损", "电钻电源线外皮磨破", "角磨机电缆绝缘破损，铜线露出来",
     "手电钻电源线破皮", "电动工具导线老化露铜", "切割机电缆绝缘层开裂", "电线外皮破了露出铜线"],
    ["插板电源线未使用橡皮护套软电缆", "插板电源线没有用橡胶护套软电缆", "插线板电源线不是橡套软电缆",
     "接线板用普通电线，未使用橡皮护套线", "排插电源线未采用橡皮护套线"],
    ["作业人员未佩戴安全帽", "作业人员未戴安全帽", "工人没戴安全帽", "现场人员不戴安全帽", "安全帽没戴"],
    ["登杆作业人员未按规范携带器材", "登杆人员未携带安全带", "登杆作业没带脚扣",
     "登高作业人员缺少工具", "登杆作业人员携带器材不规范", "上杆人员未按规范带材料"],
    ["灯杆作业区域未设置封闭护栏", "灯杆作业区域没有封闭围栏", "电杆作业区未设护栏",
     "灯柱周围未设围挡", "灯杆作业区域未设置警戒", "电杆周围没有隔离护栏"],
    ["箱体或箱门接地松脱", "配电箱箱门接地脱落", "箱体接地松动", "电箱接地断开",
     "配电箱接地不牢靠", "柜体接地未接", "箱壳接地松脱"],
    ["电缆未从箱体底部出线孔出线", "电缆没有从箱体底部出线孔出线", "导线从箱体侧面穿入",
     "电缆从箱体顶部出线", "电线未从配电箱底部出线口出线", "电缆未从箱底出线孔走线"],
    ["使用同一开关直接控制两台及以上用电设备", "同一个开关直接控制两台用电设备",
     "一个断路器控制多台设备", "同一回路带多个负载", "同一开关直接控制多台电器"],
    ["箱体内有杂物", "配电箱内有杂物", "箱内堆放工具和垃圾", "配电箱内放着材料",
     "箱体内遗留杂物", "柜内有杂物", "配电箱内东西杂乱"],
]

DISTRACTORS = [
    "现场未发现明显隐患。", "设备接地牢固，箱内整洁无杂物。", "安全帽佩戴正确。",
    "作业人员按规定穿戴了绝缘手套和绝缘靴。", "围栏设置规范。", "漏电保护器已配备且动作正常。",
    "电缆从箱体底部出线孔出线。", "工作服穿戴整齐，安全帽已戴好。", "现场有专人监护。",
    "接地刀闸已拉开，手车可以操作。", "停电送电顺序正确。", "电缆绝缘完好，没有破损。",
    "开关柜外表干净。", "作业人员正在记录数据。", "设备运行声音正常。",
    "今天天气晴。", "不知道有没有装漏电保护器。", "安全帽好像没戴？不确定。",
    "箱内很干净，没有杂物。", "插板电源线是橡皮护套软电缆。", "不知道接地刀闸是否合上。",
    "一切正常。", "没有发现问题。", "现场照明充足。",
]


def judge_text(text, rules):
    segs = split_segments(text)
    hits = []
    for i, rule in enumerate(rules):
        for seg in segs:
            if rule.is_hit(seg):
                hits.append(i)
                break
    return hits


def make_hazard_sample(answers, rules, line_bank, rng, force_zero=False):
    # 每行一条陈述，选中 0..N 条作为隐患，其余可穿插干扰句
    chosen = [] if force_zero else rng.sample(range(len(answers)), rng.randint(0, len(answers)))
    lines = []
    for idx in chosen:
        lines.append((idx, rng.choice(line_bank[idx])))
    # 穿插干扰句
    for _ in range(rng.randint(0, 2)):
        lines.append((None, rng.choice(DISTRACTORS)))
    rng.shuffle(lines)
    # 避免同一标准答案多行重复，同 idx 只保留一行
    seen = set()
    final_lines = []
    for idx, text in lines:
        if idx is not None:
            if idx in seen:
                continue
            seen.add(idx)
        final_lines.append((idx, text))
    candidate = "\n".join(t for _, t in final_lines)
    # 以项目规则实际判定结果作为标签，保证与线上规则一致；
    # 证据直接照抄对应行原文（模型学习按行引用证据）。
    hits = judge_text(candidate, rules)
    hit_set = set(hits)
    out_lines = []
    for idx, text in final_lines:
        if idx is not None and idx in hit_set:
            out_lines.append("%d|%s" % (idx + 1, text))
    # 规则可能因为干扰句误命中（理论极少），按真实命中补齐
    for idx in sorted(hit_set):
        if not any(l.startswith("%d|" % (idx + 1)) for l in out_lines):
            for lidx, text in final_lines:
                if lidx == idx:
                    out_lines.append("%d|%s" % (idx + 1, text))
                    break
    out_lines.sort(key=lambda x: int(x.split("|", 1)[0]))
    if not out_lines:
        target = "0"
    else:
        target = "\n".join(out_lines)
    user = build_prompt(candidate, answers)
    return {"task": "hazard", "system": GRADER_SYSTEM, "user": user, "assistant": target}


# ---------------------------------------------------------------- 安全问答样本
def build_qa_samples(rng):
    samples = []
    files = sorted(glob.glob(os.path.join(KB_DIR, "*_knowledge.json")))
    for path in files:
        data = json.load(open(path, encoding="utf-8"))
        entries = data.get("entries", [])
        if not entries:
            continue
        for entry in entries:
            title = entry.get("title", "").strip()
            content = entry.get("content", "").strip()
            keywords = [k for k in entry.get("keywords", []) if k]
            if not title or not content:
                continue
            qs = []
            # 用标题造问句
            if title.endswith(("？", "?")):
                qs.append(title)
            elif any(w in title for w in ("怎么", "如何", "为什么", "什么", "哪些", "多少", "几", "能不能", "可以", "步骤", "流程", "玩法")):
                qs.append(title + "？")
            else:
                qs.append(title + "是什么要求？")
                qs.append(title + "怎么处理？")
            # 用关键词里的疑问式短语造问句
            for kw in keywords:
                if any(w in kw for w in ("怎么", "如何", "为什么", "什么", "哪些", "多少", "几", "能不能", "可以", "吗")):
                    q = kw if kw.endswith(("？", "?")) else kw + "？"
                    if q not in qs:
                        qs.append(q)
                if len(qs) >= 3:
                    break
            for q in qs[:3]:
                # 复刻 SafetyQARig 的检索：同知识库内按关键词命中长度 + 标题命中打分取前 2，
                # 第二条得分不到第一条一半时丢弃
                scored = []
                for e in entries:
                    score = 0
                    for kw in e.get("keywords", []):
                        if kw and kw in q:
                            score += len(kw)
                    t = e.get("title", "")
                    if t and t in q:
                        score += len(t)
                    if score > 0:
                        scored.append((score, e))
                scored.sort(key=lambda x: -x[0])
                top = scored[:2]
                if len(top) >= 2 and top[1][0] * 2 < top[0][0]:
                    top = top[:1]
                if not top:
                    continue
                reference = "\n".join("【%s】%s" % (e.get("title", ""), e.get("content", "")) for _, e in top)
                if content not in reference:
                    # 问句未命中目标条目时手动把目标条目放第一位，保证参考资料可用
                    reference = "【%s】%s" % (title, content)
                user = "参考资料：\n%s\n\n问题：%s\n请只根据参考资料回答，口语化，两三句话以内。" % (reference, q)
                samples.append({"task": "qa", "system": QA_SYSTEM, "user": user, "assistant": content})
    return samples


def main():
    rng = random.Random(20261229)
    samples = []
    # 高压 6 条：约 350 条
    for i in range(350):
        force_zero = (i % 10 == 0)
        samples.append(make_hazard_sample(HIGH_ANSWERS, HIGH_RULES, HIGH_LINES, rng, force_zero))
    # 低压 11 条：约 500 条
    for i in range(500):
        force_zero = (i % 10 == 0)
        samples.append(make_hazard_sample(LOW_ANSWERS, LOW_RULES, LOW_LINES, rng, force_zero))
    # 标准答案原文各来一条（高/低）
    for answers, rules in ((HIGH_ANSWERS, HIGH_RULES), (LOW_ANSWERS, LOW_RULES)):
        for i, a in enumerate(answers):
            lines = [answers[j] for j in range(len(answers))]
            candidate = "\n".join(lines)
            hits = judge_text(candidate, rules)
            target = "\n".join("%d|%s" % (j + 1, lines[j]) for j in hits if j == i)
            if target:
                samples.append({"task": "hazard", "system": GRADER_SYSTEM,
                                "user": build_prompt(candidate, answers), "assistant": target})
    samples.extend(build_qa_samples(rng))
    rng.shuffle(samples)

    os.makedirs(OUT_DIR, exist_ok=True)
    with open(os.path.join(OUT_DIR, "all.jsonl"), "w", encoding="utf-8") as f:
        for s in samples:
            f.write(json.dumps(s, ensure_ascii=False) + "\n")

    # 固定验证集：按任务抽样，不参与训练，用来观察效果
    val_hazard = []
    val_qa = []
    train = []
    for idx, s in enumerate(samples):
        if s["task"] == "hazard" and len(val_hazard) < 40 and idx % 7 == 0:
            val_hazard.append(s)
        elif s["task"] == "qa" and len(val_qa) < 40 and idx % 7 == 0:
            val_qa.append(s)
        else:
            train.append(s)
    with open(os.path.join(OUT_DIR, "train.jsonl"), "w", encoding="utf-8") as f:
        for s in train:
            f.write(json.dumps(s, ensure_ascii=False) + "\n")
    with open(os.path.join(OUT_DIR, "val.jsonl"), "w", encoding="utf-8") as f:
        for s in val_hazard + val_qa:
            f.write(json.dumps(s, ensure_ascii=False) + "\n")

    # CPU 训练用小而均衡的子集：300 条判分 + 250 条问答（约 35% 训练量，先跑 1 轮观察效果）
    small_rng = random.Random(20261230)
    train_h = [s for s in train if s["task"] == "hazard"]
    train_q = [s for s in train if s["task"] == "qa"]
    small = small_rng.sample(train_h, min(300, len(train_h))) + small_rng.sample(train_q, min(250, len(train_q)))
    small_rng.shuffle(small)
    with open(os.path.join(OUT_DIR, "train_small.jsonl"), "w", encoding="utf-8") as f:
        for s in small:
            f.write(json.dumps(s, ensure_ascii=False) + "\n")
    with open(os.path.join(OUT_DIR, "val_small.jsonl"), "w", encoding="utf-8") as f:
        for s in val_hazard[:12] + val_qa[:12]:
            f.write(json.dumps(s, ensure_ascii=False) + "\n")

    # CPU 实测约 25 tok/s，再做一个 180 条的 tiny 子集（1 轮约半小时）：
    # 高压判分 50 + 低压判分 50 + 短内容问答 80
    h_rows = [s for s in train_h if "标准隐患共6条" in s["user"]]
    l_rows = [s for s in train_h if "标准隐患共6条" not in s["user"]]
    q_short = [s for s in train_q if len(s["assistant"]) <= 120]
    tiny = (small_rng.sample(h_rows, min(50, len(h_rows)))
            + small_rng.sample(l_rows, min(50, len(l_rows)))
            + small_rng.sample(q_short, min(80, len(q_short))))
    tiny_rng = random.Random(20261231)
    tiny_rng.shuffle(tiny)
    with open(os.path.join(OUT_DIR, "train_tiny.jsonl"), "w", encoding="utf-8") as f:
        for s in tiny:
            f.write(json.dumps(s, ensure_ascii=False) + "\n")
    from collections import Counter
    print("tiny train", len(tiny), Counter(s["task"] for s in tiny))
    print("total", len(samples), Counter(s["task"] for s in samples))
    print("small train", len(small), Counter(s["task"] for s in small))
    print("train", len(train), "val", len(val_hazard) + len(val_qa),
          "(hazard %d, qa %d)" % (len(val_hazard), len(val_qa)))
    # 抽查几条
    for s in samples[:3]:
        print("---", s["task"], "assistant:", s["assistant"].replace("\n", " / ")[:120])


if __name__ == "__main__":
    main()
