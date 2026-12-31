#!/usr/bin/env python3
"""Copy vanilla 1.4.6.2 thrown consumable projectile sprites.

Sources come from the local, gitignored ``vanilla-resource/Images`` reference;
runtime code only loads ``res://resources/images``.

Run after updating vanilla-resource/ or on a clean checkout:

    python3 scripts/copy_thrown_consumable_sprites.py
"""

from __future__ import annotations

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VANILLA = ROOT / "vanilla-resource" / "Images"
DEST = ROOT / "resources" / "images"

# Shuriken 3, Throwing Knife 48, Spiky Ball 24, Grenade 30, Sticky Grenade 397,
# Bouncy Grenade 517, Molotov 399, Javelin 507, Bone Javelin 598, Holy/Unholy/Blood
# Water flasks 69/70/621.
PROJECTILE_IDS = [3, 48, 24, 30, 397, 517, 399, 507, 598, 69, 70, 621]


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
    print(f"Copied {copied} thrown consumable projectile sprites.")


if __name__ == "__main__":
    main()
