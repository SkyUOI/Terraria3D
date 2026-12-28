"""High-fidelity volumetric 3D voxel sculptor driven by vanilla Terraria 1.4.8.5 sprites.

Converts authoritative Re-Logic pixel art (`vanilla-resource/Images/NPC_*.png`) into
true 3D volumetric voxel sculptures (never flat cardboard cutouts) using the shared
`CharacterRig` / `VoxelPart` pipeline (baked vertex corner AO + directional face shading):

Supported 3D sculpt modes:
- `side_3d`: Side-facing creatures (facing +Z, symmetric in ±X) with smooth elliptical
  body girth, crisp slim fins/tails/snouts, automatic left/right paired 3D leg splitting,
  and optional swept 3D WingL/WingR wings.
- `front_3d`: Front-facing upright monsters, titans, golems, mimics & spirits (facing +Z)
  with per-row superellipse depth, front-only face/eye protection, clean neutral interior
  side/back wrap (zero outline bleeding), and subtle 3D depth relief.
- `revolve_y`: 360-degree radial lathe around vertical Y axis for spheres, torches, cells,
  jellyfish, probes, snowmen & wheels (with optional front-only face overlay).
- `worm_tube`: Cylindrical 3D worm & Eastern dragon segments along longitudinal Z axis
  (front +Z to back -Z) with true round body girth plus protruding 3D pincers/fins/legs.
"""

from __future__ import annotations

import math
import re
from collections import Counter
from functools import lru_cache
from pathlib import Path
from typing import Literal

from PIL import Image
from town_npc_rig import CharacterRig, VoxelPart

ROOT = Path(__file__).resolve().parents[2]
SculptMode = Literal["side_3d", "front_3d", "revolve_y", "worm_tube"]


@lru_cache(maxsize=1)
def load_vanilla_frame_counts() -> dict[int, int]:
    """Parse exact Main.npcFrameCount[0..696] from decompiled vanilla 1.4.8.5 Main.cs."""
    for rel in (
        "vanilla-source/decompiled/Terraria/Main.cs",
        "vanilla-source/Terraria/Terraria/Main.cs",
    ):
        path = ROOT / rel
        if not path.is_file():
            continue
        text = path.read_text(encoding="utf-8", errors="ignore")
        m = re.search(
            r"npcFrameCount\s*=\s*new\s+int\[\d+\]\s*\{([^}]+)\}", text, re.DOTALL
        )
        if m:
            nums = [int(x) for x in re.findall(r"\d+", m.group(1))]
            return dict(enumerate(nums))
    return {}


def _is_dark_outline(px: tuple[int, int, int, int], thresh: int = 88) -> bool:
    return px[3] > 128 and (px[0] + px[1] + px[2]) < thresh


def _to_rgb01(rgb255: tuple[int, int, int]) -> tuple[float, float, float]:
    return (rgb255[0] / 255.0, rgb255[1] / 255.0, rgb255[2] / 255.0)


def _darken255(rgb: tuple[int, int, int], factor: float = 0.84) -> tuple[int, int, int]:
    return (
        max(0, min(255, round(rgb[0] * factor))),
        max(0, min(255, round(rgb[1] * factor))),
        max(0, min(255, round(rgb[2] * factor))),
    )


def _solid_runs(
    pixels: list[tuple[int, int, int, int]], alpha_thresh: int = 128
) -> list[tuple[int, int]]:
    runs: list[tuple[int, int]] = []
    start: int | None = None
    for idx, px in enumerate(pixels):
        if px[3] > alpha_thresh and start is None:
            start = idx
        elif px[3] <= alpha_thresh and start is not None:
            runs.append((start, idx - 1))
            start = None
    if start is not None:
        runs.append((start, len(pixels) - 1))
    return runs


