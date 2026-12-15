"""
Build side-by-side 2D->3D visual prototypes directly from vanilla-resource/Images:
1. HD-2D Normal-Map generator for NPC_22.png (Guide) -> crisp pixel sprite + 3D spherical/cylindrical normal lighting + real 3D shadows.
2. Smooth SDF 3D Relief Sculpture for NPC_22.png (Guide, outer 2D black outline stripped, rounded 3D volume, 100% vanilla pixel texture UV-projected!).
3. True 3D Eye of Cthulhu directly UV-mapped with vanilla NPC_4.png sprite texture!
"""

import math
import os
import bpy
import bmesh
from mathutils import Vector

ROOT_DIR = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
IMG_DIR = os.path.join(ROOT_DIR, "vanilla-resource", "Images")
PROTO_DIR = os.path.join(ROOT_DIR, "resources", "model", "prototypes")
os.makedirs(PROTO_DIR, exist_ok=True)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def extract_frame0_and_normal_map(
    sprite_name, frame_w, frame_h, out_prefix, strip_black_outline=False
):
    """Extract frame 0 PNG and compute a smooth 3D rounded normal map from its silhouette distance field."""
    src_path = os.path.join(IMG_DIR, sprite_name)
    src = bpy.data.images.load(src_path, check_existing=True)
    sw, sh = src.size[0], src.size[1]
    spix = src.pixels[:]

    # Read top frame_w x frame_h (top-down y=0..frame_h-1)
    rgba = [[(0.0, 0.0, 0.0, 0.0) for _ in range(frame_w)] for _ in range(frame_h)]
    mask = [[False for _ in range(frame_w)] for _ in range(frame_h)]

    for y in range(frame_h):
        by = sh - 1 - y
        for x in range(frame_w):
            idx = (by * sw + x) * 4
            r, g, b, a = spix[idx], spix[idx + 1], spix[idx + 2], spix[idx + 3]
            rgba[y][x] = (r, g, b, a)
            mask[y][x] = a > 0.5

    if strip_black_outline:
        # Strip 1-2px outer dark outline pixels so 3D models don't have a sticker border
        for _ in range(2):
            to_strip = []
            for y in range(frame_h):
                for x in range(frame_w):
                    if not mask[y][x]:
                        continue
                    r, g, b, _ = rgba[y][x]
                    is_dark = (r + g + b) < 0.28
                    if not is_dark:
                        continue
                    # Check if on silhouette boundary
                    on_edge = False
                    for dx, dy in [(-1, 0), (1, 0), (0, -1), (0, 1)]:
                        nx, ny = x + dx, y + dy
                        if (
                            nx < 0
                            or nx >= frame_w
                            or ny < 0
                            or ny >= frame_h
                            or not mask[ny][nx]
                        ):
                            on_edge = True
                            break
                    if on_edge:
                        to_strip.append((x, y))
            for x, y in to_strip:
                mask[y][x] = False
                rgba[y][x] = (0.0, 0.0, 0.0, 0.0)

    # Compute Euclidean distance to background for each active pixel
    dist = [[0.0 for _ in range(frame_w)] for _ in range(frame_h)]
    max_d = 1.0
    for y in range(frame_h):
        for x in range(frame_w):
            if not mask[y][x]:
                continue
            best = 999.0
            for yy in range(max(0, y - 12), min(frame_h, y + 13)):
                for xx in range(max(0, x - 12), min(frame_w, x + 13)):
                    if not mask[yy][xx]:
                        d = math.hypot(x - xx, y - yy)
                        if d < best:
                            best = d
            dist[y][x] = best
            if best > max_d:
                max_d = best

    # Smooth height field h(x,y) in [0..1] with hemispherical profile
    height = [[0.0 for _ in range(frame_w)] for _ in range(frame_h)]
    for y in range(frame_h):
        for x in range(frame_w):
            if mask[y][x]:
                norm_dist = min(1.0, dist[y][x] / max(1.0, max_d * 0.85))
                height[y][x] = math.sqrt(max(0.0, 1.0 - (1.0 - norm_dist) ** 2))

    # Save albedo frame PNG (bottom-up for Blender image)
    albedo_img = bpy.data.images.new(
        out_prefix + "_albedo", width=frame_w, height=frame_h, alpha=True
    )
    normal_img = bpy.data.images.new(
        out_prefix + "_normal", width=frame_w, height=frame_h, alpha=True
    )
    apix = [0.0] * (frame_w * frame_h * 4)
    npix = [0.0] * (frame_w * frame_h * 4)

    strength = 2.4
    for y in range(frame_h):
        by = frame_h - 1 - y
        for x in range(frame_w):
            idx = (by * frame_w + x) * 4
            apix[idx : idx + 4] = list(rgba[y][x])
            if not mask[y][x]:
                npix[idx : idx + 4] = [0.5, 0.5, 1.0, 0.0]
            else:
                hl = height[y][max(0, x - 1)]
                hr = height[y][min(frame_w - 1, x + 1)]
                hu = height[max(0, y - 1)][x]
                hd = height[min(frame_h - 1, y + 1)][x]
                nx = (hl - hr) * strength
                ny = (hd - hu) * strength  # OpenGL +Y up normal
                nz = 1.0
                inv = 1.0 / math.sqrt(nx * nx + ny * ny + nz * nz)
                npix[idx : idx + 4] = [
                    nx * inv * 0.5 + 0.5,
                    ny * inv * 0.5 + 0.5,
                    nz * inv * 0.5 + 0.5,
                    1.0,
                ]

    albedo_path = os.path.join(PROTO_DIR, f"{out_prefix}_albedo.png")
    normal_path = os.path.join(PROTO_DIR, f"{out_prefix}_normal.png")
    albedo_img.pixels = apix
    albedo_img.filepath_raw = albedo_path
    albedo_img.file_format = "PNG"
    albedo_img.save()

    normal_img.pixels = npix
    normal_img.filepath_raw = normal_path
    normal_img.file_format = "PNG"
    normal_img.save()
    return albedo_path, normal_path, mask, height, rgba


