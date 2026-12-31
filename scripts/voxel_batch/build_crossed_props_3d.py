"""Reproducible 3D voxel sculptor replacing all 22 crossed-quad (X-billboard) tile models
in BlockPalette.cs plus the wild 2x2 Life Crystal heart (Tiles_12 style 0) and
Plantera's Bulb (Tiles_238) with true 3D volumetric voxel meshes.

All color palettes are sampled directly from the authentic Terraria 1.4.6.2 tile sheets
under resources/images/Tiles_*.png (no invented palettes).

Outputs:
  - .godot/tile-props-3d/<name>.json  (culled 3D voxel quads in [0, 1]^3 block space)
  - .godot/tile-props-3d/manifest.json
  - .godot/tile-props-3d/PlanteraBulb.glb (when run inside Blender or via --with-bulb)

Usage:
  .venv/bin/python scripts/voxel_batch/build_crossed_props_3d.py
  blender -b --python-exit-code 1 -P scripts/voxel_batch/build_crossed_props_3d.py -- --bulb-only
  specified_godot/bin/godot.linuxbsd.editor.x86_64.mono --headless --script scripts/voxel_batch/pack_tile_props.gd
  specified_godot/bin/godot.linuxbsd.editor.x86_64.mono --headless --script scripts/voxel_batch/pack_bosses.gd -- .godot/tile-props-3d/bulb
"""

from __future__ import annotations

import json
import math
import sys
from pathlib import Path
from typing import Any

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
IMG_DIR = ROOT / "resources/images"
OUT_DIR = ROOT / ".godot/tile-props-3d"

Rgb = tuple[int, int, int]
# Cell value: (r, g, b, glow) where glow in [0.0, 1.0] drives UV.x emissive floor in block_voxel_prop.gdshader
VoxelVal = tuple[int, int, int, float]

DIRS = (
    (1, 0, 0),
    (-1, 0, 0),
    (0, 1, 0),
    (0, -1, 0),
    (0, 0, 1),
    (0, 0, -1),
)

# Quad corners per face normal (unit cube [0,1]^3 at voxel (x,y,z)); packer enforces CW winding
FACE_QUADS: dict[tuple[int, int, int], tuple[tuple[int, int, int], ...]] = {
    (1, 0, 0): ((1, 0, 0), (1, 1, 0), (1, 1, 1), (1, 0, 1)),
    (-1, 0, 0): ((0, 0, 1), (0, 1, 1), (0, 1, 0), (0, 0, 0)),
    (0, 1, 0): ((0, 1, 0), (1, 1, 0), (1, 1, 1), (0, 1, 1)),
    (0, -1, 0): ((0, 0, 1), (1, 0, 1), (1, 0, 0), (0, 0, 0)),
    (0, 0, 1): ((0, 0, 1), (0, 1, 1), (1, 1, 1), (1, 0, 1)),
    (0, 0, -1): ((1, 0, 0), (1, 1, 0), (0, 1, 0), (0, 0, 0)),
}


