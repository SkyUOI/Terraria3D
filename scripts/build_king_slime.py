"""Build Terraria's King Slime Boss (giant translucent blue gel dome + jeweled gold crown + inner ninja silhouette)."""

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


def make_mat(name, rgb, roughness=0.25, metallic=0.0, alpha=1.0):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*rgb, 1.0)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    if alpha < 1.0:
        bsdf.inputs["Alpha"].default_value = alpha
        if hasattr(mat, "blend_method"):
            mat.blend_method = "BLEND"
    return mat


def add_box(name, size, loc, mat, parent):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=loc)
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = size
    bpy.ops.object.transform_apply(scale=True)
    obj.data.materials.append(mat)
    obj.parent = parent
    return obj


def build_king_slime():
    clear_scene()
    root = bpy.data.objects.new("KingSlimeRoot", None)
    bpy.context.collection.objects.link(root)

    gel_mat = make_mat("KingSlimeGel", (0.14, 0.56, 0.98), roughness=0.14, alpha=0.78)
    gold_mat = make_mat("CrownGold", (0.98, 0.78, 0.16), roughness=0.22, metallic=0.85)
    ruby_mat = make_mat("CrownRuby", (0.92, 0.12, 0.18), roughness=0.15, metallic=0.2)
    ninja_mat = make_mat("InnerNinja", (0.08, 0.09, 0.14), roughness=0.75)

    # 1. Giant translucent blue gel dome (~3.4m wide, 2.5m tall, base at Z = -1.3)
    mesh = bpy.data.meshes.new("KingGelMesh")
    body = bpy.data.objects.new("KingSlimeBody", mesh)
    bpy.context.collection.objects.link(body)
    body.parent = root

    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=32, v_segments=20, radius=1.75)
    for v in bm.verts:
        x, y, z = v.co.x, v.co.y, v.co.z
        if z < 0.0:
            z *= 0.24
            s = 1.0 + 0.12 * (1.0 - abs(v.co.z) / 1.75)
            x *= s
            y *= s
        else:
            t = z / 1.75
            plump = 1.0 + 0.14 * math.sin(t * math.pi)
            x *= plump
            y *= plump
            z *= 1.05
        v.co = Vector((x, y, z))

    min_z = min(v.co.z for v in bm.verts)
    for v in bm.verts:
        v.co.z += -1.3 - min_z
    max_z = max(v.co.z for v in bm.verts)
    bm.to_mesh(mesh)
    bm.free()
    for p in mesh.polygons:
        p.use_smooth = True
    body.data.materials.append(gel_mat)

    # 2. Inner ninja silhouette floating inside the gel
    add_box("NinjaHead", (0.42, 0.42, 0.42), (0, 0, -0.05), ninja_mat, root)
    add_box("NinjaTorso", (0.44, 0.26, 0.55), (0, 0, -0.55), ninja_mat, root)
    add_box("NinjaLegs", (0.38, 0.24, 0.35), (0, 0, -0.98), ninja_mat, root)

    # 3. Jeweled Gold Crown resting atop the dome
    crown_z = max_z - 0.08
    bpy.ops.mesh.primitive_cylinder_add(
        vertices=16, radius=0.68, depth=0.28, location=(0, 0, crown_z + 0.14)
    )
    band = bpy.context.active_object
    band.name = "CrownBand"
    band.data.materials.append(gold_mat)
    band.parent = root

    for i in range(6):
        ang = (i / 6.0) * math.tau
        px = math.cos(ang) * 0.60
        py = math.sin(ang) * 0.60
        add_box(
            f"CrownSpike_{i}",
            (0.20, 0.20, 0.42),
            (px, py, crown_z + 0.42),
            gold_mat,
            root,
        )
        if i % 2 == 0:
            add_box(
                f"CrownRuby_{i}",
                (0.14, 0.14, 0.14),
                (math.cos(ang) * 0.70, math.sin(ang) * 0.70, crown_z + 0.16),
                ruby_mat,
                root,
            )

    blend_path = os.path.join(OUT_DIR, "king_slime.blend")
    glb_path = os.path.join(OUT_DIR, "king_slime.glb")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    bpy.ops.export_scene.gltf(
        filepath=glb_path, export_format="GLB", use_selection=False
    )
    print(f"Exported King Slime Boss: {blend_path} and {glb_path}")


if __name__ == "__main__":
    build_king_slime()
