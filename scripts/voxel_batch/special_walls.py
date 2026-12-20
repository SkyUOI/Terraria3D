"""Tile 241 catacomb frames and both states of tile 440 gem locks."""

import json
import math
from functools import cache

from mechanical import IMG, ROOT, audit, export_models, inventory
from PIL import Image
from topology import bridge
from trophies import join_relief

from furniture import gallery, sheet

GEMS = (1526, 1524, 1525, 1523, 1522, 1527, 3643)
BONES = {"3d3d28", "585838", "7b7b59", "91916d", "a3a387"}
OUT = ROOT / ".godot/special-walls-study"


def candidates():
    names = {k: n for k, n, *_ in inventory()}
    for s in range(9):
        yield 1417 if not s else f"1417-{s}", names[1417], 241, s, 0
    for s, k in enumerate(GEMS):
        yield k, names[k], 0, s, 0
    for state in range(2):
        for s in range(7):
            k = 3644 + s
            yield k if not state else f"{k}-gem", names[k], 440, s, state


@cache
def frame(tile, style, state):
    if tile == 0:
        p = Image.open(IMG / f"Item_{GEMS[style]}.png").convert("RGBA")
        q = p.resize((p.width // 2, p.height // 2), 0)
        if q.resize(p.size, 0).tobytes() != p.tobytes():
            raise ValueError(GEMS[style])
        return q
    width = 4 if tile == 241 else 3
    x, y = (0, 54 * style) if tile == 241 else (style * 54, state * 54)
    p = Image.new("RGBA", (16 * width, 48))
    for i in range(width):
        for j in range(3):
            a, b = x + i * 18, y + j * 18
            p.paste(sheet(tile).crop((a, b, a + 16, b + 16)), (16 * i, 16 * j))
    q = p.resize((width * 8, 24), 0)
    if q.resize(p.size, 0).tobytes() != p.tobytes():
        raise ValueError((tile, style, state))
    return q


def cut(s, x, y):
    """Normalised half thickness for the seven cuts, shared with filled locks."""
    if s == 0:  # pointed ruby
        return min(0.8, 1.25 - 0.9 * x - 0.9 * abs(y))
    if s == 1:  # octagonal sapphire
        return min(0.78, 1.15 - max(x, abs(y)), 1.55 - x - abs(y))
    if s == 2:  # tapered emerald
        return min(0.72, 1.1 - x - 0.5 * max(0, y), 1.15 - abs(y))
    if s == 3:  # rectangular topaz
        return min(0.72, 1.26 - max(x, abs(y)))
    if s == 4:  # pentagonal amethyst
        return min(0.75, 1.12 - x, 1.3 - max(0, -y) - 0.65 * x, 1.25 - y)
    if s == 5:  # diamond with a broad crown and pointed pavilion
        return min(0.78, 1.22 + y, 0.85 - x - 0.65 * y)
    return math.sqrt(max(0, 1 - x * x - y * y))  # round amber


def sculpt(t, s, state):
    q = frame(t, s, state)
    vox = []
    for r in range(q.height):
        for x in range(q.width):
            p = q.getpixel((x, r))
            if not p[3]:
                continue
            c = bytes(p[:3]).hex()
            z = q.height - 1 - r
            back = 0
            if t == 241:
                # Three stone surrounds, each with three different skeleton poses.
                a, b = min(x, 31 - x), min(r, 23 - r)
                if c in BONES:
                    skull = math.hypot(x - (22 if s % 3 == 1 else 9), r - 14)
                    depth = (
                        5 + round(math.sqrt(max(0, 13 - skull**2)))
                        if skull < 4
                        else 4 + int(p[0] > 90)
                    )
                    if r >= 18:  # protruding arm
                        depth = 9
                elif b <= 4 or a < 5:
                    depth = (7, 8, 6)[s // 3] + int(p[0] >= 75)
                else:
                    depth = 2 + int(p[0] > 30)
            elif t == 440:
                a, b = abs(x - 11.5), abs(r - 11.5)
                # Use the actual changed pixels for each distinct socket contour.
                socket = frame(t, s, 0).getpixel((x, r)) != frame(t, s, 1).getpixel(
                    (x, r)
                )
                if socket:
                    depth = (
                        5 + max(1, round(7 * cut(s, a / 8, (r - 11.5) / 8)))
                        if state
                        else 2
                    )
                elif a + b >= 16:
                    depth = 6 + int(p[0] + p[1] + p[2] > 340)
                else:
                    depth = 4 + int(max(a, b) < 10)
            else:
                # Loose gems have two faceted faces and pivot on the girdle.
                u = abs((x + 0.5) * 2 / q.width - 1)
                v = (r + 0.5) * 2 / q.height - 1
                depth = max(1, round(min(q.size) * 0.5 * cut(s, u, v)))
                back = depth
            for y in range(-depth, back):
                color = c
                if t == 241 and c in BONES and y >= -2:
                    color = "201c1c"
                elif t == 440 and state and y >= -2 and socket:
                    color = bytes(frame(t, s, 0).getpixel((x, r))[:3]).hex()
                vox.append([x, y, z, color])
    return bridge(vox)[0]


def main():
    OUT.mkdir(exist_ok=True)
    for flag in ["furniture", "mask"]:
        (OUT / f"{flag}.flag").touch()
    images, vox, mesh, slices, rows = {}, {}, {}, {}, []
    for k, n, t, s, state in candidates():
        images[k] = frame(t, s, state)
        vox[k] = sculpt(t, s, state)
        mesh[k], edges = join_relief(vox[k], images[k].height)
        if edges:
            slices[k] = edges
        family = (
            "crypt" if t == 241 else "gem" if not t else "filled" if state else "empty"
        )
        rows.append(
            {
                "id": k,
                "name": n,
                "tile": t,
                "style": s,
                "family": family,
                "stage": 2 if isinstance(k, str) else 1,
                "status": "built",
            }
        )
    (OUT / "slice_edges.json").write_text(json.dumps(slices))
    export_models(OUT, list(images), list(images.values()), mesh, "catalog.gd.txt")
    audit(rows, images, vox, OUT, spacing=40)
    gallery(
        rows,
        images,
        OUT,
        {
            "crypt": "地下墓穴",
            "gem": "大宝石",
            "empty": "空宝石锁",
            "filled": "已嵌入宝石",
        },
        [1417, "1417-5", 3644, "3644-gem", 1524, 1527, "3646-gem", "3650-gem"],
        title="地下墓穴、宝石锁和大宝石",
        caption_gap=14,
        zoom=True,
    )


if __name__ == "__main__":
    main()
