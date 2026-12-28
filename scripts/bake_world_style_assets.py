#!/usr/bin/env python3
"""Bake runtime vanilla Terraria 1.4.8.5 world art style assets from vanilla-resource/.

Offline authoring script only. Runtime code loads exclusively from
res://resources/images/world_style/ and never references vanilla-resource/.
"""

from __future__ import annotations

import shutil
from pathlib import Path
from PIL import Image

REPO_ROOT = Path(__file__).resolve().parent.parent
VANILLA_IMAGES = REPO_ROOT / "vanilla-resource" / "Images"
OUT_DIR = REPO_ROOT / "resources" / "images" / "world_style"


def load_bg(bg_id: int) -> Image.Image:
    path = VANILLA_IMAGES / f"Background_{bg_id}.png"
    return Image.open(path).convert("RGBA")


def load_underworld(index: int) -> Image.Image:
    path = VANILLA_IMAGES / "Backgrounds" / f"Underworld {index}.png"
    return Image.open(path).convert("RGBA")


def fill_bottom_seam(img: Image.Image) -> Image.Image:
    """Ensure the bottom rows of a panorama are fully opaque so the lower dome never leaks gray void."""
    px = img.load()
    w, h = img.size
    for x in range(w):
        last_opaque = None
        for y in range(h):
            if px[x, y][3] >= 240:
                last_opaque = px[x, y]
        if last_opaque is not None:
            for y in range(h - 1, -1, -1):
                if px[x, y][3] < 240:
                    px[x, y] = (last_opaque[0], last_opaque[1], last_opaque[2], 255)
                else:
                    break
    return img


