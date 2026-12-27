"""Generate the vanilla item rarity/expert table used by UI tooltip name colors.

Reads decompiled Terraria 1.4.8.5 ``Item.cs`` and ``ItemRarityColor.cs`` from the
gitignored ``vanilla-source/`` reference tree and writes
``src/items/VanillaItemRarity.cs`` (numeric ItemID -> rare byte + expert flag set).

The evaluator follows the ``if (type ...)`` / ``switch (type)`` flow in
SetDefaults1..5 and SetFoodDefaults, including SetShopValues(ItemRarityColor.X),
DefaultToMusicBox/DefaultToHealingPotion/DefaultToQuestFish/DefaultToFood,
bait rarity thresholds, and expert=true. Eleven items with ItemVariants
Stronger/WeakerVariant use their base/default branch (variants are not modeled
by Terraria3D). Run from the repository root:

    python scripts/gen_item_rarity_table.py
"""

from __future__ import annotations

import ast
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
ITEM_CS = ROOT / "vanilla-source" / "decompiled" / "Terraria" / "Item.cs"
RARITY_ENUM_CS = (
    ROOT / "vanilla-source" / "decompiled" / "Terraria" / "Enums" / "ItemRarityColor.cs"
)
OUT_CS = ROOT / "src" / "items" / "VanillaItemRarity.cs"
MAX_ITEM_ID = 6195


def find_matching(s: str, i: int, open_c: str, close_c: str) -> int:
    depth = 0
    in_s = in_c = esc = lc = bc = False
    j = i
    while j < len(s):
        c = s[j]
        if lc:
            if c == "\n":
                lc = False
            j += 1
            continue
        if bc:
            if s.startswith("*/", j):
                bc = False
                j += 2
                continue
            j += 1
            continue
        if in_s:
            if esc:
                esc = False
            elif c == "\\":
                esc = True
            elif c == '"':
                in_s = False
            j += 1
            continue
        if in_c:
            if esc:
                esc = False
            elif c == "\\":
                esc = True
            elif c == "'":
                in_c = False
            j += 1
            continue
        if s.startswith("//", j):
            lc = True
            j += 2
            continue
        if s.startswith("/*", j):
            bc = True
            j += 2
            continue
        if c == '"':
            in_s = True
            j += 1
            continue
        if c == "'":
            in_c = True
            j += 1
            continue
        if c == open_c:
            depth += 1
        elif c == close_c:
            depth -= 1
            if depth == 0:
                return j
        j += 1
    raise ValueError("unbalanced braces")


def skip_ws(s: str, i: int) -> int:
    while i < len(s) and s[i].isspace():
        i += 1
    return i


