#!/usr/bin/env python3
"""Copy vanilla 1.4.6.2 sprites for Ruinous Staff, Killing Deck, Barnacle Staff and Swarm Grenade."""

from __future__ import annotations

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VANILLA = ROOT / "vanilla-resource" / "Images"
DEST = ROOT / "resources" / "images"

SPRITES = [
    "Projectile_1119.png",  # Ruinous Staff forbidden minion 9-frame sheet (28x324)
    "Projectile_1120.png",  # Ruinous Staff shot (72x72)
    "Projectile_1024.png",  # Killing Deck card 8-frame sheet (18x144)
    "Projectile_1025.png",  # Barnacle sentry 4-frame sheet (46x248)
    "Projectile_1026.png",  # Barnacle shot 4-frame sheet (30x72)
    "Projectile_1027.png",  # Swarm Biter pet 5-frame sheet (38x170)
    "Buff_356.png",  # DeadCellsSwarmBiter buff icon
    "Buff_394.png",  # ForbiddenMinion buff icon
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
    print(f"Copied {copied} Ruinous/Killing/Barnacle/Swarm sprites.")


if __name__ == "__main__":
    main()
