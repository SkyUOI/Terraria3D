#!/usr/bin/env python3
"""Verify/update NPC base stats in resources/data/vanilla/entities.json.

Reads the local (gitignored) vanilla decompilation and evaluates
``NPC.SetDefaults`` / ``NPC.SetDefaultsFromNetId`` to resolve every mapped
entity's Classic-world ``lifeMax`` / ``defense`` / ``damage``. Run it whenever
``vanilla-source/`` is updated (for example Terraria 1.4.6.3):

    python scripts/gen_vanilla_npc_stats.py --check
    python scripts/gen_vanilla_npc_stats.py --write

``--check`` (default) reports every drift between ``entities.json`` and the
vanilla source and exits non-zero when anything differs.
``--write`` patches the drifted entries in ``entities.json`` and regenerates
``tests/data/vanilla_npc_stats_snapshot.json``, the full-registry snapshot
locked by ``tests/gdunit/EntityStatsVanillaParityTests.cs``.

Method bodies are located by signature + brace matching (never by line number)
and interpreted for the C# subset used by SetDefaults: if/else chains, switch,
assignments, casts, arithmetic, local variables and the negative NetID
variants. Unknown statements are skipped; a mapped NPC that resolves to a
non-positive lifeMax fails the run loudly instead of silently writing 0.
"""

from __future__ import annotations

import argparse
import json
import re
import sys
from dataclasses import dataclass
from pathlib import Path

try:
    from gen_npc_difficulty_tables import build_entity_mapping, load_npcid_constants
except ImportError:  # pragma: no cover - when imported as scripts.gen_vanilla_npc_stats
    from scripts.gen_npc_difficulty_tables import (
        build_entity_mapping,
        load_npcid_constants,
    )

ROOT = Path(__file__).resolve().parents[1]
NPC_CS = ROOT / "vanilla-source/decompiled/Terraria/NPC.cs"
NPCID_CS = ROOT / "vanilla-source/decompiled/Terraria/ID/NPCID.cs"
ENTITIES_JSON = ROOT / "resources/data/vanilla/entities.json"
SNAPSHOT_JSON = ROOT / "tests/data/vanilla_npc_stats_snapshot.json"

# Mimic (NPC 85) and Ice Mimic (NPC 629) are Hardmode-only enemies: SetDefaults
# overwrites life/damage/defense with weaker Classic values when
# ``!Main.hardMode``. The registry tracks the Hardmode numbers.
HARDMODE_STAT_ENTITIES = {"Mimic", "IceMimic"}

# Registry fields that intentionally keep a value that differs from vanilla.
FIELD_EXCEPTIONS: dict[str, dict[str, int]] = {
    # The registry stores the boss-total HP used by the arena health bar; the
    # vanilla per-segment SetDefaults value is 150.
    "EaterOfWorlds": {"baseHealth": 10050},
}

SET_DEFAULTS_SIGNATURE = re.compile(r"\bvoid\s+SetDefaults\s*\(\s*int\s+\w+")
NET_ID_SIGNATURE = re.compile(r"\bvoid\s+SetDefaultsFromNetId\s*\(\s*int\s+\w+")

TOKEN_RE = re.compile(
    r'\s+|"(?:\\.|[^"\\])*"|\'(?:\\.|[^\'\\])*\'|'
    r"\d+\.\d+[fFdD]?|\d+\.?[fFdD]?|\d+[lLuU]*|[A-Za-z_]\w*(?:\.[A-Za-z_]\w*)*|"
    r"==|!=|<=|>=|&&|\|\||\+=|-=|\*=|/=|%=|\+\+|--|<<|>>|=>|\?\?|"
    r"[{}()\[\];,:.=<>+\-*/%!&|^~?]"
)

CAST_TYPES = {
    "int",
    "float",
    "double",
    "short",
    "byte",
    "sbyte",
    "uint",
    "long",
    "ulong",
}
INT_TYPES = {"int", "short", "byte", "sbyte", "uint", "long", "ulong"}
DECL_TYPES = CAST_TYPES | {"bool", "string", "char", "var"}
INT_FIELDS = {"lifeMax", "life", "defense", "damage"}
FLOAT_FIELDS = {"knockBackResist", "scale"}
DEFAULT_FIELDS: dict[str, int | float] = {
    "lifeMax": 0,
    "life": 0,
    "defense": 0,
    "damage": 0,
    "knockBackResist": 1.0,
    "scale": 1.0,
}
ASSIGN_OPS = ("=", "+=", "-=", "*=", "/=", "%=")
CMP_OPS = ("==", "!=", "<=", ">=", "<", ">")


class SourceError(RuntimeError):
    """Raised when the decompiled source no longer has the expected shape."""


@dataclass(frozen=True)
class NpcStats:
    life_max: int
    defense: int
    damage: int
    knock_back_resist: float
    scale: float


