#!/usr/bin/env python3
"""Copy the vanilla 1.4.6.2 Rainbow Boulder projectile sprites.

Sources come from the local, gitignored ``vanilla-resource/Images`` reference;
runtime code only loads ``res://resources/images``.

Run after updating vanilla-resource/ or on a clean checkout:

    python3 scripts/copy_rainbow_boulder_sprite.py
"""

from __future__ import annotations

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VANILLA = ROOT / "vanilla-resource" / "Images"
DEST = ROOT / "resources" / "images"

# 1047: thrown Rainbow Boulder minigame projectile (5x20 sheet, 100 frames).
# 1090: Friendly Rainbow Boulder pet (single 34x36 frame).
PROJECTILE_IDS = [1047, 1090]
# 382: Friendly Rainbow Boulder pet buff icon (32x32).
BUFF_ICON_IDS = [382]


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
    for buff_id in BUFF_ICON_IDS:
        name = f"Buff_{buff_id}.png"
        src = VANILLA / name
        dst = DEST / name
        if not src.exists():
            raise SystemExit(f"Missing vanilla buff icon: {src}")
        if dst.exists():
            continue
        shutil.copyfile(src, dst)
        copied += 1
    total = len(PROJECTILE_IDS) + len(BUFF_ICON_IDS)
    print(
        f"Copied {copied} new Rainbow Boulder sprites to {DEST.relative_to(ROOT)} "
        f"({total - copied} already present)"
    )


if __name__ == "__main__":
    main()
