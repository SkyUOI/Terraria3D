#!/usr/bin/env python3
"""Copy the vanilla 1.4.6.2 Rain.png sheet from the local gitignored
``vanilla-resource/Images`` reference into ``resources/images/weather``.

The sheet is 168x42 with 42 4x40 frames (2px drawn width) selected in vanilla by
``Main.DrawRain`` using ``rain.type * 4`` where ``rain.type = waterStyle * 3 + rand(3)``.

Run after updating vanilla-resource/ or on a clean checkout:

    python3 scripts/copy_weather_rain_sprite.py
"""

from __future__ import annotations

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VANILLA = ROOT / "vanilla-resource" / "Images"
DEST = ROOT / "resources" / "images" / "weather"


def main() -> None:
    DEST.mkdir(parents=True, exist_ok=True)
    src = VANILLA / "Rain.png"
    dst = DEST / "Rain.png"
    if not src.exists():
        raise SystemExit(f"Missing vanilla rain sprite: {src}")
    if dst.exists():
        print(f"Already present: {dst.relative_to(ROOT)}")
        return
    shutil.copyfile(src, dst)
    print(f"Copied vanilla rain sprite to {dst.relative_to(ROOT)}")


if __name__ == "__main__":
    main()
