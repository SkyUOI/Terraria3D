"""High-craft 0.041m sub-voxel sculpting rig for Terraria3D Town NPCs.

Uses 2x voxel resolution (0.041m per voxel, matching ~46 voxels for standard
humanoid height = 1.886m, exact parity with Guide/Merchant/Nurse & Npc.cs
-0.95m vertical offset) with:
- Clean 4-tone Terraria color ramps (zero barcode striping / checkerboard noise)
- True 3D relief for hats, hair locks, collars, belts, pockets, beards, ropes, webs
- Baked per-vertex voxel corner Ambient Occlusion + subtle face-normal shading
- Articulated ArmL, ArmR, LegL, LegR pivots compatible with Npc.cs walk swing
"""

from __future__ import annotations

import math
from collections.abc import Callable
from dataclasses import dataclass, field
from pathlib import Path

VOXEL = 0.041  # Half of 0.082m -> 2x sculptural resolution in X/Y/Z


def srgb_to_linear(v: float) -> float:
    v = max(0.0, min(1.0, v))
    return v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4


def hex_to_rgb(h: str) -> tuple[float, float, float]:
    h = h.lstrip("#")
    return (int(h[0:2], 16) / 255.0, int(h[2:4], 16) / 255.0, int(h[4:6], 16) / 255.0)


def shift_rgb(
    rgb: tuple[float, float, float],
    scale: float = 1.0,
    warm: float = 0.0,
) -> tuple[float, float, float]:
    """Hue-shifted Terraria shading: warmer highlights, cooler slightly deeper shadows."""
    r, g, b = rgb
    r = max(0.0, min(1.0, r * scale + warm * 0.04))
    g = max(0.0, min(1.0, g * scale + warm * 0.015))
    b = max(0.0, min(1.0, b * scale - warm * 0.035))
    return (r, g, b)


@dataclass
class Ramp:
    """4-tone hue-shifted color ramp derived from authentic vanilla hex colors."""

    dark: tuple[float, float, float]
    mid: tuple[float, float, float]
    light: tuple[float, float, float]
    hi: tuple[float, float, float]

    @classmethod
    def from_hex(
        cls,
        mid_hex: str,
        dark_hex: str | None = None,
        light_hex: str | None = None,
        hi_hex: str | None = None,
    ) -> Ramp:
        m = hex_to_rgb(mid_hex)
        d = hex_to_rgb(dark_hex) if dark_hex else shift_rgb(m, 0.72, -0.5)
        lt = hex_to_rgb(light_hex) if light_hex else shift_rgb(m, 1.15, 0.45)
        h = hex_to_rgb(hi_hex) if hi_hex else shift_rgb(lt, 1.14, 0.55)
        return cls(dark=d, mid=m, light=lt, hi=h)

    def tone(self, idx: int) -> tuple[float, float, float]:
        return (self.dark, self.mid, self.light, self.hi)[max(0, min(3, idx))]


ColorLike = tuple[float, float, float] | str


def resolve_rgb(c: ColorLike) -> tuple[float, float, float]:
    return hex_to_rgb(c) if isinstance(c, str) else c


class VoxelPart:
    """Voxel volume for one rigid mesh part (Head, Hair, Hat, Tunic, ArmL, etc.)."""

    def __init__(self, name: str, pivot: tuple[float, float, float]):
        self.name = name
        self.pivot = pivot
        # cell -> (rgb, bright_no_ao)
        self.cells: dict[
            tuple[int, int, int], tuple[tuple[float, float, float], bool]
        ] = {}

    def put(
        self, x: int, y: int, z: int, color: ColorLike, *, bright: bool = False
    ) -> None:
        self.cells[(int(x), int(y), int(z))] = (resolve_rgb(color), bright)

    def put_if_empty(
        self, x: int, y: int, z: int, color: ColorLike, *, bright: bool = False
    ) -> None:
        key = (int(x), int(y), int(z))
        if key not in self.cells:
            self.cells[key] = (resolve_rgb(color), bright)

    def delete(self, x: int, y: int, z: int) -> None:
        self.cells.pop((int(x), int(y), int(z)), None)

    def box(
        self,
        x0: int,
        x1: int,
        y0: int,
        y1: int,
        z0: int,
        z1: int,
        color: ColorLike | Callable[[int, int, int], ColorLike | None],
        *,
        cut_xz: int = 0,
        bright: bool = False,
    ) -> None:
        if x0 > x1:
            x0, x1 = x1, x0
        if y0 > y1:
            y0, y1 = y1, y0
        if z0 > z1:
            z0, z1 = z1, z0
        cx = (x0 + x1) * 0.5
        cz = (z0 + z1) * 0.5
        rx = (x1 - x0) * 0.5
        rz = (z1 - z0) * 0.5
        for x in range(x0, x1 + 1):
            for z in range(z0, z1 + 1):
                if cut_xz > 0:
                    dx = max(0.0, abs(x - cx) - (rx - cut_xz))
                    dz = max(0.0, abs(z - cz) - (rz - cut_xz))
                    if dx + dz > cut_xz + 0.01:
                        continue
                for y in range(y0, y1 + 1):
                    c = color(x, y, z) if callable(color) else color
                    if c is not None:
                        self.put(x, y, z, c, bright=bright)

    def rounded_layer(
        self,
        y: int,
        rx: float,
        rz_back: float,
        rz_front: float,
        color: ColorLike | Callable[[int, int, int], ColorLike | None],
        *,
        cx: float = 0.0,
        cz: float = 0.0,
        power: float = 2.4,
        bright: bool = False,
    ) -> None:
        """Fill one horizontal superellipse slice (smoothly beveled corners, zero square blockiness)."""
        if rx <= 0 or (rz_back <= 0 and rz_front <= 0):
            return
        x_lo, x_hi = math.floor(cx - rx - 0.5), math.ceil(cx + rx + 0.5)
        z_lo, z_hi = math.floor(cz - rz_back - 0.5), math.ceil(cz + rz_front + 0.5)
        for x in range(x_lo, x_hi + 1):
            nx = abs(x - cx) / max(0.5, rx)
            if nx > 1.02:
                continue
            for z in range(z_lo, z_hi + 1):
                rz = rz_front if z >= cz else rz_back
                if rz <= 0:
                    continue
                nz = abs(z - cz) / max(0.5, rz)
                if (nx**power) + (nz**power) <= 1.02:
                    c = color(x, y, z) if callable(color) else color
                    if c is not None:
                        self.put(x, y, z, c, bright=bright)

    def ellipsoid(
        self,
        cx: float,
        cy: float,
        cz: float,
        rx: float,
        ry: float,
        rz: float,
        color: ColorLike | Callable[[int, int, int], ColorLike | None],
        *,
        power: float = 2.0,
        bright: bool = False,
    ) -> None:
        for x in range(math.floor(cx - rx - 0.5), math.ceil(cx + rx + 0.5) + 1):
            nx = abs(x - cx) / max(0.5, rx)
            if nx > 1.02:
                continue
            for y in range(math.floor(cy - ry - 0.5), math.ceil(cy + ry + 0.5) + 1):
                ny = abs(y - cy) / max(0.5, ry)
                if ny > 1.02:
                    continue
                for z in range(math.floor(cz - rz - 0.5), math.ceil(cz + rz + 0.5) + 1):
                    nz = abs(z - cz) / max(0.5, rz)
                    if (nx**power) + (ny**power) + (nz**power) <= 1.02:
                        c = color(x, y, z) if callable(color) else color
                        if c is not None:
                            self.put(x, y, z, c, bright=bright)

    def tube(
        self,
        points: list[tuple[float, float, float, float]],
        color: ColorLike | Callable[[int, int, int, float], ColorLike | None],
        *,
        bright: bool = False,
    ) -> None:
        """Sweep a variable-radius 3D tube along [(x, y, z, radius), ...]."""
        if len(points) < 2:
            return
        total_segs = len(points) - 1
        for i in range(total_segs):
            x0, y0, z0, r0 = points[i]
            x1, y1, z1, r1 = points[i + 1]
            dist = math.dist((x0, y0, z0), (x1, y1, z1))
            steps = max(2, math.ceil(dist * 2.5))
            for s in range(steps + 1):
                u = s / steps
                t = (i + u) / total_segs
                px = x0 + (x1 - x0) * u
                py = y0 + (y1 - y0) * u
                pz = z0 + (z1 - z0) * u
                rad = r0 + (r1 - r0) * u
                ir = max(0, math.ceil(rad + 0.25))
                for dx in range(-ir, ir + 1):
                    for dy in range(-ir, ir + 1):
                        for dz in range(-ir, ir + 1):
                            vx, vy, vz = round(px) + dx, round(py) + dy, round(pz) + dz
                            if math.dist((vx, vy, vz), (px, py, pz)) <= rad + 0.15:
                                c = color(vx, vy, vz, t) if callable(color) else color
                                if c is not None:
                                    self.put(vx, vy, vz, c, bright=bright)

    def mirror_x_into(self, name: str, pivot: tuple[float, float, float]) -> VoxelPart:
        other = VoxelPart(name, pivot)
        for (x, y, z), val in self.cells.items():
            other.cells[(-x, y, z)] = val
        return other


