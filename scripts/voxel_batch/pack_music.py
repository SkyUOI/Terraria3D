"""Bake tile 139 with its playing mesh and Music_N cue. Requires ffmpeg."""

import csv
import json
import re
import shutil
import subprocess
from concurrent.futures import ThreadPoolExecutor

from mechanical import IMG, ROOT, SRC
from musicboxes import OUT, candidates
from pack_drops import install

# One-based wave indices from Terraria Content/Sound Bank.xsb simple cues.
# The local WAV extraction names files by wave order, not Music_N.
WAVES = {1: 3, 3: 1, 4: 12, 5: 4, 6: 5, 7: 6, 8: 7, 9: 8, 10: 9, 11: 10, 12: 11}


def cues():
    tracks = {
        int(s): int(k)
        for s, k in re.findall(
            r"ActiveMusicBox == (\d+)\)\s*newMusic = (\d+);",
            (SRC / "Main.cs").read_text(),
        )
    }
    if set(tracks) != set(range(100)) or len(set(tracks.values())) != 100:
        raise ValueError("Unexpected Main music cue mapping")
    tracks[100] = 0  # SceneMetrics.MusicBoxSilence
    return {str(k): tracks[s] for k, _, s in candidates()}


def encode(cue):
    if cue in (0, 1, 3):
        return  # Silence and DayCycle's existing day/night tracks.
    wave = WAVES.get(cue, cue)
    (source,) = IMG.parent.glob(f"{wave:02} *.wav")
    target = ROOT / f"resources/music/Music_{cue}.ogg"
    if target.is_file() and target.stat().st_mtime > source.stat().st_mtime:
        return
    tmp = OUT / target.name
    subprocess.run(
        [
            "ffmpeg",
            "-v",
            "error",
            "-y",
            "-i",
            source,
            "-c:a",
            "libvorbis",
            "-q:a",
            "4",
            tmp,
        ],
        check=True,
    )
    tmp.replace(target)


if __name__ == "__main__":
    tracks = cues()
    with (OUT / "playing/checks.csv").open() as f:
        if {
            r["id"] for r in csv.DictReader(f) if r["status"] == "visual_review"
        } != set(tracks):
            raise ValueError("Incomplete playing batch")
    (OUT / "music.json").write_text(json.dumps(tracks))
    install(OUT, 101)
    shutil.copy(IMG.parent / "Sounds/Mech_0.wav", ROOT / "resources/sounds/Mech_0.wav")
    with ThreadPoolExecutor(max_workers=4) as pool:
        list(pool.map(encode, tracks.values()))