def strip_comments(source: str) -> str:
    """Remove // and /* */ comments while keeping string/char literals intact."""
    out: list[str] = []
    i = 0
    n = len(source)
    while i < n:
        c = source[i]
        if c in ('"', "'"):
            quote = c
            out.append(c)
            i += 1
            while i < n:
                out.append(source[i])
                if source[i] == "\\" and i + 1 < n:
                    out.append(source[i + 1])
                    i += 2
                    continue
                i += 1
                if source[i - 1] == quote:
                    break
            continue
        if c == "/" and i + 1 < n and source[i + 1] == "/":
            while i < n and source[i] != "\n":
                i += 1
            continue
        if c == "/" and i + 1 < n and source[i + 1] == "*":
            i += 2
            while i + 1 < n and not (source[i] == "*" and source[i + 1] == "/"):
                i += 1
            i += 2
            continue
        out.append(c)
        i += 1
    return "".join(out)


def find_method_body(source: str, signature: re.Pattern[str]) -> str:
    """Return the brace-balanced body of the method whose signature matches."""
    match = signature.search(source)
    if match is None:
        raise SourceError(
            f"Could not find method signature matching {signature.pattern}"
        )
    start = source.find("{", match.end())
    if start < 0:
        raise SourceError(f"Could not find opening brace for {signature.pattern}")
    depth = 0
    i = start
    n = len(source)
    while i < n:
        c = source[i]
        if c in ('"', "'"):
            quote = c
            i += 1
            while i < n:
                if source[i] == "\\":
                    i += 2
                    continue
                if source[i] == quote:
                    i += 1
                    break
                i += 1
            continue
        if c == "{":
            depth += 1
        elif c == "}":
            depth -= 1
            if depth == 0:
                return source[start + 1 : i]
        i += 1
    raise SourceError(f"Unbalanced braces in method matching {signature.pattern}")


def load_net_id_map(npcid_source: str) -> list[int]:
    """Parse NPCID.NetIdMap (negative NetID -> NPC type)."""
    match = re.search(
        r"NetIdMap\s*=\s*new\s+int\s*\[\s*\d*\s*\]\s*\{(.*?)\};",
        npcid_source,
        re.S,
    )
    if match is None:
        raise SourceError("Could not find NPCID.NetIdMap in NPCID.cs")
    return [
        int(value) for value in re.findall(r"-?\d+", strip_comments(match.group(1)))
    ]


def _tokenize(text: str) -> list[str]:
    return [tok for tok in TOKEN_RE.findall(text) if not tok.isspace()]


class _Parser:
    """Parses the C# statement subset used by NPC.SetDefaults."""

    def __init__(self, tokens: list[str]):
        self.toks = tokens
        self.i = 0

    def peek(self, offset: int = 0) -> str | None:
        index = self.i + offset
        return self.toks[index] if index < len(self.toks) else None

    def pop(self) -> str | None:
        value = self.peek()
        self.i += 1
        return value

    def accept(self, value: str) -> bool:
        if self.peek() == value:
            self.i += 1
            return True
        return False

    def expect(self, value: str) -> None:
        got = self.pop()
        if got != value:
            raise SourceError(f"expected {value!r} but got {got!r} at token {self.i}")

    def parse_method_body(self) -> list[tuple]:
        self.expect("{")
        return self._parse_block()

    def _parse_block(self) -> list[tuple]:
        stmts: list[tuple] = []
        while self.peek() is not None and self.peek() != "}":
            stmt = self._parse_statement()
            if stmt is not None:
                stmts.append(stmt)
        self.accept("}")
        return stmts

    def _parse_body(self) -> tuple:
        if self.peek() == "{":
            self.pop()
            return ("block", self._parse_block())
        stmt = self._parse_statement()
        return stmt if stmt is not None else ("block", [])

    def _parse_statement(self) -> tuple | None:
        tok = self.peek()
        if tok == "{":
            self.pop()
            return ("block", self._parse_block())
        if tok == "if":
            return self._parse_if()
        if tok == "switch":
            return self._parse_switch()
        if tok in ("for", "foreach", "while", "lock", "using"):
            self.pop()
            if self.peek() == "(":
                self.pop()
                self._collect_until(")")
            self._parse_body()
            return ("skip",)
        if tok == "do":
            self.pop()
            self._parse_body()
            if self.accept("while"):
                if self.peek() == "(":
                    self.pop()
                    self._collect_until(")")
                self.accept(";")
            return ("skip",)
        if tok == "return":
            self.pop()
            if self.peek() != ";":
                self._collect_until(";")
            self.accept(";")
            return ("return",)
        tokens = self._collect_until(";")
        if tokens:
            return ("expr", tokens)
        if self.peek() is not None and self.peek() not in ("}",):
            self.pop()
        return None

    def _parse_if(self) -> tuple:
        self.pop()
        self.expect("(")
        cond = self._collect_until(")")
        then_branch = self._parse_body()
        else_branch = None
        if self.accept("else"):
            else_branch = self._parse_body()
        return ("if", cond, then_branch, else_branch)

    def _parse_switch(self) -> tuple:
        self.pop()
        self.expect("(")
        expr = self._collect_until(")")
        self.expect("{")
        cases: list[tuple[list[list[str]], list[tuple]]] = []
        while self.peek() is not None and self.peek() != "}":
            labels: list[list[str]] = []
            while self.peek() in ("case", "default"):
                if self.accept("case"):
                    labels.append(self._collect_until(":"))
                elif self.accept("default"):
                    self.expect(":")
                    labels.append(["default"])
            body: list[tuple] = []
            while (
                self.peek() is not None
                and self.peek() not in ("case", "default", "}")
                and self.peek() != "break"
            ):
                stmt = self._parse_statement()
                if stmt is not None:
                    body.append(stmt)
            if self.peek() == "break":
                self.pop()
                self.accept(";")
            cases.append((labels, body))
            if not labels and not body and self.peek() not in (None, "}"):
                self.pop()
        self.expect("}")
        return ("switch", expr, cases)

    def _collect_until(self, closing: str) -> list[str]:
        """Collect tokens until ``closing`` at depth 0 (consumes the delimiter)."""
        toks: list[str] = []
        depth = 0
        while True:
            cur = self.peek()
            if cur is None:
                break
            if cur == closing and depth == 0:
                self.pop()
                break
            if cur in ("(", "[", "{"):
                depth += 1
            elif cur in (")", "]", "}"):
                if depth == 0:
                    break
                depth -= 1
            toks.append(self.pop())  # type: ignore[arg-type]
        return toks


