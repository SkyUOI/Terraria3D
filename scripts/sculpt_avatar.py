"""Blender -b -t 4 -P scripts/sculpt_avatar.py. Standalone player shape study.
Grid: x across, y up from soles, z towards the face. One cell corresponds
to a 2x2 sprite sample in PlayerAppearance. Front/back are artistic choices.
"""

import json
from functools import cache
from pathlib import Path

import bpy
from mathutils import Vector

OUT = Path(__file__).resolve().parents[1] / ".godot/avatar-study"
OUT.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
# Sample each layer's actual opaque sRGB values before tinting.


@cache
def load_sheet(sheet):
    img = bpy.data.images.load(
        str(OUT.parents[1] / "vanilla-resource/Images" / (sheet + ".png"))
    )
    img.colorspace_settings.name = "Non-Color"
    return img


@cache
def palette(sheet):
    px = load_sheet(sheet).pixels[:]
    return sorted(
        {
            tuple(round(c * 255) for c in px[i : i + 3])
            for i in range(0, len(px), 4)
            if px[i + 3] > 0.99
        },
        key=sum,
    )


def linear(v):
    return v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4


def style(project):
    # Player.cs initializers vs CharacterStyle defaults, in sRGB.
    return (
        [
            (143, 77, 41),
            (250, 199, 158),
            (46, 92, 158),
            (92, 168, 143),
            (61, 92, 163),
            (92, 56, 36),
            (128, 107, 87),
        ]
        if project
        else [
            (215, 90, 55),
            (255, 125, 90),
            (105, 90, 75),
            (175, 165, 140),
            (255, 230, 175),
            (160, 105, 60),
            (160, 180, 215),
        ]
    )


def tints(project):
    hair, skin, eyes, shirt, pants, boots, sleeve = style(project)
    colors = {}
    white = (255, 255, 255)
    for key, sheet, tint, indices in [
        ("h", "Player_Hair_1", hair, [0, 1, 2, 3, 4, 6]),
        ("s", "Player_0_0", skin, [0, 1, 2, 3, 4, 5]),
        ("g", "Player_0_6", shirt, [0, 2, 3, 4, 6, 7, 10, 11]),
        ("b", "Player_0_11", pants, [0, 1, 2, 4, 5, 7]),
        ("l", "Player_0_12", boots, [0, 0, 1, 1, 2, 3]),
        ("u", "Player_0_8", sleeve, [0, 1, 2, 3, 4]),
        ("e", "Player_0_2", eyes, [0]),
        ("w", "Player_0_1", white, [0]),
        ("a", "Armor/Armor_32", white, range(5)),
        ("k", "Armor_Head_52", white, range(4)),
        ("p", "Armor_Legs_31", white, [0, 2, 3, 4]),
    ]:
        for i, index in enumerate(indices):
            colors[key + str(i)] = tuple(
                linear(c * t / 65025) for c, t in zip(palette(sheet)[index], tint)
            ) + (1,)
    return colors


mat = bpy.data.materials.new("Pixel")
if bpy.app.version < (5, 0, 0):
    mat.use_nodes = True
nodes = mat.node_tree.nodes
vc = nodes.new("ShaderNodeVertexColor")
vc.layer_name = "Color"
bsdf = nodes.get("Principled BSDF")
mat.node_tree.links.new(vc.outputs[0], bsdf.inputs["Base Color"])
bsdf.inputs["Roughness"].default_value = 1
cells = {}


def row(y, w, back, front, col, cut=1, cx=0):
    for x in range(-w, w + 1):
        d = max(0, abs(x) - w + cut)
        for z in range(back + d, front - d + 1):
            cells[x + cx, y, z] = col(x, z) if callable(col) else col


