# -*- coding: utf-8 -*-
"""用 llama.cpp 的 llama-cli 对比原模型 / 微调后模型的输出。

用法:
  python eval_models.py --models "base=E:\\...\\q2_k.gguf,ft=...\\ft-q4_k_m.gguf"
"""
import argparse
import json
import os
import re
import subprocess
import sys

ROOT = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, ROOT)
import build_dataset as bd

DEFAULT_CLI = r"E:\qwen_ft_work\llama_cpp\bin\llama-cli.exe"


def extract_candidate(user):
    if "\n考生答案：\n" in user:
        cand = user.split("\n考生答案：\n", 1)[1]
        if "\n请判断考生答案" in cand:
            cand = cand.split("\n请判断考生答案", 1)[0]
        return cand
    return ""


def parse_pairs(reply, n_answers):
    pairs = []  # (index, evidence)
    for raw in reply.splitlines():
        line = raw.strip()
        m = re.match(r"^\s*(\d+)\s*[|｜:：]\s*(.+)$", line)
        if not m:
            continue
        v = int(m.group(1))
        if 1 <= v <= n_answers:
            ev = m.group(2).strip().strip('"“”「」『』《》\'` ')
            if ev:
                pairs.append((v, ev))
    return pairs


def evidence_quality(pairs, candidate, rules):
    norm_cand = bd.normalize(candidate)
    lines = len(pairs)
    sub_ok = 0
    rule_ok = 0
    for v, ev in pairs:
        nev = bd.normalize(ev)
        if nev and nev in norm_cand:
            sub_ok += 1
            if 1 <= v <= len(rules) and rules[v - 1].is_hit(nev):
                rule_ok += 1
    if lines == 0:
        return 1.0, 1.0, 1.0
    return lines, sub_ok / lines, rule_ok / lines


def run_llama(cli, model, system, user, max_tokens, seed=42, qa=False):
    if qa:
        rep, rep_n, pres, freq = "1.05", "64", "0", "0"
    else:
        rep, rep_n, pres, freq = "1.15", "96", "0.35", "0.2"
    cmd = [
        cli, "-m", model,
        "-sys", system,
        "-p", user,
        "-n", str(max_tokens),
        "-st", "--no-display-prompt", "--simple-io",
        "--temp", "0.3", "--repeat-penalty", rep, "--repeat-last-n", rep_n,
        "--presence-penalty", pres, "--frequency-penalty", freq,
        "--seed", str(seed), "-c", "2048", "-t", "12", "-ngl", "0",
        "--reasoning", "off",
    ]
    env = dict(os.environ)
    env["LLAMA_LOG_COLORS"] = "off"
    env["LLAMA_ARG_LOG_COLORS"] = "off"
    try:
        p = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8", errors="replace",
                           timeout=180, env=env, cwd=os.path.dirname(cli))
    except subprocess.TimeoutExpired:
        return "", "timeout"
    out = p.stdout or ""
    # llama-cli 在 -st 对话模式下会把 banner 和 prompt 也打到 stdout（过长时 prompt 中间会被截断成 ... (truncated)）
    if "(truncated)" in out:
        out = out.split("(truncated)", 1)[1]
    else:
        for marker in ("命中与证据：", "两三句话以内。"):
            if marker in out:
                out = out.split(marker)[-1]
                break
        else:
            # 没找到提示词结尾标记时，至少去掉 > 开始的那段回显
            if "\n> " in out:
                out = out.split("\n> ", 1)[1]
    if "[ Prompt:" in out:
        out = out.split("[ Prompt:")[0]
    if "Exiting..." in out:
        out = out.split("Exiting...")[0]
    out = out.replace("<|im_end|>", "").replace("<|im_start|>", "").strip()
    # 去掉对话模式可能加的行首 "> "
    lines = []
    for line in out.splitlines():
        if line.strip():
            lines.append(line[2:] if line.startswith("> ") else line)
    out = "\n".join(lines).strip()
    return out, (p.stderr or "")[-500:] if p.returncode != 0 else ""


def parse_hazard(reply, n_answers):
    hits = set()
    saw_zero = False
    for raw in reply.splitlines():
        line = raw.strip()
        if not line:
            continue
        m = re.match(r"^\s*(\d+)\s*[|｜:：]\s*(.+)$", line)
        if m:
            v = int(m.group(1))
            if 1 <= v <= n_answers:
                hits.add(v)
            elif v == 0:
                saw_zero = True
            continue
        if re.match(r"^\s*0\s*$", line):
            saw_zero = True
    if not hits and saw_zero:
        return set(), True
    if hits:
        return hits, True
    return set(), False


def expected_hazard_indices(target, n_answers):
    if target.strip() == "0":
        return set()
    out = set()
    for raw in target.splitlines():
        line = raw.strip()
        m = re.match(r"^(\d+)\|", line)
        if m:
            out.add(int(m.group(1)))
    return out


