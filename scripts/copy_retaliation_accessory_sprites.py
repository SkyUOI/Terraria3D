#!/usr/bin/env python3
"""Copy vanilla 1.4.6.2 retaliation-accessory sprites from the local gitignored
``vanilla-resource`` reference into runtime ``resources/images``.

Covers Buff_48 (Honey), Buff_63 (Panic) and the Star Cloak clothing star
projectiles 723 (Mana Cloak), 724 (Bee Cloak), 725 (Star Veil),
726 (Star Cloak) and 1133 (Druidic Serpent Cloak).

Run on a clean checkout:

    python3 scripts/copy_retaliation_accessory_sprites.py
"""

from __future__ import annotations

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VANILLA = ROOT / "vanilla-resource" / "Images"
DEST = ROOT / "resources" / "images"

SPRITE_NAMES = [
    "Buff_48.png",
    "Buff_63.png",
    "Projectile_723.png",
    "Projectile_724.png",
    "Projectile_725.png",
    "Projectile_726.png",
    "Projectile_1133.png",
]


def main() -> None:
    DEST.mkdir(parents=True, exist_ok=True)
    copied = 0
    for name in SPRITE_NAMES:
        src = VANILLA / name
        dst = DEST / name
        if not src.exists():
            raise SystemExit(f"Missing vanilla sprite: {src}")
        if dst.exists():
            continue
        shutil.copyfile(src, dst)
        copied += 1
    print(
        f"Copied {copied} new retaliation accessory sprites to {DEST.relative_to(ROOT)} "
        f"({len(SPRITE_NAMES) - copied} already present)"
    )


if __name__ == "__main__":
    main()
