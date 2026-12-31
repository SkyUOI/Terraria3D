#!/usr/bin/env python3
"""Copy vanilla 1.4.6.2 special arrow projectile sprites from the local
gitignored ``vanilla-resource/Images`` reference into ``resources/images``.

Run after updating vanilla-resource/ or on a clean checkout:

    python3 scripts/copy_special_arrow_sprites.py
"""

from __future__ import annotations

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VANILLA = ROOT / "vanilla-resource" / "Images"
DEST = ROOT / "resources" / "images"

# Arrow projectiles: FlamingArrow 2, UnholyArrow 4, JestersArrow 5, HellfireArrow 41,
# HolyArrow 91 + HallowStar 92, CursedArrow 103, FrostburnArrow 172,
# ChlorophyteArrow 225, IchorArrow 278, VenomArrow 282, BoneArrow 474,
# MoonlordArrow 639 + MoonlordArrowTrail 640, ShimmerArrow 1006.
# (Projectile_1 WoodenArrow is already present.)
PROJECTILE_IDS = [2, 4, 5, 41, 91, 92, 103, 172, 225, 278, 282, 474, 639, 640, 1006]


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
        f"Copied {copied} new special arrow sprites to {DEST.relative_to(ROOT)} "
        f"({len(PROJECTILE_IDS) - copied} already present)"
    )


if __name__ == "__main__":
    main()
