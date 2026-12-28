"""Batch D1 — 39 Iconic Slime-Family (29) & Demon-Eye-Family (10) 3D Enemy Models.

Covers 100% of remaining Slime/Gelatinous enemies (biomes, spiked variants,
Umbrella Slime, Dungeon Slime w/ Golden Key, Rainbow/Golden/Shimmer/Illuminant,
Toxic Sludge, Gastropod, Halloween Masked & Hoppin' Jack, 4 Christmas Ribbon
Slimes, Queen Slime's 3 Minions, Old Shaking Chest & Clumsy Balloon Slime)
plus the complete 10-member Demon Eye family (base DemonEye upgrade, Servant
of Cthulhu, Wandering Eye, Cataract/Sleepy/Dilated/Green/Purple variants,
Halloween Owl & Spaceship Demon Eyes).

Uses 0.036m high-craft sculpting voxels with baked corner AO and authentic
Terraria 1.4.8.5 palettes. Outputs ONLY to .godot/batch-d1-enemies/ for
visual approval before packing into src/entities/enemies/models/.
"""

from __future__ import annotations

import json
import math
import os
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(Path(__file__).resolve().parent))

from town_npc_rig import CharacterRig, Ramp, VoxelPart, hex_to_rgb

OUT = ROOT / ".godot/batch-d1-enemies"
ENEMY_VOXEL = 0.036  # ~0.79m standard slime width, ~1.05m giant slimes / eyes

# (InternalName, vanilla_npc_id, vanilla_frame_count, preview_frame_index)
ENEMIES_D1: list[tuple[str, int, int, int]] = [
    # 29 Slime & Gelatinous Family
    ("MotherSlime", 16, 2, 0),
    ("LavaSlime", 59, 2, 0),
    ("DungeonSlime", 71, 2, 0),
    ("CorruptSlime", 81, 2, 0),
    ("Slimer", 121, 4, 2),
    ("Gastropod", 122, 11, 0),
    ("IlluminantSlime", 138, 2, 0),
    ("ToxicSludge", 141, 3, 0),
    ("IceSlime", 147, 2, 0),
    ("Crimslime", 183, 2, 0),
    ("SpikedIceSlime", 184, 2, 0),
    ("SpikedJungleSlime", 204, 2, 0),
    ("UmbrellaSlime", 225, 3, 0),
    ("RainbowSlime", 244, 4, 0),
    ("SlimeMasked", 302, 2, 0),
    ("HoppinJack", 304, 2, 0),
    ("SlimeRibbonWhite", 333, 2, 0),
    ("SlimeRibbonYellow", 334, 2, 0),
    ("SlimeRibbonGreen", 335, 2, 0),
    ("SlimeRibbonRed", 336, 2, 0),
    ("SlimeSpiked", 535, 2, 0),
    ("SandSlime", 537, 3, 0),
    ("QueenSlimeMinionBlue", 658, 2, 0),
    ("QueenSlimeMinionPink", 659, 2, 0),
    ("QueenSlimeMinionPurple", 660, 4, 2),
    ("GoldenSlime", 667, 2, 0),
    ("ShimmerSlime", 676, 2, 0),
    ("BoundTownSlimeOld", 685, 1, 0),
    ("BoundTownSlimePurple", 686, 1, 0),
    # 10 Demon Eye Family
    ("DemonEye", 2, 2, 0),
    ("ServantofCthulhu", 5, 2, 0),
    ("WanderingEye", 133, 4, 0),
    ("CataractEye", 190, 2, 0),
    ("SleepyEye", 191, 2, 0),
    ("DialatedEye", 192, 2, 0),
    ("GreenEye", 193, 2, 0),
    ("PurpleEye", 194, 2, 0),
    ("DemonEyeOwl", 317, 2, 0),
    ("DemonEyeSpaceship", 318, 2, 0),
]


def _build_slime_dome(
    p: VoxelPart,
    ramp: Ramp,
    *,
    rx: float = 11.0,
    ry: float = 9.0,
    rz: float = 10.5,
    y_offset: int = 0,
    shiny: bool = True,
    speckles: tuple[str, str] | None = None,
    glow_top: bool = False,
) -> None:
    """Classic Terraria flattened gelatin dome resting flat on y=y_offset."""
    y_max = math.ceil(ry * 1.45)
    for dy in range(y_max + 1):
        # Taper softly from wide grounded base to rounded crown
        u = dy / max(1.0, y_max)
        if u < 0.18:
            scale = 0.90 + (u / 0.18) * 0.10
        else:
            t = (u - 0.18) / 0.82
            scale = math.sqrt(max(0.0, 1.0 - t * t))
        if scale <= 0.14:
            continue
        lrx = rx * scale
        lrz = rz * scale
        y = y_offset + dy

        def col_fn(
            x: int,
            yy: int,
            z: int,
            u: float = u,
            lrx: float = lrx,
            lrz: float = lrz,
        ):
            # Organic rounded gelatinous specular sheen on upper-front crown
            if speckles and (abs(x) * 3 + yy * 5 + abs(z) * 7) % 11 == 0 and u > 0.20:
                return hex_to_rgb(
                    speckles[0] if (yy + abs(x)) % 2 == 0 else speckles[1]
                )
            if shiny and z > 0:
                sh = (x / max(1.0, rx * 0.34)) ** 2 + ((u - 0.76) / 0.14) ** 2
                if sh <= 1.0 and z >= lrz * 0.38:
                    return ramp.hi
            if u <= 0.16:
                return ramp.dark
            if u >= 0.70:
                return ramp.light
            return ramp.mid

        p.rounded_layer(
            y,
            lrx,
            lrz,
            lrz,
            col_fn,
            power=2.25,
            bright=(glow_top and u >= 0.84),
        )


def _add_slime_spikes(
    p: VoxelPart,
    spike_ramp: Ramp,
    *,
    rx: float,
    ry: float,
    rz: float,
    tip_bright: bool = False,
) -> None:
    """Symmetrical radial spikes bristling from top & sides of a slime dome."""
    h = int(ry * 1.45)
    # Central crown spike + 4 paired lateral/front-back spikes
    p.tube(
        [(0.0, h - 1.0, 0.0, 1.8), (0.0, h + 4.8, 0.0, 0.65)],
        lambda x, y, z, t: spike_ramp.hi if t > 0.55 else spike_ramp.mid,
        bright=tip_bright,
    )
    for s in (-1, 1):
        for sx, sy, sz, dx, dy, dz in [
            (rx * 0.60, h * 0.76, 0.0, 4.4, 4.2, 0.0),
            (rx * 0.78, h * 0.46, rz * 0.45, 4.2, 2.2, 2.6),
            (rx * 0.78, h * 0.46, -rz * 0.45, 4.2, 2.2, -2.6),
            (rx * 0.38, h * 0.80, rz * 0.56, 2.2, 3.6, 3.2),
            (rx * 0.38, h * 0.80, -rz * 0.56, 2.2, 3.6, -3.2),
        ]:
            p.tube(
                [
                    (s * sx, sy, sz, 1.5),
                    (s * (sx + dx), sy + dy, sz + dz, 0.6),
                ],
                lambda x, y, z, t: spike_ramp.hi if t > 0.55 else spike_ramp.mid,
                bright=tip_bright,
            )


