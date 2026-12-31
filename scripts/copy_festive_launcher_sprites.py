#!/usr/bin/env python3
"""Copy vanilla 1.4.6.2 Snowman Cannon / Celebration Mk2 projectile sprites
from the local gitignored ``vanilla-resource/Images`` reference into
``resources/images``.

Run after updating vanilla-resource/ or on a clean checkout:

    python3 scripts/copy_festive_launcher_sprites.py
"""

from __future__ import annotations

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VANILLA = ROOT / "vanilla-resource" / "Images"
DEST = ROOT / "resources" / "images"

# Snowman Cannon 338-341, 803-810, fragments 862-863;
# Celebration Mk2 held 714 and rockets 715-718.
PROJECTILE_IDS = [
    338,
    339,
    340,
    341,
    714,
    715,
    716,
    717,
    718,
    803,
    804,
    805,
    806,
    807,
    808,
    809,
    810,
    862,
    863,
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
        f"Copied {copied} new festive launcher sprites to {DEST.relative_to(ROOT)} "
        f"({len(PROJECTILE_IDS) - copied} already present)"
    )


if __name__ == "__main__":
    main()
