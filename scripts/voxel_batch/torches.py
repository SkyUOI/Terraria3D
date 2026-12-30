"""Sculpt all 24 vanilla Torches (Tile 4) at 1px fine-voxel resolution (0.03125m/voxel).

Each torch matches its authentic vanilla 1.4.6.2 Tiles_4.png silhouette, ornate sconce/holder
anatomy, and 4-stop Flame_0.png color ramp, baked as:
- Lit pose: 2-surface ArrayMesh (Surface 0 shaded shaft/sconce + Surface 1 emissive 3D flame)
- Unlit pose (off_mesh): watertight 1-surface empty shaft/sconce with charred/dark wick
"""

import itertools
import json
import math
import shutil
import subprocess
import sys
from pathlib import Path

from furniture_sets import INDEX, export_items
from mechanical import IMG, ROOT
from PIL import Image

OUT = ROOT / ".godot/torches-study"
VOXEL_SCALE = 0.03125  # 1 fine voxel = 1 vanilla screen pixel = BlockSize / 16

# Exact vanilla 1.4.6.2 TorchID.cs base RGB values (dynamic styles 7/14/23 use midpoints).
TORCH_COLORS = {
    0: [1.0, 0.95, 0.8],
    1: [0.0, 0.1, 1.3],
    2: [1.0, 0.1, 0.1],
    3: [0.0, 1.0, 0.1],
    4: [0.9, 0.0, 0.9],
    5: [1.4, 1.4, 1.4],
    6: [0.9, 0.9, 0.0],
    7: [0.75, 0.3, 0.75],
    8: [1.0, 1.6, 0.5],
    9: [0.75, 0.85, 1.4],
    10: [1.0, 0.5, 0.0],
    11: [1.4, 1.4, 0.7],
    12: [0.75, 1.35, 1.5],
    13: [0.95, 0.75, 1.3],
    14: [1.0, 0.65, 0.9],
    15: [1.0, 0.0, 1.0],
    16: [1.4, 0.85, 0.55],
    17: [0.25, 1.3, 0.8],
    18: [0.95, 0.4, 1.4],
    19: [1.4, 0.7, 0.5],
    20: [1.25, 0.6, 1.2],
    21: [0.75, 1.45, 0.9],
    22: [0.3, 0.78, 1.2],
    23: [0.9, 0.65, 1.1],
}


def _godot_bin():
    local = ROOT / "specified_godot/bin/godot.linuxbsd.editor.x86_64.mono"
    return str(local) if local.exists() else "godot"


def candidates():
    path = INDEX / "items.json"
    data = json.loads(path.read_text()) if path.exists() else export_items()
    rows = [r for r in data if r["createTile"] == 4]
    rows.sort(key=lambda r: (r["placeStyle"], r["type"]))
    for r in rows:
        yield r["type"], r["name"], 4, r["placeStyle"]


def _lum(rgb):
    return 0.299 * rgb[0] + 0.587 * rgb[1] + 0.114 * rgb[2]


def _extract_palettes():
    """Extract sorted shaft & 4-stop Flame_0 hex palettes directly from vanilla 1.4.6.2 sheets."""
    t4 = Image.open(IMG / "Tiles_4.png").convert("RGBA")
    f0 = Image.open(IMG / "Flame_0.png").convert("RGBA")
    palettes = {}
    for s in range(24):
        off = t4.crop((66, s * 22, 86, s * 22 + 20)).resize((10, 10), 0)
        fl = f0.crop((0, s * 22, 20, s * 22 + 20)).resize((10, 10), 0)
        shaft = sorted(
            {
                off.getpixel((x, y))[:3]
                for x in range(10)
                for y in range(10)
                if off.getpixel((x, y))[3] > 0
            },
            key=_lum,
        )
        flame = sorted(
            {
                fl.getpixel((x, y))[:3]
                for x in range(10)
                for y in range(10)
                if fl.getpixel((x, y))[3] > 0
            },
            key=_lum,
        )
        sh = [bytes(c).hex() for c in shaft]
        flh = [bytes(c).hex() for c in flame]
        while len(sh) < 4:
            sh.append(sh[-1])
        while len(flh) < 4:
            flh.append(flh[-1])
        # Keep ShimmerTorch's iconic pastel violet -> orchid -> sky -> aqua ramp distinct from white.
        if s == 23:
            sh = ["2f1d69", "4c129a", "8612a9", "8b52d2", "81b2ff", "f498db"]
            flh = ["a32fd2", "d54be0", "81b2ff", "55e6b3"]
        palettes[s] = (sh, flh)
    return palettes


def _pick(ramp, frac):
    idx = max(0, min(len(ramp) - 1, round(frac * (len(ramp) - 1))))
    return ramp[idx]


