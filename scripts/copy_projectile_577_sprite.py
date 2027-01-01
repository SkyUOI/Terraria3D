#!/usr/bin/env python3
"""Copy the vanilla 1.4.6.2 Projectile 577 (Storm Diver vortex bolt) sprite.

Source comes from the local, gitignored ``vanilla-resource/Images`` reference;
runtime code only loads ``res://resources/images``.

Run after updating vanilla-resource/ or on a clean checkout:

    python3 scripts/copy_projectile_577_sprite.py
"""

from __future__ import annotations

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SRC = ROOT / "vanilla-resource" / "Images" / "Projectile_577.png"
DST_DIR = ROOT / "resources" / "images"
DST = DST_DIR / "Projectile_577.png"


def main() -> None:
    if not SRC.exists():
        raise SystemExit(f"Missing vanilla projectile sprite: {SRC}")
    DST_DIR.mkdir(parents=True, exist_ok=True)
    if DST.exists():
        print(f"{DST.relative_to(ROOT)} already present")
        return
    shutil.copyfile(SRC, DST)
    print(f"Copied Projectile_577.png to {DST.relative_to(ROOT)}")


if __name__ == "__main__":
    main()
