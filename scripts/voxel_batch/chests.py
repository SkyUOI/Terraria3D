"""Unmodeled containers from WorldGen.GetItemDrop_Chests and TileDrawing."""

import argparse
import csv
import json
import re
import zipfile

from mechanical import ROOT, SRC, audit, export_models, inventory
from PIL import Image
from statues import join_diagonals
from topology import bridge

from furniture import gallery, sheet

OUT = ROOT / ".godot/chests-study"
TRAPPED = ROOT / ".godot/trapped-study"
TRAP_PICKS = (3665, 3672, 3682, 3694, 3700, 3701, 3886, 6131)
LABELS = {"round": "拱盖", "trim": "装饰盖", "flat": "平盖", "other": "桶形"}
PICKS = (343, 681, 1531, 2616, 3884, 3988, 4153, 6118)


def candidates(trapped=False):
    if trapped:
        names = {
            int(k): n
            for n, k in re.findall(
                r"public const short (Fake_\w+) = (\d+);",
                (SRC / "ID/ItemID.cs").read_text(),
            )
        }
        yield from drops("FakeChests", (441, 468), names, set())
        return
    names = {i: n for i, n, *_ in inventory()}
    built = (ROOT / "scripts/build_chest_models.py").read_text()
    existing = {
        int(k)
        for key, k in re.findall(r'"(chest_\w+)":\s*\(\s*(\d+),', built)
        if (ROOT / f"src/furniture/{key}.glb").exists()
    }
    yield from drops("Chests", (21, 467), names, existing)


def drops(method, tiles, names, existing):
    code = (
        (SRC / "WorldGen.cs")
        .read_text()
        .split(f"public static int GetItemDrop_{method}(int style, bool secondType)")[1]
        .split("return num;")[0]
    )
    second, first = code.split("else {")
    # Chest.Initialize substitutes key icons for locked variants. Only the
    # first (unlocked) occurrence of a drop represents a separate item.
    seen = set(existing)
    for tile, part in zip(tiles, (first, second), strict=True):
        default = int(re.search(r"num = (\d+);\s*switch", part)[1])
        styles = {0: default}
        styles.update(
            {int(s): int(k) for s, k in re.findall(r"case (\d+):\s*num = (\d+);", part)}
        )
        for style, k in styles.items():
            if k in seen:
                continue
            seen.add(k)
            yield k, names[k], tile, style


def frame(tile, style, state):
    p = Image.new("RGBA", (32, 34))
    for j, h in enumerate((16, 18)):
        for i in range(2):
            x, y = style * 36 + i * 18, state * 38 + j * 18
            p.paste(sheet(tile).crop((x, y, x + 16, y + h)), (16 * i, 16 * j))
    q = p.resize((16, 17), 0)
    # Five trap frames contain a split-colour 2x2 texel. Use the same
    # nearest centre sample as the other tiles, never average colours.
    if (tile, style, state) in {(441, s, f) for s in (20, 21) for f in (1, 2)} | {
        (468, 12, 1)
    }:
        if q.resize(p.size, 0).getchannel("A").tobytes() != p.getchannel("A").tobytes():
            raise ValueError("Trap alpha changed")
    elif q.resize(p.size, 0).tobytes() != p.tobytes():
        raise ValueError((tile, style, state))
    return q


def family(q, k):
    if k in (343, 348):
        return "other"
    top = [next((r for r in range(17) if q.getpixel((x, r))[3]), 17) for x in range(16)]
    if min(top) < 2 or top[3] < top[7]:
        return "trim"
    if top[3] == top[7] and top[12] == top[8]:
        return "flat"
    return "round"


