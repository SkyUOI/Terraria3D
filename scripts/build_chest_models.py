"""Build real 3D Terraria chest models (Blender .blend + .glb) for every chest family.

Unlike the old camera-facing cardboard quads, these are chunky beveled 3D chests with
a separate plinth, body, lid, metal corner caps, rear hinges, vanilla item-icon front
artwork sampled from vanilla-resource/Images/Item_*.png, and palette-matched pixel-art
plank/trim textures for the sides and top.

Run:
    blender --background --factory-startup --python scripts/build_chest_models.py
"""

import os
import sys
import math
import bpy
import bmesh
from mathutils import Vector
from PIL import Image

ROOT_DIR = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
IMG_DIR = os.path.join(ROOT_DIR, "vanilla-resource", "Images")
OUT_DIR = os.path.join(ROOT_DIR, "src", "furniture")
os.makedirs(OUT_DIR, exist_ok=True)


# key -> (item icon number, wood base, wood shadow, wood highlight, metal trim)
VARIANTS = {
    "chest_wood": (
        48,
        (0.46, 0.29, 0.17),
        (0.25, 0.15, 0.09),
        (0.62, 0.43, 0.27),
        (0.42, 0.44, 0.47),
    ),
    "chest_gold": (
        306,
        (0.80, 0.61, 0.16),
        (0.44, 0.30, 0.07),
        (0.98, 0.85, 0.32),
        (0.26, 0.27, 0.33),
    ),
    "chest_skyware": (
        838,
        (0.18, 0.47, 0.76),
        (0.09, 0.26, 0.50),
        (0.42, 0.76, 0.96),
        (0.88, 0.82, 0.56),
    ),
    "chest_shadow": (
        328,
        (0.30, 0.15, 0.46),
        (0.14, 0.06, 0.26),
        (0.54, 0.35, 0.78),
        (0.48, 0.46, 0.54),
    ),
    "chest_crimson": (
        1530,
        (0.54, 0.11, 0.19),
        (0.27, 0.04, 0.11),
        (0.82, 0.28, 0.32),
        (0.60, 0.59, 0.63),
    ),
    "chest_corruption": (
        1529,
        (0.33, 0.23, 0.47),
        (0.16, 0.09, 0.27),
        (0.60, 0.47, 0.77),
        (0.55, 0.55, 0.60),
    ),
    "chest_lihzahrd": (
        1142,
        (0.66, 0.40, 0.13),
        (0.35, 0.18, 0.05),
        (0.87, 0.63, 0.25),
        (0.54, 0.27, 0.09),
    ),
    "chest_jungle": (
        1528,
        (0.21, 0.40, 0.13),
        (0.09, 0.20, 0.05),
        (0.54, 0.71, 0.21),
        (0.76, 0.61, 0.19),
    ),
    # Pirate Invasion drop: Golden Chest (ItemID 3885, tile 467 style 1).
    "chest_golden": (
        3885,
        (0.84, 0.61, 0.12),
        (0.42, 0.24, 0.04),
        (1.0, 0.88, 0.34),
        (0.93, 0.74, 0.20),
    ),
}


def mix(a, b, t):
    return tuple(a[i] * (1.0 - t) + b[i] * t for i in range(3))


def write_side_texture(path, base, dark, light, trim):
    """32x32 pixel-art plank side with wrap-around metal corner bands and rivets."""
    im = Image.new("RGBA", (32, 32), (0, 0, 0, 255))
    px = im.load()
    for y in range(32):
        for x in range(32):
            # planks: 4 vertical boards, dark seams, subtle dither grain
            plank = x // 8
            seam = (x % 8 == 0) or (x % 8 == 7 and plank != 0)
            grain = (x * 13 + y * 7 + plank * 5) % 11
            if seam:
                col = dark
            elif grain == 0:
                col = light
            elif grain in (1, 2, 3):
                col = mix(base, dark, 0.30 + 0.08 * grain)
            else:
                col = base
            # top/bottom dark iron rim
            if y in (0, 31):
                col = trim
            elif y in (1, 30):
                col = mix(trim, (1.0, 1.0, 1.0), 0.22)
            elif y in (2, 29):
                col = mix(trim, dark, 0.45)
            # corner straps on left/right edges
            if x in (0, 1, 30, 31):
                if x in (0, 31):
                    col = mix(trim, dark, 0.45)
                elif y in (2, 14, 15, 29):
                    col = mix(trim, (1.0, 1.0, 1.0), 0.30)
                else:
                    col = trim
            # rivets near top/bottom of corner straps
            if (x in (3, 4, 27, 28)) and (y in (5, 6, 25, 26)):
                col = (
                    mix(trim, (1.0, 1.0, 1.0), 0.42)
                    if (x + y) % 2 == 0
                    else mix(trim, dark, 0.35)
                )
            px[x, y] = (int(col[0] * 255), int(col[1] * 255), int(col[2] * 255), 255)
    im.save(path)


