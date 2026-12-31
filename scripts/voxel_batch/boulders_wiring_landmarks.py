"""Sculpt 42 remaining iconic placeables: 8 Boulders, 6 Team Platforms, 15 Wiring/Traps & 13 Landmarks/Props."""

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

OUT = ROOT / ".godot/boulders-wiring-study"
FAMILIES = {
    "boulder": "全圆形巨石与滚球 (8 款)",
    "platform": "团队平台系列 (6 款)",
    "wiring": "逻辑灯、压力板与机关陷阱 (15 款)",
    "landmark": "1.4.5 巨型提基、展示架与杂项地标 (13 款)",
}

# (item_id, name, tile, style, w, h, family)
ITEMS = [
    # 8 Boulders (2x2, full spherical round)
    (540, "Boulder", 138, 0, 2, 2, "boulder"),
    (5383, "BouncyBoulder", 664, 0, 2, 2, "boulder"),
    (5384, "LifeCrystalBoulder", 665, 0, 2, 2, "boulder"),
    (5514, "RainbowBoulder", 711, 0, 2, 2, "boulder"),
    (5516, "Poulder", 712, 0, 2, 2, "boulder"),
    (5520, "LavaBoulder", 713, 0, 2, 2, "boulder"),
    (5521, "SpiderBoulder", 714, 0, 2, 2, "boulder"),
    (5522, "Ghoulder", 715, 0, 2, 2, "boulder"),
    # 6 Team Platforms (1x1, standalone col 5)
    (3622, "TeamBlockRedPlatform", 427, 0, 1, 1, "platform"),
    (3638, "TeamBlockGreenPlatform", 435, 0, 1, 1, "platform"),
    (3639, "TeamBlockBluePlatform", 436, 0, 1, 1, "platform"),
    (3640, "TeamBlockYellowPlatform", 437, 0, 1, 1, "platform"),
    (3641, "TeamBlockPinkPlatform", 438, 0, 1, 1, "platform"),
    (3642, "TeamBlockWhitePlatform", 439, 0, 1, 1, "platform"),
    # 15 Wiring, Logic Lamps, Pressure Plates & Traps (Switch/DartTrap/Teleporter preserved on WiringSystem)
    (3602, "LogicGateLamp_Off", 419, 0, 1, 1, "wiring"),
    (3618, "LogicGateLamp_On", 419, 1, 1, 1, "wiring"),
    (3663, "LogicGateLamp_Faulty", 419, 2, 1, 1, "wiring"),
    (3630, "WeightedPressurePlateOrange", 428, 0, 1, 1, "wiring"),
    (3632, "WeightedPressurePlateCyan", 428, 1, 1, 1, "wiring"),
    (3631, "WeightedPressurePlatePurple", 428, 2, 1, 1, "wiring"),
    (3626, "WeightedPressurePlatePink", 428, 3, 1, 1, "wiring"),
    (3616, "WirePipe", 424, 0, 1, 1, "wiring"),
    (3629, "WireBulb", 429, 0, 1, 1, "wiring"),
    (3707, "ProjectilePressurePad", 442, 0, 1, 1, "wiring"),
    (3722, "GeyserTrap", 443, 0, 2, 1, "wiring"),
    (3725, "PixelBox", 445, 0, 1, 1, "wiring"),
    (580, "Explosives", 141, 0, 1, 1, "wiring"),
    (937, "LandMine", 210, 0, 1, 1, "wiring"),
    (513, "Lever", 132, 0, 2, 2, "wiring"),
    # 13 Landmarks, Signs, Golf & 1.4.5 Specialty Props
    (6147, "GiantTiki", 753, 0, 3, 6, "landmark"),
    (4906, "PottedLavaPlantTendrils", 614, 0, 3, 6, "landmark"),
    (4319, "ArrowSign", 510, 0, 2, 2, "landmark"),
    (4320, "PaintedArrowSign", 511, 0, 2, 2, "landmark"),
    (5066, "BeeHive", 444, 0, 2, 2, "landmark"),
    (4390, "RollingCactus", 484, 0, 2, 2, "landmark"),
    (4040, "GolfCup", 476, 0, 1, 1, "landmark"),
    (4089, "GolfTee", 494, 0, 1, 1, "landmark"),
    (2699, "WeaponRack", 471, 0, 3, 3, "landmark"),
    (3270, "ItemFrame", 395, 0, 2, 2, "landmark"),
    (5113, "DontStarveShaderItem", 733, 0, 2, 3, "landmark"),
    (5472, "DeadCellsDisplayJar", 698, 0, 2, 3, "landmark"),
    (4761, "RockGolemHead", 579, 0, 2, 2, "landmark"),
]

