"""Master v2 High-Fidelity Volumetric 3D Sculptor for all 487 Terraria 1.4.8.5 enemies.

Usage:
  blender -b --python-exit-code 1 -P scripts/voxel_batch/enemies_v2_master.py
  .venv/bin/python scripts/voxel_batch/enemies_v2_master.py --render-only
  specified_godot/bin/godot.linuxbsd.editor.x86_64.mono --headless --script scripts/voxel_batch/pack_enemies.gd -- .godot/enemies-v2-all
"""

from __future__ import annotations

import json
import os
import subprocess
import sys
from pathlib import Path
from typing import Any

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(Path(__file__).resolve().parent))

from enemies_v2_catalog import load_all_487_enemy_specs
from PIL import Image, ImageDraw
from slimes_unified import UNIFIED_ENEMY_SLIMES, build_unified_slime
from sprite_sculpt3d import (
    compute_world_voxel_size,
    load_logical_sprite,
    sculpt_front_3d,
    sculpt_revolve_y,
    sculpt_side_3d,
    sculpt_slime_revolve,
    sculpt_worm_tube,
)
from town_npc_rig import CharacterRig

OUT = ROOT / ".godot/enemies-v2-all"


def build_enemy_v2(spec: dict[str, Any]) -> tuple[CharacterRig, float]:
    name = spec["name"]
    if name in UNIFIED_ENEMY_SLIMES:
        rig, vox, _ = build_unified_slime(name)
        return rig, vox
    npc_id = spec["id"]
    mode = spec["mode"]
    frame = spec.get("frame", 0)
    col_idx = spec.get("col_idx", 0)
    rot = spec.get("rotate_90_cw", 0)

    im = load_logical_sprite(npc_id, frame=frame, col_idx=col_idx, rotate_90_cw=rot)
    if mode == "side_3d":
        rig = sculpt_side_3d(
            name,
            im,
            facing=spec.get("facing", "left"),
            max_half_x=spec.get("max_half_x", 6),
            thickness_ratio=spec.get("thickness_ratio", 0.40),
            split_legs_frac=spec.get("split_legs_frac", 0.0),
            leg_spread=spec.get("leg_spread", 2),
            wing_span=spec.get("wing_span", 0),
            wing_y_frac=spec.get("wing_y_frac", 0.56),
            wing_sweep_z=spec.get("wing_sweep_z", 4),
        )
    elif mode == "front_3d":
        rig = sculpt_front_3d(
            name,
            im,
            max_half_z=spec.get("max_half_z", 6),
            depth_ratio=spec.get("depth_ratio", 0.44),
            tripod_leg_frac=spec.get("tripod_leg_frac", 0.0),
            wing_span=spec.get("wing_span", 0),
            wing_y_frac=spec.get("wing_y_frac", 0.58),
            wing_sweep_z=spec.get("wing_sweep_z", 4),
        )
    elif mode == "revolve_y":
        rig = sculpt_revolve_y(
            name,
            im,
            front_face_overlay=spec.get("front_face_overlay", True),
            smooth_sphere=spec.get("smooth_sphere", False),
        )
    elif mode == "slime_revolve":
        rig = sculpt_slime_revolve(
            name,
            im,
            wing_span=spec.get("wing_span", 0),
            iridescent=spec.get("iridescent", "none"),
        )
    elif mode == "worm_tube":
        rig = sculpt_worm_tube(
            name,
            im,
            max_radius=spec.get("max_radius", 6),
            body_width_frac=spec.get("body_width_frac", 0.64),
        )
    else:
        raise ValueError(f"Unknown mode {mode!r} for {name}")

    vox = compute_world_voxel_size(im)
    return rig, vox


