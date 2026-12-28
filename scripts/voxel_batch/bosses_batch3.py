"""blender -b --python-exit-code 1 -P scripts/voxel_batch/bosses_batch3.py

Build Boss Batch 3 (All 14 remaining Event Bosses & Celestial Pillars from BossCatalog):
- Pumpkin Moon: MourningWood (325), Pumpking (327 + PumpkingCloak)
- Frost Moon: Everscream (344), IceQueen (345), SantaNK1 (346)
- Martian Madness: MartianSaucer (392)
- Pirate Invasion: PirateShip / Flying Dutchman (491)
- Old One's Army: Betsy (551 + Extra_81 spread 3D dragon wings), DarkMage (564), Ogre (576)
- Lunar Events: SolarPillar (517), VortexPillar (422), NebulaPillar (507), StardustPillar (493)

Preview-only stage: outputs .blend, .glb, party/front/side/back/compare renders,
and interactive review.html to .godot/bosses-batch3/ for visual approval before packing.
"""

import base64
import io
import json
import math
import os
import subprocess
import sys
from collections import deque
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
OUT = ROOT / ".godot/bosses-batch3"

# (name, npc_id, cols, rows, col_idx, row_idx, max_dim, mode, voxel_scale, back_rgb)
BOSSES = [
    ("MourningWood", 325, 1, 10, 0, 0, 52, "tree_monster", 0.10, (78, 66, 94)),
    ("Pumpking", 327, 1, 12, 0, 4, 56, "pumpking", 0.095, (206, 106, 22)),
    ("Everscream", 344, 1, 10, 0, 0, 52, "everscream", 0.10, (34, 96, 56)),
    ("IceQueen", 345, 1, 6, 0, 0, 52, "front_wings", 0.10, (166, 214, 240)),
    ("SantaNK1", 346, 1, 9, 0, 0, 48, "santa_tank", 0.10, (176, 42, 42)),
    ("MartianSaucer", 392, 1, 4, 0, 0, 52, "ufo_revolve", 0.10, (132, 142, 156)),
    ("PirateShip", 491, 1, 1, 0, 0, 62, "pirate_ship", 0.09, (110, 74, 44)),
    ("Betsy", 551, 1, 11, 0, 0, 50, "betsy_dragon", 0.10, (148, 38, 56)),
    ("DarkMage", 564, 5, 9, 0, 0, 42, "dark_mage", 0.095, (104, 84, 156)),
    ("Ogre", 576, 5, 10, 0, 0, 48, "ogre_brute", 0.10, (98, 150, 182)),
    ("SolarPillar", 517, 1, 1, 0, 0, 56, "celestial_pillar", 0.095, (138, 86, 62)),
    ("VortexPillar", 422, 1, 1, 0, 0, 56, "celestial_pillar", 0.095, (112, 110, 86)),
    ("NebulaPillar", 507, 1, 1, 0, 0, 56, "celestial_pillar", 0.095, (112, 82, 120)),
    ("StardustPillar", 493, 1, 1, 0, 0, 56, "celestial_pillar", 0.095, (94, 106, 138)),
]


def _load_image_rgba(rel_path):
    from PIL import Image

    with Image.open(ROOT / "vanilla-resource/Images" / rel_path) as im:
        return im.convert("RGBA")