class TorchCanvas:
    """Centered 3D voxel sculptor: (0, 0) is the vertical axis, z=0 sits flush on the floor."""

    def __init__(self):
        self.cells = {}  # (x, y, z) -> (hex_color, is_flame)

    def put(self, x, y, z, color, *, flame=False, overwrite=True):
        key = (int(x), int(y), int(z))
        if not overwrite and key in self.cells:
            return
        self.cells[key] = (color, bool(flame))

    def ring_layer(
        self, z, radius, color_fn, *, chamfer=True, hollow=False, flame=False
    ):
        r = int(radius)
        for x in range(-r, r + 1):
            for y in range(-r, r + 1):
                if chamfer and r >= 2 and abs(x) == r and abs(y) == r:
                    continue
                if (
                    hollow
                    and abs(x) < r
                    and abs(y) < r
                    and not (chamfer and r >= 2 and abs(x) == r - 1 and abs(y) == r - 1)
                ):
                    continue
                self.put(x, y, z, color_fn(x, y, z), flame=flame)

    def tube(self, pts, color_fn, *, flame=False):
        """Swept discrete voxel stroke between (x, y, z, r) control points."""
        for (x0, y0, z0, r0), (x1, y1, z1, r1) in itertools.pairwise(pts):
            steps = max(2, int(max(abs(x1 - x0), abs(y1 - y0), abs(z1 - z0)) * 3))
            for i in range(steps + 1):
                t = i / steps
                cx = x0 + (x1 - x0) * t
                cy = y0 + (y1 - y0) * t
                cz = z0 + (z1 - z0) * t
                rad = r0 + (r1 - r0) * t
                ir = max(0, math.ceil(rad))
                for dx in range(-ir, ir + 1):
                    for dy in range(-ir, ir + 1):
                        for dz in range(-ir, ir + 1):
                            if dx * dx + dy * dy + dz * dz <= rad * rad + 0.35:
                                px, py, pz = (
                                    round(cx + dx),
                                    round(cy + dy),
                                    round(cz + dz),
                                )
                                self.put(
                                    px, py, pz, color_fn(px, py, pz, t), flame=flame
                                )

    def seal_manifold(self):
        """Seal edge-only / vertex-only diagonal contacts so bmesh stays 100% manifold."""
        edge_diags = (
            (1, 1, 0),
            (1, -1, 0),
            (1, 0, 1),
            (1, 0, -1),
            (0, 1, 1),
            (0, 1, -1),
        )
        for _ in range(12):
            added = 0
            for x, y, z in list(self.cells):
                val = self.cells[(x, y, z)]
                for dx, dy, dz in edge_diags:
                    nb = (x + dx, y + dy, z + dz)
                    if nb not in self.cells:
                        continue
                    o1 = (x + dx, y, z) if dx else (x, y + dy, z)
                    o2 = (x, y + dy, z) if (dx and dy) else (x, y, z + dz)
                    if o1 not in self.cells and o2 not in self.cells:
                        filler = (
                            o1
                            if (o1[0] ** 2 + o1[1] ** 2) <= (o2[0] ** 2 + o2[1] ** 2)
                            else o2
                        )
                        nb_val = self.cells[nb]
                        self.cells[filler] = val if not val[1] else nb_val
                        added += 1
            for x, y, z in list(self.cells):
                val = self.cells[(x, y, z)]
                for dx in (-1, 1):
                    for dy in (-1, 1):
                        for dz in (-1, 1):
                            nb = (x + dx, y + dy, z + dz)
                            if nb not in self.cells:
                                continue
                            adj = (
                                (x + dx, y, z),
                                (x, y + dy, z),
                                (x, y, z + dz),
                                (x + dx, y + dy, z),
                                (x + dx, y, z + dz),
                                (x, y + dy, z + dz),
                            )
                            if not any(p in self.cells for p in adj):
                                nb_val = self.cells[nb]
                                fill_val = val if not val[1] else nb_val
                                self.cells[(x, y, z + dz)] = fill_val
                                self.cells[(x + dx, y, z + dz)] = fill_val
                                added += 1
            if not added:
                break

        for _ in range(8):
            comps = self._components()
            if len(comps) <= 1:
                break
            comps.sort(key=len, reverse=True)
            main_set = comps[0]
            for small in comps[1:]:
                best = None
                for a in small:
                    for b in main_set:
                        d = abs(a[0] - b[0]) + abs(a[1] - b[1]) + abs(a[2] - b[2])
                        if best is None or d < best[0]:
                            best = (d, a, b)
                _, a, b = best
                val = self.cells[a]
                cx, cy, cz = a
                while (cx, cy, cz) != b:
                    if cx != b[0]:
                        cx += 1 if b[0] > cx else -1
                    elif cy != b[1]:
                        cy += 1 if b[1] > cy else -1
                    elif cz != b[2]:
                        cz += 1 if b[2] > cz else -1
                    if (cx, cy, cz) not in self.cells:
                        self.cells[(cx, cy, cz)] = val

    def _components(self):
        todo = set(self.cells)
        comps = []
        while todo:
            seed = todo.pop()
            comp = {seed}
            stack = [seed]
            while stack:
                x, y, z = stack.pop()
                for dx, dy, dz in (
                    (1, 0, 0),
                    (-1, 0, 0),
                    (0, 1, 0),
                    (0, -1, 0),
                    (0, 0, 1),
                    (0, 0, -1),
                ):
                    nb = (x + dx, y + dy, z + dz)
                    if nb in todo:
                        todo.remove(nb)
                        comp.add(nb)
                        stack.append(nb)
            comps.append(comp)
        return comps

    def to_list(self):
        return [
            [x, y, z, col, int(fl)]
            for (x, y, z), (col, fl) in sorted(self.cells.items())
        ]


