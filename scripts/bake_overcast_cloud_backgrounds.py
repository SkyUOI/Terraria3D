#!/usr/bin/env python3
"""Copy vanilla Main.cloudBG[0..1] (Background_112/113) overcast cloud layers.

Offline authoring script only. Runtime code loads exclusively from
res://resources/images/world_style/overcast_far.png / overcast_near.png.
"""

from __future__ import annotations

import shutil
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parent.parent
VANILLA_IMAGES = REPO_ROOT / "vanilla-resource" / "Images"
OUT_DIR = REPO_ROOT / "resources" / "images" / "world_style"

LAYERS = [
    ("Background_112.png", "overcast_far.png"),
    ("Background_113.png", "overcast_near.png"),
]


def main() -> None:
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    for source_name, output_name in LAYERS:
        source = VANILLA_IMAGES / source_name
        if not source.is_file():
            raise FileNotFoundError(f"Missing vanilla overcast layer: {source}")
        shutil.copyfile(source, OUT_DIR / output_name)
        print(f"copied {source_name} -> {OUT_DIR / output_name}")


if __name__ == "__main__":
    main()