def _num_literal(token: str) -> int | float | None:
    match = re.fullmatch(r"(\d+\.\d*|\d*\.?\d+)([fFdDlLuU]*)", token)
    if match is None:
        return None
    text = match.group(1)
    suffix = match.group(2).lower()
    if "." in text or "f" in suffix or "d" in suffix:
        return float(text)
    return int(text)


def _csharp_div(left: int | float, right: int | float) -> int | float | None:
    if right == 0:
        return None
    if isinstance(left, int) and isinstance(right, int):
        return int(left / right)
    return left / right


def _compare(op: str, left: object, right: object) -> bool | None:
    if isinstance(left, bool) != isinstance(right, bool) and not isinstance(
        left, (int, float)
    ):
        return None
    try:
        if op == "==":
            return left == right
        if op == "!=":
            return left != right
        if op == "<":
            return left < right  # type: ignore[operator]
        if op == "<=":
            return left <= right  # type: ignore[operator]
        if op == ">":
            return left > right  # type: ignore[operator]
        if op == ">=":
            return left >= right  # type: ignore[operator]
    except TypeError:
        return None
    return None


def _split_args(tokens: list[str]) -> list[list[str]]:
    if not tokens:
        return []
    parts: list[list[str]] = []
    depth = 0
    start = 0
    for index, tok in enumerate(tokens):
        if tok in ("(", "[", "{"):
            depth += 1
        elif tok in (")", "]", "}"):
            depth -= 1
        elif tok == "," and depth == 0:
            parts.append(tokens[start:index])
            start = index + 1
    parts.append(tokens[start:])
    return parts


def _split_top(tokens: list[str], op: str) -> list[list[str]]:
    parts: list[list[str]] = []
    depth = 0
    start = 0
    for index, tok in enumerate(tokens):
        if tok in ("(", "[", "{"):
            depth += 1
        elif tok in (")", "]", "}"):
            depth -= 1
        elif tok == op and depth == 0:
            parts.append(tokens[start:index])
            start = index + 1
    parts.append(tokens[start:])
    return parts


def _strip_outer_parens(tokens: list[str]) -> list[str]:
    while len(tokens) >= 2 and tokens[0] == "(" and tokens[-1] == ")":
        depth = 0
        closes_at_end = True
        for index, tok in enumerate(tokens):
            if tok == "(":
                depth += 1
            elif tok == ")":
                depth -= 1
                if depth == 0 and index != len(tokens) - 1:
                    closes_at_end = False
                    break
        if not closes_at_end:
            break
        tokens = tokens[1:-1]
    return tokens


def _strip_this(tokens: list[str]) -> list[str]:
    return [tok[5:] if tok.startswith("this.") else tok for tok in tokens]


