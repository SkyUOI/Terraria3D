#!/usr/bin/env python3
"""Copy vanilla 1.4.6.2 phaseblade/phasesaber projectile and glow mask sprites."""

from __future__ import annotations

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VANILLA = ROOT / "vanilla-resource" / "Images"
DEST = ROOT / "resources" / "images"

SPRITES = [
    *[
        f"Projectile_{n}.png"
        for n in list(range(1059, 1073)) + [1075, 1076, 1101, 1102]
    ],
    "Glow_372.png",  # Rainbow Phaseblade glow mask (48x48)
    "Glow_373.png",  # Rainbow Phasesaber glow mask (56x56)
]


def main() -> None:
    DEST.mkdir(parents=True, exist_ok=True)
    copied = 0
    for name in SPRITES:
        src = VANILLA / name
        dst = DEST / name
        if not src.exists():
            raise SystemExit(f"Missing vanilla sprite: {src}")
        if dst.exists():
            continue
        shutil.copy2(src, dst)
        copied += 1
    print(f"Copied {copied} phaseblade/phasesaber sprites.")


if __name__ == "__main__":
    main()
