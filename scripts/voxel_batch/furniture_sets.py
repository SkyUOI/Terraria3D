"""Complete the remaining furniture styles from the multi-page tile atlases."""

import json
import sys

import fixtures
import interiors
import workshop
from mechanical import ROOT, audit, export_models
from PIL import Image
from statues import join_diagonals
from topology import bridge

import furniture

sys.path.insert(0, str(ROOT / "scripts/model_pipeline"))
from reference import OUT as INDEX
from reference import export_items

OUT = ROOT / ".godot/furniture-sets-study"
# Earlier hand-authored, GLB and baked ranges (including the wooden models).
INSTALLED = {
    14: set(range(14)) - {6},
    469: set(),
    15: set(range(17)) - {1, 7},
    79: set(range(9)),
    89: set(range(21)),
    90: set(range(15)) - {0, 4, 13},
    101: set(range(18)) - {2, 4, 14},
    18: set(range(51)),
    104: set(range(25)) - {3, 10},
    172: set(range(31)) - {15, 18, 29},
    497: set(range(51)),
}
KINDS = {
    14: "桌子",
    469: "桌子",
    15: "椅子",
    79: "床",
    89: "长椅和沙发",
    90: "浴缸",
    101: "书架",
    18: "工作台",
    104: "落地钟",
    172: "水槽",
    497: "马桶",
}
# TileDrawing.GetTileDrawData: (style stride X/Y, styles per page, page stride X/Y)
LAYOUT = {
    14: (54, 0, 36, 0, 38),
    469: (54, 0, 32, 0, 38),
    15: (0, 40, 51, 36, 0),
    497: (0, 40, 51, 36, 0),
    79: (0, 36, 56, 144, 0),
    90: (0, 36, 56, 144, 0),
    89: (54, 0, 37, 0, 36),
    101: (54, 0, 37, 0, 72),
    18: (36, 0, 56, 0, 20),
    104: (36, 0, 56, 0, 90),
    172: (0, 38, 53, 36, 0),
}
GROUPS = {
    "tables": (14, 469, 15),
    "beds": (79, 89),
    "baths": (90, 101),
    "fixtures": (18, 104, 172, 497),
}


def candidates(tiles=KINDS, include_old=False):
    source = INDEX / "items.json"
    items = json.loads(source.read_text()) if source.exists() else export_items()
    for item in sorted(items, key=lambda i: (i["createTile"], i["placeStyle"])):
        t, s = item["createTile"], item["placeStyle"]
        if t in tiles and (include_old or s not in INSTALLED[t]):
            yield item["type"], item["name"], t, s


