"""Framed art from the 3x3 wall atlas. Preserve the original canvas pixels."""

from mechanical import ROOT, inventory
from trophies import build_wall_art, frame, pixels

OUT = ROOT / ".godot/paintings-study"

# Item.SetDefaults, excluding skeletons, racks, nautical ornaments and trophies.
# Dark Forebodings and Bould Choices have reversed item/style order.
STYLES = {
    **dict(enumerate(range(1372, 1376), 12)),
    **dict(
        enumerate(
            [
                1419,
                1420,
                1427,
                1428,
                *range(1440, 1444),
                *range(1496, 1500),
                *range(1538, 1541),
                *range(1574, 1577),
            ],
            18,
        )
    ),
    **dict(enumerate([*range(4626, 4632), 4660, 4723, 4724], 63)),
    74: 5087,
    **dict(enumerate(range(5218, 5234), 76)),
    **dict(enumerate([5490, 5527, 5528, 5529, 5632, 5631, 5633, 5929], 93)),
}

# Rails that overrun the corners of the canvas, measured in source pixel pairs.
CROSSED = {13, 31, 32, 35, 67, 80, 95}
ORNATE = {14, 64, 65, 66, 68, 74, 82, 88, 89, 98}
THIN = {63, 76, 77, 78, 83, 84, 86, 91, 93, 94, 96, 97, 99, 100}


def candidates():
    names = {k: n for k, n, *_ in inventory()}
    for s, k in STYLES.items():
        yield k, names[k], s


def family(s):
    if s in CROSSED or s in ORNATE:
        return "decorated"
    if s in THIN or s == 87:
        return "canvas"
    return "classic"


def depth(s, x, r, d):
    if s == 87:
        # Four pop-art panels with recessed seams.
        return 1 if x in (11, 12) or r in (11, 12) else 2
    if s in CROSSED:
        # Projecting end caps and two interlocking rails.
        a, b = min(x, 23 - x), min(r, 23 - r)
        if s == 13:
            b -= 2
        if max(a, b) <= 3:
            return 5 if min(a, b) > 0 else 4
        return 4 if a in (1, 2) else 3 if b in (1, 2) else 2
    if s in ORNATE:
        corner = min(x, 23 - x) < 4 and min(r, 23 - r) < 4
        return 5 if corner and d < 3 else 4 if d == 1 else 3 if d in (0, 2) else 2
    if s in THIN:
        # Tie the two rails together just inside clipped corners.
        rounded = s in {63, 76, 77, 94} and min(x, 23 - x) == min(r, 23 - r) == 1
        return 3 if d == 0 or rounded else 2
    return 4 if d == 1 else 3 if d == 0 else 2


def sculpt(s):
    colors = pixels(s)
    left, top, right, bottom = frame(s).getbbox()
    vox = []
    fallback = colors[min(colors)]
    for (x, r), c in colors.items():
        d = min(x - left, right - 1 - x, r - top, bottom - 1 - r)
        height = depth(s, x, r, d)
        # Use local rail colours on the sides and wood on the reverse.
        edge = min(
            [(left, r), (right - 1, r), (x, top), (x, bottom - 1)],
            key=lambda p: abs(p[0] - x) + abs(p[1] - r),
        )
        back = colors.get(edge, fallback)
        for y in range(-height, 0):
            vox.append(
                [x, y, 23 - r, c if y == -height or (height > 2 and y < -1) else back]
            )
    return vox


def main():
    build_wall_art(
        OUT,
        ((k, n, s, family(s)) for k, n, s in candidates()),
        sculpt,
        {"classic": "经典画框", "decorated": "装饰画框", "canvas": "薄框与画布"},
        [1373, 1427, 1539, 4630, 5087, 5222, 5229, 5527],
        "3×3 挂画模型对照",
    )


if __name__ == "__main__":
    main()
