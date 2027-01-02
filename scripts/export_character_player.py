"""
Export resources/model/character.blend to resources/model/terraria_player.glb
for Godot 4 (Terraria3D).

Reproducible headless command:
    blender --background resources/model/character.blend --python scripts/export_character_player.py

Steps performed:
1. Keep only the PixelCharacter collection (drop Camera, studio lights, unused Material).
2. Split Legs_Pants cleanly along X = 0 into Leg_L (x > 0) and Leg_R (x < 0),
   with hip pivots at (+/-0.12, -0.03, 0.48), and reparent Boot_L / Boot_R under them.
3. Create HairMount empty at (0, 0, 0.96) under Character_Root and reparent Head_Hair
   under HairMount so future 3D hairstyles can swap cleanly.
4. Rotate Character_Root 180 deg around Z (Blender -Y front -> glTF Godot -Z forward),
   scale to 0.90 (1.80 m -> 1.62 m tall), and place feet at Godot Y = -0.725.
5. Export resources/model/terraria_player.glb (preserving existing UID in player.tscn).
"""

import math
import os
import sys

import bpy
import bmesh
from mathutils import Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
ROOT_DIR = os.path.abspath(os.path.join(SCRIPT_DIR, ".."))
OUT_GLB = os.path.join(ROOT_DIR, "resources", "model", "terraria_player.glb")

HIP_X = 0.12
HIP_Y = -0.03
HIP_Z = 0.48
HAIR_MOUNT_POS = Vector((0.0, 0.0, 0.96))
MODEL_SCALE = 0.90
FEET_BASELINE_Y = -0.725  # Godot Y coordinate (-Player.FeetOffsetY)


def remove_non_character_objects():
    char_col = bpy.data.collections.get("PixelCharacter")
    if char_col is None:
        raise RuntimeError("Missing 'PixelCharacter' collection in character.blend")

    keep = set(char_col.all_objects)
    to_remove = [obj for obj in list(bpy.data.objects) if obj not in keep]
    for obj in to_remove:
        bpy.data.objects.remove(obj, do_unlink=True)

    # Remove unused default 'Material' datablock if unreferenced
    unused = bpy.data.materials.get("Material")
    if unused is not None and unused.users == 0:
        bpy.data.materials.remove(unused)

    return char_col


def split_legs_pants(char_col, char_root):
    pants = bpy.data.objects.get("Legs_Pants")
    boot_l = bpy.data.objects.get("Boot_L")
    boot_r = bpy.data.objects.get("Boot_R")
    if pants is None or boot_l is None or boot_r is None:
        raise RuntimeError(
            "Expected Legs_Pants, Boot_L, and Boot_R under Character_Root"
        )

    # Verify no polygon crosses X = 0
    src_mesh = pants.data
    for poly in src_mesh.polygons:
        xs = [src_mesh.vertices[vi].co.x for vi in poly.vertices]
        if min(xs) < -1e-4 and max(xs) > 1e-4:
            raise RuntimeError(
                f"Polygon {poly.index} in Legs_Pants crosses X=0 ({min(xs)}..{max(xs)})"
            )

    def build_leg(name, keep_positive_x, hip_pivot):
        mesh_copy = src_mesh.copy()
        mesh_copy.name = f"{name}_Mesh"

        bm = bmesh.new()
        bm.from_mesh(mesh_copy)
        bm.faces.ensure_lookup_table()
        to_delete = []
        for f in bm.faces:
            cx = sum(v.co.x for v in f.verts) / len(f.verts)
            if keep_positive_x and cx <= 0.0:
                to_delete.append(f)
            elif not keep_positive_x and cx >= 0.0:
                to_delete.append(f)
        bmesh.ops.delete(bm, geom=to_delete, context="FACES")

        # Remove any now-loose vertices
        loose_verts = [v for v in bm.verts if not v.link_faces]
        if loose_verts:
            bmesh.ops.delete(bm, geom=loose_verts, context="VERTS")

        # Shift vertices so hip_pivot sits at local origin (0, 0, 0)
        offset = Vector(hip_pivot)
        for v in bm.verts:
            v.co -= offset

        bm.to_mesh(mesh_copy)
        bm.free()
        mesh_copy.update()

        leg_obj = bpy.data.objects.new(name, mesh_copy)
        leg_obj.location = offset
        leg_obj.rotation_euler = (0.0, 0.0, 0.0)
        leg_obj.scale = (1.0, 1.0, 1.0)
        char_col.objects.link(leg_obj)
        leg_obj.parent = char_root
        leg_obj.matrix_parent_inverse = bpy.data.objects[
            "Character_Root"
        ].matrix_world.inverted()
        return leg_obj, len(mesh_copy.polygons)

    # Reset root temporarily to identity so parent_inverse math stays trivial
    char_root.location = (0.0, 0.0, 0.0)
    char_root.rotation_euler = (0.0, 0.0, 0.0)
    char_root.scale = (1.0, 1.0, 1.0)
    bpy.context.view_layer.update()

    hip_l = (HIP_X, HIP_Y, HIP_Z)
    hip_r = (-HIP_X, HIP_Y, HIP_Z)

    leg_l, polys_l = build_leg("Leg_L", True, hip_l)
    leg_r, polys_r = build_leg("Leg_R", False, hip_r)
    print(f"Split Legs_Pants -> Leg_L ({polys_l} polys), Leg_R ({polys_r} polys)")

    # Reparent boots under their respective legs preserving exact world/root position
    def reparent_keep_local(child_obj, new_parent, new_local_loc):
        child_obj.parent = new_parent
        child_obj.matrix_parent_inverse.identity()
        child_obj.location = Vector(new_local_loc)

    # Boot_L was at (0.15, -0.03, 0.0) under Character_Root
    # Boot_R was at (-0.15, -0.03, 0.0) under Character_Root
    reparent_keep_local(
        boot_l,
        leg_l,
        (
            boot_l.location.x - HIP_X,
            boot_l.location.y - HIP_Y,
            boot_l.location.z - HIP_Z,
        ),
    )
    reparent_keep_local(
        boot_r,
        leg_r,
        (
            boot_r.location.x + HIP_X,
            boot_r.location.y - HIP_Y,
            boot_r.location.z - HIP_Z,
        ),
    )

    # Clear parent_inverse on leg objects since Character_Root is at identity
    leg_l.matrix_parent_inverse.identity()
    leg_r.matrix_parent_inverse.identity()

    bpy.data.objects.remove(pants, do_unlink=True)
    if src_mesh.users == 0:
        bpy.data.meshes.remove(src_mesh)


