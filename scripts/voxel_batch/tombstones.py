"""Sculpt all 11 vanilla Tombstones (Tile 85) with distinct 3D architectural forms."""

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

OUT = ROOT / ".godot/tombstones-study"
FAMILIES = {
    "slab": "石碑",
    "cross": "十字架",
    "obelisk": "方尖碑",
    "ornate": "雕饰墓碑",
}
STYLE_FAMILY = {
    0: "slab",
    1: "cross",
    2: "cross",
    3: "cross",
    4: "ornate",
    5: "obelisk",
    6: "cross",
    7: "slab",
    8: "ornate",
    9: "ornate",
    10: "ornate",
}


def candidates():
    path = INDEX / "items.json"
    data = json.loads(path.read_text()) if path.exists() else export_items()
    rows = [r for r in data if r["createTile"] == 85]
    rows.sort(key=lambda r: (r["placeStyle"], r["type"]))
    for r in rows:
        yield r["type"], r["name"], 85, r["placeStyle"]


def frame(style):
    sheet = lights.atlas("Tiles_85")
    raw = Image.new("RGBA", (32, 32))
    for tx in range(2):
        for ty in range(2):
            x = (style * 2 + tx) * 18
            y = ty * 18
            raw.paste(sheet.crop((x, y, x + 16, y + 16)), (tx * 16, ty * 16))
    return raw.resize((16, 16), 0)


def _row_fill_color(row, a, b, x):
    """Sample an interior row color for side/back voxels, avoiding dark outer borders."""
    inner = [row[i] for i in range(a + 1, b) if row[i][3]]
    if not inner:
        return row[x]
    t = (x - a) / max(1, b - a)
    idx = min(len(inner) - 1, max(0, round(t * (len(inner) - 1))))
    return inner[idx]


def _span(row, x):
    a = b = x
    while a > 0 and row[a - 1][3]:
        a -= 1
    while b < len(row) - 1 and row[b + 1][3]:
        b += 1
    return a, b