class Parser:
    def __init__(self, s: str, i: int = 0):
        self.s = s
        self.i = i

    def parse_block_contents(self, stop_on_brace: bool = True):
        stmts = []
        s = self.s
        while True:
            self.i = skip_ws(s, self.i)
            if self.i >= len(s):
                break
            if stop_on_brace and s[self.i] == "}":
                break
            if s.startswith("case ", self.i) or s.startswith("default:", self.i):
                break
            st = self.parse_stmt()
            if st is not None:
                stmts.append(st)
        return stmts

    def parse_stmt(self):
        s = self.s
        i = skip_ws(s, self.i)
        self.i = i
        if i >= len(s):
            return None
        if s[i] == "{":
            end = find_matching(s, i, "{", "}")
            inner = Parser(s, i + 1)
            stmts = inner.parse_block_contents(True)
            self.i = end + 1
            return ("block", stmts)
        if (
            s.startswith("if", i)
            and (i + 2 < len(s) and not (s[i + 2].isalnum() or s[i + 2] == "_"))
            and s[i + 2 : i + 3].isspace()
            or s.startswith("if(", i)
        ):
            j = s.find("(", i)
            if j != -1 and s[i:j].strip() == "if":
                pe = find_matching(s, j, "(", ")")
                cond = s[j + 1 : pe]
                self.i = pe + 1
                then = self.parse_stmt()
                self.i = skip_ws(s, self.i)
                els = None
                if s.startswith("else", self.i) and (
                    self.i + 4 >= len(s)
                    or not (s[self.i + 4].isalnum() or s[self.i + 4] == "_")
                ):
                    self.i += 4
                    els = self.parse_stmt()
                return ("if", cond.strip(), then, els)
        m = re.match(r"switch\s*\(([^)]*)\)\s*\{", s[i:])
        if m:
            expr = m.group(1).strip()
            brace = i + m.end() - 1
            end = find_matching(s, brace, "{", "}")
            cases = parse_switch_cases(s[brace + 1 : end])
            self.i = end + 1
            return ("switch", expr, cases)
        m = re.match(r"(for|while|foreach)\s*\(", s[i:])
        if m:
            j = i + m.end() - 1
            pe = find_matching(s, j, "(", ")")
            sub = Parser(s, pe + 1)
            sub.parse_stmt()
            self.i = sub.i
            return ("skip",)
        if re.match(r"do\b", s[i:]):
            sub = Parser(s, i + 2)
            sub.parse_stmt()
            self.i = skip_ws(s, sub.i)
            if s.startswith("while", self.i):
                j = s.find("(", self.i)
                pe = find_matching(s, j, "(", ")")
                self.i = pe + 1
                if self.i < len(s) and s[self.i] == ";":
                    self.i += 1
            return ("skip",)
        m = re.match(r"(break|return|continue)\s*;", s[i:])
        if m:
            self.i = i + m.end()
            return ("ctrl", m.group(1))
        # Simple statement: scan to top-level ';'.
        j = i
        par = brack = 0
        in_s = in_c = esc = lc = bc = False
        while j < len(s):
            c = s[j]
            if lc:
                if c == "\n":
                    lc = False
                j += 1
                continue
            if bc:
                if s.startswith("*/", j):
                    bc = False
                    j += 2
                    continue
                j += 1
                continue
            if in_s:
                if esc:
                    esc = False
                elif c == "\\":
                    esc = True
                elif c == '"':
                    in_s = False
                j += 1
                continue
            if in_c:
                if esc:
                    esc = False
                elif c == "\\":
                    esc = True
                elif c == "'":
                    in_c = False
                j += 1
                continue
            if s.startswith("//", j):
                lc = True
                j += 2
                continue
            if s.startswith("/*", j):
                bc = True
                j += 2
                continue
            if c == '"':
                in_s = True
            elif c == "'":
                in_c = True
            elif c == "(":
                par += 1
            elif c == ")":
                par -= 1
            elif c == "[":
                brack += 1
            elif c == "]":
                brack -= 1
            elif c == ";" and par == 0 and brack == 0:
                j += 1
                break
            elif c == "}" and par == 0 and brack == 0:
                break
            j += 1
        text = s[i:j].strip()
        self.i = j
        if not text:
            self.i += 1
            return ("skip",)
        return ("simple", text)


def parse_switch_cases(body: str):
    cases = []
    cur_labels = None
    cur_stmts = []
    i = 0
    s = body
    while True:
        i = skip_ws(s, i)
        if i >= len(s):
            break
        m = re.match(r"case\s+([^:]+):", s[i:])
        if m:
            labels = []
            for part in m.group(1).split(","):
                part = part.strip()
                if part.lstrip("-").isdigit():
                    labels.append(int(part))
                elif part == "default":
                    labels.append("default")
                else:
                    labels.append(("expr", part))
            if cur_labels is not None and cur_stmts:
                cases.append((cur_labels, cur_stmts))
                cur_labels = None
                cur_stmts = []
            cur_labels = labels if cur_labels is None else cur_labels + labels
            i += m.end()
            continue
        m = re.match(r"default\s*:", s[i:])
        if m:
            if cur_labels is not None and cur_stmts:
                cases.append((cur_labels, cur_stmts))
                cur_labels = None
                cur_stmts = []
            cur_labels = ["default"] if cur_labels is None else cur_labels + ["default"]
            i += m.end()
            continue
        if s[i] == "}":
            break
        if cur_labels is None:
            p = Parser(s, i)
            p.parse_stmt()
            i = p.i
            continue
        p = Parser(s, i)
        st = p.parse_stmt()
        if p.i == i:
            p.i += 1
        i = p.i
        if st is not None:
            cur_stmts.append(st)
    if cur_labels is not None:
        cases.append((cur_labels, cur_stmts))
    return cases