def _build_dungeon_slime(p: VoxelPart) -> None:
    """Vanilla NPC 71: Indigo-blue Dungeon Slime with a gleaming Golden Key inside!"""
    body = Ramp.from_hex("6b63b8", "342e70", "9b94e6", "d6d2ff")
    _build_slime_dome(p, body, rx=12.5, ry=9.8, rz=11.8)
    # Rich metallic Golden Key visibly suspended in the front gel dome!
    gold = Ramp.from_hex("e8a614", "784604", "ffd036", "fff088")
    for ky in range(5, 11):
        for kx in (-5, -4, -3, -2):
            if (kx in (-5, -2) and 6 <= ky <= 9) or (ky in (5, 10) and kx in (-4, -3)):
                p.put(kx, ky, 11, gold.dark)
                p.put(kx, ky, 12, gold.light if ky >= 8 else gold.mid)
    for kx in range(-1, 6):
        p.put(kx, 7, 11, gold.dark)
        p.put(kx, 8, 11, gold.mid)
        p.put(kx, 7, 12, gold.mid)
        p.put(kx, 8, 12, gold.light)
    for tx in (3, 5):
        p.put(tx, 5, 11, gold.dark)
        p.put(tx, 6, 11, gold.dark)
        p.put(tx, 5, 12, gold.mid)
        p.put(tx, 6, 12, gold.light)


def _build_slimer(p: VoxelPart) -> None:
    """Vanilla NPC 121: Winged dark-purple Corruption Slimer with skeletal bat wings."""
    body = Ramp.from_hex("48428c", "1e1a4a", "7872bd", "b8b4eb")
    # Floating rounded corrupt slime orb (raised slightly so bat wings sweep wide)
    p.ellipsoid(
        0,
        10.5,
        0.0,
        9.2,
        8.6,
        9.0,
        lambda x, y, z: (
            body.hi
            if y >= 15 and z >= 3 and abs(x) <= 4
            else body.dark
            if y <= 4
            else body.light
            if (abs(x) + y + abs(z)) % 7 == 0
            else body.mid
        ),
    )
    bone = Ramp.from_hex("b8b8c8", "585866", "e0e0f0", "ffffff")
    mem = Ramp.from_hex("4a4854", "24222b", "6e6c7a", "9492a3")
    for s in (-1, 1):
        # Upper bony bat-wing spar arching out wide!
        p.tube(
            [
                (s * 6.0, 15.5, -2.0, 1.5),
                (s * 12.0, 21.0, -3.5, 1.3),
                (s * 19.5, 19.5, -5.0, 1.1),
                (s * 24.0, 16.5, -6.0, 0.75),
            ],
            bone.light,
        )
        # Bat-wing membrane & scalloped fingers hanging down
        for wx in range(8, 22):
            u = (wx - 8) / 14.0
            top_y = int(20.5 - abs(u - 0.35) * 4.5)
            bot_y = int(8.5 + (wx % 4) * 1.4 + u * 2.5)
            wz = -3 - int(u * 3)
            for wy in range(bot_y, top_y):
                is_rib = wx in (12, 16, 20)
                p.put(s * wx, wy, wz, mem.dark if is_rib else mem.mid)
                p.put(s * wx, wy, wz - 1, mem.dark)


def _build_gastropod(p: VoxelPart) -> None:
    """Vanilla NPC 122: Floating glowing pink & golden-yellow banded Hallow Gastropod."""
    pink = Ramp.from_hex("d92e8a", "730e48", "ff66b8", "ffc4e6")
    gold = Ramp.from_hex("f2b818", "966206", "ffe048", "fff8a8")
    # Floating bell dome (y=8..23)
    p.ellipsoid(
        0,
        15.0,
        0.0,
        10.2,
        7.8,
        10.2,
        lambda x, y, z: (
            gold.hi
            if y in (16, 17, 21, 22)
            else gold.mid
            if y in (15, 20)
            else pink.hi
            if y >= 18 and abs(x) <= 4 and z >= 5
            else pink.dark
            if y <= 9
            else pink.mid
        ),
        power=2.1,
    )
    # Glowing golden under-skirt ring at y=7..8
    p.rounded_layer(8, 9.2, 9.2, 9.2, gold.mid, power=2.0)
    p.rounded_layer(7, 8.0, 8.0, 8.0, gold.dark, power=2.0)
    # 4 dangling glowing pink-tipped jellyfish tentacles (y=0..6)
    for sx in (-1, 1):
        for sz in (-1, 1):
            p.tube(
                [
                    (sx * 4.5, 6.5, sz * 4.2, 1.1),
                    (sx * 5.2, 3.4, sz * 4.8, 0.9),
                    (sx * 4.8, 0.8, sz * 4.5, 0.8),
                ],
                lambda x, y, z, t: pink.hi if t > 0.72 else pink.dark,
                bright=True,
            )


def _build_toxic_sludge(p: VoxelPart) -> None:
    """Vanilla NPC 141: Goofy grinning olive-green Toxic Sludge blob on wide ooze puddle."""
    ooze = Ramp.from_hex("7c9e32", "354a10", "a8cc4e", "d9f584")
    # Wide flat toxic ooze puddle base (y=0..2)
    p.rounded_layer(0, 14.5, 13.5, 13.5, ooze.dark, power=2.1)
    p.rounded_layer(1, 13.8, 12.8, 12.8, ooze.mid, power=2.1)
    p.rounded_layer(2, 12.5, 11.8, 11.8, ooze.mid, power=2.1)
    # Plump rounded smiling slime body (y=2..14)
    _build_slime_dome(p, ooze, rx=11.0, ry=8.4, rz=10.2, y_offset=2, shiny=True)
    # Cheeky goofy face on +Z: two wide-set dark eyes + wide goofy grinning mouth!
    for s in (-1, 1):
        p.put(s * 4, 8, 10, "141c08")
        p.put(s * 4, 9, 10, "141c08")
        p.put(s * 4, 9, 11, "e8ff9e", bright=True)
    for mx in range(-5, 6):
        my = 5 if abs(mx) <= 3 else 6
        p.put(mx, my, 10, "18240a")
        p.put(mx, my, 11, "18240a")
        if mx in (-3, 0, 3):
            p.put(mx, my + 1, 11, "e2f598")