def _match_call(tokens: list[str]) -> tuple[str, list[str]] | None:
    """Return (callee, argument tokens) when the statement is a single call."""
    open_index = None
    for index, tok in enumerate(tokens):
        if tok == "(":
            open_index = index
            break
        if not re.fullmatch(r"[A-Za-z_]\w*(?:\.[A-Za-z_]\w*)*", tok):
            return None
    if open_index is None or open_index == 0:
        return None
    depth = 0
    for index in range(open_index, len(tokens)):
        tok = tokens[index]
        if tok == "(":
            depth += 1
        elif tok == ")":
            depth -= 1
            if depth == 0:
                if index != len(tokens) - 1:
                    return None
                return "".join(tokens[:open_index]), tokens[open_index + 1 : index]
    return None


def _find_top_level(tokens: list[str], candidates: tuple[str, ...]) -> int | None:
    depth = 0
    for index, tok in enumerate(tokens):
        if tok in ("(", "[", "{"):
            depth += 1
        elif tok in (")", "]", "}"):
            depth -= 1
        elif depth == 0 and tok in candidates:
            return index
    return None


class _ArithExpr:
    """Arithmetic evaluator for the assignment right-hand sides."""

    def __init__(self, tokens: list[str], ev: "NpcEvaluator"):
        self.toks = tokens
        self.i = 0
        self.ev = ev

    def value(self) -> int | float | bool | None:
        if not self.toks:
            return None
        try:
            result = self._add()
        except (RecursionError, ValueError):
            return None
        if self.i != len(self.toks):
            return None
        return result

    def _peek(self) -> str | None:
        return self.toks[self.i] if self.i < len(self.toks) else None

    def _pop(self) -> str | None:
        value = self._peek()
        self.i += 1
        return value

    def _numeric(self, value: object) -> bool:
        return isinstance(value, (int, float)) and not isinstance(value, bool)

    def _add(self) -> int | float | None:
        left = self._mul()
        while self._peek() in ("+", "-"):
            op = self._pop()
            right = self._mul()
            if not self._numeric(left) or not self._numeric(right):
                return None
            left = left + right if op == "+" else left - right  # type: ignore[operator]
        return left  # type: ignore[return-value]

    def _mul(self) -> int | float | None:
        left = self._unary()
        while self._peek() in ("*", "/", "%"):
            op = self._pop()
            right = self._unary()
            if not self._numeric(left) or not self._numeric(right):
                return None
            if op == "*":
                left = left * right  # type: ignore[operator]
            elif op == "/":
                left = _csharp_div(left, right)  # type: ignore[arg-type]
            else:
                left = left % right if right else None  # type: ignore[operator]
            if left is None:
                return None
        return left  # type: ignore[return-value]

    def _unary(self) -> int | float | bool | None:
        tok = self._peek()
        if tok == "-":
            self._pop()
            inner = self._unary()
            return -inner if self._numeric(inner) else None  # type: ignore[operator]
        if tok == "+":
            self._pop()
            return self._unary()
        if tok == "!":
            self._pop()
            inner = self._unary()
            return (not inner) if isinstance(inner, bool) else None
        return self._primary()

    def _primary(self) -> int | float | bool | None:
        tok = self._peek()
        if tok is None:
            return None
        if tok == "(":
            if (
                self.i + 2 < len(self.toks)
                and self.toks[self.i + 1] in CAST_TYPES
                and self.toks[self.i + 2] == ")"
            ):
                cast = self.toks[self.i + 1]
                self.i += 3
                inner = self._unary()
                if not self._numeric(inner):
                    return None
                return int(inner) if cast in INT_TYPES else float(inner)  # type: ignore[arg-type]
            self._pop()
            inner = self._add()
            if self._peek() == ")":
                self._pop()
            return inner
        if tok in ("true", "false"):
            self._pop()
            return tok == "true"
        literal = _num_literal(tok)
        if literal is not None:
            self._pop()
            return literal
        if re.fullmatch(r"[A-Za-z_]\w*(?:\.[A-Za-z_]\w*)*", tok):
            self._pop()
            if self._peek() == "(":
                return self._call(tok)
            return self.ev.resolve_ident(tok)
        self._pop()
        return None

    def _call(self, name: str) -> int | float | None:
        if self._peek() != "(":
            return None
        self._pop()
        depth = 1
        args: list[str] = []
        while self.i < len(self.toks):
            tok = self.toks[self.i]
            self.i += 1
            if tok == "(":
                depth += 1
            elif tok == ")":
                depth -= 1
                if depth == 0:
                    break
            args.append(tok)
        name = name.rsplit(".", 1)[-1]
        if name == "FromNetId":
            parts = _split_args(args)
            if len(parts) == 1:
                raw = _ArithExpr(parts[0], self.ev).value()
                if isinstance(raw, (int, float)) and not isinstance(raw, bool):
                    return self.ev.npc.from_net_id(int(raw))
        return None


