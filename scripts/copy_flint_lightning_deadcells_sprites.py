#!/usr/bin/env python3
"""Copy vanilla 1.4.6.2 projectile sprites for Flint, Lightning Strike and Dead Cells minions."""

from __future__ import annotations

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VANILLA = ROOT / "vanilla-resource" / "Images"
DEST = ROOT / "resources" / "images"

SPRITES = [
    "Projectile_1040.png",  # Flint held charge (36x36)
    "Projectile_1041.png",  # Flint ground spikes 8-frame sheet (200x384)
    "Projectile_1043.png",  # Flint slash wave 4-frame sheet (170x680)
    "Projectile_1117.png",  # Lightning Strike bolt/cursor (120x120)
    "Projectile_1022.png",  # Mushroom Boi 16-frame minion (42x704)
    "Projectile_1118.png",  # Clay Bud 20-frame minion (38x960)
    "Buff_355.png",  # Mushroom Boi! minion buff icon
    "Buff_393.png",  # Clay Bud minion buff icon
    "Buff_399.png",  # Zapped (Blue Lightning) debuff icon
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
    print(f"Copied {copied} Flint/Lightning/Dead Cells minion sprites.")


if __name__ == "__main__":
    main()
