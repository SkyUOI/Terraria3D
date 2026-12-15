"""Generate Terraria-styled modular 3D models (.blend + .glb) using Blender."""

import math
import os
import bpy
import bmesh
from mathutils import Vector

OUT_DIR = os.path.abspath(
    os.path.join(os.path.dirname(__file__), "..", "resources", "model")
)
os.makedirs(OUT_DIR, exist_ok=True)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_material(name, base_color, roughness=0.5, alpha=1.0, metallic=0.0):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*base_color, 1.0)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    if alpha < 1.0:
        bsdf.inputs["Alpha"].default_value = alpha
        if hasattr(mat, "blend_method"):
            mat.blend_method = "BLEND"
    return mat


def add_rounded_box(name, size, location, mat, bevel=0.025, parent=None):
    """Create a softly beveled box for a crisp, charming Terraria-3D voxel/chibi silhouette."""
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

    bm.to_mesh(mesh)
    bm.free()

    for poly in mesh.polygons:
        poly.use_smooth = True
    obj.data.materials.append(mat)
    return obj


def add_empty(name, location=(0, 0, 0), parent=None):
    empty = bpy.data.objects.new(name, None)
    empty.empty_display_type = "PLAIN_AXES"
    empty.empty_display_size = 0.15
    empty.location = location
    bpy.context.collection.objects.link(empty)
    if parent is not None:
        empty.parent = parent
    return empty


def build_slime():
    """Build a classic Terraria gel-dome slime (flat base, plump rounded top)."""
    clear_scene()

    mesh = bpy.data.meshes.new("SlimeMesh")
    obj = bpy.data.objects.new("SlimeBody", mesh)
    bpy.context.collection.objects.link(obj)

    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=24, v_segments=16, radius=0.45)

    for v in bm.verts:
        x, y, z = v.co.x, v.co.y, v.co.z
        if z < 0.0:
            z = z * 0.22
            scale_xy = 1.0 + 0.12 * (1.0 - abs(v.co.z) / 0.45)
            x *= scale_xy
            y *= scale_xy
        else:
            t = z / 0.45
            plump = 1.0 + 0.14 * math.sin(t * math.pi)
            x *= plump
            y *= plump
            z = z * 1.05
        v.co = Vector((x, y, z))

    min_z = min(v.co.z for v in bm.verts)
    for v in bm.verts:
        v.co.z += -0.4 - min_z

    bm.to_mesh(mesh)
    bm.free()

    for poly in mesh.polygons:
        poly.use_smooth = True

    mat = make_material("SlimeGel", (0.22, 0.82, 0.28), roughness=0.18, alpha=0.82)
    obj.data.materials.append(mat)

    blend_path = os.path.join(OUT_DIR, "slime.blend")
    glb_path = os.path.join(OUT_DIR, "slime.glb")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    bpy.ops.export_scene.gltf(
        filepath=glb_path, export_format="GLB", use_selection=False
    )
    print(f"Exported {blend_path} and {glb_path}")


