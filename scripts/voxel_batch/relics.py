"""Tile 617. The hovering gold figure and stationary plinth are independent."""

import json
import math
from functools import cache

from mechanical import IMG, ROOT, audit, export_models, inventory
from PIL import Image
from statues import join_diagonals
from topology import bridge

from furniture import gallery, sheet

OUT = ROOT / ".godot/relics-study"


def candidates():
    names = {k: n for k, n, *_ in inventory()}
    for s, k in enumerate([*range(4924, 4951), 5110]):
        yield k, names[k], s


@cache
def atlas():
    return Image.open(IMG / "Extra_198.png").convert("RGBA")


def frame(s):
    # Extra_198 has 28 frames with two transparent trailing pixels per axis.
    # The top rests three logical pixels above the base so it can bob by two.
    p = Image.new("RGBA", (48, 70))
    p.paste(atlas().crop((0, 50 * s, 48, 50 * s + 48)), (0, 0))
    for i in range(3):
        p.paste(sheet(617).crop((18 * i, 54, 18 * i + 16, 70)), (16 * i, 54))
    q = p.resize((24, 35), 0)
    if q.resize(p.size, 0).tobytes() != p.tobytes():
        raise ValueError(f"Not a 2x2 pixel grid: {s}")
    return q


def sculpt(q, s):
    cells = []
    # Round thick lobes independently. Thin horns, petals, teeth and wings
    # retain their narrow profiles even on the widest rows.
    solid = {(x, r) for r in range(24) for x in range(24) if q.getpixel((x, r))[3]}
    rim = {
        (x + i, r + j)
        for x, r in solid
        for i, j in ((1, 0), (-1, 0), (0, 1), (0, -1))
        if (x + i, r + j) not in solid
    }
    for r in range(q.height):
        for x in range(q.width):
            pixel = q.getpixel((x, r))
            if not pixel[3]:
                continue
            z = q.height - r - 1
            if z < 8:
                depth = [9, 9, 8, 7, 7, 8, 8, 7][z] - max(0, 3 - min(x, 23 - x))
            else:
                d = min((x - i) ** 2 + (r - j) ** 2 for i, j in rim)
                depth = min(9, round(math.sqrt(5 * math.sqrt(d))))
                if s in (15, 16, 22):  # saucer, sailing ship and open spellbook
                    depth = min(depth, 4 if s != 22 else 2)
                elif s in (4, 19, 24, 25, 26) and abs(x - 11.5) > 6:
                    depth = min(depth, 2)
                elif s in (0, 3, 5, 9, 18, 21) and d >= 9:
                    depth += 1
            for y in range(-depth, depth):
                color = pixel
                if (
                    -depth < y < depth - 1
                    and (r == 0 or not q.getpixel((x, r - 1))[3])
                    and z > 0
                ):
                    below = q.getpixel((x, r + 1))
                    if below[3]:
                        color = below
                # Continue the gold trim around both sides instead of stretching
                # the dark outline across the entire profile.
                if -depth < y < depth - 1:
                    if z < 8:
                        side = q.getpixel(
                            (round((y + depth) * 23 / (2 * depth - 1)), r)
                        )
                        if side[3]:
                            color = side
                    elif d == 1:
                        inward = 1 if x < 12 else -1
                        if (x + inward, r) in solid:
                            color = q.getpixel((x + inward, r))
                cells.append([x, y, z, bytes(color[:3]).hex()])
    return bridge(cells)[0]


def main():
    OUT.mkdir(exist_ok=True)
    for flag in ["furniture", "mask", "relic", "tall"]:
        (OUT / f"{flag}.flag").touch()
    images, vox, mesh, slices, rows = {}, {}, {}, {}, []
    for k, n, s in candidates():
        q = images[k] = frame(s)
        vox[k] = sculpt(q, s)
        mesh[k], edges = join_diagonals(vox[k], q.height)
        if edges:
            slices[k] = edges
        rows.append(
            {
                "id": k,
                "name": n,
                "tile": 617,
                "style": s,
                "family": "relic",
                "status": "built",
            }
        )
    (OUT / "slice_edges.json").write_text(json.dumps(slices))
    export_models(OUT, list(images), list(images.values()), mesh, "catalog.gd.txt")
    audit(rows, images, vox, OUT, spacing=48, components=2)
    gallery(
        rows,
        images,
        OUT,
        {"relic": "大师圣物"},
        [4924, 4926, 4927, 4929, 4934, 4938, 4948, 5110],
        title="大师圣物模型对照",
        caption_gap=28,
    )


if __name__ == "__main__":
    main()