def _detect_dominant_body_rgb(im: Image.Image) -> tuple[int, int, int]:
    """Find the most representative mid-tone body color (excluding dark ink outlines & white glints)."""
    w, h = im.size
    buckets: Counter[tuple[int, int, int]] = Counter()
    samples: dict[tuple[int, int, int], list[tuple[int, int, int]]] = {}
    for y in range(h):
        for x in range(w):
            r, g, b, a = im.getpixel((x, y))
            if a <= 128:
                continue
            luma = r + g + b
            if luma < 90 or luma > 720:
                continue
            key = (r // 24, g // 24, b // 24)
            buckets[key] += 1
            samples.setdefault(key, []).append((r, g, b))
    if not buckets:
        # Fall back to any opaque pixel
        all_px = [
            im.getpixel((x, y))[:3]
            for y in range(h)
            for x in range(w)
            if im.getpixel((x, y))[3] > 128
        ]
        if not all_px:
            return (128, 128, 128)
        all_px.sort(key=lambda c: c[0] + c[1] + c[2])
        return all_px[len(all_px) // 2]
    best_key = buckets.most_common(1)[0][0]
    pts = samples[best_key]
    return (
        round(sum(p[0] for p in pts) / len(pts)),
        round(sum(p[1] for p in pts) / len(pts)),
        round(sum(p[2] for p in pts) / len(pts)),
    )


def _strip_outline(
    line: list[tuple[int, int, int, int]],
    a: int,
    b: int,
    idx: int,
    fallback: tuple[int, int, int],
    thresh: int = 88,
) -> tuple[int, int, int]:
    px = line[idx]
    if not _is_dark_outline(px, thresh):
        return px[:3]
    for step in range(1, 6):
        for cand in (idx + step, idx - step):
            if (
                a <= cand <= b
                and line[cand][3] > 128
                and not _is_dark_outline(line[cand], thresh)
            ):
                return line[cand][:3]
    return fallback


def _neutral_row_fill(
    line: list[tuple[int, int, int, int]],
    a: int,
    b: int,
    dominant: tuple[int, int, int],
    tol: int = 165,
) -> tuple[int, int, int]:
    """Choose a clean interior color on this row for back/sides (never eyes/glints/ink outlines)."""
    dr, dg, db = dominant
    inner = [
        p[:3]
        for p in line[a : b + 1]
        if p[3] > 128 and not _is_dark_outline(p, 85) and (p[0] + p[1] + p[2]) < 720
    ]
    if not inner:
        return dominant
    close = [
        c for c in inner if (abs(c[0] - dr) + abs(c[1] - dg) + abs(c[2] - db)) < tol
    ]
    pool = close if close else inner
    # Median by luma for clean uniform back shading
    pool.sort(key=lambda c: c[0] + c[1] + c[2])
    return pool[len(pool) // 2]


def _is_emissive_accent(rgb: tuple[int, int, int]) -> bool:
    """Detect tiny intensely saturated bright pixels (glowing eyes/flames/energy cores)."""
    r, g, b = rgb
    mx = max(r, g, b)
    mn = min(r, g, b)
    return mx >= 235 and (mx - mn) >= 120


def load_logical_sprite(
    npc_id: int,
    *,
    frame: int = 0,
    cols: int = 1,
    rows: int | None = None,
    col_idx: int = 0,
    max_dim: int = 56,
    flip_x: bool = False,
    rotate_90_cw: int = 0,
) -> Image.Image:
    """Extract one vanilla NPC frame at authentic Terraria 1:1 logical pixel resolution (2x source -> 1 voxel)."""
    p = ROOT / f"vanilla-resource/Images/NPC_{npc_id}.png"
    with Image.open(p) as raw:
        im = raw.convert("RGBA")

    # Known multi-column sheets in Terraria 1.4.8.5
    if rows is None:
        if npc_id == 696:  # PalworldFoxsparksDistressed (384x1242 -> 6 cols x 27 rows)
            cols, rows = 6, 27
        elif npc_id == 594:  # WindyBalloon (256x76 -> 8 cols x 1 row)
            cols, rows = 8, 1
        else:
            fc = load_vanilla_frame_counts()
            rows = max(1, fc.get(npc_id, 1))

    fw = max(1, im.width // max(1, cols))
    fh = max(1, im.height // max(1, rows))
    row_idx = max(0, min(rows - 1, frame))
    crop = im.crop((col_idx * fw, row_idx * fh, (col_idx + 1) * fw, (row_idx + 1) * fh))
    if (
        npc_id == 302
    ):  # SlimeMasked: vanilla draws mask/tail over a Blue/Green Slime body!
        with Image.open(ROOT / "vanilla-resource/Images/NPC_1.png") as raw_slime:
            sl_im = raw_slime.convert("RGBA")
            sl_f = sl_im.crop((0, 0, sl_im.width, sl_im.height // 2))
            # Tint vanilla grayscale NPC_1 slime to classic Terraria translucent sky-blue
            sl_tinted = Image.new("RGBA", sl_f.size, (0, 0, 0, 0))
            for sy in range(sl_f.height):
                for sx in range(sl_f.width):
                    r, g, b, a = sl_f.getpixel((sx, sy))
                    if a > 64:
                        sl_tinted.putpixel(
                            (sx, sy),
                            (
                                round(r * 0.15),
                                round(g * 0.55),
                                min(255, round(b * 0.98)),
                                255,
                            ),
                        )
            canvas = Image.new(
                "RGBA",
                (max(crop.width, sl_tinted.width), max(crop.height, sl_tinted.height)),
                (0, 0, 0, 0),
            )
            canvas.alpha_composite(
                sl_tinted,
                (
                    (canvas.width - sl_tinted.width) // 2,
                    canvas.height - sl_tinted.height,
                ),
            )
            canvas.alpha_composite(
                crop, ((canvas.width - crop.width) // 2, canvas.height - crop.height)
            )
            crop = canvas
    bbox = crop.getbbox()
    if bbox:
        crop = crop.crop(bbox)
    if flip_x:
        crop = crop.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
    for _ in range(rotate_90_cw % 4):
        crop = crop.transpose(Image.Transpose.ROTATE_270)

    # Terraria sprites are authored on a 2x2 pixel grid -> downsample by 2 for standard/large sprites,
    # while keeping full 1:1 resolution on tiny sprites (<=24px like TorchGod / small orbs / bees).
    w, h = crop.size
    step = 2 if max(w, h) > 24 else 1
    while max(w // step, h // step) > max_dim:
        step += 1

    # Crisp logical sampling at center of each 2x2 Terraria pixel block (preserves pixel art edges!)
    nw = max(4, (w + step - 1) // step)
    nh = max(4, (h + step - 1) // step)
    out = Image.new("RGBA", (nw, nh), (0, 0, 0, 0))
    for ny in range(nh):
        sy0 = ny * step
        sy1 = min(h, sy0 + step)
        for nx in range(nw):
            sx0 = nx * step
            sx1 = min(w, sx0 + step)
            # Pick opaque pixel closest to block center (preferring non-transparent majority)
            opaque = []
            for sy in range(sy0, sy1):
                for sx in range(sx0, sx1):
                    px = crop.getpixel((sx, sy))
                    if px[3] > 128:
                        opaque.append(px)
            if len(opaque) * 2 >= (sx1 - sx0) * (sy1 - sy0):
                # Prefer the exact center-ish sample (Terraria 2x2 blocks are identical!)
                out.putpixel((nx, ny), opaque[len(opaque) // 2])
    bbox2 = out.getbbox()
    if bbox2:
        out = out.crop(bbox2)
    return out


def _put_rgb255(
    part: VoxelPart,
    x: int,
    y: int,
    z: int,
    rgb: tuple[int, int, int],
    *,
    bright: bool = False,
) -> None:
    part.put(x, y, z, _to_rgb01(rgb), bright=bright)


def _add_paired_wings(
    rig: CharacterRig,
    im: Image.Image,
    dominant: tuple[int, int, int],
    *,
    pivot_x: int,
    wing_span: int,
    wing_y_frac: float = 0.55,
    wing_sweep_z: int = 4,
    wing_z_offset: int = -1,
) -> None:
    """Attach sweeping paired 3D WingL & WingR sampled directly from the sprite's wing hues."""
    w, h = im.size
    wing_colors: list[tuple[int, int, int]] = []
    for sy in range(max(1, round(h * 0.60))):
        for sx in range(w):
            px = im.getpixel((sx, sy))
            if px[3] > 128 and not _is_dark_outline(px, 85):
                wing_colors.append(px[:3])
    if not wing_colors:
        wing_colors = [dominant]
    wing_colors.sort(key=lambda c: c[0] + c[1] + c[2])
    w_dark = wing_colors[len(wing_colors) // 5]
    w_mid = wing_colors[len(wing_colors) // 2]
    w_hi = wing_colors[min(len(wing_colors) - 1, (len(wing_colors) * 4) // 5)]

    pivot_y = max(3, round(h * wing_y_frac))
    wing_r = VoxelPart("WingR", (float(pivot_x), float(pivot_y), float(wing_z_offset)))
    chord = max(4, min(14, round(h * 0.36)))
    for dx in range(wing_span):
        t = dx / max(1, wing_span - 1)
        wx = pivot_x + dx
        top_y = pivot_y + round(wing_span * 0.52 * math.sin(t * math.pi * 0.78))
        bot_y = top_y - max(2, round(chord * (1.0 - 0.55 * t)))
        wz_off = wing_z_offset - round(t * wing_sweep_z)
        for wy in range(bot_y, top_y + 1):
            if wy == top_y or dx == wing_span - 1:
                col_w = _darken255(w_dark, 0.72)
            elif wy >= top_y - 2:
                col_w = w_hi
            elif (dx + wy) % 5 == 0:
                col_w = w_dark
            else:
                col_w = w_mid
            _put_rgb255(wing_r, wx, wy, wz_off, col_w)
            if t < 0.45:
                _put_rgb255(wing_r, wx, wy, wz_off - 1, _darken255(col_w, 0.90))
    rig.add_mirrored_pair("Wing", wing_r)


def sculpt_side_3d(
    name: str,
    im: Image.Image,
    *,
    facing: Literal["left", "right"] = "left",
    max_half_x: int = 8,
    thickness_ratio: float = 0.44,
    split_legs_frac: float = 0.0,
    leg_spread: int = 2,
    wing_span: int = 0,
    wing_y_frac: float = 0.52,
    wing_sweep_z: int = 4,
    emissive_accents: bool = True,
) -> CharacterRig:
    """Sculpt a side-view Terraria sprite into a true 3D creature facing +Z (symmetric in ±X).

    - Horizontal sprite axis -> longitudinal Z (head at +Z, tail at -Z).
    - Vertical sprite axis -> vertical Y (bottom at Y=0).
    - Lateral ±X thickness follows a smooth superellipse of the local column span, with
      optional paired left/right leg splitting in the lower leg band and swept 3D WingL/WingR!
    """
    rig = CharacterRig(name)
    body = rig.add_part("Body", (0.0, 0.0, 0.0))
    w, h = im.size
    dominant = _detect_dominant_body_rgb(im)
    cz = (
        w // 2
    )  # Integer center avoids Python round(n + 0.5) banker's-rounding slit gaps!

    # Compute smoothed column vertical span envelope for organic longitudinal tapering
    raw_spans: list[int] = []
    for sx in range(w):
        col = [im.getpixel((sx, sy)) for sy in range(h)]
        runs = _solid_runs(col)
        raw_spans.append(max((b - a + 1 for a, b in runs), default=0))
    col_spans: list[float] = []
    for i in range(w):
        nbrs = [
            raw_spans[j]
            for j in range(max(0, i - 1), min(w, i + 2))
            if raw_spans[j] > 0
        ]
        col_spans.append(sum(nbrs) / len(nbrs) if nbrs else 0.0)
    peak_span = max(1.0, max(col_spans))
    leg_cut_y = round(h * split_legs_frac)

    for sx in range(w):
        col = [im.getpixel((sx, sy)) for sy in range(h)]
        runs = _solid_runs(col)
        if not runs:
            continue
        # Facing left means sx=0 is front (+Z), sx=w-1 is back (-Z)
        wz = (cz - sx) if facing == "left" else (sx - cz)
        for a, b in runs:
            span = b - a + 1
            run_bot_wy = h - 1 - b
            run_top_wy = h - 1 - a
            # Local body thickness scales smoothly with vertical span & longitudinal fullness
            env = min(float(span), col_spans[sx], peak_span * 0.85)
            local_max_x = min(
                max_half_x,
                max(1, round(env * thickness_ratio)),
            )
            for sy in range(a, b + 1):
                px = col[sy]
                if px[3] <= 128:
                    continue
                wy = h - 1 - sy
                # Normalized position within vertical run [-1..+1]
                v_norm = (2.0 * sy - a - b) / max(1.0, float(span))
                profile = math.sqrt(max(0.0, 1.0 - min(0.96, v_norm * v_norm * 0.92)))
                rgb_outer = px[:3]
                rgb_inner = _strip_outline(col, a, b, sy, dominant)
                glow = emissive_accents and _is_emissive_accent(rgb_outer)

                # Split lower leg pixels into paired Left (-X) & Right (+X) 3D legs!
                # Works both for detached leg runs AND legs connected to a quadruped torso!
                in_leg_band = (
                    split_legs_frac > 0.0
                    and wy <= leg_cut_y
                    and run_bot_wy <= 3
                    and (run_top_wy <= leg_cut_y + 2 or wy <= max(2, leg_cut_y - 2))
                )
                if in_leg_band:
                    leg_r = 1
                    lx_off = max(leg_spread, min(max_half_x - 1, leg_spread))
                    for side in (-1, 1):
                        lx = side * lx_off
                        for dx in range(-leg_r, leg_r + 1):
                            is_flank = (side > 0 and dx == leg_r) or (
                                side < 0 and dx == -leg_r
                            )
                            _put_rgb255(
                                body,
                                lx + dx,
                                wy,
                                wz,
                                rgb_outer if is_flank else rgb_inner,
                                bright=glow and is_flank,
                            )
                else:
                    hx = max(1, round(profile * local_max_x))
                    for dx in range(-hx, hx + 1):
                        if abs(dx) == hx:
                            _put_rgb255(body, dx, wy, wz, rgb_outer, bright=glow)
                        else:
                            shade = 1.0 if wy > h * 0.45 else 0.92
                            _put_rgb255(
                                body,
                                dx,
                                wy,
                                wz,
                                _darken255(rgb_inner, shade),
                                bright=False,
                            )

    if wing_span > 0:
        pivot_x = max(2, min(max_half_x, round(max_half_x * 0.72)))
        _add_paired_wings(
            rig,
            im,
            dominant,
            pivot_x=pivot_x,
            wing_span=wing_span,
            wing_y_frac=wing_y_frac,
            wing_sweep_z=wing_sweep_z,
            wing_z_offset=0,
        )
    return rig


def sculpt_front_3d(
    name: str,
    im: Image.Image,
    *,
    max_half_z: int = 8,
    depth_ratio: float = 0.44,
    back_rgb: tuple[int, int, int] | None = None,
    emissive_accents: bool = True,
    tripod_leg_frac: float = 0.0,
    wing_span: int = 0,
    wing_y_frac: float = 0.58,
    wing_sweep_z: int = 4,
) -> CharacterRig:
    """Sculpt a front-facing upright monster/titan/mimic/spirit into true 3D (facing +Z).

    - Horizontal sprite axis -> X (centered).
    - Vertical sprite axis -> Y (bottom at Y=0).
    - Depth ±Z follows a smooth per-run superellipse profile with front-only face/eye
      protection and clean neutral interior back/side color wrap (zero outline stripes).
    - Optional `tripod_leg_frac` fans 3-legged walkers (MartianWalker) into true 3D Z-depth!
    """
    rig = CharacterRig(name)
    body = rig.add_part("Body", (0.0, 0.0, 0.0))
    w, h = im.size
    cx = w // 2  # Integer center avoids banker's-rounding gaps!
    dominant = back_rgb if back_rgb is not None else _detect_dominant_body_rgb(im)
    tripod_cut = round(h * tripod_leg_frac)

    for sy in range(h):
        row = [im.getpixel((sx, sy)) for sx in range(w)]
        runs = _solid_runs(row)
        if not runs:
            continue
        wy = h - 1 - sy
        # Gentle vertical dome taper at very top crown
        v_taper = 1.0
        if sy < 4:
            v_taper = 0.65 + 0.35 * (sy / 4.0)
        for run_idx, (a, b) in enumerate(runs):
            span = b - a + 1
            rcx = (a + b) * 0.5
            rad_x = max(1.0, span * 0.5)
            local_max_z = min(max_half_z, max(1, round(span * depth_ratio * v_taper)))
            z_shift = 0
            if tripod_cut > 0 and wy < tripod_cut and len(runs) >= 2:
                # Fan tripod legs smoothly in Z from top joint (0) down to foot (±5)!
                foot_t = 1.0 - (wy / max(1.0, float(tripod_cut)))
                if len(runs) == 3:
                    z_shift = round((5.0 if run_idx == 1 else -3.5) * foot_t)
                else:
                    z_shift = round((3.0 if rcx < cx else -3.0) * foot_t)
            row_back = _neutral_row_fill(row, a, b, dominant)
            row_back_dark = _darken255(row_back, 0.86)
            for sx in range(a, b + 1):
                px = row[sx]
                if px[3] <= 128:
                    continue
                wx = sx - cx
                nx = max(-1.0, min(1.0, (sx - rcx) / rad_x))
                hz = max(
                    1, round(math.sqrt(max(0.0, 1.0 - nx * nx * 0.90)) * local_max_z)
                )
                rgb_front = px[:3]
                rgb_side = _strip_outline(row, a, b, sx, row_back)
                glow = emissive_accents and _is_emissive_accent(rgb_front)

                for dz in range(-hz, hz + 1):
                    if dz == hz:
                        # Exact vanilla front artwork (eyes, mouth, emblems, crisp outline)
                        _put_rgb255(body, wx, wy, z_shift + dz, rgb_front, bright=glow)
                    elif dz > 0:
                        # Front flank bevel: strip dark outline bleed, keep crisp armor/trim hues
                        _put_rgb255(body, wx, wy, z_shift + dz, rgb_side)
                    else:
                        # Clean neutral back hemisphere (eyes/mouths NEVER clone onto back!)
                        col_b = row_back_dark if (wx + wy) % 4 == 0 else row_back
                        _put_rgb255(body, wx, wy, z_shift + dz, col_b)
    if wing_span > 0:
        pivot_x = max(2, min(8, round(w * 0.28)))
        _add_paired_wings(
            rig,
            im,
            dominant,
            pivot_x=pivot_x,
            wing_span=wing_span,
            wing_y_frac=wing_y_frac,
            wing_sweep_z=wing_sweep_z,
            wing_z_offset=-2,
        )
    return rig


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


def sculpt_slime_revolve(
    name: str,
    im: Image.Image,
    *,
    wing_span: int = 0,
    emissive_accents: bool = True,
    iridescent: Literal["none", "rainbow", "shimmer"] = "none",
) -> CharacterRig:
    """Sculpt a Terraria Slime by 360° dome revolution while keeping crisp front/top accessories."""
    rig = sculpt_revolve_y(
        name, im, front_face_overlay=True, emissive_accents=emissive_accents
    )
    if iridescent != "none":
        part = rig.parts[0]
        ys = [k[1] for k in part.cells]
        y_min, y_max = min(ys), max(ys)
        y_span = max(1, y_max - y_min)
        for coord, (rgb, bright) in list(part.cells.items()):
            x, y, z = coord
            lum = 0.299 * rgb[0] + 0.587 * rgb[1] + 0.114 * rgb[2]
            if iridescent == "rainbow":
                hue = (
                    (y - y_min) / y_span * 0.85 + (math.atan2(x, z) / math.tau) * 0.35
                ) % 1.0
                tinted = _hsv_to_rgb01(hue, 0.72, min(1.0, 0.42 + lum * 0.62))
            else:
                hue = (0.56 + ((y - y_min) / y_span) * 0.24 + (x * 0.012)) % 1.0
                tinted = _hsv_to_rgb01(hue, 0.45, min(1.0, 0.48 + lum * 0.54))
            part.cells[coord] = (tinted, bright)
    if wing_span > 0:
        dominant = _detect_dominant_body_rgb(im)
        w, _ = im.size
        _add_paired_wings(
            rig,
            im,
            dominant,
            pivot_x=max(3, round(w * 0.36)),
            wing_span=wing_span,
            wing_y_frac=0.58,
            wing_sweep_z=3,
            wing_z_offset=-2,
        )
    return rig


def sculpt_revolve_y(
    name: str,
    im: Image.Image,
    *,
    front_face_overlay: bool = True,
    emissive_accents: bool = True,
    smooth_sphere: bool = False,
) -> CharacterRig:
    """Sculpt a radially symmetric Terraria sprite (cells, orbs, snowmen, probes) by 360° Y-lathe."""
    rig = CharacterRig(name)
    body = rig.add_part("Body", (0.0, 0.0, 0.0))
    w, h = im.size
    dominant = _detect_dominant_body_rgb(im)

    if smooth_sphere:
        rad = max(6.0, max(w, h) * 0.5)
        r_int = math.ceil(rad)
        cy = r_int + 1
        scx, scy = (w - 1) * 0.5, (h - 1) * 0.5
        s_rad = max(1.0, min(w, h) * 0.5)
        for dx in range(-r_int, r_int + 1):
            for dy in range(-r_int, r_int + 1):
                for dz in range(-r_int, r_int + 1):
                    d = math.sqrt(dx * dx + dy * dy + dz * dz)
                    if d > rad + 0.15:
                        continue
                    frac = min(0.95, d / max(0.5, rad))
                    sx = max(
                        0,
                        min(
                            w - 1,
                            round(scx + frac * s_rad * (1 if dx >= 0 else -1) * 0.7),
                        ),
                    )
                    sy = max(0, min(h - 1, round(scy - dy * (s_rad / rad))))
                    px = im.getpixel((sx, sy))
                    rgb = (
                        px[:3]
                        if px[3] > 128 and not _is_dark_outline(px, 60)
                        else dominant
                    )
                    glow = emissive_accents and (
                        _is_emissive_accent(rgb) or frac < 0.72
                    )
                    _put_rgb255(body, dx, cy + dy, dz, rgb, bright=glow)
        return rig

    for sy in range(h):
        row = [im.getpixel((sx, sy)) for sx in range(w)]
        runs = _solid_runs(row)
        if not runs:
            continue
        wy = h - 1 - sy
        a, b = runs[0][0], runs[-1][1]
        rcx = (a + b) * 0.5
        rad = max(0.8, (b - a + 1) * 0.5)
        r_int = math.ceil(rad)
        fill_mid = _neutral_row_fill(row, a, b, dominant)
        for dx in range(-r_int, r_int + 1):
            for dz in range(-r_int, r_int + 1):
                dist = math.sqrt(dx * dx + dz * dz)
                if dist > rad + 0.15:
                    continue
                sx = max(a, min(b, round(rcx + dx)))
                px = row[sx]
                if px[3] <= 128:
                    rgb = fill_mid
                    glow = False
                elif front_face_overlay and dz >= 0 and dist >= rad - 1.35:
                    rgb = px[:3]
                    glow = emissive_accents and _is_emissive_accent(rgb)
                else:
                    # Sample radially from center outward so concentric rings/flames revolve 360°!
                    r_sx = max(a, min(b, round(rcx + (dist if dx >= 0 else -dist))))
                    r_px = row[r_sx]
                    rgb = (
                        _strip_outline(row, a, b, r_sx, fill_mid)
                        if r_px[3] > 128
                        else fill_mid
                    )
                    glow = emissive_accents and _is_emissive_accent(rgb)
                _put_rgb255(body, dx, wy, dz, rgb, bright=glow)
    return rig


def sculpt_worm_tube(
    name: str,
    im: Image.Image,
    *,
    max_radius: int = 8,
    body_width_frac: float = 0.62,
    emissive_accents: bool = True,
) -> CharacterRig:
    """Sculpt a top-down vertical worm / Wyvern / Dragon segment into a true 3D tubular segment along +Z -> -Z.

    - Vertical sprite axis (top = front, bottom = back) -> longitudinal Z (+Z front, -Z back).
    - Central spine width revolves smoothly into a round 3D cylinder around Y = cy.
    - Lateral appendages (pincers, mandibles, fins, ribs, Wyvern legs/whiskers) project crisply in 3D ±X!
    """
    rig = CharacterRig(name)
    body = rig.add_part("Body", (0.0, 0.0, 0.0))
    w, h = im.size
    cx = w // 2
    cz = h // 2
    dominant = _detect_dominant_body_rgb(im)
    belly = _darken255(dominant, 0.82)

    # Estimate central core radius from median row span
    spans = []
    for sy in range(h):
        row = [im.getpixel((sx, sy)) for sx in range(w)]
        runs = _solid_runs(row)
        if runs:
            spans.append(runs[-1][1] - runs[0][0] + 1)
    core_half = min(
        max_radius,
        max(
            3,
            round(
                (sorted(spans)[len(spans) // 2] if spans else 8) * 0.5 * body_width_frac
            ),
        ),
    )
    cy = core_half + 2

    for sy in range(h):
        row = [im.getpixel((sx, sy)) for sx in range(w)]
        runs = _solid_runs(row)
        if not runs:
            continue
        wz = cz - sy  # top of sprite (sy=0) -> +Z front!
        row_fill = _neutral_row_fill(row, runs[0][0], runs[-1][1], dominant)
        row_belly = _darken255(row_fill, 0.84)
        for a, b in runs:
            span = b - a + 1
            for sx in range(a, b + 1):
                px = row[sx]
                if px[3] <= 128:
                    continue
                wx = sx - cx
                rgb_top = px[:3]
                rgb_side = _strip_outline(row, a, b, sx, row_fill)
                glow = emissive_accents and _is_emissive_accent(rgb_top)

                if abs(wx) <= core_half + 1:
                    # Cylindrical worm/dragon cross-section in (wx, wy) tapering cleanly on narrow tails!
                    rad_local = min(core_half + 1, max(1, round(span * 0.46)))
                    nx = max(-1.0, min(1.0, wx / max(1.0, float(rad_local))))
                    hy = max(
                        1, round(math.sqrt(max(0.0, 1.0 - nx * nx * 0.92)) * rad_local)
                    )
                    for dy in range(-hy, hy + 1):
                        if dy == hy:
                            _put_rgb255(body, wx, cy + dy, wz, rgb_top, bright=glow)
                        elif dy >= 0:
                            _put_rgb255(body, wx, cy + dy, wz, rgb_side)
                        else:
                            _put_rgb255(
                                body, wx, cy + dy, wz, row_belly if dy > -hy else belly
                            )
                else:
                    # Protruding mandibles, horns, Wyvern claws/whiskers, dorsal fins!
                    for dy in (-1, 0, 1):
                        _put_rgb255(
                            body,
                            wx,
                            cy + dy,
                            wz,
                            rgb_top if dy == 1 else rgb_side,
                            bright=glow and dy == 1,
                        )
    return rig


def compute_world_voxel_size(
    im: Image.Image, *, target_height_m: float | None = None
) -> float:
    """Compute realistic Terraria3D world scale (meters/voxel) matching 0.041m standard pixel density."""
    _, h = im.size
    if target_height_m is not None:
        return max(0.024, min(0.085, target_height_m / max(4, h)))
    # Native 0.041m per Terraria logical pixel (exact parity with Player & Town NPCs!)
    # Gently compress only for towering >55px tall sprites so they stay well-proportioned
    if h > 56:
        return round(0.041 * (56.0 / h), 4)
    return 0.041
