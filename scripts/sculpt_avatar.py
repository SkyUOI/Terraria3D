"""Blender -b -t 4 -P scripts/sculpt_avatar.py. Standalone player shape study.
Grid: x across, y up from soles, z towards the face. One cell corresponds
to a 2x2 sprite sample in PlayerAppearance. Front/back are artistic choices.
"""

from functools import cache
from pathlib import Path

import bpy
from mathutils import Vector

OUT = Path(__file__).resolve().parents[1] / ".godot/avatar-study"
OUT.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
# Sample each layer's actual opaque sRGB values before tinting.


@cache
def palette(sheet):
    img = bpy.data.images.load(
        str(OUT.parents[1] / "vanilla-resource/Images" / (sheet + ".png"))
    )
    img.colorspace_settings.name = "Non-Color"
    px = img.pixels[:]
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


def tints(project):
    # Player.cs initializers vs CharacterStyle defaults, in sRGB.
    hair, skin, eyes, shirt, pants, boots, sleeve = (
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
    colors = {}
    white = (255, 255, 255)
    for key, sheet, tint, indices in [
        ("h", "Player_Hair_1", hair, [0, 1, 2, 3, 4, 6]),
        ("s", "Player_0_0", skin, [0, 1, 2, 3, 4, 5]),
        ("g", "Player_0_6", shirt, [0, 2, 3, 4, 6, 7]),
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
    verts, faces, paint = [], [], []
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
                paint.extend([colors[c]] * 4)
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    attr = mesh.color_attributes.new(name="Color", type="FLOAT_COLOR", domain="CORNER")
    for el, col in zip(attr.data, paint):
        el.color = col
    mesh.materials.append(mat)
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    x, y, z = pivot
    if name.startswith("Leg"):
        x *= 0.84
    obj.location = (x * 0.082, -z * 0.082, (y + 0.5) * 0.082)
    cells.clear()


for variant in ("project", "wood", "study"):
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete()
    colors = tints(variant == "project")
    armor = variant == "wood"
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
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT / (variant + ".blend")))
    bpy.ops.export_scene.gltf(
        filepath=str(OUT / (variant + ".glb")), export_format="GLB"
    )