@dataclass
class CharacterRig:
    """Complete articulated voxel figurine with shared cross-part AO occlusion."""

    name: str
    parts: list[VoxelPart] = field(default_factory=list)

    def add_part(self, name: str, pivot: tuple[float, float, float]) -> VoxelPart:
        p = VoxelPart(name, pivot)
        self.parts.append(p)
        return p

    def add_mirrored_pair(
        self, base: str, right_part: VoxelPart
    ) -> tuple[VoxelPart, VoxelPart]:
        px, py, pz = right_part.pivot
        right_part.name = f"{base}R"
        left_part = right_part.mirror_x_into(f"{base}L", (-px, py, pz))
        self.parts.append(right_part)
        self.parts.append(left_part)
        return left_part, right_part

    def export_blender(
        self, out_dir: Path, *, voxel_size: float = VOXEL, save_blend: bool = True
    ) -> None:
        import bpy

        bpy.ops.wm.read_factory_settings(use_empty=True)

        mat = bpy.data.materials.new("TerrariaVoxelMat")
        if bpy.app.version < (5, 0, 0):
            mat.use_nodes = True
        nodes = mat.node_tree.nodes
        vc = nodes.new("ShaderNodeVertexColor")
        vc.layer_name = "Color"
        bsdf = nodes.get("Principled BSDF")
        mat.node_tree.links.new(vc.outputs[0], bsdf.inputs["Base Color"])
        bsdf.inputs["Roughness"].default_value = 1.0
        if "Specular IOR Level" in bsdf.inputs:
            bsdf.inputs["Specular IOR Level"].default_value = 0.0

        # Global occupancy set for crisp cross-part contact AO (e.g. hat brim over face,
        # beard over chest, collar over neck), while keeping joints cleanly separate meshes.
        all_occupied: set[tuple[int, int, int]] = set()
        for part in self.parts:
            all_occupied.update(part.cells.keys())

        # Face-normal shading multipliers (subtle, readable under flat matte Godot lights)
        face_shade = {
            (0, 1, 0): 1.06,  # +Y top
            (0, -1, 0): 0.78,  # -Y bottom
            (0, 0, 1): 1.02,  # +Z front
            (0, 0, -1): 0.89,  # -Z back
            (1, 0, 0): 0.94,  # +X side
            (-1, 0, 0): 0.94,  # -X side
        }
        ao_table = (1.0, 0.90, 0.81, 0.72)

        for part in self.parts:
            if not part.cells:
                continue
            verts: list[tuple[float, float, float]] = []
            faces: list[tuple[int, int, int, int]] = []
            paint: list[tuple[float, float, float, float]] = []
            px, py, pz = part.pivot
            local_cells = part.cells

            # Basis vectors per axis: (n, u, v) with u x v pointing along n
            face_dirs = (
                ((1, 0, 0), (0, 1, 0), (0, 0, 1)),
                ((-1, 0, 0), (0, 0, 1), (0, 1, 0)),
                ((0, 1, 0), (0, 0, 1), (1, 0, 0)),
                ((0, -1, 0), (1, 0, 0), (0, 0, 1)),
                ((0, 0, 1), (1, 0, 0), (0, 1, 0)),
                ((0, 0, -1), (0, 1, 0), (1, 0, 0)),
            )

            for (cx, cy, cz), (rgb, bright) in local_cells.items():
                for n, u, v in face_dirs:
                    nx, ny, nz = n
                    nb = (cx + nx, cy + ny, cz + nz)
                    if nb in local_cells:
                        continue

                    f_mul = 1.0 if bright else face_shade[n]
                    ux, uy, uz = u
                    vx, vy, vz = v
                    start = len(verts)

                    # Emit 4 corners in CCW order matching outward normal n
                    # Note: Blender mapping (x, -z, y) preserves handedness!
                    # Check: e_x x (-e_z) = e_y -> det = +1!
                    # Wait: (x, -z, y): det([[1,0,0],[0,0,-1],[0,1,0]]) = 1*(0 - (-1)) = +1! Right-handed!
                    quad_uv = ((-1, -1), (1, -1), (1, 1), (-1, 1))
                    corner_aos: list[float] = []
                    for su, sv in quad_uv:
                        qx = cx - px + (nx + su * ux + sv * vx) * 0.5
                        qy = cy - py + (ny + su * uy + sv * vy) * 0.5
                        qz = cz - pz + (nz + su * uz + sv * vz) * 0.5
                        verts.append(
                            (qx * voxel_size, -qz * voxel_size, qy * voxel_size)
                        )

                        if bright:
                            corner_aos.append(1.0)
                        else:
                            # Sample 3 neighbor voxels in the plane in front of this face
                            s1 = (
                                nb[0] + su * ux,
                                nb[1] + su * uy,
                                nb[2] + su * uz,
                            ) in all_occupied
                            s2 = (
                                nb[0] + sv * vx,
                                nb[1] + sv * vy,
                                nb[2] + sv * vz,
                            ) in all_occupied
                            sc = (
                                nb[0] + su * ux + sv * vx,
                                nb[1] + su * uy + sv * vy,
                                nb[2] + su * uz + sv * vz,
                            ) in all_occupied
                            occ = 3 if (s1 and s2) else (int(s1) + int(s2) + int(sc))
                            corner_aos.append(ao_table[occ])

                    # Flip diagonal if needed to avoid AO anisotropy artifacts
                    if corner_aos[0] + corner_aos[2] > corner_aos[1] + corner_aos[3]:
                        faces.append((start, start + 1, start + 2, start + 3))
                        order = (0, 1, 2, 3)
                    else:
                        faces.append((start + 1, start + 2, start + 3, start))
                        order = (1, 2, 3, 0)

                    for idx in order:
                        mul = f_mul * corner_aos[idx]
                        lr = srgb_to_linear(rgb[0] * mul)
                        lg = srgb_to_linear(rgb[1] * mul)
                        lb = srgb_to_linear(rgb[2] * mul)
                        paint.append((lr, lg, lb, 1.0))

            mesh = bpy.data.meshes.new(part.name)
            mesh.from_pydata(verts, [], faces)
            mesh.update()
            attr = mesh.color_attributes.new(
                name="Color", type="FLOAT_COLOR", domain="CORNER"
            )
            for el, col in zip(attr.data, paint):
                el.color = col
            mesh.materials.append(mat)
            obj = bpy.data.objects.new(part.name, mesh)
            bpy.context.collection.objects.link(obj)
            obj.location = (px * voxel_size, -pz * voxel_size, (py + 0.5) * voxel_size)

        out_dir.mkdir(parents=True, exist_ok=True)
        bpy.context.preferences.filepaths.save_version = 0
        if save_blend:
            bpy.ops.wm.save_as_mainfile(filepath=str(out_dir / f"{self.name}.blend"))
        bpy.ops.export_scene.gltf(
            filepath=str(out_dir / f"{self.name}.glb"), export_format="GLB"
        )


# ---------------------------------------------------------------------------
# High-Craft Anatomical Humanoid Base Builders (0.041m resolution)
# ---------------------------------------------------------------------------


