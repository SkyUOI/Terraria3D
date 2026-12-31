#!/usr/bin/env python3
"""Copy vanilla 1.4.6.2 legendary sword projectile sprites.

Sources come from the local, gitignored ``vanilla-resource/Images`` reference;
runtime code only loads ``res://resources/images``.

Run after updating vanilla-resource/ or on a clean checkout:

    python3 scripts/copy_legendary_sword_sprites.py
"""

from __future__ import annotations

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VANILLA = ROOT / "vanilla-resource" / "Images"
DEST = ROOT / "resources" / "images"

# Starfury 9, Meowmere trail 250, Meowmere cat 502, Star Wrath star 503,
# Terra Blade swing 984, Terra Blade beam 985.
PROJECTILE_IDS = [9, 250, 502, 503, 984, 985]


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
    print(f"Copied {copied} legendary sword projectile sprites.")


if __name__ == "__main__":
    main()