def write_top_texture(path, base, dark, light, trim):
    """32x32 pixel-art plank lid top with dark outline and bolted corner plates."""
    im = Image.new("RGBA", (32, 32), (0, 0, 0, 255))
    px = im.load()
    for y in range(32):
        for x in range(32):
            plank = y // 8
            seam = (y % 8 == 0) or (y % 8 == 7 and plank != 0)
            grain = (x * 7 + y * 11 + plank * 3) % 13
            if seam:
                col = dark
            elif grain == 0:
                col = light
            elif grain in (1, 2):
                col = mix(base, dark, 0.28)
            else:
                col = base
            if x in (0, 31) or y in (0, 31):
                col = trim
            elif x in (1, 30) or y in (1, 30):
                col = mix(trim, (1.0, 1.0, 1.0), 0.22)
            # corner plates 6x6 with rivets
            cx = x if x < 16 else 31 - x
            cy = y if y < 16 else 31 - y
            if cx <= 4 and cy <= 4:
                if cx == 4 or cy == 4:
                    col = mix(trim, dark, 0.50)
                else:
                    col = trim
                if cx == 2 and cy == 2:
                    col = mix(trim, (1.0, 1.0, 1.0), 0.45)
            px[x, y] = (int(col[0] * 255), int(col[1] * 255), int(col[2] * 255), 255)
    im.save(path)


def write_front_texture(path, item_number, fallback):
    """Use the authentic vanilla item chest sprite as opaque pixel-art front art."""
    src = os.path.join(IMG_DIR, f"Item_{item_number}.png")
    im = Image.open(src).convert("RGBA")
    # Replace the handful of transparent corner pixels with the dark outline color so
    # the front face stays opaque and exports reliably without alpha-mode quirks.
    bg = Image.new(
        "RGBA",
        im.size,
        (int(fallback[0] * 255), int(fallback[1] * 255), int(fallback[2] * 255), 255),
    )
    im = Image.alpha_composite(bg, im).convert("RGB")
    im.save(path)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_material(name, color, roughness=0.62, metallic=0.0):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*color, 1.0)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    return mat


def make_texture_material(name, texture_path, roughness=0.68):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    links = mat.node_tree.links
    bsdf = nodes.get("Principled BSDF")
    bsdf.inputs["Roughness"].default_value = roughness
    img = bpy.data.images.load(texture_path, check_existing=True)
    tex = nodes.new(type="ShaderNodeTexImage")
    tex.image = img
    tex.interpolation = "Closest"
    links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    return mat


def add_box(name, size, loc, mat, parent, bevel=0.0, side_mat=None, top_mat=None):
    mesh = bpy.data.meshes.new(name + "Mesh")
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.location = loc
    obj.parent = parent

    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co.x *= size[0]
        v.co.y *= size[1]
        v.co.z *= size[2]

    if bevel > 0.0:
        bmesh.ops.bevel(
            bm,
            geom=list(bm.edges),
            offset=bevel,
            segments=2,
            affect="EDGES",
            clamp_overlap=True,
        )

    # Cube-projected UVs so pixel plank/trim textures map cleanly on every face.
    uv_layer = bm.loops.layers.uv.new("UVMap")
    for face in bm.faces:
        n = face.normal
        ax = max(range(3), key=lambda i: abs(n[i]))
        for loop in face.loops:
            co = loop.vert.co
            if ax == 0:
                u, v = co.y / max(size[1], 1e-4) + 0.5, co.z / max(size[2], 1e-4) + 0.5
            elif ax == 1:
                u, v = co.x / max(size[0], 1e-4) + 0.5, co.z / max(size[2], 1e-4) + 0.5
            else:
                u, v = co.x / max(size[0], 1e-4) + 0.5, co.y / max(size[1], 1e-4) + 0.5
            loop[uv_layer].uv = (max(0.0, min(1.0, u)), max(0.0, min(1.0, v)))

    bm.to_mesh(mesh)
    bm.free()

    if side_mat is not None and top_mat is not None:
        mesh.materials.append(side_mat)
        mesh.materials.append(top_mat)
        for poly in mesh.polygons:
            poly.material_index = 1 if poly.normal.z > 0.5 else 0
    else:
        mesh.materials.append(mat)
    for poly in mesh.polygons:
        poly.use_smooth = False
    return obj


def add_front_decal(name, width, height, y, z, mat, parent):
    mesh = bpy.data.meshes.new(name + "Mesh")
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.parent = parent

    bm = bmesh.new()
    hw, hh = width * 0.5, height * 0.5
    # Plane facing Blender -Y (glTF +Z after export).
    verts = [
        bm.verts.new((-hw, 0.0, -hh)),
        bm.verts.new((hw, 0.0, -hh)),
        bm.verts.new((hw, 0.0, hh)),
        bm.verts.new((-hw, 0.0, hh)),
    ]
    face = bm.faces.new(verts)
    uv_layer = bm.loops.layers.uv.new("UVMap")
    uvs = [(0.0, 0.0), (1.0, 0.0), (1.0, 1.0), (0.0, 1.0)]
    for loop, uv in zip(face.loops, uvs):
        loop[uv_layer].uv = uv
    bm.to_mesh(mesh)
    bm.free()
    obj.location = (0.0, y, z)
    obj.data.materials.append(mat)
    return obj


