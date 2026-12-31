"""Build the dedicated Dungeon Guardian (NPC 68) 3D skull model.

Source art: ``vanilla-resource/Images/NPC_68.png`` (80x102, single frame).
The Guardian is Skeletron's bare skull (no hat, no hands), so this reproduces the
rounded volumetric relief language of the official Skeletron model while giving
the Guardian its own authentic NPC_68 texture, recessed eye sockets / nasal cavity /
jaw gaps, and a clean bone-only back instead of mirroring the face onto the rear.

Usage:
  blender -b --python-exit-code 1 -P scripts/build_dungeon_guardian.py
  blender -b --python-exit-code 1 -P scripts/build_dungeon_guardian.py -- --render-only
  specified_godot/bin/godot.linuxbsd.editor.x86_64.mono --headless \
      --script scripts/voxel_batch/pack_bosses.gd -- .godot/dungeon-guardian
"""

from __future__ import annotations

import json
import os
import subprocess
import sys
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
SRC = ROOT / "vanilla-resource" / "Images" / "NPC_68.png"
OUT = ROOT / ".godot" / "dungeon-guardian"

# NPC_68 is 80x102 source pixels. At 0.04 m/px it matches the billboard sprite's
# 3.20m x 4.08m world footprint while adding ~1.40m of real depth.
PIXEL_SIZE = 0.04
FRONT_DEPTH = 0.78
BACK_DEPTH = 0.62
CAVITY_DEPTH = 0.24
CAVITY_SOFTNESS = 7.0


def srgb_to_linear(channel: int) -> float:
    v = channel / 255.0
    return v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4


