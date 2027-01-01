#!/usr/bin/env python3
"""Copy vanilla 1.4.6.2 Bone Rattle / Eater's Bone pet sprites and buff icons."""

from __future__ import annotations

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VANILLA = ROOT / "vanilla-resource" / "Images"
DEST = ROOT / "resources" / "images"

# Projectile 499 Baby Face Monster (50x600, 12 frames), Projectile 175 Baby Eater
# (34x112, 2 frames), plus Buff 154 / Buff 45 icons.
SPRITES = [
    "Projectile_499.png",
    "Projectile_175.png",
    "Buff_154.png",
    "Buff_45.png",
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
    print(f"Copied {copied} Bone Rattle / Eater's Bone pet sprites.")


if __name__ == "__main__":
    main()
