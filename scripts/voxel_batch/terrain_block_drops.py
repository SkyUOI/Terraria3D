"""Build native Godot .res drop models for terrain blocks, platforms, and remaining unmodeled items."""

from __future__ import annotations

import argparse
import json
import re
import shutil
import subprocess
from pathlib import Path

from PIL import Image

if __package__:
    from .catalog_sculptor import sculpt_item
    from .platforms import frame as platform_frame
    from .platforms import sculpt as sculpt_platform
    from .statues import join_diagonals
    from .topology import bridge
else:
    from catalog_sculptor import sculpt_item
    from platforms import frame as platform_frame
    from platforms import sculpt as sculpt_platform
    from statues import join_diagonals
    from topology import bridge

ROOT = Path(__file__).resolve().parents[2]
IMG = ROOT / "vanilla-resource/Images"
OUT = ROOT / ".godot/terrain-block-drops-study"
GODOT_BIN = ROOT / "specified_godot/bin/godot.linuxbsd.editor.x86_64.mono"

NON_CUBE_BLOCK_ITEMS = frozenset(
    {
        "Hellstone",
        "Meteorite",
        "Obsidian",
        "Wood",
        "Cactus",
        "Cobweb",
        "DontStarveShaderItem",
        "Rope",
        "Chain",
        "VineRope",
        "SilkRope",
        "WebRope",
        "SillyStreamerBlue",
        "SillyStreamerGreen",
        "SillyStreamerPink",
        "MinecartTrack",
        "PressureTrack",
        "BoosterTrack",
    }
)

REMAINING_ITEMS: list[tuple[str, str]] = [
    ("WoodenDoor", "block_cube"),
    ("WoodenTable", "block_cube"),
    ("Furnace", "block_cube"),
    ("WoodenChair", "block_cube"),
    ("IronAnvil", "block_cube"),
    ("WorkBench", "block_cube"),
    ("AdamantiteForge", "block_cube"),
    ("MythrilAnvil", "block_cube"),
    ("OrichalcumAnvil", "block_cube"),
    ("TitaniumForge", "block_cube"),
    ("LunarCraftingStation", "block_cube"),
    ("TeleportationPylonDesert", "vessel_bottle"),
    ("TeleportationPylonHallow", "vessel_bottle"),
    ("TeleportationPylonJungle", "vessel_bottle"),
    ("TeleportationPylonPurity", "vessel_bottle"),
    ("TeleportationPylonSnow", "vessel_bottle"),
    ("TeleportationPylonUnderground", "vessel_bottle"),
    ("PlanterasBulb", "organic_round"),
]


def _load_items_meta() -> dict[str, dict]:
    return json.loads((ROOT / "resources/data/vanilla/items.json").read_text())["items"]


def _parse_block_mappings() -> tuple[
    dict[str, str], dict[str, tuple[int, str]], dict[str, tuple[int, str]]
]:
    blocks_cs = (ROOT / "src/Blocks.cs").read_text()
    m_item = re.search(
        r"public static string\? BlockIdFromItem\(string itemId\) => itemId switch\s*\{(.*?)\n\s*\};",
        blocks_cs,
        re.S,
    )
    if not m_item:
        raise RuntimeError("Could not parse BlockIdFromItem in src/Blocks.cs")
    bifi = dict(re.findall(r'"([^"]+)"\s*=>\s*"([^"]+)"', m_item.group(1)))
    bifi["IceBlock"] = "Ice"

    bp_cs = (ROOT / "src/BlockPalette.cs").read_text()
    plat_rows: dict[str, tuple[int, str]] = {
        "WoodPlatform": (0, "c48852"),
        "GoldenPlatform": (31, "e2b94c"),
    }
    for sec_name in ("TerrainPlatformRows", "RemainingPlatformRows"):
        sm = re.search(rf"{sec_name}\s*=\s*\[(.*?)\];", bp_cs, re.S)
        if sm:
            for m in re.finditer(
                r'\(\s*"(\w+)"\s*,\s*(\d+)\s*,\s*"([0-9a-fA-F]{6})"', sm.group(1)
            ):
                plat_rows[m.group(1)] = (int(m.group(2)), m.group(3))

    cube_rows: dict[str, tuple[int, str]] = {}
    for m in re.finditer(r'\(\s*"(\w+)"\s*,\s*(\d+)\s*,\s*"([0-9a-fA-F]{6})"', bp_cs):
        bid, tid, col = m.group(1), int(m.group(2)), m.group(3)
        if bid not in plat_rows:
            cube_rows.setdefault(bid, (tid, col))

    return bifi, cube_rows, plat_rows