BOX_NAMES = {
    "WirePipe",
    "WireBulb",
    "ProjectilePressurePad",
    "GeyserTrap",
    "PixelBox",
    "Explosives",
    "Lever",
    "ArrowSign",
    "PaintedArrowSign",
    "WeaponRack",
    "ItemFrame",
    "DontStarveShaderItem",
}
ROUND_FULL_NAMES = {
    "Boulder",
    "BouncyBoulder",
    "LifeCrystalBoulder",
    "RainbowBoulder",
    "Poulder",
    "LavaBoulder",
    "SpiderBoulder",
    "Ghoulder",
    "BeeHive",
    "RollingCactus",
    "RockGolemHead",
}


def candidates():
    return list(ITEMS)


def frame(tile, style, w, h, fam):
    sheet = lights.atlas(f"Tiles_{tile}")
    raw = Image.new("RGBA", (w * 16, h * 16))
    if fam == "platform":
        x0, y0 = 5 * 18, 0
    elif tile == 419:
        # LogicGateLamp_Off/On/Faulty are 3 columns (0, 18, 36) in a 52x16 sheet.
        x0, y0 = style * 18, 0
    elif tile == 428:
        # WeightedPressurePlate styles are stacked vertically (0, 18, 36, 54).
        x0, y0 = 0, style * 18
    else:
        x0, y0 = style * w * 18, 0
    for tx in range(w):
        for ty in range(h):
            raw.paste(
                sheet.crop(
                    (x0 + tx * 18, y0 + ty * 18, x0 + tx * 18 + 16, y0 + ty * 18 + 16)
                ),
                (tx * 16, ty * 16),
            )
    q = raw.resize((w * 8, h * 8), 0)
    bbox = q.getbbox()
    if bbox and fam != "platform" and (bbox[1] > 0 or bbox[3] < q.height):
        q = q.crop((0, bbox[1], q.width, bbox[3]))
    elif bbox and fam == "platform" and bbox[1] > 0:
        q = q.crop((0, bbox[1], q.width, q.height))
    return q


def _row_fill(row, a, b, x):
    inner = [row[i] for i in range(a + 1, b) if row[i][3]]
    if not inner:
        return row[x]
    t = (x - a) / max(1, b - a)
    return inner[min(len(inner) - 1, max(0, round(t * (len(inner) - 1))))]


def sculpt(q, name, fam):
    """Sculpt spherical boulders, full-depth team platforms, wiring devices, and tall 1.4.5 landmarks."""
    w, h = q.size
    vox = []
    is_box = name in BOX_NAMES or name.startswith("WeightedPressurePlate")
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

            if fam == "platform":
                half = 4 if y <= 2 else 3
            elif is_box:
                max_half = (
                    4 if w >= 16 else (2 if name in ("WeaponRack", "ItemFrame") else 3)
                )
                if name in ("WeaponRack", "ItemFrame"):
                    max_half = 2
                half = (
                    max_half if dist_edge >= 2 else max(2, max_half - (2 - dist_edge))
                )
            else:
                depth = (
                    span
                    if name in ROUND_FULL_NAMES
                    else min(span, 12 if name == "GiantTiki" else 10)
                )
                half = max(1, round(rad * depth / 2.0))

            fill = _row_fill(row, a, b, x)
            for d in range(-half, half):
                if d == -half:
                    col = c
                elif (fam == "platform" or is_box) and d == half - 1:
                    col = row[b - (x - a)] if row[b - (x - a)][3] else fill
                elif not is_box and fam != "platform":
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
    for flag in ("mask", "furniture", "wide"):
        (OUT / f"{flag}.flag").touch()
    images, rows, vox, volumes, edges = {}, [], {}, {}, {}
    for k, name, t, s, w, h, fam in candidates():
        q = images[k] = frame(t, s, w, h, fam)
        cells = vox[k] = sculpt(q, name, fam)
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
    # Preserve authentic Radio Thing antenna and RockGolemHead floating stone fragments.
    comps = {5113: 2, 4761: 4}
    audit(rows, images, vox, OUT, spacing=64, components=comps)
    picks = [r["id"] for r in rows if r["status"] == "visual_review"]
    if picks:
        preferred = [540, 5384, 5514, 3622, 513, 6147, 5066, 5113]
        sample = [k for k in preferred if k in picks] or picks[:8]
        furniture.gallery(
            rows,
            images,
            OUT,
            FAMILIES,
            sample,
            zoom=True,
            title="巨石、团队平台、电路机关与 1.4.5 地标 · 42 款模型",
        )
    print("boulders_wiring_landmarks", len(rows), "reviewed", len(picks), flush=True)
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
        raise ValueError("boulders_wiring_landmarks checks.csv is incomplete")
    info = {}
    for k, name, _, _, w, h, _ in candidates():
        info[k] = [name, w, h]
        shutil.copy(IMG / f"Item_{k}.png", OUT / f"icon_{k}.png")
    (OUT / "info.json").write_text(json.dumps(info))
    (OUT / "pack_boulders.gd").write_text("""extends SceneTree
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
\tprint("Packed ", info.size(), " boulders, wiring & landmarks")
\tquit()
""")
    subprocess.run(
        ["godot", "--headless", "--path", OUT, "--script", "pack_boulders.gd"],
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