def build_humanoid_head(
    part: VoxelPart,
    y_base: int,
    skin: Ramp,
    eye_hex: str,
    white_hex: str = "f7f7f7",
    *,
    brow_hex: str | None = None,
    blush_hex: str | None = None,
    nose: bool = True,
    ears: str = "human",  # "human" | "goblin" | "none"
    face_mode: str = "normal",  # "normal" | "eyepatch" | "cyborg" | "skull" | "mask_tiki" | "sleeping" | "truffle"
    jaw_y_shift: int = 0,
    stalk_slim: bool = False,
) -> None:
    """Sculpt a charming, rounded Terraria voxel head at y = y_base .. y_base + 14.

    Head spans ~15 voxels tall (y_base..y_base+14), x in [-6..+6], z in [-5..+6].
    """
    eye_rgb = hex_to_rgb(eye_hex)
    eye_dark = shift_rgb(eye_rgb, 0.55, -0.3)
    white_rgb = hex_to_rgb(white_hex)
    brow_rgb = hex_to_rgb(brow_hex) if brow_hex else skin.dark
    blush_rgb = hex_to_rgb(blush_hex) if blush_hex else shift_rgb(skin.mid, 0.94, 1.3)

    # Neck (y_base - 1 .. y_base) - compact snug Terraria proportion, zero giraffe neck
    neck_r = 2.6 if stalk_slim else 3.4
    for y in range(y_base - 1, y_base + 1):
        part.rounded_layer(
            y,
            neck_r,
            neck_r - 0.3,
            neck_r - 0.3,
            skin.dark if y == y_base - 1 else skin.mid,
            power=2.2,
        )

    if stalk_slim:
        # Truffle's organic tapered mushroom-stalk head
        for dy in range(14):
            y = y_base + dy
            rx = 3.8 + (0.6 if 3 <= dy <= 10 else 0.0) - (0.4 if dy >= 12 else 0.0)
            rz = 3.6 + (0.5 if 3 <= dy <= 10 else 0.0) - (0.3 if dy >= 12 else 0.0)
            part.rounded_layer(
                y,
                rx,
                rz,
                rz,
                lambda x, yy, z, dy=dy: (
                    skin.dark
                    if dy <= 1 or abs(x) >= 4
                    else skin.light
                    if abs(x) <= 1 and z > 0
                    else skin.mid
                ),
                power=2.2,
            )
        # Cute wide-set glowing periwinkle eyes on Truffle
        for s in (-1, 1):
            for dy in (6, 7, 8):
                part.put(
                    s * 2,
                    y_base + dy,
                    4,
                    eye_rgb if dy < 8 else shift_rgb(eye_rgb, 1.2, 0.3),
                    bright=True,
                )
                part.put(
                    s * 3,
                    y_base + dy,
                    4,
                    white_rgb if dy == 7 else eye_dark,
                    bright=(dy == 7),
                )
        return

    # Rounded slightly fuller Terraria chibi head volume (y_base .. y_base + 14)
    profile = [
        # (dy, rx, rz_back, rz_front)
        (0, 4.2, 3.4, 4.2),  # chin bottom
        (1, 5.8, 4.8, 5.6),  # lower jaw
        (2, 6.6, 5.4, 6.1),  # jaw / lower cheek
        (3, 6.9, 5.7, 6.4),  # cheeks
        (4, 7.0, 5.8, 6.5),  # cheeks / nose base
        (5, 7.0, 5.9, 6.5),  # eye lower
        (6, 7.0, 5.9, 6.5),  # eye mid
        (7, 7.0, 5.9, 6.5),  # eye upper
        (8, 7.0, 5.9, 6.5),  # brow line
        (9, 6.9, 5.9, 6.4),  # forehead lower
        (10, 6.8, 5.8, 6.2),  # forehead mid
        (11, 6.4, 5.5, 5.9),  # forehead upper
        (12, 5.8, 5.1, 5.3),  # crown base
        (13, 4.8, 4.3, 4.3),  # crown
        (14, 3.4, 3.1, 3.1),  # crown top
    ]
    for dy, rx, rzb, rzf in profile:
        y = y_base + dy + jaw_y_shift

        def _skin_color(
            x: int, yy: int, z: int, dy: int = dy
        ) -> tuple[float, float, float]:
            if dy == 0:
                return skin.dark
            if dy == 1 and abs(x) >= 5:
                return skin.dark
            if dy in (3, 4) and abs(x) in (4, 5) and z >= 5 and face_mode == "normal":
                return blush_rgb
            if dy >= 9 and z >= 4:
                return skin.mid
            if z >= 5 and abs(x) <= 2 and 2 <= dy <= 8:
                return skin.light
            if z < -2:
                return skin.dark
            return skin.mid

        part.rounded_layer(y, rx, rzb, rzf, _skin_color, power=2.5)

    y0 = y_base + jaw_y_shift

    # Subtle cute 3D voxel nose (clean light skin bump, no dark dot below!)
    if nose and face_mode not in ("cyborg", "skull", "mask_tiki"):
        part.put(0, y0 + 4, 7, skin.light)
        part.put(0, y0 + 5, 7, skin.light)
        if ears == "goblin":
            # Goblin Tinkerer's signature prominent hooked goblin nose!
            part.put(0, y0 + 4, 8, skin.light)
            part.put(0, y0 + 5, 8, skin.mid)
            part.put(0, y0 + 3, 7, skin.dark)

    # Face detail modes
    if face_mode == "normal" or face_mode == "eyepatch":
        for s in (-1, 1):
            # Eyepatch covers character's right eye (s = -1, viewer's left) on Pirate
            if face_mode == "eyepatch" and s == -1:
                patch_dark = hex_to_rgb("1c1a20")
                patch_mid = hex_to_rgb("312d38")
                for ex in range(-5, -1):
                    for ey in range(5, 9):
                        part.put(
                            ex,
                            y0 + ey,
                            6,
                            patch_dark if ey in (5, 8) or ex in (-5, -2) else patch_mid,
                        )
                        part.put(
                            ex,
                            y0 + ey,
                            7,
                            patch_dark if ey in (5, 8) or ex in (-5, -2) else patch_mid,
                        )
                # Diagonal eyepatch strap across temple/brow
                for sx, sy, sz in [
                    (-6, 8, 5),
                    (-7, 8, 3),
                    (-7, 9, 1),
                    (-1, 9, 6),
                    (0, 10, 6),
                    (2, 10, 6),
                ]:
                    part.put(sx, y0 + sy, sz, patch_dark)
                continue
            # Clean, charming 3-voxel-tall Terraria eyes (iris inboard x=±2..±3, sclera outboard x=±4..±5)
            for ey in (5, 6, 7):
                c_in = eye_dark if ey == 7 else eye_rgb
                part.put(s * 2, y0 + ey, 6, c_in, bright=(ey == 6))
                part.put(
                    s * 3,
                    y0 + ey,
                    6,
                    shift_rgb(eye_rgb, 1.2, 0.25) if ey == 7 else c_in,
                    bright=(ey == 7),
                )
                part.put(s * 4, y0 + ey, 6, white_rgb)
                part.put(s * 5, y0 + ey, 5, white_rgb)
            # Soft expressive brow cleanly 1 voxel above eyes
            for bx in (2, 3, 4):
                part.put(s * bx, y0 + 9, 6, brow_rgb)

    elif face_mode == "sleeping":
        # Peaceful closed horizontal eyelashes + rosy cheeks
        for s in (-1, 1):
            for ex in (2, 3, 4):
                part.put(s * ex, y0 + 6, 6, brow_rgb)
            part.put(s * 5, y0 + 7, 5, brow_rgb)
            part.put(s * 4, y0 + 4, 6, blush_rgb)

    elif face_mode == "cyborg":
        # Sleek metallic faceplate with glowing cyan right-eye visor & steel jaw seam
        dark_metal = hex_to_rgb("1a2a2e")
        visor_glow = hex_to_rgb("00ffff")
        visor_mid = hex_to_rgb("00b8c8")
        # Visor bar across eyes (dy = 5..8)
        for x in range(-5, 6):
            for ey in (5, 6, 7, 8):
                part.put(x, y0 + ey, 6, dark_metal)
        # Glowing cyan asymmetric cyber-eye on character's right (viewer left) + scanner slit
        for x in (-4, -3, -2):
            for ey in (6, 7):
                part.put(
                    x, y0 + ey, 7, visor_glow if x == -3 else visor_mid, bright=True
                )
        for x in (1, 2, 3, 4):
            part.put(x, y0 + 6, 7, visor_mid, bright=True)
        # Metallic mouth vent
        for x in (-2, -1, 0, 1, 2):
            part.put(x, y0 + 2, 6, dark_metal if x % 2 == 0 else skin.dark)

    elif face_mode == "skull":
        # Articulated bone-white skull with recessed dark sockets, glowing red pinpoint eyes & teeth
        socket = hex_to_rgb("1a1418")
        glow_red = hex_to_rgb("ff2028")
        bone_hi = skin.hi
        for s in (-1, 1):
            for ex in (2, 3, 4):
                for ey in (5, 6, 7, 8):
                    part.put(s * ex, y0 + ey, 6, socket)
            part.put(s * 3, y0 + 6, 6, glow_red, bright=True)
            part.put(s * 3, y0 + 7, 6, hex_to_rgb("ff6644"), bright=True)
        # Nasal cavity triangle
        part.put(0, y0 + 4, 6, socket)
        part.put(0, y0 + 5, 6, socket)
        # Grinning skull teeth row
        for tx in (-3, -2, -1, 0, 1, 2, 3):
            part.put(tx, y0 + 2, 6, socket if abs(tx) % 2 == 1 else bone_hi)
            part.put(tx, y0 + 1, 6, bone_hi if abs(tx) % 2 == 0 else skin.dark)

    elif face_mode == "mask_tiki":
        # Witch Doctor's iconic carved bone-white horned Tiki skull mask over lizard skin!
        bone = Ramp.from_hex("d9d6bc", "7a765e", "ecebd8", "f8f7ec")
        carve = hex_to_rgb("353224")
        amber = hex_to_rgb("ff5c26")
        amber_hi = hex_to_rgb("ffcf44")
        for dy in range(1, 12):
            w = 5 if 2 <= dy <= 10 else 4
            for x in range(-w, w + 1):
                c = bone.mid if abs(x) < w else bone.dark
                if dy in (10, 11) and abs(x) <= 2:
                    c = bone.hi
                part.put(x, y0 + dy, 6, c)
                if abs(x) <= w - 1 and 2 <= dy <= 10:
                    part.put(x, y0 + dy, 7, bone.light if abs(x) <= 1 else bone.mid)
        # Carved dark mask eye sockets with glowing amber-red eyes
        for s in (-1, 1):
            for ex in (2, 3, 4):
                for ey in (6, 7, 8):
                    part.put(s * ex, y0 + ey, 7, carve)
            part.put(s * 3, y0 + 7, 7, amber, bright=True)
            part.put(s * 2, y0 + 7, 7, amber_hi, bright=True)
        # Carved nose ridge & tribal snout/teeth
        for dy in (4, 5, 6, 7):
            part.put(0, y0 + dy, 8, bone.hi)
        for tx in (-3, -2, -1, 0, 1, 2, 3):
            part.put(tx, y0 + 2, 7, carve if abs(tx) % 2 == 1 else bone.hi)
            part.put(tx, y0 + 3, 7, carve if abs(tx) % 2 == 0 else bone.mid)

    # Ears
    if ears == "human":
        for s in (-1, 1):
            for ey in (5, 6, 7):
                part.put(s * 7, y0 + ey, 0, skin.mid if ey == 6 else skin.dark)
    elif ears == "goblin":
        # Long dramatic swept-back pointed goblin ears!
        for s in (-1, 1):
            part.tube(
                [
                    (s * 6.8, y0 + 6.0, 0.0, 1.3),
                    (s * 9.0, y0 + 6.8, -1.2, 1.1),
                    (s * 11.2, y0 + 7.6, -2.6, 0.8),
                    (s * 12.6, y0 + 8.3, -3.6, 0.45),
                ],
                lambda x, y, z, t: (
                    skin.light if t < 0.4 else skin.mid if t < 0.8 else skin.dark
                ),
            )


