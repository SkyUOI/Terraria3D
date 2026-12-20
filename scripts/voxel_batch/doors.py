"""Reconstruct door panels from the face (tile 11) and edge (tile 10)."""

import json
import re

from mechanical import ROOT, SRC, audit, export_models, inventory
from PIL import Image
from statues import join_diagonals
from topology import bridge

from furniture import gallery, sheet

OUT = ROOT / ".godot/doors-study"


def candidates():
    names = {k: n for k, n, *_ in inventory()}
    code = (
        (SRC / "WorldGen.cs")
        .read_text()
        .split("public static int GetDoorItem(int doorStyle)")[1]
        .split("return result;")[0]
    )
    pairs = {
        int(s): int(k) for s, k in re.findall(r"case (\d+):\s*result = (\d+);", code)
    }
    for s in range(4, 9):
        pairs[s] = 812 + s
    for s in range(20, 24):
        pairs[s] = 1709 + s - 20
    for s, k in sorted(pairs.items()):
        if k != 25:
            yield k, names[k], s


def frame(s, t):
    count = {10: 1, 11: 2}[t]
    img = Image.new("RGBA", (16 * count, 48))
    for j in range(3):
        for i in range(count):
            x = (54 if t == 10 else 72) * (s // 36) + i * 18
            y = s % 36 * 54 + j * 18
            img.paste(sheet(t).crop((x, y, x + 16, y + 16)), (16 * i, 16 * j))
    q = img.resize((8 * count, 24), 0)
    if q.resize(img.size, 0).tobytes() != img.tobytes():
        raise ValueError((s, t))
    return q


LABELS = {
    "panel": "框板门",
    "openwork": "镂空门",
    "relief": "浮雕门",
    "arched": "异形门",
}
PICKS = (650, 817, 1140, 1709, 1793, 2044, 3888, 6098)


def pixels(q, r):
    return [x for x in range(q.width) if q.getpixel((x, r))[3]]


def family(face, edge):
    if any(len(xs := pixels(face, r)) != xs[-1] - xs[0] + 1 for r in range(2, 22)):
        return "openwork"
    if any(len(pixels(face, r)) < 10 for r in (0, 23)):
        return "arched"
    if sum(len(pixels(edge, r)) > 4 for r in range(24)) >= 8:
        return "relief"
    return "panel"


def tint(c):
    return bytes(c[:3] if c[3] == 255 else c).hex()


def sculpt(face, edge, style):
    # x runs from the hinge to the latch, y from front to back. Keep the
    # full 24-pixel height including both anchor rows. No baked-in wall.
    vox = []
    for r in range(24):
        xs = pixels(face, r)
        ys = [3 - i for i in pixels(edge, r)]
        handle_row = 10 <= r <= (18 if style == 23 else 17)
        for x in xs:
            rail = min(x - xs[0], xs[-1] - x)
            knob = handle_row and xs[-1] - 3 <= x <= xs[-1] - 1
            # Project the broad relief above/below the grip onto the panel,
            # leaving a step at the perimeter and a recess inside the frame.
            bar = r in (0, 1, 11, 12, 22, 23) or (r == 9 and rail <= 3)
            depth = 2 if rail < 2 or bar else 1
            if style in (5, 6, 16, 17, 18, 23, 25, 26, 27, 32, 38, 59, 68):
                boss = abs(x - (xs[0] + xs[-1]) / 2) <= 3
            else:
                boss = rail >= 2
            if style == 37 and r in (0, 23):
                depth = 3
            elif len(ys) > 4:
                if knob or (boss and not handle_row):
                    depth = 4
                elif rail == 0 and not handle_row:
                    depth = 3
            for y in ys:
                if -depth <= y < depth:
                    vox.append([x, y, 23 - r, tint(face.getpixel((x, r)))])
    return vox if style in (4, 23) else bridge(vox)[0]


def mesh_for(vox, style):
    if style in (4, 23):
        # Handle loops touch diagonally in the side atlas. Extend the contact
        # a quarter pixel vertically, keeping the interior of the loop open.
        cells, edges = join_diagonals([[y, x, z, c] for x, y, z, c in vox], 24)
        return bridge([[x, y, z, c] for y, x, z, c in cells])[0], edges
    cells, edges = join_diagonals(vox, 24)
    if style not in (20, 65):
        return cells, edges
    # The pane highlights are isolated in the glass and office sprites.
    # Attach each to its adjacent rail just below the pixel sample.
    joins = ((13, 4, 12), (4, 20, 5)) if style == 20 else ((12, 5, 11), (5, 6, 6))
    edges = edges or list(range(25))
    for x, r, source in joins:
        layer = edges.index(23 - r)
        if edges[layer + 1] > 23 - r + 0.25:
            edges.insert(layer + 1, 23 - r + 0.25)
            cells = [[a, y, z + int(z > layer), c] for a, y, z, c in cells]
            cells.extend([[a, y, z + 1, c] for a, y, z, c in cells if z == layer])
        color = next(c for a, y, z, c in cells if a == source and y == 0 and z == layer)
        cells.extend([[x, y, layer, color] for y in (-1, 0)])
    return cells, edges


def side_audit(entries):
    # The 450-degree pass renders the closed-door edge against the mask key.
    errors = {k: 0 for k, _, _ in entries}
    for w, h in ((1280, 720), (1536, 900), (1024, 768)):
        for i, (k, _, s) in enumerate(entries):
            if i % 20 == 0:
                with Image.open(OUT / f"{w}-{i // 20}-450.png") as raw:
                    image = raw.convert("RGB")
                bg = image.getpixel((0, 0))
            edge = frame(s, 10)
            for r in range(-1, 25):
                for x in range(-1, 9):
                    point = (
                        int(w / 2 + (40 * (i % 5 - 2) + x - 3.5) * h / 160),
                        int(h / 8 + h / 4 * ((i % 20) // 5) + (r - 11.5) * h / 160),
                    )
                    opaque = (
                        max(abs(a - b) for a, b in zip(image.getpixel(point), bg)) > 4
                    )
                    expected = (
                        0 <= x < 8 and 0 <= r < 24 and edge.getpixel((x, r))[3] > 0
                    )
                    errors[k] += int(opaque != expected)
    return errors


def references(face, edge):
    pair = Image.new("RGBA", (26, 24))
    pair.paste(face, (0, 0))
    pair.paste(edge, (18, 0))
    return pair


def build():
    OUT.mkdir(exist_ok=True, parents=True)
    for flag in ("furniture", "mask", "door"):
        (OUT / f"{flag}.flag").touch()
    images, mesh, vox, edges, profiles, rows = {}, {}, {}, {}, {}, []
    for k, n, s in candidates():
        face = images[k] = frame(s, 11)
        edge = frame(s, 10)
        profiles[k] = [
            [3 - i, 23 - r, tint(edge.getpixel((i, r)))]
            for r in range(24)
            for i in pixels(edge, r)
        ]
        vox[k] = sculpt(face, edge, s)
        mesh[k], slices = mesh_for(vox[k], s)
        if slices:
            edges[k] = slices
        rows.append(
            {
                "id": k,
                "name": n,
                "tile": 10,
                "style": s,
                "family": family(face, edge),
                "stage": 1,
                "status": "built",
            }
        )
    (OUT / "slice_edges.json").write_text(json.dumps(edges))
    (OUT / "edge_colors.json").write_text(json.dumps(profiles))
    export_models(OUT, list(images), list(images.values()), mesh, "catalog.gd.txt")
    errors = side_audit(list(candidates()))
    for row in rows:
        row["side_errors"] = errors[row["id"]]
    if any(errors.values()):
        raise ValueError(errors)
    audit(rows, images, vox, OUT, spacing=40)
    if any(r["status"] != "visual_review" for r in rows):
        raise ValueError("See checks.csv for failed door geometry")
    images = {k: references(images[k], frame(s, 10)) for k, n, s in candidates()}
    gallery(rows, images, OUT, LABELS, PICKS, title="门扇 · 67 款", caption_gap=12)


if __name__ == "__main__":
    build()