def emit(name, pivot):
    # Emit only exposed faces, keeping the joints independent for posing.
    if variant.startswith("detail"):
        unseen = set(cells)
        queue = [unseen.pop()]
        while queue:
            x, y, z = queue.pop()
            for d in (-1, 1):
                for pt in ((x + d, y, z), (x, y + d, z), (x, y, z + d)):
                    if pt in unseen:
                        queue.append(pt)
                        unseen.remove(pt)
        if unseen:
            raise ValueError(
                f"Disconnected cells in {name}: {len(unseen)} {list(unseen)[:2]}"
            )
    verts, faces, paint = [], [], []
    contour = []
    mask_face = name == "Face" and variant.startswith(("detail3", "detail4"))
    for p, c in cells.items():
        for axis in range(3):
            for sign in (-1, 1):
                n = Vector()
                n[axis] = sign
                if tuple(Vector(p) + n) in cells:
                    continue
                u = Vector()
                u[(axis + 1) % 3] = 1
                v = n.cross(u)
                start = len(verts)
                for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                    q = Vector(p) - Vector(pivot) + (n + a * u + b * v) * 0.5
                    verts.append((q.x * 0.082, -q.z * 0.082, q.y * 0.082))
                faces.append(tuple(range(start, start + 4)))
                key = c
                if isinstance(c, tuple):
                    key = c[3 if axis == 2 and sign > 0 else axis]
                    if axis == 0 and sign > 0 and len(c) == 5:
                        key = c[4]
                if mask_face:
                    # UV.x marks the profile outline. It should be skin when
                    # seen across the cheek, dark only at the silhouette.
                    rim = (
                        axis == 0
                        and p[2] == (4 if 26 - p[1] == 12 else 3)
                        and 10 <= 26 - p[1] <= 13
                    )
                    contour.extend([(float(rim), 0.0)] * 4)
                    if rim:
                        key = "s3"
                paint.extend([colors[key]] * 4)
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    attr = mesh.color_attributes.new(name="Color", type="FLOAT_COLOR", domain="CORNER")
    for el, col in zip(attr.data, paint):
        el.color = col
    if contour:
        mask = mesh.uv_layers.new(name="ProfileInk")
        for el, uv in zip(mask.uv, contour):
            el.vector = uv
    mesh.materials.append(mat)
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    x, y, z = pivot
    if name.startswith("Leg"):
        x *= 0.84
    obj.location = (x * 0.082, -z * 0.082, (y + 0.5) * 0.082)
    cells.clear()


def sprite(sheet, tint, frame=(0, 0)):
    """Idle sample, right-facing. Body frames are 40x56, including padding."""
    img = load_sheet("Player_" + sheet)
    px = img.pixels[:]
    w, h = img.size
    result = {}
    for y in range(28):
        for u in range(20):
            i = 4 * ((h - 1 - frame[1] * 56 - y * 2) * w + frame[0] * 40 + u * 2)
            if px[i + 3] > 0.99:
                key = tuple(linear(px[i + k] * tint[k] / 255) for k in range(3)) + (1,)
                colors[key] = key
                result[u - 10, y] = key
    return result


def idle_layers(project):
    # PlayerDrawSet.CreateCompositeData, PlayerDrawLayers 12, 13, 17, 21 and 28.
    hair, skin, eyes, shirt, pants, boots, sleeve = style(project)

    def layer(index, tint, frame=(0, 0)):
        return sprite("0_" + str(index), tint, frame)

    back = layer(7, skin, (2, 2)) | layer(5, skin, (2, 2)) | layer(8, sleeve, (2, 2))
    legs = layer(10, skin) | layer(11, pants) | layer(12, boots)
    tunic = layer(3, skin) | layer(4, sleeve) | layer(6, shirt)
    face = layer(0, skin) | layer(1, (255, 255, 255)) | layer(2, eyes)
    locks = sprite("Hair_1", hair)
    arm = layer(7, skin, (2, 0)) | layer(8, sleeve, (2, 0)) | layer(6, shirt, (2, 0))
    ref = back | legs | tunic | face | locks | arm
    return ref, face, locks, tunic, arm, back, legs


def save_reference(ref):
    (OUT / (variant + ".json")).write_text(
        json.dumps([[z, y, *colors[col][:3]] for (z, y), col in ref.items()])
    )


def pair(name, pivot):
    source = cells.copy()
    x, y, z = pivot
    emit(name + "R", pivot)
    cells.update({(-u, v, w): shade for (u, v, w), shade in source.items()})
    emit(name + "L", (-x, y, z))