def setup_hair_mount(char_col, char_root):
    head_hair = bpy.data.objects.get("Head_Hair")
    if head_hair is None:
        raise RuntimeError("Expected Head_Hair under Character_Root")

    hair_mount = bpy.data.objects.new("HairMount", None)
    hair_mount.empty_display_type = "PLAIN_AXES"
    hair_mount.empty_display_size = 0.2
    hair_mount.location = HAIR_MOUNT_POS.copy()
    hair_mount.rotation_euler = (0.0, 0.0, 0.0)
    hair_mount.scale = (1.0, 1.0, 1.0)
    char_col.objects.link(hair_mount)
    hair_mount.parent = char_root
    hair_mount.matrix_parent_inverse.identity()

    # Head_Hair authored at (0, 0, 0.96) -> local (0, 0, 0) under HairMount
    head_hair.parent = hair_mount
    head_hair.matrix_parent_inverse.identity()
    head_hair.location = Vector((0.0, 0.0, 0.0))
    return hair_mount


def align_hanging_arms():
    # Authored A-pose placed arms at (+/-0.1739, -0.03, 0.8607) rotated +/-33.5 deg.
    # Place inner arm faces (local X=0) flush with torso sides (X=+/-0.24) and arm tops
    # (local Z=0) flush under the Z=0.90..0.96 shoulder cap so arms hang straight down.
    arm_l = bpy.data.objects.get("Arm_L")
    arm_r = bpy.data.objects.get("Arm_R")
    if arm_l is None or arm_r is None:
        raise RuntimeError("Expected Arm_L and Arm_R under Character_Root")

    arm_l.location = Vector((0.24, -0.03, 0.90))
    arm_l.rotation_euler = (0.0, 0.0, 0.0)
    arm_r.location = Vector((-0.24, -0.03, 0.90))
    arm_r.rotation_euler = (0.0, 0.0, 0.0)


def align_character_root(char_root):
    # Rotate 180 deg around Blender Z so character front (-Y) faces Blender +Y -> Godot -Z (forward).
    # Note: In Blender Z-up, FEET_BASELINE_Y corresponds to Z = -0.725 -> glTF Y-up exports Y = -0.725.
    char_root.location = Vector((0.0, 0.0, FEET_BASELINE_Y))
    char_root.rotation_euler = (0.0, 0.0, math.pi)
    char_root.scale = Vector((MODEL_SCALE, MODEL_SCALE, MODEL_SCALE))
    bpy.context.view_layer.update()


def main():
    char_col = remove_non_character_objects()
    char_root = bpy.data.objects.get("Character_Root")
    if char_root is None:
        raise RuntimeError("Expected Character_Root in PixelCharacter collection")

    expected = {
        "Head_Face",
        "Head_Hair",
        "Torso_Shirt",
        "Arm_L",
        "Arm_R",
        "Legs_Pants",
        "Boot_L",
        "Boot_R",
    }
    actual = {o.name for o in bpy.data.objects if o.type == "MESH"}
    missing = expected - actual
    if missing:
        raise RuntimeError(f"Missing expected character meshes: {sorted(missing)}")

    split_legs_pants(char_col, char_root)
    setup_hair_mount(char_col, char_root)
    align_hanging_arms()
    align_character_root(char_root)

    # Clear unused datablocks (old Camera/Lights/Material)
    bpy.ops.outliner.orphans_purge(
        do_local_ids=True, do_linked_ids=True, do_recursive=True
    )

    # Print final hierarchy & bounding check
    print("Export hierarchy:")
    for obj in sorted(bpy.data.objects, key=lambda o: o.name):
        parent_name = obj.parent.name if obj.parent else "None"
        print(
            f"  {obj.name} ({obj.type}) parent={parent_name} loc={tuple(round(x, 4) for x in obj.location)}"
        )

    os.makedirs(os.path.dirname(OUT_GLB), exist_ok=True)
    bpy.ops.export_scene.gltf(
        filepath=OUT_GLB,
        export_format="GLB",
        use_selection=False,
        export_yup=True,
        export_cameras=False,
        export_lights=False,
        export_apply=False,
        export_materials="EXPORT",
    )
    print(f"Successfully exported: {OUT_GLB}")


if __name__ == "__main__":
    main()
