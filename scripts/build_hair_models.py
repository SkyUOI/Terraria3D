"""
Reproducible Blender 3D voxel hairstyle sculpting pipeline for Terraria3D.

Generates all 228 vanilla Terraria 1.4.6.2 hairstyles as lightweight, flat-shaded,
hidden-face-culled GLB models matching resources/model/character.blend's HairMount
grid and 4-tone hair material ramp (Mat_HAIR_HIGHLIGHT/LIGHT/MID/DARK).

Headless CLI:
    blender --background resources/model/character.blend \\
        --python scripts/build_hair_models.py -- [--ids 1..228] [--render-review]
"""

from __future__ import annotations

import argparse
import csv
import html
import math
import os
import sys
import time
from collections import Counter, deque
from collections.abc import Iterable
from dataclasses import dataclass

import bmesh
import bpy
import numpy as np
from mathutils import Euler, Matrix, Vector
from PIL import Image, ImageDraw

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
ROOT_DIR = os.path.abspath(os.path.join(SCRIPT_DIR, ".."))
if ROOT_DIR not in sys.path:
    sys.path.insert(0, ROOT_DIR)

STEP = 0.06
HAIR_MOUNT_POS = Vector((0.0, 0.0, 0.96))
ARM_L_HANG_POS = Vector((0.24, -0.03, 0.90))
ARM_R_HANG_POS = Vector((-0.24, -0.03, 0.90))

HAIR_MATERIALS = (
    "Mat_HAIR_HIGHLIGHT",
    "Mat_HAIR_LIGHT",
    "Mat_HAIR_MID",
    "Mat_HAIR_DARK",
)
VALID_HAIR_MATERIAL_SET = frozenset(HAIR_MATERIALS)

VANILLA_IMAGES_DIR = os.path.join(ROOT_DIR, "vanilla-resource", "Images")
OUT_HAIR_DIR = os.path.join(ROOT_DIR, "resources", "model", "hair")
STUDY_DIR = os.path.join(ROOT_DIR, ".godot", "hair-study")
SHEETS_DIR = os.path.join(STUDY_DIR, "sheets")
CHECKS_CSV = os.path.join(STUDY_DIR, "checks.csv")
REVIEW_HTML = os.path.join(STUDY_DIR, "review.html")

VoxelCoord = tuple[int, int, int]
Grid2D = dict[tuple[int, int], float]


@dataclass
class CharacterContext:
    head_shell: set[VoxelCoord]
    head_solid: set[VoxelCoord]
    torso_solid: set[VoxelCoord]
    arm_l_solid: set[VoxelCoord]
    arm_r_solid: set[VoxelCoord]
    legs_solid: set[VoxelCoord]
    arm_swing_clearance: set[VoxelCoord]
    forbidden: set[VoxelCoord]
    eye_clearance: set[VoxelCoord]
    head_x_extent: dict[tuple[int, int], float]
    default_hair_voxels: dict[VoxelCoord, str]
    hair_materials: dict[str, bpy.types.Material]


@dataclass
class HairCheckRow:
    hair_id: int
    archetype: str
    facial_hair: str
    voxels: int
    quads: int
    overlap_count: int
    eye_blocked: int
    side_iou: float
    components: int
    materials_ok: int
    file_bytes: int


# ---------------------------------------------------------------------------
# 1. Character geometry extraction from character.blend
# ---------------------------------------------------------------------------


def _extract_mesh_voxels(
    obj: bpy.types.Object,
    world_matrix: Matrix | None = None,
) -> dict[VoxelCoord, str]:
    """Extract voxel grid coordinates relative to HairMount from a voxelized mesh."""
    mesh = obj.data
    mat = world_matrix if world_matrix is not None else obj.matrix_world
    rot = mat.to_3x3()
    counts: dict[VoxelCoord, Counter[str]] = {}
    for poly in mesh.polygons:
        center = mat @ poly.center - HAIR_MOUNT_POS
        normal = (rot @ poly.normal).normalized()
        vc = center - normal * (STEP * 0.5)
        vx = math.floor(vc.x / STEP + 1e-4)
        vy = math.floor((vc.y + STEP * 0.5) / STEP + 1e-4)
        vz = math.floor(vc.z / STEP + 1e-4)
        mname = (
            mesh.materials[poly.material_index].name
            if mesh.materials and poly.material_index < len(mesh.materials)
            else ""
        )
        counts.setdefault((vx, vy, vz), Counter())[mname] += 1
    return {k: c.most_common(1)[0][0] for k, c in counts.items()}


def _scanline_fill_solid(shell: Iterable[VoxelCoord]) -> set[VoxelCoord]:
    """Fill hollow voxel shells along X scanlines to get the true solid interior."""
    solid = set(shell)
    by_yz: dict[tuple[int, int], list[int]] = {}
    for vx, vy, vz in solid:
        by_yz.setdefault((vy, vz), []).append(vx)
    for (vy, vz), xs in by_yz.items():
        x_lo, x_hi = min(xs), max(xs)
        for vx in range(x_lo, x_hi + 1):
            solid.add((vx, vy, vz))
    return solid


def _find_principled_bsdf(mat: bpy.types.Material) -> bpy.types.ShaderNode | None:
    """Locate Principled BSDF by node.type (locale-safe for Chinese Blender UI)."""
    if not mat.node_tree:
        return None
    for node in mat.node_tree.nodes:
        if node.type == "BSDF_PRINCIPLED":
            return node
    return None


def extract_character_context() -> CharacterContext:
    """Verify character.blend objects/materials and extract exact collision volumes."""
    required_objs = (
        "Head_Face",
        "Head_Hair",
        "Torso_Shirt",
        "Arm_L",
        "Arm_R",
        "Legs_Pants",
    )
    for name in required_objs:
        if name not in bpy.data.objects:
            raise RuntimeError(f"Missing expected object '{name}' in character.blend")

    hair_mats: dict[str, bpy.types.Material] = {}
    for mname in HAIR_MATERIALS:
        mat = bpy.data.materials.get(mname)
        if mat is None:
            raise RuntimeError(
                f"Missing required hair material '{mname}' in character.blend"
            )
        bsdf = _find_principled_bsdf(mat)
        if bsdf is None:
            raise RuntimeError(f"Material '{mname}' has no BSDF_PRINCIPLED node")
        # Ensure exact roughness/metallic matching character.blend
        rough_in = bsdf.inputs.get("Roughness")
        metal_in = bsdf.inputs.get("Metallic")
        if rough_in is not None:
            rough_in.default_value = 0.85
        if metal_in is not None:
            metal_in.default_value = 0.0
        hair_mats[mname] = mat

    head_vox = _extract_mesh_voxels(bpy.data.objects["Head_Face"])
    head_shell = set(head_vox.keys())
    head_solid = _scanline_fill_solid(head_shell)

    torso_solid = _scanline_fill_solid(
        _extract_mesh_voxels(bpy.data.objects["Torso_Shirt"]).keys()
    )
    arm_l_solid = _scanline_fill_solid(
        _extract_mesh_voxels(
            bpy.data.objects["Arm_L"],
            Matrix.Translation(ARM_L_HANG_POS),
        ).keys()
    )
    arm_r_solid = _scanline_fill_solid(
        _extract_mesh_voxels(
            bpy.data.objects["Arm_R"],
            Matrix.Translation(ARM_R_HANG_POS),
        ).keys()
    )
    legs_solid = _scanline_fill_solid(
        _extract_mesh_voxels(bpy.data.objects["Legs_Pants"]).keys()
    )

    # Arm-swing clearance: vy in [-3..2] for vz <= -2 at arm X columns (both hanging & A-pose columns)
    arm_swing_clearance: set[VoxelCoord] = {
        (vx, vy, vz)
        for vz in range(-12, -1)
        for vy in range(-3, 3)
        for vx in (-7, -6, -5, -4, 3, 4, 5, 6)
    }

    forbidden = (
        head_solid
        | torso_solid
        | arm_l_solid
        | arm_r_solid
        | legs_solid
        | arm_swing_clearance
    )

    # Unobstructed front eye sightline (eyes sit at Head_Face vy=-5, vz=3..4, vx=-3..-2 & 1..2)
    eye_clearance: set[VoxelCoord] = {
        (vx, vy, vz) for vx in range(-3, 3) for vy in (-7, -6, -5) for vz in (3, 4)
    }

    head_x_extent: dict[tuple[int, int], float] = {}
    for vx, vy, vz in head_solid:
        dx = abs(vx + 0.5)
        prev = head_x_extent.get((vy, vz), 0.0)
        if dx > prev:
            head_x_extent[(vy, vz)] = dx

    default_hair_voxels = _extract_mesh_voxels(bpy.data.objects["Head_Hair"])
    # Validate default hair material names
    for v, mname in default_hair_voxels.items():
        if mname not in VALID_HAIR_MATERIAL_SET:
            raise RuntimeError(f"Unexpected material '{mname}' on Head_Hair voxel {v}")

    return CharacterContext(
        head_shell=head_shell,
        head_solid=head_solid,
        torso_solid=torso_solid,
        arm_l_solid=arm_l_solid,
        arm_r_solid=arm_r_solid,
        legs_solid=legs_solid,
        arm_swing_clearance=arm_swing_clearance,
        forbidden=forbidden,
        eye_clearance=eye_clearance,
        head_x_extent=head_x_extent,
        default_hair_voxels=default_hair_voxels,
        hair_materials=hair_mats,
    )


# ---------------------------------------------------------------------------
# 2. Vanilla 2D sprite loading & luminance extraction
# ---------------------------------------------------------------------------


def load_vanilla_hair_2d(hair_id: int) -> Grid2D:
    """Load Player_Hair_{id}.png frame 0 as logical (vy, vz) -> normalized luminance [0..1]."""
    path = os.path.join(VANILLA_IMAGES_DIR, f"Player_Hair_{hair_id}.png")
    if not os.path.isfile(path):
        raise FileNotFoundError(f"Missing vanilla hair sprite: {path}")
    img = Image.open(path).convert("RGBA")
    arr = np.asarray(img)[:56, :40]  # Frame 0 (top 56px), crop to 40px (#165 is 42px)
    logical = arr[0::2, 0::2]  # 2x2 pixel-aligned -> (28, 20, 4)

    alpha = logical[:, :, 3]
    ys, xs = np.where(alpha > 0)
    if len(xs) == 0:
        return {}

    r = logical[ys, xs, 0].astype(np.float32)
    g = logical[ys, xs, 1].astype(np.float32)
    b = logical[ys, xs, 2].astype(np.float32)
    raw_lum = (0.299 * r + 0.587 * g + 0.114 * b) / 255.0

    # Blend sprite-relative luminance with absolute luminance to keep crisp outlines
    p05 = float(np.percentile(raw_lum, 5))
    p95 = float(np.percentile(raw_lum, 95))
    span = max(0.18, p95 - p05)
    rel_lum = np.clip((raw_lum - p05) / span, 0.0, 1.0)
    blended = 0.65 * rel_lum + 0.35 * raw_lum

    grid: Grid2D = {}
    for lx, ly, lum in zip(xs.tolist(), ys.tolist(), blended.tolist()):
        vy = 9 - lx
        vz = 14 - ly
        grid[(vy, vz)] = float(lum)
    return grid


def _sample_2d_lum(raw_grid: Grid2D, vy: int, vz: int) -> float:
    """Sample luminance at (vy, vz), falling back to nearest 2D pixel within radius 3."""
    if (vy, vz) in raw_grid:
        return raw_grid[(vy, vz)]
    for rad in (1, 2, 3):
        vals = []
        for dy in range(-rad, rad + 1):
            for dz in range(-rad, rad + 1):
                if abs(dy) + abs(dz) <= rad + 1:
                    v = raw_grid.get((vy + dy, vz + dz))
                    if v is not None:
                        vals.append(v)
        if vals:
            return sum(vals) / len(vals)
    return 0.55