class _BoolExpr:
    """Evaluates conditions to True, False, or None (unknown)."""

    def __init__(self, tokens: list[str], ev: "NpcEvaluator"):
        self.toks = tokens
        self.ev = ev

    def value(self) -> bool | None:
        return self._or(self.toks)

    def _or(self, tokens: list[str]) -> bool | None:
        parts = _split_top(tokens, "||")
        if len(parts) == 1:
            return self._and(tokens)
        results = [self._and(part) for part in parts]
        if any(result is True for result in results):
            return True
        if all(result is False for result in results):
            return False
        return None

    def _and(self, tokens: list[str]) -> bool | None:
        parts = _split_top(tokens, "&&")
        if len(parts) == 1:
            return self._atom(tokens)
        results = [self._atom(part) for part in parts]
        if any(result is False for result in results):
            return False
        if all(result is True for result in results):
            return True
        return None

    def _atom(self, tokens: list[str]) -> bool | None:
        tokens = _strip_outer_parens(tokens)
        if not tokens:
            return None
        if tokens[0] == "!" and len(tokens) > 1:
            inner = self._atom(tokens[1:])
            return None if inner is None else (not inner)
        index = _find_top_level(tokens, CMP_OPS)
        if index is not None:
            op = tokens[index]
            left = _ArithExpr(tokens[:index], self.ev).value()
            right = _ArithExpr(tokens[index + 1 :], self.ev).value()
            if left is None or right is None:
                return None
            return _compare(op, left, right)
        if len(tokens) == 1:
            name = tokens[0]
            if name == "true":
                return True
            if name == "false":
                return False
            known = {
                "Main.hardMode": self.ev.hardmode,
                "Main.expertMode": False,
                "Main.masterMode": False,
                "Main.getGoodWorld": False,
                "Main.remixWorld": False,
                "Main.zenithWorld": False,
                "Main.drunkWorld": False,
                "Main.tenthAnniversaryWorld": False,
                "IsABestiaryIconDummy": False,
            }
            if name in known:
                return bool(known[name])
            if name == "Main.netMode":
                return False
            if name in self.ev.locals:
                value = self.ev.locals[name]
                if isinstance(value, bool):
                    return value
                if isinstance(value, (int, float)):
                    return bool(value)
                return None
            if name in self.ev.fields:
                value = self.ev.fields[name]
                if isinstance(value, (int, float)) and not isinstance(value, bool):
                    return bool(value)
                return None
            return None
        return None