def _wood_vertical_grain(ramp):
    """Smooth Terraria vertical wood grain: rich warm core on flat faces, dark oak bevel on vertical corners."""
    edge_dark = _pick(ramp, 0.14)
    edge_mid = _pick(ramp, 0.36)
    wood_mid = _pick(ramp, 0.72)
    wood_hi = _pick(ramp, 0.96)

    def fn(x, y, z):
        # 4 vertical corners carry dark oak edge definition (matching vanilla 2D dark outline!)
        if abs(x) == 1 and abs(y) == 1:
            return edge_dark if z < 8 else edge_mid
        # Flat cardinal faces show continuous smooth warm vertical wood planks
        if x == 0 or y == 0:
            if z in (3, 7) and (x == 1 or y == -1):
                return wood_mid
            return wood_hi if (x == 0 and y >= 0) or (y == 0 and x >= 0) else wood_mid
        return wood_mid

    return fn


def _crystal_faceted_shade(ramp):
    """Smooth vertical jewel/crystal shading without horizontal zebra striping."""
    deep = _pick(ramp, 0.12)
    mid = _pick(ramp, 0.48)
    bright = _pick(ramp, 0.78)
    spec = _pick(ramp, 1.0)

    def fn(x, y, z):
        ax, ay = abs(x), abs(y)
        # Bright vertical facet ridge along center planes (x==0 or y==0)
        if ax == 0 or ay == 0:
            if z >= 6:
                return spec if (ax + ay <= 1 or z == 8) else bright
            return bright if z >= 3 else mid
        # Deeper jewel tone along chamfered diagonal corners
        if ax == ay:
            return deep if z < 4 else mid
        return bright if z >= 7 else mid

    return fn


def _add_sculpted_flame(
    c: TorchCanvas, fl_ramp, base_z, *, height=7, wide=False, alpha_tips=False
):
    """Sculpt a graceful 3D teardrop flame with visible blazing inner heart on all 4 sides."""
    rim, outer, mid, core = fl_ramp[0], fl_ramp[1], fl_ramp[2], fl_ramp[3]
    tip_suffix = "cc" if alpha_tips else ""

    # Level 0 (base_z): tucked cleanly inside wick socket
    for x in range(-1, 2):
        for y in range(-1, 2):
            c.put(x, y, base_z, core if (x == 0 or y == 0) else mid, flame=True)

    # Level 1 (base_z + 1): lower flame belly — blazing hot core visible right at cardinal centers!
    for x in range(-2, 3):
        for y in range(-2, 3):
            d = abs(x) + abs(y)
            if d > (3 if not wide else 4):
                continue
            if abs(x) == 2 and abs(y) == 2:
                continue
            if x == 0 or y == 0:
                # Cardinal center stripe shows the bright yellow/white inner heart!
                col = core if abs(x) + abs(y) <= 2 else mid
            elif d == 2:
                col = mid
            else:
                col = outer + tip_suffix
            c.put(x, y, base_z + 1, col, flame=True)

    # Level 2 (base_z + 2): widest vibrant flame heart framed by vivid outer tongues
    for x in range(-2, 3):
        for y in range(-2, 3):
            d = abs(x) + abs(y)
            if d > 3:
                continue
            if x == 0 or y == 0:
                col = core if abs(x) + abs(y) <= 2 else mid
            elif d == 2:
                col = mid
            else:
                col = outer + tip_suffix
            c.put(x, y, base_z + 2, col, flame=True)
    if wide:
        for sx, sy in ((2, 0), (-2, 0), (0, 2), (0, -2)):
            c.put(sx, sy, base_z + 2, mid, flame=True)

    # Level 3 (base_z + 3): graceful inward taper with delicate curling side flame tongues
    for x in range(-1, 2):
        for y in range(-1, 2):
            if x == 0 or y == 0:
                col = core if (x == 0 and y == 0) else mid
            else:
                col = outer + tip_suffix
            c.put(x, y, base_z + 3, col, flame=True)
    c.put(2, 0, base_z + 3, outer + tip_suffix, flame=True)
    c.put(-2, 0, base_z + 3, rim + tip_suffix, flame=True)
    c.put(0, 2, base_z + 3, outer + tip_suffix, flame=True)
    c.put(0, -2, base_z + 3, rim + tip_suffix, flame=True)

    # Level 4 (base_z + 4): slender tapered flame neck
    c.put(0, 0, base_z + 4, core, flame=True)
    for sx, sy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        c.put(
            sx,
            sy,
            base_z + 4,
            mid if sx >= 0 and sy >= 0 else outer + tip_suffix,
            flame=True,
        )

    # Level 5 (base_z + 5): rising flame wisp
    c.put(0, 0, base_z + 5, mid, flame=True)
    c.put(1, 0, base_z + 5, outer + tip_suffix, flame=True)
    c.put(0, 1, base_z + 5, outer + tip_suffix, flame=True)

    # Level 6..height-1: crisp 1x1 pointed flame tip
    c.put(0, 0, base_z + 6, outer + tip_suffix, flame=True)
    if height >= 8:
        c.put(0, 0, base_z + 7, rim + tip_suffix, flame=True)


