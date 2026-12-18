"""Tile 139. Two 2x2 states per music box, 56 styles per atlas column."""

import csv
import json
import re
import zipfile

from mechanical import ROOT, SRC, audit, export_models, inventory
from PIL import Image
from statues import join_diagonals
from topology import bridge

from furniture import gallery, sheet

OUT = ROOT / ".godot/musicboxes-study"
PICKS = (562, 1596, 1606, 2742, 3235, 4992, 6145, 6146)


def candidates():
    names = {k: n for k, n, *_ in inventory()}
    styles = {
        int(s): int(k)
        for k, s in re.findall(
            r"case (\d+):\s*DefaultToMusicBox\((\d+)\)", (SRC / "Item.cs").read_text()
        )
    }
    # The other two case groups use offsets in Item.SetDefaults.
    for start, ids in [(13, range(1596, 1611)), (33, range(3235, 3238))]:
        styles.update(enumerate(ids, start))
    for s, k in sorted(styles.items()):
        yield k, names[k], s


def pixels(style, on):
    x = (2 * (style // 56) + int(on)) * 36
    y = (style % 56) * 36
    p = Image.new("RGBA", (32, 32))
    for i in range(2):
        for j in range(2):
            a, b = x + i * 18, y + j * 18
            p.paste(sheet(139).crop((a, b, a + 16, b + 16)), (i * 16, j * 16))
    return p


def frame(style, on):
    p = pixels(style, on)
    # One foot on the unlit variant is a single source pixel high. Its true
    # lower edge is restored in the mesh by split_foot.
    if style == 97 and not on:
        p.paste(p.crop((28, 30, 30, 31)), (28, 31))
    q = p.resize((16, 16), 0)
    if q.resize(p.size, 0).tobytes() != p.tobytes():
        raise ValueError(f"Nonuniform pixels: {style} {on}")
    return q


def sculpt(q, style, on):
    vox = []
    round_body = style in {
        13,
        19,
        23,
        26,
        28,
        29,
        30,
        36,
        41,
        53,
        68,
        73,
        75,
        85,
        87,
        88,
        89,
        90,
        96,
        97,
        99,
        100,
    }
    for r in range(16):
        row = [q.getpixel((x, r)) for x in range(16)]
        band = [x for x, c in enumerate(row) if c[3]]
        if not band:
            continue
        for x in band:
            edge = min(x - band[0], band[-1] - x)
            start, end = -5, 5
            if round_body:
                depth = max(
                    1, round(((edge + 0.5) * (len(band) - edge - 0.5)) ** 0.5 * 0.8)
                )
                start, end = -depth, depth
            elif on and r < 6:
                # Raised hinged panel, with the hinge along the back edge.
                start, end = 2, 5
            elif r < 8:
                start, end = -5, 5
            elif r < 14:
                start = -4 if edge >= 2 else -5
                if 6 <= x <= 9 and r < 11:
                    start = -5
            elif len(band) < 10:
                start, end = -4, 4
            if not round_body and edge == 0 and len(band) > 8:
                start += 1
                end -= 1
            for y in range(start, end):
                c = row[x]
                if y != start:
                    if edge < 2 or y == end - 1:
                        c = row[band[min(1, len(band) - 1)]]
                    if (
                        r < 9
                        and edge >= 1
                        and (r == 0 or not q.getpixel((x, r - 1))[3] or r == 6)
                    ):
                        inside = q.getpixel((x, r + 1))
                        if inside[3]:
                            c = inside
                vox.append([x, y, 15 - r, bytes(c[:3]).hex()])
    return bridge(vox)[0]


def split_foot(cells, edges):
    edges = edges or list(range(17))
    result = []
    for x, y, z, c in cells:
        if z == 0 and x != 14:
            result.append([x, y, 0, c])
        result.append([x, y, z + 1, c])
    return result, [0, 0.5, *edges[1:]]


def build(on):
    out = OUT / "playing" if on else OUT
    out.mkdir(parents=True, exist_ok=True)
    (out / "furniture.flag").touch()
    (out / "mask.flag").touch()
    rows = []
    images = {}
    vox = {}
    mesh = {}
    edges = {}
    for k, n, s in candidates():
        q = frame(s, on)
        images[k] = q
        rows.append(
            {
                "id": k,
                "name": n,
                "tile": 139,
                "style": s,
                "family": "music",
                "status": "built",
            }
        )
        vox[k] = sculpt(q, s, on)
        cells, levels = join_diagonals(vox[k], 16)
        if s == 97 and not on:
            cells, levels = split_foot(cells, levels)
        if levels:
            edges[k] = levels
        mesh[k] = cells
    (out / "slice_edges.json").write_text(json.dumps(edges))
    export_models(out, list(images), list(images.values()), mesh, "catalog.gd.txt")
    half = {} if on else {(5639, 14, 15): ((0.25, True), (0.75, False))}
    audit(rows, images, vox, out, spacing=40, half_pixels=half)


def present():
    alternate = None
    entries = list(candidates())
    for on in (True, False):
        out = OUT / "playing" if on else OUT
        with (out / "checks.csv").open() as file:
            rows = list(csv.DictReader(file))
        for row in rows:
            row["id"] = int(row["id"])
        if [(r["id"], r["status"]) for r in rows] != [
            (k, "visual_review") for k, _, _ in entries
        ]:
            raise ValueError(f"Unverified states in {out}")
        images = {k: frame(s, on) for k, n, s in entries}
        alternate = gallery(
            rows,
            images,
            out,
            {"music": "音乐盒"},
            PICKS,
            zoom=True,
            alternate=alternate,
            title="音乐盒模型对照",
        )

    with zipfile.ZipFile(OUT / "musicboxes.zip", "w", zipfile.ZIP_DEFLATED) as archive:
        for k, n, s in entries:
            archive.write(OUT / f"{k}.glb", f"{k}_{n}/off.glb")
            archive.write(OUT / "playing" / f"{k}.glb", f"{k}_{n}/on.glb")
    # Show each closed model directly above its open counterpart.
    with (
        Image.open(OUT / "sample.png") as off,
        Image.open(OUT / "playing/sample.png") as on,
    ):
        board = Image.new("RGB", (off.width, off.height * 2))
        for j in range(2):
            for i, source in enumerate((off, on)):
                board.paste(
                    source.crop((0, j * 218, off.width, (j + 1) * 218)),
                    (0, (2 * j + i) * 218),
                )
        board.save(OUT / "pairs.png")


if __name__ == "__main__":
    for on in (False, True):
        build(on)
    present()
