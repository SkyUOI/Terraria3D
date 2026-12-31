"""Sculpt the final 12 remaining static placeables: Christmas Tree, Cannons, Tall Gate, Trapdoor, Coral, Crystal & Eggs."""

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

OUT = ROOT / ".godot/final-placeables-study"
FAMILIES = {
    "centerpiece": "圣诞树与特殊大炮/传送枪站 (4 款)",
    "arch": "高门、活板门与自然/杂项摆件 (8 款)",
}

# (item_id, name, tile, col, w, h, family)
ITEMS = [
    (1873, "ChristmasTree", 171, 0, 4, 8, "centerpiece"),
    (1337, "BunnyCannon", 209, 1, 4, 3, "centerpiece"),
    (3369, "ConfettiCannon", 209, 2, 4, 3, "centerpiece"),
    (3664, "PortalGunStation", 209, 3, 4, 3, "centerpiece"),
    (3239, "Trapdoor", 387, 0, 2, 1, "arch"),
    (3240, "TallGate", 388, 0, 1, 5, "arch"),
    (275, "Coral", 81, 0, 1, 1, "arch"),
    (502, "CrystalShard", 129, 0, 1, 1, "arch"),
    (5067, "AntlionEggs", 485, 0, 2, 2, "arch"),
    (929, "Cannonball", 726, 0, 1, 1, "arch"),
    (5137, "StinkbugHousingBlocker", 630, 0, 1, 1, "arch"),
    (5138, "StinkbugHousingBlockerEcho", 631, 0, 1, 1, "arch"),
]

BOX_NAMES = {"Trapdoor", "TallGate"}


def candidates():
    return list(ITEMS)


def frame(tile, col, w, h):
    sheet = lights.atlas(f"Tiles_{tile}")
    if tile == 171:
        raw = sheet.crop((0, 0, 64, 128))
    else:
        raw = Image.new("RGBA", (w * 16, h * 16))
        x0 = col * w * 18
        for tx in range(w):
            for ty in range(h):
                raw.paste(
                    sheet.crop(
                        (x0 + tx * 18, ty * 18, x0 + tx * 18 + 16, ty * 18 + 16)
                    ),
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


def _sculpt_horizontal_barrel(q, max_d=14):
    """Sculpt side-view horizontal cannons by revolving each vertical column x around the X axis."""
    w, h = q.size
    vox = []
    for x in range(w):
        col_px = [q.getpixel((x, y)) for y in range(h)]
        for y, c in enumerate(col_px):
            if not c[3]:
                continue
            a = b = y
            while a > 0 and col_px[a - 1][3]:
                a -= 1
            while b < h - 1 and col_px[b + 1][3]:
                b += 1
            span = b - a + 1
            norm = (2 * y - a - b) / max(1, span)
            rad = math.sqrt(max(0.0, 1.0 - norm * norm))
            depth = min(span, max_d)
            half = max(1, round(rad * depth / 2.0))
            inner = [col_px[i] for i in range(a + 1, b) if col_px[i][3]]
            fill = (
                inner[
                    min(
                        len(inner) - 1,
                        max(0, round((y - a) / max(1, b - a) * (len(inner) - 1))),
                    )
                ]
                if inner
                else c
            )
            for d in range(-half, half):
                if d == -half:
                    col = c
                elif d == half - 1:
                    col = c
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


def sculpt(q, name):
    """Sculpt conical Christmas Tree, horizontal cylindrical cannons, spherical Cannonball, and sturdy gates."""
    if name in ("BunnyCannon", "ConfettiCannon", "PortalGunStation"):
        return _sculpt_horizontal_barrel(q, max_d=14 if name == "BunnyCannon" else 12)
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
                    if name.endswith(("Cannon", "Station"))
                    else (4 if name == "Trapdoor" else 3)
                )
                half = (
                    max_half if dist_edge >= 2 else max(2, max_half - (2 - dist_edge))
                )
            else:
                if name in ("ChristmasTree", "Cannonball", "AntlionEggs"):
                    depth = span
                elif name == "BunnyCannon":
                    depth = min(span, 18)
                elif name in ("ConfettiCannon", "PortalGunStation"):
                    depth = min(span, 14)
                else:
                    depth = min(span, 10)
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
    for k, name, t, col, w, h, fam in candidates():
        q = images[k] = frame(t, col, w, h)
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
                "style": col,
                "family": fam,
                "stage": 1,
                "status": "built",
            }
        )
    (OUT / "slice_edges.json").write_text(json.dumps(edges))
    export_models(OUT, list(images), list(images.values()), volumes, "catalog.gd.txt")
    # TallGate consists of 5 stacked iron gate tile segments.
    audit(rows, images, vox, OUT, spacing=64, components={3240: 5})
    picks = [r["id"] for r in rows if r["status"] == "visual_review"]
    if picks:
        sample = picks[:8]
        furniture.gallery(
            rows,
            images,
            OUT,
            FAMILIES,
            sample,
            zoom=True,
            title="第五十批收官 · 圣诞树、大炮、高门与剩余可放置物 (12 款)",
        )
    print("final_placeables", len(rows), "reviewed", len(picks), flush=True)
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
        raise ValueError("final_placeables checks.csv is incomplete")
    info = {}
    for k, name, _, _, w, h, _ in candidates():
        info[k] = [name, w, h]
        shutil.copy(IMG / f"Item_{k}.png", OUT / f"icon_{k}.png")
    (OUT / "info.json").write_text(json.dumps(info))
    (OUT / "pack_final.gd").write_text("""extends SceneTree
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
\tprint("Packed ", info.size(), " final placeables")
\tquit()
""")
    subprocess.run(
        ["godot", "--headless", "--path", OUT, "--script", "pack_final.gd"],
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
