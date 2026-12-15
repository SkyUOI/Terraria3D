"""
Build Moon Lord 3D Endgame Boss model (.blend + .glb) directly from authentic
vanilla-resource/Images/NPC_396.png (Moon Lord Cosmic Head) and NPC_398.png (True Core).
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


def build_relief_downsampled(
    src_img,
    frame_idx,
    frame_w,
    frame_h,
    obj_name,
    step=6,
    max_half_depth=1.5,
    pixel_size=0.022,
    offset=(0.0, 0.0, 0.0),
):
    sw, sh = src_img.size[0], src_img.size[1]
    spix = src_img.pixels[:]
    y_top = frame_idx * frame_h

    lw, lh = max(1, frame_w // step), max(1, frame_h // step)
    mask = [[False for _ in range(lw)] for _ in range(lh)]
    for ly in range(lh):
        sy = min(frame_h - 1, ly * step + step // 2)
        by = sh - 1 - (y_top + sy)
        if by < 0 or by >= sh:
            continue
        for lx in range(lw):
            sx = min(frame_w - 1, lx * step + step // 2)
            idx = (by * sw + sx) * 4
            mask[ly][lx] = spix[idx + 3] > 0.4

    dist = [[0.0 for _ in range(lw)] for _ in range(lh)]
    max_d = 1.0
    for y in range(lh):
        for x in range(lw):
            if not mask[y][x]:
                continue
            best = 999.0
            for yy in range(max(0, y - 14), min(lh, y + 15)):
                for xx in range(max(0, x - 14), min(lw, x + 15)):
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
            for x in range(lw)
        ]
        for y in range(lh)
    ]

    # Pack cropped frame texture
    tex_img = bpy.data.images.new(
        obj_name + "_Tex", width=frame_w, height=frame_h, alpha=True
    )
    tpix = [0.0] * (frame_w * frame_h * 4)
    for y in range(frame_h):
        src_by = sh - 1 - (y_top + y)
        dst_by = frame_h - 1 - y
        if 0 <= src_by < sh:
            row_start_s = src_by * sw * 4
            row_start_d = dst_by * frame_w * 4
            tpix[row_start_d : row_start_d + frame_w * 4] = spix[
                row_start_s : row_start_s + frame_w * 4
            ]
    tex_img.pixels = tpix
    tex_img.pack()

    mesh = bpy.data.meshes.new(obj_name + "Mesh")
    obj = bpy.data.objects.new(obj_name, mesh)
    bpy.context.collection.objects.link(obj)
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")

    active = {(lx, ly) for ly in range(lh) for lx in range(lw) if mask[ly][lx]}
    front_v, back_v = {}, {}

    def gv(gx, gy, front):
        c = front_v if front else back_v
        if (gx, gy) not in c:
            wx = (gx - lw * 0.5) * (pixel_size * step) + offset[0]
            wz = (lh * 0.5 - gy) * (pixel_size * step) + offset[2]
            hv = height[min(lh - 1, gy)][min(lw - 1, gx)] * max_half_depth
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
    bsdf.inputs["Roughness"].default_value = 0.42
    tn = nt.nodes.new("ShaderNodeTexImage")
    tn.image = tex_img
    tn.interpolation = "Closest"
    nt.links.new(tn.outputs["Color"], bsdf.inputs["Base Color"])
    obj.data.materials.append(mat)
    return obj


def build_moon_lord():
    clear_scene()
    head_img = bpy.data.images.load(os.path.join(IMG_DIR, "NPC_396.png"))
    core_img = bpy.data.images.load(os.path.join(IMG_DIR, "NPC_398.png"))

    # NPC_396 is 573x804 (2 cols x 2 rows of 286x402 frames); use col 0 single monumental head!
    p1 = bpy.data.objects.new("Phase1", None)
    bpy.context.collection.objects.link(p1)
    h1 = build_relief_downsampled(
        head_img,
        0,
        286,
        402,
        "MoonLordHead_P1",
        step=5,
        max_half_depth=1.5,
        pixel_size=0.022,
    )
    h1.parent = p1

    p2 = bpy.data.objects.new("Phase2", None)
    bpy.context.collection.objects.link(p2)
    h2 = build_relief_downsampled(
        head_img,
        1,
        286,
        402,
        "MoonLordHead_P2",
        step=5,
        max_half_depth=1.6,
        pixel_size=0.023,
    )
    core = build_relief_downsampled(
        core_img,
        2,
        60,
        82,
        "MoonLordCore",
        step=2,
        max_half_depth=0.8,
        pixel_size=0.045,
        offset=(0.0, -1.65, -2.4),
    )
    h2.parent = p2
    core.parent = p2

    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT_DIR, "moon_lord.blend"))
    glb_path = os.path.join(OUT_DIR, "moon_lord.glb")
    bpy.ops.export_scene.gltf(
        filepath=glb_path, export_format="GLB", export_materials="EXPORT"
    )
    print("Built Moon Lord ->", glb_path)


if __name__ == "__main__":
    build_moon_lord()
