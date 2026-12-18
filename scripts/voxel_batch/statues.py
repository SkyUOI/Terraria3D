"""Static statues and vases on the first row of the placed tile 105 atlas."""

import json
import re

from mechanical import ROOT, SRC, audit, export_models, inventory
from topology import bridge

from furniture import LAYOUT, frame, gallery

OUT = ROOT / ".godot/statues-study"


def candidates():
    names = {k: n for k, n, *_ in inventory()}
    source = (SRC / "Item.cs").read_text()
    for key, body in re.findall(r"case (\d+):([^:]+?)(?:break;|return;)", source):
        if "createTile = 105;" not in body:
            continue
        match = re.search(r"placeStyle = (\d+);", body)
        if not match and "placeStyle =" in body:
            continue
        s = int(match[1]) if match else 0
        if s < LAYOUT[105][-1]:
            yield int(key), names[int(key)], 105, s


def sculpt(q, style):
    w, h = q.size
    vox = []
    vase = 46 <= style <= 49
    weapon = style in {3, 6, 19, 21, 22, 24, 25, 29, 33}
    broad = style in {4, 17, 20, 23, 27, 30, 35, 36, 37, 38}
    widths = [sum(bool(q.getpixel((x, r))[3]) for x in range(w)) for r in range(h)]
    base = 0 if vase else (7 if min(widths[-7:]) >= w - 2 else 3)
    for r in range(h):
        row = [q.getpixel((x, r)) for x in range(w)]
        x = 0
        while x < w:
            if not row[x][3]:
                x += 1
                continue
            left = x
            while x < w and row[x][3]:
                x += 1
            span = x - left
            for i in range(left, x):
                p = row[i]
                edge = min(i - left, x - i - 1)
                z = h - 1 - r
                # Elliptic cross section per continuous run keeps limbs separate.
                scale = 1 if vase or broad else (0.37 if weapon else 0.72)
                depth = max(
                    1, round(((edge + 0.5) * (span - edge - 0.5)) ** 0.5 * scale)
                )
                if z < base:
                    depth = min(6, span // 2) - max(0, 2 - edge)
                elif vase and r < 2:
                    depth = 4
                elif not vase and not weapon and not broad:
                    depth = min(5, depth)
                offset = 0
                if style == 1 and r < 10:
                    # Angel wings sweep behind the head, with a short joint at
                    # the shoulders. The central figure stays on the plinth.
                    wing = min(i, w - 1 - i)
                    if wing < 6:
                        depth = min(depth, 2)
                        offset = 1 if wing >= 4 else 2
                    else:
                        depth = min(depth, 2 if r < 5 else 3)
                elif style == 9 and r < 5:
                    # A pair of ears above the rabbit's rounded head.
                    depth = min(depth, 1)
                elif style in {0, 5, 10, 11, 12, 13, 40, 41} and z >= base:
                    depth = min(depth, 4 if edge >= 3 else 3)
                gap = 2 if vase and r < 2 and abs(i - (w - 1) / 2) < 2 else 0
                for y in range(-depth, depth):
                    if -gap <= y < gap:
                        continue
                    c = p
                    if -depth < y < depth - 1 and edge == 0 and span > 3:
                        c = row[i + (1 if i == left else -1)]
                    if z == base - 1 and abs(y) < depth - 1 and edge > 1:
                        inside = q.getpixel((i, r + 1))
                        if inside[3]:
                            c = inside
                    if r == 0 and not vase and abs(y) < depth - 1 and edge > 0:
                        below = q.getpixel((i, 1))
                        if below[3]:
                            c = below
                    vox.append([i, y + offset, z, bytes(c[:3]).hex()])
    return bridge(vox)[0]


def join_diagonals(vox, height):
    """Split only the slices with a corner contact. Extend the lower pixel
    upward 1/4 unit, preserving every original pixel centre and the pivot."""
    cells = {(x, y, z): c for x, y, z, c in vox}
    joins = {}
    for (x, y, z), c in cells.items():
        if (x, y, z + 1) in cells:
            continue
        for dx in (-1, 1):
            if (x + dx, y, z + 1) in cells and (x + dx, y, z) not in cells:
                joins[x, y, z + 1] = c
    if not joins:
        return vox, None
    levels = {z for x, y, z in joins}
    edges = []
    result = []
    for z in range(height):
        edges.append(z)
        if z in levels:
            edges.append(z + 0.25)
    edges.append(height)
    for j, a in enumerate(edges[:-1]):
        for x, y, z, c in vox:
            if z == int(a):
                result.append([x, y, j, c])
        for (x, y, z), c in joins.items():
            if z == a:
                result.append([x, y, j, c])
    return result, edges


def build_batch(out, entries, model, labels, samples):
    out.mkdir(parents=True, exist_ok=True)
    (out / "furniture.flag").touch()
    rows = []
    images = {}
    vox = {}
    for k, name, t, s, family in entries:
        q = frame(t, s)
        rows.append(
            {
                "id": k,
                "name": name,
                "tile": t,
                "style": s,
                "family": family,
                "status": "built",
            }
        )
        images[k] = q
        vox[k] = model(q, t, s)
    mesh_cells = {}
    slices = {}
    for k, q in images.items():
        mesh_cells[k], edges = join_diagonals(vox[k], q.height)
        if edges:
            slices[k] = edges
    (out / "slice_edges.json").write_text(json.dumps(slices))
    export_models(
        out, list(images), list(images.values()), mesh_cells, "catalog.gd.txt"
    )
    audit(rows, images, vox, out, spacing=40)
    keep = {r["id"] for r in rows if r["status"] == "visual_review"}
    gallery(rows, images, out, labels, [k for k in samples if k in keep], zoom=True)


def main():
    entries = (
        (k, n, t, s, "vase" if n.endswith("Vase") else "statue")
        for k, n, t, s in candidates()
    )
    build_batch(
        OUT,
        entries,
        lambda q, t, s: sculpt(q, s),
        {"statue": "雕像", "vase": "花瓶"},
        (52, 440, 445, 447, 471, 473, 1153, 1408),
    )


if __name__ == "__main__":
    main()
