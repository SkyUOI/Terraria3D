#!/usr/bin/env python3
"""Import every vanilla 1.4.6.2 music cue into ``resources/music``.

``vanilla-resource/`` stores the extracted tracks as ``NN <Name>.wav``.  The
runtime uses ``03 Overworld Day.ogg`` / ``01 Overworld Night.ogg`` for cues
1/3 and ``Music_<cue>.ogg`` for every other MusicID (2, 4..104).  Existing OGG
files are kept untouched; missing cues (currently 28, 45, 50 and 102) are
transcoded with ffmpeg using the same libvorbis quality as prepare_music.sh.

Usage:
    python scripts/import_vanilla_music.py
"""

from __future__ import annotations

import re
import shutil
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SOURCE = ROOT / "vanilla-resource"
TARGET = ROOT / "resources" / "music"
CUE_COUNT = 104
SPECIAL_TARGETS = {1: "03 Overworld Day.ogg", 3: "01 Overworld Night.ogg"}


def target_name(cue: int) -> str:
    return SPECIAL_TARGETS.get(cue, f"Music_{cue}.ogg")


def collect_sources() -> dict[int, Path]:
    sources: dict[int, Path] = {}
    for path in sorted(SOURCE.glob("*.wav")):
        match = re.match(r"^(\d+)\s+", path.name)
        if not match:
            continue
        cue = int(match.group(1))
        if 1 <= cue <= CUE_COUNT:
            sources.setdefault(cue, path)
    return sources


def main() -> int:
    if shutil.which("ffmpeg") is None:
        print(
            "ERROR: ffmpeg is required to transcode vanilla music WAVs.",
            file=sys.stderr,
        )
        return 1
    sources = collect_sources()
    missing_sources = [cue for cue in range(1, CUE_COUNT + 1) if cue not in sources]
    if missing_sources:
        print(
            "ERROR: missing vanilla music WAV sources for cues: "
            + ", ".join(str(cue) for cue in missing_sources),
            file=sys.stderr,
        )
        return 1

    TARGET.mkdir(parents=True, exist_ok=True)
    converted: list[int] = []
    for cue in range(1, CUE_COUNT + 1):
        destination = TARGET / target_name(cue)
        if destination.exists():
            continue
        source = sources[cue]
        print(f"Converting cue {cue}: {source.name} -> {destination.name}")
        subprocess.run(
            [
                "ffmpeg",
                "-n",
                "-loglevel",
                "error",
                "-i",
                str(source),
                "-c:a",
                "libvorbis",
                "-q:a",
                "5",
                str(destination),
            ],
            check=True,
        )
        converted.append(cue)

    missing_targets = [
        cue
        for cue in range(1, CUE_COUNT + 1)
        if not (TARGET / target_name(cue)).exists()
    ]
    if missing_targets:
        print(
            "ERROR: music targets still missing after import: "
            + ", ".join(str(cue) for cue in missing_targets),
            file=sys.stderr,
        )
        return 1
    print(
        f"Vanilla music catalog ready: {CUE_COUNT}/{CUE_COUNT} cues, "
        f"{len(converted)} converted ({', '.join(str(c) for c in converted) or 'none'})."
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
