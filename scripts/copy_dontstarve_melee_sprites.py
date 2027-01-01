#!/usr/bin/env python3
"""Copy vanilla 1.4.6.2 projectile sprites for Don't Starve / Blood Moon melee weapons."""

from __future__ import annotations

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VANILLA = ROOT / "vanilla-resource" / "Images"
DEST = ROOT / "resources" / "images"

# Projectile 971 Tentacle Spike (Item 5094) attached spike.
SPRITES = [
    "Projectile_971.png",
    # Buff 336 Hearty Meal (Ham Bat kill buff), shown in the buff bar.
    "Buff_336.png",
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
    print(f"Copied {copied} Don't Starve melee sprites.")


if __name__ == "__main__":
    main()
