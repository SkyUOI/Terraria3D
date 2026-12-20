"""Tile 242 large wall artworks. Vanilla WorldGen.Place6x4Wall wraps at 27."""

import json
from functools import cache

from mechanical import ROOT, audit, export_models, inventory
from PIL import Image
from topology import bridge
from trophies import join_relief

from furniture import gallery, sheet

OUT = ROOT / ".godot/large-art-study"
ITEMS = [
    *range(1421, 1427),
    *range(1433, 1440),
    *range(1500, 1503),
    1573,
    *range(1846, 1851),
    *range(2281, 2284),
    2495,
    2497,
    *range(2865, 2868),
    2995,
    *range(3055, 3060),
    3596,
    *range(4632, 4638),
    4658,
    4725,
    5085,
    *range(5121, 5125),
    *range(5234, 5246),
    5274,
    5308,
    5310,
    5389,
    5483,
    5486,
    5487,
    5489,
    5491,
    5531,
    5635,
    5630,
    5636,
]


@cache
def frame(style):
    col, row = divmod(style, 27)
    p = Image.new("RGBA", (96, 64))
    for i in range(6):
        for j in range(4):
            x, y = col * 108 + i * 18, row * 72 + j * 18
            p.paste(sheet(242).crop((x, y, x + 16, y + 16)), (16 * i, 16 * j))
    q = p.resize((48, 32), 0)
    if q.resize(p.size, 0).tobytes() != p.tobytes():
        raise ValueError(style)
    return q


def family(s):
    if s in (22, 23, 24, 25, 39, 40):
        return "relief"
    if s in (3, 9, 10, 11, 12, 16, 17, 30, 37, 44, 51):
        return "rails"
    if s in (
        0,
        4,
        5,
        6,
        7,
        8,
        14,
        15,
        18,
        19,
        20,
        21,
        26,
        27,
        28,
        29,
        31,
        32,
        33,
        34,
        35,
        36,
        38,
        50,
        52,
        54,
        57,
        61,
        62,
        66,
        68,
        72,
    ):
        return "carved"
    return "classic"


def depth(s, x, r, a, b, p):
    d = min(a, b)
    red, green, blue = p[:3]
    if s in (22, 23, 24):
        # Skins hang tail left. Round the muzzle and shoulders above the hide.
        muzzle = ((x - 41) / 6) ** 2 + ((r - 16) / 6) ** 2
        if muzzle < 1:
            return 3 + round(5 * (1 - muzzle) ** 0.5)
        if x < 12:
            return 2
        return 3 if 28 <= x <= 38 and abs(r - 16) < 8 else 2
    if s == 25:
        return 3 if d < 2 or x in (9, 10, 32) else 2
    if s == 39:
        # Fossil slabs: carved bones project from a rough stone matrix.
        return 3 + (red > 90) + (red > 135) + (red > 165)
    if s == 40:
        return 3 if red < 150 else 5 if d <= 2 else 4
    if s == 71:
        # Drapes and window mullions frame the landscape.
        if a <= max(3, 10 - r // 2):
            return 5 if a % 4 in (1, 2) else 4
        return 3 if red < 88 and green < 80 and blue < 70 else 2
    if s == 15 and x in (15, 16, 31, 32):
        return 5
    if s == 51:
        return 5 if b <= 2 else 2
    if family(s) == "rails":
        if max(a, b) < 4:
            return 6
        return 4 if a in (1, 2) else 3 if b in (1, 2) else 2
    if family(s) == "carved":
        if max(a, b) < 5:
            return 6 if min(a, b) >= 1 else 4
        if s in (27, 28, 29) and d < 3:
            return 4
        if s in (31, 32, 33, 34, 35) and d < 3:
            return 5 if (x + r) % 8 < 3 else 3
        if s in (36, 38, 50) and b <= 4 and abs(x - 23.5) < 7:
            return 5
        return 4 if d == 1 else 3 if d <= 2 else 2
    if s in (46, 47, 48, 49):
        return 5 if d == 1 else 4 if d <= 3 else 2
    if s in (45, 53, 55, 59, 60, 63, 64, 65, 67, 69, 73):
        return 3 if d == 0 else 2
    return 4 if d == 1 else 3 if d == 0 else 2


def sculpt(s):
    q = frame(s)
    left, top, right, bottom = q.getbbox()
    vox = []
    for r in range(q.height):
        for x in range(q.width):
            pixel = q.getpixel((x, r))
            if not pixel[3]:
                continue
            a, b = min(x - left, right - 1 - x), min(r - top, bottom - 1 - r)
            h = depth(s, x, r, a, b, pixel)
            c = bytes(pixel if pixel[3] != 255 else pixel[:3]).hex()
            # Keep the picture inset against a backing in the frame palette.
            back = c
            if family(s) != "relief" and h == 2 and pixel[3] == 255:
                rail = q.getpixel((x, top + 1 if r < 16 else bottom - 2))
                if rail[3] == 255:
                    back = bytes(rail[:3]).hex()
            for y in range(-h, 0):
                vox.append([x, y, 31 - r, back if y == -1 else c])
    return bridge(vox)[0]


def main():
    OUT.mkdir(exist_ok=True)
    for flag in ["furniture", "mask", "wide"]:
        (OUT / f"{flag}.flag").touch()
    names = {k: n for k, n, *_ in inventory()}
    images, vox, mesh, slices, rows = {}, {}, {}, {}, []
    for s, k in enumerate(ITEMS):
        images[k] = frame(s)
        vox[k] = sculpt(s)
        mesh[k], edges = join_relief(vox[k], 32)
        if edges:
            slices[k] = edges
        rows.append(
            {
                "id": k,
                "name": names[k],
                "tile": 242,
                "style": s,
                "family": family(s),
                "status": "built",
            }
        )
    (OUT / "slice_edges.json").write_text(json.dumps(slices))
    export_models(OUT, list(images), list(images.values()), mesh, "catalog.gd.txt")
    audit(rows, images, vox, OUT, spacing=64)
    gallery(
        rows,
        images,
        OUT,
        {
            "classic": "经典画框",
            "rails": "横杆与包角",
            "carved": "装饰画框",
            "relief": "兽皮与浮雕",
        },
        [1424, 1437, 1847, 2281, 3596, 4634, 5122, 5531],
        title="6×4 大幅墙饰对照",
        caption_gap=14,
    )


if __name__ == "__main__":
    main()
