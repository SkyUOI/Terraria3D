"""Run blender -b -t 4 --factory-startup -P scripts/build_pylons.py from repo root."""

from math import sqrt
from pathlib import Path

import bpy

out = Path.cwd() / "src/pylons"
out.mkdir(exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)


def atlas(name):
    image = bpy.data.images.load(
        str(Path.cwd() / "vanilla-resource/Images" / (name + ".png"))
    )
    w, h = image.size
    pixels = image.pixels[:]

    def sample(x, y):
        if pixels[4 * ((h - y - 1) * w + x) + 3]:
            return ((x + 1) / w, 1 - (y + 1) / h)

    return sample


def export(name, cells, center, directional=False):
    vertices, faces, uvs = [], [], []
    for pos, uv in cells.items():
        for axis in range(3):
            for sign in (-1, 1):
                neighbor = list(pos)
                neighbor[axis] += sign
                if tuple(neighbor) in cells:
                    continue
                face = []
                for a, b in ((0, 0), (1, 0), (1, 1), (0, 1)):
                    point = list(pos)
                    point[axis] += int(sign > 0)
                    point[(axis + 1) % 3] += a
                    point[(axis + 2) % 3] += b
                    face.append(len(vertices))
                    vertices.append(tuple((v - c) / 16 for v, c in zip(point, center)))
                faces.append(face[::sign])
                uvs.append(uv[axis] if directional else uv)
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(vertices, [], faces)
    layer = mesh.uv_layers.new()
    for poly, uv in zip(mesh.polygons, uvs):
        for idx in poly.loop_indices:
            layer.data[idx].uv = uv
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    bpy.ops.export_scene.gltf(
        filepath=str(out / (name + ".glb")),
        export_format="GLB",
        export_materials="NONE",
    )
    bpy.data.objects.remove(obj, do_unlink=True)


# Tiles_597: strip the two pixels of padding from each 18px tile.
tiles = atlas("Tiles_597")
for style, name in enumerate(
    [
        "Purity",
        "Jungle",
        "Hallow",
        "Underground",
        "Ocean",
        "Desert",
        "Snow",
        "Mushroom",
        "Victory",
        "Underworld",
        "Shimmer",
    ]
):
    cells = {}
    for z in range(32):
        for x in range(24):
            uv = tiles(
                style * 54 + x * 2 + x // 8 * 2, (31 - z) * 2 + (31 - z) // 8 * 2
            )
            if not uv:
                continue
            # Rounded stone foundation, paired branches on the front and back rim.
            depth = round(sqrt(144 - (x - 11.5) ** 2))
            for y in range(-depth, depth):
                if z < 8 or abs(abs(y + 0.5) - max(1, depth - 2)) < 1.6:
                    # Wrap the stone pattern around the sides and across the cap.
                    side = y + 12 if x >= 12 else 11 - y
                    sample_z = (
                        z
                        if z != 7
                        else 7 - int((144 - (x - 11.5) ** 2 - (y + 0.5) ** 2) / 24)
                    )
                    side_uv = tiles(
                        style * 54 + side * 2 + side // 8 * 2,
                        (31 - sample_z) * 2 + (31 - sample_z) // 8 * 2,
                    )
                    cells[x, y, z] = (
                        (side_uv or uv)
                        if z < 8 and (abs(x - 11.5) > abs(y + 0.5) or sample_z < z)
                        else uv
                    )
    export(name, cells, (12, 0, 0))

# Extra_181: round the crystal in depth, repeating the facets on all four sides.
# Use the first silhouette and keep UV samples inside every animation frame.
gem = atlas("Extra_181")
cells = {}


def crystal_line(row, frame):
    return [x for x in range(14) if gem(90 + 2 * x, frame * 46 + row * 2)]


for row in range(22):
    radius = len(crystal_line(row, 0)) / 2
    margin = max(min(crystal_line(row, i)) for i in range(8))
    samples = [
        gem(90 + 2 * max(margin, min(13 - margin, u)), row * 2) for u in range(14)
    ]
    for x in range(14):
        for y in range(14):
            dx, dy = x - 6.5, y - 6.5
            if dx * dx + dy * dy > radius**2:
                continue
            front = samples[x if dy < 0 else 13 - x]
            side = samples[y if dx > 0 else 13 - y]
            cells[x, y, 21 - row] = side, front, front if abs(dy) >= abs(dx) else side
export("Crystal", cells, (7, 7, 11), directional=True)