def _build_umbrella_slime(p: VoxelPart) -> None:
    """Vanilla NPC 225: Bright blue Slime carrying a red-yellow-blue striped beach umbrella!"""
    blue = Ramp.from_hex("2862c4", "0e2b6b", "5294f2", "9cc8ff")
    _build_slime_dome(p, blue, rx=10.2, ry=7.5, rz=9.8)
    # Short wooden umbrella handle rising snugly from crown (y=10..19)
    p.tube([(0.0, 10.0, 0.0, 0.9), (0.0, 19.0, 0.0, 0.85)], "6e4a2a")
    # Classic Red-Yellow-Blue paneled deeply arched beach umbrella canopy (y=14..21)
    red = Ramp.from_hex("d92626", "750e12", "ff4d4d", "ff9999")
    yel = Ramp.from_hex("f2c218", "966c06", "ffe44d", "fff7a8")
    ubl = Ramp.from_hex("1e5ce0", "0c2875", "4a8cff", "99c4ff")
    for dy in range(8):
        y = 14 + dy
        u = dy / 7.0
        rad = 13.4 * math.sqrt(max(0.0, 1.0 - (u * 0.95) ** 2))
        if rad < 1.0:
            continue

        def panel_col(x: int, yy: int, z: int, u: float = u):
            if abs(x) <= 3.8:
                r = yel
            elif x < 0:
                r = red
            else:
                r = ubl
            return r.hi if u >= 0.80 else r.dark if u <= 0.16 else r.mid

        ir = math.ceil(rad)
        for x in range(-ir, ir + 1):
            for z in range(-ir, ir + 1):
                d = math.hypot(x, z)
                if rad - 2.2 <= d <= rad + 0.3 or dy >= 6 and d <= rad + 0.3:
                    p.put(x, y, z, panel_col(x, y, z))
    p.put(0, 22, 0, yel.hi)


def _build_rainbow_slime(p: VoxelPart) -> None:
    """Vanilla NPC 244: Giant luminous prismatic Rainbow Slime."""
    bands = [
        hex_to_rgb("ff3858"),  # red
        hex_to_rgb("ff9424"),  # orange
        hex_to_rgb("ffe838"),  # yellow
        hex_to_rgb("3ce868"),  # green
        hex_to_rgb("34d8ff"),  # cyan
        hex_to_rgb("7c64ff"),  # indigo
        hex_to_rgb("eb54ff"),  # magenta
    ]
    rx, ry, rz = 13.5, 10.5, 12.8
    y_max = math.ceil(ry * 1.45)
    for dy in range(y_max + 1):
        u = dy / max(1.0, y_max)
        scale = (
            0.90 + (u / 0.18) * 0.10
            if u < 0.18
            else math.sqrt(max(0.0, 1.0 - ((u - 0.18) / 0.82) ** 2))
        )
        if scale <= 0.14:
            continue
        lrx, lrz = rx * scale, rz * scale

        def r_col(x: int, yy: int, z: int, u: float = u):
            idx = int((abs(x) * 0.35 + yy * 0.55) % len(bands))
            c = bands[idx]
            if u <= 0.16:
                return (c[0] * 0.55, c[1] * 0.55, c[2] * 0.55)
            if u >= 0.78:
                return (
                    min(1.0, c[0] * 0.7 + 0.3),
                    min(1.0, c[1] * 0.7 + 0.3),
                    min(1.0, c[2] * 0.7 + 0.3),
                )
            return c

        p.rounded_layer(dy, lrx, lrz, lrz, r_col, power=2.25, bright=(u >= 0.82))


def _build_slime_masked(p: VoxelPart) -> None:
    """Vanilla NPC 302: Halloween charcoal-dark Slime wearing a cute White Bunny Mask & fluffy tail!"""
    dark = Ramp.from_hex("3d4554", "1c202a", "5c677d", "8592ad")
    white = Ramp.from_hex("e8eef5", "9eb0c4", "f7fafc", "ffffff")
    _build_slime_dome(p, dark, rx=10.5, ry=8.5, rz=10.2, shiny=False)
    # White Bunny Mask strapped to the front (+Z) with tall upright white bunny ears!
    p.ellipsoid(
        0,
        6.5,
        9.2,
        4.8,
        4.6,
        2.2,
        lambda x, y, z: white.hi if z >= 10 else white.mid,
    )
    for s in (-1, 1):
        # Cute dark eye holes & pink inner ears
        p.put(s * 2, 7, 11, "14161e")
        p.put(s * 2, 8, 11, "14161e")
        for ey in range(10, 17):
            p.put(s * 2, ey, 9, white.hi)
            p.put(s * 3, ey, 9, white.light if ey <= 15 else white.hi)
            if 11 <= ey <= 14:
                p.put(s * 2, ey, 10, "f598b4")
    # Cute fluffy white cotton bunny tail on the back (-Z)!
    p.ellipsoid(0, 4.0, -10.8, 2.4, 2.4, 2.2, white.hi)


def _build_hoppin_jack(p: VoxelPart) -> None:
    """Vanilla NPC 304: Halloween Hoppin' Jack carved glowing Jack-o'-Lantern pumpkin slime!"""
    pump = Ramp.from_hex("de6e14", "7a2e04", "ff9a2e", "ffcf66")
    stem = Ramp.from_hex("487d22", "1e3b0c", "6ca838", "9cd45e")
    glow = hex_to_rgb("fff25e")
    # Ribbed pumpkin body (y=0..14)
    for y in range(15):
        u = y / 14.0
        scale = math.sqrt(max(0.0, 1.0 - ((u - 0.45) / 0.62) ** 2))
        if scale <= 0.20:
            continue
        lrx, lrz = 11.8 * scale, 11.2 * scale

        def p_col(x: int, yy: int, z: int, lrx: float = lrx):
            rib = abs(x) in (4, 8) or abs(z) in (4, 8)
            if yy <= 2:
                return pump.dark
            return (
                pump.dark if rib and yy < 13 else pump.light if yy >= 12 else pump.mid
            )

        p.rounded_layer(y, lrx, lrz, lrz, p_col, power=2.0)
    # Curved green pumpkin stem on top
    p.tube(
        [(0.0, 14.0, 0.0, 2.0), (0.0, 17.5, -1.2, 1.3), (0.0, 18.8, -2.5, 0.9)],
        stem.mid,
    )
    # Carved glowing triangular eyes, nose, and jagged Jack-o'-Lantern grin on +Z!
    for s in (-1, 1):
        for ex in (2, 3, 4, 5):
            for ey in (8, 9, 10):
                if ey == 10 and ex in (2, 5):
                    continue
                p.put(s * ex, ey, 11, glow, bright=True)
                p.put(s * ex, ey, 10, "ffae19", bright=True)
    p.put(0, 7, 11, glow, bright=True)
    for mx in range(-6, 7):
        my = (
            3
            + (1 if abs(mx) >= 4 else 0)
            + (1 if abs(mx) % 2 == 1 and abs(mx) <= 3 else 0)
        )
        p.put(mx, my, 11, glow, bright=True)
        p.put(mx, my + 1, 11, "ffae19", bright=True)


