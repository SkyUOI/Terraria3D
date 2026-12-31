#!/usr/bin/env python3
"""Import every vanilla 1.4.6.2 music cue into ``resources/music``.

``vanilla-resource/`` stores the extracted tracks as ``NN <Name>.wav``.  The
runtime uses ``03 Overworld Day.ogg`` / ``01 Overworld Night.ogg`` for cues
1/3 and ``Music_<cue>.ogg`` for every other MusicID (2, 4..104).  Existing OGG
files are kept untouched unless ``--force`` is passed; missing cues are
transcoded with ffmpeg using the same libvorbis quality as prepare_music.sh.

Usage:
    python scripts/import_vanilla_music.py
    python scripts/import_vanilla_music.py --force
"""

from __future__ import annotations

import argparse
import array
import re
import shutil
import subprocess
import sys
import wave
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


def validate_wav_source(path: Path) -> None:
    """Reject XACT ADPCM extracts with extreme DC bias (unsigned-nibble bug).

    TConvert 1.0.2.1's old MSADPCM decoder treated negative nibbles as
    unsigned bytes, saturating music to +32767 and producing clipped static.
    A healthy music WAV has near-zero mean; the broken files are ~+0.87.
    """
    with wave.open(str(path), "rb") as wav:
        if wav.getsampwidth() != 2 or wav.getnchannels() != 2:
            return
        frames = wav.readframes(wav.getframerate())
    samples = array.array("h")
    samples.frombytes(frames)
    if sys.byteorder == "big":
        samples.byteswap()
    if not samples:
        raise SystemExit(f"ERROR: {path.name} contains no audio samples.")
    mean = sum(samples) / (len(samples) * 32768.0)
    if abs(mean) > 0.1:
        raise SystemExit(
            f"ERROR: {path.name} has DC offset {mean:+.3f}; this is a broken "
            "XACT ADPCM extract (clipped static). Re-extract Wave Bank.xwb "
            "with a fixed signed-nibble MSADPCM decoder, then re-run.",
        )


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "--force",
        action="store_true",
        help="re-transcode cues whose target OGG already exists",
    )
    args = parser.parse_args(argv)
    force = args.force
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

    for source in sources.values():
        validate_wav_source(source)

    TARGET.mkdir(parents=True, exist_ok=True)
    converted: list[int] = []
    for cue in range(1, CUE_COUNT + 1):
        destination = TARGET / target_name(cue)
        if destination.exists() and not force:
            continue
        source = sources[cue]
        print(f"Converting cue {cue}: {source.name} -> {destination.name}")
        subprocess.run(
            [
                "ffmpeg",
                "-y" if force else "-n",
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