def smoothstep(edge0: float, edge1: float, x: np.ndarray) -> np.ndarray:
    t = np.clip((x - edge0) / max(1e-6, edge1 - edge0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def nearest_distances(targets: np.ndarray, sources: np.ndarray) -> np.ndarray:
    """Euclidean distance from each target (y, x) cell to its nearest source (y, x) cell."""
    if len(targets) == 0:
        return np.zeros(0, dtype=np.float32)
    if len(sources) == 0:
        return np.zeros(len(targets), dtype=np.float32)
    t = targets.astype(np.float32)
    s = sources.astype(np.float32)
    out = np.empty(len(t), dtype=np.float32)
    step = 256
    for start in range(0, len(t), step):
        chunk = t[start : start + step]
        d2 = ((chunk[:, None, :] - s[None, :, :]) ** 2).sum(axis=-1)
        out[start : start + step] = np.sqrt(d2.min(axis=1))
    return out


def dilate4(mask: np.ndarray) -> np.ndarray:
    out = mask.copy()
    out[1:, :] |= mask[:-1, :]
    out[:-1, :] |= mask[1:, :]
    out[:, 1:] |= mask[:, :-1]
    out[:, :-1] |= mask[:, 1:]
    return out


def box_blur3(field: np.ndarray) -> np.ndarray:
    padded = np.pad(field, 1, mode="constant")
    total = np.zeros_like(field)
    for dy in range(3):
        for dx in range(3):
            total += padded[dy : dy + field.shape[0], dx : dx + field.shape[1]]
    return total / 9.0


def compute_fields(
    arr: np.ndarray,
) -> tuple[np.ndarray, np.ndarray, np.ndarray, np.ndarray]:
    """Return per-pixel silhouette mask, base relief, front cavity depth and back relief."""
    mask = arr[..., 3] > 128.0
    outside_ring = (~mask) & dilate4(mask)
    ys, xs = np.nonzero(mask)
    d_edge = np.zeros(mask.shape, dtype=np.float32)
    d_edge[ys, xs] = nearest_distances(
        np.stack([ys, xs], axis=1), np.argwhere(outside_ring)
    )
    max_d = max(1.0, float(d_edge.max()))
    norm = np.clip(d_edge / max_d, 0.0, 1.0)
    base = np.sqrt(np.clip(1.0 - (1.0 - norm) ** 2, 0.0, 1.0)).astype(np.float32)
    base[~mask] = 0.0
    base = box_blur3(base)

    luma = arr[..., :3].mean(axis=-1)
    # Dark interior pixels are the eye sockets, nasal cavity, mouth gaps and tooth ink.
    # Keep the outer outline out of the carve mask so the silhouette stays intact.
    dark = mask & (luma < 92.0) & (d_edge >= 3.2)
    dark_ys, dark_xs = np.nonzero(dark)
    non_dark_ring = dark & dilate4(~dark)
    d_dark = np.zeros(mask.shape, dtype=np.float32)
    if len(dark_ys):
        d_dark[dark_ys, dark_xs] = nearest_distances(
            np.stack([dark_ys, dark_xs], axis=1), np.argwhere(non_dark_ring)
        )
    cavity = smoothstep(0.8, CAVITY_SOFTNESS, d_dark) * CAVITY_DEPTH
    cavity = box_blur3(cavity)
    cavity[~mask] = 0.0

    front = np.maximum(0.0, base * FRONT_DEPTH - cavity)
    front[~mask] = 0.0
    back = (base * BACK_DEPTH).astype(np.float32)
    back[~mask] = 0.0
    return mask, front, back, base


def sample_vertex_field(field: np.ndarray, gx: int, gy: int) -> float:
    """Bilinear sample of a per-pixel-center field at a grid-corner vertex."""
    h, w = field.shape
    total = 0.0
    for py in (gy - 1, gy):
        if py < 0 or py >= h:
            continue
        for px in (gx - 1, gx):
            if px < 0 or px >= w:
                continue
            total += float(field[py, px])
    return total * 0.25


def make_material(
    name: str, base_color: tuple[float, float, float], roughness: float, image=None
):
    import bpy

    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*base_color, 1.0)
    bsdf.inputs["Roughness"].default_value = roughness
    if "Specular IOR Level" in bsdf.inputs:
        bsdf.inputs["Specular IOR Level"].default_value = 0.25
    if image is not None:
        tex = mat.node_tree.nodes.new("ShaderNodeTexImage")
        tex.image = image
        tex.interpolation = "Closest"
        tex.extension = "EXTEND"
        mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    return mat


def build_model() -> None:
    import bmesh
    import bpy

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version = 0

    src_im = Image.open(SRC).convert("RGBA")
    arr = np.asarray(src_im, dtype=np.float32)
    h, w = arr.shape[:2]
    mask, front_field, back_field, _base = compute_fields(arr)
    print(
        f"NPC_68 {w}x{h}: opaque={int(mask.sum())} "
        f"max_front={float(front_field.max()):.3f}m max_back={float(back_field.max()):.3f}m"
    )

    image = bpy.data.images.load(str(SRC))
    image.name = "DungeonGuardian_NPC68_Tex"
    mat_front = make_material(
        "DungeonGuardian_Front_Mat", (1.0, 1.0, 1.0), 0.62, image=image
    )
    mat_back = make_material(
        "DungeonGuardian_Back_Mat",
        (srgb_to_linear(178), srgb_to_linear(178), srgb_to_linear(138)),
        0.78,
    )
    mat_rim = make_material(
        "DungeonGuardian_Rim_Mat",
        (srgb_to_linear(129), srgb_to_linear(129), srgb_to_linear(95)),
        0.82,
    )

    root = bpy.data.objects.new("DungeonGuardian", None)
    bpy.context.collection.objects.link(root)

    mesh = bpy.data.meshes.new("DungeonGuardianSkullMesh")
    obj = bpy.data.objects.new("DungeonGuardianSkull", mesh)
    bpy.context.collection.objects.link(obj)
    obj.parent = root
    for mat in (mat_front, mat_back, mat_rim):
        obj.data.materials.append(mat)

    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    front_verts: dict[tuple[int, int], bmesh.types.BMVert] = {}
    back_verts: dict[tuple[int, int], bmesh.types.BMVert] = {}

    def pos(gx: int, gy: int, depth: float) -> tuple[float, float, float]:
        # Blender +Z up, -Y front (becomes Godot +Z front after glTF Y-up conversion).
        return (
            (gx - w * 0.5) * PIXEL_SIZE,
            -depth,
            (h * 0.5 - gy) * PIXEL_SIZE,
        )

    def get_front(gx: int, gy: int):
        key = (gx, gy)
        if key not in front_verts:
            depth = sample_vertex_field(front_field, gx, gy)
            front_verts[key] = bm.verts.new(pos(gx, gy, depth))
        return front_verts[key]

    def get_back(gx: int, gy: int):
        key = (gx, gy)
        if key not in back_verts:
            depth = sample_vertex_field(back_field, gx, gy)
            back_verts[key] = bm.verts.new(pos(gx, gy, -depth))
        return back_verts[key]

    def uv_at(gx: int, gy: int) -> tuple[float, float]:
        return gx / w, 1.0 - gy / h

    def add_face(verts, uvs, material_index: int):
        try:
            f = bm.faces.new(verts)
        except ValueError:
            return
        f.material_index = material_index
        f.smooth = True
        for loop, uv in zip(f.loops, uvs):
            loop[uv_layer].uv = uv

    # Simplest safe orientation: build every quad, then recalc normals on the closed shell.
    for y in range(h):
        for x in range(w):
            if not mask[y, x]:
                continue
            c00, c10, c11, c01 = (x, y), (x + 1, y), (x + 1, y + 1), (x, y + 1)
            # Front shell (outward -Y after recalc).
            f_quad = [get_front(*c) for c in (c00, c10, c11, c01)]
            add_face(f_quad, [uv_at(*c) for c in (c00, c10, c11, c01)], 0)
            # Back shell (outward +Y after recalc).
            b_quad = [get_back(*c) for c in (c00, c10, c11, c01)]
            add_face(b_quad, [uv_at(*c) for c in (c00, c10, c11, c01)], 1)

            # Outer rim walls close the volume at every silhouette edge.
            if y == 0 or not mask[y - 1, x]:
                v = [get_front(*c00), get_front(*c10), get_back(*c10), get_back(*c00)]
                add_face(v, [uv_at(*c00), uv_at(*c10), uv_at(*c10), uv_at(*c00)], 2)
            if y == h - 1 or not mask[y + 1, x]:
                v = [get_front(*c01), get_front(*c11), get_back(*c11), get_back(*c01)]
                add_face(v, [uv_at(*c01), uv_at(*c11), uv_at(*c11), uv_at(*c01)], 2)
            if x == 0 or not mask[y, x - 1]:
                v = [get_front(*c00), get_front(*c01), get_back(*c01), get_back(*c00)]
                add_face(v, [uv_at(*c00), uv_at(*c01), uv_at(*c01), uv_at(*c00)], 2)
            if x == w - 1 or not mask[y, x + 1]:
                v = [get_front(*c10), get_front(*c11), get_back(*c11), get_back(*c10)]
                add_face(v, [uv_at(*c10), uv_at(*c11), uv_at(*c11), uv_at(*c10)], 2)

    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()

    obj["source_sprite"] = "NPC_68"
    obj["pixel_world_size"] = PIXEL_SIZE
    obj["front_depth_m"] = FRONT_DEPTH
    obj["back_depth_m"] = BACK_DEPTH
    obj["cavity_depth_m"] = CAVITY_DEPTH

    OUT.mkdir(parents=True, exist_ok=True)
    blend_path = OUT / "DungeonGuardian.blend"
    glb_path = OUT / "DungeonGuardian.glb"
    bpy.ops.wm.save_as_mainfile(filepath=str(blend_path))
    bpy.ops.export_scene.gltf(
        filepath=str(glb_path), export_format="GLB", export_materials="EXPORT"
    )
    (OUT / "manifest.json").write_text(json.dumps(["DungeonGuardian"], indent=2))
    print(f"Built Dungeon Guardian 3D -> {glb_path}")


RENDER_SCRIPT = """extends SceneTree
func _initialize():
\tdraw.call_deferred()
func _meshes(n):
\tvar out := []
\tif n is MeshInstance3D:
\t\tout.append(n)
\tfor c in n.get_children():
\t\tout.append_array(_meshes(c))
\treturn out
func draw():
\tvar resolution := OS.get_environment("T3_CAPTURE_SIZE")
\tif not resolution.is_empty():
\t\tvar dims := resolution.split("x")
\t\troot.borderless = true
\t\troot.size = Vector2i(int(dims[0]), int(dims[1]))
\t\tawait process_frame
\t\tawait process_frame
\tvar doc := GLTFDocument.new()
\tvar state := GLTFState.new()
\tif doc.append_from_file("res://DungeonGuardian.glb", state) != OK:
\t\tpush_error("Failed to load DungeonGuardian.glb")
\t\tquit(1)
\t\treturn
\tvar model := doc.generate_scene(state)
\troot.add_child(model)
\tfor node in _meshes(model):
\t\tfor s in node.mesh.get_surface_count():
\t\t\tvar mat = node.mesh.surface_get_material(s)
\t\t\tif mat is BaseMaterial3D:
\t\t\t\tmat.specular_mode = BaseMaterial3D.SPECULAR_DISABLED
\t\t\t\tmat.texture_filter = BaseMaterial3D.TEXTURE_FILTER_NEAREST
\tvar env := Environment.new()
\tenv.background_mode = Environment.BG_COLOR
\tenv.background_color = Color("1f2a3c")
\tenv.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
\tenv.ambient_light_color = Color(0.82, 0.86, 0.95)
\tenv.ambient_light_energy = 0.48
\tvar cam := Camera3D.new()
\tcam.projection = Camera3D.PROJECTION_ORTHOGONAL
\tcam.size = 5.8
\tcam.environment = env
\troot.add_child(cam)
\tvar key := DirectionalLight3D.new()
\tkey.light_energy = 1.25
\tkey.rotation_degrees = Vector3(-32, -34, 0)
\troot.add_child(key)
\tvar rim := DirectionalLight3D.new()
\trim.light_energy = 0.35
\trim.light_color = Color(0.72, 0.8, 1.0)
\trim.rotation_degrees = Vector3(-18, 150, 0)
\troot.add_child(rim)
\tvar shots := [
\t\t["front", Vector3(0, 0, 10)],
\t\t["three_quarter", Vector3(5.2, 1.8, 8.2)],
\t\t["side", Vector3(10, 0, 0)],
\t\t["back", Vector3(0, 0, -10)],
\t\t["rear_three_quarter", Vector3(-5.0, 1.4, -8.4)],
\t]
\tfor shot in shots:
\t\tcam.position = shot[1]
\t\tcam.look_at(Vector3.ZERO)
\t\tawait process_frame
\t\tawait RenderingServer.frame_post_draw
\t\tawait RenderingServer.frame_post_draw
\t\troot.get_texture().get_image().save_png("res://preview_%s.png" % shot[0])
\tquit(0)
"""


def render_preview() -> None:
    OUT.mkdir(parents=True, exist_ok=True)
    (OUT / "project.godot").write_text(
        'config_version=5\n[application]\nconfig/name="dungeon-guardian-preview"\n'
    )
    (OUT / "render_dungeon_guardian.gd").write_text(RENDER_SCRIPT)
    env = dict(os.environ, T3_CAPTURE_SIZE="900x900")
    subprocess.run(
        [
            "python3",
            str(ROOT / "scripts" / "godot_offscreen.py"),
            "--timeout",
            "60",
            str(ROOT / "specified_godot" / "bin" / "godot.linuxbsd.editor.x86_64.mono"),
            "--path",
            str(OUT),
            "--script",
            "render_dungeon_guardian.gd",
        ],
        env=env,
        check=True,
    )
    print("Rendered Dungeon Guardian previews in", OUT)


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    if "--render-only" in sys.argv:
        render_preview()
    else:
        build_model()
        render_preview()
