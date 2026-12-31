#!/usr/bin/env python3
"""Copy vanilla 1.4.6.2 special gun projectile sprites from the local gitignored
``vanilla-resource/Images`` reference into ``resources/images``.

Run after updating vanilla-resource/ or on a clean checkout:

    python3 scripts/copy_special_gun_sprites.py
"""

from __future__ import annotations

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VANILLA = ROOT / "vanilla-resource" / "Images"
DEST = ROOT / "resources" / "images"

# StarCannonStar 955, SuperStar 728, SuperStarSlash 729, Piranha 190,
# PoisonDart 267, CrystalDart 477, CursedDart 478, IchorDart 479,
# CursedDartFlame 480, NailFriendly 514, Stynger 246, StyngerShrapnel 249.
PROJECTILE_IDS = [955, 728, 729, 190, 267, 477, 478, 479, 480, 514, 246, 249]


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
        f"Copied {copied} new special gun sprites to {DEST.relative_to(ROOT)} "
        f"({len(PROJECTILE_IDS) - copied} already present)"
    )


if __name__ == "__main__":
    main()