class VoxelPropGrid:
    """Culled 3D voxel grid normalized cleanly into VoxelBlockyModelMesh [0, 1]^3 block space."""

    def __init__(
        self,
        name: str,
        grid_n: int = 16,
        *,
        y_scale: float | None = None,
        y_offset: float = 0.0,
        x_scale: float | None = None,
        x_offset: float = 0.0,
        z_scale: float | None = None,
        z_offset: float = 0.0,
    ) -> None:
        self.name = name
        self.grid_n = grid_n
        self.y_scale = y_scale if y_scale is not None else 1.0 / grid_n
        self.y_offset = y_offset
        self.x_scale = x_scale if x_scale is not None else 1.0
        self.x_offset = x_offset
        self.z_scale = z_scale if z_scale is not None else 1.0
        self.z_offset = z_offset
        self.cells: dict[tuple[int, int, int], VoxelVal] = {}

    def put(self, x: int, y: int, z: int, rgb: Rgb, glow: float = 0.0) -> None:
        self.cells[(int(x), int(y), int(z))] = (
            int(max(0, min(255, rgb[0]))),
            int(max(0, min(255, rgb[1]))),
            int(max(0, min(255, rgb[2]))),
            float(max(0.0, min(1.0, glow))),
        )

    def fill_sphere(
        self,
        cx: float,
        cy: float,
        cz: float,
        rx: float,
        ry: float,
        rz: float,
        rgb: Rgb,
        glow: float = 0.0,
    ) -> None:
        for x in range(math.floor(cx - rx), math.ceil(cx + rx) + 1):
            for y in range(math.floor(cy - ry), math.ceil(cy + ry) + 1):
                for z in range(math.floor(cz - rz), math.ceil(cz + rz) + 1):
                    nx = (x - cx) / max(0.25, rx)
                    ny = (y - cy) / max(0.25, ry)
                    nz = (z - cz) / max(0.25, rz)
                    if nx * nx + ny * ny + nz * nz <= 1.0:
                        self.put(x, y, z, rgb, glow)

    def draw_curve(
        self,
        pts: list[tuple[float, float, float]],
        colors: list[Rgb],
        *,
        radius: float = 0.55,
        glow: float = 0.0,
    ) -> None:
        """Rasterize a smooth 3D polyline (stem/blade/vine/web strand) into crisp voxels."""
        if len(pts) < 2:
            return
        total = len(pts) - 1
        for seg in range(total):
            ax, ay, az = pts[seg]
            bx, by, bz = pts[seg + 1]
            dist = math.sqrt((bx - ax) ** 2 + (by - ay) ** 2 + (bz - az) ** 2)
            steps = max(2, math.ceil(dist * 3.0))
            for s in range(steps + 1):
                t = s / steps
                g_t = (seg + t) / total
                px = ax + (bx - ax) * t
                py = ay + (by - ay) * t
                pz = az + (bz - az) * t
                c_idx = min(len(colors) - 1, int(g_t * len(colors)))
                col = colors[c_idx]
                if radius <= 0.6:
                    self.put(round(px), round(py), round(pz), col, glow)
                else:
                    r_int = math.ceil(radius)
                    for dx in range(-r_int, r_int + 1):
                        for dy in range(-r_int, r_int + 1):
                            for dz in range(-r_int, r_int + 1):
                                if dx * dx + dy * dy + dz * dz <= radius * radius:
                                    self.put(
                                        round(px) + dx,
                                        round(py) + dy,
                                        round(pz) + dz,
                                        col,
                                        glow,
                                    )

    def _vertex_ao(
        self,
        vx: int,
        vy: int,
        vz: int,
        nx: int,
        ny: int,
        nz: int,
        corner: tuple[int, int, int],
    ) -> float:
        """Classic Minecraft/voxel baked per-vertex AO (0.64..1.0) on exposed faces."""
        # Tangent offsets along the face plane pointing outward from voxel center toward this corner
        cx, cy, cz = corner
        sx = 1 if cx == 1 else -1
        sy = 1 if cy == 1 else -1
        sz = 1 if cz == 1 else -1
        if nx != 0:
            s1 = (vx + nx, vy + sy, vz) in self.cells
            s2 = (vx + nx, vy, vz + sz) in self.cells
            c1 = (vx + nx, vy + sy, vz + sz) in self.cells
        elif ny != 0:
            s1 = (vx + sx, vy + ny, vz) in self.cells
            s2 = (vx, vy + ny, vz + sz) in self.cells
            c1 = (vx + sx, vy + ny, vz + sz) in self.cells
        else:
            s1 = (vx + sx, vy, vz + nz) in self.cells
            s2 = (vx, vy + sy, vz + nz) in self.cells
            c1 = (vx + sx, vy + sy, vz + nz) in self.cells
        occ = 3 if (s1 and s2) else (int(s1) + int(s2) + int(c1))
        return (1.0, 0.88, 0.76, 0.65)[occ]

    def to_mesh_json(
        self,
        palette_index: dict[tuple[int, int, int, int], int],
        palette_list: list[tuple[int, int, int, int]],
    ) -> dict[str, Any]:
        """Export exposed voxel quads with greedy coplanar merging and palette RGBA index
        (RGB=baked AO color, A=emissive glow). Merging only combines adjacent coplanar faces
        sharing the exact same normal and quantized palette color, so visuals are pixel-identical."""
        inv = 1.0 / self.grid_n
        quads: list[dict[str, Any]] = []
        dir_tint = {
            (0, 1, 0): 1.04,
            (0, -1, 0): 0.78,
            (1, 0, 0): 0.96,
            (-1, 0, 0): 0.90,
            (0, 0, 1): 0.98,
            (0, 0, -1): 0.88,
        }
        # Collect exposed faces into 2D slices keyed by (dir, plane) -> {(u, v): pidx}.
        slices: dict[tuple[tuple[int, int, int], int], dict[tuple[int, int], int]] = {}
        for (vx, vy, vz), (r, g, b, glow) in self.cells.items():
            for d in DIRS:
                nx, ny, nz = d
                if (vx + nx, vy + ny, vz + nz) in self.cells:
                    continue
                corners = FACE_QUADS[d]
                dt = dir_tint[d]
                ao_sum = 0.0
                for c in corners:
                    ao_sum += self._vertex_ao(vx, vy, vz, nx, ny, nz, c)
                ao_avg = ao_sum * 0.25
                shade = (ao_avg * dt) * (1.0 - glow * 0.45) + glow * 0.45
                pr = max(0, min(255, round(r * shade)))
                pg = max(0, min(255, round(g * shade)))
                pb = max(0, min(255, round(b * shade)))
                # Keep alpha >= 128 on EVERY pixel so Godot PNG import fix_alpha_border never modifies RGB!
                pa = max(128, min(255, 128 + round(glow * 127.0)))
                key = (pr, pg, pb, pa)
                pidx = palette_index.get(key)
                if pidx is None:
                    pidx = len(palette_list)
                    palette_index[key] = pidx
                    palette_list.append(key)

                if nx != 0:
                    plane = vx + (1 if nx > 0 else 0)
                    uv = (vy, vz)
                elif ny != 0:
                    plane = vy + (1 if ny > 0 else 0)
                    uv = (vx, vz)
                else:
                    plane = vz + (1 if nz > 0 else 0)
                    uv = (vx, vy)
                slices.setdefault((d, plane), {})[uv] = pidx

        # Deterministic 2D greedy meshing per (direction, plane) slice.
        for (d, plane), grid in slices.items():
            nx, ny, nz = d
            while grid:
                (u0, v0) = min(grid)
                pidx = grid[(u0, v0)]
                w = 1
                while grid.get((u0 + w, v0)) == pidx:
                    w += 1
                h = 1
                while all(grid.get((u0 + du, v0 + h)) == pidx for du in range(w)):
                    h += 1
                for dv in range(h):
                    for du in range(w):
                        del grid[(u0 + du, v0 + dv)]
                u1 = u0 + w
                v1 = v0 + h
                if nx != 0:
                    raw_corners = (
                        (plane, u0, v0),
                        (plane, u1, v0),
                        (plane, u1, v1),
                        (plane, u0, v1),
                    )
                elif ny != 0:
                    raw_corners = (
                        (u0, plane, v0),
                        (u1, plane, v0),
                        (u1, plane, v1),
                        (u0, plane, v1),
                    )
                else:
                    raw_corners = (
                        (u0, v0, plane),
                        (u1, v0, plane),
                        (u1, v1, plane),
                        (u0, v1, plane),
                    )
                verts = [
                    [
                        round(gx * inv * self.x_scale + self.x_offset, 5),
                        round(gy * self.y_scale + self.y_offset, 5),
                        round(gz * inv * self.z_scale + self.z_offset, 5),
                    ]
                    for gx, gy, gz in raw_corners
                ]
                quads.append({"v": verts, "n": [nx, ny, nz], "p": pidx})
        return {"name": self.name, "voxels": len(self.cells), "quads": quads}


def _load_tile_crop(fname: str, x0: int, y0: int, w: int, h: int) -> Image.Image:
    im = Image.open(IMG_DIR / fname).convert("RGBA")
    return im.crop((x0, y0, min(im.width, x0 + w), min(im.height, y0 + h)))


def _sorted_palette(im: Image.Image) -> list[Rgb]:
    """Return unique opaque RGB colors from a tile crop sorted from darkest to brightest."""
    seen: set[Rgb] = set()
    w, h = im.size
    for y in range(h):
        for x in range(w):
            r, g, b, a = im.getpixel((x, y))
            if a > 128:
                seen.add((r, g, b))
    return sorted(seen, key=lambda c: 0.299 * c[0] + 0.587 * c[1] + 0.114 * c[2])