def _crop_and_quantize(im, max_dim):
    bbox = im.getbbox()
    if bbox:
        im = im.crop(bbox)
    w, h = im.size
    scale = max(1, math.ceil(max(w, h) / max_dim))
    return im.resize((max(8, w // scale), max(8, h // scale)), 0)


def load_boss_frame(npc_id, cols, rows, col_idx, row_idx, max_dim, mode="default"):
    """Load and downsample the authoritative vanilla frame (compositing cloak where vanilla draws layers)."""
    from PIL import Image

    im = _load_image_rgba(f"NPC_{npc_id}.png")
    fw = im.width // cols
    fh = im.height // rows
    f = im.crop((col_idx * fw, row_idx * fh, (col_idx + 1) * fw, (row_idx + 1) * fh))

    if mode == "pumpking":
        # Vanilla Main.cs draws PumpkingCloak (1x5, frame 0) centered 80px below NPC_327 center.
        cloak = _load_image_rgba("PumpkingCloak.png")
        cl_fh = cloak.height // 5
        cl0 = cloak.crop((0, 0, cloak.width, cl_fh))
        comp = Image.new("RGBA", (220, 260), (0, 0, 0, 0))
        comp.alpha_composite(cl0, (110 - cl0.width // 2, 160 - cl0.height // 2))
        comp.alpha_composite(f, (110 - f.width // 2, 80 - f.height // 2))
        return _crop_and_quantize(comp, max_dim)

    return _crop_and_quantize(f, max_dim)


def load_reference_image(npc_id, cols, rows, col_idx, row_idx, mode="default"):
    """Load high-res reference preview (including Betsy's wings from Extra_81/82 as drawn in Main.cs)."""
    from PIL import Image

    if mode == "betsy_dragon":
        body_sheet = _load_image_rgba("NPC_551.png")
        body = body_sheet.crop((0, 0, body_sheet.width, body_sheet.height // 11))
        w81 = _load_image_rgba("Extra_81.png")
        w82 = _load_image_rgba("Extra_82.png")
        fw1, fh1 = w81.width // 2, w81.height // 5
        fw2, fh2 = w82.width // 2, w82.height // 5
        front_wing = w81.crop((0, 0, fw1, fh1))
        back_wing = w82.crop((0, 0, fw2, fh2))
        canvas = Image.new("RGBA", (600, 440), (0, 0, 0, 0))
        ox, oy = 140, 200
        canvas.alpha_composite(back_wing, (ox + 230 - 16, oy + 52 - 176))
        canvas.alpha_composite(body, (ox, oy))
        canvas.alpha_composite(front_wing, (ox + 171 - 215, oy + 44 - 170))
        bb = canvas.getbbox()
        return canvas.crop(bb) if bb else canvas
    return load_boss_frame(npc_id, cols, rows, col_idx, row_idx, max_dim=200, mode=mode)


def _is_dark_outline(px, thresh=95):
    return px[3] > 128 and (px[0] + px[1] + px[2]) < thresh


def _strip_outline_color(row_px, a, b, idx, fallback_rgb, thresh=95):
    """If row_px[idx] is a dark 2D silhouette outline, pick nearest non-outline interior pixel in [a..b]."""
    c = row_px[idx]
    if not _is_dark_outline(c, thresh):
        return c[:3]
    for step in range(1, 5):
        for cand_i in (idx + step, idx - step):
            if (
                a <= cand_i <= b
                and row_px[cand_i][3] > 128
                and not _is_dark_outline(row_px[cand_i], thresh)
            ):
                return row_px[cand_i][:3]
    return fallback_rgb


def _keep_largest_component_2d(q, alpha_thresh=128):
    w, h = q.size
    mask = [[q.getpixel((x, y))[3] > alpha_thresh for x in range(w)] for y in range(h)]
    visited = [[False] * w for _ in range(h)]
    comps = []
    for y in range(h):
        for x in range(w):
            if not mask[y][x] or visited[y][x]:
                continue
            comp = []
            dq = deque([(x, y)])
            visited[y][x] = True
            while dq:
                cx, cy = dq.popleft()
                comp.append((cx, cy))
                for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    nx, ny = cx + dx, cy + dy
                    if (
                        0 <= nx < w
                        and 0 <= ny < h
                        and mask[ny][nx]
                        and not visited[ny][nx]
                    ):
                        visited[ny][nx] = True
                        dq.append((nx, ny))
            comps.append(comp)
    return set(max(comps, key=len)) if comps else set()


def _find_components_2d(q, alpha_thresh=128):
    w, h = q.size
    mask = [[q.getpixel((x, y))[3] > alpha_thresh for x in range(w)] for y in range(h)]
    visited = [[False] * w for _ in range(h)]
    comps = []
    for y in range(h):
        for x in range(w):
            if not mask[y][x] or visited[y][x]:
                continue
            comp = []
            dq = deque([(x, y)])
            visited[y][x] = True
            while dq:
                cx, cy = dq.popleft()
                comp.append((cx, cy))
                for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    nx, ny = cx + dx, cy + dy
                    if (
                        0 <= nx < w
                        and 0 <= ny < h
                        and mask[ny][nx]
                        and not visited[ny][nx]
                    ):
                        visited[ny][nx] = True
                        dq.append((nx, ny))
            comps.append(comp)
    comps.sort(key=len, reverse=True)
    return comps


def _row_fill(row, a, b, idx):
    inner = [
        row[i]
        for i in range(a + 2, b - 1)
        if row[i][3] > 128 and not _is_dark_outline(row[i], 85)
    ]
    if not inner:
        inner = [row[i] for i in range(a + 1, b) if row[i][3] > 128]
    if not inner:
        return row[idx]
    t = (idx - a) / max(1, b - a)
    return inner[min(len(inner) - 1, max(0, round(t * (len(inner) - 1))))]


def _closest_neutral_fill(row_px, a, b, back_rgb, tol=135, min_luma=95):
    """Pick a clean interior body color near back_rgb (never dark outline pixels or glowing eyes)."""
    br, bg, bb = back_rgb
    cands = [
        p
        for p in row_px[a : b + 1]
        if p[3] > 128
        and (p[0] + p[1] + p[2]) >= min_luma
        and (abs(p[0] - br) + abs(p[1] - bg) + abs(p[2] - bb)) < tol
    ]
    if cands:
        return cands[len(cands) // 2]
    return (br, bg, bb, 255)


def _darken(rgb, factor=0.82):
    return (
        max(0, min(255, round(rgb[0] * factor))),
        max(0, min(255, round(rgb[1] * factor))),
        max(0, min(255, round(rgb[2] * factor))),
    )


def _solid_runs(row_px, alpha_thresh=128):
    runs = []
    start = None
    for i, px in enumerate(row_px):
        if px[3] > alpha_thresh and start is None:
            start = i
        elif px[3] <= alpha_thresh and start is not None:
            runs.append((start, i - 1))
            start = None
    if start is not None:
        runs.append((start, len(row_px) - 1))
    return runs


def _sculpt_tree_monster(q, back_rgb):
    """Mourning Wood: gnarled tapering trunk with front-only face + 3D splayed dead branches."""
    w, h = q.size
    cx, cy = w // 2, h // 2
    occ = {}
    bark_hi = back_rgb
    bark_lo = _darken(back_rgb, 0.74)
    for y in range(h):
        row_px = [q.getpixel((x, y)) for x in range(w)]
        wy = h - 1 - y - cy
        y_frac = y / max(1, h - 1)
        # Trunk tapers gently toward upper crown branches
        trunk_cap = round(w * (0.18 + 0.16 * y_frac))
        for a, b in _solid_runs(row_px):
            span = b - a + 1
            for x in range(a, b + 1):
                c = row_px[x]
                wx = x - cx
                dist_c = abs(wx)
                norm = (2 * x - a - b) / max(1, span)
                rad = math.sqrt(max(0.0, 1.0 - norm * norm))
                if dist_c <= w * 0.22:
                    depth = min(span, max(6, trunk_cap))
                    z_off = 0
                else:
                    depth = min(span, 5)
                    if y > h * 0.44:
                        z_off = round(min(4.0, (dist_c - w * 0.22) * 0.24))
                    else:
                        z_off = round(2.5 * math.sin(wx * 0.35 + y * 0.22))
                half = max(1, round(rad * depth / 2.0))
                fill = _closest_neutral_fill(
                    row_px, a, b, bark_hi, tol=120, min_luma=110
                )[:3]
                for dz in range(-half, half + 1):
                    if dist_c <= w * 0.22:
                        if dz == half:
                            col = c[:3]
                        else:
                            # Vertical bark ridges on sides & back
                            col = bark_lo if (wx + dz) % 3 == 0 else fill
                    else:
                        col = (
                            _strip_outline_color(row_px, a, b, x, bark_hi, thresh=75)
                            if abs(dz) < half
                            else c[:3]
                        )
                    occ[(wx, wy, z_off + dz)] = col
    return occ


def _sculpt_pumpking(q, back_rgb):
    """Pumpking (NPC_327 f4 + PumpkingCloak): smooth 360-deg spherical ribbed pumpkin over pleated cloak."""
    w, h = q.size
    cx, cy = w // 2, h // 2
    occ = {}
    cloak_rgb = (64, 56, 92)
    stem_rgb = (68, 118, 34)
    head_cut = round(h * 0.49)
    stem_cut = round(h * 0.12)
    head_mid = (stem_cut + head_cut) / 2.0
    head_half_h = max(1.0, (head_cut - stem_cut) / 2.0)

    for y in range(h):
        row_px = [q.getpixel((x, y)) for x in range(w)]
        wy = h - 1 - y - cy
        runs = _solid_runs(row_px)
        if not runs:
            continue
        if y < stem_cut:
            for a, b in runs:
                span = b - a + 1
                for x in range(a, b + 1):
                    norm = (2 * x - a - b) / max(1, span)
                    half = max(
                        1,
                        round(
                            math.sqrt(max(0.0, 1.0 - norm * norm)) * min(span, 5) / 2.0
                        ),
                    )
                    fill = _closest_neutral_fill(
                        row_px, a, b, stem_rgb, tol=120, min_luma=80
                    )[:3]
                    for dz in range(-half, half + 1):
                        occ[(x - cx, wy, dz)] = row_px[x][:3] if dz == half else fill
        elif y < head_cut:
            # Smooth vertical-ellipsoid spherical pumpkin (curves roundly at top crown & chin collar!)
            a, b = runs[0][0], runs[-1][1]
            span = b - a + 1
            rcx = (a + b) / 2.0
            rad_x = max(1.0, span / 2.0)
            vy = max(-1.0, min(1.0, (y - head_mid) / (head_half_h * 1.02)))
            z_ellip = math.sqrt(max(0.22, 1.0 - vy * vy * 0.68))
            orange_fill = _closest_neutral_fill(
                row_px, a, b, back_rgb, tol=115, min_luma=140
            )[:3]
            rib_dark = _darken(orange_fill, 0.76)
            for x in range(a, b + 1):
                c = row_px[x]
                if c[3] <= 128:
                    continue
                norm = max(-1.0, min(1.0, (x - rcx) / rad_x))
                half = max(
                    1, round(math.sqrt(max(0.0, 1.0 - norm * norm)) * rad_x * z_ellip)
                )
                wx = x - cx
                for dz in range(-half, half + 1):
                    if dz == half:
                        col = c[:3]
                    else:
                        ang = math.atan2(wx, dz)
                        col = (
                            rib_dark if abs(math.sin(ang * 4.0)) < 0.22 else orange_fill
                        )
                    occ[(wx, wy, dz)] = col
        else:
            # Pleated dark-violet cloak: tapers neatly into the neck collar & flares cleanly toward hem
            a, b = runs[0][0], runs[-1][1]
            span = b - a + 1
            rcx = (a + b) / 2.0
            rad_x = max(1.0, span / 2.0)
            t_cloak = (y - head_cut) / max(1, h - 1 - head_cut)
            depth_r = min(rad_x, max(6.0, w * (0.28 + 0.12 * t_cloak)))
            cloth_fill = _closest_neutral_fill(
                row_px, a, b, cloak_rgb, tol=110, min_luma=105
            )[:3]
            fold_dark = _darken(cloth_fill, 0.76)
            for x in range(a, b + 1):
                c = row_px[x]
                if c[3] <= 128:
                    continue
                norm = max(-1.0, min(1.0, (x - rcx) / rad_x))
                half = max(1, round(math.sqrt(max(0.0, 1.0 - norm * norm)) * depth_r))
                wx = x - cx
                for dz in range(-half, half + 1):
                    if dz == half:
                        col = c[:3]
                    else:
                        ang = math.atan2(wx, dz)
                        col = (
                            fold_dark if abs(math.sin(ang * 5.0)) < 0.24 else cloth_fill
                        )
                    occ[(wx, wy, dz)] = col
    return occ


def _sculpt_everscream(q, back_rgb):
    """Everscream: 360-degree conical Christmas pine tree with front face + curved wooden branch arms."""
    w, h = q.size
    cx, cy = w // 2, h // 2
    occ = {}
    pine_base = back_rgb
    pine_dark = _darken(pine_base, 0.76)
    for y in range(h):
        row_px = [q.getpixel((x, y)) for x in range(w)]
        wy = h - 1 - y - cy
        y_frac = y / max(1, h - 1)
        pine_half = max(2.0, min(w * 0.34, (y_frac * 0.44 + 0.04) * w))
        for a, b in _solid_runs(row_px):
            span = b - a + 1
            for x in range(a, b + 1):
                c = row_px[x]
                wx = x - cx
                dist_c = abs(wx)
                r0, g0, _b0 = c[:3]
                is_wood_arm = dist_c > pine_half and (r0 > g0 + 10) and y_frac < 0.72
                if is_wood_arm:
                    norm = (2 * x - a - b) / max(1, span)
                    half = max(
                        1,
                        round(
                            math.sqrt(max(0.0, 1.0 - norm * norm)) * min(span, 5) / 2.0
                        ),
                    )
                    z_off = round(min(4.0, (dist_c - pine_half) * 0.32))
                    for dz in range(-half, half + 1):
                        occ[(wx, wy, z_off + dz)] = c[:3]
                else:
                    norm = max(-1.0, min(1.0, wx / max(1.0, pine_half)))
                    rad = math.sqrt(max(0.0, 1.0 - norm * norm))
                    depth = min(span, round(pine_half * 1.85))
                    half = max(1, round(rad * depth / 2.0))
                    in_face = 0.24 <= y_frac <= 0.48 and dist_c <= w * 0.16
                    fill = _closest_neutral_fill(
                        row_px, a, b, pine_base, tol=115, min_luma=105
                    )[:3]
                    for dz in range(-half, half + 1):
                        if dz == half:
                            col = c[:3]
                        elif in_face:
                            col = fill
                        else:
                            if (
                                abs(dz) >= half - 1
                                and y_frac > 0.46
                                and ((wx * 7 + y * 13 + dz * 11) % 31 == 0)
                            ):
                                col = (238, 212, 76) if (y % 2 == 0) else (226, 66, 66)
                            else:
                                col = pine_dark if (wx + dz + y) % 3 == 0 else fill
                        occ[(wx, wy, dz)] = col
    return occ


def _sculpt_front_wings(q, back_rgb):
    """Ice Queen: plump crystalline core + slender gracefully swept crystalline wing-sleeves."""
    w, h = q.size
    cx, cy = w // 2, h // 2
    occ = {}
    ice_hi = back_rgb
    ice_mid = _darken(back_rgb, 0.86)
    for y in range(h):
        row_px = [q.getpixel((x, y)) for x in range(w)]
        wy = h - 1 - y - cy
        for a, b in _solid_runs(row_px):
            span = b - a + 1
            for x in range(a, b + 1):
                c = row_px[x]
                wx = x - cx
                dist_c = abs(wx)
                norm = (2 * x - a - b) / max(1, span)
                rad = math.sqrt(max(0.0, 1.0 - norm * norm))
                if dist_c > w * 0.16:
                    depth = min(span, 4)
                    z_off = -round((dist_c - w * 0.16) * 0.22)
                    half = max(1, round(rad * depth / 2.0))
                    for dz in range(-half, half + 1):
                        occ[(wx, wy, z_off + dz)] = c[:3]
                else:
                    depth = min(span, 14)
                    half = max(1, round(rad * depth / 2.0))
                    fill = _closest_neutral_fill(
                        row_px, a, b, ice_hi, tol=120, min_luma=340
                    )[:3]
                    for dz in range(-half, half + 1):
                        if dz == half:
                            col = c[:3]
                        else:
                            col = ice_mid if (wx + y) % 4 == 0 else fill
                        occ[(wx, wy, dz)] = col
    return occ


def _sculpt_santa_tank(q, back_rgb):
    """Santa-NK1: side-profile mech-tank facing left (-x -> +Z) with twin treads & clean outline-stripped front."""
    w, h = q.size
    cx, cy = w // 2, h // 2
    occ = {}
    steel_dark = (62, 68, 78)
    steel_mid = (126, 134, 148)
    for y in range(h):
        row_px = [q.getpixel((x, y)) for x in range(w)]
        wy = h - 1 - y - cy
        y_frac = y / max(1, h - 1)
        runs = _solid_runs(row_px)
        if not runs:
            continue
        a, b = runs[0][0], runs[-1][1]
        span = b - a + 1

        if y_frac >= 0.74:
            # Twin parallel armored caterpillar treads
            for sx in range(a, b + 1):
                c = row_px[sx]
                if c[3] <= 128:
                    continue
                wz = cx - sx
                clean_c = _strip_outline_color(row_px, a, b, sx, steel_mid, thresh=85)
                for side in (-1, 1):
                    for dx in range(5, 11):
                        if dx == 10:
                            px_c = c[:3]  # authentic tread/roller detail on outer side
                        elif dx == 5:
                            px_c = clean_c
                        else:
                            px_c = steel_dark if (y % 2 == 0) else steel_mid
                        occ[(side * dx, wy, wz)] = px_c
                if a + 2 <= sx <= b - 2 and y_frac <= 0.90:
                    for dx in range(-4, 5):
                        occ[(dx, wy, wz)] = steel_mid if y_frac < 0.80 else steel_dark
        else:
            rcx = (a + b) / 2.0
            rad_z = max(1.0, span / 2.0)
            max_hx = 9 if y_frac >= 0.44 else (8 if y_frac >= 0.16 else 6)
            for sx in range(a, b + 1):
                c = row_px[sx]
                if c[3] <= 128:
                    continue
                wz = cx - sx
                norm = max(-1.0, min(1.0, (sx - rcx) / rad_z))
                rad = math.sqrt(max(0.0, 1.0 - (norm * norm) * 0.88))
                hx = max(1, round(rad * min(max_hx, rad_z * 0.82)))
                # Dual Gatling guns at front-lower torso (x=±5..8) + clean red armored chest between
                is_gatling = 0.56 <= y_frac <= 0.73 and sx < a + span * 0.34
                if is_gatling:
                    gun_c = _strip_outline_color(row_px, a, b, sx, steel_mid, thresh=85)
                    for side in (-1, 1):
                        for dx in range(4, 9):
                            occ[(side * dx, wy, wz)] = c[:3] if dx == 8 else gun_c
                    if sx >= a + span * 0.16:
                        for dx in range(-3, 4):
                            occ[(dx, wy, wz)] = back_rgb
                    continue
                # Strip 2D dark outline pixels when painting front (+Z) & back (-Z) surfaces so no dark stripes cross face/beard!
                front_clean = _strip_outline_color(
                    row_px, a, b, sx, back_rgb, thresh=145
                )
                fill = _row_fill(row_px, a, b, sx)[:3]
                for dx in range(-hx, hx + 1):
                    if abs(dx) == hx and (a + 2 < sx < b - 2):
                        col = c[:3]  # crisp side-profile pixel art on flanks
                    elif sx <= a + 3 or sx >= b - 3:
                        col = front_clean  # clean red hat / peach face / fluffy white beard on front!
                    else:
                        col = fill
                    occ[(dx, wy, wz)] = col
    # Stamp Santa-NK1's fierce glowing amber-yellow robotic eyes cleanly on the front face!
    eye_y = h - 1 - round(h * 0.25) - cy
    front_zs = [z for (x, y, z) in occ if y == eye_y and abs(x) <= 4]
    if front_zs:
        fz = max(front_zs)
        for side in (-1, 1):
            for ex in (2, 3):
                occ[(side * ex, eye_y, fz)] = (255, 206, 48)
                occ[(side * ex, eye_y + 1, fz)] = (90, 42, 24)
    return occ


def _sculpt_ufo_revolve(q, back_rgb):
    """Martian Saucer: true 360-degree circular UFO projecting clean hull/dome/green lights onto all 4 sides."""
    w, h = q.size
    cy = h // 2
    keep = _keep_largest_component_2d(q)
    # Clean spark & dark-outline pixels from sampling rows so outer rim stays sleek metallic silver-cyan
    clean_rows = []
    for y in range(h):
        row = []
        for x in range(w):
            px = q.getpixel((x, y)) if (x, y) in keep else (0, 0, 0, 0)
            # Filter out tiny orange-yellow damage spark pixels on the saucer rim
            if px[3] > 128 and px[0] > 175 and px[1] > 75 and px[2] < 75:
                px = (146, 158, 174, 255)
            row.append(px)
        clean_rows.append(row)

    occ = {}
    for y in range(h):
        row_px = clean_rows[y]
        wy = h - 1 - y - cy
        xs = [x for x in range(w) if row_px[x][3] > 128]
        if not xs:
            continue
        a, b = xs[0], xs[-1]
        rcx = (a + b) / 2.0
        rad_max = max(1.0, (b - a) / 2.0)
        ri = math.ceil(rad_max)
        hull_fill = _closest_neutral_fill(
            row_px, a, b, back_rgb, tol=140, min_luma=160
        )[:3]
        for wx in range(-ri, ri + 1):
            for wz in range(-ri, ri + 1):
                r = math.hypot(wx, wz)
                if r > rad_max + 0.25:
                    continue
                # Project onto whichever cardinal axis faces outward (front/back uses wx, left/right uses wz)!
                # This reproduces the exact vanilla UFO dome, green lights, blue pipes & silver hull on all 4 sides!
                u = wx if abs(wz) >= abs(wx) else wz
                sx = max(a, min(b, round(rcx + u)))
                if r >= rad_max - 1.2:
                    # Smooth metallic rim around the saucer's sharp perimeter (never black outline)
                    col = _strip_outline_color(row_px, a, b, sx, hull_fill, thresh=110)
                else:
                    c = row_px[sx]
                    col = (
                        _strip_outline_color(row_px, a, b, sx, hull_fill, thresh=90)
                        if c[3] > 128
                        else hull_fill
                    )
                occ[(wx, wy, wz)] = col
    return occ


def _sculpt_pirate_ship(q, _back_rgb):
    """Flying Dutchman (NPC_491): 3D voxel pirate galleon facing right (+x -> +Z bow, -x -> -Z stern)."""
    w, h = q.size
    cx, cy = w // 2, h // 2
    occ = {}
    deck_wood = (92, 62, 38)
    wood_trim = (122, 82, 48)
    sail_cloth = (212, 198, 168)
    hull_y0 = round(h * 0.56)

    for y in range(h):
        row_px = [q.getpixel((x, y)) for x in range(w)]
        wy = h - 1 - y - cy
        runs = _solid_runs(row_px)
        if not runs:
            continue

        if y >= hull_y0:
            a, b = runs[0][0], runs[-1][1]
            span = max(1, b - a)
            for sx in range(a, b + 1):
                c = row_px[sx]
                if c[3] <= 128:
                    continue
                wz = sx - cx
                t_bow = (sx - a) / span
                if t_bow > 0.72:
                    taper = max(0.18, 1.0 - ((t_bow - 0.72) / 0.28) ** 1.35)
                    hx = max(1, round(9 * taper))
                elif t_bow < 0.14:
                    taper = 0.78 + 0.22 * (t_bow / 0.14)
                    hx = max(2, round(9 * taper))
                else:
                    hx = 9
                keel_frac = (y - hull_y0) / max(1, h - 1 - hull_y0)
                if keel_frac > 0.75:
                    hx = max(1, round(hx * (1.0 - (keel_frac - 0.75) * 1.4)))
                clean_c = _strip_outline_color(row_px, a, b, sx, wood_trim, thresh=75)
                for dx in range(-hx, hx + 1):
                    is_side = abs(dx) >= hx - 1 or t_bow > 0.86 or t_bow < 0.05
                    if not is_side and keel_frac < 0.22 and 0.20 < t_bow < 0.76:
                        continue
                    occ[(dx, wy, wz)] = (
                        (c[:3] if abs(dx) == hx else clean_c) if is_side else deck_wood
                    )
        else:
            for a, b in runs:
                span = b - a + 1
                for sx in range(a, b + 1):
                    c = row_px[sx]
                    wz = sx - cx
                    r0, g0, b0 = c[:3]
                    is_bright_sail = (r0 + g0 + b0) > 390 and abs(r0 - b0) < 85
                    if span >= 5 and is_bright_sail:
                        # Wide cross-yardarm & sails visible cleanly from front & 3/4 views!
                        hx = 8
                        for dx in range(-hx, hx + 1):
                            occ[(dx, wy, wz)] = (
                                c[:3] if abs(dx) >= hx - 1 else sail_cloth
                            )
                    elif span >= 6 and y > h * 0.20:
                        # Crow's nests & yardarms
                        hx = 5
                        for dx in range(-hx, hx + 1):
                            occ[(dx, wy, wz)] = c[:3]
                    else:
                        hx = 1 if span <= 3 else 2
                        for dx in range(-hx, hx + 1):
                            occ[(dx, wy, wz)] = c[:3]
    return occ


def _sculpt_betsy_dragon(q, back_rgb):
    """Betsy (NPC_551 f0 + Extra_81 f0 tall soaring dragon wings): majestic 3D wyvern facing +Z."""
    w, h = q.size
    cx, cy = w // 2, h // 2
    occ = {}

    # 1. Muscular crimson dragon body along longitudinal Z axis (faces right -> +x is +Z forward)
    for sx in range(w):
        col_px = [q.getpixel((sx, sy)) for sy in range(h)]
        wz = sx - cx
        t_fwd = sx / max(1, w - 1)
        for sy, c in enumerate(col_px):
            if c[3] <= 128:
                continue
            a = b = sy
            while a > 0 and col_px[a - 1][3] > 128:
                a -= 1
            while b < h - 1 and col_px[b + 1][3] > 128:
                b += 1
            span = b - a + 1
            norm = (2 * sy - a - b) / max(1, span)
            rad = math.sqrt(max(0.0, 1.0 - norm * norm))
            max_w = 6 if t_fwd < 0.30 else (14 if t_fwd < 0.78 else 11)
            depth = min(span, max_w)
            half = max(1, round(rad * depth / 2.0))
            fill = _row_fill(col_px, a, b, sy)[:3]
            clean_c = _strip_outline_color(col_px, a, b, sy, back_rgb, thresh=90)
            wy = h - 1 - sy - cy
            if 0.30 <= t_fwd <= 0.56 and sy > h * 0.64:
                for side in (-1, 1):
                    for dx in range(2, 6):
                        occ[(side * dx, wy, wz)] = c[:3] if dx == 5 else fill
            else:
                for dx in range(-half, half + 1):
                    if abs(dx) == half:
                        col = c[:3]
                    elif sx >= w - 4:
                        col = clean_c
                    else:
                        col = fill
                    occ[(dx, wy, wz)] = col

    # 2. Twin majestic SOARING dragon wings from vanilla Extra_81 frame 0 (tall arched dragon wings!)
    w81 = _load_image_rgba("Extra_81.png")
    fw, fh = w81.width // 2, w81.height // 5
    wing_raw = w81.crop((0, 0, fw, fh))
    wing_q = _crop_and_quantize(wing_raw, 36)
    ww, wh = wing_q.size
    # Attach high at Betsy's upper shoulders so wings arch proudly ABOVE & OUT from her back!
    shoulder_y = (h - 1 - round(h * 0.42)) - cy
    shoulder_z = round(w * 0.64) - cx
    for wy_px in range(wh):
        row_w = [wing_q.getpixel((x, wy_px)) for x in range(ww)]
        runs = _solid_runs(row_w)
        if not runs:
            continue
        wa, wb = runs[0][0], runs[-1][1]
        for wx_px in range(ww):
            c = row_w[wx_px]
            if c[3] <= 128:
                continue
            u = (ww - 1) - wx_px  # outward span from shoulder root
            v = (wh - 1) - wy_px  # vertical soar height above shoulder
            x_out = 4 + round(u * 0.94)
            y_pos = shoulder_y + round(v * 0.88 - 2)
            z_pos = shoulder_z - round(u * 0.28 + max(0, v - 8) * 0.10)
            # Keep vibrant purple membrane & crimson wing-bone ribs (strip dark outline on interior faces)
            r0, _g0, b0 = c[:3]
            is_bone = r0 > b0 + 30
            col_clean = _strip_outline_color(
                row_w, wa, wb, wx_px, (132, 44, 118), thresh=95
            )
            z_span = (-1, 0, 1) if is_bone else (0, 1)
            for side in (-1, 1):
                for dz in z_span:
                    occ[(side * x_out, y_pos, z_pos + dz)] = (
                        c[:3] if dz == z_span[-1] else col_clean
                    )
    return occ


def _sculpt_dark_mage(q, back_rgb):
    """Dark Mage (NPC_564): hooded wizard atop a 3D floating open spellbook + 3 orbiting rune stones."""
    w, h = q.size
    cx, cy = w // 2, h // 2
    comps = _find_components_2d(q)
    main_comp = set(comps[0]) if comps else set()
    orbit_comps = comps[1:]
    occ = {}
    book_y0 = round(h * 0.66)
    parchment = (216, 210, 224)
    binding = (98, 52, 132)
    robe_hi = back_rgb
    robe_lo = _darken(back_rgb, 0.78)

    for y in range(h):
        row_px = [
            q.getpixel((x, y)) if (x, y) in main_comp else (0, 0, 0, 0)
            for x in range(w)
        ]
        wy = h - 1 - y - cy
        y_frac = y / max(1, book_y0)
        for a, b in _solid_runs(row_px):
            span = b - a + 1
            for x in range(a, b + 1):
                c = row_px[x]
                wx = x - cx
                norm = (2 * x - a - b) / max(1, span)
                rad = math.sqrt(max(0.0, 1.0 - norm * norm))
                if y >= book_y0:
                    half = max(2, round(rad * min(span, 16) / 2.0))
                    is_cover = y >= h - 4
                    fill = binding if is_cover else parchment
                    for dz in range(-half, half + 1):
                        occ[(wx, wy, dz)] = c[:3] if abs(dz) == half else fill
                else:
                    # Taper hood cleanly toward top crown; rich purple wizard cloak on sides & back
                    max_d = round(6 + 7 * min(1.0, y_frac))
                    half = max(1, round(rad * min(span, max_d) / 2.0))
                    fill = _closest_neutral_fill(
                        row_px, a, b, robe_hi, tol=130, min_luma=180
                    )[:3]
                    for dz in range(-half, half + 1):
                        if dz == half:
                            col = c[:3]
                        else:
                            col = robe_lo if (wx + y) % 4 == 0 else fill
                        occ[(wx, wy, dz)] = col

    z_offsets = (5, -4, 3, -5)
    for idx, comp in enumerate(orbit_comps):
        if len(comp) < 4:
            continue
        z_off = z_offsets[idx % len(z_offsets)]
        ys = sorted({p[1] for p in comp})
        for y in ys:
            xs = sorted(x for x, yy in comp if yy == y)
            a, b = xs[0], xs[-1]
            span = b - a + 1
            wy = h - 1 - y - cy
            for x in xs:
                c = q.getpixel((x, y))
                norm = (2 * x - a - b) / max(1, span)
                half = max(
                    1,
                    round(math.sqrt(max(0.0, 1.0 - norm * norm)) * min(span, 5) / 2.0),
                )
                for dz in range(-half, half + 1):
                    occ[(x - cx, wy, z_off + dz)] = c[:3]
    return occ


def _sculpt_ogre_brute(q, back_rgb):
    """Ogre (NPC_576): hulking blue ogre facing right (+x -> +Z) with clean front face, paired legs & right-hand club."""
    w, h = q.size
    cx, cy = w // 2, h // 2
    occ = {}
    club_x0 = round(w * 0.56)
    club_y0 = round(h * 0.56)
    leg_y0 = round(h * 0.78)
    skin_hi = back_rgb
    skin_lo = _darken(back_rgb, 0.80)

    for y in range(h):
        row_px = [q.getpixel((x, y)) for x in range(w)]
        wy = h - 1 - y - cy
        y_frac = y / max(1, h - 1)
        body_xs = [
            x
            for x in range(w)
            if row_px[x][3] > 128 and not (x >= club_x0 and y >= club_y0)
        ]
        club_xs = [
            x
            for x in range(w)
            if row_px[x][3] > 128 and (x >= club_x0 and y >= club_y0)
        ]

        if body_xs:
            a, b = body_xs[0], body_xs[-1]
            span = b - a + 1
            rcx = (a + b) / 2.0
            rad_z = max(1.0, span / 2.0)
            max_hx = 7 if y_frac < 0.28 else (10 if y_frac < 0.76 else 8)
            body_fill = _closest_neutral_fill(
                row_px, a, b, skin_hi, tol=125, min_luma=180
            )[:3]
            for sx in body_xs:
                c = row_px[sx]
                wz = sx - cx
                norm = max(-1.0, min(1.0, (sx - rcx) / rad_z))
                rad = math.sqrt(max(0.0, 1.0 - (norm * norm) * 0.85))
                hx = max(1, round(rad * min(max_hx, rad_z * 0.85)))
                # Strip 2D dark outline when painting front (+Z) & back (-Z) surfaces!
                clean_c = _strip_outline_color(row_px, a, b, sx, body_fill, thresh=155)
                if y >= leg_y0:
                    for side in (-1, 1):
                        for dx in range(2, 8):
                            if dx == 7 and (a + 2 < sx < b - 2):
                                col = c[:3]
                            elif sx <= a + 2 or sx >= b - 2:
                                col = clean_c
                            else:
                                col = body_fill
                            occ[(side * dx, wy, wz)] = col
                else:
                    for dx in range(-hx, hx + 1):
                        if abs(dx) == hx and (a + 2 < sx < b - 2):
                            col = c[:3]
                        elif sx <= a + 3 or sx >= b - 3:
                            col = clean_c
                        else:
                            col = skin_lo if (dx + y) % 5 == 0 else body_fill
                        occ[(dx, wy, wz)] = col

        if club_xs:
            for sx in club_xs:
                c = row_px[sx]
                wz = sx - cx
                col_px = [q.getpixel((sx, sy)) for sy in range(club_y0, h)]
                ys_c = [club_y0 + i for i, px in enumerate(col_px) if px[3] > 128]
                if not ys_c:
                    continue
                cy_mid = (ys_c[0] + ys_c[-1]) / 2.0
                c_rad = max(1.0, (ys_c[-1] - ys_c[0]) / 2.0)
                norm = max(-1.0, min(1.0, (y - cy_mid) / c_rad))
                half_x = max(
                    1, round(math.sqrt(max(0.0, 1.0 - norm * norm)) * min(c_rad, 4.0))
                )
                wood_clean = _strip_outline_color(
                    row_px, club_xs[0], club_xs[-1], sx, (132, 84, 52), thresh=90
                )
                for dx in range(-half_x, half_x + 1):
                    occ[(8 + dx, wy, wz)] = c[:3] if abs(dx) == half_x else wood_clean

    # Stamp Ogre's fierce glowing eyes & twin ivory tusks cleanly on his broad front face (+Z)
    eye_y = h - 1 - round(h * 0.14) - cy
    tusk_y = h - 1 - round(h * 0.25) - cy
    eye_zs = [z for (x, y, z) in occ if y == eye_y and abs(x) <= 4]
    if eye_zs:
        fz = max(eye_zs)
        for side in (-1, 1):
            occ[(side * 3, eye_y, fz)] = (242, 236, 212)
            occ[(side * 2, eye_y, fz)] = (42, 34, 48)
    tusk_zs = [z for (x, y, z) in occ if y == tusk_y and abs(x) <= 4]
    if tusk_zs:
        fz = max(tusk_zs)
        for side in (-1, 1):
            occ[(side * 3, tusk_y, fz + 1)] = (240, 236, 224)
            occ[(side * 3, tusk_y + 1, fz + 1)] = (240, 236, 224)
    return occ


def _sculpt_celestial_pillar(q, back_rgb):
    """Celestial Pillars (Solar/Vortex/Nebula/Stardust): crisp 360-deg obelisk with 8 distinct radial crown spires."""
    w, h = q.size
    cy = h // 2
    occ = {}
    crown_y1 = round(h * 0.17)

    # Sample bright elemental crown colors (top 17% of sprite) for the 8 distinct radial spires
    crown_palette = []
    for y in range(crown_y1):
        row = [q.getpixel((x, y)) for x in range(w)]
        bright = [p[:3] for p in row if p[3] > 128 and (p[0] + p[1] + p[2]) >= 180]
        crown_palette.append(bright if bright else [back_rgb])

    # Determine obelisk shoulder radius right below the crown
    shoulder_row = [q.getpixel((x, crown_y1 + 2)) for x in range(w)]
    s_xs = [x for x in range(w) if shoulder_row[x][3] > 128]
    crown_ring_r = max(4.0, (s_xs[-1] - s_xs[0]) * 0.40) if s_xs else 6.0

    # 1. Build 8 crisp, individually separated tapering elemental spires in a 360-degree ring on top!
    num_spires = 8
    for si in range(num_spires):
        ang = si * (2.0 * math.pi / num_spires)
        # Alternate slightly taller and shorter spires for an organic alien crown silhouette
        spire_h = crown_y1 if (si % 2 == 0) else max(4, round(crown_y1 * 0.78))
        for step in range(spire_h):
            y = crown_y1 - 1 - step
            wy = h - 1 - y - cy
            t = step / max(1, spire_h - 1)  # 0 at base -> 1 at tip
            # Spires flare slightly outward then curve inward like horns/flames
            r_cur = crown_ring_r * (1.0 + 0.16 * math.sin(t * math.pi))
            sx_c = round(math.cos(ang) * r_cur)
            sz_c = round(math.sin(ang) * r_cur)
            rad_s = 1 if t < 0.65 else 0
            pal = crown_palette[min(len(crown_palette) - 1, y)]
            col = pal[min(len(pal) - 1, round(t * (len(pal) - 1)))]
            for dx in range(-rad_s, rad_s + 1):
                for dz in range(-rad_s, rad_s + 1):
                    if abs(dx) + abs(dz) <= rad_s + (1 if t < 0.3 else 0):
                        occ[(sx_c + dx, wy, sz_c + dz)] = col

    # 2. Main 360-degree floating alien stone monolith (strip black outlines so stone & glowing accents pop!)
    for y in range(crown_y1, h):
        row_px = [q.getpixel((x, y)) for x in range(w)]
        wy = h - 1 - y - cy
        runs = _solid_runs(row_px)
        if not runs:
            continue
        a, b = runs[0][0], runs[-1][1]
        rad_max = max(1.0, (b - a) / 2.0)
        ri = math.ceil(rad_max)
        stone_fill = _closest_neutral_fill(
            row_px, a, b, back_rgb, tol=135, min_luma=135
        )[:3]
        for wx in range(-ri, ri + 1):
            for wz in range(-ri, ri + 1):
                r = math.hypot(wx, wz)
                if r > rad_max + 0.2:
                    continue
                if r >= rad_max - 1.5:
                    ang = math.atan2(wx, wz)
                    u = abs(((ang + math.pi) % math.pi) / math.pi)
                    # Sample interior [a+1 .. b-1] so outer 2D black outline never darkens the column!
                    ia, ib = min(b, a + 1), max(a, b - 1)
                    sx = max(ia, min(ib, round(ia + u * (ib - ia))))
                    c = row_px[sx]
                    if c[3] <= 128 or _is_dark_outline(c, 90):
                        col = stone_fill
                    else:
                        col = c[:3]
                else:
                    col = stone_fill
                occ[(wx, wy, wz)] = col
    return occ


SCULPTORS = {
    "tree_monster": _sculpt_tree_monster,
    "pumpking": _sculpt_pumpking,
    "everscream": _sculpt_everscream,
    "front_wings": _sculpt_front_wings,
    "santa_tank": _sculpt_santa_tank,
    "ufo_revolve": _sculpt_ufo_revolve,
    "pirate_ship": _sculpt_pirate_ship,
    "betsy_dragon": _sculpt_betsy_dragon,
    "dark_mage": _sculpt_dark_mage,
    "ogre_brute": _sculpt_ogre_brute,
    "celestial_pillar": _sculpt_celestial_pillar,
}


def build_boss(rig, spec):
    import bmesh
    import bpy

    name, npc_id, cols, rows, col_idx, row_idx, max_dim, mode, voxel_scale, back_rgb = (
        spec
    )
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete()
    for mesh in list(bpy.data.meshes):
        if mesh.users == 0:
            bpy.data.meshes.remove(mesh)

    q = load_boss_frame(npc_id, cols, rows, col_idx, row_idx, max_dim, mode=mode)
    occ = SCULPTORS[mode](q, back_rgb)

    mesh = bpy.data.meshes.new(name)
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(rig.mat)
    bm = bmesh.new()
    clayer = bm.loops.layers.color.new("Color")

    DIRS = [
        ((1, 0, 0), [(1, 0, 0), (1, 1, 0), (1, 1, 1), (1, 0, 1)]),
        ((-1, 0, 0), [(0, 0, 1), (0, 1, 1), (0, 1, 0), (0, 0, 0)]),
        ((0, 1, 0), [(0, 1, 0), (0, 1, 1), (1, 1, 1), (1, 1, 0)]),
        ((0, -1, 0), [(0, 0, 1), (0, 0, 0), (1, 0, 0), (1, 0, 1)]),
        ((0, 0, 1), [(0, 0, 1), (1, 0, 1), (1, 1, 1), (0, 1, 1)]),
        ((0, 0, -1), [(1, 0, 0), (0, 0, 0), (0, 1, 0), (1, 1, 0)]),
    ]
    lin_cache = {}
    s = voxel_scale
    for (x, y, z), rgb in occ.items():
        if rgb not in lin_cache:
            lin_cache[rgb] = (
                rig.linear(rgb[0] / 255.0),
                rig.linear(rgb[1] / 255.0),
                rig.linear(rgb[2] / 255.0),
                1.0,
            )
        col = lin_cache[rgb]
        for (dx, dy, dz), corners in DIRS:
            if (x + dx, y + dy, z + dz) in occ:
                continue
            verts = [
                bm.verts.new(((x + cx0) * s, -(z + cz0) * s, (y + cy0) * s))
                for cx0, cy0, cz0 in corners
            ]
            face = bm.faces.new(verts)
            for loop in face.loops:
                loop[clayer] = col

    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bm.to_mesh(mesh)
    bm.free()

    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT / f"{name}.blend"))
    bpy.ops.export_scene.gltf(filepath=str(OUT / f"{name}.glb"), export_format="GLB")
    print(
        f"Exported Boss Batch 3: {name} ({len(occ)} voxels, {len(mesh.polygons)} quads)",
        flush=True,
    )


def render_preview():
    from PIL import Image, ImageDraw

    names = [s[0] for s in BOSSES]
    (OUT / "project.godot").write_text(
        'config_version=5\n[application]\nconfig/name="bosses-batch3"\n'
    )
    (OUT / "manifest.json").write_text(json.dumps(names))

    # 1. Lineup renderer (2 rows x 7 cols) matching bosses_batch1/2
    (OUT / "render_bosses.gd").write_text("""extends SceneTree
func _initialize():
\tdraw.call_deferred()
func draw():
\tvar resolution := OS.get_environment("T3_CAPTURE_SIZE")
\tif not resolution.is_empty():
\t\tvar dims := resolution.split("x")
\t\troot.borderless = true
\t\troot.size = Vector2i(int(dims[0]), int(dims[1]))
\t\tawait process_frame
\t\tawait process_frame
\tvar names = JSON.parse_string(FileAccess.get_file_as_string("res://manifest.json"))
\tvar cam := Camera3D.new()
\tcam.projection = Camera3D.PROJECTION_ORTHOGONAL
\tcam.size = 20.5
\tcam.position = Vector3(0, 0.0, 32.0)
\troot.add_child(cam)
\tvar env := Environment.new()
\tenv.background_mode = Environment.BG_COLOR
\tenv.background_color = Color("1f2a3c")
\tenv.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
\tenv.ambient_light_color = Color.WHITE
\tenv.ambient_light_energy = 0.58
\tcam.environment = env
\tvar light := DirectionalLight3D.new()
\tlight.light_energy = 0.82
\tlight.rotation_degrees = Vector3(-35, -28, 0)
\troot.add_child(light)
\tvar groups := []
\tfor i in names.size():
\t\tvar doc := GLTFDocument.new()
\t\tvar state := GLTFState.new()
\t\tif doc.append_from_file("res://%s.glb" % names[i], state) != OK:
\t\t\tpush_error(names[i]); quit(1); return
\t\tvar g := Node3D.new()
\t\tvar col: int = i % 7
\t\tvar row: int = int(i / 7)
\t\tg.position = Vector3((col - 3.0) * 6.3, (0.5 - row) * 8.6, 0)
\t\troot.add_child(g)
\t\tvar m := doc.generate_scene(state)
\t\tg.add_child(m)
\t\tfor node in _meshes(m):
\t\t\tfor s in node.mesh.get_surface_count():
\t\t\t\tvar mat: Material = node.mesh.surface_get_material(s)
\t\t\t\tif mat is BaseMaterial3D:
\t\t\t\t\tmat.specular_mode = BaseMaterial3D.SPECULAR_DISABLED
\t\tgroups.append(g)
\tfor shot in [["party", 32.0], ["front", 0.0], ["side", 90.0], ["back", 180.0]]:
\t\tfor g in groups:
\t\t\tg.rotation_degrees = Vector3(0, shot[1], 0)
\t\tawait process_frame
\t\tawait RenderingServer.frame_post_draw
\t\troot.get_texture().get_image().save_png("res://%s.png" % shot[0])
\tquit()
func _meshes(n):
\tvar out := []
\tif n is MeshInstance3D:
\t\tout.append(n)
\tfor c in n.get_children():
\t\tout.append_array(_meshes(c))
\treturn out
""")

    env = dict(os.environ, T3_CAPTURE_SIZE="2100x920")
    subprocess.run(
        [
            "python3",
            str(ROOT / "scripts/godot_offscreen.py"),
            "--timeout",
            "90",
            str(ROOT / "specified_godot/bin/godot.linuxbsd.editor.x86_64.mono"),
            "--path",
            str(OUT),
            "--script",
            "render_bosses.gd",
        ],
        env=env,
        check=True,
    )

    # 2. Individual per-boss 4-angle turntable cards for review.html + labeled compare sheet
    (OUT / "render_cards.gd").write_text("""extends SceneTree
func _initialize():
\tdraw.call_deferred()
func draw():
\tvar resolution := OS.get_environment("T3_CAPTURE_SIZE")
\tif not resolution.is_empty():
\t\tvar dims := resolution.split("x")
\t\troot.borderless = true
\t\troot.size = Vector2i(int(dims[0]), int(dims[1]))
\t\tawait process_frame
\t\tawait process_frame
\tvar names = JSON.parse_string(FileAccess.get_file_as_string("res://manifest.json"))
\tvar cam := Camera3D.new()
\tcam.projection = Camera3D.PROJECTION_ORTHOGONAL
\tcam.position = Vector3(0, 0.0, 20.0)
\troot.add_child(cam)
\tvar env := Environment.new()
\tenv.background_mode = Environment.BG_COLOR
\tenv.background_color = Color("27344a")
\tenv.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
\tenv.ambient_light_color = Color.WHITE
\tenv.ambient_light_energy = 0.58
\tcam.environment = env
\tvar light := DirectionalLight3D.new()
\tlight.light_energy = 0.82
\tlight.rotation_degrees = Vector3(-35, -28, 0)
\troot.add_child(light)
\tDirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path("res://cards"))
\tfor name in names:
\t\tvar doc := GLTFDocument.new()
\t\tvar state := GLTFState.new()
\t\tif doc.append_from_file("res://%s.glb" % name, state) != OK:
\t\t\tpush_error(name); quit(1); return
\t\tvar g := Node3D.new()
\t\troot.add_child(g)
\t\tvar m := doc.generate_scene(state)
\t\tg.add_child(m)
\t\tvar aabb := AABB()
\t\tvar first := true
\t\tfor node in _meshes(m):
\t\t\tvar b: AABB = node.get_aabb()
\t\t\tif first:
\t\t\t\taabb = b; first = false
\t\t\telse:
\t\t\t\taabb = aabb.merge(b)
\t\t\tfor s in node.mesh.get_surface_count():
\t\t\t\tvar mat: Material = node.mesh.surface_get_material(s)
\t\t\t\tif mat is BaseMaterial3D:
\t\t\t\t\tmat.specular_mode = BaseMaterial3D.SPECULAR_DISABLED
\t\tm.position = -aabb.get_center()
\t\tvar diag: float = max(aabb.size.x, max(aabb.size.y, aabb.size.z))
\t\tcam.size = max(3.0, diag * 1.24)
\t\tfor shot in [["front", 0.0], ["q38", 38.0], ["side", 90.0], ["back", 155.0]]:
\t\t\tg.rotation_degrees = Vector3(0, shot[1], 0)
\t\t\tawait process_frame
\t\t\tawait RenderingServer.frame_post_draw
\t\t\troot.get_texture().get_image().save_png("res://cards/%s_%s.png" % [name, shot[0]])
\t\tg.queue_free()
\t\tawait process_frame
\tquit()
func _meshes(n):
\tvar out := []
\tif n is MeshInstance3D:
\t\tout.append(n)
\tfor c in n.get_children():
\t\tout.append_array(_meshes(c))
\treturn out
""")

    env_card = dict(os.environ, T3_CAPTURE_SIZE="240x240")
    subprocess.run(
        [
            "python3",
            str(ROOT / "scripts/godot_offscreen.py"),
            "--timeout",
            "120",
            str(ROOT / "specified_godot/bin/godot.linuxbsd.editor.x86_64.mono"),
            "--path",
            str(OUT),
            "--script",
            "render_cards.gd",
        ],
        env=env_card,
        check=True,
    )

    # 3. Assemble labeled comparison sheet (Original | Front | 38° | Side | 155°) + interactive review.html
    card_sz = 240
    compare_rows = len(BOSSES)
    compare = Image.new(
        "RGBA", (card_sz * 5, compare_rows * card_sz), (20, 29, 44, 255)
    )
    cdraw = ImageDraw.Draw(compare)
    review_data = []
    categories = []

    cat_zh = {
        "MourningWood": "南瓜月",
        "Pumpking": "南瓜月",
        "Everscream": "霜月",
        "IceQueen": "霜月",
        "SantaNK1": "霜月",
        "MartianSaucer": "火星暴乱",
        "PirateShip": "海盗入侵",
        "Betsy": "撒旦军队",
        "DarkMage": "撒旦军队",
        "Ogre": "撒旦军队",
        "SolarPillar": "天界柱",
        "VortexPillar": "天界柱",
        "NebulaPillar": "天界柱",
        "StardustPillar": "天界柱",
    }
    cat_en = {
        "MourningWood": "Pumpkin Moon",
        "Pumpking": "Pumpkin Moon",
        "Everscream": "Frost Moon",
        "IceQueen": "Frost Moon",
        "SantaNK1": "Frost Moon",
        "MartianSaucer": "Martian Madness",
        "PirateShip": "Pirate Invasion",
        "Betsy": "Old One's Army",
        "DarkMage": "Old One's Army",
        "Ogre": "Old One's Army",
        "SolarPillar": "Lunar Events",
        "VortexPillar": "Lunar Events",
        "NebulaPillar": "Lunar Events",
        "StardustPillar": "Lunar Events",
    }

    for row_i, spec in enumerate(BOSSES):
        name, npc_id, cols, rows, ci, ri, _max_dim, mode, _vs, _br = spec
        cat = cat_zh.get(name, "事件Boss")
        if cat not in categories:
            categories.append(cat)

        ref_im = load_reference_image(npc_id, cols, rows, ci, ri, mode=mode)
        ref_panel = Image.new("RGBA", (card_sz, card_sz), (39, 52, 74, 255))
        s = min(
            (card_sz - 28) / max(1, ref_im.width),
            (card_sz - 44) / max(1, ref_im.height),
        )
        rw, rh = max(1, round(ref_im.width * s)), max(1, round(ref_im.height * s))
        ref_scaled = ref_im.resize((rw, rh), Image.NEAREST)
        ref_panel.paste(
            ref_scaled, ((card_sz - rw) // 2, 16 + (card_sz - 24 - rh) // 2), ref_scaled
        )

        views = [ref_panel] + [
            Image.open(OUT / "cards" / f"{name}_{k}.png").convert("RGBA")
            for k in ("front", "q38", "side", "back")
        ]
        strip = Image.new("RGBA", (card_sz * 5, card_sz), (39, 52, 74, 255))
        for j, im_v in enumerate(views):
            strip.paste(im_v, (j * card_sz, 0))
        compare.paste(strip, (0, row_i * card_sz))
        cdraw.text(
            (8, row_i * card_sz + 6),
            f"#{npc_id} {name} [{cat_en.get(name, 'Event')}]",
            fill=(235, 245, 255, 255),
        )
        for j, lbl in enumerate(
            ("Vanilla", "Front (0)", "3/4 (38)", "Side (90)", "Back (155)")
        ):
            if j > 0:
                cdraw.text(
                    (j * card_sz + 8, row_i * card_sz + 6),
                    lbl,
                    fill=(172, 233, 207, 255),
                )

        buf = io.BytesIO()
        strip.save(buf, format="PNG")
        review_data.append(
            [npc_id, name, cat, base64.b64encode(buf.getvalue()).decode("ascii")]
        )

    compare.save(OUT / "compare_all.png")
    half_h = 7 * card_sz
    compare.crop((0, 0, card_sz * 5, half_h)).save(OUT / "compare_part1.png")
    compare.crop((0, half_h, card_sz * 5, compare_rows * card_sz)).save(
        OUT / "compare_part2.png"
    )

    tmpl = (ROOT / "scripts/voxel_batch/review.html").read_text(encoding="utf-8")
    cat_opts = "".join(f"<option>{c}</option>" for c in categories)
    html = (
        tmpl.replace("第三批模型对照", "Boss 第三批（事件首领与天界柱 · 14款）模型对照")
        .replace("/*CATEGORIES*/", cat_opts)
        .replace("/*DATA*/", json.dumps(review_data, ensure_ascii=False))
    )
    (OUT / "review.html").write_text(html, encoding="utf-8")
    print(
        "Rendered Boss Batch 3 v2 previews, compare_part1/2.png, and review.html in",
        OUT,
        flush=True,
    )


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    if "--render-only" in sys.argv:
        render_preview()
        raise SystemExit
    import sculpt_avatar as rig

    for spec in BOSSES:
        build_boss(rig, spec)
