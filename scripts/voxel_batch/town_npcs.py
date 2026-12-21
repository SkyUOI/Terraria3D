"""blender -b --python-exit-code 1 -P scripts/voxel_batch/town_npcs.py

Build articulated 3D Town NPCs matching Astra's sculpt_town.py 2x2 voxel grid,
joint pivots (Face, Headgear, Tunic, ArmL/R, LegL/R), and Terraria pixel-art style.
Batch 1: ArmsDealer, Dryad, Demolitionist, GoblinTinkerer, Clothier, DyeTrader.
"""

import json
import math
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
OUT = ROOT / ".godot/town-npcs-study"

# (name, frames, skin, shadow, eye, white, outline, eye_y, features)
NPCS = [
    ("ArmsDealer", 25, "8d6b59", "6d4e47", "284237", "f7f7f7", "2f211e", 10, {"hat": False, "beard": False}),
    ("Dryad", 21, "ef845a", "d65a31", "4b0884", "f7f7f7", "37170c", 10, {"long_hair": True}),
    ("Demolitionist", 25, "ef845a", "d65a31", "09417f", "f7f7f7", "37170c", 12, {"helmet": True, "beard": "e35d1a", "beard_dark": "a63e0d", "dwarf": True}),
    ("GoblinTinkerer", 25, "528a95", "4a7984", "524131", "efe37b", "18232a", 10, {"ears": True, "goggles": True}),
    ("Clothier", 23, "e0ac97", "b88572", "1d3db3", "f7f7f7", "402d25", 10, {"hat": True, "beard": "b0b0ca", "beard_dark": "878798"}),
    ("DyeTrader", 25, "c16949", "a54326", "1b766e", "f7f7f7", "351209", 10, {"turban": True, "beard": "2a1410", "beard_dark": "180907"}),
]

BATCH2 = [
    ("Wizard", 23, "ef845a", "d65a31", "524030", "f7f7f7", "481e10", 10, {"hat": True, "beard": "e6e6f0", "beard_dark": "b0b0ca"}),
    ("Mechanic", 23, "ef845a", "d65a31", "028bda", "f7f7f7", "481e10", 10, {"ponytail": ("c52f03", "8e1e00")}),
    ("Steampunker", 23, "ed9676", "c97455", "4b8484", "f7f7f7", "542d21", 10, {"hat": True, "goggles": True}),
    ("BestiaryGirl", 23, "7a4e42", "562823", "21100f", "f7f7f7", "350911", 10, {"fox_ears": ("c44820", "7a220c"), "ponytail": ("9e2618", "68140a")}),
    ("Golfer", 25, "7a4e42", "562823", "382318", "f7f7f7", "25130b", 10, {"hat": True}),
    ("Cyborg", 26, "609096", "3c595e", "00ffff", "087070", "041b1a", 10, {"helmet": True}),
    ("PartyGirl", 23, "ef8474", "c96254", "7a134f", "f7f7f7", "471a16", 10, {"ponytail": ("be1e79", "7a134f")}),
    ("WitchDoctor", 26, "85522b", "5c3518", "c53c27", "e8d8a0", "3d1a0a", 10, {"hat": True, "mask": True}),
]

BATCH3 = [
    ("Pirate", 26, "a86e26", "7a4e1a", "4d1414", "f7f7f7", "4f3210", 11, {"hat": True, "beard": "b0b0ca", "beard_dark": "7a7a8e"}),
    ("Stylist", 23, "f4a06f", "d17b4e", "06604e", "f1f1f1", "541e0c", 10, {"ponytail": ("be1e79", "7a134f")}),
    ("Truffle", 23, "d2c7aa", "968f6e", "5f62d7", "dcecf3", "615c43", 10, {"hat": True}),
    ("Painter", 25, "f5a485", "d17b5e", "524030", "f7f7f7", "481e10", 10, {"hat": True}),
    ("Princess", 23, "ffd7ac", "e0a97e", "2b6447", "f7f7f7", "5c174f", 11, {"hat": True, "ponytail": ("e6afb1", "b14f6d")}),
    ("SantaClaus", 25, "edbfad", "c99582", "0258ce", "f7f7f7", "443027", 10, {"hat": True, "beard": "f4f4f8", "beard_dark": "c8c8d8"}),
    ("SkeletonMerchant", 26, "d2d2ad", "9b9b71", "b51115", "420b0c", "3b3726", 11, {"hat": True}),
    ("Angler", 23, "eca182", "c8856a", "342d2a", "f7f7f7", "401f18", 12, {"hat": True, "dwarf": True}),
    ("TaxCollector", 25, "e2aba0", "b88076", "713b32", "f7f7f7", "4b2b25", 11, {"hat": True, "beard": "9f9fb4", "beard_dark": "696979"}),
    ("TravellingMerchant", 26, "de9e7b", "b87a58", "363682", "f7f7f7", "4d2518", 10, {"hat": True}),
    ("OldMan", 21, "cda9ac", "a07e82", "be1f1f", "e6d0d2", "3f3031", 11, {"beard": "c0c0dc", "beard_dark": "62626a"}),
    ("Tavernkeep", 25, "f4c097", "c99570", "481e10", "f7f7f7", "6d3321", 10, {"beard": "927c62", "beard_dark": "6d3321"}),
]