def _build_ribbon_slime(p: VoxelPart, ribbon_color: str) -> None:
    """Vanilla NPC 333–336: Christmas Gift-Wrapped Slimes with crisp ribbon bands & big bow on top!"""
    styles = {
        "white": (
            Ramp.from_hex("3a5275", "1a283d", "5c7aa3", "8aa8cf"),
            Ramp.from_hex("dce2eb", "8f98a6", "f2f6fa", "ffffff"),
        ),
        "yellow": (
            Ramp.from_hex("286944", "103320", "429464", "74c494"),
            Ramp.from_hex("f0be1c", "946404", "ffe054", "fff7b0"),
        ),
        "green": (
            Ramp.from_hex("573d47", "291a20", "7a5865", "a37e8c"),
            Ramp.from_hex("24a846", "0c5220", "4ce072", "9effb4"),
        ),
        "red": (
            Ramp.from_hex("665c3a", "332d18", "8c8056", "b8ac80"),
            Ramp.from_hex("d4242c", "6e0a12", "f54c54", "ff999e"),
        ),
    }
    body, rib = styles[ribbon_color]
    _build_slime_dome(p, body, rx=10.4, ry=8.4, rz=10.0, shiny=False)
    # Vertical cross-wrapped gift ribbon strips over front/back & left/right
    for y in range(1, 13):
        u = y / 12.5
        scale = (
            0.90 + (u / 0.18) * 0.10
            if u < 0.18
            else math.sqrt(max(0.0, 1.0 - ((u - 0.18) / 0.82) ** 2))
        )
        if scale <= 0.16:
            continue
        rz_s = round(10.0 * scale)
        rx_s = round(10.4 * scale)
        for w in (-1, 0, 1):
            p.put(w, y, rz_s, rib.light if w == 0 else rib.mid)
            p.put(w, y, -rz_s, rib.light if w == 0 else rib.mid)
            p.put(rx_s, y, w, rib.mid)
            p.put(-rx_s, y, w, rib.mid)
    # Lush sculpted 3D gift ribbon bow loops + central knot perched on crown (y=12..19)!
    p.ellipsoid(0, 13.5, 0.0, 2.2, 2.0, 2.2, rib.hi)
    for s in (-1, 1):
        p.tube(
            [
                (s * 1.5, 14.0, 0.0, 1.6),
                (s * 5.2, 17.8, 0.5, 2.1),
                (s * 7.2, 16.0, 0.0, 1.9),
                (s * 4.5, 13.2, -0.5, 1.5),
            ],
            lambda x, y, z, t: rib.hi if y >= 17 else rib.mid,
        )
        # Hanging ribbon tails draping down front
        p.tube([(s * 1.8, 12.8, 4.5, 1.1), (s * 4.2, 9.2, 7.8, 0.9)], rib.light)


def _build_queen_slime_minion(p: VoxelPart, kind: str) -> None:
    if kind == "blue":
        # NPC 658 Crystal Slime: Sparkling deep ocean-blue dome studded with glowing magenta crystals!
        blue = Ramp.from_hex("1878d4", "083270", "4eb4ff", "b8ecff")
        crys = Ramp.from_hex("d938b8", "701062", "ff70e0", "ffc8f5")
        _build_slime_dome(
            p, blue, rx=10.8, ry=8.5, rz=10.4, speckles=("9ee8ff", "ffffff")
        )
        _add_slime_spikes(p, crys, rx=10.8, ry=8.5, rz=10.4, tip_bright=True)
    elif kind == "pink":
        # NPC 659 Bouncy Slime: Vivid hot-magenta bouncy gelatin with 3 rounded bumpy lobes!
        pink = Ramp.from_hex("d41492", "6b044a", "ff4cc4", "ffb8ea")
        _build_slime_dome(p, pink, rx=11.0, ry=8.4, rz=10.6, shiny=True)
        # 3 bouncy gelatinous crown domes (center + left/right)
        p.ellipsoid(0, 12.5, 0.0, 4.2, 3.8, 4.2, pink.light)
        for s in (-1, 1):
            p.ellipsoid(s * 6.8, 10.6, 0.0, 3.8, 3.4, 3.8, pink.mid)
            p.put(s * 6, 13, 2, pink.hi, bright=True)
        p.put(0, 15, 2, pink.hi, bright=True)
    else:
        # NPC 660 Heavenly Slime: Royal purple winged orb with radiant white-lavender angel wings!
        purp = Ramp.from_hex("6b18b8", "320660", "9e48f0", "e0b8ff")
        wing = Ramp.from_hex("d8d8ec", "7a7a96", "f2f2ff", "ffffff")
        p.ellipsoid(
            0,
            10.5,
            0.0,
            9.2,
            8.6,
            9.0,
            lambda x, y, z: (
                purp.hi
                if y >= 15 and z >= 3 and abs(x) <= 4
                else purp.dark
                if y <= 4
                else purp.mid
            ),
        )
        for s in (-1, 1):
            p.tube(
                [
                    (s * 6.0, 14.5, -2.0, 1.8),
                    (s * 12.5, 19.5, -3.5, 1.8),
                    (s * 19.5, 18.8, -5.0, 1.5),
                    (s * 24.0, 17.0, -6.0, 1.0),
                ],
                wing.hi,
                bright=True,
            )
            for row, dy_off in enumerate((0, -3, -6)):
                span = 22 - row * 3
                for wx in range(8, span):
                    wy = 16 + dy_off + int(math.sin((wx - 8) / 14.0 * math.pi) * 2.5)
                    wz = -3 - (wx - 8) // 5
                    p.put(s * wx, wy, wz, wing.light if row < 2 else wing.dark)
                    p.put(s * wx, wy - 1, wz, wing.mid if row == 0 else wing.dark)


def _build_shimmer_slime(p: VoxelPart) -> None:
    """Vanilla NPC 676: Ethereal pearlescent opal-lilac-cyan Shimmer Slime."""
    pearl = Ramp.from_hex("c2b8de", "5e587a", "e8e0ff", "ffffff")
    _build_slime_dome(
        p,
        pearl,
        rx=10.5,
        ry=8.4,
        rz=10.0,
        shiny=True,
        speckles=("a6f2ff", "f7b8ff"),
        glow_top=True,
    )


