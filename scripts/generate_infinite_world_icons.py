#!/usr/bin/env python3
"""Generate pixel-authentic Terraria-style Infinite world size UI icons.

Outputs (2x2 pixel-art grid matching vanilla WorldCreation assets):
  - resources/images/UI/WorldCreation/IconSizeInfinite.png (32x32)
  - resources/images/UI/WorldCreation/PreviewSizeInfinite.png (76x76)
"""

from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
UI_DIR = ROOT / "resources" / "images" / "UI" / "WorldCreation"


def put2(img: Image.Image, gx: int, gy: int, color: tuple[int, int, int, int]) -> None:
    """Paint one 2x2 pixel-art texel at grid coordinates (gx, gy)."""
    px, py = gx * 2, gy * 2
    if px < 0 or py < 0 or px + 1 >= img.width or py + 1 >= img.height:
        return
    for dy in range(2):
        for dx in range(2):
            img.putpixel((px + dx, py + dy), color)


def generate_icon_size_infinite() -> None:
    """Create 32x32 (16x16 @ 2x) Infinite world icon matching IconSizeLarge style."""
    base = Image.open(UI_DIR / "IconSizeLarge.png").convert("RGBA")
    img = base.copy()

    # Palette matching vanilla Terraria gold/cyan UI accents + dark outline.
    outline = (22, 24, 38, 255)
    gold_hi = (255, 244, 150, 255)
    gold_mid = (242, 194, 58, 255)
    gold_lo = (182, 122, 28, 255)
    cyan_hi = (164, 248, 255, 255)
    cyan_mid = (72, 206, 238, 255)

    # Subtle cosmic sparkles outside the globe silhouette.
    put2(img, 1, 2, cyan_hi)
    put2(img, 14, 1, gold_hi)
    put2(img, 14, 13, cyan_mid)

    # Crisp golden-cyan infinity emblem tucked neatly along the lower globe (gy=9..13)
    # so the upper tree and green grass remain completely unobstructed and iconic.
    inf_fill = [
        # Left loop
        (4, 10),
        (5, 10),
        (3, 11),
        (6, 11),
        (4, 12),
        (5, 12),
        # Center cross
        (7, 11),
        (8, 11),
        # Right loop
        (10, 10),
        (11, 10),
        (9, 11),
        (12, 11),
        (10, 12),
        (11, 12),
    ]
    inf_set = set(inf_fill)

    for x, y in inf_fill:
        for ox, oy in ((-1, 0), (1, 0), (0, -1), (0, 1)):
            nb = (x + ox, y + oy)
            if nb not in inf_set:
                put2(img, nb[0], nb[1], outline)

    for x, y in inf_fill:
        if y == 10:
            c = gold_hi if x in (4, 10) else cyan_hi
        elif y == 11:
            c = gold_hi if x in (7, 8) else gold_mid
        else:
            c = gold_lo
        put2(img, x, y, c)

    out_path = UI_DIR / "IconSizeInfinite.png"
    img.save(out_path)
    print(f"Wrote {out_path} ({img.width}x{img.height})")


def generate_preview_size_infinite() -> None:
    """Create 76x76 (38x38 @ 2x) PreviewSizeInfinite extending PreviewSizeLarge."""
    base = Image.open(UI_DIR / "PreviewSizeLarge.png").convert("RGBA")
    img = base.copy()

    # Sample vanilla grass/foliage/cloud palette tones consistent with Terraria skies.
    cloud_hi = (242, 248, 255, 255)
    cloud_mid = (204, 224, 242, 255)
    cloud_lo = (146, 174, 206, 255)
    grass_hi = (46, 174, 62, 255)
    grass_mid = (26, 134, 48, 255)
    grass_lo = (14, 86, 36, 255)
    dirt_mid = (146, 98, 66, 255)
    dirt_lo = (108, 68, 44, 255)
    wood = (118, 72, 42, 255)
    gold_hi = (255, 232, 120, 255)
    gold_mid = (218, 166, 52, 255)
    sky_ridge = (68, 124, 152, 220)
    sky_ridge_hi = (88, 148, 174, 220)

    # Distant floating sky island in the upper-center sky (gx=12..24, gy=4..11),
    # safely clear of the left evil cliff (gx<=11) and right tall tree (gx>=25).
    # Floating cloud base
    for gx in range(14, 23):
        put2(img, gx, 10, cloud_mid)
    for gx in range(15, 22):
        put2(img, gx, 11, cloud_lo)
    for gx in range(17, 20):
        put2(img, gx, 12, cloud_lo)
    put2(img, 15, 10, cloud_hi)
    put2(img, 16, 10, cloud_hi)

    # Island dirt & lush grass cap
    for gx in range(15, 22):
        put2(img, gx, 9, dirt_mid if gx % 2 == 0 else dirt_lo)
    for gx in range(14, 23):
        put2(img, gx, 8, grass_hi if 16 <= gx <= 20 else grass_mid)

    # Tiny Sunplate sky house + miniature sky tree on the floating island
    for gx in range(16, 20):
        put2(img, gx, 6, gold_mid)
        put2(img, gx, 7, gold_hi if gx in (17, 18) else gold_mid)
    put2(img, 17, 5, gold_hi)
    put2(img, 18, 5, gold_hi)
    put2(img, 21, 7, wood)
    put2(img, 20, 6, grass_mid)
    put2(img, 21, 6, grass_hi)
    put2(img, 22, 6, grass_lo)
    put2(img, 21, 5, grass_hi)

    # Extra distant forested horizon hills behind the small tree (only onto transparent pixels)
    distant_hills = [
        (11, 26),
        (12, 25),
        (13, 25),
        (14, 24),
        (15, 24),
        (16, 25),
        (17, 25),
        (11, 27),
        (12, 26),
        (13, 26),
        (14, 25),
        (15, 25),
        (16, 26),
        (17, 26),
        (12, 27),
        (13, 27),
        (14, 26),
        (15, 26),
        (16, 27),
    ]
    for gx, gy in distant_hills:
        if img.getpixel((gx * 2, gy * 2))[3] == 0:
            put2(img, gx, gy, sky_ridge_hi if gy <= 25 else sky_ridge)

    out_path = UI_DIR / "PreviewSizeInfinite.png"
    img.save(out_path)
    print(f"Wrote {out_path} ({img.width}x{img.height})")


if __name__ == "__main__":
    generate_icon_size_infinite()
    generate_preview_size_infinite()
