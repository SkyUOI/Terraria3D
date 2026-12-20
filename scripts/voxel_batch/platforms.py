"""Sculpt all 69 remaining vanilla Platforms (Tile 19, styles 1..69) as 3D standable shelf decks."""

import json
import sys

import lights
from furniture_sets import INDEX, export_items
from mechanical import ROOT, audit, export_models
from statues import join_diagonals
from topology import bridge

import furniture

OUT = ROOT / ".godot/platforms-study"
# Column 5 is the standalone platform with finished left/right endcaps.
STANDALONE_COL = 5


def candidates():
    path = INDEX / "items.json"
    data = json.loads(path.read_text()) if path.exists() else export_items()
    rows = [r for r in data if r["createTile"] == 19 and r["placeStyle"] != 0]
    rows.sort(key=lambda r: (r["placeStyle"], r["type"]))
    for r in rows:
        yield r["type"], r["name"], 19, r["placeStyle"]


def frame(style):
    sheet = lights.atlas("Tiles_19")
    raw = sheet.crop((STANDALONE_COL * 18, style * 18, STANDALONE_COL * 18 + 16, style * 18 + 16))
    q = raw.resize((8, 8), 0)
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


def sculpt(q):
    """Sculpt a full 1-tile-deep (depth 8) platform deck with recessed underside brackets."""
    w, h = q.size
    vox = []
    # Find top solid plank rows vs underside support brackets.
    top_y = next(y for y in range(h) if any(q.getpixel((x, y))[3] for x in range(w)))
    for y in range(h):
        row = [q.getpixel((x, y)) for x in range(w)]
        is_deck = y <= top_y + 2
        for x, c in enumerate(row):
            if not c[3]:
                continue
            a = b = x
            while a > 0 and row[a - 1][3]:
                a -= 1
            while b < w - 1 and row[b + 1][3]:
                b += 1
            dist_edge = min(x - a, b - x)
            if is_deck:
                # Full 8-voxel walkway deck (chamfered slightly at outer ends).
                half = 4 if dist_edge > 0 else 3
            else:
                # Underside brackets / ornate hangings recessed neatly under the deck.
                half = 3 if dist_edge > 0 else 2
            fill = _row_fill(row, a, b, x)
            for d in range(-half, half):
                if d == -half or d == half - 1:
                    col = c
                else:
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
                "family": "platform",
                "stage": 1,
                "status": "built",
            }
        )
    (OUT / "slice_edges.json").write_text(json.dumps(edges))
    export_models(OUT, list(images), list(images.values()), volumes, "catalog.gd.txt")
    audit(rows, images, vox, OUT, spacing=40)
    picks = [r["id"] for r in rows if r["status"] == "visual_review"]
    if picks:
        sample = picks[:: max(1, len(picks) // 8)][:8]
        furniture.gallery(
            rows,
            images,
            OUT,
            {"platform": "平台"},
            sample,
            zoom=True,
            title="平台系列 · 69 款立体平台",
        )
    print("platforms", len(rows), "reviewed", len(picks), flush=True)
    return len(rows) - len(picks)


if __name__ == "__main__":
    errors = build()
    if errors:
        raise SystemExit(f"Unresolved: {errors}")
