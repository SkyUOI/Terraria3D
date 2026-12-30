#!/usr/bin/env python3
"""Copy vanilla Images/Misc/noise.png for sandstorm/blizzard screen noise filters.

Offline authoring script only. Runtime code loads exclusively from
res://resources/images/StormNoise.png.
"""

from __future__ import annotations

import shutil
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parent.parent
SOURCE = REPO_ROOT / "vanilla-resource" / "Images" / "Misc" / "noise.png"
OUT = REPO_ROOT / "resources" / "images" / "StormNoise.png"


def main() -> None:
    if not SOURCE.is_file():
        raise FileNotFoundError(f"Missing vanilla noise texture: {SOURCE}")
    OUT.parent.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(SOURCE, OUT)
    print(f"copied {SOURCE} -> {OUT}")


if __name__ == "__main__":
    main()