def sculpt(q, state, kind, k):
    # Y points into the chest, hinge on the rear edge. A rim at the top
    # of the fixed body binds the lid to the back in each of the three poses.
    vox = []
    top = q.getbbox()[1]
    rim = 8
    dark = min((c for _, c in q.getcolors() if c[3]), key=lambda c: sum(c[:3]))
    for r in range(top, 17):
        row = [x for x in range(16) if q.getpixel((x, r))[3]]
        for x in row:
            c = q.getpixel((x, r))
            edge = min(x - row[0], row[-1] - x)
            strap = x in (2, 3, 12, 13)
            if k == 343 and (not state or r >= 5):
                depth = [3, 5, 6, 7, 8, 8, 8, 8][min(x, 15 - x)]
                if r in (4, 5, 13, 14):
                    depth += 1
                lo, hi = -depth, depth
            elif r < (
                5 if kind == "other" else 10 if k == 2748 and state == 2 else rim
            ):
                taper = max(0, 4 - (r - top)) if kind == "round" else int(r == top)
                if kind == "trim":
                    taper = max(0, 3 - r)
                if state == 0:
                    lo, hi = -6 + taper, 6 - taper
                elif state == 1:
                    lo, hi = -3 + (r - top) // 2, 6
                else:
                    lo, hi = 3 + (r - top) // 4, 7
                if edge == 0 or strap:
                    lo -= 1
                if 6 <= x <= 9 and r >= 6:
                    lo -= 1
            else:
                lo, hi = -6, 6
                if r in (8, 15) or edge == 0 or strap:
                    lo -= 1
                if r in (8, 15) or edge == 0:
                    hi += 1
                if 6 <= x <= 9 and r <= 10:
                    lo -= 1
            # Six isolated snow particles in the last trap frame are flecks,
            # not full-depth sections of the chest.
            if k == 5818 and state == 2 and r <= 10 and (x < 4 or x > 11):
                vox.append([x, -2, 16 - r, bytes(c[:3] if c[3] == 255 else c).hex()])
                continue
            for y in range(lo, hi):
                color = c
                if state and (5 if kind == "other" else 8) <= r <= 13:
                    inner = 4 if kind == "other" else 2
                    # Openwork panels can have only one-pixel connections.
                    # Leave their edge posts continuous around the cutouts.
                    if k in (2617, 2748):
                        if k == 2617 and edge >= 1 and -4 <= y < 4:
                            continue
                    elif inner <= x <= 15 - inner and -4 <= y < 4:
                        continue
                if lo < y < hi - 1:
                    if state and r >= 8 and -5 <= y <= 4 and 1 <= x <= 14:
                        color = dark
                    elif edge == 0:
                        sample = q.getpixel((max(0, min(15, y + 8)), r))
                        if sample[3]:
                            color = sample
                    elif r < rim and not state and not strap:
                        sample = q.getpixel((x, min(7, top + abs(y) // 2 + 1)))
                        if sample[3]:
                            color = sample
                vox.append(
                    [x, y, 16 - r, bytes(color[:3] if color[3] == 255 else color).hex()]
                )
    return bridge(vox)[0]


def mesh_for(vox, k, state):
    cells, edges = join_diagonals(vox, 17)
    if k == 2748 and state == 2:
        # The glass highlight at x=3..4, row 10 is completely detached
        # in the atlas. Extend its lower lip into the left frame, below
        # pixel centres, keeping the transparent space above the joint.
        edges = edges or list(range(18))
        layer = edges.index(6)
        if edges[layer + 1] > 6.25:
            edges.insert(layer + 1, 6.25)
            cells = [[x, y, z + int(z > layer), c] for x, y, z, c in cells]
            cells.extend([[x, y, z + 1, c] for x, y, z, c in cells if z == layer])
        color = next(c for x, y, z, c in cells if x == 3 and z == layer and y == 0)
        cells.extend([[2, y, layer, color] for y in (-1, 0)])
    return cells, edges


def profile_for(k):
    # Reuse the openwork treatment of the corresponding flesh and glass chests.
    return {3696: 2617, 3700: 2748}.get(k, k)


def build(state, trapped=False):
    out = (TRAPPED if trapped else OUT) / ("", "ajar", "open")[state]
    out.mkdir(exist_ok=True, parents=True)
    for flag in ("furniture", "mask"):
        (out / f"{flag}.flag").touch()
    images, vox, mesh, slices, rows = {}, {}, {}, {}, []
    for k, n, t, s in candidates(trapped):
        q = images[k] = frame(t, s, state)
        profile = profile_for(k)
        kind = family(frame(t, s, 0), profile)
        vox[k] = sculpt(q, state, kind, profile)
        mesh[k], edges = mesh_for(vox[k], profile, state)
        if edges:
            slices[k] = edges
        rows.append(
            {
                "id": k,
                "name": n,
                "tile": t,
                "style": s,
                "family": kind,
                "stage": 1,
                "status": "built",
            }
        )
    (out / "slice_edges.json").write_text(json.dumps(slices))
    export_models(out, list(images), list(images.values()), mesh, "catalog.gd.txt")
    audit(
        rows,
        images,
        vox,
        out,
        spacing=40,
        components={5818: 7} if trapped and state == 2 else 1,
    )


def present(trapped=False):
    root = TRAPPED if trapped else OUT
    states = (root, root / "ajar", root / "open")
    entries = list(candidates(trapped))
    title = "机关箱" if trapped else "储物箱"
    strips = []
    for state in (2, 1, 0):
        out = states[state]
        with (out / "checks.csv").open() as f:
            rows = list(csv.DictReader(f))
        for r in rows:
            r["id"] = int(r["id"])
        if [r["id"] for r in rows if r["status"] == "visual_review"] != [
            k for k, *_ in entries
        ]:
            raise ValueError(f"Check geometry: {out}")
        images = {k: frame(t, s, state) for k, n, t, s in entries}
        alternate = (
            {k: [strips[1][k], strips[0][k]] for k in images} if not state else None
        )
        strips.append(
            gallery(
                rows,
                images,
                out,
                LABELS,
                TRAP_PICKS if trapped else PICKS,
                zoom=True,
                title=f"{title} · {len(entries)} 款",
                alternate=alternate,
                caption_gap=14,
            )
        )
    # Compare the same four examples vertically at the same camera angle.
    with Image.open(root / "sample.png") as sample:
        width, height = sample.width, sample.height // 2
    comparison = Image.new("RGB", (width, 3 * height))
    for index, out in enumerate(states):
        with Image.open(out / "sample.png") as sample:
            comparison.paste(sample.crop((0, 0, width, height)), (0, index * height))
    comparison.save(root / "states.png")
    with zipfile.ZipFile(
        root / ("trapped.zip" if trapped else "chests.zip"), "w", zipfile.ZIP_DEFLATED
    ) as archive:
        for k, n, *_ in entries:
            for label, out in zip(("closed", "ajar", "open"), states, strict=True):
                archive.write(out / f"{k}.glb", f"{k}_{n}/{label}.glb")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--trapped", action="store_true")
    args = parser.parse_args()
    for state in range(3):
        build(state, args.trapped)
    present(args.trapped)
