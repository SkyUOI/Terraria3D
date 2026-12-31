"""Sculpt all 16 vanilla Campfires (Tile 215), both lit and unlit poses, as 3D firepits."""

import csv
import json
import math
import re
import shutil
import subprocess
import sys
from functools import cache
from pathlib import Path

import lights
from furniture_sets import INDEX, export_items
from mechanical import IMG, ROOT, SRC, audit, export_models
from PIL import Image
from statues import join_diagonals
from topology import bridge

import furniture

OUT = ROOT / ".godot/campfires-study"
LIT_ROW = 0
OFF_ROW = 8


def candidates():
    path = INDEX / "items.json"
    data = json.loads(path.read_text()) if path.exists() else export_items()
    rows = [r for r in data if r["createTile"] == 215]
    rows.sort(key=lambda r: (r["placeStyle"], r["type"]))
    for r in rows:
        yield r["type"], r["name"], 215, r["placeStyle"]


@cache
def _scanner():
    data = (SRC / "Graphics/Light/TileLightScanner.cs").read_text()
    return data.split("\n\t\t\t\tcase 215:")[-1].split(
        "\n\t\t\t\t\tbreak;\n\t\t\t\tcase "
    )[0]


def color(style):
    block = _scanner()
    label = f"case {style}:"
    rgb = block.split(label if label in block else "default:", 1)[1].split("break;")[0]
    if "Main.demonTorch" in rgb:
        return [0.5, 0.3, 1.0]
    if "Main.DiscoR" in rgb:
        return [1.0, 0.55, 0.85]
    if "TorchID.TorchColor(23" in rgb:
        # Shimmer torch base hue (lavender-pink shimmer).
        return [0.85, 0.55, 1.0]
    values = [
        float(a) / float(b or 1)
        for a, b in re.findall(r"[RGB] = ([0-9.]+)f(?: / ([0-9.]+)f)?;", rgb)
    ]
    if len(values) != 3:
        raise ValueError((style, rgb))
    return [min(1.0, v) for v in values]


def frames(style):
    sheet = lights.atlas("Tiles_215")

    def cut(row):
        raw = Image.new("RGBA", (48, 32))
        for tx in range(3):
            for ty in range(2):
                x = (style * 3 + tx) * 18
                y = (row * 2 + ty) * 18
                raw.paste(sheet.crop((x, y, x + 16, y + 16)), (tx * 16, ty * 16))
        return raw.resize((24, 16), 0)

    on, off = cut(LIT_ROW), cut(OFF_ROW)
    glow = [
        (x, on.height - 1 - y)
        for x in range(on.width)
        for y in range(on.height)
        if on.getpixel((x, y))[3] and on.getpixel((x, y)) != off.getpixel((x, y))
    ]
    return on, off, glow


def _components_2d(q):
    pts = {
        (x, y) for x in range(q.width) for y in range(q.height) if q.getpixel((x, y))[3]
    }
    seen, count = set(), 0
    for p in pts:
        if p in seen:
            continue
        count += 1
        stack = [p]
        seen.add(p)
        while stack:
            x, y = stack.pop()
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                nb = (x + dx, y + dy)
                if nb in pts and nb not in seen:
                    seen.add(nb)
                    stack.append(nb)
    return count


