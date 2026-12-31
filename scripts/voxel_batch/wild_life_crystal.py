"""Sculpt the natural 2x2 Life Crystal (TileID 12) as a 3D voxel tile prop.

Source: authentic ``resources/images/Tiles_12.png`` style 0 (2x2 sub-tiles, 18 px
stride with 2 px grid seams).  The 32x32 heart sprite is stripped to a seamless
32x32 frame and downsampled 2x to the standard 16x16 logical voxel grid used by
the tile-prop batch (1 logical voxel = 2 source pixels).

World scale follows Terraria's 16 px = 1 block mapping: the 2x2 crystal spans a
vanilla TileObjectData Style2x2 footprint of 2 columns x 2 rows x 1 block deep
(anchor voxel is the bottom-left cell).  Mesh space occupies exactly
[0, 2] x [0, 2] x [0, 1] in block units relative to the anchor voxel cell, so
the 3D heart fills the four solid voxel cells (anchor + three part cells)
without spilling outside the footprint.  The PropLodSystem renders the full 3D
mesh in local voxel space.

Output joins ``build_crossed_props_3d.py`` as the 23rd tile prop so the shared
``resources/tiles/models/props_palette.png`` palette stays append-only and all
22 existing prop meshes keep their exact UVs.
"""

from __future__ import annotations

import math
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
IMG = ROOT / "resources/images/Tiles_12.png"
OUT = ROOT / ".godot/wild-life-crystal-study"

PROP_NAME = "lifecrystalblock"
GRID_N = 16
# 16 logical voxels span 32 source pixels = 2 Terraria tiles = 2 world blocks.
WORLD_BLOCKS = 2.0
# 8 logical voxels = 1 block deep; the depth band stays inside the 1-block Z cell.
DEPTH_CAP = 8
# Depth band is centred on the cell centre (grid coordinate 8 of 0..16).
DEPTH_CENTER = 8


def _clean_style0() -> Image.Image:
    raw = Image.open(IMG).convert("RGBA")
    clean = Image.new("RGBA", (32, 32), (0, 0, 0, 0))
    for ty in range(2):
        for tx in range(2):
            clean.paste(
                raw.crop((tx * 18, ty * 18, tx * 18 + 16, ty * 18 + 16)),
                (tx * 16, ty * 16),
            )
    return clean


def _shade(rgb: tuple[int, int, int], factor: float) -> tuple[int, int, int]:
    return tuple(max(0, min(255, round(v * factor))) for v in rgb)  # type: ignore[return-value]


def _glow_for(rgb: tuple[int, int, int]) -> float:
    lum = (0.299 * rgb[0] + 0.587 * rgb[1] + 0.114 * rgb[2]) / 255.0
    glow = max(0.12, min(0.88, 0.12 + lum * 1.35))
    return round(glow * 20) / 20.0


def build_wild_life_crystal():
    """Build the 3D heart crystal voxel grid in 2-block tile-prop space."""
    from build_crossed_props_3d import VoxelPropGrid

    clean = _clean_style0()
    sprite = clean.resize((GRID_N, GRID_N), Image.Resampling.NEAREST)
    grid = VoxelPropGrid(
        PROP_NAME,
        grid_n=GRID_N,
        y_scale=WORLD_BLOCKS / GRID_N,
        x_scale=WORLD_BLOCKS,
        x_offset=0.0,
        z_scale=WORLD_BLOCKS,
        z_offset=-0.5,
    )

    for r in range(GRID_N):
        row = [sprite.getpixel((x, r)) for x in range(GRID_N)]
        x = 0
        while x < GRID_N:
            if row[x][3] <= 128:
                x += 1
                continue
            a = x
            while x < GRID_N and row[x][3] > 128:
                x += 1
            b = x - 1
            span = b - a + 1
            depth = min(span, DEPTH_CAP)
            for px in range(a, b + 1):
                rgb = row[px][:3]
                glow = _glow_for(rgb)
                norm = (2 * px - a - b) / max(1, span)
                rad = math.sqrt(max(0.0, 1.0 - norm * norm))
                half = max(1, round(rad * depth / 2.0))
                z0 = DEPTH_CENTER - half
                z1 = DEPTH_CENTER + half - 1
                wy = GRID_N - 1 - r
                for z in range(z0, z1 + 1):
                    edge = min(z - z0, z1 - z)
                    if edge == 0:
                        col, cell_glow = rgb, glow
                    else:
                        factor = 0.86 if edge == 1 else 0.76
                        col = _shade(rgb, factor)
                        cell_glow = round(glow * 0.8 * 20) / 20.0
                    grid.put(px, wy, z, col, glow=cell_glow)

    _assert_single_connected_solid(grid)
    return grid