class NpcEvaluator:
    """Interprets one NPC.SetDefaults / SetDefaultsFromNetId body."""

    def __init__(self, npc: "NpcSource", ntype: int, hardmode: bool):
        self.npc = npc
        self.ntype = ntype
        self.hardmode = hardmode
        self.fields: dict[str, int | float] = dict(DEFAULT_FIELDS)
        self.locals: dict[str, object] = {}
        self.returned = False

    def run(self, stmts: list[tuple]) -> None:
        for stmt in stmts:
            if self.returned:
                break
            self.exec_stmt(stmt)

    def exec_stmt(self, stmt: tuple) -> None:
        kind = stmt[0]
        if kind == "block":
            self.run(stmt[1])
        elif kind == "if":
            value = _BoolExpr(stmt[1], self).value()
            if value is True:
                self.exec_stmt(stmt[2])
            elif value is False and stmt[3] is not None:
                self.exec_stmt(stmt[3])
        elif kind == "switch":
            self._exec_switch(stmt)
        elif kind == "return":
            self.returned = True
        elif kind == "expr":
            self._exec_expr_stmt(stmt[1])

    def _exec_switch(self, stmt: tuple) -> None:
        _, expr, cases = stmt
        value = _ArithExpr(expr, self).value()
        if value is None:
            return
        default_body = None
        for labels, body in cases:
            if "default" in labels:
                default_body = body
                continue
            for label in labels:
                if _ArithExpr(label, self).value() == value:
                    self.run(body)
                    return
        if default_body is not None:
            self.run(default_body)

    def resolve_ident(self, name: str) -> int | float | bool | None:
        if name in ("type", "Type"):
            return self.ntype
        if name in self.locals:
            value = self.locals[name]
            return value if isinstance(value, (int, float, bool)) else None
        if name in self.fields:
            return self.fields[name]
        return None

    def _eval_rhs(self, tokens: list[str]) -> int | float | bool | None:
        if not tokens:
            return None
        index = _find_top_level(tokens, ("?",))
        if index is not None:
            colon = _find_top_level(tokens[index + 1 :], (":",))
            if colon is not None:
                cond = _BoolExpr(tokens[:index], self).value()
                then_tokens = tokens[index + 1 : index + 1 + colon]
                else_tokens = tokens[index + 1 + colon + 1 :]
                if cond is True:
                    return self._eval_rhs(then_tokens)
                if cond is False:
                    return self._eval_rhs(else_tokens)
                return None
        return _ArithExpr(tokens, self).value()

    def _exec_expr_stmt(self, raw_tokens: list[str]) -> None:
        tokens = _strip_this(raw_tokens)
        if not tokens:
            return
        call = _match_call(tokens)
        if call is not None:
            self._handle_call(*call)
            return
        op_index = _find_top_level(tokens, ASSIGN_OPS)
        if op_index is None:
            return
        op = tokens[op_index]
        lhs = tokens[:op_index]
        rhs = tokens[op_index + 1 :]
        if (
            len(lhs) == 2
            and lhs[0] in DECL_TYPES
            and re.fullmatch(r"[A-Za-z_]\w*", lhs[1])
        ):
            name = lhs[1]
        elif len(lhs) == 1 and re.fullmatch(r"[A-Za-z_]\w*", lhs[0]):
            name = lhs[0]
        else:
            return
        value = self._eval_rhs(rhs)
        if value is None:
            return
        self._assign(name, op, value)

    def _handle_call(self, callee: str, arg_tokens: list[str]) -> None:
        name = callee.rsplit(".", 1)[-1]
        args = _split_args(arg_tokens)
        if name == "SetDefaults":
            if args:
                target = _ArithExpr(args[0], self).value()
                if isinstance(target, (int, float)) and not isinstance(target, bool):
                    self._load_type_env(int(target))
            return
        if name == "SetDefaults_ForNetId":
            if len(args) >= 3:
                target = _ArithExpr(args[0], self).value()
                scale = _ArithExpr(args[2], self).value()
                if isinstance(target, (int, float)) and not isinstance(target, bool):
                    self._load_type_env(
                        int(target),
                        float(scale)
                        if isinstance(scale, (int, float))
                        and not isinstance(scale, bool)
                        else None,
                    )
            return
        # ScaleStats and unrelated helpers do not change Classic base values.

    def _load_type_env(self, target: int, scale_override: float | None = None) -> None:
        env = self.npc.run_type_env(target, self.hardmode, scale_override)
        self.fields.update(env)

    def _assign(self, name: str, op: str, value: object) -> None:
        numeric = isinstance(value, (int, float)) and not isinstance(value, bool)
        is_bool = isinstance(value, bool)
        if name in self.fields:
            target: dict[str, object] = self.fields
            old = self.fields.get(name, 0)
        else:
            target = self.locals
            old = self.locals.get(name)
        if op == "=":
            new = value
        else:
            if not numeric:
                return
            base = (
                old
                if isinstance(old, (int, float)) and not isinstance(old, bool)
                else 0
            )
            if op == "+=":
                new = base + value  # type: ignore[operator]
            elif op == "-=":
                new = base - value  # type: ignore[operator]
            elif op == "*=":
                new = base * value  # type: ignore[operator]
            elif op == "/=":
                new = _csharp_div(base, value)  # type: ignore[arg-type]
            else:
                new = base % value if value else None  # type: ignore[operator]
            if new is None:
                return
        if name in INT_FIELDS:
            if not numeric:
                return
            new = int(new)  # type: ignore[arg-type]
        elif name in FLOAT_FIELDS:
            if not numeric:
                return
            new = float(new)  # type: ignore[arg-type]
        elif not (numeric or is_bool or isinstance(new, str)):
            return
        target[name] = new


