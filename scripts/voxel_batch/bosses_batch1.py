"""blender -b --python-exit-code 1 -P scripts/voxel_batch/bosses_batch1.py

Build Boss Batch 1 (6 core Pre-Hardmode & Mechanical Bosses, 10 models including Phase 2):
- BrainofCthulhu (Phase 1 & Phase 2)
- QueenBee
- EaterofWorldsHead
- Retinazer (Phase 1 & Phase 2)
- Spazmatism (Phase 1 & Phase 2)
- SkeletronPrime (Phase 1 & Phase 2)

Uses hollow-shell 3D volumetric voxel sculpting (spherical/ellipsoidal for brains/eyes/skulls,
longitudinal cylindrical for Queen Bee & Eater of Worlds) with authentic vanilla vertex colors.
"""

import json
import math
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
OUT = ROOT / ".godot/bosses-batch1"

# (name, npc_id, total_frames, frame_idx, max_dim, mode, voxel_scale)
BOSSES = [
    ("BrainofCthulhu", 266, 8, 0, 48, "tube", 0.11),
    ("BrainofCthulhu_P2", 266, 8, 4, 48, "tube", 0.11),
    ("QueenBee", 222, 12, 0, 44, "horiz", 0.11),
    ("EaterofWorldsHead", 13, 1, 0, 32, "tube", 0.10),
    ("EaterofWorldsBody", 14, 1, 0, 32, "tube", 0.10),
    ("EaterofWorldsTail", 15, 1, 0, 32, "tube", 0.10),
    ("Retinazer", 125, 6, 0, 46, "tube", 0.10),
    ("Retinazer_P2", 125, 6, 3, 46, "tube", 0.10),
    ("Spazmatism", 126, 6, 0, 46, "tube", 0.10),
    ("Spazmatism_P2", 126, 6, 3, 46, "jaw_eye", 0.10),
    ("SkeletronPrime", 127, 6, 0, 44, "skull", 0.11),
    ("SkeletronPrime_P2", 127, 6, 3, 44, "skull", 0.11),
]