def _build_old_shaking_chest(p: VoxelPart) -> None:
    """Vanilla NPC 685 BoundTownSlimeOld: Antique locked brown-wood & iron-banded Shaking Chest!"""
    wood = Ramp.from_hex("8c623d", "472d18", "b58458", "d6a87c")
    iron = Ramp.from_hex("5c616e", "2c303a", "868d9e", "b4bccf")
    # Chest base box (y=0..8)
    p.box(
        -9,
        9,
        0,
        8,
        -7,
        7,
        lambda x, y, z: (
            iron.dark
            if y == 0 or (abs(x) >= 8 and abs(z) >= 6)
            else iron.mid
            if abs(x) in (7, 8) or y == 8
            else wood.light
            if y % 3 == 0
            else wood.mid
        ),
    )
    # Domed hinged chest lid (y=9..13) with iron corner bands
    for dy in range(5):
        y = 9 + dy
        rz = 7.2 - dy * 0.85
        p.rounded_layer(
            y,
            9.2,
            rz,
            rz,
            lambda x, yy, z: (
                iron.light
                if abs(x) >= 7 or abs(x) <= 1 and z >= 5
                else wood.hi
                if yy >= 12
                else wood.mid
            ),
            power=3.5,
        )
    # Front iron lock plate & keyhole (+Z)
    p.box(-2, 2, 6, 10, 7, 8, iron.light)
    p.put(0, 8, 8, "181a20")
    p.put(0, 7, 8, "181a20")


def _build_clumsy_balloon_slime(p: VoxelPart) -> None:
    """Vanilla NPC 686 BoundTownSlimePurple: Cute Clumsy Slime dangling from a purple balloon!"""
    slime = Ramp.from_hex("ba4ce8", "5e188c", "de82ff", "f7c8ff")
    hat = Ramp.from_hex("8c7458", "3d2f20", "b89e7c", "e0cca8")
    string = hex_to_rgb("6fa8a8")
    balloon = Ramp.from_hex("8c5ec4", "4a247a", "b288e8", "dfd0ff")
    # Adorable dangling Clumsy Slime body at bottom (y=0..9)
    _build_slime_dome(p, slime, rx=9.0, ry=6.5, rz=8.6, y_offset=0, shiny=True)
    # Cute blushing face on +Z: dark eyes, rosy crimson cheeks, tiny 'o' mouth!
    for s in (-1, 1):
        p.put(s * 3, 4, 8, "241630")
        p.put(s * 4, 3, 8, "d41838", bright=True)
    p.put(0, 3, 8, "241630")
    # Upside-down little clumsy cloth hat/bonnet perched tilted on its back (-Z)
    p.ellipsoid(
        0, 8.5, -7.2, 3.6, 3.2, 3.0, lambda x, y, z: hat.hi if y >= 10 else hat.mid
    )
    # Teal balloon string wrapped around waist & rising straight up to the purple balloon!
    p.box(-1, 1, 1, 9, 0, 1, string)
    p.tube([(0.0, 9.0, 0.0, 0.65), (0.0, 21.0, 0.0, 0.65)], string)
    # Knot + plump glossy purple party balloon floating overhead (y=21..33)!
    p.box(-2, 2, 21, 21, -1, 1, balloon.dark)
    p.ellipsoid(
        0,
        27.5,
        0.0,
        5.8,
        6.8,
        5.8,
        lambda x, y, z: (
            balloon.hi
            if y >= 30 and abs(x) <= 2 and z >= 3
            else balloon.dark
            if y <= 22
            else balloon.light
            if y >= 28
            else balloon.mid
        ),
    )


def _build_demon_eye(
    p: VoxelPart,
    *,
    radius: float = 9.2,
    iris_color: str = "2468e0",
    iris_hi: str = "7cc4ff",
    pupil_r: float = 2.4,
    vein_color: str = "d41c24",
    sclera_ramp: Ramp | None = None,
    sleepy: bool = False,
    cataract: bool = False,
    tendril_len: int = 11,
) -> None:
    """Sculpted 3D Demon Eye sphere (+Z iris/cornea, -Z trailing optic-nerve tendrils)."""
    sclera = sclera_ramp or Ramp.from_hex("e0e4eb", "8b94a6", "f5f7fa", "ffffff")
    vein = hex_to_rgb(vein_color)
    iris = hex_to_rgb(iris_color)
    iris_b = hex_to_rgb(iris_hi)
    ir = math.ceil(radius)
    # Main eyeball sphere centered at y = ir + 3 (floating clear of ground)
    cy = ir + 3.0
    for x in range(-ir, ir + 1):
        for y in range(int(cy - ir), int(cy + ir) + 1):
            for z in range(-ir, ir + 1):
                dy = y - cy
                d = math.sqrt(x * x + dy * dy + z * z)
                if d > radius:
                    continue
                if z > radius * 0.62:
                    r_eye = math.hypot(x, dy)
                    if sleepy and dy > 1.2:
                        # Heavy drooping crimson upper eyelid
                        p.put(x, y, z, "c4242c" if dy > 3.0 else "8c141c")
                        continue
                    if sleepy and dy < -3.6:
                        p.put(x, y, z, "8c141c")
                        continue
                    if cataract and r_eye <= radius * 0.56:
                        # Cloudy pale-cream cataract film across iris
                        p.put(x, y, z, "d6d2b8" if r_eye > pupil_r else "94917a")
                        continue
                    if r_eye <= pupil_r:
                        is_glint = (
                            x == int(pupil_r * 0.5)
                            and int(dy) == int(pupil_r * 0.5)
                            and z >= int(radius * 0.85)
                        )
                        p.put(
                            x, y, z, "ffffff" if is_glint else "101018", bright=is_glint
                        )
                    elif r_eye <= radius * 0.55:
                        p.put(
                            x,
                            y,
                            z,
                            iris_b if dy > 0 and r_eye > pupil_r + 0.8 else iris,
                            bright=(r_eye <= pupil_r + 1.4),
                        )
                    else:
                        p.put(x, y, z, sclera.hi if dy > 0 else sclera.mid)
                else:
                    # Organic branching bloodshot optic veins wrapping forward from rear cap (-Z)
                    is_rear_cap = z <= -radius * 0.44
                    wave = round(math.sin(z * 0.65) * 1.6)
                    vein_side = z <= radius * 0.48 and (
                        abs(int(dy) - (2 + wave)) == 0
                        or abs(int(dy) + (3 - wave)) == 0
                        or (z <= radius * 0.15 and abs(abs(x) - (3 + wave)) == 0)
                    )
                    if is_rear_cap or vein_side:
                        p.put(x, y, z, vein)
                    elif dy >= radius * 0.45:
                        p.put(x, y, z, sclera.hi)
                    elif dy <= -radius * 0.45:
                        p.put(x, y, z, sclera.dark)
                    else:
                        p.put(x, y, z, sclera.mid)

    # 5 undulating trailing optic-nerve tendrils streaming behind (-Z), 100% X-symmetric!
    vein_dark = (vein[0] * 0.55, vein[1] * 0.55, vein[2] * 0.55)
    tendril_specs = [
        (0.0, cy + 3.2, -ir + 1.0, 0.0, cy + 4.8, -ir - tendril_len),
        (0.0, cy - 3.0, -ir + 1.0, 0.0, cy - 4.4, -ir - tendril_len + 1.0),
        (3.6, cy + 0.5, -ir + 1.5, 5.2, cy + 1.2, -ir - tendril_len + 1.5),
        (-3.6, cy + 0.5, -ir + 1.5, -5.2, cy + 1.2, -ir - tendril_len + 1.5),
        (0.0, cy, -ir + 1.0, 0.0, cy - 0.5, -ir - tendril_len - 2.0),
    ]
    for x0, y0, z0, x1, y1, z1 in tendril_specs:
        xm = (x0 + x1) * 0.5
        ym = (y0 + y1) * 0.5 + (1.4 if y1 >= cy else -1.4)
        zm = (z0 + z1) * 0.5
        p.tube(
            [(x0, y0, z0, 1.3), (xm, ym, zm, 0.95), (x1, y1, z1, 0.6)],
            lambda x, y, z, t: vein_dark if t > 0.65 else vein,
        )