BATCHES = {1: NPCS, 2: BATCH2, 3: BATCH3}

SHEET_OVERRIDES = {
    "SantaClaus": "TownNPCs/Santa_Default.png",
    "TravellingMerchant": "NPC_368.png",
}


def load_frame_grid(name, frames):
    """Sample frame 0 on the 2x2 logical pixel grid, normalized so feet sit at y=26 and body center at cx."""
    from PIL import Image

    rel = SHEET_OVERRIDES.get(name, f"TownNPCs/{name}_Default.png")
    p = ROOT / "vanilla-resource/Images" / rel
    with Image.open(p) as im:
        im = im.convert("RGBA")
        fh = im.height // frames
        f0 = im.crop((0, 0, im.width, fh))
        q = f0.resize((f0.width // 2, f0.height // 2), 0)
    bbox = q.getbbox()
    dy = 26 - (bbox[3] - 1)
    # Body centerline from torso rows (y=15..22 in normalized coordinates).
    xs = []
    for ty in range(15, 23):
        sy = ty - dy
        if 0 <= sy < q.height:
            row_xs = [x for x in range(q.width) if q.getpixel((x, sy))[3] > 128]
            if row_xs:
                # Ignore Demolitionist's floating rear lantern beyond torso width.
                if name == "Demolitionist":
                    row_xs = [x for x in row_xs if x < 19]
                xs.append((min(row_xs) + max(row_xs)) / 2.0)
    cx = round(sum(xs) / len(xs)) if xs else q.width // 2
    grid = {}
    for sy in range(q.height):
        ty = sy + dy
        for sx in range(q.width):
            px = q.getpixel((sx, sy))
            if px[3] > 128:
                if name == "Demolitionist" and sx >= 19:
                    continue
                grid[(sx - cx, ty)] = "%02x%02x%02x" % px[:3]
    return grid


def _hex_to_linear(rig, h):
    r, g, b = int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16)
    return (rig.linear(r / 255.0), rig.linear(g / 255.0), rig.linear(b / 255.0), 1.0)


def _darken(h, factor=0.78):
    r = max(0, min(255, round(int(h[0:2], 16) * factor)))
    g = max(0, min(255, round(int(h[2:4], 16) * factor)))
    b = max(0, min(255, round(int(h[4:6], 16) * factor)))
    return f"{r:02x}{g:02x}{b:02x}"


def _sample_row_colors(grid, y, default_col):
    cols = [grid[(x, y)] for x in sorted({k[0] for k in grid if k[1] == y})]
    if len(cols) >= 3:
        # Strip leftmost/rightmost 2D dark outline pixels so they don't stripe the 3D chest/hair/legs.
        cols = cols[1:-1]
    if not cols:
        return [default_col] * 4
    n = len(cols)
    return [cols[min(n - 1, round(i * (n - 1) / 3))] for i in range(4)]


def build_npc(rig, spec):
    import bpy

    name, frames, skin, shadow, eye, white, outline, eye_y, feat = spec
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete()
    for mesh in list(bpy.data.meshes):
        if mesh.users == 0:
            bpy.data.meshes.remove(mesh)
    rig.variant = "detailTown"
    rig.OUT = OUT
    rig.cells.clear()

    grid = load_frame_grid(name, frames)
    palette_map = {}

    def col_key(h):
        if h not in palette_map:
            k = f"c{len(palette_map)}"
            palette_map[h] = k
            rig.colors[k] = _hex_to_linear(rig, h)
        return palette_map[h]

    rig.colors = {}

    def put(x, y, z, h):
        if isinstance(h, tuple):
            rig.cells[x, 26 - y, z] = tuple(col_key(c) for c in h)
        else:
            rig.cells[x, 26 - y, z] = col_key(h)

    def band(y, width, back, front, color_fn, cut=1):
        for x in range(-width, width + 1):
            trim = max(0, abs(x) - width + cut)
            for z in range(back + trim, front + 1 - trim):
                c = color_fn(x, z) if callable(color_fn) else color_fn
                put(x, y, z, c)

    y_off = eye_y - 10  # 0 for normal, +2 for dwarf Demolitionist
    pivot_head = (0, 12 - y_off, 0)

    # 1. Bilateral Face (Astra's exact sculpt_town.py head geometry)
    y_end = 15 + y_off if not feat.get("beard") else 14 + y_off
    for ry in range(9, min(15, y_end - y_off)):
        y = ry + y_off
        reaches = {
            9: [2, 2, 2, 1],
            10: [3, 3, 1, 0],
            11: [3, 3, 1, 0],
            12: [3, 3, 2, 1],
            13: [3, 3, 2, 1],
            14: [2, 1],
        }[ry]
        for x in range(1 - len(reaches), len(reaches)):
            a = abs(x)
            c = shadow if ry == 9 or a == 3 else skin
            if ry == 13 and a >= 2:
                c = shadow
            if ry == 14:
                c = outline
            if ry in (10, 11) and a >= 2:
                c = eye if a == 2 else white
            for z in range(-2, reaches[a] + 1):
                put(x, y, z, c if z >= 0 else shadow)
    # Goblin pointed ears & brow
    if feat.get("ears"):
        for s in (-1, 1):
            for ex, ey, ez in [(4, 10, -1), (4, 11, -1), (5, 10, -1), (5, 10, -2), (5, 11, -2), (6, 10, -2)]:
                put(s * ex, ey, ez, skin if ex < 6 else shadow)
    rig.emit("Face", pivot_head)

    # 2. Hair / Hat / Turban / Helmet / Beard sampled directly from sprite's upper profile
    top_y = min(k[1] for k in grid)
    head_bottom = 13 + y_off
    # Extract dominant headgear/hair palette from top rows of the sprite
    for y in range(top_y, head_bottom):
        row_xs = sorted(x for x, yy in grid if yy == y)
        if not row_xs:
            continue
        # Sprite faces left: smallest x = front (+Z), largest x = back (-Z).
        # Map sprite x in [min_x .. max_x] to z in [+front .. -back].
        has_brim = bool(feat.get("hat") or feat.get("helmet") or feat.get("turban"))
        max_fz = 5 if has_brim else 4
        front_z = min(max_fz, max(2, -min(row_xs)))
        back_z = max(-5, min(-2, -max(row_xs)))
        # Keep face open on front rows (y >= 9 + y_off)
        if y >= 9 + y_off:
            # Sideburns & back of head behind face
            side_col = grid.get((row_xs[-1], y), outline)
            mid_col = grid.get((row_xs[len(row_xs) // 2], y), side_col)
            dark_col = _darken(side_col, 0.8)
            band(y, 4, max(-5, back_z), -3, lambda x, z, m=mid_col, d=dark_col: d if abs(x) % 2 else m, 0)
            for s in (-1, 1):
                z_max = 1 if y == 9 + y_off else 0
                for z in range(-3, z_max):
                    put(4 * s, y, z, side_col if z < -1 else mid_col)
            # Fringe / goggles / helmet rim across brow at y == 9 + y_off
            if y == 9 + y_off:
                brow_cols = _sample_row_colors(grid, y, mid_col)
                for x in range(-3, 4):
                    c_b = brow_cols[min(3, abs(x))]
                    put(x, y, 3, c_b)
                    if feat.get("goggles") and abs(x) in (1, 2):
                        put(x, y, 4, "334049")
                        put(x, y + 1, 4, "efe37b" if abs(x) == 2 else "334049")
        else:
            # Crown / Hat / Hair top (y < 9 + y_off)
            span_z = front_z - back_z
            width = min(5 if has_brim else 4, max(2, round(span_z * 0.5)))
            row_cols = _sample_row_colors(grid, y, outline)
            top_col = row_cols[1]
            mid_col = row_cols[2]
            edge_col = _darken(row_cols[0], 0.85)
            band(
                y,
                width,
                back_z,
                front_z,
                lambda x, z, e=edge_col, t=top_col, m=mid_col: (
                    e if abs(x) == width else t if (x + z) % 2 == 0 else m
                ),
                cut=2 if width >= 4 else 1,
            )
    # Dryad's signature long flowing green hair down her back
    if feat.get("long_hair"):
        hair_c = "427715"
        hair_hi = "549f3e"
        hair_lo = "2e570d"
        for y in range(13, 21):
            w = 3 if y < 18 else 2 if y < 20 else 1
            band(y, w, -5, -4, lambda x, z, y=y: hair_hi if (x + y) % 3 == 0 else hair_c if abs(x) < w else hair_lo, 0)
    # Ponytail (Mechanic, BestiaryGirl, PartyGirl)
    if feat.get("ponytail"):
        pc, pd = feat["ponytail"]
        for y, pw, pb, pf in [(8, 1, -6, -5), (9, 2, -7, -5), (10, 2, -7, -5), (11, 2, -7, -6), (12, 1, -7, -6), (13, 1, -7, -7)]:
            band(y, pw, pb, pf, lambda x, z, pc=pc, pd=pd, pw=pw: pd if abs(x) == pw and pw > 1 else pc, 0)
    # Fox ears (BestiaryGirl)
    if feat.get("fox_ears"):
        ec, ed = feat["fox_ears"]
        for s in (-1, 1):
            for ex, ey, ez in [(2, 5, 0), (3, 5, 0), (3, 4, 0), (3, 3, 0), (2, 4, 0)]:
                put(s * ex, ey, ez, ed if ey == 3 else ec)
    rig.emit("Headgear", pivot_head)
    # Demolitionist / Clothier / DyeTrader sculpted 3D beard (separate mesh like Merchant's Beard)
    if feat.get("beard"):
        bc = feat["beard"]
        bd = feat["beard_dark"]
        by0 = 13 + y_off
        for dy_b, bw, blo, bhi in [(0, 3, 1, 4), (1, 3, 3, 4), (2, 2, 3, 5), (3, 1, 3, 4)]:
            for x in range(-bw, bw + 1):
                for z in range(blo, bhi + 1):
                    put(x, by0 + dy_b, z, bd if abs(x) == bw else bc)
        rig.emit("Beard", pivot_head)

    # 3. Torso / Tunic (y = 14..20, pivot (0, 8, 0))
    torso_top = 14 + (1 if feat.get("dwarf") else 0)
    for y in range(torso_top, 21):
        rc = _sample_row_colors(grid, y, outline)
        for x in range(-3, 4):
            a = abs(x)
            if y == torso_top and a < 2:
                continue
            w = 3 if a <= 1 else 2 if a == 2 else 1
            for z in range(-w, w + 1):
                front_c = rc[a] if a < 4 else rc[3]
                side_c = rc[2] if z >= 0 else rc[3]
                back_c = _darken(rc[2], 0.85)
                put(x, y, z, (side_c, rc[1], back_c, front_c))
    rig.emit("Tunic", (0, 8, 0))

    # 4. Articulated Arms (ArmL, ArmR at pivot (5, 12, -2))
    arm_top = 13 + (1 if feat.get("dwarf") else 0)
    for y in range(arm_top, 21):
        rc = _sample_row_colors(grid, y, skin)
        # Lower rows of arm show skin hands
        is_hand = y >= 18
        c0 = shadow if is_hand else rc[0]
        c1 = skin if is_hand else rc[1]
        c2 = outline if y == 20 else (skin if is_hand else rc[2])
        line = [c0, c1, c2]
        for i, c in enumerate(line):
            trim = int(i == 2 or y == arm_top or y == 20)
            for z in range(-4 + trim, 1 - trim):
                edge = line[-1] if z == -4 else line[1] if z >= -2 else line[0]
                put(4 + i, y, z, (edge, c, line[0], c))
    rig.pair("Arm", (5, 12, -2))

    # 5. Articulated Legs (LegL, LegR at pivot (2, 5, 0))
    for y in range(21, 27):
        rc = _sample_row_colors(grid, y, outline)
        line = [rc[0], rc[1], rc[2]]
        for i, c in enumerate(line):
            trim = int(i != 1)
            for z in range(-2 - int(y >= 23) + trim, (3 if y < 24 else 4) - trim):
                shade = line[1] if z > 0 else line[0]
                put(i + 1, y, z, (shade, c, line[-1], c))
    rig.pair("Leg", (2, 5, 0))

    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT / f"{name}.blend"))
    bpy.ops.export_scene.gltf(filepath=str(OUT / f"{name}.glb"), export_format="GLB")
    print(f"Exported Town NPC 3D: {name}", flush=True)


def render_preview(specs, out_dir):
    """Render 3/4 party lineup (with Astra's Guide for scale/style reference) and front/side/back sheet in Godot offscreen."""
    import shutil

    guide_glb = ROOT / ".godot/town-study/Guide.glb"
    names = [s[0] for s in specs]
    if guide_glb.exists():
        shutil.copy(guide_glb, out_dir / "Guide_Ref.glb")
        names = ["Guide_Ref"] + names

    (out_dir / "project.godot").write_text('config_version=5\n[application]\nconfig/name="town-npcs-study"\n')
    (out_dir / "manifest.json").write_text(json.dumps(names))
    # Split wide batches (>8) into clean spacing so all characters fit comfortably in 1920x520
    (out_dir / "render_town_npcs.gd").write_text("""extends SceneTree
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
\tcam.size = 4.6 if names.size() <= 9 else 5.0
\tcam.position = Vector3(0, 1.05, 12.0)
\troot.add_child(cam)
\tvar env := Environment.new()
\tenv.background_mode = Environment.BG_COLOR
\tenv.background_color = Color("27344a")
\tenv.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
\tenv.ambient_light_color = Color.WHITE
\tenv.ambient_light_energy = 0.52
\tcam.environment = env
\tvar light := DirectionalLight3D.new()
\tlight.light_energy = 0.78
\tlight.rotation_degrees = Vector3(-38, -28, 0)
\troot.add_child(light)
\tvar groups := []
\tvar spacing := 1.15
\tvar x0: float = -spacing * (names.size() - 1) * 0.5
\tfor i in names.size():
\t\tvar doc := GLTFDocument.new()
\t\tvar state := GLTFState.new()
\t\tif doc.append_from_file("res://%s.glb" % names[i], state) != OK:
\t\t\tpush_error(names[i]); quit(1); return
\t\tvar g := Node3D.new()
\t\tg.position = Vector3(x0 + i * spacing, 0, 0)
\t\troot.add_child(g)
\t\tvar m := doc.generate_scene(state)
\t\tg.add_child(m)
\t\tfor node in _meshes(m):
\t\t\tfor s in node.mesh.get_surface_count():
\t\t\t\tvar mat = node.mesh.surface_get_material(s)
\t\t\t\tif mat:
\t\t\t\t\tmat.specular_mode = BaseMaterial3D.SPECULAR_DISABLED
\t\tgroups.append(g)
\tfor shot in [["party", 28.0], ["front", 0.0], ["side", 90.0], ["back", 180.0]]:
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
    import os

    env = dict(os.environ, T3_CAPTURE_SIZE="1920x480" if len(names) > 9 else "1600x520")
    subprocess.run(
        [
            "python3",
            str(ROOT / "scripts/godot_offscreen.py"),
            "--timeout",
            "60",
            str(ROOT / "specified_godot/bin/godot.linuxbsd.editor.x86_64.mono"),
            "--path",
            str(out_dir),
            "--script",
            "render_town_npcs.gd",
        ],
        env=env,
        check=True,
    )
    from PIL import Image

    imgs = [Image.open(out_dir / f"{k}.png") for k in ("front", "side", "back")]
    sheet = Image.new("RGBA", (imgs[0].width, imgs[0].height * 3))
    for idx, im in enumerate(imgs):
        sheet.paste(im, (0, idx * im.height))
    sheet.save(out_dir / "angles.png")
    print("Rendered party.png and angles.png in", out_dir, flush=True)


if __name__ == "__main__":
    batch = 1
    if "--batch" in sys.argv:
        batch = int(sys.argv[sys.argv.index("--batch") + 1])
    specs = BATCHES[batch]
    out_dir = OUT if batch == 1 else ROOT / f".godot/town-npcs-batch{batch}"
    out_dir.mkdir(parents=True, exist_ok=True)
    if "--render-only" in sys.argv:
        render_preview(specs, out_dir)
        raise SystemExit
    import sculpt_avatar as rig

    OUT = out_dir
    for spec in specs:
        build_npc(rig, spec)
