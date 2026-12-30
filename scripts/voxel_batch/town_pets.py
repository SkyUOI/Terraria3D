"""blender -b --python-exit-code 1 -P scripts/voxel_batch/town_pets.py

Build all 11 3D Town Pets (TownCat, TownDog, TownBunny) and Town Slimes (8 styles)
matching the 2x2 logical voxel grid and scale of Town NPCs (0.082m per logical voxel).
- Town Pets: horizontal-axis sculpted quadruped bodies (plump rounded torso/head, never flat cutouts).
- Town Slimes: full-round 360-degree gelatinous domes with their signature hats/accessories.
"""

import json
import math
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
OUT = ROOT / ".godot/town-pets-study"

# (name, npc_id, frames, kind)
PETS = [
    ("TownCat", 637, 28, "pet"),
    ("TownDog", 638, 28, "pet"),
    ("TownBunny", 656, 27, "pet"),
    ("TownSlimeBlue", 670, 14, "slime"),
    ("TownSlimeGreen", 678, 14, "slime"),
    ("TownSlimeOld", 679, 14, "slime"),
    ("TownSlimePurple", 680, 14, "slime"),
    ("TownSlimeRainbow", 681, 14, "slime"),
    ("TownSlimeRed", 682, 14, "slime"),
    ("TownSlimeYellow", 683, 14, "slime"),
    ("TownSlimeCopper", 684, 14, "slime"),
]


def load_pet_frame(npc_id, frames):
    from PIL import Image

    p = ROOT / f"vanilla-resource/Images/NPC_{npc_id}.png"
    with Image.open(p) as im:
        im = im.convert("RGBA")
        fh = im.height // frames
        f0 = im.crop((0, 0, im.width, fh))
        q = f0.resize((f0.width // 2, f0.height // 2), 0)
    bbox = q.getbbox()
    return q.crop(bbox) if bbox else q


def _hex_to_linear(rig, h):
    r, g, b = int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16)
    return (rig.linear(r / 255.0), rig.linear(g / 255.0), rig.linear(b / 255.0), 1.0)


def _row_fill(row, a, b, idx):
    inner = [row[i] for i in range(a + 2, b - 1) if row[i][3] > 128]
    if not inner:
        inner = [row[i] for i in range(a + 1, b) if row[i][3] > 128]
    if not inner:
        return row[idx]
    t = (idx - a) / max(1, b - a)
    return inner[min(len(inner) - 1, max(0, round(t * (len(inner) - 1))))]


def build_pet_or_slime(rig, spec):
    import bpy

    name, npc_id, frames, kind = spec
    if kind == "slime":
        sys.path.insert(0, str(Path(__file__).resolve().parent))
        from slimes_unified import build_unified_slime

        slime_rig, vox, y_off = build_unified_slime(name)
        slime_rig.export_blender(OUT, voxel_size=vox, save_blend=True, y_offset_m=y_off)
        print(f"Exported Town Slime 3D (unified): {name}", flush=True)
        return
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete()
    for mesh in list(bpy.data.meshes):
        if mesh.users == 0:
            bpy.data.meshes.remove(mesh)

    rig.variant = "detailTown"
    rig.OUT = OUT
    rig.cells.clear()
    rig.colors = {}
    palette_map = {}

    def col_key(rgba):
        h = "%02x%02x%02x" % rgba[:3]
        if h not in palette_map:
            k = f"c{len(palette_map)}"
            palette_map[h] = k
            rig.colors[k] = _hex_to_linear(rig, h)
        return palette_map[h]

    q = load_pet_frame(npc_id, frames)
    w, h = q.size
    cx = w // 2

    if kind == "pet":
        # Side-profile quadrupeds: sprite x runs front(-x) to back(+x) -> map to +Z (front) .. -Z (back).
        # Revolve each vertical column around the longitudinal Z axis so the body/head is plump & cylindrical!
        for sx in range(w):
            col_px = [q.getpixel((sx, sy)) for sy in range(h)]
            z = cx - sx  # left of sprite = +Z forward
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
                depth = min(span, 8)
                half = max(1, round(rad * depth / 2.0))
                fill = _row_fill(col_px, a, b, sy)
                y = h - 1 - sy
                for dx in range(-half, half + 1):
                    px_c = c if abs(dx) == half else fill
                    rig.cells[dx, y, z] = col_key(px_c)
    else:
        # Town Slimes: full-round 360-degree gelatinous dome (revolve each horizontal row around Y axis).
        max_d = 14 if name == "TownSlimeCopper" else 18
        for sy in range(h):
            row_px = [q.getpixel((sx, sy)) for sx in range(w)]
            y = h - 1 - sy
            for sx, c in enumerate(row_px):
                if c[3] <= 128:
                    continue
                a = b = sx
                while a > 0 and row_px[a - 1][3] > 128:
                    a -= 1
                while b < w - 1 and row_px[b + 1][3] > 128:
                    b += 1
                span = b - a + 1
                norm = (2 * sx - a - b) / max(1, span)
                rad = math.sqrt(max(0.0, 1.0 - norm * norm))
                depth = min(span, max_d)
                half = max(1, round(rad * depth / 2.0))
                fill = _row_fill(row_px, a, b, sx)
                x = sx - cx
                for dz in range(-half, half + 1):
                    if dz == half:
                        px_c = c
                    else:
                        # Wrap color smoothly around back/sides without stamping face onto back
                        px_c = fill
                    rig.cells[x, y, dz] = col_key(px_c)

    # Keep only largest connected component if any stray 1px corner exists, or emit with bridge
    # Use rig.variant = "raw" so multi-part accessories (like Copper Slime's sword tip) never raise ValueError.
    rig.variant = "raw"
    rig.emit("Body", (0, 0, 0))

    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT / f"{name}.blend"))
    bpy.ops.export_scene.gltf(filepath=str(OUT / f"{name}.glb"), export_format="GLB")
    print(f"Exported Town Pet/Slime 3D: {name}", flush=True)


