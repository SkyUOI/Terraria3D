#!/usr/bin/env python3
"""Update tool stats in resources/data/vanilla/items.json from vanilla 1.4.6.2 Item.cs.

Reads the local (gitignored) ``vanilla-source`` decompilation as an offline
authoring input, extracts ``pick`` / ``axe`` / ``hammer`` / ``useTime`` /
``useAnimation`` / ``tileBoost`` for every item that has a tool power, and maps
the numeric ItemID to the project's internal item ID through
``resources/data/vanilla/items.json``.

Usage:
    python scripts/gen_vanilla_tool_stats.py
"""

from __future__ import annotations

import json
import re
import sys
from pathlib import Path

try:
    from gen_vanilla_use_sounds import serialize_items_pack
except (
    ImportError
):  # pragma: no cover - when imported as scripts.gen_vanilla_tool_stats
    from scripts.gen_vanilla_use_sounds import serialize_items_pack

ROOT = Path(__file__).resolve().parents[1]
ITEM_CS = ROOT / "vanilla-source" / "decompiled" / "Terraria" / "Item.cs"
ITEM_ID_CS = ROOT / "vanilla-source" / "decompiled" / "Terraria" / "ID" / "ItemID.cs"
ITEMS_JSON = ROOT / "resources/data/vanilla/items.json"

FIELDS = ("pick", "axe", "hammer", "useTime", "useAnimation", "tileBoost")


def parse_functions(lines: list[str]) -> dict[str, tuple[int, int]]:
    """Locate SetDefaultsN function bodies as [start, end) line ranges."""
    functions: dict[str, tuple[int, int]] = {}
    for i, line in enumerate(lines):
        match = re.match(
            r"\t(?:private|public) void (SetDefaults\d*)\(int type\)", line
        )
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


def parse_item_stats(
    lines: list[str],
    functions: dict[str, tuple[int, int]],
    item_id: int,
    seen: set[int] | None = None,
) -> dict[str, int]:
    if seen is None:
        seen = set()
    if item_id in seen:
        return {}
    seen.add(item_id)
    values: dict[str, int] = {}
    for fn, (start, end) in functions.items():
        for body in parse_case(lines, start, end, item_id):
            for call in re.finditer(r"\b(SetDefaults\d*)\((\d+)\);", body):
                values.update(
                    parse_item_stats(lines, functions, int(call.group(2)), seen)
                )
            for assign in re.finditer(
                r"(?<![\w.])(?:this\.)?(pick|axe|hammer|useTime|useAnimation|tileBoost)\s*(\+=|-=|\*=|/=|=)\s*([^;]+);",
                body,
            ):
                field, op, raw = (
                    assign.group(1),
                    assign.group(2),
                    assign.group(3).strip(),
                )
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
    items = json.loads(ITEMS_JSON.read_text(encoding="utf-8"))["items"]
    mapping: dict[int, str] = {}
    for name, entry in items.items():
        m = re.fullmatch(r"Item_(\d+)", entry.get("icon", ""))
        if m:
            mapping.setdefault(int(m.group(1)), name)
    return mapping


def update_items_pack(
    tools: dict[str, dict[str, int]],
    placement_tile_boosts: dict[str, int],
) -> bool:
    data = json.loads(ITEMS_JSON.read_text(encoding="utf-8"))
    items: dict[str, dict] = data["items"]
    current_tools = {k: v["tool"] for k, v in items.items() if "tool" in v}
    desired_tools = {
        name: {field: stats[field] for field in FIELDS if stats[field] != 0}
        for name, stats in tools.items()
    }
    current_boosts = {k: v["tileBoost"] for k, v in items.items() if "tileBoost" in v}
    if current_tools == desired_tools and current_boosts == placement_tile_boosts:
        return False
    for name, entry in items.items():
        if name in desired_tools:
            entry["tool"] = desired_tools[name]
        else:
            entry.pop("tool", None)
        if name in placement_tile_boosts:
            entry["tileBoost"] = placement_tile_boosts[name]
        else:
            entry.pop("tileBoost", None)
    ITEMS_JSON.write_text(serialize_items_pack(data), encoding="utf-8")
    return True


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
    placement_tile_boosts: dict[str, int] = {}
    missing_names: list[tuple[int, str]] = []
    for item_id in sorted(vanilla_names):
        stats = parse_item_stats(lines, functions, item_id)
        has_tool_power = any(
            stats.get(field, 0) > 0 for field in ("pick", "axe", "hammer")
        )
        tile_boost = stats.get("tileBoost", 0)
        if not has_tool_power and tile_boost == 0:
            continue
        internal = internal_ids.get(item_id)
        if internal is None:
            missing_names.append((item_id, vanilla_names[item_id]))
            continue
        if has_tool_power:
            tools[internal] = {
                "pick": stats.get("pick", 0),
                "axe": stats.get("axe", 0),
                "hammer": stats.get("hammer", 0),
                "useTime": stats.get("useTime", 0),
                "useAnimation": stats.get("useAnimation", 0),
                "tileBoost": tile_boost,
            }
        elif tile_boost != 0:
            placement_tile_boosts[internal] = tile_boost

    if missing_names:
        print(
            "Vanilla tools/tileBoost items without a project internal ID mapping:",
            file=sys.stderr,
        )
        for item_id, name in missing_names:
            print(f"  {item_id} {name}", file=sys.stderr)
        return 1

    changed = update_items_pack(tools, placement_tile_boosts)
    print(
        f"{'Updated' if changed else 'Unchanged'} {ITEMS_JSON.relative_to(ROOT)}: "
        f"{len(tools)} vanilla tool items, {len(placement_tile_boosts)} tileBoost items"
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
