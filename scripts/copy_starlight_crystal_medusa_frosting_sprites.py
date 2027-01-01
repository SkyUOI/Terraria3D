#!/usr/bin/env python3
"""Copy vanilla 1.4.6.2 projectile sprites for Starlight, Crystal Serpent, Medusa Head and Wand of Frosting."""

from __future__ import annotations

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VANILLA = ROOT / "vanilla-resource" / "Images"
DEST = ROOT / "resources" / "images"

SPRITES = [
    "Projectile_521.png",  # Crystal Serpent primary crystal
    "Projectile_522.png",  # Crystal Serpent shard
    "Projectile_535.png",  # Medusa Head held head (12 frames)
    "Projectile_536.png",  # Medusa Head ray (5 frames)
    "Projectile_979.png",  # Wand of Frosting frost bolt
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
    print(f"Copied {copied} Starlight/Crystal Serpent/Medusa/Wand sprites.")


if __name__ == "__main__":
    main()
