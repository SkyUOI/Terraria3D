#!/usr/bin/env python3
"""Copy vanilla 1.4.6.2 sword projectile sprites from the local gitignored
``vanilla-resource/Images`` reference into ``resources/images``.

Run after updating vanilla-resource/ or on a clean checkout:

    python3 scripts/copy_sword_beam_sprites.py
"""

from __future__ import annotations

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VANILLA = ROOT / "vanilla-resource" / "Images"
DEST = ROOT / "resources" / "images"

# BeamSword 116, IceBlade 118, Frostbrand 119, EnchantedSword 173,
# IceSickle 263, DeathSickle 274, Seedler pod 483, Seedler seed 484,
# Bladetongue ichor spit 524.
PROJECTILE_IDS = [116, 118, 119, 173, 263, 274, 483, 484, 524]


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
        f"Copied {copied} new sword projectile sprites to {DEST.relative_to(ROOT)} "
        f"({len(PROJECTILE_IDS) - copied} already present)"
    )


if __name__ == "__main__":
    main()