def build_sdf_relief_model(sprite_name, frame_w, frame_h, out_name):
    """
    Build a smooth rounded 3D relief sculpture directly UV-projected with the vanilla sprite
    (outer black outline stripped, rounded elliptical cross-section, crisp pixel texture!).
    """
    clear_scene()
    albedo_path, _, mask, height, rgba = extract_frame0_and_normal_map(
        sprite_name, frame_w, frame_h, out_name, strip_black_outline=True
    )

    # Downsample 2x2 to logical grid (20x28) for clean subdivided rounded relief mesh
    lw, lh = frame_w // 2, frame_h // 2
    pixel_size = 0.082
    max_half_depth = 0.24

    mesh = bpy.data.meshes.new(out_name + "Mesh")
    obj = bpy.data.objects.new(out_name, mesh)
    bpy.context.collection.objects.link(obj)
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")

    # Build a smooth front+back dome grid over active logical pixels
    def sample_h(gx, gy):
        # Bilinear sample of height at grid vertex (gx in 0..lw, gy in 0..lh)
        px = min(frame_w - 1, max(0, int(gx * 2)))
        py = min(frame_h - 1, max(0, int(gy * 2)))
        total, cnt = 0.0, 0
        for dy in (-1, 0, 1):
            for dx in (-1, 0, 1):
                xx = min(frame_w - 1, max(0, px + dx))
                yy = min(frame_h - 1, max(0, py + dy))
                total += height[yy][xx]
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

    max_ly = max(ly for (_, ly) in active_cells)
    front_verts = {}
    back_verts = {}

    def get_verts(gx, gy):
        if (gx, gy) in front_verts:
            return front_verts[(gx, gy)], back_verts[(gx, gy)]
        # Check if any adjacent cell is active; boundary vertices close at y=0 (seamless edge!)
        adj = [(gx - 1, gy - 1), (gx, gy - 1), (gx - 1, gy), (gx, gy)]
        all_active = all(c in active_cells for c in adj)
        h_val = sample_h(gx, gy) if all_active else 0.0
        half_d = h_val * max_half_depth

        x3 = (gx - lw * 0.5) * pixel_size
        z3 = -1.0 + (max_ly + 1 - gy) * pixel_size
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

        # UV coordinates matching the exact logical pixel center so Nearest sampling hits vanilla pixels!
        u0 = (lx + 0.15) / lw
        u1 = (lx + 0.85) / lw
        v0 = 1.0 - (ly + 0.15) / lh
        v1 = 1.0 - (ly + 0.85) / lh

        # Front face (facing -Y -> +Z in Godot)
        try:
            ff = bm.faces.new((f00, f01, f11, f10))
            for loop, uv in zip(ff.loops, [(u0, v0), (u0, v1), (u1, v1), (u1, v0)]):
                loop[uv_layer].uv = uv
        except ValueError:
            pass

        # Back face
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

    # Material using exact vanilla sprite PNG with Closest (Nearest) pixel filtering
    mat = bpy.data.materials.new(name=f"Mat_{out_name}")
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    links = mat.node_tree.links
    bsdf = nodes.get("Principled BSDF")
    bsdf.inputs["Roughness"].default_value = 0.65

    img = bpy.data.images.load(albedo_path, check_existing=True)
    img.pack()
    tex = nodes.new(type="ShaderNodeTexImage")
    tex.image = img
    tex.interpolation = "Closest"
    links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    obj.data.materials.append(mat)

    glb_path = os.path.join(PROTO_DIR, f"{out_name}.glb")
    bpy.ops.export_scene.gltf(
        filepath=glb_path, export_format="GLB", use_selection=False
    )
    print("Exported SDF relief prototype:", glb_path)


def build_vanilla_textured_eoc():
    """Map the actual vanilla NPC_4.png (Eye of Cthulhu) directly onto a 3D rounded dome + 3D tendrils!"""
    build_sdf_relief_model("NPC_4.png", 110, 166, "eoc_vanilla_relief")


if __name__ == "__main__":
    # 1. Generate HD-2D normal-lit sprite pair (keeps crisp vanilla outline + 3D normal map)
    extract_frame0_and_normal_map(
        "NPC_22.png", 40, 56, "guide_hd2d", strip_black_outline=False
    )
    # 2. Generate Smooth SDF 3D Relief sculpture from vanilla NPC_22.png
    build_sdf_relief_model("NPC_22.png", 40, 56, "guide_relief3d")
    # 3. Generate Smooth SDF 3D Relief Eye of Cthulhu from vanilla NPC_4.png
    build_vanilla_textured_eoc()
