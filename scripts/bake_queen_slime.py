#!/usr/bin/env python3
"""Bake the vanilla Queen Slime (NPC_657) gel shader palette into the copied sheet.

Terraria's 1.4.8.5 Queen Slime sprite is a low-color translucent green/orange
sheet that the game's `GameShaders.Misc["QueenSlime"]` recolors into pink/lilac
gel with cyan highlights at draw time. Terraria3D renders the sprite through
the HD-2D alpha-scissor material, so we deterministically recolor the copied
PNG at asset-prepare time to approximate that look while keeping the authentic
2-column x 16-row / 24-frame layout and pixel silhouette.
"""
from __future__ import annotations

import sys
from pathlib import Path

from PIL import Image

PALETTE = {
    (38, 88, 0): (205, 120, 235),
    (64, 88, 0): (232, 158, 246),
    (139, 64, 0): (132, 86, 214),
    (189, 39, 0): (120, 205, 250),
    (39, 0, 0): (74, 44, 122),
    (97, 80, 0): (255, 214, 246),
    (24, 0, 0): (52, 30, 92),
    (33, 119, 0): (250, 196, 255),
    (39, 88, 0): (205, 120, 235),
}
# Keep re-baking (e.g. prepare_assets.sh run after an earlier bake) idempotent.
PALETTE.update({color: color for color in set(PALETTE.values())})


def bake(path: Path) -> None:
    image = Image.open(path).convert("RGBA")
    out = Image.new("RGBA", image.size, (0, 0, 0, 0))
    pixels = image.load()
    out_pixels = out.load()
    for y in range(image.height):
        for x in range(image.width):
            r, g, b, a = pixels[x, y]
            if a == 0:
                continue
            mapped = PALETTE.get((r, g, b))
            if mapped is None:
                # Fallback hue approximation for any extra palette entries.
                if g > r and g > b:
                    mapped = (205, 120, 235)
                elif r > g and g > b:
                    mapped = (132, 86, 214)
                else:
                    mapped = (120, 205, 250)
            out_pixels[x, y] = (mapped[0], mapped[1], mapped[2], 255)
    out.save(path)


if __name__ == "__main__":
    if len(sys.argv) != 2:
        raise SystemExit("usage: bake_queen_slime.py <resources/images/NPC_657.png>")
    bake(Path(sys.argv[1]))