def _build_demon_eye_owl(p: VoxelPart) -> None:
    """Vanilla NPC 317: Halloween Owl-costume Demon Eye with feathered brown hood, yellow beak & wings!"""
    _build_demon_eye(p, radius=9.0, iris_color="f0b818", iris_hi="fff078", pupil_r=2.3)
    feather = Ramp.from_hex("7a4c28", "3b200e", "a36c3e", "c99262")
    beak = hex_to_rgb("f2b818")
    cy = 12.0
    # Feathered owl helmet/hood covering upper hemisphere + ear tufts + beak!
    for x in range(-10, 11):
        for y in range(int(cy + 1), int(cy + 11)):
            for z in range(-9, 10):
                d = math.sqrt(x * x + (y - cy) ** 2 + z * z)
                if 8.5 <= d <= 10.6 and not (z > 6 and y < cy + 5):
                    p.put(x, y, z, feather.hi if y >= cy + 8 else feather.mid)
    for s in (-1, 1):
        p.tube(
            [(s * 5.0, cy + 7.5, 4.0, 1.4), (s * 7.5, cy + 11.5, 3.0, 0.9)],
            feather.dark,
        )
        # Swept brown owl wings flaring behind!
        p.tube(
            [
                (s * 8.5, cy + 1.0, 0.0, 1.8),
                (s * 14.5, cy + 4.5, -5.0, 1.6),
                (s * 18.0, cy + 7.0, -10.5, 1.1),
            ],
            lambda x, y, z, t: feather.dark if t > 0.65 else feather.light,
        )
    # Little yellow owl beak sitting below iris on +Z
    p.box(-1, 1, int(cy - 3), int(cy - 2), 9, 11, beak)


def _build_demon_eye_spaceship(p: VoxelPart) -> None:
    """Vanilla NPC 318: Halloween UFO Spaceship-costume Demon Eye with metallic dome, green belt & cyan thruster!"""
    _build_demon_eye(p, radius=8.8, iris_color="2874e8", iris_hi="85ccff", pupil_r=2.2)
    steel = Ramp.from_hex("9ca4b3", "4a505c", "ccd4e0", "f2f6fc")
    neon = hex_to_rgb("42f55a")
    cyan = hex_to_rgb("42e8ff")
    cy = 11.8
    # Silver UFO top helmet dome & bottom saucer dish with glowing neon-green ring!
    for y in range(int(cy + 4), int(cy + 11)):
        u = (y - (cy + 4)) / 6.5
        r = 10.5 * math.sqrt(max(0.0, 1.0 - u * u))
        if r > 1.5:
            p.rounded_layer(y, r, r, r, steel.hi if u > 0.65 else steel.mid, power=2.0)
    # Glowing neon-green UFO equator visor strip right above the eye
    p.rounded_layer(int(cy + 4), 11.2, 11.2, 11.2, neon, power=2.0, bright=True)
    # Metallic underside dish + glowing cyan thruster bulb underneath!
    p.rounded_layer(int(cy - 6), 10.2, 10.2, 10.2, steel.dark, power=2.0)
    p.rounded_layer(int(cy - 7), 8.2, 8.2, 8.2, steel.mid, power=2.0)
    p.ellipsoid(0, cy - 9.0, 0.0, 3.2, 2.2, 3.2, cyan, bright=True)


