#!/usr/bin/env python3
"""Copy vanilla 1.4.6.2 Sanguine Staff Sanguine Bat sprite and buff icon."""

from __future__ import annotations

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VANILLA = ROOT / "vanilla-resource" / "Images"
DEST = ROOT / "resources" / "images"

# Projectile 755 Sanguine Bat (44x160, 4 frames of 44x40), Buff 213 BatOfLight.
SPRITES = [
    "Projectile_755.png",
    "Buff_213.png",
]


def main() -> None:
    DEST.mkdir(parents=True, exist_ok=True)
    copied = 0
    for name in SPRITES:
        src = VANILLA / name
        dst = DEST / name
        if not src.exists():
            raise SystemExit(f"Missing vanilla sprite: {src}")
        if dst.exists():
            continue
        shutil.copy2(src, dst)
        copied += 1
    print(f"Copied {copied} Sanguine Staff sprites.")


if __name__ == "__main__":
    main()