def _depth_range(style, x, y, a, b, w):
    """Return (y_front, y_back_exclusive) in Z-depth for logical pixel (x, y)."""
    dist_edge = min(x - a, b - x)
    width = b - a + 1
    cx = (a + b) / 2.0

    # Style 0 (Tombstone) & 7 (RichGravestone2): arched beveled slab + stepped plinth.
    if style in (0, 7):
        if y >= 13:
            half = 3 if dist_edge > 0 else 2
            return -half, half
        half = 2 if dist_edge >= 2 else (2 if dist_edge == 1 and y >= 4 else 1)
        return -half, half

    # Style 1 (GraveMarker): wooden post with nailed front plaque & lower vines.
    if style == 1:
        if 6 <= x <= 9 and y <= 15:
            # Central wooden post.
            if 3 <= y <= 10:
                return -2, 2
            return -2, 2 if y >= 14 else 1
        if 3 <= y <= 10:
            # Thin nailed plank sitting flush on the front of the post.
            return -2, 0
        # Hanging vines/weeds near the base.
        return -1, 1

    # Style 2 (CrossGraveMarker) & 6 (RichGravestone1): 3D beam cross (+ golden pedestal).
    if style in (2, 6):
        if style == 6 and y >= 12:
            half = 3 if dist_edge > 0 else 2
            return -half, half
        if style == 2 and y >= 14:
            return -2, 2
        if 6 <= x <= 9:
            return -2, 2
        return -1, 2 if dist_edge > 0 else 1

    # Style 3 (Headstone): stone cross mounted on a broad chamfered pedestal.
    if style == 3:
        if y >= 12:
            half = 3 if dist_edge > 0 else 2
            return -half, half
        if y >= 9:
            half = 3 if dist_edge >= 2 else 2
            return -half, half
        if 6 <= x <= 9:
            return -2, 2
        return -1, 2 if dist_edge > 0 else 1

    # Style 4 (Gravestone): Celtic winged monument with thick central column & thin scrolls.
    if style == 4:
        if y >= 13:
            half = 3 if dist_edge > 0 else 2
            return -half, half
        if 5 <= x <= 10:
            half = 3 if (6 <= x <= 9 and y >= 2) else 2
            return -half, half
        return -1, 1

    # Style 5 (Obelisk): true 4-sided square pyramidion & column on stepped plinth!
    if style == 5:
        if y >= 11:
            max_d = 10 if y == 11 else 12
            # Chamfered square plinth.
            edge_trim = 2 if dist_edge == 0 else (1 if dist_edge == 1 else 0)
            half = max(2, max_d // 2 - edge_trim)
            return -half, half
        # Pyramid tip (y=0..5) and square shaft (y=6..10): depth tracks horizontal width!
        target = min(width, 10)
        # Bevel the pyramid/shaft corners slightly for crisp 4-sided stone silhouette.
        r = abs(x - cx) / max(1.0, width / 2.0)
        half = max(1, round((target / 2.0) * (1.0 - 0.35 * r * r)))
        return -half, half

    # Style 8 (RichGravestone3): golden winged angel monument on plinth.
    if style == 8:
        if y >= 13:
            half = 3 if dist_edge > 0 else 2
            return -half, half
        if 5 <= x <= 10:
            half = 3 if (6 <= x <= 9 and y >= 2) else 2
            return -half, half
        # Sculpted wings swept slightly back.
        return -1, 2 if dist_edge > 0 else 1

    # Style 9 (RichGravestone4): golden crowned stele on wide stepped base.
    if style == 9:
        if y >= 11:
            half = 4 if (y >= 12 and dist_edge >= 2) else (3 if dist_edge > 0 else 2)
            return -half, half
        half = 3 if dist_edge >= 2 else 2
        return -half, half

    # Style 10 (RichGravestone5): rotational 3D finial orb + chamfered column + plinth.
    if style == 10:
        if y <= 4:
            # Circular cross-section for the golden finial orb.
            norm = (2 * x - a - b) / max(1, width)
            rad = math.sqrt(max(0.0, 1.0 - norm * norm))
            half = max(1, round(rad * width / 2.0))
            return -half, half
        if y >= 13:
            half = 4 if dist_edge >= 2 else (3 if dist_edge > 0 else 2)
            return -half, half
        half = 3 if dist_edge >= 2 else 2
        return -half, half

    return -2, 2


def sculpt(q, style):
    w, h = q.size
    vox = []
    for y in range(h):
        row = [q.getpixel((x, y)) for x in range(w)]
        for x, c in enumerate(row):
            if not c[3]:
                continue
            a, b = _span(row, x)
            y0, y1 = _depth_range(style, x, y, a, b, w)
            fill = _row_fill_color(row, a, b, x)
            for d in range(y0, y1):
                if d == y0:
                    col = c
                elif d == y1 - 1:
                    # Back face uses symmetric interior shading (mirroring front relief).
                    col = row[b - (x - a)] if style in (0, 5, 7) else fill
                else:
                    col = fill
                vox.append([x, d, h - 1 - y, bytes(col[:3]).hex()])
    return lights._seal_nonmanifold(bridge(vox)[0], q)


def build():
    OUT.mkdir(exist_ok=True, parents=True)
    for flag in ("mask", "furniture"):
        (OUT / f"{flag}.flag").touch()
    images, rows, vox, volumes, edges = {}, [], {}, {}, {}
    for k, name, t, s in candidates():
        q = images[k] = frame(s)
        cells = vox[k] = sculpt(q, s)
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
                "family": STYLE_FAMILY[s],
                "stage": 1,
                "status": "built",
            }
        )
    (OUT / "slice_edges.json").write_text(json.dumps(edges))
    export_models(OUT, list(images), list(images.values()), volumes, "catalog.gd.txt")
    audit(rows, images, vox, OUT, spacing=40)
    picks = [r["id"] for r in rows if r["status"] == "visual_review"]
    if picks:
        # Highlight diverse silhouettes in sample.png:
        # Tombstone, GraveMarker, Cross, Headstone, Gravestone, Obelisk, Rich1, Rich3
        preferred = [321, 1173, 1174, 1175, 1176, 1177, 3229, 3231]
        sample = [k for k in preferred if k in picks] or picks[:8]
        furniture.gallery(
            rows,
            images,
            OUT,
            FAMILIES,
            sample,
            zoom=True,
            title="墓碑 · 11 款立体雕饰",
        )
    print("tombstones", len(rows), "reviewed", len(picks), flush=True)
    return len(rows) - len(picks)


if __name__ == "__main__":
    errors = build()
    if errors:
        raise SystemExit(f"Unresolved: {errors}")
