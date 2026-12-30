#!/usr/bin/env python3
"""Generate ``src/items/VanillaAutoReuse.cs`` from vanilla 1.4.5.8 Item.cs.

Simulates the relevant parts of ``Item.SetDefaults`` (switch cases, top-level
type-range blocks, ``SetDefaultsN`` delegation and helper methods such as
``DefaultToPlaceableTile`` / ``DefaultToStaff``) to resolve each item's final
``autoReuse`` and ``channel`` flags. Numeric ItemIDs are mapped to the project's
internal item IDs through ``ItemArt.cs`` / ``ItemIcons.cs``.

Usage:
    python scripts/gen_vanilla_auto_reuse.py
"""

from __future__ import annotations

import re
import sys
from dataclasses import dataclass
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
ITEM_CS = ROOT / "vanilla-source" / "decompiled" / "Terraria" / "Item.cs"
ITEM_ID_CS = ROOT / "vanilla-source" / "decompiled" / "Terraria" / "ID" / "ItemID.cs"
ITEM_ART_CS = ROOT / "src" / "items" / "ItemArt.cs"
ITEM_ICONS_CS = ROOT / "src" / "items" / "ItemIcons.cs"
OUTPUT = ROOT / "src" / "items" / "VanillaAutoReuse.cs"

DEFAULTS_FUNCTIONS = (
    "SetDefaults1",
    "SetDefaults2",
    "SetDefaults3",
    "SetDefaults4",
    "SetDefaults5",
)
TRACKED_FIELDS = ("autoReuse", "channel")
TOKEN_RE = re.compile(
    r'\s+|//[^\n]*|/\*.*?\*/|@"(?:[^"]|"")*"|"(?:\\.|[^"\\])*"|\'(?:\\.|[^\'\\])*\'|'
    r"\d+\.\d+[fFdD]?|\d+[fFdDlLuU]*|[A-Za-z_]\w*|"
    r">>=|<<=|==|!=|<=|>=|&&|\|\||\+=|-=|\*=|/=|%=|&=|\|=|\^=|=>|\?\?|\?\.|\+\+|--|->|<<|>>|"
    r"[{}()\[\];,:.=<>+\-*/%!&|^~?]"
)
CAST_TYPES = {
    "ushort",
    "short",
    "int",
    "float",
    "byte",
    "sbyte",
    "uint",
    "long",
    "ulong",
    "double",
    "bool",
}
SIGNATURE_RE = re.compile(
    r"^\t(?:public|private|internal|protected)\s+(?:static\s+|override\s+|virtual\s+)*"
    r"[\w<>\[\],.?]+\s+(\w+)\(([^)]*)\)\s*$"
)


def tokenize(src: str) -> list[str]:
    tokens: list[str] = []
    for match in TOKEN_RE.finditer(src):
        token = match.group(0)
        if token.isspace() or token.startswith(("//", "/*")):
            continue
        tokens.append(token)
    return tokens


