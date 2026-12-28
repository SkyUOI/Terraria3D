"""blender -b --python-exit-code 1 -P scripts/voxel_batch/batch_a_bound_and_parts.py

Build Batch A (21 models closing out 100% of Town NPCs + remaining Boss Parts & DD2 structures):
- 7 Bound / Rescue Town NPCs (matching Town NPC 0.082m 2x2 logical voxel grid & bilateral faces):
  BoundGoblin (105), BoundWizard (106), BoundMechanic (123), WebbedStylist (354),
  SleepingAngler (376), BartenderUnconscious (579), GolferRescue (589)
- 14 Boss Parts & DD2 Event Structures:
  PrimeCannon (128), PrimeSaw (129), PrimeVice (130), PrimeLaser (131),
  GolemFistLeft (247), GolemFistRight (248), Creeper (267), PumpkingBlade (328),
  MartianSaucerTurret (393), MartianSaucerCannon (394), MartianSaucerCore (395),
  PirateShipCannon (492), DD2EterniaCrystal (548), DD2LanePortal (549)

Preview-only stage: outputs .blend, .glb, party/front/side/back/compare renders,
and interactive review.html to .godot/batch-a-study/ for visual approval before packing.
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
OUT = ROOT / ".godot/batch-a-study"

# (name, npc_id, total_frames, frame_idx, max_dim, mode, voxel_scale, back_rgb, group)
MODELS = [
    # --- 7 Bound / Rescue Town NPCs (exact 2x2 logical pixel grid at 0.082m) ---
    (
        "BoundGoblin",
        105,
        1,
        0,
        28,
        "bound_bilateral",
        0.082,
        (82, 138, 149),
        "bound_npc",
    ),
    (
        "BoundWizard",
        106,
        1,
        0,
        32,
        "bound_bilateral",
        0.082,
        (112, 54, 178),
        "bound_npc",
    ),
    (
        "BoundMechanic",
        123,
        1,
        0,
        28,
        "bound_bilateral",
        0.082,
        (198, 92, 34),
        "bound_npc",
    ),
    (
        "WebbedStylist",
        354,
        1,
        0,
        28,
        "bound_bilateral",
        0.082,
        (196, 198, 206),
        "bound_npc",
    ),
    ("SleepingAngler", 376, 2, 0, 28, "lying_npc", 0.082, (168, 142, 108), "bound_npc"),
    (
        "BartenderUnconscious",
        579,
        1,
        0,
        30,
        "lying_npc",
        0.082,
        (148, 118, 96),
        "bound_npc",
    ),
    (
        "GolferRescue",
        589,
        13,
        0,
        28,
        "bound_bilateral",
        0.082,
        (122, 78, 66),
        "bound_npc",
    ),
    # --- 14 Boss Parts & DD2 Event Structures ---
    ("PrimeCannon", 128, 1, 0, 36, "steel_tube", 0.075, (162, 168, 176), "boss_part"),
    ("PrimeSaw", 129, 2, 0, 42, "prime_saw", 0.075, (162, 168, 176), "boss_part"),
    ("PrimeVice", 130, 2, 0, 40, "prime_vice", 0.075, (162, 168, 176), "boss_part"),
    ("PrimeLaser", 131, 1, 0, 34, "steel_tube", 0.075, (162, 168, 176), "boss_part"),
    ("GolemFistLeft", 247, 1, 0, 30, "stone_fist", 0.085, (142, 76, 36), "boss_part"),
    ("GolemFistRight", 248, 1, 0, 30, "stone_fist", 0.085, (142, 76, 36), "boss_part"),
    ("Creeper", 267, 1, 0, 24, "eyeball_sphere", 0.085, (216, 176, 172), "boss_part"),
    (
        "PumpkingBlade",
        328,
        1,
        0,
        46,
        "scythe_blade",
        0.085,
        (186, 192, 202),
        "boss_part",
    ),
    (
        "MartianSaucerTurret",
        393,
        18,
        4,
        24,
        "steel_tube",
        0.075,
        (146, 154, 166),
        "boss_part",
    ),
    (
        "MartianSaucerCannon",
        394,
        8,
        0,
        30,
        "horiz_pod",
        0.075,
        (118, 132, 156),
        "boss_part",
    ),
    (
        "MartianSaucerCore",
        395,
        11,
        0,
        26,
        "reactor_core",
        0.085,
        (118, 146, 172),
        "boss_part",
    ),
    (
        "PirateShipCannon",
        492,
        9,
        0,
        24,
        "cannon_port",
        0.080,
        (74, 72, 76),
        "boss_part",
    ),
    ("DD2EterniaCrystal", 548, 1, 0, 32, "crystal_gem", 0.085, (158, 128, 224), "dd2"),
    ("DD2LanePortal", 549, 8, 0, 52, "portal_arch", 0.095, (142, 62, 188), "dd2"),
]

# Authentic vanilla Town NPC palettes matching scripts/voxel_batch/town_npcs.py
BOUND_NPC_PROFILES = {
    "BoundGoblin": {
        "skin": (82, 138, 149),
        "shadow": (74, 121, 132),
        "eye": (82, 65, 49),
        "white": (239, 227, 123),
        "outline": (24, 35, 42),
        "body": "rope_seated",
        "rope": (148, 86, 42),
        "rope_dark": (108, 56, 24),
        "outfit": (118, 124, 136),
        "pants": (62, 82, 94),
        "ears": True,
        "goggles": True,
    },
    "BoundWizard": {
        "skin": (239, 132, 90),
        "shadow": (214, 90, 49),
        "eye": (82, 64, 48),
        "white": (247, 247, 247),
        "outline": (72, 30, 16),
        "body": "rope_seated",
        "rope": (152, 88, 42),
        "rope_dark": (110, 58, 24),
        "outfit": (112, 48, 176),
        "pants": (86, 36, 144),
        "wizard_hat": True,
        "beard": ((230, 230, 240), (176, 176, 202)),
    },
    "BoundMechanic": {
        "skin": (239, 132, 90),
        "shadow": (214, 90, 49),
        "eye": (2, 139, 218),
        "white": (247, 247, 247),
        "outline": (72, 30, 16),
        "body": "rope_seated",
        "rope": (152, 88, 42),
        "rope_dark": (110, 58, 24),
        "outfit": (176, 52, 42),
        "pants": (42, 76, 148),
        "hair": ((214, 72, 14), (154, 42, 6)),
        "wrench": True,
    },
    "WebbedStylist": {
        "skin": (244, 160, 111),
        "shadow": (209, 123, 78),
        "eye": (6, 96, 78),
        "white": (241, 241, 241),
        "outline": (84, 30, 12),
        "body": "cobweb_cocoon",
        "hair": ((208, 42, 126), (144, 24, 86)),
        "bow": ((42, 114, 186), (26, 72, 128)),
    },
    "GolferRescue": {
        "skin": (122, 78, 66),
        "shadow": (86, 40, 35),
        "eye": (56, 35, 24),
        "white": (247, 247, 247),
        "outline": (37, 19, 11),
        "body": "golfer_standing",
        "cap": ((228, 228, 234), (172, 172, 182)),
        "shirt": (232, 232, 238),
        "vest": (92, 152, 54),
        "pants": (92, 86, 82),
        "shoes": (58, 52, 50),
    },
}


def load_frame(npc_id, total_frames, frame_idx, max_dim, group="boss_part"):
    from PIL import Image

    p = ROOT / f"vanilla-resource/Images/NPC_{npc_id}.png"
    with Image.open(p) as im:
        im = im.convert("RGBA")
        fh = im.height // total_frames
        f = im.crop((0, frame_idx * fh, im.width, (frame_idx + 1) * fh))
    if group == "bound_npc":
        q = f.resize((max(8, f.width // 2), max(8, f.height // 2)), 0)
        bb = q.getbbox()
        return q.crop(bb) if bb else q
    bb = f.getbbox()
    if bb:
        f = f.crop(bb)
    w, h = f.size
    scale = max(2, math.ceil(max(w, h) / max_dim))
    return f.resize((max(8, w // scale), max(8, h // scale)), 0)


def _is_dark_outline(px, thresh=95):
    return px[3] > 128 and (px[0] + px[1] + px[2]) < thresh


def _strip_outline(row_px, a, b, idx, fallback_rgb, thresh=105):
    c = row_px[idx]
    if not _is_dark_outline(c, thresh):
        return c[:3]
    for step in range(1, 5):
        for ci in (idx + step, idx - step):
            if (
                a <= ci <= b
                and row_px[ci][3] > 128
                and not _is_dark_outline(row_px[ci], thresh)
            ):
                return row_px[ci][:3]
    return fallback_rgb


def _closest_neutral(row_px, a, b, back_rgb, tol=145, min_luma=95):
    br, bg, bb = back_rgb
    cands = [
        p
        for p in row_px[a : b + 1]
        if p[3] > 128
        and (p[0] + p[1] + p[2]) >= min_luma
        and (abs(p[0] - br) + abs(p[1] - bg) + abs(p[2] - bb)) < tol
    ]
    return cands[len(cands) // 2][:3] if cands else back_rgb


def _darken(rgb, factor=0.80):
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


def _keep_largest_component(q):
    w, h = q.size
    mask = [[q.getpixel((x, y))[3] > 128 for x in range(w)] for y in range(h)]
    vis = [[False] * w for _ in range(h)]
    comps = []
    for y in range(h):
        for x in range(w):
            if not mask[y][x] or vis[y][x]:
                continue
            comp = []
            dq = deque([(x, y)])
            vis[y][x] = True
            while dq:
                cx, cy = dq.popleft()
                comp.append((cx, cy))
                for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    nx, ny = cx + dx, cy + dy
                    if 0 <= nx < w and 0 <= ny < h and mask[ny][nx] and not vis[ny][nx]:
                        vis[ny][nx] = True
                        dq.append((nx, ny))
            comps.append(comp)
    return set(max(comps, key=len)) if comps else set()


def _sculpt_bound_bilateral(_q, _back_rgb, name=""):
    """Bilateral 3D Town-NPC head (+Z front face) matching town_npcs.py + seated/bound/golf body."""
    prof = BOUND_NPC_PROFILES[name]
    occ = {}

    def put_band(wy, width, back_z, front_z, col_fn, cut=1):
        for x in range(-width, width + 1):
            trim = max(0, abs(x) - width + cut)
            for z in range(back_z + trim, front_z + 1 - trim):
                occ[(x, wy, z)] = col_fn(x, z) if callable(col_fn) else col_fn

    body_kind = prof["body"]
    # Ground-sitting bound NPCs have head base at y=7..12; standing GolferRescue at y=12..17
    head_y0 = 12 if body_kind == "golfer_standing" else 7

    # 1. Bilateral Town NPC Face (exact town_npcs.py facial proportions facing +Z!)
    skin, shadow, eye, white, outline = (
        prof["skin"],
        prof["shadow"],
        prof["eye"],
        prof["white"],
        prof["outline"],
    )
    reaches_by_dy = {
        5: [2, 2, 2, 1],
        4: [3, 3, 1, 0],
        3: [3, 3, 1, 0],
        2: [3, 3, 2, 1],
        1: [3, 3, 2, 1],
        0: [2, 1],
    }
    for dy, reaches in reaches_by_dy.items():
        wy = head_y0 + dy
        for x in range(1 - len(reaches), len(reaches)):
            a = abs(x)
            c = shadow if dy == 5 or a == 3 else skin
            if dy == 1 and a >= 2:
                c = shadow
            if dy == 0:
                c = outline
            if dy in (3, 4) and a >= 2:
                c = eye if a == 2 else white
            for z in range(-2, reaches[a] + 1):
                occ[(x, wy, z)] = c if z >= 0 else shadow

    # 2. Headgear / Hair / Ears / Beard (authentic to each rescued Town NPC!)
    if prof.get("ears"):
        # Goblin pointed ears + bald/goggled green skull cap
        for side in (-1, 1):
            for ex, dy, ez in [
                (4, 3, -1),
                (4, 4, -1),
                (5, 4, -1),
                (5, 4, -2),
                (6, 4, -2),
            ]:
                occ[(side * ex, head_y0 + dy, ez)] = skin if ex < 6 else shadow
        for dy, w_cap in [(6, 3), (7, 2)]:
            put_band(
                head_y0 + dy,
                w_cap,
                -3,
                3,
                lambda x, z, w=w_cap: shadow if abs(x) == w else skin,
                cut=1,
            )
        for dy in range(1, 6):
            put_band(head_y0 + dy, 3, -4, -3, shadow, cut=0)
        # Signature tinkerer goggles pushed on forehead
        for x in range(-3, 4):
            occ[(x, head_y0 + 5, 3)] = (51, 64, 73)
            if abs(x) in (1, 2):
                occ[(x, head_y0 + 5, 4)] = (
                    (239, 227, 123) if abs(x) == 2 else (51, 64, 73)
                )

    if prof.get("wizard_hat"):
        hat_hi = (146, 72, 222)
        hat_lo = (96, 42, 158)
        star_gold = (244, 212, 64)
        # Wide brim & conical starry purple wizard hat
        put_band(
            head_y0 + 6,
            5,
            -5,
            5,
            lambda x, z: hat_lo if abs(x) == 5 or abs(z) == 5 else hat_hi,
            cut=2,
        )
        for step, (w_h, z_back) in enumerate(
            [(4, -3), (3, -3), (3, -4), (2, -4), (2, -5), (1, -5), (1, -6)]
        ):
            wy = head_y0 + 7 + step
            for x in range(-w_h, w_h + 1):
                for z in range(z_back, z_back + w_h * 2 + 1):
                    if abs(x) + abs(z - (z_back + w_h)) <= w_h + 1:
                        is_star = (
                            step in (1, 3) and abs(x) <= 1 and z == z_back + w_h * 2
                        )
                        occ[(x, wy, z)] = (
                            star_gold
                            if is_star
                            else (hat_hi if (x + step) % 2 == 0 else hat_lo)
                        )
        # Hair back behind face
        for dy in range(1, 6):
            put_band(head_y0 + dy, 4, -4, -3, (176, 176, 202), cut=0)

    if prof.get("beard"):
        bc, bd = prof["beard"]
        for dy_b, bw, blo, bhi in [
            (1, 3, 1, 4),
            (0, 3, 3, 4),
            (-1, 2, 3, 5),
            (-2, 1, 3, 4),
        ]:
            for x in range(-bw, bw + 1):
                for z in range(blo, bhi + 1):
                    occ[(x, head_y0 + dy_b, z)] = bd if abs(x) == bw else bc

    if prof.get("hair"):
        hc, hd = prof["hair"]
        # Full sculpted hair crown, bangs, side locks & back hair
        for dy, w_h in [(6, 4), (7, 3), (8, 2)]:
            put_band(
                head_y0 + dy,
                w_h,
                -4,
                4,
                lambda x, z, w=w_h: hd if abs(x) == w else hc,
                cut=1,
            )
        for dy in range(1, 6):
            put_band(
                head_y0 + dy,
                4,
                -5,
                -3,
                lambda x, z, dy=dy: hd if (x + dy) % 3 == 0 else hc,
                cut=0,
            )
            for side in (-1, 1):
                for z in range(-3, 2 if dy == 5 else 0):
                    occ[(side * 4, head_y0 + dy, z)] = hd if z < -1 else hc
        # Styled bangs across brow
        for x in range(-3, 4):
            occ[(x, head_y0 + 5, 3)] = hc if x % 2 == 0 else hd

    if prof.get("bow"):
        bc, bd = prof["bow"]
        # Stylist's signature blue hair bow perched atop magenta hair
        for x, dy, z in [
            (-2, 8, 1),
            (-1, 8, 1),
            (0, 8, 1),
            (1, 8, 1),
            (2, 8, 1),
            (-3, 9, 0),
            (-2, 9, 0),
            (2, 9, 0),
            (3, 9, 0),
            (-2, 10, 0),
            (2, 10, 0),
            (0, 9, 1),
        ]:
            occ[(x, head_y0 + dy, z)] = bd if abs(x) >= 2 and dy == 10 else bc

    if prof.get("cap"):
        cc, cd = prof["cap"]
        # Golfer's white flat-cap with forward visor brim
        for dy, w_c in [(6, 4), (7, 3)]:
            put_band(
                head_y0 + dy,
                w_c,
                -4,
                4,
                lambda x, z, w=w_c: cd if abs(x) == w else cc,
                cut=1,
            )
        for x in range(-3, 4):
            for z in (4, 5):
                occ[(x, head_y0 + 5, z)] = cd if z == 5 else cc
        for dy in range(1, 6):
            put_band(head_y0 + dy, 4, -4, -3, (46, 32, 26), cut=0)

    # 3. Body sculpting per bound/rescue archetype
    if body_kind == "rope_seated":
        rope, rope_d = prof["rope"], prof["rope_dark"]
        outfit, pants = prof["outfit"], prof["pants"]
        # Seated torso & folded legs sitting on the ground (y=0..6) bound tightly with thick horizontal ropes!
        for wy in range(7):
            is_rope = wy in (2, 4, 5)
            w_b = 4
            fz = 5 if wy <= 2 else 4  # seated folded legs extend slightly forward (+Z)
            bz = -4
            for x in range(-w_b, w_b + 1):
                trim = max(0, abs(x) - w_b + 1)
                for z in range(bz + trim, fz + 1 - trim):
                    if is_rope and (abs(x) >= w_b - 1 or z >= fz - 1 or z <= bz + 1):
                        col = rope_d if (x + wy) % 3 == 0 else rope
                    elif wy <= 1:
                        col = pants if z < fz else _darken(pants, 0.78)
                    else:
                        col = outfit
                    occ[(x, wy, z)] = col
        # Mechanic's iconic gray steel wrench strapped behind her back (-Z)
        if prof.get("wrench"):
            steel, steel_d = (182, 188, 198), (118, 124, 134)
            for step in range(8):
                wy = 3 + step
                wz = -5 - (step // 3)
                for dx in (-1, 0, 1) if step >= 6 else (0,):
                    occ[(dx, wy, wz)] = steel if dx == 0 else steel_d
            occ[(-2, 10, -7)] = steel
            occ[(2, 10, -7)] = steel

    elif body_kind == "cobweb_cocoon":
        web_hi, web_mid, web_lo = (232, 236, 244), (192, 196, 208), (144, 148, 162)
        pink_peek = (208, 42, 126)
        # Organic rounded cobweb mound engulfing the seated Stylist (y=0..7)
        for wy in range(8):
            r_w = 6 if wy <= 3 else (5 if wy <= 5 else 4)
            for x in range(-r_w, r_w + 1):
                for z in range(-r_w, r_w + 1):
                    d = math.hypot(x, z)
                    if d <= r_w + 0.15:
                        if wy == 7 and d <= 3.5:
                            continue  # leave neck opening for face
                        if (x * 5 + wy * 7 + z * 3) % 11 == 0:
                            col = web_lo
                        elif (x + wy + z) % 4 == 0:
                            col = web_hi
                        elif wy <= 2 and abs(x) == r_w - 1 and z > 0:
                            col = pink_peek  # hints of Stylist's dress peeking through cobweb strands
                        else:
                            col = web_mid
                        occ[(x, wy, z)] = col

    elif body_kind == "golfer_standing":
        shirt, vest, pants, shoes = (
            prof["shirt"],
            prof["vest"],
            prof["pants"],
            prof["shoes"],
        )
        # Standing torso (y=6..11) + paired legs (y=0..5) matching town_npcs.py scale
        for wy in range(6, 12):
            for x in range(-3, 4):
                a = abs(x)
                w_z = 3 if a <= 1 else (2 if a == 2 else 1)
                for z in range(-w_z, w_z + 1):
                    col = vest if (wy in (7, 8, 9) and abs(x) <= 2) else shirt
                    occ[(x, wy, z)] = col
        # Arms at sides (right arm extended slightly forward holding golf club!)
        for wy in range(6, 11):
            for z in (-1, 0, 1):
                occ[(-4, wy, z)] = skin if wy <= 7 else shirt
                occ[(4, wy, z + (1 if wy <= 8 else 0))] = skin if wy <= 7 else shirt
        # Paired legs + shoes
        for wy in range(6):
            for side in (-1, 1):
                for dx in (1, 2):
                    for z in (-1, 0, 1):
                        occ[(side * dx, wy, z)] = shoes if wy <= 1 else pants
        # Golf club held in right hand angled down to a white golf ball in front!
        club_steel, club_head = (168, 174, 184), (118, 108, 72)
        for step in range(7):
            occ[(4, 6 - step, 2 + step // 2)] = club_steel
        for dx in (3, 4, 5):
            occ[(dx, 0, 5)] = club_head
            occ[(dx, 1, 5)] = club_head
        # Bright white golf ball resting right beside club head
        occ[(2, 0, 6)] = (246, 248, 252)
        occ[(2, 1, 6)] = (246, 248, 252)

    return occ


def _sculpt_lying_npc(_q, _back_rgb, name=""):
    """Bilateral lying Town NPCs (SleepingAngler on back w/ hat & bubble; BartenderUnconscious face-down)."""
    occ = {}
    if name == "SleepingAngler":
        # Angler lying flat on his back along Z (head at +Z, boots at -Z, looking up toward +Y!)
        skin, shadow = (236, 161, 130), (200, 133, 106)
        hat, hat_d = (182, 162, 128), (132, 114, 86)
        shirt, shirt_d = (118, 128, 108), (82, 92, 76)
        pants, boots = (76, 86, 112), (96, 68, 48)
        closed_eye = (64, 31, 24)
        # Lying legs/boots (z = -9 .. -4), torso (z = -3 .. +3), head (z = +4 .. +8), straw hat (+7 .. +11)
        for z in range(-9, -3):
            for side in (-1, 1):
                for dx in (1, 2):
                    for y in range(3):
                        occ[(side * dx, y, z)] = boots if z <= -8 else pants
        for z in range(-3, 4):
            for x in range(-3, 4):
                w_y = 4 if abs(x) <= 2 else 3
                for y in range(w_y):
                    occ[(x, y, z)] = shirt_d if abs(x) == 3 or y == 0 else shirt
        # Arms resting at sides
        for z in range(-2, 3):
            for side in (-1, 1):
                for y in (1, 2):
                    occ[(side * 4, y, z)] = skin if z <= -1 else shirt
        # Head resting on ground looking up (+Y) with cute closed sleeping eyes
        for z in range(4, 9):
            for x in range(-3, 4):
                if abs(x) == 3 and z in (4, 8):
                    continue
                for y in range(5):
                    col = skin if y >= 2 else shadow
                    if y == 4 and z == 6 and abs(x) in (1, 2):
                        col = closed_eye
                    occ[(x, y, z)] = col
        # Wide round straw sun hat tilted behind/over crown of head (+Z)
        for x in range(-5, 6):
            for y in range(7):
                if math.hypot(x, y - 3) <= 5.2:
                    occ[(x, y, 9)] = hat_d if math.hypot(x, y - 3) >= 4.0 else hat
                if math.hypot(x, y - 3) <= 3.6:
                    occ[(x, y, 10)] = hat
                if math.hypot(x, y - 3) <= 2.4:
                    occ[(x, y, 11)] = hat_d
        # Cute floating translucent-white sleeping snot bubble above nose!
        bubble_hi, bubble_lo = (242, 248, 255), (186, 206, 228)
        for bx in (-1, 0, 1):
            for by in (5, 6, 7):
                for bz in (4, 5, 6):
                    if abs(bx) + abs(by - 6) + abs(bz - 5) <= 2:
                        occ[(bx, by, bz)] = bubble_hi if by >= 6 else bubble_lo
    else:
        # BartenderUnconscious (Tavernkeep lying face-down along Z: head at +Z, boots at -Z)
        skin, shadow = (244, 192, 151), (201, 149, 112)
        beard, beard_d = (146, 124, 98), (109, 51, 33)
        vest, vest_d = (86, 112, 182), (58, 76, 134)
        apron = (218, 212, 198)
        pants, boots = (92, 68, 52), (62, 42, 32)
        # Legs & boots (-10 .. -4)
        for z in range(-10, -3):
            for side in (-1, 1):
                for dx in (1, 2):
                    for y in range(3):
                        occ[(side * dx, y, z)] = boots if z <= -8 else pants
        # Broad torso & blue Tavernkeep vest (-3 .. +4)
        for z in range(-3, 5):
            for x in range(-4, 5):
                if abs(x) == 4 and z in (-3, 4):
                    continue
                w_y = 4 if abs(x) <= 2 else 3
                for y in range(w_y):
                    if y == 0:
                        col = apron
                    elif abs(x) >= 3:
                        col = vest_d
                    else:
                        col = vest if (x + z) % 3 != 0 else vest_d
                    occ[(x, y, z)] = col
        # Arms sprawled forward cradling face (+Z)
        for z in range(2, 10):
            for side in (-1, 1):
                for y in (0, 1):
                    occ[(side * 4, y, z)] = skin if z >= 5 else vest_d
        for x in range(-3, 4):
            occ[(x, 0, 9)] = skin
            occ[(x, 1, 9)] = shadow
        # Bald peach head & brown beard resting face-down (+5 .. +8)
        for z in range(5, 9):
            for x in range(-3, 4):
                if abs(x) == 3 and z in (5, 8):
                    continue
                for y in range(5):
                    if y <= 1 and z >= 6:
                        col = beard if (x + z) % 2 == 0 else beard_d
                    elif y == 4:
                        col = skin
                    else:
                        col = shadow if abs(x) == 3 else skin
                    occ[(x, y, z)] = col
    return occ


def _sculpt_steel_tube(q, back_rgb, _name=""):
    """360-degree circular mechanical revolution (PrimeCannon, PrimeLaser, MartianSaucerTurret)."""
    w, h = q.size
    cy = h // 2
    occ = {}
    for y in range(h):
        row_px = [q.getpixel((x, y)) for x in range(w)]
        wy = h - 1 - y - cy
        runs = _solid_runs(row_px)
        if not runs:
            continue
        a, b = runs[0][0], runs[-1][1]
        rcx = (a + b) / 2.0
        rad_max = max(1.0, (b - a) / 2.0)
        ri = math.ceil(rad_max)
        fill = _closest_neutral(row_px, a, b, back_rgb, tol=150, min_luma=120)
        for wx in range(-ri, ri + 1):
            for wz in range(-ri, ri + 1):
                r = math.hypot(wx, wz)
                if r > rad_max + 0.2:
                    continue
                u = wx if abs(wz) >= abs(wx) else wz
                sx = max(a, min(b, round(rcx + u)))
                occ[(wx, wy, wz)] = _strip_outline(row_px, a, b, sx, fill, thresh=95)
    return occ


def _sculpt_prime_saw(q, back_rgb, _name=""):
    """PrimeSaw: rounded 360-deg steel wrist cuff on top + crisp slender toothed saw blade below."""
    w, h = q.size
    cx, cy = w // 2, h // 2
    occ = {}
    blade_y0 = round(h * 0.42)
    for y in range(h):
        row_px = [q.getpixel((x, y)) for x in range(w)]
        wy = h - 1 - y - cy
        runs = _solid_runs(row_px)
        if not runs:
            continue
        if y < blade_y0:
            a, b = runs[0][0], runs[-1][1]
            rcx = (a + b) / 2.0
            rad_max = max(1.0, (b - a) / 2.0)
            ri = math.ceil(rad_max)
            fill = _closest_neutral(row_px, a, b, back_rgb, tol=150, min_luma=120)
            for wx in range(-ri, ri + 1):
                for wz in range(-ri, ri + 1):
                    if math.hypot(wx, wz) <= rad_max + 0.2:
                        u = wx if abs(wz) >= abs(wx) else wz
                        sx = max(a, min(b, round(rcx + u)))
                        occ[(wx, wy, wz)] = _strip_outline(
                            row_px, a, b, sx, fill, thresh=95
                        )
        else:
            for a, b in runs:
                for x in range(a, b + 1):
                    c = row_px[x]
                    wx = x - cx
                    is_edge = x == a or x == b
                    for dz in (0,) if is_edge else (-1, 0, 1):
                        occ[(wx, wy, dz)] = c[:3]
    return occ


def _sculpt_prime_vice(q, back_rgb, _name=""):
    """PrimeVice: rounded steel wrist cuff on top + twin curved armored mechanical pincer claws."""
    w, h = q.size
    cx, cy = w // 2, h // 2
    occ = {}
    jaw_y0 = round(h * 0.44)
    for y in range(h):
        row_px = [q.getpixel((x, y)) for x in range(w)]
        wy = h - 1 - y - cy
        runs = _solid_runs(row_px)
        if not runs:
            continue
        if y < jaw_y0:
            a, b = runs[0][0], runs[-1][1]
            rcx = (a + b) / 2.0
            rad_max = max(1.0, (b - a) / 2.0)
            ri = math.ceil(rad_max)
            fill = _closest_neutral(row_px, a, b, back_rgb, tol=150, min_luma=120)
            for wx in range(-ri, ri + 1):
                for wz in range(-ri, ri + 1):
                    if math.hypot(wx, wz) <= rad_max + 0.2:
                        u = wx if abs(wz) >= abs(wx) else wz
                        sx = max(a, min(b, round(rcx + u)))
                        occ[(wx, wy, wz)] = _strip_outline(
                            row_px, a, b, sx, fill, thresh=95
                        )
        else:
            for a, b in runs:
                span = b - a + 1
                for x in range(a, b + 1):
                    c = row_px[x]
                    norm = (2 * x - a - b) / max(1, span)
                    half = max(
                        1,
                        round(
                            math.sqrt(max(0.0, 1.0 - norm * norm)) * min(span, 5) / 2.0
                        ),
                    )
                    clean_c = _strip_outline(row_px, a, b, x, back_rgb, thresh=90)
                    for dz in range(-half, half + 1):
                        occ[(x - cx, wy, dz)] = c[:3] if abs(dz) == half else clean_c
    return occ


def _sculpt_stone_fist(q, back_rgb, _name=""):
    """GolemFistLeft/Right: chunky carved Lihzahrd temple stone fist."""
    w, h = q.size
    cx, cy = w // 2, h // 2
    occ = {}
    for y in range(h):
        row_px = [q.getpixel((x, y)) for x in range(w)]
        wy = h - 1 - y - cy
        for a, b in _solid_runs(row_px):
            span = b - a + 1
            fill = _closest_neutral(row_px, a, b, back_rgb, tol=130, min_luma=90)
            for x in range(a, b + 1):
                c = row_px[x]
                norm = (2 * x - a - b) / max(1, span)
                half = max(
                    2,
                    round(
                        math.sqrt(max(0.12, 1.0 - norm * norm * 0.85))
                        * min(span, 13)
                        / 2.0
                    ),
                )
                for dz in range(-half, half + 1):
                    occ[(x - cx, wy, dz)] = c[:3] if abs(dz) == half else fill
    return occ


def _sculpt_eyeball_sphere(q, back_rgb, _name=""):
    """Creeper (NPC 267): seamless 360-deg spherical bloodshot eyeball with front-only pupil/iris."""
    w, h = q.size
    cx, cy = w // 2, h // 2
    occ = {}
    vein_rgb = (182, 48, 52)
    for y in range(h):
        row_px = [q.getpixel((x, y)) for x in range(w)]
        wy = h - 1 - y - cy
        runs = _solid_runs(row_px)
        if not runs:
            continue
        a, b = runs[0][0], runs[-1][1]
        rcx = (a + b) / 2.0
        rad_x = max(1.0, (b - a) / 2.0)
        for x in range(a, b + 1):
            c = row_px[x]
            if c[3] <= 128:
                continue
            norm = max(-1.0, min(1.0, (x - rcx) / rad_x))
            half = max(1, round(math.sqrt(max(0.0, 1.0 - norm * norm)) * rad_x))
            wx = x - cx
            # Strip dark outer 2D silhouette border at sphere equator so side view has zero black seam!
            front_c = (
                back_rgb
                if (abs(norm) > 0.76 or y <= 1 or y >= h - 2)
                and _is_dark_outline(c, 220)
                else c[:3]
            )
            for dz in range(-half, half + 1):
                if dz == half:
                    col = front_c
                else:
                    is_vein = (
                        abs(wx * 5 + wy * 7 + dz * 3) % 19 == 0
                    ) and dz < half - 2
                    col = vein_rgb if is_vein else back_rgb
                occ[(wx, wy, dz)] = col
    return occ


def _sculpt_scythe_blade(q, back_rgb, _name=""):
    """PumpkingBlade (NPC 328): plump carved pumpkin hilt + sharp curved steel scythe blade."""
    w, h = q.size
    cx, cy = w // 2, h // 2
    occ = {}
    for y in range(h):
        row_px = [q.getpixel((x, y)) for x in range(w)]
        wy = h - 1 - y - cy
        for a, b in _solid_runs(row_px):
            span = b - a + 1
            for x in range(a, b + 1):
                c = row_px[x]
                r0, g0, b0 = c[:3]
                is_pumpkin_hilt = (r0 > b0 + 55) or (g0 > r0 + 25 and g0 > b0 + 25)
                if is_pumpkin_hilt:
                    norm = (2 * x - a - b) / max(1, span)
                    half = max(2, round(math.sqrt(max(0.1, 1.0 - norm * norm)) * 3.8))
                else:
                    half = 1 if (x == a or x == b or _is_dark_outline(c, 95)) else 2
                clean_c = _strip_outline(row_px, a, b, x, back_rgb, thresh=95)
                for dz in range(-half, half + 1):
                    occ[(x - cx, wy, dz)] = c[:3] if abs(dz) == half else clean_c
    return occ


def _sculpt_horiz_pod(q, back_rgb, _name=""):
    """MartianSaucerCannon (NPC 394): longitudinal alien cannon pod facing +Z with glowing lenses."""
    w, h = q.size
    cx, cy = w // 2, h // 2
    occ = {}
    for sx in range(w):
        col_px = [q.getpixel((sx, sy)) for sy in range(h)]
        wz = cx - sx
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
            half = max(
                1, round(math.sqrt(max(0.0, 1.0 - norm * norm)) * min(span, 10) / 2.0)
            )
            clean_c = _strip_outline(col_px, a, b, sy, back_rgb, thresh=90)
            wy = h - 1 - sy - cy
            for dx in range(-half, half + 1):
                occ[(dx, wy, wz)] = c[:3] if abs(dx) == half else clean_c
    return occ


def _sculpt_reactor_core(q, back_rgb, _name=""):
    """MartianSaucerCore (NPC 395): spherical glowing cyan alien core + 4 sleek metallic fins."""
    w, h = q.size
    cx, cy = w // 2, h // 2
    occ = {}
    for y in range(h):
        row_px = [q.getpixel((x, y)) for x in range(w)]
        wy = h - 1 - y - cy
        for a, b in _solid_runs(row_px):
            for x in range(a, b + 1):
                c = row_px[x]
                wx = x - cx
                dist_c = math.hypot(wx, wy)
                if dist_c <= min(w, h) * 0.28:
                    orb_r = min(w, h) * 0.28
                    half = max(
                        2,
                        round(math.sqrt(max(0.0, 1.0 - (dist_c / orb_r) ** 2)) * orb_r),
                    )
                else:
                    half = max(
                        1, round(2.5 * max(0.2, 1.0 - dist_c / (max(w, h) * 0.55)))
                    )
                clean_c = _strip_outline(row_px, a, b, x, back_rgb, thresh=95)
                for dz in range(-half, half + 1):
                    occ[(wx, wy, dz)] = c[:3] if abs(dz) == half else clean_c
    return occ


def _sculpt_cannon_port(q, _back_rgb, _name=""):
    """PirateShipCannon (NPC 492): cylindrical iron ship cannon barrel with hollow dark bore facing +Z."""
    w, h = q.size
    cx, cy = w // 2, h // 2
    occ = {}
    iron_outer = (84, 82, 88)
    iron_rim = (128, 126, 134)
    bore_dark = (24, 18, 22)
    outer_r = min(w, h) * 0.46
    inner_r = outer_r * 0.54
    for y in range(h):
        row_px = [q.getpixel((x, y)) for x in range(w)]
        wy = h - 1 - y - cy
        for x in range(w):
            c = row_px[x]
            if c[3] <= 128:
                continue
            wx = x - cx
            r = math.hypot(wx, wy)
            if r <= inner_r:
                for dz in range(-5, 0):
                    occ[(wx, wy, dz)] = bore_dark
            else:
                for dz in range(-5, 6):
                    if dz == 5:
                        col = c[:3]
                    elif dz >= 3:
                        col = iron_rim if r < outer_r - 1.5 else iron_outer
                    else:
                        col = iron_outer
                    occ[(wx, wy, dz)] = col
    return occ


def _sculpt_crystal_gem(q, back_rgb, _name=""):
    """DD2EterniaCrystal (NPC 548): true 360-degree faceted octagonal violet crystal diamond."""
    w, h = q.size
    cy = h // 2
    occ = {}
    hi_gem = (224, 206, 255)
    lo_gem = (108, 78, 178)
    for y in range(h):
        row_px = [q.getpixel((x, y)) for x in range(w)]
        wy = h - 1 - y - cy
        runs = _solid_runs(row_px)
        if not runs:
            continue
        a, b = runs[0][0], runs[-1][1]
        rcx = (a + b) / 2.0
        rad_max = max(1.0, (b - a) / 2.0)
        ri = math.ceil(rad_max)
        for wx in range(-ri, ri + 1):
            for wz in range(-ri, ri + 1):
                oct_d = max(abs(wx), abs(wz), (abs(wx) + abs(wz)) * 0.72)
                if oct_d > rad_max + 0.15:
                    continue
                u = wx if abs(wz) >= abs(wx) else wz
                sx = max(a, min(b, round(rcx + u)))
                base_c = _strip_outline(row_px, a, b, sx, back_rgb, thresh=95)
                ang = math.atan2(wx, wz)
                facet = int((ang + math.pi) / (math.pi / 4.0)) % 2
                if oct_d >= rad_max - 1.2 and facet == 0 and y < h * 0.42:
                    col = hi_gem if (wx + wz) > 0 else base_c
                elif oct_d >= rad_max - 1.2 and facet == 1 and y >= h * 0.45:
                    col = lo_gem
                else:
                    col = base_c
                occ[(wx, wy, wz)] = col
    return occ


def _sculpt_portal_arch(q, _back_rgb, _name=""):
    """DD2LanePortal (NPC 549): blazing purple-pink Etherian dimensional portal with 3D glowing flame rim."""
    w, h = q.size
    cx, cy = w // 2, h // 2
    keep = _keep_largest_component(q)
    occ = {}
    for y in range(h):
        for x in range(w):
            if (x, y) not in keep:
                continue
            c = q.getpixel((x, y))
            wx = x - cx
            wy = h - 1 - y - cy
            r0, g0, b0 = c[:3]
            is_dark_vortex = (r0 + g0 + b0) < 150
            half = 1 if is_dark_vortex else 2
            for dz in range(-half, half + 1):
                occ[(wx, wy, dz)] = c[:3]
    return occ


SCULPTORS = {
    "bound_bilateral": _sculpt_bound_bilateral,
    "lying_npc": _sculpt_lying_npc,
    "steel_tube": _sculpt_steel_tube,
    "prime_saw": _sculpt_prime_saw,
    "prime_vice": _sculpt_prime_vice,
    "stone_fist": _sculpt_stone_fist,
    "eyeball_sphere": _sculpt_eyeball_sphere,
    "scythe_blade": _sculpt_scythe_blade,
    "horiz_pod": _sculpt_horiz_pod,
    "reactor_core": _sculpt_reactor_core,
    "cannon_port": _sculpt_cannon_port,
    "crystal_gem": _sculpt_crystal_gem,
    "portal_arch": _sculpt_portal_arch,
}


def build_model(rig, spec):
    import bmesh
    import bpy

    (
        name,
        npc_id,
        total_frames,
        frame_idx,
        max_dim,
        mode,
        voxel_scale,
        back_rgb,
        group,
    ) = spec
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete()
    for mesh in list(bpy.data.meshes):
        if mesh.users == 0:
            bpy.data.meshes.remove(mesh)

    q = load_frame(npc_id, total_frames, frame_idx, max_dim, group=group)
    occ = SCULPTORS[mode](q, back_rgb, name)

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
        f"Exported Batch A: {name} ({len(occ)} voxels, {len(mesh.polygons)} quads)",
        flush=True,
    )


def render_preview():
    from PIL import Image, ImageDraw

    names = [s[0] for s in MODELS]
    (OUT / "project.godot").write_text(
        'config_version=5\n[application]\nconfig/name="batch-a-study"\n'
    )
    (OUT / "manifest.json").write_text(json.dumps(names))

    (OUT / "render_lineup.gd").write_text("""extends SceneTree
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
\tcam.size = 13.5
\tcam.position = Vector3(0, 0.0, 26.0)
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
\t\tg.position = Vector3((col - 3.0) * 3.7, (1.0 - row) * 4.2, 0)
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
\t\tvar max_ext: float = max(aabb.size.x, max(aabb.size.y, aabb.size.z))
\t\tif max_ext > 2.8:
\t\t\tm.scale = Vector3.ONE * (2.8 / max_ext)
\t\t\tm.position = -aabb.get_center() * m.scale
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

    env = dict(os.environ, T3_CAPTURE_SIZE="2100x1080")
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
            "render_lineup.gd",
        ],
        env=env,
        check=True,
    )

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
\t\tcam.size = max(1.6, diag * 1.28)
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

    env_card = dict(os.environ, T3_CAPTURE_SIZE="220x220")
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

    card_sz = 220
    group_zh = {
        "bound_npc": "受困城镇NPC",
        "boss_part": "首领部件",
        "dd2": "撒旦军队装置",
    }
    group_en = {"bound_npc": "Bound NPC", "boss_part": "Boss Part", "dd2": "DD2"}
    compare = Image.new("RGBA", (card_sz * 5, len(MODELS) * card_sz), (20, 29, 44, 255))
    cdraw = ImageDraw.Draw(compare)
    review_data = []
    categories = []

    for row_i, spec in enumerate(MODELS):
        name, npc_id, total_frames, frame_idx, _max_dim, _mode, _vs, _br, grp = spec
        cat = group_zh[grp]
        if cat not in categories:
            categories.append(cat)

        ref_im = load_frame(npc_id, total_frames, frame_idx, max_dim=160, group="ref")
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
            f"#{npc_id} {name} [{group_en[grp]}]",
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
    for part_i in range(3):
        y0 = part_i * 7 * card_sz
        y1 = min(len(MODELS), (part_i + 1) * 7) * card_sz
        compare.crop((0, y0, card_sz * 5, y1)).save(
            OUT / f"compare_part{part_i + 1}.png"
        )

    tmpl = (ROOT / "scripts/voxel_batch/review.html").read_text(encoding="utf-8")
    cat_opts = "".join(f"<option>{c}</option>" for c in categories)
    html = (
        tmpl.replace(
            "第三批模型对照", "批次 A（7 款受困城镇 NPC + 14 款首领部件与装置）模型对照"
        )
        .replace("/*CATEGORIES*/", cat_opts)
        .replace("/*DATA*/", json.dumps(review_data, ensure_ascii=False))
    )
    (OUT / "review.html").write_text(html, encoding="utf-8")
    print(
        "Rendered Batch A v2 previews, compare_part1/2/3.png, and review.html in",
        OUT,
        flush=True,
    )


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    if "--render-only" in sys.argv:
        render_preview()
        raise SystemExit
    import sculpt_avatar as rig

    for spec in MODELS:
        build_model(rig, spec)
