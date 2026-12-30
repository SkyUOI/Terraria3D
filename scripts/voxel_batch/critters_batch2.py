"""blender -b --python-exit-code 1 -P scripts/voxel_batch/critters_batch2.py

Batch C1: 34 Exotic, Aquatic, Dragonfly, Tropical Bird, Fairy, Underworld & Special
Terraria 1.4.5.8 Critters sculpted at 0.026m miniature voxel resolution with
authentic vanilla palettes and baked per-vertex voxel corner AO.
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

from critters_batch1 import _build_bunny
from town_npc_rig import CharacterRig, Ramp, VoxelPart, hex_to_rgb

OUT = ROOT / ".godot/batch-c1-critters"
CRITTER_VOXEL = 0.026

CRITTERS_C1: list[tuple[str, int, int]] = [
    ("BlackDragonfly", 595, 4),
    ("BlueDragonfly", 596, 4),
    ("GreenDragonfly", 597, 4),
    ("OrangeDragonfly", 598, 4),
    ("RedDragonfly", 599, 4),
    ("YellowDragonfly", 600, 4),
    ("ScarletMacaw", 671, 6),
    ("BlueMacaw", 672, 6),
    ("Toucan", 673, 6),
    ("YellowCockatiel", 674, 6),
    ("GrayCockatiel", 675, 6),
    ("Grebe", 608, 15),
    ("Grebe2", 609, 15),
    ("PenguinBlack", 149, 12),
    ("FairyCritterPink", 583, 4),
    ("FairyCritterGreen", 584, 4),
    ("FairyCritterBlue", 585, 4),
    ("EmpressButterfly", 661, 3),
    ("HellButterfly", 653, 3),
    ("Lavafly", 654, 4),
    ("MagmaSnail", 655, 6),
    ("Shimmerfly", 677, 5),
    ("Stinkbug", 669, 8),
    ("Maggot", 606, 2),
    ("Rat", 610, 6),
    ("WaterStrider", 612, 5),
    ("Pupfish", 607, 6),
    ("SeaTurtle", 625, 12),
    ("Seahorse", 626, 6),
    ("Pufferfish", 688, 6),
    ("BunnySlimed", 303, 7),
    ("BunnyXmas", 337, 7),
    ("PartyBunny", 540, 7),
    ("BoundTownSlimeYellow", 687, 13),
]


def _build_dragonfly(p: VoxelPart, color_key: str) -> None:
    palettes = {
        "black": (Ramp.from_hex("363047", "16121f", "574e70", "8276a3"), "a8c2f0"),
        "blue": (Ramp.from_hex("287cd4", "0a2a7a", "5cc8ff", "a6e6ff"), "b8d4ff"),
        "green": (Ramp.from_hex("08b470", "02564a", "5aff9c", "adffd0"), "b8e6f0"),
        "orange": (Ramp.from_hex("cc5408", "661800", "ff9c38", "ffd278"), "f0e4cc"),
        "red": (Ramp.from_hex("cc1042", "660038", "ff5878", "ffa6ba"), "b8d0f5"),
        "yellow": (Ramp.from_hex("c4a208", "664400", "ffeb38", "fff89e"), "8e8ea8"),
    }
    body, wing_hex = palettes[color_key]
    wing = Ramp.from_hex(wing_hex)
    # Big compound-eyed head + plump thorax + long slender jeweled abdomen!
    p.ellipsoid(
        0, 7.5, 6.2, 2.2, 1.9, 1.8, lambda x, y, z: body.hi if abs(x) >= 2 else body.mid
    )
    p.ellipsoid(0, 7.2, 2.8, 2.0, 1.9, 2.6, body.light)
    p.tube(
        [(0.0, 7.0, 0.5, 1.3), (0.0, 6.8, -5.5, 1.0), (0.0, 6.6, -12.5, 0.75)],
        lambda x, y, z, t: (
            body.hi if int(t * 10) % 2 == 0 else body.dark if y < 6.5 else body.mid
        ),
    )
    # 4 translucent swept dragonfly wings (forewings + hindwings!)
    for s in (-1, 1):
        p.tube(
            [
                (s * 1.8, 8.6, 3.2, 0.7),
                (s * 6.5, 10.6, 3.8, 0.9),
                (s * 11.2, 11.4, 3.4, 0.65),
            ],
            wing.hi,
            bright=True,
        )
        p.tube(
            [
                (s * 1.8, 8.4, 0.6, 0.7),
                (s * 6.0, 10.0, -0.8, 0.9),
                (s * 10.2, 10.6, -1.8, 0.6),
            ],
            wing.light,
            bright=True,
        )


def _build_macaw(p: VoxelPart, *, blue: bool = False) -> None:
    if blue:
        body = Ramp.from_hex("207cd8", "0d2c80", "3eb8eb", "84e2ff")
        chest = Ramp.from_hex("e8a418", "8c4e08", "ffd642", "fff08a")
        crown = Ramp.from_hex("2ca852", "105224", "5ad97c", "96f5ad")
    else:
        body = Ramp.from_hex("d4362a", "681212", "f25e42", "ff9473")
        chest = body
        crown = body
    blue_tip = Ramp.from_hex("2648c4", "101d66", "4a78f0", "82acff")
    gold_bar = hex_to_rgb("ffd438")
    # Upright perched sleek parrot body
    p.ellipsoid(
        0,
        10.5,
        0.5,
        4.2,
        6.2,
        4.0,
        lambda x, y, z: (
            chest.light if z >= 2 and abs(x) <= 2 else body.hi if y >= 15 else body.mid
        ),
    )
    # Bold multi-colored macaw wings on sides
    for s in (-1, 1):
        p.ellipsoid(
            s * 4.2,
            10.2,
            -0.5,
            1.4,
            5.2,
            3.2,
            lambda x, y, z: (
                blue_tip.mid
                if y <= 7
                else gold_bar
                if (not blue and 8 <= y <= 10)
                else body.light
            ),
        )
    # Macaw head with crisp white facial patch & curved hooked beak!
    p.ellipsoid(
        0,
        17.6,
        1.8,
        3.6,
        3.4,
        3.6,
        lambda x, y, z: (
            "f5f5fa"
            if (z >= 4 and abs(x) <= 2 and 16 <= y <= 18)
            else crown.hi
            if y >= 20
            else body.mid
        ),
    )
    # Hooked curved macaw beak
    p.tube(
        [(0.0, 17.5, 5.0, 1.3), (0.0, 17.0, 7.2, 1.1), (0.0, 15.2, 7.5, 0.75)],
        lambda x, y, z, t: "f2ede0" if (not blue and t < 0.5) else "24242c",
    )
    for s in (-1, 1):
        p.put(s * 3, 18, 4, "16161c")
        # Perched grey claws on y=0..4
        p.box(s * 2, s * 2, 1, 4, 0, 2, "5a5c66")
        p.box(s * 2 - 1, s * 2 + 1, 0, 0, -1, 3, "3c3e47")
    # Iconic long dramatic tapering macaw tail feathers sweeping down!
    p.tube(
        [(0.0, 6.2, -2.5, 2.0), (0.0, 3.0, -4.5, 1.6), (0.0, 0.8, -6.5, 1.1)],
        lambda x, y, z, t: blue_tip.mid if t > 0.55 else body.mid,
    )


def _build_toucan(p: VoxelPart) -> None:
    black = Ramp.from_hex("282c3d", "12141e", "48506b", "6b7594")
    bill = Ramp.from_hex("f2781c", "a63608", "ffc838", "fff088")
    p.ellipsoid(
        0,
        7.5,
        -0.5,
        4.4,
        4.6,
        6.2,
        lambda x, y, z: (
            "f5f2e6"
            if (z >= 4 and abs(x) <= 2 and y >= 7)
            else "e0362a"
            if (z <= -5 and y <= 6)
            else black.light
            if y >= 11
            else black.mid
        ),
    )
    p.ellipsoid(0, 13.0, 3.2, 3.6, 3.4, 3.6, black.mid)
    # Huge signature curved rainbow-orange/gold Toucan bill with dark tip!
    p.tube(
        [
            (0.0, 13.0, 6.2, 2.0),
            (0.0, 13.2, 9.8, 1.8),
            (0.0, 12.6, 13.2, 1.4),
            (0.0, 11.2, 15.2, 0.85),
        ],
        lambda x, y, z, t: "1c1c24" if t > 0.85 else bill.hi if y >= 13.5 else bill.mid,
    )
    for s in (-1, 1):
        p.put(s * 3, 14, 5, "75c2f0", bright=True)
        p.put(s * 3, 14, 6, "141418")
        p.box(s * 2, s * 2, 1, 3, -1, 0, "5a6275")
        p.box(s * 2 - 1, s * 2 + 1, 0, 0, -1, 3, "383e4d")
    # Tail feathers
    p.box(-2, 2, 6, 8, -10, -6, black.dark)


def _build_cockatiel(p: VoxelPart, *, gray: bool = False) -> None:
    head_y = Ramp.from_hex("f2c82e", "9e6e0a", "ffe45c", "fff59e")
    if gray:
        body = Ramp.from_hex("6b82a3", "2e364f", "92abc9", "bacfe8")
    else:
        body = head_y
    blush = hex_to_rgb("f25824")
    p.ellipsoid(
        0,
        7.0,
        -0.5,
        4.0,
        4.4,
        5.8,
        lambda x, y, z: body.hi if y >= 10 else body.dark if y <= 3 else body.mid,
    )
    p.ellipsoid(
        0,
        12.2,
        3.0,
        3.4,
        3.2,
        3.4,
        lambda x, y, z: head_y.hi if y >= 14 else head_y.mid,
    )
    # Tall swept upright cockatiel crest plume!
    p.tube(
        [(0.0, 15.0, 3.5, 1.0), (0.0, 17.8, 2.2, 0.85), (0.0, 19.6, 0.2, 0.55)],
        head_y.hi,
    )
    # Cute hooked beige beak + bright orange cheek blushes!
    p.box(-1, 1, 11, 12, 6, 8, "7a4824")
    for s in (-1, 1):
        p.put(s * 3, 13, 5, "18161a")
        p.ellipsoid(s * 3.2, 11.4, 4.2, 1.1, 1.1, 1.0, blush, bright=True)
        p.box(s * 2, s * 2, 1, 3, 0, 0, "9e7254")
        p.box(s * 2 - 1, s * 2 + 1, 0, 0, -1, 2, "7a5238")
    # Long cockatiel tail sweeping behind
    p.tube(
        [(0.0, 5.5, -5.8, 1.8), (0.0, 4.0, -10.0, 1.2), (0.0, 3.2, -13.0, 0.7)],
        body.dark,
    )


def _build_grebe(p: VoxelPart, *, wings_open: bool = False) -> None:
    brown = Ramp.from_hex("685042", "2b211c", "94745c", "b8987e")
    chest = Ramp.from_hex("8c5234", "452414", "b5724c", "d9956e")
    p.ellipsoid(
        0,
        6.2,
        -0.5,
        4.8,
        4.2,
        7.6,
        lambda x, y, z: chest.light if z >= 3 else brown.hi if y >= 9 else brown.mid,
    )
    if wings_open:
        for s in (-1, 1):
            p.tube(
                [
                    (s * 4.2, 7.6, 0.0, 1.4),
                    (s * 8.5, 10.5, -1.5, 1.3),
                    (s * 12.2, 12.5, -2.5, 0.9),
                ],
                brown.dark,
            )
    else:
        for s in (-1, 1):
            p.ellipsoid(s * 4.8, 6.8, -1.5, 1.3, 2.8, 5.2, brown.dark)
    # Upright neck, tufted dark head crest & piercing red eyes!
    p.tube([(0.0, 8.8, 4.5, 2.2), (0.0, 13.0, 5.5, 2.1)], brown.dark)
    p.ellipsoid(0, 14.5, 5.8, 3.3, 3.2, 3.6, brown.dark)
    p.tube(
        [(0.0, 17.0, 5.2, 1.4), (0.0, 18.8, 3.2, 1.1), (0.0, 19.2, 1.2, 0.7)], brown.mid
    )
    p.box(-1, 1, 13, 14, 9, 13, "5c524a")
    for s in (-1, 1):
        p.put(s * 3, 15, 7, "ff3824", bright=True)
        p.box(s * 2, s * 2, 1, 3, -1, 0, "4a4038")
        p.box(s * 2 - 1, s * 2 + 1, 0, 0, -1, 3, "3a322c")


def _build_penguin_black(p: VoxelPart) -> None:
    back = Ramp.from_hex("2b2d30", "141517", "484b50", "686c73")
    belly = Ramp.from_hex("dcdcd8", "929490", "f0f0ec", "ffffff")
    beak = Ramp.from_hex("e88424", "8c440a", "ffa444", "ffc678")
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
                belly.hi if z >= 2 and abs(x) <= rx * 0.6 else back.mid
            ),
            power=2.2,
        )
    p.ellipsoid(0, 20.0, 0.5, 4.2, 4.0, 4.2, back.mid)
    p.box(-1, 1, 19, 20, 4, 7, beak.light)
    for s in (-1, 1):
        p.put(s * 3, 21, 3, "ffffff", bright=True)
        p.put(s * 3, 21, 4, "0a0a0e")
        p.tube(
            [
                (s * 5.2, 15.5, 0.0, 1.3),
                (s * 6.2, 10.5, -0.5, 1.2),
                (s * 5.8, 6.2, -1.0, 0.85),
            ],
            back.dark,
        )
        p.box(s * 2 - 1, s * 2 + 1, 0, 1, -1, 4, beak.mid)


def _build_fairy(p: VoxelPart, hue: str) -> None:
    cores = {
        "pink": (hex_to_rgb("ff6eb8"), hex_to_rgb("ffd4ec")),
        "green": (hex_to_rgb("68ffba"), hex_to_rgb("d8ffed")),
        "blue": (hex_to_rgb("68ccff"), hex_to_rgb("d8f4ff")),
        "shimmer": (hex_to_rgb("d4a8ff"), hex_to_rgb("ffffff")),
    }
    core_c, core_hi = cores[hue]
    wing_c = hex_to_rgb("b8d4f7" if hue != "shimmer" else "d8e4ff")
    wing_hi = hex_to_rgb("eff8ff")
    # Radiant glowing fairy orb body!
    p.ellipsoid(
        0,
        9.0,
        0.0,
        3.0,
        3.0,
        3.0,
        lambda x, y, z: core_hi if math.dist((x, y, z), (0, 9, 0)) <= 1.8 else core_c,
        bright=True,
    )
    # 4 crystalline translucent fairy wings (upper big pair + lower dainty pair)!
    for s in (-1, 1):
        p.tube(
            [
                (s * 2.5, 10.2, -0.5, 1.0),
                (s * 6.5, 13.8, -1.8, 1.6),
                (s * 9.0, 15.5, -2.5, 1.1),
            ],
            lambda x, y, z, t: wing_hi if t < 0.5 else wing_c,
            bright=True,
        )
        p.tube(
            [
                (s * 2.2, 7.8, -0.5, 0.9),
                (s * 5.4, 5.2, -1.5, 1.2),
                (s * 6.8, 4.0, -2.0, 0.8),
            ],
            wing_c,
            bright=True,
        )
    if hue == "shimmer":
        # Floating Aether sparkle stars orbiting the Faeling!
        for sx, sy, sz in [(-7, 10, 4), (7, 11, 3), (0, 16, 2), (0, 3, -3)]:
            p.put(sx, sy, sz, "ffffff", bright=True)


def _build_special_butterfly(p: VoxelPart, *, prismatic: bool) -> None:
    if prismatic:
        # EmpressButterfly (Prismatic Lacewing!): iridescent luminous rainbow wings!
        p.tube(
            [(0.0, 7.5, 5.0, 1.2), (0.0, 7.0, 0.0, 1.3), (0.0, 6.2, -5.5, 1.0)],
            "ffffff",
            bright=True,
        )
        rainbow = [
            hex_to_rgb("ff78d4"),
            hex_to_rgb("ffa85c"),
            hex_to_rgb("fff275"),
            hex_to_rgb("78ffba"),
            hex_to_rgb("6ed8ff"),
            hex_to_rgb("b88aff"),
        ]
        for s in (-1, 1):
            p.tube(
                [(s * 0.8, 8.5, 5.5, 0.45), (s * 2.5, 11.2, 8.2, 0.4)],
                "ffffff",
                bright=True,
            )
            for r in range(2, 12):
                for z in range(-7, 7):
                    fore = (
                        z >= -1
                        and ((r - 6.5) / 6.0) ** 2 + ((z - 2.8) / 4.2) ** 2 <= 1.0
                    )
                    hind = (
                        z <= 0
                        and ((r - 4.8) / 4.2) ** 2 + ((z + 3.6) / 3.8) ** 2 <= 1.0
                    )
                    if not (fore or hind):
                        continue
                    wy = 7 + round(r * 1.15)
                    is_edge = r >= 10 or z >= 5 or z <= -6
                    c = (
                        (1.0, 1.0, 1.0)
                        if is_edge
                        else rainbow[(r + z + 10) // 2 % len(rainbow)]
                    )
                    p.put(s * r, wy, z, c, bright=True)
                    p.put(s * r, wy - 1, z, c, bright=True)
    else:
        # HellButterfly: obsidian dark veins burning with molten lava-orange fire!
        p.tube(
            [(0.0, 7.5, 5.0, 1.2), (0.0, 7.0, 0.0, 1.3), (0.0, 6.2, -5.5, 1.0)],
            "1c1820",
        )
        for s in (-1, 1):
            p.tube([(s * 0.8, 8.5, 5.5, 0.45), (s * 2.5, 11.2, 8.2, 0.4)], "241c24")
            for r in range(2, 12):
                for z in range(-7, 7):
                    fore = (
                        z >= -1
                        and ((r - 6.5) / 6.0) ** 2 + ((z - 2.8) / 4.2) ** 2 <= 1.0
                    )
                    hind = (
                        z <= 0
                        and ((r - 4.8) / 4.2) ** 2 + ((z + 3.6) / 3.8) ** 2 <= 1.0
                    )
                    if not (fore or hind):
                        continue
                    wy = 7 + round(r * 1.15)
                    is_edge = r >= 10 or z >= 5 or z <= -6 or (z == 0 and r >= 5)
                    c = (
                        "1e161c"
                        if is_edge
                        else "ffdf42"
                        if r <= 5 and z >= 1
                        else "ff6e14"
                        if r <= 8
                        else "cc2424"
                    )
                    p.put(s * r, wy, z, c, bright=(not is_edge))
                    p.put(
                        s * r,
                        wy - 1,
                        z,
                        "1e161c" if is_edge else "cc2424",
                        bright=(not is_edge),
                    )


def _build_lavafly(p: VoxelPart) -> None:
    basalt = Ramp.from_hex("32383e", "16191c", "525c66", "74828f")
    wing = Ramp.from_hex("9e6b6b", "543232", "cc8c7a", "f0b89e")
    p.ellipsoid(0, 7.5, 2.5, 2.2, 2.0, 2.6, basalt.mid)
    # Glowing molten lava abdomen!
    p.ellipsoid(
        0,
        6.8,
        -2.2,
        2.5,
        2.5,
        3.2,
        lambda x, y, z: "ffe854" if z <= -3 else "ff6c14",
        bright=True,
    )
    for s in (-1, 1):
        p.tube(
            [
                (s * 1.8, 8.8, 1.5, 0.9),
                (s * 5.2, 11.8, -0.5, 1.3),
                (s * 7.2, 12.8, -2.2, 0.9),
            ],
            wing.light,
        )


def _build_magma_snail(p: VoxelPart) -> None:
    lava = Ramp.from_hex("e04a20", "7a1808", "ff8828", "ffdf54")
    obsidian = Ramp.from_hex("343646", "161720", "56586e", "787b96")
    # Molten glowing lava snail body!
    p.tube(
        [
            (0.0, 1.5, 8.5, 2.2),
            (0.0, 1.6, 3.0, 2.5),
            (0.0, 1.6, -3.5, 2.4),
            (0.0, 1.2, -8.0, 1.6),
        ],
        lambda x, y, z, t: lava.hi if y >= 2 else lava.mid,
        bright=True,
    )
    p.ellipsoid(0, 3.8, 7.2, 2.2, 2.2, 2.4, lava.light, bright=True)
    for s in (-1, 1):
        p.tube(
            [(s * 1.2, 5.0, 8.0, 0.65), (s * 2.4, 8.5, 10.2, 0.55)],
            lava.light,
            bright=True,
        )
        p.put(s * 2, 9, 10, "fff078", bright=True)
    # Cracked obsidian spiral shell veined with glowing magma cracks!
    p.ellipsoid(
        0,
        7.5,
        -2.2,
        4.6,
        5.5,
        5.8,
        lambda x, y, z: (
            lava.hi
            if abs(math.hypot(y - 7.5, z + 2.2) - 2.6) < 0.85
            else lava.mid
            if (x + y + z) % 5 == 0 and y >= 8
            else obsidian.light
            if y >= 11
            else obsidian.mid
        ),
    )


def _build_stinkbug(p: VoxelPart) -> None:
    green = Ramp.from_hex("5b7832", "293816", "7ea34a", "a6cc6e")
    dark = Ramp.from_hex("363e2e", "1a1f16", "525e46", "708060")
    # Flat shield-shaped olive-green stinkbug carapace!
    for y in range(2, 6):
        u = (y - 2) / 3.0
        p.rounded_layer(
            y,
            5.6 - u * 1.2,
            6.5 - u * 1.0,
            5.8 - u * 1.0,
            lambda x, yy, z: (
                dark.dark
                if abs(x) >= 4 and yy == 2
                else green.hi
                if yy == 5
                else green.dark
                if x == 0
                else green.mid
            ),
            power=2.2,
        )
    p.ellipsoid(0, 3.2, 6.2, 2.4, 1.8, 2.2, dark.mid)
    for s in (-1, 1):
        p.tube([(s * 1.0, 4.0, 7.8, 0.45), (s * 2.5, 5.2, 10.5, 0.4)], dark.light)
        for lz in (3, 0, -3):
            p.tube([(s * 4.5, 2.5, lz, 0.55), (s * 7.0, 0.6, lz, 0.5)], dark.dark)


def _build_maggot(p: VoxelPart) -> None:
    cream = Ramp.from_hex("d6c4a0", "8c7652", "ece2c8", "faf5e6")
    p.ellipsoid(
        0,
        2.5,
        0.0,
        3.2,
        2.6,
        5.0,
        lambda x, y, z: (
            cream.dark if z % 2 == 0 and y <= 3 else cream.hi if y >= 4 else cream.mid
        ),
    )
    p.put(-1, 2, 5, "4a3c28")
    p.put(1, 2, 5, "4a3c28")


def _build_rat(p: VoxelPart) -> None:
    fur = Ramp.from_hex("586478", "282f3d", "7d8ca3", "a4b3cc")
    pink = Ramp.from_hex("db866d", "99503d", "f5a890", "ffcbb8")
    # Larger scruffy graveyard rat
    p.ellipsoid(
        0,
        4.2,
        -0.5,
        4.2,
        3.6,
        6.8,
        lambda x, y, z: fur.light if y >= 7 else fur.dark if y <= 1 else fur.mid,
    )
    p.ellipsoid(0, 4.0, 6.5, 2.8, 2.5, 3.2, fur.light)
    p.put(0, 4, 10, pink.light)
    for s in (-1, 1):
        p.ellipsoid(s * 3.0, 7.2, 3.8, 1.6, 1.8, 1.0, pink.mid)
        p.put(s * 2, 5, 7, "14161f")
        p.box(s * 3 - 1, s * 3, 0, 1, 3, 5, pink.dark)
        p.box(s * 3 - 1, s * 3, 0, 1, -5, -3, pink.dark)
    p.tube(
        [(0.0, 2.0, -7.0, 0.9), (1.2, 1.5, -11.5, 0.75), (-1.0, 1.5, -16.0, 0.55)],
        pink.mid,
    )


def _build_water_strider(p: VoxelPart) -> None:
    blue = Ramp.from_hex("2f8ecf", "113a86", "5ec8f7", "a6ebff")
    p.tube(
        [(0.0, 5.5, 5.0, 1.6), (0.0, 5.5, 0.0, 1.8), (0.0, 5.2, -5.5, 1.3)],
        lambda x, y, z, t: blue.hi if y >= 6 else blue.mid,
    )
    for s in (-1, 1):
        p.put(s * 1, 6, 6, "0c1e4a")
        # 4 ultra-long skating water-strider legs touching water surface y=0!
        p.tube(
            [
                (s * 1.8, 5.0, 2.0, 0.65),
                (s * 6.5, 6.0, 5.5, 0.6),
                (s * 11.5, 0.6, 8.5, 0.55),
            ],
            blue.dark,
        )
        p.tube(
            [
                (s * 1.8, 5.0, -1.5, 0.65),
                (s * 7.2, 5.8, -4.5, 0.6),
                (s * 12.0, 0.6, -8.0, 0.55),
            ],
            blue.dark,
        )


def _build_pupfish(p: VoxelPart) -> None:
    blue = Ramp.from_hex("1e6cd4", "082473", "4ea8fc", "94e4ff")
    # Electric oasis blue striped desert Pupfish
    p.ellipsoid(
        0,
        6.5,
        1.5,
        3.6,
        4.8,
        7.0,
        lambda x, y, z: (
            blue.hi if int(z) % 3 == 0 and y >= 5 else blue.dark if y <= 3 else blue.mid
        ),
    )
    for s in (-1, 1):
        p.put(s * 3, 7, 6, "ffffff", bright=True)
        p.put(s * 3, 7, 7, "081230")
        p.tube([(s * 3.5, 5.2, 2.0, 0.9), (s * 6.0, 3.8, -0.5, 0.7)], blue.light)
    for z in range(-4, 5):
        h = 11 + int(2.6 * math.sin((z + 4) / 8.0 * math.pi))
        for y in range(10, h + 1):
            p.put(0, y, z, blue.hi if y == h else blue.light)
    for z in range(-12, -5):
        spread = (-5 - z) * 0.75 + 1.2
        for y in range(int(6.5 - spread), int(6.5 + spread) + 1):
            if abs(y - 6.5) < (-8 - z) * 0.6:
                continue
            p.put(0, y, z, blue.hi if z <= -10 else blue.light)


def _build_sea_turtle(p: VoxelPart) -> None:
    shell = Ramp.from_hex("2f7c14", "083614", "68b024", "b4db44")
    skin = Ramp.from_hex("489c28", "144a14", "7cc948", "aee878")
    # Wide streamlined low-profile ocean Sea Turtle carapace
    p.ellipsoid(
        0,
        4.8,
        -0.5,
        8.2,
        3.8,
        9.6,
        lambda x, y, z: (
            shell.dark
            if y <= 2 or (abs(x) % 4 == 0 and y >= 6) or (abs(z) % 4 == 0 and y >= 6)
            else shell.hi
            if y >= 7
            else shell.mid
        ),
        power=2.1,
    )
    p.tube([(0.0, 4.2, 8.8, 2.2), (0.0, 5.0, 12.8, 2.5)], skin.mid)
    for s in (-1, 1):
        p.put(s * 2, 6, 14, "0e1c10")
        # Long swept swimming sea-turtle front flippers!
        p.tube(
            [
                (s * 7.2, 3.6, 4.5, 1.4),
                (s * 12.5, 2.8, 2.0, 1.3),
                (s * 16.5, 2.2, -1.5, 0.85),
            ],
            skin.light,
        )
        # Rear steering flippers
        p.tube([(s * 5.2, 2.8, -8.5, 1.2), (s * 8.2, 2.2, -12.0, 0.9)], skin.dark)


def _build_seahorse(p: VoxelPart) -> None:
    coral = Ramp.from_hex("db7a58", "8f2828", "f5b288", "ffdec2")
    # Classic upright S-curved Seahorse with tubular snout, crown & tightly curled tail!
    p.tube(
        [
            (0.0, 16.0, 6.2, 1.0),  # tubular snout tip
            (0.0, 16.2, 2.5, 2.1),  # head
            (0.0, 13.0, 0.5, 1.9),  # arched neck
            (0.0, 9.5, 2.0, 2.9),  # plump seahorse belly
            (0.0, 5.5, 0.5, 2.0),  # waist
            (0.0, 2.2, -1.0, 1.3),  # tail down
            (0.0, 1.0, 1.8, 1.0),  # curled tail forward
            (0.0, 2.6, 3.4, 0.75),  # curled tail tip!
        ],
        lambda x, y, z, t: (
            coral.hi
            if z >= 3 and 0.3 <= t <= 0.6
            else coral.dark
            if z <= -1
            else coral.mid
        ),
    )
    # Little spiky crown ridge & fluttering dorsal fin
    for dy, dz in [(18, 2), (19, 1), (18, 0)]:
        p.put(0, dy, dz, coral.hi)
    for y in range(8, 13):
        p.put(0, y, -2, coral.hi)
        p.put(0, y, -3, coral.light)
    for s in (-1, 1):
        p.put(s * 2, 17, 3, "1c1212")


def _build_pufferfish(p: VoxelPart) -> None:
    orange = Ramp.from_hex("e8682c", "8f2c24", "ff9a48", "ffc980")
    belly = Ramp.from_hex("f2d29c", "b88e58", "ffe8bd", "fff7e0")
    # Adorable round puffed-up spiny Pufferfish!
    p.ellipsoid(
        0,
        7.0,
        0.0,
        6.2,
        5.6,
        6.8,
        lambda x, y, z: belly.light if y <= 4 else orange.hi if y >= 11 else orange.mid,
    )
    # Protruding 1-voxel spikes across the round body!
    spikes = [
        (0, 13, 0),
        (0, 12, 4),
        (0, 12, -4),
        (4, 11, 2),
        (-4, 11, 2),
        (4, 11, -2),
        (-4, 11, -2),
        (7, 7, 0),
        (-7, 7, 0),
        (6, 8, 4),
        (-6, 8, 4),
        (6, 8, -4),
        (-6, 8, -4),
        (4, 3, 4),
        (-4, 3, 4),
    ]
    for sx, sy, sz in spikes:
        p.put(sx, sy, sz, orange.hi if sy >= 8 else belly.hi)
    for s in (-1, 1):
        p.put(s * 3, 8, 6, "ffffff", bright=True)
        p.put(s * 3, 8, 7, "181414")
        p.tube([(s * 6.0, 6.5, 1.0, 1.0), (s * 8.5, 6.2, -1.0, 0.8)], orange.light)
    # Cute little fan tail fin
    for y in range(5, 10):
        for z in (-8, -9, -10):
            p.put(0, y, z, orange.light if z == -10 else orange.mid)


def _build_costume_bunny(p: VoxelPart, costume: str) -> None:
    _build_bunny(p, with_ears=(costume == "slimed"))
    if costume == "slimed":
        # Bouncy translucent-look green Slime sitting plumply over the Bunny's back/ears!
        slime = Ramp.from_hex("3abb52", "186b28", "68e07c", "a8ffba")
        p.ellipsoid(
            0,
            9.2,
            -0.5,
            7.6,
            7.0,
            8.8,
            lambda x, y, z: (
                slime.hi
                if y >= 14
                else slime.dark
                if y <= 3
                else slime.light
                if abs(x) <= 3 and z >= 5
                else slime.mid
            ),
            power=2.0,
        )
        # Cute little white bunny feet peeking out underneath!
        for s in (-1, 1):
            p.box(s * 3 - 1, s * 3 + 1, 0, 2, 2, 6, "f5fbff")
            p.box(s * 3 - 1, s * 3 + 1, 0, 2, -5, -2, "d8edf8")
    elif costume == "xmas":
        # Red Santa velvet saddle-coat on back + snug fluffy curved Santa hat (ears tucked inside!)
        red = Ramp.from_hex("c41c24", "6e0810", "e8383c", "ff6c6c")
        fur = Ramp.from_hex("eae8e4", "a8a6a0", "f7f6f2", "ffffff")
        p.ellipsoid(
            0,
            6.0,
            -1.8,
            5.7,
            4.5,
            5.8,
            lambda x, y, z: fur.hi if z >= 2.5 or y <= 2.4 else red.mid,
        )
        # Wide cozy white fur trim sitting right over the bunny's brow (y=12..13)
        p.rounded_layer(12, 5.4, 5.4, 5.6, fur.light, cz=4.6)
        p.rounded_layer(13, 5.6, 5.6, 5.8, fur.hi, cz=4.6)
        # Plush rounded red dome curving back and flopping down to white pom-pom
        p.ellipsoid(
            0,
            15.6,
            4.0,
            4.8,
            3.3,
            5.0,
            lambda x, y, z: red.hi if y >= 17 else red.dark if z <= 0 else red.mid,
        )
        p.tube(
            [
                (0.0, 16.4, 2.2, 3.2),
                (0.0, 16.8, -0.6, 2.3),
                (0.0, 15.0, -2.8, 1.5),
            ],
            red.mid,
        )
        p.ellipsoid(0, 14.0, -3.8, 1.8, 1.8, 1.8, fur.hi)
    elif costume == "party":
        # Snug conical periwinkle-indigo Party Hat seated right on top of the head + festive streamers!
        indigo = Ramp.from_hex("5c56c4", "342e80", "8c86f0", "c4c0ff")
        p.rounded_layer(12, 4.6, 4.6, 4.6, indigo.dark, cz=4.6)
        p.tube(
            [
                (0.0, 13.0, 4.5, 4.2),
                (0.0, 15.8, 4.0, 3.1),
                (0.0, 18.6, 3.4, 2.0),
                (0.0, 21.2, 2.8, 0.95),
            ],
            lambda x, y, z, t: (
                "d6f4ff"
                if (abs(int(x)) + int(z) + int(y)) % 5 == 0 and y >= 14
                else indigo.hi
                if y >= 19
                else indigo.light
                if z >= 5
                else indigo.mid
            ),
        )
        # Three cute colorful party streamers trailing off the tip (green, gold, cyan)
        p.tube(
            [(0.0, 21.6, 2.6, 0.8), (0.0, 23.0, 1.0, 0.7), (0.0, 22.0, -1.2, 0.55)],
            "6cf080",
        )
        for s, col in ((-1, "ffe252"), (1, "60e8ff")):
            p.tube(
                [
                    (s * 0.4, 21.5, 2.6, 0.65),
                    (s * 2.0, 22.2, 1.2, 0.6),
                    (s * 3.0, 20.6, -0.4, 0.5),
                ],
                col,
            )


def _build_mystic_frog(p: VoxelPart) -> None:
    # BoundTownSlimeYellow (NPC 687 — Mystic Frog!): chubby golden-yellow frog under a wide low-domed plum wizard cap!
    frog = Ramp.from_hex("ebc654", "9c6c1e", "ffe07a", "fff5b8")
    cheek = Ramp.from_hex("c4386c", "6e183a", "e86496", "ffa0c4")
    hat = Ramp.from_hex("96245c", "420c26", "c44680", "f07cb0")
    p.ellipsoid(
        0,
        4.2,
        0.8,
        5.4,
        3.8,
        5.8,
        lambda x, y, z: (
            frog.hi
            if y >= 6
            else cheek.mid
            if y <= 2 and abs(x) >= 3
            else frog.dark
            if y <= 1
            else frog.mid
        ),
    )
    for s in (-1, 1):
        # Cute frog eyes + rosy magenta cheek spots + webbed feet
        p.put(s * 3, 5, 6, "24101c")
        p.put(s * 3, 6, 6, "fff6c8", bright=True)
        p.put(s * 4, 4, 5, cheek.light)
        p.box(s * 4 - 1, s * 4 + 1, 0, 2, -2, 3, frog.dark)
        p.box(s * 3 - 1, s * 3, 0, 1, 3, 5, cheek.mid)
    # Wide, cozy, low-domed floppy plum-magenta Mystic Cap sitting right over its brow!
    p.rounded_layer(6, 9.0, 8.8, 9.2, hat.dark, cz=0.0, power=2.0)
    p.rounded_layer(7, 8.6, 8.4, 8.8, hat.mid, cz=-0.2, power=2.0)
    p.ellipsoid(
        0,
        9.4,
        -0.6,
        7.4,
        3.6,
        7.6,
        lambda x, y, z: (
            hat.hi
            if y >= 12 or ((abs(int(x)) + int(z)) % 5 == 0 and y >= 9)
            else hat.dark
            if y <= 7
            else hat.mid
        ),
        power=2.0,
    )
    # Soft floppy cap tip curving smoothly down the back
    p.tube(
        [
            (0.0, 11.4, -1.8, 3.8),
            (0.0, 11.2, -5.2, 2.6),
            (0.0, 9.4, -7.8, 1.5),
        ],
        lambda x, y, z, t: hat.hi if t < 0.35 else hat.light if t < 0.7 else hat.dark,
    )


def build_critter_c1(name: str) -> CharacterRig:
    if name == "BunnySlimed":
        from slimes_unified import build_unified_slime

        slime_rig, _, _ = build_unified_slime("BunnySlimed")
        return slime_rig
    rig = CharacterRig(name)
    part = rig.add_part("Body", (0.0, 4.0, 0.0))

    if name.endswith("Dragonfly"):
        _build_dragonfly(part, name.replace("Dragonfly", "").lower())
    elif name == "ScarletMacaw":
        _build_macaw(part, blue=False)
    elif name == "BlueMacaw":
        _build_macaw(part, blue=True)
    elif name == "Toucan":
        _build_toucan(part)
    elif name == "YellowCockatiel":
        _build_cockatiel(part, gray=False)
    elif name == "GrayCockatiel":
        _build_cockatiel(part, gray=True)
    elif name == "Grebe":
        _build_grebe(part, wings_open=False)
    elif name == "Grebe2":
        _build_grebe(part, wings_open=True)
    elif name == "PenguinBlack":
        _build_penguin_black(part)
    elif name == "FairyCritterPink":
        _build_fairy(part, "pink")
    elif name == "FairyCritterGreen":
        _build_fairy(part, "green")
    elif name == "FairyCritterBlue":
        _build_fairy(part, "blue")
    elif name == "Shimmerfly":
        _build_fairy(part, "shimmer")
    elif name == "EmpressButterfly":
        _build_special_butterfly(part, prismatic=True)
    elif name == "HellButterfly":
        _build_special_butterfly(part, prismatic=False)
    elif name == "Lavafly":
        _build_lavafly(part)
    elif name == "MagmaSnail":
        _build_magma_snail(part)
    elif name == "Stinkbug":
        _build_stinkbug(part)
    elif name == "Maggot":
        _build_maggot(part)
    elif name == "Rat":
        _build_rat(part)
    elif name == "WaterStrider":
        _build_water_strider(part)
    elif name == "Pupfish":
        _build_pupfish(part)
    elif name == "SeaTurtle":
        _build_sea_turtle(part)
    elif name == "Seahorse":
        _build_seahorse(part)
    elif name == "Pufferfish":
        _build_pufferfish(part)
    elif name == "BunnySlimed":
        _build_costume_bunny(part, "slimed")
    elif name == "BunnyXmas":
        _build_costume_bunny(part, "xmas")
    elif name == "PartyBunny":
        _build_costume_bunny(part, "party")
    elif name == "BoundTownSlimeYellow":
        _build_mystic_frog(part)
    else:
        raise ValueError(f"Unknown Batch C1 critter: {name}")

    floating = (
        name.endswith("Dragonfly")
        or name.startswith("FairyCritter")
        or name
        in (
            "Shimmerfly",
            "EmpressButterfly",
            "HellButterfly",
            "Lavafly",
            "Pupfish",
            "Seahorse",
            "Pufferfish",
        )
    )
    min_y = min(y for (_, y, _) in part.cells)
    if min_y != 0 and not floating:
        part.cells = {(x, y - min_y, z): v for (x, y, z), v in part.cells.items()}
    return rig


def render_previews(out_dir: Path) -> None:
    from PIL import Image, ImageDraw

    names = [c[0] for c in CRITTERS_C1]
    (out_dir / "project.godot").write_text(
        'config_version=5\n[application]\nconfig/name="batch-c1-critters"\n'
    )
    (out_dir / "manifest.json").write_text(json.dumps(names, indent=2))

    # Reuse identical crisp 4-angle offscreen orthographic studio renderer
    (out_dir / "render_c1.gd").write_text(
        (ROOT / ".godot/batch-b-critters/render_critters.gd").read_text()
    )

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
            "render_c1.gd",
        ],
        env=env,
        check=True,
    )

    shots = out_dir / "shots"
    img_root = ROOT / "vanilla-resource/Images"
    sprite_map = {n: (nid, fr) for n, nid, fr in CRITTERS_C1}

    def load_vanilla(n: str, size: int = 200) -> Image.Image:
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

    # 1. Hero 9x4 Grid (34 critters)
    cols, rows, tile = 9, 4, 210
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
        pd.text((x0 + 8, y0 + tile + 4), n[:20], fill=(235, 242, 252, 255))
    party.save(out_dir / "party_critters_c1.png")

    # 2. 5 comparison sheets (7 critters per sheet)
    headers = ["Vanilla 2D", "3D Front", "3D 3/4", "3D Side", "3D Back"]
    cell, label_w, header_h = 200, 195, 34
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
        f"""<!doctype html><html><head><meta charset="utf-8"><title>Batch C1: 34 Exotic & Aquatic Critters Review</title>
