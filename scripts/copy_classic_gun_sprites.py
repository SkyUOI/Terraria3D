#!/usr/bin/env python3
"""Copy vanilla 1.4.6.2 classic gun projectile sprites from the local gitignored
``vanilla-resource/Images`` reference into ``resources/images``.

Run after updating vanilla-resource/ or on a clean checkout:

    python3 scripts/copy_classic_gun_sprites.py
"""

from __future__ import annotations

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VANILLA = ROOT / "vanilla-resource" / "Images"
DEST = ROOT / "resources" / "images"

# Seed projectile 51, Snowball projectile 166. Bullet 14 and BulletHighVelocity 242
# are already copied by scripts/copy_ranged_special_sprites.py.
PROJECTILE_IDS = [51, 166]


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
        f"Copied {copied} new classic gun sprites to {DEST.relative_to(ROOT)} "
        f"({len(PROJECTILE_IDS) - copied} already present)"
    )


if __name__ == "__main__":
    main()
