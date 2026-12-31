"""Offline Terraria 1.4.6.2 Echo Monolith active frame + glow-mask export.

Source sheets (local reference only, never loaded at runtime):
- vanilla-resource/Images/Tiles_657.png frames 1..8 (active animation)
- vanilla-resource/Images/Glow_330.png frames 1..8 (glow mask)

Outputs:
- src/furniture/echo_monolith/EchoMonolithActive1..8.res (voxel-sculpted 3D meshes)
- resources/images/EchoMonolithGlow.png (8-frame padless glow strip 256x44)
"""

import json
import shutil
import subprocess
import sys
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "scripts/voxel_batch"))

from monuments_pylons import sculpt  # noqa: E402
from statues import join_diagonals  # noqa: E402
from topology import bridge  # noqa: E402

IMG = ROOT / "vanilla-resource/Images"
OUT = ROOT / ".godot/echo-monolith-study"
TARGET = ROOT / "src/furniture/echo_monolith"


def sheet_frame(sheet: Image.Image, block: int, w: int = 2, h: int = 3):
    raw = Image.new("RGBA", (w * 16, h * 16))
    y_off = block * 54
    for tx in range(w):
        for ty in range(h):
            raw.paste(
                sheet.crop(
                    (tx * 18, y_off + ty * 18, tx * 18 + 16, y_off + ty * 18 + 16)
                ),
                (tx * 16, ty * 16),
            )
    q = raw.resize((w * 8, h * 8), 0)
    bbox = q.getbbox()
    top_cells = bbox[1] if bbox and bbox[1] > 0 else 0
    if top_cells:
        q = q.crop((0, top_cells, q.width, q.height))
    return q, raw, top_cells * 2


def main() -> None:
    tiles = Image.open(IMG / "Tiles_657.png").convert("RGBA")
    glow = Image.open(IMG / "Glow_330.png").convert("RGBA")
    frames = {}
    vox = {}
    glow_frames = []
    for k in range(1, 9):
        q, _, top_src = sheet_frame(tiles, k)
        frames[k] = q
        cells = sculpt(q, "monolith", "EchoMonolith")
        volume, _ = join_diagonals(cells, q.height)
        vox[k] = bridge(volume)[0]
        _, glow_raw, _ = sheet_frame(glow, k)
        glow_q = glow_raw.resize((16, 24), 0).crop((0, top_src // 2, 16, 24))
        if glow_q.size != q.size:
            raise ValueError(f"glow frame {k} size {glow_q.size} != active {q.size}")
        glow_frames.append(glow_q)

    glow_strip = Image.new("RGBA", (16 * 8, 22))
    for i, frame in enumerate(glow_frames):
        glow_strip.paste(frame, (i * 16, 0))
    glow_strip.save(ROOT / "resources/images/EchoMonolithGlow.png")

    OUT.mkdir(parents=True, exist_ok=True)
    TARGET.mkdir(parents=True, exist_ok=True)
    (OUT / "voxels.json").write_text(json.dumps(vox))
    (OUT / "sizes.json").write_text(
        json.dumps({str(k): q.size for k, q in frames.items()})
    )
    (OUT / "project.godot").write_text("config_version=5\n")
    subprocess.run(
        [
            "blender",
            "-t",
            "4",
            "-b",
            "--factory-startup",
            "--python-exit-code",
            "1",
            "-P",
            str(ROOT / "scripts/voxel_batch/bake.py"),
        ],
        cwd=OUT,
        check=True,
        timeout=180,
    )
    (OUT / "pack_echo.gd").write_text("""extends SceneTree
func _initialize():
\tDirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path("res://src/furniture/echo_monolith"))
\tfor k in range(1, 9):
\t\tvar doc := GLTFDocument.new()
\t\tvar state := GLTFState.new()
\t\tvar src := ProjectSettings.globalize_path("res://.godot/echo-monolith-study/%d.glb" % k)
\t\tif doc.append_from_file(src, state) != OK:
\t\t\tpush_error("glb load failed %d" % k); quit(1); return
\t\tvar scene := doc.generate_scene(state)
\t\tvar mesh: ArrayMesh = scene.get_child(0).mesh
\t\tfor i in mesh.get_surface_count():
\t\t\tvar mat = mesh.surface_get_material(i)
\t\t\tmat.vertex_color_use_as_albedo = true
\t\t\tmat.specular_mode = BaseMaterial3D.SPECULAR_DISABLED
\t\tscene.free()
\t\tmesh.resource_name = "EchoMonolithActive%d" % k
\t\tmesh.set_meta("tile_size", Vector2i(2, 3))
\t\tmesh.set_meta("active_frame", k)
\t\tvar dst := ProjectSettings.globalize_path("res://src/furniture/echo_monolith/EchoMonolithActive%d.res" % k)
\t\tif ResourceSaver.save(mesh, dst, ResourceSaver.FLAG_COMPRESS) != OK:
\t\t\tpush_error("save failed %d" % k); quit(1); return
\tprint("EchoMonolith active frames packed")
\tquit(0)
""")
    subprocess.run(
        [
            str(ROOT / "specified_godot/bin/godot.linuxbsd.editor.x86_64.mono"),
            "--headless",
            "--path",
            str(ROOT),
            "--script",
            str(OUT / "pack_echo.gd"),
        ],
        check=True,
        timeout=120,
    )
    print("Echo Monolith active frames and glow strip exported")


if __name__ == "__main__":
    main()