def render_preview():
    import os
    import shutil

    guide_glb = ROOT / ".godot/town-study/Guide.glb"
    names = [s[0] for s in PETS]
    if guide_glb.exists():
        shutil.copy(guide_glb, OUT / "Guide_Ref.glb")
        names = ["Guide_Ref"] + names

    (OUT / "project.godot").write_text(
        'config_version=5\n[application]\nconfig/name="town-pets-study"\n'
    )
    (OUT / "manifest.json").write_text(json.dumps(names))
    (OUT / "render_town_pets.gd").write_text("""extends SceneTree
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
\tcam.size = 4.8
\tcam.position = Vector3(0, 0.9, 12.0)
\troot.add_child(cam)
\tvar env := Environment.new()
\tenv.background_mode = Environment.BG_COLOR
\tenv.background_color = Color("27344a")
\tenv.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
\tenv.ambient_light_color = Color.WHITE
\tenv.ambient_light_energy = 0.55
\tcam.environment = env
\tvar light := DirectionalLight3D.new()
\tlight.light_energy = 0.78
\tlight.rotation_degrees = Vector3(-38, -28, 0)
\troot.add_child(light)
\tvar groups := []
\tvar spacing := 1.45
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
    env = dict(os.environ, T3_CAPTURE_SIZE="1920x480")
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
            "render_town_pets.gd",
        ],
        env=env,
        check=True,
    )
    from PIL import Image

    imgs = [Image.open(OUT / f"{k}.png") for k in ("front", "side", "back")]
    sheet = Image.new("RGBA", (imgs[0].width, imgs[0].height * 3))
    for idx, im in enumerate(imgs):
        sheet.paste(im, (0, idx * im.height))
    sheet.save(OUT / "angles.png")
    print("Rendered party.png and angles.png in", OUT, flush=True)


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    if "--render-only" in sys.argv:
        render_preview()
        raise SystemExit
    import sculpt_avatar as rig

    for spec in PETS:
        build_pet_or_slime(rig, spec)