def load_boss_frame(npc_id, total_frames, frame_idx, max_dim):
    from PIL import Image

    p = ROOT / f"vanilla-resource/Images/NPC_{npc_id}.png"
    with Image.open(p) as im:
        im = im.convert("RGBA")
        fh = im.height // total_frames
        f = im.crop((0, frame_idx * fh, im.width, (frame_idx + 1) * fh))
    bbox = f.getbbox()
    if bbox:
        f = f.crop(bbox)
    w, h = f.size
    # Nearest-neighbor downsample keeping crisp pixel palette
    scale = max(2, math.ceil(max(w, h) / max_dim))
    q = f.resize((max(8, w // scale), max(8, h // scale)), 0)
    return q


def _row_fill(row, a, b, idx):
    inner = [row[i] for i in range(a + 2, b - 1) if row[i][3] > 128]
    if not inner:
        inner = [row[i] for i in range(a + 1, b) if row[i][3] > 128]
    if not inner:
        return row[idx]
    t = (idx - a) / max(1, b - a)
    return inner[min(len(inner) - 1, max(0, round(t * (len(inner) - 1))))]


def build_boss(rig, spec):
    import bpy

    name, npc_id, total_frames, frame_idx, max_dim, mode, voxel_scale = spec
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete()
    for mesh in list(bpy.data.meshes):
        if mesh.users == 0:
            bpy.data.meshes.remove(mesh)

    q = load_boss_frame(npc_id, total_frames, frame_idx, max_dim)
    w, h = q.size
    cx, cy = w // 2, h // 2

    # Build 3D occupied voxel grid + color map using distance-to-edge hemispherical / cylindrical depth
    # (only keep boundary shell voxels so Blender export is super fast & lightweight!)
    occ = {}
    if mode == "horiz":
        # Side-view horizontal boss (Queen Bee): revolve each vertical column around longitudinal Z axis
        for sx in range(w):
            col_px = [q.getpixel((sx, sy)) for sy in range(h)]
            z = cx - sx
            for sy, c in enumerate(col_px):
                if c[3] <= 128:
                    continue
                a = b = sy
                while a > 0 and col_px[a - 1][3] > 128:
                    a -= 1
                while b < h - 1 and col_px[b + 1][3] > 128:
                    b += 1
                span = b - a + 1
                norm = (2 * sy - a - b) / max(1, span)
                rad = math.sqrt(max(0.0, 1.0 - norm * norm))
                depth = min(span, 22)
                half = max(1, round(rad * depth / 2.0))
                fill = _row_fill(col_px, a, b, sy)
                y = h - 1 - sy - cy
                for dx in range(-half, half + 1):
                    px_c = c if abs(dx) == half else fill
                    occ[(dx, y, z)] = px_c[:3]
    elif mode == "jaw_eye":
        # Spazmatism Phase 2: 3D spherical mechanical eyeball with slender red tendrils on top
        # and ONE hinged pair of curved spherical jaws (no overhanging side-flaps / double mouths).
        solid_counts = [
            sum(1 for x in range(w) if q.getpixel((x, y))[3] > 128) for y in range(h)
        ]
        max_solid = max(solid_counts)
        dome_y0 = next(
            y for y, cnt in enumerate(solid_counts) if cnt >= max_solid * 0.55
        )
        for y in range(h):
            row_px = [q.getpixel((x, y)) for x in range(w)]
            wy = h - 1 - y - cy
            if y < dome_y0:
                # Top red nerve tendrils: keep slender individual cylindrical tendrils
                for x, c in enumerate(row_px):
                    if c[3] <= 128:
                        continue
                    a = b = x
                    while a > 0 and row_px[a - 1][3] > 128:
                        a -= 1
                    while b < w - 1 and row_px[b + 1][3] > 128:
                        b += 1
                    span = b - a + 1
                    norm = (2 * x - a - b) / max(1, span)
                    half = max(
                        1, round(math.sqrt(max(0.0, 1.0 - norm * norm)) * span / 2.0)
                    )
                    wx = x - cx
                    for dz in range(-half, half + 1):
                        occ[(wx, wy, dz)] = c[:3]
                continue

            xs = [x for x in range(w) if row_px[x][3] > 128]
            if not xs:
                continue
            min_x, max_x = xs[0], xs[-1]
            rcx = (min_x + max_x) / 2.0
            outer_r = max(1.0, (max_x - min_x) / 2.0)
            has_gap = any(row_px[x][3] <= 128 for x in range(min_x, max_x + 1))
            for x in xs:
                c = row_px[x]
                a = b = x
                while a > 0 and row_px[a - 1][3] > 128:
                    a -= 1
                while b < w - 1 and row_px[b + 1][3] > 128:
                    b += 1
                fill = _row_fill(row_px, a, b, x)
                # Follow the unified spherical eyeball radius so jaws continue the sphere seamlessly
                norm = max(-1.0, min(1.0, (x - rcx) / outer_r))
                sphere_half = max(
                    1, round(math.sqrt(max(0.0, 1.0 - norm * norm)) * outer_r)
                )
                if has_gap:
                    # Teeth pointing inward near the gap stay sharp & slender; outer jaw follows sphere
                    dist_to_outer = min(x - min_x, max_x - x)
                    if dist_to_outer > 5:
                        half = min(sphere_half, max(1, (b - a + 1) // 2))
                    else:
                        half = sphere_half
                else:
                    half = sphere_half
                wx = x - cx
                for dz in range(-half, half + 1):
                    px_c = c if abs(dz) == half else fill
                    occ[(wx, wy, dz)] = px_c[:3]
    elif mode in ("tube", "skull"):
        # Full 360-degree round revolution around vertical Y axis (diameter = span).
        # For "skull" (Skeletron Prime), face/eyes stay strictly on the front surface (dz == half);
        # side & back cranium voxels use neutral metallic steel plating (never eye/socket pixels).
        for y in range(h):
            row_px = [q.getpixel((x, y)) for x in range(w)]
            wy = h - 1 - y - cy
            steel_px = [
                p
                for p in row_px
                if p[3] > 128
                and abs(p[0] - p[1]) < 22
                and abs(p[1] - p[2]) < 22
                and (p[0] + p[1] + p[2]) >= 270
            ]
            for x, c in enumerate(row_px):
                if c[3] <= 128:
                    continue
                a = b = x
                while a > 0 and row_px[a - 1][3] > 128:
                    a -= 1
                while b < w - 1 and row_px[b + 1][3] > 128:
                    b += 1
                span = b - a + 1
                norm = (2 * x - a - b) / max(1, span)
                rad = math.sqrt(max(0.0, 1.0 - norm * norm))
                half = max(1, round(rad * span / 2.0))
                if mode == "skull":
                    if steel_px:
                        t = (x - a) / max(1, b - a)
                        fill = steel_px[
                            min(
                                len(steel_px) - 1,
                                max(0, round(t * (len(steel_px) - 1))),
                            )
                        ]
                    else:
                        fill = (165, 170, 178, 255)
                else:
                    fill = _row_fill(row_px, a, b, x)
                wx = x - cx
                for dz in range(-half, half + 1):
                    px_c = c if dz == half else fill
                    occ[(wx, wy, dz)] = px_c[:3]
    else:
        # True full-spherical bosses (Brain of Cthulhu, Mechanical Twins eyeballs, Skeletron Prime skull):
        # full 3D spherical radius = width/2 so depth == width (no flattening from the side!).
        mask = [[q.getpixel((x, y))[3] > 128 for x in range(w)] for y in range(h)]
        dist = [[0.0] * w for _ in range(h)]
        max_d = 1.0
        for y in range(h):
            for x in range(w):
                if not mask[y][x]:
                    continue
                best = 999.0
                for yy in range(max(0, y - 24), min(h, y + 25)):
                    for xx in range(max(0, x - 24), min(w, x + 25)):
                        if not mask[yy][xx]:
                            d = math.hypot(x - xx, y - yy)
                            if d < best:
                                best = d
                dist[y][x] = best
                if best > max_d:
                    max_d = best

        # Full spherical half-depth matching actual body radius (~0.48 * width)
        max_half = max(10, round(w * 0.48))
        for y in range(h):
            row_px = [q.getpixel((x, y)) for x in range(w)]
            wy = h - 1 - y - cy
            for x in range(w):
                if not mask[y][x]:
                    continue
                c = row_px[x]
                a = b = x
                while a > 0 and mask[y][a - 1]:
                    a -= 1
                while b < w - 1 and mask[y][b + 1]:
                    b += 1
                fill = _row_fill(row_px, a, b, x)
                norm_dist = min(1.0, dist[y][x] / max(1.0, max_d * 0.92))
                half = max(
                    1,
                    round(math.sqrt(max(0.0, 1.0 - (1.0 - norm_dist) ** 2)) * max_half),
                )
                wx = x - cx
                for dz in range(-half, half + 1):
                    px_c = c if dz == half else fill
                    occ[(wx, wy, dz)] = px_c[:3]

    # Emit exposed faces directly into a Blender mesh with vertex colors
    import bmesh

    mesh = bpy.data.meshes.new(name)
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(rig.mat)
    bm = bmesh.new()
    clayer = bm.loops.layers.color.new("Color")

    DIRS = [
        ((1, 0, 0), [(1, 0, 0), (1, 1, 0), (1, 1, 1), (1, 0, 1)]),
        ((-1, 0, 0), [(0, 0, 1), (0, 1, 1), (0, 1, 0), (0, 0, 0)]),
        ((0, 1, 0), [(0, 1, 0), (0, 1, 1), (1, 1, 1), (1, 1, 0)]),
        ((0, -1, 0), [(0, 0, 1), (0, 0, 0), (1, 0, 0), (1, 0, 1)]),
        ((0, 0, 1), [(0, 0, 1), (1, 0, 1), (1, 1, 1), (0, 1, 1)]),
        ((0, 0, -1), [(1, 0, 0), (0, 0, 0), (0, 1, 0), (1, 1, 0)]),
    ]
    lin_cache = {}
    s = voxel_scale
    for (x, y, z), rgb in occ.items():
        if rgb not in lin_cache:
            lin_cache[rgb] = (
                rig.linear(rgb[0] / 255.0),
                rig.linear(rgb[1] / 255.0),
                rig.linear(rgb[2] / 255.0),
                1.0,
            )
        col = lin_cache[rgb]
        for (dx, dy, dz), corners in DIRS:
            if (x + dx, y + dy, z + dz) in occ:
                continue
            # Blender Z-up -> glTF Y-up: map (x, y, z) -> (x, -z, y)
            verts = [
                bm.verts.new(((x + cx0) * s, -(z + cz0) * s, (y + cy0) * s))
                for cx0, cy0, cz0 in corners
            ]
            face = bm.faces.new(verts)
            for loop in face.loops:
                loop[clayer] = col

    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bm.to_mesh(mesh)
    bm.free()

    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT / f"{name}.blend"))
    bpy.ops.export_scene.gltf(filepath=str(OUT / f"{name}.glb"), export_format="GLB")
    print(
        f"Exported Boss 3D: {name} ({len(occ)} voxels, {len(mesh.polygons)} quads)",
        flush=True,
    )


def render_preview():
    import os

    names = [s[0] for s in BOSSES]
    (OUT / "project.godot").write_text(
        'config_version=5\n[application]\nconfig/name="bosses-batch1"\n'
    )
    (OUT / "manifest.json").write_text(json.dumps(names))
    (OUT / "render_bosses.gd").write_text("""extends SceneTree
func _initialize():
\tdraw.call_deferred()
func draw():
\tvar resolution := OS.get_environment("T3_CAPTURE_SIZE")
\tif not resolution.is_empty():
\t\tvar dims := resolution.split("x")
\t\troot.borderless = true
\t\troot.size = Vector2i(int(dims[0]), int(dims[1]))
\t\tawait process_frame
\t\tawait process_frame
\tvar names = JSON.parse_string(FileAccess.get_file_as_string("res://manifest.json"))
\tvar cam := Camera3D.new()
\tcam.projection = Camera3D.PROJECTION_ORTHOGONAL
\tcam.size = 18.0
\tcam.position = Vector3(0, 0.0, 28.0)
\troot.add_child(cam)
\tvar env := Environment.new()
\tenv.background_mode = Environment.BG_COLOR
\tenv.background_color = Color("1f2a3c")
\tenv.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
\tenv.ambient_light_color = Color.WHITE
\tenv.ambient_light_energy = 0.55
\tcam.environment = env
\tvar light := DirectionalLight3D.new()
\tlight.light_energy = 0.8
\tlight.rotation_degrees = Vector3(-35, -28, 0)
\troot.add_child(light)
\tvar groups := []
\tfor i in names.size():
\t\tvar doc := GLTFDocument.new()
\t\tvar state := GLTFState.new()
\t\tif doc.append_from_file("res://%s.glb" % names[i], state) != OK:
\t\t\tpush_error(names[i]); quit(1); return
\t\tvar g := Node3D.new()
\t\tvar col: int = i % 6
\t\tvar row: int = int(i / 6)
\t\tg.position = Vector3((col - 2.5) * 5.2, (0.5 - row) * 6.8, 0)
\t\troot.add_child(g)
\t\tvar m := doc.generate_scene(state)
\t\tg.add_child(m)
\t\tfor node in _meshes(m):
\t\t\tfor s in node.mesh.get_surface_count():
\t\t\t\tvar mat = node.mesh.surface_get_material(s)
\t\t\t\tif mat:
\t\t\t\t\tmat.specular_mode = BaseMaterial3D.SPECULAR_DISABLED
\t\tgroups.append(g)
\tfor shot in [["party", 32.0], ["front", 0.0], ["side", 90.0], ["back", 180.0]]:
\t\tfor g in groups:
\t\t\tg.rotation_degrees = Vector3(0, shot[1], 0)
\t\tawait process_frame
\t\tawait RenderingServer.frame_post_draw
\t\troot.get_texture().get_image().save_png("res://%s.png" % shot[0])
\tquit()
func _meshes(n):
\tvar out := []
\tif n is MeshInstance3D:
\t\tout.append(n)
\tfor c in n.get_children():
\t\tout.append_array(_meshes(c))
\treturn out
""")
    env = dict(os.environ, T3_CAPTURE_SIZE="1920x860")
    subprocess.run(
        [
            "python3",
            str(ROOT / "scripts/godot_offscreen.py"),
            "--timeout",
            "60",
            str(ROOT / "specified_godot/bin/godot.linuxbsd.editor.x86_64.mono"),
            "--path",
            str(OUT),
            "--script",
            "render_bosses.gd",
        ],
        env=env,
        check=True,
    )
    print("Rendered Boss Batch 1 party.png, front.png, side.png in", OUT, flush=True)


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    if "--render-only" in sys.argv:
        render_preview()
        raise SystemExit
    import sculpt_avatar as rig

    for spec in BOSSES:
        build_boss(rig, spec)
