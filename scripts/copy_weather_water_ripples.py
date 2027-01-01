#!/usr/bin/env python3
"""Copy vanilla 1.4.6.2 Misc/Ripples.png for WaterShaderData ripple quads.

Offline authoring script only. Mirrors Vanilla WaterShaderData's Ripples texture
into runtime resources/images/weather/WaterRipples.png.
"""

from __future__ import annotations

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SOURCE = ROOT / "vanilla-resource" / "Images" / "Misc" / "Ripples.png"
DEST = ROOT / "resources" / "images" / "weather" / "WaterRipples.png"


def main() -> None:
    DEST.parent.mkdir(parents=True, exist_ok=True)
    if not SOURCE.is_file():
        raise FileNotFoundError(f"Missing vanilla water ripples texture: {SOURCE}")
    shutil.copyfile(SOURCE, DEST)
    print(f"copied {SOURCE.relative_to(ROOT)} -> {DEST.relative_to(ROOT)}")


if __name__ == "__main__":
    main()
