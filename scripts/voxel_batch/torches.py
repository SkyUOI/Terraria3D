"""Sculpt all 24 vanilla Torches (Tile 4) as 3D cylindrical shafts with sculpted flames."""

import csv
import json
import math
import shutil
import subprocess
import sys

import lights
from furniture_sets import INDEX, export_items
from mechanical import IMG, ROOT, audit, export_models
from PIL import Image
from statues import join_diagonals
from topology import bridge

import furniture

OUT = ROOT / ".godot/torches-study"


def candidates():
    path = INDEX / "items.json"
    data = json.loads(path.read_text()) if path.exists() else export_items()
    rows = [r for r in data if r["createTile"] == 4]
    rows.sort(key=lambda r: (r["placeStyle"], r["type"]))
    for r in rows:
        yield r["type"], r["name"], 4, r["placeStyle"]


def frame(style):
    sheet = lights.atlas("Tiles_4")
    raw = sheet.crop((0, style * 22, 20, style * 22 + 20))
    bbox = raw.getbbox()
    l, u, r, b = bbox
    bounds = (l // 2 * 2, u // 2 * 2, (r + 1) // 2 * 2, (b + 1) // 2 * 2)
    cropped = raw.crop(bounds)
    return cropped.resize((cropped.width // 2, cropped.height // 2), 0)


def sculpt(q):
    w, h = q.size
    vox = []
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
            norm = (2 * x - a - b) / max(1, span)
            rad = math.sqrt(max(0.0, 1.0 - norm * norm))
            depth = min(span, 5 if y <= h // 2 else 3)
            half = max(1, round(rad * depth / 2.0))
            for d in range(-half, half):
                if d == -half:
                    col = c
                else:
                    sx = round(
                        (a + b) / 2.0
                        + 0.4
                        * (span - 1)
                        * math.cos(2 * math.atan2(d + 0.5, x - (a + b) / 2.0))
                    )
                    sx = max(a, min(b, sx))
                    col = row[sx] if row[sx][3] else c
                vox.append([x, d, h - 1 - y, bytes(col[:3]).hex()])
    cells = lights._seal_nonmanifold(bridge(vox)[0], q)
    for cell in cells:
        col = q.getpixel((cell[0], q.height - 1 - cell[2]))
        if 0 < col[3] < 255:
            cell[3] = bytes(col).hex()
    return cells


def build():
    OUT.mkdir(exist_ok=True, parents=True)
    (OUT / "mask.flag").touch()
    images, rows, vox, volumes, edges = {}, [], {}, {}, {}
    for k, name, t, s in candidates():
        q = images[k] = frame(s)
        cells = vox[k] = sculpt(q)
        volume, levels = join_diagonals(cells, q.height)
        volumes[k] = bridge(volume)[0]
        if levels:
            edges[k] = levels
        rows.append(
            {
                "id": k,
                "name": name,
                "tile": t,
                "style": s,
                "family": "torch",
                "stage": 1,
                "status": "built",
            }
        )
    (OUT / "slice_edges.json").write_text(json.dumps(edges))
    export_models(OUT, list(images), list(images.values()), volumes, "catalog.gd.txt")
    audit(rows, images, vox, OUT, spacing=24)
    picks = [r["id"] for r in rows if r["status"] == "visual_review"]
    if picks:
        furniture.gallery(
            rows,
            images,
            OUT,
            {"torch": "火把"},
            picks[:: max(1, len(picks) // 8)][:8],
            zoom=True,
            title="火把 · 24 款立体火把",
        )
    print("torches", len(rows), "reviewed", len(picks), flush=True)
    return len(rows) - len(picks)


def install():
    with (OUT / "checks.csv").open() as f:
        approved = {
            r["id"]: r["name"]
            for r in csv.DictReader(f)
            if r["status"] == "visual_review"
        }
    if len(approved) != 24:
        raise ValueError(f"Expected 24 torches, got {len(approved)}")
    for k in approved:
        shutil.copy(IMG / f"Item_{k}.png", OUT / f"icon_{k}.png")
    (OUT / "approved.json").write_text(json.dumps(approved))
    shutil.copy(ROOT / "scripts/voxel_batch/pack_drops.gd.txt", OUT / "pack_drops.gd")
    subprocess.run(
        ["godot", "--headless", "--path", OUT, "--script", "pack_drops.gd"],
        check=True,
        timeout=90,
    )
    for name in approved.values():
        shutil.copy(OUT / "packed" / f"{name}.res", ROOT / "src/items/models")
    print("Installed 24 torches to src/items/models/")


if __name__ == "__main__":
    if len(sys.argv) > 1 and sys.argv[1] == "install":
        install()
        raise SystemExit
    errors = build()
    if errors:
        raise SystemExit(f"Unresolved: {errors}")
