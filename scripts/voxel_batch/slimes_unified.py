"""Unified High-Fidelity 3D Voxel Slime Sculptor for ALL Terraria 1.4.8.5 Slimes.

Replaces the 6 fragmented legacy slime pipelines (smooth Blender UV-spheres
`slime.glb`/`king_slime.glb`, flat-lid `sculpt_revolve_y`, broken alpha-clipped
`front_3d` ribbon/masked slimes, boxy `town_pets.py`, opaque `bosses_batch2.py`
Queen Slime, and hand-ellipsoid `BunnySlimed`) with ONE unified, sprite-driven
volumetric 3D voxel pipeline faithful to vanilla Terraria 1.4.8.5 artwork:

- Unified translucent `SlimeGel` outer dome + opaque `SlimeOpaque` accessories & cores
  (zero sorting glitches, crisp backface-culled single-shell gel, true optical depth).
- Exact 2x2 logical pixel silhouettes & un-premultiplied alpha palettes extracted
  directly from `vanilla-resource/Images/NPC_*.png`, `Ninja.png`, `Extra_39.png`,
  `Extra_177.png`, `Extra_186.png`, `Extra_250.png`, and `Item_327.png`.
- True 3D opaque inner cores visible through translucent gel:
  * King Slime: full 3D pixel-art Ninja (`Ninja.png`) inside sapphire gel + 3D `Extra_39` gold jeweled crown.
  * Queen Slime: glowing 3D 6-point Crystal Core (`Extra_186.png`) inside Hallowed pink-lilac gel + 3D `Extra_177` silver/amethyst tiara.
  * Dungeon Slime: gleaming 3D Golden Key (`Item_327.png`) inside lavender-purple gel.
  * Umbrella Slime: curved J-handle shaft inside blue gel + 3D multi-panel beach umbrella canopy.
- Discrete 3D radial spikes/thorns/crystals on Spiked Ice, Spiked Jungle, Spiked, Crystal, and Bouncy slimes (never solid drum lids).
- Restored translucent slime bodies + 3D crossed gift-wrap ribbons & bows on all 4 Ribbon Slimes (`NPC_333..336`) and 3D Bunny Mask + cotton tail on `SlimeMasked` (`NPC_302`).
- Unified scale (`0.052m` per logical pixel for standard & Town Slimes; `0.080m` on 48x32 domes for King & Queen Slime bosses).

Usage:
  blender -b --python-exit-code 1 -P scripts/voxel_batch/slimes_unified.py -- --all
  blender -b --python-exit-code 1 -P scripts/voxel_batch/slimes_unified.py -- --only=KingSlime,QueenSlime,DungeonSlime
"""

from __future__ import annotations

import json
import math
import sys
from collections import Counter
from pathlib import Path
from typing import Literal

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(Path(__file__).resolve().parent))

from town_npc_rig import CharacterRig, VoxelPart, hex_to_rgb, srgb_to_linear

VOXEL_SLIME = (
    0.052  # Standard slime logical-pixel world density (~0.83m x 0.57m for 16x11)
)
VOXEL_BOSS = (
    0.080  # Boss slime density on 48x32 dome (~3.84m wide x ~3.2m tall w/ crown)
)

# Exact vanilla GameShaders.Misc["QueenSlime"] palette mapping (matches scripts/bake_queen_slime.py)
QUEEN_SLIME_PALETTE: dict[tuple[int, int, int], tuple[int, int, int]] = {
    (38, 88, 0): (205, 120, 235),
    (39, 88, 0): (205, 120, 235),
    (64, 88, 0): (232, 158, 246),
    (139, 64, 0): (132, 86, 214),
    (189, 39, 0): (120, 205, 250),
    (39, 0, 0): (74, 44, 122),
    (97, 80, 0): (255, 214, 246),
    (24, 0, 0): (52, 30, 92),
    (33, 119, 0): (250, 196, 255),
}

# All enemy-packed slime names (living in src/entities/enemies/models/*.scn)
UNIFIED_ENEMY_SLIMES: set[str] = {
    "MotherSlime",
    "LavaSlime",
    "DungeonSlime",
    "CorruptSlime",
    "Slimer",
    "IlluminantSlime",
    "ToxicSludge",
    "IceSlime",
    "Crimslime",
    "SpikedIceSlime",
    "SpikedJungleSlime",
    "UmbrellaSlime",
    "RainbowSlime",
    "SlimeMasked",
    "HoppinJack",
    "SlimeRibbonWhite",
    "SlimeRibbonYellow",
    "SlimeRibbonGreen",
    "SlimeRibbonRed",
    "SlimeSpiked",
    "SandSlime",
    "QueenSlimeMinionBlue",
    "QueenSlimeMinionPink",
    "QueenSlimeMinionPurple",
    "GoldenSlime",
    "ShimmerSlime",
    "BoundTownSlimePurple",
}

UNIFIED_TOWN_SLIMES: tuple[str, ...] = (
    "TownSlimeBlue",
    "TownSlimeGreen",
    "TownSlimeOld",
    "TownSlimePurple",
    "TownSlimeRainbow",
    "TownSlimeRed",
    "TownSlimeYellow",
    "TownSlimeCopper",
)

UNIFIED_BOSS_SLIMES: tuple[str, ...] = ("KingSlime", "QueenSlime")
UNIFIED_CRITTER_SLIMES: tuple[str, ...] = ("BunnySlimed",)
UNIFIED_BASE_SLIMES: tuple[str, ...] = ("BaseSlime",)

ALL_UNIFIED_SLIMES: tuple[str, ...] = (
    UNIFIED_BASE_SLIMES
    + UNIFIED_BOSS_SLIMES
    + tuple(sorted(UNIFIED_ENEMY_SLIMES))
    + UNIFIED_TOWN_SLIMES
    + UNIFIED_CRITTER_SLIMES
)


# ---------------------------------------------------------------------------
# Color & Vanilla Sprite Helpers
# ---------------------------------------------------------------------------


def _rgb01(rgb255: tuple[int, int, int]) -> tuple[float, float, float]:
    return (
        max(0.0, min(1.0, rgb255[0] / 255.0)),
        max(0.0, min(1.0, rgb255[1] / 255.0)),
        max(0.0, min(1.0, rgb255[2] / 255.0)),
    )


def _scale_rgb(
    rgb: tuple[float, float, float], factor: float
) -> tuple[float, float, float]:
    return (
        max(0.0, min(1.0, rgb[0] * factor)),
        max(0.0, min(1.0, rgb[1] * factor)),
        max(0.0, min(1.0, rgb[2] * factor)),
    )


def _lerp_rgb(
    a: tuple[float, float, float], b: tuple[float, float, float], t: float
) -> tuple[float, float, float]:
    t = max(0.0, min(1.0, t))
    return (
        a[0] + (b[0] - a[0]) * t,
        a[1] + (b[1] - a[1]) * t,
        a[2] + (b[2] - a[2]) * t,
    )


def _hsv_to_rgb01(h: float, s: float, v: float) -> tuple[float, float, float]:
    h = h % 1.0
    i = int(h * 6.0)
    f = h * 6.0 - i
    p, q, t = v * (1.0 - s), v * (1.0 - f * s), v * (1.0 - (1.0 - f) * s)
    return [
        (v, t, p),
        (q, v, p),
        (p, v, t),
        (p, q, v),
        (t, p, v),
        (v, p, q),
    ][i % 6]


def _unpremultiply(r: int, g: int, b: int, a: int) -> tuple[int, int, int]:
    """Recover true RGB from Terraria's XNA premultiplied-alpha PNG pixels."""
    if a <= 0:
        return (0, 0, 0)
    if a >= 250:
        return (r, g, b)
    scale = 255.0 / float(a)
    return (
        min(255, round(r * scale)),
        min(255, round(g * scale)),
        min(255, round(b * scale)),
    )


def _luma255(rgb: tuple[int, int, int]) -> float:
    return 0.299 * rgb[0] + 0.587 * rgb[1] + 0.114 * rgb[2]


