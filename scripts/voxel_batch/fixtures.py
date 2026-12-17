"""First 26 grandfather clocks and 30 sinks in vanilla placed tile order."""

from collections import deque

from mechanical import ROOT, audit, export_models, inventory
from topology import bridge

from furniture import frame, gallery

OUT = ROOT / ".godot/fixtures-study"
CLOCKS = [359, *range(2237, 2242), 2560, 2575, *range(2591, 2607), 2809, 3128]
SINKS = [*range(2827, 2856), 3149]


def candidates():
    names = {k: n for k, n, *_ in inventory()}
    for tile, ids in [(104, CLOCKS), (172, SINKS)]:
        for style, k in enumerate(ids):
            yield k, names[k], tile, style


GLASS_TINT = (0x3E, 0x79, 0x94, 0xFF)
_STEPS = ((1, 0), (-1, 0), (0, 1), (0, -1))


def _fill_enclosed(q, color=GLASS_TINT):
    """Close see-through glass cutouts into opaque voxel glass, keeping the outline."""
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
    for x, r in transparent - outside:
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
    vox = []
    widths = [sum(bool(q.getpixel((x, r))[3]) for x in range(w)) for r in range(h)]
    rim = next(r for r, n in enumerate(widths) if n >= max(widths) * 0.75)
    cabinet = widths[-4] >= w * 0.65
    for r in range(h):
        row = [q.getpixel((x, r)) for x in range(w)]
        for x, p in enumerate(row):
            if not p[3]:
                continue
            edge = min(x, w - 1 - x)
            z = h - r - 1
            gap = 0
            if t == 104:
                # Proud mouldings, projecting dial and recessed pendulum panel.
                start, end = -4, 4
                if r < 3 or z < 4:
                    start, end = -5, 5
                elif ((x - (w - 1) / 2) ** 2 + (r - 9) ** 2) <= 16:
                    start = -5
                elif 16 <= r < h - 6 and edge >= 4:
                    start = -2
            elif r < rim:
                # Swivel spout at the back, bending over the bowl.
                start, end = (0 if r <= 1 else 3), 6
            elif r < rim + 5:
                end = 6
                start = -6 if r < rim + 2 else -5
                if edge >= 3 and r < rim + 4:
                    gap = 3
            else:
                end = 5 if cabinet else min(4, 1 + widths[r] // 3)
                start = -end
                if cabinet and z < 2:
                    gap = 2
            for y in range(start, end):
                if -gap <= y < gap:
                    continue
                c = p
                if y != start:
                    if t == 104 or (cabinet and r >= rim + 5):
                        # Sample side trim without repeating the clock face or handles.
                        band = [i for i in range(w) if row[i][3]]
                        sx = band[min(len(band) - 1, 1 if y % 4 else 2)]
                        c = row[sx]
                    elif edge < 2 or y == end - 1:
                        sx = min(w - 1, max(0, x + (1 if x < w // 2 else -1)))
                        if row[sx][3]:
                            c = row[sx]
                    if r == rim and t == 172 and r + 1 < h:
                        inside = q.getpixel((x, r + 1))
                        if inside[3]:
                            c = inside
                vox.append([x, y, z, bytes(c[:3]).hex()])
    return _seal_nonmanifold(bridge(vox)[0], q)


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    (OUT / "tall.flag").touch()
    rows = []
    images = {}
    vox = {}
    for k, name, t, s in candidates():
        q = frame(t, s)
        if k == 2239:  # GlassClock: close enclosed see-through glass panels.
            _fill_enclosed(q)
        _close_diagonal_notches(q)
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
    audit(rows, images, vox, OUT, spacing=48)
    keep = {r["id"] for r in rows if r["status"] == "visual_review"}
    picks = [k for k in (359, 2238, 2241, 2603, 2827, 2843, 2848, 2854) if k in keep]
    gallery(rows, images, OUT, {"104": "落地钟", "172": "水槽"}, picks, zoom=True)


if __name__ == "__main__":
    main()