def _sculpt_slender_wood(c: TorchCanvas, sh, lit):
    """Style 0 (Torch) & Style 15 (PinkTorch): classic slender vertical-grain handle + charred collar."""
    grain = _wood_vertical_grain(sh)
    dark = _pick(sh, 0.05)
    charred = _pick(sh, 0.25)
    rim = _pick(sh, 0.88)
    # Neat tapered point at z=0..1
    c.put(0, 0, 0, dark)
    for x in (-1, 0, 1):
        for y in (-1, 0, 1):
            if abs(x) + abs(y) <= 1:
                c.put(x, y, 1, grain(x, y, 1))
    # Slender vertical-grain 3x3 wooden shaft z=2..9
    for z in range(2, 10):
        for x in (-1, 0, 1):
            for y in (-1, 0, 1):
                c.put(x, y, z, grain(x, y, z))
    # Subtle charred top collar at z=9..10
    for sx, sy in ((2, 0), (-2, 0), (0, 2), (0, -2)):
        c.put(sx, sy, 9, dark)
    for x in (-1, 0, 1):
        for y in (-1, 0, 1):
            c.put(
                x,
                y,
                10,
                charred
                if (x == 0 and y == 0)
                else (rim if abs(x) + abs(y) == 1 else dark),
            )
    if not lit:
        # Authentic rounded wooden/charred top cap matching Tiles_4 column 3
        c.put(0, 0, 11, rim)
        for sx, sy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            c.put(sx, sy, 11, charred)
    return 11


def _sculpt_diamond_crystal(c: TorchCanvas, sh, lit):
    """Styles 2 (Red), 9 (Ice), 10 (Orange): sleek vertically-faceted diamond-gem rod."""
    crys = _crystal_faceted_shade(sh)
    dark = _pick(sh, 0.08)
    mid = _pick(sh, 0.45)
    hi = _pick(sh, 0.98)
    c.put(0, 0, 0, dark)
    for z in range(1, 4):
        c.ring_layer(z, 1, crys, chamfer=False)
    # Smooth diamond crystal belly z=4..8
    for z in (4, 8):
        for x in range(-2, 3):
            for y in range(-2, 3):
                if abs(x) + abs(y) <= 2:
                    c.put(x, y, z, crys(x, y, z))
    for z in range(5, 8):
        c.ring_layer(z, 2, crys, chamfer=True)
    # Flared top jewel bezel z=9..10
    c.ring_layer(9, 2, crys, chamfer=True, hollow=True)
    c.ring_layer(
        9, 1, lambda x, y, z: dark if (x == 0 and y == 0) else mid, chamfer=False
    )
    for sx, sy in ((2, 0), (-2, 0), (0, 2), (0, -2)):
        c.put(sx, sy, 10, hi)
    if not lit:
        c.put(0, 0, 10, dark)
    return 10


def _sculpt_chalice_gem(c: TorchCanvas, sh, lit, *, wings=3, starburst=False):
    """Styles 1 (Blue), 3 (Green), 4 (Purple), 5 (White), 6 (Yellow), 20 (Hallowed), 23 (Shimmer)."""
    crys = _crystal_faceted_shade(sh)
    dark = _pick(sh, 0.08)
    bright = _pick(sh, 0.80)
    hi = _pick(sh, 1.0)
    # Slender tapered pedestal stem z=0..5
    c.put(0, 0, 0, dark)
    for z in range(1, 3):
        for x in (-1, 0, 1):
            for y in (-1, 0, 1):
                if abs(x) + abs(y) <= 1:
                    c.put(x, y, z, crys(x, y, z))
    for z in range(3, 6):
        c.ring_layer(z, 1, crys, chamfer=False)
    # Flared ornate gem chalice z=6..9
    for x in range(-2, 3):
        for y in range(-2, 3):
            if abs(x) + abs(y) <= 2:
                c.put(x, y, 6, crys(x, y, 6))
    for z in (7, 8):
        c.ring_layer(z, 2, crys, chamfer=True)
    c.ring_layer(9, 2, crys, chamfer=True, hollow=True)
    c.ring_layer(8, 1, lambda x, y, z: dark, chamfer=False)
    # Flared cardinal crystal wings cradling the flame (wide V-chalice silhouette like Tiles_4!)
    for sx, sy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        c.put(sx * 3, sy * 3, 8, bright)
        c.put(sx * 3, sy * 3, 9, hi)
        if wings >= 3:
            c.put(sx * 3, sy * 3, 10, hi)
            if sx != 0:
                c.put(sx * 4, 0, 9, bright)
                c.put(sx * 4, 0, 10, hi)
    if starburst:
        for sx in (-2, 2):
            for sy in (-2, 2):
                c.put(sx, sy, 7, bright)
                c.put(sx, sy, 8, hi)
    if not lit:
        c.put(0, 0, 9, dark)
    return 9


