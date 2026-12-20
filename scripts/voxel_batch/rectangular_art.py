"""Placed art on tiles 245 and 246, including four Strange Growth styles."""

import json
from functools import cache

from mechanical import ROOT, audit, export_models, inventory
from PIL import Image
from topology import bridge
from trophies import join_relief

from furniture import gallery, sheet

OUT = ROOT / ".godot/rectangular-art-study"

# Item.SetDefaults and WorldGen.Check2x3Wall / Check3x2Wall.
ITEMS = {
    245: [
        *range(1474, 1479),
        1495,
        1577,
        4638,
        4639,
        4659,
        4726,
        4727,
        4728,
        5086,
        5246,
        *([5247] * 4),
        *range(5248, 5258),
        5488,
        5530,
        5634,
    ],
    246: [*range(1479, 1495), 1541, 1542, 1908, 4661, 4729, *range(5258, 5274)],
}


def candidates():
    names = {k: n for k, n, *_ in inventory()}
    for t, ids in ITEMS.items():
        for s, k in enumerate(ids):
            variant = k == 5247 and s > 15
            key = f"{k}-{s}" if variant else k
            yield key, names[k], t, s


@cache
def frame(t, s):
    w, h = (2, 3) if t == 245 else (3, 2)
    x, y = (s * 36, 0) if t == 245 else (0, s * 36)
    image = Image.new("RGBA", (16 * w, 16 * h))
    for i in range(w):
        for j in range(h):
            a, b = x + i * 18, y + j * 18
            image.paste(sheet(t).crop((a, b, a + 16, b + 16)), (i * 16, j * 16))
    q = image.resize((8 * w, 8 * h), 0)
    if q.resize(image.size, 0).tobytes() != image.tobytes():
        raise ValueError((t, s))
    return q


def depth(t, s, x, r, a, b, color):
    # a and b measure distance to the vertical and horizontal rails.
    d = min(a, b)
    if t == 245:
        if s == 12 and r >= 16:  # translucent drips below the frame
            return 1
        if s in (7, 8, 13):
            return 5 if max(a, b) < 3 else 4 if d == 1 else 3 if d == 0 else 2
        if s in (6, 20):
            return 4 if a < 2 or b < 2 else 2
        if s in (26, 27, 28, 30):
            return 2 if d == 0 else 1
        if s in (10, 11, 14, 19, 22, 24, 29, 31):
            return 3 if d == 0 else 2
    else:
        if 2 <= s <= 15:  # scrolls with projecting dowels and hanging loops
            if r < 2 and 8 <= x <= 15:
                return 1
            if a < 2 and b < 4:
                return 5
            return 4 if r in (2, 3, 13, 14) else 2
        if s == 18:  # holly berries, overlapping leaves and ribbon
            red, green, _blue = color[:3]
            return 6 if red > green else 4 if green > 90 else 2
        if s in (16, 17, 21, 30):
            return 5 if max(a, b) < 4 else 4 if d == 1 else 3 if d == 0 else 2
        if s == 27:
            # Elliptic wooden rim.
            distance = ((x - 11.5) / 12) ** 2 + ((r - 7.5) / 8) ** 2
            return 4 if distance > 0.68 else 3 if distance > 0.5 else 2
        if s in (24, 25, 28, 29, 33, 34, 36):
            return 3 if d == 0 else 2
    return 4 if d == 1 else 3 if d == 0 else 2


def sculpt(t, s):
    q = frame(t, s)
    left, top, right, bottom = q.getbbox()
    if (t, s) == (245, 12):
        bottom = 16
    vox = []
    for r in range(q.height):
        for x in range(q.width):
            color = q.getpixel((x, r))
            if not color[3]:
                continue
            a, b = min(x - left, right - 1 - x), min(r - top, bottom - 1 - r)
            h = depth(t, s, x, r, a, b, color)
            c = bytes(color if color[3] != 255 else color[:3]).hex()
            for y in range(-h, 0):
                vox.append([x, y, q.height - r - 1, c])
    return bridge(vox)[0]


def main():
    OUT.mkdir(exist_ok=True)
    for flag in ["furniture", "mask"]:
        (OUT / f"{flag}.flag").touch()
    images, vox, mesh, slices, rows = {}, {}, {}, {}, []
    for k, n, t, s in candidates():
        images[k] = frame(t, s)
        vox[k] = sculpt(t, s)
        mesh[k], edges = join_relief(vox[k], images[k].height)
        if edges:
            slices[k] = edges
        family = "portrait" if t == 245 else "scroll" if 2 <= s <= 15 else "landscape"
        rows.append(
            {
                "id": k,
                "name": n,
                "tile": t,
                "style": s,
                "family": family,
                "stage": 2 if isinstance(k, str) else 1,
                "status": "built",
            }
        )
    (OUT / "slice_edges.json").write_text(json.dumps(slices))
    export_models(OUT, list(images), list(images.values()), mesh, "catalog.gd.txt")
    # The three detached droplets in 4728 are part of the original drawing.
    audit(rows, images, vox, OUT, spacing=40, components={4728: 4})
    gallery(
        rows,
        images,
        OUT,
        {"portrait": "竖幅", "landscape": "横幅与挂饰", "scroll": "卷轴"},
        [1474, 4639, 5086, 5247, 1486, 1908, 5258, 5264],
        title="矩形墙饰模型对照",
        caption_gap=14,
    )


if __name__ == "__main__":
    main()
