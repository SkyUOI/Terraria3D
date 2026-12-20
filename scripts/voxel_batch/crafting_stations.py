"""Sculpt 34 iconic vanilla Crafting & Buff Stations from their placed Tiles_*.png atlases."""

import csv
import json
import math
import shutil
import subprocess
import sys

import lights
from furniture_sets import INDEX, export_items
from mechanical import IMG, ROOT, audit, export_models
from PIL import Image
from statues import join_diagonals
from topology import bridge

import furniture

OUT = ROOT / ".godot/crafting-stations-study"

# (name, tile, style, w_tiles, h_tiles, shape_family)
STATION_SPECS = [
    ("Sawmill", 106, 0, 3, 3, "bench"),
    ("Loom", 86, 0, 3, 2, "bench"),
    ("Keg", 94, 0, 2, 2, "round"),
    ("CookingPot", 96, 0, 2, 2, "round"),
    ("Cauldron", 96, 1, 2, 2, "round"),
    ("TinkerersWorkshop", 114, 0, 3, 2, "bench"),
    ("ImbuingStation", 243, 0, 3, 3, "bench"),
    ("DyeVat", 228, 0, 3, 3, "round"),
    ("HeavyWorkBench", 283, 0, 3, 3, "bench"),
    ("AlchemyTable", 355, 0, 3, 3, "bench"),
    ("BewitchingTable", 354, 0, 3, 3, "bench"),
    ("CrystalBall", 125, 0, 2, 2, "round"),
    ("Autohammer", 247, 0, 3, 3, "machine"),
    ("BlendOMatic", 217, 0, 3, 2, "round"),
    ("MeatGrinder", 218, 0, 3, 2, "machine"),
    ("Extractinator", 219, 0, 3, 3, "machine"),
    ("ChlorophyteExtractinator", 642, 0, 3, 3, "machine"),
    ("BoneWelder", 300, 0, 3, 3, "machine"),
    ("GlassKiln", 302, 0, 3, 3, "machine"),
    ("HoneyDispenser", 308, 0, 3, 3, "round"),
    ("IceMachine", 306, 0, 3, 3, "machine"),
    ("LivingLoom", 304, 0, 3, 3, "bench"),
    ("SkyMill", 305, 0, 3, 3, "machine"),
    ("Solidifier", 220, 0, 3, 3, "round"),
    ("SteampunkBoiler", 307, 0, 3, 3, "machine"),
    ("FleshCloningVaat", 301, 0, 3, 3, "round"),
    ("LihzahrdFurnace", 303, 0, 3, 3, "machine"),
    ("LesionStation", 499, 0, 3, 3, "machine"),
    ("Hellforge", 77, 0, 3, 2, "machine"),
    ("LeadAnvil", 16, 1, 2, 1, "bench"),
    ("TeaKettle", 622, 0, 2, 2, "round"),
    ("SharpeningStation", 377, 0, 3, 2, "bench"),
    ("AmmoBox", 287, 0, 2, 2, "bench"),
    ("SliceOfCake", 621, 0, 2, 2, "round"),
]
FAMILIES = {"bench": "工作台与桌案", "machine": "熔炉与机械", "round": "锅釜与圆器"}


def candidates():
    path = INDEX / "items.json"
    data = json.loads(path.read_text()) if path.exists() else export_items()
    by_name = {r["name"]: r for r in data}
    for name, tile, style, w, h, fam in STATION_SPECS:
        r = by_name[name]
        yield r["type"], name, tile, style, w, h, fam


def frame(tile, style, w, h):
    sheet = lights.atlas(f"Tiles_{tile}")
    raw = Image.new("RGBA", (w * 16, h * 16))
    for tx in range(w):
        for ty in range(h):
            x = (style * w + tx) * 18
            y = ty * 18
            raw.paste(sheet.crop((x, y, x + 16, y + 16)), (tx * 16, ty * 16))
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


def sculpt(q, fam):
    w, h = q.size
    vox = []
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

            if fam == "round":
                depth = min(span, 12)
                half = max(1, round(rad * depth / 2.0))
            elif fam == "bench":
                # Workbenches/tables: deep solid deck/body (depth 10), slender props/legs on top/bottom.
                if span <= 4:
                    half = max(1, min(3, round(rad * span / 2.0)))
                else:
                    half = 5 if dist_edge >= 2 else (4 if dist_edge == 1 else 3)
            else:
                # Furnaces & machines: heavy chamfered 3D housing (depth 12), tapered chimneys/hoppers.
                if y < h // 3 and span < w * 0.7:
                    depth = min(span, 8)
                    half = max(1, round(rad * depth / 2.0))
                else:
                    half = 6 if dist_edge >= 2 else (5 if dist_edge == 1 else 4)

            fill = _row_fill(row, a, b, x)
            for d in range(-half, half):
                if d == -half:
                    col = c
                elif fam in ("bench", "machine") and d == half - 1:
                    col = row[b - (x - a)] if row[b - (x - a)][3] else fill
                elif fam == "round":
                    sx = round(
                        (a + b) / 2.0
                        + 0.4
                        * (span - 1)
                        * math.cos(2 * math.atan2(d + 0.5, x - (a + b) / 2.0))
                    )
                    sx = max(a, min(b, sx))
                    col = row[sx] if row[sx][3] else fill
                    if sum(col[:3]) < 75 and span > 4:
                        col = fill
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
    for flag in ("mask", "furniture"):
        (OUT / f"{flag}.flag").touch()
    images, rows, vox, volumes, edges = {}, [], {}, {}, {}
    for k, name, t, s, w, h, fam in candidates():
        q = images[k] = frame(t, s, w, h)
        cells = vox[k] = sculpt(q, fam)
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
    # Preserve authentic vanilla floating steam/sparkle details on Cauldron, AlchemyTable, BewitchingTable, BlendOMatic.
    audit(rows, images, vox, OUT, spacing=40, components={1791: 3, 3000: 2, 2999: 2})
    picks = [r["id"] for r in rows if r["status"] == "visual_review"]
    if picks:
        preferred = [398, 3000, 2999, 487, 363, 221, 997, 2197]
        sample = [k for k in preferred if k in picks] or picks[:8]
        furniture.gallery(
            rows,
            images,
            OUT,
            FAMILIES,
            sample,
            zoom=True,
            title="制作站与增益台 · 34 款立体模型",
        )
    print("crafting_stations", len(rows), "reviewed", len(picks), flush=True)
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
        raise ValueError("crafting_stations checks.csv is incomplete")
    info = {}
    for k, name, _, _, w, h, _ in candidates():
        info[k] = [name, w, h]
        shutil.copy(IMG / f"Item_{k}.png", OUT / f"icon_{k}.png")
    (OUT / "info.json").write_text(json.dumps(info))
    (OUT / "pack_stations.gd").write_text("""extends SceneTree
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
\tprint("Packed ", info.size(), " crafting stations")
\tquit()
""")
    subprocess.run(
        ["godot", "--headless", "--path", OUT, "--script", "pack_stations.gd"],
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