def _build_crown_adjusted_profile(
    raw_grid: Grid2D,
    archetype: str,
) -> tuple[Grid2D, int]:
    """
    Adjust vanilla 2D profile for Head_Face's 1-voxel taller crown dome (vz=9).

    Returns (adjusted_grid, crown_lift_delta).
    Vanilla 2D head top is vz=8, while character.blend Head_Face top is vz=9
    at vy in [-3..1]. Non-balding styles whose crown sits at vz=8 or vz=9 are
    lifted so hair covers Head_Face's vz=9 dome cleanly without bald spots.
    """
    if not raw_grid or archetype in ("bald", "handcrafted_default"):
        return dict(raw_grid), 0

    crown_zs = [vz for (vy, vz) in raw_grid if -3 <= vy <= 1 and vz >= 7]
    crown_max_z = max(crown_zs) if crown_zs else -99

    if archetype == "balding_ring":
        # Never force crown coverage; only lift an existing top tuft (like #109) above vz=9
        adj: Grid2D = {}
        for (vy, vz), lum in raw_grid.items():
            if vz >= 9 and -4 <= vy <= 1:
                adj[(vy, vz + 1)] = max(adj.get((vy, vz + 1), 0.0), lum)
                if vz == 9 and (vy, 10) not in raw_grid:
                    adj[(vy, 9)] = max(adj.get((vy, 9), 0.0), lum)
            else:
                adj[(vy, vz)] = lum
        return adj, 0

    lift = 0
    if crown_max_z == 8:
        lift = 2
    elif crown_max_z == 9:
        lift = 1

    adj = {}
    if lift == 0:
        adj = dict(raw_grid)
    elif lift == 1:
        for (vy, vz), lum in raw_grid.items():
            if vz >= 9:
                adj[(vy, vz + 1)] = max(adj.get((vy, vz + 1), 0.0), lum)
                if vz == 9:
                    # Keep transitional perimeter row at vz=9
                    adj[(vy, 9)] = max(adj.get((vy, 9), 0.0), lum * 0.92)
            else:
                adj[(vy, vz)] = lum
    else:  # lift == 2 (crown was at vz=8, e.g. #217..#220)
        for (vy, vz), lum in raw_grid.items():
            if vz >= 8:
                adj[(vy, vz + 2)] = max(adj.get((vy, vz + 2), 0.0), lum)
                if vz == 8:
                    adj[(vy, 9)] = max(adj.get((vy, 9), 0.0), lum * 0.95)
                    adj[(vy, 8)] = max(adj.get((vy, 8), 0.0), lum * 0.90)
            else:
                adj[(vy, vz)] = lum

    # Guarantee no accidental 1-voxel crown gap over Head_Face vz=9 dome for full-crown styles
    if crown_max_z >= 8:
        for vy in range(-3, 2):
            if any((vy, z) in adj for z in (8, 9)) and (vy, 10) not in adj:
                adj[(vy, 10)] = _sample_2d_lum(raw_grid, vy, min(9, crown_max_z))

    return adj, lift


# ---------------------------------------------------------------------------
# 3. 3D Voxel Sculpting Helpers & Archetype Engines
# ---------------------------------------------------------------------------


def _x_indices_for_half_width(half_w: float) -> list[int]:
    """Return symmetric vx indices whose |vx + 0.5| <= half_w."""
    if half_w < 0.49:
        return []
    k = math.floor(half_w - 0.5 + 1e-6)
    return list(range(-1 - k, k + 1))


def _base_cap_half_width(
    vy: int,
    vz: int,
    crown_top_z: int,
    width_scale: float,
    fullness: float = 0.0,
) -> float:
    """
    Smooth superellipsoid half-width (in dx = |vx + 0.5|) matching Head_Hair (#1).

    fullness=0.0 gives a tight 1-voxel shell (short_cap, dx up to 5.5),
    fullness=1.0 gives Head_Hair's classic volumetric dome (dx up to 6.5).
    """
    # Vertical dome profile
    if vz >= 10:
        span = max(1.0, float(crown_top_z - 9))
        t = max(0.0, min(1.0, (vz - 9.0) / (span + 0.6)))
        base_rx = (5.5 + 0.6 * fullness) * math.sqrt(max(0.08, 1.0 - 0.78 * t * t))
        if vz == crown_top_z and crown_top_z >= 11:
            base_rx = min(base_rx, 3.5 + 0.5 * fullness)
    elif vz >= 6:
        base_rx = 5.5 + 1.0 * fullness
    elif vz >= 4:
        base_rx = 5.5 + 0.5 * fullness
    elif vz >= 2:
        base_rx = 4.5 + 0.6 * fullness
    elif vz == 1:
        base_rx = 4.5
    else:
        base_rx = 3.5

    # Round off front/back corners in Y so silhouettes curve smoothly in 3D
    dy = abs(vy + 1.0)
    if dy >= 5.5:
        base_rx -= 1.2
    elif dy >= 4.5:
        base_rx -= 0.7
    elif dy >= 3.5 and vz >= 10:
        base_rx -= 0.8

    # Subtle front bangs corner bevel
    if vy <= -6 and vz <= 8:
        base_rx = min(base_rx, 4.5 + 0.3 * fullness)

    scaled = base_rx * width_scale
    return max(1.5, scaled)


def _split_facial_pixels(
    grid: Grid2D,
    facial_hair: str,
) -> tuple[Grid2D, Grid2D]:
    """Separate cranial hair 2D pixels from facial hair 2D pixels."""
    if facial_hair == "none":
        return dict(grid), {}

    cranial: Grid2D = {}
    facial: Grid2D = {}
    for (vy, vz), lum in grid.items():
        is_facial = False
        if facial_hair == "mustache":
            if vy <= -3 and 1 <= vz <= 3:
                is_facial = True
        elif facial_hair == "goatee":
            if vy <= -2 and -4 <= vz <= 2:
                is_facial = True
        elif facial_hair in ("short_beard", "full_beard"):
            if (vy <= -1 and vz <= 2) or (vy <= -3 and vz == 3):
                is_facial = True
        elif facial_hair == "long_beard":
            if (
                (vy <= -1 and vz <= 2)
                or (vy <= -3 and vz == 3)
                or (vy <= 0 and vz <= -1)
            ):
                is_facial = True
        elif facial_hair == "mask_beard" and (
            (vy <= -1 and vz <= 4) or (vy <= 0 and vz <= 1)
        ):
            is_facial = True

        if is_facial:
            facial[(vy, vz)] = lum
        else:
            cranial[(vy, vz)] = lum
    return cranial, facial


def _add_skull_wrap_shell(
    voxels: set[VoxelCoord],
    cranial: Grid2D,
    raw_grid: Grid2D,
    ctx: CharacterContext,
    archetype: str,
    width_scale: float,
    eye_cover: bool,
) -> None:
    """
    Prevent accidental bald patches where 2D pixels sit flush on Head_Face's
    front (vy=-5), back (vy=3), upper bevels (vz=8), or top crown dome (vz=9).
    """
    if archetype in ("bald", "balding_ring", "mohawk_crest"):
        return

    # Helper: does the original 2D sprite cover the scalp near column vy at height >= z_min?
    def raw_covers(y_lo: int, y_hi: int, z_lo: int, z_hi: int = 14) -> bool:
        return any(
            (y, z) in raw_grid
            for y in range(y_lo, y_hi + 1)
            for z in range(z_lo, z_hi + 1)
        )

    # 1. Front forehead wrap: if 2D covers vy=-5 at vz in [5..8] (or [3..8] if eye_cover)
    z_min_front = 3 if eye_cover else 5
    for vz in range(z_min_front, 9):
        if ((-5, vz) in cranial or (-5, vz) in raw_grid) and (-6, vz) not in cranial:
            rx = 3.5 if vz == 8 else min(4.5, 4.5 * width_scale)
            for vx in _x_indices_for_half_width(rx):
                voxels.add((vx, -6, vz))

    # 2. Back skull wrap: if 2D covers vy=3 at vz in [3..8] and vy=4 is empty
    for vz in range(3, 9):
        if ((3, vz) in cranial or (3, vz) in raw_grid) and (4, vz) not in cranial:
            rx = 3.5 if vz in (3, 8) else min(4.5, 4.5 * width_scale)
            for vx in _x_indices_for_half_width(rx):
                voxels.add((vx, 4, vz))

    # 3. Complete upper-skull dome & bevel wrap over Head_Face z=8 and z=9 surfaces!
    # Head_Face top surface sits at z=9 (vy=-3..1, vx=-3..2) and z=8 bevels:
    # front brow (vy=-4, vx=-3..2), back crown (vy=2, vx=-3..2), upper temples (vx=-4,3).
    crown_present = raw_covers(-3, 1, 8) or any(
        (y, z) in cranial for y in range(-3, 2) for z in (8, 9, 10)
    )
    if crown_present:
        # Cover every exposed top voxel of Head_Face at z=8 and z=9 where hair covers that Y band
        for hx, hy, hz in ctx.head_solid:
            if hz < 8 or (hx, hy, hz + 1) in ctx.head_solid:
                continue
            if raw_covers(hy - 1, hy + 1, 7):
                voxels.add((hx, hy, hz + 1))

        # Front upper-brow diagonal bevel: connect (vy=-4, vz=9) down to forehead (vy=-5, vz=8)
        if raw_covers(-5, -3, 7):
            for vx in _x_indices_for_half_width(min(3.5, 4.5 * width_scale)):
                voxels.add((vx, -4, 9))
                if raw_covers(-5, -4, 6, 9):
                    voxels.add((vx, -5, 8))

        # Back upper-crown diagonal bevel: connect (vy=2, vz=9) down to back (vy=3, vz=8)
        if raw_covers(1, 3, 7):
            for vx in _x_indices_for_half_width(min(3.5, 4.5 * width_scale)):
                voxels.add((vx, 2, 9))
                voxels.add((vx, 3, 8))

        # Left/right upper temple bevel: bridge side hair (vz=7..8) up to crown (vz=9..10)
        for vy in range(-3, 2):
            if raw_covers(vy - 1, vy + 1, 7):
                for vx in (-5, 4):
                    voxels.add((vx, vy, 8))
                for vx in (-4, 3):
                    voxels.add((vx, vy, 9))


def _sculpt_cap_from_pixels(
    pixels: Grid2D,
    ctx: CharacterContext,
    width_scale: float,
    fullness: float,
    eye_cover: bool,
    allow_front_below_eyes: bool = False,
) -> set[VoxelCoord]:
    """Sculpt a rounded 3D skull cap from a 2D cranial pixel set."""
    voxels: set[VoxelCoord] = set()
    if not pixels:
        return voxels

    crown_top_z = max(vz for (_, vz) in pixels)
    for vy, vz in pixels:
        # Skip lower-front pixels unless explicitly handled (prevents beard/bangs bleed)
        if vz <= 2 and vy <= -3 and not allow_front_below_eyes:
            continue

        rx = _base_cap_half_width(vy, vz, crown_top_z, width_scale, fullness=fullness)
        head_ext = ctx.head_x_extent.get((vy, vz), 0.0)

        # Ensure hair sitting on the side of Head_Face always gets at least 1 voxel thickness
        if head_ext > 0.0 and vz >= 2 and -5 <= vy <= 3:
            # Side hair wrapping Head_Face: keep outside head_ext, at least 1 voxel thick
            min_outer = head_ext + 1.0
            rx = max(rx, min_outer)
            # At cheek/eye level (vz=3..4, vy=-5..-3), only place side locks outside face
            if vy <= -4 and 3 <= vz <= 4 and not eye_cover:
                for vx in _x_indices_for_half_width(rx):
                    if abs(vx + 0.5) > head_ext:
                        voxels.add((vx, vy, vz))
                continue

        for vx in _x_indices_for_half_width(rx):
            voxels.add((vx, vy, vz))

    return voxels