def _shade(rgb: Rgb, factor: float) -> Rgb:
    return (
        max(0, min(255, round(rgb[0] * factor))),
        max(0, min(255, round(rgb[1] * factor))),
        max(0, min(255, round(rgb[2] * factor))),
    )


def _pick(pal: list[Rgb], frac: float) -> Rgb:
    if not pal:
        return (128, 128, 128)
    idx = max(0, min(len(pal) - 1, round(frac * (len(pal) - 1))))
    return pal[idx]


# ---------------------------------------------------------------------------
# 1. Forest Mushroom (YellowMarigold = Tiles_3 col 8)
# ---------------------------------------------------------------------------
def build_forest_mushroom() -> VoxelPropGrid:
    im = _load_tile_crop("Tiles_3.png", 8 * 18, 0, 16, 20)
    # Extract authentic stem browns, cap golden-oranges, and vivid red cap spots directly from Tiles_3:8
    stem_cols: list[Rgb] = []
    cap_cols: list[Rgb] = []
    spot_cols: list[Rgb] = []
    for y in range(im.height):
        for x in range(im.width):
            r, g, b, a = im.getpixel((x, y))
            if a <= 128:
                continue
            if y >= 13:
                stem_cols.append((r, g, b))
            elif r > 195 and g < 110:
                spot_cols.append((r, g, b))
            else:
                cap_cols.append((r, g, b))
    stem_pal = sorted(set(stem_cols), key=lambda c: c[0] + c[1] + c[2])
    cap_pal = sorted(set(cap_cols), key=lambda c: c[0] + c[1] + c[2])
    spot_pal = sorted(set(spot_cols), key=lambda c: c[0] + c[1] + c[2]) or [
        (224, 52, 42)
    ]

    g = VoxelPropGrid("yellowmarigold", grid_n=16)
    cx, cz = 7.5, 7.5
    # Tapered 3D stem (slightly flared root at y=0..1, narrower neck at y=5..7)
    for y in range(8):
        rad = 2.0 if y <= 1 else (1.55 if y <= 5 else 1.85)
        for x in range(4, 12):
            for z in range(4, 12):
                d = math.hypot(x - cx, z - cz)
                if d <= rad:
                    col = _pick(stem_pal, 0.25 if d > rad - 0.55 else 0.72)
                    g.put(x, y, z, col)

    # Cream/tan gills underside (y=7)
    gill_col = _pick(stem_pal, 0.92)
    for x in range(2, 14):
        for z in range(2, 14):
            d = math.hypot(x - cx, z - cz)
            if 1.4 < d <= 4.8:
                angle_rib = int((math.atan2(z - cz, x - cx) + math.pi) * 4.0) % 2
                g.put(x, 7, z, gill_col if angle_rib == 0 else _shade(gill_col, 0.80))

    # Plump 3D rounded mushroom dome cap (y=8..14) with 3D red spots scattered around the cap!
    spot_centers = [
        (0.4, 10.5, 4.0),
        (2.3, 10.8, 4.2),
        (4.1, 10.2, 4.1),
        (5.5, 11.2, 3.5),
        (1.3, 12.6, 2.2),
        (3.5, 12.8, 2.0),
    ]
    for y in range(8, 15):
        t = (y - 8) / 6.0  # 0 at rim, 1 at apex
        rad = 5.55 * math.sqrt(max(0.08, 1.0 - (t * 0.95) ** 2))
        for x in range(1, 15):
            for z in range(1, 15):
                d = math.hypot(x - cx, z - cz)
                if d > rad:
                    continue
                ang = (math.atan2(z - cz, x - cx) + math.tau) % math.tau
                is_spot = False
                for sa, sy, _sr in spot_centers:
                    da = min(abs(ang - sa), math.tau - abs(ang - sa))
                    if da * max(1.5, d) < 1.35 and abs(y - sy) <= 1.25:
                        is_spot = True
                        break
                if is_spot:
                    col = _pick(spot_pal, 0.85 if y >= 11 else 0.45)
                elif y == 8 and d > rad - 0.95:
                    col = _pick(cap_pal, 0.12)
                else:
                    col = _pick(cap_pal, min(1.0, 0.35 + t * 0.62))
                g.put(x, y, z, col)
    return g


# ---------------------------------------------------------------------------
# 2. Glowing Mushroom cluster (MushroomPlants = Tiles_71 frames 2 & 4)
# ---------------------------------------------------------------------------
def build_glowing_mushroom() -> VoxelPropGrid:
    im = _load_tile_crop("Tiles_71.png", 0, 0, 90, 22)
    stem_cols: list[Rgb] = []
    blue_cols: list[Rgb] = []
    for y in range(im.height):
        for x in range(im.width):
            r, g, b, a = im.getpixel((x, y))
            if a <= 128:
                continue
            if b > r + 25:
                blue_cols.append((r, g, b))
            else:
                stem_cols.append((r, g, b))
    stem_pal = sorted(set(stem_cols), key=lambda c: c[0] + c[1] + c[2])
    blue_pal = sorted(set(blue_cols), key=lambda c: c[0] + c[1] + c[2]) or [
        (68, 126, 255),
        (120, 185, 255),
    ]
    blue_bright = _pick(blue_pal, 0.95)
    blue_mid = _pick(blue_pal, 0.45)

    g = VoxelPropGrid("mushroomplants", grid_n=16)

    def add_shroom(
        cx: float,
        cz: float,
        stem_h: int,
        stem_r: float,
        cap_r: float,
        cap_h: int,
        phase: float,
    ) -> None:
        # Slightly curved pale mushroom stem
        for y in range(stem_h):
            bend = math.sin(y * 0.35 + phase) * 0.35
            for x in range(16):
                for z in range(16):
                    if math.hypot(x - (cx + bend), z - cz) <= stem_r:
                        c = _pick(stem_pal, 0.40 + 0.35 * (y / max(1, stem_h)))
                        g.put(x, y, z, c, glow=0.14)
        # Domed glowing cap with vivid bioluminescent blue glowing spots + blue rim glow
        for dy in range(cap_h + 1):
            t = dy / max(1.0, float(cap_h))
            rad = cap_r * math.sqrt(max(0.08, 1.0 - (t * 0.93) ** 2))
            y = stem_h + dy - 1
            for x in range(16):
                for z in range(16):
                    d = math.hypot(x - cx, z - cz)
                    if d > rad:
                        continue
                    ang = (math.atan2(z - cz, x - cx) + math.tau) % math.tau
                    # Authentic glowing blue spots spaced around the cap + top apex glow
                    spot_wave = math.sin(ang * 3.0 + phase) * math.sin(
                        (t + 0.15) * math.pi
                    )
                    if spot_wave > 0.38 or (dy == cap_h and d <= 1.2):
                        g.put(
                            x,
                            y,
                            z,
                            blue_bright if dy >= cap_h // 2 else blue_mid,
                            glow=0.95,
                        )
                    elif dy == 0 and d > rad - 0.85:
                        g.put(x, y, z, blue_mid, glow=0.80)
                    else:
                        g.put(x, y, z, _pick(stem_pal, 0.55 + t * 0.42), glow=0.25)

    # Tall hero glowing mushroom + smaller companion mushroom in 3D cluster!
    add_shroom(cx=6.2, cz=7.0, stem_h=8, stem_r=1.45, cap_r=4.6, cap_h=5, phase=0.2)
    add_shroom(cx=11.4, cz=10.2, stem_h=5, stem_r=1.15, cap_r=3.1, cap_h=3, phase=2.4)
    return g


