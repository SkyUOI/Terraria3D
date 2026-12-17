"""Additional placed tile styles, including Item.cs grouped placeStyle assignments."""

from collections import deque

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


GLASS_TINT = (0x3E, 0x79, 0x94, 0xFF)
_STEPS = ((1, 0), (-1, 0), (0, 1), (0, -1))


def _enclosed_holes(q):
    w, h = q.size
    transparent = {
        (x, r) for x in range(w) for r in range(h) if not q.getpixel((x, r))[3]
    }
    outside = set()
    todo = deque(p for p in transparent if p[0] in (0, w - 1) or p[1] in (0, h - 1))
    outside.update(todo)
    while todo:
        x, r = todo.popleft()
        for dx, dr in _STEPS:
            nb = (x + dx, r + dr)
            if nb in transparent and nb not in outside:
                outside.add(nb)
                todo.append(nb)
    return transparent - outside


def _fill_enclosed(q, *, rows=None, color=GLASS_TINT):
    """Close see-through glass panes into opaque voxel glass, keeping the outer outline."""
    for x, r in _enclosed_holes(q):
        if rows is None or r in rows:
            q.putpixel((x, r), color)


def _sample_neighbor(q, x, r):
    for dx in (1, -1, 0):
        for dr in (0, 1, -1):
            if not dx and not dr:
                continue
            nx, nr = x + dx, r + dr
            if 0 <= nx < q.width and 0 <= nr < q.height:
                c = q.getpixel((nx, nr))
                if c[3]:
                    return c
    raise ValueError(f"no opaque neighbor for notch pixel {(x, r)}")


def _close_diagonal_notches(q):
    """Fill the right-hand corner of diagonal-only contacts so voxel edges stay manifold."""
    w, h = q.size
    while True:
        opaque = {(x, r) for x in range(w) for r in range(h) if q.getpixel((x, r))[3]}
        notches = []
        for x, r in sorted(opaque):
            for dr in (-1, 1):
                other = (x + 1, r + dr)
                if other not in opaque:
                    continue
                if (x + 1, r) not in opaque and (x, r + dr) not in opaque:
                    notches.append((x + 1, r))
        if not notches:
            return
        for x, r in notches:
            q.putpixel((x, r), _sample_neighbor(q, x, r))


# Glass furniture sprites use transparent panes/highlights that cannot stay see-through in
# the opaque voxel study. Fill enclosed panes with the sprite's mid-glass shade while
# preserving existing highlights/outline. A few sprites also have diagonally detached
# details (faucet pipe, glass sparkles, bone-bathtub scallop teeth): close the single-pixel
# notch so the extruded voxel union is one watertight component.
def _repair_frame(k, q):
    if k == 2254:  # GlassPiano: fill the two upper side glass panes only.
        _fill_enclosed(q, rows=range(2, 5))
    elif k == 2075:  # GlassBathtub: fill the enclosed glass cutouts.
        _fill_enclosed(q)
    elif k in (336, 2128):  # Bathtub spout pipe / BoneBathtub scallop teeth.
        _close_diagonal_notches(q)
    return q


def _seal_nonmanifold(vox, q):
    """Add hidden voxels behind existing front pixels to seal edge-only voxel contacts."""
    cells = {(x, y, z): c for x, y, z, c in vox}
    diagonals = ((1, 1, 0), (1, -1, 0), (1, 0, 1), (1, 0, -1), (0, 1, 1), (0, 1, -1))
    for _ in range(256):
        front = {}
        for x, y, z in cells:
            key = (x, z)
            if key not in front or y < front[key]:
                front[key] = y
        pairs = []
        for x, y, z in sorted(cells):
            for dx, dy, dz in diagonals:
                d = (x + dx, y + dy, z + dz)
                if d not in cells:
                    continue
                diff = [i for i, (a, b) in enumerate(zip((x, y, z), d)) if a != b]
                a, b = diff
                p = [x, y, z]
                o1 = p.copy()
                o1[a] = d[a]
                o2 = p.copy()
                o2[b] = d[b]
                o1, o2 = tuple(o1), tuple(o2)
                if o1 not in cells and o2 not in cells:
                    pairs.append(((x, y, z), d, o1, o2))
        placed = False
        for a, b, o1, o2 in pairs:
            choices = [o for o in (o1, o2) if (o[0], o[2]) in front]
            if not choices:
                continue
            choices.sort(key=lambda o: (o[1] < front[(o[0], o[2])], abs(o[1])))
            o = choices[0]
            x, y, z = o
            color = cells[a]
            if y < front[(x, z)]:
                color = bytes(q.getpixel((x, q.height - 1 - z))[:3]).hex()
            cells[o] = color
            placed = True
            break
        if not placed:
            break
    return [[x, y, z, c] for (x, y, z), c in cells.items()]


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
    return _seal_nonmanifold(bridge(vox)[0], q)


def main():
    from furniture import gallery

    OUT.mkdir(parents=True, exist_ok=True)
    (OUT / "furniture.flag").touch()
    rows = []
    images = {}
    vox = {}
    for k, n, t, s in candidates():
        q = _repair_frame(k, frame(t, s))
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
