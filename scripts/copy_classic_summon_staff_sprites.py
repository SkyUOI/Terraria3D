#!/usr/bin/env python3
"""Copy vanilla 1.4.6.2 classic summon staff minion sprites (266/375/387/388)."""

from __future__ import annotations

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VANILLA = ROOT / "vanilla-resource" / "Images"
DEST = ROOT / "resources" / "images"

# Slime Staff Baby Slime 266 (50x312, 12 frames), Imp Staff Flying Imp 375
# (56x368, 8 frames), Optic Staff Retanimini 387 (50x72, 3 frames) and
# Spazmamini 388 (38x72, 3 frames).
PROJECTILE_IDS = [266, 375, 387, 388]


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
    print(f"Copied {copied} classic summon staff sprites.")


if __name__ == "__main__":
    main()