def get_func(src: str, name: str):
    m = re.search(
        r"(?:private|public|internal)\s+[\w<>\[\]]+\s+" + name + r"\s*\([^)]*\)\s*\{",
        src,
    )
    if not m:
        raise ValueError("missing function " + name)
    brace = src.find("{", m.start())
    find_matching(src, brace, "{", "}")
    p = Parser(src, brace + 1)
    return p.parse_block_contents(True)


def eval_expr(expr: str, env: dict):
    expr = expr.strip()
    if not expr:
        return None
    expr = re.sub(r"\((?:int|short|byte|float|double|long|ushort|uint)\)", "", expr)

    def repl_ident(m):
        name = m.group(0)
        if name in ("true", "false"):
            return name
        if name == "type":
            return str(env["type"])
        if name in env["vars"]:
            v = env["vars"][name]
            return str(v) if v is not None else "UNKNOWN"
        return "UNKNOWN"

    py = re.sub(r"\b[A-Za-z_][A-Za-z0-9_]*\b", repl_ident, expr)
    py = py.replace("&&", " and ").replace("||", " or ")
    py = re.sub(r"!(?!=)", " not ", py)
    if "UNKNOWN" in py:
        return None
    try:
        node = ast.parse(py, mode="eval")
    except (SyntaxError, ValueError, TypeError, ArithmeticError):
        return None
    allowed = (
        ast.Expression,
        ast.BoolOp,
        ast.And,
        ast.Or,
        ast.UnaryOp,
        ast.Not,
        ast.USub,
        ast.UAdd,
        ast.BinOp,
        ast.Add,
        ast.Sub,
        ast.Mult,
        ast.Div,
        ast.FloorDiv,
        ast.Mod,
        ast.Compare,
        ast.Eq,
        ast.NotEq,
        ast.Lt,
        ast.LtE,
        ast.Gt,
        ast.GtE,
        ast.Constant,
        ast.Name,
    )
    if any(not isinstance(n, allowed) for n in ast.walk(node)):
        return None
    try:
        return eval(compile(node, "<item>", "eval"), {"__builtins__": {}}, {})
    except (SyntaxError, ValueError, TypeError, ArithmeticError):
        return None


def eval_int_expr(expr: str, env: dict):
    val = eval_expr(expr, env)
    if isinstance(val, (int, float)):
        return int(val)
    return None


def stmt_has_side_effect(st) -> bool:
    if st is None:
        return False
    if st[0] == "simple":
        t = st[1]
        if "rare" in t and ("=" in t or "SetShopValues" in t):
            return True
        if any(
            k in t
            for k in (
                "DefaultToMusicBox",
                "DefaultToHealingPotion",
                "DefaultToFood",
                "DefaultToQuestFish",
            )
        ):
            return True
        if "expert" in t and ("true" in t or "false" in t):
            return True
        return "bait" in t and "=" in t
    if st[0] == "block":
        return any(stmt_has_side_effect(x) for x in st[1])
    if st[0] == "if":
        return stmt_has_side_effect(st[2]) or stmt_has_side_effect(st[3])
    if st[0] == "switch":
        return any(stmt_has_side_effect(x) for _, ss in st[2] for x in ss)
    return False


