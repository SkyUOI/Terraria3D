#!/usr/bin/env python3
"""Copy vanilla 1.4.6.2 Aurora shader textures from local vanilla-resource.

Offline authoring script only. Mirrors Misc/Aurora's UseImage0(Extra_286) and
UseImage1(Extra_287) into runtime resources/images/weather/.
"""

from __future__ import annotations

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
VANILLA = ROOT / "vanilla-resource" / "Images"
DEST = ROOT / "resources" / "images" / "weather"
ASSETS = {
    "Extra_286.png": "AuroraNoise.png",
    "Extra_287.png": "AuroraShape.png",
}


def main() -> None:
    DEST.mkdir(parents=True, exist_ok=True)
    for src_name, dst_name in ASSETS.items():
        src = VANILLA / src_name
        dst = DEST / dst_name
        if not src.is_file():
            raise FileNotFoundError(f"Missing vanilla aurora texture: {src}")
        shutil.copyfile(src, dst)
        print(f"copied {src.relative_to(ROOT)} -> {dst.relative_to(ROOT)}")


if __name__ == "__main__":
    main()