class Parser:
    """Small C# statement parser covering the subset used by Item.SetDefaults helpers."""

    def __init__(self, tokens: list[str]):
        self.tokens = tokens
        self.index = 0

    def peek(self, offset: int = 0) -> str | None:
        pos = self.index + offset
        return self.tokens[pos] if 0 <= pos < len(self.tokens) else None

    def pop(self) -> str | None:
        value = self.peek()
        self.index += 1
        return value

    def expect(self, value: str) -> None:
        actual = self.pop()
        if actual != value:
            raise ValueError(
                f"expected {value!r}, got {actual!r} near {self.tokens[self.index - 6 : self.index + 3]}"
            )

    def parse_program(self, stop_at_brace: bool = True) -> list[tuple]:
        statements: list[tuple] = []
        while self.index < len(self.tokens):
            if stop_at_brace and self.peek() == "}":
                break
            statement = self.parse_statement()
            if statement is not None:
                statements.append(statement)
        return statements

    def parse_block(self) -> tuple:
        self.expect("{")
        statements = self.parse_program(stop_at_brace=True)
        if self.peek() == "}":
            self.pop()
        return ("block", statements)

    def collect_paren(self) -> list[str]:
        self.expect("(")
        tokens: list[str] = []
        depth = 1
        while self.index < len(self.tokens) and depth > 0:
            token = self.pop()
            if token == "(":
                depth += 1
                tokens.append(token)
            elif token == ")":
                depth -= 1
                if depth == 0:
                    break
                tokens.append(token)
            elif token is not None:
                tokens.append(token)
        return tokens

    def _parse_case_statements(self, output: list[tuple]) -> None:
        while self.index < len(self.tokens) and self.peek() not in (
            "case",
            "default",
            "}",
        ):
            if self.peek() == ";":
                self.pop()
                continue
            statement = self.parse_statement()
            if statement is not None:
                output.append(statement)

    def parse_statement(self) -> tuple | None:
        token = self.peek()
        if token is None:
            return None
        if token == ";":
            self.pop()
            return None
        if token == "{":
            return self.parse_block()
        if token == "if":
            self.pop()
            condition = self.collect_paren()
            then_branch = self.parse_statement()
            else_branch = None
            if self.peek() == "else":
                self.pop()
                else_branch = self.parse_statement()
            return ("if", condition, then_branch, else_branch)
        if token == "switch":
            self.pop()
            expression = self.collect_paren()
            self.expect("{")
            sections: list[tuple[list[str] | None, list[tuple]]] = []
            while self.index < len(self.tokens) and self.peek() != "}":
                if self.peek() == "case":
                    self.pop()
                    label: list[str] = []
                    depth = 0
                    while self.index < len(self.tokens):
                        current = self.peek()
                        if current == ":" and depth == 0:
                            self.pop()
                            break
                        if current in ("(", "["):
                            depth += 1
                        elif current in (")", "]"):
                            depth -= 1
                        label.append(self.pop() or "")
                    statements: list[tuple] = []
                    sections.append((label, statements))
                    self._parse_case_statements(statements)
                elif self.peek() == "default":
                    self.pop()
                    self.expect(":")
                    statements = []
                    sections.append((None, statements))
                    self._parse_case_statements(statements)
                else:
                    self.pop()
            if self.peek() == "}":
                self.pop()
            return ("switch", expression, sections)
        if token == "return":
            self.pop()
            while self.index < len(self.tokens) and self.peek() != ";":
                self.pop()
            if self.peek() == ";":
                self.pop()
            return ("return",)
        if token in ("break", "continue"):
            self.pop()
            while self.peek() not in (";", None):
                self.pop()
            if self.peek() == ";":
                self.pop()
            return ("break",) if token == "break" else ("continue",)
        if token in ("for", "foreach", "while", "lock", "using", "fixed"):
            self.pop()
            if self.peek() == "(":
                self.collect_paren()
            self.parse_statement()
            return None
        if token == "try":
            self.pop()
            block = self.parse_block()
            while self.peek() in ("catch", "finally"):
                self.pop()
                if self.peek() == "(":
                    self.collect_paren()
                if self.peek() == "{":
                    self.pop()
                    depth = 1
                    while self.index < len(self.tokens) and depth > 0:
                        current = self.pop()
                        if current == "{":
                            depth += 1
                        elif current == "}":
                            depth -= 1
            return block

        tokens: list[str] = []
        depth = 0
        while self.index < len(self.tokens):
            current = self.peek()
            if current in ("(", "[", "{"):
                depth += 1
            elif current in (")", "]", "}"):
                if depth == 0 and current == "}":
                    break
                depth -= 1
            if current == ";" and depth == 0:
                self.pop()
                break
            tokens.append(self.pop() or "")
        if not tokens:
            return None

        depth = 0
        equals_index: int | None = None
        for index, current in enumerate(tokens):
            if current in ("(", "[", "{"):
                depth += 1
            elif current in (")", "]", "}"):
                depth -= 1
            elif current == "=" and depth == 0:
                equals_index = index
                break
        if equals_index is not None:
            lhs = tokens[:equals_index]
            rhs = tokens[equals_index + 1 :]
            identifiers = [item for item in lhs if re.match(r"^[A-Za-z_]\w*$", item)]
            field = identifiers[-1] if identifiers else None
            if field in TRACKED_FIELDS:
                return ("assign", field, rhs)
            return None

        if "(" in tokens:
            paren_index = tokens.index("(")
            identifiers = [
                item
                for item in tokens[:paren_index]
                if re.match(r"^[A-Za-z_]\w*$", item)
            ]
            if not identifiers:
                return None
            name = identifiers[-1]
            arguments: list[list[str]] = []
            current_arg: list[str] = []
            depth = 0
            started = False
            for current in tokens[paren_index:]:
                if current == "(":
                    depth += 1
                    if depth == 1:
                        started = True
                        continue
                elif current == ")":
                    depth -= 1
                    if depth == 0:
                        if current_arg:
                            arguments.append(current_arg)
                        break
                if started:
                    if current == "," and depth == 1:
                        arguments.append(current_arg)
                        current_arg = []
                    else:
                        current_arg.append(current)
            return ("call", name, arguments)
        return None


