"""Tile 376. Preserve the placed sprite, sculpt both end panels and wrap the trim."""

from mechanical import ROOT, audit, export_models, inventory
from PIL import Image
from topology import bridge

from furniture import gallery, sheet

OUT = ROOT / ".godot/crates-study"
# Item.SetDefaults and WorldGen's tile 376 drop switch, in horizontal style order.
IDS = [
    *range(2334, 2337),
    *range(3203, 3209),
    *range(3979, 3988),
    *range(4405, 4409),
    4877,
    4878,
    5002,
    5003,
]
LABELS = {
    "basic": "常规宝匣",
    "biome": "群落宝匣",
    "water": "冰雪与水域",
    "lava": "熔岩宝匣",
}


def candidates():
    names = {k: n for k, n, *_ in inventory()}
    for style, k in enumerate(IDS):
        group = (
            "basic"
            if style in (0, 1, 2, 9, 10, 11)
            else "biome"
            if style < 18
            else "lava"
            if style in (22, 23)
            else "water"
        )
        yield k, names[k], style, group


def frame(style):
    # TileObjectData.Style2x2, CoordinateHeights [16,18] with two-pixel gutters.
    p = Image.new("RGBA", (32, 34))
    for j, h in enumerate((16, 18)):
        for i in range(2):
            x, y = 36 * style + 18 * i, 18 * j
            p.paste(sheet(376).crop((x, y, x + 16, y + h)), (16 * i, 16 * j))
    q = p.resize((16, 17), 0)
    if q.resize(p.size, 0).tobytes() != p.tobytes():
        raise ValueError(style)
    return q


def depth(style, x, r):
    # Coordinates in the 16 x 17 source. Carve plank wells and raise the motif.
    a, b = min(x, 15 - x), min(r, 16 - r)
    rim = min(a, b)
    if rim == 0:
        return 6 if max(a, b) < 2 else 7
    if style in (0, 9):  # wooden diagonal brace
        return 8 if rim <= 2 or abs(x + r - 16) <= 1 else 6
    if style in (1, 10):  # inset metal plate with corner studs
        return 8 if a == b == 2 else 7 if rim <= 2 or a >= 6 else 6
    if style in (2, 11, 3, 12):  # gilded or corrupt X straps
        return 8 if abs(a - b) <= 1 else 7 if rim <= 2 else 6
    if style in (4, 13):  # crimson corner bosses
        return 8 if (a - 3) ** 2 + (b - 3) ** 2 <= 6 else 7 if a + b <= 8 else 6
    if style in (5, 14):  # dungeon grille
        return (
            8 if a in (3, 7) and b in (3, 7) else 7 if a in (3, 7) or b in (3, 7) else 6
        )
    if style in (6, 15):  # sky diamond
        return 8 if a + b >= 12 or a + b <= 4 else 7 if a + b >= 10 else 6
    if style in (7, 16):  # hallowed wings
        return 8 if a + b >= 13 or abs(a - b) <= 1 else 7 if b >= 6 else 6
    if style in (8, 17):  # jungle slats
        return 8 if b <= 2 else 7 if a in (2, 3, 6, 7) else 6
    if style in (18, 19):  # snow cap and horizontal planks
        return 8 if r <= 2 or r == 3 and a in (2, 5) else 6 if r in (6, 10, 14) else 7
    if style in (20, 21):
        return 8 if a + b < 6 or a + b >= 13 else 7 if abs(a - b) <= 1 else 6
    if style in (22, 23):
        return 8 if a + b >= 13 else 7 if a == b or rim == 1 else 6
    # Ocean porthole and four corner bindings
    radius = (x - 7.5) ** 2 + (r - 8) ** 2
    return 8 if 11 <= radius <= 23 or a + b <= 4 else 7 if radius <= 25 else 6


def sculpt(q, style):
    vox = []
    for r in range(q.height):
        row = [x for x in range(16) if q.getpixel((x, r))[3]]
        for x in row:
            edge = min(x - row[0], row[-1] - x)
            d = depth(style, x, r)
            for y in range(-d, d):
                # Wrap the original planks over the lid and sides, keeping both
                # end faces exact. The lid and side rails meet under a dark seam.
                c = q.getpixel((x, r))
                if abs(y + 0.5) < d - 1 and abs(y + 0.5) < 6:
                    if r == 0 or r == 16:
                        # Snow continues over the lid rather than becoming bare planks.
                        sample = q.getpixel(
                            (x, 1 if r == 0 and style in (18, 19) else y + 8)
                        )
                        if sample[3]:
                            c = sample
                    elif edge == 0:
                        sample = q.getpixel((y + 8, r))
                        if sample[3]:
                            c = sample
                vox.append([x, y, 16 - r, bytes(c[:3]).hex()])
    return bridge(vox)[0]


def main():
    OUT.mkdir(exist_ok=True)
    for flag in ("furniture", "mask"):
        (OUT / f"{flag}.flag").touch()
    images, vox, rows = {}, {}, []
    for k, n, s, family in candidates():
        images[k] = frame(s)
        vox[k] = sculpt(images[k], s)
        rows.append(
            {
                "id": k,
                "name": n,
                "tile": 376,
                "style": s,
                "family": family,
                "stage": 1,
                "status": "built",
            }
        )
    export_models(OUT, list(images), list(images.values()), vox, "catalog.gd.txt")
    audit(rows, images, vox, OUT, spacing=40)
    gallery(
        rows,
        images,
        OUT,
        LABELS,
        [2334, 2336, 3204, 3207, 3987, 4405, 4878, 5002],
        title="钓鱼宝匣 · 26 款",
        caption_gap=14,
        zoom=True,
    )


if __name__ == "__main__":
    main()