def _sculpt_balding_ring(
    cranial: Grid2D,
    ctx: CharacterContext,
    width_scale: float,
) -> set[VoxelCoord]:
    """Sculpt exposed-crown balding ring (side/back horseshoe + optional tiny center tuft)."""
    voxels: set[VoxelCoord] = set()
    if not cranial:
        return voxels

    for vy, vz in cranial:
        if vz >= 9:
            # Tiny central top curl / tuft (e.g. #109) — stay strictly narrow
            rx = min(1.5, max(0.5, 1.5 * width_scale))
            for vx in _x_indices_for_half_width(rx):
                voxels.add((vx, vy, vz))
        elif vz == 8:
            # Sparse combover/wisps — narrow central or side wisps, never full helmet
            if -3 <= vy <= 1:
                for vx in _x_indices_for_half_width(1.5):
                    voxels.add((vx, vy, 10))
            else:
                for vx in _x_indices_for_half_width(3.5):
                    voxels.add((vx, vy, vz))
        else:
            # Horseshoe side/back ring hugging Head_Face
            head_ext = ctx.head_x_extent.get((vy, vz), 0.0)
            rx = (
                max(head_ext + 1.0, 4.5 * width_scale)
                if head_ext > 0
                else 4.5 * width_scale
            )
            if vy >= 3:
                rx = min(rx, 4.5)
                if vz <= 2:
                    rx = min(rx, 3.5)
            for vx in _x_indices_for_half_width(rx):
                voxels.add((vx, vy, vz))
            # Back shell wrap at vy=4 if 2D has back ring at vy=3
            if vy == 3 and (4, vz) not in cranial:
                for vx in _x_indices_for_half_width(min(3.5, rx)):
                    voxels.add((vx, 4, vz))
    return voxels


def _sculpt_mohawk_crest(
    cranial: Grid2D,
    raw_grid: Grid2D,
    ctx: CharacterContext,
    width_scale: float,
) -> set[VoxelCoord]:
    """Sculpt narrow central X mohawk ridge with shaved/exposed sides."""
    voxels: set[VoxelCoord] = set()
    if not cranial:
        return voxels

    top_z = max(vz for (_, vz) in cranial)
    # Narrow central ridge: width_scale ~0.45 -> dx <= 1.5 (4 voxels wide, vx in [-2..1])
    crest_rx = max(0.5, min(2.5, round(width_scale * 3.0) - 0.5))
    if width_scale <= 0.55:
        crest_rx = 1.5

    crest_xs = _x_indices_for_half_width(crest_rx)

    for vy, vz in cranial:
        # Leave sides of Head_Face completely shaved below vz=7 unless wide fauxhawk
        if vz <= 6 and -4 <= vy <= 2 and width_scale < 0.7:
            continue

        rx = crest_rx
        if vz >= top_z >= 11:
            rx = max(0.5, crest_rx - 1.0)
        elif vz == top_z - 1 and top_z >= 12:
            rx = max(0.5, crest_rx - 0.5)
        elif vz <= 2 and vy >= 3:
            rx = min(crest_rx, 1.5)

        for vx in _x_indices_for_half_width(rx):
            voxels.add((vx, vy, vz))

    # Guarantee unbroken central crest bridging over Head_Face z=8/9 dome & front/back bevels!
    for vx in crest_xs:
        for vy in range(-4, 3):
            if any(
                (y, z) in raw_grid for y in (vy - 1, vy, vy + 1) for z in range(7, 14)
            ):
                if -3 <= vy <= 1:
                    voxels.add((vx, vy, 10))
                    # Add a crisp 1-voxel ridge peak if short mohawk was flat
                    if top_z <= 10 and -2 <= vy <= 0 and abs(vx + 0.5) <= 0.6:
                        voxels.add((vx, vy, 11))
                elif vy == -4:
                    voxels.add((vx, -4, 9))
                    if any((-5, z) in raw_grid for z in range(6, 11)):
                        voxels.add((vx, -5, 8))
                elif vy == 2:
                    voxels.add((vx, 2, 9))
                    voxels.add((vx, 3, 8))
        for vz in range(3, 9):
            if (3, vz) in raw_grid or (4, vz) in raw_grid:
                voxels.add((vx, 4, vz))

    return voxels


def _sculpt_pompadour_flattop(
    cranial: Grid2D,
    raw_grid: Grid2D,
    ctx: CharacterContext,
    width_scale: float,
    eye_cover: bool,
) -> set[VoxelCoord]:
    """Sculpt bold front overhang pompadour or beveled flat-top."""
    voxels: set[VoxelCoord] = set()
    if not cranial:
        return voxels

    top_z = max(vz for (_, vz) in cranial)
    front_y = min(vy for (vy, _) in cranial)
    has_overhang = front_y <= -7

    for vy, vz in cranial:
        head_ext = ctx.head_x_extent.get((vy, vz), 0.0)
        if vz >= 7 or vy <= -6:
            rx = 4.5 * width_scale
            if has_overhang and vy <= -7:
                t = (abs(vy) - 6.0) / max(1.0, abs(front_y) - 6.0)
                rx = max(2.5, (4.5 - 1.2 * t) * width_scale)
            if vz == top_z and top_z >= 10:
                rx = max(2.5, rx - 0.8)
            if head_ext > 0:
                rx = max(rx, head_ext + 1.0)
            for vx in _x_indices_for_half_width(rx):
                voxels.add((vx, vy, vz))
        else:
            rx = _base_cap_half_width(
                vy, vz, top_z, min(width_scale, 1.0), fullness=0.1
            )
            if head_ext > 0:
                rx = max(rx, head_ext + 1.0)
            for vx in _x_indices_for_half_width(rx):
                voxels.add((vx, vy, vz))

    _add_skull_wrap_shell(
        voxels, cranial, raw_grid, ctx, "pompadour_flattop", width_scale, eye_cover
    )
    return voxels


def _sculpt_ponytail(
    cranial: Grid2D,
    raw_grid: Grid2D,
    ctx: CharacterContext,
    width_scale: float,
    tail_width: int,
    eye_cover: bool,
) -> set[VoxelCoord]:
    """Sculpt fitted skull cap + centered, tapered 3D cylindrical back ponytail."""
    voxels: set[VoxelCoord] = set()
    if not cranial:
        return voxels

    cap_pixels: Grid2D = {}
    tail_pixels: Grid2D = {}
    for (vy, vz), lum in cranial.items():
        if vy >= 4 or (vz <= 2 and vy >= 3):
            tail_pixels[(vy, vz)] = lum
        else:
            cap_pixels[(vy, vz)] = lum

    voxels |= _sculpt_cap_from_pixels(
        cap_pixels, ctx, width_scale, fullness=0.25, eye_cover=eye_cover
    )
    _add_skull_wrap_shell(
        voxels, cap_pixels, raw_grid, ctx, "ponytail", width_scale, eye_cover
    )

    if tail_pixels:
        ys_by_z: dict[int, list[int]] = {}
        for vy, vz in tail_pixels:
            ys_by_z.setdefault(vz, []).append(vy)

        z_hi = max(ys_by_z.keys())
        z_lo = min(ys_by_z.keys())
        z_span = max(1.0, float(z_hi - z_lo))
        base_rx = max(1.5, tail_width * 0.5)

        for vz, ys in ys_by_z.items():
            t = (z_hi - vz) / z_span
            swell = 1.0 + 0.15 * math.sin(min(1.0, t) * math.pi) - 0.55 * (t**1.6)
            row_rx = max(0.5, base_rx * swell)

            shifted_ys = [max(3, y) if vz <= -1 else y for y in ys]
            y_mid = 0.5 * (min(shifted_ys) + max(shifted_ys))
            y_rad = max(1.0, 0.5 * (max(shifted_ys) - min(shifted_ys)) + 0.6)

            for vy in set(shifted_ys):
                ny = abs(vy - y_mid) / y_rad
                ellip_rx = row_rx * math.sqrt(max(0.18, 1.0 - 0.65 * ny * ny))
                if vy == 4 and z_hi - vz <= 2 and len(shifted_ys) >= 2:
                    ellip_rx = min(ellip_rx, max(1.5, base_rx * 0.75))
                for vx in _x_indices_for_half_width(ellip_rx):
                    voxels.add((vx, vy, vz))

        attach_z = min(z_hi, max(z_lo, round(0.75 * z_hi + 0.25 * z_lo)))
        for dz in (0, -1):
            for vx in _x_indices_for_half_width(min(1.5, base_rx)):
                voxels.add((vx, 4, attach_z + dz))

    return voxels


def _sculpt_single_bun(
    cranial: Grid2D,
    raw_grid: Grid2D,
    ctx: CharacterContext,
    width_scale: float,
    tail_width: int,
    eye_cover: bool,
) -> set[VoxelCoord]:
    """Sculpt sleek skull cap + centered 3D spherical bun (top or back)."""
    voxels: set[VoxelCoord] = set()
    if not cranial:
        return voxels

    cap_pixels: Grid2D = {}
    bun_pixels: Grid2D = {}
    for (vy, vz), lum in cranial.items():
        if vy >= 4 or vz >= 10:
            bun_pixels[(vy, vz)] = lum
        else:
            cap_pixels[(vy, vz)] = lum

    voxels |= _sculpt_cap_from_pixels(
        cap_pixels, ctx, width_scale, fullness=0.2, eye_cover=eye_cover
    )
    _add_skull_wrap_shell(
        voxels, cap_pixels, raw_grid, ctx, "single_bun", width_scale, eye_cover
    )

    if bun_pixels:
        main_bun = {(y, z) for (y, z) in bun_pixels if z >= 2}
        strands = {(y, z) for (y, z) in bun_pixels if z < 2}
        if not main_bun:
            main_bun = set(bun_pixels.keys())
            strands = set()

        by = [y for (y, _) in main_bun]
        bz = [z for (_, z) in main_bun]
        cy = 0.5 * (min(by) + max(by))
        cz = 0.5 * (min(bz) + max(bz))
        ry = max(1.5, 0.5 * (max(by) - min(by)) + 0.5)
        rz = max(1.5, 0.5 * (max(bz) - min(bz)) + 0.5)
        rx = max(1.8, min(3.5, tail_width * 0.55))

        for vy in range(math.floor(cy - ry), math.ceil(cy + ry) + 1):
            for vz in range(math.floor(cz - rz), math.ceil(cz + rz) + 1):
                for vx in range(-5, 5):
                    dx = vx + 0.5
                    dist2 = (
                        (dx / rx) ** 2 + ((vy - cy) / ry) ** 2 + ((vz - cz) / rz) ** 2
                    )
                    if dist2 <= 1.05:
                        voxels.add((vx, vy, vz))

        tie_y = round(max(2, min(4, cy)))
        tie_z = round(max(4, min(10, cz)))
        for vx in _x_indices_for_half_width(1.5):
            voxels.add((vx, tie_y, tie_z))

        for vy, vz in strands:
            y_out = max(3, vy) if vz <= -1 else vy
            for vx in _x_indices_for_half_width(1.5):
                voxels.add((vx, y_out, vz))

    return voxels


