#!/usr/bin/env python3
"""Bake runtime mining feedback assets from the local vanilla 1.4.6.2 reference.

- ``vanilla-resource/Images/TileCracks.png`` is a 6x4 grid of 18x18 cells whose
  top-left 16x16 is the actual crack sprite: columns 0..3 are HitTile crackStyle
  0..3 for normal solid tiles, columns 4..5 are the tree/axe crack sheet selected
  by ``4 + crackStyle / 2`` (DrawTileCracks flag4). Bake the full 6x4 pack into
  a compact 96x64 atlas at ``resources/images/TileCracks.png`` so runtime never
  reads vanilla-resource.
- Copy the tile sound effects used by ``WorldGen.KillTile_PlaySounds`` that are
  not yet present in ``resources/sounds`` (Item 27/49/50/52/127/173, Shatter).

Run after updating vanilla-source/ or on a clean checkout::

    python3 scripts/copy_mining_cracks.py
"""

from __future__ import annotations

import shutil
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
VANILLA = ROOT / "vanilla-resource"
SRC_CRACKS = VANILLA / "Images" / "TileCracks.png"
DST_CRACKS = ROOT / "resources" / "images" / "TileCracks.png"
SOUNDS = [
    "Item_27.wav",
    "Item_49.wav",
    "Item_50.wav",
    "Item_52.wav",
    "Item_127.wav",
    "Item_173.wav",
    "Shatter.wav",
    "NPC_Hit_25.wav",
]


def bake_cracks() -> None:
    if not SRC_CRACKS.exists():
        raise SystemExit(f"Missing vanilla source image: {SRC_CRACKS}")
    src = Image.open(SRC_CRACKS).convert("RGBA")
    if src.size != (108, 72):
        raise SystemExit(f"Unexpected TileCracks.png size {src.size}, wanted (108, 72)")
    atlas = Image.new("RGBA", (96, 64), (0, 0, 0, 0))
    for stage in range(4):
        for style in range(6):
            # Vanilla DrawTileCracks samples a 16x16 rect at (style*18, stage*18).
            frame = src.crop((style * 18, stage * 18, style * 18 + 16, stage * 18 + 16))
            atlas.paste(frame, (style * 16, stage * 16))
    DST_CRACKS.parent.mkdir(parents=True, exist_ok=True)
    atlas.save(DST_CRACKS, optimize=False)
    print(f"Wrote {DST_CRACKS.relative_to(ROOT)} ({atlas.width}x{atlas.height})")


def copy_sounds() -> None:
    dst_dir = ROOT / "resources" / "sounds"
    dst_dir.mkdir(parents=True, exist_ok=True)
    for name in SOUNDS:
        src = VANILLA / "Sounds" / name
        if not src.exists():
            raise SystemExit(f"Missing vanilla sound: {src}")
        shutil.copyfile(src, dst_dir / name)
    print(
        f"Copied {len(SOUNDS)} vanilla mining/tile sound files to {dst_dir.relative_to(ROOT)}"
    )


def main() -> None:
    bake_cracks()
    copy_sounds()


if __name__ == "__main__":
    main()