def build_enemy_d1(name: str) -> CharacterRig:
    rig = CharacterRig(name)
    part = rig.add_part("Body", (0.0, 4.0, 0.0))

    if name == "MotherSlime":
        _build_slime_dome(
            part,
            Ramp.from_hex("8f9499", "45494d", "bcc2c7", "e8edf2"),
            rx=14.0,
            ry=11.0,
            rz=13.4,
        )
    elif name == "LavaSlime":
        _build_slime_dome(
            part,
            Ramp.from_hex("f2440c", "8a1204", "ff8c18", "fff066"),
            rx=10.6,
            ry=8.5,
            rz=10.2,
            glow_top=True,
        )
    elif name == "DungeonSlime":
        _build_dungeon_slime(part)
    elif name == "CorruptSlime":
        _build_slime_dome(
            part,
            Ramp.from_hex("584ea3", "262054", "867cd4", "c2baff"),
            rx=12.6,
            ry=9.8,
            rz=12.0,
            speckles=("3d3678", "aba4eb"),
        )
    elif name == "Slimer":
        _build_slimer(part)
    elif name == "Gastropod":
        _build_gastropod(part)
    elif name == "IlluminantSlime":
        _build_slime_dome(
            part,
            Ramp.from_hex("cc24eb", "680880", "f26cff", "ffbdff"),
            rx=10.6,
            ry=8.5,
            rz=10.2,
            glow_top=True,
        )
    elif name == "ToxicSludge":
        _build_toxic_sludge(part)
    elif name == "IceSlime":
        _build_slime_dome(
            part,
            Ramp.from_hex("38b4eb", "145c96", "7ee0ff", "dff8ff"),
            rx=10.6,
            ry=8.5,
            rz=10.2,
            speckles=("ffffff", "b8f2ff"),
        )
    elif name == "Crimslime":
        _build_slime_dome(
            part,
            Ramp.from_hex("b84434", "5c1814", "e0725c", "ffb29e"),
            rx=12.6,
            ry=9.8,
            rz=12.0,
            speckles=("7a261e", "f09c88"),
        )
    elif name == "SpikedIceSlime":
        ice = Ramp.from_hex("3cb8f0", "145e99", "85e4ff", "e6fbff")
        _build_slime_dome(
            part, ice, rx=10.6, ry=8.4, rz=10.2, speckles=("ffffff", "b5f2ff")
        )
        _add_slime_spikes(part, ice, rx=10.6, ry=8.4, rz=10.2, tip_bright=True)
    elif name == "SpikedJungleSlime":
        jung = Ramp.from_hex("66a828", "2b540c", "96d448", "cff588")
        stinger = Ramp.from_hex("964e2e", "4f2210", "c4744e", "eba47c")
        _build_slime_dome(
            part, jung, rx=10.6, ry=8.4, rz=10.2, speckles=("3f7314", "bce868")
        )
        _add_slime_spikes(part, stinger, rx=10.6, ry=8.4, rz=10.2)
    elif name == "UmbrellaSlime":
        _build_umbrella_slime(part)
    elif name == "RainbowSlime":
        _build_rainbow_slime(part)
    elif name == "SlimeMasked":
        _build_slime_masked(part)
    elif name == "HoppinJack":
        _build_hoppin_jack(part)
    elif name == "SlimeRibbonWhite":
        _build_ribbon_slime(part, "white")
    elif name == "SlimeRibbonYellow":
        _build_ribbon_slime(part, "yellow")
    elif name == "SlimeRibbonGreen":
        _build_ribbon_slime(part, "green")
    elif name == "SlimeRibbonRed":
        _build_ribbon_slime(part, "red")
    elif name == "SlimeSpiked":
        royal = Ramp.from_hex("2852b8", "102666", "5486e8", "9ec4ff")
        _build_slime_dome(part, royal, rx=10.8, ry=8.6, rz=10.4)
        _add_slime_spikes(part, royal, rx=10.8, ry=8.6, rz=10.4)
    elif name == "SandSlime":
        _build_slime_dome(
            part,
            Ramp.from_hex("d9b262", "7d5824", "f5d88e", "fff2c4"),
            rx=11.0,
            ry=8.6,
            rz=10.6,
            speckles=("9e7434", "fff0ba"),
        )
    elif name == "QueenSlimeMinionBlue":
        _build_queen_slime_minion(part, "blue")
    elif name == "QueenSlimeMinionPink":
        _build_queen_slime_minion(part, "pink")
    elif name == "QueenSlimeMinionPurple":
        _build_queen_slime_minion(part, "purple")
    elif name == "GoldenSlime":
        _build_slime_dome(
            part,
            Ramp.from_hex("d9a81e", "664406", "fad64c", "fff8c4"),
            rx=10.6,
            ry=8.5,
            rz=10.2,
            speckles=("fff9cc", "b07c10"),
            glow_top=True,
        )
    elif name == "ShimmerSlime":
        _build_shimmer_slime(part)
    elif name == "BoundTownSlimeOld":
        _build_old_shaking_chest(part)
    elif name == "BoundTownSlimePurple":
        _build_clumsy_balloon_slime(part)
    # 10 Demon Eye Family
    elif name == "DemonEye":
        _build_demon_eye(part, radius=9.2, iris_color="286ce0", iris_hi="7ec4ff")
    elif name == "ServantofCthulhu":
        _build_demon_eye(
            part,
            radius=7.0,
            iris_color="5c3cd4",
            iris_hi="a88eff",
            pupil_r=2.0,
            tendril_len=9,
        )
    elif name == "WanderingEye":
        _build_demon_eye(
            part,
            radius=11.0,
            iris_color="1e4cd4",
            iris_hi="6ea6ff",
            pupil_r=2.9,
            tendril_len=14,
        )
    elif name == "CataractEye":
        _build_demon_eye(part, radius=9.2, cataract=True)
    elif name == "SleepyEye":
        _build_demon_eye(part, radius=9.2, sleepy=True)
    elif name == "DialatedEye":
        _build_demon_eye(
            part,
            radius=9.2,
            iris_color="242430",
            iris_hi="48485c",
            pupil_r=4.6,
        )
    elif name == "GreenEye":
        _build_demon_eye(
            part,
            radius=9.2,
            iris_color="249478",
            iris_hi="72f0c8",
            vein_color="52c424",
            sclera_ramp=Ramp.from_hex("d6ebd0", "7a9972", "ebf7e6", "f7fff5"),
        )
    elif name == "PurpleEye":
        _build_demon_eye(
            part,
            radius=9.2,
            iris_color="eb6818",
            iris_hi="ffc248",
            vein_color="8c38d4",
            sclera_ramp=Ramp.from_hex("dfd8eb", "827699", "f2ebfa", "fbf7ff"),
        )
    elif name == "DemonEyeOwl":
        _build_demon_eye_owl(part)
    elif name == "DemonEyeSpaceship":
        _build_demon_eye_spaceship(part)
    else:
        raise ValueError(f"Unknown Batch D1 enemy: {name}")

    return rig