def _sculpt_twin_buns_pigtails(
    cranial: Grid2D,
    raw_grid: Grid2D,
    ctx: CharacterContext,
    width_scale: float,
    tail_width: int,
    twin_offset_x: int,
    eye_cover: bool,
) -> set[VoxelCoord]:
    """Sculpt skull cap + strictly mirror-symmetric +/-X twin buns or twin pigtails."""
    voxels: set[VoxelCoord] = set()
    if not cranial:
        return voxels

    cap_pixels: Grid2D = {}
    appendage_pixels: Grid2D = {}
    for (vy, vz), lum in cranial.items():
        if vy >= 4 or vz >= 10 or (vz <= 2 and vy >= -2):
            appendage_pixels[(vy, vz)] = lum
        else:
            cap_pixels[(vy, vz)] = lum

    voxels |= _sculpt_cap_from_pixels(
        cap_pixels, ctx, width_scale, fullness=0.2, eye_cover=eye_cover
    )
    _add_skull_wrap_shell(
        voxels, cap_pixels, raw_grid, ctx, "twin_buns_pigtails", width_scale, eye_cover
    )

    if not appendage_pixels:
        return voxels

    ys = [y for (y, _) in appendage_pixels]
    zs = [z for (_, z) in appendage_pixels]
    z_min, z_max = min(zs), max(zs)
    z_span = z_max - z_min

    rad_x = max(1.8, min(2.6, tail_width * 0.52))
    offset_x = max(float(twin_offset_x), rad_x + 3.2)

    twin_right: set[VoxelCoord] = set()
    is_pigtails = z_min <= 1 or z_span >= 7
    if not is_pigtails:
        top_ys = [y for (y, z) in appendage_pixels if z >= z_max - 2]
        if top_ys and (max(top_ys) - min(top_ys)) >= 6:
            cy = max(-1.0, min(2.5, 0.5 * (min(top_ys) + max(top_ys))))
            ry = 2.1
        else:
            cy = 0.5 * (min(ys) + max(ys))
            ry = max(1.7, min(2.6, 0.5 * (max(ys) - min(ys)) + 0.4))

        cz = max(6.5, 0.5 * (z_min + z_max))
        rz = max(1.7, min(2.6, 0.5 * (z_max - z_min) + 0.4))

        # Sculpt strictly on +X half (dx > 0), then mirror identically to -X!
        cx = offset_x
        for vx in range(1, math.ceil(cx + rad_x + 1) + 1):
            dx = vx + 0.5
            if dx < 2.5:
                continue
            for vy in range(math.floor(cy - ry), math.ceil(cy + ry) + 1):
                for vz in range(math.floor(cz - rz), math.ceil(cz + rz) + 1):
                    d2 = (
                        ((dx - cx) / rad_x) ** 2
                        + ((vy - cy) / ry) ** 2
                        + ((vz - cz) / rz) ** 2
                    )
                    if d2 <= 1.05:
                        twin_right.add((vx, vy, vz))
        bridge_y = round(max(-2, min(3, cy)))
        bridge_z = round(max(6, min(9, cz)))
        for bx in range(4, math.ceil(offset_x) + 1):
            twin_right.add((bx, bridge_y, bridge_z))
    else:
        ys_by_z: dict[int, list[int]] = {}
        for vy, vz in appendage_pixels:
            ys_by_z.setdefault(vz, []).append(vy)
        for vz, row_ys in ys_by_z.items():
            t = (z_max - vz) / max(1.0, float(z_span))
            cur_rx = max(1.1, rad_x * (1.05 - 0.45 * (t**1.4)))
            cur_offset = offset_x if vz >= 0 else min(offset_x, 4.5)
            cur_offset = max(cur_offset, cur_rx + 2.0)

            clean_ys = [max(3, y) if vz <= -1 else max(0, y) for y in row_ys]
            y_mid = 0.5 * (min(clean_ys) + max(clean_ys))
            y_rad = max(1.1, min(2.2, 0.5 * (max(clean_ys) - min(clean_ys)) + 0.5))

            cx = cur_offset
            for vx in range(1, math.ceil(cx + cur_rx + 1) + 1):
                dx = vx + 0.5
                if dx < 2.0:
                    continue
                for vy in range(
                    math.floor(y_mid - y_rad), math.ceil(y_mid + y_rad) + 1
                ):
                    if vz <= -1 and vy < 3:
                        continue
                    d2 = ((dx - cx) / cur_rx) ** 2 + ((vy - y_mid) / y_rad) ** 2
                    if d2 <= 1.05:
                        twin_right.add((vx, vy, vz))

            if vz >= z_max - 2 and vz <= 9:
                tie_y = round(max(0, min(3, y_mid)))
                for bx in range(4, math.ceil(cur_offset) + 1):
                    twin_right.add((bx, tie_y, vz))

    # Mirror +X twin identically onto -X (vx <-> -1 - vx) for exact symmetry!
    for vx, vy, vz in twin_right:
        voxels.add((vx, vy, vz))
        voxels.add((-1 - vx, vy, vz))

    return voxels


def _sculpt_spiky_radial(
    cranial: Grid2D,
    raw_grid: Grid2D,
    ctx: CharacterContext,
    width_scale: float,
    eye_cover: bool,
) -> set[VoxelCoord]:
    """Sculpt fitted core cap + crisp radial 3D anime spikes/tufts."""
    voxels: set[VoxelCoord] = set()
    if not cranial:
        return voxels

    top_z = max(vz for (_, vz) in cranial)
    for vy, vz in cranial:
        head_ext = ctx.head_x_extent.get((vy, vz), 0.0)
        n2d = sum(
            1
            for dy, dz in ((1, 0), (-1, 0), (0, 1), (0, -1))
            if (vy + dy, vz + dz) in cranial
        )
        is_protruding = vz >= 10 or vy >= 4 or vy <= -6 or n2d <= 2

        if not is_protruding:
            rx = _base_cap_half_width(vy, vz, top_z, width_scale, fullness=0.35)
            if head_ext > 0:
                rx = max(rx, head_ext + 1.0)
            for vx in _x_indices_for_half_width(rx):
                voxels.add((vx, vy, vz))
        else:
            base_rx = _base_cap_half_width(vy, vz, top_z, width_scale, fullness=0.55)
            if n2d <= 1:
                spike_phase = (vy * 3 + vz * 5) % 3
                if spike_phase == 0:
                    for vx in _x_indices_for_half_width(max(0.5, 1.5 * width_scale)):
                        voxels.add((vx, vy, vz))
                else:
                    lat = max(2.5, min(5.5, base_rx))
                    for sign in (-1, 1):
                        vx = round(-0.5 + sign * lat)
                        voxels.add((vx, vy, vz))
                        if vz >= 9:
                            voxels.add((-1 if sign < 0 else 0, vy, vz))
            else:
                flute = 1.0 + 0.22 * math.sin(vy * 1.4 + vz * 1.1)
                rx = max(1.5, base_rx * flute)
                if head_ext > 0:
                    rx = max(rx, head_ext + 1.0)
                for vx in _x_indices_for_half_width(rx):
                    dx = abs(vx + 0.5)
                    if vz >= 11 and n2d == 2 and 1.8 < dx < 3.2 and (vy + vz) % 2 == 0:
                        continue
                    voxels.add((vx, vy, vz))

    if top_z >= 10:
        for vz in range(5, min(top_z, 11), 2):
            if (0, vz) in cranial or (1, vz) in cranial:
                lat_x = round(5.5 * width_scale)
                for sign in (-1, 1):
                    vx = (-1 - lat_x) if sign < 0 else lat_x
                    voxels.add((vx, 0 if vz % 4 == 1 else 2, vz))

    _add_skull_wrap_shell(
        voxels, cranial, raw_grid, ctx, "spiky_radial", width_scale, eye_cover
    )
    return voxels


def _sculpt_afro_curly(
    cranial: Grid2D,
    raw_grid: Grid2D,
    ctx: CharacterContext,
    width_scale: float,
    eye_cover: bool,
) -> set[VoxelCoord]:
    """Sculpt volumetric bumpy 3D spheroid afro cloud wrapping Head_Face cleanly."""
    voxels: set[VoxelCoord] = set()
    if not cranial:
        return voxels

    ys = [y for (y, _) in cranial]
    zs = [z for (_, z) in cranial]
    y_min, y_max = min(ys), max(ys)
    z_min, z_max = min(zs), max(zs)
    cy = 0.5 * (y_min + y_max)
    cz = 0.5 * (z_min + z_max)
    ry = max(4.5, 0.5 * (y_max - y_min) + 0.6)
    rz = max(4.0, 0.5 * (z_max - z_min) + 0.6)
    rx = max(6.2, min(8.8, max(ry, rz) * 0.92)) * max(0.85, width_scale)

    x_lim = math.ceil(rx + 1)
    for vy in range(y_min, y_max + 1):
        for vz in range(z_min, z_max + 1):
            on_2d = (vy, vz) in cranial
            near_2d = on_2d or any(
                (vy + dy, vz + dz) in cranial
                for dy, dz in ((1, 0), (-1, 0), (0, 1), (0, -1))
            )
            if not near_2d:
                continue

            if vy <= -5 and vz <= 4 and not eye_cover:
                continue

            for vx in range(-x_lim - 1, x_lim + 1):
                dx = vx + 0.5
                bump = (
                    0.11
                    * math.sin(vx * 1.65 + vz * 1.35)
                    * math.cos(vy * 1.45 - vx * 0.6)
                )
                d2 = (dx / rx) ** 2 + ((vy - cy) / ry) ** 2 + ((vz - cz) / rz) ** 2
                thresh = (1.06 if on_2d else 0.94) + bump
                if d2 <= thresh:
                    if vy <= -6 and vz <= 4 and abs(dx) <= 4.5 and not eye_cover:
                        continue
                    voxels.add((vx, vy, vz))

    _add_skull_wrap_shell(
        voxels, cranial, raw_grid, ctx, "afro_curly", width_scale, eye_cover
    )
    return voxels


def _sculpt_long_flowing(
    cranial: Grid2D,
    raw_grid: Grid2D,
    ctx: CharacterContext,
    width_scale: float,
    eye_cover: bool,
    has_facial_hair: bool,
) -> set[VoxelCoord]:
    """Sculpt skull cap + curved U-shaped back curtain clearing torso/arms + optional front locks."""
    voxels: set[VoxelCoord] = set()
    if not cranial:
        return voxels

    upper: Grid2D = {}
    lower_back: Grid2D = {}
    lower_front: Grid2D = {}

    for (vy, vz), lum in cranial.items():
        if vz >= 1:
            upper[(vy, vz)] = lum
        elif vy >= 1:
            lower_back[(vy, vz)] = lum
        else:
            lower_front[(vy, vz)] = lum

    voxels |= _sculpt_cap_from_pixels(
        upper, ctx, width_scale, fullness=0.55, eye_cover=eye_cover
    )
    _add_skull_wrap_shell(
        voxels, upper, raw_grid, ctx, "long_flowing", width_scale, eye_cover
    )

    if lower_back:
        z_lo = min(vz for (_, vz) in lower_back)
        z_hi = max(vz for (_, vz) in lower_back)
        z_span = max(1.0, float(z_hi - z_lo))

        ys_by_z: dict[int, list[int]] = {}
        for vy, vz in lower_back:
            ys_by_z.setdefault(vz, []).append(vy)

        for vz, row_ys in ys_by_z.items():
            t = (z_hi - vz) / z_span
            curtain_rx = max(3.5, (5.5 - 1.0 * (t**1.6)) * width_scale)
            y_front = max(3, min(row_ys)) if vz <= -1 else max(2, min(row_ys))
            y_back = max(y_front, max(row_ys))

            for vx in _x_indices_for_half_width(curtain_rx):
                dx = abs(vx + 0.5)
                edge_frac = dx / max(1.0, curtain_rx)
                if vz == z_lo and (abs(vx) % 3 == 1) and z_span >= 3:
                    continue
                for vy in range(y_front, y_back + 1):
                    if vy == y_back and edge_frac > 0.82 and y_back > y_front:
                        continue
                    if vz <= -2 and vy <= 2 and dx >= 3.5:
                        continue
                    voxels.add((vx, vy, vz))

    if lower_front and not has_facial_hair:
        z_lo = min(vz for (_, vz) in lower_front)
        for _, vz in lower_front:
            lock_y = -4 if vz <= -1 else -3
            for sign in (-1, 1):
                xs = (-4, -3) if sign < 0 else (2, 3)
                if vz == z_lo and z_lo <= -3:
                    xs = (-4,) if sign < 0 else (3,)
                for vx in xs:
                    voxels.add((vx, lock_y, vz))

    return voxels