def parse_method_body(body_lines: list[str]) -> list[tuple]:
    parser = Parser(tokenize("\n".join(body_lines)))
    return parser.parse_program(stop_at_brace=False)


def extract_methods(lines: list[str]) -> dict[str, list[tuple[str, list[str]]]]:
    methods: dict[str, list[tuple[str, list[str]]]] = {}
    index = 0
    while index < len(lines):
        match = SIGNATURE_RE.match(lines[index])
        if match:
            brace_index = index + 1
            while brace_index < len(lines) and lines[brace_index].strip() == "":
                brace_index += 1
            if brace_index < len(lines) and lines[brace_index].strip() == "{":
                end = brace_index + 1
                while end < len(lines) and lines[end] != "\t}":
                    end += 1
                if end < len(lines):
                    methods.setdefault(match.group(1), []).append(
                        (match.group(2), lines[brace_index + 1 : end])
                    )
                    index = end + 1
                    continue
        index += 1
    return methods


def split_top_level(text: str, separator: str = ",") -> list[str]:
    parts: list[str] = []
    current = ""
    depth = 0
    for char in text:
        if char in "(<[":
            depth += 1
        elif char in ")>]":
            depth -= 1
        if char == separator and depth == 0:
            parts.append(current)
            current = ""
        else:
            current += char
    if current.strip():
        parts.append(current)
    return parts


def parse_params(params_str: str) -> list[tuple[str, str | None, str]]:
    params: list[tuple[str, str | None, str]] = []
    for raw in split_top_level(params_str):
        raw = raw.strip()
        default = None
        if "=" in raw:
            raw, default = raw.split("=", 1)
            default = default.strip()
        identifiers = re.findall(r"[A-Za-z_]\w*", raw)
        if identifiers:
            params.append((identifiers[-1], default, raw))
    return params


def parse_literal(tokens: list[str]) -> bool | int | None:
    if len(tokens) == 1:
        token = tokens[0]
        if token == "true":
            return True
        if token == "false":
            return False
        if re.match(r"^-?\d+$", token):
            return int(token)
    return None


def strip_casts(tokens: list[str]) -> list[str]:
    result: list[str] = []
    index = 0
    while index < len(tokens):
        if (
            index + 2 < len(tokens)
            and tokens[index] == "("
            and tokens[index + 1] in CAST_TYPES
            and tokens[index + 2] == ")"
        ):
            index += 3
            continue
        result.append(tokens[index])
        index += 1
    return result


def eval_tokens(tokens: list[str], env: dict[str, object]) -> object | None:
    tokens = strip_casts(tokens)
    pieces: list[str] = []
    for token in tokens:
        if token == "true":
            pieces.append("True")
        elif token == "false":
            pieces.append("False")
        elif token == "&&":
            pieces.append(" and ")
        elif token == "||":
            pieces.append(" or ")
        elif token == "!":
            pieces.append(" not ")
        elif token in (
            "==",
            "!=",
            "<=",
            ">=",
            "<",
            ">",
            "+",
            "-",
            "*",
            "/",
            "%",
            "(",
            ")",
        ) or re.match(r"^\d+$", token):
            pieces.append(token)
        elif re.match(r"^[A-Za-z_]\w*$", token):
            if token in env:
                value = env[token]
                if value is None:
                    return None
                pieces.append(repr(value))
            else:
                return None
        else:
            return None
    try:
        return eval("".join(pieces), {"__builtins__": {}}, {})
    except (SyntaxError, TypeError, ValueError, ZeroDivisionError, NameError):
        return None