def build_player():
    """
    Build a modular, Terraria-proportioned chibi adventurer (~1:2.2 head-to-body ratio).
    Organized into composable body & equipment groups so armor/vanity can be swapped at runtime:
      - RigRoot
        - HeadGroup (Head, Eyes, Hair_Default, Armor_WoodHelmet)
        - TorsoGroup (Shirt, Undershirt, Belt, Armor_WoodBreastplate)
        - ArmLeftGroup / ArmRightGroup (Sleeve, Hand, Armor_WoodPauldron)
        - LegLeftGroup / LegRightGroup (Pants, Boot, Armor_WoodGreaves)
    Coordinate convention: Blender +Z is up, -Y is forward (+Z in Godot after glTF conversion).
    Feet rest at Z = -1.0 (matches 2m CapsuleShape3D).
    """
    clear_scene()

    # Terraria default classic palette
    skin = make_material("Mat_Skin", (0.98, 0.80, 0.65), roughness=0.62)
    hair = make_material("Mat_Hair", (0.52, 0.28, 0.14), roughness=0.72)
    hair_hi = make_material("Mat_HairHighlight", (0.64, 0.36, 0.19), roughness=0.70)
    shirt = make_material("Mat_Shirt", (0.36, 0.66, 0.56), roughness=0.68)
    undershirt = make_material("Mat_Undershirt", (0.52, 0.44, 0.36), roughness=0.72)
    belt = make_material("Mat_Belt", (0.28, 0.18, 0.10), roughness=0.65)
    buckle = make_material(
        "Mat_Buckle", (0.86, 0.72, 0.26), roughness=0.35, metallic=0.6
    )
    pants = make_material("Mat_Pants", (0.24, 0.36, 0.64), roughness=0.74)
    boots = make_material("Mat_Boots", (0.34, 0.20, 0.12), roughness=0.78)
    eye_white = make_material("Mat_EyeWhite", (0.97, 0.98, 1.0), roughness=0.25)
    eye_pupil = make_material("Mat_EyePupil", (0.14, 0.22, 0.32), roughness=0.15)
    blush = make_material("Mat_Blush", (0.94, 0.62, 0.56), roughness=0.75)

    # Wood Armor materials (for modular equipment preview & switching)
    wood_main = make_material("Mat_WoodArmor", (0.56, 0.36, 0.20), roughness=0.78)
    wood_trim = make_material("Mat_WoodTrim", (0.38, 0.23, 0.12), roughness=0.82)

    root = add_empty("RigRoot", (0, 0, 0))

    # ── Head Group (large, charming Terraria chibi head) ──
    head_grp = add_empty("HeadGroup", (0, 0, 0.38), parent=root)
    add_rounded_box(
        "Head", (0.54, 0.50, 0.52), (0, 0, 0.0), skin, bevel=0.055, parent=head_grp
    )

    # Expressive Terraria-style pixel eyes (white sclera + colored pupil, facing -Y)
    add_rounded_box(
        "EyeWhite_L",
        (0.11, 0.03, 0.14),
        (-0.11, -0.245, 0.01),
        eye_white,
        bevel=0.006,
        parent=head_grp,
    )
    add_rounded_box(
        "EyePupil_L",
        (0.065, 0.035, 0.11),
        (-0.095, -0.252, 0.005),
        eye_pupil,
        bevel=0.005,
        parent=head_grp,
    )
    add_rounded_box(
        "EyeWhite_R",
        (0.11, 0.03, 0.14),
        (0.11, -0.245, 0.01),
        eye_white,
        bevel=0.006,
        parent=head_grp,
    )
    add_rounded_box(
        "EyePupil_R",
        (0.065, 0.035, 0.11),
        (0.095, -0.252, 0.005),
        eye_pupil,
        bevel=0.005,
        parent=head_grp,
    )
    # Subtle cheeks
    add_rounded_box(
        "Cheek_L",
        (0.08, 0.02, 0.04),
        (-0.17, -0.245, -0.08),
        blush,
        bevel=0.005,
        parent=head_grp,
    )
    add_rounded_box(
        "Cheek_R",
        (0.08, 0.02, 0.04),
        (0.17, -0.245, -0.08),
        blush,
        bevel=0.005,
        parent=head_grp,
    )

    # Layered Terraria spiky/fluffy default hair
    hair_grp = add_empty("Hair_Default", (0, 0, 0), parent=head_grp)
    add_rounded_box(
        "Hair_Crown",
        (0.60, 0.56, 0.18),
        (0, 0.01, 0.23),
        hair,
        bevel=0.04,
        parent=hair_grp,
    )
    add_rounded_box(
        "Hair_TopTuft",
        (0.36, 0.34, 0.12),
        (-0.04, -0.02, 0.33),
        hair_hi,
        bevel=0.03,
        parent=hair_grp,
    )
    add_rounded_box(
        "Hair_Back",
        (0.60, 0.16, 0.44),
        (0, 0.22, 0.02),
        hair,
        bevel=0.035,
        parent=hair_grp,
    )
    add_rounded_box(
        "Hair_Side_L",
        (0.11, 0.36, 0.34),
        (-0.28, 0.05, 0.04),
        hair,
        bevel=0.025,
        parent=hair_grp,
    )
    add_rounded_box(
        "Hair_Side_R",
        (0.11, 0.36, 0.34),
        (0.28, 0.05, 0.04),
        hair,
        bevel=0.025,
        parent=hair_grp,
    )
    add_rounded_box(
        "Hair_Bang_L",
        (0.22, 0.10, 0.12),
        (-0.14, -0.24, 0.18),
        hair_hi,
        bevel=0.02,
        parent=hair_grp,
    )
    add_rounded_box(
        "Hair_Bang_R",
        (0.20, 0.10, 0.10),
        (0.12, -0.24, 0.19),
        hair,
        bevel=0.02,
        parent=hair_grp,
    )

    # Modular Wood Helmet (hidden by default in runtime unless equipped)
    wood_helm = add_empty("Armor_WoodHelmet", (0, 0, 0), parent=head_grp)
    add_rounded_box(
        "WoodHelm_Top",
        (0.64, 0.60, 0.22),
        (0, 0.0, 0.22),
        wood_main,
        bevel=0.035,
        parent=wood_helm,
    )
    add_rounded_box(
        "WoodHelm_Brim",
        (0.68, 0.64, 0.08),
        (0, -0.02, 0.12),
        wood_trim,
        bevel=0.02,
        parent=wood_helm,
    )
    add_rounded_box(
        "WoodHelm_Back",
        (0.62, 0.14, 0.36),
        (0, 0.25, 0.0),
        wood_main,
        bevel=0.025,
        parent=wood_helm,
    )

    # ── Torso Group ──
    torso_grp = add_empty("TorsoGroup", (0, 0, -0.18), parent=root)
    add_rounded_box(
        "Torso_Shirt",
        (0.48, 0.30, 0.50),
        (0, 0, 0.0),
        shirt,
        bevel=0.035,
        parent=torso_grp,
    )
    add_rounded_box(
        "Torso_Collar",
        (0.32, 0.32, 0.08),
        (0, -0.01, 0.23),
        undershirt,
        bevel=0.015,
        parent=torso_grp,
    )
    add_rounded_box(
        "Torso_Belt",
        (0.51, 0.33, 0.09),
        (0, 0, -0.20),
        belt,
        bevel=0.015,
        parent=torso_grp,
    )
    add_rounded_box(
        "Torso_Buckle",
        (0.12, 0.06, 0.09),
        (0, -0.155, -0.20),
        buckle,
        bevel=0.01,
        parent=torso_grp,
    )

    # Modular Wood Breastplate
    wood_chest = add_empty("Armor_WoodBreastplate", (0, 0, 0), parent=torso_grp)
    add_rounded_box(
        "WoodChest_Core",
        (0.54, 0.36, 0.46),
        (0, 0, 0.02),
        wood_main,
        bevel=0.03,
        parent=wood_chest,
    )
    add_rounded_box(
        "WoodChest_StrapL",
        (0.10, 0.38, 0.48),
        (-0.15, 0, 0.02),
        wood_trim,
        bevel=0.015,
        parent=wood_chest,
    )
    add_rounded_box(
        "WoodChest_StrapR",
        (0.10, 0.38, 0.48),
        (0.15, 0, 0.02),
        wood_trim,
        bevel=0.015,
        parent=wood_chest,
    )

    # ── Arms (short, expressive Terraria arms) ──
    for side, sx in [("Left", -1), ("Right", 1)]:
        arm_grp = add_empty(f"Arm{side}Group", (sx * 0.33, 0, -0.02), parent=root)
        add_rounded_box(
            f"Sleeve_{side}",
            (0.20, 0.24, 0.24),
            (0, 0, -0.06),
            shirt,
            bevel=0.03,
            parent=arm_grp,
        )
        add_rounded_box(
            f"Hand_{side}",
            (0.17, 0.20, 0.24),
            (0, 0, -0.26),
            skin,
            bevel=0.03,
            parent=arm_grp,
        )
        pauldron = add_empty(f"Armor_WoodPauldron_{side}", (0, 0, 0), parent=arm_grp)
        add_rounded_box(
            f"WoodPauldron_{side}",
            (0.25, 0.29, 0.22),
            (0, 0, -0.04),
            wood_main,
            bevel=0.03,
            parent=pauldron,
        )

    # ── Legs & Boots ──
    for side, sx in [("Left", -1), ("Right", 1)]:
        leg_grp = add_empty(f"Leg{side}Group", (sx * 0.13, 0, -0.58), parent=root)
        add_rounded_box(
            f"Pants_{side}",
            (0.22, 0.26, 0.32),
            (0, 0, -0.04),
            pants,
            bevel=0.03,
            parent=leg_grp,
        )
        add_rounded_box(
            f"Boot_{side}",
            (0.24, 0.30, 0.20),
            (0, -0.02, -0.28),
            boots,
            bevel=0.03,
            parent=leg_grp,
        )
        add_rounded_box(
            f"BootCuff_{side}",
            (0.25, 0.28, 0.06),
            (0, 0.0, -0.17),
            belt,
            bevel=0.015,
            parent=leg_grp,
        )
        greave = add_empty(f"Armor_WoodGreaves_{side}", (0, 0, 0), parent=leg_grp)
        add_rounded_box(
            f"WoodGreave_{side}",
            (0.26, 0.30, 0.30),
            (0, 0, -0.06),
            wood_main,
            bevel=0.025,
            parent=greave,
        )

    blend_path = os.path.join(OUT_DIR, "terraria_player.blend")
    glb_path = os.path.join(OUT_DIR, "terraria_player.glb")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    bpy.ops.export_scene.gltf(
        filepath=glb_path, export_format="GLB", use_selection=False
    )
    print(f"Exported {blend_path} and {glb_path}")