<style>body{{background:#182232;color:#e6eef8;font-family:sans-serif;padding:20px}}img{{display:block;margin:12px 0}}</style>
</head><body>
<h1>Batch C1 — 34 Exotic, Aquatic, Dragonfly, Bird, Fairy & Special Critters</h1>
<h2>Hero Lineup (34 Critters)</h2>
<img src="party_critters_c1.png" style="max-width:100%;border:1px solid #456;">
{imgs_html}
</body></html>"""
    )
    print(
        f"Rendered Batch C1 party + {len(sheet_files)} sheets in {out_dir}", flush=True
    )


def main() -> None:
    argv = sys.argv[1:]
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]
    OUT.mkdir(parents=True, exist_ok=True)
    if "--render-only" in argv:
        render_previews(OUT)
        return
    for name, _, _ in CRITTERS_C1:
        rig = build_critter_c1(name)
        rig.export_blender(OUT, voxel_size=CRITTER_VOXEL, save_blend=True)
        print(
            f"Exported Critter C1: {name} ({sum(len(p.cells) for p in rig.parts)} voxels)",
            flush=True,
        )
    (OUT / "manifest.json").write_text(
        json.dumps([c[0] for c in CRITTERS_C1], indent=2)
    )
    print(f"Built {len(CRITTERS_C1)} Batch C1 critters in {OUT}", flush=True)


if __name__ == "__main__":
    main()
