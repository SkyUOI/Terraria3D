"""Sculpt all 10 vanilla Water Fountains (Tile 207), both active and off poses."""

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

OUT = ROOT / ".godot/fountains-study"
OFF_ROW = 0
ON_ROW = 1


def candidates():
    path = INDEX / "items.json"
    data = json.loads(path.read_text()) if path.exists() else export_items()
    rows = [r for r in data if r["createTile"] == 207]
    rows.sort(key=lambda r: (r["placeStyle"], r["type"]))
    for r in rows:
        yield r["type"], r["name"], 207, r["placeStyle"]


def frames(style):
    sheet = lights.atlas("Tiles_207")

    def cut(row):
        raw = Image.new("RGBA", (32, 64))
        for tx in range(2):
            for ty in range(4):
                x = (style * 2 + tx) * 18
                y = (row * 4 + ty) * 18
                raw.paste(sheet.crop((x, y, x + 16, y + 16)), (tx * 16, ty * 16))
        return raw.resize((16, 32), 0)

    off, on = cut(OFF_ROW), cut(ON_ROW)
    return on, off


def _row_fill(row, a, b, x):
    inner = [row[i] for i in range(a + 1, b) if row[i][3]]
    if not inner:
        return row[x]
    t = (x - a) / max(1, b - a)
    return inner[min(len(inner) - 1, max(0, round(t * (len(inner) - 1))))]


def sculpt(q, off, pose):
    """Sculpt a 3D tiered circular stone fountain with cascading water arcs."""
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

            is_water = pose == "on" and c != off.getpixel((x, y))
            if y >= 22:
                # Wide circular stone basin & stepped plinth at the base.
                depth = min(span, 12)
            elif y >= 14:
                # Upper tiered bowl / central column.
                depth = min(span, 10)
            else:
                # Carved biome finial / spout / water plume at the top.
                depth = min(span, 8 if not is_water else 6)

            half = max(1, round(rad * depth / 2.0))
            fill = _row_fill(row, a, b, x)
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
                    col = row[sx] if row[sx][3] else fill
                    if not is_water and sum(col[:3]) < 75 and span > 4:
                        col = fill
                vox.append([x, d, h - 1 - y, bytes(col[:3]).hex()])
    return lights._seal_nonmanifold(bridge(vox)[0], q)


def build(pose):
    out = OUT / pose
    out.mkdir(exist_ok=True, parents=True)
    for flag in ("mask", "tall"):
        (out / f"{flag}.flag").touch()
    images, rows, vox, volumes, edges = {}, [], {}, {}, {}
    for k, name, t, s in candidates():
        on, off = frames(s)
        q = images[k] = on if pose == "on" else off
        cells = vox[k] = sculpt(q, off, pose)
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
                "family": "fountain",
                "stage": 1,
                "status": "built",
            }
        )
    (out / "slice_edges.json").write_text(json.dumps(edges))
    export_models(out, list(images), list(images.values()), volumes, "catalog.gd.txt")
    comps = {4417: 2} if pose == "on" else {}
    audit(rows, images, vox, out, spacing=48, components=comps)
    picks = [r["id"] for r in rows if r["status"] == "visual_review"]
    if picks:
        furniture.gallery(
            rows,
            images,
            out,
            {"fountain": "喷泉"},
            picks[:8],
            zoom=True,
            title="喷泉 · " + ("开启" if pose == "on" else "关闭"),
            caption_gap=12,
        )
    print("fountains", pose, len(rows), "reviewed", len(picks), flush=True)
    return len(rows) - len(picks)


if __name__ == "__main__":
    errors = sum(build(pose) for pose in (sys.argv[1:] or ("on", "off")))
    if errors:
        raise SystemExit(f"Unresolved: {errors}")
