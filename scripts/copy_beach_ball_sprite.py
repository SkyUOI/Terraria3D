#!/usr/bin/env python3
"""Copy the vanilla 1.4.6.2 Beach Ball projectile sprite.

Source comes from the local, gitignored ``vanilla-resource/Images`` reference;
runtime code only loads ``res://resources/images``.

Run after updating vanilla-resource/ or on a clean checkout:

    python3 scripts/copy_beach_ball_sprite.py
"""

from __future__ import annotations

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SRC = ROOT / "vanilla-resource" / "Images" / "Projectile_155.png"
DST = ROOT / "resources" / "images" / "Projectile_155.png"


def main() -> None:
    if not SRC.exists():
        raise SystemExit(f"Missing vanilla projectile sprite: {SRC}")
    DST.parent.mkdir(parents=True, exist_ok=True)
    if DST.exists():
        print(f"{DST.relative_to(ROOT)} already present")
        return
    shutil.copyfile(SRC, DST)
    print(f"Copied {SRC.name} to {DST.relative_to(ROOT)}")


if __name__ == "__main__":
    main()
