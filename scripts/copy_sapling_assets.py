#!/usr/bin/env python3
"""Copy vanilla 1.4.6.2 sapling tile sheets used by tree growth into the runtime
resources tree.

- Tiles_20.png: TileID.Saplings (11 ordinary tree ground styles x 3 frames)
- Tiles_590.png: TileID.GemSaplings (7 gem styles x 3 frames)
- Tiles_595.png: TileID.VanityTreeSakuraSaplings
- Tiles_615.png: TileID.VanityTreeWillowSaplings

Runtime code only loads res://resources/images; vanilla-resource stays offline.

Run after updating vanilla-resource/ or on a clean checkout:

    python3 scripts/copy_sapling_assets.py
"""

from __future__ import annotations

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VANILLA = ROOT / "vanilla-resource" / "Images"
DEST = ROOT / "resources" / "images"
NAMES = ["Tiles_20.png", "Tiles_590.png", "Tiles_595.png", "Tiles_615.png"]


def main() -> None:
    DEST.mkdir(parents=True, exist_ok=True)
    for name in NAMES:
        src = VANILLA / name
        if not src.exists():
            raise SystemExit(f"Missing vanilla sapling sheet: {src}")
        shutil.copyfile(src, DEST / name)
    print(f"Copied {len(NAMES)} sapling tile sheets to {DEST.relative_to(ROOT)}")


if __name__ == "__main__":
    main()
