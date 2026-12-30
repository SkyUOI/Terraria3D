"""blender -b --python-exit-code 1 -P scripts/voxel_batch/bosses_batch2.py

Build Boss Batch 2 (8 major Hardmode / Pre-Hardmode Bosses, 12 models):
- TheDestroyer (Head, Body, Tail)
- Plantera (Phase 1 & Phase 2)
- Golem & GolemHead
- DukeFishron
- QueenSlime
- EmpressOfLight
- LunaticCultist
- Deerclops

Uses 3D volumetric voxel sculpting with front-only face/eye protection on faced bosses,
360-degree circular revolution on worm segments / slimes / Plantera P1, single-jaw sculpting
on Plantera P2, and longitudinal horizontal revolution on Duke Fishron.
"""

import json
import math
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
OUT = ROOT / ".godot/bosses-batch2"

# (name, npc_id, cols, rows, col_idx, row_idx, max_dim, mode, voxel_scale, back_rgb)
BOSSES = [
    ("TheDestroyer", 134, 1, 1, 0, 0, 34, "tube", 0.11, None),
    ("TheDestroyerBody", 135, 1, 2, 0, 0, 34, "tube", 0.11, None),
    ("TheDestroyerTail", 136, 1, 1, 0, 0, 34, "tube", 0.11, None),
    ("Plantera", 262, 1, 8, 0, 0, 44, "tube", 0.10, None),
    ("Plantera_P2", 262, 1, 8, 0, 4, 44, "jaw_eye", 0.10, None),
    ("Golem", 245, 1, 7, 0, 0, 48, "front_body", 0.10, (132, 82, 46)),
    ("GolemHead", 246, 1, 6, 0, 0, 38, "front_golem_head", 0.10, (132, 74, 34)),
    ("DukeFishron", 370, 1, 8, 0, 0, 48, "horiz", 0.10, None),
    ("QueenSlime", 657, 2, 16, 0, 0, 44, "queen_slime", 0.10, None),
    ("EmpressOfLight", 636, 1, 2, 0, 0, 48, "front_wings", 0.10, (225, 195, 220)),
    ("LunaticCultist", 439, 1, 16, 0, 0, 38, "front_body", 0.10, (36, 56, 118)),
    ("Deerclops", 668, 5, 5, 0, 0, 48, "front_body", 0.10, (172, 166, 160)),
]


def load_boss_frame(npc_id, cols, rows, col_idx, row_idx, max_dim):
    from PIL import Image

    p = ROOT / f"vanilla-resource/Images/NPC_{npc_id}.png"
    with Image.open(p) as im:
        im = im.convert("RGBA")
        fw = im.width // cols
        fh = im.height // rows
        f = im.crop(
            (col_idx * fw, row_idx * fh, (col_idx + 1) * fw, (row_idx + 1) * fh)
        )
    bbox = f.getbbox()
    if bbox:
        f = f.crop(bbox)
    w, h = f.size
    scale = max(1, math.ceil(max(w, h) / max_dim))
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


