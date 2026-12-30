"""blender -b --python-exit-code 1 -P scripts/voxel_batch/critters_batch1.py

Batch B: 32 Classic Terraria 1.4.5.8 Critters sculpted at crisp 0.026m miniature
voxel resolution with authentic vanilla palettes, 3D relief wings/tails/shells/pincers,
and baked per-vertex voxel corner Ambient Occlusion.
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

OUT = ROOT / ".godot/batch-b-critters"
CRITTER_VOXEL = 0.026  # Fine miniature voxel pitch for crisp small critters

CRITTERS_B: list[tuple[str, int, int]] = [
    ("Bunny", 46, 7),
    ("Squirrel", 299, 6),
    ("SquirrelRed", 538, 6),
    ("Mouse", 300, 6),
    ("Bird", 74, 5),
    ("BirdBlue", 297, 5),
    ("BirdRed", 298, 5),
    ("Duck", 362, 15),
    ("DuckWhite", 364, 15),
    ("Penguin", 148, 12),
    ("Seagull", 602, 15),
    ("Owl", 611, 13),
    ("Frog", 361, 13),
    ("Goldfish", 55, 6),
    ("Worm", 357, 2),
    ("TruffleWorm", 374, 4),
    ("EnchantedNightcrawler", 484, 2),
    ("Snail", 359, 6),
    ("GlowingSnail", 360, 6),
    ("Grasshopper", 377, 2),
    ("Scorpion", 367, 4),
    ("ScorpionBlack", 366, 4),
    ("Butterfly", 356, 24),
    ("Firefly", 355, 4),
    ("LightningBug", 358, 4),
    ("Grubby", 485, 4),
    ("Sluggy", 486, 4),
    ("Buggy", 487, 4),
    ("Turtle", 616, 14),
    ("TurtleJungle", 617, 14),
    ("LadyBug", 604, 8),
    ("Dolphin", 615, 5),
]


def _build_bunny(p: VoxelPart, *, with_ears: bool = True) -> None:
    fur = Ramp.from_hex("e8f2f8", "8cb4d0", "f7fbff", "ffffff")
    pink = hex_to_rgb("f598b0")
    eye = hex_to_rgb("1e2238")
    # Plump sitting bunny body resting on y=0..9
    p.ellipsoid(
        0,
        5.2,
        -1.5,
        5.2,
        4.8,
        6.8,
        lambda x, y, z: (
            fur.hi
            if y >= 8
            else fur.dark
            if y <= 1
            else fur.light
            if z > 0
            else fur.mid
        ),
    )
    # Hind haunches & front paws
    for s in (-1, 1):
        p.ellipsoid(s * 3.8, 2.5, -3.5, 2.2, 2.5, 3.0, fur.mid)
        p.box(s * 3 - 1, s * 3 + 1, 0, 1, -2, 2, fur.dark)
        p.box(s * 2 - 1, s * 2 + 1, 0, 2, 3, 6, fur.light)
    # Fluffy round cotton-puff tail!
    p.ellipsoid(
        0, 4.5, -8.8, 2.6, 2.6, 2.4, lambda x, y, z: fur.hi if y >= 5 else fur.light
    )
    # Cute rounded head
    p.ellipsoid(
        0,
        10.0,
        4.8,
        4.4,
        4.2,
        4.5,
        lambda x, y, z: fur.hi if y >= 12 else fur.light if z >= 5 else fur.mid,
    )
    # Tall upright bunny ears with soft pink inner lining
    if with_ears:
        for s in (-1, 1):
            for dy in range(13, 21):
                w = 1 if dy >= 19 else 2
                for dx in range(w):
                    ex = s * (2 + dx)
                    p.put(ex, dy, 4, fur.hi if dy >= 19 else fur.light)
                    p.put(ex, dy, 3, fur.mid)
                    if dx == 0 and 14 <= dy <= 18:
                        p.put(ex, dy, 5, pink)
    # Expressive dark eyes & cute pink nose
    for s in (-1, 1):
        p.put(s * 3, 10, 8, eye)
        p.put(s * 3, 11, 8, eye)
        p.put(s * 3, 11, 9, "ffffff", bright=True)
    p.put(0, 9, 9, pink)


def _build_squirrel(p: VoxelPart, *, red: bool = False) -> None:
    if red:
        fur = Ramp.from_hex("c46848", "6b2c2a", "e08862", "f5ad86")
        belly = Ramp.from_hex("e8b896", "a67252", "f5d2b8", "ffe6d4")
    else:
        fur = Ramp.from_hex("7d5c52", "3d2822", "a38272", "c4a492")
        belly = Ramp.from_hex("c2b0a4", "7d6b62", "ded0c6", "f2e8e0")
    eye = hex_to_rgb("1c1614")
    # Scampering upright squirrel torso
    p.ellipsoid(
        0,
        5.2,
        0.0,
        4.4,
        5.0,
        4.8,
        lambda x, y, z: (
            belly.light
            if z >= 3 and abs(x) <= 2
            else fur.dark
            if y <= 1
            else fur.light
            if y >= 8
            else fur.mid
        ),
    )
    for s in (-1, 1):
        p.box(s * 3 - 1, s * 3 + 1, 0, 2, -1, 3, fur.dark)
        p.box(s * 2, s * 2 + 1, 5, 7, 4, 6, fur.light)
    # Rounded head + pointed triangular ears + tiny dark nose
    p.ellipsoid(
        0,
        11.2,
        3.2,
        4.0,
        3.8,
        4.2,
        lambda x, y, z: fur.hi if y >= 13 else fur.light if z > 4 else fur.mid,
    )
    for s in (-1, 1):
        p.box(s * 2, s * 3, 14, 16, 2, 3, fur.light)
        p.put(s * 3, 17, 2, fur.dark)
        p.put(s * 3, 11, 6, eye)
        p.put(s * 3, 12, 6, eye)
    p.put(0, 10, 7, "2e1c18")
    # Iconic huge fluffy S-curved bushy tail rising tall behind its back!
    p.tube(
        [
            (0.0, 3.5, -4.5, 2.2),
            (0.0, 6.5, -8.5, 3.0),
            (0.0, 11.5, -10.2, 3.6),
            (0.0, 16.5, -9.2, 3.8),
            (0.0, 19.5, -6.5, 3.2),
            (0.0, 18.5, -3.8, 2.2),
        ],
        lambda x, y, z, t: (
            fur.hi
            if t > 0.72
            else fur.light
            if abs(x) <= 1
            else fur.dark
            if t < 0.2
            else fur.mid
        ),
    )


def _build_mouse(p: VoxelPart) -> None:
    fur = Ramp.from_hex("585278", "2a2640", "7a749e", "9e98c2")
    pink = Ramp.from_hex("f28b68", "b5583c", "ffac8e", "ffc9b5")
    # Compact tiny low-slung mouse body (y=0..6)
    p.ellipsoid(
        0,
        3.0,
        -0.5,
        3.4,
        2.8,
        5.2,
        lambda x, y, z: fur.light if y >= 5 else fur.dark if y <= 1 else fur.mid,
    )
    # Pointed snout + pink nose
    p.ellipsoid(0, 2.8, 4.8, 2.2, 2.0, 2.6, fur.light)
    p.put(0, 3, 7, pink.light)
    # Cute round pink ears & tiny feet
    for s in (-1, 1):
        p.ellipsoid(s * 2.5, 5.6, 2.5, 1.4, 1.6, 1.0, pink.mid)
        p.put(s * 2, 4, 5, "12101a")
        p.box(s * 2, s * 2, 0, 1, 2, 3, pink.dark)
        p.box(s * 2, s * 2, 0, 1, -4, -3, pink.dark)
    # Long slender wiggly pink mouse tail!
    p.tube(
        [
            (0.0, 1.5, -5.5, 0.75),
            (1.0, 1.2, -9.0, 0.65),
            (-0.8, 1.2, -12.5, 0.55),
            (-1.5, 1.8, -15.0, 0.45),
        ],
        pink.mid,
    )


def _build_songbird(p: VoxelPart, variant: str) -> None:
    if variant == "blue":
        body = Ramp.from_hex("1668a8", "042d52", "3894d4", "72c2f5")
        belly = Ramp.from_hex("cbdce8", "7e95a8", "e6f0f7", "ffffff")
        crest = body
        beak = "f2c438"
    elif variant == "red":
        body = Ramp.from_hex("cc2222", "630e0e", "eb4238", "ff705c")
        belly = body
        crest = body
        beak = "ff8824"
    else:
        body = Ramp.from_hex("b8ab84", "574d35", "dcd0ad", "f2ebd4")
        belly = Ramp.from_hex("e8e0c8", "9e9478", "f5f0e0", "ffffff")
        crest = None
        beak = "f0b830"
    # Plump little flying/perched songbird body
    p.ellipsoid(
        0,
        7.0,
        0.0,
        3.8,
        3.5,
        5.2,
        lambda x, y, z: (
            belly.light if y <= 6 and z >= 0 else body.hi if y >= 10 else body.mid
        ),
    )
    # Cute head + black mask (Cardinal) / crest tuft
    p.ellipsoid(
        0,
        9.8,
        4.5,
        3.2,
        3.0,
        3.2,
        lambda x, y, z: (
            "1e1616"
            if (variant == "red" and z >= 7 and abs(x) <= 2 and y <= 10)
            else body.light
            if y >= 11
            else body.mid
        ),
    )
    if crest is not None:
        p.tube(
            [(0.0, 12.2, 4.5, 1.1), (0.0, 14.5, 2.8, 0.9), (0.0, 15.6, 1.5, 0.6)],
            crest.hi,
        )
    # Sharp little yellow/orange beak + bright eyes
    p.box(-1, 1, 9, 10, 7, 9, beak)
    p.put(0, 9, 10, beak)
    for s in (-1, 1):
        p.put(s * 3, 10, 6, "141418")
        # Spread arched songbird wings!
        p.tube(
            [
                (s * 3.5, 7.8, 0.5, 1.4),
                (s * 7.5, 10.5, -0.5, 1.3),
                (s * 11.2, 13.0, -1.5, 1.1),
                (s * 13.5, 14.2, -2.5, 0.7),
            ],
            lambda x, y, z, t: (
                body.dark if t > 0.78 else body.hi if t < 0.35 else body.mid
            ),
        )
        # Wing feather trailing edge
        for wx in range(4, 12):
            p.put(s * wx, 7 + (wx - 4) // 2, -2, body.dark)
        # Tiny tucked feet
        p.box(s * 2, s * 2, 2, 4, 0, 1, beak)
    # Fan tail feathers
    for tx in (-2, -1, 0, 1, 2):
        for tz in range(-9, -4):
            p.put(tx, 7 + (-5 - tz) // 2, tz, body.dark if tz <= -8 else body.mid)


def _build_duck(p: VoxelPart, *, white: bool = False) -> None:
    if white:
        body = Ramp.from_hex("dce2e8", "84909c", "f0f4f8", "ffffff")
        head = body
        neck_ring = None
    else:
        body = Ramp.from_hex("826048", "3d281c", "a67e62", "c9a284")
        head = Ramp.from_hex("187d48", "083b22", "2ea866", "5cd48e")
        neck_ring = "f5f5fa"
    bill = Ramp.from_hex("e6a618", "8c5806", "ffc838", "ffe478")
    # Plump floating/waddling duck body
    p.ellipsoid(
        0,
        6.2,
        -1.0,
        5.4,
        4.4,
        8.2,
        lambda x, y, z: (
            body.hi
            if y >= 9
            else body.dark
            if y <= 3
            else body.light
            if abs(x) >= 4
            else body.mid
        ),
    )
    # Folded wing contour on sides
    for s in (-1, 1):
        p.ellipsoid(
            s * 5.2,
            6.8,
            -1.5,
            1.4,
            2.8,
            5.2,
            lambda x, y, z: body.dark if y <= 5 else body.light,
        )
    # Swept tail feathers
    p.tube(
        [(0.0, 7.2, -8.5, 2.2), (0.0, 9.2, -11.5, 1.3), (0.0, 10.5, -13.0, 0.7)],
        body.dark,
    )
    # Graceful upright neck + optional Mallard white collar ring
    p.tube(
        [(0.0, 8.5, 5.0, 2.6), (0.0, 12.0, 6.2, 2.3), (0.0, 15.0, 6.8, 2.4)], head.mid
    )
    if neck_ring:
        p.rounded_layer(11, 2.6, 2.6, 2.6, neck_ring, cx=0, cz=5.8)
    # Rounded duck head + wide flat golden duck bill!
    p.ellipsoid(
        0, 15.8, 6.8, 3.6, 3.4, 4.0, lambda x, y, z: head.hi if y >= 18 else head.mid
    )
    p.box(
        -2,
        2,
        14,
        15,
        10,
        14,
        lambda x, y, z: bill.hi if y == 15 else bill.mid,
        cut_xz=1,
    )
    for s in (-1, 1):
        p.put(s * 3, 16, 9, "141418")
        # Orange webbed feet on y=0..2
        p.box(s * 2, s * 2, 1, 3, -1, 0, bill.mid)
        p.box(s * 2 - 1, s * 2 + 1, 0, 0, -1, 3, bill.light)


def _build_penguin(p: VoxelPart) -> None:
    back = Ramp.from_hex("1c3a4f", "0c1a26", "2e5875", "4a7c9c")
    belly = Ramp.from_hex("dceaf2", "92aec2", "f0f7fc", "ffffff")
    beak = Ramp.from_hex("e88424", "8c440a", "ffa444", "ffc678")
    # Tall upright dapper Penguin body (y=1..17)
    for y in range(2, 18):
        u = (y - 2) / 15.0
        rx = 4.6 + math.sin(u * math.pi) * 1.1
        rz = 4.2 + math.sin(u * math.pi) * 0.9
        p.rounded_layer(
            y,
            rx,
            rz,
            rz,
            lambda x, yy, z, rx=rx: (
                belly.hi
                if z >= 2 and abs(x) <= rx * 0.62
                else back.light
                if z <= -3 and yy >= 10
                else back.mid
            ),
            power=2.2,
        )
    # Cute rounded penguin head + orange beak + bright eyes
    p.ellipsoid(
        0, 20.0, 0.5, 4.2, 4.0, 4.2, lambda x, y, z: back.light if y >= 23 else back.mid
    )
    p.box(-1, 1, 19, 20, 4, 7, beak.light)
    p.put(0, 19, 8, beak.mid)
    for s in (-1, 1):
        p.put(s * 3, 21, 3, "ffffff", bright=True)
        p.put(s * 3, 21, 4, "0a1018")
        # Flippers hanging cleanly at sides
        p.tube(
            [
                (s * 5.2, 15.5, 0.0, 1.3),
                (s * 6.2, 10.5, -0.5, 1.2),
                (s * 5.8, 6.2, -1.0, 0.85),
            ],
            back.dark,
        )
        # Orange webbed feet resting on y=0..1
        p.box(s * 2 - 1, s * 2 + 1, 0, 1, -1, 4, beak.mid)


def _build_seagull(p: VoxelPart) -> None:
    white = Ramp.from_hex("e0e2e6", "8e929c", "f2f4f7", "ffffff")
    grey = Ramp.from_hex("969aa3", "4a4e57", "b8bcc7", "d6dae3")
    beak = Ramp.from_hex("f0b818", "966c06", "ffd442", "ffeb85")
    p.ellipsoid(
        0, 6.8, -0.5, 4.6, 4.0, 7.6, lambda x, y, z: white.hi if y >= 9 else white.mid
    )
    # Grey folded wings with crisp black wingtips!
    for s in (-1, 1):
        p.ellipsoid(
            s * 4.5,
            7.4,
            -1.8,
            1.5,
            2.8,
            5.8,
            lambda x, y, z: "202026" if z <= -6 else grey.light if y >= 8 else grey.mid,
        )
    # Tail + upright neck & sleek seagull head
    p.box(-2, 2, 7, 8, -11, -7, white.light)
    p.tube([(0.0, 8.8, 4.8, 2.4), (0.0, 12.8, 6.2, 2.3)], white.hi)
    p.ellipsoid(0, 14.2, 6.5, 3.4, 3.2, 3.8, white.hi)
    # Sharp bright yellow seagull beak with red tip dot!
    p.box(-1, 1, 13, 14, 10, 14, beak.light)
    p.put(0, 13, 13, "e62e24")
    for s in (-1, 1):
        p.put(s * 3, 15, 8, "18181e")
        p.box(s * 2, s * 2, 1, 3, 0, 0, beak.mid)
        p.box(s * 2 - 1, s * 2 + 1, 0, 0, -1, 3, beak.light)


def _build_owl(p: VoxelPart) -> None:
    brown = Ramp.from_hex("7a4624", "3d200e", "9e6238", "bf8254")
    cream = Ramp.from_hex("d9c8b4", "8c7864", "ede0d0", "faf4ec")
    gold = hex_to_rgb("ffd22e")
    # Plump feathered oval owl body (y=2..14)
    p.ellipsoid(
        0,
        8.5,
        0.0,
        5.8,
        6.5,
        5.2,
        lambda x, y, z: (
            cream.light
            if z >= 3 and abs(x) <= 3 and (y % 2 == 0)
            else brown.light
            if z >= 3 and abs(x) <= 3
            else brown.dark
            if y <= 3
            else brown.mid
        ),
    )
    # Folded wing silhouettes on sides
    for s in (-1, 1):
        p.ellipsoid(s * 5.6, 8.2, -0.5, 1.4, 5.0, 3.8, brown.dark)
    # Big round owl head with cream facial discs & feathered ear tufts!
    p.ellipsoid(
        0,
        16.5,
        0.5,
        5.6,
        4.6,
        4.8,
        lambda x, y, z: (
            cream.hi
            if z >= 4 and abs(x) <= 4 and 14 <= y <= 18
            else brown.light
            if y >= 19
            else brown.mid
        ),
    )
    for s in (-1, 1):
        # Ear tufts angling up & out
        p.tube([(s * 3.8, 19.8, 1.0, 1.3), (s * 5.8, 22.8, 0.5, 0.9)], brown.dark)
        # Huge luminous golden-ringed owl eyes!
        for ex in (1, 2, 3):
            for ey in (15, 16, 17):
                is_pupil = ex == 2 and ey == 16
                p.put(
                    s * ex, ey, 5, "120e0c" if is_pupil else gold, bright=(not is_pupil)
                )
        # Yellow talons gripping ground (y=0..2)
        p.box(s * 2 - 1, s * 2 + 1, 0, 1, 0, 3, gold)
    # Hooked little beak centered between facial discs
    p.put(0, 15, 6, gold)
    p.put(0, 14, 6, "c98418")


def _build_frog(p: VoxelPart) -> None:
    # Vanilla NPC 361: Vibrant Red-Eyed Tree Frog!
    green = Ramp.from_hex("68c70a", "226304", "92eb28", "c4ff5e")
    cyan = hex_to_rgb("68f0c0")
    red = hex_to_rgb("ff1c24")
    blue = hex_to_rgb("1c48d4")
    orange = hex_to_rgb("ff7818")
    # Crouched plump frog torso angling up toward front
    p.ellipsoid(
        0,
        4.2,
        0.0,
        4.8,
        3.4,
        5.8,
        lambda x, y, z: (
            cyan if y <= 2 and z >= 1 else green.hi if y >= 6 else green.mid
        ),
    )
    # Big bulging crimson red tree-frog eyes perched on top!
    for s in (-1, 1):
        p.ellipsoid(
            s * 3.0,
            7.6,
            3.8,
            1.8,
            1.8,
            1.8,
            lambda x, y, z: "140808" if z >= 5 and abs(x) == 3 else red,
            bright=True,
        )
        # Bent folded hind legs with blue thighs & orange webbed toes!
        p.ellipsoid(
            s * 5.0,
            3.2,
            -2.5,
            1.8,
            2.5,
            3.2,
            lambda x, y, z: blue if y <= 2 else green.dark,
        )
        p.box(s * 5 - 1, s * 5 + 1, 0, 0, -2, 2, orange)
        # Front legs
        p.box(
            s * 3,
            s * 4,
            0,
            3,
            4,
            5,
            lambda x, y, z: orange if y == 0 else blue if y == 1 else green.light,
        )


def _build_goldfish(p: VoxelPart) -> None:
    gold = Ramp.from_hex("f2b400", "9e6200", "ffd740", "fff094")
    # Streamlined plump fish body (swimming along +Z)
    p.ellipsoid(
        0,
        6.5,
        1.5,
        3.6,
        4.8,
        7.2,
        lambda x, y, z: (
            gold.hi
            if y >= 9
            else gold.dark
            if y <= 3
            else gold.light
            if abs(x) >= 2
            else gold.mid
        ),
    )
    # Cute big shimmering eyes on sides of head
    for s in (-1, 1):
        p.put(s * 3, 7, 6, "ffffff", bright=True)
        p.put(s * 3, 7, 7, "181410")
        # Flowing side pectoral fins
        p.tube([(s * 3.5, 5.2, 2.0, 0.9), (s * 6.0, 3.8, -0.5, 0.7)], gold.hi)
    # Flowing crest dorsal fin on top
    for z in range(-4, 5):
        h = 11 + int(2.6 * math.sin((z + 4) / 8.0 * math.pi))
        for y in range(10, h + 1):
            p.put(0, y, z, gold.hi if y == h else gold.light)
    # Graceful forked fan tail fin!
    for z in range(-12, -5):
        spread = (-5 - z) * 0.75 + 1.2
        for y in range(int(6.5 - spread), int(6.5 + spread) + 1):
            if abs(y - 6.5) < (-8 - z) * 0.65:
                continue  # V-fork notch!
            p.put(0, y, z, gold.hi if z <= -10 else gold.light)


def _build_worm(p: VoxelPart, kind: str) -> None:
    if kind == "truffle":
        body = Ramp.from_hex("c4c2a4", "6e6d56", "e0dec4", "f5f4e0")
        glow = hex_to_rgb("4a74ff")
        # Long sleek crawling glowing Truffle Worm!
        p.tube(
            [
                (0.0, 2.2, 9.5, 2.1),
                (0.5, 2.2, 5.0, 2.0),
                (-0.5, 2.2, 0.0, 1.9),
                (0.5, 2.2, -5.0, 1.8),
                (0.0, 2.0, -9.5, 1.5),
            ],
            lambda x, y, z, t: (
                glow
                if (t < 0.16 or t > 0.86 or int(t * 14) % 3 == 1 and y >= 3)
                else body.hi
                if y >= 3
                else body.mid
            ),
            bright=False,
        )
        # Glowing blue eyes & luminous spots on truffle worm
        for s in (-1, 1):
            p.put(s * 1, 3, 11, glow, bright=True)
        for z in (-7, -2, 3, 8):
            p.put(0, 4, z, "78a4ff", bright=True)
    elif kind == "enchanted":
        pink = Ramp.from_hex("db14a8", "6b0054", "ff5ec4", "ffa8e2")
        belly = hex_to_rgb("ffd2a8")
        # Arched magical glowing Enchanted Nightcrawler!
        p.tube(
            [
                (0.0, 1.8, 7.0, 1.8),
                (0.0, 4.8, 3.0, 2.0),
                (0.0, 6.2, 0.0, 2.1),
                (0.0, 4.8, -3.0, 2.0),
                (0.0, 1.8, -7.0, 1.7),
            ],
            lambda x, y, z, t: (
                belly if y <= 2 else pink.hi if int(t * 10) % 2 == 0 else pink.mid
            ),
            bright=True,
        )
    else:
        peach = Ramp.from_hex("e8865c", "9e4424", "ffb08c", "ffd4be")
        # Classic cute arched earthworm
        p.tube(
            [
                (0.0, 1.5, 6.2, 1.6),
                (0.0, 4.4, 2.6, 1.8),
                (0.0, 5.6, 0.0, 1.8),
                (0.0, 4.4, -2.6, 1.8),
                (0.0, 1.5, -6.2, 1.5),
            ],
            lambda x, y, z, t: (
                peach.dark
                if int(t * 12) % 3 == 0
                else peach.hi
                if y >= 5
                else peach.mid
            ),
        )


def _build_snail(p: VoxelPart, *, glowing: bool = False) -> None:
    if glowing:
        body = Ramp.from_hex("66b8c4", "2a5966", "94e4f0", "c8f8ff")
        shell = Ramp.from_hex("3a5ce6", "14208c", "6e92ff", "a8c2ff")
    else:
        body = Ramp.from_hex("8c7d64", "4a4030", "b5a58a", "d4c6ad")
        shell = Ramp.from_hex("7a6042", "3d2d1b", "a3845e", "c4a57c")
    # Crawling flat muscular foot resting cleanly on y=0..2
    p.tube(
        [
            (0.0, 1.5, 8.5, 2.2),
            (0.0, 1.6, 3.0, 2.5),
            (0.0, 1.6, -3.5, 2.4),
            (0.0, 1.2, -8.0, 1.6),
        ],
        lambda x, y, z, t: body.light if y >= 2 else body.dark if y == 0 else body.mid,
    )
    # Cute raised head & twin eyestalk antennae!
    p.ellipsoid(0, 3.8, 7.2, 2.2, 2.2, 2.4, body.light)
    for s in (-1, 1):
        p.tube([(s * 1.2, 5.0, 8.0, 0.65), (s * 2.4, 8.5, 10.2, 0.55)], body.light)
        p.put(s * 2, 9, 10, "78f8ff" if glowing else "1c1814", bright=glowing)
    # Sculpted domed 3D coiled spiral snail shell!
    p.ellipsoid(
        0,
        7.5,
        -2.2,
        4.6,
        5.5,
        5.8,
        lambda x, y, z: (
            shell.dark
            if abs(math.hypot(y - 7.5, z + 2.2) - 2.6) < 0.75
            else shell.hi
            if y >= 11
            else shell.light
            if abs(x) >= 3
            else shell.mid
        ),
        bright=glowing,
    )


def _build_grasshopper(p: VoxelPart) -> None:
    green = Ramp.from_hex("52a656", "245228", "7ad67e", "acf2b0")
    # Slender horizontal insect abdomen + thorax + angled head
    p.tube(
        [
            (0.0, 4.5, 6.2, 2.0),
            (0.0, 4.6, 2.0, 2.2),
            (0.0, 4.2, -3.0, 1.9),
            (0.0, 3.6, -8.5, 1.2),
        ],
        lambda x, y, z, t: green.hi if y >= 6 else green.dark if y <= 3 else green.mid,
    )
    for s in (-1, 1):
        p.put(s * 2, 5, 7, "1a241a")
        # Long swept antennae
        p.tube([(s * 1.2, 5.8, 7.5, 0.5), (s * 2.8, 8.2, 10.8, 0.45)], green.light)
        # Signature tall bent jumping hind legs!
        p.tube(
            [
                (s * 2.2, 4.2, -1.5, 0.8),
                (s * 4.2, 8.5, -5.5, 0.85),
                (s * 4.5, 0.8, -8.0, 0.65),
            ],
            green.dark,
        )
        # Front & mid walking legs
        p.tube([(s * 2.0, 3.6, 3.5, 0.6), (s * 4.2, 0.8, 5.2, 0.55)], green.mid)
        p.tube([(s * 2.0, 3.6, 0.5, 0.6), (s * 4.4, 0.8, 0.5, 0.55)], green.mid)


def _build_scorpion(p: VoxelPart, *, black: bool = False) -> None:
    if black:
        chitin = Ramp.from_hex("4e4056", "1e1824", "786685", "a694b5")
        stinger = "e8d4f5"
    else:
        chitin = Ramp.from_hex("e07a24", "73280a", "f5ad46", "ffe67a")
        stinger = "641608"
    # Segmented armored carapace body
    p.ellipsoid(
        0,
        3.6,
        0.5,
        4.6,
        2.6,
        6.8,
        lambda x, y, z: (
            chitin.dark
            if int(z) % 3 == 0 and y >= 5
            else chitin.hi
            if y >= 5
            else chitin.mid
        ),
    )
    # Two raised curved front claws/pincers!
    for s in (-1, 1):
        p.tube(
            [
                (s * 3.0, 3.8, 6.2, 1.1),
                (s * 5.8, 4.4, 9.8, 1.3),
                (s * 4.6, 4.8, 12.6, 1.2),
            ],
            chitin.light,
        )
        # Split pincer claw tips
        p.tube([(s * 4.6, 4.8, 12.6, 0.8), (s * 3.0, 5.0, 14.5, 0.65)], chitin.hi)
        p.tube([(s * 4.6, 4.8, 12.6, 0.8), (s * 5.8, 4.8, 14.2, 0.65)], chitin.dark)
        # 4 pairs of splayed arachnid legs touching y=0
        for lz in (4.0, 1.5, -1.0, -3.5):
            p.tube(
                [
                    (s * 4.0, 3.2, lz, 0.65),
                    (s * 7.2, 3.6, lz, 0.6),
                    (s * 8.8, 0.6, lz - 0.5, 0.55),
                ],
                chitin.dark,
            )
    # Dramatic arching segmented tail curling forward over back with sharp stinger!
    p.tube(
        [
            (0.0, 4.2, -6.0, 2.0),
            (0.0, 7.2, -9.8, 1.8),
            (0.0, 11.8, -10.5, 1.6),
            (0.0, 15.2, -7.2, 1.4),
            (0.0, 15.8, -2.5, 1.3),
            (0.0, 13.6, 0.5, 0.85),
        ],
        lambda x, y, z, t: (
            stinger if t > 0.86 else chitin.hi if int(t * 10) % 2 == 0 else chitin.mid
        ),
    )


def _build_butterfly(p: VoxelPart) -> None:
    body = Ramp.from_hex("363a44", "181a20", "575d6b", "7a8294")
    wing = Ramp.from_hex("eb6016", "26242a", "ff9824", "ffd452")
    # Slender butterfly thorax & abdomen hovering cleanly
    p.tube(
        [(0.0, 7.5, 5.0, 1.2), (0.0, 7.0, 0.0, 1.3), (0.0, 6.2, -5.5, 1.0)], body.mid
    )
    for s in (-1, 1):
        # Delicate antennae
        p.tube([(s * 0.8, 8.5, 5.5, 0.45), (s * 2.5, 11.2, 8.2, 0.4)], body.dark)
        # Wide sculpted angled Monarch butterfly wings (forewing + hindwing)!
        for r in range(2, 12):
            for z in range(-7, 7):
                # Butterfly wing silhouette in (r, z)
                fore = (
                    z >= -1 and ((r - 6.5) / 6.0) ** 2 + ((z - 2.8) / 4.2) ** 2 <= 1.0
                )
                hind = z <= 0 and ((r - 4.8) / 4.2) ** 2 + ((z + 3.6) / 3.8) ** 2 <= 1.0
                if not (fore or hind):
                    continue
                wy = 7 + round(r * 1.15)
                is_edge = r >= 10 or z >= 5 or z <= -6 or (z == 0 and r >= 5)
                is_spot = is_edge and (r + z) % 3 == 0
                c = (
                    "ffffff"
                    if is_spot
                    else wing.dark
                    if is_edge
                    else wing.hi
                    if r <= 6 and z >= 1
                    else wing.mid
                )
                p.put(s * r, wy, z, c, bright=is_spot)
                p.put(s * r, wy - 1, z, wing.dark if is_edge else wing.mid)


def _build_firefly(p: VoxelPart, *, lightning: bool = False) -> None:
    dark = Ramp.from_hex("2e3a46", "141a22", "4a5c6e", "687e94")
    wing = Ramp.from_hex("d4e6eb", "8aa4ad", "edf7fa", "ffffff")
    glow = hex_to_rgb("68f0ff" if lightning else "ccff54")
    glow_hi = hex_to_rgb("c8fcff" if lightning else "f4ffad")
    # Tiny hovering bug thorax & glowing lantern abdomen!
    p.ellipsoid(0, 7.5, 2.5, 2.2, 2.0, 2.6, dark.mid)
    p.ellipsoid(
        0,
        6.8,
        -2.2,
        2.4,
        2.4,
        3.2,
        lambda x, y, z: glow_hi if z <= -3 or y >= 8 else glow,
        bright=True,
    )
    # Fluttering translucent-white raised wings
    for s in (-1, 1):
        p.tube(
            [
                (s * 1.8, 8.8, 1.5, 0.9),
                (s * 5.2, 11.8, -0.5, 1.3),
                (s * 7.2, 12.8, -2.2, 0.9),
            ],
            wing.hi,
            bright=True,
        )
        p.put(s * 1, 9, 5, dark.light)


def _build_jungle_bait(p: VoxelPart, kind: str) -> None:
    if kind == "grubby":
        col = Ramp.from_hex("6638c4", "261078", "9664eb", "c49cff")
        # Plump ribbed royal-purple jungle grub
        p.ellipsoid(
            0,
            3.2,
            0.0,
            4.2,
            3.2,
            6.5,
            lambda x, y, z: col.dark if z % 3 == 0 else col.hi if y >= 5 else col.mid,
        )
        p.put(-1, 3, 6, "140a24")
        p.put(1, 3, 6, "140a24")
    elif kind == "sluggy":
        col = Ramp.from_hex("c48a32", "6e3a0c", "e6b458", "ffe08c")
        # Plump golden-amber jungle slug with raised front & twin eyestalks
        p.tube(
            [
                (0.0, 3.8, 5.5, 2.6),
                (0.0, 3.2, 1.5, 3.0),
                (0.0, 2.6, -3.0, 2.8),
                (0.0, 1.8, -7.2, 1.8),
            ],
            lambda x, y, z, t: col.hi if y >= 5 else col.dark if y <= 1 else col.mid,
        )
        for s in (-1, 1):
            p.tube([(s * 1.4, 5.8, 6.2, 0.6), (s * 2.2, 9.0, 8.0, 0.55)], col.light)
            p.put(s * 2, 9, 8, "2e1808")
    else:
        # Buggy: emerald-green head + ruby-crimson domed spotted shell + antennae!
        shell = Ramp.from_hex("c42848", "660c26", "eb5270", "ff8ca3")
        head = Ramp.from_hex("2ea848", "0e4a1c", "5cd470", "96f5a4")
        p.ellipsoid(
            0,
            4.2,
            -1.2,
            4.6,
            4.0,
            5.2,
            lambda x, y, z: shell.hi if y >= 7 else shell.dark if y <= 1 else shell.mid,
        )
        p.ellipsoid(0, 3.5, 4.5, 3.2, 2.8, 2.8, head.mid)
        for s in (-1, 1):
            p.put(s * 2, 4, 7, "141c14")
            p.tube([(s * 1.4, 5.6, 5.5, 0.5), (s * 2.6, 8.2, 7.5, 0.45)], shell.light)
            for lz in (2, -1, -4):
                p.box(s * 4, s * 5, 0, 1, lz, lz, head.dark)


def _build_turtle(p: VoxelPart, *, jungle: bool = False) -> None:
    if jungle:
        shell = Ramp.from_hex("287a24", "0a3812", "58b038", "a4db48")
        skin = Ramp.from_hex("58a828", "224f0c", "88d644", "b8f274")
    else:
        shell = Ramp.from_hex("966810", "4a2a04", "c49c24", "e8c84e")
        skin = Ramp.from_hex("2ea858", "0d4a26", "58d482", "8cf2ad")
    # Plump domed hexagonal turtle carapace (y=2..10)
    p.ellipsoid(
        0,
        5.5,
        -0.5,
        7.2,
        5.0,
        8.6,
        lambda x, y, z: (
            shell.dark
            if y <= 3 or (abs(x) % 4 == 0 and y >= 7) or (abs(z) % 4 == 0 and y >= 7)
            else shell.hi
            if y >= 9
            else shell.light
            if y >= 7
            else shell.mid
        ),
        power=2.1,
    )
    # Rim flange around bottom of shell
    p.rounded_layer(3, 7.8, 9.0, 9.0, shell.dark, cz=-0.5, power=2.0)
    # Outstretched cute green turtle head + bright eye
    p.tube([(0.0, 4.2, 7.5, 2.0), (0.0, 5.4, 11.2, 2.4)], skin.mid)
    for s in (-1, 1):
        p.put(s * 2, 6, 12, "141c14")
        # 4 sturdy paddling turtle legs resting on y=0..3
        p.box(s * 5 - 1, s * 5 + 1, 0, 3, 4, 6, skin.mid)
        p.box(s * 5 - 1, s * 5 + 1, 0, 3, -6, -4, skin.dark)
    # Tiny tail
    p.tube([(0.0, 3.2, -8.5, 1.0), (0.0, 2.8, -11.0, 0.55)], skin.dark)


def _build_ladybug(p: VoxelPart) -> None:
    red = Ramp.from_hex("cc2420", "6e0a0e", "f0463c", "ff7c6e")
    black = Ramp.from_hex("282c34", "121418", "444a57", "626a7a")
    # Glossy domed crimson ladybug shell (y=1..7)
    spots = [(3, 5, 1), (-3, 5, 1), (3, 4, -3), (-3, 4, -3), (2, 6, -1), (-2, 6, -1)]
    p.ellipsoid(
        0,
        3.8,
        -0.8,
        4.6,
        3.6,
        5.4,
        lambda x, y, z: (
            black.dark
            if x == 0 and y >= 4
            else black.dark
            if any(math.dist((x, y, z), sp) <= 1.25 for sp in spots)
            else red.hi
            if y >= 6
            else red.mid
        ),
        power=2.0,
    )
    # Cute black head with tiny white cheek spots + 6 little legs
    p.ellipsoid(0, 3.0, 4.6, 2.8, 2.4, 2.2, black.mid)
    for s in (-1, 1):
        p.put(s * 2, 4, 6, "ffffff", bright=True)
        for lz in (2, -1, -4):
            p.box(s * 4, s * 5, 0, 1, lz, lz, black.dark)


def _build_dolphin(p: VoxelPart) -> None:
    blue = Ramp.from_hex("8c9ab8", "3c4466", "b4c2de", "dce6f7")
    belly = Ramp.from_hex("d4dce8", "8c96ab", "ebf0f7", "ffffff")
    # Sleek streamlined swimming dolphin body along +Z!
    p.tube(
        [
            (0.0, 6.2, 13.5, 1.4),  # pointed dolphin beak/rostrum
            (0.0, 7.2, 9.5, 3.2),  # melon forehead
            (0.0, 7.8, 3.5, 4.2),  # broad torso
            (0.0, 7.4, -3.5, 3.4),  # tapering tail stock
            (0.0, 6.5, -10.5, 2.0),
            (0.0, 5.8, -14.5, 1.1),
        ],
        lambda x, y, z, t: (
            belly.light if y <= 5.8 else blue.hi if y >= 10.5 else blue.mid
        ),
    )
    # Swept curved dorsal fin on back
    p.tube(
        [(0.0, 11.2, 2.0, 1.3), (0.0, 14.2, -1.0, 1.0), (0.0, 15.4, -3.0, 0.55)],
        blue.dark,
    )
    # Pectoral flippers + horizontal tail flukes!
    for s in (-1, 1):
        p.put(s * 3, 7, 10, "141824")
        p.tube(
            [
                (s * 3.5, 5.8, 4.5, 1.1),
                (s * 7.2, 3.5, 1.8, 0.9),
                (s * 9.0, 2.5, 0.2, 0.55),
            ],
            blue.dark,
        )
        p.tube(
            [
                (0.0, 5.8, -14.2, 1.0),
                (s * 4.5, 5.8, -16.5, 0.95),
                (s * 7.0, 5.8, -17.8, 0.6),
            ],
            blue.dark,
        )


def build_critter(name: str) -> CharacterRig:
    rig = CharacterRig(name)
    part = rig.add_part("Body", (0.0, 4.0, 0.0))

    if name == "Bunny":
        _build_bunny(part)
    elif name == "Squirrel":
        _build_squirrel(part, red=False)
    elif name == "SquirrelRed":
        _build_squirrel(part, red=True)
    elif name == "Mouse":
        _build_mouse(part)
    elif name == "Bird":
        _build_songbird(part, "tan")
    elif name == "BirdBlue":
        _build_songbird(part, "blue")
    elif name == "BirdRed":
        _build_songbird(part, "red")
    elif name == "Duck":
        _build_duck(part, white=False)
    elif name == "DuckWhite":
        _build_duck(part, white=True)
    elif name == "Penguin":
        _build_penguin(part)
    elif name == "Seagull":
        _build_seagull(part)
    elif name == "Owl":
        _build_owl(part)
    elif name == "Frog":
        _build_frog(part)
    elif name == "Goldfish":
        _build_goldfish(part)
    elif name == "Worm":
        _build_worm(part, "earth")
    elif name == "TruffleWorm":
        _build_worm(part, "truffle")
    elif name == "EnchantedNightcrawler":
        _build_worm(part, "enchanted")
    elif name == "Snail":
        _build_snail(part, glowing=False)
    elif name == "GlowingSnail":
        _build_snail(part, glowing=True)
    elif name == "Grasshopper":
        _build_grasshopper(part)
    elif name == "Scorpion":
        _build_scorpion(part, black=False)
    elif name == "ScorpionBlack":
        _build_scorpion(part, black=True)
    elif name == "Butterfly":
        _build_butterfly(part)
    elif name == "Firefly":
        _build_firefly(part, lightning=False)
    elif name == "LightningBug":
        _build_firefly(part, lightning=True)
    elif name == "Grubby":
        _build_jungle_bait(part, "grubby")
    elif name == "Sluggy":
        _build_jungle_bait(part, "sluggy")
    elif name == "Buggy":
        _build_jungle_bait(part, "buggy")
    elif name == "Turtle":
        _build_turtle(part, jungle=False)
    elif name == "TurtleJungle":
        _build_turtle(part, jungle=True)
    elif name == "LadyBug":
        _build_ladybug(part)
    elif name == "Dolphin":
        _build_dolphin(part)
    else:
        raise ValueError(f"Unknown Batch B critter: {name}")

    # Shift grounded critters so min_y == 0 cleanly
    min_y = min(y for (_, y, _) in part.cells)
    if min_y != 0 and name not in (
        "Bird",
        "BirdBlue",
        "BirdRed",
        "Butterfly",
        "Firefly",
        "LightningBug",
        "Goldfish",
        "Dolphin",
    ):
        part.cells = {(x, y - min_y, z): v for (x, y, z), v in part.cells.items()}
    return rig


def render_previews(out_dir: Path) -> None:
    from PIL import Image, ImageDraw

    names = [c[0] for c in CRITTERS_B]
    (out_dir / "project.godot").write_text(
        'config_version=5\n[application]\nconfig/name="batch-b-critters"\n'
    )
    (out_dir / "manifest.json").write_text(json.dumps(names, indent=2))

    (out_dir / "render_critters.gd").write_text("""extends SceneTree

