"""Offline placed furniture studies in two-source-pixel units."""

import re
from functools import cache

from mechanical import IMG, ROOT, SRC, audit, export_models, inventory
from PIL import Image, ImageDraw, ImageFont
from review import review
from topology import bridge

OUT = ROOT / ".godot/furniture-study"
# TileObjectData. Only the first sheet region, before style wrapping or alternates.
LAYOUT = {
    337: ("AlphabetStatue", 2, 3, 36, 0, 36),
    105: ("Statue", 2, 3, 36, 0, 51),
    18: ("WorkBench", 2, 1, 36, 0, 51),
    497: ("Toilet", 1, 2, 0, 40, 51),
    104: ("Clock", 2, 5, 36, 0, 26),
    172: ("Sink", 2, 2, 0, 38, 30),
    87: ("Piano", 3, 2, 54, 0, 21),
    88: ("Dresser", 3, 2, 54, 0, 16),
    89: ("Bench", 3, 2, 54, 0, 21),
    90: ("Bathtub", 4, 2, 0, 36, 16),
    14: ("Table", 3, 2, 54, 0, 15),
    15: ("Chair", 1, 2, 0, 40, 18),
    79: ("Bed", 4, 2, 0, 36, 9),
    101: ("Bookcase", 3, 4, 54, 0, 18),
}


def candidates():
    names = {i: n for i, n, *_ in inventory()}
    source = (SRC / "Item.cs").read_text()
    found = {}
    for key, body in re.findall(r"case (\d+):([^:]+?)(?:break;|return;)", source):
        t = re.search(r"createTile = (14|15|79|101);", body)
        if not t:
            continue
        tile = int(t[1])
        kind, *_, limit = LAYOUT[tile]
        k = int(key)
        name = names.get(k, "")
        if not name.endswith(kind) or name in ("WoodenChair", "WoodenTable"):
            continue
        s = re.search(r"placeStyle = (\d+);", body)
        style = int(s[1]) if s else 0
        if style >= limit or (not style and name != kind):
            continue
        found[tile, style] = (k, name, tile, style)
    return [v for _, v in sorted(found.items())]


@cache
def sheet(tile):
    return Image.open(IMG / f"Tiles_{tile}.png").convert("RGBA")


