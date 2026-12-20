"""Bake the remaining switchable light styles, both poses, from the tile and flame pages."""

import csv
import json
import re
import shutil
import subprocess
import sys
from functools import cache
from pathlib import Path

import lights
from furniture_sets import INDEX, bind_inlays, export_items
from mechanical import IMG, ROOT, SRC, audit, export_models
from PIL import Image, ImageChops
from statues import join_diagonals
from topology import bridge

from furniture import gallery

OUT = ROOT / ".godot/lighting-sets-study"
INSTALLED = {
    33: {*range(4, 17), 22, 23, 24},
    34: {7, 11, 12, 15, 18, 19, 21, 28, 29, 31, 32},
    42: {10, 11, 12, *range(14, 24), 25},
    93: {1, 2, *range(4, 10), 11, 12, 14, 15, 16, 22, 24},
    100: {*range(1, 17), 23, 24},
}
PAGE = {33: 64, 34: 37, 42: 56, 93: 37, 100: 56}
GROUPS = {"hanging": (34, 42), "standing": (33, 93, 100)}


def candidates(group):
    path = INDEX / "items.json"
    data = json.loads(path.read_text()) if path.exists() else export_items()
    for r in data:
        t, s = r["createTile"], r["placeStyle"]
        if t in GROUPS[group] and s not in INSTALLED[t]:
            yield r["type"], r["name"], t, s


@cache
def scanner(tile):
    data = (SRC / "Graphics/Light/TileLightScanner.cs").read_text()
    return data.split(f"\n\t\t\t\tcase {tile}:")[-1].split("\n\t\t\t\t\t}")[0]


def color(t, s):
    block = scanner(t)
    label = f"case {s}:"
    rgb = block.split(label if label in block else "default:", 1)[1].split("break;")[0]
    if "Main.demonTorch" in rgb:
        return [0.5, 0.3, 1.0]
    if "GetShimmerBaseColor" in rgb:
        # LiquidRenderer.GetShimmerBaseColor at wave zero.
        return [
            min(1, (a + (b - a) * 0.1) * 1.5)
            for a, b in zip(
                (0.64705884, 26 / 51, 14 / 15), (41 / 51, 41 / 51, 1), strict=True
            )
        ]
    values = [
        float(a) / float(b or 1)
        for a, b in re.findall(r"[RGB] = ([0-9.]+)f(?: / ([0-9.]+)f)?;", rgb)
    ]
    if len(values) != 3:
        raise ValueError((t, s, rgb))
    return values


