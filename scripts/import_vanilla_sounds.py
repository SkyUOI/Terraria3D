#!/usr/bin/env python3
"""Copy the complete vanilla 1.4.6.2 sound catalog into ``resources/sounds``.

Vanilla stores legacy numbered effects (``Item_1.wav``, ``NPC_Hit_1.wav`` ...)
at ``Sounds/*.wav`` and named trackable/custom effects (``dd2_*``, ``deerclops_*``,
``player_hit_*`` ...) at ``Sounds/Custom/*.wav``.  Runtime code in this project
addresses every effect by flat name under ``res://resources/sounds`` so both
directories are flattened into one namespace (vanilla names do not collide).
Existing files are verified byte-for-byte but never rewritten.

Usage:
    python scripts/import_vanilla_sounds.py
"""

from __future__ import annotations

import filecmp
import shutil
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SOURCE_ROOT = ROOT / "vanilla-resource" / "Sounds"
TARGET = ROOT / "resources" / "sounds"


def collect_sources() -> dict[str, Path]:
    sources: dict[str, Path] = {}
    for directory in (SOURCE_ROOT, SOURCE_ROOT / "Custom"):
        if not directory.is_dir():
            raise FileNotFoundError(f"Missing vanilla sound directory: {directory}")
        for path in sorted(directory.glob("*.wav")):
            if path.stem in sources:
                raise RuntimeError(
                    f"Duplicate vanilla sound name {path.stem!r}: "
                    f"{sources[path.stem]} and {path}"
                )
            sources[path.stem] = path
    return sources


def main() -> int:
    sources = collect_sources()
    TARGET.mkdir(parents=True, exist_ok=True)
    copied = 0
    verified = 0
    for name, source in sorted(sources.items()):
        destination = TARGET / f"{name}.wav"
        if destination.exists():
            if not filecmp.cmp(source, destination, shallow=False):
                print(
                    f"ERROR: existing {destination.relative_to(ROOT)} differs from "
                    f"{source.relative_to(ROOT)}; refusing to overwrite",
                    file=sys.stderr,
                )
                return 1
            verified += 1
            continue
        shutil.copy2(source, destination)
        copied += 1

    extras = sorted(
        path.name for path in TARGET.glob("*.wav") if path.stem not in sources
    )
    if extras:
        print(
            f"ERROR: resources/sounds contains non-vanilla WAVs: {', '.join(extras)}",
            file=sys.stderr,
        )
        return 1
    print(
        f"Vanilla sound catalog ready: {len(sources)} WAVs "
        f"({copied} copied, {verified} verified, 0 extra)."
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
