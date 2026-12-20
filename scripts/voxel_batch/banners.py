"""Hanging decorative banners, TileObjectData 91 styles 0–21."""

import json
from functools import cache

from mechanical import ROOT, audit, export_models, inventory
from PIL import Image
from topology import bridge
from trophies import join_relief

from furniture import gallery, sheet

OUT = ROOT / ".godot/banners-study"
LABELS = {
    "color": "四色旗",
    "desert": "沙漠",
    "sky": "天空",
    "dungeon": "地牢",
    "hell": "地狱",
}


def candidates():
    names = {k: n for k, n, *_ in inventory()}
    style = 0
    for family, start, count in [
        ("color", 337, 4),
        ("desert", 789, 3),
        ("sky", 845, 3),
        ("dungeon", 1451, 6),
        ("hell", 1464, 6),
    ]:
        for k in range(start, start + count):
            yield k, names[k], style, family
            style += 1


@cache
def frame(style):
    p = Image.new("RGBA", (16, 48))
    for i in range(3):
        x, y = (style % 111) * 18, (style // 111) * 54 + i * 18
        p.paste(sheet(91).crop((x, y, x + 16, y + 16)), (0, 16 * i))
    q = p.resize((8, 24), 0)
    if q.resize(p.size, 0).tobytes() != p.tobytes():
        raise ValueError(style)
    return q


def sculpt(style):
    q = frame(style)
    vox = []
    for r in range(q.height):
        for x in range(q.width):
            pixel = q.getpixel((x, r))
            if not pixel[3]:
                continue
            c = bytes(pixel[:3]).hex()
            # Horizontal pin, rolled loops and cloth. Move both faces of
            # each fold together, keeping the badge readable from behind.
            if r == 0:
                lo, hi = -2, 2
            elif r == 1:
                lo, hi = -2, 1
            else:
                fold = (0, 1, 0, -1, -1, 0, 1, 0)[x]
                if style in (5, 9, 13, 16, 17, 21):
                    fold = -fold
                drape = 1 if 6 <= r < 14 else -1 if r >= 20 else 0
                mid = fold + drape
                lo, hi = mid - 1, mid + 1
                # Overlap both faces where the billow steps across a pleat.
                # Otherwise diagonally opposite voxels can pinch at a vertex.
                if r in (5, 14, 20):
                    hi += 1
                if r < 3 or r == 23 or not q.getpixel((x, r + 1))[3]:
                    lo -= 1
            for y in range(lo, hi):
                vox.append([x, y, 23 - r, c])
    return bridge(vox)[0]


def build(out, entries, model, labels, picks, title):
    out.mkdir(exist_ok=True)
    for flag in ["furniture", "mask"]:
        (out / f"{flag}.flag").touch()
    images, vox, mesh, slices, rows = {}, {}, {}, {}, []
    for k, n, s, family in entries:
        images[k] = frame(s)
        vox[k] = model(s)
        mesh[k], edges = join_relief(vox[k])
        if edges:
            slices[k] = edges
        rows.append(
            {
                "id": k,
                "name": n,
                "tile": 91,
                "style": s,
                "family": family,
                "stage": 1,
                "status": "built",
            }
        )
    (out / "slice_edges.json").write_text(json.dumps(slices))
    export_models(out, list(images), list(images.values()), mesh, "catalog.gd.txt")
    audit(rows, images, vox, out, spacing=40)
    gallery(
        rows,
        images,
        out,
        labels,
        picks,
        title=title,
        caption_gap=14,
        zoom=True,
    )


if __name__ == "__main__":
    build(
        OUT,
        candidates(),
        sculpt,
        LABELS,
        [337, 789, 846, 1451, 1453, 1456, 1464, 1469],
        "悬挂装饰旗",
    )
