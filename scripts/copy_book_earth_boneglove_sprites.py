#!/usr/bin/env python3
"""Copy vanilla 1.4.6.2 Book of Skulls, Staff of Earth and Bone Glove sprites."""

from __future__ import annotations

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VANILLA = ROOT / "vanilla-resource" / "Images"
DEST = ROOT / "resources" / "images"

# Projectile 837 Book of Skulls (26x90, 3 frames), 261 Staff of Earth boulder
# (32x32), 532 Bone Glove crossbone (22x22).
PROJECTILE_IDS = [837, 261, 532]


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
        shutil.copy2(src, dst)
        copied += 1
    print(f"Copied {copied} Book of Skulls/Staff of Earth/Bone Glove sprites.")


if __name__ == "__main__":
    main()