def char_recall(gen, content):
    s = set(c for c in gen if "\u4e00" <= c <= "\u9fff" or c.isalnum())
    c = set(ch for ch in content if "\u4e00" <= ch <= "\u9fff" or ch.isalnum())
    if not c:
        return 1.0
    return len(s & c) / len(c)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--cli", default=DEFAULT_CLI)
    ap.add_argument("--models", required=True, help="name=path,name2=path2")
    ap.add_argument("--val", default=os.path.join(ROOT, "data", "val.jsonl"))
    ap.add_argument("--limit-hazard", type=int, default=14)
    ap.add_argument("--limit-qa", type=int, default=8)
    ap.add_argument("--out", default=os.path.join(ROOT, "eval_report.json"))
    args = ap.parse_args()

    models = []
    for part in args.models.split(","):
        if "=" in part:
            name, path = part.split("=", 1)
            models.append((name.strip(), path.strip()))
    rows = [json.loads(l) for l in open(args.val, encoding="utf-8") if l.strip()]
    hazards = [r for r in rows if r["task"] == "hazard"][: args.limit_hazard]
    qas = [r for r in rows if r["task"] == "qa"][: args.limit_qa]

    report = {}
    for name, path in models:
        print("=== evaluating", name, path, flush=True)
        h_exact = h_total = 0
        h_all_lines = h_sub_ok = 0.0
        h_rule_ok = 0.0
        h_parsed = 0
        h_examples = []
        for i, r in enumerate(hazards):
            n_ans = 6 if "标准隐患共6条" in r["user"] else 11
            rules = bd.HIGH_RULES if n_ans == 6 else bd.LOW_RULES
            gen, err = run_llama(args.cli, path, r["system"], r["user"], 192, seed=100 + i)
            got, parsed = parse_hazard(gen, n_ans)
            pairs = parse_pairs(gen, n_ans)
            lines_n, sub_rate, rule_rate = evidence_quality(pairs, extract_candidate(r["user"]), rules)
            exp = expected_hazard_indices(r["assistant"], n_ans)
            ok = parsed and got == exp
            h_total += 1
            h_exact += 1 if ok else 0
            h_parsed += 1 if parsed else 0
            if isinstance(lines_n, int):
                h_all_lines += lines_n
                h_sub_ok += lines_n * sub_rate
                h_rule_ok += lines_n * rule_rate
            elif lines_n == 1.0:
                # 没有输出序号行：按 0 条处理（合法 0 输出）
                pass
            h_examples.append({"expected": sorted(exp), "got": sorted(got), "parsed": parsed,
                               "ok": ok, "reply": gen,
                               "evidence_sub_rate": round(sub_rate, 3),
                               "evidence_rule_rate": round(rule_rate, 3)})
            print("  hazard", i, "ok" if ok else "FAIL", "exp", sorted(exp), "got", sorted(got),
                  "ev_sub=%.2f ev_rule=%.2f" % (sub_rate, rule_rate),
                  "|", gen.replace("\n", " / ")[:120], flush=True)
        qa_scores = []
        qa_examples = []
        for i, r in enumerate(qas):
            # 从 assistant 答案与 user 里的参考资料对比（参考答案在参考资料里）
            gen, err = run_llama(args.cli, path, r["system"], r["user"], 128, seed=200 + i, qa=True)
            ref_line = r["user"].split("\n")[1] if "\n" in r["user"] else r["assistant"]
            content = r["assistant"]
            score = char_recall(gen, content)
            qa_scores.append(score)
            qa_examples.append({"recall": round(score, 3), "reply": gen})
            print("  qa", i, "recall=%.2f" % score, "|", gen.replace("\n", " / ")[:150], flush=True)
        report[name] = {
            "hazard_exact": h_exact, "hazard_total": h_total,
            "hazard_parsed": h_parsed,
            "evidence_sub_rate": round(h_sub_ok / h_all_lines, 3) if h_all_lines else 1.0,
            "evidence_rule_rate": round(h_rule_ok / h_all_lines, 3) if h_all_lines else 1.0,
            "qa_recall_avg": round(sum(qa_scores) / max(1, len(qa_scores)), 3),
            "hazard_examples": h_examples, "qa_examples": qa_examples,
        }
        print(f"--- {name}: hazard exact {h_exact}/{h_total}, parsed {h_parsed}/{h_total}, "
              f"ev_sub {report[name]['evidence_sub_rate']}, ev_rule {report[name]['evidence_rule_rate']}, "
              f"qa recall avg {report[name]['qa_recall_avg']}", flush=True)
    json.dump(report, open(args.out, "w", encoding="utf-8"), ensure_ascii=False, indent=2)
    print("saved", args.out, flush=True)


if __name__ == "__main__":
    main()
