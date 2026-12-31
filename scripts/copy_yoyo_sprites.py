#!/usr/bin/env python3
"""Copy vanilla 1.4.6.2 yoyo projectile sprites from the local gitignored
``vanilla-resource/Images`` reference into ``resources/images``.

Run after updating vanilla-resource/ or on a clean checkout:

    python3 scripts/copy_yoyo_sprites.py
"""

from __future__ import annotations

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VANILLA = ROOT / "vanilla-resource" / "Images"
DEST = ROOT / "resources" / "images"

# Yoyo projectiles: Code1 534, Wood 541, Corrupt 542, Crimson 543, Jungle 544,
# Cascade 545, Chik 546, Code2 547, Rally 548, Yelets 549, Amarok 552,
# HelFire 553, Eye of Cthulhu 555, Format C 562, Gradient 563, Valor 564,
# HiveFive 999.
# Yoyo special-effect projectiles: Cascade fireball 1125, Chik shard 1134,
# Eye shockwave 1130, HiveFive bee 566.
# (Kraken 1135 is copied for completeness of the yoyo special-effect family.)
PROJECTILE_IDS = [
    534,
    541,
    542,
    543,
    544,
    545,
    546,
    547,
    548,
    549,
    552,
    553,
    555,
    562,
    563,
    564,
    999,
    1125,
    1134,
    1135,
    1130,
    566,
]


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
        f"Copied {copied} new yoyo projectile sprites to {DEST.relative_to(ROOT)} "
        f"({len(PROJECTILE_IDS) - copied} already present)"
    )


if __name__ == "__main__":
    main()