def mirrored_body(ref):
    """Neutral stance. Author one limb, reflect its cells and joint about X=0.

    The idle sprite separates the near and far boots along its horizontal
    axis. In 3D they share depth at rest; only motion puts one foot ahead.
    Face colors are (both lateral faces, caps, back, front).
    """

    # Collar and sleeve seams share a horizontal shoulder line. Leave room
    # for the jaw above, then shape the upper chest and hem independently.
    chest = [
        ("g0", "g1", "g4", "g2"),
        ("g2", "g5", "g6", "g3"),
        ("g3", "g6", "g5", "g1"),
        ("g1", "g5", "g5", "g2"),
        ("g4", "g5", "g3", "g1"),
        ("g7", "g1", "g1", "g0"),
        ("g3", "g5", "g4", "g1"),
    ]
    for y, line in enumerate(chest, 14):
        for x in range(-3, 4):
            a = abs(x)
            start = (-3, -3, -2, -1)[a]
            stop = (3, 3, 2, 1)[a]
            if y == 14:
                if a < 2:
                    start, stop = -3, -2
                else:
                    start = -2
            rear = "g1" if y == 19 else ("g3", "g4", "g3", "g1")[a]
            for z in range(start, stop + 1):
                side = ref[z, y] if z >= 0 and y > 14 else rear
                cells[x, 26 - y, z] = (side, "g3", rear, line[a])
    emit("Tunic", (0, 8, 0))

    # Shoulder, sleeve, cuff and fist. Each row describes the
    # silhouette in depth, and its three transverse color samples.
    sleeve = [
        (-3, -1, ("g2", "g3")),
        (-4, 0, ("g4", "g6", "g2")),
        (-4, 0, ("g3", "g5", "g1")),
        (-4, -1, ("u2", "u4", "u1")),
        (-4, -1, ("u1", "u2", "u0")),
        (-4, 0, ("s2", "s3", "s2")),
        (-4, 0, ("s3", "s4", "s2")),
        (-4, 0, ("s2", "s3", "s1")),
        (-3, -1, ("s0", "s0")),
    ]
    for y, (back, front, line) in enumerate(sleeve, 13):
        for i, c in enumerate(line):
            trim = int(i == 2)
            for z in range(back + trim, front - trim + 1):
                shade = ref[z - 2, y]
                cells[4 + i, 26 - y, z] = (shade, c, line[0], c)
    pair("Arm", (5, 12, -2))

    # Pants taper into the cuffs. Both toes extend along +Z.
    for y, line in enumerate(
        [
            ("b2", "b3", "b1"),
            ("b3", "b4", "b2"),
            ("b2", "b3", "b1"),
            ("b1", "b2", "b1"),
            ("l3", "l4", "l2"),
            ("b0", "b0", "b0"),
        ],
        21,
    ):
        for i, c in enumerate(line):
            tip = 2 if y < 24 else 3
            # Round the toe and heel without changing either foot's reach.
            trim = int(i != 1)
            for z in range(-2 - int(y >= 23) + trim, tip + 1 - trim):
                # Use only the near trouser leg, avoiding the sprite's
                # second shoe on the outside of each 3D leg.
                shade = ref[max(-3 if y < 23 else -4, min(0, z - 1)), y]
                if y == 24 and z > 0:
                    shade = "l2"
                if y == 25 and z > 0:
                    shade = "l4" if z == 2 else "l3"
                cells[i + 1, 26 - y, z] = (shade, "l3" if y == 25 else c, line[0], c)
    pair("Leg", (2, 5, 0))


