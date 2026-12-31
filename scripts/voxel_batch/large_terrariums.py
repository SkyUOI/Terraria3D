"""Sculpt 41 vanilla Large 6x3 Critter Terrarium Cages (bunnies, squirrels, birds, ducks, aquatic tanks)."""

import csv
import json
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

OUT = ROOT / ".godot/large-terrariums-study"
FAMILIES = {
    "land": "陆地与宝石动物生态箱 (6×3)",
    "bird": "鸟类与水禽生态箱 (6×3)",
    "aquatic": "水族生态箱 (6×3)",
}
BIRD_KEYS = (
    "Bird",
    "Jay",
    "Cardinal",
    "Duck",
    "Owl",
    "Grebe",
    "Seagull",
    "Macaw",
    "Toucan",
    "Cockatiel",
)
AQUATIC_KEYS = ("Seahorse", "Pufferfish")


def _family(name):
    if any(k in name for k in AQUATIC_KEYS):
        return "aquatic"
    if any(k in name for k in BIRD_KEYS):
        return "bird"
    return "land"


def candidates():
    path = INDEX / "items.json"
    data = json.loads(path.read_text()) if path.exists() else export_items()
    rows = []
    for r in data:
        t, nm = r["createTile"], r["name"]
        if t < 0 or not nm.endswith("Cage"):
            continue
        img_path = ROOT / f"vanilla-resource/Images/Tiles_{t}.png"
        if not img_path.exists():
            continue
        with Image.open(img_path) as im:
            w = im.size[0]
        if w in (108, 324):
            rows.append((r["type"], nm, t, 6, 3, _family(nm)))
    rows.sort(key=lambda x: (x[5], x[2], x[0]))
    return rows


def frame(tile, w=6, h=3):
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
    if bbox and bbox[1] > 0:
        q = q.crop((0, bbox[1], q.width, q.height))
    return q


def _row_fill(row, a, b, x):
    inner = [row[i] for i in range(a + 1, b) if row[i][3]]
    if not inner:
        return row[x]
    t = (x - a) / max(1, b - a)
    return inner[min(len(inner) - 1, max(0, round(t * (len(inner) - 1))))]


def sculpt(q):
    """Sculpt a chamfered 3D rectangular 6x3 glass terrarium (depth 14) with translucent panels."""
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
            dist_edge = min(x - a, b - x)
            half = 7 if dist_edge >= 2 else (6 if dist_edge == 1 else 5)
            fill = _row_fill(row, a, b, x)
            for d in range(-half, half):
                if d == -half:
                    col = c
                elif d == half - 1:
                    col = row[b - (x - a)] if row[b - (x - a)][3] else fill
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
    for k, name, t, w, h, fam in candidates():
        q = images[k] = frame(t, w, h)
        cells = vox[k] = sculpt(q)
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
    audit(rows, images, vox, OUT, spacing=64)
    picks = [r["id"] for r in rows if r["status"] == "visual_review"]
    if picks:
        sample = picks[:: max(1, len(picks) // 8)][:8]
        furniture.gallery(
            rows,
            images,
            OUT,
            FAMILIES,
            sample,
            zoom=True,
            title="大型动物生态箱 · 41 款 6×3 立体模型",
        )
    print("large_terrariums", len(rows), "reviewed", len(picks), flush=True)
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
        raise ValueError("large_terrariums checks.csv is incomplete")
    info = {}
    for k, name, _, w, h, _ in candidates():
        info[k] = [name, w, h]
        shutil.copy(IMG / f"Item_{k}.png", OUT / f"icon_{k}.png")
    (OUT / "info.json").write_text(json.dumps(info))
    (OUT / "pack_large_terrariums.gd").write_text("""extends SceneTree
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
\tprint("Packed ", info.size(), " large terrariums")
\tquit()
""")
    subprocess.run(
        ["godot", "--headless", "--path", OUT, "--script", "pack_large_terrariums.gd"],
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
