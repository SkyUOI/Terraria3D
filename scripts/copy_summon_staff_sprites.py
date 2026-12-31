#!/usr/bin/env python3
"""Copy vanilla 1.4.6.2 summon/sentry staff projectile sprites.

Sources come from the local, gitignored ``vanilla-resource/Images`` reference;
runtime code only loads ``res://resources/images``.

Run after updating vanilla-resource/ or on a clean checkout:

    python3 scripts/copy_summon_staff_sprites.py
"""

from __future__ import annotations

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VANILLA = ROOT / "vanilla-resource" / "Images"
DEST = ROOT / "resources" / "images"

# Queen Spider sentry 377, egg 378, spiderling 379, spider minions 390-392,
# Deadly Sphere 533 and Flinx 951.
PROJECTILE_IDS = [377, 378, 379, 390, 391, 392, 533, 951]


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
    print(f"Copied {copied} summon staff projectile sprites.")


if __name__ == "__main__":
    main()