def composite_panorama(
    layers: list[tuple[Image.Image, int, int]],
    width: int = 1024,
    height: int = 512,
    bottom_fill: tuple[int, int, int] | None = None,
) -> Image.Image:
    """Composite layered horizontally-tiling vanilla backgrounds into a crisp 1024x512 panorama.

    Each tuple is (image, y_offset_from_top, x_shift). Top sky stays alpha=0 so the live
    Background_0 sky gradient, Sun/Moon, Stars, and Clouds shine through cleanly.
    """
    canvas = Image.new("RGBA", (width, height), (0, 0, 0, 0))
    for src, y_off, x_shift in layers:
        layer = src
        if layer.width != width:
            # Tile or crop/scale preserving crisp pixel art horizontally to exact 1024 loop width
            if layer.width > width:
                new_h = max(1, round(layer.height * width / layer.width))
                layer = layer.resize((width, new_h), Image.Resampling.NEAREST)
            else:
                tiled = Image.new("RGBA", (width, layer.height), (0, 0, 0, 0))
                for tx in range(0, width, layer.width):
                    tiled.paste(layer, (tx, 0))
                layer = tiled
        if x_shift % width != 0:
            shifted = Image.new("RGBA", layer.size, (0, 0, 0, 0))
            s = x_shift % width
            shifted.paste(layer.crop((width - s, 0, width, layer.height)), (0, 0))
            shifted.paste(layer.crop((0, 0, width - s, layer.height)), (s, 0))
            layer = shifted

        # Paste onto canvas, extending the bottom opaque color downward to bottom of canvas
        temp = Image.new("RGBA", (width, height), (0, 0, 0, 0))
        temp.paste(layer, (0, y_off))
        # Extend each column's lowest opaque pixel down to canvas bottom so layers never float
        tpx = temp.load()
        lpx = layer.load()
        lw, lh = layer.size
        bottom_y = y_off + lh
        if bottom_y < height:
            for x in range(width):
                sample = None
                for sy in range(lh - 1, -1, -1):
                    c = lpx[x, sy]
                    if c[3] >= 220:
                        sample = (c[0], c[1], c[2], 255)
                        break
                if sample is not None:
                    for dy in range(max(0, bottom_y), height):
                        tpx[x, dy] = sample
        canvas.alpha_composite(temp)

    if bottom_fill is not None:
        px = canvas.load()
        for x in range(width):
            for y in range(height // 2, height):
                if px[x, y][3] < 240:
                    a = px[x, y][3] / 255.0
                    r = int(px[x, y][0] * a + bottom_fill[0] * (1.0 - a))
                    g = int(px[x, y][1] * a + bottom_fill[1] * (1.0 - a))
                    b = int(px[x, y][2] * a + bottom_fill[2] * (1.0 - a))
                    px[x, y] = (r, g, b, 255)
    return fill_bottom_seam(canvas)


def bake_sky_gradient() -> None:
    src = load_bg(0)
    # Smoothly resample vertical gradient strip to 16x256
    grad = src.resize((16, 256), Image.Resampling.BILINEAR)
    grad.save(OUT_DIR / "sky_gradient.png")


def bake_cloud_layers() -> None:
    """Pack authentic vanilla Cloud_*.png sprites into two seamlessly-wrapping 2048x512 layers."""
    # Layer 0 (far/high wispy & smaller cumulus clouds)
    far_specs = [
        (12, 40, 62),
        (13, 210, 145),
        (3, 355, 86),
        (11, 520, 180),
        (17, 730, 52),
        (12, 920, 128),
        (16, 1085, 76),
        (13, 1340, 175),
        (3, 1480, 92),
        (11, 1650, 48),
        (17, 1840, 152),
        (13, 1985, 98),
        # Lower distant cloudlets closer to horizon
        (2, 125, 255),
        (8, 440, 295),
        (14, 825, 265),
        (15, 1180, 310),
        (2, 1560, 268),
        (8, 1890, 298),
    ]
    # Layer 1 (near iconic billowing Terraria cumulus clouds matching Desert/Sea/Snow references)
    near_specs = [
        (0, 70, 135),
        (1, 410, 235),
        (4, 650, 115),
        (21, 1030, 250),
        (5, 1290, 125),
        (1, 1680, 215),
        (7, 1880, 140),
        (6, 220, 315),
        (14, 860, 335),
        (15, 1480, 320),
    ]

    for filename, specs in [
        ("clouds_far.png", far_specs),
        ("clouds_near.png", near_specs),
    ]:
        w, h = 2048, 512
        canvas = Image.new("RGBA", (w, h), (0, 0, 0, 0))
        for cid, x, y in specs:
            p = VANILLA_IMAGES / f"Cloud_{cid}.png"
            if not p.exists():
                continue
            cloud = Image.open(p).convert("RGBA")
            # Wrap seamlessly across horizontal seam (x and x - w)
            for ox in (x, x - w, x + w):
                if ox + cloud.width > 0 and ox < w:
                    canvas.alpha_composite(cloud, (ox, y))
        canvas.save(OUT_DIR / filename)


def bake_biome_panoramas() -> None:
    """Bake 9 iconic vanilla biome horizon panoramas calibrated to resources/references/."""
    # 1. Forest (matches Forest.png: misty mountains BG_7/BG_8 + layered giant forest trees BG_53/54/55)
    forest = composite_panorama(
        [
            (load_bg(7), 32, 0),
            (load_bg(8), 86, 180),
            (load_bg(53), 120, 90),
            (load_bg(54), 156, 420),
            (load_bg(55), 192, 0),
        ],
        bottom_fill=(38, 102, 74),
    )
    forest.save(OUT_DIR / "pano_forest.png")

    # 2. Corruption (matches Corrupt.png: distant crags BG_240 + gnarled purple forest BG_56/57/58)
    corrupt = composite_panorama(
        [
            (load_bg(240), 24, 0),
            (load_bg(56), 92, 160),
            (load_bg(57), 138, 490),
            (load_bg(58), 184, 0),
        ],
        bottom_fill=(62, 54, 84),
    )
    corrupt.save(OUT_DIR / "pano_corrupt.png")

    # 3. Crimson (giant bone crags BG_43 + blood-stained dead woodland BG_44/45)
    crimson = composite_panorama(
        [
            (load_bg(43), 78, 0),
            (load_bg(44), 144, 240),
            (load_bg(45), 188, 520),
        ],
        bottom_fill=(96, 62, 66),
    )
    crimson.save(OUT_DIR / "pano_crimson.png")

    # 4. Desert (matches Desert.png: sunlit pale horizon dunes BG_248 + vast cream-gold plains BG_249)
    # BG_248/249 have ~240px transparent sky padding at the top of their 500px PNGs.
    desert = composite_panorama(
        [
            (load_bg(248), -105, 0),
            (load_bg(249), -45, 220),
        ],
    )
    desert.save(OUT_DIR / "pano_desert.png")

    # 5. Snow (matches Snow.png: towering jagged icy-blue alpine peaks BG_98 + BG_99)
    snow = composite_panorama(
        [
            (load_bg(98), 40, 0),
            (load_bg(99), 76, 180),
        ],
        bottom_fill=(136, 182, 226),
    )
    snow.save(OUT_DIR / "pano_snow.png")

    # 6. Ocean (matches Sea.png: deep cobalt ocean horizon + teal tropical volcanic islands BG_28)
    ocean = composite_panorama(
        [
            (load_bg(28), 152, 0),
        ],
        bottom_fill=(22, 62, 158),
    )
    ocean.save(OUT_DIR / "pano_ocean.png")

    # 7. Jungle (layered misty tropical rainforest canopy BG_15 + BG_59/60/61)
    jungle = composite_panorama(
        [
            (load_bg(15), 54, 0),
            (load_bg(59), 108, 220),
            (load_bg(60), 146, 510),
            (load_bg(61), 192, 0),
        ],
        bottom_fill=(44, 110, 42),
    )
    jungle.save(OUT_DIR / "pano_jungle.png")

    # 8. Hallow (pastel crystalline hills & multi-hue fairy woodland BG_102/103/104)
    hallow = composite_panorama(
        [
            (load_bg(102), 86, 0),
            (load_bg(103), 138, 340),
            (load_bg(104), 192, 680),
        ],
        bottom_fill=(54, 86, 128),
    )
    hallow.save(OUT_DIR / "pano_hallow.png")

    # 9. Underworld (glowing lava cavern depth + obsidian spires Underworld 2/3/5)
    underworld = composite_panorama(
        [
            (load_underworld(2), -40, 0),
            (load_underworld(3), 40, 320),
            (load_underworld(5), 60, 140),
        ],
        bottom_fill=(38, 12, 16),
    )
    underworld.save(OUT_DIR / "pano_underworld.png")


def copy_supporting_sprites() -> None:
    """Copy authentic vanilla tree bark, palm bark, moon phases, stars, and biome liquids."""
    files = [
        "Sun.png",
        "Tiles_5.png",
        "Tiles_323.png",
        "Tree_Tops_0.png",
        "Tree_Tops_1.png",
        "Tree_Tops_2.png",
        "Tree_Tops_4.png",
        "Tree_Tops_5.png",
        "Tree_Tops_15.png",
        *(f"Moon_{i}.png" for i in range(9)),
        *(f"Star_{i}.png" for i in range(5)),
        *(f"Liquid_{i}.png" for i in range(15)),
    ]
    copied = 0
    for name in files:
        src = VANILLA_IMAGES / name
        if src.exists():
            shutil.copy2(src, OUT_DIR / name)
            copied += 1
    print(f"Copied {copied} vanilla support sprites into {OUT_DIR.relative_to(REPO_ROOT)}")


def main() -> None:
    if not VANILLA_IMAGES.exists():
        raise SystemExit(f"Missing vanilla-resource images at {VANILLA_IMAGES}")
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    bake_sky_gradient()
    bake_cloud_layers()
    bake_biome_panoramas()
    copy_supporting_sprites()
    print(f"World style assets baked to {OUT_DIR.relative_to(REPO_ROOT)}")


if __name__ == "__main__":
    main()
