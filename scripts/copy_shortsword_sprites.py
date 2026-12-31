#!/usr/bin/env python3
"""Copy vanilla 1.4.6.2 shortsword stab projectile sprites (938-945)."""

from __future__ import annotations

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VANILLA = ROOT / "vanilla-resource" / "Images"
DEST = ROOT / "resources" / "images"

# Copper/Tin/Iron/Lead/Silver/Tungsten/Gold/Platinum shortswords:
# Projectile 938-945 are 32x32 diagonal stab sprites.
PROJECTILE_IDS = list(range(938, 946))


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
    print(f"Copied {copied} shortsword projectile sprites.")


if __name__ == "__main__":
    main()