def frame(t, s):
    _, w, h, *_ = furniture.LAYOUT[14 if t == 469 else t]
    dx, dy, wrap, px, py = LAYOUT[t]
    page, col = divmod(s, wrap)
    extra = 2 if t in (14, 469, 15, 497, 172, 18) else 0
    raw = Image.new("RGBA", (w * 16, h * 16 + extra))
    for y in range(h):
        for x in range(w):
            left = col * dx + page * px + 18 * x
            top = col * dy + page * py + 18 * y
            end = top + 16 + (extra if y == h - 1 else 0)
            raw.paste(
                furniture.sheet(t).crop((left, top, left + 16, end)), (x * 16, y * 16)
            )
    q = raw.resize((raw.width // 2, raw.height // 2), 0)
    # Three sprites have single-source-pixel seams. Keep the dominant
    # opaque colour in split 2×2 cells, including the thin outside outlines.
    if (t, s) in {(89, 49), (104, 53), (497, 57)}:
        from collections import Counter

        for x in range(q.width):
            for y in range(q.height):
                samples = Counter(
                    raw.getpixel((2 * x + i, 2 * y + j))
                    for i in range(2)
                    for j in range(2)
                )
                if len(samples) > 1:
                    q.putpixel((x, y), max(samples, key=lambda c: (samples[c], c[3])))
    elif q.resize(raw.size, 0).tobytes() != raw.tobytes() or not q.getbbox():
        raise ValueError(f"Frame {t}/{s} not on the source grid")
    return q.crop(q.getbbox())


def sculpt(q, t):
    if t in (14, 469, 15, 79, 101):
        cells = furniture.sculpt(q, 14 if t == 469 else t)
    elif t in (89, 90):
        cells = interiors.sculpt(q, t)
    elif t in (104, 172):
        cells = fixtures.sculpt(q, t)
    else:
        cells = workshop.sculpt(q, t)
    if set(q.getchannel("A").tobytes()) - {0, 255}:
        for cell in cells:
            col = q.getpixel((cell[0], q.height - 1 - cell[2]))
            if 0 < col[3] < 255:
                cell[3] = bytes(col).hex()
    return cells


def bind_inlays(volume, levels, height):
    """Support glass glints and separated inlays using recessed quarter-pixel rails."""
    edges = levels or list(range(height + 1))
    cells = {(x, y, z): c for x, y, z, c in volume}
    unseen = set(cells)
    parts = []
    while unseen:
        part = [min(unseen)]
        unseen.remove(part[0])
        for x, y, z in part:
            for d in (-1, 1):
                for p in ((x + d, y, z), (x, y + d, z), (x, y, z + d)):
                    if p in unseen:
                        part.append(p)
                        unseen.remove(p)
        parts.append(set(part))
    parts.sort(key=len, reverse=True)
    body = parts.pop(0)
    rails = {}
    while parts:
        choices = []
        for i, part in enumerate(parts):
            for x, y, z in sorted(part):
                if edges[z + 1] - edges[z] < 0.5 or edges[z] % 1:
                    continue
                for d in (-1, 1):
                    for steps in range(1, 40):
                        p = (x + d * steps, y, z)
                        if p in cells:
                            if p in body:
                                choices.append((steps, abs(y), i, x, y, z, d))
                            break
        steps, _, i, x, y, z, d = min(choices)
        for step in range(1, steps):
            rails[x + step * d, y, z] = cells[x, y, z]
        body.update(parts.pop(i))
    cuts = {z for _, _, z in rails}
    new_edges = []
    result = []
    for z in range(len(edges) - 1):
        base = len(new_edges)
        new_edges.append(edges[z])
        if z in cuts:
            new_edges.append(edges[z] + 0.25)
        for x, y, row, col in volume:
            if row == z:
                result.append([x, y, base, col])
                if z in cuts:
                    result.append([x, y, base + 1, col])
        for (x, y, row), col in rails.items():
            if row == z:
                result.append([x, y, base, col])
    return result, new_edges + [height]


def mesh(k, pixels, height):
    volume, levels = join_diagonals(pixels, height)
    volume = bridge(volume)[0]
    if k in (1713, 1719, 2075, 6067, 6086, 2239):
        volume, levels = bind_inlays(volume, levels, height)
    return volume, levels


def build(group):
    folder = OUT / group
    folder.mkdir(exist_ok=True, parents=True)
    for fn in ("mask", "tall"):
        (folder / f"{fn}.flag").touch()
    rows, images, projections, volumes, edges = [], {}, {}, {}, {}
    for k, name, t, s in candidates(GROUPS[group]):
        q = images[k] = frame(t, s)
        pixels = projections[k] = sculpt(q, t)
        volumes[k], levels = mesh(k, pixels, q.height)
        if levels:
            edges[k] = levels
        rows.append(
            {
                "id": k,
                "name": name,
                "tile": t,
                "style": s,
                "family": KINDS[t],
                "stage": 1,
                "status": "built",
            }
        )
    (folder / "slice_edges.json").write_text(json.dumps(edges))
    export_models(
        folder, list(images), list(images.values()), volumes, "catalog.gd.txt"
    )
    audit(rows, images, projections, folder, spacing=48)
    picks = [r["id"] for r in rows if r["status"] == "visual_review"]
    if picks:
        furniture.gallery(
            rows,
            images,
            folder,
            {KINDS[t]: KINDS[t] for t in GROUPS[group]},
            picks[:: max(1, len(picks) // 8)][:8],
            title="家具系列 · " + group,
            caption_gap=12,
        )
    print(group, len(rows), "reviewed", len(picks), flush=True)
    return len(rows) - len(picks)


if __name__ == "__main__":
    errors = sum(build(group) for group in (sys.argv[1:] or GROUPS))
    if errors:
        raise SystemExit(f"Unresolved: {errors}")