# ---------------------------------------------------------------------------
# 3. Queen Bee Larva (Larva = Tiles_231 frame 0, cleaned seamless 48x48!)
# ---------------------------------------------------------------------------
def build_bee_larva() -> VoxelPropGrid:
    """Sculpt the iconic golden-amber Queen Bee Larva cocoon with visible sleeping bee inside."""
    raw = Image.open(IMG_DIR / "Tiles_231.png").convert("RGBA")
    # Strip the 2px Terraria tile-grid seams between the 3x3 16px sub-tiles -> seamless 48x48!
    clean = Image.new("RGBA", (48, 48), (0, 0, 0, 0))
    for ty in range(3):
        for tx in range(3):
            sub = raw.crop((tx * 18, ty * 18, tx * 18 + 16, ty * 18 + 16))
            clean.paste(sub, (tx * 16, ty * 16))
    bb = clean.getbbox()
    if bb:
        clean = clean.crop(bb)
    # Downsample cleanly by 2x to authentic 24-voxel logical pixel resolution!
    tw = max(16, min(22, clean.width // 2))
    th = max(18, min(24, clean.height // 2))
    spr = clean.resize((tw, th), Image.Resampling.NEAREST)

    pal = _sorted_palette(spr)
    amber_dark = _pick(pal, 0.16)
    amber_mid = _pick(pal, 0.55)
    amber_bright = _pick(pal, 0.90)

    # Slightly taller than 1.0 block (1.16 blocks = 0.58 m) while staying inside [0.06, 0.94] XZ
    g = VoxelPropGrid("larva", grid_n=24, y_scale=1.16 / th, y_offset=0.0)
    cz = 12
    sx_off = (24 - tw) // 2

    for sy in range(th):
        row = [spr.getpixel((sx, sy)) for sx in range(tw)]
        opaque_xs = [sx for sx, px in enumerate(row) if px[3] > 128]
        if not opaque_xs:
            continue
        wy = th - 1 - sy
        a, b = opaque_xs[0], opaque_xs[-1]
        rcx = (a + b) * 0.5
        rcx_int = (a + b) // 2
        rad = max(1.2, (b - a + 1) * 0.5)
        r_int = math.ceil(rad)
        for dx in range(-r_int, r_int + 1):
            for dz in range(-r_int, r_int + 1):
                dist = math.hypot(dx, dz)
                if dist > rad + 0.15:
                    continue
                wx = sx_off + rcx_int + dx
                wz = cz + dz
                # Front (+Z) & Back (-Z) show exact vanilla Larva bee-in-amber artwork!
                if abs(dz) >= abs(dx) * 0.65 and dist >= rad - 1.35:
                    sx_sample = max(a, min(b, round(rcx + (dx if dz >= 0 else -dx))))
                    px = row[sx_sample]
                    rgb = px[:3] if px[3] > 128 else amber_mid
                else:
                    # Sides: rich faceted golden honeycomb amber texture
                    hex_pat = (wx + wz + wy) % 3 == 0
                    if wy <= 2:
                        rgb = amber_dark if dist > rad - 1.0 else amber_mid
                    elif dist > rad - 0.9:
                        rgb = (
                            amber_dark
                            if (wy == 0 or wy == th - 1)
                            else (amber_bright if hex_pat else amber_mid)
                        )
                    else:
                        rgb = amber_bright if hex_pat else amber_mid
                lum = (0.299 * rgb[0] + 0.587 * rgb[1] + 0.114 * rgb[2]) / 255.0
                # Golden honey glows softly inside dark Bee Hives!
                glow = 0.72 if lum > 0.65 else (0.42 if lum > 0.35 else 0.18)
                g.put(wx, wy, wz, rgb, glow=glow)
    return g


# ---------------------------------------------------------------------------
# 4. Forest Tall Grass (TallGrass = Tiles_3 col 5) & Hallowed Plants (Tiles_73)
# ---------------------------------------------------------------------------
def build_grass_tuft(
    name: str, tile_file: str, col_idx: int, *, glowing_tips: float = 0.0
) -> VoxelPropGrid:
    im = _load_tile_crop(tile_file, col_idx * 18, 0, 16, 20)
    pal = _sorted_palette(im)
    dark = _pick(pal, 0.12)
    mid = _pick(pal, 0.48)
    bright = _pick(pal, 0.82)
    tip = _pick(pal, 0.98)

    g = VoxelPropGrid(name, grid_n=16)
    # 6 curved 3D grass blades fanning organically across 360° (zero X-cross silhouette!)
    blades = [
        (5.5, 5.5, -2.5, -1.8, 12.0),
        (9.8, 5.2, 2.6, -2.0, 10.5),
        (4.8, 10.2, -2.4, 2.4, 11.2),
        (10.5, 10.0, 2.2, 2.5, 13.0),
        (7.8, 7.6, 0.4, -2.8, 14.0),
        (7.2, 8.6, -1.2, 2.6, 9.5),
    ]
    for bx, bz, dx, dz, h in blades:
        pts = [
            (bx, 0.0, bz),
            (bx + dx * 0.25, h * 0.38, bz + dz * 0.25),
            (bx + dx * 0.65, h * 0.74, bz + dz * 0.65),
            (bx + dx, h, bz + dz),
        ]
        g.draw_curve(pts, [dark, mid, bright, tip], radius=0.55, glow=0.0)
        if glowing_tips > 0.0:
            g.put(round(bx + dx), round(h), round(bz + dz), tip, glow=glowing_tips)
    return g


# ---------------------------------------------------------------------------
# 5. 3D Flowers: SkyBlueFlower (Tiles_3:20), JungleRose (Tiles_61:6), AbigailsFlower (Tiles_624)
# ---------------------------------------------------------------------------
def build_stemmed_flower(
    name: str,
    tile_file: str,
    col_idx: int,
    *,
    petal_filter: str,
    glow: float = 0.0,
    cup_bloom: bool = False,
) -> VoxelPropGrid:
    im = _load_tile_crop(tile_file, col_idx * 18, 0, 16, 20)
    stems: list[Rgb] = []
    petals: list[Rgb] = []
    for y in range(im.height):
        for x in range(im.width):
            r, g_c, b, a = im.getpixel((x, y))
            if a <= 128:
                continue
            if petal_filter == "blue":
                is_petal = b > g_c + 15 or (b > 160 and r < 100)
            elif petal_filter == "crimson":
                is_petal = r > g_c + 12
            else:
                is_petal = True
            if is_petal:
                petals.append((r, g_c, b))
            else:
                stems.append((r, g_c, b))
    stems_bright = [c for c in stems if c[0] + c[1] + c[2] >= 75] or stems
    stem_pal = sorted(set(stems_bright), key=lambda c: c[0] + c[1] + c[2]) or [
        (32, 118, 42),
        (62, 168, 58),
    ]
    petal_pal = sorted(set(petals), key=lambda c: c[0] + c[1] + c[2]) or [(190, 60, 80)]

    g = VoxelPropGrid(name, grid_n=16)
    s_dark = _pick(stem_pal, 0.28)
    s_mid = _pick(stem_pal, 0.62)
    s_hi = _pick(stem_pal, 0.94)
    p_dark = _pick(petal_pal, 0.18)
    p_mid = _pick(petal_pal, 0.55)
    p_hi = _pick(petal_pal, 0.92)

    # Gently curved 3D stem + 3 radial leaves!
    g.draw_curve(
        [(7.5, 0, 7.5), (7.7, 4.5, 7.3), (7.5, 9.5, 7.5)],
        [s_dark, s_mid, s_hi],
        radius=0.65,
    )
    for ang_deg, ly in ((30, 3.5), (155, 4.5), (275, 3.0)):
        rad = math.radians(ang_deg)
        lx, lz = math.cos(rad), math.sin(rad)
        g.draw_curve(
            [
                (7.5, ly, 7.5),
                (7.5 + lx * 2.4, ly + 1.3, 7.5 + lz * 2.4),
                (7.5 + lx * 4.2, ly + 0.6, 7.5 + lz * 4.2),
            ],
            [s_dark, s_mid, s_hi],
            radius=0.58,
        )

    # 3D flower head: cupped rose/lotus petals or radial 5-petal star blossom
    hy = 10.5
    if cup_bloom:
        # Multi-layered cupped 3D rose blossom: deep crimson/rose petals with golden stamen core
        p_pet_hi = _pick(petal_pal, 0.72)
        for ring_i, (n_pet, r_out, y_off, col) in enumerate(
            [
                (5, 3.6, 0.0, p_dark),
                (5, 2.7, 1.4, p_mid),
                (4, 1.6, 2.5, p_pet_hi),
            ]
        ):
            for k in range(n_pet):
                a = math.tau * k / n_pet + ring_i * 0.55
                px = 7.5 + math.cos(a) * r_out
                pz = 7.5 + math.sin(a) * r_out
                g.draw_curve(
                    [
                        (7.5, hy + y_off - 0.5, 7.5),
                        (
                            7.5 + math.cos(a) * r_out * 0.6,
                            hy + y_off + 0.5,
                            7.5 + math.sin(a) * r_out * 0.6,
                        ),
                        (px, hy + y_off + 1.8, pz),
                    ],
                    [p_dark, col, p_pet_hi],
                    radius=0.82 if ring_i == 0 else 0.72,
                    glow=glow,
                )
        g.fill_sphere(
            7.5, hy + 1.6, 7.5, 1.3, 1.3, 1.3, p_hi, glow=min(1.0, glow * 1.25)
        )
    else:
        # Crisp 5-petal 3D Sky Blue Flower tilted slightly up with luminous center
        for k in range(5):
            a = math.tau * k / 5.0 + 0.2
            dx, dz = math.cos(a), math.sin(a)
            g.draw_curve(
                [
                    (7.5, hy, 7.5),
                    (7.5 + dx * 2.2, hy + 1.1, 7.5 + dz * 2.2),
                    (7.5 + dx * 3.8, hy + 1.9, 7.5 + dz * 3.8),
                ],
                [p_dark, p_mid, p_hi],
                radius=0.78,
                glow=glow,
            )
        g.fill_sphere(
            7.5, hy + 1.1, 7.5, 1.2, 1.0, 1.2, _shade(p_hi, 1.15), glow=max(glow, 0.25)
        )
    return g


def build_abigails_flower() -> VoxelPropGrid:
    """Abigail's Flower (Tiles_624): rich 3D coral-red graveyard rosette blossom with ghostly glow."""
    im = _load_tile_crop("Tiles_624.png", 0, 0, 22, 18)
    pal = _sorted_palette(im)
    p_dark = _pick(pal, 0.14)
    p_mid = _pick(pal, 0.52)
    p_hi = _pick(pal, 0.86)
    p_core = _pick(pal, 0.98)
    leaf_col = (48, 86, 52)
    leaf_hi = (72, 122, 74)

    g = VoxelPropGrid("abigailsflower", grid_n=16)
    # Low mossy graveyard leaf rosette hugging the ground
    for k in range(5):
        a = math.tau * k / 5.0
        g.draw_curve(
            [
                (7.5, 0.8, 7.5),
                (7.5 + math.cos(a) * 3.5, 1.5, 7.5 + math.sin(a) * 3.5),
                (7.5 + math.cos(a) * 5.2, 0.8, 7.5 + math.sin(a) * 5.2),
            ],
            [leaf_col, leaf_hi],
            radius=0.65,
        )
    # Short stalk into lush multi-layered coral-rose 3D peony blossom
    g.draw_curve([(7.5, 0.5, 7.5), (7.5, 4.5, 7.5)], [leaf_col, leaf_hi], radius=0.75)
    for ring_i, (n_pet, r_out, y_base, col) in enumerate(
        [
            (6, 4.4, 4.5, p_dark),
            (6, 3.5, 6.2, p_mid),
            (5, 2.3, 8.0, p_hi),
        ]
    ):
        for k in range(n_pet):
            a = math.tau * k / n_pet + ring_i * 0.45
            dx, dz = math.cos(a), math.sin(a)
            g.draw_curve(
                [
                    (7.5, y_base, 7.5),
                    (7.5 + dx * r_out * 0.65, y_base + 1.4, 7.5 + dz * r_out * 0.65),
                    (7.5 + dx * r_out, y_base + 2.6, 7.5 + dz * r_out),
                ],
                [p_dark, col, p_hi],
                radius=0.85 if ring_i < 2 else 0.72,
                glow=0.45,
            )
    g.fill_sphere(7.5, 8.4, 7.5, 1.6, 1.5, 1.6, p_core, glow=0.65)
    return g


# ---------------------------------------------------------------------------
# 6. Hanging Vines (Vines = Tiles_52, JungleVines = Tiles_62)
# ---------------------------------------------------------------------------
def build_hanging_vine(name: str, tile_file: str) -> VoxelPropGrid:
    im = _load_tile_crop(tile_file, 0, 0, 16, 16)
    raw_pal = _sorted_palette(im)
    pal = [c for c in raw_pal if c[0] + c[1] + c[2] >= 75] or raw_pal
    dark = _pick(pal, 0.18)
    mid = _pick(pal, 0.55)
    hi = _pick(pal, 0.88)
    tip = _pick(pal, 0.98)

    g = VoxelPropGrid(name, grid_n=16)
    # Continuous braided central stalk from y=15 down to y=0 so stacked vine blocks connect seamlessly!
    pts = []
    for y in range(16):
        t = y / 15.0
        ox = math.sin(t * math.tau) * 1.1
        oz = math.cos(t * math.tau) * 1.1
        pts.append((7.5 + ox, float(y), 7.5 + oz))
    g.draw_curve(pts, [dark, mid, hi, mid], radius=0.72)

    # Secondary thinner entwined tendril
    pts2 = []
    for y in range(16):
        t = y / 15.0
        ox = math.sin(t * math.tau + math.pi) * 1.6
        oz = math.cos(t * math.tau + math.pi) * 1.6
        pts2.append((7.5 + ox, float(y), 7.5 + oz))
    g.draw_curve(pts2, [dark, mid], radius=0.52)

    # Spiraling 3D leaf clusters jutting outward in 360°
    for i, ly in enumerate((13.0, 9.5, 6.0, 2.5)):
        a = i * 1.7 + (0.4 if name == "junglevines" else 0.0)
        dx, dz = math.cos(a), math.sin(a)
        g.draw_curve(
            [
                (7.5, ly, 7.5),
                (7.5 + dx * 2.8, ly - 0.8, 7.5 + dz * 2.8),
                (7.5 + dx * 4.6, ly - 2.0, 7.5 + dz * 4.6),
            ],
            [dark, mid, hi, tip],
            radius=0.72,
        )
    return g


# ---------------------------------------------------------------------------
# 7. 3D Spider Cobweb (CobwebBlock = Tiles_51)
# ---------------------------------------------------------------------------
def build_cobweb() -> VoxelPropGrid:
    im = _load_tile_crop("Tiles_51.png", 0, 0, 16, 16)
    pal = _sorted_palette(im)
    gray = _pick(pal, 0.25)
    silver = _pick(pal, 0.65)
    white = _pick(pal, 0.98)

    g = VoxelPropGrid("cobwebblock", grid_n=16)
    hub = (7.5, 7.5, 7.5)
    # 8 3D corner anchor spokes stretching out into the full 3D voxel volume (vaulted hammock web!)
    anchors = [
        (0.5, 15.0, 0.5),
        (15.0, 15.0, 0.5),
        (0.5, 15.0, 15.0),
        (15.0, 15.0, 15.0),
        (0.5, 0.5, 7.5),
        (15.0, 0.5, 7.5),
        (7.5, 0.5, 0.5),
        (7.5, 0.5, 15.0),
    ]
    for anchor in anchors:
        mid = (
            (hub[0] + anchor[0]) * 0.5,
            (hub[1] + anchor[1]) * 0.5 - 0.8,
            (hub[2] + anchor[2]) * 0.5,
        )
        g.draw_curve([hub, mid, anchor], [white, silver, gray], radius=0.45)

    # Two 3D woven silk spiral rings connecting the spokes in mid-air
    for r_ring, y_base, col in ((3.2, 8.2, white), (5.8, 10.5, silver)):
        ring_pts = []
        for k in range(13):
            a = math.tau * k / 12.0
            sag = math.sin(a * 4.0) * 1.1
            ring_pts.append(
                (7.5 + math.cos(a) * r_ring, y_base + sag, 7.5 + math.sin(a) * r_ring)
            )
        g.draw_curve(ring_pts, [col, gray, col], radius=0.42)
    return g


# ---------------------------------------------------------------------------
# 8. Underworld AshPlants (Tiles_637 frames 0..10 — 6 ash weeds + 5 glowing lava flowers!)
# ---------------------------------------------------------------------------
def build_ash_plant(frame: int) -> VoxelPropGrid:
    name = "ashplants" if frame == 0 else f"ashplants_f{frame}"
    im = _load_tile_crop("Tiles_637.png", frame * 18, 0, 16, 20)
    pal = _sorted_palette(im)
    dark = _pick(pal, 0.10)
    mid = _pick(pal, 0.45)
    hi = _pick(pal, 0.78)
    bright = _pick(pal, 0.96)

    g = VoxelPropGrid(name, grid_n=16)

    if frame <= 5:
        # 6 distinct 3D Underworld ashweed/thorn clusters (frames 0..5)
        configs: list[list[tuple[float, float, float, float, float]]] = [
            [
                (6.5, 7.5, -2.5, -1.5, 10.5),
                (8.5, 7.5, 2.5, 1.5, 12.0),
                (7.5, 6.0, 0.5, -2.5, 8.5),
            ],
            [
                (5.5, 6.5, -1.8, -2.2, 12.5),
                (9.5, 8.5, 2.0, 2.2, 11.5),
                (7.5, 9.5, -1.5, 2.4, 9.0),
                (8.0, 5.5, 1.8, -1.8, 9.8),
            ],
            [
                (7.5, 7.5, -3.0, -1.5, 9.0),
                (7.5, 7.5, 3.0, 1.8, 9.5),
                (7.5, 7.5, -0.8, 3.0, 8.2),
            ],
            [
                (5.2, 7.0, -2.5, 1.5, 12.5),
                (8.2, 6.2, 2.2, -2.5, 13.0),
                (9.8, 9.2, 2.6, 2.0, 10.5),
                (6.8, 9.8, -1.8, 2.4, 11.0),
            ],
            [
                (7.5, 7.5, -2.8, -1.8, 12.0),
                (7.5, 7.5, 2.8, 1.5, 11.8),
                (7.5, 7.5, 0.2, 2.8, 10.0),
                (5.0, 6.0, -1.5, -1.5, 6.5),
            ],
            [
                (6.2, 7.5, 1.5, -2.0, 12.5),
                (8.8, 8.2, 2.8, 1.6, 13.2),
                (6.8, 9.2, -2.2, 1.8, 8.0),
            ],
        ]
        for bx, bz, dx, dz, h in configs[frame]:
            g.draw_curve(
                [
                    (bx, 0, bz),
                    (bx + dx * 0.35, h * 0.45, bz + dz * 0.35),
                    (bx + dx, h, bz + dz),
                ],
                [dark, mid, hi, bright],
                radius=0.58,
                glow=0.10,
            )
        return g

    # Frames 6..10: 5 distinct 3D glowing Underworld Lava Blossoms (FinishRemixWorld central bands!)
    ember = _pick(pal, 0.52)
    if frame == 6:
        # Plump glowing lotus flame bud
        g.draw_curve([(7.5, 0, 7.5), (7.5, 4.0, 7.5)], [dark, mid], radius=0.8)
        for k in range(6):
            a = math.tau * k / 6.0
            dx, dz = math.cos(a), math.sin(a)
            g.draw_curve(
                [
                    (7.5, 3.5, 7.5),
                    (7.5 + dx * 3.8, 6.5, 7.5 + dz * 3.8),
                    (7.5 + dx * 3.2, 10.8, 7.5 + dz * 3.2),
                ],
                [dark, ember, hi],
                radius=0.85,
                glow=0.52,
            )
        g.fill_sphere(7.5, 7.5, 7.5, 2.1, 2.4, 2.1, bright, glow=0.90)
    elif frame == 7:
        # Tall winding stalk with wide glowing chalice blossom on top
        g.draw_curve(
            [(7.5, 0, 7.5), (6.5, 4.0, 8.2), (8.2, 7.5, 7.0), (7.5, 9.5, 7.5)],
            [dark, mid],
            radius=0.65,
        )
        for k in range(6):
            a = math.tau * k / 6.0
            dx, dz = math.cos(a), math.sin(a)
            g.draw_curve(
                [
                    (7.5, 9.0, 7.5),
                    (7.5 + dx * 3.2, 11.2, 7.5 + dz * 3.2),
                    (7.5 + dx * 5.0, 13.5, 7.5 + dz * 5.0),
                ],
                [mid, ember, hi],
                radius=0.78,
                glow=0.58,
            )
        g.fill_sphere(7.5, 11.0, 7.5, 1.8, 1.3, 1.8, bright, glow=0.92)
    elif frame == 8:
        # Twin-headed forked ember flower
        g.draw_curve([(7.5, 0, 7.5), (7.5, 4.5, 7.5)], [dark, mid], radius=0.72)
        for sx, sz, hy in ((-3.2, -1.6, 10.0), (3.2, 1.8, 11.5)):
            g.draw_curve(
                [
                    (7.5, 4.5, 7.5),
                    (7.5 + sx * 0.6, hy * 0.72, 7.5 + sz * 0.6),
                    (7.5 + sx, hy, 7.5 + sz),
                ],
                [dark, mid],
                radius=0.62,
            )
            for k in range(4):
                a = math.tau * k / 4.0 + 0.4
                g.draw_curve(
                    [
                        (7.5 + sx, hy, 7.5 + sz),
                        (
                            7.5 + sx + math.cos(a) * 2.5,
                            hy + 2.2,
                            7.5 + sz + math.sin(a) * 2.5,
                        ),
                    ],
                    [ember, hi],
                    radius=0.72,
                    glow=0.60,
                )
            g.fill_sphere(
                7.5 + sx, hy + 1.0, 7.5 + sz, 1.2, 1.1, 1.2, bright, glow=0.90
            )
    elif frame == 9:
        # Tall glowing lava-torch spire (tiered glowing petals climbing a central stalk)
        g.draw_curve(
            [(7.5, 0, 7.5), (7.5, 13.5, 7.5)],
            [dark, mid, ember],
            radius=0.78,
            glow=0.35,
        )
        for tier, ty in enumerate((3.5, 6.2, 8.8, 11.2)):
            rad = 3.2 - tier * 0.45
            for k in range(4):
                a = math.tau * k / 4.0 + tier * 0.78
                g.draw_curve(
                    [
                        (7.5, ty, 7.5),
                        (7.5 + math.cos(a) * rad, ty + 1.4, 7.5 + math.sin(a) * rad),
                    ],
                    [ember, hi],
                    radius=0.72,
                    glow=0.60,
                )
        g.fill_sphere(7.5, 13.5, 7.5, 1.4, 1.5, 1.4, bright, glow=0.92)
    else:
        # Frame 10: graceful S-curved ember orchid with alternating glowing side blooms
        g.draw_curve(
            [(7.5, 0, 7.5), (6.8, 5.0, 7.2), (8.2, 10.0, 7.8), (7.2, 13.8, 7.5)],
            [dark, mid, ember],
            radius=0.68,
            glow=0.25,
        )
        for i, (ty, a) in enumerate(((4.5, 0.3), (7.8, 2.5), (10.8, 4.6), (13.4, 1.1))):
            dx, dz = math.cos(a), math.sin(a)
            g.draw_curve(
                [(7.5, ty, 7.5), (7.5 + dx * 3.6, ty + 1.1, 7.5 + dz * 3.6)],
                [ember, hi, bright],
                radius=0.82,
                glow=0.62,
            )
    return g


# ---------------------------------------------------------------------------
# 9. Plantera's Bulb (Tiles_238 frame 3) -> GLB for PlanteraBulb.scn
# ---------------------------------------------------------------------------
def build_plantera_bulb_glb() -> None:
    sys.path.insert(0, str(Path(__file__).resolve().parent))
    from sprite_sculpt3d import sculpt_revolve_y

    raw = Image.open(IMG_DIR / "Tiles_238.png").convert("RGBA")
    # Seamless 32x32 frame 3 (strip 2px gaps between 2x2 16px sub-tiles)
    clean = Image.new("RGBA", (32, 32), (0, 0, 0, 0))
    for ty in range(2):
        for tx in range(2):
            sub = raw.crop(
                (tx * 18, 3 * 36 + ty * 18, tx * 18 + 16, 3 * 36 + ty * 18 + 16)
            )
            clean.paste(sub, (tx * 16, ty * 16))
    bb = clean.getbbox()
    if bb:
        clean = clean.crop(bb)
    # 2x2 Terraria pixel grid -> crisp 16x16 logical voxels revolved 360° into a lush glowing lotus bulb!
    w, h = clean.size
    spr = clean.resize((max(12, w // 2), max(12, h // 2)), Image.Resampling.NEAREST)
    rig = sculpt_revolve_y(
        "PlanteraBulb", spr, front_face_overlay=True, emissive_accents=True
    )
    # Mark all pink/magenta petals emissive so Plantera's Bulb glows authentically in Underground Jungle!
    part = rig.parts[0]
    for coord, (rgb, bright) in list(part.cells.items()):
        r, g_c, b = rgb
        if r > 0.52 and b > 0.38 and r > g_c * 1.15:
            part.cells[coord] = (rgb, True)
    bulb_out = OUT_DIR / "bulb"
    bulb_out.mkdir(parents=True, exist_ok=True)
    rig.export_blender(bulb_out, voxel_size=0.068, save_blend=False)
    (bulb_out / "manifest.json").write_text(json.dumps(["PlanteraBulb"], indent=2))
    print(
        f"Built PlanteraBulb.glb ({len(part.cells)} voxels) -> {bulb_out / 'PlanteraBulb.glb'}"
    )


def build_all_22_tile_props() -> list[str]:
    from wild_life_crystal import build_wild_life_crystal

    OUT_DIR.mkdir(parents=True, exist_ok=True)
    props: list[VoxelPropGrid] = [
        build_grass_tuft("tallgrass", "Tiles_3.png", 5),
        build_forest_mushroom(),
        build_stemmed_flower("skyblueflower", "Tiles_3.png", 20, petal_filter="blue"),
        build_abigails_flower(),
        build_stemmed_flower(
            "junglerose", "Tiles_61.png", 6, petal_filter="crimson", cup_bloom=True
        ),
        build_hanging_vine("vines", "Tiles_52.png"),
        build_grass_tuft("hallowedplants", "Tiles_73.png", 0, glowing_tips=0.45),
        build_cobweb(),
        build_glowing_mushroom(),
        build_hanging_vine("junglevines", "Tiles_62.png"),
        build_bee_larva(),
    ]
    for frame in range(11):
        props.append(build_ash_plant(frame))
    # 23rd tile prop: wild 2x2 Life Crystal heart (appended last so existing palette
    # indices and every earlier prop mesh UV stay byte-for-byte stable).
    props.append(build_wild_life_crystal())

    palette_index: dict[tuple[int, int, int, int], int] = {}
    palette_list: list[tuple[int, int, int, int]] = []
    prop_entries: list[dict[str, Any]] = []
    for prop in props:
        prop_entries.append(prop.to_mesh_json(palette_index, palette_list))

    # Pack shared RGBA palette PNG (RGB = exact baked-AO vanilla color, A = emissive glow 0..255)
    # so Godot Voxel Tools VoxelMesherBlocky preserves 100% of colors via UVs!
    pal_w = 64
    pal_h = max(
        16, 1 << (max(1, (len(palette_list) + pal_w - 1) // pal_w) - 1).bit_length()
    )
    pal_img = Image.new("RGBA", (pal_w, pal_h), (255, 255, 255, 128))
    for idx, rgba in enumerate(palette_list):
        pal_img.putpixel((idx % pal_w, idx // pal_w), rgba)
    pal_dst = ROOT / "resources/tiles/models/props_palette.png"
    pal_dst.parent.mkdir(parents=True, exist_ok=True)
    pal_img.save(pal_dst)
    print(
        f"Saved shared 3D tile props palette ({len(palette_list)} colors, {pal_w}x{pal_h}) -> {pal_dst}"
    )

    names: list[str] = []
    for data in prop_entries:
        for q in data["quads"]:
            pidx = q.pop("p")
            q["u"] = round(((pidx % pal_w) + 0.5) / pal_w, 6)
            q["w"] = round(((pidx // pal_w) + 0.5) / pal_h, 6)
        (OUT_DIR / f"{data['name']}.json").write_text(json.dumps(data))
        names.append(data["name"])
        print(
            f"Built 3D tile prop {data['name']:18s}: {data['voxels']:4d} voxels, {len(data['quads']):4d} quads"
        )

    (OUT_DIR / "manifest.json").write_text(json.dumps(names, indent=2))
    print(f"Total 3D tile props exported: {len(names)}")
    return names


def main() -> None:
    argv = sys.argv[1:]
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]
    if "--bulb-only" in argv:
        build_plantera_bulb_glb()
        return
    build_all_22_tile_props()
    if "--with-bulb" in argv:
        build_plantera_bulb_glb()


if __name__ == "__main__":
    main()
