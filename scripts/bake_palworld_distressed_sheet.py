#!/usr/bin/env python3
"""Bake the runtime vertical strip for NPC 696 PalworldFoxsparksDistressed.

Vanilla NPC_696.png is a 6x27 grid of 64x46 cells drawn through Main.DrawNPC's
custom type-696 path. The gameplay-relevant frames are three vertical runs of
8 frames each in columns 1 (idle, ai[0]==0), 0 (waiting, ai[0]==1) and 5
(reward, ai[0]==2). Hd2dSprite expects a single vertical strip, so crop those
24 frames into resources/images/NPC_696_Distressed.png. The original
resources/images/NPC_696.png is kept untouched for source parity.
"""

from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
SOURCE = ROOT / "vanilla-resource" / "Images" / "NPC_696.png"
TARGET = ROOT / "resources" / "images" / "NPC_696_Distressed.png"

CELL_W = 64
CELL_H = 46
COLUMNS = 6
ROWS = 27
FRAMES_PER_COLUMN = 8


def main() -> None:
    sheet = Image.open(SOURCE).convert("RGBA")
    assert sheet.size == (COLUMNS * CELL_W, ROWS * CELL_H), sheet.size
    columns = (1, 0, 5)  # idle, waiting, reward
    output = Image.new(
        "RGBA", (CELL_W, CELL_H * FRAMES_PER_COLUMN * len(columns)), (0, 0, 0, 0)
    )
    out_y = 0
    for column in columns:
        for row in range(FRAMES_PER_COLUMN):
            frame = sheet.crop(
                (
                    column * CELL_W,
                    row * CELL_H,
                    (column + 1) * CELL_W,
                    (row + 1) * CELL_H,
                )
            )
            output.paste(frame, (0, out_y))
            out_y += CELL_H
    TARGET.parent.mkdir(parents=True, exist_ok=True)
    output.save(TARGET)
    print(f"Wrote {TARGET.relative_to(ROOT)} {output.size} (24 frames)")


if __name__ == "__main__":
    main()