def render_all_487_sheets(specs: list[dict[str, Any]]) -> None:
    """Render 3/4 views for all 487 v2 models in offscreen Vulkan Godot and stitch 10 inspection sheets."""
    shots = OUT / "shots"
    shots.mkdir(parents=True, exist_ok=True)
    gd = OUT / "render_all_v2.gd"
    gd.write_text(
        """extends SceneTree

func _initialize():
\t_run.call_deferred()

func _bounds(node: Node3D) -> AABB:
\tvar first := true
\tvar box := AABB()
\tvar stack: Array = [node]
\twhile stack.size() > 0:
\t\tvar cur: Node = stack.pop_back()
\t\tif cur is MeshInstance3D and cur.mesh != null:
\t\t\tvar mi := cur as MeshInstance3D
\t\t\tvar a: AABB = mi.mesh.get_aabb()
\t\t\tvar t: Transform3D = mi.global_transform
\t\t\tfor i in 8:
\t\t\t\tvar pt: Vector3 = t * a.get_endpoint(i)
\t\t\t\tif first:
\t\t\t\t\tbox = AABB(pt, Vector3.ZERO)
\t\t\t\t\tfirst = false
\t\t\t\telse:
\t\t\t\t\tbox = box.expand(pt)
\t\tfor c in cur.get_children():
\t\t\tstack.append(c)
\treturn box

func _run():
\tget_root().size = Vector2i(240, 240)
\tawait process_frame
\tawait process_frame
\tvar env := Environment.new()
\tenv.background_mode = Environment.BG_COLOR
\tenv.background_color = Color(0.11, 0.14, 0.21, 1.0)
\tenv.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
\tenv.ambient_light_color = Color(0.88, 0.90, 0.95, 1.0)
\tenv.ambient_light_energy = 0.72
\tvar we := WorldEnvironment.new()
\twe.environment = env
\tget_root().add_child(we)

\tvar sun := DirectionalLight3D.new()
\tsun.light_energy = 1.45
\tsun.rotation_degrees = Vector3(-42.0, 32.0, 0.0)
\tget_root().add_child(sun)
\tvar fill := DirectionalLight3D.new()
\tfill.light_energy = 0.55
\tfill.light_color = Color(0.85, 0.90, 1.0)
\tfill.rotation_degrees = Vector3(-18.0, -145.0, 0.0)
\tget_root().add_child(fill)

\tvar cam := Camera3D.new()
\tcam.fov = 34.0
\tget_root().add_child(cam)
\tcam.current = true

\tvar out_dir := OS.get_environment("V2_OUT")
\tvar shots_dir := out_dir.path_join("shots")
\tvar names = JSON.parse_string(FileAccess.get_file_as_string(out_dir.path_join("manifest.json")))

\tvar yaw := deg_to_rad(36.0)
\tvar pitch := deg_to_rad(18.0)
\tvar dir := Vector3(sin(yaw) * cos(pitch), sin(pitch), cos(yaw) * cos(pitch))

\tfor name in names:
\t\tvar doc := GLTFDocument.new()
\t\tvar st := GLTFState.new()
\t\tif doc.append_from_file(out_dir.path_join("%s.glb" % name), st) != OK:
\t\t\tcontinue
\t\tvar node := doc.generate_scene(st) as Node3D
\t\tget_root().add_child(node)
\t\tawait process_frame
\t\tvar bb := _bounds(node)
\t\tvar center := bb.get_center()
\t\tvar extent := maxf(0.35, bb.size.length() * 0.56)
\t\tvar dist := extent / sin(deg_to_rad(cam.fov * 0.5)) * 1.12
\t\tcam.look_at_from_position(center + dir * dist, center, Vector3.UP)
\t\tawait process_frame
\t\tawait RenderingServer.frame_post_draw
\t\tget_root().get_texture().get_image().save_png(shots_dir.path_join("%s_iso.png" % name))
\t\tnode.queue_free()
\t\tawait process_frame
\tquit(0)
"""
    )

    env = dict(os.environ, V2_OUT=str(OUT))
    godot = str(ROOT / "specified_godot/bin/godot.linuxbsd.editor.x86_64.mono")
    subprocess.run(
        [
            sys.executable,
            str(ROOT / "scripts/godot_offscreen.py"),
            "--timeout",
            "300",
            "--",
            godot,
            "--path",
            str(ROOT),
            "--script",
            str(gd),
        ],
        env=env,
        check=True,
    )

    # Stitch 10 clean 7x7 (=49) / 8x7 (=56) sheets covering ALL 487 enemies!
    per_sheet = 49
    cols = 7
    tile = 210
    for idx in range(0, len(specs), per_sheet):
        chunk = specs[idx : idx + per_sheet]
        rows = (len(chunk) + cols - 1) // cols
        sheet = Image.new("RGB", (cols * tile, rows * tile), (24, 30, 46))
        draw = ImageDraw.Draw(sheet)
        for i, sp in enumerate(chunk):
            r, c = divmod(i, cols)
            x0, y0 = c * tile, r * tile
            p = shots / f"{sp['name']}_iso.png"
            if p.exists():
                im = (
                    Image.open(p)
                    .convert("RGB")
                    .resize((tile, tile - 20), Image.Resampling.LANCZOS)
                )
                sheet.paste(im, (x0, y0))
            draw.rectangle([x0, y0, x0 + tile - 1, y0 + tile - 1], outline=(52, 64, 88))
            draw.text((x0 + 6, y0 + tile - 16), sp["name"][:25], fill=(224, 234, 248))
        out_path = OUT / f"v2_sheet_{idx // per_sheet + 1:02d}.png"
        sheet.save(out_path)
    print(
        f"Rendered {len(specs)} v2 enemies across {(len(specs) + per_sheet - 1) // per_sheet} sheets in {OUT}"
    )


def main() -> None:
    argv = sys.argv[1:]
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]
    OUT.mkdir(parents=True, exist_ok=True)
    specs = load_all_487_enemy_specs()

    if "--render-only" in argv:
        render_all_487_sheets(specs)
        return

    only_filter = None
    for arg in argv:
        if arg.startswith("--only="):
            only_filter = set(arg.split("=", 1)[1].split(","))

    built = 0
    for sp in specs:
        if only_filter is not None and sp["name"] not in only_filter:
            continue
        rig, vox = build_enemy_v2(sp)
        rig.export_blender(OUT, voxel_size=vox, save_blend=False)
        built += 1
        if built % 50 == 0 or built == len(specs) or only_filter is not None:
            print(
                f"Exported v2 [{built}/{len(specs)}]: {sp['name']} ({sum(len(p.cells) for p in rig.parts)} voxels)",
                flush=True,
            )
    (OUT / "manifest.json").write_text(json.dumps([s["name"] for s in specs], indent=2))
    print(f"Finished building {built} v2 enemy GLBs in {OUT}", flush=True)


if __name__ == "__main__":
    main()
