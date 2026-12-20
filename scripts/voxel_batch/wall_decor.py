"""Non-rectangular decorations from the remaining vanilla tile 240 styles."""

import math

from mechanical import ROOT, inventory
from topology import bridge
from trophies import build_wall_art, pixels

OUT = ROOT / ".godot/wall-decor-study"


def candidates():
    names = {k: n for k, n, *_ in inventory()}
    for start, style, count, group in [
        (1376, 16, 2, "bones"),
        (2114, 41, 5, "rack"),
        (2442, 46, 4, "sea"),
        (5388, 92, 1, "sun"),
    ]:
        for i in range(count):
            yield start + i, names[start + i], style + i, group


def profile(s, x, r, c, d):
    """Return front depth and rear clearance in logical pixels, facing -Y."""
    red, green, blue = bytes.fromhex(c)
    radius = math.hypot(x - 11.5, r - 11.5)
    if s in (16, 17):
        # Iron suspension chains, rounded cranium, eye sockets and thin bones.
        if red == blue:
            return 2, 0
        skull = math.hypot(
            x - (10.5 if s == 16 else 11.5), r - (4.5 if s == 16 else 18)
        )
        if skull < 4.5:
            return 4 + round(math.sqrt(21 - skull**2)) - (2 if red < 60 else 0), 1
        return (4 if d > 1 else 3), 1
    if 41 <= s <= 45:
        # Vertical tool handles sit between the backboard and the retaining rail.
        if blue >= red:
            if s == 43:
                delta = math.hypot(x - (7.5 if x < 12 else 15.5), r - 16)
                return 4 + round(math.sqrt(max(0, 16 - delta * delta))), 1
            return (5 if d > 1 else 4), 1
        rail = {41: 10, 42: 11, 43: 9, 44: 15, 45: 11}[s]
        if rail - 1 <= r <= rail + 1:
            return 6, 0
        if r < rail - 1:
            return 4, 1
        return (3 if red > 90 else 2), 0
    if s == 46:
        # A tubular float with four raised red straps and a rope outside.
        if red - green < 10 and green - blue > 18:
            return 3, 1
        half = round(math.sqrt(max(0, 9 - (radius - 7.5) ** 2)))
        strap = 1 if red - green > 60 else 0
        return 4 + half + strap, max(0, 2 - half)
    if s == 47:
        if radius < 4:
            return (8 if radius < 2 else 6), 0
        if 7 <= radius <= 10:
            return 5, 1
        return (5 if radius > 10 else 4), 2
    if s == 48:
        # Compass rim with a faceted eight-point star and central pivot.
        if radius > 10:
            return 3, 0
        return 4 + round((10 - radius) * 0.5) if red > 100 else 3, 0
    if s == 49:
        # Rope crosses over the shank and flukes.
        if red > blue:
            return 6, 1
        return 3 + min(2, int(d) - 1), 0
    # Sun rays, enamel surround and domed central jewel.
    jewel = math.hypot(x - 11.5, r - 13)
    if jewel < 4:
        return 5 + round(math.sqrt(16 - jewel * jewel)), 0
    return (5 if red > 175 else 3), 0


def sculpt(s):
    colors = pixels(s)
    outside = {
        (x + a, r + b)
        for x, r in colors
        for a, b in [(0, -1), (0, 1), (1, 0), (-1, 0)]
        if (x + a, r + b) not in colors
    }
    vox = []
    for (x, r), c in colors.items():
        d = math.sqrt(min((x - i) ** 2 + (r - j) ** 2 for i, j in outside))
        front, gap = profile(s, x, r, c, d)
        for y in range(-front, -gap):
            vox.append([x, y, 23 - r, c])
    return bridge(vox)[0]


if __name__ == "__main__":
    build_wall_art(
        OUT,
        candidates(),
        sculpt,
        {
            "bones": "骷髅挂饰",
            "rack": "工具与武器架",
            "sea": "航海挂饰",
            "sun": "太阳饰物",
        },
        [1376, 2114, 2116, 2118, 2442, 2443, 2445, 5388],
        "3×3 异形挂饰模型对照",
    )
