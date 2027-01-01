#!/usr/bin/env python3
"""Copy vanilla 1.4.6.2 projectile sprites for Flying Knife, Keybrand and Harpoon."""

from __future__ import annotations

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VANILLA = ROOT / "vanilla-resource" / "Images"
DEST = ROOT / "resources" / "images"

SPRITES = [
    "Projectile_491.png",  # Flying Knife (26x34)
    "Projectile_1074.png",  # Keybrand phaseblade projectile (58x62)
    "Projectile_23.png",  # Harpoon (14x42)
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
    print(f"Copied {copied} Flying Knife/Keybrand/Harpoon sprites.")


if __name__ == "__main__":
    main()
