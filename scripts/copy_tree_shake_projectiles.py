#!/usr/bin/env python3
"""Copy the three Tree Shake hazard projectile sprites from the local vanilla 1.4.6.2
reference into the runtime resources tree.

- Projectile_1136.png: TrapBomb (For the Worthy default Tree Shake bomb)
- Projectile_75.png: HappyBomb (Tenth Anniversary non-Remix Tree Shake bomb)
- Projectile_655.png: BeeHive (Jungle Tree Shake rolling hive)

Runtime code only loads res://resources/images; vanilla-resource stays offline.

Run after updating vanilla-resource/ or on a clean checkout:

    python3 scripts/copy_tree_shake_projectiles.py
"""

from __future__ import annotations

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VANILLA = ROOT / "vanilla-resource" / "Images"
DEST = ROOT / "resources" / "images"
NAMES = ["Projectile_1136.png", "Projectile_75.png", "Projectile_655.png"]


def main() -> None:
    DEST.mkdir(parents=True, exist_ok=True)
    for name in NAMES:
        src = VANILLA / name
        if not src.exists():
            raise SystemExit(f"Missing vanilla projectile sprite: {src}")
        shutil.copyfile(src, DEST / name)
    print(
        f"Copied {len(NAMES)} Tree Shake projectile sprites to {DEST.relative_to(ROOT)}"
    )


if __name__ == "__main__":
    main()