def _closest_neutral_fill(row_px, a, b, back_rgb):
    """Pick a row color close to back_rgb so eyes/mouths never bleed onto sides/back."""
    br, bg, bb = back_rgb
    cands = [
        p
        for p in row_px[a : b + 1]
        if p[3] > 128 and (abs(p[0] - br) + abs(p[1] - bg) + abs(p[2] - bb)) < 150
    ]
    if cands:
        return cands[len(cands) // 2]
    return (br, bg, bb, 255)


def build_boss(rig, spec):
    import bmesh
    import bpy

    name, npc_id, cols, rows, col_idx, row_idx, max_dim, mode, voxel_scale, back_rgb = (
        spec
    )
    if mode == "queen_slime":
        sys.path.insert(0, str(Path(__file__).resolve().parent))
        from slimes_unified import build_unified_slime

        slime_rig, vox, y_off = build_unified_slime("QueenSlime")
        slime_rig.export_blender(OUT, voxel_size=vox, save_blend=True, y_offset_m=y_off)
        print(f"Exported Boss 3D (unified slime): {name}", flush=True)
        return
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete()
    for mesh in list(bpy.data.meshes):
        if mesh.users == 0:
            bpy.data.meshes.remove(mesh)

    q = load_boss_frame(npc_id, cols, rows, col_idx, row_idx, max_dim)
    w, h = q.size
    cx, cy = w // 2, h // 2
    occ = {}

    if mode == "horiz":
        # Side-view horizontal boss (Duke Fishron): revolve vertical columns around longitudinal Z axis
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
                depth = min(span, 24)
                half = max(1, round(rad * depth / 2.0))
                fill = _row_fill(col_px, a, b, sy)
                y = h - 1 - sy - cy
                for dx in range(-half, half + 1):
                    px_c = c if abs(dx) == half else fill
                    occ[(dx, y, z)] = px_c[:3]
    elif mode == "jaw_eye":
        # Plantera Phase 2: round bulb + single gaping toothed mouth (no overhanging double-mouth)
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
                norm = max(-1.0, min(1.0, (x - rcx) / outer_r))
                sphere_half = max(
                    1, round(math.sqrt(max(0.0, 1.0 - norm * norm)) * outer_r)
                )
                if has_gap and min(x - min_x, max_x - x) > 5:
                    half = min(sphere_half, max(1, (b - a + 1) // 2))
                else:
                    half = sphere_half
                wx = x - cx
                for dz in range(-half, half + 1):
                    px_c = c if abs(dz) == half else fill
                    occ[(wx, wy, dz)] = px_c[:3]
    elif mode == "queen_slime":
        # Queen Slime (NPC_657): vanilla sprite uses alpha=127 & RGB shader channels.
        # Map shader channels to authentic Hallowed pink/magenta crystal slime + golden crown on top.
        for y in range(h):
            row_px = [q.getpixel((x, y)) for x in range(w)]
            wy = h - 1 - y - cy
            xs = [x for x in range(w) if row_px[x][3] > 32]
            if not xs:
                continue
            a, b = xs[0], xs[-1]
            span = b - a + 1
            for x in xs:
                r0, g0, b0, a0 = row_px[x]
                norm = (2 * x - a - b) / max(1, span)
                rad = math.sqrt(max(0.0, 1.0 - norm * norm))
                half = max(1, round(rad * span / 2.0))
                # Remap vanilla Queen Slime shader mask to Hallowed crystal magenta/pink palette
                if r0 > 155 and g0 < 90:
                    rgb = (255, 210, 255)  # glossy crystal highlight
                elif g0 >= r0 and g0 > 65:
                    rgb = (232, 134, 246)  # translucent pink-lavender crystal gel
                elif r0 > 110 and g0 > 55:
                    rgb = (188, 86, 220)  # deep magenta-violet rim
                else:
                    rgb = (108, 42, 148)  # dark purple outline
                fill = (214, 112, 234)
                wx = x - cx
                for dz in range(-half, half + 1):
                    px_c = rgb if abs(dz) == half else fill
                    occ[(wx, wy, dz)] = px_c
        # Add Queen Slime's iconic golden crown on top of the dome
        crown_y0 = h - 1 - cy + 1
        gold = (242, 198, 48)
        gold_dark = (182, 134, 24)
        gem_pink = (255, 92, 210)
        for dy in range(5):
            for dx in range(-6, 7):
                for dz in range(-6, 7):
                    r = math.hypot(dx, dz)
                    if not (3.6 <= r <= 6.2):
                        continue
                    if dy >= 3:
                        ang = math.atan2(dz, dx)
                        if (
                            abs(((ang + math.pi) % (math.pi / 3.0)) - math.pi / 6.0)
                            > 0.24
                        ):
                            continue
                    c_out = (
                        gem_pink
                        if (dy == 1 and abs(dx) <= 1 and dz >= 4)
                        else (gold if dy >= 1 else gold_dark)
                    )
                    occ[(dx, crown_y0 + dy, dz)] = c_out
    elif mode in (
        "tube",
        "front_round",
        "front_body",
        "front_golem_head",
        "front_wings",
    ):
        # 360-degree revolution ("tube"/"front_round") or plump 3D sculpted torso/wings
        # with front-only face protection (dz == half) for faced bosses.
        for y in range(h):
            row_px = [q.getpixel((x, y)) for x in range(w)]
            wy = h - 1 - y - cy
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
                if mode in ("tube", "front_round"):
                    depth = span
                elif mode == "front_golem_head":
                    # Solid carved Lihzahrd stone head in center, crisp thin carved stone ear-fins on sides
                    if abs(x - cx) > w * 0.30:
                        depth = min(span, 4)
                    else:
                        depth = min(span, 18)
                elif mode == "front_wings":
                    # Center body plump, wide outer butterfly wings stay slender & crisp
                    dist_center = abs(x - cx)
                    if dist_center > w * 0.18:
                        depth = min(span, 4)
                    else:
                        depth = min(span, 14)
                else:
                    # Plump humanoid/idol body (Golem, Lunatic Cultist, Deerclops)
                    depth = min(span, max(12, round(w * 0.42)))
                half = max(1, round(rad * depth / 2.0))
                if back_rgb is not None:
                    fill = _closest_neutral_fill(row_px, a, b, back_rgb)
                else:
                    fill = _row_fill(row_px, a, b, x)
                wx = x - cx
                for dz in range(-half, half + 1):
                    if mode == "front_wings" and abs(x - cx) > w * 0.18:
                        # Prismatic wings show their vibrant pattern on both front and back
                        px_c = c
                    elif back_rgb is not None:
                        px_c = c if dz == half else fill
                    else:
                        px_c = c if dz == half else fill
                    occ[(wx, wy, dz)] = px_c[:3]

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
        f"Exported Boss Batch 2: {name} ({len(occ)} voxels, {len(mesh.polygons)} quads)",
        flush=True,
    )


def render_preview():
    import os

    names = [s[0] for s in BOSSES]
    (OUT / "project.godot").write_text(
        'config_version=5\n[application]\nconfig/name="bosses-batch2"\n'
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
\tcam.size = 18.5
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
\t\tg.position = Vector3((col - 2.5) * 5.6, (0.5 - row) * 7.0, 0)
\t\troot.add_child(g)
\t\tvar m := doc.generate_scene(state)
\t\tg.add_child(m)
\t\tfor node in _meshes(m):
\t\t\tfor s in node.mesh.get_surface_count():
\t\t\t\tvar mat: Material = node.mesh.surface_get_material(s)
\t\t\t\tif mat is BaseMaterial3D:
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
    print(
        "Rendered Boss Batch 2 party.png, front.png, side.png, back.png in",
        OUT,
        flush=True,
    )


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    if "--render-only" in sys.argv:
        render_preview()
        raise SystemExit
    import sculpt_avatar as rig

    for spec in BOSSES:
        build_boss(rig, spec)
