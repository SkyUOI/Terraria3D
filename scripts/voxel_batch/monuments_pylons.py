"""Sculpt 29 iconic Terraria Monoliths, Altars/Replicas, Golf Trophies, Crystal/Lava Potted Plants & Picnic Tables.

Note: Teleportation Pylons (src/pylons/ + PlacedPylon.cs) and core Hardmode crafting stations
(PlacedStation in src/Player.cs) already have dedicated models and placement paths, so they are preserved untouched.
"""

import csv
import json
import math
import shutil
import subprocess
import sys

import lights
from mechanical import IMG, ROOT, audit, export_models
from PIL import Image
from statues import join_diagonals
from topology import bridge

import furniture

OUT = ROOT / ".godot/monuments-pylons-study"
FAMILIES = {
    "monolith": "天界与环境天塔柱 (2×3 / 3×3)",
    "altar": "祭坛与微缩复制体",
    "decor": "高尔夫奖杯、水晶/熔岩盆栽与野餐桌",
}

# (item_id, name, tile, style, w, h, family)
ITEMS = [
    # Celestial & Biome Monoliths (12)
    (3536, "VortexMonolith", 410, 0, 2, 3, "monolith"),
    (3537, "NebulaMonolith", 410, 1, 2, 3, "monolith"),
    (3538, "StardustMonolith", 410, 2, 2, 3, "monolith"),
    (3539, "SolarMonolith", 410, 3, 2, 3, "monolith"),
    (3747, "PartyMonolith", 455, 0, 3, 3, "monolith"),
    (4054, "BloodMoonMonolith", 480, 0, 2, 3, "monolith"),
    (4318, "VoidMonolith", 509, 0, 2, 3, "monolith"),
    (5345, "EchoMonolith", 657, 0, 2, 3, "monolith"),
    (5347, "ShimmerMonolith", 658, 0, 2, 3, "monolith"),
    (5598, "CRTMonolith", 720, 0, 2, 3, "monolith"),
    (5599, "RetroMonolith", 721, 0, 2, 3, "monolith"),
    (5655, "NoirMonolith", 725, 0, 2, 3, "monolith"),
    # Altars & Replicas (6)
    (5533, "CrimsonAltar", 26, 1, 3, 2, "altar"),
    (1292, "LihzahrdAltar", 237, 0, 3, 2, "altar"),
    (5467, "DemonAltarReplica", 695, 0, 3, 2, "altar"),
    (5468, "CrimsonAltarReplica", 695, 1, 3, 2, "altar"),
    (5469, "ShadowOrbReplica", 696, 0, 2, 2, "altar"),
    (5470, "CrimsonHeartReplica", 696, 1, 2, 2, "altar"),
    # Trophies, Crystal/Lava Potted Plants & Picnic Tables (11)
    (4599, "GolfTrophyBronze", 560, 0, 2, 3, "decor"),
    (4600, "GolfTrophySilver", 560, 1, 2, 3, "decor"),
    (4601, "GolfTrophyGold", 560, 2, 2, 3, "decor"),
    (4904, "PottedLavaPlantBramble", 613, 0, 3, 5, "decor"),
    (4905, "PottedLavaPlantBulb", 613, 1, 3, 5, "decor"),
    (5081, "PottedCrystalPlantFern", 623, 0, 2, 5, "decor"),
    (5082, "PottedCrystalPlantSpiral", 623, 1, 2, 5, "decor"),
    (5083, "PottedCrystalPlantTeardrop", 623, 2, 2, 5, "decor"),
    (5084, "PottedCrystalPlantTree", 623, 3, 2, 5, "decor"),
    (4064, "PicnicTable", 487, 0, 4, 2, "decor"),
    (4065, "PicnicTableWithCloth", 487, 1, 4, 2, "decor"),
]


def candidates():
    return list(ITEMS)


def frame(tile, style, w, h):
    sheet = lights.atlas(f"Tiles_{tile}")
    raw = Image.new("RGBA", (w * 16, h * 16))
    x_off = style * w * 18
    for tx in range(w):
        for ty in range(h):
            raw.paste(
                sheet.crop(
                    (x_off + tx * 18, ty * 18, x_off + tx * 18 + 16, ty * 18 + 16)
                ),
                (tx * 16, ty * 16),
            )
    q = raw.resize((w * 8, h * 8), 0)
    bbox = q.getbbox()
    if bbox and bbox[1] > 0:
        q = q.crop((0, bbox[1], q.width, q.height))
    return q


def _row_fill(row, a, b, x):
    inner = [row[i] for i in range(a + 1, b) if row[i][3]]
    if not inner:
        return row[x]
    t = (x - a) / max(1, b - a)
    return inner[min(len(inner) - 1, max(0, round(t * (len(inner) - 1))))]