def build_torso(
    part: VoxelPart,
    y_bot: int,
    y_top: int,
    shirt: Ramp,
    *,
    belt: Ramp | None = None,
    buckle: ColorLike | None = None,
    collar_hex: ColorLike | None = None,
    coat: Ramp | None = None,  # Open coat lapels framing center shirt!
    apron: Ramp | None = None,  # White/indigo front apron!
    overalls: Ramp | None = None,  # Bib overalls with shoulder straps + front pocket!
    skirt: Ramp | None = None,  # Flared dress/robe extending down to y_skirt_bot
    y_skirt_bot: int = 3,
    skirt_trim: ColorLike | None = None,
    buttons: ColorLike | None = None,
    tie_hex: ColorLike | None = None,
    stripe_fn: Callable[[int, int, int], ColorLike | None] | None = None,
    slim: bool = False,
    burly: bool = False,
    bare_midriff: Ramp | None = None,  # Dryad / BestiaryGirl
    bare_shoulders: Ramp
    | None = None,  # Dryad / BestiaryGirl strapless/crop top neckline
) -> None:
    """Sculpt a refined, contoured torso with 1-voxel raised clothing relief."""
    base_rx = 5.4 if slim else (7.3 if burly else 6.4)
    base_rz = 3.8 if slim else (5.0 if burly else 4.3)
    belt_y = y_bot + 2

    for y in range(y_bot, y_top + 1):
        t = (y - y_bot) / max(1, y_top - y_bot)
        # Subtle anatomical taper: slightly narrower at waist, broader at chest/shoulders
        waist_pinch = (
            -0.35 * math.sin(t * math.pi) if not burly else 0.25 * math.sin(t * math.pi)
        )
        rx = base_rx + waist_pinch + (0.3 if t > 0.75 else 0.0)
        rz_f = base_rz + (0.35 if 0.45 <= t <= 0.8 else 0.0)
        rz_b = base_rz - 0.2

        def _torso_col(
            x: int, yy: int, z: int, t: float = t, rx: float = rx
        ) -> tuple[float, float, float]:
            if stripe_fn is not None:
                ov = stripe_fn(x, yy, z)
                if ov is not None:
                    return resolve_rgb(ov)
            if (
                bare_shoulders is not None
                and yy >= y_top - 2
                and not (abs(x) in (3, 4) and yy == y_top - 2)
            ):
                return (
                    bare_shoulders.light
                    if abs(x) <= 2 and z > 0
                    else bare_shoulders.mid
                )
            if bare_midriff is not None and yy <= y_bot + 4 and yy > y_bot:
                return bare_midriff.light if abs(x) <= 2 and z > 0 else bare_midriff.mid
            if coat is not None:
                # Open front shows shirt placket at abs(x) <= 2 on front (z > 1)
                if z >= 2 and abs(x) <= 2:
                    if tie_hex and x == 0 and yy >= y_bot + 4:
                        return resolve_rgb(tie_hex)
                    return shirt.light if abs(x) <= 1 else shirt.mid
                return (
                    coat.dark
                    if abs(x) >= int(rx) - 1
                    else coat.light
                    if z > 0 and abs(x) == 3
                    else coat.mid
                )
            if belt is not None and yy in (belt_y, belt_y + 1):
                return belt.dark if yy == belt_y else belt.mid
            if yy == y_top and abs(x) <= 3 and z >= 1 and collar_hex is not None:
                return resolve_rgb(collar_hex)
            if yy == y_bot:
                return shirt.dark
            return (
                shirt.light
                if z >= 3 and abs(x) <= 2
                else shirt.dark
                if z <= -3
                else shirt.mid
            )

        part.rounded_layer(y, rx, rz_b, rz_f, _torso_col, power=2.5)

    # Raised 3D relief details (protruding +1 voxel on front/back!)
    z_front = round(base_rz) + 1

    # Collar trim around neck
    if collar_hex is not None:
        c_col = resolve_rgb(collar_hex)
        for x in range(-3, 4):
            part.put(x, y_top, z_front - 1, c_col)
            if abs(x) in (2, 3):
                part.put(x, y_top - 1, z_front, c_col)

    # Coat lapels protruding 1 voxel proud
    if coat is not None:
        for y in range(y_bot + 1, y_top):
            for s in (-1, 1):
                lx = s * (3 if y < y_top - 2 else 2)
                part.put(lx, y, z_front, coat.light if y > y_bot + 4 else coat.mid)
        if buttons is not None:
            b_col = resolve_rgb(buttons)
            for by in range(y_bot + 4, y_top - 1, 3):
                part.put(3, by, z_front, b_col, bright=True)
                part.put(-3, by, z_front, b_col, bright=True)
    elif buttons is not None:
        b_col = resolve_rgb(buttons)
        for by in range(y_bot + 4, y_top - 1, 3):
            part.put(0, by, z_front, b_col)

    # Raised Belt + Gleaming Buckle
    if belt is not None:
        for x in range(-int(base_rx), int(base_rx) + 1):
            for z in range(-int(base_rz), int(base_rz) + 1):
                if (x, belt_y, z) in part.cells:
                    # Push outer rim of belt 1 voxel out on front/sides
                    pass
        for x in range(-int(base_rx) + 1, int(base_rx)):
            part.put(x, belt_y, z_front, belt.dark)
            part.put(x, belt_y + 1, z_front, belt.mid)
            part.put(x, belt_y, -int(base_rz), belt.dark)
        if buckle is not None:
            bk = resolve_rgb(buckle)
            for bx in (-1, 0, 1):
                part.put(bx, belt_y, z_front + 1, bk, bright=True)
                part.put(bx, belt_y + 1, z_front + 1, bk, bright=True)

    # Raised Overalls bib, straps, and front pocket (Mechanic / Painter)
    if overalls is not None:
        for y in range(y_bot, y_top - 3):
            for x in range(-4, 5):
                part.put(x, y, z_front, overalls.light if abs(x) <= 2 else overalls.mid)
        # Shoulder straps running up front & over shoulders to back
        for s in (-1, 1):
            for y in range(y_top - 4, y_top + 1):
                part.put(s * 3, y, z_front, overalls.mid)
                part.put(s * 4, y, z_front - 1, overalls.dark)
                part.put(s * 3, y, -int(base_rz), overalls.dark)
            part.put(s * 3, y_top + 1, 0, overalls.light)
            part.put(s * 3, y_top + 1, 1, overalls.light)
            part.put(s * 3, y_top + 1, -1, overalls.mid)
        # Front pocket
        for x in range(-2, 3):
            for y in range(y_bot + 3, y_bot + 6):
                part.put(
                    x, y, z_front + 1, overalls.dark if y == y_bot + 5 else overalls.hi
                )

    # Raised Apron (Tavernkeep / Stylist / Demolitionist)
    if apron is not None:
        for y in range(max(y_bot - 4, 4), y_top - 2):
            w = 4 if y >= y_bot else 5
            for x in range(-w, w + 1):
                c = (
                    apron.dark
                    if abs(x) == w or y == max(y_bot - 4, 4)
                    else apron.hi
                    if abs(x) <= 2
                    else apron.light
                )
                part.put(x, y, z_front, c)
        # Neck loop or straps
        for s in (-1, 1):
            for y in range(y_top - 3, y_top + 1):
                part.put(s * 2, y, z_front, apron.light)
        # Waist tie ribbon wrapping around back
        for x in range(-int(base_rx), int(base_rx) + 1):
            part.put(x, belt_y + 1, -int(base_rz), apron.light)

    # Flared Skirt / Dress / Robe extending cleanly over legs
    if skirt is not None:
        h_sk = max(1, y_bot - y_skirt_bot)
        for y in range(y_skirt_bot, y_bot + 1):
            u = (y_bot - y) / h_sk  # 0 at waist, 1 at hem
            rx_s = base_rx + 0.4 + u * 2.2
            rz_s = base_rz + 0.2 + u * 1.6
            is_hem = y <= y_skirt_bot + 1
            for x in range(-math.ceil(rx_s) - 1, math.ceil(rx_s) + 2):
                nx = abs(x) / max(0.5, rx_s)
                if nx > 1.02:
                    continue
                for z in range(-math.ceil(rz_s) - 1, math.ceil(rz_s) + 2):
                    nz = abs(z) / max(0.5, rz_s)
                    r_val = (nx**2.3) + (nz**2.3)
                    # Hollow interior below y_bot-2 so boots/legs read nicely inside hem
                    if r_val <= 1.02 and (y >= y_bot - 1 or r_val >= 0.48):
                        if is_hem and skirt_trim is not None:
                            c = resolve_rgb(skirt_trim)
                        else:
                            # Soft vertical fabric pleats!
                            pleat = (abs(x) + (1 if z < 0 else 0)) % 3
                            c = (
                                skirt.dark
                                if pleat == 0
                                else skirt.light
                                if pleat == 2 and z > 0
                                else skirt.mid
                            )
                        part.put(x, y, z, c)


def build_arm_right(
    y_hand_bot: int,
    y_shoulder_top: int,
    sleeve: Ramp,
    skin: Ramp,
    *,
    cuff_hex: ColorLike | None = None,
    sleeve_end_y: int | None = None,  # below this y is bare forearm/hand
    x_inner: int = 6,
    slim: bool = False,
    puffed_shoulder: bool = False,
    gloved: Ramp | None = None,
) -> VoxelPart:
    """Sculpt one articulated right arm (mirrored cleanly into ArmL & ArmR)."""
    arm_w = 3 if slim else 4  # voxels wide in X
    pivot_x = x_inner + (arm_w - 1) * 0.5
    pivot_y = y_shoulder_top - 1.5
    part = VoxelPart("ArmR", (pivot_x, pivot_y, 0.0))

    if sleeve_end_y is None:
        sleeve_end_y = y_hand_bot + 5

    hand_ramp = gloved if gloved is not None else skin

    for y in range(y_hand_bot, y_shoulder_top + 1):
        is_hand = y < y_hand_bot + 4
        is_bare = y < sleeve_end_y
        is_cuff = cuff_hex is not None and y == sleeve_end_y
        is_shoulder = y >= y_shoulder_top - 2

        # Slight rounded cap at top of shoulder and bottom of fist
        cx = pivot_x
        rx = (arm_w * 0.5) + (
            0.65 if puffed_shoulder and y >= y_shoulder_top - 4 else 0.0
        )
        if y == y_shoulder_top or y == y_hand_bot:
            rx -= 0.55
        rz = (2.1 if slim else 2.5) + (
            0.55 if puffed_shoulder and y >= y_shoulder_top - 4 else 0.0
        )
        if is_hand:
            rz = 2.0 if slim else 2.3
        if y == y_shoulder_top or y == y_hand_bot:
            rz -= 0.5

        def _arm_col(
            x: int,
            yy: int,
            z: int,
            is_cuff: bool = is_cuff,
            is_hand: bool = is_hand,
            is_bare: bool = is_bare,
            is_shoulder: bool = is_shoulder,
        ) -> tuple[float, float, float]:
            if is_cuff:
                return resolve_rgb(cuff_hex)  # type: ignore[arg-type]
            if is_hand:
                return (
                    hand_ramp.dark
                    if yy == y_hand_bot or z < -1
                    else hand_ramp.light
                    if z >= 1
                    else hand_ramp.mid
                )
            if is_bare:
                return skin.dark if z < -1 else skin.light if z >= 1 else skin.mid
            if is_shoulder and yy == y_shoulder_top:
                return sleeve.hi
            return sleeve.dark if z <= -2 else sleeve.light if z >= 1 else sleeve.mid

        part.rounded_layer(y, rx, rz, rz, _arm_col, cx=cx, cz=0.0, power=2.2)

    # Subtle thumb bump on front-inner edge of hand
    part.put(x_inner, y_hand_bot + 2, 2, hand_ramp.light)
    return part


def build_leg_right(
    y_hip_top: int,
    pants: Ramp,
    boot: Ramp,
    *,
    boot_h: int = 4,
    x_center: float = 3.2,
    slim: bool = False,
    bare_skin: Ramp | None = None,
    shorts_y: int | None = None,
    sock_stripes: list[ColorLike] | None = None,
) -> VoxelPart:
    """Sculpt one articulated right leg + rounded boot (mirrored into LegL & LegR)."""
    part = VoxelPart("LegR", (x_center, float(y_hip_top - 1), 0.0))
    rx_base = 2.0 if slim else 2.5
    rz_base = 2.4 if slim else 2.8

    for y in range(y_hip_top + 1):
        is_boot = y < boot_h
        is_sole = y == 0
        rx = rx_base + (0.2 if is_boot else 0.0)
        rz_b = rz_base + (0.2 if is_boot else 0.0)
        rz_f = rz_base + (1.3 if is_boot and y <= 2 else 0.4 if is_boot else 0.0)

        def _leg_col(
            x: int,
            yy: int,
            z: int,
            is_sole: bool = is_sole,
            is_boot: bool = is_boot,
        ) -> tuple[float, float, float]:
            if is_sole:
                return boot.dark
            if is_boot:
                if yy == boot_h - 1:
                    return boot.hi if z > 0 else boot.light
                return boot.light if z >= 2 else boot.dark if z <= -2 else boot.mid
            if sock_stripes is not None and yy < boot_h + len(sock_stripes) * 2:
                idx = (yy - boot_h) // 2
                return resolve_rgb(sock_stripes[idx % len(sock_stripes)])
            if bare_skin is not None and (shorts_y is None or yy < shorts_y):
                return (
                    bare_skin.light
                    if z > 0
                    else bare_skin.dark
                    if z < -1
                    else bare_skin.mid
                )
            return (
                pants.light
                if z >= 1 and abs(x - x_center) <= 1.2
                else pants.dark
                if z <= -2
                else pants.mid
            )

        part.rounded_layer(y, rx, rz_b, rz_f, _leg_col, cx=x_center, cz=0.0, power=2.3)
    return part