func _initialize():
\tdraw.call_deferred()

func _meshes(n):
\tvar out := []
\tif n is MeshInstance3D:
\t\tout.append(n)
\tfor c in n.get_children():
\t\tout.append_array(_meshes(c))
\treturn out

func _aabb(n) -> AABB:
\tvar bb := AABB()
\tvar first := true
\tfor mi in _meshes(n):
\t\tvar a: AABB = mi.mesh.get_aabb()
\t\ta.position += mi.position
\t\tbb = a if first else bb.merge(a)
\t\tfirst = false
\treturn bb

func draw():
\troot.borderless = true
\troot.size = Vector2i(320, 320)
\tawait process_frame
\tawait process_frame

\tvar names: Array = JSON.parse_string(FileAccess.get_file_as_string("res://manifest.json"))
\tvar cam := Camera3D.new()
\tcam.projection = Camera3D.PROJECTION_ORTHOGONAL
\troot.add_child(cam)

\tvar env := Environment.new()
\tenv.background_mode = Environment.BG_COLOR
\tenv.background_color = Color("243248")
\tenv.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
\tenv.ambient_light_color = Color.WHITE
\tenv.ambient_light_energy = 0.56
\tcam.environment = env

\tvar key := DirectionalLight3D.new()
\tkey.light_energy = 0.80
\tkey.rotation_degrees = Vector3(-34, -32, 0)
\troot.add_child(key)