def _sculpt_braid_dreads(
    cranial: Grid2D,
    raw_grid: Grid2D,
    ctx: CharacterContext,
    width_scale: float,
    tail_width: int,
    side_braid: str,
    eye_cover: bool,
) -> set[VoxelCoord]:
    """Sculpt woven front-shoulder braid, centered back braid, or grooved dreadlock curtain."""
    voxels: set[VoxelCoord] = set()
    if not cranial:
        return voxels

    upper: Grid2D = {}
    lower_front: Grid2D = {}
    lower_back: Grid2D = {}

    for (vy, vz), lum in cranial.items():
        if vz >= 1 and vy <= 4:
            upper[(vy, vz)] = lum
        elif vz <= 1 and vy <= 0:
            lower_front[(vy, vz)] = lum
        else:
            lower_back[(vy, vz)] = lum

    voxels |= _sculpt_cap_from_pixels(
        upper, ctx, width_scale, fullness=0.35, eye_cover=eye_cover
    )
    _add_skull_wrap_shell(
        voxels, upper, raw_grid, ctx, "braid_dreads", width_scale, eye_cover
    )

    if side_braid != "none" and lower_front:
        z_lo = min(vz for (_, vz) in lower_front)
        z_hi = max(vz for (_, vz) in lower_front)
        sides = []
        if side_braid in ("right", "both"):
            sides.append(-1)
        if side_braid in ("left", "both"):
            sides.append(1)

        for sign in sides:
            base_x = -4 if sign < 0 else 3
            for vz in range(z_lo, z_hi + 2):
                zig = (vz // 2) % 2
                y_core = -4 if vz <= -1 else (-3 if vz == 0 else -1)
                if vz == z_lo:
                    voxels.add((base_x, y_core, vz))
                else:
                    xs = (base_x, base_x + (1 if sign < 0 else -1))
                    ys = (y_core, y_core - 1) if zig == 0 else (y_core,)
                    for vx in xs:
                        for vy in ys:
                            voxels.add((vx, vy, vz))
            voxels.add((-5 if sign < 0 else 4, -1, 2))
            voxels.add((-5 if sign < 0 else 4, 0, 2))

    if lower_back:
        z_lo = min(vz for (_, vz) in lower_back)
        z_hi = max(vz for (_, vz) in lower_back)
        ys_by_z: dict[int, list[int]] = {}
        for vy, vz in lower_back:
            ys_by_z.setdefault(vz, []).append(vy)

        is_single_braid = tail_width <= 4
        if is_single_braid:
            rx_base = max(1.5, tail_width * 0.5)
            for vz, row_ys in ys_by_z.items():
                t = (z_hi - vz) / max(1.0, float(z_hi - z_lo))
                zig = 0.25 if ((vz // 2) % 2 == 0) else -0.15
                cur_rx = max(0.5, rx_base * (1.0 - 0.5 * (t**1.5)) + zig)
                y_lo = max(3, min(row_ys)) if vz <= -1 else min(row_ys)
                y_hi = max(y_lo, max(row_ys))
                for vy in range(y_lo, y_hi + 1):
                    for vx in _x_indices_for_half_width(cur_rx):
                        voxels.add((vx, vy, vz))
        else:
            rope_xs = (-6, -5, -3, -2, 0, 1, 3, 4, 5)
            curtain_rx = max(4.5, 5.5 * width_scale)
            for vz, row_ys in ys_by_z.items():
                y_lo = max(3, min(row_ys)) if vz <= -1 else max(2, min(row_ys))
                y_hi = max(y_lo, max(row_ys))
                for vx in _x_indices_for_half_width(curtain_rx):
                    stagger = abs(vx * 7 + 3) % 3
                    if vz < z_lo + stagger and z_hi - z_lo >= 4:
                        continue
                    is_rope = vx in rope_xs
                    for vy in range(y_lo, y_hi + 1):
                        if not is_rope and vy == y_hi and y_hi > y_lo:
                            continue
                        if vz <= -2 and vy <= 2 and abs(vx + 0.5) >= 3.5:
                            continue
                        voxels.add((vx, vy, vz))

    return voxels


# ---------------------------------------------------------------------------
# 4. Facial Hair Sculpting (7 types)
# ---------------------------------------------------------------------------


def sculpt_facial_hair(
    facial_pixels: Grid2D,
    raw_grid: Grid2D,
    facial_hair: str,
    eye_cover: bool,
) -> set[VoxelCoord]:
    """Sculpt 3D beard / mustache / goatee / mask-beard cleanly wrapping jaw & chest."""
    voxels: set[VoxelCoord] = set()
    if facial_hair == "none":
        return voxels

    # Determine vertical reach from the 2D sprite's lower-front pixels
    src = (
        facial_pixels
        if facial_pixels
        else {(y, z): v for (y, z), v in raw_grid.items() if y <= -1 and z <= 3}
    )
    z_min = min((z for (_, z) in src), default=0)
    y_front = min((y for (y, _) in src), default=-6)

    if facial_hair == "mustache":
        # Upper-lip mustache at vz=2, vy=-6 across vx=[-3..2], optional handlebar curl at vz=2..3 outside eyes
        for vx in range(-3, 3):
            voxels.add((vx, -6, 2))
        if y_front <= -7 or len(src) >= 6:
            # Handlebar wing tips cleanly outside eye X columns (vx=-4, 3)
            for vx in (-4, 3):
                voxels.add((vx, -6, 2))
                voxels.add((vx, -5, 2))
                if any(z >= 3 for (_, z) in src):
                    voxels.add((vx, -6, 3))
        return voxels

    if facial_hair == "goatee":
        bot_z = max(-3, min(1, z_min))
        for vz in range(bot_z, 3):
            rx = 1.5 if vz >= 1 else (1.5 if vz > bot_z else 0.5)
            y_plane = -6 if vz >= 0 else -5
            for vx in _x_indices_for_half_width(rx):
                voxels.add((vx, y_plane, vz))
                if vz <= 0:
                    voxels.add((vx, -4, vz))
        return voxels

    if facial_hair == "short_beard":
        bot_z = max(-2, min(0, z_min))
        # Front jaw/chin wrap at vy=-6
        for vz in range(bot_z, 3):
            rx = 3.5 if vz >= 1 else 2.5
            y_front_layer = -6 if vz >= 0 else -5
            for vx in _x_indices_for_half_width(rx):
                voxels.add((vx, y_front_layer, vz))
                if vz <= 0:
                    voxels.add((vx, -4, vz))
        # Side jaw wrap hugging Head_Face cheeks/jaw
        for vz in (1, 2):
            for vy in range(-5, 0):
                for vx in (-6, 5):
                    voxels.add((vx, vy, vz))
        return voxels

    if facial_hair == "full_beard":
        bot_z = max(-4, min(-1, z_min))
        for vz in range(bot_z, 3):
            t = (2 - vz) / max(1.0, float(2 - bot_z))
            rx = max(1.5, 4.5 - 2.2 * (t**1.4))
            y_outer = -6 if (vz >= 0 or y_front <= -6) else -5
            y_inner = (
                -5 if vz >= 1 else -4
            )  # Strictly in front of Torso_Shirt (vy >= -3)
            for vx in _x_indices_for_half_width(rx):
                for vy in range(y_outer, y_inner + 1):
                    voxels.add((vx, vy, vz))
        # Full cheek sideburn connection
        for vz in (1, 2, 3):
            for vy in range(-5, 0):
                for vx in (-6, 5):
                    voxels.add((vx, vy, vz))
        return voxels

    if facial_hair == "long_beard":
        bot_z = max(-9, min(-2, z_min))
        # Upper jaw/mustache & cheek wrap
        for vz in (1, 2):
            for vx in _x_indices_for_half_width(4.5):
                voxels.add((vx, -6, vz))
            for vy in range(-5, 0):
                for vx in (-6, 5):
                    voxels.add((vx, vy, vz))
        # Long sculpted dwarf/wizard chest-draping beard (vy=-6..-4, clearing torso vy >= -3!)
        span = max(1.0, float(1 - bot_z))
        for vz in range(bot_z, 2):
            t = (1 - vz) / span
            rx = max(1.5, 4.5 - 2.8 * (t**1.3))
            if vz == bot_z and span >= 4:
                rx = min(rx, 1.5)
            for vx in _x_indices_for_half_width(rx):
                dx = abs(vx + 0.5)
                # Rounded 3D cross-section: thicker at center front, tapered at outer edges
                y_front_col = -6 if (dx <= rx - 1.0 and t < 0.75) else -5
                for vy in range(
                    y_front_col, -3
                ):  # vy in [y_front_col .. -4], never touches torso vy=-3
                    voxels.add((vx, vy, vz))
        return voxels

    if facial_hair == "mask_beard":
        bot_z = max(-5, min(-1, z_min))
        # Full face-covering wildman beard (eye slit cleared afterward unless eye_cover=True)
        for vz in range(bot_z, 6):
            t = max(0.0, (1 - vz) / max(1.0, float(1 - bot_z)))
            rx = 4.5 if vz >= 1 else max(1.5, 4.5 - 2.5 * (t**1.4))
            y_outer = -6 if vz >= 0 else -5
            for vx in _x_indices_for_half_width(rx):
                if vz <= -1:
                    for vy in range(y_outer, -3):
                        voxels.add((vx, vy, vz))
                else:
                    voxels.add((vx, y_outer, vz))
                    if vz == 0:
                        voxels.add((vx, -5, 0))
                        voxels.add((vx, -4, 0))
        # Cheek/side wrap
        for vz in range(1, 6):
            for vy in range(-5, 1):
                for vx in (-6, 5):
                    voxels.add((vx, vy, vz))
        # Preserve eye slit explicitly unless eye_cover=True
        if not eye_cover:
            for vx in range(-3, 3):
                for vz in (3, 4):
                    voxels.discard((vx, -6, vz))
                    voxels.discard((vx, -5, vz))
        return voxels

    return voxels


# ---------------------------------------------------------------------------
# 5. Cleanup, Connectivity & 4-Tone Shading
# ---------------------------------------------------------------------------


def _connected_components(voxels: set[VoxelCoord]) -> list[set[VoxelCoord]]:
    """Return 6-connected components sorted largest-first."""
    remaining = set(voxels)
    comps: list[set[VoxelCoord]] = []
    while remaining:
        seed = next(iter(remaining))
        comp: set[VoxelCoord] = {seed}
        remaining.remove(seed)
        q: deque[VoxelCoord] = deque([seed])
        while q:
            x, y, z = q.popleft()
            for dx, dy, dz in (
                (1, 0, 0),
                (-1, 0, 0),
                (0, 1, 0),
                (0, -1, 0),
                (0, 0, 1),
                (0, 0, -1),
            ):
                nb = (x + dx, y + dy, z + dz)
                if nb in remaining:
                    remaining.remove(nb)
                    comp.add(nb)
                    q.append(nb)
        comps.append(comp)
    comps.sort(key=len, reverse=True)
    return comps


def _is_touching(comp: set[VoxelCoord], target: set[VoxelCoord]) -> bool:
    for x, y, z in comp:
        for dx, dy, dz in (
            (1, 0, 0),
            (-1, 0, 0),
            (0, 1, 0),
            (0, -1, 0),
            (0, 0, 1),
            (0, 0, -1),
        ):
            if (x + dx, y + dy, z + dz) in target:
                return True
    return False


def cleanup_voxels(
    voxels: set[VoxelCoord],
    ctx: CharacterContext,
    eye_cover: bool,
) -> set[VoxelCoord]:
    """Enforce zero collision, unobstructed eye clearance, and prune isolated floating specks."""
    cleaned = voxels - ctx.forbidden
    if not eye_cover:
        cleaned -= ctx.eye_clearance

    if not cleaned:
        return cleaned

    # Prune isolated 1-voxel specks and floating 1-2 voxel fragments not touching Head_Face
    comps = _connected_components(cleaned)
    if len(comps) > 1:
        main_comp = comps[0]
        keep = set(main_comp)
        for comp in comps[1:]:
            if len(comp) == 1:
                # Only keep a 1-voxel component if directly attached to Head_Face AND no tiny stray
                v = next(iter(comp))
                # Try bridging 2-step gap to main_comp if legal
                bridged = False
                for dx, dy, dz in (
                    (1, 0, 0),
                    (-1, 0, 0),
                    (0, 1, 0),
                    (0, -1, 0),
                    (0, 0, 1),
                    (0, 0, -1),
                ):
                    mid = (v[0] + dx, v[1] + dy, v[2] + dz)
                    far = (v[0] + 2 * dx, v[1] + 2 * dy, v[2] + 2 * dz)
                    if (
                        far in keep
                        and mid not in ctx.forbidden
                        and (eye_cover or mid not in ctx.eye_clearance)
                    ):
                        keep.add(mid)
                        keep.add(v)
                        bridged = True
                        break
                if not bridged:
                    continue
            elif len(comp) <= 2 and not _is_touching(comp, ctx.head_solid):
                continue
            else:
                keep |= comp
        cleaned = keep

    return cleaned


def assign_4tone_materials(
    voxels: set[VoxelCoord],
    raw_grid: Grid2D,
    ctx: CharacterContext,
    archetype: str,
) -> dict[VoxelCoord, str]:
    """
    Assign Mat_HAIR_HIGHLIGHT / LIGHT / MID / DARK combining:
      - 60% vanilla 2D luminance
      - 40% 3D height + surface exposure + local AO
    """
    if not voxels:
        return {}

    zs = [z for (_, _, z) in voxels]
    z_lo, z_hi = min(zs), max(zs)
    z_span = max(1.0, float(z_hi - z_lo))
    solid_env = voxels | ctx.head_solid | ctx.torso_solid

    scores: dict[VoxelCoord, float] = {}
    for v in voxels:
        vx, vy, vz = v
        lum_2d = _sample_2d_lum(raw_grid, vy, vz)

        # 3D height factor [0..1]
        h_norm = (vz - z_lo) / z_span

        # Exposure & directional lighting
        top_open = (vx, vy, vz + 1) not in solid_env
        bot_open = (vx, vy, vz - 1) not in solid_env
        front_open = (vx, vy - 1, vz) not in solid_env
        side_open = ((vx + 1, vy, vz) not in solid_env) or (
            (vx - 1, vy, vz) not in solid_env
        )

        # Local AO: count 6-neighbors + diagonal upper neighbors
        nb_occ = 0
        for dx, dy, dz in (
            (1, 0, 0),
            (-1, 0, 0),
            (0, 1, 0),
            (0, -1, 0),
            (0, 0, 1),
            (0, 0, -1),
        ):
            if (vx + dx, vy + dy, vz + dz) in solid_env:
                nb_occ += 1
        ao = 1.0 - (nb_occ / 6.0)  # 0.0 (buried) .. 1.0 (isolated tip)

        shade_3d = 0.42 * h_norm + 0.30 * ao + 0.28
        if top_open:
            shade_3d += 0.16
        if bot_open and not top_open:
            # Crisp dark outline under bangs, pompadour overhang, lower nape, beard hem!
            shade_3d -= 0.24
        if front_open and vz >= 6:
            shade_3d += 0.05
        if side_open and vz <= 2:
            shade_3d -= 0.06

        # Archetype shading accents
        if archetype == "braid_dreads":
            weave = 0.12 if ((vx + vz) % 2 == 0) else -0.10
            shade_3d += weave
        elif archetype == "spiky_radial" and ao >= 0.65:
            shade_3d += 0.12
        elif archetype == "afro_curly":
            shade_3d += 0.08 * math.sin(vx * 1.9 + vy * 1.5 + vz * 1.7)

        shade_3d = max(0.0, min(1.0, shade_3d))
        scores[v] = 0.60 * lum_2d + 0.40 * shade_3d

    # Blend fixed anchors with quantile thresholds so every style has rich 4-tone contrast
    vals = np.array(list(scores.values()), dtype=np.float32)
    q_dark = float(np.percentile(vals, 19))
    q_mid = float(np.percentile(vals, 58))
    q_light = float(np.percentile(vals, 84))

    t_dark = 0.5 * q_dark + 0.5 * 0.34
    t_mid = 0.5 * q_mid + 0.5 * 0.56
    t_light = 0.5 * q_light + 0.5 * 0.74
    # Enforce monotonic separation
    t_mid = max(t_mid, t_dark + 0.06)
    t_light = max(t_light, t_mid + 0.06)

    result: dict[VoxelCoord, str] = {}
    for v, sc in scores.items():
        if sc >= t_light:
            result[v] = "Mat_HAIR_HIGHLIGHT"
        elif sc >= t_mid:
            result[v] = "Mat_HAIR_LIGHT"
        elif sc >= t_dark:
            result[v] = "Mat_HAIR_MID"
        else:
            result[v] = "Mat_HAIR_DARK"
    return result


# ---------------------------------------------------------------------------
# 6. Top-level Hairstyle Sculptor Dispatch
# ---------------------------------------------------------------------------


def sculpt_hairstyle(
    spec: object,
    ctx: CharacterContext,
) -> tuple[dict[VoxelCoord, str], Grid2D]:
    """Build {VoxelCoord: material_name} and return (voxel_mats, raw_2d_grid)."""
    hair_id: int = spec.hair_id
    archetype: str = spec.archetype
    facial_hair: str = spec.facial_hair
    eye_cover: bool = spec.eye_cover
    width_scale: float = spec.width_scale
    tail_width: int = spec.tail_width
    twin_offset_x: int = spec.twin_offset_x
    side_braid: str = spec.side_braid

    raw_grid = load_vanilla_hair_2d(hair_id)

    if archetype == "handcrafted_default":
        return dict(ctx.default_hair_voxels), raw_grid

    if archetype == "bald":
        return {}, raw_grid

    adj_grid, _ = _build_crown_adjusted_profile(raw_grid, archetype)
    cranial, facial = _split_facial_pixels(adj_grid, facial_hair)

    if archetype == "short_cap":
        voxels = _sculpt_cap_from_pixels(
            cranial, ctx, width_scale, fullness=0.05, eye_cover=eye_cover
        )
        _add_skull_wrap_shell(
            voxels, cranial, raw_grid, ctx, archetype, width_scale, eye_cover
        )
    elif archetype == "classic_layered":
        voxels = _sculpt_cap_from_pixels(
            cranial, ctx, width_scale, fullness=0.70, eye_cover=eye_cover
        )
        _add_skull_wrap_shell(
            voxels, cranial, raw_grid, ctx, archetype, width_scale, eye_cover
        )
    elif archetype == "balding_ring":
        voxels = _sculpt_balding_ring(cranial, ctx, width_scale)
    elif archetype == "mohawk_crest":
        voxels = _sculpt_mohawk_crest(cranial, raw_grid, ctx, width_scale)
    elif archetype == "pompadour_flattop":
        voxels = _sculpt_pompadour_flattop(
            cranial, raw_grid, ctx, width_scale, eye_cover
        )
    elif archetype == "ponytail":
        voxels = _sculpt_ponytail(
            cranial, raw_grid, ctx, width_scale, tail_width, eye_cover
        )
    elif archetype == "single_bun":
        voxels = _sculpt_single_bun(
            cranial, raw_grid, ctx, width_scale, tail_width, eye_cover
        )
    elif archetype == "twin_buns_pigtails":
        voxels = _sculpt_twin_buns_pigtails(
            cranial, raw_grid, ctx, width_scale, tail_width, twin_offset_x, eye_cover
        )
    elif archetype == "spiky_radial":
        voxels = _sculpt_spiky_radial(cranial, raw_grid, ctx, width_scale, eye_cover)
    elif archetype == "afro_curly":
        voxels = _sculpt_afro_curly(cranial, raw_grid, ctx, width_scale, eye_cover)
    elif archetype == "long_flowing":
        voxels = _sculpt_long_flowing(
            cranial,
            raw_grid,
            ctx,
            width_scale,
            eye_cover,
            has_facial_hair=(facial_hair != "none"),
        )
    elif archetype == "braid_dreads":
        voxels = _sculpt_braid_dreads(
            cranial, raw_grid, ctx, width_scale, tail_width, side_braid, eye_cover
        )
    else:
        raise ValueError(f"Unknown archetype '{archetype}' for hair #{hair_id}")

    if facial_hair != "none":
        voxels |= sculpt_facial_hair(facial, raw_grid, facial_hair, eye_cover)

    voxels = cleanup_voxels(voxels, ctx, eye_cover)
    voxel_mats = assign_4tone_materials(voxels, raw_grid, ctx, archetype)
    return voxel_mats, raw_grid


# ---------------------------------------------------------------------------
# 7. Culled Quad Mesh Builder & GLB Export
# ---------------------------------------------------------------------------


def _greedy_merge_slice(
    cells: dict[tuple[int, int], int],
) -> list[tuple[int, int, int, int, int]]:
    """
    Merge coplanar same-material exposed voxel faces on a 2D (u, v) slice into
    maximal rectangles (u0, v0, width_u, height_v, mat_idx) for compact GLBs
    with identical flat-shaded voxel geometry.
    """
    if not cells:
        return []
    rects: list[tuple[int, int, int, int, int]] = []
    remaining = dict(cells)
    for u, v in sorted(cells.keys()):
        if (u, v) not in remaining:
            continue
        midx = remaining[(u, v)]
        # Expand along u first
        w = 1
        while remaining.get((u + w, v)) == midx:
            w += 1
        # Expand along v while full row of width w matches midx
        h = 1
        while all(remaining.get((u + du, v + h)) == midx for du in range(w)):
            h += 1
        for du in range(w):
            for dv in range(h):
                del remaining[(u + du, v + dv)]
        rects.append((u, v, w, h, midx))
    return rects


def build_culled_hair_object(
    hair_id: int,
    voxel_mats: dict[VoxelCoord, str],
    ctx: CharacterContext,
) -> tuple[bpy.types.Object, int]:
    """
    Build a flat-shaded Blender mesh object with internal hidden-face culling
    and coplanar same-material greedy quad merging (~10-30 KB per GLB).
    For bald (0 voxels), returns an empty root object Hair_{id}.
    Returns (obj, quad_count).
    """
    obj_name = f"Hair_{hair_id}"
    if not voxel_mats:
        empty = bpy.data.objects.new(obj_name, None)
        empty.location = (0.0, 0.0, 0.0)
        bpy.context.scene.collection.objects.link(empty)
        return empty, 0

    used_mat_names = [m for m in HAIR_MATERIALS if m in set(voxel_mats.values())]
    mat_idx_map = {m: i for i, m in enumerate(used_mat_names)}

    mesh = bpy.data.meshes.new(f"{obj_name}_Mesh")
    for mname in used_mat_names:
        mesh.materials.append(ctx.hair_materials[mname])

    bm = bmesh.new()
    vert_cache: dict[tuple[int, int, int], bmesh.types.BMVert] = {}

    def get_vert(gx: int, gy: int, gz: int) -> bmesh.types.BMVert:
        key = (gx, gy, gz)
        v = vert_cache.get(key)
        if v is None:
            v = bm.verts.new((gx * STEP, (gy - 0.5) * STEP, gz * STEP))
            vert_cache[key] = v
        return v

    voxel_set = set(voxel_mats.keys())
    quad_count = 0

    # Group exposed faces by (normal_dir, slice_coord) -> {(u, v): mat_idx}
    # Each cardinal direction maps (u0, v0, w, h) at slice s to 4 CCW outward grid corners.
    slice_maps: dict[tuple[VoxelCoord, int], dict[tuple[int, int], int]] = {}
    for (vx, vy, vz), mname in voxel_mats.items():
        midx = mat_idx_map[mname]
        if (vx + 1, vy, vz) not in voxel_set:
            slice_maps.setdefault(((1, 0, 0), vx + 1), {})[(vy, vz)] = midx
        if (vx - 1, vy, vz) not in voxel_set:
            slice_maps.setdefault(((-1, 0, 0), vx), {})[(vy, vz)] = midx
        if (vx, vy + 1, vz) not in voxel_set:
            slice_maps.setdefault(((0, 1, 0), vy + 1), {})[(vx, vz)] = midx
        if (vx, vy - 1, vz) not in voxel_set:
            slice_maps.setdefault(((0, -1, 0), vy), {})[(vx, vz)] = midx
        if (vx, vy, vz + 1) not in voxel_set:
            slice_maps.setdefault(((0, 0, 1), vz + 1), {})[(vx, vy)] = midx
        if (vx, vy, vz - 1) not in voxel_set:
            slice_maps.setdefault(((0, 0, -1), vz), {})[(vx, vy)] = midx

    for (ndir, s), cells in slice_maps.items():
        for u, v, w, h, midx in _greedy_merge_slice(cells):
            if ndir == (1, 0, 0):
                corners = ((s, u, v), (s, u + w, v), (s, u + w, v + h), (s, u, v + h))
            elif ndir == (-1, 0, 0):
                corners = ((s, u + w, v), (s, u, v), (s, u, v + h), (s, u + w, v + h))
            elif ndir == (0, 1, 0):
                corners = ((u + w, s, v), (u, s, v), (u, s, v + h), (u + w, s, v + h))
            elif ndir == (0, -1, 0):
                corners = ((u, s, v), (u + w, s, v), (u + w, s, v + h), (u, s, v + h))
            elif ndir == (0, 0, 1):
                corners = ((u, v, s), (u + w, v, s), (u + w, v + h, s), (u, v + h, s))
            else:  # (0, 0, -1)
                corners = ((u, v + h, s), (u + w, v + h, s), (u + w, v, s), (u, v, s))
            verts = [get_vert(*c) for c in corners]
            try:
                face = bm.faces.new(verts)
                face.material_index = midx
                face.smooth = False
                quad_count += 1
            except ValueError:
                pass

    bm.normal_update()
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()

    obj = bpy.data.objects.new(obj_name, mesh)
    obj.location = (0.0, 0.0, 0.0)
    obj.rotation_euler = (0.0, 0.0, 0.0)
    obj.scale = (1.0, 1.0, 1.0)
    bpy.context.scene.collection.objects.link(obj)
    return obj, quad_count


def export_hair_glb(obj: bpy.types.Object, out_path: str) -> int:
    """Export only `obj` as a Y-up GLB (no cameras/lights) and return file size in bytes."""
    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj

    bpy.ops.export_scene.gltf(
        filepath=out_path,
        export_format="GLB",
        use_selection=True,
        export_yup=True,
        export_cameras=False,
        export_lights=False,
        export_apply=False,
        export_materials="EXPORT",
    )
    return os.path.getsize(out_path)


def evaluate_hair_qa(
    spec: object,
    voxel_mats: dict[VoxelCoord, str],
    raw_grid: Grid2D,
    obj: bpy.types.Object,
    quad_count: int,
    file_bytes: int,
    ctx: CharacterContext,
) -> HairCheckRow:
    """Compute geometric & material QA metrics for checks.csv."""
    voxels = set(voxel_mats.keys())
    overlap_count = len(voxels & ctx.forbidden)
    eye_blocked = 1 if (not spec.eye_cover and bool(voxels & ctx.eye_clearance)) else 0

    if not raw_grid and not voxels:
        side_iou = 1.0
    elif not raw_grid or not voxels:
        side_iou = 0.0
    else:
        proj_yz = {(vy, vz) for (_, vy, vz) in voxels}
        ref_yz = set(raw_grid.keys())
        inter = len(proj_yz & ref_yz)
        union = len(proj_yz | ref_yz)
        side_iou = inter / union if union > 0 else 0.0

    comps = _connected_components(voxels)

    if spec.archetype == "bald":
        materials_ok = 1 if obj.type == "EMPTY" else 0
    else:
        mat_names = [m.name for m in obj.data.materials] if obj.type == "MESH" else []
        materials_ok = (
            1
            if (
                len(mat_names) > 0
                and all(m in VALID_HAIR_MATERIAL_SET for m in mat_names)
            )
            else 0
        )

    return HairCheckRow(
        hair_id=spec.hair_id,
        archetype=spec.archetype,
        facial_hair=spec.facial_hair,
        voxels=len(voxels),
        quads=quad_count,
        overlap_count=overlap_count,
        eye_blocked=eye_blocked,
        side_iou=round(side_iou, 4),
        components=len(comps),
        materials_ok=materials_ok,
        file_bytes=file_bytes,
    )


# ---------------------------------------------------------------------------
# 8. Batched 4-Angle Cycles Contact Sheet Renderer & review.html
# ---------------------------------------------------------------------------


def _build_vanilla_2d_composite(hair_id: int, size: int = 160) -> Image.Image:
    """Composite vanilla Player_0_0 (head) + eyes + torso + tinted Player_Hair_{id}."""
    base = Image.new("RGBA", (40, 56), (38, 42, 52, 255))

    def paste_tinted(fname: str, tint: tuple[float, float, float]) -> None:
        p = os.path.join(VANILLA_IMAGES_DIR, fname)
        if not os.path.isfile(p):
            return
        layer = Image.open(p).convert("RGBA").crop((0, 0, 40, 56))
        arr = np.asarray(layer, dtype=np.float32).copy()
        arr[:, :, 0] = np.clip(arr[:, :, 0] * tint[0], 0, 255)
        arr[:, :, 1] = np.clip(arr[:, :, 1] * tint[1], 0, 255)
        arr[:, :, 2] = np.clip(arr[:, :, 2] * tint[2], 0, 255)
        tinted = Image.fromarray(arr.astype(np.uint8), "RGBA")
        base.alpha_composite(tinted)

    paste_tinted("Player_0_3.png", (0.68, 0.56, 0.44))  # Shirt
    paste_tinted("Player_0_0.png", (1.00, 0.78, 0.62))  # Skin
    paste_tinted("Player_0_1.png", (1.00, 1.00, 1.00))  # Eye white
    paste_tinted("Player_0_2.png", (0.20, 0.35, 0.65))  # Eye pupil
    paste_tinted(f"Player_Hair_{hair_id}.png", (0.66, 0.36, 0.20))  # Warm brown hair

    # Crop tightly around bust (y=0..46, x=0..40) and center into square canvas
    crop = base.crop((0, 0, 40, 44))
    scale = max(1, size // 44)
    up = crop.resize(
        (crop.width * scale, crop.height * scale), Image.Resampling.NEAREST
    )
    card = Image.new("RGB", (size, size), (38, 42, 52))
    ox = (size - up.width) // 2
    oy = (size - up.height) // 2
    card.paste(up.convert("RGB"), (ox, oy))
    return card


def _setup_review_scene() -> tuple[bpy.types.Object, list[bpy.types.Object]]:
    """Prepare a clean lighting & orthographic camera rig for batched 4-angle contact sheets."""
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 12
    scene.cycles.use_denoising = False
    scene.cycles.max_bounces = 2
    scene.cycles.diffuse_bounces = 1
    scene.cycles.glossy_bounces = 1
    scene.render.image_settings.file_format = "PNG"

    # Neutral dark slate world background so hair outlines pop clearly
    if scene.world is None:
        scene.world = bpy.data.worlds.new("ReviewWorld")
    if scene.world.node_tree is not None:
        bg = next(
            (n for n in scene.world.node_tree.nodes if n.type == "BACKGROUND"),
            None,
        )
        if bg is not None:
            bg.inputs[0].default_value = (0.045, 0.052, 0.068, 1.0)
            bg.inputs[1].default_value = 0.75

    # Hide original character meshes during batched instancing
    bust_sources = []
    for name in ("Head_Face", "Torso_Shirt", "Arm_L", "Arm_R"):
        o = bpy.data.objects[name]
        o.hide_render = True
        bust_sources.append(o)
    for name in ("Head_Hair", "Legs_Pants", "Boot_L", "Boot_R"):
        if name in bpy.data.objects:
            bpy.data.objects[name].hide_render = True

    # Remove old lights/cameras and create crisp studio Sun lights (uniform across ortho grid!)
    for o in list(bpy.data.objects):
        if o.type in ("LIGHT", "CAMERA"):
            bpy.data.objects.remove(o, do_unlink=True)

    def add_sun(
        name: str,
        rot_deg: tuple[float, float, float],
        energy: float,
        color: tuple[float, float, float],
    ) -> None:
        ldata = bpy.data.lights.new(name, type="SUN")
        ldata.energy = energy
        ldata.color = color
        ldata.angle = math.radians(12.0)
        lobj = bpy.data.objects.new(name, ldata)
        lobj.rotation_euler = Euler(tuple(math.radians(a) for a in rot_deg), "XYZ")
        scene.collection.objects.link(lobj)

    add_sun("KeySun", (52.0, 0.0, -32.0), 3.2, (1.0, 0.97, 0.92))
    add_sun("FillSun", (40.0, 0.0, 55.0), 1.3, (0.85, 0.92, 1.0))
    add_sun("RimSun", (65.0, 0.0, 155.0), 1.4, (0.95, 0.96, 1.0))

    cam_data = bpy.data.cameras.new("ReviewOrthoCam")
    cam_data.type = "ORTHO"
    cam_obj = bpy.data.objects.new("ReviewOrthoCam", cam_data)
    scene.collection.objects.link(cam_obj)
    scene.camera = cam_obj
    return cam_obj, bust_sources


def render_contact_sheets(
    ordered_rows: list[HairCheckRow],
    hair_meshes: dict[int, bpy.types.Mesh | None],
    specs_by_id: dict[int, object],
    per_sheet: int = 24,
) -> list[str]:
    """
    Render 4-angle (Front, Front-3/4, Side, Back) Cycles contact sheets with vanilla 2D
    side-by-side comparison, plus .godot/hair-study/review.html.
    """
    os.makedirs(SHEETS_DIR, exist_ok=True)
    cam_obj, bust_sources = _setup_review_scene()
    scene = bpy.context.scene

    # 4 yaw angles around Z: Front (-Y faces camera at -Y), Front-3/4, Right Side, Back
    angles_deg = (0.0, -38.0, -90.0, 180.0)
    cell_px = 144
    label_h = 22
    sheet_paths: list[str] = []

    # Render in sub-batches of 6 hairstyles (6 rows x 4 angles = 24 busts per Cycles frame)
    batch_rows = 6
    dx_cell = 1.55
    dz_cell = 1.65
    bust_center_z = 0.98

    # Reusable temp collection
    temp_col = bpy.data.collections.new("ReviewBatchTemp")
    scene.collection.children.link(temp_col)

    def render_batch_strip(batch_ids: list[int]) -> Image.Image:
        # Clear previous batch objects
        for o in list(temp_col.objects):
            bpy.data.objects.remove(o, do_unlink=True)

        nrows = len(batch_ids)
        ncols = len(angles_deg)
        grid_w = ncols * dx_cell
        grid_h = nrows * dz_cell

        for r_idx, hid in enumerate(batch_ids):
            hmesh = hair_meshes.get(hid)
            # Top row (r_idx=0) has highest Z
            cell_z = (nrows - 1 - r_idx - (nrows - 1) * 0.5) * dz_cell
            for c_idx, yaw_deg in enumerate(angles_deg):
                cell_x = (c_idx - (ncols - 1) * 0.5) * dx_cell
                pivot = bpy.data.objects.new(f"Piv_{hid}_{c_idx}", None)
                pivot.location = (cell_x, 0.0, cell_z)
                pivot.rotation_euler = (0.0, 0.0, math.radians(yaw_deg))
                temp_col.objects.link(pivot)

                # Attach bust meshes (with hanging arm poses matching terraria_player.glb)
                for src in bust_sources:
                    inst = bpy.data.objects.new(f"{src.name}_{hid}_{c_idx}", src.data)
                    if src.name == "Arm_L":
                        inst.location = ARM_L_HANG_POS - Vector(
                            (0.0, 0.0, bust_center_z)
                        )
                    elif src.name == "Arm_R":
                        inst.location = ARM_R_HANG_POS - Vector(
                            (0.0, 0.0, bust_center_z)
                        )
                    else:
                        inst.location = src.location - Vector((0.0, 0.0, bust_center_z))
                    inst.parent = pivot
                    temp_col.objects.link(inst)

                if hmesh is not None:
                    hobj = bpy.data.objects.new(f"H_{hid}_{c_idx}", hmesh)
                    hobj.location = HAIR_MOUNT_POS - Vector((0.0, 0.0, bust_center_z))
                    hobj.parent = pivot
                    temp_col.objects.link(hobj)

        # Position orthographic camera looking along +Y at the bust grid
        cam_obj.location = (0.0, -5.0, 0.0)
        cam_obj.rotation_euler = (math.radians(90.0), 0.0, 0.0)
        cam_obj.data.ortho_scale = max(grid_w, grid_h)
        scene.render.resolution_x = ncols * cell_px
        scene.render.resolution_y = nrows * cell_px
        tmp_png = os.path.join(STUDY_DIR, "_tmp_batch.png")
        scene.render.filepath = tmp_png
        bpy.ops.render.render(write_still=True)
        img = Image.open(tmp_png).convert("RGB")
        return img

    # Split ordered_rows into sheets of `per_sheet` hairstyles (2 columns of 12 rows -> compact!)
    # Actually 1 column x 12 rows or 2 columns x 12 rows: 2 cols x 12 rows = 24 styles per sheet!
    row_by_id = {r.hair_id: r for r in ordered_rows}
    all_ids = [r.hair_id for r in ordered_rows]

    # Render all 4-angle strips in batches of 6
    rendered_strips: dict[int, Image.Image] = {}
    for start in range(0, len(all_ids), batch_rows):
        chunk = all_ids[start : start + batch_rows]
        batch_img = render_batch_strip(chunk)
        for idx, hid in enumerate(chunk):
            top = idx * cell_px
            rendered_strips[hid] = batch_img.crop((0, top, 4 * cell_px, top + cell_px))

    # Cleanup temp batch objects & tmp png
    for o in list(temp_col.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    bpy.data.collections.remove(temp_col)
    tmp_png = os.path.join(STUDY_DIR, "_tmp_batch.png")
    if os.path.isfile(tmp_png):
        os.remove(tmp_png)

    # Compose contact sheets (2 columns x 12 rows = 24 styles per sheet)
    card_w = 5 * cell_px  # Vanilla 2D + Front + 3/4 + Side + Back
    card_h = cell_px + label_h
    pad = 8
    cols_per_sheet = 2

    html_entries: list[str] = []
    for s_idx, start in enumerate(range(0, len(all_ids), per_sheet), start=1):
        chunk = all_ids[start : start + per_sheet]
        rows_in_sheet = math.ceil(len(chunk) / cols_per_sheet)
        sheet_w = cols_per_sheet * (card_w + pad) + pad
        sheet_h = rows_in_sheet * (card_h + pad) + pad + 26
        canvas = Image.new("RGB", (sheet_w, sheet_h), (24, 27, 34))
        draw = ImageDraw.Draw(canvas)
        header = (
            f"Terraria3D Hair Contact Sheet {s_idx:02d} "
            f"(#{chunk[0]}..#{chunk[-1]})  |  [2D Vanilla | Front | 3/4 | Side | Back]"
        )
        draw.text((pad, 6), header, fill=(225, 232, 245))

        for i, hid in enumerate(chunk):
            col = i // rows_in_sheet
            row = i % rows_in_sheet
            x0 = pad + col * (card_w + pad)
            y0 = 26 + pad + row * (card_h + pad)

            rinfo = row_by_id[hid]
            sp = specs_by_id[hid]
            v2d = _build_vanilla_2d_composite(hid, size=cell_px)
            strip = rendered_strips[hid]

            # Card header bar
            ok_col = (
                (44, 62, 50)
                if (rinfo.overlap_count == 0 and rinfo.eye_blocked == 0)
                else (120, 36, 36)
            )
            draw.rectangle([x0, y0, x0 + card_w - 1, y0 + label_h - 1], fill=ok_col)
            fh_tag = f" +{rinfo.facial_hair}" if rinfo.facial_hair != "none" else ""
            eye_tag = " [eye_cov]" if sp.eye_cover else ""
            label = (
                f"#{hid:03d} {rinfo.archetype}{fh_tag}{eye_tag} | "
                f"{rinfo.voxels}v/{rinfo.quads}q iou={rinfo.side_iou:.2f}"
            )
            draw.text((x0 + 6, y0 + 4), label, fill=(240, 244, 250))

            canvas.paste(v2d, (x0, y0 + label_h))
            canvas.paste(strip, (x0 + cell_px, y0 + label_h))
            # Subtle divider between 2D and 3D
            draw.line(
                [(x0 + cell_px, y0 + label_h), (x0 + cell_px, y0 + card_h - 1)],
                fill=(95, 110, 135),
                width=2,
            )

        sheet_name = f"sheet_{s_idx:02d}.png"
        sheet_path = os.path.join(SHEETS_DIR, sheet_name)
        canvas.save(sheet_path)
        sheet_paths.append(sheet_path)
        html_entries.append(
            f"<section><h2>Sheet {s_idx:02d} (#{chunk[0]}..#{chunk[-1]})</h2>"
            f'<img src="sheets/{html.escape(sheet_name)}" alt="Sheet {s_idx:02d}"></section>'
        )

    # Write review.html with summary stats + embedded sheets + QA table
    total = len(ordered_rows)
    ov_fail = sum(1 for r in ordered_rows if r.overlap_count > 0)
    eye_fail = sum(1 for r in ordered_rows if r.eye_blocked > 0)
    mat_fail = sum(1 for r in ordered_rows if r.materials_ok == 0)
    total_kb = sum(r.file_bytes for r in ordered_rows) / 1024.0
    table_rows = []
    for r in ordered_rows:
        cls = (
            "bad" if (r.overlap_count or r.eye_blocked or not r.materials_ok) else "ok"
        )
        table_rows.append(
            f"<tr class='{cls}'><td>{r.hair_id}</td><td>{html.escape(r.archetype)}</td>"
            f"<td>{html.escape(r.facial_hair)}</td><td>{r.voxels}</td><td>{r.quads}</td>"
            f"<td>{r.overlap_count}</td><td>{r.eye_blocked}</td><td>{r.side_iou:.3f}</td>"
            f"<td>{r.components}</td><td>{r.materials_ok}</td><td>{r.file_bytes}</td></tr>"
        )

    html_doc = f"""<!doctype html>
<html lang="en"><head><meta charset="utf-8">
<title>Terraria3D 228 Hairstyles Visual Review</title>
<style>
body {{ background:#14171f; color:#e6ecf5; font-family:system-ui,sans-serif; margin:20px; }}
img {{ max-width:100%; height:auto; border:1px solid #354055; border-radius:4px; }}
table {{ border-collapse:collapse; width:100%; font-size:13px; margin-top:24px; }}
th,td {{ border:1px solid #2e3748; padding:4px 8px; text-align:left; }}
th {{ background:#1f2633; }}
tr.bad {{ background:#4a1c1c; }}
</style></head><body>
<h1>Terraria3D 3D Hairstyle Review ({total} styles)</h1>
<p>Total GLB size: {total_kb:.1f} KB | Overlaps: {ov_fail} | Eye blocks: {eye_fail} | Material errors: {mat_fail}</p>
{"".join(html_entries)}
<h2>QA Table (checks.csv)</h2>
<table><thead><tr>
<th>ID</th><th>Archetype</th><th>Facial Hair</th><th>Voxels</th><th>Quads</th>
<th>Overlap</th><th>EyeBlocked</th><th>SideIoU</th><th>Comps</th><th>MatsOK</th><th>Bytes</th>
</tr></thead><tbody>{"".join(table_rows)}</tbody></table>
</body></html>
"""
    with open(REVIEW_HTML, "w", encoding="utf-8") as f:
        f.write(html_doc)

    return sheet_paths


# ---------------------------------------------------------------------------
# 9. CLI & Main Entrypoint
# ---------------------------------------------------------------------------


def parse_id_spec(spec_str: str) -> list[int]:
    """Parse ID selector like '1..228' or '1,16,53,87..90' into sorted unique ints."""
    ids: set[int] = set()
    for part in spec_str.split(","):
        part = part.strip()
        if not part:
            continue
        if ".." in part:
            lo_s, hi_s = part.split("..", 1)
            lo, hi = int(lo_s), int(hi_s)
            if lo > hi:
                raise ValueError(f"Invalid ID range: {part}")
            ids.update(range(lo, hi + 1))
        elif "-" in part:
            lo_s, hi_s = part.split("-", 1)
            lo, hi = int(lo_s), int(hi_s)
            if lo > hi:
                raise ValueError(f"Invalid ID range: {part}")
            ids.update(range(lo, hi + 1))
        else:
            ids.add(int(part))
    result = sorted(ids)
    for hid in result:
        if not (1 <= hid <= 228):
            raise ValueError(f"Hair ID out of bounds (1..228): {hid}")
    return result


def parse_args(argv: list[str]) -> argparse.Namespace:
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]
    else:
        argv = []
    parser = argparse.ArgumentParser(
        description="Build 3D Terraria voxel hairstyle GLBs."
    )
    parser.add_argument(
        "--ids",
        default="1..228",
        help="Hair IDs or ranges to generate, e.g. '1..228' or '1,16,53,87..90'.",
    )
    parser.add_argument(
        "--render-review",
        action="store_true",
        help="Render 4-angle Cycles contact sheets and .godot/hair-study/review.html.",
    )
    parser.add_argument(
        "--out-dir",
        default=OUT_HAIR_DIR,
        help="Output directory for hair_{id}.glb files.",
    )
    return parser.parse_args(argv)


def write_checks_csv(rows: list[HairCheckRow], path: str = CHECKS_CSV) -> None:
    os.makedirs(os.path.dirname(path), exist_ok=True)
    fieldnames = [
        "hair_id",
        "archetype",
        "facial_hair",
        "voxels",
        "quads",
        "overlap_count",
        "eye_blocked",
        "side_iou",
        "components",
        "materials_ok",
        "file_bytes",
    ]
    with open(path, "w", newline="", encoding="utf-8") as f:
        writer = csv.DictWriter(f, fieldnames=fieldnames)
        writer.writeheader()
        for r in rows:
            writer.writerow(
                {
                    "hair_id": r.hair_id,
                    "archetype": r.archetype,
                    "facial_hair": r.facial_hair,
                    "voxels": r.voxels,
                    "quads": r.quads,
                    "overlap_count": r.overlap_count,
                    "eye_blocked": r.eye_blocked,
                    "side_iou": f"{r.side_iou:.4f}",
                    "components": r.components,
                    "materials_ok": r.materials_ok,
                    "file_bytes": r.file_bytes,
                }
            )


def main() -> None:
    args = parse_args(sys.argv)
    target_ids = parse_id_spec(args.ids)

    from scripts import hair_specs

    hair_specs.validate_specs()
    specs_by_id = hair_specs.HAIR_SPECS

    t0 = time.time()
    ctx = extract_character_context()
    print(
        f"[build_hair_models] Loaded character.blend context: "
        f"head_solid={len(ctx.head_solid)}, torso={len(ctx.torso_solid)}, "
        f"arms={len(ctx.arm_l_solid)}+{len(ctx.arm_r_solid)}, "
        f"default_hair={len(ctx.default_hair_voxels)}"
    )

    os.makedirs(args.out_dir, exist_ok=True)
    os.makedirs(STUDY_DIR, exist_ok=True)

    check_rows: list[HairCheckRow] = []
    retained_meshes: dict[int, bpy.types.Mesh | None] = {}

    for hid in target_ids:
        spec = specs_by_id[hid]
        voxel_mats, raw_grid = sculpt_hairstyle(spec, ctx)
        obj, quad_count = build_culled_hair_object(hid, voxel_mats, ctx)
        out_glb = os.path.join(args.out_dir, f"hair_{hid}.glb")
        file_bytes = export_hair_glb(obj, out_glb)
        row = evaluate_hair_qa(
            spec, voxel_mats, raw_grid, obj, quad_count, file_bytes, ctx
        )
        check_rows.append(row)

        if args.render_review:
            retained_meshes[hid] = obj.data if obj.type == "MESH" else None
            bpy.data.objects.remove(obj, do_unlink=True)
        else:
            mesh_data = obj.data if obj.type == "MESH" else None
            bpy.data.objects.remove(obj, do_unlink=True)
            if mesh_data is not None and mesh_data.users == 0:
                bpy.data.meshes.remove(mesh_data)

    # Merge or write checks.csv cleanly (if partial --ids, preserve existing rows for other IDs)
    if len(target_ids) < 228 and os.path.isfile(CHECKS_CSV):
        existing: dict[int, HairCheckRow] = {}
        with open(CHECKS_CSV, newline="", encoding="utf-8") as f:
            for rec in csv.DictReader(f):
                rid = int(rec["hair_id"])
                existing[rid] = HairCheckRow(
                    hair_id=rid,
                    archetype=rec["archetype"],
                    facial_hair=rec["facial_hair"],
                    voxels=int(rec["voxels"]),
                    quads=int(rec["quads"]),
                    overlap_count=int(rec["overlap_count"]),
                    eye_blocked=int(rec["eye_blocked"]),
                    side_iou=float(rec["side_iou"]),
                    components=int(rec["components"]),
                    materials_ok=int(rec["materials_ok"]),
                    file_bytes=int(rec["file_bytes"]),
                )
        for r in check_rows:
            existing[r.hair_id] = r
        merged = [existing[k] for k in sorted(existing.keys())]
        write_checks_csv(merged, CHECKS_CSV)
    else:
        write_checks_csv(check_rows, CHECKS_CSV)

    elapsed_export = time.time() - t0
    overlaps = sum(r.overlap_count for r in check_rows)
    eye_blocks = sum(r.eye_blocked for r in check_rows)
    bad_mats = sum(1 for r in check_rows if r.materials_ok == 0)
    total_kb = sum(r.file_bytes for r in check_rows) / 1024.0
    print(
        f"[build_hair_models] Exported {len(check_rows)} GLBs in {elapsed_export:.1f}s "
        f"(total={total_kb:.1f} KB, overlaps={overlaps}, eye_blocks={eye_blocks}, bad_mats={bad_mats})"
    )

    if args.render_review:
        t1 = time.time()
        sheets = render_contact_sheets(check_rows, retained_meshes, specs_by_id)
        print(
            f"[build_hair_models] Rendered {len(sheets)} contact sheets + review.html "
            f"in {time.time() - t1:.1f}s"
        )


if __name__ == "__main__":
    main()
