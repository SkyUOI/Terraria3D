"""Vanilla numbered, lettered and remaining tile 105 statues."""

from mechanical import ROOT, inventory
from statues import sculpt

OUT = ROOT / ".godot/monuments-study"


def candidates():
    names = {k: n for k, n, *_ in inventory()}
    for i in range(2702, 2738):
        yield i, names[i], 337, i - 2702
    for style, i in enumerate(
        [
            *range(3651, 3663),
            *range(3708, 3721),
            4397,
            4360,
            4342,
            4466,
            5317,
            5318,
            5319,
        ],
        51,
    ):
        yield i, names[i], 105, style


def model(q, t, s):
    if t == 105:
        return sculpt(q, s)
    # Uniform stone strokes above the shared seven-row carved plinth.
    w, h = q.size
    vox = []
    for r in range(h):
        row = [q.getpixel((x, r)) for x in range(w)]
        band = [x for x, p in enumerate(row) if p[3]]
        for x in band:
            z = h - 1 - r
            if z < 7:
                depth = min(6, len(band) // 2) - max(
                    0, 2 - min(x - band[0], band[-1] - x)
                )
            else:
                depth = 2
            for y in range(-depth, depth):
                c = row[x]
                if -depth < y < depth - 1 and z >= 6 and r + 1 < h:
                    below = q.getpixel((x, r + 1))
                    if below[3] and (r == 0 or z == 6 or not q.getpixel((x, r - 1))[3]):
                        c = below
                vox.append([x, y, z, bytes(c[:3]).hex()])
    return vox


def main():
    from statues import build_batch

    entries = (
        (k, n, t, s, "glyph" if t == 337 else "creature") for k, n, t, s in candidates()
    )
    build_batch(
        OUT,
        entries,
        model,
        {"glyph": "字母与数字", "creature": "生物雕像"},
        (2702, 2712, 2724, 2737, 3651, 3709, 3715, 4397),
    )


if __name__ == "__main__":
    main()