# ---------------------------------------------------------------------------
# Reusable Iconic Hair & Headgear Builders (0.041m precision!)
# ---------------------------------------------------------------------------


def build_hair_cap(
    part: VoxelPart,
    y_head: int,
    hair: Ramp,
    *,
    style: str = "short",  # "short"|"messy"|"afro"|"long"|"ponytail"|"bun"|"wavy_long"|"side_locks"|"wild"
    bow_ramp: Ramp | None = None,
    flower_hex: str | None = None,
    bangs: bool = True,
    keep_top_open: bool = False,  # True when wearing a fitted hat/helmet
    extra_volume: bool = False,  # Extra bouncy iconic Terraria hair volume!
) -> None:
    """Sculpt lush organic layered hair with smooth waves & zero checkerboard/zebra striping."""
    vol = 1.0 if extra_volume else 0.0
    # Back & temple coverage around head (y_head+2 .. y_head+16)
    y_top_hair = y_head + (11 if keep_top_open else (17 if extra_volume else 16))
    for dy in range(2, y_top_hair - y_head + 1):
        y = y_head + dy
        if dy <= 10:
            rx = (
                (8.3 if extra_volume else 7.6)
                if style in ("afro", "wavy_long", "wild", "messy", "long")
                else 7.4
            )
            rz_b = (
                (7.6 if extra_volume else 7.0)
                if style in ("afro", "wild", "wavy_long", "messy")
                else 6.8
            )
            for x in range(-math.ceil(rx), math.ceil(rx) + 1):
                for z in range(-math.ceil(rz_b), 4):
                    # Keep face front clear!
                    if abs(x) <= 5 and z >= -2:
                        continue
                    if abs(x) == 6 and z >= 2:
                        continue
                    nx = abs(x) / rx
                    nz = abs(z) / rz_b if z < 0 else abs(z) / 5.0
                    if (nx**2.3) + (nz**2.3) <= 1.05:
                        # Smooth sculpted volume shading (broad crown sheen, darker lower nape/edges)
                        wave = math.sin(dy * 0.55 + abs(x) * 0.35)
                        c = (
                            hair.dark
                            if dy <= 3 or abs(x) >= rx - 0.8
                            else hair.light
                            if wave > 0.55 and dy >= 6
                            else hair.mid
                        )
                        part.put(x, y, z, c)
        else:
            # Crown dome on top of head (dy = 11..16/17)
            d_top = dy - 11
            max_d = max(1, (y_top_hair - y_head) - 11)
            u_top = d_top / max_d
            rx = max(
                2.8, (7.7 + vol * 0.8) * math.sqrt(max(0.15, 1.0 - (u_top * 0.88) ** 2))
            )
            rz = max(
                2.5, (7.1 + vol * 0.7) * math.sqrt(max(0.15, 1.0 - (u_top * 0.88) ** 2))
            )
            part.rounded_layer(
                y,
                rx,
                rz,
                rz + (0.9 if bangs and dy <= 13 else 0.0),
                lambda x, yy, z, u_top=u_top: (
                    hair.hi
                    if u_top >= 0.65 and z >= -1
                    else hair.light
                    if u_top >= 0.35 and z >= 1
                    else hair.dark
                    if z <= -5
                    else hair.mid
                ),
                power=2.2,
            )

    # Lush sculpted bangs sweeping across forehead (y_head+9 .. y_head+12, z = 6..8)
    if bangs:
        bang_pattern = (
            [-6, -5, -4, -3, -2, -1, 0, 1, 2, 3, 4, 5, 6],
            [-6, -5, -4, -3, -2, -1, 0, 1, 2, 3, 4, 5, 6],
            [-6, -5, -4, -3, -1, 0, 3, 4, 5, 6],
            [-6, -5, -2, 4, 5, 6],
        )
        for row_i, xs in enumerate(bang_pattern):
            by = y_head + 12 - row_i
            for x in xs:
                c = (
                    hair.hi
                    if row_i == 0 and abs(x) <= 3
                    else hair.light
                    if row_i <= 1 and abs(x) <= 4
                    else hair.dark
                    if row_i == 3
                    else hair.mid
                )
                part.put(x, by, 6, c)
                if row_i <= 2 and abs(x) <= 5:
                    part.put(x, by, 7, hair.light if row_i <= 1 else hair.mid)
                if extra_volume and row_i == 1 and abs(x) <= 3:
                    part.put(x, by, 8, hair.hi)

    # Style-specific sculpted tufts / locks / tails
    if style == "messy":
        # Asymmetric tousled spiky Terraria tufts (Guide / Angler — breaks up bowl-cut silhouette!)
        spikes = [
            (-6, 15, 1),
            (-5, 16, 2),
            (-4, 17, 2),
            (-2, 18, 2),
            (0, 17, 1),
            (2, 18, 1),
            (4, 17, 2),
            (5, 16, 1),
            (6, 15, 0),
            (-3, 17, -2),
            (1, 17, -3),
            (4, 16, -2),
            (-6, 13, 4),
            (6, 13, 3),
            (-4, 9, 7),
            (-3, 8, 7),
            (-1, 9, 8),
            (0, 8, 7),
            (2, 9, 8),
            (4, 9, 7),
        ]
        for tx, tdy, tz in spikes:
            part.put(
                tx,
                y_head + tdy,
                tz,
                hair.hi if tdy >= 17 else hair.light if tdy >= 15 else hair.mid,
            )
            part.put(tx, y_head + tdy - 1, tz, hair.light if tdy >= 16 else hair.mid)
            if tdy >= 17:
                part.put(tx + (1 if tx < 0 else -1), y_head + tdy - 1, tz, hair.mid)

    elif style == "afro":
        part.ellipsoid(
            0.0,
            y_head + 12.6,
            -0.3,
            8.0,
            4.5,
            7.3,
            lambda x, y, z: (
                hair.hi
                if y >= y_head + 15 and (x + z) % 3 == 0
                else hair.light
                if (x * 3 + y + z * 2) % 4 == 0
                else hair.mid
                if (x + y) % 3
                else hair.dark
            ),
            power=2.1,
        )
        for x in range(-6, 7):
            for y in range(y_head + 2, y_head + 10):
                for z in range(1, 9):
                    part.delete(x, y, z)

    elif style in ("long", "wavy_long"):
        # Silky smooth cascading long hair seamlessly blended from crown (y_head+12) down to tapered tips!
        y_end = y_head - (14 if style == "wavy_long" else 12)
        y_start = y_head + 12
        for y in range(max(4, y_end), y_start + 1):
            u = (y_start - y) / max(1, y_start - max(4, y_end))
            # Smoothly taper top blend into crown (u < 0.25) and gently point tips at bottom (u > 0.85)
            crown_blend = min(1.0, u / 0.22)
            tip_taper = max(0.35, 1.0 - max(0.0, (u - 0.82) / 0.18) * 0.65)
            wave = (
                math.sin(u * 4.5) * (1.0 if style == "wavy_long" else 0.4) * crown_blend
            )
            w = (7.4 + vol * 0.6) * tip_taper * (0.86 + 0.14 * crown_blend)
            z_b = -6.8 - crown_blend * (1.4 + u * 0.8) - wave * 0.65
            z_f = -4.2 - u * 0.5
            is_sheen_band = abs(math.sin(u * 4.8 - 0.6)) > 0.85 and u > 0.15
            for x in range(-math.ceil(w), math.ceil(w) + 1):
                for z in range(math.floor(z_b), math.ceil(z_f) + 1):
                    if abs(x) >= w - 0.5 and z > z_f - 1:
                        continue
                    c = (
                        hair.dark
                        if abs(x) >= w - 1.1 or y <= y_end + 1
                        else hair.hi
                        if is_sheen_band and abs(x) <= w * 0.55 and z <= z_b + 1.5
                        else hair.light
                        if abs(x) <= w * 0.45 and z <= z_b + 1.5
                        else hair.mid
                    )
                    part.put(x, y, z, c)
        # Soft side locks framing cheeks & shoulders
        for s in (-1, 1):
            for dy in range(-5, 6):
                part.put(s * 7, y_head + dy, 2, hair.light if dy > 0 else hair.mid)
                part.put(s * 7, y_head + dy, 1, hair.mid)
                if extra_volume and dy >= -2:
                    part.put(s * 8, y_head + dy, 0, hair.light if dy >= 3 else hair.mid)
                if dy >= -1:
                    part.put(s * 7, y_head + dy, 0, hair.dark)

    elif style == "ponytail":
        # Swinging sculpted high ponytail + lush side temple locks
        part.tube(
            [
                (0.0, y_head + 11.0, -7.0, 2.0),
                (0.0, y_head + 10.0, -9.2, 2.7),
                (0.0, y_head + 6.8, -10.5, 2.8),
                (0.0, y_head + 2.5, -10.9, 2.3),
                (0.0, y_head - 1.2, -11.3, 1.5),
                (0.0, y_head - 3.2, -11.8, 0.8),
            ],
            lambda x, y, z, t: (
                hair.hi
                if t < 0.25
                else hair.light
                if abs(x) <= 1 and t < 0.7
                else hair.dark
                if t > 0.85
                else hair.mid
            ),
        )
        for s in (-1, 1):
            for dy in range(1, 9):
                part.put(s * 7, y_head + dy, 2, hair.light if dy >= 5 else hair.mid)

    elif style == "wild":
        for s in (-1, 1):
            part.tube(
                [
                    (s * 6.5, y_head + 9.5, 0.0, 2.0),
                    (s * 7.8, y_head + 5.0, -1.5, 1.9),
                    (s * 7.2, y_head + 1.0, -3.5, 1.6),
                    (s * 6.2, y_head - 3.0, -4.5, 1.1),
                ],
                lambda x, y, z, t: (
                    hair.light if t < 0.4 else hair.mid if t < 0.8 else hair.dark
                ),
            )
        for tx, tdy, tz in [
            (-4, 16, 0),
            (0, 17, -1),
            (4, 16, 1),
            (-2, 17, 2),
            (2, 16, -3),
        ]:
            part.put(tx, y_head + tdy, tz, hair.hi)

    if bow_ramp is not None:
        part.box(-1, 1, y_head + 15, y_head + 17, 1, 3, bow_ramp.dark)
        for s in (-1, 1):
            part.tube(
                [
                    (s * 1.5, y_head + 16.0, 2.0, 1.3),
                    (s * 4.5, y_head + 18.2, 1.2, 1.8),
                    (s * 5.8, y_head + 17.0, 0.2, 1.4),
                    (s * 3.0, y_head + 15.5, 1.5, 1.0),
                ],
                lambda x, y, z, t: (
                    bow_ramp.hi
                    if t < 0.45
                    else bow_ramp.light
                    if t < 0.75
                    else bow_ramp.mid
                ),
            )

    if flower_hex is not None:
        fl = Ramp.from_hex(flower_hex)
        part.ellipsoid(
            2.5,
            y_head + 16.2,
            2.5,
            2.1,
            1.6,
            1.9,
            lambda x, y, z: fl.hi if y >= y_head + 17 else fl.mid,
        )
        part.put(2, y_head + 17, 3, "ffe552", bright=True)