def build_demon_eye():
    """Build a classic Terraria Demon Eye (floating eyeball with red iris and trailing tendrils)."""
    clear_scene()

    sclera = make_material("Mat_Sclera", (0.95, 0.90, 0.90), roughness=0.25)
    iris = make_material("Mat_Iris", (0.78, 0.10, 0.14), roughness=0.2)
    pupil = make_material("Mat_Pupil", (0.06, 0.04, 0.06), roughness=0.1)
    tendril = make_material("Mat_Tendril", (0.72, 0.18, 0.24), roughness=0.55)

    root = add_empty("DemonEyeRoot", (0, 0, 0))

    # Main eyeball sphere
    bpy.ops.mesh.primitive_uv_sphere_add(
        segments=24, ring_count=16, radius=0.42, location=(0, 0, 0)
    )
    eye_ball = bpy.context.active_object
    eye_ball.name = "Eyeball"
    eye_ball.parent = root
    for poly in eye_ball.data.polygons:
        poly.use_smooth = True
    eye_ball.data.materials.append(sclera)

    # Front iris & pupil facing -Y (+Z in Godot)
    bpy.ops.mesh.primitive_uv_sphere_add(
        segments=18, ring_count=12, radius=0.24, location=(0, -0.28, 0)
    )
    iris_obj = bpy.context.active_object
    iris_obj.name = "Iris"
    iris_obj.scale = (1.0, 0.5, 1.0)
    iris_obj.parent = root
    for poly in iris_obj.data.polygons:
        poly.use_smooth = True
    iris_obj.data.materials.append(iris)

    bpy.ops.mesh.primitive_uv_sphere_add(
        segments=14, ring_count=10, radius=0.12, location=(0, -0.36, 0)
    )
    pupil_obj = bpy.context.active_object
    pupil_obj.name = "Pupil"
    pupil_obj.scale = (1.0, 0.5, 1.0)
    pupil_obj.parent = root
    for poly in pupil_obj.data.polygons:
        poly.use_smooth = True
    pupil_obj.data.materials.append(pupil)

    # Trailing optic tendrils (+Y back)
    offsets = [
        (-0.14, 0.48, 0.12),
        (0.14, 0.50, 0.08),
        (-0.10, 0.46, -0.14),
        (0.12, 0.52, -0.10),
    ]
    for i, (tx, ty, tz) in enumerate(offsets):
        add_rounded_box(
            f"Tendril_{i}",
            (0.09, 0.36, 0.09),
            (tx, ty, tz),
            tendril,
            bevel=0.025,
            parent=root,
        )

    blend_path = os.path.join(OUT_DIR, "demon_eye.blend")
    glb_path = os.path.join(OUT_DIR, "demon_eye.glb")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    bpy.ops.export_scene.gltf(
        filepath=glb_path, export_format="GLB", use_selection=False
    )
    print(f"Exported {blend_path} and {glb_path}")


