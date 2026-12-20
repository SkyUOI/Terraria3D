"""Sculpt 50 vanilla Glass Bowls, Insect/Fairy/Jellyfish Jars (2x2), and Small Terrarium Cages (3x2)."""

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

OUT = ROOT / ".godot/critter-jars-study"
FAMILIES = {"jar": "鱼缸与昆虫瓶 (2×2)", "terrarium": "小型生态箱 (3×2)"}


def candidates():
    path = INDEX / "items.json"
    data = json.loads(path.read_text()) if path.exists() else export_items()
    placed = {p.stem for p in (ROOT / "src/furniture/placed").glob("*.res")}
    rows = []
    for r in data:
        t, nm = r["createTile"], r["name"]
        if t < 0 or nm in placed:
            continue
        if not any(k in nm for k in ("Cage", "Jar", "Bowl", "Terrarium")):
            continue
        img_path = ROOT / f"vanilla-resource/Images/Tiles_{t}.png"
        if not img_path.exists():
            continue
        with Image.open(img_path) as im:
            w = im.size[0]
        if w == 36:
            rows.append((r["type"], nm, t, 2, 2, "jar"))
        elif w == 54:
            rows.append((r["type"], nm, t, 3, 2, "terrarium"))
    rows.sort(key=lambda x: (x[5], x[2], x[0]))
    return rows


def frame(tile, w, h):
    sheet = lights.atlas(f"Tiles_{tile}")
    raw = Image.new("RGBA", (w * 16, h * 16))
    for tx in range(w):
        for ty in range(h):
            raw.paste(sheet.crop((tx * 18, ty * 18, tx * 18 + 16, ty * 18 + 16)), (tx * 16, ty * 16))
    q = raw.resize((w * 8, h * 8), 0)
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


def sculpt(q, fam):
    """Sculpt rotational 3D glass jars/bowls and chamfered 3D rectangular glass terrariums."""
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

            if fam == "jar":
                # Circular rotational 3D glass jar / fishbowl.
                depth = min(span, 12)
                half = max(1, round(rad * depth / 2.0))
            else:
                # Chamfered rectangular 3D glass terrarium box (depth 12).
                half = 6 if dist_edge >= 2 else (5 if dist_edge == 1 else 4)

            fill = _row_fill(row, a, b, x)
            for d in range(-half, half):
                if d == -half:
                    col = c
                elif fam == "terrarium" and d == half - 1:
                    col = row[b - (x - a)] if row[b - (x - a)][3] else fill
                elif fam == "jar":
                    sx = round(
                        (a + b) / 2.0
                        + 0.4
                        * (span - 1)
                        * math.cos(2 * math.atan2(d + 0.5, x - (a + b) / 2.0))
                    )
                    sx = max(a, min(b, sx))
                    col = row[sx] if row[sx][3] else fill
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
    for k, name, t, w, h, fam in candidates():
        q = images[k] = frame(t, w, h)
        cells = vox[k] = sculpt(q, fam)
        volume, levels = join_diagonals(cells, q.height)
        volumes[k] = bridge(volume)[0]
        if levels:
            edges[k] = levels
        rows.append(
            {
                "id": k,
                "name": name,
                "tile": t,
                "style": 0,
                "family": fam,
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
            FAMILIES,
            sample,
            zoom=True,
            title="鱼缸、昆虫瓶与小型生态箱 · 50 款模型",
        )
    print("critter_jars_terrariums", len(rows), "reviewed", len(picks), flush=True)
    return len(rows) - len(picks)


if __name__ == "__main__":
    errors = build()
    if errors:
        raise SystemExit(f"Unresolved: {errors}")
