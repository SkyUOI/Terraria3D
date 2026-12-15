"""blender -b --python-exit-code 1 -P scripts/sculpt_town.py

Turntable studies only. Sample the supplied TownNPCs idle frames offline.
Use the player's 2x2 sample grid, joint axes and bilateral bind pose.
The sheets face left. Here +Z is forward; front, back and thickness are
authored interpretations. Costume parts are independent rigid meshes.
"""

import sys
from pathlib import Path
from string import ascii_letters

import bpy

sys.path.insert(0, str(Path(__file__).resolve().parent))
import sculpt_avatar as rig

OUT = rig.OUT.parent / "town-study"
OUT.mkdir(exist_ok=True)
PIVOT = (0, 12, 0)
cells = rig.cells


def sample(name):
    image = rig.load_sheet("TownNPCs/" + name + "_Default")
    w, h = image.size
    assert (w, h) == (40, 56 * {"Guide": 26, "Merchant": 25, "Nurse": 23}[name])
    pixels = image.pixels[:]
    # Short palette keys follow first appearance in the frame, left to right.
    palette = {}
    grid = {}
    for y in range(28):
        for x in range(20):
            i = ((h - 1 - 2 * y) * w + 2 * x) * 4
            if pixels[i + 3] < 0.99:
                continue
            rgb = tuple(round(v * 255) for v in pixels[i : i + 3])
            grid[x, y] = palette.setdefault(rgb, ascii_letters[len(palette)])
    assert len(palette) == {"Guide": 36, "Merchant": 24, "Nurse": 27}[name], palette
    rig.colors = {
        key: tuple(rig.linear(v / 255) for v in rgb) + (1,)
        for rgb, key in palette.items()
    }
    return grid


def put(x, y, z, color):
    cells[x, 26 - y, z] = color


def band(y, width, back, front, color, cut=1):
    for x in range(-width, width + 1):
        trim = max(0, abs(x) - width + cut)
        for z in range(back + trim, front + 1 - trim):
            put(x, y, z, color(x, z) if callable(color) else color)


def head(name):
    skin, shadow, eye, white, outline = {
        "Guide": "hnijk",
        "Merchant": "kpldj",
        "Nurse": "ompqn",
    }[name]
    for y in range(9, 13 if name == "Merchant" else 15):
        reaches = {
            9: [2, 2, 2, 1],
            10: [3, 3, 1, 0],
            11: [3, 3, 1, 0],
            12: [3, 3, 2, 1],
            13: [3, 3, 2, 1],
            14: [2, 1],
        }[y]
        for x in range(1 - len(reaches), len(reaches)):
            a = abs(x)
            c = shadow if y == 9 or a == 3 else skin
            if y == 13 and a >= 2:
                c = shadow
            if y == 14:
                c = outline
            if y in (10, 11) and a >= 2:
                c = eye if a == 2 else white
            for z in range(-2, reaches[a] + 1):
                put(x, y, z, c if z >= 0 else shadow)
    rig.emit("Face", PIVOT)


def guide_hair(grid):
    fringe = [
        "...aab..aa...",
        "..abcebcdea..",
        ".abccefecega.",
        "abceefeegfega",
        "afegegfgegefa",
        ".afga.af..fa.",
    ]
    for y, line in enumerate(fringe, 4):
        for i, c in enumerate(line):
            if c == ".":
                continue
            x = i - 6
            a = abs(x)
            start, end = [(-1, 3), (-3, 5), (-4, 6), (-4, 5), (-4, 6), (-4, 5)][y - 4]
            if y == 4:
                start, end = (-1, 0) if x > 0 else (2, 3)
            else:
                start += max(0, a - 3)
                end -= max(0, a - 2)
            if y == 9 and a < 4:
                start = 3
            for z in range(start, end + 1):
                side = grid.get((9 - z, y), c)
                top = "cebef"[(x + z) % 5]
                put(x, y, z, (side, top, "geffg"[(x + y) % 5], c))
    for y in range(9, 13):
        for x in range(-4, 5):
            if y == 12 and abs(x) > 2:
                continue
            for z in range(-5 + int(abs(x) > 2), -2):
                put(x, y, z, ("gfaa"[y - 9], "e", "efgfg"[(x + y) % 5], "f"))
        for s in (-1, 1):
            if y <= 11:
                for z in range(-3, 0):
                    put(4 * s, y, z, "g" if z < -1 else "f")
    # The Guide's swept lock projects in front of the brow.
    for x, y, z in [(-3, 9, 4), (-4, 9, 4), (-4, 10, 4), (2, 9, 5), (3, 9, 4)]:
        put(x, y, z, "f")
    for z in range(3, 6):
        put(-1, 9, z, "e")
    put(-1, 10, 5, "f")
    rig.emit("Hair", PIVOT)