def build_zombie():
    """Build a Terraria-proportioned Zombie (green skin, tattered clothes, outstretched arms)."""
    clear_scene()

    skin = make_material("Mat_ZombieSkin", (0.42, 0.62, 0.36), roughness=0.72)
    shirt = make_material("Mat_ZombieShirt", (0.28, 0.42, 0.34), roughness=0.82)
    pants = make_material("Mat_ZombiePants", (0.26, 0.24, 0.30), roughness=0.85)
    boots = make_material("Mat_ZombieBoots", (0.22, 0.16, 0.12), roughness=0.85)
    eye = make_material("Mat_ZombieEye", (0.85, 0.16, 0.16), roughness=0.25)

    root = add_empty("ZombieRoot", (0, 0, 0))

    # Head
    add_rounded_box(
        "Head", (0.52, 0.48, 0.50), (0, 0, 0.38), skin, bevel=0.05, parent=root
    )
    add_rounded_box(
        "Eye_L", (0.09, 0.03, 0.09), (-0.11, -0.24, 0.40), eye, bevel=0.005, parent=root
    )
    add_rounded_box(
        "Eye_R", (0.09, 0.03, 0.09), (0.11, -0.24, 0.40), eye, bevel=0.005, parent=root
    )

    # Torso
    add_rounded_box(
        "Torso", (0.48, 0.30, 0.50), (0, 0, -0.18), shirt, bevel=0.035, parent=root
    )

    # Outstretched zombie arms facing -Y
    for side, sx in [("Left", -1), ("Right", 1)]:
        add_rounded_box(
            f"Arm_{side}",
            (0.18, 0.48, 0.18),
            (sx * 0.32, -0.26, -0.04),
            skin,
            bevel=0.03,
            parent=root,
        )
        add_rounded_box(
            f"Sleeve_{side}",
            (0.20, 0.20, 0.20),
            (sx * 0.32, -0.06, -0.04),
            shirt,
            bevel=0.03,
            parent=root,
        )

    # Legs & boots
    for side, sx in [("Left", -1), ("Right", 1)]:
        add_rounded_box(
            f"Pants_{side}",
            (0.22, 0.26, 0.32),
            (sx * 0.13, 0, -0.62),
            pants,
            bevel=0.03,
            parent=root,
        )
        add_rounded_box(
            f"Boot_{side}",
            (0.24, 0.30, 0.20),
            (sx * 0.13, -0.02, -0.86),
            boots,
            bevel=0.03,
            parent=root,
        )

    blend_path = os.path.join(OUT_DIR, "zombie.blend")
    glb_path = os.path.join(OUT_DIR, "zombie.glb")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    bpy.ops.export_scene.gltf(
        filepath=glb_path, export_format="GLB", use_selection=False
    )
    print(f"Exported {blend_path} and {glb_path}")


if __name__ == "__main__":
    build_slime()
    build_player()
    build_demon_eye()
    build_zombie()
