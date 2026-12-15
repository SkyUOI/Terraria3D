"""
Build the official Skeletron 3D Rounded Relief Boss model (.blend + .glb)
using vanilla-resource/Images/NPC_35.png (Skull) and NPC_36.png (Left & Right Hands).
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
    max_half_depth=0.9,
    pixel_size=0.072,
    offset=(0.0, 0.0, 0.0),
    mirror_x=False,
):
    sw, sh = src_img.size[0], src_img.size[1]
    spix = src_img.pixels[:]
    y_top_offset = frame_idx * frame_h

    rgba = [[(0.0, 0.0, 0.0, 0.0) for _ in range(frame_w)] for _ in range(frame_h)]
    mask = [[False for _ in range(frame_w)] for _ in range(frame_h)]

    for y in range(frame_h):
        by = sh - 1 - (y_top_offset + y)
        if by < 0 or by >= sh:
            continue
        for x in range(frame_w):
            sx = (frame_w - 1 - x) if mirror_x else x
            idx = (by * sw + sx) * 4
            r, g, b, a = spix[idx], spix[idx + 1], spix[idx + 2], spix[idx + 3]
            rgba[y][x] = (r, g, b, a)
            mask[y][x] = a > 0.5

    # Strip outer 1px dark outline
    to_strip = []
    for y in range(frame_h):
        for x in range(frame_w):
            if not mask[y][x]:
                continue
            r, g, b, _ = rgba[y][x]
            if (r + g + b) >= 0.25:
                continue
            for dx, dy in [(-1, 0), (1, 0), (0, -1), (0, 1)]:
                nx, ny = x + dx, y + dy
                if (
                    nx < 0
                    or nx >= frame_w
                    or ny < 0
                    or ny >= frame_h
                    or not mask[ny][nx]
                ):
                    to_strip.append((x, y))
                    break
    for x, y in to_strip:
        mask[y][x] = False
        rgba[y][x] = (0.0, 0.0, 0.0, 0.0)

    # Distance field for smooth hemispherical 3D depth
    dist = [[0.0 for _ in range(frame_w)] for _ in range(frame_h)]
    max_d = 1.0
    for y in range(frame_h):
        for x in range(frame_w):
            if not mask[y][x]:
                continue
            best = 999.0
            for yy in range(max(0, y - 24), min(frame_h, y + 25), 2):
                for xx in range(max(0, x - 24), min(frame_w, x + 25), 2):
                    if not mask[yy][xx]:
                        d = math.hypot(x - xx, y - yy)
                        if d < best:
                            best = d
            dist[y][x] = best
            if best > max_d:
                max_d = best

    height = [[0.0 for _ in range(frame_w)] for _ in range(frame_h)]
    for y in range(frame_h):
        for x in range(frame_w):
            if mask[y][x]:
                norm_dist = min(1.0, dist[y][x] / max(1.0, max_d * 0.88))
                height[y][x] = math.sqrt(max(0.0, 1.0 - (1.0 - norm_dist) ** 2))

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

    def sample_h(gx, gy):
        px = min(frame_w - 1, max(0, int(gx * 2)))
        py = min(frame_h - 1, max(0, int(gy * 2)))
        total, cnt = 0.0, 0
        for dy in (-1, 0, 1):
            for dx in (-1, 0, 1):
                total += height[min(frame_h - 1, max(0, py + dy))][
                    min(frame_w - 1, max(0, px + dx))
                ]
                cnt += 1
        return total / cnt

    active_cells = set()
    for ly in range(lh):
        for lx in range(lw):
            if (
                mask[ly * 2][lx * 2]
                or mask[min(frame_h - 1, ly * 2 + 1)][min(frame_w - 1, lx * 2 + 1)]
            ):
                active_cells.add((lx, ly))

    front_verts, back_verts = {}, {}

    def get_v(gx, gy, is_front):
        cache = front_verts if is_front else back_verts
        key = (gx, gy)
        if key not in cache:
            wx = (gx - lw * 0.5) * pixel_size + offset[0]
            wz = (lh * 0.5 - gy) * pixel_size + offset[2]
            hval = sample_h(gx, gy) * max_half_depth
            wy = (-hval if is_front else hval) + offset[1]
            cache[key] = bm.verts.new((wx, wy, wz))
        return cache[key]

    def uv_at(gx, gy):
        return (gx / lw, 1.0 - (gy / lh))

    for lx, ly in active_cells:
        corners = [(lx, ly), (lx + 1, ly), (lx + 1, ly + 1), (lx, ly + 1)]
        fv = [get_v(cx, cy, True) for cx, cy in corners]
        try:
            f = bm.faces.new(fv)
            f.smooth = True
            for loop, (cx, cy) in zip(f.loops, corners):
                loop[uv_layer].uv = uv_at(cx, cy)
        except ValueError:
            pass

        bv = [get_v(cx, cy, False) for cx, cy in reversed(corners)]
        try:
            f = bm.faces.new(bv)
            f.smooth = True
            for loop, (cx, cy) in zip(f.loops, reversed(corners)):
                loop[uv_layer].uv = uv_at(cx, cy)
        except ValueError:
            pass

        edges = [
            ((lx, ly), (lx + 1, ly), (lx, ly - 1)),
            ((lx + 1, ly), (lx + 1, ly + 1), (lx + 1, ly)),
            ((lx + 1, ly + 1), (lx, ly + 1), (lx, ly + 1)),
            ((lx, ly + 1), (lx, ly), (lx - 1, ly)),
        ]
        for p0, p1, nb in edges:
            if nb not in active_cells:
                v0f, v1f = get_v(p0[0], p0[1], True), get_v(p1[0], p1[1], True)
                v1b, v0b = get_v(p1[0], p1[1], False), get_v(p0[0], p0[1], False)
                try:
                    f = bm.faces.new([v0f, v1f, v1b, v0b])
                    f.smooth = True
                    uv0, uv1 = uv_at(*p0), uv_at(*p1)
                    for loop, uv in zip(f.loops, [uv0, uv1, uv1, uv0]):
                        loop[uv_layer].uv = uv
                except ValueError:
                    pass

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()

    mat = bpy.data.materials.new(obj_name + "_Mat")
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    bsdf.inputs["Roughness"].default_value = 0.55
    tex_node = nt.nodes.new("ShaderNodeTexImage")
    tex_node.image = tex_img
    tex_node.interpolation = "Closest"
    nt.links.new(tex_node.outputs["Color"], bsdf.inputs["Base Color"])
    obj.data.materials.append(mat)
    return obj


def build_skeletron():
    clear_scene()
    skull_img = bpy.data.images.load(os.path.join(IMG_DIR, "NPC_35.png"))
    hand_img = bpy.data.images.load(os.path.join(IMG_DIR, "NPC_36.png"))

    p1 = bpy.data.objects.new("Phase1", None)
    bpy.context.collection.objects.link(p1)
    skull1 = build_relief(
        skull_img,
        0,
        114,
        132,
        "SkeletronSkull_P1",
        max_half_depth=1.1,
        pixel_size=0.068,
        offset=(0.0, 0.0, 0.2),
    )
    lhand = build_relief(
        hand_img,
        0,
        58,
        78,
        "SkeletronHandL",
        max_half_depth=0.55,
        pixel_size=0.064,
        offset=(-3.1, -0.35, -0.9),
        mirror_x=False,
    )
    rhand = build_relief(
        hand_img,
        0,
        58,
        78,
        "SkeletronHandR",
        max_half_depth=0.55,
        pixel_size=0.064,
        offset=(3.1, -0.35, -0.9),
        mirror_x=True,
    )
    for ch in (skull1, lhand, rhand):
        ch.parent = p1

    p2 = bpy.data.objects.new("Phase2", None)
    bpy.context.collection.objects.link(p2)
    skull2 = build_relief(
        skull_img,
        1,
        114,
        132,
        "SkeletronSkull_P2",
        max_half_depth=1.15,
        pixel_size=0.072,
        offset=(0.0, 0.0, 0.2),
    )
    skull2.parent = p2

    blend_path = os.path.join(OUT_DIR, "skeletron.blend")
    glb_path = os.path.join(OUT_DIR, "skeletron.glb")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    bpy.ops.export_scene.gltf(
        filepath=glb_path, export_format="GLB", export_materials="EXPORT"
    )
    print(f"Built Skeletron Boss -> {glb_path}")


if __name__ == "__main__":
    build_skeletron()
