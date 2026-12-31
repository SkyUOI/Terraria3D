#!/usr/bin/env python3
"""Update weapon/ammo/tool combat stats in resources/data/vanilla/items.json.

Reads the local (gitignored) vanilla 1.4.6.2 ``Item.cs`` decompilation, simulates
``Item.SetDefaults`` with the shared statement interpreter, and writes each
Weapon/Tool/Ammo entry's ``damage``, ``critBonus`` and ``knockBack`` fields from
the authoritative source values. Numeric ItemIDs are mapped through each entry's
``Item_N`` icon ID.

Usage:
    python scripts/gen_vanilla_combat_stats.py
"""

from __future__ import annotations

import json
import re
import sys

try:
    from gen_vanilla_auto_reuse import (
        ITEM_CS,
        ITEMS_JSON,
        Interpreter,
        load_is_food,
    )
    from gen_vanilla_use_sounds import serialize_items_pack
except (
    ImportError
):  # pragma: no cover - when imported as scripts.gen_vanilla_combat_stats
    from scripts.gen_vanilla_auto_reuse import (
        ITEM_CS,
        ITEMS_JSON,
        Interpreter,
        load_is_food,
    )
    from scripts.gen_vanilla_use_sounds import serialize_items_pack

TARGET_CATEGORIES = {"Weapon", "Tool", "Ammo"}
ICON_RE = re.compile(r"Item_(\d+)")


def main() -> int:
    if not ITEM_CS.exists():
        print(f"Missing vanilla source: {ITEM_CS}", file=sys.stderr)
        return 1
    lines = ITEM_CS.read_text(encoding="utf-8-sig").splitlines()
    interpreter = Interpreter(lines, load_is_food())
    data = json.loads(ITEMS_JSON.read_text(encoding="utf-8"))
    items: dict[str, dict] = data["items"]

    changed_entries: list[str] = []
    unresolved: list[tuple[str, str]] = []
    for name, entry in sorted(items.items()):
        category = entry.get("category")
        has_combat_field = "damage" in entry or "critBonus" in entry
        if category not in TARGET_CATEGORIES and not has_combat_field:
            continue
        icon = ICON_RE.fullmatch(str(entry.get("icon", "")))
        if not icon:
            continue
        item_id = int(icon.group(1))
        stats = interpreter.resolve_stats(item_id)
        damage = stats.get("damage", -1)
        if not isinstance(damage, (int, float)) or damage < 0:
            if category in TARGET_CATEGORIES and entry.get("damage") is not None:
                unresolved.append((name, f"Item_{item_id}"))
                entry.pop("damage", None)
                changed_entries.append(name)
            continue
        vanilla_damage = round(damage)
        vanilla_crit = int(stats.get("crit", 0) or 0)
        raw_knockback = float(stats.get("knockBack", 0.0) or 0.0)
        vanilla_knockback = (
            int(raw_knockback)
            if raw_knockback.is_integer()
            else round(raw_knockback, 4)
        )
        before = dict(entry)
        if vanilla_damage > 0:
            entry["damage"] = vanilla_damage
        else:
            entry.pop("damage", None)
        if vanilla_crit != 0:
            entry["critBonus"] = vanilla_crit
        else:
            entry.pop("critBonus", None)
        if vanilla_knockback:
            if "knockBack" not in entry:
                rebuilt: dict[str, object] = {}
                inserted = False
                for key, value in entry.items():
                    if key == "icon" and not inserted:
                        rebuilt["knockBack"] = vanilla_knockback
                        inserted = True
                    rebuilt[key] = value
                if not inserted:
                    rebuilt["knockBack"] = vanilla_knockback
                entry.clear()
                entry.update(rebuilt)
            else:
                entry["knockBack"] = vanilla_knockback
        else:
            entry.pop("knockBack", None)
        if entry != before:
            changed_entries.append(name)

    if unresolved:
        print(f"Unresolved item stats ({len(unresolved)}):", file=sys.stderr)
        for name, icon in unresolved[:20]:
            print(f"  {name} ({icon})", file=sys.stderr)

    if changed_entries:
        ITEMS_JSON.write_text(serialize_items_pack(data), encoding="utf-8")
        print(
            f"Updated {ITEMS_JSON.relative_to(ITEMS_JSON.parents[3])}: "
            f"{len(changed_entries)} combat entries changed"
        )
        for name in changed_entries:
            print(f"  {name}")
    else:
        print("Unchanged: combat stats already match vanilla Item.cs")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
