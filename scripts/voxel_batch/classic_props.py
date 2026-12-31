"""Sculpt 30 iconic classic Terraria props: Piggy Bank, Safe, Throne, Lamp Post, Lights, Fireworks, Pumps & Party Props."""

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

OUT = ROOT / ".godot/classic-props-study"
FAMILIES = {
    "classic": "经典家居与储存 (猪猪存钱罐、保险箱、王座等)",
    "light": "经典灯具与装饰灯 (路灯、南瓜灯、迪斯科球等)",
    "contraption": "烟花火箭、派对装置与水泵",
}

# (item_id, name, tile, style, w, h, family)
ITEMS = [
    # Classic furniture & storage (6)
    (87, "PiggyBank", 29, 0, 2, 1, "classic"),
    (346, "Safe", 97, 0, 2, 2, "classic"),
    (355, "Throne", 102, 0, 3, 4, "classic"),
    (1869, "Present", 36, 0, 1, 1, "classic"),
    (222, "ClayPot", 78, 0, 1, 1, "classic"),
    (171, "Sign", 55, 0, 2, 2, "classic"),
    # Classic lights & ceiling props (11)
    (341, "LampPost", 92, 0, 1, 6, "light"),
    (1813, "JackOLantern", 35, 0, 2, 2, "light"),
    (344, "ChineseLantern", 95, 0, 2, 2, "light"),
    (347, "SkullLantern", 98, 0, 2, 2, "light"),
    (488, "DiscoBall", 126, 0, 2, 2, "light"),
    (714, "PlatinumCandelabra", 173, 0, 2, 2, "light"),
    (713, "PlatinumCandle", 174, 0, 1, 1, "light"),
    (148, "WaterCandle", 49, 0, 1, 1, "light"),
    (596, "BlueLight", 149, 0, 1, 1, "light"),
    (597, "RedLight", 149, 1, 1, 1, "light"),
    (598, "GreenLight", 149, 2, 1, 1, "light"),
    # Fireworks, party props, pumps & natural decor (13)
    (951, "SnowballLauncher", 212, 0, 3, 3, "contraption"),
    (1449, "BubbleMachine", 244, 0, 3, 2, "contraption"),
    (970, "RedRocket", 216, 0, 1, 2, "contraption"),
    (971, "GreenRocket", 216, 1, 1, 2, "contraption"),
    (972, "BlueRocket", 216, 2, 1, 2, "contraption"),
    (973, "YellowRocket", 216, 3, 1, 2, "contraption"),
    (5286, "RepairedLifeCrystal", 12, 0, 2, 2, "contraption"),
    (63, "Sunflower", 27, 0, 2, 4, "contraption"),
    (581, "InletPump", 142, 0, 2, 2, "contraption"),
    (582, "OutletPump", 143, 0, 2, 2, "contraption"),
    (3744, "SillyBalloonTiedPurple", 453, 0, 2, 3, "contraption"),
    (3745, "SillyBalloonTiedGreen", 453, 1, 2, 3, "contraption"),
    (3743, "SillyBalloonTiedPink", 453, 2, 2, 3, "contraption"),
]

BOX_NAMES = {
    "Safe",
    "Throne",
    "Present",
    "Sign",
    "SnowballLauncher",
    "BubbleMachine",
    "InletPump",
    "OutletPump",
}


def candidates():
    return list(ITEMS)


def frame(tile, style, w, h):
    sheet = lights.atlas(f"Tiles_{tile}")
    raw = Image.new("RGBA", (w * 16, h * 16))
    if tile == 216:
        # Fireworks rockets are stacked vertically with 40px stride (18 + 20 + 2).
        x0, y0 = 0, style * 40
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
    if bbox and bbox[1] > 0:
        q = q.crop((0, bbox[1], q.width, q.height))
    return q


def _row_fill(row, a, b, x):
    inner = [row[i] for i in range(a + 1, b) if row[i][3]]
    if not inner:
        return row[x]
    t = (x - a) / max(1, b - a)
    return inner[min(len(inner) - 1, max(0, round(t * (len(inner) - 1))))]


def sculpt(q, name):
    """Sculpt rotational 3D lamps/balloons/rockets/pots and chamfered 3D safes/thrones/machines."""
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
                max_half = (
                    5
                    if name in ("Throne", "SnowballLauncher", "BubbleMachine")
                    else (3 if name == "Sign" else 4)
                )
                half = (
                    max_half if dist_edge >= 2 else max(2, max_half - (2 - dist_edge))
                )
            else:
                depth = span if name == "JackOLantern" else min(span, 10)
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
    for flag in ("mask", "furniture", "wide"):
        (OUT / f"{flag}.flag").touch()
    images, rows, vox, volumes, edges = {}, [], {}, {}, {}
    for k, name, t, s, w, h, fam in candidates():
        q = images[k] = frame(t, s, w, h)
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
                "style": s,
                "family": fam,
                "stage": 1,
                "status": "built",
            }
        )
    (OUT / "slice_edges.json").write_text(json.dumps(edges))
    export_models(OUT, list(images), list(images.values()), volumes, "catalog.gd.txt")
    # Preserve authentic floating candle flame (PlatinumCandle/WaterCandle) and tied balloon string (SillyBalloonTied*).
    comps = {713: 3, 148: 3, 3744: 2, 3745: 2, 3743: 2}
    audit(rows, images, vox, OUT, spacing=64, components=comps)
    picks = [r["id"] for r in rows if r["status"] == "visual_review"]
    if picks:
        preferred = [87, 346, 355, 1813, 488, 951, 5286, 63]
        sample = [k for k in preferred if k in picks] or picks[:8]
        furniture.gallery(
            rows,
            images,
            OUT,
            FAMILIES,
            sample,
            zoom=True,
            title="经典家具、灯具、烟花与派对装置 · 30 款模型",
        )
    print("classic_props", len(rows), "reviewed", len(picks), flush=True)
    return len(rows) - len(picks)


CEILING_NAMES = {"ChineseLantern", "DiscoBall"}


def pack(install=False):
    with (OUT / "checks.csv").open() as f:
        approved = {
            r["id"]: r["name"]
            for r in csv.DictReader(f)
            if r["status"] == "visual_review"
        }
    expected = {str(k): n for k, n, *_ in candidates()}
    if approved != expected:
        raise ValueError("classic_props checks.csv is incomplete")
    info = {}
    for k, name, _, _, w, h, _ in candidates():
        info[k] = [name, w, h, name in CEILING_NAMES]
        shutil.copy(IMG / f"Item_{k}.png", OUT / f"icon_{k}.png")
    (OUT / "info.json").write_text(json.dumps(info))
    (OUT / "pack_classic_props.gd").write_text("""extends SceneTree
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
\tprint("Packed ", info.size(), " classic props")
\tquit()
""")
    subprocess.run(
        ["godot", "--headless", "--path", OUT, "--script", "pack_classic_props.gd"],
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
