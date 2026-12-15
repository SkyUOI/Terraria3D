"""
Build Wall of Flesh 3D Boss model (.blend + .glb) using authentic vanilla sprites:
NPC_113.png (Top & Bottom Eyes) + NPC_114.png (Center Mouth) on a towering fleshy wall.
"""

import math
import os
import bpy
import bmesh

ROOT_DIR = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
IMG_DIR = os.path.join(ROOT_DIR, "vanilla-resource", "Images")
OUT_DIR = os.path.join(ROOT_DIR, "resources", "model")
os.makedirs(OUT_DIR, exist_ok=True)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def build_relief(
    src_img,
    frame_idx,
    frame_w,
    frame_h,
    obj_name,
    max_half_depth=0.95,
    pixel_size=0.064,
    offset=(0.0, 0.0, 0.0),
):
    sw, sh = src_img.size[0], src_img.size[1]
    spix = src_img.pixels[:]
    y_top = frame_idx * frame_h

    rgba = [[(0.0, 0.0, 0.0, 0.0) for _ in range(frame_w)] for _ in range(frame_h)]
    mask = [[False for _ in range(frame_w)] for _ in range(frame_h)]
    for y in range(frame_h):
        by = sh - 1 - (y_top + y)
        if by < 0 or by >= sh:
            continue
        for x in range(frame_w):
            idx = (by * sw + x) * 4
            r, g, b, a = spix[idx], spix[idx + 1], spix[idx + 2], spix[idx + 3]
            rgba[y][x] = (r, g, b, a)
            mask[y][x] = a > 0.5

    dist = [[0.0 for _ in range(frame_w)] for _ in range(frame_h)]
    max_d = 1.0
    for y in range(frame_h):
        for x in range(frame_w):
            if not mask[y][x]:
                continue
            best = 999.0
            for yy in range(max(0, y - 20), min(frame_h, y + 21), 2):
                for xx in range(max(0, x - 20), min(frame_w, x + 21), 2):
                    if not mask[yy][xx]:
                        d = math.hypot(x - xx, y - yy)
                        if d < best:
                            best = d
            dist[y][x] = best
            if best > max_d:
                max_d = best

    height = [
        [
            math.sqrt(
                max(
                    0.0,
                    1.0 - (1.0 - min(1.0, dist[y][x] / max(1.0, max_d * 0.85))) ** 2,
                )
            )
            if mask[y][x]
            else 0.0
            for x in range(frame_w)
        ]
        for y in range(frame_h)
    ]

    tex_img = bpy.data.images.new(
        obj_name + "_Tex", width=frame_w, height=frame_h, alpha=True
    )
    tpix = [0.0] * (frame_w * frame_h * 4)
    for y in range(frame_h):
        by = frame_h - 1 - y
        for x in range(frame_w):
            tpix[(by * frame_w + x) * 4 : (by * frame_w + x) * 4 + 4] = list(rgba[y][x])
    tex_img.pixels = tpix
    tex_img.pack()

    lw, lh = frame_w // 2, frame_h // 2
    mesh = bpy.data.meshes.new(obj_name + "Mesh")
    obj = bpy.data.objects.new(obj_name, mesh)
    bpy.context.collection.objects.link(obj)
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")

    active = {(lx, ly) for ly in range(lh) for lx in range(lw) if mask[ly * 2][lx * 2]}
    front_v, back_v = {}, {}

    def gv(gx, gy, front):
        c = front_v if front else back_v
        if (gx, gy) not in c:
            wx = (gx - lw * 0.5) * pixel_size + offset[0]
            wz = (lh * 0.5 - gy) * pixel_size + offset[2]
            hv = (
                height[min(frame_h - 1, gy * 2)][min(frame_w - 1, gx * 2)]
                * max_half_depth
            )
            wy = (-hv if front else hv) + offset[1]
            c[(gx, gy)] = bm.verts.new((wx, wy, wz))
        return c[(gx, gy)]

    for lx, ly in active:
        corners = [(lx, ly), (lx + 1, ly), (lx + 1, ly + 1), (lx, ly + 1)]
        for seq, is_f in [(corners, True), (list(reversed(corners)), False)]:
            try:
                f = bm.faces.new([gv(cx, cy, is_f) for cx, cy in seq])
                f.smooth = True
                for lp, (cx, cy) in zip(f.loops, seq):
                    lp[uv_layer].uv = (cx / lw, 1.0 - cy / lh)
            except ValueError:
                pass

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()

    mat = bpy.data.materials.new(obj_name + "_Mat")
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    bsdf.inputs["Roughness"].default_value = 0.45
    tn = nt.nodes.new("ShaderNodeTexImage")
    tn.image = tex_img
    tn.interpolation = "Closest"
    nt.links.new(tn.outputs["Color"], bsdf.inputs["Base Color"])
    obj.data.materials.append(mat)
    return obj


def build_wof():
    clear_scene()
    eye_img = bpy.data.images.load(os.path.join(IMG_DIR, "NPC_113.png"))
    mouth_img = bpy.data.images.load(os.path.join(IMG_DIR, "NPC_114.png"))

    # Flesh wall backdrop slab
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0.0, 0.85, 0.0))
    wall = bpy.context.active_object
    wall.name = "FleshWallCore"
    wall.scale = (5.2, 0.9, 10.5)
    wmat = bpy.data.materials.new("FleshWall_Mat")
    wmat.use_nodes = True
    bsdf = wmat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (0.42, 0.11, 0.14, 1.0)
    bsdf.inputs["Roughness"].default_value = 0.65
    wall.data.materials.append(wmat)

    for phase_name, f_idx in [("Phase1", 0), ("Phase2", 1)]:
        root = bpy.data.objects.new(phase_name, None)
        bpy.context.collection.objects.link(root)
        top_eye = build_relief(
            eye_img,
            f_idx,
            142,
            106,
            f"WoF_EyeTop_{phase_name}",
            max_half_depth=1.0,
            pixel_size=0.056,
            offset=(0.0, 0.0, 3.2),
        )
        bot_eye = build_relief(
            eye_img,
            f_idx,
            142,
            106,
            f"WoF_EyeBot_{phase_name}",
            max_half_depth=1.0,
            pixel_size=0.056,
            offset=(0.0, 0.0, -3.2),
        )
        mouth = build_relief(
            mouth_img,
            f_idx,
            130,
            106,
            f"WoF_Mouth_{phase_name}",
            max_half_depth=1.1,
            pixel_size=0.062,
            offset=(0.0, -0.15, 0.0),
        )
        for c in (top_eye, bot_eye, mouth):
            c.parent = root

    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT_DIR, "wall_of_flesh.blend"))
    glb_path = os.path.join(OUT_DIR, "wall_of_flesh.glb")
    bpy.ops.export_scene.gltf(
        filepath=glb_path, export_format="GLB", export_materials="EXPORT"
    )
    print("Built Wall of Flesh ->", glb_path)


if __name__ == "__main__":
    build_wof()