def centered_study(project, mirrored=False):
    """Independent transverse design. The original sprite only specifies the profile.

    x is distance from the centre seam, y the original image row (downwards),
    z depth (positive towards the viewer). The paired sleeves and boots have
    matching widths and heights. V3 uses a staggered stance. V4 reflects the limbs across the sagittal plane.
    """
    ref, *_ = idle_layers(project)
    save_reference(ref)

    def strip(x, y, z0, z1, c, back=None, cap=None, other=None):
        for z in range(z0, z1 + 1):
            side = ref[z, y]
            # Keep the hidden side of each limb in its own material.
            outside = other or side
            cells[x, 26 - y, z] = (side, cap or c, back or c, c, outside)

    # Short diagonal locks in front. The crown and nape get their own contour.
    fringe = [
        "....0.01..0....",
        "...012231210...",
        "..02343432430..",
        ".0134543454320.",
        "012342345435320",
        ".0234243213420.",
        "..1210.01..20..",
        "..01.......10..",
        "...0.......0...",
    ]
    for y, line in enumerate(fringe, 3):
        for i, pixel in enumerate(line):
            if pixel == ".":
                continue
            x = i - 7
            a = abs(x)
            if y == 3:
                zs = {-3: (-3, -3), -1: (-1, -1), 0: (0, 0), 3: (2, 2)}[x]
            elif y < 9:
                lo, hi = [(-4, 5), (-5, 6), (-7, 5), (-8, 6), (-7, 6)][y - 4]
                # Rounded in plan, with a swept forelock to one side.
                end = hi - max(0, a - 2) - int(x > 0 and a >= 2)
                start = lo + max(0, a - 2)
                if y <= 6 and a < 6:
                    start += int(a >= 2 and y > 4)
                    end -= int(a >= 2)
                zs = (start, end)
            elif y == 9:
                zs = {
                    -5: (-4, 1),
                    -4: (-3, 2),
                    -3: (3, 4),
                    -2: (3, 5),
                    0: (3, 6),
                    1: (3, 4),
                    4: (-3, 2),
                    5: (-4, 1),
                }[x]
            else:
                zs = (-4, -1 if a == 4 else -2)
            c = "h" + pixel
            strip(
                x,
                y,
                *zs,
                c,
                back="h" + str(1 + (a + y) % 3),
                cap="h" + str(min(5, int(pixel) + 1)),
            )
            for z in range(zs[0], zs[1] + 1):
                old = cells[x, 26 - y, z]
                if y <= 8:
                    cells[x, 26 - y, z] = (
                        old[0],
                        "h" + str(2 + int((z + x) % 5 < 3) + int((2 * x - z) % 5 < 2)),
                        *old[2:],
                    )
    # Stepped back hair below the crown, kept behind both cheeks.
    for y, span in [(9, 3), (10, 3), (11, 3), (12, 2)]:
        for x in range(-span, span + 1):
            start = {9: -6, 10: -7, 11: -6, 12: -5}[y] + max(0, abs(x) - 1)
            strip(x, y, start, -3, "h1", back="h" + str((abs(x) + y) % 3))
    strip(0, 10, 5, 5, "h1", cap="h3")
    emit("Hair", (0, 12, 0))

    # Eyes share a single stepped corner. Each eye is two cells tall and
    # the pupil stays inboard on both sides. Keep the jaw on the centreline.
    for y in range(9, 15):
        widths = {
            9: [2, 2, 1, 0],
            10: [3, 3, 1, 0],
            11: [3, 3, 1, 0],
            12: [4, 3, 2, 1],
            13: [3, 3, 2, 1],
            14: [2, 1],
        }[y]
        for x in range(1 - len(widths), len(widths)):
            a = abs(x)
            c = "s4"
            if y == 9:
                c = "s3"
            if y in (10, 11) and a >= 2:
                c = "e0" if a == 2 else "w0"
            if y == 12 and a >= 3:
                c = "s2"
            if y == 13:
                c = "s3" if a < 2 else "s2" if a == 2 else "s1"
            if y == 14:
                c = "s0"
            strip(x, y, -2 if y < 14 else -1, widths[a], c, back="s2", cap="s3")
    emit("Face", (0, 12, 0))

    if mirrored:
        mirrored_body(ref)
        return

    # Half rows start at the button line and extend to the seam. A darker
    # collar, centre placket and brass clasp make the facing unambiguous.
    chest = [
        ["s2", "g0", "g3", "g2"],
        ["g1", "g4", "g6", "g2"],
        ["g2", "g6", "g5", "g1"],
        ["g1", "g5", "g5", "g1"],
        ["g3", "g4", "g2", "g1"],
        ["g7", "g1", "g1", "g0"],
        ["g2", "g4", "g3", "g1"],
    ]
    for y, line in enumerate(chest, 14):
        for x in range(-3, 4):
            a = abs(x)
            start = [-3, -3, -2, -2][a]
            end = [4, 3, 2, 1][a] if y < 18 else [3, 3, 2, 1][a]
            if y == 14:
                if a < 2:
                    if x == 0:
                        strip(x, y, 3, 4, "s0", cap="s3")
                    else:
                        strip(x, y, 2, 3, "s0", cap="s3")
                    continue
                start = -2
                end = 2 if a == 2 else 1
            c = line[a]
            rear = "l1" if y == 19 else "g" + str([3, 4, 3, 1][a])
            strip(x, y, start, end, c, back=rear, cap="g3", other="g2")
    strip(-3, 13, -5, -2, "g1", cap="g2")
    strip(3, 13, -1, 1, "g1", cap="g2")
    emit("Tunic", (0, 7, 0))
    for side, tag in ((-1, "L"), (1, "R")):
        # Keep the hands clear of the belt from both diagonal views.
        for y in range(14, 22):
            lo, hi = (
                ((-5, -3) if y == 21 else (-6, -2))
                if side < 0
                else ((0, 3) if y <= 17 else (1, 4 if y == 21 else 5))
            )
            for i in range(3):
                if y in (14, 21) and i == 2:
                    continue
                c = ["g1", "g3", "g5", "u4", "u2", "s2", "s4", "s3", "s0"][y - 13]
                if i != 1 and y not in (13, 21):
                    c = ["g1", "g3", "g2", "u2", "u1", "s1", "s3", "s2", "s0"][y - 13]
                d = int(i != 1)
                if side < 0 and y < 18 and i == 0:
                    hi += 1
                if side > 0 and i == 0 and y < 18:
                    lo -= 1
                strip(
                    side * (4 + i),
                    y,
                    lo + d,
                    hi - d,
                    c,
                    cap="g3" if y <= 15 else c,
                    other=c,
                )
        # Wrap the exposed sleeve and hand around the far arm. Hidden
        # faces use arm colors too, so moving a joint never exposes pants.
        for (x, h, z), paint in cells.items():
            y = 26 - h
            if side < 0:
                col = (
                    ref[max(-5, min(-3, z)), y]
                    if y >= 18
                    else ref[max(-6, min(-3, z)), y]
                )
                cells[x, h, z] = (paint[0], *paint[1:4], col)
            else:
                u = max(-5, min(-3, z - 7)) if y >= 18 else max(-6, min(-3, z - 6))
                col = ref[u, y]
                inner = paint[0] if y >= 18 and z >= 4 else col
                cells[x, h, z] = (inner, *paint[1:4], col)
        emit("Arm" + tag, (side * 5, 12, -3 if side < 0 else 2))
        for y in range(21, 27):
            lo, hi = (-3 if y < 23 else -4, 1) if side < 0 else (-1, 3 if y < 25 else 4)
            for i in range(3):
                c = ["b1", "b3", "b2", "b2", "l3", "b0"][y - 21]
                if i == 1:
                    c = ["b2", "b4", "b3", "b3", "l4", "b0"][y - 21]
                if i == 2 and y < 25:
                    c = "b1"
                d = int(i != 1)
                strip(
                    side * (i + 1),
                    y,
                    lo + d,
                    hi - d,
                    c,
                    cap="l3" if y == 25 else c,
                )
        emit("Leg" + tag, (side * 2, 5, -1 if side < 0 else 1))


