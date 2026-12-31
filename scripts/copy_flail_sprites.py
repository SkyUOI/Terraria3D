#!/usr/bin/env python3
"""Copy vanilla 1.4.6.2 flail projectile sprites from the local gitignored
``vanilla-resource/Images`` reference into ``resources/images``.

Run after updating vanilla-resource/ or on a clean checkout:

    python3 scripts/copy_flail_sprites.py
"""

from __future__ import annotations

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VANILLA = ROOT / "vanilla-resource" / "Images"
DEST = ROOT / "resources" / "images"

# Flails: BallOHurt 25, BlueMoon 26, Sunfury 35, DaoofPow 63, TheMeatball 154,
# FlowerPow 247, DripplerFlail 757, Mace 947, FlamingMace 948.
# Special child projectiles: FlowerPow petal 248, Drippler blood 928.
PROJECTILE_IDS = [25, 26, 35, 63, 154, 247, 757, 947, 948, 248, 928]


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
        f"Copied {copied} new flail projectile sprites to {DEST.relative_to(ROOT)} "
        f"({len(PROJECTILE_IDS) - copied} already present)"
    )


if __name__ == "__main__":
    main()
