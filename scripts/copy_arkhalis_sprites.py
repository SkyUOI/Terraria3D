#!/usr/bin/env python3
"""Copy vanilla 1.4.6.2 Arkhalis/Terragrim held projectile sprite sheets."""

from __future__ import annotations

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VANILLA = ROOT / "vanilla-resource" / "Images"
DEST = ROOT / "resources" / "images"

# Arkhalis 595 and Terragrim 735: 68x1792 (28 frames of 68x64).
PROJECTILE_IDS = [595, 735]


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
    print(f"Copied {copied} Arkhalis/Terragrim projectile sprites.")


if __name__ == "__main__":
    main()
