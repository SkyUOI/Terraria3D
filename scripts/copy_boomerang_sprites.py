#!/usr/bin/env python3
"""Copy vanilla 1.4.6.2 boomerang / chakram projectile sprites from the local
gitignored ``vanilla-resource/Images`` reference into ``resources/images``.

Run after updating vanilla-resource/ or on a clean checkout:

    python3 scripts/copy_boomerang_sprites.py
"""

from __future__ import annotations

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VANILLA = ROOT / "vanilla-resource" / "Images"
DEST = ROOT / "resources" / "images"

# WoodenBoomerang 52, EnchantedBoomerang 6, IceBoomerang 113, Shroomerang 867,
# Flamarang 19, ThornChakram 33, FruitcakeChakram 333, Trimarang 1000,
# Bananarang 272, LightDisc 106, Paladin's Hammer 301, Axearang 1052.
PROJECTILE_IDS = [52, 6, 113, 867, 19, 33, 333, 1000, 272, 106, 301, 1052]


def main() -> None:
    DEST.mkdir(parents=True, exist_ok=True)
    copied = 0
    for projectile_id in PROJECTILE_IDS:
        name = f"Projectile_{projectile_id}.png"
        src = VANILLA / name
        dst = DEST / name
        if not src.exists():
            raise SystemExit(f"Missing vanilla projectile sprite: {src}")
        if dst.exists():
            continue
        shutil.copyfile(src, dst)
        copied += 1
    print(
        f"Copied {copied} new boomerang projectile sprites to {DEST.relative_to(ROOT)} "
        f"({len(PROJECTILE_IDS) - copied} already present)"
    )


if __name__ == "__main__":
    main()
