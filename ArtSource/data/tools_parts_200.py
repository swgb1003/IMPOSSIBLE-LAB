# 部品 110 種類の表（parts_200*.py）から、種類の一覧（Catalog.cs）・役割（ProductExplain.cs）・検索の言葉を書き出す（2026-12-25、1 回だけ使った道具。表を直したらもう一度回せる）。
# 実行：PYTHONUTF8=1 python ArtSource/data/tools_parts_200.py
import json, math, os, re
import parts_200, parts_200b, parts_200c
from parts_200t import TYPES, GROUPS

HERE = os.path.dirname(os.path.abspath(__file__))
CORE = os.path.join(HERE, "..", "..", "Assets", "_ImpossibleLab", "Scripts", "Core")
A, B = "            // ↓ 部品 110 種類（2026-12-25、ArtSource/data/parts_200*.py から書き出し。手で直さない）\n", "            // ↑ 部品 110 種類\n"


def sig(v, up):
    e = 10 ** (math.floor(math.log10(v)) - 1)
    return round((math.ceil if up else math.floor)(v / e + (-1e-9 if up else 1e-9)) * e, 6)


def bounds(t):
    d = [v / 1000 for m in t["models"] for v in m[2]]
    return max(.001, sig(min(d) * .6, False)), min(2.0, sig(max(d) * 1.4, True))


def put(name, lines, before):
    p = os.path.join(CORE, name)
    with open(p, encoding="utf-8", newline="") as f:
        raw = f.read()
    crlf = "\r\n" in raw  # 改行は元のまま
    s = raw.replace("\r\n", "\n")
    s = re.sub(re.escape(A) + ".*?" + re.escape(B), "", s, flags=re.S)
    i = before(s)
    s = s[:i] + A + "".join("            " + x + "\n" for x in lines) + B + s[i:]
    with open(p, "w", encoding="utf-8", newline="") as f:
        f.write(s.replace("\n", "\r\n") if crlf else s)


def end_of(s, start):
    i = s.index(start)
    return s.index("\n        };", i) + 1


cat, last = [], None
for t in TYPES:
    if t["group"] != last:
        last = t["group"]
        cat.append("// " + GROUPS[last])
    lo, hi = bounds(t)
    cat.append(f'new PartTypeInfo {{ Type = "{t["type"]}", LabelJa = "{t["label"]}", MinScale = {lo:g}f, MaxScale = {hi:g}f, DefaultShape = "{t["shape"]}", DefaultMaterial = "{t["mat"]}", Group = "{t["group"]}" }},')
put("Catalog.cs", cat, lambda s: end_of(s, "public static readonly PartTypeInfo[] PartTypes"))
put("ProductExplain.cs", [f'["{t["type"]}"] = "{t["role"]}",' for t in TYPES], lambda s: end_of(s, "TypeRole"))
q = os.path.join(HERE, "part_price_queries.json")
d = json.load(open(q, encoding="utf-8"))
for t in TYPES:
    for m in t["models"]:
        d["queries"].setdefault(m[0], re.sub(r"\s+", " ", re.sub(r"[（(].*?[）)]", "", m[1])).strip())
with open(q, "w", encoding="utf-8", newline="\n") as f:
    json.dump(d, f, ensure_ascii=False, indent=1)
    f.write("\n")
print(len(TYPES), "types", sum(len(t["models"]) for t in TYPES), "models")