def _sculpt_campfire(q, off, pose):
    """Sculpt a 3D circular firepit of crossed logs/stones and a layered 3D flame core."""
    w, h = q.size
    vox = []
    # Find overall horizontal bounds of the log pile so the firepit forms a cohesive circle.
    off_xs = [x for x in range(w) for y in range(h) if off.getpixel((x, y))[3]]
    pit_a, pit_b = min(off_xs), max(off_xs)
    pit_w = pit_b - pit_a + 1
    pit_cx = (pit_a + pit_b) / 2.0

    for y in range(h):
        row = [q.getpixel((x, y)) for x in range(w)]
        for x, c in enumerate(row):
            if not c[3]:
                continue
            a = b = x
            while a > 0 and row[a - 1][3]:
                a -= 1
            while b < w - 1 and row[b + 1][3]:
                b += 1
            span = b - a + 1
            is_log = bool(off.getpixel((x, y))[3])

            if is_log:
                # Circular 3D firepit ring (depth ~14 at widest bottom row).
                norm = (x - pit_cx) / max(1.0, pit_w / 2.0)
                rad = math.sqrt(max(0.0, 1.0 - min(1.0, norm * norm)))
                depth = min(pit_w, 14 if y >= 13 else (12 if y == 12 else 8))
                half = max(1, round(rad * depth / 2.0))
            else:
                # Layered 3D flame core: rounded volume at flame belly, tapering to sparks.
                norm = (2 * x - a - b) / max(1, span)
                rad = math.sqrt(max(0.0, 1.0 - norm * norm))
                depth = min(span, 8 if y >= 7 else (6 if y >= 4 else 2))
                half = max(1, round(rad * depth / 2.0))

            # Sample interior palette for side/back faces so wood/stones stay rich and crisp.
            inner = [row[i] for i in range(a + 1, b) if row[i][3]] or [c]
            for d in range(-half, half):
                if d == -half:
                    col = c
                else:
                    # Wrap hue around the circular pit / flame.
                    sx = round(
                        (a + b) / 2.0
                        + 0.42
                        * (span - 1)
                        * math.cos(2 * math.atan2(d + 0.5, x - (a + b) / 2.0))
                    )
                    sx = max(a, min(b, sx))
                    col = row[sx] if row[sx][3] else inner[len(inner) // 2]
                    if (
                        is_log
                        and col[3] == 255
                        and sum(col[:3]) < 90
                        and len(inner) > 2
                    ):
                        # Avoid plastering dark front outline pixels onto side log surfaces.
                        col = inner[
                            min(len(inner) - 1, max(0, (x - a) * len(inner) // span))
                        ]
                hex_col = (
                    bytes(col).hex()
                    if (pose == "on" and 0 < col[3] < 255)
                    else bytes(col[:3]).hex()
                )
                vox.append([x, d, h - 1 - y, hex_col])
    cells = lights._seal_nonmanifold(vox, q)
    if pose == "on":
        for cell in cells:
            col = q.getpixel((cell[0], q.height - 1 - cell[2]))
            if 0 < col[3] < 255:
                cell[3] = bytes(col).hex()
    return cells


def build(pose):
    out = OUT / pose
    out.mkdir(exist_ok=True, parents=True)
    for flag in ("mask", "furniture"):
        (out / f"{flag}.flag").touch()
    images, rows, emit, vox, volumes, edges, comps = {}, [], {}, {}, {}, {}, {}
    for k, name, t, s in candidates():
        on, off, glow = frames(s)
        q = images[k] = off if pose == "off" else on
        cells = vox[k] = _sculpt_campfire(q, off, pose)
        volume, levels = join_diagonals(cells, q.height)
        volumes[k] = volume
        if pose == "on":
            emit[k] = sorted(
                {
                    (x, j)
                    for x, z in glow
                    for j, a in enumerate((levels or range(q.height + 1))[:-1])
                    if int(a) == z
                }
            )
            c_count = _components_2d(q)
            if c_count > 1:
                comps[k] = c_count
        if levels:
            edges[k] = levels
        rows.append(
            {
                "id": k,
                "name": name,
                "tile": t,
                "style": s,
                "family": "campfire",
                "stage": 1,
                "status": "built",
            }
        )
    (out / "emit.json").write_text(json.dumps(emit))
    (out / "slice_edges.json").write_text(json.dumps(edges))
    export_models(out, list(images), list(images.values()), volumes, "catalog.gd.txt")
    audit(rows, images, vox, out, spacing=40, components=comps)
    picks = [r["id"] for r in rows if r["status"] == "visual_review"]
    if picks:
        preferred = [966, 3046, 3047, 3048, 3050, 3724, 5299, 5357]
        sample = [k for k in preferred if k in picks] or picks[:8]
        furniture.gallery(
            rows,
            images,
            out,
            {"campfire": "篝火"},
            sample,
            zoom=True,
            title="篝火 · " + ("点亮" if pose == "on" else "熄灭"),
        )
    print("campfires", pose, len(rows), "reviewed", len(picks), flush=True)
    return len(rows) - len(picks)


def pack(install=False):
    expected = {str(k): n for k, n, _, _ in candidates()}
    for pose in ("on", "off"):
        with (OUT / pose / "checks.csv").open() as f:
            verified = {
                row["id"]: row["name"]
                for row in csv.DictReader(f)
                if row["status"] == "visual_review"
            }
        if verified != expected:
            raise ValueError(f"campfires/{pose} is incomplete")
    info = {}
    out = OUT / "on"
    (out / "off").mkdir(exist_ok=True)
    for k, name, _, s in candidates():
        q, _, glow = frames(s)
        x, z = [sum(v) / len(v) + 0.5 for v in zip(*glow)]
        info[k] = [name, color(s), [x - q.width / 2, z], 3, 2]
        shutil.copy(IMG / f"Item_{k}.png", out / f"icon_{k}.png")
        shutil.copy(OUT / "off" / f"{k}.glb", out / "off" / f"{k}.glb")
    (out / "info.json").write_text(json.dumps(info))
    shutil.copy(Path(__file__).with_name("pack_lights.gd.txt"), out / "pack.gd")
    subprocess.run(
        ["godot", "--headless", "--path", out, "--script", "pack.gd"],
        check=True,
        timeout=90,
    )
    if install:
        for n in expected.values():
            shutil.copy(out / "packed" / f"{n}.res", ROOT / "src/furniture/placed")


if __name__ == "__main__":
    if len(sys.argv) > 1 and sys.argv[1] in ("pack", "install"):
        pack(sys.argv[1] == "install")
        raise SystemExit
    errors = sum(build(pose) for pose in (sys.argv[1:] or ("on", "off")))
    if errors:
        raise SystemExit(f"Unresolved: {errors}")
