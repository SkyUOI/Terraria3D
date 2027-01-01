#!/usr/bin/env python3
"""Copy vanilla 1.4.6.2 sprites for unique whip tag/buff effects."""

from __future__ import annotations

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VANILLA = ROOT / "vanilla-resource" / "Images"
DEST = ROOT / "resources" / "images"

SPRITES = [
    "Projectile_916.png",  # Dark Harvest black lightning (6-frame 22x132; existing copy kept current)
    "Projectile_918.png",  # Firecracker fire explosion (single-frame 120x24 flash)
    "Projectile_1037.png",  # Starcrash MeteorWhip falling meteor (single-frame 36x36)
    "Projectile_1038.png",  # Vulgar Display of Flower petal (8-frame 18x160)
    "Projectile_1039.png",  # Constellation whip star (single-frame 36x36)
    "Projectile_1045.png",  # Possession Moon Lord whip proc (4-frame 18x72)
    "Projectile_917.png",  # CoolWhip snowflake minion (single-frame 46x46)
    "Projectile_1036.png",  # CobWhip tiny spider (4-frame 24x56)
    "Buff_312.png",  # CoolWhipPlayerBuff "A Nice Buff" (buff 312)
    "Buff_365.png",  # CobWhipPlayerBuff "Whip Spider" (buff 365)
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
            if name == "Projectile_916.png":
                continue
            continue
        shutil.copy2(src, dst)
        copied += 1
    print(f"Copied {copied} whip tag proc sprites.")


if __name__ == "__main__":
    main()