\tvar rim := DirectionalLight3D.new()
\trim.light_energy = 0.28
\trim.light_color = Color("b8d4ff")
\trim.rotation_degrees = Vector3(-18, 145, 0)
\troot.add_child(rim)

\tvar stage := Node3D.new()
\troot.add_child(stage)
\tDirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path("res://shots"))

\tfor n in names:
\t\tvar doc := GLTFDocument.new()
\t\tvar state := GLTFState.new()
\t\tif doc.append_from_file(ProjectSettings.globalize_path("res://%s.glb" % n), state) != OK:
\t\t\tpush_error(n); quit(1); return
\t\tvar m := doc.generate_scene(state)
\t\tfor mi in _meshes(m):
\t\t\tfor s in mi.mesh.get_surface_count():
\t\t\t\tvar mat = mi.mesh.surface_get_material(s)
\t\t\t\tif mat is BaseMaterial3D:
\t\t\t\t\tmat.specular_mode = BaseMaterial3D.SPECULAR_DISABLED
\t\tstage.add_child(m)
\t\tvar bb := _aabb(m)
\t\tvar center := bb.get_center()
\t\tvar span: float = max(bb.size.x, max(bb.size.y, bb.size.z)) * 1.48
\t\tcam.size = max(0.42, span)
\t\tcam.look_at_from_position(center + Vector3(0.0, span * 0.22, 4.0), center, Vector3.UP)
\t\tfor shot in [["front", 0.0], ["iso", 38.0], ["side", 90.0], ["back", 180.0]]:
\t\t\tstage.rotation_degrees = Vector3(0.0, shot[1], 0.0)
\t\t\tawait process_frame
\t\t\tawait RenderingServer.frame_post_draw
\t\t\troot.get_texture().get_image().save_png("res://shots/%s_%s.png" % [n, shot[0]])
\t\tm.queue_free()
\t\tawait process_frame
\tquit(0)
""")

    env = dict(os.environ, T3_CAPTURE_SIZE="320x320")
    subprocess.run(
        [
            "python3",
            str(ROOT / "scripts/godot_offscreen.py"),
            "--timeout",
            "120",
            str(ROOT / "specified_godot/bin/godot.linuxbsd.editor.x86_64.mono"),
            "--path",
            str(out_dir),
            "--script",
            "render_critters.gd",
        ],
        env=env,
        check=True,
    )

    shots = out_dir / "shots"
    img_root = ROOT / "vanilla-resource/Images"
    sprite_map = {n: (nid, fr) for n, nid, fr in CRITTERS_B}

    def load_vanilla(n: str, size: int = 210) -> Image.Image:
        card = Image.new("RGBA", (size, size), (36, 50, 72, 255))
        nid, frames = sprite_map[n]
        p = img_root / f"NPC_{nid}.png"
        if p.exists():
            im = Image.open(p).convert("RGBA")
            f0 = im.crop((0, 0, im.width, im.height // frames))
            bbox = f0.getbbox()
            if bbox:
                f0 = f0.crop(bbox)
            sc = max(
                1,
                min(
                    (size - 32) // max(1, f0.width), (size - 32) // max(1, f0.height), 6
                ),
            )
            s = f0.resize((f0.width * sc, f0.height * sc), Image.NEAREST)
            card.alpha_composite(s, ((size - s.width) // 2, (size - s.height) // 2))
        return card

    # 1. Hero 8x4 Grid
    cols, rows, tile = 8, 4, 220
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
        pd.text((x0 + 8, y0 + tile + 4), n, fill=(235, 242, 252, 255))
    party.save(out_dir / "party_critters_b.png")

    # 2. 4 comparison sheets (8 critters per sheet: Vanilla | Front | 3/4 | Side | Back)
    headers = ["Vanilla 2D", "3D Front", "3D 3/4", "3D Side", "3D Back"]
    cell, label_w, header_h = 200, 185, 34
    sheet_files: list[str] = []
    for si in range(0, len(names), 8):
        chunk = names[si : si + 8]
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
        fname = f"compare_part{si // 8 + 1}.png"
        sheet.save(out_dir / fname)
        sheet_files.append(fname)

    imgs_html = "\n".join(
        f'<h2>Sheet {i + 1}</h2><img src="{fn}" style="max-width:100%;border:1px solid #456;">'
        for i, fn in enumerate(sheet_files)
    )
    (out_dir / "review.html").write_text(
        f"""<!doctype html><html><head><meta charset="utf-8"><title>Batch B: 32 Classic Critters Review</title>
