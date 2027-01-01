#!/usr/bin/env python3
"""Copy vanilla 1.4.6.2 dungeon biome chest projectile sprites."""

from __future__ import annotations

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VANILLA = ROOT / "vanilla-resource" / "Images"
DEST = ROOT / "resources" / "images"

# Projectile 251 RainbowFront trail, 304 VampireKnife, 305 VampireHeal,
# 306 Eater, 307 TinyEater. Projectile_250.png is already tracked for Meowmere trail.
SPRITES = [
    "Projectile_251.png",
    "Projectile_304.png",
    "Projectile_305.png",
    "Projectile_306.png",
    "Projectile_307.png",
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
    print(f"Copied {copied} biome chest weapon sprites.")


if __name__ == "__main__":
    main()
