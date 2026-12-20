"""First contiguous Item.SetDefaults banner range, 1615–1701, tile 91."""

from banners import build, frame
from mechanical import ROOT, inventory
from topology import bridge

OUT = ROOT / ".godot/creature-banners-study"
LABELS = {
    "fork": "分叉下摆",
    "taper": "收尖下摆",
    "wide": "宽下摆",
}


def candidates(first=1615, last=1701, style=22):
    names = {k: n for k, n, *_ in inventory()}
    for k in range(first, last + 1):
        s = style + k - first
        q = frame(s)
        rows = [[x for x in range(8) if q.getpixel((x, r))[3]] for r in range(24)]
        tail = next(row for row in reversed(rows) if row)
        if tail[-1] - tail[0] + 1 != len(tail):
            family = "fork"
        elif len(tail) <= 3:
            family = "taper"
        else:
            family = "wide"
        yield k, names[k], s, family


def sculpt(s):
    q = frame(s)
    vox = []
    for r in range(24):
        # Follow each continuous strip, including separate legs/tendrils.
        row = {x for x in range(8) if q.getpixel((x, r))[3]}
        for x in sorted(row):
            c = bytes(q.getpixel((x, r))[:3]).hex()
            edge = 0
            while x - edge - 1 in row and x + edge + 1 in row:
                edge += 1
            depth = 1 + min(edge, 2)
            if r <= 1:
                depth = 2 if r == 0 else 1
            elif (
                r < 23
                and edge
                and not all(q.getpixel((x, y))[3] for y in (r - 1, r + 1))
            ):
                # Soften vertical transitions into gaps above or below.
                depth = 2
            for y in range(-depth, depth):
                vox.append([x, y, 23 - r, c])
    return bridge(vox)[0]


if __name__ == "__main__":
    build(
        OUT,
        candidates(),
        sculpt,
        LABELS,
        [1615, 1622, 1630, 1647, 1673, 1679, 1691, 1700],
        "生物旗 · 1615–1701",
    )
