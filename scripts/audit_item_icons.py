"""Offline audit for runtime item icon textures and numeric mappings.

Reads the decompiled Terraria 1.4.6.2 ``ItemID.cs`` and local
``vanilla-resource/Images`` reference directory; runtime code never loads
``vanilla-resource``. The audit verifies:

* Every vanilla item ID 1..6195 has ``resources/images/Item_<id>.png``.
* Non-``TextureCopyLoad`` sprites are byte-identical to vanilla-resource.
* ``TextureCopyLoad`` sprites (fake/duplicate chest items, including 5708) are
  byte-identical to their resolved copy target, matching vanilla loading.
* Numeric icon mappings in ItemArt/ItemIcons point at the vanilla item that
  owns the mapped name (with the known LeatherWhip -> BlandWhip alias).

Run with ``--sync`` to copy missing runtime sprites from vanilla-resource
before auditing. After syncing, run ``python specified_godot.py import``.
"""

from __future__ import annotations

import argparse
import re
import shutil
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
ITEM_ID_SOURCE = (
    ROOT / "vanilla-source" / "decompiled" / "Terraria" / "ID" / "ItemID.cs"
)
VANILLA_IMAGES = ROOT / "vanilla-resource" / "Images"
RUNTIME_IMAGES = ROOT / "resources" / "images"
ITEM_ART = ROOT / "src" / "items" / "ItemArt.cs"
ITEM_ICONS = ROOT / "src" / "items" / "ItemIcons.cs"

# ItemID.BlandWhip (4672) is exposed as "Leather Whip" in-game.
MAPPING_ALIASES = {"LeatherWhip": 4672}


def parse_item_ids(source: str) -> tuple[dict[int, str], dict[str, int]]:
    pairs = [
        (int(match.group(2)), match.group(1))
        for match in re.finditer(r"public const short (\w+) = (\d+);", source)
    ]
    return dict(pairs), {name.lower(): item_id for item_id, name in pairs}


def parse_copy_targets(source: str) -> dict[int, int]:
    match = re.search(r"TextureCopyLoad = Factory\.CreateIntSet\((.*?)\);", source)
    if not match:
        raise SystemExit("ItemID.TextureCopyLoad not found")
    values = [int(value) for value in match.group(1).split(",")]
    return {values[i]: values[i + 1] for i in range(1, len(values), 2)}


def resolve_copy_target(item_id: int, copies: dict[int, int]) -> int:
    seen: set[int] = set()
    while item_id in copies and item_id not in seen:
        seen.add(item_id)
        item_id = copies[item_id]
    return item_id


def parse_icon_mappings() -> dict[str, int]:
    mappings: dict[str, int] = {}
    art = ITEM_ART.read_text(encoding="utf-8")
    for match in re.finditer(r'\["([^"]+)"\]\s*=\s*(\d+)', art):
        mappings[match.group(1)] = int(match.group(2))
    icons = ITEM_ICONS.read_text(encoding="utf-8")
    for match in re.finditer(r'\["([^"]+)"\]\s*=\s*"Item_(\d+)"', icons):
        mappings[match.group(1)] = int(match.group(2))
    return mappings


def sync_missing(ids: dict[int, str], copies: dict[int, int]) -> int:
    copied = 0
    for item_id in sorted(ids):
        if item_id <= 0:
            continue
        runtime = RUNTIME_IMAGES / f"Item_{item_id}.png"
        if runtime.exists():
            continue
        target = resolve_copy_target(item_id, copies)
        source = RUNTIME_IMAGES / f"Item_{target}.png"
        if not source.exists():
            source = VANILLA_IMAGES / f"Item_{target}.png"
        if not source.exists():
            raise SystemExit(
                f"Cannot restore Item_{item_id}.png: target {target} missing"
            )
        runtime.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(source, runtime)
        copied += 1
    return copied


def audit() -> list[str]:
    errors: list[str] = []
    source = ITEM_ID_SOURCE.read_text(encoding="utf-8")
    ids, _ = parse_item_ids(source)
    copies = parse_copy_targets(source)
    max_id = max(ids)

    runtime_files = {path.name: path for path in RUNTIME_IMAGES.glob("Item_*.png")}
    for item_id in range(1, max_id + 1):
        name = f"Item_{item_id}.png"
        runtime = runtime_files.get(name)
        if runtime is None:
            errors.append(f"missing runtime sprite {name}")
            continue
        if item_id in copies:
            target = resolve_copy_target(item_id, copies)
            target_path = runtime_files.get(f"Item_{target}.png")
            if target_path is None:
                errors.append(f"{name}: copy target Item_{target}.png missing")
            elif runtime.read_bytes() != target_path.read_bytes():
                errors.append(
                    f"{name}: bytes differ from TextureCopyLoad target Item_{target}.png"
                )
            continue
        vanilla = VANILLA_IMAGES / name
        if not vanilla.exists():
            errors.append(
                f"{name}: no vanilla-resource source and not in TextureCopyLoad"
            )
        elif runtime.read_bytes() != vanilla.read_bytes():
            errors.append(f"{name}: bytes differ from vanilla-resource")

    expected_names = {f"Item_{item_id}.png" for item_id in range(1, max_id + 1)}
    for extra in sorted(set(runtime_files) - expected_names):
        errors.append(f"unexpected runtime sprite {extra}")

    vanilla_names = {path.name for path in VANILLA_IMAGES.glob("Item_*.png")}
    extra_vs_vanilla = set(runtime_files) - vanilla_names
    expected_copy_names = {f"Item_{item_id}.png" for item_id in copies}
    unexpected = extra_vs_vanilla - expected_copy_names
    if unexpected:
        errors.append(
            f"runtime sprites without vanilla-resource source: {sorted(unexpected)}"
        )

    for key, icon_id in sorted(parse_icon_mappings().items()):
        if icon_id not in ids:
            errors.append(f"icon mapping {key} points to unknown Item_{icon_id}")
            continue
        if key == "PlanterasBulb":
            continue
        expected = ids[icon_id].lower()
        if key.lower() != expected and MAPPING_ALIASES.get(key) != icon_id:
            errors.append(
                f"icon mapping {key} -> Item_{icon_id} ({ids[icon_id]}) does not match name"
            )
        if not (RUNTIME_IMAGES / f"Item_{icon_id}.png").exists():
            errors.append(
                f"icon mapping {key} -> Item_{icon_id}.png missing from runtime images"
            )

    return errors


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "--sync", action="store_true", help="copy missing runtime sprites first"
    )
    args = parser.parse_args()

    source = ITEM_ID_SOURCE.read_text(encoding="utf-8")
    ids, _ = parse_item_ids(source)
    copies = parse_copy_targets(source)
    if args.sync:
        copied = sync_missing(ids, copies)
        print(
            f"Restored {copied} missing runtime item sprite(s). Run `python specified_godot.py import`."
        )

    errors = audit()
    if errors:
        for error in errors:
            print(f"ERROR: {error}", file=sys.stderr)
        print(f"Item icon audit failed with {len(errors)} error(s).", file=sys.stderr)
        return 1
    print(
        f"Item icon audit passed: {max(ids)} canonical sprites ({len(copies)} TextureCopyLoad copies)."
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
