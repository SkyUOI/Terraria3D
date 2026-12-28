#!/usr/bin/env python3
"""Generate ``src/items/VanillaToolStats.cs`` from vanilla 1.4.8.5 Item.cs.

Reads the local (gitignored) ``vanilla-source`` decompilation as an offline
authoring input, extracts ``pick`` / ``axe`` / ``hammer`` / ``useTime`` /
``useAnimation`` / ``tileBoost`` for every item that has a tool power, maps the
numeric ItemID to the project's internal item ID through the icon tables, and
writes a deterministic C# lookup table.

Usage:
    python scripts/gen_vanilla_tool_stats.py
"""

from __future__ import annotations

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
ITEM_CS = ROOT / "vanilla-source" / "decompiled" / "Terraria" / "Item.cs"
ITEM_ID_CS = ROOT / "vanilla-source" / "decompiled" / "Terraria" / "ID" / "ItemID.cs"
ITEM_ART_CS = ROOT / "src" / "items" / "ItemArt.cs"
ITEM_ICONS_CS = ROOT / "src" / "items" / "ItemIcons.cs"
OUTPUT = ROOT / "src" / "items" / "VanillaToolStats.cs"

FIELDS = ("pick", "axe", "hammer", "useTime", "useAnimation", "tileBoost")


def parse_functions(lines: list[str]) -> dict[str, tuple[int, int]]:
    """Locate SetDefaultsN function bodies as [start, end) line ranges."""
    functions: dict[str, tuple[int, int]] = {}
    for i, line in enumerate(lines):
        match = re.match(r"\t(?:private|public) void (SetDefaults\d*)\(int type\)", line)
        if not match:
            continue
        start = i + 1
        end = start
        while end < len(lines) and lines[end] != "\t}":
            end += 1
        functions[match.group(1)] = (start, end)
    return functions


def parse_case(lines: list[str], start: int, end: int, item_id: int) -> list[str]:
    """Return the bodies of ``case item_id:`` blocks inside a SetDefaults range.

    Consecutive stacked labels (``case 3522: case 3523: ...``) share the body
    that follows the final label, matching C# switch fall-through semantics.
    """
    bodies: list[str] = []
    i = start
    while i < end:
        match = re.match(r"^(\t+)case (\d+):\s*$", lines[i])
        if not match:
            i += 1
            continue
        indent = len(match.group(1))
        labels: list[int] = []
        j = i
        while j < end:
            label = re.match(r"^(\t+)case (\d+):\s*$", lines[j])
            if not label or len(label.group(1)) != indent:
                break
            labels.append(int(label.group(2)))
            j += 1
        body: list[str] = []
        k = j
        while k < end:
            line = lines[k]
            label = re.match(r"^(\t*)(case \d+:|default:)", line)
            if label and len(label.group(1)) <= indent:
                break
            if line.startswith("\t" * (indent - 1) + "}"):
                break
            body.append(line)
            k += 1
        if item_id in labels:
            bodies.append("\n".join(body))
        i = k if k > i else i + 1
    return bodies


def parse_item_stats(lines: list[str], functions: dict[str, tuple[int, int]], item_id: int, seen: set[int] | None = None) -> dict[str, int]:
    if seen is None:
        seen = set()
    if item_id in seen:
        return {}
    seen.add(item_id)
    values: dict[str, int] = {}
    for fn, (start, end) in functions.items():
        for body in parse_case(lines, start, end, item_id):
            for call in re.finditer(r"\b(SetDefaults\d*)\((\d+)\);", body):
                values.update(parse_item_stats(lines, functions, int(call.group(2)), seen))
            for assign in re.finditer(
                r"(?<![\w.])(?:this\.)?(pick|axe|hammer|useTime|useAnimation|tileBoost)\s*(\+=|-=|\*=|/=|=)\s*([^;]+);",
                body,
            ):
                field, op, raw = assign.group(1), assign.group(2), assign.group(3).strip()
                try:
                    value = int(eval(raw, {"__builtins__": {}}, {}))  # noqa: S307 - literal integer expressions only
                except Exception:
                    continue
                if op == "=":
                    values[field] = value
                elif op == "+=":
                    values[field] = values.get(field, 0) + value
                elif op == "-=":
                    values[field] = values.get(field, 0) - value
                elif op == "*=":
                    values[field] = values.get(field, 1) * value
                elif op == "/=":
                    values[field] = values.get(field, 1) // value
    return values


def load_item_names() -> dict[int, str]:
    names: dict[int, str] = {}
    item_id_src = ITEM_ID_CS.read_text(encoding="utf-8-sig")
    for name, number in re.findall(r"public const short (\w+) = (\d+);", item_id_src):
        names[int(number)] = name
    return names