class NpcSource:
    """Interpreter front-end over the decompiled NPC.cs / NPCID.cs."""

    def __init__(self, npc_text: str, npcid_text: str):
        cleaned = strip_comments(npc_text)
        self.setdefaults_ast = _Parser(
            _tokenize("{" + find_method_body(cleaned, SET_DEFAULTS_SIGNATURE) + "}")
        ).parse_method_body()
        self.net_id_ast = _Parser(
            _tokenize("{" + find_method_body(cleaned, NET_ID_SIGNATURE) + "}")
        ).parse_method_body()
        self.net_id_map = load_net_id_map(npcid_text)
        self._type_cache: dict[tuple[int, bool], NpcStats] = {}
        self._net_cache: dict[tuple[int, bool], NpcStats] = {}

    def from_net_id(self, net_id: int) -> int:
        if net_id < 0:
            index = -net_id - 1
            if index >= len(self.net_id_map):
                raise SourceError(f"NetID {net_id} is outside NPCID.NetIdMap")
            return self.net_id_map[index]
        return net_id

    def run_type_env(
        self, ntype: int, hardmode: bool = False, scale_override: float | None = None
    ) -> dict[str, int | float]:
        ev = NpcEvaluator(self, ntype, hardmode)
        ev.run(self.setdefaults_ast)
        env = dict(ev.fields)
        if scale_override is not None:
            env["scale"] = float(scale_override)
        return env

    def stats_for_type(self, ntype: int, hardmode: bool = False) -> NpcStats:
        key = (ntype, hardmode)
        cached = self._type_cache.get(key)
        if cached is not None:
            return cached
        env = self.run_type_env(ntype, hardmode)
        stats = NpcStats(
            life_max=int(env["lifeMax"]),
            defense=int(env["defense"]),
            damage=int(env["damage"]),
            knock_back_resist=float(env["knockBackResist"]),
            scale=float(env["scale"]),
        )
        self._type_cache[key] = stats
        return stats

    def stats_for_net_id(self, net_id: int, hardmode: bool = False) -> NpcStats:
        key = (net_id, hardmode)
        cached = self._net_cache.get(key)
        if cached is not None:
            return cached
        ev = NpcEvaluator(self, 0, hardmode)
        ev.locals["id"] = net_id
        ev.locals["spawnparams"] = None
        ev.run(self.net_id_ast)
        stats = NpcStats(
            life_max=int(ev.fields["lifeMax"]),
            defense=int(ev.fields["defense"]),
            damage=int(ev.fields["damage"]),
            knock_back_resist=float(ev.fields["knockBackResist"]),
            scale=float(ev.fields["scale"]),
        )
        self._net_cache[key] = stats
        return stats

    def stats_for_entity(self, type_id: str, npc_id: int) -> NpcStats:
        hardmode = type_id in HARDMODE_STAT_ENTITIES
        if npc_id < 0:
            return self.stats_for_net_id(npc_id, hardmode)
        return self.stats_for_type(npc_id, hardmode)


def expected_project_stats(
    entity_id: str, entity: dict, stats: NpcStats
) -> dict[str, int]:
    """Translate vanilla SetDefaults stats into the registry's field semantics.

    Town NPCs (category ``Npc``) intentionally carry no contact damage in the
    registry even though vanilla SetDefaults assigns ``damage = 10``.
    """
    contact_damage = 0 if entity.get("category") == "Npc" else stats.damage
    overrides = FIELD_EXCEPTIONS.get(entity_id, {})
    return {
        "baseHealth": overrides.get("baseHealth", stats.life_max),
        "defense": overrides.get("defense", stats.defense),
        "contactDamage": overrides.get("contactDamage", contact_damage),
    }


def _find_entity_block(text: str, type_id: str) -> tuple[int, int]:
    marker = f'    "{type_id}": {{'
    start = text.find(marker)
    if start < 0:
        raise SourceError(
            f"Could not find entity block for {type_id!r} in entities.json"
        )
    end = text.find("\n    }", start)
    if end < 0:
        raise SourceError(f"Unterminated entity block for {type_id!r}")
    return start, end + len("\n    }")


def _patch_entity_block(block: str, updates: dict[str, int]) -> str:
    anchors = {
        "defense": ("baseHealth",),
        "contactDamage": (
            "isFlying",
            "knockbackResistance",
            "moveSpeed",
            "defense",
            "baseHealth",
        ),
    }
    for field in ("baseHealth", "defense", "contactDamage"):
        if field not in updates:
            continue
        value = updates[field]
        pattern = re.compile(r'(\n      "' + re.escape(field) + r'": )(-?\d+)')
        if pattern.search(block):
            block = pattern.sub(lambda m: f"{m.group(1)}{value}", block, count=1)
            continue
        if value == 0:
            continue
        anchor_match = None
        for anchor in anchors[field]:
            anchor_match = re.search(
                r'\n      "' + re.escape(anchor) + r'": [^\n]*', block
            )
            if anchor_match:
                break
        if anchor_match is None:
            raise SourceError(f"Cannot insert field {field!r}: no anchor found")
        if not anchor_match.group(0).rstrip().endswith(","):
            block = block[: anchor_match.end()] + "," + block[anchor_match.end() :]
            anchor_match = re.search(
                r'\n      "' + re.escape(anchor) + r'": [^\n]*', block
            )
            assert anchor_match is not None
        position = anchor_match.end()
        block = block[:position] + f'\n      "{field}": {value},' + block[position:]
    return block


def patch_entities_text(text: str, updates_by_id: dict[str, dict[str, int]]) -> str:
    for type_id, updates in updates_by_id.items():
        start, end = _find_entity_block(text, type_id)
        patched = _patch_entity_block(text[start:end], updates)
        text = text[:start] + patched + text[end:]
    return text