def build_chest(key, item_number, base, dark, light, trim):
    clear_scene()
    front_path = os.path.join(OUT_DIR, f"{key}_Front.png")
    side_path = os.path.join(OUT_DIR, f"{key}_Side.png")
    top_path = os.path.join(OUT_DIR, f"{key}_Top.png")
    write_front_texture(front_path, item_number, dark)
    write_side_texture(side_path, base, dark, light, trim)
    write_top_texture(top_path, base, dark, light, trim)

    root = bpy.data.objects.new("ChestRoot", None)
    bpy.context.collection.objects.link(root)

    trim_mat = make_material(f"{key}_Trim", trim, roughness=0.42, metallic=0.55)
    dark_trim_mat = make_material(
        f"{key}_TrimDark",
        mix(trim, (0.02, 0.02, 0.03), 0.55),
        roughness=0.50,
        metallic=0.45,
    )
    side_mat = make_texture_material(f"{key}_SideMat", side_path)
    top_mat = make_texture_material(f"{key}_TopMat", top_path, roughness=0.62)
    front_mat = make_texture_material(f"{key}_FrontMat", front_path, roughness=0.60)

    # Dimensions (meters): base bottom sits exactly at Z=0, lid top at Z=0.68.
    W, D = 0.80, 0.52
    add_box(
        "Plinth", (0.84, 0.56, 0.055), (0, 0, 0.0275), dark_trim_mat, root, bevel=0.015
    )
    add_box("Body", (W, D, 0.425), (0, 0, 0.2675), side_mat, root, bevel=0.020)
    add_box(
        "Lid",
        (0.83, 0.54, 0.200),
        (0, 0, 0.580),
        side_mat,
        root,
        bevel=0.030,
        side_mat=side_mat,
        top_mat=top_mat,
    )

    # Wraparound vertical metal corner caps (front and back corners of body + lid).
    for sx in (-1, 1):
        for sy in (-1, 1):
            add_box(
                f"BodyCap_{sx}_{sy}",
                (0.070, 0.070, 0.455),
                (sx * (W * 0.5 - 0.010), sy * (D * 0.5 - 0.010), 0.270),
                trim_mat,
                root,
                bevel=0.010,
            )
            add_box(
                f"LidCap_{sx}_{sy}",
                (0.072, 0.072, 0.225),
                (sx * (W * 0.5 - 0.002), sy * (0.54 * 0.5 - 0.008), 0.580),
                trim_mat,
                root,
                bevel=0.012,
            )

    # Rear hinge straps (visible when walking behind the chest).
    add_box(
        "HingeL",
        (0.11, 0.035, 0.075),
        (-0.22, 0.268, 0.492),
        trim_mat,
        root,
        bevel=0.008,
    )
    add_box(
        "HingeR",
        (0.11, 0.035, 0.075),
        (0.22, 0.268, 0.492),
        trim_mat,
        root,
        bevel=0.008,
    )
    add_box(
        "HingePinL",
        (0.035, 0.045, 0.115),
        (-0.22, 0.286, 0.492),
        dark_trim_mat,
        root,
        bevel=0.006,
    )
    add_box(
        "HingePinR",
        (0.035, 0.045, 0.115),
        (0.22, 0.286, 0.492),
        dark_trim_mat,
        root,
        bevel=0.006,
    )

    # Raised 3D clasp frame on the front, plus the pixel-art front decal (icon).
    add_front_decal("FrontArt", 0.72, 0.70, -(D * 0.5) - 0.006, 0.345, front_mat, root)
    add_box(
        "ClaspTop",
        (0.13, 0.045, 0.10),
        (0, -(D * 0.5) - 0.035, 0.515),
        trim_mat,
        root,
        bevel=0.010,
    )
    add_box(
        "ClaspBottom",
        (0.10, 0.035, 0.075),
        (0, -(D * 0.5) - 0.028, 0.365),
        dark_trim_mat,
        root,
        bevel=0.008,
    )

    blend_path = os.path.join(OUT_DIR, f"{key}.blend")
    glb_path = os.path.join(OUT_DIR, f"{key}.glb")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    bpy.ops.export_scene.gltf(
        filepath=glb_path, export_format="GLB", use_selection=False
    )
    print(f"Exported {key}: {blend_path} + {glb_path}")


def main():
    # Optional filter after `--`: only rebuild the named variants (keeps existing chests untouched).
    keys = sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else []
    for key, (item_number, base, dark, light, trim) in VARIANTS.items():
        if keys and key not in keys:
            continue
        build_chest(key, item_number, base, dark, light, trim)


if __name__ == "__main__":
    main()