def load_internal_ids() -> dict[int, str]:
    mapping: dict[int, str] = {}
    art = ITEM_ART_CS.read_text(encoding="utf-8")
    for name, number in re.findall(r'\["([A-Za-z0-9_]+)"\]\s*=\s*(\d+)', art):
        mapping.setdefault(int(number), name)
    icons = ITEM_ICONS_CS.read_text(encoding="utf-8")
    for name, number in re.findall(r'\["([A-Za-z0-9_]+)"\]\s*=\s*"Item_(\d+)"', icons):
        mapping.setdefault(int(number), name)
    return mapping


def main() -> int:
    if not ITEM_CS.exists():
        print(f"Missing vanilla source: {ITEM_CS}", file=sys.stderr)
        return 1
    lines = ITEM_CS.read_text(encoding="utf-8-sig").splitlines()
    functions = parse_functions(lines)
    if not functions:
        print("No SetDefaultsN functions found in Item.cs", file=sys.stderr)
        return 1

    vanilla_names = load_item_names()
    internal_ids = load_internal_ids()
    tools: dict[str, dict[str, int]] = {}
    missing_names: list[tuple[int, str]] = []
    for item_id in sorted(vanilla_names):
        stats = parse_item_stats(lines, functions, item_id)
        if not any(stats.get(field, 0) > 0 for field in ("pick", "axe", "hammer")):
            continue
        internal = internal_ids.get(item_id)
        if internal is None:
            missing_names.append((item_id, vanilla_names[item_id]))
            continue
        tools[internal] = {
            "pick": stats.get("pick", 0),
            "axe": stats.get("axe", 0),
            "hammer": stats.get("hammer", 0),
            "useTime": stats.get("useTime", 0),
            "useAnimation": stats.get("useAnimation", 0),
            "tileBoost": stats.get("tileBoost", 0),
        }

    if missing_names:
        print("Vanilla tools without a project internal ID mapping:", file=sys.stderr)
        for item_id, name in missing_names:
            print(f"  {item_id} {name}", file=sys.stderr)
        return 1

    out: list[str] = [
        "// <auto-generated>",
        "// Generated from vanilla 1.4.8.5 Item.cs by scripts/gen_vanilla_tool_stats.py.",
        "// Do not edit by hand; re-run the script after updating vanilla-source/.",
        "// </auto-generated>",
        "#nullable enable",
        "using System;",
        "using System.Collections.Generic;",
        "",
        "namespace Terraria3D.items;",
        "",
        "/// <summary>Vanilla Item pick/axe/hammer powers plus tool timing fields.</summary>",
        "public readonly record struct ToolStats(",
        "    int Pick,",
        "    int Axe,",
        "    int Hammer,",
        "    int UseTime,",
        "    int UseAnimation,",
        "    int TileBoost)",
        "{",
        "    public static readonly ToolStats None = new(0, 0, 0, 20, 20, 0);",
        "    public bool IsMiningTool => Pick > 0 || Axe > 0 || Hammer > 0;",
        "}",
        "",
        "/// <summary>Lookup table for vanilla 1.4.8.5 tool powers (Item.cs SetDefaults).</summary>",
        "public static class VanillaToolStats",
        "{",
        "    private static readonly Dictionary<string, ToolStats> Table = new(StringComparer.Ordinal)",
        "    {",
    ]
    for internal in sorted(tools):
        s = tools[internal]
        out.append(
            f'        ["{internal}"] = new ToolStats(Pick: {s["pick"]}, Axe: {s["axe"]}, Hammer: {s["hammer"]}, '
            f'UseTime: {s["useTime"]}, UseAnimation: {s["useAnimation"]}, TileBoost: {s["tileBoost"]}),'
        )
    out.extend(
        [
            "    };",
            "",
            "    public static bool TryGet(string? itemId, out ToolStats stats)",
            "    {",
            "        if (!string.IsNullOrEmpty(itemId) && Table.TryGetValue(itemId, out stats))",
            "            return true;",
            "        stats = ToolStats.None;",
            "        return false;",
            "    }",
            "",
            "    public static ToolStats Get(string? itemId) =>",
            "        !string.IsNullOrEmpty(itemId) && Table.TryGetValue(itemId, out ToolStats stats)",
            "            ? stats",
            "            : ToolStats.None;",
            "",
            "    public static IReadOnlyCollection<string> AllIds => Table.Keys;",
            "",
            "    public static int Count => Table.Count;",
            "}",
            "",
        ]
    )
    OUTPUT.write_text("\n".join(out), encoding="utf-8")
    print(f"Wrote {OUTPUT.relative_to(ROOT)} with {len(tools)} vanilla tools")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
