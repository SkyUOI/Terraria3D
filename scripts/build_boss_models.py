"""
Build the official Eye of Cthulhu 3D Rounded Relief Boss model (.blend + .glb)
with BOTH Phase 1 (Frame 0 giant eye) and Phase 2 (Frame 3 enraged fanged mouth)
directly UV-projected from vanilla-resource/Images/NPC_4.png!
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


def build_relief_phase(
    src_img, frame_idx, frame_w, frame_h, obj_name, max_half_depth=1.15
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
            idx = (by * sw + x) * 4
            r, g, b, a = spix[idx], spix[idx + 1], spix[idx + 2], spix[idx + 3]
            rgba[y][x] = (r, g, b, a)
            mask[y][x] = a > 0.5

    # Strip outer 2px 2D dark outline so the 3D boss has no flat sticker border
    for _ in range(2):
        to_strip = []
        for y in range(frame_h):
            for x in range(frame_w):
                if not mask[y][x]:
                    continue
                r, g, b, _ = rgba[y][x]
                if (r + g + b) >= 0.28:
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

    # Distance field for smooth hemispherical 3D volume
    dist = [[0.0 for _ in range(frame_w)] for _ in range(frame_h)]
    max_d = 1.0
    for y in range(frame_h):
        for x in range(frame_w):
            if not mask[y][x]:
                continue
            best = 999.0
            for yy in range(max(0, y - 28), min(frame_h, y + 29), 2):
                for xx in range(max(0, x - 28), min(frame_w, x + 29), 2):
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

    # Save frame texture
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
    pixel_size = 0.082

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

    def get_verts(gx, gy):
        if (gx, gy) in front_verts:
            return front_verts[(gx, gy)], back_verts[(gx, gy)]
        adj = [(gx - 1, gy - 1), (gx, gy - 1), (gx - 1, gy), (gx, gy)]
        h_val = sample_h(gx, gy) if all(c in active_cells for c in adj) else 0.0
        half_d = h_val * max_half_depth
        x3 = (gx - lw * 0.5) * pixel_size
        z3 = (lh * 0.5 - gy) * pixel_size
        vf = bm.verts.new((x3, -half_d, z3))
        vb = bm.verts.new((x3, half_d, z3)) if half_d > 1e-4 else vf
        front_verts[(gx, gy)] = vf
        back_verts[(gx, gy)] = vb
        return vf, vb

    for lx, ly in active_cells:
        f00, b00 = get_verts(lx, ly)
        f10, b10 = get_verts(lx + 1, ly)
        f11, b11 = get_verts(lx + 1, ly + 1)
        f01, b01 = get_verts(lx, ly + 1)
        u0, u1 = (lx + 0.15) / lw, (lx + 0.85) / lw
        v0, v1 = 1.0 - (ly + 0.15) / lh, 1.0 - (ly + 0.85) / lh
        try:
            ff = bm.faces.new((f00, f01, f11, f10))
            for loop, uv in zip(ff.loops, [(u0, v0), (u0, v1), (u1, v1), (u1, v0)]):
                loop[uv_layer].uv = uv
        except ValueError:
            pass
        if len({b00, b10, b11, b01}) >= 3:
            try:
                bf = bm.faces.new((b00, b10, b11, b01))
                for loop, uv in zip(bf.loops, [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]):
                    loop[uv_layer].uv = uv
            except ValueError:
                pass

    bmesh.ops.remove_doubles(bm, verts=list(bm.verts), dist=1e-5)
    bm.to_mesh(mesh)
    bm.free()
    for p in mesh.polygons:
        p.use_smooth = True

    mat = bpy.data.materials.new(name=f"Mat_{obj_name}")
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    links = mat.node_tree.links
    bsdf = nodes.get("Principled BSDF")
    bsdf.inputs["Roughness"].default_value = 0.55
    tex = nodes.new(type="ShaderNodeTexImage")
    tex.image = tex_img
    tex.interpolation = "Closest"
    links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    obj.data.materials.append(mat)
    return obj


def main():
    clear_scene()
    src = bpy.data.images.load(os.path.join(IMG_DIR, "NPC_4.png"), check_existing=True)
    build_relief_phase(src, frame_idx=0, frame_w=110, frame_h=166, obj_name="Phase1")
    build_relief_phase(src, frame_idx=3, frame_w=110, frame_h=166, obj_name="Phase2")

    blend_path = os.path.join(OUT_DIR, "eye_of_cthulhu.blend")
    glb_path = os.path.join(OUT_DIR, "eye_of_cthulhu.glb")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    bpy.ops.export_scene.gltf(
        filepath=glb_path, export_format="GLB", use_selection=False
    )
    print("Exported dual-phase vanilla 3D relief Eye of Cthulhu:", glb_path)


if __name__ == "__main__":
    main()
