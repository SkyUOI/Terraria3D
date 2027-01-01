#!/usr/bin/env python3
"""Copy the vanilla 1.4.6.2 Ancient Doom projectile sprite (593) from the local
gitignored ``vanilla-resource/Images`` reference into ``resources/images``.

Run from the repository root:

    python3 scripts/copy_ancient_doom_projectile_sprite.py
"""

from __future__ import annotations

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VANILLA = ROOT / "vanilla-resource" / "Images"
DEST = ROOT / "resources" / "images"
NAME = "Projectile_593.png"


def main() -> None:
    src = VANILLA / NAME
    dst = DEST / NAME
    if not src.exists():
        raise SystemExit(f"Missing vanilla projectile sprite: {src}")
    DEST.mkdir(parents=True, exist_ok=True)
    if not dst.exists():
        shutil.copyfile(src, dst)
        print(f"Copied {NAME} to {DEST.relative_to(ROOT)}")
    else:
        print(f"{NAME} already present in {DEST.relative_to(ROOT)}")


if __name__ == "__main__":
    main()
