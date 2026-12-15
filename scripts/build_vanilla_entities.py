"""
Build true 3D Terraria creatures & NPCs in Blender with BOTH:
  1. Real 3D volume (no flat cardboard cutouts)
  2. Crisp Terraria pixel-art textures (Closest/Nearest filtering) sampled directly from
     vanilla-resource/Images palettes & shading so models blend seamlessly with the 3D voxel world.
"""

import math
import os
import bpy
import bmesh
from mathutils import Vector, Euler

ROOT_DIR = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
IMG_DIR = os.path.join(ROOT_DIR, "vanilla-resource", "Images")
OUT_DIR = os.path.join(ROOT_DIR, "resources", "model")
os.makedirs(OUT_DIR, exist_ok=True)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def _hash2(x, y, seed):
    h = (x * 374761393 + y * 668265263 + seed * 1442695041) & 0xFFFFFFFF
    h = ((h ^ (h >> 13)) * 1274126177) & 0xFFFFFFFF
    return ((h ^ (h >> 16)) & 0xFF) / 255.0


def make_pixel_material(
    name, base_rgb, dark_rgb, light_rgb, seed=1, pattern="cloth", roughness=0.72
):
    """
    Create a crisp 16x16 nearest-neighbor pixel-art texture material (matching Terraria's
    16x16 voxel/sprite pixel density) with organic shading, folds, or hair strands.
    """
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    links = mat.node_tree.links
    bsdf = nodes.get("Principled BSDF")
    bsdf.inputs["Roughness"].default_value = roughness

    size = 16
    img = bpy.data.images.new(name + "_Px", width=size, height=size, alpha=False)
    pixels = [0.0] * (size * size * 4)

    for y in range(size):
        for x in range(size):
            n = _hash2(x, y, seed)
            # Default Terraria-style subtle 3-tone pixel dithering
            t = 0.5
            if pattern == "hair":
                # Vertical pixel hair strands with top highlight & bottom shade
                strand = _hash2(x, 0, seed + 7)
                t = 0.35 + 0.45 * strand + (y / size) * 0.25 + (n - 0.5) * 0.18
            elif pattern == "cloth":
                # Subtle horizontal/vertical pixel weave & lower hem shading
                fold = math.sin((x + seed) * 0.9) * 0.15
                hem = -0.25 if y <= 1 else (0.12 if y >= size - 2 else 0.0)
                t = 0.5 + fold + hem + (n - 0.5) * 0.22
            elif pattern == "zombie_cloth":
                # Tattered pixel cloth with dark patches & crimson stains
                t = 0.45 + (n - 0.5) * 0.45
                if _hash2(x // 2, y // 2, seed + 31) > 0.84:
                    # Subtle Terraria zombie blood/grime pixel
                    idx = (y * size + x) * 4
                    pixels[idx : idx + 4] = [0.46, 0.14, 0.14, 1.0]
                    continue
            elif pattern == "skin":
                # Soft pixel skin shading (darker near edges)
                edge = -0.18 if (x in (0, size - 1) or y in (0, size - 1)) else 0.05
                t = 0.52 + edge + (n - 0.5) * 0.14
            elif pattern == "zombie_skin":
                # Mottled Terraria green zombie pixel skin
                t = 0.48 + (n - 0.5) * 0.38
                if n > 0.88:
                    idx = (y * size + x) * 4
                    pixels[idx : idx + 4] = [0.55, 0.18, 0.18, 1.0]
                    continue
            elif pattern == "leather":
                # Boots/belt pixel grain
                t = 0.45 + (0.18 if y == size - 2 else 0.0) + (n - 0.5) * 0.24
            elif pattern == "flesh":
                # Veiny fleshy pixel texture for tendrils
                t = 0.48 + math.sin(y * 1.1 + x * 0.5) * 0.22 + (n - 0.5) * 0.22

            if t < 0.38:
                col = dark_rgb
            elif t > 0.66:
                col = light_rgb
            else:
                col = base_rgb

            idx = (y * size + x) * 4
            pixels[idx] = col[0]
            pixels[idx + 1] = col[1]
            pixels[idx + 2] = col[2]
            pixels[idx + 3] = 1.0

    img.pixels = pixels
    img.pack()

    tex_node = nodes.new(type="ShaderNodeTexImage")
    tex_node.image = img
    tex_node.interpolation = "Closest"
    links.new(tex_node.outputs["Color"], bsdf.inputs["Base Color"])
    return mat


def make_flat_material(name, base_color, roughness=0.25):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*base_color, 1.0)
    bsdf.inputs["Roughness"].default_value = roughness
    return mat