def render_previews(out_dir: Path) -> None:
    from PIL import Image, ImageDraw

    names = [e[0] for e in ENEMIES_D1]
    gd = """extends SceneTree
func _initialize():
\t_run.call_deferred()
func _run():
\tvar out_dir = OS.get_environment("ENEMY_D1_OUT")
\tvar names = JSON.parse_string(FileAccess.get_file_as_string(out_dir.path_join("manifest.json")))
\tvar shots = out_dir.path_join("shots")
\tDirAccess.make_dir_recursive_absolute(shots)
\tvar world = Node3D.new()
\troot.add_child(world)
\tvar env_node = WorldEnvironment.new()
\tvar env = Environment.new()
\tenv.background_mode = Environment.BG_COLOR
\tenv.background_color = Color(0.14, 0.19, 0.28, 1.0)
\tenv.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
\tenv.ambient_light_color = Color(0.95, 0.96, 1.0)
\tenv.ambient_light_energy = 0.95
\tenv_node.environment = env
\tworld.add_child(env_node)
\tvar sun = DirectionalLight3D.new()
\tsun.light_energy = 1.05
\tsun.rotation_degrees = Vector3(-40, 32, 0)
\tworld.add_child(sun)
\tvar rim = DirectionalLight3D.new()
\trim.light_energy = 0.35
\trim.rotation_degrees = Vector3(-25, -145, 0)
\tworld.add_child(rim)
\tvar cam = Camera3D.new()
\tcam.fov = 34.0
\tworld.add_child(cam)
\tcam.current = true
\tget_root().size = Vector2i(360, 360)
\tvar angles = {
\t\t"front": Vector3(0.0, 0.30, 1.0),
\t\t"iso": Vector3(0.68, 0.40, 0.74),
\t\t"side": Vector3(1.0, 0.22, 0.0),
\t\t"back": Vector3(0.0, 0.30, -1.0),
\t}
\tfor n in names:
\t\tvar doc = GLTFDocument.new()
\t\tvar st = GLTFState.new()
\t\tvar err = doc.append_from_file(out_dir.path_join(n + ".glb"), st)
\t\tif err != OK:
\t\t\tprinterr("GLB failed: ", n)
\t\t\tcontinue
\t\tvar inst = doc.generate_scene(st)
\t\tworld.add_child(inst)
\t\tvar aabb = _bounds(inst)
\t\tvar center = aabb.position + aabb.size * 0.5
\t\tvar radius = max(0.25, aabb.size.length() * 0.54)
\t\tvar dist = radius / sin(deg_to_rad(cam.fov * 0.5)) * 1.12
\t\tfor key in angles:
\t\t\tcam.look_at_from_position(center + angles[key].normalized() * dist, center, Vector3.UP)
\t\t\tawait process_frame
\t\t\tawait RenderingServer.frame_post_draw
\t\t\tget_root().get_texture().get_image().save_png(shots.path_join(n + "_" + key + ".png"))
\t\tinst.queue_free()
\t\tawait process_frame
\tquit(0)
func _bounds(node: Node) -> AABB:
\tvar has = false
\tvar box = AABB()
\tfor c in node.get_children():
\t\tvar sub = _bounds(c)
\t\tif sub.size.length() > 0.0001:
\t\t\tbox = sub if not has else box.merge(sub)
\t\t\thas = true
\tif node is MeshInstance3D and node.mesh != null:
\t\tvar mb = node.global_transform * node.mesh.get_aabb()
\t\tbox = mb if not has else box.merge(mb)
\t\thas = true
\treturn box if has else AABB(Vector3.ZERO, Vector3(0.3, 0.3, 0.3))
"""
    (out_dir / "render_d1.gd").write_text(gd)
    (out_dir / "project.godot").write_text(
        'config_version=5\n[application]\nconfig/name="EnemyD1Preview"\n'
    )
    env = os.environ.copy()
    env["ENEMY_D1_OUT"] = str(out_dir)
    godot = ROOT / "specified_godot/bin/godot.linuxbsd.editor.x86_64.mono"
    subprocess.run(
        [
            sys.executable,
            str(ROOT / "scripts/godot_offscreen.py"),
            "--timeout",
            "180",
            "--",
            str(godot),
            "--path",
            str(out_dir),
            "--script",
            "render_d1.gd",
        ],
        env=env,
        check=True,
    )

    shots = out_dir / "shots"
    img_root = ROOT / "vanilla-resource/Images"
    sprite_map = {n: (nid, fr, fidx) for n, nid, fr, fidx in ENEMIES_D1}

    def load_vanilla(n: str, size: int = 200) -> Image.Image:
        card = Image.new("RGBA", (size, size), (36, 50, 72, 255))
        nid, frames, fidx = sprite_map[n]
        p = img_root / f"NPC_{nid}.png"
        if p.exists():
            im = Image.open(p).convert("RGBA")
            fh = im.height // frames
            f0 = im.crop((0, fidx * fh, im.width, (fidx + 1) * fh))
            bbox = f0.getbbox()
            if bbox:
                f0 = f0.crop(bbox)
            sc = max(
                1,
                min(
                    (size - 28) // max(1, f0.width), (size - 28) // max(1, f0.height), 5
                ),
            )
            s = f0.resize((f0.width * sc, f0.height * sc), Image.NEAREST)
            card.alpha_composite(s, ((size - s.width) // 2, (size - s.height) // 2))
        return card

    # 1. Hero 8x5 Grid (39 enemies)
    cols, rows, tile = 8, 5, 210
    party = Image.new("RGBA", (cols * tile, rows * (tile + 26)), (28, 38, 56, 255))
    pd = ImageDraw.Draw(party)
    for idx, n in enumerate(names):
        r, c = divmod(idx, cols)
        x0, y0 = c * tile, r * (tile + 26)
        im = Image.open(shots / f"{n}_iso.png").resize(
            (tile - 6, tile - 6), Image.LANCZOS
        )
        party.paste(im, (x0 + 3, y0 + 3))
        pd.rectangle(
            (x0 + 3, y0 + 3, x0 + tile - 4, y0 + tile - 4), outline=(72, 92, 126, 255)
        )
        pd.text((x0 + 8, y0 + tile + 4), n[:21], fill=(235, 242, 252, 255))
    party.save(out_dir / "party_enemies_d1.png")

    # 2. 6 comparison sheets (7 enemies per sheet)
    headers = ["Vanilla 2D", "3D Front", "3D 3/4", "3D Side", "3D Back"]
    cell, label_w, header_h = 200, 210, 34
    sheet_files: list[str] = []
    for si in range(0, len(names), 7):
        chunk = names[si : si + 7]
        w = label_w + len(headers) * cell
        h = header_h + len(chunk) * cell
        sheet = Image.new("RGBA", (w, h), (26, 36, 52, 255))
        sd = ImageDraw.Draw(sheet)
        for hi, htxt in enumerate(headers):
            sd.text((label_w + hi * cell + 14, 10), htxt, fill=(210, 224, 245, 255))
        for ri, n in enumerate(chunk):
            y0 = header_h + ri * cell
            sd.line((0, y0, w, y0), fill=(62, 80, 110, 255))
            sd.text((12, y0 + cell // 2 - 8), n, fill=(240, 245, 255, 255))
            sheet.paste(load_vanilla(n, cell - 6), (label_w + 3, y0 + 3))
            for ki, key in enumerate(["front", "iso", "side", "back"]):
                im = Image.open(shots / f"{n}_{key}.png").resize(
                    (cell - 6, cell - 6), Image.LANCZOS
                )
                sheet.paste(im, (label_w + (1 + ki) * cell + 3, y0 + 3))
        fname = f"compare_part{si // 7 + 1}.png"
        sheet.save(out_dir / fname)
        sheet_files.append(fname)

    imgs_html = "\n".join(
        f'<h2>Sheet {i + 1}</h2><img src="{fn}" style="max-width:100%;border:1px solid #456;">'
        for i, fn in enumerate(sheet_files)
    )
    (out_dir / "review.html").write_text(
        f"""<!doctype html><html><head><meta charset="utf-8"><title>Batch D1: 39 Slime &amp; Demon Eye Enemies Review</title>
<style>body{{background:#182232;color:#e6eef8;font-family:sans-serif;padding:20px}}img{{display:block;margin:12px 0}}</style>
</head><body>
<h1>Batch D1 — 39 Slime-Family (29) &amp; Demon-Eye-Family (10) Enemies</h1>
<h2>Hero Lineup (39 Enemies)</h2>
<img src="party_enemies_d1.png" style="max-width:100%;border:1px solid #456;">
{imgs_html}
</body></html>"""
    )
    print(
        f"Rendered Batch D1 party + {len(sheet_files)} sheets in {out_dir}", flush=True
    )


def main() -> None:
    argv = sys.argv[1:]
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]
    OUT.mkdir(parents=True, exist_ok=True)
    if "--render-only" in argv:
        render_previews(OUT)
        return
    for name, _, _, _ in ENEMIES_D1:
        rig = build_enemy_d1(name)
        rig.export_blender(OUT, voxel_size=ENEMY_VOXEL, save_blend=True)
        print(
            f"Exported Enemy D1: {name} ({sum(len(p.cells) for p in rig.parts)} voxels)",
            flush=True,
        )
    (OUT / "manifest.json").write_text(json.dumps([e[0] for e in ENEMIES_D1], indent=2))
    print(f"Built {len(ENEMIES_D1)} Batch D1 enemies in {OUT}", flush=True)


if __name__ == "__main__":
    main()