def frame(tile, style):
    _, w, h, dx, dy, _ = LAYOUT[tile]
    row, style = divmod(style, 55) if tile == 105 else (0, style)
    p = Image.new(
        "RGBA", (w * 16, h * 16 + (2 if tile in (14, 15, 18, 172, 497) else 0))
    )
    for j in range(h):
        for i in range(w):
            x, y = style * dx + i * 18, row * 54 + style * dy + j * 18
            height = min(18, p.height - j * 16) if j == h - 1 else 16
            p.paste(sheet(tile).crop((x, y, x + 16, y + height)), (i * 16, j * 16))
    q = p.resize((p.width // 2, p.height // 2), 0)
    if p.tobytes() != q.resize(p.size, 0).tobytes() or set(
        q.getchannel("A").tobytes()
    ) - {0, 255}:
        raise ValueError("pixel grid")
    return q.crop(q.getbbox())


def sculpt(q, tile):
    w, h = q.size
    widths = [sum(bool(q.getpixel((x, r))[3]) for x in range(w)) for r in range(h)]
    seat = next((r for r, n in enumerate(widths) if n >= w - 1), h)
    top = [next((r for r in range(h) if q.getpixel((x, r))[3]), h) for x in range(w)]
    vox = []
    for r in range(h):
        row = [q.getpixel((x, r)) for x in range(w)]
        for x, c in enumerate(row):
            if not c[3]:
                continue
            edge = min(x, w - 1 - x)
            z = h - 1 - r
            # Left-facing chair sprite, seat between two pairs of legs.
            if tile == 15:
                half = 4
                if r < seat - 1:
                    half = 3 if r == 0 or (r >= 2 and x == w - 4) else 4
                split = 2 if r >= seat + 4 else 0
                start = -half
            elif tile == 14:
                half = 7 if r < 3 else 6
                split = 3 if r >= 4 else 0
                start = -half
            elif tile == 79:
                # Give the pillow a narrower span than the blanket.
                half = 8
                if 3 <= w - x <= 9 and r == top[x] and z >= 8:
                    half = 5
                split = 5 if z < 3 else 0
                start = -half
            else:
                # Recess two book bays and model the plinth and cornice.
                half = 4
                start = -4
                if edge >= 3 and (4 <= r < 11 or 14 <= r < 21):
                    start = -2 - (x // 2) % 2
                if r < 2 or z < 2:
                    start = -5
                split = 0
            for y in range(start, half):
                if -split <= y < split:
                    continue
                color = c
                if y != start:
                    if tile == 101:
                        # The back is panelled with wood sampled from the uprights.
                        sx = 1 if x % 6 else 0
                        sy = r
                        if y < half - 1:
                            sx = 1 if y in (-3, 2) else 2
                            if r == top[x] and r + 1 < h:
                                sx, sy = x, r + 1
                        panel = q.getpixel((sx, sy))
                        if panel[3]:
                            color = panel
                    elif tile == 79 and 3 <= w - x <= 9 and abs(y) > 5 and z >= 6:
                        if row[w // 2][3]:
                            color = row[w // 2]
                    elif tile == 14 and r < 3 and abs(y) < half - 1 and 1 <= x < w - 1:
                        sx = 1 + (x + abs(y) // 3) % (w - 2)
                        if row[sx][3]:
                            color = row[sx]
                    # The profile outlines the object. Inside the rim, sample
                    # the fabric, plank or upholstery one pixel past that outline.
                    if start + 1 <= y < half - 1 and tile != 101:
                        sx, sy = x, r
                        if x == 0 or not row[x - 1][3]:
                            sx = min(w - 1, x + 1)
                        elif x == w - 1 or not row[x + 1][3]:
                            sx = max(0, x - 1)
                        if r == top[x] and r + 1 < h:
                            sy = r + 1
                            if tile == 14 and 1 < x < w - 2:
                                sx = 1 + (x + abs(y) // 3) % (w - 2)
                            if tile == 79 and x < w - 9 and y in (-3, 2):
                                sy = min(r + 2, h - 1)
                        if tile == 15 and r < seat and y in (-3, 2):
                            sx = x
                        inside = q.getpixel((sx, sy))
                        if inside[3] and (sx, sy) != (x, r):
                            color = inside
                vox.append([x, y, z, bytes(color[:3]).hex()])
    return bridge(vox)[0]


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    (OUT / "furniture.flag").touch()
    rows = []
    images = {}
    vox = {}
    for k, n, t, s in candidates():
        q = frame(t, s)
        rows.append(
            {
                "id": k,
                "name": n,
                "family": LAYOUT[t][0],
                "tile": t,
                "style": s,
                "status": "built",
            }
        )
        images[k] = q
        vox[k] = sculpt(q, t)
    export_models(OUT, list(images), list(images.values()), vox, "catalog.gd.txt")
    audit(rows, images, vox, OUT, spacing=40)
    gallery(rows, images)


def gallery(
    rows,
    images,
    folder=OUT,
    labels=None,
    picks=None,
    *,
    zoom=False,
    alternate=None,
    title="家具模型对照",
    caption_gap=0,
):
    keys = list(images)

    def shot(k, a):
        i = keys.index(k)
        x = 768 + 225 * (i % 5 - 2)
        y = round(112.5 + 225 * ((i % 20) // 5))
        with Image.open(folder / f"1536-{i // 20}-{a}.png") as p:
            radius = min(110, 18 + 4 * max(images[k].size)) if zoom else 110
            return p.crop((x - radius, y - radius, x + radius, y + radius)).resize(
                (220, 220), 0
            )

    labels = labels or {
        "Table": "桌子",
        "Chair": "椅子",
        "Bed": "床",
        "Bookcase": "书架",
    }
    strips = review(
        folder, rows, images, shot, title=title, categories=labels, alternate=alternate
    )
    keep = [r["id"] for r in rows if r["status"] == "visual_review"]
    row_height = 218 + caption_gap
    for name, items, cols in [
        ("all", keep, 6),
        (
            "sample",
            [
                k
                for k in (picks or (639, 830, 224, 1472, 629, 809, 354, 2024))
                if k in keep
            ],
            4,
        ),
    ]:
        board = Image.new(
            "RGB",
            (220 * cols, row_height * ((len(items) + cols - 1) // cols)),
            "#27344a",
        )
        d = ImageDraw.Draw(board)
        font = ImageFont.truetype("DejaVuSans.ttf", 15)
        for i, k in enumerate(items):
            x = i % cols * 220
            y = i // cols * row_height
            board.paste(shot(k, 38), (x, y))
            d.text((x + 84, y + row_height - 25), f"#{k}", fill="#afc7de", font=font)
        board.save(folder / f"{name}.png")
    return strips


if __name__ == "__main__":
    main()