def merchant():
    # Felt crown, dark band, projecting brim and an off-centre white plume.
    for y, w, b, f, c in [
        (5, 3, -3, 3, "c"),
        (6, 4, -4, 4, "b"),
        (7, 5, -4, 4, "b"),
        (8, 6, -5, 6, "a"),
    ]:
        band(y, w, b, f, lambda x, z, c=c: (c, "c" if c != "a" else "f", c, c), 2)
    for x in range(-4, 5):
        for z in range(-4, 5):
            if (x, 19, z) in cells:
                put(x, 7, z, "f" if z < 3 else "b")
    for x in (-2, -1, 1, 2):
        put(x, 6, 4, "c")
    for x, y, z, c in [
        (4, 7, -2, "e"),
        (5, 7, -2, "g"),
        (5, 6, -2, "e"),
        (6, 6, -2, "d"),
        (6, 5, -2, "d"),
        (7, 5, -2, "e"),
        (7, 4, -2, "d"),
        (7, 6, -2, "g"),
        (8, 6, -2, "h"),
    ]:
        put(x, y, z, c)
    rig.emit("Hat", PIVOT)
    for y in range(9, 13):
        band(y, 4, -4, -3, lambda x, z: "g" if abs(x) % 2 else "n", 0)
        for s in (-1, 1):
            for z in range(-2, 0 if y != 9 else 1):
                put(4 * s, y, z, "e" if y < 11 else "g")
    for s in (-1, 1):
        put(s * 4, 9, 1, "g")
        put(s * 3, 9, 1, "e")
        put(s * 2, 9, 3, "d")
        put(s * 3, 9, 2, "d")
        put(s * 3, 9, 3, "e")
        put(s, 9, 3, "d")
    rig.emit("Hair", PIVOT)
    # Moustache, cheek whiskers and a pointed, layered beard.
    for y, w, lo, hi in [
        (13, 3, 0, 4),
        (14, 3, 3, 4),
        (15, 3, 4, 4),
        (16, 2, 4, 5),
        (17, 1, 4, 5),
        (18, 0, 4, 4),
    ]:
        for x in range(-w, w + 1):
            for z in range(lo, hi + 1 - int(abs(x) == w and w > 0 and hi > lo)):
                shade = "g" if abs(x) == w else "e" if (x + y) % 3 else "d"
                if y == 13:
                    shade = "n" if x == 0 else "d"
                put(x, y, z, shade)
    for s in (-1, 1):
        for z in range(1, 4):
            put(3 * s, 13, z, "e")
    rig.emit("Beard", PIVOT)


def nurse():
    for y, w in [(6, 3), (7, 5), (8, 5)]:
        band(
            y,
            w,
            -4,
            4,
            lambda x, z, y=y: (
                "j" if y == 7 else "i",
                "j",
                "l",
                "j" if (x - y) % 4 else "i",
            ),
            2,
        )
    for y in range(9, 13):
        band(y, 3, -4, -3, lambda x, z, y=y: "l" if (x + y) % 4 == 0 else "i", 0)
        for s in (-1, 1):
            for z in range(-3, 2 if y == 9 else 0):
                put(4 * s, y, z, "i" if z < 0 else "l")
    for x in (-3, -2, 1, 2, 3):
        put(x, 9, 3, "j" if x % 2 else "i")
    rig.emit("Hair", PIVOT)
    # Single ponytail, with a tie and staggered strands.
    for y, w, b, f in [
        (7, 1, -6, -5),
        (8, 2, -7, -5),
        (9, 2, -8, -6),
        (10, 2, -8, -6),
        (11, 2, -8, -6),
        (12, 1, -8, -6),
        (13, 1, -8, -7),
        (14, 0, -8, -8),
    ]:
        band(
            y,
            w,
            b,
            f,
            lambda x, z, y=y: (
                "k" if y == 7 else "j" if x == -1 else "i" if x == 0 or y < 10 else "l"
            ),
            int(w > 1),
        )
    rig.emit("Ponytail", PIVOT)
    for y, w, b, f in [
        (4, 2, 0, 4),
        (5, 3, -2, 4),
        (6, 3, 4, 5),
        (7, 3, 5, 5),
        (8, 2, 5, 5),
    ]:
        band(
            y,
            w,
            b,
            f,
            lambda x, z, y=y: "e" if y <= 6 and abs(x) < 3 else "h" if y < 8 else "k",
            0,
        )
    for x, y in [(0, 5), (0, 6), (0, 7), (-1, 6), (1, 6)]:
        put(x, y, 4 if y == 5 else 5, "g")
    rig.emit("Cap", PIVOT)


