#!/usr/bin/env python3
"""Copy vanilla 1.4.6.2 special bullet projectile sprites from the local
gitignored ``vanilla-resource/Images`` reference into ``resources/images``.

Run after updating vanilla-resource/ or on a clean checkout:

    python3 scripts/copy_special_ammo_sprites.py
"""

from __future__ import annotations

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VANILLA = ROOT / "vanilla-resource" / "Images"
DEST = ROOT / "resources" / "images"

# Bullet projectiles: MeteorShot 36, SilverBullet 981, CrystalBullet 89 + CrystalShard 90,
# CursedBullet 104, ChlorophyteBullet 207, IchorBullet 279, VenomBullet 283,
# PartyBullet 284, NanoBullet 285, ExplodingBullet 286, GoldenBullet 287,
# MoonlordBullet 638. (Bullet 14 / BulletHighVelocity 242 are already tracked.)
PROJECTILE_IDS = [36, 981, 89, 90, 104, 207, 279, 283, 284, 285, 286, 287, 638]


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
        f"Copied {copied} new special ammo sprites to {DEST.relative_to(ROOT)} "
        f"({len(PROJECTILE_IDS) - copied} already present)"
    )


if __name__ == "__main__":
    main()
