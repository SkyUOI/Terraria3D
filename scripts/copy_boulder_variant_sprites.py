#!/usr/bin/env python3
"""Copy the vanilla 1.4.6.2 rolling boulder family projectile sprites.

Source comes from the local, gitignored ``vanilla-resource/Images`` reference;
runtime code only loads ``res://resources/images``.

Covers the boulder variants broken out of placed 2x2 boulder floor models per
WorldGen.KillTile / Check2x2 (TileID.Sets.Boulders 484/664/712/713/714/715/716).
Projectile 99, 1014 and 1047 already ship dedicated copy scripts.

Run after updating vanilla-resource/ or on a clean checkout:

    python3 scripts/copy_boulder_variant_sprites.py
"""

from __future__ import annotations

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SRC_DIR = ROOT / "vanilla-resource" / "Images"
DST_DIR = ROOT / "resources" / "images"
PROJECTILES = (727, 1013, 1048, 1053, 1054, 1055, 1057)


def main() -> None:
    DST_DIR.mkdir(parents=True, exist_ok=True)
    for projectile_id in PROJECTILES:
        name = f"Projectile_{projectile_id}.png"
        src = SRC_DIR / name
        dst = DST_DIR / name
        if not src.exists():
            raise SystemExit(f"Missing vanilla projectile sprite: {src}")
        if dst.exists():
            print(f"{dst.relative_to(ROOT)} already present")
            continue
        shutil.copyfile(src, dst)
        print(f"Copied {name} to {dst.relative_to(ROOT)}")


if __name__ == "__main__":
    main()
