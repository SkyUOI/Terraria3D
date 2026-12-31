#!/usr/bin/env python3
"""Copy vanilla 1.4.6.2 spear / jousting-lance projectile sprites from the local
gitignored ``vanilla-resource/Images`` reference into ``resources/images``.

Run after updating vanilla-resource/ or on a clean checkout:

    python3 scripts/copy_spear_sprites.py
"""

from __future__ import annotations

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VANILLA = ROOT / "vanilla-resource" / "Images"
DEST = ROOT / "resources" / "images"

# Primary spear projectiles (aiStyle 19):
# DarkLance 46, Trident 47, Spear 49, MythrilHalberd 64, AdamantiteGlaive 66,
# CobaltNaginata 97, Gungnir 105, MushroomSpear 130, TheRottedFork 153,
# PalladiumPike 212, OrichalcumHalberd 215, TitaniumTrident 218,
# ChlorophytePartisan 222, ObsidianSwordfish 367, Swordfish 368, StormSpear 730,
# JoustingLance 877, ShadowJoustingLance 878, HallowJoustingLance 879,
# SlimeSpear 1103.
# Child projectiles: Mushroom 131, Chlorophyte cloud 228, Storm bolt 732,
# Obsidian Swordfish fish 1107/1108/1109.
PROJECTILE_IDS = [
    46,
    47,
    49,
    64,
    66,
    97,
    105,
    130,
    153,
    212,
    215,
    218,
    222,
    367,
    368,
    730,
    877,
    878,
    879,
    1103,
    131,
    228,
    732,
    1107,
    1108,
    1109,
]


def main() -> None:
    DEST.mkdir(parents=True, exist_ok=True)
    copied = 0
    for projectile_id in PROJECTILE_IDS:
        name = f"Projectile_{projectile_id}.png"
        src = VANILLA / name
        dst = DEST / name
        if not src.exists():
            raise SystemExit(f"Missing vanilla projectile sprite: {src}")
        if dst.exists():
            continue
        shutil.copyfile(src, dst)
        copied += 1
    print(
        f"Copied {copied} new spear projectile sprites to {DEST.relative_to(ROOT)} "
        f"({len(PROJECTILE_IDS) - copied} already present)"
    )


if __name__ == "__main__":
    main()
