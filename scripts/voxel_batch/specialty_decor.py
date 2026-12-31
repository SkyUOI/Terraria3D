"""Sculpt 45 iconic specialty Terraria furniture, hearth, hanging bottles, garden/party props, statues & treasures."""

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

OUT = ROOT / ".godot/specialty-decor-study"
FAMILIES = {
    "hearth": "壁炉、实用装置与储物 (10 款)",
    "lamp": "虫瓶、熔岩灯、蜡烛与火盆 (12 款)",
    "garden": "庭院、派对与奇观装饰 (12 款)",
    "relic": "雕像、爆破与珍奇摆件 (11 款)",
}

# (item_id, name, tile, w, h, family)
ITEMS = [
    # Hearth, Home & Utility (10)
    (3364, "Fireplace", 405, 3, 2, "hearth"),
    (3365, "Chimney", 406, 3, 3, "hearth"),
    (4076, "VoidVault", 491, 3, 3, "hearth"),
    (3064, "Sundial", 356, 2, 3, "hearth"),
    (5381, "Moondial", 663, 2, 3, "hearth"),
    (3202, "TargetDummy", 378, 2, 3, "hearth"),
    (4063, "DrumSet", 486, 3, 2, "hearth"),
    (3977, "HatRack", 475, 3, 4, "hearth"),
    (4276, "CatBast", 506, 2, 3, "hearth"),
    (5481, "PortableKiln", 653, 3, 3, "hearth"),
    # Bottles, Lamps & Ceiling Hangings (12)
    (2490, "ShipInABottle", 319, 2, 2, "lamp"),
    (4880, "LavaFishbowl", 598, 2, 2, "lamp"),
    (1993, "FireflyinaBottle", 270, 1, 2, "lamp"),
    (2005, "LightningBuginaBottle", 271, 1, 2, "lamp"),
    (4848, "LavaflyinaBottle", 581, 1, 2, "lamp"),
    (5351, "ShimmerflyinaBottle", 660, 1, 2, "lamp"),
    (3253, "LavaLamp", 390, 1, 2, "lamp"),
    (4553, "PlasmaLamp", 564, 2, 2, "lamp"),
    (3117, "PeaceCandle", 372, 1, 1, "lamp"),
    (5322, "ShadowCandle", 646, 1, 1, "lamp"),
    (4867, "BrazierSuspended", 592, 2, 2, "lamp"),
    (3795, "DjinnLamp", 462, 2, 1, "lamp"),
    # Garden, Party & Exotic Decor (12)
    (2496, "SeaweedPlanter", 320, 2, 3, "garden"),
    (4609, "GardenGnome", 567, 2, 2, "garden"),
    (4420, "LawnFlamingo", 545, 2, 3, "garden"),
    (4074, "PinWheel", 489, 2, 3, "garden"),
    (4075, "WeatherVane", 490, 2, 3, "garden"),
    (3742, "SillyBalloonMachine", 452, 3, 3, "garden"),
    (3746, "Pigronata", 454, 4, 3, "garden"),
    (3748, "PartyBundleOfBalloonTile", 456, 2, 3, "garden"),
    (3749, "PartyPresent", 457, 2, 2, "garden"),
    (4552, "FogMachine", 565, 2, 2, "garden"),
    (4868, "VolcanoSmall", 593, 1, 1, "garden"),
    (4869, "VolcanoLarge", 594, 2, 2, "garden"),
    # Statues, Explosives & Treasures (11)
    (470, "MushroomStatue", 349, 2, 3, "relic"),
    (4355, "BoulderStatue", 531, 2, 3, "relic"),
    (5287, "RepairedManaCrystal", 639, 2, 2, "relic"),
    (5327, "TNTBarrel", 654, 2, 2, "relic"),
    (2700, "FireworksBox", 335, 2, 2, "relic"),
    (2738, "FireworkFountain", 338, 1, 2, "relic"),
    (3545, "Detonator", 411, 2, 2, "relic"),
    (3617, "AnnouncementBox", 425, 2, 2, "relic"),
    (5482, "DeadCellsPotionStation", 699, 2, 2, "relic"),
    (4326, "FoodPlatter", 520, 2, 1, "relic"),
    (4710, "TatteredWoodSign", 573, 2, 2, "relic"),
]

BOX_NAMES = {
    "Fireplace",
    "Chimney",
    "VoidVault",
    "DrumSet",
    "HatRack",
    "PortableKiln",
    "SillyBalloonMachine",
    "PartyPresent",
    "FogMachine",
    "FireworksBox",
    "Detonator",
    "AnnouncementBox",
    "DeadCellsPotionStation",
    "TatteredWoodSign",
}
ROUND_FULL_NAMES = {
    "LavaFishbowl",
    "PlasmaLamp",
    "TNTBarrel",
    "VolcanoLarge",
    "BrazierSuspended",
}


