"""StageCatalog.cs からステージ・コマ・クイズ・用語を取り出して JSON にする。
python extract_stages.py <StageCatalog.cs> <out.json>
"""
import json
import re
import sys

src = open(sys.argv[1], encoding="utf-8").read()
consts = dict(re.findall(r'public const string (\w+) = "([^"]*)";', src))
STR = r'"((?:[^"\\]|\\.)*)"'


def unq(s):
    return s.replace('\\"', '"').replace("\\\\", "\\")


def split_top(body):
    """'new(...)' を括弧の深さで分ける。"""
    items, depth, start, i, ins = [], 0, None, 0, False
    while i < len(body):
        ch = body[i]
        if ins:
            if ch == "\\":
                i += 2
                continue
            if ch == '"':
                ins = False
        elif ch == '"':
            ins = True
        elif ch == "(":
            if depth == 0:
                start = i + 1
            depth += 1
        elif ch == ")":
            depth -= 1
            if depth == 0:
                items.append(body[start:i])
        i += 1
    return items


def section(block, name):
    m = re.search(name + r"\s*=\s*\[", block)
    if not m:
        return ""
    i = m.end()
    depth, ins = 1, False
    j = i
    while j < len(block) and depth:
        ch = block[j]
        if ins:
            if ch == "\\":
                j += 2
                continue
            if ch == '"':
                ins = False
        elif ch == '"':
            ins = True
        elif ch == "[":
            depth += 1
        elif ch == "]":
            depth -= 1
        j += 1
    return block[i:j - 1]


def strings(s):
    return [unq(x) for x in re.findall(STR, s)]


stages = []
parts = re.split(r"new Stage\s*\{", src)[1:]
for p in parts:
    no = int(re.search(r"No = (\d+)", p).group(1))
    title = unq(re.search(r"Title = " + STR, p).group(1))
    mapname = unq(re.search(r"MapName = " + STR, p).group(1))
    phase = re.search(r"Phase = Phase\.(\w+)", p).group(1)
    goal = unq(re.search(r"Goal = " + STR, p).group(1))
    beats = []
    for it in split_top(section(p, "Beats")):
        m = re.match(r'\s*"([^"]+)",\s*(\w+|' + STR + r'),\s*' + STR + r'(.*)$', it, re.S)
        scene, spk, text, rest = m.group(1), m.group(2), unq(m.group(4)), m.group(5)
        spk = consts.get(spk, unq(spk.strip('"')))
        refs = strings(rest)
        beats.append({"scene": scene, "speaker": spk, "text": text, "refs": refs})
    quiz = []
    for it in split_top(section(p, "Quiz")):
        m = re.match(r'\s*' + STR + r',\s*\[(.*?)\],\s*(\d+),\s*' + STR + r'(.*)$', it, re.S)
        quiz.append({"q": unq(m.group(1)), "choices": strings(m.group(2)), "answer": int(m.group(3)),
                     "exp": unq(m.group(4)), "refs": strings(m.group(5))})
    terms = []
    for it in split_top(section(p, "Terms")):
        s = strings(it)
        terms.append({"word": s[0], "desc": s[1]})
    stages.append({"no": no, "title": title, "map": mapname, "phase": phase, "goal": goal,
                   "beats": beats, "quiz": quiz, "terms": terms})

json.dump(stages, open(sys.argv[2], "w", encoding="utf-8"), ensure_ascii=False, indent=1)
print(len(stages), sum(len(s["beats"]) for s in stages), sum(len(s["quiz"]) for s in stages), sum(len(s["terms"]) for s in stages))