@dataclass
class Simulation:
    item_type: int
    state: dict[str, bool]
    steps: int = 0


class Interpreter:
    def __init__(self, lines: list[str], is_food: set[int]):
        self.methods = extract_methods(lines)
        self.is_food = is_food
        self.relevant_helpers = self._find_relevant_helpers()
        self.asts: dict[str, list[tuple[str, list[tuple]]]] = {}
        for name in (
            *DEFAULTS_FUNCTIONS,
            "SetFoodDefaults",
            *sorted(self.relevant_helpers),
        ):
            for params, body in self.methods.get(name, []):
                self.asts.setdefault(name, []).append((params, parse_method_body(body)))

    def _find_relevant_helpers(self) -> set[str]:
        relevant: set[str] = set()
        for name, overloads in self.methods.items():
            if name.startswith("SetDefaults") or name in (
                "SetFoodDefaults",
                "ResetStats",
            ):
                continue
            for _, body in overloads:
                source = "\n".join(body)
                if re.search(r"(?<![\w.])(?:this\.)?(autoReuse|channel)\s*=", source):
                    relevant.add(name)
        changed = True
        excluded = {"ResetStats", "OnCreated", "ChangeItemType", "Prefix", "Clone"}
        while changed:
            changed = False
            for name, overloads in self.methods.items():
                if (
                    name in relevant
                    or name.startswith("SetDefaults")
                    or name in excluded
                ):
                    continue
                for _, body in overloads:
                    source = "\n".join(body)
                    if any(
                        re.search(rf"\b{re.escape(helper)}\s*\(", source)
                        for helper in relevant
                    ):
                        relevant.add(name)
                        changed = True
                        break
        return relevant

    def resolve(self, item_id: int) -> tuple[bool, bool]:
        simulation = Simulation(
            item_type=item_id, state={"autoReuse": False, "channel": False}
        )
        self._run_defaults(simulation, item_id)
        return simulation.state["autoReuse"], simulation.state["channel"]

    def _run_defaults(self, simulation: Simulation, item_type: int) -> None:
        if item_type == 0:
            return
        if item_type in self.is_food:
            self._run_method(simulation, "SetFoodDefaults", {"type": item_type})
            return
        if item_type <= 1000:
            function = "SetDefaults1"
        elif item_type <= 2001:
            function = "SetDefaults2"
        elif item_type <= 3000:
            function = "SetDefaults3"
        elif item_type <= 3989:
            function = "SetDefaults4"
        else:
            function = "SetDefaults5"
        self._run_method(simulation, function, {"type": item_type})

    def _bind_arguments(
        self,
        params: list[tuple[str, str | None, str]],
        arguments: list[list[str]],
        env: dict[str, object],
    ) -> tuple[bool, dict[str, object], int]:
        bound = dict(env)
        positional = 0
        cast_score = 0
        param_names = [name for name, _, _ in params]
        for argument in arguments:
            if (
                len(argument) >= 2
                and re.match(r"^[A-Za-z_]\w*$", argument[0])
                and argument[1] == ":"
            ):
                name = argument[0]
                if name not in param_names:
                    return False, bound, cast_score
                value = eval_tokens(argument[2:], bound)
                if value is None:
                    value = parse_literal(argument[2:])
                bound[name] = value
            else:
                if positional >= len(params):
                    return False, bound, cast_score
                cast = (
                    len(argument) >= 3
                    and argument[0] == "("
                    and argument[1] in CAST_TYPES
                    and argument[2] == ")"
                )
                if cast and argument[1] in params[positional][2]:
                    cast_score += 1
                value = eval_tokens(argument, bound)
                if value is None:
                    value = parse_literal(argument)
                bound[params[positional][0]] = value
                positional += 1
        for name, default, _ in params:
            if name not in bound and default is not None:
                bound[name] = parse_literal([default])
        return True, bound, cast_score

    def _run_method(
        self,
        simulation: Simulation,
        name: str,
        env: dict[str, object],
        arguments: list[list[str]] | None = None,
    ) -> None:
        overloads = self.asts.get(name)
        if not overloads:
            return
        if arguments is None:
            params, body = overloads[-1] if len(overloads) > 1 else overloads[0]
            bound = dict(env)
            for param_name, default, _ in parse_params(params):
                if param_name not in bound and default is not None:
                    bound[param_name] = parse_literal([default])
            self._exec_statements(simulation, body, bound)
            return

        candidates: list[tuple[int, dict[str, object], list[tuple]]] = []
        for params, body in overloads:
            ok, bound, cast_score = self._bind_arguments(
                parse_params(params), arguments, env
            )
            if ok:
                candidates.append((cast_score, bound, body))
        if not candidates:
            params, body = overloads[0]
            ok, bound, _ = self._bind_arguments(parse_params(params), arguments, env)
            candidates.append((0, bound, body))
        # Prefer exact cast matches, then the last compatible overload (avoids
        # the int overload of DefaultToPlaceableTile recursing into itself).
        best_score = max(candidate[0] for candidate in candidates)
        _, bound, body = [
            candidate for candidate in candidates if candidate[0] == best_score
        ][-1]
        self._exec_statements(simulation, body, bound)

    def _exec_statements(
        self, simulation: Simulation, statements: list[tuple], env: dict[str, object]
    ) -> str | None:
        for statement in statements:
            signal = self._exec_statement(simulation, statement, env)
            if signal:
                return signal
        return None

    def _exec_statement(
        self, simulation: Simulation, node: tuple, env: dict[str, object]
    ) -> str | None:
        simulation.steps += 1
        if simulation.steps > 200_000:
            raise RuntimeError("Item.SetDefaults simulation exceeded step budget")
        kind = node[0]
        if kind == "block":
            return self._exec_statements(simulation, node[1], env)
        if kind == "assign":
            _, field, rhs = node
            value = eval_tokens(rhs, env)
            if value is None:
                value = parse_literal(rhs)
            if isinstance(value, bool):
                simulation.state[field] = value
            return None
        if kind == "if":
            _, condition, then_branch, else_branch = node
            result = eval_tokens(condition, env)
            if result is None:
                # Only item variants / Main state guards remain; standard worlds have
                # no active variant and those blocks do not change autoReuse/channel.
                result = False
            if result and then_branch is not None:
                return self._exec_statement(simulation, then_branch, env)
            if not result and else_branch is not None:
                return self._exec_statement(simulation, else_branch, env)
            return None
        if kind == "switch":
            _, expression, sections = node
            value = eval_tokens(expression, env)
            start_index: int | None = None
            default_index: int | None = None
            for index, (label, _) in enumerate(sections):
                if label is None:
                    default_index = index
                    continue
                label_value = parse_literal(label)
                if label_value == value and start_index is None:
                    start_index = index
            if start_index is None:
                start_index = default_index
            if start_index is None:
                return None
            for index in range(start_index, len(sections)):
                signal = self._exec_statements(simulation, sections[index][1], env)
                if signal == "break":
                    return None
                if signal == "return":
                    return "return"
            return None
        if kind == "call":
            _, name, arguments = node
            if name in DEFAULTS_FUNCTIONS:
                values = [eval_tokens(argument, env) for argument in arguments]
                if values and isinstance(values[0], int):
                    self._run_defaults(simulation, values[0])
                elif values and arguments:
                    literal = parse_literal(strip_casts(arguments[0]))
                    if isinstance(literal, int):
                        self._run_defaults(simulation, literal)
                return None
            if name in self.asts:
                self._run_method(simulation, name, env, arguments)
                return None
            return None
        if kind == "return":
            return "return"
        if kind == "break":
            return "break"
        if kind == "continue":
            return "continue"
        return None