def candidates():
    return list(ITEMS)


def frame(tile, w, h):
    sheet = lights.atlas(f"Tiles_{tile}")
    raw = Image.new("RGBA", (w * 16, h * 16))
    for tx in range(w):
        for ty in range(h):
            raw.paste(
                sheet.crop((tx * 18, ty * 18, tx * 18 + 16, ty * 18 + 16)),
                (tx * 16, ty * 16),
            )
    q = raw.resize((w * 8, h * 8), 0)
    bbox = q.getbbox()
    if bbox and (bbox[1] > 0 or bbox[3] < q.height):
        q = q.crop((0, bbox[1], q.width, bbox[3]))
    return q


def _row_fill(row, a, b, x):
    inner = [row[i] for i in range(a + 1, b) if row[i][3]]
    if not inner:
        return row[x]
    t = (x - a) / max(1, b - a)
    return inner[min(len(inner) - 1, max(0, round(t * (len(inner) - 1))))]


def sculpt(q, name):
    """Sculpt full-round bowls/lamps/barrels, rotational bottles/statues, and chamfered architectural hearth/machines."""
    w, h = q.size
    vox = []
    is_box = name in BOX_NAMES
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

            if is_box:
                max_half = 5 if w >= 24 else (3 if name == "TatteredWoodSign" else 4)
                half = (
                    max_half if dist_edge >= 2 else max(2, max_half - (2 - dist_edge))
                )
            else:
                depth = span if name in ROUND_FULL_NAMES else min(span, 10)
                half = max(1, round(rad * depth / 2.0))

            fill = _row_fill(row, a, b, x)
            for d in range(-half, half):
                if d == -half:
                    col = c
                elif is_box and d == half - 1:
                    col = row[b - (x - a)] if row[b - (x - a)][3] else fill
                elif not is_box:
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
    for k, name, t, w, h, fam in candidates():
        q = images[k] = frame(t, w, h)
        cells = vox[k] = sculpt(q, name)
        volume, levels = join_diagonals(cells, q.height)
        volumes[k] = bridge(volume)[0]
        if levels:
            edges[k] = levels
        rows.append(
            {
                "id": k,
                "name": name,
                "tile": t,
                "style": 0,
                "family": fam,
                "stage": 1,
                "status": "built",
            }
        )
    (OUT / "slice_edges.json").write_text(json.dumps(edges))
    export_models(OUT, list(images), list(images.values()), volumes, "catalog.gd.txt")
    # Preserve authentic chimney smoke/grate, PortableKiln sparks, PeaceCandle flame, and GardenGnome pose.
    comps = {3365: 2, 5481: 4, 3117: 3, 4609: 2}
    audit(rows, images, vox, OUT, spacing=48, components=comps)
    picks = [r["id"] for r in rows if r["status"] == "visual_review"]
    if picks:
        preferred = [3364, 4076, 3064, 4276, 2490, 4880, 4553, 5327]
        sample = [k for k in preferred if k in picks] or picks[:8]
        furniture.gallery(
            rows,
            images,
            OUT,
            FAMILIES,
            sample,
            zoom=True,
            title="壁炉、虫瓶、庭院派对与奇观摆件 · 45 款模型",
        )
    print("specialty_decor", len(rows), "reviewed", len(picks), flush=True)
    return len(rows) - len(picks)


CEILING_NAMES = {
    "FireflyinaBottle",
    "LightningBuginaBottle",
    "LavaflyinaBottle",
    "ShimmerflyinaBottle",
    "BrazierSuspended",
    "Pigronata",
}


def pack(install=False):
    with (OUT / "checks.csv").open() as f:
        approved = {
            r["id"]: r["name"]
            for r in csv.DictReader(f)
            if r["status"] == "visual_review"
        }
    expected = {str(k): n for k, n, *_ in candidates()}
    if approved != expected:
        raise ValueError("specialty_decor checks.csv is incomplete")
    info = {}
    for k, name, _, w, h, _ in candidates():
        info[k] = [name, w, h, name in CEILING_NAMES]
        shutil.copy(IMG / f"Item_{k}.png", OUT / f"icon_{k}.png")
    (OUT / "info.json").write_text(json.dumps(info))
    (OUT / "pack_specialty_decor.gd").write_text("""extends SceneTree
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
\t\tif bool(data[3]):
\t\t\tmesh.set_meta("ceiling_hang", true)
\t\tif ResourceSaver.save(mesh, "res://packed/%s.res" % data[0], ResourceSaver.FLAG_COMPRESS) != OK:
\t\t\tquit(1); return
\tprint("Packed ", info.size(), " specialty decor")
\tquit()
""")
    subprocess.run(
        ["godot", "--headless", "--path", OUT, "--script", "pack_specialty_decor.gd"],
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
