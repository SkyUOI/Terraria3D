#!/usr/bin/env python3
"""Copy missing vanilla Terraria 1.4.6.2 hairstyle and Stylist window sprites.

Source reference: vanilla-resource/Images (gitignored, never loaded at runtime).
Runtime copies live under resources/images and are imported by Godot. Existing project
textures are left untouched; only missing files are copied.
"""

from pathlib import Path
import shutil

ROOT = Path(__file__).resolve().parent.parent
SRC = ROOT / "vanilla-resource" / "Images"
DST = ROOT / "resources" / "images"

WINDOW_TEXTURES = ["HairStyleBack", "Hue", "ColorBar", "ColorBlip"]


def copy_texture(name: str) -> bool:
    src = SRC / f"{name}.png"
    dst = DST / f"{name}.png"
    if not src.exists():
        raise SystemExit(f"missing source texture: {src}")
    if dst.exists():
        return False
    shutil.copy2(src, dst)
    return True


def main() -> None:
    copied: list[str] = []
    for i in range(1, 229):
        if copy_texture(f"Player_Hair_{i}"):
            copied.append(f"Player_Hair_{i}.png")
    for name in WINDOW_TEXTURES:
        if copy_texture(name):
            copied.append(f"{name}.png")
    print(f"Copied {len(copied)} vanilla hair assets into resources/images")


if __name__ == "__main__":
    main()
