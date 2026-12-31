#!/usr/bin/env python3
"""Copy vanilla 1.4.6.2 bee weapon / Hornet Staff projectile sprites.

Sources come from the local, gitignored ``vanilla-resource/Images`` reference;
runtime code only loads ``res://resources/images``.

Run after updating vanilla-resource/ or on a clean checkout:

    python3 scripts/copy_bee_weapon_sprites.py
"""

from __future__ import annotations

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VANILLA = ROOT / "vanilla-resource" / "Images"
DEST = ROOT / "resources" / "images"

# HornetStaff minion Projectile 373 (3-frame 44x114 sheet), Hornet stinger 374,
# Bee's Knees arrow 469 (5-frame 10x50 sheet), Beenade grenade 183.
PROJECTILE_IDS = [373, 374, 469, 183]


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
        shutil.copy2(src, dst)
        copied += 1
    print(f"Copied {copied} bee weapon projectile sprites.")


if __name__ == "__main__":
    main()
