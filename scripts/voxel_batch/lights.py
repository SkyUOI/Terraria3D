"""Lit placed tiles, reconstructed from vanilla on/off frames."""

import json
import math
from functools import cache

from mechanical import IMG, ROOT, audit, export_models, inventory
from PIL import Image
from topology import bridge

from furniture import gallery

OUT = ROOT / ".godot/lights-study"
# Item.cs style offsets, first page of TileObjectData, flame atlas in TileDrawing.
SPEC = {
    33: ("蜡烛", 1, 1, 1, [(2045, 10, 4), (2153, 3, 14), (2648, 4, 22)]),
    34: ("吊灯", 3, 3, 3, [(2055, 11, 7), (2141, 4, 18), (2652, 6, 27)]),
    42: ("灯笼", 1, 2, 13, [(2032, 12, 10), (2145, 4, 22)]),
    93: ("落地灯", 1, 3, 4, [(2082, 10, 1), (2129, 6, 11), (2643, 5, 22)]),
    100: ("烛台", 2, 2, 2, [(2092, 12, 1), (2149, 4, 13), (2664, 5, 22)]),
}


@cache
def atlas(name):
    return Image.open(IMG / f"{name}.png").convert("RGBA")


def frame(t, s, *, unlit=False):
    _, w, h, f, _ = SPEC[t]
    height = 20 if t == 33 else 16

    def cut(p, offset):
        im = Image.new("RGBA", (16 * w, h * height))
        for i in range(w):
            for j in range(h):
                x, y = (i + offset * w) * 18, (s * h + j) * (height + 2)
                im.paste(p.crop((x, y, x + 16, y + height)), (16 * i, j * height))
        return im

    sheet = atlas(f"Tiles_{t}")
    lit = cut(sheet, 0)
    bbox = lit.getbbox()

    def logical(p):
        return p.crop(bbox).resize(
            ((bbox[2] - bbox[0]) // 2, (bbox[3] - bbox[1]) // 2), 0
        )

    q = logical(lit)
    if q.resize(lit.crop(bbox).size, 0).tobytes() != lit.crop(bbox).tobytes() or set(
        q.getchannel("A").tobytes()
    ) - {0, 255}:
        raise ValueError("pixel grid")
    off = logical(cut(sheet, 1))
    if unlit:
        return off
    flame = logical(cut(atlas(f"Flame_{f}"), 0))
    glow = []
    for x in range(q.width):
        for r in range(q.height):
            p = q.getpixel((x, r))
            if p[3] and (p != off.getpixel((x, r)) or flame.getpixel((x, r))[3]):
                glow.append((x, q.height - 1 - r))
    if not glow:
        raise ValueError("unlit")
    return q, glow


def sculpt(q, t):
    w, h = q.size
    vox = []
    for r in range(h):
        row = [q.getpixel((x, r)) for x in range(w)]
        for x, c in enumerate(row):
            if not c[3]:
                continue
            a = b = x
            while a and row[a - 1][3]:
                a -= 1
            while b < w - 1 and row[b + 1][3]:
                b += 1
            width = b - a + 1
            radius = math.sqrt(1 - ((2 * x - a - b) / width) ** 2)
            depth = width
            if t in (34, 100):
                # Narrow branches, deeper central boss.
                depth = min(width, 6 if abs(x - (w - 1) / 2) < 3 else 4)
            if t == 42 and r < h // 3:
                depth = min(width, 3)
            half = max(1, round(radius * depth / 2))
            for y in range(-half, half):
                color = c
                if y != -half:
                    sx = round(
                        (a + b) / 2
                        + 0.4
                        * (width - 1)
                        * math.cos(2 * math.atan2(y + 0.5, x - (a + b) / 2))
                    )
                    color = row[sx]
                vox.append([x, y, h - 1 - r, bytes(color[:3]).hex()])
    return bridge(vox)[0]


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    (OUT / "furniture.flag").touch()
    names = {k: n for k, n, *_ in inventory()}
    rows = []
    images = {}
    vox = {}
    emit = {}
    for t, (_, _, _, _, ranges) in SPEC.items():
        for first, count, style in ranges:
            for i in range(count):
                k = first + i
                item = {
                    "id": k,
                    "name": names[k],
                    "tile": t,
                    "family": str(t),
                    "style": style + i,
                    "status": "built",
                }
                rows.append(item)
                try:
                    q, glow = frame(t, style + i)
                except ValueError as e:
                    item["status"] = "hold: " + str(e)
                    continue
                images[k] = q
                vox[k] = sculpt(q, t)
                emit[k] = glow
    (OUT / "emit.json").write_text(json.dumps(emit))
    export_models(OUT, list(images), list(images.values()), vox, "catalog.gd.txt")
    audit(rows, images, vox, OUT, spacing=40)
    good = [r for r in rows if r["status"] == "visual_review"]
    picks = [
        k
        for k in (2142, 2063, 2133, 2082, 2037, 2040, 2151, 2155)
        if any(r["id"] == k for r in good)
    ]
    gallery(
        rows, images, OUT, {str(t): v[0] for t, v in SPEC.items()}, picks, zoom=True
    )


if __name__ == "__main__":
    main()
