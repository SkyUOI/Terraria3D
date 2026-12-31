"""Tile 28 vanilla pots: lathe each style-family silhouette into revolved voxel models.

Terraria 1.4.6.2 breakable pots (vanilla-source WorldGen.PlacePot/CheckPot/
SpawnThingsFromPot, TileID.Pots = 28). The compressed 3D world places the
biome families below; loot styles live in src/items/PotLoot.cs.

Frame layout: Tiles_28.png is 3 columns x 37 rows of 36x36 frames; frameX
picks one of three random variants per style, frameY = style * 36. Column 0
models each family. Source pixels are halved (2 px = 1 model unit, matching
the furniture pipeline's eight-logical-pixels-per-tile scale).
"""

import math
import subprocess

from PIL import Image

if __package__:
    from .batch import ROOT, export_models
else:
    from batch import ROOT, export_models

IMG = ROOT / "vanilla-resource/Images"
OUT = ROOT / ".godot/pots-study"

SHEET = IMG / "Tiles_28.png"
FRAME = 36

# WorldGen.SpawnThingsFromPot style ranges the compressed world stamps:
# caves 0-3 (WorldGen.cs:50696), snow 4-6, jungle 7-9, corrupt 16-18,
# crimson 22-24, desert 34-36. Living-tree 19-21, temple 25-27 and the
# 10-15/28-33 families have no compressed-world sites yet; their loot
# multipliers are already honored by PotLoot for future placement.
FAMILIES = {
    "Pot": (0, 1, 2, 3),
    "PotSnow": (4, 5, 6),
    "PotJungle": (7, 8, 9),
    "PotCorrupt": (16, 17, 18),
    "PotCrimson": (22, 23, 24),
    "PotDesert": (34, 35, 36),
}


def frame(sheet, style):
    f = sheet.crop((0, style * FRAME, FRAME, style * FRAME + FRAME))
    return f.crop(f.getbbox())


def half(q):
    # 2 source pixels per model unit, like the placed-furniture batches.
    return q.resize(((q.width + 1) // 2, (q.height + 1) // 2), 0)


def lathe(q):
    """Revolve each row's silhouette span around the pot axis (round cross
    section, radius = row half-width). mechanical.model's bottle family
    rejects rows with gaps (pot rims/handles) and measures depth against the
    frame width, which punches holes in narrow pot necks; pots get their own
    centered revolve: every column keeps z=0 so the mesh stays connected."""
    h = q.height
    vox = []
    for r in range(h):
        xs = [x for x in range(q.width) if q.getpixel((x, r))[3]]
        if not xs:
            continue
        lo, hi = xs[0], xs[-1]
        cx = (lo + hi) / 2
        rad = (hi - lo + 1) / 2
        for x in range(lo, hi + 1):
            if not q.getpixel((x, r))[3]:
                # Hollow silhouette gaps (rim/handle holes) mirror the nearer
                # opaque color so the pot body stays watertight.
                q.putpixel((x, r), q.getpixel((lo if x - lo <= hi - x else hi, r)))
            dist = x - cx
            for z in range(-int(rad), int(rad) + 1):
                if z * z + dist * dist > rad * rad:
                    continue
                # Continue the palette around the circumference without
                # stamping the front onto the back (mechanical.model rule).
                theta = math.atan2(z, dist)
                sx = xs[round((len(xs) - 1) * (0.5 + 0.36 * math.cos(theta * 2 + 0.6)))]
                rgb = q.getpixel((sx, r))[:3]
                vox.append([x, z, h - 1 - r, bytes(rgb).hex()])
    # Vanilla pot sprites draw the rim floating one source-pixel row above the
    # body; the halved silhouette can keep that empty layer and split the mesh.
    # Clone the layer below into each empty interior layer to stay watertight.
    levels = sorted({v[2] for v in vox})
    filled = {v[2] for v in vox}
    by_level = {}
    for v in vox:
        by_level.setdefault(v[2], []).append(v)
    for level in range(min(levels), max(levels) + 1):
        if level in filled:
            continue
        below = level - 1
        while below not in by_level:
            below -= 1
        by_level[level] = [[v[0], v[1], level, v[3]] for v in by_level[below]]
    return [v for level in range(min(levels), max(levels) + 1) for v in by_level[level]]


def main():
    OUT.mkdir(exist_ok=True)
    sheet = Image.open(SHEET).convert("RGBA")
    images, vox = {}, {}
    for name, styles in FAMILIES.items():
        q = half(frame(sheet, styles[0]))
        images[name] = q
        vox[name] = lathe(q)
    try:
        export_models(OUT, list(images), list(images.values()), vox, "catalog.gd.txt")
    except subprocess.CalledProcessError as error:
        # Blender GLBs are already written; only the preview screenshots failed
        # (unstable headless display). Review renders can be retried manually.
        print("GLBs exported; preview render failed:", error)


if __name__ == "__main__":
    main()
