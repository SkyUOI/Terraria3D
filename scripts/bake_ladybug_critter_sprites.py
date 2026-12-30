#!/usr/bin/env python3
"""Copy vanilla NPC_604/605 (LadyBug/GoldLadyBug) critter sprite sheets.

Offline authoring script only. Runtime code loads exclusively from
res://resources/images/NPC_604.png and NPC_605.png.
"""

from __future__ import annotations

import shutil
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parent.parent
VANILLA_IMAGES = REPO_ROOT / "vanilla-resource" / "Images"
OUT_DIR = REPO_ROOT / "resources" / "images"

SPRITES = [
    ("NPC_604.png", "NPC_604.png"),
    ("NPC_605.png", "NPC_605.png"),
]


def main() -> None:
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    for source_name, output_name in SPRITES:
        source = VANILLA_IMAGES / source_name
        if not source.is_file():
            raise FileNotFoundError(f"Missing vanilla critter sprite: {source}")
        shutil.copyfile(source, OUT_DIR / output_name)
        print(f"copied {source_name} -> {OUT_DIR / output_name}")


if __name__ == "__main__":
    main()