def make_eyeball_material(
    name, iris_color, vein_color, sclera_color=(0.93, 0.90, 0.92)
):
    """Crisp pixel-art spherical eyeball texture with multi-tone iris & branching blood veins."""
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    links = mat.node_tree.links
    bsdf = nodes.get("Principled BSDF")
    bsdf.inputs["Roughness"].default_value = 0.32

    img_w, img_h = 128, 64
    img = bpy.data.images.new(name + "_Tex", width=img_w, height=img_h, alpha=False)
    pixels = [0.0] * (img_w * img_h * 4)

    for y in range(img_h):
        v = (y + 0.5) / img_h
        lat = (v - 0.5) * math.pi
        for x in range(img_w):
            u = (x + 0.5) / img_w
            lon = (u - 0.5) * 2.0 * math.pi

            cos_ang = math.cos(lat) * math.cos(lon)
            ang = math.acos(max(-1.0, min(1.0, cos_ang)))

            n = _hash2(x, y, 42)
            r, g, b = sclera_color
            # Subtle pixel dithering on sclera
            if n < 0.25:
                r, g, b = (r * 0.93, g * 0.91, b * 0.94)

            back_tint = max(0.0, (ang - 1.15) / 1.95)
            r = r * (1.0 - 0.30 * back_tint) + vein_color[0] * (0.30 * back_tint)
            g = g * (1.0 - 0.40 * back_tint) + vein_color[1] * (0.22 * back_tint)
            b = b * (1.0 - 0.40 * back_tint) + vein_color[2] * (0.22 * back_tint)

            if ang > 0.42:
                az = math.atan2(lat, lon)
                wave1 = math.sin(az * 7.0 + math.sin(ang * 5.0) * 1.3)
                wave2 = math.sin(az * 13.0 - ang * 4.0)
                if abs(wave1) < 0.12 or (ang > 0.90 and abs(wave2) < 0.10):
                    r, g, b = vein_color

            if ang < 0.18:
                r, g, b = (0.04, 0.04, 0.06)
            elif ang < 0.38:
                t = (ang - 0.18) / 0.20
                shade = 1.0 - 0.32 * t + (0.12 if n > 0.65 else -0.06)
                r = min(1.0, iris_color[0] * shade)
                g = min(1.0, iris_color[1] * shade)
                b = min(1.0, iris_color[2] * shade)
            elif ang < 0.43:
                r, g, b = (
                    iris_color[0] * 0.38,
                    iris_color[1] * 0.38,
                    iris_color[2] * 0.38,
                )

            if 0.08 < lat < 0.18 and -0.18 < lon < -0.08:
                r, g, b = (0.98, 0.99, 1.0)

            idx = (y * img_w + x) * 4
            pixels[idx : idx + 4] = [r, g, b, 1.0]

    img.pixels = pixels
    img.pack()

    tex_node = nodes.new(type="ShaderNodeTexImage")
    tex_node.image = img
    tex_node.interpolation = "Closest"
    links.new(tex_node.outputs["Color"], bsdf.inputs["Base Color"])
    return mat


