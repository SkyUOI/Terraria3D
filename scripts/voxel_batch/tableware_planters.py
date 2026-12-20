"""Sculpt 27 vanilla Tableware, Planter Boxes, and Hanging Soul Bottles (Tiles 13, 103, 380, 572)."""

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

OUT = ROOT / ".godot/tableware-planters-study"
SPECS = {
    13: ("瓶杯花瓶", 1, 1),
    103: ("碗碟", 2, 1),
    380: ("种植盆", 1, 1),
    572: ("魂瓶", 1, 2),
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
    if tile == 13:
        raw = sheet.crop((style * 18, 0, style * 18 + 16, 16))
    elif tile == 103:
        raw = Image.new("RGBA", (32, 16))
        for tx in range(2):
            raw.paste(sheet.crop(((style * 2 + tx) * 18, 0, (style * 2 + tx) * 18 + 16, 16)), (tx * 16, 0))
    elif tile == 380:
        # Column 3 is the standalone planter box style.
        raw = sheet.crop((3 * 18, style * 18, 3 * 18 + 16, style * 18 + 16))
    else:
        # Tile 572: 6 rows x 36px (1x2 tiles), column 0 is frame 0.
        raw = Image.new("RGBA", (16, 32))
        for ty in range(2):
            raw.paste(sheet.crop((0, (style * 2 + ty) * 18, 16, (style * 2 + ty) * 18 + 16)), (0, ty * 16))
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
            norm = (2 * x - a - b) / max(1, span)
            rad = math.sqrt(max(0.0, 1.0 - norm * norm))

            if tile == 380:
                # Rectangular 3D planter trough (depth 8, chamfered outer corners).
                dist_edge = min(x - a, b - x)
                half = 4 if dist_edge > 0 else 3
            elif tile == 572:
                # Hanging Soul Bottle: thin chain at top, round bottle below.
                depth = min(span, 2 if y <= 4 and span <= 2 else 8)
                half = max(1, round(rad * depth / 2.0))
            elif tile == 103:
                # Wide rotational 3D bowls & fancy dishes.
                depth = min(span, 10)
                half = max(1, round(rad * depth / 2.0))
            else:
                # Bottles, vases, mugs, wine glass: rotational 3D vessels.
                depth = min(span, 8)
                half = max(1, round(rad * depth / 2.0))

            fill = _row_fill(row, a, b, x)
            for d in range(-half, half):
                if d == -half:
                    col = c
                elif tile == 380:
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
                    if sum(col[:3]) < 75 and span > 4:
                        col = fill
                hex_col = bytes(col).hex() if 0 < col[3] < 255 else bytes(col[:3]).hex()
                vox.append([x, d, h - 1 - y, hex_col])
    cells = lights._seal_nonmanifold(bridge(vox)[0], q)
    for cell in cells:
        col = q.getpixel((cell[0], q.height - 1 - cell[2]))
        if 0 < col[3] < 255:
            cell[3] = bytes(col).hex()
    return cells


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
        preferred = [31, 350, 2244, 2258, 2242, 3215, 4695, 4698]
        sample = [k for k in preferred if k in picks] or picks[:8]
        furniture.gallery(
            rows,
            images,
            OUT,
            {str(t): label for t, (label, _, _) in SPECS.items()},
            sample,
            zoom=True,
            title="餐具、种植盆与魂瓶 · 27 款模型",
        )
    print("tableware_planters", len(rows), "reviewed", len(picks), flush=True)
    return len(rows) - len(picks)


if __name__ == "__main__":
    errors = build()
    if errors:
        raise SystemExit(f"Unresolved: {errors}")
