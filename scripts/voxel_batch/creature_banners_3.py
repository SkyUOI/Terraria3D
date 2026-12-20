"""Item.SetDefaults remaining tile 91 creature banners."""

from creature_banners import LABELS, build, candidates, sculpt
from mechanical import ROOT

OUT = ROOT / ".godot/creature-banners-3-study"


RANGES = [
    [3390, 3452],
    [3593, 3594],
    [3780, 3780],
    [3789, 3793],
    [3837, 3846],
    [4541, 4546],
    [4602, 4602],
    [4687, 4688],
    [4965, 4977],
    [5352, 5352],
    [5651, 5651],
    [5672, 5673],
]


def remaining():
    style = 207
    for first, last in RANGES:
        if style == 311:
            style += 2  # Reserved tile styles
        yield from candidates(first, last, style)
        style += last - first + 1
    assert style == 316


if __name__ == "__main__":
    build(
        OUT,
        remaining(),
        sculpt,
        LABELS,
        [3390, 3405, 3425, 3444, 3793, 3842, 4965, 5673],
        "生物旗 · 3390–5673",
    )
