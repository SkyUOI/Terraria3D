#!/usr/bin/env python3
"""Copy the vanilla 1.4.6.2 kite projectile sprites.

Sources come from the local, gitignored ``vanilla-resource/Images`` reference;
runtime code only loads ``res://resources/images``.

Run after updating vanilla-resource/ or on a clean checkout:

    python3 scripts/copy_kite_sprites.py
"""

from __future__ import annotations

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VANILLA = ROOT / "vanilla-resource" / "Images"
DEST = ROOT / "resources" / "images"

# Projectile IDs for the 24 vanilla kite items (Item.DefaultToKite mappings).
PROJECTILE_IDS = [
    766,
    767,
    768,
    769,
    770,
    771,
    822,
    823,
    824,
    826,
    827,
    828,
    829,
    830,
    838,
    839,
    840,
    843,
    844,
    845,
    846,
    850,
    852,
    853,
]


def main() -> None:
    DEST.mkdir(parents=True, exist_ok=True)
    copied = 0
    for projectile_id in PROJECTILE_IDS:
        name = f"Projectile_{projectile_id}.png"
        src = VANILLA / name
        dst = DEST / name
        if not src.exists():
            raise SystemExit(f"Missing vanilla kite sprite: {src}")
        if dst.exists():
            continue
        shutil.copyfile(src, dst)
        copied += 1
    total = len(PROJECTILE_IDS)
    print(
        f"Copied {copied} new kite projectile sprites to {DEST.relative_to(ROOT)} "
        f"({total - copied} already present)"
    )


if __name__ == "__main__":
    main()
