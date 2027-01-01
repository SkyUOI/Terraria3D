#!/usr/bin/env python3
"""Copy vanilla NPC_583/584/585 fairy critter sprite sheets into resources/images."""

from pathlib import Path
import shutil

ROOT = Path(__file__).resolve().parents[1]
SRC = ROOT / "vanilla-resource" / "Images"
DST = ROOT / "resources" / "images"
for sheet in ("NPC_583.png", "NPC_584.png", "NPC_585.png"):
    source = SRC / sheet
    if not source.exists():
        raise SystemExit(f"missing {source}")
    DST.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(source, DST / sheet)
    print(f"copied {sheet}")