def cube_candidates() -> list[tuple[str, str, int, str, str]]:
    items_meta = _load_items_meta()
    bifi, cube_rows, plat_rows = _parse_block_mappings()
    out: list[tuple[str, str, int, str, str]] = []
    for item_id, block_id in sorted(bifi.items()):
        if item_id.endswith("Ore") or item_id in NON_CUBE_BLOCK_ITEMS:
            continue
        if block_id in plat_rows:
            continue
        if block_id not in cube_rows:
            raise RuntimeError(
                f"Block {block_id} (item {item_id}) not found in BlockPalette.cs"
            )
        tile_id, fallback_hex = cube_rows[block_id]
        icon_name = items_meta[item_id]["icon"]
        out.append((item_id, block_id, tile_id, fallback_hex, icon_name))
    return out


def platform_candidates() -> list[tuple[str, str, int, str, str]]:
    items_meta = _load_items_meta()
    bifi, _cube_rows, plat_rows = _parse_block_mappings()
    out: list[tuple[str, str, int, str, str]] = []
    for item_id, block_id in sorted(bifi.items()):
        if block_id not in plat_rows:
            continue
        source_row, fallback_hex = plat_rows[block_id]
        icon_name = items_meta[item_id]["icon"]
        out.append((item_id, block_id, source_row, fallback_hex, icon_name))
    return out


def remaining_item_candidates() -> list[tuple[str, str, str]]:
    items_meta = _load_items_meta()
    out: list[tuple[str, str, str]] = []
    for item_id, archetype in REMAINING_ITEMS:
        icon_name = items_meta[item_id]["icon"]
        out.append((item_id, icon_name, archetype))
    return out


def sample_tile_8x8(block_id: str, tile_id: int, fallback_hex: str) -> list[list[str]]:
    path = IMG / f"Tiles_{tile_id}.png"
    with Image.open(path) as raw:
        im = raw.convert("RGBA")
    # Match BlockPalette.FillEchoAtlasRows: EchoBlock visible frame sits at (9, 3).
    x0, y0 = (9 * 18, 3 * 18) if block_id == "EchoBlock" else (18, 18)
    fb = fallback_hex.lstrip("#").lower()
    grid: list[list[str]] = []
    for y in range(8):
        row: list[str] = []
        for x in range(8):
            r, g, b, a = im.getpixel((x0 + x * 2, y0 + y * 2))
            if a < 128:
                row.append(fb)
            else:
                row.append(f"{r:02x}{g:02x}{b:02x}")
        grid.append(row)
    return grid


def build_platform_cells(source_row: int) -> tuple[list, int]:
    q = platform_frame(source_row)
    cells = sculpt_platform(q)
    volume, _levels = join_diagonals(cells, q.height)
    final_cells = bridge(volume)[0]
    return final_cells, q.width


def _stitch_planteras_bulb() -> Image.Image:
    with Image.open(IMG / "Tiles_238.png") as raw:
        sheet = raw.convert("RGBA")
    stitched = Image.new("RGBA", (32, 32), (0, 0, 0, 0))
    for tx in range(2):
        for ty in range(2):
            part = sheet.crop((tx * 18, ty * 18, tx * 18 + 16, ty * 18 + 16))
            stitched.paste(part, (tx * 16, ty * 16))
    return stitched


