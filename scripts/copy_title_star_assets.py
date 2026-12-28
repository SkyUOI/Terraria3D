#!/usr/bin/env python3
"""Copy vanilla title-screen star sprites into runtime resources.

Source reference: vanilla-resource/Images/Star_0..3.png (gitignored, never loaded
at runtime). Runtime MenuStarfield loads res://resources/images/Star_*.png.
"""

import shutil
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SRC = ROOT / "vanilla-resource" / "Images"
DST = ROOT / "resources" / "images"


def main() -> int:
    if not SRC.is_dir():
        print(f"Missing vanilla source image directory: {SRC}", file=sys.stderr)
        return 1
    DST.mkdir(parents=True, exist_ok=True)
    for index in range(4):
        src = SRC / f"Star_{index}.png"
        if not src.is_file():
            print(f"Missing vanilla star sprite: {src}", file=sys.stderr)
            return 1
        shutil.copyfile(src, DST / f"Star_{index}.png")
        print(f"Copied Star_{index}.png")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