class Exec:
    def __init__(self, env: dict, rarity_enum: dict[str, int], issues: list):
        self.env = env
        self.rarity_enum = rarity_enum
        self.issues = issues
        self.ctrl = None

    def run(self, stmts):
        for st in stmts:
            if self.ctrl:
                break
            self.exec(st)

    def exec(self, st):
        if st is None:
            return
        kind = st[0]
        if kind == "block":
            self.run(st[1])
        elif kind == "simple":
            self.simple(st[1])
        elif kind == "ctrl":
            if st[1] in ("break", "return"):
                self.ctrl = st[1]
        elif kind == "if":
            _, cond, then, els = st
            val = eval_expr(cond, self.env)
            if val is True:
                self.exec(then)
            elif val is False:
                if els:
                    self.exec(els)
            elif stmt_has_side_effect(then) or (els and stmt_has_side_effect(els)):
                self.issues.append(
                    ("unknown_if", self.env["type"], cond, self.env["func"])
                )
        elif kind == "switch":
            _, expr, cases = st
            val = eval_expr(expr, self.env)
            if not isinstance(val, int):
                self.issues.append(
                    ("unknown_switch", self.env["type"], expr, self.env["func"])
                )
                return
            matched_idx = None
            default_idx = None
            for idx, (labels, _) in enumerate(cases):
                if "default" in labels:
                    default_idx = idx
                for lab in labels:
                    if (isinstance(lab, int) and lab == val) or (
                        isinstance(lab, tuple)
                        and lab[0] == "expr"
                        and eval_expr(lab[1], self.env) == val
                    ):
                        matched_idx = idx
            start = matched_idx if matched_idx is not None else default_idx
            if start is None:
                return
            for idx in range(start, len(cases)):
                self.ctrl = None
                self.run(cases[idx][1])
                if self.ctrl == "break":
                    self.ctrl = None
                    break
                if self.ctrl == "return":
                    break

    def simple(self, text: str):
        t = text.strip().removesuffix(";")
        m = re.match(
            r"(?:int|short|byte|float|double|long|bool|var)\s+(\w+)\s*=\s*(.+)$", t
        )
        if m:
            self.env["vars"][m.group(1)] = eval_int_expr(m.group(2), self.env)
            return
        m = re.match(r"(\w+)\s*=\s*(.+)$", t)
        if (
            m
            and m.group(1) not in ("rare", "bait")
            and (m.group(1) in self.env["vars"] or m.group(1) in ("bait", "rare"))
        ):
            self.env["vars"][m.group(1)] = eval_int_expr(m.group(2), self.env)
            return
        m = re.search(r"\brare\s*=\s*(-?\d+)\s*$", t)
        if m:
            self.env["rare"] = int(m.group(1))
            return
        m = re.search(r"\brare\s*=\s*\(int\)ItemRarityColor\.(\w+)", t)
        if m:
            self.env["rare"] = self.rarity_enum.get(m.group(1), 0)
            return
        m = re.search(r"SetShopValues\(ItemRarityColor\.(\w+)", t)
        if m:
            self.env["rare"] = self.rarity_enum.get(m.group(1), 0)
            return
        if "DefaultToMusicBox(" in t:
            self.env["rare"] = 4
            return
        if "DefaultToHealingPotion(" in t:
            self.env["rare"] = 1
            return
        if re.search(r"\bexpert\s*=\s*true\b", t):
            self.env["expert"] = True
            return
        if re.search(r"\bexpert\s*=\s*false\b", t):
            self.env["expert"] = False
            return
        if "DefaultToQuestFish(" in t:
            self.env["rare"] = -11
            return
        if "DefaultToFood(" in t:
            m = re.search(
                r"DefaultToFood\(\s*(\d+)\s*,\s*(\d+)\s*,\s*(\d+)\s*,\s*(\d+)", t
            )
            if m:
                self.env["vars"]["__foodbuff"] = int(m.group(3))
                self.env["vars"]["__foodtime"] = int(m.group(4))
                self.env["rare"] = 1
            return
        m = re.search(r"\bbait\s*=\s*(-?\d+)", t)
        if m:
            self.env["bait"] = int(m.group(1))
            return
        m = re.match(r"(\w+)(\+\+|--)$", t)
        if (
            m
            and m.group(1) in self.env["vars"]
            and self.env["vars"][m.group(1)] is not None
        ):
            self.env["vars"][m.group(1)] += 1 if m.group(2) == "++" else -1


