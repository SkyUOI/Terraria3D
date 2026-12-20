"""Remaining tile 88 styles, respecting the 37-column visual wrap."""

import json
import re

from mechanical import ROOT, SRC, audit, export_models, inventory
from PIL import Image
from statues import join_diagonals
from topology import bridge

from furniture import gallery, sheet

OUT = ROOT / ".godot/dressers-study"
LABELS = {
    "drawer": "抽屉式",
    "cabinet": "柜门式",
    "asymmetric": "偏置柜体",
    "ornate": "异形柜体",
}


def candidates():
    names = {k: n for k, n, *_ in inventory()}
    code = (
        (SRC / "WorldGen.cs")
        .read_text()
        .split("public static int GetItemDrop_Dressers(int style)")[1]
        .split("return result;")[0]
    )
    for s, k in re.findall(r"case (\d+):\s*result = (\d+);", code):
        # Styles 0..15 are already installed from interiors.py.
        if int(s) >= 16:
            yield int(k), names[int(k)], int(s)


def frame(style, tile=88):
    row, col = divmod(style, 37)
    p = Image.new("RGBA", (48, 32))
    for j in range(2):
        for i in range(3):
            x = 54 * col + i * 18
            y = 36 * row + j * 18
            p.paste(sheet(tile).crop((x, y, x + 16, y + 16)), (i * 16, j * 16))
    q = p.resize((24, 16), 0)
    if q.resize(p.size, 0).tobytes() != p.tobytes():
        raise ValueError(style)
    return q


def family(s):
    if s in (34, 35, 36, 37, 55, 56, 62):
        return "asymmetric"
    if s in (17, 23, 27, 28, 29, 32, 47, 49, 51, 52, 54, 58):
        return "cabinet"
    if s in (20, 21, 30, 31, 33, 40, 41, 42, 43, 44, 45, 50, 64):
        return "ornate"
    return "drawer"


def sculpt(q, s):
    kind = family(s)
    vox = []
    for r in range(16):
        row = [x for x in range(24) if q.getpixel((x, r))[3]]
        for x in row:
            c = q.getpixel((x, r))
            side = min(x - row[0], row[-1] - x)
            rim = r < 3
            foot = r >= 13
            depth = 5 if rim else 4
            if kind == "ornate" and side == 0 and not rim:
                depth = 3
            if kind == "asymmetric" and 34 <= s <= 37 and r >= 6:
                depth = 3 if x >= 10 else 5
            if kind == "cabinet":
                pull = x in (10, 13) and 6 <= r <= 9
                seam = x in (11, 12)
            elif kind == "asymmetric":
                pull = x in (5, 6) and r in (5, 9, 12)
                seam = x == 14
            else:
                pull = x in (10, 11, 12, 13) and r in (5, 9, 13)
                seam = r in (7, 11)
            front = -depth
            if not rim and side >= 2:
                if pull:
                    front -= 1
                elif seam and not foot:
                    front += 1
            for y in range(front, depth):
                if foot and -2 <= y < 2 and len(row) < 18:
                    continue
                color = c
                if front < y < depth - 1:
                    sample = (
                        q.getpixel((x, min(15, r + 1)))
                        if rim
                        else q.getpixel((max(0, min(23, x + (1 if x < 12 else -1))), r))
                    )
                    if sample[3] and (rim or side == 0):
                        color = sample
                elif y == depth - 1 and side >= 2:
                    color = q.getpixel((row[1 + y % 2], r))
                vox.append([x, y, 15 - r, bytes(color[:3]).hex()])
    return bridge(vox)[0]


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    for flag in ("furniture", "mask"):
        (OUT / f"{flag}.flag").touch()
    rows, images, vox, mesh, edges = [], {}, {}, {}, {}
    for k, n, s in candidates():
        q = images[k] = frame(s)
        vox[k] = sculpt(q, s)
        mesh[k], heights = join_diagonals(vox[k], 16)
        if heights:
            edges[k] = heights
        rows.append(
            {
                "id": k,
                "name": n,
                "tile": 88,
                "style": s,
                "family": family(s),
                "stage": 1,
                "status": "built",
            }
        )
    (OUT / "slice_edges.json").write_text(json.dumps(edges))
    export_models(OUT, list(images), list(images.values()), mesh, "catalog.gd.txt")
    audit(rows, images, vox, OUT, spacing=40)
    if len(rows) != 49 or any(row["status"] != "visual_review" for row in rows):
        raise ValueError("Incomplete dresser batch, see checks.csv")
    gallery(
        rows,
        images,
        OUT,
        LABELS,
        [k for k, _, s in candidates() if s in (16, 20, 22, 24, 30, 34, 45, 63)],
        title="梳妆台 · 49 款",
        caption_gap=12,
    )


if __name__ == "__main__":
    main()
