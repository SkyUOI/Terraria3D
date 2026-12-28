"""Reproducible v2 3D volumetric sculptor for the 5 remaining legacy boss part sprites:
  - SkeletronHand (NPC 36)
  - WallOfFleshEye (NPC 114)
  - MoonLordHead (NPC 396)
  - MoonLordHand (NPC 397)
  - MoonLordCore (NPC 398)

Usage:
  blender -b --python-exit-code 1 -P scripts/voxel_batch/boss_legacy_parts_v2.py
  specified_godot/bin/godot.linuxbsd.editor.x86_64.mono --headless --script scripts/voxel_batch/pack_bosses.gd -- .godot/boss-legacy-parts-v2
"""

from __future__ import annotations

import json
import sys
from pathlib import Path
from typing import Any

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(Path(__file__).resolve().parent))

from PIL import Image
from sprite_sculpt3d import (
    sculpt_front_3d,
    sculpt_revolve_y,
    sculpt_side_3d,
)

OUT = ROOT / ".godot/boss-legacy-parts-v2"

SPECS: list[dict[str, Any]] = [
    {
        "name": "SkeletronHand",
        "id": 36,
        "frames": 2,
        "cols": 1,
        "frame": 0,
        "col_idx": 0,
        "mode": "front_3d",
        "max_dim": 44,
        "max_half_z": 6,
        "depth_ratio": 0.42,
        "target_h_m": 2.35,
    },
    {
        "name": "SkeletronHandLeft",
        "id": 36,
        "frames": 2,
        "cols": 1,
        "frame": 0,
        "col_idx": 0,
        "flip_x": True,
        "mode": "front_3d",
        "max_dim": 44,
        "max_half_z": 6,
        "depth_ratio": 0.42,
        "target_h_m": 2.35,
    },
    {
        "name": "WallOfFleshEye",
        "id": 114,
        "frames": 2,
        "cols": 1,
        "frame": 0,
        "col_idx": 0,
        "mode": "side_3d",
        "facing": "left",
        "max_dim": 52,
        "max_half_x": 14,
        "thickness_ratio": 0.56,
        "target_h_m": 2.80,
    },
    {
        "name": "MoonLordHead",
        "id": 396,
        "frames": 3,
        "cols": 3,
        "frame": 0,
        "col_idx": 1,
        "mode": "front_3d",
        "max_dim": 64,
        "max_half_z": 12,
        "depth_ratio": 0.42,
        "target_h_m": 7.40,
    },
    {
        "name": "MoonLordHand",
        "id": 397,
        "frames": 4,
        "cols": 1,
        "frame": 0,
        "col_idx": 0,
        "mode": "front_3d",
        "max_dim": 60,
        "max_half_z": 9,
        "depth_ratio": 0.34,
        "target_h_m": 4.20,
    },
    {
        "name": "MoonLordHandLeft",
        "id": 397,
        "frames": 4,
        "cols": 1,
        "frame": 0,
        "col_idx": 0,
        "flip_x": True,
        "mode": "front_3d",
        "max_dim": 60,
        "max_half_z": 9,
        "depth_ratio": 0.34,
        "target_h_m": 4.20,
    },
    {
        "name": "MoonLordCore",
        "id": 398,
        "frames": 5,
        "cols": 1,
        "frame": 2,
        "col_idx": 0,
        "mode": "revolve_y",
        "max_dim": 44,
        "target_h_m": 3.40,
    },
]


def _load_grid_frame(
    npc_id: int,
    *,
    cols: int,
    rows: int,
    col_idx: int,
    row_idx: int,
    max_dim: int,
    flip_x: bool = False,
) -> Image.Image:
    src = ROOT / f"vanilla-resource/Images/NPC_{npc_id}.png"
    im = Image.open(src).convert("RGBA")
    cw = im.width // cols
    ch = im.height // rows
    crop = im.crop((col_idx * cw, row_idx * ch, (col_idx + 1) * cw, (row_idx + 1) * ch))
    bb = crop.getbbox()
    if bb:
        crop = crop.crop(bb)
    if flip_x:
        crop = crop.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
    w, h = crop.size
    step = 2
    while max(w // step, h // step) > max_dim:
        step += 1
    nw = max(4, (w + step - 1) // step)
    nh = max(4, (h + step - 1) // step)
    out = Image.new("RGBA", (nw, nh), (0, 0, 0, 0))
    for ny in range(nh):
        sy0 = ny * step
        sy1 = min(h, sy0 + step)
        for nx in range(nw):
            sx0 = nx * step
            sx1 = min(w, sx0 + step)
            opaque = [
                crop.getpixel((sx, sy))
                for sy in range(sy0, sy1)
                for sx in range(sx0, sx1)
                if crop.getpixel((sx, sy))[3] > 128
            ]
            if len(opaque) * 2 >= (sx1 - sx0) * (sy1 - sy0):
                out.putpixel((nx, ny), opaque[len(opaque) // 2])
    bb2 = out.getbbox()
    return out.crop(bb2) if bb2 else out


def main() -> None:
    OUT.mkdir(parents=True, exist_ok=True)
    names: list[str] = []
    for spec in SPECS:
        name = spec["name"]
        im = _load_grid_frame(
            spec["id"],
            cols=spec["cols"],
            rows=spec["frames"],
            col_idx=spec["col_idx"],
            row_idx=spec["frame"],
            max_dim=spec["max_dim"],
            flip_x=bool(spec.get("flip_x", False)),
        )
        mode = spec["mode"]
        if mode == "front_3d":
            rig = sculpt_front_3d(
                name,
                im,
                max_half_z=spec["max_half_z"],
                depth_ratio=spec["depth_ratio"],
            )
        elif mode == "side_3d":
            rig = sculpt_side_3d(
                name,
                im,
                facing=spec.get("facing", "left"),
                max_half_x=spec["max_half_x"],
                thickness_ratio=spec["thickness_ratio"],
            )
        else:
            rig = sculpt_revolve_y(name, im, front_face_overlay=True)

        vox = round(spec["target_h_m"] / max(4, im.height), 4)
        rig.export_blender(OUT, voxel_size=vox, save_blend=False)
        names.append(name)
        print(
            f"Built {name}: {im.size}, vox={vox}m, "
            f"voxels={sum(len(p.cells) for p in rig.parts)} -> {OUT / f'{name}.glb'}"
        )

    (OUT / "manifest.json").write_text(json.dumps(names, indent=2))
    print(f"Done: {len(names)} boss part GLBs")


if __name__ == "__main__":
    main()