def clothing(name):
    # Front rows run from centre seam to shoulder. Side and back use
    # separate tones to keep the silhouette readable during rotation.
    fronts, sleeves, legs = {
        "Guide": (
            ["kopp", "osqp", "qppp", "Bqpt", "qpts", "Aooo", "ypss"],
            ["op", "pqr", "ppq", "rqt", "spt", "nhn", "nhn", "nhn", "kk"],
            ["GFG", "FEG", "FFG", "GFI", "IJI", "HHH"],
        ),
        "Merchant": (
            ["afbc", "bcbf", "bcbf", "bcba", "bcba", "caaa", "bfba"],
            ["af", "bcb", "bcf", "bbf", "ffa", "pkp", "pkp", "pkp", "jj"],
            ["utu", "tsu", "ttu", "utw", "wxw", "vvv"],
        ),
        "Nurse": (
            ["nshk", "sheh", "eeeh", "hehs", "tttt", "eehh", "ehev", "hvvs"],
            ["bh", "heu", "hee", "vhv", "hsk", ("m", "o", "r"), ("m", "o", "r"), "nn"],
            ["nnn", "ror", "roo", "mom", "yAy", "zzz"],
        ),
    }[name]
    for y, line in enumerate(fronts, 14):
        for x in range(-3, 4):
            a = abs(x)
            if y == 14 and a < 2:
                continue
            w = 3 if a <= 1 else 2 if a == 2 else 1
            if name == "Nurse" and y == 21:
                w += 1
            for z in range(-w, w + 1):
                rear = line[2] if y != 19 else line[1]
                if name == "Merchant" and y == 14 and a < 2 and z >= 3:
                    continue
                put(x, y, z, (line[2] if z >= 0 else line[3], line[2], rear, line[a]))
    if name == "Nurse":
        for x in (-4, 4):
            for z in range(-1, 2):
                put(x, 21, z, "k")
    rig.emit("Tunic", (0, 8, 0))
    for y, line in enumerate(sleeves, 13):
        for i, c in enumerate(line):
            trim = int(i == 2 or y == 13 or y == 12 + len(sleeves))
            for z in range(-4 + trim, 1 - trim):
                edge = line[-1] if z == -4 else line[1] if z >= -2 else line[0]
                put(4 + i, y, z, (edge, c, line[0], c))
    rig.pair("Arm", (5, 12, -2))
    for y, line in enumerate(legs, 21):
        if y == 21 and name == "Nurse":
            continue
        for i, c in enumerate(line):
            trim = int(i != 1)
            for z in range(-2 - int(y >= 23) + trim, (3 if y < 24 else 4) - trim):
                shade = line[1] if z > 0 else line[0]
                put(i + 1, y, z, (shade, c, line[-1], c))
    rig.pair("Leg", (2, 5, 0))
    if name == "Merchant":
        for y in range(14, 27):
            width = 3 if y < 22 else 4
            for x in range(-width, width + 1):
                z = -4 - int(y >= 22) - int(y >= 25) + int(abs(x) == width)
                for j in range(2 + int(y >= 22)):
                    put(
                        x,
                        y,
                        z - 1 + j if y >= 22 else z - j,
                        "a" if y == 26 else "f" if abs(x) == width or x == 0 else "b",
                    )
        rig.emit("Coattails", (0, 8, -4))


def export(name):
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete()
    rig.variant = "detail4" if name == "Player" else "detailTown"
    rig.OUT = OUT
    if name == "Player":
        rig.colors = rig.tints(True)
        rig.centered_study(True, mirrored=True)
    else:
        grid = sample(name)
        head(name)
        if name == "Guide":
            guide_hair(grid)
        elif name == "Merchant":
            merchant()
        else:
            nurse()
        clothing(name)
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT / (name + ".blend")))
    bpy.ops.export_scene.gltf(filepath=str(OUT / (name + ".glb")), export_format="GLB")


if __name__ == "__main__":
    for character in ("Player", "Guide", "Merchant", "Nurse"):
        export(character)
