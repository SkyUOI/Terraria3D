"""Sculpt 43 vanilla Mechanisms, Logic Gates/Sensors, Golf Flags, and Seashells (Tiles 135, 137, 144, 420, 423, 493, 324)."""

import json
import math
import sys

import lights
from furniture_sets import INDEX, export_items
from mechanical import ROOT, audit, export_models
from PIL import Image
from statues import join_diagonals
from topology import bridge

import furniture

OUT = ROOT / ".godot/mechanisms-props-study"
SPECS = {
    135: "压力板",
    137: "陷阱",
    144: "计时器",
    420: "逻辑门",
    423: "感应器",
    493: "高尔夫旗",
    324: "贝壳海星",
}


def candidates():
    path = INDEX / "items.json"
    data = json.loads(path.read_text()) if path.exists() else export_items()
    rows = [r for r in data if r["createTile"] in SPECS]
    rows.sort(key=lambda r: (r["createTile"], r["placeStyle"], r["type"]))
    for r in rows:
        yield r["type"], r["name"], r["createTile"], r["placeStyle"]


def frame(tile, style):
    sheet = lights.atlas(f"Tiles_{tile}")
    if tile == 135:
        raw = sheet.crop((0, style * 18, 16, style * 18 + 16))
    elif tile == 137:
        raw = sheet.crop((0, style * 18, 16, style * 18 + 16))
    elif tile == 144:
        raw = sheet.crop((style * 18, 0, style * 18 + 16, 16))
    elif tile in (420, 423):
        raw = sheet.crop((0, style * 18, 16, style * 18 + 16))
    elif tile == 493:
        raw = Image.new("RGBA", (16, 32))
        for ty in range(2):
            raw.paste(sheet.crop((style * 18, ty * 18, style * 18 + 16, ty * 18 + 16)), (0, ty * 16))
    else:
        # Tile 324: style is 0, 3, 6, 9, 12 -> row = style // 3, stride 22px, 20x20.
        row = style // 3
        raw = sheet.crop((0, row * 22, 20, row * 22 + 20))
    q = raw.resize((raw.width // 2, raw.height // 2), 0)
    bbox = q.getbbox()
    if bbox and bbox[1] > 0:
        q = q.crop((0, bbox[1], q.width, q.height))
    return q


def _row_fill(row, a, b, x):
    inner = [row[i] for i in range(a + 1, b) if row[i][3]]
    if not inner:
        return row[x]
    t = (x - a) / max(1, b - a)
    return inner[min(len(inner) - 1, max(0, round(t * (len(inner) - 1))))]


def sculpt(q, tile):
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
            dist_edge = min(x - a, b - x)
            norm = (2 * x - a - b) / max(1, span)
            rad = math.sqrt(max(0.0, 1.0 - norm * norm))

            if tile in (135, 137):
                # Pressure plates (wide square pad) & Trap blocks (heavy chamfered stone cube).
                half = 4 if dist_edge > 0 else 3
            elif tile in (144, 420, 423):
                # Timers, Logic Gates, Logic Sensors: compact beveled mechanical housing.
                half = 3 if dist_edge > 0 else 2
            elif tile == 493:
                # Golf Cup Flags: slender cylindrical pole + waving cloth flag.
                half = 1
            else:
                # Seashells & Starfish: organic rounded 3D dome.
                depth = min(span, 7)
                half = max(1, round(rad * depth / 2.0))

            fill = _row_fill(row, a, b, x)
            for d in range(-half, half):
                if d == -half:
                    col = c
                elif tile in (135, 137, 144, 420, 423, 493):
                    col = c if d == half - 1 else fill
                else:
                    sx = round(
                        (a + b) / 2.0
                        + 0.4
                        * (span - 1)
                        * math.cos(2 * math.atan2(d + 0.5, x - (a + b) / 2.0))
                    )
                    sx = max(a, min(b, sx))
                    col = row[sx] if row[sx][3] else fill
                vox.append([x, d, h - 1 - y, bytes(col[:3]).hex()])
    return lights._seal_nonmanifold(bridge(vox)[0], q)


def build():
    OUT.mkdir(exist_ok=True, parents=True)
    for flag in ("mask", "furniture"):
        (OUT / f"{flag}.flag").touch()
    images, rows, vox, volumes, edges = {}, [], {}, {}, {}
    for k, name, t, s in candidates():
        q = images[k] = frame(t, s)
        cells = vox[k] = sculpt(q, t)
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
                "family": str(t),
                "stage": 1,
                "status": "built",
            }
        )
    (OUT / "slice_edges.json").write_text(json.dumps(edges))
    export_models(OUT, list(images), list(images.values()), volumes, "catalog.gd.txt")
    audit(rows, images, vox, OUT, spacing=40)
    picks = [r["id"] for r in rows if r["status"] == "visual_review"]
    if picks:
        preferred = [529, 539, 1147, 583, 3603, 3613, 4084, 2626]
        sample = [k for k in preferred if k in picks] or picks[:8]
        furniture.gallery(
            rows,
            images,
            OUT,
            {str(t): label for t, label in SPECS.items()},
            sample,
            zoom=True,
            title="机关电路、高尔夫旗与贝壳 · 43 款模型",
        )
    print("mechanisms_props", len(rows), "reviewed", len(picks), flush=True)
    return len(rows) - len(picks)


if __name__ == "__main__":
    errors = build()
    if errors:
        raise SystemExit(f"Unresolved: {errors}")