def _sculpt_demon_torch(c: TorchCanvas, sh, lit):
    """Style 7 (DemonTorch): dark obsidian pedestal + twin tall curved obsidian demon horns."""
    obs_dark = sh[0]
    obs_mid = _pick(sh, 0.32)
    indigo = sh[2] if len(sh) > 2 else obs_mid
    accent = _pick(sh, 0.78)
    hi = sh[-1]
    c.put(0, 0, 0, obs_dark)
    c.ring_layer(
        1,
        1,
        lambda x, y, z: obs_dark if abs(x) + abs(y) > 1 else obs_mid,
        chamfer=False,
    )
    for z in range(2, 5):
        c.ring_layer(
            z,
            1,
            lambda x, y, z: indigo if (x == 0 or y == 0) else obs_dark,
            chamfer=False,
        )
    c.ring_layer(
        5,
        2,
        lambda x, y, z: obs_mid if abs(x) + abs(y) <= 2 else obs_dark,
        chamfer=True,
    )
    c.ring_layer(
        6,
        2,
        lambda x, y, z: accent if abs(x) == 2 or abs(y) == 2 else obs_mid,
        chamfer=True,
    )
    c.ring_layer(
        7, 2, lambda x, y, z: obs_mid if abs(x) + abs(y) > 1 else obs_dark, chamfer=True
    )
    c.ring_layer(
        8,
        2,
        lambda x, y, z: indigo if abs(x) == 2 or abs(y) == 2 else obs_dark,
        chamfer=True,
    )
    c.ring_layer(9, 2, lambda x, y, z: obs_mid, chamfer=True, hollow=True)
    c.ring_layer(8, 1, lambda x, y, z: obs_dark, chamfer=False)
    for side in (-1, 1):
        horn_pts = [
            (side * 2.0, 0.0, 7.0, 1.0),
            (side * 3.8, 0.0, 9.0, 0.9),
            (side * 4.8, 0.0, 11.8, 0.75),
            (side * 4.6, 0.0, 14.5, 0.45),
            (side * 4.0, 0.0, 15.5, 0.2),
        ]
        c.tube(
            horn_pts,
            lambda x, y, z, t: (
                hi if (t > 0.72 and y == 0) else (obs_dark if t > 0.4 else obs_mid)
            ),
        )
        c.put(0, side * 3, 8, obs_dark)
        c.put(0, side * 3, 9, accent)
        c.put(0, side * 3, 10, obs_dark)
    return 9


def _sculpt_claw_sconce(c: TorchCanvas, sh, lit, *, arch_down=False, four_claws=True):
    """Styles 8 (Cursed), 11 (Ichor), 18 (Corrupt), 19 (Crimson): horned/clawed organic sconces."""
    dark = sh[0]
    mid = _pick(sh, 0.42)
    bright = _pick(sh, 0.76)
    hi = sh[-1]
    c.put(0, 0, 0, dark)
    for z in range(1, 5):
        c.ring_layer(
            z,
            1,
            lambda x, y, z: dark if (abs(x) == 1 and abs(y) == 1) else mid,
            chamfer=False,
        )
    for z in range(5, 9):
        c.ring_layer(
            z, 2, lambda x, y, z: bright if (x == 0 or y == 0) else mid, chamfer=True
        )
    c.ring_layer(
        9,
        2,
        lambda x, y, z: bright if abs(x) + abs(y) >= 2 else dark,
        chamfer=True,
        hollow=True,
    )
    c.ring_layer(8, 1, lambda x, y, z: dark, chamfer=False)

    dirs = ((1, 0), (-1, 0), (0, 1), (0, -1)) if four_claws else ((1, 0), (-1, 0))
    for dx, dy in dirs:
        if arch_down:
            # Corrupt (#18) & Crimson (#19): thick gothic arched shoulder ribs curving outward & downward
            pts = [
                (dx * 2.0, dy * 2.0, 8.2, 1.15),
                (dx * 3.6, dy * 3.6, 8.8, 1.0),
                (dx * 4.6, dy * 4.6, 7.2, 0.65),
                (dx * 4.8, dy * 4.8, 6.2, 0.35),
            ]
        else:
            # Cursed (#8) & Ichor (#11): upward curving gripping claws cradling the flame!
            reach = 4.1 if dx != 0 else 3.2
            top_z = 12.6 if dx != 0 else 11.2
            pts = [
                (dx * 2.0, dy * 2.0, 7.2, 0.95),
                (dx * reach, dy * reach, 9.5, 0.75),
                (dx * (reach - 0.5), dy * (reach - 0.5), top_z, 0.45),
            ]
        c.tube(
            pts, lambda x, y, z, t: hi if t > 0.65 else (bright if t > 0.25 else mid)
        )
    if not four_claws:
        for side in (-1, 1):
            c.tube(
                [
                    (0.0, side * 2.0, 8.0, 0.9),
                    (0.0, side * 3.4, 8.4, 0.65),
                    (0.0, side * 3.8, 7.0, 0.35),
                ],
                lambda x, y, z, t: bright if t < 0.6 else dark,
            )
    return 9