def build_snapshot_text(expected_by_id: dict[str, tuple[int, dict[str, int]]]) -> str:
    lines = [
        "{",
        '  "schemaVersion": 1,',
        '  "source": "vanilla NPC.SetDefaults / SetDefaultsFromNetId (Classic, standard world; Mimic/IceMimic Hardmode branch)",',
        '  "entities": {',
    ]
    items = sorted(expected_by_id.items())
    for index, (type_id, (npc_id, expected)) in enumerate(items):
        suffix = "," if index != len(items) - 1 else ""
        lines.append(
            f'    "{type_id}": {{"npcId": {npc_id}, "baseHealth": {expected["baseHealth"]}, '
            f'"defense": {expected["defense"]}, "contactDamage": {expected["contactDamage"]}}}{suffix}'
        )
    lines += ["  }", "}", ""]
    return "\n".join(lines)


def compute_expected(
    source: NpcSource, entities: dict[str, dict]
) -> tuple[dict[str, int], dict[str, tuple[int, dict[str, int]]]]:
    constants = source_constants(NPCID_CS)
    mapping, missing = build_entity_mapping(entities, constants)
    if missing:
        raise SourceError(f"Could not map entity TypeIds to vanilla NPC IDs: {missing}")
    expected_by_id: dict[str, tuple[int, dict[str, int]]] = {}
    for type_id in sorted(entities):
        npc_id = mapping[type_id]
        stats = source.stats_for_entity(type_id, npc_id)
        if stats.life_max <= 0:
            raise SourceError(
                f"Extracted non-positive lifeMax for {type_id} (NPC {npc_id}); "
                "SetDefaults could not be interpreted"
            )
        expected_by_id[type_id] = (
            npc_id,
            expected_project_stats(type_id, entities[type_id], stats),
        )
    return mapping, expected_by_id


def source_constants(npcid_cs: Path) -> dict[str, int]:
    return load_npcid_constants(npcid_cs.read_text(encoding="utf-8-sig"))


def collect_diffs(
    entities: dict[str, dict],
    expected_by_id: dict[str, tuple[int, dict[str, int]]],
) -> tuple[list[tuple[str, int, str, int | None, int]], dict[str, dict[str, int]]]:
    diffs: list[tuple[str, int, str, int | None, int]] = []
    updates: dict[str, dict[str, int]] = {}
    for type_id in sorted(entities):
        npc_id, expected = expected_by_id[type_id]
        actual = entities[type_id]
        for field in ("baseHealth", "defense", "contactDamage"):
            have = actual.get(field, 0)
            want = expected[field]
            if have != want:
                diffs.append((type_id, npc_id, field, have, want))
                updates.setdefault(type_id, {})[field] = want
    return diffs, updates


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(
        description="Verify/update entities.json NPC base stats against vanilla NPC.cs"
    )
    group = parser.add_mutually_exclusive_group()
    group.add_argument(
        "--check",
        action="store_true",
        help="report drift only; exit non-zero when entities.json differs (default)",
    )
    group.add_argument(
        "--write",
        action="store_true",
        help="update resources/data/vanilla/entities.json and the parity snapshot",
    )
    args = parser.parse_args(argv)

    if not NPC_CS.exists() or not NPCID_CS.exists():
        print(f"Missing vanilla source files: {NPC_CS} / {NPCID_CS}", file=sys.stderr)
        return 1

    raw_text = ENTITIES_JSON.read_text(encoding="utf-8")
    entities = json.loads(raw_text)["entities"]
    try:
        source = NpcSource(
            NPC_CS.read_text(encoding="utf-8-sig"),
            NPCID_CS.read_text(encoding="utf-8-sig"),
        )
        _, expected_by_id = compute_expected(source, entities)
    except SourceError as exc:
        print(f"ERROR: {exc}", file=sys.stderr)
        return 2

    diffs, updates = collect_diffs(entities, expected_by_id)
    for type_id, npc_id, field, have, want in diffs:
        print(
            f"  {type_id} (NPC {npc_id}) {field}: entities.json={have} vanilla={want}"
        )

    if args.write:
        if updates:
            patched = patch_entities_text(raw_text, updates)
            ENTITIES_JSON.write_text(patched, encoding="utf-8")
            print(
                f"Updated {ENTITIES_JSON.relative_to(ROOT)} ({len(updates)} entities)"
            )
        else:
            print(f"{ENTITIES_JSON.relative_to(ROOT)} already matches vanilla")
        SNAPSHOT_JSON.parent.mkdir(parents=True, exist_ok=True)
        SNAPSHOT_JSON.write_text(build_snapshot_text(expected_by_id), encoding="utf-8")
        print(
            f"Wrote {SNAPSHOT_JSON.relative_to(ROOT)} ({len(expected_by_id)} entities)"
        )
        return 0

    if diffs:
        print(
            f"{len(diffs)} drift(s) across {len(updates)} entities; "
            "re-run with --write to apply"
        )
        return 1
    print(
        f"OK: {len(expected_by_id)} entities match vanilla NPC.SetDefaults "
        "(baseHealth, defense, contactDamage)"
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