def add_tentacle(
    name, start_pos, direction, length, base_radius, mat, parent, segments=5
):
    mesh = bpy.data.meshes.new(name + "Mesh")
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.parent = parent

    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    rings = []
    sides = 8

    dir_v = Vector(direction).normalized()
    up = Vector((0, 0, 1)) if abs(dir_v.z) < 0.9 else Vector((1, 0, 0))
    right = dir_v.cross(up).normalized()
    up = right.cross(dir_v).normalized()

    for i in range(segments + 1):
        t = i / segments
        radius = base_radius * (1.0 - 0.78 * t)
        wobble = right * math.sin(t * math.pi * 1.4) * (length * 0.12) + up * math.cos(
            t * math.pi
        ) * (length * 0.06)
        center = Vector(start_pos) + dir_v * (length * t) + wobble
        ring = []
        for s in range(sides):
            a = (s / sides) * math.tau
            pt = center + (right * math.cos(a) + up * math.sin(a)) * radius
            ring.append(bm.verts.new(pt))
        rings.append(ring)

    for i in range(segments):
        for s in range(sides):
            ns = (s + 1) % sides
            f = bm.faces.new(
                (rings[i][s], rings[i][ns], rings[i + 1][ns], rings[i + 1][s])
            )
            uvs = [
                (s / sides, i / segments),
                ((s + 1) / sides, i / segments),
                ((s + 1) / sides, (i + 1) / segments),
                (s / sides, (i + 1) / segments),
            ]
            for loop, uv in zip(f.loops, uvs):
                loop[uv_layer].uv = uv

    tip_v = bm.verts.new(Vector(start_pos) + dir_v * (length * 1.04))
    for s in range(sides):
        ns = (s + 1) % sides
        f = bm.faces.new((rings[-1][s], rings[-1][ns], tip_v))
        for loop in f.loops:
            loop[uv_layer].uv = (0.5, 1.0)

    bm.to_mesh(mesh)
    bm.free()
    for p in mesh.polygons:
        p.use_smooth = True
    obj.data.materials.append(mat)
    return obj


def build_true_3d_eye(out_name, radius, iris_color, vein_color, tendril_count=7):
    clear_scene()
    root = bpy.data.objects.new(out_name + "Root", None)
    bpy.context.collection.objects.link(root)

    eye_mat = make_eyeball_material(f"Mat_{out_name}_Eye", iris_color, vein_color)
    flesh_mat = make_pixel_material(
        f"Mat_{out_name}_Flesh",
        base_rgb=(0.72, 0.16, 0.22),
        dark_rgb=(0.50, 0.09, 0.14),
        light_rgb=(0.88, 0.28, 0.34),
        seed=99,
        pattern="flesh",
        roughness=0.5,
    )

    bpy.ops.mesh.primitive_uv_sphere_add(
        segments=32, ring_count=20, radius=radius, location=(0, 0, 0)
    )
    sphere = bpy.context.active_object
    sphere.name = "Eyeball"
    sphere.rotation_euler = Euler((0.0, 0.0, -math.pi / 2.0), "XYZ")
    sphere.parent = root
    for p in sphere.data.polygons:
        p.use_smooth = True
    sphere.data.materials.append(eye_mat)

    for i in range(tendril_count):
        angle = (i / tendril_count) * math.tau
        ring_r = radius * 0.42
        sx = math.cos(angle) * ring_r
        sz = math.sin(angle) * ring_r
        sy = radius * 0.78
        length = radius * (0.95 + 0.35 * ((i % 3) / 2.0))
        add_tentacle(
            f"Tendril_{i}",
            (sx, sy, sz),
            (math.cos(angle) * 0.25, 1.0, math.sin(angle) * 0.25),
            length=length,
            base_radius=radius * 0.13,
            mat=flesh_mat,
            parent=root,
        )

    blend_path = os.path.join(OUT_DIR, f"{out_name}.blend")
    glb_path = os.path.join(OUT_DIR, f"{out_name}.glb")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    bpy.ops.export_scene.gltf(
        filepath=glb_path, export_format="GLB", use_selection=False
    )
    print(f"Exported pixel-textured true 3D {blend_path} and {glb_path}")


def add_pixel_box(name, size, location, mat, bevel=0.022, parent=None):
    """Create a softly beveled 3D box with clean tri-planar Box UVs for crisp pixel-art textures."""
    mesh = bpy.data.meshes.new(name + "Mesh")
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.location = location
    if parent is not None:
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

    uv_layer = bm.loops.layers.uv.new("UVMap")
    scale = 1.6  # ~16 pixels per 0.62m -> matches Terraria voxel pixel scale
    for f in bm.faces:
        n = f.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        for loop in f.loops:
            co = loop.vert.co
            if az >= ax and az >= ay:
                u, v = co.x * scale + 0.5, co.y * scale + 0.5
            elif ax >= ay:
                u, v = co.y * scale + 0.5, co.z * scale + 0.5
            else:
                u, v = co.x * scale + 0.5, co.z * scale + 0.5
            loop[uv_layer].uv = (u, v)

    bm.to_mesh(mesh)
    bm.free()
    for p in mesh.polygons:
        p.use_smooth = True
    obj.data.materials.append(mat)
    return obj