def _load_remaining_sprite(
    item_id: str, icon_name: str
) -> tuple[Image.Image, Image.Image]:
    if item_id == "PlanterasBulb":
        icon_img = _stitch_planteras_bulb()
    else:
        with Image.open(IMG / f"{icon_name}.png") as raw:
            icon_img = raw.convert("RGBA")
    bbox = icon_img.getbbox()
    if not bbox:
        raise ValueError(f"Empty sprite for {item_id}")
    l, u, r, b = bbox
    bounds = (l // 2 * 2, u // 2 * 2, (r + 1) // 2 * 2, (b + 1) // 2 * 2)
    cropped = icon_img.crop(bounds)
    w = max(1, cropped.width // 2)
    h = max(1, cropped.height // 2)
    q = cropped.resize((w, h), Image.Resampling.NEAREST)
    return q, icon_img


def build_remaining_item_cells(
    item_id: str, icon_name: str, archetype: str
) -> tuple[list, int, Image.Image]:
    q, icon_img = _load_remaining_sprite(item_id, icon_name)
    cells = sculpt_item(q, archetype)
    final_cells = bridge(cells)[0]
    depths = {c[1] for c in final_cells}
    if not final_cells or len(depths) < 2:
        raise ValueError(f"Invalid sculpted mesh for {item_id}: depths={len(depths)}")
    return final_cells, q.width, icon_img


def build(install: bool = False) -> int:
    OUT.mkdir(parents=True, exist_ok=True)
    manifest: dict[str, dict] = {}

    cubes = cube_candidates()
    for item_id, block_id, tile_id, fallback_hex, icon_name in cubes:
        icon_file = f"icon_{item_id}.png"
        shutil.copy(IMG / f"{icon_name}.png", OUT / icon_file)
        manifest[item_id] = {
            "kind": "cube",
            "icon": icon_file,
            "grid": sample_tile_8x8(block_id, tile_id, fallback_hex),
        }

    plats = platform_candidates()
    for item_id, _block_id, source_row, _fallback_hex, icon_name in plats:
        icon_file = f"icon_{item_id}.png"
        shutil.copy(IMG / f"{icon_name}.png", OUT / icon_file)
        cells, width = build_platform_cells(source_row)
        manifest[item_id] = {
            "kind": "platform",
            "icon": icon_file,
            "width": width,
            "cells": cells,
        }

    rem = remaining_item_candidates()
    for item_id, icon_name, archetype in rem:
        icon_file = f"icon_{item_id}.png"
        cells, width, icon_img = build_remaining_item_cells(
            item_id, icon_name, archetype
        )
        icon_img.save(OUT / icon_file)
        manifest[item_id] = {
            "kind": "item",
            "icon": icon_file,
            "width": width,
            "cells": cells,
        }

    (OUT / "manifest.json").write_text(json.dumps(manifest))
    shutil.copy(
        ROOT / "scripts/voxel_batch/pack_terrain_block_drops.gd.txt",
        OUT / "pack_terrain_block_drops.gd",
    )
    print(
        f"[terrain-block-drops] Built manifest: {len(cubes)} cubes + {len(plats)} platforms + {len(rem)} items = {len(manifest)} total",
        flush=True,
    )
    subprocess.run(
        [
            str(GODOT_BIN),
            "--headless",
            "--path",
            str(OUT),
            "--script",
            "pack_terrain_block_drops.gd",
        ],
        check=True,
        timeout=180,
    )
    if install:
        dest = ROOT / "src/items/models"
        dest.mkdir(parents=True, exist_ok=True)
        for item_id in manifest:
            shutil.copy(OUT / "packed" / f"{item_id}.res", dest / f"{item_id}.res")
        print(
            f"[terrain-block-drops] Installed {len(manifest)} .res models to src/items/models/",
            flush=True,
        )
    return len(manifest)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--install", action="store_true")
    args = parser.parse_args()
    build(install=args.install)