def load_vanilla_frame(
    filename: str,
    *,
    cols: int = 1,
    rows: int = 1,
    col_idx: int = 0,
    row_idx: int = 0,
    step: int = 2,
    crop_bbox: bool = True,
    unpremultiply: bool = True,
    alpha_thresh: int = 20,
) -> Image.Image:
    """Extract one vanilla sprite frame at crisp logical pixel resolution.

    Preserves semi-transparent pixels (`alpha > alpha_thresh`) and optionally
    un-premultiplies XNA premultiplied alpha so translucent slime colors stay vivid.
    """
    p = ROOT / "vanilla-resource/Images" / filename
    with Image.open(p) as raw:
        im = raw.convert("RGBA")
    fw = max(1, im.width // max(1, cols))
    fh = max(1, im.height // max(1, rows))
    frame = im.crop(
        (col_idx * fw, row_idx * fh, (col_idx + 1) * fw, (row_idx + 1) * fh)
    )
    if crop_bbox:
        bb = frame.getbbox()
        if bb:
            # Align crop origin to step grid when possible to preserve 2x2 pixel blocks
            x0 = (bb[0] // step) * step if step > 1 else bb[0]
            y0 = (bb[1] // step) * step if step > 1 else bb[1]
            frame = frame.crop((x0, y0, bb[2], bb[3]))

    w, h = frame.size
    if step <= 1:
        out = frame.copy()
    else:
        nw = max(1, (w + step - 1) // step)
        nh = max(1, (h + step - 1) // step)
        out = Image.new("RGBA", (nw, nh), (0, 0, 0, 0))
        for ny in range(nh):
            sy0 = ny * step
            sy1 = min(h, sy0 + step)
            for nx in range(nw):
                sx0 = nx * step
                sx1 = min(w, sx0 + step)
                vis = []
                for sy in range(sy0, sy1):
                    for sx in range(sx0, sx1):
                        px = frame.getpixel((sx, sy))
                        if px[3] > alpha_thresh:
                            vis.append(px)
                if vis and len(vis) * 2 >= (sx1 - sx0) * (sy1 - sy0):
                    # Prefer highest-alpha sample when opaque accessories border translucent gel
                    vis.sort(key=lambda c: (c[3], _luma255(c[:3])))
                    out.putpixel((nx, ny), vis[len(vis) // 2])

    if unpremultiply:
        pxs = out.load()
        for y in range(out.height):
            for x in range(out.width):
                r, g, b, a = pxs[x, y]
                if 0 < a < 250:
                    ur, ug, ub = _unpremultiply(r, g, b, a)
                    pxs[x, y] = (ur, ug, ub, a)

    if crop_bbox:
        bb2 = out.getbbox()
        if bb2:
            out = out.crop(bb2)
    return out


def extract_gel_ramp(
    im: Image.Image,
    *,
    alpha_min: int = 20,
    alpha_max: int = 255,
    y_range: tuple[int, int] | None = None,
    x_range: tuple[int, int] | None = None,
) -> tuple[
    tuple[float, float, float],
    tuple[float, float, float],
    tuple[float, float, float],
    tuple[float, float, float],
    tuple[float, float, float],
]:
    """Extract authentic 5-tone (outline, shadow, mid, light, highlight) gel ramp from sprite pixels."""
    w, h = im.size
    y0, y1 = y_range if y_range else (0, h)
    x0, x1 = x_range if x_range else (0, w)
    cols: list[tuple[int, int, int]] = []
    for y in range(max(0, y0), min(h, y1)):
        for x in range(max(0, x0), min(w, x1)):
            r, g, b, a = im.getpixel((x, y))
            if alpha_min <= a <= alpha_max:
                cols.append((r, g, b))
    if not cols:
        g = (0.5, 0.5, 0.5)
        return (
            _scale_rgb(g, 0.45),
            _scale_rgb(g, 0.78),
            g,
            _scale_rgb(g, 1.15),
            (0.95, 0.95, 0.95),
        )

    uniq = sorted(set(cols), key=_luma255)
    # Count weighted percentiles for robust dominant tones
    cols.sort(key=_luma255)
    n = len(cols)
    outline = _rgb01(uniq[0])
    shadow = _rgb01(cols[int(n * 0.16)])
    mid = _rgb01(cols[int(n * 0.50)])
    light = _rgb01(cols[int(n * 0.80)])
    hi = _rgb01(uniq[-1])
    # Ensure specular highlight pops slightly above mid if sprite is flat
    if _luma255(uniq[-1]) < _luma255(cols[int(n * 0.50)]) + 16:
        hi = _lerp_rgb(light, (1.0, 1.0, 1.0), 0.35)
    return (outline, shadow, mid, light, hi)


def remap_queen_slime_image(im: Image.Image) -> Image.Image:
    """Apply vanilla GameShaders.Misc['QueenSlime'] palette remap to NPC_657 frame."""
    out = Image.new("RGBA", im.size, (0, 0, 0, 0))
    src = im.load()
    dst = out.load()
    for y in range(im.height):
        for x in range(im.width):
            r, g, b, a = src[x, y]
            if a < 32:
                continue
            mapped = QUEEN_SLIME_PALETTE.get((r, g, b))
            if mapped is None:
                if r > 155 and g < 80:
                    mapped = (120, 205, 250)  # bright cyan-ice crystal glint
                elif g >= r and g > 65:
                    mapped = (224, 140, 242)  # pink-lilac gel
                elif r > 90 and g > 50:
                    mapped = (176, 100, 224)  # magenta-violet gel
                elif r + g < 90:
                    mapped = (74, 44, 122)  # deep violet rim
                else:
                    mapped = (248, 198, 255)  # glossy lavender highlight
            dst[x, y] = (mapped[0], mapped[1], mapped[2], 255)
    return out


# ---------------------------------------------------------------------------
# Unified SlimeRig (extends CharacterRig with Translucent Gel + Opaque Parts)
# ---------------------------------------------------------------------------


class SlimePart(VoxelPart):
    """VoxelPart carrying gel translucency / material hints for Blender export."""

    def __init__(
        self,
        name: str,
        pivot: tuple[float, float, float] = (0.0, 0.0, 0.0),
        *,
        alpha: float = 1.0,
        roughness: float = 0.90,
        is_inner_core: bool = False,
        base_tint: tuple[float, float, float] | None = None,
    ):
        super().__init__(name, pivot)
        self.alpha = alpha
        self.roughness = roughness
        self.is_inner_core = is_inner_core
        self.base_tint = base_tint


class SlimeRig(CharacterRig):
    """Unified multi-material voxel rig for all Terraria slimes.

    Supports translucent single-shell backface-culled `SlimeGel` parts alongside
    crisp opaque `SlimeOpaque` accessories, crowns, spikes, wings, faces, and
    internal cores (Ninja, Golden Key, Crystal Star, Umbrella Handle).
    """

    def add_slime_part(
        self,
        name: str,
        pivot: tuple[float, float, float] = (0.0, 0.0, 0.0),
        *,
        alpha: float = 1.0,
        roughness: float = 0.90,
        is_inner_core: bool = False,
        base_tint: tuple[float, float, float] | None = None,
    ) -> SlimePart:
        p = SlimePart(
            name,
            pivot,
            alpha=alpha,
            roughness=roughness,
            is_inner_core=is_inner_core,
            base_tint=base_tint,
        )
        self.parts.append(p)
        return p

    def export_blender(
        self,
        out_dir: Path,
        *,
        voxel_size: float = VOXEL_SLIME,
        save_blend: bool = False,
        y_offset_m: float = 0.0,
        filename_stem: str | None = None,
    ) -> None:
        import bpy

        bpy.ops.wm.read_factory_settings(use_empty=True)

        mat_cache: dict[
            tuple[float, float, tuple[float, float, float] | None], object
        ] = {}

        def get_material(
            alpha: float,
            roughness: float,
            base_tint: tuple[float, float, float] | None,
        ):
            key = (round(alpha, 3), round(roughness, 3), base_tint)
            if key in mat_cache:
                return mat_cache[key]
            is_gel = alpha < 0.995
            mat_name = "SlimeGel" if is_gel else "SlimeOpaque"
            if key in mat_cache:
                return mat_cache[key]
            mat = bpy.data.materials.new(mat_name)
            if bpy.app.version < (5, 0, 0):
                mat.use_nodes = True
            mat.use_backface_culling = True
            nodes = mat.node_tree.nodes
            vc = nodes.new("ShaderNodeVertexColor")
            vc.layer_name = "Color"
            bsdf = nodes.get("Principled BSDF")
            if base_tint is not None:
                # Multiply vertex shading by base_tint so glTF baseColorFactor can be
                # overridden or animated at runtime while keeping static previews vibrant.
                mix = nodes.new("ShaderNodeMix")
                mix.data_type = "RGBA"
                mix.blend_type = "MULTIPLY"
                mix.inputs["Factor"].default_value = 1.0
                mix.inputs["B"].default_value = (
                    srgb_to_linear(base_tint[0]),
                    srgb_to_linear(base_tint[1]),
                    srgb_to_linear(base_tint[2]),
                    1.0,
                )
                mat.node_tree.links.new(vc.outputs[0], mix.inputs["A"])
                mat.node_tree.links.new(
                    mix.outputs["Result"], bsdf.inputs["Base Color"]
                )
            else:
                mat.node_tree.links.new(vc.outputs[0], bsdf.inputs["Base Color"])
            bsdf.inputs["Roughness"].default_value = roughness
            if "Specular IOR Level" in bsdf.inputs:
                bsdf.inputs["Specular IOR Level"].default_value = 0.0
            if is_gel:
                bsdf.inputs["Alpha"].default_value = alpha
                if hasattr(mat, "blend_method"):
                    mat.blend_method = "BLEND"
            mat_cache[key] = mat
            return mat

        # Separate AO domains:
        # - Opaque parts compute AO against opaque parts ONLY (so inner Ninja/Key/Crystal
        #   inside translucent gel stay bright & crisp instead of blacked out by gel AO!).
        # - Gel parts compute AO against gel parts (subtle gel bevel AO) plus exterior opaque parts.
        opaque_occupied: set[tuple[int, int, int]] = set()
        exterior_opaque: set[tuple[int, int, int]] = set()
        gel_occupied: set[tuple[int, int, int]] = set()
        for part in self.parts:
            alpha = getattr(part, "alpha", 1.0)
            is_inner = getattr(part, "is_inner_core", False)
            if alpha < 0.995:
                gel_occupied.update(part.cells.keys())
            else:
                opaque_occupied.update(part.cells.keys())
                if not is_inner:
                    exterior_opaque.update(part.cells.keys())

        face_shade = {
            (0, 1, 0): 1.05,  # +Y top
            (0, -1, 0): 0.80,  # -Y bottom
            (0, 0, 1): 1.02,  # +Z front
            (0, 0, -1): 0.91,  # -Z back
            (1, 0, 0): 0.95,  # +X side
            (-1, 0, 0): 0.95,  # -X side
        }
        ao_opaque = (1.0, 0.91, 0.83, 0.74)
        ao_gel = (1.0, 0.95, 0.90, 0.86)  # Softer AO on glossy translucent gel!

        face_dirs = (
            ((1, 0, 0), (0, 1, 0), (0, 0, 1)),
            ((-1, 0, 0), (0, 0, 1), (0, 1, 0)),
            ((0, 1, 0), (0, 0, 1), (1, 0, 0)),
            ((0, -1, 0), (1, 0, 0), (0, 0, 1)),
            ((0, 0, 1), (1, 0, 0), (0, 1, 0)),
            ((0, 0, -1), (0, 1, 0), (1, 0, 0)),
        )

        # Emit opaque parts FIRST, then translucent gel parts so draw order is deterministic
        ordered_parts = sorted(
            self.parts, key=lambda p: 1 if getattr(p, "alpha", 1.0) < 0.995 else 0
        )

        for part in ordered_parts:
            if not part.cells:
                continue
            alpha = getattr(part, "alpha", 1.0)
            roughness = getattr(part, "roughness", 0.90)
            base_tint = getattr(part, "base_tint", None)
            is_gel = alpha < 0.995
            ao_domain = (gel_occupied | exterior_opaque) if is_gel else opaque_occupied
            ao_table = ao_gel if is_gel else ao_opaque
            mat = get_material(alpha, roughness, base_tint)

            verts: list[tuple[float, float, float]] = []
            faces: list[tuple[int, int, int, int]] = []
            paint: list[tuple[float, float, float, float]] = []
            px, py, pz = part.pivot
            local_cells = part.cells

            for (cx, cy, cz), (rgb, bright) in local_cells.items():
                for n, u, v in face_dirs:
                    nx, ny, nz = n
                    nb = (cx + nx, cy + ny, cz + nz)
                    if nb in local_cells:
                        continue
                    # Do not emit hidden gel faces flush against solid exterior accessories
                    if is_gel and nb in exterior_opaque:
                        continue

                    f_mul = 1.0 if bright else face_shade[n]
                    ux, uy, uz = u
                    vx, vy, vz = v
                    start = len(verts)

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
                            s1 = (
                                nb[0] + su * ux,
                                nb[1] + su * uy,
                                nb[2] + su * uz,
                            ) in ao_domain
                            s2 = (
                                nb[0] + sv * vx,
                                nb[1] + sv * vy,
                                nb[2] + sv * vz,
                            ) in ao_domain
                            sc = (
                                nb[0] + su * ux + sv * vx,
                                nb[1] + su * uy + sv * vy,
                                nb[2] + su * uz + sv * vz,
                            ) in ao_domain
                            occ = 3 if (s1 and s2) else (int(s1) + int(s2) + int(sc))
                            corner_aos.append(ao_table[occ])

                    if corner_aos[0] + corner_aos[2] > corner_aos[1] + corner_aos[3]:
                        faces.append((start, start + 1, start + 2, start + 3))
                        order = (0, 1, 2, 3)
                    else:
                        faces.append((start + 1, start + 2, start + 3, start))
                        order = (1, 2, 3, 0)

                    for idx in order:
                        mul = f_mul * corner_aos[idx]
                        paint.append(
                            (
                                srgb_to_linear(rgb[0] * mul),
                                srgb_to_linear(rgb[1] * mul),
                                srgb_to_linear(rgb[2] * mul),
                                1.0,
                            )
                        )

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
            # Bottom of y=0 voxel rests cleanly at y_offset_m (in Blender Z = Godot Y)
            obj.location = (
                px * voxel_size,
                -pz * voxel_size,
                (py + 0.5) * voxel_size + y_offset_m,
            )

        out_dir.mkdir(parents=True, exist_ok=True)
        stem = filename_stem or self.name
        bpy.context.preferences.filepaths.save_version = 0
        if save_blend:
            bpy.ops.wm.save_as_mainfile(filepath=str(out_dir / f"{stem}.blend"))
        bpy.ops.export_scene.gltf(
            filepath=str(out_dir / f"{stem}.glb"), export_format="GLB"
        )


# ---------------------------------------------------------------------------
# Core Unified Dome Silhouette & Shading Engine
# ---------------------------------------------------------------------------

# Iconic vanilla NPC_1 16x11 slime logical row radii (y=0 bottom .. y=10 top)
CLASSIC_16X11_RADII: tuple[float, ...] = (
    5.6,  # y=0: flat grounded base (12 logical px wide)
    6.7,  # y=1: 14 px
    7.6,  # y=2: 16 px plump cheeks
    7.8,  # y=3: 16 px
    7.8,  # y=4: 16 px
    7.6,  # y=5: 16 px
    7.0,  # y=6: 14 px
    6.6,  # y=7: 14 px
    5.7,  # y=8: 12 px
    4.6,  # y=9: 10 px
    2.8,  # y=10: 6 px soft rounded top
)

# Iconic vanilla 22x15 large slime (Mother/Dungeon/Corrupt/Crimslime/Umbrella)
LARGE_22X15_RADII: tuple[float, ...] = (
    7.8,
    9.4,
    10.3,
    10.8,
    11.0,
    11.0,
    10.7,
    10.3,
    9.7,
    8.9,
    8.0,
    6.9,
    5.7,
    4.2,
    2.4,
)


def measure_dome_radii(
    im: Image.Image,
    *,
    alpha_min: int = 20,
    alpha_max: int = 255,
    y_slice: tuple[int, int] | None = None,
) -> list[float]:
    """Measure exact per-row dome radii (bottom-to-top) directly from a vanilla slime sprite."""
    w, h = im.size
    y0, y1 = y_slice if y_slice else (0, h)
    radii: list[float] = []
    for sy in range(min(h, y1) - 1, max(0, y0) - 1, -1):
        xs = [x for x in range(w) if alpha_min <= im.getpixel((x, sy))[3] <= alpha_max]
        if not xs:
            continue
        span = xs[-1] - xs[0] + 1
        radii.append(max(1.2, span * 0.5 - 0.15))
    return radii


def build_smooth_gel_dome(
    part: SlimePart,
    radii: list[float] | tuple[float, ...],
    ramp: tuple[
        tuple[float, float, float],
        tuple[float, float, float],
        tuple[float, float, float],
        tuple[float, float, float],
        tuple[float, float, float],
    ],
    *,
    y_start: int = 0,
    specular_dir: tuple[float, float, float] = (0.46, 0.56, 0.68),
    specular_bright: bool = True,
    hollow_interior: bool = False,
    shell_thickness: int = 2,
    outline_skirt: bool = True,
) -> None:
    """Populate a perfectly symmetric 360-degree Terraria gel dome with localized 3D highlight.

    No vertical seams, no concentric bullseye rings, and crisp grounded base shading.
    Note: keeping `hollow_interior=False` (solid voxel volume) ensures ONLY the single
    exterior dome shell emits triangles (zero inner-wall double-blending over internal
    opaque cores like King Slime's Ninja, Queen Slime's Crystal Core, or Dungeon Key!).
    """
    c_out, c_shad, c_mid, c_light, c_hi = ramp
    h = len(radii)
    max_r = max(radii) if radii else 6.0
    sdx, sdy, sdz = specular_dir
    sd_len = math.sqrt(sdx * sdx + sdy * sdy + sdz * sdz) or 1.0
    sdx, sdy, sdz = sdx / sd_len, sdy / sd_len, sdz / sd_len
    cy_mid = (h - 1) * 0.42

    for dy, rad in enumerate(radii):
        y = y_start + dy
        r_int = math.ceil(rad)
        inner_cut = (
            max(0.0, rad - shell_thickness)
            if hollow_interior and 1 <= dy <= h - 3
            else -1.0
        )
        for x in range(-r_int, r_int + 1):
            for z in range(-r_int, r_int + 1):
                d = math.hypot(x, z)
                if d > rad + 0.05:
                    continue
                if inner_cut > 0.0 and d < inner_cut:
                    continue

                # Approximate outward dome normal for clean 3D gel shading
                nx = x / max(1.0, max_r)
                nz = z / max(1.0, max_r)
                ny = (dy - cy_mid) / max(1.0, h * 0.62)
                nlen = math.sqrt(nx * nx + ny * ny + nz * nz) or 1.0
                nx, ny, nz = nx / nlen, ny / nlen, nz / nlen

                spec_dot = nx * sdx + ny * sdy + nz * sdz
                is_hi = False
                if outline_skirt and dy == 0 and d >= rad - 1.35:
                    col = c_out
                elif outline_skirt and dy == 1 and d >= rad - 0.85:
                    col = _lerp_rgb(c_out, c_shad, 0.55)
                elif spec_dot >= 0.945 and dy >= h * 0.46:
                    # Crisp compact Terraria gel glint crescent (upper front-right shoulder)
                    col = c_hi
                    is_hi = specular_bright
                elif spec_dot >= 0.885 and dy >= h * 0.38:
                    col = c_light
                else:
                    # Smooth Terraria vertical + directional gel shading
                    shade_t = ny * 0.72 + nz * 0.16 + nx * 0.08
                    if shade_t >= 0.42:
                        col = c_light
                    elif shade_t >= -0.22:
                        col = c_mid
                    else:
                        col = c_shad
                part.put(x, y, z, col, bright=is_hi)


def build_textured_gel_dome(
    part: SlimePart,
    im: Image.Image,
    radii: list[float] | tuple[float, ...],
    *,
    y_start: int = 0,
    y_img_bottom: int | None = None,
    alpha_min: int = 20,
    emissive_thresh: float = 0.0,
    dark_outline_thresh: int = 75,
) -> None:
    """Build a 360-degree patterned slime dome (Ice, Sand, Corrupt, Crimslime, Golden, Crystal)
    wrapping interior sprite pixel texture seamlessly around the dome without border bleeding."""
    w, h_im = im.size
    yb = (h_im - 1) if y_img_bottom is None else y_img_bottom
    h = len(radii)
    ramp = extract_gel_ramp(im, alpha_min=alpha_min)
    c_out = ramp[0]

    for dy, rad in enumerate(radii):
        y = y_start + dy
        sy = max(0, min(h_im - 1, yb - dy))
        row_px = [im.getpixel((x, sy)) for x in range(w)]
        xs = [x for x in range(w) if row_px[x][3] >= alpha_min]
        # Strip 1-pixel outer border on left/right so dark 2D outline never smears across 3D sides!
        if len(xs) >= 5:
            inner_xs = xs[1:-1]
        elif xs:
            inner_xs = xs
        else:
            inner_xs = [w // 2]
        inner_rgb = [_rgb01(row_px[x][:3]) for x in inner_xs]
        # Replace any dark-outline specks in interior lookup with median interior tone
        non_dark = [
            row_px[x][:3]
            for x in inner_xs
            if (row_px[x][0] + row_px[x][1] + row_px[x][2]) >= dark_outline_thresh
        ]
        fallback = _rgb01(non_dark[len(non_dark) // 2]) if non_dark else ramp[2]
        clean_row = [
            _rgb01(row_px[x][:3])
            if (row_px[x][0] + row_px[x][1] + row_px[x][2]) >= dark_outline_thresh
            else fallback
            for x in inner_xs
        ]
        m = len(clean_row)
        r_int = math.ceil(rad)
        for x in range(-r_int, r_int + 1):
            for z in range(-r_int, r_int + 1):
                d = math.hypot(x, z)
                if d > rad + 0.05:
                    continue
                if dy == 0 and d >= rad - 1.35:
                    part.put(x, y, z, c_out)
                    continue
                # Seamless mirrored azimuthal wrap around 360 degrees (front & back symmetric!)
                ang = math.atan2(x, z)  # -pi .. +pi
                # Map [-pi..pi] smoothly onto [0..1..0] triangle wave -> zero seam at z=-r!
                u = abs(ang) / math.pi
                # Two gentle mirrors around circumference preserve pixel scale without stretching
                u2 = (u * 2.0) % 2.0
                if u2 > 1.0:
                    u2 = 2.0 - u2
                idx = min(m - 1, max(0, round(u2 * (m - 1))))
                col = clean_row[idx] if inner_rgb else fallback
                lum = 0.299 * col[0] + 0.587 * col[1] + 0.114 * col[2]
                bright = emissive_thresh > 0.0 and lum >= emissive_thresh
                part.put(x, y, z, col, bright=bright)


def build_iridescent_gel_dome(
    part: SlimePart,
    radii: list[float] | tuple[float, ...],
    *,
    y_start: int = 0,
    style: Literal["shimmer", "diva"] = "shimmer",
) -> None:
    """Build vanilla GameShaders.Misc['RainbowTownSlime'] pearlescent pastel dome
    for Shimmer Slime (NPC 676) and Diva Town Slime (NPC 681)."""
    h = len(radii)
    max_r = max(radii) if radii else 7.8
    # Soft pastel pearlescent stops matching Terraria's RainbowTownSlime shimmer shader
    stops = (
        (0.68, 0.44, 0.98),  # luminous lavender
        (0.42, 0.80, 0.99),  # sky aqua
        (0.46, 0.92, 0.78),  # pastel mint
        (0.99, 0.80, 0.52),  # pearlescent peach-gold
        (0.98, 0.52, 0.84),  # cotton-candy pink
    )
    sdx, sdy, sdz = 0.46, 0.56, 0.68
    sd_len = math.sqrt(sdx * sdx + sdy * sdy + sdz * sdz)
    sdx, sdy, sdz = sdx / sd_len, sdy / sd_len, sdz / sd_len
    cy_mid = (h - 1) * 0.42

    for dy, rad in enumerate(radii):
        y = y_start + dy
        r_int = math.ceil(rad)
        for x in range(-r_int, r_int + 1):
            for z in range(-r_int, r_int + 1):
                d = math.hypot(x, z)
                if d > rad + 0.05:
                    continue
                nx = x / max(1.0, max_r)
                nz = z / max(1.0, max_r)
                ny = (dy - cy_mid) / max(1.0, h * 0.62)
                nlen = math.sqrt(nx * nx + ny * ny + nz * nz) or 1.0
                nx, ny, nz = nx / nlen, ny / nlen, nz / nlen

                # Gentle diagonal pearlescent sweep across the dome
                phase = (
                    (dy / max(1.0, h)) * 0.78
                    + (x / max(1.0, max_r)) * 0.24
                    + (z / max(1.0, max_r)) * 0.16
                    + (0.18 if style == "diva" else 0.0)
                ) % 1.0
                pos = phase * len(stops)
                i0 = int(pos) % len(stops)
                i1 = (i0 + 1) % len(stops)
                base = _lerp_rgb(stops[i0], stops[i1], pos - int(pos))

                spec_dot = nx * sdx + ny * sdy + nz * sdz
                if dy == 0 and d >= rad - 1.35:
                    col = _scale_rgb(base, 0.50)
                    bright = False
                elif spec_dot >= 0.945 and dy >= h * 0.46:
                    col = (0.98, 0.98, 1.0)
                    bright = True
                elif spec_dot >= 0.885 and dy >= h * 0.38:
                    col = _lerp_rgb(base, (1.0, 1.0, 1.0), 0.32)
                    bright = False
                else:
                    mul = 1.02 if ny > 0.35 else (0.84 if ny < -0.22 else 0.94)
                    col = _scale_rgb(base, mul)
                    bright = False
                part.put(x, y, z, col, bright=bright)


def _sculpt_sprite_slab(
    part: SlimePart,
    im: Image.Image,
    *,
    center_x: int = 0,
    base_y: int = 0,
    center_z: int = 0,
    half_z: int = 1,
    alpha_thresh: int = 128,
    back_tint: float = 0.88,
    bright_luma: float = 256.0,
) -> None:
    """Sculpt a 2D pixel-art sprite (like Ninja, Golden Key, Crystal Core) into a plump 3D relief."""
    w, h = im.size
    cx = w // 2
    for sy in range(h):
        wy = base_y + (h - 1 - sy)
        row = [im.getpixel((x, sy)) for x in range(w)]
        xs = [x for x in range(w) if row[x][3] >= alpha_thresh]
        if not xs:
            continue
        a, b = xs[0], xs[-1]
        span = b - a + 1
        rcx = (a + b) * 0.5
        for x in xs:
            r, g, b_c, _ = row[x]
            wx = center_x + (x - cx)
            nx = (x - rcx) / max(1.0, span * 0.5)
            hz = max(0, round(math.sqrt(max(0.0, 1.0 - nx * nx * 0.85)) * half_z))
            col = _rgb01((r, g, b_c))
            glow = _luma255((r, g, b_c)) >= bright_luma
            for dz in range(-hz, hz + 1):
                c = col if dz >= 0 else _scale_rgb(col, back_tint)
                part.put(wx, wy, center_z + dz, c, bright=glow)


def _sculpt_3d_crown_ring(
    part: SlimePart,
    im: Image.Image,
    *,
    base_y: int,
    ring_radius: float,
    thickness: float = 2.2,
    bright_gems: bool = True,
) -> None:
    """Wrap a vanilla crown sprite (`Extra_39` King Crown or `Extra_177` Queen Tiara)
    cleanly around a true 3D hollow circular crown ring sitting atop the boss dome."""
    w, h = im.size
    cx = (w - 1) * 0.5
    r_outer = ring_radius
    r_inner = max(1.5, ring_radius - thickness)
    r_ceil = math.ceil(r_outer) + 1

    # Wrap front half of crown across [-pi/2..+pi/2] and mirror symmetrically across back!
    for dy in range(h):
        sy = h - 1 - dy
        row = [im.getpixel((x, sy)) for x in range(w)]
        for x in range(-r_ceil, r_ceil + 1):
            for z in range(-r_ceil, r_ceil + 1):
                r = math.hypot(x, z)
                if not (r_inner <= r <= r_outer + 0.15):
                    continue
                # Fold Z symmetrically so front (+Z) and back (-Z) both display the jeweled crown face
                ang = math.atan2(x, abs(z))  # -pi/2 .. +pi/2
                u = (ang / (math.pi * 0.5)) * 0.5 + 0.5  # 0 .. 1
                sx = max(0, min(w - 1, round(u * (w - 1))))
                px = row[sx]
                if px[3] < 128:
                    continue
                rgb = _rgb01(px[:3])
                # Slight gold/silver depth darkening on inner wall of crown ring
                is_inner = r < (r_inner + 0.85)
                if is_inner:
                    rgb = _scale_rgb(rgb, 0.78)
                # Jewels (saturated ruby/amethyst/emerald/sapphire highlights) gleam brightly
                mx, mn = max(px[:3]), min(px[:3])
                is_gem = bright_gems and not is_inner and (mx - mn) >= 95 and mx >= 150
                part.put(x, base_y + dy, z, rgb, bright=is_gem)


def _add_radial_spikes(
    part: SlimePart,
    dome_radii: list[float] | tuple[float, ...],
    spike_ramp: tuple[tuple[float, float, float], ...],
    *,
    upper_count: int = 5,
    lower_count: int = 4,
    upper_len: float = 5.4,
    lower_len: float = 4.2,
    base_radius: float = 1.65,
    upper_elev_deg: float = 54.0,
    lower_elev_deg: float = 20.0,
    bright_tips: bool = False,
    tip_outline: bool = False,
) -> None:
    """Sculpt discrete tapered 3D conical spikes/thorns/crystals radiating from a slime dome."""
    h = len(dome_radii)
    c_dark, c_mid, c_hi = spike_ramp[0], spike_ramp[1], spike_ramp[2]

    def place_spike(
        az_rad: float, elev_deg: float, length: float, b_rad: float
    ) -> None:
        elev = math.radians(elev_deg)
        dx_d = math.sin(az_rad) * math.cos(elev)
        dz_d = math.cos(az_rad) * math.cos(elev)
        dy_d = math.sin(elev)

        # Anchor root slightly inside dome surface at matching height
        y_anchor = max(2.5, min(h - 2.0, (h * 0.40) + dy_d * (h * 0.42)))
        r_surf = dome_radii[min(h - 1, max(0, round(y_anchor)))]
        ox = math.sin(az_rad) * (r_surf * 0.72)
        oz = math.cos(az_rad) * (r_surf * 0.72)
        oy = y_anchor

        # Construct orthonormal tangent basis around spike axis
        up_ref = (0.0, 1.0, 0.0) if abs(dy_d) < 0.92 else (1.0, 0.0, 0.0)
        tx = dy_d * up_ref[2] - dz_d * up_ref[1]
        ty = dz_d * up_ref[0] - dx_d * up_ref[2]
        tz = dx_d * up_ref[1] - dy_d * up_ref[0]
        tlen = math.sqrt(tx * tx + ty * ty + tz * tz) or 1.0
        tx, ty, tz = tx / tlen, ty / tlen, tz / tlen
        bx = dy_d * tz - dz_d * ty
        by = dz_d * tx - dx_d * tz
        bz = dx_d * ty - dy_d * tx

        steps = max(6, round(length * 2.5))
        for s in range(steps + 1):
            frac = s / float(steps)
            dist = frac * length
            rad_here = max(0.35, b_rad * (1.0 - frac * 0.88))
            cx = ox + dx_d * dist
            cy = oy + dy_d * dist
            cz = oz + dz_d * dist
            ri = math.ceil(rad_here)
            for u in range(-ri, ri + 1):
                for v in range(-ri, ri + 1):
                    if math.hypot(u, v) > rad_here + 0.12:
                        continue
                    px = round(cx + tx * u + bx * v)
                    py = round(cy + ty * u + by * v)
                    pz = round(cz + tz * u + bz * v)
                    if py < 1:
                        continue
                    if frac >= 0.72:
                        col = c_dark if tip_outline and frac > 0.90 else c_hi
                        glow = bright_tips and not (tip_outline and frac > 0.90)
                    elif frac >= 0.30:
                        col = c_hi if (u + v) > 0 else c_mid
                        glow = False
                    else:
                        col = c_dark
                        glow = False
                    part.put(px, py, pz, col, bright=glow)

    # Offset azimuths so front silhouette ALWAYS clearly shows symmetric upper & side spikes!
    for i in range(upper_count):
        az = (i + 0.5) * (math.tau / upper_count)
        place_spike(az, upper_elev_deg, upper_len, base_radius)
    for i in range(lower_count):
        az = (i + 0.25) * (math.tau / lower_count) + math.pi * 0.25
        place_spike(az, lower_elev_deg, lower_len, base_radius * 0.92)


def _sculpt_wings_from_sprite(
    rig: SlimeRig,
    npc_id: int,
    *,
    frame: int = 2,
    pivot_x: int = 5,
    pivot_y: int = 9,
    pivot_z: int = -3,
) -> None:
    """Extract authentic open wing artwork from Frame 2 of Slimer (121) or Heavenly Slime (660)
    and build articulated mirrored 3D `WingL` & `WingR` parts for EnemyModel3D flapping."""
    im = load_vanilla_frame(f"NPC_{npc_id}.png", rows=4, row_idx=frame, step=2)
    w, h = im.size
    # In frame 2 (wide open wings), the slime body sits left-center while the full wing extends
    # to the right side of the sprite! Extract the right wing pixels (x >= body_right_edge).
    # Body center is near the left-most solid circle; find rightmost wing span.
    body_cx = round(w * 0.34)
    wing_x0 = round(w * 0.44)
    wing_r = SlimePart(
        "WingR", (float(pivot_x), float(pivot_y), float(pivot_z)), alpha=1.0
    )
    wing_pts: list[tuple[int, int, tuple[float, float, float]]] = []
    for sy in range(h):
        for sx in range(wing_x0, w):
            r, g, b, a = im.getpixel((sx, sy))
            if a > 128:
                wing_pts.append(
                    (sx - wing_x0, (h - 1 - sy) - round(h * 0.45), _rgb01((r, g, b)))
                )
    if not wing_pts:
        # Fallback clean bat/angel wing
        for dx in range(10):
            for dy in range(-3, 5):
                wing_pts.append((dx, dy, (0.85, 0.85, 0.92)))

    max_dx = max((p[0] for p in wing_pts), default=8)
    for dx, dy, col in wing_pts:
        t = dx / max(1.0, float(max_dx))
        wx = pivot_x + dx
        wy = pivot_y + dy + round(t * 2.5)
        wz = pivot_z - round(t * 3.5)
        wing_r.put(wx, wy, wz, col)
        # Subtle 2-voxel root thickness tapering to crisp 1-voxel outer feather/membrane edge
        if t < 0.42:
            wing_r.put(wx, wy, wz - 1, _scale_rgb(col, 0.90))

    # Bridge root cleanly into shoulder pivot
    wing_r.put(pivot_x, pivot_y, pivot_z, _scale_rgb(wing_pts[0][2], 0.85))
    rig.add_mirrored_pair("Wing", wing_r)


def _stamp_front_face(
    face: SlimePart,
    dome_radii: list[float] | tuple[float, ...],
    features: list[tuple[int, int, tuple[float, float, float], int, bool]],
    *,
    y_start: int = 0,
) -> None:
    """Stamp crisp front-only (+Z) facial features (eyes, blush, smile, glasses) cleanly
    onto the curved front surface of the dome so faces NEVER smear onto sides or back.

    Each feature tuple is (x, dy, rgb01, z_proud, bright):
      - z_proud=0 embeds flush with the dome surface (and removes overlapping gel voxel)
      - z_proud=1 raises 1 voxel proud in front for 3D glasses/mustache/nose relief.
    """
    h = len(dome_radii)
    for x, dy, rgb, z_proud, bright in features:
        if not (0 <= dy < h):
            continue
        rad = dome_radii[dy]
        rem = rad * rad - x * x
        if rem < 0.0:
            z_surf = 0
        else:
            z_surf = round(math.sqrt(rem))
        face.put(x, y_start + dy, z_surf + z_proud, rgb, bright=bright)


def _clear_overlap(gel: SlimePart, opaque: SlimePart) -> None:
    """Remove gel voxels coincident with exterior opaque voxels to prevent any z-fighting."""
    for coord in opaque.cells:
        gel.cells.pop(coord, None)


# ---------------------------------------------------------------------------
# Individual Unified Slime Builders (Covering ALL 41 Slimes)
# ---------------------------------------------------------------------------


def _build_base_slime() -> tuple[SlimeRig, float, float]:
    """NPC_1 classic base slime (`resources/model/slime.glb`) used by Green/Blue/Pinky/Purple/Red/Yellow/Black.

    Built with normalized bright-neutral grayscale vertex shading derived directly from `NPC_1.png`
    so runtime `ApplySlimeTint()` multiplies exact vanilla colors cleanly without muddying highlights.
    """
    im = load_vanilla_frame("NPC_1.png", rows=2, row_idx=0, step=2)
    radii = measure_dome_radii(im)
    # Normalize NPC_1 grayscale ramp (vanilla pixels 50..190) up to full dynamic range (0.34..1.00)
    # so StandardMaterial3D AlbedoColor tinting stays vibrant while preserving exact pixel-art shading!
    ramp = (
        (0.36, 0.36, 0.38),  # grounded dark base outline
        (0.70, 0.70, 0.73),  # lower shadow
        (0.86, 0.86, 0.88),  # body mid
        (0.95, 0.95, 0.97),  # upper dome lit
        (1.00, 1.00, 1.00),  # crisp top-right gel highlight
    )
    rig = SlimeRig("slime")
    gel = rig.add_slime_part("SlimeBody", alpha=0.82, roughness=0.24)
    build_smooth_gel_dome(gel, radii, ramp, specular_bright=True)
    return rig, VOXEL_SLIME, -0.400


def _build_king_slime() -> tuple[SlimeRig, float, float]:
    """NPC_50 King Slime Boss (`resources/model/king_slime.glb`):
    54x36 translucent sapphire-blue voxel gel dome + 3D pixel-art Ninja inside + 3D Extra_39 gold crown."""
    im = load_vanilla_frame("NPC_50.png", rows=6, row_idx=0, step=3)
    radii = measure_dome_radii(im)
    # Rich authentic sapphire-blue gel ramp from NPC_50.png
    ramp = (
        _rgb01((26, 48, 112)),
        _rgb01((42, 92, 206)),
        _rgb01((58, 124, 248)),
        _rgb01((98, 168, 255)),
        _rgb01((206, 238, 255)),
    )

    rig = SlimeRig("king_slime")
    # 1. Inner 3D Voxel Ninja floating clearly inside the translucent blue gel (`Ninja.png`)
    # Scale logical 15x22 ninja up cleanly to 20x28 voxels so the ninja reads unmistakably!
    ninja_raw = load_vanilla_frame("Ninja.png", step=2)
    ninja_im = ninja_raw.resize((19, 26), Image.Resampling.NEAREST)
    ninja = rig.add_slime_part(
        "InnerNinja", alpha=1.0, roughness=0.85, is_inner_core=True
    )
    _sculpt_sprite_slab(
        ninja,
        ninja_im,
        center_x=0,
        base_y=5,
        center_z=0,
        half_z=4,
        back_tint=0.86,
        bright_luma=210.0,
    )

    # 2. Solid-grid single-shell translucent Sapphire Gel Dome (alpha=0.66 -> rich sapphire gel
    # outdoors while clearly revealing the lit 3D Ninja floating inside!)
    gel = rig.add_slime_part("KingSlimeBody", alpha=0.66, roughness=0.22)
    build_smooth_gel_dome(
        gel,
        radii,
        ramp,
        hollow_interior=False,
        specular_bright=True,
    )

    # 3. Authentic 3D Circular Jeweled Gold Crown from `Extra_39.png` sitting atop the dome!
    crown_raw = load_vanilla_frame("Extra_39.png", step=2)  # exact 2x2 logical 41x28
    crown_im = crown_raw.resize((28, 19), Image.Resampling.NEAREST)
    crown = rig.add_slime_part("KingCrown", alpha=1.0, roughness=0.32)
    dome_top = len(radii)
    _sculpt_3d_crown_ring(
        crown,
        crown_im,
        base_y=dome_top - 4,
        ring_radius=11.0,
        thickness=2.4,
        bright_gems=True,
    )
    _clear_overlap(gel, crown)

    vox = round(3.84 / max(1, im.width), 4)
    return rig, vox, -1.300


def _build_queen_slime() -> tuple[SlimeRig, float, float]:
    """NPC_657 Queen Slime Boss (`src/entities/bosses/models/QueenSlime.scn`):
    Unified boss dome matching King Slime + glowing 3D `Extra_186` Crystal Core inside
    + authentic 3D `Extra_177` Silver/Amethyst Tiara Crown on top!"""
    raw_im = load_vanilla_frame(
        "NPC_657.png",
        cols=2,
        rows=16,
        col_idx=0,
        row_idx=0,
        step=3,
        unpremultiply=False,
    )
    im = remap_queen_slime_image(raw_im)
    radii = measure_dome_radii(im)
    ramp = (
        _rgb01((78, 36, 128)),  # deep royal violet rim
        _rgb01((154, 72, 218)),  # rich orchid-violet shadow
        _rgb01((212, 108, 238)),  # iconic Hallowed pink-lilac gel
        _rgb01((242, 166, 250)),  # luminous pastel pink upper dome
        _rgb01((176, 234, 255)),  # icy cyan-white crystalline specular glint!
    )

    rig = SlimeRig("QueenSlime")
    # 1. Glowing 3D Crystal Star Core (`Extra_186.png`) floating dead-center inside gel!
    gem_raw = load_vanilla_frame("Extra_186.png", step=2)  # exact 2x2 logical 17x22
    gem_im = gem_raw.resize((21, 26), Image.Resampling.NEAREST)
    gem = rig.add_slime_part(
        "CrystalCore", alpha=1.0, roughness=0.28, is_inner_core=True
    )
    _sculpt_sprite_slab(
        gem,
        gem_im,
        center_x=0,
        base_y=5,
        center_z=0,
        half_z=4,
        back_tint=0.94,
        bright_luma=110.0,
    )
    # Orthogonal cross-facets in Z so the crystal star sparkles from side angles too!
    w_g, h_g = gem_im.size
    cx_g = w_g // 2
    for sy in range(h_g):
        wy = 5 + (h_g - 1 - sy)
        for sx in range(w_g):
            r, g, b, a = gem_im.getpixel((sx, sy))
            if a < 128:
                continue
            dz = sx - cx_g
            col = _rgb01((r, g, b))
            glow = _luma255((r, g, b)) >= 110.0
            for dx in (-1, 0, 1):
                gem.put(dx, wy, dz, col, bright=glow)

    # 2. Single-shell Translucent Hallowed Pink-Lilac Crystal Gel Dome (alpha=0.68 so CrystalCore gleams!)
    gel = rig.add_slime_part("QueenSlimeBody", alpha=0.68, roughness=0.22)
    build_smooth_gel_dome(
        gel,
        radii,
        ramp,
        hollow_interior=False,
        specular_bright=True,
    )

    # 3. Authentic 3D Circular Silver & Amethyst Tiara from `Extra_177.png`!
    # Sample at exact 2x2 logical resolution (41x28), lift dark charcoal outlines slightly
    # to lustrous silver-slate, and keep the gleaming purple amethyst & sapphire gems bright!
    crown_raw = load_vanilla_frame("Extra_177.png", step=2)
    # Brighten dark interior arch pixels gently while preserving silver & gem hues
    crown_im = crown_raw.resize((28, 19), Image.Resampling.NEAREST)
    cpx = crown_im.load()
    for cy_p in range(crown_im.height):
        for cx_p in range(crown_im.width):
            r, g, b, a = cpx[cx_p, cy_p]
            if a < 128:
                continue
            # Preserve saturated purple/blue gems; lift dark metallic outline into silver-pewter
            if max(r, g, b) - min(r, g, b) < 35 and (r + g + b) < 210:
                cpx[cx_p, cy_p] = (
                    min(235, round(r * 1.65 + 58)),
                    min(240, round(g * 1.65 + 62)),
                    min(248, round(b * 1.70 + 68)),
                    a,
                )
    crown = rig.add_slime_part("QueenCrown", alpha=1.0, roughness=0.28)
    dome_top = len(radii)
    _sculpt_3d_crown_ring(
        crown,
        crown_im,
        base_y=dome_top - 4,
        ring_radius=11.0,
        thickness=2.4,
        bright_gems=True,
    )
    _clear_overlap(gel, crown)

    vox = round(3.84 / max(1, im.width), 4)
    return rig, vox, -1.300


def _build_pure_dome_enemy(
    name: str,
    npc_id: int,
    *,
    rows: int = 2,
    scale_mult: float = 1.0,
    alpha: float = 0.80,
    mode: Literal[
        "smooth", "textured", "mother_dark", "lava", "rainbow", "shimmer"
    ] = "smooth",
    emissive_thresh: float = 0.0,
) -> tuple[SlimeRig, float, float]:
    im = load_vanilla_frame(f"NPC_{npc_id}.png", rows=rows, row_idx=0, step=2)
    radii = measure_dome_radii(im)
    rig = SlimeRig(name)

    if mode == "mother_dark":
        # Vanilla NPC_16 Mother Slime: color=(0,0,0,50), alpha=120 -> translucent charcoal-black gel!
        ramp = (
            (0.11, 0.11, 0.13),
            (0.20, 0.20, 0.24),
            (0.29, 0.29, 0.34),
            (0.42, 0.42, 0.48),
            (0.68, 0.68, 0.74),
        )
        gel = rig.add_slime_part("GelBody", alpha=0.84, roughness=0.24)
        build_smooth_gel_dome(gel, radii, ramp)
    elif mode == "lava":
        # Vanilla NPC_59 Lava Slime: glowing molten yellow-orange core inside dark scorched red gel!
        core = rig.add_slime_part(
            "MoltenCore", alpha=1.0, roughness=0.4, is_inner_core=True
        )
        for y in range(2, 8):
            r_c = 4.2 if 3 <= y <= 6 else 2.8
            ri = math.ceil(r_c)
            for x in range(-ri, ri + 1):
                for z in range(-ri, ri + 1):
                    if math.hypot(x, z) <= r_c:
                        c = (1.0, 0.82, 0.12) if y >= 5 else (1.0, 0.46, 0.06)
                        core.put(x, y, z, c, bright=True)
        ramp = (
            _rgb01((72, 10, 4)),
            _rgb01((168, 22, 6)),
            _rgb01((232, 62, 6)),
            _rgb01((255, 136, 12)),
            _rgb01((255, 212, 48)),
        )
        gel = rig.add_slime_part("GelBody", alpha=0.78, roughness=0.24)
        build_smooth_gel_dome(
            gel, radii, ramp, hollow_interior=False, specular_bright=True
        )
    elif mode == "rainbow":
        # Vanilla NPC_244 Rainbow Slime: luminous neutral grayscale vertex shading + vivid initial prism tint;
        # Enemy.cs cycles the SlimeGel material AlbedoColor smoothly through Main.DiscoRGB at runtime!
        ramp = (
            (0.38, 0.38, 0.40),
            (0.72, 0.72, 0.74),
            (0.88, 0.88, 0.90),
            (0.96, 0.96, 0.98),
            (1.00, 1.00, 1.00),
        )
        gel = rig.add_slime_part(
            "GelBody",
            alpha=0.84,
            roughness=0.22,
            base_tint=(0.94, 0.48, 0.98),
        )
        build_smooth_gel_dome(gel, radii, ramp, specular_bright=True)
    elif mode == "shimmer":
        gel = rig.add_slime_part("GelBody", alpha=0.80, roughness=0.22)
        build_iridescent_gel_dome(gel, radii, style="shimmer")
    elif mode == "textured":
        gel = rig.add_slime_part("GelBody", alpha=alpha, roughness=0.26)
        build_textured_gel_dome(gel, im, radii, emissive_thresh=emissive_thresh)
    else:
        ramp = extract_gel_ramp(im)
        gel = rig.add_slime_part("GelBody", alpha=alpha, roughness=0.24)
        build_smooth_gel_dome(gel, radii, ramp, specular_bright=True)

    return rig, round(VOXEL_SLIME * scale_mult, 4), 0.0


def _build_dungeon_slime() -> tuple[SlimeRig, float, float]:
    """NPC_71 Dungeon Slime: translucent lavender-purple gel dome + gleaming 3D Golden Key inside!"""
    im = load_vanilla_frame("NPC_71.png", rows=2, row_idx=0, step=2)
    radii = measure_dome_radii(im)
    ramp = extract_gel_ramp(im)
    rig = SlimeRig("DungeonSlime")

    # Opaque 3D Golden Key (`Item_327.png`, 7x12 logical) floating inside center!
    key_im = load_vanilla_frame("Item_327.png", step=2)
    key = rig.add_slime_part("GoldenKey", alpha=1.0, roughness=0.30, is_inner_core=True)
    _sculpt_sprite_slab(
        key,
        key_im,
        center_x=0,
        base_y=2,
        center_z=0,
        half_z=1,
        back_tint=0.96,
        bright_luma=95.0,
    )
    # Cross-section in Z so the golden bow & shaft also gleam brightly from side angles!
    kw, kh = key_im.size
    kcx = kw // 2
    for sy in range(kh):
        wy = 2 + (kh - 1 - sy)
        for sx in range(kw):
            r, g, b, a = key_im.getpixel((sx, sy))
            if a >= 128:
                key.put(
                    0,
                    wy,
                    sx - kcx,
                    _rgb01((r, g, b)),
                    bright=_luma255((r, g, b)) >= 95.0,
                )

    gel = rig.add_slime_part("GelBody", alpha=0.70, roughness=0.22)
    build_smooth_gel_dome(
        gel,
        radii,
        ramp,
        hollow_interior=False,
        specular_bright=True,
    )
    return rig, round(VOXEL_SLIME * 1.12, 4), 0.0


def _build_spiked_slime(
    name: str,
    npc_id: int,
    *,
    scale_mult: float = 1.0,
) -> tuple[SlimeRig, float, float]:
    """Build discrete 3D spiked/crystal/bouncy slimes (NEVER a solid cylindrical hat!):
    SpikedIceSlime (184), SpikedJungleSlime (204), SlimeSpiked (535),
    QueenSlimeMinionBlue (658), QueenSlimeMinionPink (659)."""
    im = load_vanilla_frame(f"NPC_{npc_id}.png", rows=2, row_idx=0, step=2)
    rig = SlimeRig(name)
    dome_radii = CLASSIC_16X11_RADII

    if name == "SpikedIceSlime":
        ice_im = load_vanilla_frame("NPC_147.png", rows=2, row_idx=0, step=2)
        gel = rig.add_slime_part("GelBody", alpha=0.78, roughness=0.22)
        build_textured_gel_dome(gel, ice_im, dome_radii, emissive_thresh=0.92)
        spikes = rig.add_slime_part("Spikes", alpha=1.0, roughness=0.25)
        _add_radial_spikes(
            spikes,
            dome_radii,
            (_rgb01((26, 118, 182)), _rgb01((108, 212, 248)), _rgb01((238, 250, 255))),
            upper_count=5,
            lower_count=4,
            upper_len=5.2,
            lower_len=4.2,
            base_radius=1.55,
            bright_tips=True,
        )
        _clear_overlap(gel, spikes)

    elif name == "SpikedJungleSlime":
        # Lush emerald-green translucent jungle gel + brown-barked jungle thorns from NPC_204!
        ramp = (
            _rgb01((32, 82, 16)),
            _rgb01((64, 146, 26)),
            _rgb01((94, 188, 38)),
            _rgb01((146, 222, 68)),
            _rgb01((216, 248, 142)),
        )
        gel = rig.add_slime_part("GelBody", alpha=0.80, roughness=0.24)
        build_smooth_gel_dome(gel, dome_radii, ramp)
        thorns = rig.add_slime_part("Spikes", alpha=1.0, roughness=0.82)
        _add_radial_spikes(
            thorns,
            dome_radii,
            (_rgb01((82, 46, 24)), _rgb01((138, 86, 44)), _rgb01((188, 134, 72))),
            upper_count=5,
            lower_count=4,
            upper_len=5.0,
            lower_len=4.0,
            base_radius=1.45,
            tip_outline=False,
        )
        _clear_overlap(gel, thorns)

    elif name == "SlimeSpiked":
        # NPC_535: un-premultiplied vibrant sapphire blue gel + crisp cobalt gel spikes!
        ramp = extract_gel_ramp(im, alpha_min=20, alpha_max=215)
        gel = rig.add_slime_part("GelBody", alpha=0.78, roughness=0.22)
        build_smooth_gel_dome(gel, dome_radii, ramp)
        spikes = rig.add_slime_part("Spikes", alpha=1.0, roughness=0.32)
        _add_radial_spikes(
            spikes,
            dome_radii,
            (_rgb01((16, 44, 124)), _rgb01((46, 102, 214)), _rgb01((138, 186, 255))),
            upper_count=5,
            lower_count=4,
            upper_len=5.2,
            lower_len=4.1,
            base_radius=1.50,
            tip_outline=False,
        )
        _clear_overlap(gel, spikes)

    elif name == "QueenSlimeMinionBlue":
        # Crystal Slime (NPC_658): starry deep cobalt-cyan crystal gel + glowing magenta crystal shards!
        gel = rig.add_slime_part("GelBody", alpha=0.80, roughness=0.22)
        # Extract bottom 11 dome rows for starry cobalt body texture
        h_im = im.height
        dome_crop = im.crop((0, max(0, h_im - 11), im.width, h_im))
        build_textured_gel_dome(gel, dome_crop, dome_radii, emissive_thresh=0.86)
        crystals = rig.add_slime_part("Crystals", alpha=1.0, roughness=0.25)
        _add_radial_spikes(
            crystals,
            dome_radii,
            (_rgb01((120, 22, 168)), _rgb01((222, 56, 212)), _rgb01((255, 168, 252))),
            upper_count=5,
            lower_count=4,
            upper_len=4.8,
            lower_len=3.8,
            base_radius=1.55,
            bright_tips=True,
        )
        _clear_overlap(gel, crystals)

    elif name == "QueenSlimeMinionPink":
        # Bouncy Slime (NPC_659): vivid translucent hot-pink dome + 4 separated bouncy crown lobes!
        ramp = (
            _rgb01((112, 12, 86)),
            _rgb01((176, 18, 134)),
            _rgb01((224, 34, 176)),
            _rgb01((248, 108, 218)),
            _rgb01((255, 218, 250)),
        )
        gel = rig.add_slime_part("GelBody", alpha=0.80, roughness=0.20)
        build_smooth_gel_dome(gel, dome_radii, ramp)
        # Sculpt 4 clearly separated plump rounded gel lobes around the upper crown (matches NPC_659!)
        for i in range(4):
            az = (i + 0.5) * (math.tau / 4.0)
            lx = math.sin(az) * 4.7
            lz = math.cos(az) * 4.7
            ly = 10.6
            gel.ellipsoid(
                lx,
                ly,
                lz,
                1.85,
                2.3,
                1.85,
                lambda x, y, z: (
                    ramp[4] if y >= 12 else (ramp[3] if y >= 10 else ramp[2])
                ),
                bright=False,
            )
    else:
        raise ValueError(f"Unknown spiked slime: {name}")

    return rig, round(VOXEL_SLIME * scale_mult, 4), 0.0


def _build_umbrella_slime() -> tuple[SlimeRig, float, float]:
    """NPC_225 Umbrella Slime: translucent blue gel dome + opaque J-hook handle inside
    + crisp 3D multi-panel red/yellow/blue beach umbrella canopy on top!"""
    im = load_vanilla_frame("NPC_225.png", rows=2, row_idx=0, step=2)
    dome_radii = LARGE_22X15_RADII
    ramp = extract_gel_ramp(im, alpha_min=20, alpha_max=210)
    rig = SlimeRig("UmbrellaSlime")

    # 1. Opaque umbrella wooden shaft + J-hook handle visible INSIDE the translucent blue gel!
    handle = rig.add_slime_part(
        "UmbrellaShaft", alpha=1.0, roughness=0.75, is_inner_core=True
    )
    wood_dark = _rgb01((94, 56, 28))
    wood_mid = _rgb01((148, 92, 46))
    wood_hi = _rgb01((196, 134, 72))
    # Shaft from y=4 inside dome up to y=26 finial tip
    for y in range(4, 27):
        col = wood_hi if y > 24 else (wood_mid if y % 2 == 0 else wood_dark)
        handle.put(0, y, 0, col)
        if y <= 14:
            handle.put(0, y, 1, wood_mid)
    # Iconic curved J-handle hook at bottom inside the gel (y=2..5)
    for x, y in ((1, 3), (2, 3), (3, 4), (3, 5)):
        handle.put(x, y, 0, wood_hi if x == 3 else wood_mid)
        handle.put(x, y, 1, wood_mid)

    # 2. Translucent Sapphire Blue Slime Dome (single outer shell so J-handle reads crisply!)
    gel = rig.add_slime_part("GelBody", alpha=0.72, roughness=0.22)
    build_smooth_gel_dome(
        gel, dome_radii, ramp, hollow_interior=False, specular_bright=True
    )

    # 3. Crisp 3D 6-panel Beach Umbrella Canopy (Red, Yellow, Blue panels matching NPC_225!)
    canopy = rig.add_slime_part("UmbrellaCanopy", alpha=1.0, roughness=0.80)
    panel_colors = (
        (_rgb01((212, 34, 34)), _rgb01((154, 18, 22))),  # vibrant red
        (_rgb01((250, 214, 48)), _rgb01((198, 152, 22))),  # sunny yellow
        (_rgb01((32, 92, 214)), _rgb01((18, 52, 148))),  # royal blue
    )
    canopy_base_y = 16
    canopy_h = 9
    for dy in range(canopy_h):
        t = dy / float(canopy_h - 1)  # 0 at rim, 1 at peak
        r_out = 11.4 * math.sqrt(max(0.0, 1.0 - t * t * 0.94))
        r_in = max(0.0, r_out - 1.65)
        ri = math.ceil(r_out)
        for x in range(-ri, ri + 1):
            for z in range(-ri, ri + 1):
                d = math.hypot(x, z)
                if d > r_out + 0.1 or (dy < canopy_h - 2 and d < r_in):
                    continue
                ang = (math.atan2(x, z) + math.pi) / math.tau  # 0..1
                # Scalloped bottom rim arches
                if (
                    dy == 0
                    and abs(((ang * 6.0) % 1.0) - 0.5) < 0.18
                    and d > r_out - 1.0
                ):
                    continue
                seg = int(ang * 6.0) % 3
                c_hi_p, c_dk_p = panel_colors[seg]
                # Rib crease darker along panel seams
                seam = (
                    abs(((ang * 6.0) % 1.0) - 0.0) < 0.06
                    or abs(((ang * 6.0) % 1.0) - 1.0) < 0.06
                )
                col = c_dk_p if (seam or dy == 0) else c_hi_p
                canopy.put(x, canopy_base_y + dy, z, col)
    # Golden tip finial on top of umbrella
    canopy.put(0, canopy_base_y + canopy_h, 0, _rgb01((250, 216, 72)))
    canopy.put(0, canopy_base_y + canopy_h + 1, 0, _rgb01((255, 240, 140)))

    return rig, 0.048, 0.0


def _build_masked_slime() -> tuple[SlimeRig, float, float]:
    """NPC_302 SlimeMasked (Halloween Bunny-Masked Slime):
    Translucent pale-blue/gray gel dome + crisp 3D opaque White Bunny Mask & Ears on front (+Z)
    + fluffy white cotton Bunny Tail on back (-Z)!"""
    im = load_vanilla_frame("NPC_302.png", rows=2, row_idx=0, step=2)
    dome_radii = CLASSIC_16X11_RADII
    ramp = extract_gel_ramp(im, alpha_min=20, alpha_max=200)
    rig = SlimeRig("SlimeMasked")

    gel = rig.add_slime_part("GelBody", alpha=0.82, roughness=0.24)
    build_smooth_gel_dome(gel, dome_radii, ramp)

    mask = rig.add_slime_part("BunnyMask", alpha=1.0, roughness=0.88)
    white = _rgb01((248, 248, 252))
    shade = _rgb01((198, 206, 220))
    pink_ear = _rgb01((242, 178, 198))
    dark = _rgb01((32, 34, 46))
    strap = _rgb01((52, 56, 78))

    # Rounded white bunny mask plate curved over the +Z front face (x in -4..4, y in 2..8)
    for dy in range(2, 9):
        rad = dome_radii[dy]
        half_w = 3 if dy in (2, 8) else 4
        for x in range(-half_w, half_w + 1):
            rem = rad * rad - x * x
            z_s = round(math.sqrt(max(0.0, rem)))
            is_border = abs(x) == half_w or dy in (2, 8)
            col = shade if is_border else white
            # Cute dark bunny eye holes + pink nose
            if dy in (5, 6) and abs(x) == 2:
                col = dark
            elif dy == 4 and x == 0:
                col = pink_ear
            mask.put(x, dy, z_s + 1, col)
            if not is_border:
                mask.put(x, dy, z_s, shade)

    # Dark elastic mask strap wrapping neatly around the slime at y=5
    r5 = dome_radii[5]
    for deg in range(0, 360, 6):
        rad_a = math.radians(deg)
        sx = round(math.sin(rad_a) * (r5 + 0.4))
        sz = round(math.cos(rad_a) * (r5 + 0.4))
        if sz < round(r5 * 0.65):
            mask.put(sx, 5, sz, strap)

    # Two crisp upright white bunny ears rising from the top of the front mask!
    z_ear = round(dome_radii[8]) + 1
    for side in (-1, 1):
        ex = side * 2
        for ey in range(9, 15):
            mask.put(ex, ey, z_ear, pink_ear if 10 <= ey <= 13 else white)
            mask.put(ex + side, ey, z_ear, white if ey < 14 else shade)
            mask.put(ex, ey, z_ear - 1, shade)
            mask.put(ex + side, ey, z_ear - 1, shade)

    # Fluffy white cotton-ball bunny tail on the back (-Z)!
    z_tail = -round(dome_radii[3]) - 1
    mask.ellipsoid(
        0.0,
        3.5,
        float(z_tail),
        2.1,
        2.1,
        2.0,
        lambda x, y, z: white if y >= 4 else shade,
    )
    _clear_overlap(gel, mask)
    return rig, VOXEL_SLIME, 0.0


def _build_ribbon_slime(
    name: str, npc_id: int, scale_mult: float
) -> tuple[SlimeRig, float, float]:
    """NPC_333..336 Christmas Gift Ribbon Slimes (White / Yellow / Green / Red):
    Restores the full translucent un-premultiplied slime dome (missing in legacy models!)
    + crisp opaque 3D crossed gift ribbon straps + sculpted 3D double-loop bow on top!"""
    im = load_vanilla_frame(f"NPC_{npc_id}.png", rows=2, row_idx=0, step=2)
    dome_radii = CLASSIC_16X11_RADII
    # Un-premultiplied translucent gel body ramp directly from sprite's alpha=115 pixels!
    gel_ramp = extract_gel_ramp(im, alpha_min=20, alpha_max=200)
    # Opaque ribbon palette directly from sprite's alpha=255 pixels!
    rib_ramp = extract_gel_ramp(im, alpha_min=220, alpha_max=255)
    r_dark, r_shad, r_mid, r_light, r_hi = rib_ramp

    rig = SlimeRig(name)
    gel = rig.add_slime_part("GelBody", alpha=0.82, roughness=0.24)
    build_smooth_gel_dome(gel, dome_radii, gel_ramp)

    ribbon = rig.add_slime_part("Ribbon", alpha=1.0, roughness=0.72)

    # 1. Crossed gift-wrapping ribbon bands hugging the outside of the dome (+X/-X and +Z/-Z)
    for dy, rad in enumerate(dome_radii):
        # Front-back vertical band (x in -1..1)
        for x in (-1, 0, 1):
            rem = max(0.0, rad * rad - x * x)
            z_out = round(math.sqrt(rem)) + 1
            col = r_light if x == 0 else r_mid
            if dy == 0:
                col = r_dark
            ribbon.put(x, dy, z_out, col)
            ribbon.put(x, dy, -z_out, _scale_rgb(col, 0.92))
        # Left-right vertical band (z in -1..1)
        for z in (-1, 0, 1):
            rem = max(0.0, rad * rad - z * z)
            x_out = round(math.sqrt(rem)) + 1
            col = r_light if z == 0 else r_mid
            if dy == 0:
                col = r_dark
            ribbon.put(x_out, dy, z, col)
            ribbon.put(-x_out, dy, z, col)
    # Top crossing cap on dome crown (y=11)
    for x in range(-3, 4):
        ribbon.put(x, 11, 0, r_light)
        ribbon.put(x, 11, 1, r_mid)
        ribbon.put(x, 11, -1, r_mid)
    for z in range(-3, 4):
        ribbon.put(0, 11, z, r_light)
        ribbon.put(1, 11, z, r_mid)
        ribbon.put(-1, 11, z, r_mid)

    # 2. Sculpted 3D Gift Bow (center knot + two sculpted open loops + festive ribbon tails!)
    # Center knot
    for x in (-1, 0, 1):
        for y in (11, 12, 13):
            for z in (-1, 0, 1):
                ribbon.put(x, y, z, r_hi if y == 13 else r_light)
    # Twin sculpted ribbon loops arching outward to ±X
    for side in (-1, 1):
        for deg in range(0, 360, 18):
            a = math.radians(deg)
            lx = round(side * (3.2 + 2.2 * math.cos(a)))
            ly = round(13.6 + 2.1 * math.sin(a))
            if ly < 11:
                continue
            col = r_hi if ly >= 15 else (r_light if ly >= 13 else r_shad)
            for dz in (-1, 0, 1):
                ribbon.put(lx, ly, dz, col if dz == 0 else r_mid)
        # Cute trailing diagonal bow tails
        for step_t in range(1, 5):
            tx = side * (1 + step_t)
            ty = 11 - (step_t // 2)
            ribbon.put(tx, ty, 2 + (step_t // 2), r_mid if step_t < 4 else r_dark)

    _clear_overlap(gel, ribbon)
    return rig, round(VOXEL_SLIME * scale_mult, 4), 0.0


def _build_winged_slime(name: str, npc_id: int) -> tuple[SlimeRig, float, float]:
    """Slimer (NPC_121) & QueenSlimeMinionPurple / Heavenly Slime (NPC_660):
    Translucent round purple gel dome + authentic flapping 3D `WingL`/`WingR` sampled from Frame 2!"""
    im0 = load_vanilla_frame(f"NPC_{npc_id}.png", rows=4, row_idx=0, step=2)
    rig = SlimeRig(name)
    # Round plump floating slime dome (height ~13, radius ~6.8)
    round_radii = [
        3.8,
        5.2,
        6.1,
        6.6,
        6.9,
        7.0,
        7.0,
        6.9,
        6.6,
        6.1,
        5.2,
        3.8,
        2.2,
    ]
    gel = rig.add_slime_part("GelBody", alpha=0.80, roughness=0.22)
    if name == "Slimer":
        # Corrupt indigo-purple mottled gel from NPC_121
        ramp = (
            _rgb01((26, 20, 56)),
            _rgb01((54, 46, 118)),
            _rgb01((84, 74, 166)),
            _rgb01((128, 120, 204)),
            _rgb01((188, 184, 236)),
        )
        build_smooth_gel_dome(gel, round_radii, ramp, outline_skirt=False)
    else:
        # Heavenly Slime (NPC_660): luminous royal-violet crystal gel with sparkling glints
        ramp = (
            _rgb01((64, 16, 128)),
            _rgb01((112, 24, 198)),
            _rgb01((154, 38, 234)),
            _rgb01((204, 108, 250)),
            _rgb01((246, 214, 255)),
        )
        build_smooth_gel_dome(gel, round_radii, ramp, outline_skirt=False)

    _sculpt_wings_from_sprite(rig, npc_id, frame=2, pivot_x=5, pivot_y=8, pivot_z=-3)
    return rig, VOXEL_SLIME, 0.0


def _build_toxic_sludge() -> tuple[SlimeRig, float, float]:
    """NPC_141 Toxic Sludge: wide oozing olive-green translucent slime mound
    + crisp front-only dark eyes & toothy mischievous grin!"""
    im = load_vanilla_frame("NPC_141.png", rows=3, row_idx=0, step=2)
    radii = [
        12.0,  # wide oozing puddle skirt
        11.2,
        10.2,
        9.4,
        9.2,
        9.0,
        8.6,
        8.2,
        7.8,
        7.2,
        6.6,
        5.8,
        4.6,
        3.0,
    ]
    ramp = (
        _rgb01((42, 54, 24)),
        _rgb01((78, 102, 34)),
        _rgb01((112, 144, 46)),
        _rgb01((154, 188, 66)),
        _rgb01((202, 224, 118)),
    )
    rig = SlimeRig("ToxicSludge")
    gel = rig.add_slime_part("GelBody", alpha=0.84, roughness=0.26)
    build_smooth_gel_dome(gel, radii, ramp)

    # Crisp front-only (+Z) eyes & wide dark grin with white fangs (matching NPC_141.png!)
    face = rig.add_slime_part("Face", alpha=1.0, roughness=0.85)
    dark = _rgb01((28, 34, 20))
    tooth = _rgb01((238, 242, 228))
    feats: list[tuple[int, int, tuple[float, float, float], int, bool]] = [
        # Beady eyes
        (-3, 8, dark, 0, False),
        (3, 8, dark, 0, False),
        # Upper lip / furrowed brow accent
        (-4, 6, dark, 0, False),
        (-3, 6, dark, 0, False),
        (-2, 6, dark, 0, False),
        (-1, 6, dark, 0, False),
        (0, 6, dark, 0, False),
        (1, 6, dark, 0, False),
        (2, 6, dark, 0, False),
        (3, 6, dark, 0, False),
        (4, 6, dark, 0, False),
        # Mouth cavity + gleaming white fangs!
        (-4, 5, dark, 0, False),
        (-3, 5, tooth, 0, True),
        (-2, 5, dark, 0, False),
        (-1, 5, dark, 0, False),
        (0, 5, dark, 0, False),
        (1, 5, dark, 0, False),
        (2, 5, dark, 0, False),
        (3, 5, tooth, 0, True),
        (4, 5, dark, 0, False),
        # Lower jaw rim
        (-3, 4, dark, 0, False),
        (-2, 4, dark, 0, False),
        (-1, 4, dark, 0, False),
        (0, 4, dark, 0, False),
        (1, 4, dark, 0, False),
        (2, 4, dark, 0, False),
        (3, 4, dark, 0, False),
    ]
    _stamp_front_face(face, radii, feats)
    _clear_overlap(gel, face)
    return rig, 0.048, 0.0


def _build_hoppin_jack() -> tuple[SlimeRig, float, float]:
    """NPC_304 Hoppin' Jack: plump ribbed 3D Halloween pumpkin with glowing carved face + green stem."""
    radii = [
        7.6,
        9.4,
        10.2,
        10.6,
        10.8,
        10.8,
        10.6,
        10.2,
        9.6,
        8.8,
        7.8,
        6.4,
        4.6,
    ]
    rig = SlimeRig("HoppinJack")
    body = rig.add_slime_part("PumpkinBody", alpha=1.0, roughness=0.82)
    c_rib = _rgb01((154, 58, 12))
    c_dark = _rgb01((198, 86, 16))
    c_mid = _rgb01((238, 124, 24))
    c_hi = _rgb01((255, 174, 48))

    h = len(radii)
    for dy, rad in enumerate(radii):
        ri = math.ceil(rad)
        for x in range(-ri, ri + 1):
            for z in range(-ri, ri + 1):
                d = math.hypot(x, z)
                ang = math.atan2(x, z)
                # Subtle 8-lobe pumpkin vertical ribs!
                rib_mod = 1.0 + 0.045 * math.cos(ang * 8.0)
                if d > rad * rib_mod + 0.05:
                    continue
                is_groove = math.cos(ang * 8.0) < -0.70
                if dy == 0 and d > rad - 1.2:
                    col = c_rib
                elif is_groove:
                    col = c_rib
                elif dy >= 8 and z > 0:
                    col = c_hi
                elif dy <= 2:
                    col = c_dark
                else:
                    col = c_mid
                body.put(x, dy, z, col)

    # Carved jack-o'-lantern eyes & toothy grin on +Z front face!
    dark = _rgb01((34, 16, 8))
    glow = _rgb01((255, 224, 72))
    face_pts = [
        # Left triangle eye
        (-4, 7, dark, 0, False),
        (-3, 7, glow, 0, True),
        (-2, 7, dark, 0, False),
        (-3, 8, dark, 0, False),
        # Right triangle eye
        (2, 7, dark, 0, False),
        (3, 7, glow, 0, True),
        (4, 7, dark, 0, False),
        (3, 8, dark, 0, False),
        # Nose
        (0, 6, dark, 0, False),
        # Jagged carved grin
        (-5, 4, dark, 0, False),
        (-4, 3, dark, 0, False),
        (-3, 3, glow, 0, True),
        (-2, 4, dark, 0, False),
        (-1, 3, dark, 0, False),
        (0, 3, glow, 0, True),
        (1, 3, dark, 0, False),
        (2, 4, dark, 0, False),
        (3, 3, glow, 0, True),
        (4, 3, dark, 0, False),
        (5, 4, dark, 0, False),
    ]
    _stamp_front_face(body, radii, face_pts)

    # Curved green pumpkin stem on top
    stem_dk = _rgb01((42, 92, 26))
    stem_hi = _rgb01((78, 148, 42))
    for sy, sx in ((13, 0), (14, 0), (15, 1), (16, 2)):
        for dx in (0, 1):
            for dz in (-1, 0):
                body.put(sx + dx, sy, dz, stem_hi if sy >= 15 else stem_dk)

    return rig, 0.050, 0.0


def _build_bunny_slimed() -> tuple[SlimeRig, float, float]:
    """NPC_303 BunnySlimed (critter): translucent vibrant green slime dome sitting over a
    symmetric cute white bunny with peeking paws underneath & tall slime-coated ears on top!"""
    dome_radii = [
        5.5,
        6.5,
        7.0,
        7.2,
        7.0,
        6.5,
        5.6,
        4.4,
        2.8,
    ]
    ramp = (
        _rgb01((18, 92, 28)),
        _rgb01((38, 152, 52)),
        _rgb01((64, 204, 82)),
        _rgb01((114, 238, 128)),
        _rgb01((186, 255, 194)),
    )
    rig = SlimeRig("BunnySlimed")

    # 1. White Bunny paws peeking cleanly underneath (y=0..1) + cute white tail & nose!
    # Keep 100% X-symmetric (`min(x) == -max(x)`) for test_critters_batch2.py!
    bunny = rig.add_slime_part("BunnyBase", alpha=1.0, roughness=0.90)
    white = _rgb01((248, 248, 252))
    w_shad = _rgb01((198, 206, 218))
    eye_dk = _rgb01((28, 28, 36))
    for side in (-1, 1):
        # Front paws peeking at +Z
        for dx in (2, 3):
            for dz in (4, 5, 6):
                bunny.put(side * dx, 0, dz, white if dz >= 5 else w_shad)
                bunny.put(side * dx, 1, dz - 1, white)
        # Back paws peeking at -Z
        for dx in (2, 3):
            for dz in (-5, -4, -3):
                bunny.put(side * dx, 0, dz, w_shad)
                bunny.put(side * dx, 1, dz + 1, white)
        # Cute little dark bunny eyes peeking just under front slime rim
        bunny.put(side * 2, 2, 7, eye_dk)
    # Fluffy white bunny tail on -Z back
    for x in (-1, 0, 1):
        for y in (1, 2):
            bunny.put(x, y, -7, white if y == 2 else w_shad)

    # 2. Translucent Green Slime Dome sitting atop the bunny (y=1..9) + two slime-covered ears!
    gel = rig.add_slime_part("GelBody", alpha=0.80, roughness=0.24)
    build_smooth_gel_dome(gel, dome_radii, ramp, y_start=1)
    # Two cute symmetric green slime-coated upright bunny ears on top (y=9..13)!
    for side in (-1, 1):
        for ey in range(9, 14):
            gel.put(side * 2, ey, 1, ramp[3] if ey >= 12 else ramp[2])
            gel.put(side * 2, ey, 0, ramp[2])
            gel.put(side * 3, ey, 0, ramp[1] if ey == 13 else ramp[2])

    _clear_overlap(gel, bunny)
    return rig, 0.046, 0.0


def _build_town_slime(name: str) -> tuple[SlimeRig, float, float]:
    """Build all 8 Town Slimes (`TownSlimeBlue..Copper`) + `BoundTownSlimePurple` on the
    exact same unified translucent slime dome as wild slimes, with crisp front-only faces
    and true 3D sculpted hats/accessories (zero flat faces, zero side-smeared stripes!)."""
    dome_radii = CLASSIC_16X11_RADII
    if name == "TownSlimeRed":
        # Surly Slime is slightly more compact under its wide fedora (14x10 dome)
        dome_radii = (5.0, 6.0, 6.8, 7.0, 7.0, 6.6, 6.0, 5.2, 4.2, 2.6)

    rig = SlimeRig(name)
    gel = rig.add_slime_part("GelBody", alpha=0.85, roughness=0.24)
    face = rig.add_slime_part("Face", alpha=1.0, roughness=0.88)
    acc = rig.add_slime_part("Accessory", alpha=1.0, roughness=0.82)

    eye_dk = _rgb01((26, 22, 34))
    blush_coral = _rgb01((232, 92, 68))
    blush_pink = _rgb01((242, 82, 178))

    if name == "TownSlimeBlue":
        # Nerdy Slime (NPC_670): sky-blue translucent dome + round spectacles + surprised 'o' mouth!
        ramp = (
            _rgb01((28, 72, 168)),
            _rgb01((46, 118, 224)),
            _rgb01((64, 162, 248)),
            _rgb01((108, 214, 255)),
            _rgb01((196, 246, 255)),
        )
        build_smooth_gel_dome(gel, dome_radii, ramp)
        frame_c = _rgb01((52, 68, 96))
        lens_c = _rgb01((212, 238, 252))
        lens_hi = _rgb01((255, 255, 255))
        mouth_c = _rgb01((24, 72, 148))
        # Cute coral cheeks + surprised tiny vertical 'o' mouth on front face
        _stamp_front_face(
            face,
            dome_radii,
            [
                (-5, 3, blush_coral, 0, False),
                (-4, 3, blush_coral, 0, False),
                (4, 3, blush_coral, 0, False),
                (5, 3, blush_coral, 0, False),
                (0, 2, mouth_c, 0, False),
                (0, 3, mouth_c, 0, False),
            ],
        )
        # Sculpt 3D round glasses proud (+1 in Z) on front face + temple arms along ±X sides!
        glasses_pts = [
            # Bridge
            (0, 6, frame_c, 1, False),
        ]
        for side in (-1, 1):
            cx_g = side * 3
            # Round lens interior (2x2 gleaming white-blue glass)
            glasses_pts.append((cx_g, 6, lens_hi, 1, True))
            glasses_pts.append((cx_g - side, 6, lens_c, 1, False))
            glasses_pts.append((cx_g, 5, lens_c, 1, False))
            glasses_pts.append((cx_g - side, 5, lens_c, 1, False))
            # Frame ring around each lens
            for gx, gy in (
                (cx_g, 7),
                (cx_g - side, 7),
                (cx_g + side, 6),
                (cx_g + side, 5),
                (cx_g, 4),
                (cx_g - side, 4),
                (cx_g - 2 * side, 5),
            ):
                glasses_pts.append((gx, gy, frame_c, 1, False))
        _stamp_front_face(acc, dome_radii, glasses_pts)
        # Side temple arms hugging ±X sides at y=6
        r6 = dome_radii[6]
        for deg in (58, 72, 86, 100):
            ra = math.radians(deg)
            tx = round(math.sin(ra) * (r6 + 0.45))
            tz = round(math.cos(ra) * (r6 + 0.45))
            acc.put(tx, 6, tz, frame_c)
            acc.put(-tx, 6, tz, frame_c)

    elif name == "TownSlimeGreen":
        # Cool Slime (NPC_678): bright lime-green dome + cute eyes/cheeks + backwards red/white baseball cap!
        ramp = (
            _rgb01((28, 108, 22)),
            _rgb01((48, 174, 34)),
            _rgb01((74, 218, 48)),
            _rgb01((126, 244, 88)),
            _rgb01((206, 255, 168)),
        )
        build_smooth_gel_dome(gel, dome_radii, ramp)
        _stamp_front_face(
            face,
            dome_radii,
            [
                (-2, 5, eye_dk, 0, False),
                (-2, 6, eye_dk, 0, False),
                (2, 5, eye_dk, 0, False),
                (2, 6, eye_dk, 0, False),
                (-4, 4, blush_coral, 0, False),
                (4, 4, blush_coral, 0, False),
                (0, 4, eye_dk, 0, False),
            ],
        )
        # Backwards red & white trucker baseball cap sitting jauntily on top (y=8..13)!
        cap_red = _rgb01((204, 66, 54))
        cap_dk = _rgb01((138, 36, 32))
        cap_white = _rgb01((242, 238, 228))
        cap_brim = _rgb01((168, 128, 92))
        for dy, r_c in ((8, 6.8), (9, 6.2), (10, 5.4), (11, 4.4), (12, 3.0), (13, 1.5)):
            ri = math.ceil(r_c)
            for x in range(-ri, ri + 1):
                for z in range(-ri, ri + 1):
                    d = math.hypot(x, z)
                    if d > r_c + 0.1 or (dy <= 10 and d < r_c - 1.5):
                        continue
                    if dy == 13:
                        col = cap_white
                    elif z >= 2 and abs(x) <= 3 and dy in (9, 10, 11):
                        col = cap_white  # front trucker panel!
                    elif dy == 8:
                        col = cap_dk
                    else:
                        col = cap_red
                    acc.put(x, dy, z, col)
        # Cool backwards visor brim sticking cleanly out to the back-left (-X / -Z)!
        for x in range(-10, -4):
            for z in range(-4, 3):
                if math.hypot((x + 6.5) * 0.7, z) <= 3.6:
                    acc.put(x, 8, z, cap_brim if x > -9 else cap_dk)

    elif name == "TownSlimeOld":
        # Elder Slime (NPC_679): warm parchment-tan dome + white bushy mustache + dapper dark top hat!
        ramp = (
            _rgb01((98, 82, 64)),
            _rgb01((158, 138, 114)),
            _rgb01((198, 178, 152)),
            _rgb01((228, 212, 188)),
            _rgb01((250, 242, 226)),
        )
        build_smooth_gel_dome(gel, dome_radii, ramp)
        stache_w = _rgb01((246, 244, 240))
        stache_s = _rgb01((204, 198, 188))
        _stamp_front_face(
            face,
            dome_radii,
            [
                (-2, 6, eye_dk, 0, False),
                (2, 6, eye_dk, 0, False),
                (-4, 4, blush_coral, 0, False),
                (4, 4, blush_coral, 0, False),
                # Proud 3D bushy white curled mustache!
                (-3, 3, stache_s, 1, False),
                (-2, 4, stache_w, 1, False),
                (-1, 4, stache_w, 1, False),
                (0, 4, stache_w, 1, False),
                (1, 4, stache_w, 1, False),
                (2, 4, stache_w, 1, False),
                (3, 3, stache_s, 1, False),
                (-2, 3, stache_w, 1, False),
                (2, 3, stache_w, 1, False),
            ],
        )
        # Dapper cylindrical dark charcoal Top Hat with wide brim & crimson ribbon band (y=10..16)!
        hat_dk = _rgb01((54, 48, 56))
        hat_mid = _rgb01((84, 74, 86))
        hat_hi = _rgb01((116, 104, 118))
        band_red = _rgb01((168, 42, 54))
        for x in range(-6, 7):
            for z in range(-6, 7):
                if math.hypot(x, z) <= 5.8:
                    acc.put(x, 10, z, hat_dk)
        for dy in range(11, 17):
            r_cyl = 3.8 if dy < 16 else 4.0
            for x in range(-4, 5):
                for z in range(-4, 5):
                    d = math.hypot(x, z)
                    if d <= r_cyl + 0.1:
                        if dy == 11:
                            col = band_red
                        elif dy == 16:
                            col = hat_hi if z > 0 else hat_mid
                        else:
                            col = hat_mid if (x + z) >= 0 else hat_dk
                        acc.put(x, dy, z, col)

    elif name in ("TownSlimePurple", "BoundTownSlimePurple"):
        # Clumsy Slime (NPC_680) & Bound Clumsy Balloon Slime (NPC_686):
        # Soft lavender-purple translucent dome + happy face + diagonal feathered arrow stuck in top-left!
        ramp = (
            _rgb01((86, 46, 148)),
            _rgb01((138, 78, 212)),
            _rgb01((176, 112, 242)),
            _rgb01((214, 158, 255)),
            _rgb01((246, 224, 255)),
        )
        build_smooth_gel_dome(gel, dome_radii, ramp)
        _stamp_front_face(
            face,
            dome_radii,
            [
                (-2, 5, eye_dk, 0, False),
                (2, 5, eye_dk, 0, False),
                (-4, 4, blush_pink, 0, False),
                (4, 4, blush_pink, 0, False),
                (-1, 4, eye_dk, 0, False),
                (0, 3, eye_dk, 0, False),
                (1, 4, eye_dk, 0, False),
            ],
        )
        # Diagonal wooden arrow + fluffy white/gray feather fletching stuck in upper-left (-X, +Y)!
        shaft_c = _rgb01((134, 88, 52))
        fletch_w = _rgb01((242, 242, 248))
        fletch_g = _rgb01((176, 176, 190))
        for step_a in range(0, 7):
            ax = -4 - step_a
            ay = 8 + step_a
            acc.put(ax, ay, 0, shaft_c)
            if step_a >= 4:
                # Crossed feather fletching vanes
                acc.put(ax, ay + 1, 0, fletch_w)
                acc.put(ax - 1, ay, 0, fletch_g)
                acc.put(ax, ay, 1, fletch_w)
                acc.put(ax, ay, -1, fletch_g)

        if name == "BoundTownSlimePurple":
            # Add slim vertical string + glossy translucent purple balloon overhead (NPC_686)!
            string_c = _rgb01((228, 224, 238))
            for sy in range(11, 21):
                acc.put(0, sy, 0, string_c)
            # Tied balloon knot at y=21
            acc.put(0, 21, 0, _rgb01((112, 54, 178)))
            acc.put(-1, 21, 0, _rgb01((112, 54, 178)))
            acc.put(1, 21, 0, _rgb01((112, 54, 178)))
            # Plump glossy translucent purple balloon floating at y=22..34!
            balloon = rig.add_slime_part("Balloon", alpha=0.82, roughness=0.20)
            b_radii = [1.8, 3.0, 4.0, 4.8, 5.2, 5.4, 5.4, 5.2, 4.8, 4.0, 2.8, 1.5]
            b_ramp = (
                _rgb01((74, 34, 138)),
                _rgb01((112, 58, 198)),
                _rgb01((148, 86, 238)),
                _rgb01((192, 138, 255)),
                _rgb01((246, 232, 255)),
            )
            build_smooth_gel_dome(
                balloon, b_radii, b_ramp, y_start=22, outline_skirt=False
            )

    elif name == "TownSlimeRainbow":
        # Diva Slime (NPC_681 + Extra_250): pearlescent iridescent rainbow dome + hot-pink cheeks
        # + gleaming opaque GOLDEN 5-point star hairclip!
        build_iridescent_gel_dome(gel, dome_radii, style="diva")
        _stamp_front_face(
            face,
            dome_radii,
            [
                (-2, 5, eye_dk, 0, False),
                (-2, 6, eye_dk, 0, False),
                (2, 5, eye_dk, 0, False),
                (2, 6, eye_dk, 0, False),
                (-4, 4, blush_pink, 0, True),
                (4, 4, blush_pink, 0, True),
                (-1, 4, eye_dk, 0, False),
                (0, 3, eye_dk, 0, False),
                (1, 4, eye_dk, 0, False),
            ],
        )
        # Golden 5-point Star Hairclip from Extra_250 perched on upper-left (-X, +Y, +Z)!
        star_hi = _rgb01((255, 252, 186))
        star_mid = _rgb01((244, 198, 64))
        star_dk = _rgb01((166, 102, 34))
        star_pts = [
            (0, 2, star_hi),
            (0, 1, star_hi),
            (-2, 0, star_mid),
            (-1, 0, star_hi),
            (0, 0, star_hi),
            (1, 0, star_hi),
            (2, 0, star_mid),
            (-1, -1, star_mid),
            (0, -1, star_mid),
            (1, -1, star_mid),
            (-2, -2, star_dk),
            (2, -2, star_dk),
        ]
        for sx, sy, scol in star_pts:
            acc.put(-5 + sx, 10 + sy, 3, scol, bright=(scol == star_hi))
            acc.put(-5 + sx, 10 + sy, 2, star_dk)

    elif name == "TownSlimeRed":
        # Surly Slime (NPC_682): rose-crimson dome + determined angled eyes + wide-brimmed fedora!
        ramp = (
            _rgb01((128, 30, 56)),
            _rgb01((194, 62, 104)),
            _rgb01((232, 98, 142)),
            _rgb01((250, 146, 178)),
            _rgb01((255, 212, 226)),
        )
        build_smooth_gel_dome(gel, dome_radii, ramp)
        _stamp_front_face(
            face,
            dome_radii,
            [
                (-3, 5, eye_dk, 0, False),
                (-2, 4, eye_dk, 0, False),
                (3, 5, eye_dk, 0, False),
                (2, 4, eye_dk, 0, False),
                (-4, 3, blush_coral, 0, False),
                (4, 3, blush_coral, 0, False),
                (0, 3, eye_dk, 0, False),
            ],
        )
        # Wide-brimmed dark plum-brown Fedora with gold ribbon band (y=9..14)!
        fed_dk = _rgb01((74, 42, 54))
        fed_mid = _rgb01((122, 68, 86))
        fed_hi = _rgb01((164, 98, 118))
        fed_band = _rgb01((236, 186, 68))
        for x in range(-7, 8):
            for z in range(-7, 8):
                if math.hypot(x, z) <= 7.2:
                    acc.put(x, 9, z, fed_dk if math.hypot(x, z) > 5.8 else fed_mid)
        for dy, r_f in ((10, 4.8), (11, 4.5), (12, 4.0), (13, 3.2)):
            for x in range(-5, 6):
                for z in range(-5, 6):
                    if math.hypot(x, z) <= r_f + 0.1:
                        # Subtle fedora center crown crease at top
                        if dy == 13 and abs(x) <= 1 and abs(z) <= 2:
                            continue
                        col = (
                            fed_band if dy == 10 else (fed_hi if dy == 13 else fed_mid)
                        )
                        acc.put(x, dy, z, col)

    elif name == "TownSlimeYellow":
        # Mystic Slime (NPC_683): warm golden-cream dome + floppy pointed plum wizard hat!
        ramp = (
            _rgb01((146, 98, 28)),
            _rgb01((206, 158, 62)),
            _rgb01((238, 202, 102)),
            _rgb01((252, 230, 148)),
            _rgb01((255, 248, 206)),
        )
        build_smooth_gel_dome(gel, dome_radii, ramp)
        _stamp_front_face(
            face,
            dome_radii,
            [
                (-2, 5, eye_dk, 0, False),
                (-2, 6, eye_dk, 0, False),
                (2, 5, eye_dk, 0, False),
                (2, 6, eye_dk, 0, False),
                (-4, 4, blush_coral, 0, False),
                (4, 4, blush_coral, 0, False),
            ],
        )
        # Wide floppy magenta/plum wizard hat with crooked tip leaning slightly left (-X)!
        wiz_dk = _rgb01((96, 22, 62))
        wiz_mid = _rgb01((166, 48, 106))
        wiz_hi = _rgb01((224, 96, 154))
        wiz_trim = _rgb01((242, 198, 76))
        for x in range(-9, 9):
            for z in range(-8, 9):
                if math.hypot((x + 0.5) * 0.92, z) <= 8.2:
                    acc.put(x, 9, z, wiz_dk if math.hypot(x, z) > 6.8 else wiz_mid)
        for dy, (cx_h, r_h) in (
            (10, (-0.3, 5.4)),
            (11, (-0.8, 4.6)),
            (12, (-1.4, 3.8)),
            (13, (-2.2, 2.9)),
            (14, (-3.0, 2.0)),
            (15, (-3.8, 1.2)),
            (16, (-4.4, 0.7)),
        ):
            ri = math.ceil(r_h) + 1
            for dx in range(-ri, ri + 1):
                for z in range(-ri, ri + 1):
                    if math.hypot(dx, z) <= r_h + 0.15:
                        col = wiz_trim if dy == 10 else (wiz_hi if z > 0 else wiz_mid)
                        acc.put(round(cx_h) + dx, dy, z, col)

    elif name == "TownSlimeCopper":
        # Squire Slime (NPC_684): warm copper-orange dome + copper helmet crest + crisp 3D copper shortsword!
        ramp = (
            _rgb01((108, 46, 18)),
            _rgb01((168, 84, 36)),
            _rgb01((214, 126, 62)),
            _rgb01((242, 174, 108)),
            _rgb01((255, 224, 176)),
        )
        build_smooth_gel_dome(gel, dome_radii, ramp)
        _stamp_front_face(
            face,
            dome_radii,
            [
                (-2, 5, eye_dk, 0, False),
                (2, 5, eye_dk, 0, False),
                (-4, 4, blush_coral, 0, False),
                (4, 4, blush_coral, 0, False),
                (0, 4, eye_dk, 0, False),
            ],
        )
        # Copper Helmet crest perched atop the dome with distinct bronze rim contrast (y=9..13)!
        cop_rim = _rgb01((78, 34, 16))
        cop_dk = _rgb01((126, 62, 30))
        cop_mid = _rgb01((198, 118, 62))
        cop_hi = _rgb01((252, 206, 154))
        for dy, r_h in ((9, 6.4), (10, 5.7), (11, 4.5), (12, 2.9)):
            ri = math.ceil(r_h)
            for x in range(-ri, ri + 1):
                for z in range(-ri, ri + 1):
                    d = math.hypot(x, z)
                    if d <= r_h + 0.1 and (dy >= 11 or d >= r_h - 1.5):
                        col = (
                            cop_rim
                            if dy == 9
                            else (
                                cop_hi
                                if (z > 1 and dy >= 11)
                                else (cop_mid if z >= 0 else cop_dk)
                            )
                        )
                        acc.put(x, dy, z, col)
        # Gleaming metallic helmet plume ridge along X=0
        for z in range(-4, 5):
            acc.put(0, 13, z, cop_hi if abs(z) <= 2 else cop_mid)
            acc.put(0, 14, z, cop_hi if abs(z) <= 1 else cop_dk)
        # Slim crisp 3D Copper Shortsword stuck diagonally out the right (+X) side!
        hilt_c = _rgb01((86, 46, 22))
        guard_c = _rgb01((242, 174, 82))
        # Crossguard & pommel tucked near right shoulder
        for dy_g in (-1, 0, 1):
            acc.put(6 - dy_g, 6 + dy_g, 0, guard_c)
        acc.put(5, 5, 0, hilt_c)
        # Crisp tapered metallic blade extending diagonally upward-right (+X, +Y)!
        for s in range(1, 9):
            bx = 6 + s
            by = 6 + s
            acc.put(bx, by, 0, cop_hi if s >= 5 else cop_mid, bright=(s >= 7))
            if s <= 6:
                acc.put(bx + 1, by, 0, cop_rim)
                acc.put(bx, by + 1, 0, cop_hi)
    else:
        raise ValueError(f"Unknown town slime: {name}")

    _clear_overlap(gel, face)
    _clear_overlap(gel, acc)
    vox = 0.046 if name == "BoundTownSlimePurple" else VOXEL_SLIME
    return rig, vox, 0.0


# ---------------------------------------------------------------------------
# Unified Dispatch Entry Point
# ---------------------------------------------------------------------------


def build_unified_slime(name: str) -> tuple[SlimeRig, float, float]:
    """Build any of the 41 Terraria slimes through ONE unified voxel pipeline.

    Returns `(rig, voxel_size_m, y_offset_m)`.
    """
    if name == "BaseSlime":
        return _build_base_slime()
    if name == "KingSlime":
        return _build_king_slime()
    if name == "QueenSlime":
        return _build_queen_slime()
    if name == "MotherSlime":
        return _build_pure_dome_enemy(name, 16, scale_mult=1.12, mode="mother_dark")
    if name == "LavaSlime":
        return _build_pure_dome_enemy(name, 59, scale_mult=1.08, mode="lava")
    if name == "DungeonSlime":
        return _build_dungeon_slime()
    if name == "CorruptSlime":
        return _build_pure_dome_enemy(
            name, 81, scale_mult=1.06, alpha=0.80, mode="textured"
        )
    if name == "IlluminantSlime":
        return _build_pure_dome_enemy(
            name, 138, scale_mult=1.04, alpha=0.78, mode="smooth"
        )
    if name == "IceSlime":
        return _build_pure_dome_enemy(
            name,
            147,
            scale_mult=1.00,
            alpha=0.78,
            mode="textured",
            emissive_thresh=0.92,
        )
    if name == "Crimslime":
        return _build_pure_dome_enemy(
            name, 183, scale_mult=1.06, alpha=0.80, mode="textured"
        )
    if name == "SandSlime":
        return _build_pure_dome_enemy(
            name, 537, rows=3, scale_mult=1.00, alpha=0.88, mode="textured"
        )
    if name == "GoldenSlime":
        return _build_pure_dome_enemy(
            name,
            667,
            scale_mult=1.00,
            alpha=0.82,
            mode="textured",
            emissive_thresh=0.88,
        )
    if name == "ShimmerSlime":
        return _build_pure_dome_enemy(name, 676, scale_mult=1.00, mode="shimmer")
    if name == "RainbowSlime":
        return _build_pure_dome_enemy(
            name, 244, rows=4, scale_mult=0.92, mode="rainbow"
        )
    if name == "SpikedIceSlime":
        return _build_spiked_slime(name, 184, scale_mult=1.06)
    if name == "SpikedJungleSlime":
        return _build_spiked_slime(name, 204, scale_mult=1.08)
    if name == "SlimeSpiked":
        return _build_spiked_slime(name, 535, scale_mult=1.05)
    if name == "QueenSlimeMinionBlue":
        return _build_spiked_slime(name, 658, scale_mult=1.00)
    if name == "QueenSlimeMinionPink":
        return _build_spiked_slime(name, 659, scale_mult=1.00)
    if name == "UmbrellaSlime":
        return _build_umbrella_slime()
    if name == "SlimeMasked":
        return _build_masked_slime()
    if name == "SlimeRibbonWhite":
        return _build_ribbon_slime(name, 333, 1.00)
    if name == "SlimeRibbonYellow":
        return _build_ribbon_slime(name, 334, 0.92)
    if name == "SlimeRibbonGreen":
        return _build_ribbon_slime(name, 335, 1.04)
    if name == "SlimeRibbonRed":
        return _build_ribbon_slime(name, 336, 0.88)
    if name == "Slimer":
        return _build_winged_slime(name, 121)
    if name == "QueenSlimeMinionPurple":
        return _build_winged_slime(name, 660)
    if name == "ToxicSludge":
        return _build_toxic_sludge()
    if name == "HoppinJack":
        return _build_hoppin_jack()
    if name == "BunnySlimed":
        return _build_bunny_slimed()
    if name in UNIFIED_TOWN_SLIMES or name == "BoundTownSlimePurple":
        return _build_town_slime(name)
    raise ValueError(f"Unknown unified slime: {name}")


def export_all_unified_slimes(only: set[str] | None = None) -> None:
    """Export all unified slime GLBs/blends into their respective staging/resource folders."""
    out_root = ROOT / ".godot/slimes-unified"
    enemies_dir = out_root / "enemies"
    bosses_dir = out_root / "bosses"
    npcs_dir = out_root / "npcs"
    critters_dir = out_root / "critters"
    models_dir = ROOT / "resources/model"

    enemy_manifest: list[str] = []
    boss_manifest: list[str] = []
    npc_manifest: list[str] = []
    critter_manifest: list[str] = []

    for name in ALL_UNIFIED_SLIMES:
        if only is not None and name not in only:
            continue
        rig, vox, y_off = build_unified_slime(name)
        total_vox = sum(len(p.cells) for p in rig.parts)
        if name == "BaseSlime":
            rig.export_blender(
                models_dir,
                voxel_size=vox,
                save_blend=True,
                y_offset_m=y_off,
                filename_stem="slime",
            )
            print(
                f"Exported BaseSlime -> resources/model/slime.glb ({total_vox} voxels)",
                flush=True,
            )
        elif name == "KingSlime":
            rig.export_blender(
                models_dir,
                voxel_size=vox,
                save_blend=True,
                y_offset_m=y_off,
                filename_stem="king_slime",
            )
            print(
                f"Exported KingSlime -> resources/model/king_slime.glb ({total_vox} voxels)",
                flush=True,
            )
        elif name == "QueenSlime":
            rig.export_blender(
                bosses_dir, voxel_size=vox, save_blend=False, y_offset_m=y_off
            )
            boss_manifest.append(name)
            print(f"Exported Boss Slime: {name} ({total_vox} voxels)", flush=True)
        elif name in UNIFIED_TOWN_SLIMES:
            rig.export_blender(
                npcs_dir, voxel_size=vox, save_blend=False, y_offset_m=y_off
            )
            npc_manifest.append(name)
            print(f"Exported Town Slime: {name} ({total_vox} voxels)", flush=True)
        elif name in UNIFIED_CRITTER_SLIMES:
            rig.export_blender(
                critters_dir, voxel_size=vox, save_blend=False, y_offset_m=y_off
            )
            critter_manifest.append(name)
            print(f"Exported Critter Slime: {name} ({total_vox} voxels)", flush=True)
        else:
            rig.export_blender(
                enemies_dir, voxel_size=vox, save_blend=False, y_offset_m=y_off
            )
            enemy_manifest.append(name)
            print(f"Exported Enemy Slime: {name} ({total_vox} voxels)", flush=True)

    if enemy_manifest:
        enemies_dir.mkdir(parents=True, exist_ok=True)
        (enemies_dir / "manifest.json").write_text(json.dumps(enemy_manifest, indent=2))
    if boss_manifest:
        bosses_dir.mkdir(parents=True, exist_ok=True)
        (bosses_dir / "manifest.json").write_text(json.dumps(boss_manifest, indent=2))
    if npc_manifest:
        npcs_dir.mkdir(parents=True, exist_ok=True)
        (npcs_dir / "manifest.json").write_text(json.dumps(npc_manifest, indent=2))
    if critter_manifest:
        critters_dir.mkdir(parents=True, exist_ok=True)
        (critters_dir / "manifest.json").write_text(
            json.dumps(critter_manifest, indent=2)
        )


def main() -> None:
    argv = sys.argv[1:]
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]
    only: set[str] | None = None
    for arg in argv:
        if arg.startswith("--only="):
            only = set(arg.split("=", 1)[1].split(","))
    export_all_unified_slimes(only=only)


if __name__ == "__main__":
    main()