def build_beard(
    part: VoxelPart,
    y_head: int,
    beard: Ramp,
    *,
    style: str = "long",  # "long"|"dwarf"|"goatee"|"neat"|"pirate"|"santa"|"mustache_full"
) -> None:
    """Sculpt rich 3D layered facial hair protruding cleanly in front of chin/chest."""
    if style == "long":
        # Pointed wizard/merchant/oldman snowy beard + mustache
        layers = [
            (3, 5.2, 5, 7),
            (2, 5.6, 5, 8),
            (1, 5.4, 5, 8),
            (0, 5.0, 5, 8),
            (-1, 4.4, 5, 8),
            (-2, 3.8, 5, 8),
            (-3, 3.2, 5, 7),
            (-4, 2.5, 5, 7),
            (-5, 1.8, 5, 7),
            (-6, 1.0, 5, 6),
        ]
        for dy, w, zlo, zhi in layers:
            for x in range(-int(w), int(w) + 1):
                for z in range(zlo, zhi + 1):
                    if abs(x) == int(w) and z == zhi and w >= 2:
                        continue
                    c = (
                        beard.hi
                        if abs(x) <= 1 and z == zhi
                        else beard.dark
                        if abs(x) >= int(w)
                        else beard.mid
                    )
                    part.put(x, y_head + dy, z, c)
        # Cheek sideburns connecting beard to temples
        for s in (-1, 1):
            for dy in (2, 3, 4):
                part.put(s * 6, y_head + dy, 3, beard.mid)
                part.put(s * 6, y_head + dy, 4, beard.light)

    elif style == "santa":
        # Extra lush, fluffy rounded Santa beard + thick sculpted curled mustache!
        for dy, w, zhi in [
            (4, 5.5, 8),
            (3, 6.2, 9),
            (2, 6.4, 9),
            (1, 6.0, 9),
            (0, 5.5, 9),
            (-1, 5.0, 9),
            (-2, 4.3, 8),
            (-3, 3.4, 8),
            (-4, 2.3, 7),
            (-5, 1.2, 7),
        ]:
            for x in range(-int(w), int(w) + 1):
                for z in range(5, zhi + 1):
                    if abs(x) >= w - 0.6 and z >= zhi - 1:
                        continue
                    c = (
                        beard.hi
                        if z >= zhi - 1 and abs(x) <= 3
                        else beard.dark
                        if abs(x) >= int(w)
                        else beard.light
                    )
                    part.put(x, y_head + dy, z, c)
        # Curled mustache wings
        for s in (-1, 1):
            part.tube(
                [
                    (0, y_head + 3.5, 8.2, 1.1),
                    (s * 3.0, y_head + 3.2, 8.5, 1.3),
                    (s * 5.2, y_head + 4.0, 7.2, 1.0),
                ],
                lambda x, y, z, t: beard.hi if t < 0.6 else beard.light,
            )

    elif style == "dwarf":
        # Wide thick fiery-orange Demolitionist dwarf beard (clean sculpted locks, no plaid!)
        for dy, w, zhi in [
            (3, 6.4, 8),
            (2, 6.8, 9),
            (1, 6.6, 9),
            (0, 6.2, 9),
            (-1, 5.6, 9),
            (-2, 5.0, 8),
            (-3, 4.2, 8),
            (-4, 3.2, 8),
            (-5, 2.0, 7),
        ]:
            for x in range(-int(w), int(w) + 1):
                for z in range(5, zhi + 1):
                    if abs(x) >= w - 0.5 and z == zhi and w >= 2:
                        continue
                    c = (
                        beard.hi
                        if dy >= 2 and abs(x) <= 3 and z == zhi
                        else beard.dark
                        if abs(x) >= int(w) or dy <= -4
                        else beard.light
                        if abs(x) <= 2 and z >= zhi - 1
                        else beard.mid
                    )
                    part.put(x, y_head + dy, z, c)

    elif style == "pirate":
        # Big rugged bushy auburn Pirate beard!
        for dy, w, zhi in [
            (3, 6.4, 8),
            (2, 6.8, 9),
            (1, 6.4, 9),
            (0, 5.8, 9),
            (-1, 5.0, 8),
            (-2, 4.2, 8),
            (-3, 3.0, 7),
            (-4, 1.8, 7),
        ]:
            for x in range(-int(w), int(w) + 1):
                for z in range(5, zhi + 1):
                    c = (
                        beard.light
                        if abs(x) <= 2 and z == zhi
                        else beard.dark
                        if abs(x) >= int(w)
                        else beard.mid
                    )
                    part.put(x, y_head + dy, z, c)

    elif style == "mustache_full":
        # Burly Tavernkeep horseshoe mustache + stout jaw beard
        for x in range(-4, 5):
            for dy in (1, 2, 3):
                if dy == 2 and abs(x) <= 1:
                    continue  # mouth opening under mustache
                part.put(x, y_head + dy, 7, beard.light if dy == 3 else beard.mid)
        for x in range(-5, 6):
            for dy in (0, 1):
                part.put(x, y_head + dy, 6, beard.dark if dy == 0 else beard.mid)
            part.put(x, y_head + 3, 7, beard.hi if abs(x) <= 2 else beard.mid)
        for s in (-1, 1):
            for dy in (1, 2, 3, 4):
                part.put(s * 5, y_head + dy, 5, beard.mid)
                part.put(s * 6, y_head + dy, 4, beard.dark)

    elif style in ("neat", "goatee"):
        # Refined pointed beard/goatee (DyeTrader, Clothier, TaxCollector)
        max_w = 5 if style == "neat" else 4
        for dy, w in [
            (3, max_w),
            (2, max_w),
            (1, max_w - 1),
            (0, max_w - 1),
            (-1, max_w - 2),
            (-2, 1),
        ]:
            for x in range(-w, w + 1):
                for z in range(5, 8):
                    if abs(x) == w and z == 7 and w >= 2:
                        continue
                    part.put(
                        x,
                        y_head + dy,
                        z,
                        beard.light
                        if abs(x) <= 1 and z == 7
                        else beard.dark
                        if abs(x) == w
                        else beard.mid,
                    )


