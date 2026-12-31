#!/usr/bin/env python3
"""Copy vanilla 1.4.6.2 projectile sprites used by the catalogued magic weapons.

Sources come from the local, gitignored ``vanilla-resource/Images`` reference;
runtime code only loads ``res://resources/images``.

Run after updating vanilla-resource/ or on a clean checkout:

    python3 scripts/copy_magic_weapon_sprites.py
"""

from __future__ import annotations

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VANILLA = ROOT / "vanilla-resource" / "Images"
DEST = ROOT / "resources" / "images"

# Space Gun (20), Demon Scythe (45), Magic Dagger (93), Crystal Storm (94),
# Cursed Flames (95), Unholy Trident (114), gem staves (121..126, 597),
# Flower of Frost (253), Poison/Venom Fang (265/355), Golden Shower (280),
# Frost Staff (359), Sky Fracture (660).
PROJECTILE_IDS = [
    20,
    27,
    45,
    76,
    77,
    78,
    93,
    94,
    95,
    114,
    121,
    122,
    123,
    124,
    125,
    126,
    150,
    181,
    189,
    206,
    237,
    238,
    239,
    253,
    254,
    265,
    280,
    355,
    359,
    476,
    482,
    494,
    496,
    510,
    511,
    512,
    513,
    597,
    660,
    954,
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
        # Preserve existing tracked project assets (e.g. Projectile_238 is already checked in).
        if dst.exists():
            continue
        shutil.copyfile(src, dst)
        copied += 1
    print(
        f"Copied {copied} new magic-weapon projectile sprites to {DEST.relative_to(ROOT)} "
        f"({len(PROJECTILE_IDS) - copied} already present)"
    )


if __name__ == "__main__":
    main()
