"""Placed work benches and toilets, first 51 styles excluding the basic bench."""

import re

from mechanical import ROOT, SRC, audit, export_models, inventory
from topology import bridge

from furniture import LAYOUT, frame, gallery

OUT = ROOT / ".godot/workshop-study"
# Item.cs assigns these individually, including non-sequential material variants.
BENCHES = [
    635,
    636,
    637,
    *range(811, 816),
    916,
    1145,
    1398,
    1401,
    1404,
    1461,
    1511,
    1795,
    1817,
    2229,
    2251,
    2252,
    2253,
    2534,
    673,
    2631,
    2632,
    2633,
    2826,
    3156,
    3158,
    3157,
    3909,
    3910,
    3949,
    3975,
]


def candidates():
    names = {k: n for k, n, *_ in inventory()}
    for tile, ids, start in [(18, BENCHES, 1), (497, range(4096, 4128), 0)]:
        for s, k in enumerate(ids, start):
            yield k, names[k], tile, s
    for k, t, s in re.findall(
        r"case (\d+):\s*DefaultToPlaceableTile\(\(ushort\)(18|497), (\d+)\)",
        (SRC / "Item.cs").read_text(),
    ):
        if int(s) < LAYOUT[int(t)][-1]:
            yield int(k), names[int(k)], int(t), int(s)


def brace_offsets(q):
    # At diagonal-only joints, recess one brace between the front and rear
    # legs. Leave a voxel of clearance to avoid sharing an edge or vertex.
    offsets = {}
    a = q.getchannel("A")
    for r in range(q.height - 1):
        for x in range(q.width - 1):
            u, v = (x, r), (x + 1, r)
            i, j = (x, r + 1), (x + 1, r + 1)
            if not a.getpixel(u):
                u, v, i, j = v, u, j, i
            if a.getpixel(u) and a.getpixel(j) and not (a.getpixel(v) or a.getpixel(i)):
                offsets[u] = r % 2 == 0
                offsets[j] = not offsets[u]
    return offsets


def sculpt(q, t):
    w, h = q.size
    widths = [sum(bool(q.getpixel((x, r))[3]) for x in range(w)) for r in range(h)]
    rim = next(r for r, n in enumerate(widths) if n >= max(widths) * 0.8)
    offsets = brace_offsets(q) if t == 18 else {}
    # Keep the rails solid through the last recessed joint.
    legs = max(rim + 3, max((r for _, r in offsets), default=0) + 2)
    vox = []
    for r in range(h):
        for x in range(w):
            p = q.getpixel((x, r))
            if not p[3]:
                continue
            edge = min(x, w - 1 - x)
            gap = 0
            if t == 18:
                depth = 5 if r <= rim + 1 else 4
                # Separate front and back supports except for solid cabinets.
                if r >= legs and widths[r] < w * 0.8:
                    gap = 2
                if (x, r) in offsets:
                    if offsets[x, r]:
                        depth, gap = 1, 0
                    else:
                        gap = 2
            elif r < rim:
                depth = 3
            else:
                # Rounded lip, inset bowl, narrowed pedestal and flared base.
                depth = 4 if r <= rim + 2 else (3 if r == h - 1 or r <= rim + 4 else 2)
                if edge == 0 and r <= rim + 4:
                    depth -= 1
                if 1 < x < w - 2 and r <= rim + 1:
                    gap = 2
            for y in range(-depth, depth):
                if -gap <= y < gap:
                    continue
                c = p
                if -depth < y < depth - 1 and r == rim and edge > 0:
                    inner = q.getpixel((x, min(h - 1, r + 1)))
                    if inner[3]:
                        c = inner
                vox.append([x, y, h - r - 1, bytes(c[:3]).hex()])
    return bridge(vox)[0]


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    rows = []
    images = {}
    vox = {}
    for k, name, t, s in candidates():
        q = frame(t, s)
        rows.append(
            {
                "id": k,
                "name": name,
                "tile": t,
                "style": s,
                "family": str(t),
                "status": "built",
            }
        )
        images[k] = q
        vox[k] = sculpt(q, t)
    export_models(OUT, list(images), list(images.values()), vox, "catalog.gd.txt")
    audit(rows, images, vox, OUT)
    keep = {r["id"] for r in rows if r["status"] == "visual_review"}
    picks = [k for k in (635, 812, 1461, 3910, 4096, 4103, 4113, 4228) if k in keep]
    gallery(rows, images, OUT, {"18": "工作台", "497": "马桶"}, picks)


if __name__ == "__main__":
    main()