def load_is_food() -> set[int]:
    source = ITEM_ID_CS.read_text(encoding="utf-8-sig")
    match = re.search(r"IsFood = Factory\.CreateBoolSet\(([^)]*)\)", source)
    return (
        {int(value) for value in re.findall(r"\d+", match.group(1))} if match else set()
    )


def load_item_names() -> dict[int, str]:
    names: dict[int, str] = {}
    for name, number in re.findall(
        r"public const short (\w+) = (-?\d+);",
        ITEM_ID_CS.read_text(encoding="utf-8-sig"),
    ):
        names[int(number)] = name
    return names


def load_internal_ids() -> dict[int, str]:
    mapping: dict[int, str] = {}
    for name, number in re.findall(
        r'\["([A-Za-z0-9_]+)"\]\s*=\s*(\d+)', ITEM_ART_CS.read_text(encoding="utf-8")
    ):
        mapping.setdefault(int(number), name)
    for name, number in re.findall(
        r'\["([A-Za-z0-9_]+)"\]\s*=\s*"Item_(\d+)"',
        ITEM_ICONS_CS.read_text(encoding="utf-8"),
    ):
        mapping.setdefault(int(number), name)
    return mapping


def main() -> int:
    if not ITEM_CS.exists():
        print(f"Missing vanilla source: {ITEM_CS}", file=sys.stderr)
        return 1
    lines = ITEM_CS.read_text(encoding="utf-8-sig").splitlines()
    interpreter = Interpreter(lines, load_is_food())
    if not interpreter.asts:
        print("No SetDefaultsN functions found in Item.cs", file=sys.stderr)
        return 1

    vanilla_names = load_item_names()
    internal_ids = load_internal_ids()
    auto_reuse: set[str] = set()
    channels: set[str] = set()
    missing_names: list[tuple[int, str]] = []
    for item_id in sorted(vanilla_names):
        if item_id <= 0:
            continue
        wants_auto, wants_channel = interpreter.resolve(item_id)
        if not wants_auto and not wants_channel:
            continue
        internal = internal_ids.get(item_id)
        if internal is None:
            missing_names.append((item_id, vanilla_names[item_id]))
            continue
        if wants_auto:
            auto_reuse.add(internal)
        if wants_channel:
            channels.add(internal)

    if missing_names:
        print(
            "Vanilla flagged items without a project internal ID mapping:",
            file=sys.stderr,
        )
        for item_id, name in missing_names:
            print(f"  {item_id} {name}", file=sys.stderr)
        return 1

    out: list[str] = [
        "// <auto-generated>",
        "// Generated from vanilla 1.4.5.8 Item.cs by scripts/gen_vanilla_auto_reuse.py.",
        "// Do not edit by hand; re-run the script after updating vanilla-source/.",
        "// </auto-generated>",
        "#nullable enable",
        "using System;",
        "using System.Collections.Generic;",
        "",
        "namespace Terraria3D.items;",
        "",
        "/// <summary>",
        "/// Vanilla Item.autoReuse / Item.channel flags keyed by the project's internal item ID.",
        "/// <c>autoReuse</c> items fire/use continuously while the use button is held regardless of",
        "/// Main.SettingsEnabled_AutoReuseAllItems (Player.ItemCheck_AutoReuseLogic).",
        "/// </summary>",
        "public static class VanillaAutoReuse",
        "{",
        "    private static readonly HashSet<string> AutoReuseIds = new(StringComparer.Ordinal)",
        "    {",
    ]
    for internal in sorted(auto_reuse):
        out.append(f'        "{internal}",')
    out.extend(
        [
            "    };",
            "",
            "    private static readonly HashSet<string> ChannelIds = new(StringComparer.Ordinal)",
            "    {",
        ]
    )
    for internal in sorted(channels):
        out.append(f'        "{internal}",')
    out.extend(
        [
            "    };",
            "",
            "    /// <summary>Vanilla Item.autoReuse for the item (false for unknown / custom items).</summary>",
            "    public static bool HasAutoReuse(string? itemId) =>",
            "        !string.IsNullOrEmpty(itemId) && AutoReuseIds.Contains(itemId);",
            "",
            "    /// <summary>Vanilla Item.channel for the item.</summary>",
            "    public static bool IsChannelItem(string? itemId) =>",
            "        !string.IsNullOrEmpty(itemId) && ChannelIds.Contains(itemId);",
            "",
            "    public static int AutoReuseCount => AutoReuseIds.Count;",
            "    public static int ChannelCount => ChannelIds.Count;",
            "}",
            "",
        ]
    )
    OUTPUT.write_text("\n".join(out), encoding="utf-8")
    print(
        f"Wrote {OUTPUT.relative_to(ROOT)}: {len(auto_reuse)} autoReuse items, {len(channels)} channel items"
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
