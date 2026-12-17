"""Additional placed tile styles, including Item.cs grouped placeStyle assignments."""

from mechanical import ROOT, audit, export_models, inventory
from topology import bridge

from furniture import LAYOUT, frame

OUT = ROOT / ".godot/interiors-study"
# First sheet regions only. Table lists the first item ID, count and first style.
RANGES = {
    87: [(2245, 3, 5), (2254, 3, 8), (2376, 10, 11)],
    88: [(2386, 11, 5)],
    89: [(2397, 20, 1)],
    90: [(2072, 10, 1), (2124, 5, 11)],
}


def candidates():
    names = {k: n for k, n, *_ in inventory()}
    ids = {n: k for k, n in names.items()}
    for t, ranges in RANGES.items():
        kind = LAYOUT[t][0]
        for i, wood in enumerate(
            ["", "Ebonwood", "RichMahogany", "Pearlwood", "Shadewood"]
            if t in (87, 88)
            else [""]
        ):
            n = wood + kind
            yield ids[n], n, t, i
        for first, count, s in ranges:
            for i in range(count):
                k = first + i
                yield k, names[k], t, s + i


def sculpt(q, t):
    w, h = q.size
    top = [next((r for r in range(h) if q.getpixel((x, r))[3]), h) for x in range(w)]
    rim = sorted(top)[w // 2]
    vox = []
    for x in range(w):
        edge = min(x, w - x - 1)
        for r in range(h):
            c = q.getpixel((x, r))
            if not c[3]:
                continue
            z = h - 1 - r
            split = 0
            if t == 87:
                # Keyboard projects from the upright case, pedals at the foot.
                start = -6 if 6 <= r <= 8 else (-3 if r < 6 else -2)
                if z < 2 and abs(x - w // 2) < 3:
                    start = -4
                end = 4
            elif t == 88:
                # Drawer pulls and overhanging top.
                start = -5 if r <= 2 or (r % 4 == 1 and sum(c[:3]) < 180) else -4
                end = 4
                if z < 2:
                    split = 2
            elif t == 89:
                # Leave leg space below the seat and recess the central seam.
                end = 5
                start = 1 if r < rim + 5 and edge > 2 else -5
                if edge > 2 and r == rim + 5:
                    start = -4
                if z < 3:
                    split = 3
            else:
                # Tub rim around an empty basin; narrow spouts above the rim.
                end = 7 if r >= rim else 2
                if z < 3:
                    end = 5
                start = -end
                if r < rim:
                    start, end = 4, 7
                if r >= rim and z >= 4 and edge >= 3:
                    split = 5 if r < rim + 4 else 4
            for y in range(start, end):
                if -split <= y < split:
                    continue
                color = c
                if start < y < end - 1:
                    sx, sy = x, r
                    if r == top[x] and r + 1 < h:
                        sy += 1
                    if x == 0 or not q.getpixel((x - 1, r))[3]:
                        sx = min(w - 1, x + 1)
                    elif x == w - 1 or not q.getpixel((x + 1, r))[3]:
                        sx = max(0, x - 1)
                    if t == 87 and r == 6:
                        sy = 7
                    if t == 89 and r == rim + 5:
                        sy = min(r + 1, h - 1)
                    inner = q.getpixel((sx, sy))
                    if inner[3]:
                        color = inner
                if y == end - 1 and t != 90:
                    panel = q.getpixel((2 + x % 2, r))
                    if panel[3]:
                        color = panel
                vox.append([x, y, z, bytes(color[:3]).hex()])
    return bridge(vox)[0]


def main():
    from furniture import gallery

    OUT.mkdir(parents=True, exist_ok=True)
    (OUT / "furniture.flag").touch()
    rows = []
    images = {}
    vox = {}
    for k, n, t, s in candidates():
        q = frame(t, s)
        images[k] = q
        vox[k] = sculpt(q, t)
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
    export_models(OUT, list(images), list(images.values()), vox, "catalog.gd.txt")
    audit(rows, images, vox, OUT, spacing=40)
    labels = {
        "Piano": "钢琴",
        "Dresser": "梳妆台",
        "Bench": "长椅与沙发",
        "Bathtub": "浴缸",
    }
    picks = [
        r["id"]
        for t in LAYOUT
        if t in RANGES
        for r in [i for i in rows if i["tile"] == t and i["status"] == "visual_review"][
            :2
        ]
    ]
    gallery(rows, images, OUT, labels, picks)


if __name__ == "__main__":
    main()