<style>body{{background:#182232;color:#e6eef8;font-family:sans-serif;padding:20px}}img{{display:block;margin:12px 0}}</style>
</head><body>
<h1>Batch B — 32 Classic Critters (0.026m Miniature Voxel Sculpt)</h1>
<h2>Hero Lineup (32 Critters)</h2>
<img src="party_critters_b.png" style="max-width:100%;border:1px solid #456;">
{imgs_html}
</body></html>"""
    )
    print(
        f"Rendered Batch B party + {len(sheet_files)} sheets in {out_dir}", flush=True
    )


def main() -> None:
    argv = sys.argv[1:]
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]
    OUT.mkdir(parents=True, exist_ok=True)
    if "--render-only" in argv:
        render_previews(OUT)
        return
    for name, _, _ in CRITTERS_B:
        rig = build_critter(name)
        rig.export_blender(OUT, voxel_size=CRITTER_VOXEL, save_blend=True)
        print(
            f"Exported Critter 3D: {name} ({sum(len(p.cells) for p in rig.parts)} voxels)",
            flush=True,
        )
    (OUT / "manifest.json").write_text(json.dumps([c[0] for c in CRITTERS_B], indent=2))
    print(f"Built {len(CRITTERS_B)} Batch B critters in {OUT}", flush=True)


if __name__ == "__main__":
    main()
