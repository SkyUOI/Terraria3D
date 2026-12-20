"""Sculpt all 23 vanilla Potted Trees, Potted Palms/Bamboos, and Hanging Pots (Tiles 547, 548, 591)."""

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

OUT = ROOT / ".godot/potted-plants-study"
SPECS = {
    547: ("盆栽树", 2, 5),
    548: ("盆栽棕榈与竹", 3, 6),
    591: ("悬挂吊盆", 2, 3),
}


def candidates():
    path = INDEX / "items.json"
    data = json.loads(path.read_text()) if path.exists() else export_items()
    rows = [r for r in data if r["createTile"] in SPECS]
    rows.sort(key=lambda r: (r["createTile"], r["placeStyle"], r["type"]))
    for r in rows:
        yield r["type"], r["name"], r["createTile"], r["placeStyle"]


def frame(tile, style):
    _, w, h = SPECS[tile]
    sheet = lights.atlas(f"Tiles_{tile}")
    raw = Image.new("RGBA", (w * 16, h * 16))
    for tx in range(w):
        for ty in range(h):
            x = (style * w + tx) * 18
            y = ty * 18
            raw.paste(sheet.crop((x, y, x + 16, y + 16)), (tx * 16, ty * 16))
    q = raw.resize((w * 8, h * 8), 0)
    # Trim empty top rows so 6-tile-tall palms (48px) fit inside the 48px audit frame while staying bottom-anchored.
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


def sculpt(q, tile):
    """Sculpt rotational 3D terracotta pots, cylindrical trunks/chains, and rounded 3D foliage."""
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
            norm = (2 * x - a - b) / max(1, span)
            rad = math.sqrt(max(0.0, 1.0 - norm * norm))

            if tile == 547:
                # 16x40: terracotta pot (y>=28), trunk/canopy above.
                if y >= 28:
                    depth = min(span, 10)
                elif span <= 4:
                    depth = min(span, 4)
                else:
                    depth = min(span, 12)
            elif tile == 548:
                # 24x48: planter pot (y>=34), slender bamboo/palm trunks, broad canopy.
                if y >= 34:
                    depth = min(span, 12)
                elif span <= 4:
                    depth = min(span, 4)
                else:
                    depth = min(span, 10)
            else:
                # 591 (16x24): hanging chain at top (y<=6), ceramic pot, trailing herbs.
                if y <= 6 and span <= 3:
                    depth = min(span, 2)
                elif 7 <= y <= 16:
                    depth = min(span, 10)
                else:
                    depth = min(span, 8)

            half = max(1, round(rad * depth / 2.0))
            fill = _row_fill(row, a, b, x)
            for d in range(-half, half):
                if d == -half:
                    col = c
                else:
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
                vox.append([x, d, h - 1 - y, bytes(col[:3]).hex()])
    return lights._seal_nonmanifold(bridge(vox)[0], q)


def _components_2d(q):
    pts = {
        (x, y)
        for x in range(q.width)
        for y in range(q.height)
        if q.getpixel((x, y))[3]
    }
    seen, count = set(), 0
    for p in pts:
        if p in seen:
            continue
        count += 1
        stack = [p]
        seen.add(p)
        while stack:
            x, y = stack.pop()
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                nb = (x + dx, y + dy)
                if nb in pts and nb not in seen:
                    seen.add(nb)
                    stack.append(nb)
    return count


def build():
    OUT.mkdir(exist_ok=True, parents=True)
    for flag in ("mask", "wide"):
        (OUT / f"{flag}.flag").touch()
    images, rows, vox, volumes, edges = {}, [], {}, {}, {}
    for k, name, t, s in candidates():
        q = images[k] = frame(t, s)
        cells = vox[k] = sculpt(q, t)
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
                "family": str(t),
                "stage": 1,
                "status": "built",
            }
        )
    (OUT / "slice_edges.json").write_text(json.dumps(edges))
    export_models(OUT, list(images), list(images.values()), volumes, "catalog.gd.txt")
    audit(rows, images, vox, OUT, spacing=64)
    picks = [r["id"] for r in rows if r["status"] == "visual_review"]
    if picks:
        preferred = [4430, 4432, 4435, 4437, 4439, 4902, 4859, 4866]
        sample = [k for k in preferred if k in picks] or picks[:8]
        furniture.gallery(
            rows,
            images,
            OUT,
            {str(t): label for t, (label, _, _) in SPECS.items()},
            sample,
            zoom=True,
            title="盆栽与吊盆 · 23 款植物模型",
            caption_gap=12,
        )
    print("potted_plants", len(rows), "reviewed", len(picks), flush=True)
    return len(rows) - len(picks)


def pack(install=False):
    with (OUT / "checks.csv").open() as f:
        approved = {
            r["id"]: r["name"]
            for r in csv.DictReader(f)
            if r["status"] == "visual_review"
        }
    expected = {str(k): n for k, n, _, _ in candidates()}
    if approved != expected:
        raise ValueError("potted_plants checks.csv is incomplete")
    info = {}
    for k, name, t, _ in candidates():
        _, w, h = SPECS[t]
        info[k] = [name, w, h, t == 591]
        shutil.copy(IMG / f"Item_{k}.png", OUT / f"icon_{k}.png")
    (OUT / "info.json").write_text(json.dumps(info))
    (OUT / "pack_plants.gd").write_text("""extends SceneTree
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
\t\tif data[3]:
\t\t\tmesh.set_meta("ceiling_hang", true)
\t\tif ResourceSaver.save(mesh, "res://packed/%s.res" % data[0], ResourceSaver.FLAG_COMPRESS) != OK:
\t\t\tquit(1); return
\tprint("Packed ", info.size(), " potted plants")
\tquit()
""")
    subprocess.run(
        ["godot", "--headless", "--path", OUT, "--script", "pack_plants.gd"],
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
