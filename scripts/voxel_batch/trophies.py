"""Vanilla tile 240 trophy plaques. Back is flush with the wall at Y=0."""

import json
import math
from collections import Counter
from functools import cache

from mechanical import ROOT, audit, export_models, inventory
from PIL import Image
from statues import join_diagonals
from topology import bridge

from furniture import gallery, sheet

OUT = ROOT / ".godot/trophies-study"
# Eight wood swatches shared by tile 240's plaques. Separate the subject
# before finding its cross sections so the shield doesn't inflate the relief.
WOOD = {"78553c", "423022", "634732", "896245", "563e2c", "291e15", "b2815c", "ca9877"}


def candidates():
    names = {k: n for k, n, *_ in inventory()}
    # Item.SetDefaults. In particular, Betsy and the Dark Mage swap order.
    styles = {
        **dict(enumerate(range(1360, 1372))),
        **dict(enumerate(range(1855, 1857), 36)),
        **dict(enumerate(range(1960, 1963), 38)),
        **dict(enumerate(range(2446, 2450), 50)),
        **dict(enumerate([2489, 2589, 3357, 3358, 3359, 3595, 3867, 3866, 3868], 54)),
        72: 4783,
        73: 4958,
        75: 5108,
    }
    for s, k in styles.items():
        yield k, names[k], s


@cache
def frame(s):
    x, y = s % 36 * 54, s // 36 * 54
    p = Image.new("RGBA", (48, 48))
    for i in range(3):
        for j in range(3):
            a, b = x + i * 18, y + j * 18
            p.paste(sheet(240).crop((a, b, a + 16, b + 16)), (i * 16, j * 16))
    q = p.resize((24, 24), 0)
    if q.resize(p.size, 0).tobytes() != p.tobytes():
        raise ValueError(s)
    return q


def pixels(s):
    q = frame(s)
    return {
        (x, r): bytes(q.getpixel((x, r))[:3]).hex()
        for r in range(24)
        for x in range(24)
        if q.getpixel((x, r))[3]
    }


@cache
def plaque(fishing):
    # Recover shared wood grain across styles where an ornament hides it.
    boards = [pixels(s) for _, _, s in candidates() if (50 <= s <= 53) == fishing]
    wood = {}
    for r in range(24):
        for x in range(24):
            p = x, r
            colors = Counter(b[p] for b in boards if b.get(p) in WOOD)
            if colors:
                wood[p] = colors.most_common(1)[0][0]
            elif all(p in b for b in boards):
                wood[p] = "634732"
    return wood


def relief(s, x, r, d):
    if s in (1, 8, 9, 37, 59):
        # Rounded eyeballs and central orbs.
        return round(math.sqrt(max(1, d * 12)))
    if s == 60:  # an open book with a raised spine
        return 2 + round(2 * math.sin(math.pi * (x % 12) / 12))
    if s in (0, 3, 36, 53, 75):  # scythe, bone, hook, jaw, antlers
        return min(5, 1 + round(d))
    if s in (50, 51, 52):  # fish with narrow fins and tails
        return min(7, 1 + round(1.4 * d))
    if s in (55, 58, 72) and d < 3:
        return 2
    return min(9, round(2.5 * math.sqrt(d)))


def sculpt(s):
    colors = pixels(s)
    wood = plaque(50 <= s <= 53)
    subject = {p for p, c in colors.items() if c not in WOOD}
    rim = {
        (x + dx, r + dr)
        for x, r in subject
        for dx, dr in [(0, -1), (0, 1), (1, 0), (-1, 0)]
        if (x + dx, r + dr) not in subject
    }
    vox = []
    for (x, r), c in colors.items():
        z = 23 - r
        board = wood.get((x, r))
        if (x, r) not in subject:
            depth = 2 if c == "291e15" else 3
            for y in range(-depth, 0):
                vox.append([x, y, z, c])
            continue
        d = math.sqrt(min((x - i) ** 2 + (r - j) ** 2 for i, j in rim))
        depth = 3 + relief(s, x, r, d)
        # Overhanging silhouettes retain their own colour on the reverse.
        for y in range(-depth, 0 if board else -1):
            color = c
            if board and y >= -3:
                color = board
            elif y > -depth and d == 1:
                inward = (x + (1 if x < 12 else -1), r)
                if inward in subject:
                    color = colors[inward]
            vox.append([x, y, z, color])
    repaired, _ = bridge(vox)
    # A bridge can extend an overhang to the wall. Such a new rear cell
    # belongs to the rim of the plaque, not the ornament.
    for cell in repaired:
        if cell[1] == -1 and cell[3] not in WOOD:
            cell[3] = "291e15"
    return repaired


def join_relief(vox, height=24):
    # A diagonal between the relief and a thinner wood cell can leave an
    # enclosed gap behind the quarter-pixel joint. Fill only that depth span.
    joined, edges = join_diagonals(vox, height)
    columns = {}
    for x, y, z, c in joined:
        columns.setdefault((x, z), {})[y] = c
    for (x, z), depth in columns.items():
        for y in range(min(depth) + 1, max(depth)):
            if y not in depth:
                depth[y] = depth[y - 1]
                joined.append([x, y, z, depth[y]])
    return joined, edges


def build_wall_art(out, entries, model, labels, samples, title):
    out.mkdir(exist_ok=True)
    for flag in ["furniture", "mask"]:
        (out / f"{flag}.flag").touch()
    images, vox, mesh, slices, rows = {}, {}, {}, {}, []
    for k, n, s, group in entries:
        images[k] = frame(s)
        vox[k] = model(s)
        mesh[k], edges = join_relief(vox[k])
        if edges:
            slices[k] = edges
        rows.append(
            {
                "id": k,
                "name": n,
                "tile": 240,
                "style": s,
                "family": group,
                "status": "built",
            }
        )
    (out / "slice_edges.json").write_text(json.dumps(slices))
    export_models(out, list(images), list(images.values()), mesh, "catalog.gd.txt")
    audit(rows, images, vox, out, spacing=40)
    gallery(rows, images, out, labels, samples, title=title, caption_gap=14)


def main():
    build_wall_art(
        OUT,
        ((k, n, s, "fish" if 50 <= s <= 53 else "boss") for k, n, s in candidates()),
        sculpt,
        {"boss": "首领奖杯", "fish": "钓鱼奖杯"},
        [1361, 1364, 1371, 1960, 2448, 3595, 3867, 5108],
        "挂墙奖杯模型对照",
    )


if __name__ == "__main__":
    main()