def detail(project):
    # Each profile is painted on the side faces only. Width, opposite arm,
    # bangs, nape, collar and front seams are authored in the transverse plane.
    ref, face, hair, tunic, arm, back, legs = idle_layers(project)

    save_reference(ref)

    def cell(x, y, z, side, front, top=None, rear=None):
        cells[x, 26 - y, z] = (side, top or front, rear or front, front)

    def band(x, y, z, side, front, top=None, rear=None):
        for a in range(-x, x + 1):
            cell(a, y, z, side, front, top, rear)

    # The cheek steps inward twice so the white and iris remain adjacent
    # in both front and profile views.
    for (z, y), ink in face.items():
        if (z, y) in hair or y < 8:
            continue
        w = min(3, 3 - z if z >= 0 else 3, 16 - y)
        if y == 12:
            w = min(3, 4 - z)
        w = max(0, w)
        for x in range(-w, w + 1):
            c = "s4" if y in (10, 11, 12) else "s2"
            if y == 14:
                c = "s0"
            if y in (10, 11) and abs(x) in (2, 3):
                c = "e0" if abs(x) == 2 else "w0"
            if y == 12 and abs(x) == 3:
                c = "s2"
            cell(x, y, z, ink, c, "s3" if y == 12 else c)
    # Close the head under the bangs, leaving only the outside lock exposed.
    for y in (9, 10, 11):
        for z in range(-3, 1):
            if (z, y) in hair:
                band(3, y, z, "s2", "s3")
    emit("Face", (0, 12, 0))

    # Each character describes one lock as seen from the front. Numbers
    # index the vanilla hair palette. Dots allow the forehead to show.
    fringe = [
        "...0..01.0...",
        "..012123210..",
        ".02343443320.",
        "0123423455420",
        "0232354234320",
        "0124432133210",
        "01021.0.12010",
        ".01.......10.",
    ]
    nape = [
        "...0..00.0...",
        "..021232110..",
        ".01342432310.",
        "0123454344320",
        "0134323443210",
        "0122343234210",
        "0123422332100",
        ".01213212310.",
        "..001221210..",
        "....01010....",
    ]
    for (z, y), ink in hair.items():
        # A stepped cross-section. At the temples the fringe is a thin
        # outer shell, leaving both eyes visible as the camera turns.
        radius = min(
            [3, 4, 5, 5, 6, 6, 5, 5, 4, 3][y - 3], [6, 6, 6, 5, 5, 4, 3, 2, 1][abs(z)]
        )
        if z > 0:
            radius = min(radius, [6, 6, 5, 4, 3, 2, 1][z])
        for x in range(-radius, radius + 1):
            a = abs(x)
            f = fringe[y - 3][x + 6] if y <= 10 else "."
            r = nape[y - 3][x + 6]
            if (
                y == 3
                and x not in {-3: (-3, -2), -1: (-1, 0, 1), 0: (0, 1), 2: (2, 3)}[z]
            ):
                continue
            if y == 4 and a > 3 and z not in (-2, 1):
                continue
            if y >= 9:
                if -3 <= z <= 0 and a < 4 and y < 12:
                    continue
                if z > 0 and z <= 3 and a < 3:
                    continue
                if z >= 4 and x not in {4: (0, 1, 2), 5: (0, 1), 6: (0,)}[z]:
                    continue
                if y == 10 and x != 1 and z > 0:
                    continue
            if y >= 10 and z < 0 and r == "." and a != radius:
                continue
            shine = "h" + str(2 + int((x - z) % 5 in (0, 1)) + int(y <= 5))
            cell(
                x,
                y,
                z,
                ink,
                "h" + f if f != "." else "h1",
                shine,
                "h" + r if r != "." else "h1",
            )
    for side in (-1, 1):
        for y in (9, 10, 11):
            for z in range(-3, 1):
                if (z, y) in hair:
                    cell(4 * side, y, z, hair[z, y], "h1", "h2", "h1")

        for z in (-3, -2, -1):
            cell(4 * side, 8, z, hair[z, 8], "h2", "h3", "h2")
        for z in (0, 1):
            # Frame the eye without painting over the side pupil.
            cell(4 * side, 9, z, ref[z, 9], "h2", "h2")
    for x in (-2, -1, 0, 1):
        cell(x, 8, 4, hair[4, 8], "h4" if x < 0 else "h3", "h4")
    cell(1, 9, 5, hair[5, 9], "h4", "h4")
    cell(1, 10, 5, hair[5, 10], "h1", "h2")
    emit("Hair", (0, 12, 0))

    chest = ["10001", "42024", "45354", "35243", "24352", "13231", "11111", "23232"]
    for (z, y), ink in tunic.items():
        width = 2 if -2 <= z <= 2 else 1 if abs(z) == 3 else 0
        for x in range(-width, width + 1):
            c = "g" + chest[y - 13][x + 2]
            if y == 19 and x == 0:
                c = "g5"
            if y == 14 and x == 0:
                c = "s2"
            if y == 14 and z >= -1 and z <= 2:
                continue
            cell(
                x,
                y,
                z,
                ink,
                c,
                "g2",
                "g" + ("1" if y == 19 else "2" if abs(x) == 2 else "4"),
            )
    for y in (13, 14):
        for z in (-3, -2):
            band(2, y, z, tunic.get((z, y), "g0"), "g2", "g2")
    # Join the sleeves underneath the jaw, and round off the chest.
    for y in (13, 14, 15):
        for z in (-4, -3, -2):
            cell(-2, y, z, ref[z, y], "u2", "u2")
        for z in (1, 2):
            cell(2, y, z, ref[z, y], "u2", "u2")
    for y in range(14, 21):
        for z in (3, 4):
            if (z, y) in tunic:
                cell(1, y, z, tunic[z, y], "g" + chest[y - 13][3], "g3")
    for y in (15, 16, 17):
        cell(-1, y, 3, ref[3, y], "g4", "g4")
    emit("Tunic", (0, 7, 0))
    for sign, tag in [(-1, "L"), (1, "R")]:
        for (z, y), ink in arm.items():
            # Resting hands flank the shirt, with the rear hand just visible.
            d = z if sign < 0 else z + 7
            if sign > 0 and (d > 3 or y == 12 or (y == 13 and d > 2)):
                continue
            if sign > 0:
                ink = back.get((d, y), ink)
            edge = z in (-6, -2) or y == 12 or (sign > 0 and y == 13)
            for i in range(1 if edge else 0, 2 if edge else 3):
                c = ["u0", "u2", "u4", "u4", "u3", "u1", "s2", "s4", "s3", "s0"][y - 12]
                if i == 2 and y not in (12, 21):
                    c = "s2" if y >= 18 else "u1"
                cell(sign * (3 + i), y, d, ink, c)
        if sign < 0:
            for y in range(13, 21):
                for z in (-2, -1):
                    if (z, y) in tunic:
                        cell(-3, y, z, ref[z, y], "u2" if y < 18 else "s2", "u1")
        if sign > 0:
            for y in range(13, 21):
                cell(3, y, 1, "u2" if y < 18 else "s2", "u2" if y < 18 else "s2")
                cell(3, y, 0, "u2" if y < 18 else "s2", "u2" if y < 18 else "s2")
            for (z, y), ink in back.items():
                if z > 3:
                    cell(4, y, z, ink, "s2" if y != 21 else "s0")
                    if z == 4 and y in (18, 19, 20):
                        cell(3, y, z, ink, "s3")
        emit("Arm" + tag, (sign * 4, 12, -4 if sign < 0 else 2))
        for (z, y), ink in legs.items():
            if sign < 0 and z > 1:
                continue
            if sign > 0 and z < -1:
                continue
            for i in range(3):
                if i != 1 and (
                    (sign < 0 and z in (-4, 1)) or (sign > 0 and z in (-1, 4))
                ):
                    continue
                c = ["b2", "b3", "b2", "b1", "l3", "b0"][y - 21]
                if i == 1 and y in (22, 23, 25):
                    c = "l4" if y == 25 else "b4"
                cell(sign * (1 + i), y, z, ink, c)
        emit("Leg" + tag, (sign * 2, 5, -1 if sign < 0 else 1))


