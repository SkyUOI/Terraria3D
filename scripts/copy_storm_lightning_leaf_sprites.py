#!/usr/bin/env python3
"""Copy vanilla 1.4.6.2 storm-lightning leaf projectile sprites (400-402)."""

from __future__ import annotations

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SRC_DIR = ROOT / "vanilla-resource" / "Images"
DST_DIR = ROOT / "resources" / "images"
PROJECTILES = (400, 401, 402)


def main() -> None:
    DST_DIR.mkdir(parents=True, exist_ok=True)
    for projectile_id in PROJECTILES:
        name = f"Projectile_{projectile_id}.png"
        src = SRC_DIR / name
        dst = DST_DIR / name
        if not src.exists():
            raise SystemExit(f"Missing vanilla projectile sprite: {src}")
        if dst.exists():
            print(f"{dst.relative_to(ROOT)} already present")
            continue
        shutil.copyfile(src, dst)
        print(f"Copied {name} to {dst.relative_to(ROOT)}")


if __name__ == "__main__":
    main()
