#!/usr/bin/env python3
"""Copy vanilla 1.4.6.2 Fallen Star disappearance gore sprites from the local
gitignored ``vanilla-resource/Images`` reference into ``resources/images``.

Vanilla WorldItem.DespawnIfMeetingConditions spawns GoreID 16 (gold star
fragment) and GoreID 17 (blue star fragment) when Item 75 despawns at daybreak.

Run after updating vanilla-resource/ or on a clean checkout:

    python3 scripts/copy_fallen_star_gore_sprites.py
"""

from __future__ import annotations

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VANILLA = ROOT / "vanilla-resource" / "Images"
DEST = ROOT / "resources" / "images"

# GoreID 16 (gold) and 17 (blue) star fragments.
GORE_IDS = [16, 17]


def main() -> None:
    DEST.mkdir(parents=True, exist_ok=True)
    copied = 0
    for gore_id in GORE_IDS:
        name = f"Gore_{gore_id}.png"
        src = VANILLA / name
        dst = DEST / name
        if not src.exists():
            raise SystemExit(f"Missing vanilla gore sprite: {src}")
        if dst.exists():
            continue
        shutil.copyfile(src, dst)
        copied += 1
    print(
        f"Copied {copied} new Fallen Star gore sprites to {DEST.relative_to(ROOT)} "
        f"({len(GORE_IDS) - copied} already present)"
    )


if __name__ == "__main__":
    main()