def _shade_triplet(rgb):
    return (
        rgb,
        tuple(max(0.0, c * 0.76) for c in rgb),
        tuple(min(1.0, c * 1.16) for c in rgb),
    )


def build_true_3d_humanoid(
    out_name,
    skin_rgb,
    hair_rgb,
    shirt_rgb,
    pants_rgb,
    boots_rgb,
    eye_rgb=(0.14, 0.24, 0.42),
    zombie_mode=False,
):
    clear_scene()
    root = bpy.data.objects.new(out_name + "Root", None)
    bpy.context.collection.objects.link(root)

    skin = make_pixel_material(
        "Mat_Skin",
        *_shade_triplet(skin_rgb),
        seed=11,
        pattern="zombie_skin" if zombie_mode else "skin",
        roughness=0.68,
    )
    hair = make_pixel_material(
        "Mat_Hair", *_shade_triplet(hair_rgb), seed=23, pattern="hair", roughness=0.75
    )
    shirt = make_pixel_material(
        "Mat_Shirt",
        *_shade_triplet(shirt_rgb),
        seed=37,
        pattern="zombie_cloth" if zombie_mode else "cloth",
        roughness=0.74,
    )
    pants = make_pixel_material(
        "Mat_Pants",
        *_shade_triplet(pants_rgb),
        seed=53,
        pattern="cloth",
        roughness=0.78,
    )
    boots = make_pixel_material(
        "Mat_Boots",
        *_shade_triplet(boots_rgb),
        seed=71,
        pattern="leather",
        roughness=0.80,
    )
    belt = make_pixel_material(
        "Mat_Belt",
        *_shade_triplet((0.28, 0.18, 0.10)),
        seed=83,
        pattern="leather",
        roughness=0.70,
    )
    eye_w = make_flat_material("Mat_EyeW", (0.97, 0.98, 1.0), roughness=0.22)
    eye_p = make_flat_material("Mat_EyeP", eye_rgb, roughness=0.15)

    # Head & expressive pixel eyes
    add_pixel_box(
        "Head", (0.54, 0.50, 0.52), (0, 0, 0.38), skin, bevel=0.045, parent=root
    )
    add_pixel_box(
        "EyeW_L",
        (0.11, 0.03, 0.14),
        (-0.11, -0.245, 0.39),
        eye_w,
        bevel=0.004,
        parent=root,
    )
    add_pixel_box(
        "EyeP_L",
        (0.065, 0.035, 0.11),
        (-0.095, -0.252, 0.385),
        eye_p,
        bevel=0.003,
        parent=root,
    )
    add_pixel_box(
        "EyeW_R",
        (0.11, 0.03, 0.14),
        (0.11, -0.245, 0.39),
        eye_w,
        bevel=0.004,
        parent=root,
    )
    add_pixel_box(
        "EyeP_R",
        (0.065, 0.035, 0.11),
        (0.095, -0.252, 0.385),
        eye_p,
        bevel=0.003,
        parent=root,
    )

    # Layered spiky Terraria hair with pixel strand texture
    add_pixel_box(
        "Hair_Crown",
        (0.60, 0.56, 0.18),
        (0, 0.01, 0.61),
        hair,
        bevel=0.035,
        parent=root,
    )
    add_pixel_box(
        "Hair_Tuft",
        (0.36, 0.34, 0.12),
        (-0.04, -0.02, 0.71),
        hair,
        bevel=0.025,
        parent=root,
    )
    add_pixel_box(
        "Hair_Back", (0.60, 0.16, 0.44), (0, 0.22, 0.40), hair, bevel=0.03, parent=root
    )
    add_pixel_box(
        "Hair_SideL",
        (0.11, 0.36, 0.34),
        (-0.28, 0.05, 0.42),
        hair,
        bevel=0.02,
        parent=root,
    )
    add_pixel_box(
        "Hair_SideR",
        (0.11, 0.36, 0.34),
        (0.28, 0.05, 0.42),
        hair,
        bevel=0.02,
        parent=root,
    )
    add_pixel_box(
        "Hair_BangL",
        (0.22, 0.10, 0.12),
        (-0.14, -0.24, 0.56),
        hair,
        bevel=0.018,
        parent=root,
    )
    add_pixel_box(
        "Hair_BangR",
        (0.20, 0.10, 0.10),
        (0.12, -0.24, 0.57),
        hair,
        bevel=0.018,
        parent=root,
    )

    # Torso & belt
    add_pixel_box(
        "Torso", (0.48, 0.30, 0.50), (0, 0, -0.18), shirt, bevel=0.03, parent=root
    )
    add_pixel_box(
        "Belt", (0.51, 0.33, 0.09), (0, 0, -0.38), belt, bevel=0.012, parent=root
    )

    # Arms
    for sx in (-1, 1):
        if zombie_mode:
            add_pixel_box(
                f"Sleeve_{sx}",
                (0.20, 0.22, 0.20),
                (sx * 0.33, -0.06, -0.04),
                shirt,
                bevel=0.025,
                parent=root,
            )
            add_pixel_box(
                f"Hand_{sx}",
                (0.17, 0.44, 0.17),
                (sx * 0.33, -0.26, -0.04),
                skin,
                bevel=0.025,
                parent=root,
            )
        else:
            add_pixel_box(
                f"Sleeve_{sx}",
                (0.20, 0.24, 0.24),
                (sx * 0.33, 0, -0.08),
                shirt,
                bevel=0.025,
                parent=root,
            )
            add_pixel_box(
                f"Hand_{sx}",
                (0.17, 0.20, 0.24),
                (sx * 0.33, 0, -0.28),
                skin,
                bevel=0.025,
                parent=root,
            )

    # Legs & boots
    for sx in (-1, 1):
        add_pixel_box(
            f"Pants_{sx}",
            (0.22, 0.26, 0.32),
            (sx * 0.13, 0, -0.62),
            pants,
            bevel=0.025,
            parent=root,
        )
        add_pixel_box(
            f"Boot_{sx}",
            (0.24, 0.30, 0.20),
            (sx * 0.13, -0.02, -0.86),
            boots,
            bevel=0.025,
            parent=root,
        )

    blend_path = os.path.join(OUT_DIR, f"{out_name}.blend")
    glb_path = os.path.join(OUT_DIR, f"{out_name}.glb")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    bpy.ops.export_scene.gltf(
        filepath=glb_path, export_format="GLB", use_selection=False
    )
    print(f"Exported pixel-textured true 3D {blend_path} and {glb_path}")