def sculpt(q, fam, name=""):
    """Sculpt rotational 3D monoliths/trophies/potted plants and architectural 3D altars/picnic tables."""
    w, h = q.size
    vox = []
    round_style = fam == "monolith" or name.startswith(
        ("GolfTrophy", "Potted", "ShadowOrb", "CrimsonHeart")
    )
    for y in range(h):
        row = [q.getpixel((x, y)) for x in range(w)]
        for x, c in enumerate(row):
            if not c[3]:
                continue
            a = b = x
            while a > 0 and row[a - 1][3]:
                a -= 1
            while b < w - 1 and row[b + 1][3]:
                b += 1
            span = b - a + 1
            dist_edge = min(x - a, b - x)
            norm = (2 * x - a - b) / max(1, span)
            rad = math.sqrt(max(0.0, 1.0 - norm * norm))

            if round_style:
                depth = min(span, 10)
                half = max(1, round(rad * depth / 2.0))
            elif name.startswith("PicnicTable"):
                half = 6 if dist_edge >= 2 else (5 if dist_edge == 1 else 4)
            else:
                max_half = 5 if w >= 24 else 4
                half = (
                    max_half if dist_edge >= 2 else max(2, max_half - (2 - dist_edge))
                )

            fill = _row_fill(row, a, b, x)
            for d in range(-half, half):
                if d == -half:
                    col = c
                elif not round_style and d == half - 1:
                    col = row[b - (x - a)] if row[b - (x - a)][3] else fill
                elif round_style:
                    sx = round(
                        (a + b) / 2.0
                        + 0.4
                        * (span - 1)
                        * math.cos(2 * math.atan2(d + 0.5, x - (a + b) / 2.0))
                    )
                    sx = max(a, min(b, sx))
                    col = row[sx] if row[sx][3] else fill
                else:
                    col = fill
                hex_col = bytes(col).hex() if 0 < col[3] < 255 else bytes(col[:3]).hex()
                vox.append([x, d, h - 1 - y, hex_col])
    cells = lights._seal_nonmanifold(bridge(vox)[0], q)
    for cell in cells:
        col = q.getpixel((cell[0], q.height - 1 - cell[2]))
        if 0 < col[3] < 255:
            cell[3] = bytes(col).hex()
    return cells


def build():
    OUT.mkdir(exist_ok=True, parents=True)
    for flag in ("mask", "furniture", "tall"):
        (OUT / f"{flag}.flag").touch()
    images, rows, vox, volumes, edges = {}, [], {}, {}, {}
    # ShimmerMonolith has an authentic floating shimmer orb above the monolith.
    comps = {5347: 2}
    for k, name, t, s, w, h, fam in candidates():
        q = images[k] = frame(t, s, w, h)
        cells = vox[k] = sculpt(q, fam, name)
        volume, levels = join_diagonals(cells, q.height)
        volumes[k] = bridge(volume)[0]
        if levels:
            edges[k] = levels
        rows.append(
            {
                "id": k,
                "name": name,
                "tile": t,
                "style": s,
                "family": fam,
                "stage": 1,
                "status": "built",
            }
        )
    (OUT / "slice_edges.json").write_text(json.dumps(edges))
    export_models(OUT, list(images), list(images.values()), volumes, "catalog.gd.txt")
    audit(rows, images, vox, OUT, spacing=48, components=comps)
    picks = [r["id"] for r in rows if r["status"] == "visual_review"]
    if picks:
        preferred = [3539, 4054, 5347, 5599, 5533, 1292, 4601, 4065]
        sample = [k for k in preferred if k in picks] or picks[:8]
        furniture.gallery(
            rows,
            images,
            OUT,
            FAMILIES,
            sample,
            zoom=True,
            title="天塔柱、祭坛复制体、奖杯与地标装饰 · 29 款模型",
        )
    print("monuments_pylons", len(rows), "reviewed", len(picks), flush=True)
    return len(rows) - len(picks)


def pack(install=False):
    with (OUT / "checks.csv").open() as f:
        approved = {
            r["id"]: r["name"]
            for r in csv.DictReader(f)
            if r["status"] == "visual_review"
        }
    expected = {str(k): n for k, n, *_ in candidates()}
    if approved != expected:
        raise ValueError("monuments_pylons checks.csv is incomplete")
    info = {}
    for k, name, _, _, w, h, _ in candidates():
        info[k] = [name, w, h]
        shutil.copy(IMG / f"Item_{k}.png", OUT / f"icon_{k}.png")
    (OUT / "info.json").write_text(json.dumps(info))
    (OUT / "pack_monuments.gd").write_text("""extends SceneTree
func _initialize():
\tvar info = JSON.parse_string(FileAccess.get_file_as_string("res://info.json"))
\tDirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path("res://packed"))
\tfor k in info:
\t\tvar data = info[k]
\t\tvar doc := GLTFDocument.new()
\t\tvar state := GLTFState.new()
\t\tif doc.append_from_file("res://%s.glb" % k, state) != OK:
\t\t\tpush_error(k); quit(1); return
\t\tvar scene := doc.generate_scene(state)
\t\tvar mesh: ArrayMesh = scene.get_child(0).mesh
\t\tfor i in mesh.get_surface_count():
\t\t\tvar mat = mesh.surface_get_material(i)
\t\t\tmat.vertex_color_use_as_albedo = true
\t\t\tmat.specular_mode = BaseMaterial3D.SPECULAR_DISABLED
\t\tscene.free()
\t\tvar icon := Image.load_from_file("res://icon_%s.png" % k)
\t\tmesh.resource_name = data[0]
\t\tmesh.set_meta("inventory_icon", ImageTexture.create_from_image(icon))
\t\tmesh.set_meta("tile_size", Vector2i(int(data[1]), int(data[2])))
\t\tif ResourceSaver.save(mesh, "res://packed/%s.res" % data[0], ResourceSaver.FLAG_COMPRESS) != OK:
\t\t\tquit(1); return
\tprint("Packed ", info.size(), " monuments & decor")
\tquit()
""")
    subprocess.run(
        ["godot", "--headless", "--path", OUT, "--script", "pack_monuments.gd"],
        check=True,
        timeout=90,
    )
    if install:
        for n in expected.values():
            shutil.copy(OUT / "packed" / f"{n}.res", ROOT / "src/furniture/placed")


if __name__ == "__main__":
    if len(sys.argv) > 1 and sys.argv[1] in ("pack", "install"):
        pack(sys.argv[1] == "install")
        raise SystemExit
    errors = build()
    if errors:
        raise SystemExit(f"Unresolved: {errors}")
