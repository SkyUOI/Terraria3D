#!/usr/bin/env python3
"""Copy vanilla 1.4.6.2 sprites for hardmode ore armor set bonuses."""

from __future__ import annotations

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VANILLA = ROOT / "vanilla-resource" / "Images"
DEST = ROOT / "resources" / "images"

SPRITES = [
    "Projectile_221.png",  # Orichalcum petal (3-frame vertical 20x60)
    "Projectile_908.png",  # Titanium Storm shard (12-frame horizontal 288x28)
    "Buff_58.png",  # RapidHealing
    "Buff_306.png",  # TitaniumStorm "Titanium Barrier"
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
    print(f"Copied {copied} hardmode armor set sprites.")


if __name__ == "__main__":
    main()