def build_tables():
    src = ITEM_CS.read_text(encoding="utf-8")
    enum_src = RARITY_ENUM_CS.read_text(encoding="utf-8")
    rarity_enum = {
        m.group(1): int(m.group(2))
        for m in re.finditer(r"(\w+)\s*=\s*(-?\d+)", enum_src)
    }
    funcs = {
        n: get_func(src, n)
        for n in (
            "SetDefaults1",
            "SetDefaults2",
            "SetDefaults3",
            "SetDefaults4",
            "SetDefaults5",
            "SetFoodDefaults",
        )
    }
    food_types = set()
    for st in funcs["SetFoodDefaults"]:
        if st[0] == "switch":
            for labels, _ in st[2]:
                for label in labels:
                    if isinstance(label, int):
                        food_types.add(label)

    rare_map = {0: 0}
    bait_map = {}
    expert_map = {}
    issues = []
    for item_type in range(1, MAX_ITEM_ID + 1):
        if item_type in food_types:
            fn = "SetFoodDefaults"
        elif item_type <= 1000:
            fn = "SetDefaults1"
        elif item_type <= 2001:
            fn = "SetDefaults2"
        elif item_type <= 3000:
            fn = "SetDefaults3"
        elif item_type <= 3989:
            fn = "SetDefaults4"
        else:
            fn = "SetDefaults5"
        env = {
            "type": item_type,
            "rare": 0,
            "bait": 0,
            "expert": False,
            "vars": {},
            "func": fn,
        }
        Exec(env, rarity_enum, issues).run(funcs[fn])
        if fn == "SetFoodDefaults":
            buff = env["vars"].get("__foodbuff")
            duration = env["vars"].get("__foodtime")
            if buff is not None and duration is not None:
                num = 0.0
                num += 12.0 if buff == 207 else (8.0 if buff == 206 else 3.0)
                num += float(duration) / 14400.0
                env["rare"] = int(num / 4.0)
        rare_map[item_type] = int(env["rare"])
        bait_map[item_type] = int(env["bait"])
        expert_map[item_type] = bool(env["expert"])
    for item_type, bait in bait_map.items():
        if bait > 0:
            if bait >= 50:
                rare_map[item_type] = 3
            elif bait >= 30:
                rare_map[item_type] = 2
            elif bait >= 15:
                rare_map[item_type] = 1
    return rare_map, expert_map, issues


def write_cs(rare_map: dict[int, int], expert_map: dict[int, bool]):
    lines = [
        "// Generated from vanilla Terraria 1.4.8.5 Item.cs SetDefaults1..5 / SetFoodDefaults",
        "// and ItemRarityColor.cs by scripts/gen_item_rarity_table.py. Do not edit manually.",
        "using System;",
        "",
        "namespace Terraria3D.items;",
        "",
        "/// <summary>Vanilla Item.rare / expert values per numeric ItemID.</summary>",
        "internal static class VanillaItemRarity",
        "{",
        f"    public const int MaxItemId = {MAX_ITEM_ID};",
        "    private static readonly sbyte[] RareByItemId =",
        "    [",
    ]
    for start in range(0, MAX_ITEM_ID + 1, 20):
        chunk = " ".join(
            f"{rare_map[i]}," for i in range(start, min(start + 20, MAX_ITEM_ID + 1))
        )
        lines.append(f"        {chunk} // {start}..{min(start + 19, MAX_ITEM_ID)}")
    lines += [
        "    ];",
        "    private static readonly int[] ExpertItemIds =",
        "    [",
        "        "
        + ", ".join(str(i) for i in sorted(k for k, v in expert_map.items() if v)),
        "    ];",
        "",
        "    public static int GetRarityById(int itemId) =>",
        "        itemId >= 0 && itemId <= MaxItemId ? RareByItemId[itemId] : 0;",
        "",
        "    public static bool IsExpertId(int itemId) =>",
        "        itemId > 0 && itemId <= MaxItemId && Array.BinarySearch(ExpertItemIds, itemId) >= 0;",
        "}",
        "",
    ]
    OUT_CS.write_text("\n".join(lines), encoding="utf-8")


def main() -> None:
    rare_map, expert_map, issues = build_tables()
    write_cs(rare_map, expert_map)
    print(
        f"Wrote {OUT_CS.relative_to(ROOT)} ({len(rare_map)} items, {sum(expert_map.values())} expert)"
    )
    if issues:
        print(f"Unresolved variant/default conditions ({len(issues)}):")
        for issue in issues:
            print(" ", issue)


if __name__ == "__main__":
    main()