def build_hat(
    part: VoxelPart,
    y_head: int,
    hat: Ramp,
    *,
    kind: str,
    band_hex: ColorLike | None = None,
    accent_hex: ColorLike | None = None,
    plume_hex: ColorLike | None = None,
    goggles: bool = False,
) -> None:
    """Sculpt unmistakable, non-boxy Terraria 3D hats with curves, brims & ornaments!"""
    y0 = y_head + 10  # Hat sits neatly across brow line
    band_c = resolve_rgb(band_hex) if band_hex else hat.dark
    acc_c = resolve_rgb(accent_hex) if accent_hex else hat.hi

    if kind == "wizard":
        # Iconic curved pointed Wizard hat with wide brim, golden band & glowing yellow stars!
        for dy in (0, 1):
            part.rounded_layer(
                y0 + dy,
                10.5 - dy * 0.8,
                9.8 - dy * 0.8,
                10.6 - dy * 0.8,
                lambda x, y, z, dy=dy: (
                    hat.dark
                    if dy == 0 and (abs(x) >= 9 or abs(z) >= 9)
                    else hat.light
                    if dy == 1 and z > 2
                    else hat.mid
                ),
                power=2.1,
            )
        # Golden band around crown base
        for dy in (2, 3):
            part.rounded_layer(
                y0 + dy,
                6.8,
                6.4,
                6.5,
                lambda x, y, z: acc_c if (x + z) % 3 != 0 else band_c,
                power=2.1,
            )
        # Curved drooping cone sweeping gracefully backward & slightly sideways!
        pts = [
            (0.0, y0 + 4.0, 0.0, 6.2),
            (0.2, y0 + 7.5, -0.4, 4.8),
            (0.6, y0 + 11.0, -1.6, 3.4),
            (1.2, y0 + 14.0, -3.5, 2.2),
            (1.8, y0 + 15.8, -6.0, 1.3),
            (2.2, y0 + 14.8, -8.2, 0.7),
        ]
        part.tube(
            pts,
            lambda x, y, z, t: (
                hat.hi
                if t > 0.75
                else hat.light
                if z > 0
                else hat.dark
                if z < -4
                else hat.mid
            ),
        )
        # Golden stars sprinkled across the wizard cone
        for sx, sy, sz in [
            (-3, y0 + 6, 4),
            (3, y0 + 7, 4),
            (0, y0 + 10, 3),
            (-2, y0 + 12, 0),
            (4, y0 + 1, 7),
            (-5, y0 + 1, 6),
        ]:
            part.put(sx, sy, sz, acc_c, bright=True)

    elif kind == "santa":
        # Fluffy white fur cuff + slouchy curved red velvet Santa cap + dangling white pom-pom!
        fur = Ramp.from_hex("ece8e0", "b8b4ac", "f8f6f2", "ffffff")
        for dy in (0, 1, 2):
            part.rounded_layer(
                y0 + dy,
                7.6 + (0.3 if dy == 1 else 0.0),
                7.2,
                7.5,
                lambda x, y, z, dy=dy: (
                    fur.hi if dy == 1 and z > 0 else fur.light if dy == 2 else fur.mid
                ),
                power=2.1,
            )
        part.tube(
            [
                (0.0, y0 + 3.5, 0.0, 6.0),
                (0.5, y0 + 6.8, -0.5, 4.9),
                (2.2, y0 + 9.5, -1.5, 3.6),
                (4.8, y0 + 10.2, -2.5, 2.4),
                (6.8, y0 + 8.0, -3.2, 1.5),
            ],
            lambda x, y, z, t: hat.hi if z > 1 else hat.dark if y < y0 + 5 else hat.mid,
        )
        # Fluffy dangling white pom-pom at tip
        part.ellipsoid(
            7.5,
            y0 + 6.5,
            -3.5,
            2.2,
            2.2,
            2.2,
            lambda x, y, z: fur.hi if y > y0 + 7 else fur.light,
        )

    elif kind == "tricorn":
        # Dramatic wide Pirate captain tricorn hat with flared upturned wings & crisp skull emblem!
        for dy in (0, 1):
            part.rounded_layer(
                y0 + dy, 10.4, 8.8, 10.2, hat.dark if dy == 0 else hat.mid, power=2.0
            )
        # Flared upturned front/side brim curl rising boldly above crown!
        for dy in (2, 3, 4, 5, 6):
            rx = 10.8 - abs(dy - 4) * 0.5
            rz_f = 9.6 - (dy - 2) * 0.35
            rz_b = 7.8 - (dy - 2) * 0.45
            part.rounded_layer(
                y0 + dy,
                rx,
                rz_b,
                rz_f,
                lambda x, y, z, dy=dy: (
                    hat.hi
                    if dy >= 5 and (abs(x) >= 6 or z >= 6)
                    else hat.light
                    if z >= 3
                    else hat.dark
                    if dy == 2
                    else hat.mid
                ),
                power=2.1,
            )
        # Inner domed captain crown
        for dy in (5, 6, 7, 8):
            part.rounded_layer(
                y0 + dy,
                6.8 - (dy - 5) * 1.1,
                6.2 - (dy - 5) * 0.9,
                5.8 - (dy - 5) * 0.9,
                hat.mid if dy < 8 else hat.light,
                power=2.0,
            )
        # Crisp skull & crossbones emblem on front peak!
        for sx in (-1, 0, 1):
            for sy in (2, 3, 4, 5):
                part.put(sx, y0 + sy, 9, acc_c, bright=True)
        part.put(-1, y0 + 4, 9, hat.dark)
        part.put(1, y0 + 4, 9, hat.dark)
        part.put(-2, y0 + 2, 9, acc_c, bright=True)
        part.put(2, y0 + 2, 9, acc_c, bright=True)

    elif kind == "tophat":
        # Sleek Victorian top hat (Steampunker, TaxCollector, TravellingMerchant)
        # Slightly curved brim
        part.rounded_layer(y0, 9.2, 8.6, 9.2, hat.dark, power=2.1)
        part.rounded_layer(
            y0 + 1,
            8.8,
            8.2,
            8.8,
            lambda x, y, z: hat.light if z > 3 else hat.mid,
            power=2.1,
        )
        # Band
        for dy in (2, 3):
            part.rounded_layer(y0 + dy, 6.4, 6.0, 6.1, band_c, power=2.1)
        # Tall slightly flared stovepipe crown
        for dy in (4, 5, 6, 7, 8, 9, 10):
            flare = (dy - 4) * 0.14
            part.rounded_layer(
                y0 + dy,
                6.1 + flare,
                5.8 + flare,
                5.8 + flare,
                lambda x, y, z, dy=dy: (
                    hat.hi
                    if dy == 10
                    else hat.light
                    if z >= 3
                    else hat.dark
                    if z <= -4
                    else hat.mid
                ),
                power=2.1,
            )
        if goggles:
            # Twin brass Steampunker aviator goggles perched on the hatband!
            brass = Ramp.from_hex("c99834", "735216", "eac35c", "fff0a0")
            lens = hex_to_rgb("65c4d8")
            for s in (-1, 1):
                for gx in (1, 2, 3, 4):
                    for gy in (2, 3, 4):
                        is_rim = gx in (1, 4) or gy in (2, 4)
                        part.put(
                            s * gx,
                            y0 + gy,
                            7,
                            brass.light if is_rim else lens,
                            bright=(not is_rim),
                        )
            part.put(0, y0 + 3, 7, brass.mid)

    elif kind == "fedora":
        # Classic brimmed gentleman/merchant/clothier/skeleton hat
        part.rounded_layer(y0, 9.6, 8.8, 9.8, hat.dark, power=2.1)
        part.rounded_layer(
            y0 + 1,
            9.0,
            8.2,
            9.2,
            lambda x, y, z: hat.light if z > 2 else hat.mid,
            power=2.1,
        )
        for dy in (2, 3):
            part.rounded_layer(y0 + dy, 6.7, 6.3, 6.4, band_c, power=2.1)
        for dy, r in [(4, 6.2), (5, 5.8), (6, 5.0), (7, 3.8)]:
            part.rounded_layer(
                y0 + dy,
                r,
                r - 0.3,
                r - 0.3,
                lambda x, y, z, dy=dy: (
                    hat.hi if dy >= 6 and z >= 0 else hat.light if z >= 2 else hat.mid
                ),
                power=2.1,
            )

    elif kind == "straw":
        # Wide floppy Angler sun hat with organically waved brim
        for x in range(-10, 11):
            for z in range(-9, 11):
                r = math.hypot(x / 10.0, z / 9.8)
                if r <= 1.02:
                    wave = round(0.7 * math.sin(x * 0.45) * max(0.0, r - 0.5))
                    part.put(x, y0 + wave, z, hat.dark if r > 0.85 else hat.mid)
                    part.put(x, y0 + 1 + wave, z, hat.light if z > 1 else hat.mid)
        for dy in (2, 3):
            part.rounded_layer(y0 + dy, 6.5, 6.1, 6.2, band_c, power=2.1)
        for dy, r in [(4, 6.0), (5, 5.2), (6, 4.0)]:
            part.rounded_layer(
                y0 + dy,
                r,
                r - 0.3,
                r - 0.3,
                hat.hi if dy == 6 else hat.light if dy == 5 else hat.mid,
                power=2.0,
            )

    elif kind == "miner":
        # Golden Demolitionist miner helmet + glowing yellow front headlamp!
        part.rounded_layer(y0, 7.6, 7.2, 8.2, hat.dark, power=2.1)
        for dy, r in [(1, 7.2), (2, 7.0), (3, 6.6), (4, 5.8), (5, 4.6), (6, 3.0)]:
            part.rounded_layer(
                y0 + dy,
                r,
                r - 0.2,
                r - 0.2,
                lambda x, y, z, dy=dy: (
                    hat.hi
                    if dy >= 4 and abs(x) <= 2
                    else hat.light
                    if z >= 2
                    else hat.mid
                ),
                power=2.0,
            )
        # Glowing brass headlamp cylinder on front center
        for x in (-2, -1, 0, 1, 2):
            for dy in (1, 2, 3, 4):
                is_bulb = abs(x) <= 1 and dy in (2, 3)
                part.put(x, y0 + dy, 8, acc_c if is_bulb else hat.dark, bright=is_bulb)
                if is_bulb:
                    part.put(x, y0 + dy, 9, "fff8a8", bright=True)

    elif kind == "turban":
        # Clean regal wrapped royal-purple DyeTrader turban with one bold gold band & glowing turquoise jewel!
        for dy, rx, rz in [
            (0, 7.8, 7.3),
            (1, 8.6, 8.1),
            (2, 8.9, 8.3),
            (3, 8.7, 8.1),
            (4, 8.0, 7.5),
            (5, 6.8, 6.4),
            (6, 5.1, 4.8),
        ]:
            part.rounded_layer(
                y0 + dy,
                rx,
                rz,
                rz + 0.3,
                lambda x, y, z, dy=dy: (
                    band_c
                    if dy == 1
                    else hat.hi
                    if dy >= 5 and z >= 0
                    else hat.light
                    if dy in (3, 4) and z >= 1
                    else hat.dark
                    if dy == 0 or z <= -6
                    else hat.mid
                ),
                power=2.0,
            )
        # Gold jewel mount & glowing cyan gem in center forehead!
        for x in (-2, -1, 0, 1, 2):
            for dy in (1, 2, 3, 4):
                is_gem = abs(x) <= 1 and dy in (2, 3)
                part.put(x, y0 + dy, 9, acc_c if is_gem else band_c, bright=is_gem)
        part.put(0, y0 + 2, 10, "9cf8ff", bright=True)

    elif kind == "cap":
        # Painter's red cap or Golfer's crisp white golf cap with sculpted forward visor!
        for dy, rx, rz in [
            (0, 7.0, 6.8),
            (1, 7.0, 6.8),
            (2, 6.6, 6.4),
            (3, 5.8, 5.6),
            (4, 4.5, 4.3),
            (5, 2.8, 2.6),
        ]:
            part.rounded_layer(
                y0 + dy,
                rx,
                rz,
                rz,
                lambda x, y, z, dy=dy: (
                    hat.hi
                    if dy >= 4
                    else hat.light
                    if z > 1
                    else hat.dark
                    if dy == 0
                    else hat.mid
                ),
                power=2.0,
            )
        # Curved forward visor bill extending to z = +10!
        for z in range(6, 11):
            w = 6.2 - (z - 6) * 0.75
            for x in range(-int(w), int(w) + 1):
                part.put(x, y0, z, band_c if z == 10 else hat.dark)
                if z <= 9:
                    part.put(x, y0 + 1, z, hat.light if z <= 8 else hat.mid)
        # Top button on crown
        part.put(0, y0 + 6, 0, band_c)

    elif kind == "nurse_cap":
        # Crisp folded Nurse cap perched neatly on top of blonde hair with vibrant Red Cross!
        for dy in (2, 3, 4, 5, 6):
            w = 5.6 if dy <= 4 else 4.6 if dy == 5 else 3.2
            part.box(
                -int(w),
                int(w),
                y0 + dy,
                y0 + dy,
                -2,
                5,
                lambda x, y, z, dy=dy: (
                    hat.hi if dy >= 5 else hat.light if z >= 3 else hat.mid
                ),
                cut_xz=1,
            )
        # Front upturned fold + crisp bright red cross!
        for x in range(-4, 5):
            for dy in (2, 3, 4, 5, 6):
                if dy == 6 and abs(x) > 2:
                    continue
                part.put(x, y0 + dy, 6, hat.hi)
        for rx, rdy in [(0, 3), (0, 4), (0, 5), (-1, 4), (1, 4)]:
            part.put(rx, y0 + rdy, 7, acc_c, bright=True)

    elif kind == "tiara":
        # Princess's delicate shimmering silver-gold crown/tiara with pink heart jewel!
        for x in range(-5, 6):
            part.put(x, y0 + 2, 6, hat.mid, bright=True)
            part.put(
                x, y0 + 3, 6, hat.hi if abs(x) % 2 == 0 else hat.light, bright=True
            )
        # Crown peaks
        for px, ph in [(-4, 5), (-2, 6), (0, 7), (2, 6), (4, 5)]:
            for dy in range(4, ph + 1):
                part.put(px, y0 + dy, 6, hat.hi if dy == ph else hat.light, bright=True)
        # Side band wrapping around hair
        for s in (-1, 1):
            for z in range(-2, 6):
                part.put(s * 6, y0 + 2, z, hat.mid)
        # Center pink gem
        part.put(0, y0 + 4, 7, acc_c, bright=True)
        part.put(0, y0 + 5, 7, "ffd0e8", bright=True)

    elif kind == "mushroom":
        # Truffle's lush tall plump domed royal-blue mushroom cap (classic rounded toadstool, not flat!)
        gills = Ramp.from_hex("d2c7aa", "8f8665", "e6dec6", "f4efe0")
        for dy in (-1, 0):
            part.rounded_layer(
                y0 + dy,
                8.8 - abs(dy) * 1.4,
                8.5 - abs(dy) * 1.4,
                8.5 - abs(dy) * 1.4,
                gills.mid if dy == 0 else gills.dark,
                power=2.0,
            )
        cap_profile = [
            (0, 10.6),
            (1, 11.4),
            (2, 11.6),
            (3, 11.4),
            (4, 10.8),
            (5, 10.0),
            (6, 9.0),
            (7, 7.6),
            (8, 5.8),
            (9, 3.6),
        ]
        spots = [
            (-5, 3, 9),
            (6, 4, 8),
            (0, 6, 7),
            (-8, 4, -2),
            (8, 3, -3),
            (-4, 6, -6),
            (5, 6, -5),
            (0, 9, 0),
            (-5, 5, 5),
            (3, 2, 10),
        ]
        for dy, r in cap_profile:

            def _cap_c(
                x: int, yy: int, z: int, dy: int = dy
            ) -> tuple[float, float, float]:
                for sx, sdy, sz in spots:
                    if math.dist((x, dy, z), (sx, sdy, sz)) <= 2.3:
                        return acc_c
                return (
                    hat.hi
                    if dy >= 7
                    else hat.light
                    if dy >= 4 and z > 0
                    else hat.dark
                    if dy == 0
                    else hat.mid
                )

            part.rounded_layer(y0 + dy, r, r, r, _cap_c, power=2.0)

    elif kind == "cyborg_crest":
        # Sleek metallic helmet dome + glowing cyan top mohawk/antenna fin!
        for dy, r in [(1, 7.0), (2, 6.7), (3, 6.1), (4, 5.2), (5, 3.8)]:
            part.rounded_layer(
                y0 + dy,
                r,
                r - 0.2,
                r - 0.2,
                hat.light if z_check(dy) else hat.mid,
                power=2.1,
            )
        # Glowing cyan crest/plume along spine of helmet
        part.tube(
            [
                (0.0, y0 + 5.0, 2.5, 1.1),
                (0.0, y0 + 7.2, 0.0, 1.3),
                (0.0, y0 + 9.2, -3.0, 1.2),
                (0.0, y0 + 10.8, -5.5, 0.8),
            ],
            lambda x, y, z, t: acc_c if t > 0.3 else hat.dark,
            bright=True,
        )

    elif kind == "tiki_plumes":
        # Witch Doctor's dramatic tribal headdress: carved ivory horns + lush rainbow feather plumes!
        bone = Ramp.from_hex("e0dfd1", "8b8b6b", "f0efe4", "ffffff")
        # Twin curved ivory skull horns rising from brow
        for s in (-1, 1):
            part.tube(
                [
                    (s * 3.5, y0 + 2.5, 4.5, 1.3),
                    (s * 5.2, y0 + 5.8, 3.2, 1.1),
                    (s * 4.5, y0 + 8.6, 2.0, 0.75),
                ],
                lambda x, y, z, t: bone.hi if t > 0.5 else bone.mid,
            )
            # Vibrant layered rainbow feather plumes fanning out from sides!
            feather_colors = [
                ("e62b2b", "ff6644"),  # crimson red
                ("2c64e8", "66a8ff"),  # sapphire blue
                ("f0c419", "fff078"),  # bright gold
                ("2ea836", "74e058"),  # jungle green
            ]
            for fi, (fc, fhi) in enumerate(feather_colors):
                angle = -0.35 + fi * 0.42
                fy = y0 + 1.5 + fi * 1.9
                fz = -1.0 - fi * 0.9
                part.tube(
                    [
                        (s * 6.0, fy, fz, 1.1),
                        (
                            s * (9.5 + fi * 0.5),
                            fy + 2.2 + math.sin(angle) * 2.0,
                            fz - 1.5,
                            1.0,
                        ),
                        (
                            s * (11.8 + fi * 0.3),
                            fy + 3.4 + math.sin(angle) * 3.0,
                            fz - 2.6,
                            0.6,
                        ),
                    ],
                    lambda x, y, z, t, fc=fc, fhi=fhi: hex_to_rgb(
                        fhi if t > 0.65 else fc
                    ),
                )

    # Optional sweeping feather plume on Merchant / TravellingMerchant!
    if plume_hex is not None:
        pl = Ramp.from_hex(plume_hex)
        part.tube(
            [
                (5.8, y0 + 2.5, -1.0, 1.1),
                (7.8, y0 + 5.5, -2.5, 1.4),
                (9.2, y0 + 8.5, -4.2, 1.2),
                (8.5, y0 + 10.5, -5.8, 0.75),
            ],
            lambda x, y, z, t: pl.hi if t > 0.4 else pl.light if t > 0.15 else pl.mid,
        )


