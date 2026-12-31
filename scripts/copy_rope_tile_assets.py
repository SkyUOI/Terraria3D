#!/usr/bin/env python3
"""Copy vanilla 1.4.6.2 climbable rope/chain tile sheets into runtime resources.

TileID 213 Rope, 214 Chain, 353 VineRope, 365 SilkRope, 366 WebRope and
449/450/451 SillyStreamer (blue/green/pink) are Main.tileRope tiles whose
artwork lives in Tiles_<id>.png. Runtime BlockPalette only loads
res://resources/images; vanilla-resource stays an offline reference.

Run after updating vanilla-resource/ or on a clean checkout:

    python3 scripts/copy_rope_tile_assets.py
"""

from __future__ import annotations

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VANILLA = ROOT / "vanilla-resource" / "Images"
DEST = ROOT / "resources" / "images"
TILE_NAMES = [
    "Tiles_213.png",
    "Tiles_214.png",
    "Tiles_353.png",
    "Tiles_365.png",
    "Tiles_366.png",
    "Tiles_449.png",
    "Tiles_450.png",
    "Tiles_451.png",
]


def main() -> None:
    DEST.mkdir(parents=True, exist_ok=True)
    copied = 0
    for name in TILE_NAMES:
        src = VANILLA / name
        dst = DEST / name
        if not src.exists():
            raise SystemExit(f"Missing vanilla rope tile sheet: {src}")
        if dst.exists() and dst.read_bytes() == src.read_bytes():
            continue
        shutil.copyfile(src, dst)
        copied += 1
    print(
        f"Copied {copied} rope tile sheets to {DEST.relative_to(ROOT)} "
        f"({len(TILE_NAMES) - copied} already present)"
    )


if __name__ == "__main__":
    main()