def frames(t, s):
    _, w, h, flame, _ = lights.SPEC[t]
    height = 20 if t == 33 else 16
    page, row = divmod(s, PAGE[t])

    def cut(sheet, off=0):
        p = Image.new("RGBA", (16 * w, height * h))
        for x in range(w):
            for y in range(h):
                i = (page * 2 * w + off * w + x) * 18
                j = (row * h + y) * (height + 2)
                p.paste(sheet.crop((i, j, i + 16, j + height)), (16 * x, height * y))
        return p

    sheet = lights.atlas(f"Tiles_{t}")
    lit = cut(sheet)
    off = cut(sheet, 1)
    bbox = ImageChops.lighter(lit.getchannel("A"), off.getchannel("A")).getbbox()
    if not bbox or not lit.getbbox() or not off.getbbox():
        raise ValueError((t, s, "empty"))
    l, u, r, b = bbox
    bounds = (l // 2 * 2, u // 2 * 2, (r + 1) // 2 * 2, (b + 1) // 2 * 2)

    def down(p):
        source = p.crop(bounds)
        return source.resize((source.width // 2, source.height // 2), 0)

    on, dark, fire = down(lit), down(off), down(cut(lights.atlas(f"Flame_{flame}")))
    glow = []
    for x in range(on.width):
        for y in range(on.height):
            p = on.getpixel((x, y))
            if p[3] and (p != dark.getpixel((x, y)) or fire.getpixel((x, y))[3]):
                glow.append((x, on.height - y - 1))
    # Translucent fixtures can change on every pixel. Keep their dark metal
    # outlines non-emissive instead of washing out the entire silhouette.
    occupied = [
        (x, on.height - y - 1)
        for x in range(on.width)
        for y in range(on.height)
        if on.getpixel((x, y))[3]
    ]
    if len(glow) == len(occupied):
        levels = {
            key: sum(on.getpixel((key[0], on.height - 1 - key[1]))[:3])
            for key in occupied
        }
        median = sorted(levels.values())[len(levels) // 2]
        glow = [
            key
            for key in occupied
            if levels[key] >= median and levels[key] > min(levels.values())
        ]
    return on, dark, glow


def build(group, pose):
    out = OUT / group / pose
    out.mkdir(exist_ok=True, parents=True)
    for flag in ("mask", "furniture"):
        (out / f"{flag}.flag").touch()
    images, rows, emit, vox, volumes, edges = {}, [], {}, {}, {}, {}
    panes = {}
    for k, n, t, s in candidates(group):
        lit, dark, glow = frames(t, s)
        if not glow:
            raise ValueError(n)
        q = images[k] = dark if pose == "off" else lit

        cells = vox[k] = lights.sculpt(q, t)
        for cell in cells:
            col = q.getpixel((cell[0], q.height - 1 - cell[2]))
            if 0 < col[3] < 255:
                cell[3] = bytes(col).hex()
        volume, levels = join_diagonals(cells, q.height)
        volumes[k] = bridge(volume)[0]
        if k in (3894, 5696, 6073, 2227):
            volumes[k], levels = bind_inlays(volumes[k], levels, q.height)
        if pose == "on":
            emit[k] = sorted(
                {
                    (x, j)
                    for x, z in glow
                    for j, a in enumerate((levels or range(q.height + 1))[:-1])
                    if int(a) == z
                }
            )
        if pose == "off" and n == "GlassChandelier":
            # The off frame draws glass in two blue tones. Leave its metal rim opaque.
            panes[k] = sorted(
                {(x, j) for x, _, j, c in volumes[k] if c in ("3e7994", "57adbd")}
            )
        if levels:
            edges[k] = levels
        rows.append(
            {
                "id": k,
                "name": n,
                "tile": t,
                "style": s,
                "family": str(t),
                "stage": 1,
                "status": "built",
            }
        )
    (out / "panes.json").write_text(json.dumps(panes))
    (out / "emit.json").write_text(json.dumps(emit))
    (out / "slice_edges.json").write_text(json.dumps(edges))
    export_models(out, list(images), list(images.values()), volumes, "catalog.gd.txt")
    # Cloud Lamp deliberately consists of three floating clouds in both frames.
    audit(rows, images, vox, out, spacing=40, components={5966: 3})
    picks = [r["id"] for r in rows if r["status"] == "visual_review"]
    if picks:
        gallery(
            rows,
            images,
            out,
            {str(t): lights.SPEC[t][0] for t in GROUPS[group]},
            picks[:: max(1, len(picks) // 8)][:8],
            zoom=True,
            title="灯具 · " + group + " · " + pose,
        )
    print(group, pose, len(rows), len(picks), flush=True)
    return len(rows) - len(picks)


def pack(group, install=False):
    folder = OUT / group
    expected = {str(k): n for k, n, t, s in candidates(group)}
    for pose in ("on", "off"):
        with (folder / pose / "checks.csv").open() as f:
            verified = {
                row["id"]: row["name"]
                for row in csv.DictReader(f)
                if row["status"] == "visual_review"
            }
        if verified != expected:
            raise ValueError(f"{group}/{pose} is incomplete")
    info = {}
    out = folder / "on"
    (out / "off").mkdir(exist_ok=True)
    for k, name, t, s in candidates(group):
        q, _, glow = frames(t, s)
        x, z = [sum(v) / len(v) + 0.5 for v in zip(*glow)]
        info[k] = [name, color(t, s), [x - q.width / 2, z], *lights.SPEC[t][1:3]]
        shutil.copy(IMG / f"Item_{k}.png", out / f"icon_{k}.png")
        shutil.copy(folder / "off" / f"{k}.glb", out / "off" / f"{k}.glb")
    (out / "info.json").write_text(json.dumps(info))
    shutil.copy(Path(__file__).with_name("pack_lights.gd.txt"), out / "pack.gd")
    subprocess.run(
        ["godot", "--headless", "--path", out, "--script", "pack.gd"],
        check=True,
        timeout=90,
    )
    if install:
        for n in expected.values():
            shutil.copy(out / "packed" / f"{n}.res", ROOT / "src/furniture/placed")


if __name__ == "__main__":
    if len(sys.argv) > 1 and sys.argv[1] in ("pack", "install"):
        for group in GROUPS:
            pack(group, sys.argv[1] == "install")
        raise SystemExit
    errors = sum(
        build(group, pose)
        for group in (sys.argv[1:] or GROUPS)
        for pose in ("on", "off")
    )
    if errors:
        raise SystemExit(f"Unresolved: {errors}")
