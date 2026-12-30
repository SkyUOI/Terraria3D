#!/usr/bin/env python3
"""Bake calm-day weather critter sprites from vanilla NPC sheets.

- NPC_669.png (Stinkbug, 8 frames of 26x20): copied as-is.
- NPC_444.png (GoldButterfly, 3 frames of 24x24): vanilla sheet is 24x74 with
  two blank padding rows; trim to 24x72 so frame slicing is exact.
- NPC_356_Monarch.png (Butterfly style 1 of 8): first 3 frames (24x72) of the
  24-frame 24x576 sheet. Other butterfly styles remain a documented deviation.

Offline authoring script only. Runtime loads only res://resources/images/*.
"""

from __future__ import annotations

import shutil
from pathlib import Path

from PIL import Image

REPO_ROOT = Path(__file__).resolve().parent.parent
VANILLA_IMAGES = REPO_ROOT / "vanilla-resource" / "Images"
OUT_DIR = REPO_ROOT / "resources" / "images"


def crop_frames(source_name: str, output_name: str, frames: int) -> None:
    source = VANILLA_IMAGES / source_name
    if not source.is_file():
        raise FileNotFoundError(f"Missing vanilla critter sheet: {source}")
    image = Image.open(source).convert("RGBA")
    width, height = image.size
    frame_height = height // frames if source_name == "NPC_356.png" else 24
    # NPC_356: first 3 of 24 frames are Monarch (style 1); NPC_444 has 2 blank rows.
    target_height = frame_height * min(frames, 3)
    trimmed = image.crop((0, 0, width, target_height))
    trimmed.save(OUT_DIR / output_name)
    print(
        f"baked {source_name} -> {OUT_DIR / output_name} ({trimmed.size[0]}x{trimmed.size[1]})"
    )


def main() -> None:
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    stinkbug_src = VANILLA_IMAGES / "NPC_669.png"
    if not stinkbug_src.is_file():
        raise FileNotFoundError(f"Missing vanilla critter sheet: {stinkbug_src}")
    shutil.copyfile(stinkbug_src, OUT_DIR / "NPC_669.png")
    print(f"copied NPC_669.png -> {OUT_DIR / 'NPC_669.png'}")
    crop_frames("NPC_444.png", "NPC_444.png", 3)
    crop_frames("NPC_356.png", "NPC_356_Monarch.png", 24)


if __name__ == "__main__":
    main()