def first_study(armor):
    # The cheek wraps around the side. Keep eyes flush with the skin.
    for y, w, b, f, c in [
        (12, 2, -2, 3, "s2"),
        (13, 3, -3, 4, "s3"),
        (14, 4, -4, 4, "s4"),
        (15, 4, -4, 4, "s4"),
        (16, 4, -4, 4, "s4"),
        (17, 4, -4, 4, "s3"),
        (18, 4, -4, 4, "s2"),
        (19, 3, -3, 3, "s2"),
    ]:
        row(y, w, b, f, c, 2 if y in (14, 15, 16) else 1)
    for side in (-1, 1):
        for y in (14, 15):
            cells[2 * side, y, 4] = "e0"
            cells[3 * side, y, 3] = "w0"
            cells[5 * side, y, 0] = "s3" if y != 15 else "s2"
        cells[3 * side, 13, 3] = "s2"
        cells[side, 17, 4] = "s2"
    face = cells.copy()
    cells.clear()

    # Layered crown, swept rear locks, asymmetrical fringe.
    for y, w, b, f in [
        (18, 5, -5, 5),
        (19, 5, -5, 5),
        (20, 5, -5, 4),
        (21, 4, -4, 3),
        (22, 3, -3, 1),
    ]:
        row(
            y,
            w,
            b,
            f,
            lambda x, z, y=y: (
                "h" + str(min(5, 2 + (y - 18) // 2 + int((x + z - y) % 5 in (0, 1))))
            ),
            2,
        )
    for x in range(-5, 6):
        for y in range([15, 14, 13, 14, 13, 12, 13, 14, 13, 14, 15][x + 5], 20):
            z = -6 + max(0, abs(x) - 3) + int(y < 15)
            for i in range(z, -1):
                cells[x, y, i] = "h" + str(
                    1 + int(y > 14) + int((x + y // 2) % 4 == 0) + int(y > 17)
                )
        for y in range([16, 16, 17, 16, 17, 18, 17, 16, 17, 18, 16][x + 5], 21):
            z = 5 - max(0, abs(x) - 3) + int(y >= 18 and (x - y) % 5 < 3)
            for i in range(4 - max(0, abs(x) - 3), z + 1):
                cells[x, y, i] = "h" + str(
                    1 + int(y > 16) + int(y > 17) + int((x - y) % 5 < 2) + int(y == 19)
                )
    for side in (-1, 1):
        for y in range(15, 21):
            for z in range(-4, 4):
                if y < 17 and (z <= 0 or z >= 2):
                    continue
                cells[5 * side, y, z] = "h" + str(
                    1 + (y - 15) // 2 + int((z - y) % 4 == 1)
                )
        for z, y in [
            (-4, 17),
            (-5, 18),
            (-4, 18),
            (-3, 18),
            (-2, 19),
            (-1, 19),
            (0, 20),
            (1, 20),
            (2, 19),
            (2, 18),
            (1, 17),
            (1, 16),
        ]:
            cells[6 * side, y, z] = "h4" if y >= 19 else "h2"
    for x, y, z, w in [
        (-2, 23, -2, 1),
        (2, 23, 0, 0),
        (3, 22, 1, 1),
        (-4, 22, -2, 1),
        (-3, 21, -5, 1),
        (1, 22, -4, 1),
        (2, 20, -6, 2),
        (-2, 17, -6, 2),
        (-3, 18, -7, 1),
        (0, 16, -6, 1),
    ]:
        row(y, w, z, z + 1, "h4" if y >= 21 else "h2", 0, x)
    # Pick up the swept highlights on the sides and the broken line at the nape.
    for side in (-1, 1):
        for z, y, value in [
            (-4, 16, 1),
            (-3, 17, 3),
            (-2, 18, 4),
            (-1, 18, 3),
            (0, 19, 5),
            (1, 19, 4),
            (2, 18, 3),
            (3, 17, 2),
        ]:
            cells[6 * side, y, z] = "h" + str(value)
        for x, y in [(1, 18), (2, 19), (3, 19), (4, 18), (4, 17)]:
            cells[x * side, y, -6 + int(x == 4)] = "h4" if y == 19 else "h3"
    if armor:
        cells.clear()
        for y, w, b, f in [
            (13, 5, -4, 0),
            (14, 5, -5, 0),
            (15, 5, -5, 0),
            (16, 5, -5, 4),
            (17, 5, -5, 5),
            (18, 5, -5, 5),
            (19, 5, -5, 5),
            (20, 4, -4, 4),
            (21, 3, -3, 3),
        ]:
            row(
                y,
                w,
                b,
                f,
                lambda x, z, y=y: (
                    "k"
                    + str(
                        0
                        if y in (13, 16) or (x % 3 == 1 and y > 18)
                        else 1 + int(y > 16) + int(y == 19)
                    )
                ),
                min(2, w - 1),
            )
        for x in range(-4, 5):
            cells[x, 17, 5] = "k0"
            cells[x, 18, 5] = "k3" if x % 3 else "k1"
        for side in (-1, 1):
            for y in range(13, 18):
                for z in (-2, -1, 0, 1):
                    cells[5 * side, y, z] = "k0" if z == 1 or y == 13 else "k2"
    for pos in cells:
        face.pop(pos, None)
    emit("Helmet" if armor else "Hair", (0, 13, 0))

    cells.update(face)
    emit("Face", (0, 13, 0))

    for y in range(6, 12):
        row(
            y,
            2,
            -2,
            2,
            ["l1", "l2", "g1", "g4", "g4", "g5"][y - 6],
        )
    for x in (-1, 0, 1):
        cells[x, 11, 2] = "g1"
        cells[x, 7, 2] = "l5" if x else "l2"
        cells[x, 7, -2] = "l3"
    for y in (9, 10):
        cells[0, y, 2] = "g5" if y == 10 else "g2"
    for x in (-2, 2):
        for y in (9, 10):
            cells[x, y, -2] = "g2"
    if armor:
        for y in range(8, 12):
            row(
                y,
                2,
                -3,
                3,
                lambda x, z, y=y: (
                    "a"
                    + str(
                        0
                        if y == 8
                        else 1
                        if abs(x) == 2
                        else 2 + int(y > 9) + int(y == 11 and abs(x) == 1)
                    )
                ),
                1,
            )
    emit("Tunic", (0, 7, 0))
    for side, tag in [(-1, "L"), (1, "R")]:
        for y in range(5, 12):
            row(
                y,
                1,
                -1,
                2 if y <= 7 else 1,
                ["s2", "s4", "u1", "u4", "g1", "g4", "g5"][y - 5],
                int(y in (5, 11)),
                4 * side,
            )
        cells[4 * side, 6, 3] = "s3"
        cells[5 * side, 7, 1] = "u2"
        if armor:
            for y in range(7, 12):
                cells.pop((4 * side, y, 2), None)
                row(y, 1, -2, 2, ["a1", "a3", "a0", "a2", "a4"][y - 7], 1, 4 * side)
        emit("Arm" + tag, (4 * side, 11, 0))
        for y in range(6):
            row(
                y,
                1,
                -2,
                3 if y < 2 else 1,
                ["b0", "l3", "l2", "b2", "b3", "b3"][y],
                int(y < 2),
                2 * side,
            )
        cells[2 * side, 1, 3] = "l4"
        cells[2 * side, 3, 1] = "b4"
        if armor:
            cells.clear()
            for y in range(6):
                row(
                    y,
                    1,
                    -2,
                    3 if y < 2 else 2,
                    ["p0", "p2", "p1", "p3", "p2", "p1"][y],
                    1,
                    2 * side,
                )
        emit("Leg" + tag, (2 * side, 6, 0))


if __name__ == "__main__":
    for variant in (
        "project",
        "wood",
        "study",
        "detail",
        "detail_red",
        "detail3",
        "detail3_red",
        "detail4",
        "detail4_red",
    ):
        bpy.ops.object.select_all(action="SELECT")
        bpy.ops.object.delete()
        colors = tints(variant in ("project", "detail", "detail3", "detail4"))
        if variant.startswith(("detail3", "detail4")):
            centered_study(
                variant in ("detail3", "detail4"),
                mirrored=variant.startswith("detail4"),
            )
        elif variant.startswith("detail"):
            detail(variant == "detail")
        else:
            first_study(variant == "wood")
        bpy.context.preferences.filepaths.save_version = 0
        bpy.ops.wm.save_as_mainfile(filepath=str(OUT / (variant + ".blend")))
        bpy.ops.export_scene.gltf(
            filepath=str(OUT / (variant + ".glb")), export_format="GLB"
        )