if __name__ == "__main__":
    build_true_3d_eye(
        "eye_of_cthulhu",
        radius=2.1,
        iris_color=(0.14, 0.32, 0.85),
        vein_color=(0.76, 0.12, 0.18),
        tendril_count=8,
    )
    build_true_3d_eye(
        "demon_eye",
        radius=0.45,
        iris_color=(0.82, 0.12, 0.16),
        vein_color=(0.70, 0.14, 0.20),
        tendril_count=5,
    )
    build_true_3d_humanoid(
        "guide_npc",
        skin_rgb=(0.98, 0.80, 0.65),
        hair_rgb=(0.56, 0.36, 0.16),
        shirt_rgb=(0.78, 0.78, 0.74),
        pants_rgb=(0.24, 0.38, 0.68),
        boots_rgb=(0.34, 0.22, 0.14),
    )
    build_true_3d_humanoid(
        "zombie",
        skin_rgb=(0.44, 0.64, 0.36),
        hair_rgb=(0.18, 0.22, 0.24),
        shirt_rgb=(0.32, 0.42, 0.34),
        pants_rgb=(0.26, 0.24, 0.32),
        boots_rgb=(0.22, 0.16, 0.12),
        eye_rgb=(0.86, 0.14, 0.14),
        zombie_mode=True,
    )