def _sculpt_winged_sconce(c: TorchCanvas, sh, lit, *, prismatic=False):
    """Styles 12 (Ultrabright) & 14 (Rainbow): wide upturned winged crescent chalice."""
    dark = sh[0]
    mid = _pick(sh, 0.40)
    bright = _pick(sh, 0.75)
    hi = sh[-1]
    c.put(0, 0, 0, dark)
    for z in range(1, 5):
        c.ring_layer(
            z, 1, lambda x, y, z: mid if (x == 0 or y == 0) else dark, chamfer=False
        )
    for z in range(5, 8):
        c.ring_layer(
            z,
            2,
            lambda x, y, z: (
                _pick(sh, ((abs(x) + abs(y) + z // 2) % 4) / 3.0) if prismatic else mid
            ),
            chamfer=True,
        )
    c.ring_layer(
        8, 2, lambda x, y, z: bright if abs(x) + abs(y) >= 2 else dark, chamfer=True
    )
    c.ring_layer(9, 2, lambda x, y, z: hi, chamfer=True, hollow=True)
    for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        reach = 4.4 if dx != 0 else 3.4
        top_z = 11.6 if dx != 0 else 10.6
        pts = [
            (dx * 2.0, dy * 2.0, 7.0, 0.9),
            (dx * (reach * 0.8), dy * (reach * 0.8), 8.6, 0.75),
            (dx * reach, dy * reach, top_z, 0.45),
        ]
        c.tube(
            pts,
            lambda x, y, z, t: _pick(
                sh,
                (0.35 + 0.65 * t)
                if not prismatic
                else ((abs(x) + abs(y) + z // 2) % 5) / 4.0,
            ),
        )
    return 9


def _sculpt_bone_torch(c: TorchCanvas, sh, lit):
    """Style 13 (BoneTorch): ivory bone handle with crossed 3D skeletal crossbar and knuckle knobs."""
    dark = sh[0]
    shade = _pick(sh, 0.38)
    bone = _pick(sh, 0.72)
    ivory = sh[-1]
    c.put(0, 0, 0, dark)
    for z in range(1, 10):
        c.ring_layer(
            z, 1, lambda x, y, z: ivory if (x == 0 or y == 0) else shade, chamfer=False
        )
    for sx, sy in ((2, 0), (-2, 0)):
        c.put(sx, sy, 1, bone)
    for x in range(-3, 4):
        for z in (6, 7):
            c.put(x, 0, z, ivory if z == 7 else bone)
            c.put(x, 1, z, shade)
            c.put(x, -1, z, shade)
    for side in (-4, 4):
        for dy in (-1, 0, 1):
            for dz in (5, 6, 7, 8):
                if abs(dy) + (1 if dz in (5, 8) else 0) <= 1:
                    c.put(side, dy, dz, ivory if dz in (6, 7) else bone)
    for sy in (-3, 3):
        for dz in (6, 7):
            c.put(0, sy, dz, ivory)
            c.put(1, sy, dz, shade)
            c.put(-1, sy, dz, shade)
    c.ring_layer(
        10, 1, lambda x, y, z: dark if (x == 0 and y == 0) else bone, chamfer=False
    )
    if not lit:
        c.put(0, 0, 11, dark)
    return 10


def _sculpt_desert_torch(c: TorchCanvas, sh, lit):
    """Style 16 (DesertTorch): carved golden sandstone goblet brazier."""
    dark = sh[0]
    mid = _pick(sh, 0.45)
    sand = _pick(sh, 0.75)
    gold = sh[-1]
    c.put(0, 0, 0, dark)
    c.ring_layer(
        1, 1, lambda x, y, z: dark if abs(x) + abs(y) > 1 else mid, chamfer=False
    )
    for z in range(2, 5):
        c.ring_layer(
            z, 1, lambda x, y, z: sand if (x == 0 or y == 0) else mid, chamfer=False
        )
    c.ring_layer(5, 2, lambda x, y, z: mid, chamfer=True)
    for z in range(6, 9):
        c.ring_layer(
            z,
            2 if z < 8 else 3,
            lambda x, y, z: (
                gold
                if (z == 8 and (x == 0 or y == 0))
                else (sand if abs(x) != abs(y) else mid)
            ),
            chamfer=True,
        )
    c.ring_layer(
        9,
        3,
        lambda x, y, z: gold if (x == 0 or y == 0) else sand,
        chamfer=True,
        hollow=True,
    )
    c.ring_layer(9, 1, lambda x, y, z: dark, chamfer=False)
    for sx, sy in ((3, 0), (-3, 0), (0, 3), (0, -3)):
        c.put(sx, sy, 10, gold)
    return 10


def _sculpt_coral_torch(c: TorchCanvas, sh, lit):
    """Style 17 (CoralTorch): smooth vertical coral-pink stem forking into branching coral prongs."""
    dark = sh[0]
    magenta = sh[1]
    coral = _pick(sh, 0.62)
    peach = _pick(sh, 0.85)
    pink = sh[-1]
    c.put(0, 0, 0, dark)
    for z in range(1, 6):
        c.ring_layer(
            z,
            1,
            lambda x, y, z: (
                peach if (x == 0 or y == 0) else (coral if z >= 3 else magenta)
            ),
            chamfer=False,
        )
    c.ring_layer(
        6, 2, lambda x, y, z: coral if abs(x) + abs(y) <= 2 else magenta, chamfer=True
    )
    c.ring_layer(
        7, 2, lambda x, y, z: peach if (x == 0 or y == 0) else coral, chamfer=True
    )
    for side in (-1, 1):
        c.tube(
            [
                (side * 1.5, 0.0, 6.5, 0.85),
                (side * 3.0, 0.0, 9.2, 0.7),
                (side * 3.5, 0.0, 11.5, 0.45),
            ],
            lambda x, y, z, t: pink if t > 0.72 else (peach if t > 0.35 else coral),
        )
        c.tube(
            [(0.0, side * 1.5, 6.5, 0.75), (0.0, side * 2.8, 9.8, 0.45)],
            lambda x, y, z, t: pink if t > 0.6 else coral,
        )
    c.ring_layer(8, 1, lambda x, y, z: dark, chamfer=False)
    return 9


def _sculpt_jungle_torch(c: TorchCanvas, sh, lit):
    """Style 21 (JungleTorch): rich mahogany wood U-cradle with glowing lime Jungle Spore buds."""
    # Separate mahogany wood stops from green moss/spore stops (exact vanilla Tiles_4 style 21 colors).
    wood_dark = "261617"
    wood_mid = "522f31"
    wood_hi = "915155"
    wood_light = "a36368"
    moss_dark = "0c2202"
    moss_green = "28650d"
    spore_glow = "8def22"
    c.put(0, 0, 0, wood_dark)
    for z in range(1, 6):
        c.ring_layer(
            z,
            1,
            lambda x, y, z: wood_hi if (x == 0 or y == 0) else wood_dark,
            chamfer=False,
        )
    for z in (6, 7):
        c.ring_layer(
            z,
            2,
            lambda x, y, z: (
                moss_green
                if (z == 7 and abs(x) + abs(y) == 3)
                else (wood_light if (x == 0 or y == 0) else wood_mid)
            ),
            chamfer=True,
        )
    c.ring_layer(
        8,
        2,
        lambda x, y, z: wood_hi if abs(x) + abs(y) == 2 else moss_dark,
        chamfer=True,
        hollow=True,
    )
    c.ring_layer(8, 1, lambda x, y, z: wood_dark, chamfer=False)
    for side in (-1, 1):
        for z in (8, 9, 10, 11):
            c.put(side * 3, 0, z, spore_glow if z in (9, 10) else wood_mid)
            c.put(side * 3, 1, z, moss_green if z == 9 else wood_dark)
            c.put(side * 3, -1, z, moss_green if z == 9 else wood_dark)
        c.put(0, side * 3, 8, wood_mid)
        c.put(0, side * 3, 9, spore_glow)
        c.put(0, side * 3, 10, wood_hi)
    return 9


def _sculpt_mushroom_torch(c: TorchCanvas, sh, lit):
    """Style 22 (MushroomTorch): pale stem, gill collar, and glowing-blue domed mushroom cap."""
    cap_dark = "111244"
    stem_dark = "2c281c"
    cap_blue = "2c2fb0"
    stem_mid = "7a7454"
    cap_bright = "5f6eff"
    stem_hi = "968f6e"
    c.put(0, 0, 0, stem_dark)
    for z in range(1, 7):
        c.ring_layer(
            z,
            1,
            lambda x, y, z: stem_hi if (x == 0 or y == 0) else stem_mid,
            chamfer=False,
        )
    c.ring_layer(
        7, 2, lambda x, y, z: stem_hi if (x == 0 or y == 0) else stem_mid, chamfer=True
    )
    c.ring_layer(8, 2, lambda x, y, z: stem_mid, chamfer=True)
    c.ring_layer(
        9,
        2,
        lambda x, y, z: cap_blue if abs(x) + abs(y) >= 2 else cap_dark,
        chamfer=True,
    )
    c.ring_layer(
        10,
        2,
        lambda x, y, z: cap_bright if (x == 0 or y == 0) else cap_blue,
        chamfer=True,
    )
    c.ring_layer(
        11,
        1,
        lambda x, y, z: cap_bright if (x == 0 and y == 0) else cap_blue,
        chamfer=False,
    )
    if not lit:
        c.put(0, 0, 12, cap_bright)
    return 11


def build_torch_voxels(style, palettes, *, lit=True):
    """Build centered fine-voxel model for torch style 0..23."""
    sh, fl = palettes[style]
    c = TorchCanvas()

    if style in (0, 15):
        flame_z = _sculpt_slender_wood(c, sh, lit)
        wide = False
    elif style in (2, 9, 10):
        flame_z = _sculpt_diamond_crystal(c, sh, lit)
        wide = False
    elif style in (1, 3, 4, 6, 20, 23):
        flame_z = _sculpt_chalice_gem(
            c, sh, lit, wings=3 if style in (1, 3, 6, 23) else 2
        )
        wide = style in (3, 23)
    elif style == 5:
        flame_z = _sculpt_chalice_gem(c, sh, lit, wings=2, starburst=True)
        wide = False
    elif style == 7:
        flame_z = _sculpt_demon_torch(c, sh, lit)
        wide = False
    elif style in (8, 11):
        flame_z = _sculpt_claw_sconce(c, sh, lit, arch_down=False, four_claws=True)
        wide = True
    elif style in (18, 19):
        flame_z = _sculpt_claw_sconce(c, sh, lit, arch_down=True, four_claws=False)
        wide = False
    elif style in (12, 14):
        flame_z = _sculpt_winged_sconce(c, sh, lit, prismatic=(style == 14))
        wide = True
    elif style == 13:
        flame_z = _sculpt_bone_torch(c, sh, lit)
        wide = False
    elif style == 16:
        flame_z = _sculpt_desert_torch(c, sh, lit)
        wide = True
    elif style == 17:
        flame_z = _sculpt_coral_torch(c, sh, lit)
        wide = False
    elif style == 21:
        flame_z = _sculpt_jungle_torch(c, sh, lit)
        wide = False
    elif style == 22:
        flame_z = _sculpt_mushroom_torch(c, sh, lit)
        wide = False
    else:
        flame_z = _sculpt_slender_wood(c, sh, lit)
        wide = False

    if lit:
        flame_h = 8 if style in (12, 14) else 7
        _add_sculpted_flame(
            c,
            fl,
            flame_z,
            height=flame_h,
            wide=wide,
            alpha_tips=False,
        )

    c.seal_manifold()
    flame_pts = [(x, y, z) for (x, y, z), (_, is_fl) in c.cells.items() if is_fl]
    if flame_pts:
        ax = sum(p[0] for p in flame_pts) / len(flame_pts)
        ay = sum(p[2] + 0.5 for p in flame_pts) / len(flame_pts)
    else:
        ax, ay = 0.0, float(flame_z + 2)
    return c.to_list(), [ax, ay], float(flame_z)


def _run_blender(work_dir: Path):
    here = Path(__file__).resolve().parent
    with (work_dir / "blender.log").open("w") as log:
        subprocess.run(
            [
                "blender",
                "-t",
                "4",
                "-b",
                "--factory-startup",
                "--python-exit-code",
                "1",
                "-P",
                str(here / "bake_fine_torches.py"),
            ],
            cwd=work_dir,
            stdout=log,
            stderr=subprocess.STDOUT,
            check=True,
            timeout=180,
        )


def build_and_pack(*, install=False):
    palettes = _extract_palettes()
    on_dir = OUT / "fine_on"
    off_dir = OUT / "fine_off"
    on_dir.mkdir(parents=True, exist_ok=True)
    off_dir.mkdir(parents=True, exist_ok=True)

    on_vox = {}
    off_vox = {}
    info = {}
    items = list(candidates())
    for k, name, _, style in items:
        key = str(k)
        lv, anchor, flame_base_z = build_torch_voxels(style, palettes, lit=True)
        ov, _, _ = build_torch_voxels(style, palettes, lit=False)
        on_vox[key] = lv
        off_vox[key] = ov
        info[key] = [
            name,
            TORCH_COLORS.get(style, [1.0, 0.95, 0.8]),
            anchor,
            style,
            VOXEL_SCALE,
            flame_base_z,
        ]
        shutil.copy(IMG / f"Item_{k}.png", on_dir / f"icon_{k}.png")

    (on_dir / "voxels_fine.json").write_text(json.dumps(on_vox))
    (off_dir / "voxels_fine.json").write_text(json.dumps(off_vox))

    print("Baking 24 fine lit torches in Blender...", flush=True)
    _run_blender(on_dir)
    print("Baking 24 fine unlit torches in Blender...", flush=True)
    _run_blender(off_dir)

    for label, d in (("on", on_dir), ("off", off_dir)):
        checks = json.loads((d / "checks.json").read_text())
        bad = [
            (k, g)
            for k, g in checks.items()
            if g["components"] != 1
            or g["bad_edges"]
            or g["bad_vertices"]
            or (label == "on" and not g["has_flame"])
        ]
        print(f"Audit {label}: {len(checks)} torches, issues={len(bad)}", flush=True)
        if bad:
            for k, g in bad[:8]:
                print("  BAD", k, g, flush=True)
            raise SystemExit(f"Manifold check failed on {label}: {len(bad)} torches")

    (on_dir / "off").mkdir(exist_ok=True)
    for k, _, _, _ in items:
        shutil.copy(off_dir / f"{k}.glb", on_dir / "off" / f"{k}.glb")
    (on_dir / "info.json").write_text(json.dumps(info))
    shutil.copy(
        Path(__file__).with_name("pack_torches.gd.txt"), on_dir / "pack_torches.gd"
    )
    subprocess.run(
        [
            _godot_bin(),
            "--headless",
            "--path",
            str(on_dir),
            "--script",
            "pack_torches.gd",
        ],
        check=True,
        timeout=90,
    )
    if install:
        for _, name, _, _ in items:
            shutil.copy(on_dir / "packed" / f"{name}.res", ROOT / "src/items/models")
        print(
            f"Installed {len(items)} fine dual-state torches to src/items/models/",
            flush=True,
        )


if __name__ == "__main__":
    do_install = len(sys.argv) > 1 and sys.argv[1] == "install"
    build_and_pack(install=do_install)