def z_check(dy: int) -> bool:
    return dy >= 4


def build_goggles_on_forehead(
    part: VoxelPart, y_head: int, frame_hex: str = "334049", lens_hex: str = "efe37b"
) -> None:
    """Sculpt raised leather/brass goggles resting across forehead (GoblinTinkerer)."""
    fr = Ramp.from_hex(frame_hex)
    ln = hex_to_rgb(lens_hex)
    # Strap wrapping head
    for x in range(-7, 8):
        part.put(x, y_head + 10, -5, fr.dark)
        part.put(x, y_head + 11, -5, fr.dark)
    for s in (-1, 1):
        for z in range(-5, 6):
            part.put(s * 7, y_head + 10, z, fr.dark)
            part.put(s * 7, y_head + 11, z, fr.mid)
        # Raised circular goggle housings + bright yellow lenses
        for gx in (1, 2, 3, 4):
            for gy in (9, 10, 11, 12):
                is_lens = gx in (2, 3) and gy in (10, 11)
                part.put(
                    s * gx, y_head + gy, 7, ln if is_lens else fr.light, bright=is_lens
                )
                if not is_lens:
                    part.put(s * gx, y_head + gy, 6, fr.mid)
    part.put(0, y_head + 10, 7, fr.mid)
    part.put(0, y_head + 11, 7, fr.mid)


def build_fox_ears_and_tail(
    head_part: VoxelPart,
    body_part: VoxelPart,
    y_head: int,
    y_waist: int,
    fur: Ramp,
    inner_hex: str = "f4c9a8",
) -> None:
    """Sculpt BestiaryGirl's iconic tall fox ears + big fluffy white-tipped fox tail!"""
    inn = hex_to_rgb(inner_hex)
    white = Ramp.from_hex("f2f0ec", "c8c4be", "ffffff", "ffffff")
    # Tall pointed triangular fox ears on crown
    for s in (-1, 1):
        for dy in range(8):
            w = max(0, 3 - dy // 2)
            for dx in range(w + 1):
                ex = s * (3 + dx)
                for dz in (-1, 0, 1):
                    if dy >= 5 and dz != 0:
                        continue
                    is_inner = dz == 1 and dx == 1 and 1 <= dy <= 4
                    head_part.put(
                        ex,
                        y_head + 13 + dy,
                        dz,
                        inn
                        if is_inner
                        else fur.dark
                        if dy >= 6
                        else fur.light
                        if dz >= 0
                        else fur.mid,
                    )
    # Lush sweeping fox tail curving up behind her back with fluffy white tip!
    body_part.tube(
        [
            (0.0, y_waist + 1.0, -4.5, 1.5),
            (0.0, y_waist - 1.5, -7.8, 2.4),
            (0.5, y_waist - 2.2, -11.5, 3.1),
            (1.2, y_waist + 0.5, -14.8, 2.9),
            (1.8, y_waist + 4.2, -16.2, 2.2),
            (2.2, y_waist + 7.0, -16.0, 1.2),
        ],
        lambda x, y, z, t: (
            white.hi
            if t >= 0.78
            else white.light
            if t >= 0.66
            else fur.hi
            if y > y_waist
            else fur.light
            if abs(x) <= 1
            else fur.mid
        ),
    )


def build_coattails(
    part: VoxelPart, y_top: int, y_bot: int, coat: Ramp, trim: ColorLike | None = None
) -> None:
    """Sculpt flowing rear coattails (Merchant, TaxCollector, TravellingMerchant, ArmsDealer)."""
    h = max(1, y_top - y_bot)
    for y in range(y_bot, y_top + 1):
        u = (y_top - y) / h
        w = round(6.0 + u * 1.4)
        z0 = -5 - round(u * 2.4)
        for x in range(-w, w + 1):
            # Subtle center vent split at bottom
            if y <= y_bot + 4 and x == 0:
                continue
            for dz in (0, 1):
                c = (
                    resolve_rgb(trim)
                    if (trim and y == y_bot)
                    else coat.dark
                    if abs(x) == w
                    else coat.mid
                    if dz == 0
                    else coat.light
                )
                part.put(x, y, z0 + dz, c)