def _assert_single_connected_solid(grid) -> None:
    cells = set(grid.cells)
    if not cells:
        raise ValueError("empty Life Crystal voxel grid")
    seen = set()
    stack = [next(iter(cells))]
    seen.add(stack[0])
    while stack:
        vx, vy, vz = stack.pop()
        for dx, dy, dz in (
            (1, 0, 0),
            (-1, 0, 0),
            (0, 1, 0),
            (0, -1, 0),
            (0, 0, 1),
            (0, 0, -1),
        ):
            w = (vx + dx, vy + dy, vz + dz)
            if w in cells and w not in seen:
                seen.add(w)
                stack.append(w)
    if len(seen) != len(cells):
        raise ValueError(
            f"Life Crystal grid has {len(cells) - len(seen)} disconnected voxels"
        )


def _preview(grid) -> None:
    """Write a small orthographic reference sheet for offline inspection."""
    OUT.mkdir(parents=True, exist_ok=True)
    clean = _clean_style0()
    sprite = clean.resize((GRID_N, GRID_N), Image.Resampling.NEAREST)
    scale = 12
    front = Image.new("RGBA", (GRID_N * scale, GRID_N * scale), (30, 26, 36, 255))
    side = Image.new("RGBA", (GRID_N * scale, GRID_N * scale), (30, 26, 36, 255))
    front_px: dict[tuple[int, int], tuple[int, int, int]] = {}
    side_px: dict[tuple[int, int], tuple[int, int, int]] = {}
    front_z: dict[tuple[int, int], int] = {}
    side_x: dict[tuple[int, int], int] = {}
    for (vx, vy, vz), (r, g, b, glow) in grid.cells.items():
        # Front camera at -Z: nearest voxel has the smallest z.
        if (vx, vy) not in front_px or vz < front_z[(vx, vy)]:
            front_px[(vx, vy)] = (r, g, b)
            front_z[(vx, vy)] = vz
        # Right-side camera at +X: nearest voxel has the largest x.
        if (vy, vz) not in side_px or vx > side_x[(vy, vz)]:
            side_px[(vy, vz)] = (r, g, b)
            side_x[(vy, vz)] = vx
    for (vx, vy), rgb in front_px.items():
        x0 = vx * scale
        y0 = (GRID_N - 1 - vy) * scale
        front.paste(rgb + (255,), (x0, y0, x0 + scale, y0 + scale))
    for (vy, vz), rgb in side_px.items():
        x0 = (vz - (DEPTH_CENTER - DEPTH_CAP // 2)) * scale
        y0 = (GRID_N - 1 - vy) * scale
        side.paste(rgb + (255,), (x0, y0, x0 + scale, y0 + scale))
    src = sprite.resize((GRID_N * scale, GRID_N * scale), Image.Resampling.NEAREST)
    src_bg = Image.new("RGBA", src.size, (30, 26, 36, 255))
    src_bg.alpha_composite(src)
    sheet = Image.new(
        "RGBA", (GRID_N * scale * 3 + 16, GRID_N * scale), (20, 18, 24, 255)
    )
    sheet.paste(src_bg, (0, 0))
    sheet.paste(front, (GRID_N * scale + 8, 0))
    sheet.paste(side, (GRID_N * scale * 2 + 16, 0))
    sheet.save(OUT / "preview.png")
    return sheet


if __name__ == "__main__":
    crystal = build_wild_life_crystal()
    sheet = _preview(crystal)
    pal_index: dict[tuple[int, int, int, int], int] = {}
    pal_list: list[tuple[int, int, int, int]] = []
    data = crystal.to_mesh_json(pal_index, pal_list)
    print(
        f"{PROP_NAME}: {len(crystal.cells)} voxels, {len(data['quads'])} quads, "
        f"{len(pal_list)} palette entries, aabb 2x2 blocks, preview {OUT / 'preview.png'}"
    )
    print("Install: python scripts/voxel_batch/build_crossed_props_3d.py")
