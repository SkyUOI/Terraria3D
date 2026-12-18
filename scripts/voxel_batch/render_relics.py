"""Render a five-second loop from the animation tracks in the approved candidates."""

import shutil
import subprocess
from pathlib import Path

from batch import preview_command
from relics import OUT

if __name__ == "__main__":
    shutil.copy(Path(__file__).with_name("relic_preview.gd.txt"), OUT / "preview.gd")
    subprocess.run(preview_command("1280x720"), cwd=OUT, check=True)
    subprocess.run(
        [
            "ffmpeg",
            "-v",
            "error",
            "-y",
            "-framerate",
            "24",
            "-i",
            "frames/%03d.png",
            "-frames:v",
            "120",
            "-c:v",
            "libx264",
            "-threads",
            "4",
            "-pix_fmt",
            "yuv420p",
            "-crf",
            "15",
            "-movflags",
            "+faststart",
            "relics.mp4",
        ],
        cwd=OUT,
        check=True,
    )
