"""Item.SetDefaults 2897–2994, tile 91 wraps after style 110."""

from creature_banners import LABELS, build, candidates, sculpt
from mechanical import ROOT

OUT = ROOT / ".godot/creature-banners-2-study"


if __name__ == "__main__":
    build(
        OUT,
        candidates(2897, 2994, 109),
        sculpt,
        LABELS,
        [2897, 2901, 2919, 2926, 2947, 2961, 2975, 2982],
        "生物旗 · 2897–2994",
    )
