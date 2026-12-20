"""Upright, pedestal and fantasy pianos from tile 87."""

import json
import re

from dressers import frame as sheet_frame
from mechanical import ROOT, SRC, audit, export_models, inventory
from statues import join_diagonals
from topology import bridge

from furniture import gallery

OUT = ROOT / ".godot/pianos-study"
LABELS = {
    "upright": "立式",
    "pedestal": "单柱式",
    "wing": "展翼式",
    "compact": "矮柜式",
}


def candidates():
    names = {k: n for k, n, *_ in inventory()}
    code = (
        (SRC / "WorldGen.cs")
        .read_text()
        .split("public static int GetItemDrop_Pianos(int style)")[1]
        .split("return result;")[0]
    )
    ids = {
        int(s): int(k) for s, k in re.findall(r"case (\d+):\s*result = (\d+);", code)
    }
    # The previous batch omitted the glass model, first of styles 8..10.
    ids[8] = int(re.search(r"result = (\d+) \+ style - 8;", code)[1])
    for s, k in sorted(ids.items()):
        if s == 8 or s >= 21:
            yield k, names[k], s


def frame(s):
    return sheet_frame(s, 87)


def family(s):
    if s in (26, 33, 50, 57, 58, 62):
        return "pedestal"
    if s in (27, 32, 34, 35, 36, 37, 40, 41, 42, 43, 48, 49, 51, 55):
        return "wing"
    if s in (28, 30, 31, 38, 39, 52, 53, 54, 59, 60, 61, 64):
        return "compact"
    return "upright"


def sculpt(q, s):
    kind = family(s)
    vox = []
    for r in range(16):
        row = [x for x in range(24) if q.getpixel((x, r))[3]]
        for x in row:
            color = q.getpixel((x, r))
            side = min(x - row[0], row[-1] - x)
            # Keyboard shelf projects forward. The centre music rest sits on
            # the raised case and the pedal block reaches into the footwell.
            if r < 6:
                start = -3 if r < 2 or 9 <= x <= 14 else -2
                end = 4
                if kind == "wing" and (x < 5 or x > 18):
                    start, end = -1, 3
            elif r <= 8:
                start, end = (-7 if r == 7 else -6), 4
                if side == 0:
                    start = -5
            else:
                start, end = -2, 4
                if kind == "pedestal":
                    start, end = (-4, 5) if r >= 14 else (-2, 3)
                elif kind == "compact":
                    start = -4 if r >= 13 else -3
                elif side < (3 if s == 43 else 2) or (r >= 13 and 9 <= x <= 14):
                    start = -5
            for y in range(start, end):
                c = color
                if start < y < end - 1:
                    if r == 6 and y < -2:
                        c = q.getpixel((x, 7))
                    elif side == 0:
                        c = q.getpixel((min(23, x + 1) if x < 12 else max(0, x - 1), r))
                    elif r == 0:
                        c = q.getpixel((x, 1))
                elif y == end - 1 and side > 1:
                    c = q.getpixel((row[1], r))
                if not c[3]:
                    c = color
                vox.append([x, y, 15 - r, bytes(c[:3]).hex()])
    return bridge(vox)[0]


def mesh_for(vox, s):
    cells, edges = join_diagonals(vox, 16)
    if s == 8:
        # Attach the two floating glass highlights to the music rest with a
        # quarter-pixel lip, below the pixel centres on the transparent pane.
        edges = edges or list(range(17))
        layer = edges.index(12)
        if edges[layer + 1] > 12.25:
            edges.insert(layer + 1, 12.25)
            cells = [[x, y, z + int(z > layer), c] for x, y, z, c in cells]
            cells.extend([[x, y, z + 1, c] for x, y, z, c in cells if z == layer])
        color = next(c for x, y, z, c in cells if x == 6 and y == 0 and z == layer)
        cells.extend([[7, y, layer, color] for y in (-1, 0)])
    return cells, edges


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    for flag in ("furniture", "mask"):
        (OUT / f"{flag}.flag").touch()
    rows, images, vox, mesh, edges = [], {}, {}, {}, {}
    for k, n, s in candidates():
        q = images[k] = frame(s)
        vox[k] = sculpt(q, s)
        mesh[k], heights = mesh_for(vox[k], s)
        if heights:
            edges[k] = heights
        rows.append(
            {
                "id": k,
                "name": n,
                "tile": 87,
                "style": s,
                "family": family(s),
                "stage": 1,
                "status": "built",
            }
        )
    (OUT / "slice_edges.json").write_text(json.dumps(edges))
    export_models(OUT, list(images), list(images.values()), mesh, "catalog.gd.txt")
    audit(rows, images, vox, OUT, spacing=40)
    gallery(
        rows,
        images,
        OUT,
        LABELS,
        [k for k, _, s in candidates() if s in (8, 21, 26, 30, 34, 42, 51, 63)],
        title="钢琴 · 45 款",
        caption_gap=12,
    )


if __name__ == "__main__":
    main()
