"""Build OFF geometry in the lit frame coordinates and pack both into one .res."""

import csv
import json
import re
import shutil
import subprocess
from pathlib import Path

from lights import OUT, SPEC, frame, sculpt
from mechanical import IMG, ROOT, SRC


def color(tile, style):
    source = (SRC / "Graphics/Light/TileLightScanner.cs").read_text()
    block = source.split(f"\n\t\t\t\tcase {tile}:")[-1].split("\n\t\t\t\t\t}")[0]
    label = f"case {style}:"
    rgb = block.split(label if label in block else "default:", 1)[1].split("break;")[0]
    if "Main.demonTorch" in rgb:
        return [0.5, 0.3, 1.0]
    values = re.findall(r"[RGB] = ([0-9.]+)f;", rgb)
    if len(values) != 3:
        raise ValueError((tile, style, rgb))
    return list(map(float, values))


def main():
    off = OUT / "off"
    off.mkdir(exist_ok=True)
    vox = {}
    panes = {}
    info = {}
    for r in csv.DictReader((OUT / "checks.csv").read_text().splitlines()):
        if r["status"] != "visual_review":
            continue
        k = r["id"]
        t, s = int(r["tile"]), int(r["style"])
        q = frame(t, s, unlit=True)
        lit, glow = frame(t, s)
        if r["name"].startswith("Glass"):
            # Transparent pixels in the unlit glass are panes, not missing supports.
            panes[k] = []
            for x in range(q.width):
                for y in range(q.height):
                    if not q.getpixel((x, y))[3] and lit.getpixel((x, y))[3]:
                        panes[k].append((x, q.height - 1 - y))
                        q.putpixel((x, y), lit.getpixel((x, y)))
        vox[k] = sculpt(q, t)
        xy = [sum(v) / len(v) + 0.5 for v in zip(*glow)]
        info[k] = [
            r["name"],
            color(t, s),
            [xy[0] - q.width / 2, xy[1]],
            SPEC[t][1],
            SPEC[t][2],
        ]
        shutil.copy(IMG / f"Item_{k}.png", OUT / f"icon_{k}.png")
    assert len(info) == 74
    (OUT / "info.json").write_text(json.dumps(info))
    (off / "panes.json").write_text(json.dumps(panes))
    (off / "voxels.json").write_text(json.dumps(vox))
    shutil.copy(OUT / "sizes.json", off)
    here = Path(__file__).resolve().parent
    with (off / "blender.log").open("w") as log:
        subprocess.run(
            [
                "blender",
                "-t",
                "4",
                "-b",
                "--factory-startup",
                "--python-exit-code",
                "1",
                "-P",
                here / "bake.py",
            ],
            cwd=off,
            stdout=log,
            stderr=subprocess.STDOUT,
            check=True,
        )
    for k, geo in json.loads((off / "checks.json").read_text()).items():
        if geo["components"] != 1 or geo["bad_edges"] or geo["bad_vertices"]:
            raise ValueError(f"Broken off mesh {k}")
    shutil.copy(here / "pack_lights.gd.txt", OUT / "pack_lights.gd")
    subprocess.run(
        ["godot", "--headless", "--path", OUT, "--script", "pack_lights.gd"], check=True
    )
    for name, *_ in info.values():
        shutil.copy(OUT / "packed" / f"{name}.res", ROOT / "src/furniture/placed")


if __name__ == "__main__":
    main()
