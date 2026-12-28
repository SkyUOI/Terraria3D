"""Batch D8 — 35 Desert, Blood Moon Fishing, Crimson Critter & Special Overworld Enemies.

Includes:
- 22 Desert & Underground Desert: Antlion, Walking/GiantWalking/Flying/GiantFlying/
  LarvaeAntlion, 4 DesertGhouls, 2 DesertLamias, 2 DesertScorpions, DesertBeast,
  DesertDjinn, SandElemental, 4 SandSharks, Tumbleweed.
- 13 Blood Moon Fishing, Crimson Critters & Misc: EyeballFlyingFish, BloodNautilus,
  BloodSquid, GoblinShark, CrimsonBunny, CrimsonGoldfish, CrimsonPenguin, Werewolf,
  Clown, ChatteringTeethBomb, ExplosiveBunny, TargetDummy, TruffleWormDigger.
"""

from __future__ import annotations

import json
import math
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(Path(__file__).resolve().parent))

from enemy_preview_util import render_enemy_batch_previews
from town_npc_rig import (
    VOXEL,
    CharacterRig,
    Ramp,
    VoxelPart,
    build_arm_right,
    build_humanoid_head,
    build_leg_right,
    build_torso,
)

OUT = ROOT / ".godot/batch-d8-enemies"

ENEMIES_D8: list[tuple[str, int, int, int]] = [
    # 22 Desert & Underground Desert
    ("Antlion", 69, 5, 0),
    ("WalkingAntlion", 580, 6, 0),
    ("GiantWalkingAntlion", 508, 6, 0),
    ("FlyingAntlion", 581, 9, 0),
    ("GiantFlyingAntlion", 509, 9, 0),
    ("LarvaeAntlion", 582, 6, 0),
    ("DesertGhoul", 524, 8, 0),
    ("DesertGhoulCorruption", 525, 8, 0),
    ("DesertGhoulCrimson", 526, 8, 0),
    ("DesertGhoulHallow", 527, 8, 0),
    ("DesertLamiaLight", 528, 9, 0),
    ("DesertLamiaDark", 529, 9, 0),
    ("DesertScorpionWalk", 530, 5, 0),
    ("DesertScorpionWall", 531, 4, 0),
    ("DesertBeast", 532, 8, 0),
    ("DesertDjinn", 533, 16, 0),
    ("SandElemental", 541, 13, 0),
    ("SandShark", 542, 4, 0),
    ("SandsharkCorrupt", 543, 4, 0),
    ("SandsharkCrimson", 544, 4, 0),
    ("SandsharkHallow", 545, 4, 0),
    ("Tumbleweed", 546, 1, 0),
    # 13 Blood Moon Fishing, Crimson Critters & Misc
    ("EyeballFlyingFish", 587, 4, 0),
    ("BloodNautilus", 618, 4, 0),
    ("BloodSquid", 619, 6, 0),
    ("GoblinShark", 620, 21, 0),
    ("CrimsonBunny", 464, 7, 0),
    ("CrimsonGoldfish", 465, 6, 0),
    ("CrimsonPenguin", 470, 12, 0),
    ("Werewolf", 104, 16, 0),
    ("Clown", 109, 12, 0),
    ("ChatteringTeethBomb", 378, 4, 0),
    ("ExplosiveBunny", 614, 7, 0),
    ("TargetDummy", 488, 11, 0),
    ("TruffleWormDigger", 375, 4, 0),
]

HUMANOID_D8 = {
    "DesertGhoul",
    "DesertGhoulCorruption",
    "DesertGhoulCrimson",
    "DesertGhoulHallow",
    "Werewolf",
    "Clown",
}
WINGED_D8 = {"FlyingAntlion", "GiantFlyingAntlion", "EyeballFlyingFish"}

ANT_ORANGE = Ramp.from_hex("c46e24", "5c2e0a", "f29b44", "ffd488")
SAND_GOLD = Ramp.from_hex("c9a464", "634c28", "ebd096", "fff0cc")
CRIMSON = Ramp.from_hex("b82428", "590c10", "e85256", "ff9496")


def _build_antlion(name: str) -> CharacterRig:
    rig = CharacterRig(name)
    body = rig.add_part("Body", (0.0, 0.0, 0.0))
    jaw = Ramp.from_hex("d9b842", "755c14", "ffe278", "fff8ba")

    if name == "Antlion":
        # Stationary sand-pit head with massive upward-curving serrated mandibles & red eyes!
        body.ellipsoid(0.0, 6.0, 0.0, 7.6, 5.8, 7.0, ANT_ORANGE.mid)
        for s in (-1, 1):
            body.box(s * 3, s * 5, 6, 8, 5, 7, "ff2424", bright=True)
            body.tube(
                [
                    (s * 5.0, 8.0, 1.5, 2.0),
                    (s * 7.5, 14.0, 2.0, 1.6),
                    (s * 4.0, 19.5, 2.5, 0.9),
                ],
                jaw.mid,
            )
            body.put(round(s * 5.5), 14, 3, jaw.hi)
        body.box(-3, 3, 2, 4, 6, 7, "381408")
    elif name == "LarvaeAntlion":
        grub = Ramp.from_hex("cfc29e", "6e644a", "ebe0c2", "fcf6e3")
        body.ellipsoid(0.0, 5.0, 0.0, 5.0, 4.4, 8.5, grub.light)
        for pz in (-4, 0, 4):
            body.ellipsoid(0.0, 5.5, float(pz), 5.4, 4.7, 1.5, grub.mid)
        for s in (-1, 1):
            body.box(s * 2, s * 3, 5, 6, 7, 9, "1c1814")
            for pz in (4, 0, -4):
                body.box(s * 3, s * 4, 0, 2, pz, pz + 1, "6e5838")
    elif name in ("WalkingAntlion", "GiantWalkingAntlion"):
        body.ellipsoid(0.0, 6.5, -2.5, 5.8, 4.6, 8.8, ANT_ORANGE.mid)
        for pz in (-7, -3, 1):
            body.ellipsoid(0.0, 7.2, float(pz), 6.0, 4.8, 1.3, ANT_ORANGE.dark)
        body.ellipsoid(0.0, 7.2, 6.8, 4.4, 4.0, 4.2, ANT_ORANGE.light)
        for s in (-1, 1):
            body.box(s * 2, s * 3, 8, 9, 10, 11, "ff2424", bright=True)
            body.tube(
                [
                    (s * 3.0, 6.0, 9.5, 1.3),
                    (s * 4.8, 6.0, 14.5, 0.9),
                    (s * 2.2, 6.5, 17.5, 0.6),
                ],
                jaw.hi,
            )
            for pz in (4, 0, -4):
                body.tube(
                    [
                        (s * 5.0, 5.5, float(pz), 1.1),
                        (s * 9.0, 0.8, float(pz + 1), 0.75),
                    ],
                    ANT_ORANGE.dark,
                )
    else:  # FlyingAntlion / GiantFlyingAntlion (with WingL/WingR!)
        body.ellipsoid(0.0, 10.5, 4.5, 3.8, 3.6, 4.6, ANT_ORANGE.light)
        body.tube(
            [(0.0, 10.0, 2.0, 3.0), (0.0, 9.0, -14.0, 1.6)],
            lambda x, y, z, t: ANT_ORANGE.dark if round(z) % 3 == 0 else ANT_ORANGE.mid,
        )
        for s in (-1, 1):
            body.box(s * 2, s * 3, 11, 12, 8, 9, "ff3824", bright=True)
            body.tube([(s * 2.5, 9.5, 8.0, 1.0), (s * 3.5, 9.5, 12.5, 0.6)], jaw.hi)
        wing_c = Ramp.from_hex("c4d9e8", "688296", "e8f5ff", "ffffff")
        wing_r = VoxelPart("WingR", (3.5, 12.0, 1.0))
        for dx in range(16):
            t = dx / 15.0
            wx = 4 + dx
            top_y = 12.5 + 7.5 * math.sin(t * math.pi * 0.75)
            bot_y = 10.0 + 2.0 * t
            wz = 1 - round(t * 5.0)
            for wy in range(round(bot_y), round(top_y) + 1):
                wing_r.put(
                    wx, wy, wz, wing_c.hi if wy >= round(top_y) - 1 else wing_c.mid
                )
        rig.add_mirrored_pair("Wing", wing_r)
    return rig


def _build_desert_creature(name: str) -> CharacterRig:
    """Build Lamias, Scorpions, DesertBeast, Djinn, SandElemental, 4 SandSharks & Tumbleweed."""
    rig = CharacterRig(name)
    body = rig.add_part("Body", (0.0, 0.0, 0.0))

    if name in ("DesertLamiaLight", "DesertLamiaDark"):
        is_dark = name == "DesertLamiaDark"
        skin = (
            Ramp.from_hex("966248", "472b1e", "c48b6e", "ebbaa0")
            if is_dark
            else Ramp.from_hex("ebb496", "945d42", "ffd0b5", "ffe8db")
        )
        hair = (
            Ramp.from_hex("383440", "17151c", "5c5669", "857d96")
            if is_dark
            else Ramp.from_hex("e8cc6e", "856e28", "ffe89c", "fff8d4")
        )
        tail = Ramp.from_hex("9e4c78", "4d1e38", "cf78a6", "f5b3d6")
        # Coiled serpentine tail base + humanoid female upper torso & flowing hair!
        body.tube(
            [
                (0.0, 2.0, -10.0, 1.4),
                (0.0, 3.0, -3.0, 3.2),
                (0.0, 6.0, 2.0, 4.2),
                (0.0, 12.0, 0.0, 4.0),
            ],
            tail.mid,
        )
        body.ellipsoid(0.0, 17.5, 0.0, 4.4, 5.2, 3.6, skin.mid)
        body.ellipsoid(0.0, 25.0, 0.5, 4.6, 4.6, 4.4, skin.light)
        # Flowing Lamia hair & eyes
        body.ellipsoid(0.0, 26.8, -0.5, 5.4, 4.4, 5.2, hair.mid)
        body.box(-5, 5, 18, 26, -6, -3, hair.dark)
        for s in (-1, 1):
            body.put(s * 2, 25, 5, "ff2424" if is_dark else "2864b8", bright=is_dark)
            body.tube(
                [(s * 4.5, 19.5, 0.5, 1.4), (s * 6.0, 15.0, 3.0, 1.1)], skin.light
            )
    elif name in ("DesertScorpionWalk", "DesertScorpionWall"):
        scorp = Ramp.from_hex("5c486b", "261c30", "886e9e", "b89ed1")
        if name == "DesertScorpionWall":
            cy = 13.0
            body.ellipsoid(0.0, cy, 0.0, 4.5, 8.5, 3.6, scorp.mid)
            for s in (-1, 1):
                body.tube(
                    [(s * 3.5, cy + 5.0, 1.0, 1.3), (s * 7.5, cy + 10.5, 2.0, 1.8)],
                    scorp.light,
                )
                for dy in (-4, -1, 2, 5):
                    body.tube(
                        [
                            (s * 3.5, cy + dy, 0.5, 1.0),
                            (s * 10.5, cy + dy - 1, 1.5, 0.7),
                        ],
                        scorp.dark,
                    )
            body.tube([(0.0, cy - 7.5, 0.0, 1.8), (0.0, cy - 13.5, 4.0, 1.0)], scorp.hi)
        else:
            body.ellipsoid(0.0, 5.5, 0.0, 4.8, 3.6, 8.5, scorp.mid)
            # Iconic curving scorpion stinger tail arching over its back!
            body.tube(
                [
                    (0.0, 6.0, -7.5, 2.2),
                    (0.0, 12.0, -10.5, 1.8),
                    (0.0, 17.5, -6.0, 1.4),
                    (0.0, 16.5, 0.5, 0.85),
                ],
                lambda x, y, z, t: "ff3852" if t > 0.85 else scorp.light,
            )
            for s in (-1, 1):
                body.tube(
                    [(s * 4.0, 6.0, 7.0, 1.4), (s * 7.0, 7.0, 12.5, 2.0)], scorp.light
                )
                for pz in (4, 1, -2, -5):
                    body.tube(
                        [
                            (s * 4.5, 5.0, float(pz), 1.0),
                            (s * 9.0, 0.8, float(pz), 0.7),
                        ],
                        scorp.dark,
                    )
    elif name == "DesertBeast":
        # Spiky Basilisk desert charger!
        body.ellipsoid(0.0, 7.5, 0.0, 6.0, 4.8, 10.5, SAND_GOLD.mid)
        body.ellipsoid(0.0, 9.0, 10.5, 4.8, 4.4, 5.0, SAND_GOLD.light)
        # Crown of basilisk spikes around neck & back!
        for pz in (-6, -2, 2, 6, 10):
            body.tube(
                [(0.0, 11.5, float(pz), 1.5), (0.0, 16.5, float(pz - 1), 0.65)],
                SAND_GOLD.hi,
            )
        for s in (-1, 1):
            body.put(s * 3, 10, 14, "ff3824", bright=True)
            for pz in (6, -6):
                body.tube(
                    [
                        (s * 5.0, 6.0, float(pz), 1.8),
                        (s * 6.0, 1.0, float(pz + 1), 1.3),
                    ],
                    SAND_GOLD.dark,
                )
        body.tube([(0.0, 7.0, -9.5, 2.6), (0.0, 5.5, -18.5, 0.9)], SAND_GOLD.mid)
    elif name == "DesertDjinn":
        djinn = Ramp.from_hex("9638b8", "47145c", "c968eb", "f0abff")
        gold = Ramp.from_hex("e0b424", "75580a", "ffe05c", "fff6a8")
        # Swirling magical smoke tail + muscular purple genie torso & ponytail!
        for py in range(1, 13):
            u = py / 12.0
            r = 1.4 + 4.4 * (u**0.75)
            body.rounded_layer(
                py,
                r,
                r,
                r,
                "c44cf5" if py <= 6 else djinn.dark,
                bright=py <= 7,
                power=2.0,
            )
        body.ellipsoid(0.0, 17.5, 0.0, 5.6, 6.2, 4.4, djinn.mid)
        body.box(-5, 5, 11, 13, -4, 4, gold.hi)  # golden sash
        body.ellipsoid(0.0, 26.5, 0.5, 4.8, 4.8, 4.6, djinn.light)
        body.tube(
            [(0.0, 30.0, -2.0, 1.5), (0.0, 29.0, -8.5, 1.0)], "281c36"
        )  # topknot ponytail
        for s in (-1, 1):
            body.box(s * 2, s * 3, 27, 28, 4, 5, "ffee48", bright=True)
            body.tube(
                [(s * 5.5, 20.5, 0.5, 1.7), (s * 7.5, 17.0, 4.5, 1.5)], djinn.light
            )
    elif name == "SandElemental":
        # Floating swirling golden sandstorm goddess!
        for py in range(1, 14):
            u = py / 13.0
            r = 1.5 + 5.8 * (u**0.7)
            body.rounded_layer(
                py, r, r, r, SAND_GOLD.hi if py % 3 == 0 else SAND_GOLD.mid, power=2.0
            )
        body.ellipsoid(0.0, 18.5, 0.0, 4.8, 5.6, 4.0, SAND_GOLD.light)
        body.ellipsoid(0.0, 26.5, 0.5, 4.6, 4.6, 4.4, SAND_GOLD.hi)
        body.box(-5, 5, 20, 29, -6, -2, SAND_GOLD.mid)  # flowing sand hair
        for s in (-1, 1):
            body.put(s * 2, 27, 5, "fff266", bright=True)
            body.tube(
                [(s * 4.8, 20.5, 0.5, 1.4), (s * 7.2, 18.5, 4.0, 1.2)], SAND_GOLD.hi
            )
    elif name.startswith("Sand") and "hark" in name:
        pals = {
            "SandShark": (SAND_GOLD, "a6803e", "ffee38"),
            "SandsharkCorrupt": (
                Ramp.from_hex("5c506b", "262030", "857599", "b5a3cc"),
                "d9d4c5",
                "a6ff2e",
            ),
            "SandsharkCrimson": (CRIMSON, "7a1418", "ffee38"),
            "SandsharkHallow": (
                Ramp.from_hex("7b64b8", "382963", "ad94eb", "dfcfff"),
                "ff48c4",
                "5ce8ff",
            ),
        }
        shk, fin, eye = pals[name]
        cy = 9.0
        body.ellipsoid(0.0, cy, 0.0, 5.2, 4.8, 14.5, shk.mid)
        body.tube([(0.0, cy + 3.5, 1.0, 1.6), (0.0, cy + 9.5, -2.5, 0.8)], fin)
        for pz in (-5, -8, -11):
            body.box(0, 0, round(cy + 3), round(cy + 6), pz, pz + 1, fin)
        body.box(0, 0, round(cy - 4), round(cy + 4), -18, -13, fin)
        for s in (-1, 1):
            body.put(s * 4, round(cy + 1.5), 9, eye, bright=True)
            body.box(s * 4, s * 8, round(cy - 2), round(cy), 2, 5, shk.dark)
        body.box(-3, 3, round(cy - 2), round(cy), 12, 15, "241010")
        for sx in (-2, 0, 2):
            body.put(sx, round(cy), 15, "ffffff")
    else:  # Tumbleweed
        twig = Ramp.from_hex("80643e", "3d2e1a", "ab895a", "d4b282")
        cy = 9.0
        for ang_a in range(0, 360, 30):
            a = math.radians(ang_a)
            pts = []
            for k in range(7):
                b = k * math.pi / 3.0
                r = 7.4 + math.sin(a * 3 + b) * 0.9
                pts.append(
                    (
                        math.cos(a) * math.sin(b) * r,
                        cy + math.cos(b) * r,
                        math.sin(a) * math.sin(b) * r,
                        0.95,
                    )
                )
            body.tube(pts, twig.mid if ang_a % 60 == 0 else twig.dark)
        body.ellipsoid(0.0, cy, 0.0, 5.4, 5.4, 5.4, twig.dark)
    return rig


def _build_blood_moon_or_misc(name: str) -> CharacterRig:
    """Build Blood Moon fishing monsters, Crimson critters, ExplosiveBunny, TeethBomb, Dummy & TruffleWorm."""
    rig = CharacterRig(name)
    body = rig.add_part("Body", (0.0, 0.0, 0.0))

    if name == "EyeballFlyingFish":
        cy = 10.0
        body.ellipsoid(0.0, cy, -1.5, 4.4, 4.6, 7.6, CRIMSON.mid)
        body.ellipsoid(
            0.0, cy, 5.2, 4.2, 4.2, 3.6, "f5f6fa"
        )  # huge staring eye at front!
        body.ellipsoid(0.0, cy, 8.0, 2.2, 2.2, 1.4, "3b48c4")
        body.put(0, round(cy), 9, "101014")
        body.box(0, 0, round(cy - 4), round(cy + 4), -12, -8, CRIMSON.light)
        wing_r = VoxelPart("WingR", (4.0, cy, 0.0))
        for dx in range(13):
            t = dx / 12.0
            wx = 4 + dx
            top_y = cy + 1.0 + 8.0 * (t**0.85)
            bot_y = cy - 2.0 + 3.5 * t
            wz = -round(t * 4.5)
            for wy in range(round(bot_y), round(top_y) + 1):
                wing_r.put(
                    wx, wy, wz, CRIMSON.hi if wy >= round(top_y) - 1 else CRIMSON.dark
                )
        rig.add_mirrored_pair("Wing", wing_r)
    elif name == "BloodNautilus":
        # Massive heroic Dreadnautilus: spiraled ivory-and-crimson horned shell + glaring eye + 6 tentacles!
        ivory = Ramp.from_hex("e0d4c5", "807264", "f7f0e6", "ffffff")
        cy = 15.0
        body.ellipsoid(
            0.0,
            cy,
            -2.0,
            8.8,
            10.5,
            11.2,
            lambda x, y, z: ivory.hi if (round(y + z) // 2) % 2 == 0 else CRIMSON.mid,
        )
        # Horned spiral spines along rear of Nautilus shell!
        for ang in range(-75, 120, 30):
            a = math.radians(ang)
            body.tube(
                [
                    (0.0, cy + math.sin(a) * 9.5, -2.0 - math.cos(a) * 10.0, 1.8),
                    (0.0, cy + math.sin(a) * 14.5, -2.0 - math.cos(a) * 14.5, 0.75),
                ],
                ivory.hi,
            )
        # Open fleshy crimson hood & glaring yellow-red eye in front!
        body.ellipsoid(0.0, cy - 1.5, 8.2, 5.4, 5.2, 4.2, CRIMSON.dark)
        body.ellipsoid(0.0, cy - 0.5, 11.2, 2.8, 2.8, 1.8, "ffee38", bright=True)
        body.put(0, round(cy - 0.5), 13, "180608")
        for ang in range(0, 360, 60):
            a = math.radians(ang)
            body.tube(
                [
                    (math.cos(a) * 4.2, cy - 5.0, 7.5 + math.sin(a) * 2.5, 1.5),
                    (math.cos(a) * 6.5, cy - 12.0, 10.0 + math.sin(a) * 3.5, 0.85),
                ],
                CRIMSON.light,
            )
    elif name == "BloodSquid":
        body.tube(
            [(0.0, 11.0, 0.0, 5.2), (0.0, 20.0, 0.0, 5.8), (0.0, 27.0, 0.0, 2.4)],
            CRIMSON.mid,
        )
        for s in (-1, 1):
            body.box(s * 4, s * 8, 21, 25, -1, 1, CRIMSON.light)
        # 3 staring white-and-blue eyes stacked on forehead!
        for ex, ey in [(0, 20), (-2, 15), (2, 15)]:
            body.ellipsoid(float(ex), float(ey), 5.2, 1.6, 1.6, 1.2, "f5f6fa")
            body.put(ex, ey, 6, "2878ff", bright=True)
        for ang in range(0, 360, 60):
            a = math.radians(ang)
            body.tube(
                [
                    (math.cos(a) * 3.5, 11.0, math.sin(a) * 3.5, 1.2),
                    (math.cos(a) * 5.0, 1.5, math.sin(a) * 5.0, 0.7),
                ],
                CRIMSON.dark,
            )
    elif name == "GoblinShark":
        # Bipedal crimson Hemogoblin Shark with huge protruding blade-snout & dorsal fin!
        body.ellipsoid(0.0, 15.0, 0.0, 6.0, 8.2, 5.6, CRIMSON.mid)
        body.ellipsoid(0.0, 25.0, 2.0, 5.2, 4.6, 6.4, CRIMSON.light)
        # Iconic long blade-like Goblin Shark snout overhang!
        body.tube([(0.0, 27.5, 6.5, 2.4), (0.0, 28.5, 16.5, 0.9)], CRIMSON.hi)
        body.box(-3, 3, 21, 24, 6, 10, "28080a")
        for sx in (-2, 0, 2):
            body.put(sx, 24, 10, "ffffff")
            body.put(sx, 21, 10, "ffffff")
        body.tube(
            [(0.0, 20.0, -4.5, 1.8), (0.0, 24.5, -11.0, 0.8)], CRIMSON.dark
        )  # dorsal fin
        body.tube(
            [(0.0, 8.5, -4.5, 2.6), (0.0, 4.0, -14.0, 1.2)], CRIMSON.mid
        )  # shark tail
        for s in (-1, 1):
            body.put(s * 4, 26, 6, "ffee38", bright=True)
            body.tube(
                [(s * 5.8, 19.0, 1.0, 1.8), (s * 7.5, 14.0, 6.5, 1.4)], CRIMSON.light
            )
            body.tube(
                [(s * 3.8, 8.0, 0.5, 2.2), (s * 4.2, 1.2, 2.0, 1.7)], CRIMSON.dark
            )
    elif name in ("CrimsonBunny", "ExplosiveBunny"):
        is_exp = name == "ExplosiveBunny"
        fur = (
            Ramp.from_hex("e6e8ed", "8a919e", "f7f9fc", "ffffff") if is_exp else CRIMSON
        )
        body.ellipsoid(0.0, 5.5, -1.0, 5.2, 4.5, 6.2, fur.mid)
        body.ellipsoid(0.0, 8.8, 4.5, 4.2, 4.0, 4.2, fur.light)
        for s in (-1, 1):
            body.tube([(s * 2.2, 12.0, 3.8, 1.4), (s * 2.6, 18.0, 2.2, 1.0)], fur.hi)
            body.box(
                s * 2,
                s * 3,
                9,
                10,
                8,
                9,
                "18181c" if is_exp else "ffee38",
                bright=not is_exp,
            )
            body.box(s * 3 - 1, s * 3 + 1, 0, 2, -4, 3, fur.dark)
        body.ellipsoid(0.0, 5.5, -7.5, 2.2, 2.2, 2.2, fur.hi)
        if is_exp:
            # Red TNT dynamite bundle strapped onto back + sparkling fuse!
            body.box(-4, 4, 9, 13, -5, 1, "d92424")
            body.box(-4, 4, 10, 11, -5, 1, "242428")
            body.tube([(0.0, 13.0, -2.0, 0.6), (0.0, 16.5, -4.0, 0.5)], "c9b896")
            body.ellipsoid(0.0, 17.5, -4.5, 1.4, 1.4, 1.4, "ffee38", bright=True)
        else:
            body.box(-2, 2, 6, 7, 8, 9, "24080a")
            for sx in (-2, 0, 2):
                body.put(sx, 7, 9, "ffffff")
    elif name == "CrimsonGoldfish":
        body.ellipsoid(0.0, 7.0, 0.0, 4.2, 5.0, 7.2, CRIMSON.mid)
        body.box(0, 0, 11, 14, -3, 2, CRIMSON.hi)
        body.box(0, 0, 3, 11, -11, -7, CRIMSON.light)
        for s in (-1, 1):
            body.box(s * 4, s * 6, 5, 7, -1, 2, CRIMSON.light)
            body.box(s * 3, s * 4, 8, 9, 4, 5, "ffee38", bright=True)
        body.box(-2, 2, 4, 6, 7, 8, "24080a")
        for sx in (-2, 0, 2):
            body.put(sx, 6, 8, "ffffff")
    elif name == "CrimsonPenguin":
        belly = Ramp.from_hex("ebdce0", "967a82", "faf0f2", "ffffff")
        body.ellipsoid(0.0, 10.0, 0.0, 5.2, 9.2, 4.8, CRIMSON.dark)
        body.ellipsoid(0.0, 9.2, 2.6, 3.6, 7.6, 2.8, belly.light)
        body.ellipsoid(0.0, 20.5, 0.5, 4.6, 4.4, 4.4, CRIMSON.mid)
        for s in (-1, 1):
            body.box(s * 5, s * 6, 6, 15, -2, 2, CRIMSON.dark)
            body.box(s * 2 - 1, s * 2 + 1, 0, 1, 0, 4, CRIMSON.dark)
            body.box(s * 2, s * 3, 21, 22, 4, 5, "ffee38", bright=True)
        body.box(-2, 2, 18, 20, 4, 8, "8c1418")
    elif name == "ChatteringTeethBomb":
        metal = Ramp.from_hex("7a8291", "343842", "adb6c7", "e0e6f2")
        body.ellipsoid(0.0, 9.0, 0.0, 6.2, 6.2, 6.2, CRIMSON.mid)
        body.box(-5, 5, 6, 11, 3, 7, "f5f2e6")  # chattering teeth rows!
        body.box(-5, 5, 8, 9, 5, 7, "1c0c10")
        body.box(-6, 6, 7, 10, -2, 2, metal.light)  # wind-up key & collar
        body.tube([(0.0, 15.0, 0.0, 0.8), (0.0, 19.5, 2.5, 0.6)], "c9b896")
        body.ellipsoid(0.0, 20.5, 3.0, 1.8, 1.8, 1.8, "ffee38", bright=True)
    elif name == "TargetDummy":
        burlap = Ramp.from_hex("c4a26e", "634c2c", "ebca96", "fff0cf")
        wood = Ramp.from_hex("784d24", "3b240e", "a66e3a", "cf9660")
        body.box(-5, 5, 0, 1, -5, 5, wood.dark)
        body.box(-1, 1, 1, 24, -1, 1, wood.mid)
        body.box(-7, 7, 17, 19, -1, 1, wood.mid)
        body.ellipsoid(0.0, 15.5, 0.0, 4.6, 5.8, 3.6, burlap.mid)
        body.ellipsoid(0.0, 24.5, 0.0, 3.8, 4.0, 3.8, burlap.light)
        for s in (-1, 1):
            body.put(s * 2, 25, 4, "241a14")
    else:  # TruffleWormDigger
        glow = Ramp.from_hex("52c4ff", "185296", "9ce2ff", "ebfcff")
        stem = Ramp.from_hex("bfb496", "5c5544", "e0d6b8", "faf4e0")
        body.tube(
            [(0.0, 1.5, 0.0, 2.2), (0.0, 9.0, 1.0, 2.6), (0.0, 16.0, 0.0, 3.2)],
            stem.light,
        )
        body.ellipsoid(0.0, 18.0, 0.0, 4.4, 2.8, 4.4, glow.hi, bright=True)
        for s in (-1, 1):
            body.put(s * 2, 16, 3, "52f5ff", bright=True)
    return rig


def _build_humanoid_d8(name: str) -> CharacterRig:
    """Build 4 DesertGhouls, Werewolf & Clown with ArmL/ArmR/LegL/LegR."""
    rig = CharacterRig(name)
    head_y, torso_bot, torso_top, leg_top = 26, 12, 25, 13
    head_pivot = (0.0, float(head_y), 0.0)
    face = rig.add_part("Head", head_pivot)
    tunic = rig.add_part("Torso", (0.0, float(torso_bot), 0.0))
    sleeve_end = 18

    if name.startswith("DesertGhoul"):
        pals = {
            "DesertGhoul": (SAND_GOLD, "2b1e10", "ffee52"),
            "DesertGhoulCorruption": (
                Ramp.from_hex("8c7d96", "403647", "b8a8c4", "e0d4eb"),
                "9eff28",
                "d4ff52",
            ),
            "DesertGhoulCrimson": (CRIMSON, "ff7a24", "ffee38"),
            "DesertGhoulHallow": (
                Ramp.from_hex("a88cc9", "4d3866", "d2b8f0", "f2e6ff"),
                "48d8ff",
                "8cf0ff",
            ),
        }
        skin, drool, eye = pals[name]
        shirt, pants, boot = skin, skin, skin
        sleeve_end = 25
        build_humanoid_head(face, head_y, skin, eye)
        for s in (-1, 1):
            face.tube(
                [
                    (s * 6.0, head_y + 6.0, 0.0, 1.4),
                    (s * 10.5, head_y + 8.5, -1.5, 0.7),
                ],
                skin.light,
            )
        face.box(-2, 2, head_y, head_y + 3, 5, 7, "1c1010")
        face.box(
            -1, 1, head_y - 3, head_y + 1, 6, 7, drool, bright=name != "DesertGhoul"
        )
        build_torso(tunic, torso_bot, torso_top, skin, belt=skin)
    elif name == "Werewolf":
        fur = Ramp.from_hex("58647d", "242b3b", "8292b3", "b5c4e0")
        pants_r = Ramp.from_hex("38445c", "181e2b", "586a8c", "8296bd")
        skin, shirt, pants, boot = fur, fur, pants_r, fur
        sleeve_end = 25
        build_humanoid_head(face, head_y, fur, "ffee38")
        # Wolf snout & pointed ears!
        face.box(-3, 3, head_y + 1, head_y + 4, 6, 10, fur.light)
        face.put(0, head_y + 4, 10, "141418")
        for s in (-1, 1):
            face.tube(
                [
                    (s * 4.0, head_y + 11.0, 0.0, 1.8),
                    (s * 5.2, head_y + 16.0, 0.0, 0.8),
                ],
                fur.hi,
            )
            face.box(s * 2, s * 3, head_y + 5, head_y + 6, 6, 7, "ffee38", bright=True)
        build_torso(tunic, torso_bot, torso_top, fur, belt=pants_r, burly=True)
    else:  # Clown (balancing on giant orange circus ball!)
        white = Ramp.from_hex("e8ecf2", "8b94a3", "f7f9fc", "ffffff")
        purp = Ramp.from_hex("6b38b8", "30145c", "9a68eb", "cc9eff")
        yel = Ramp.from_hex("e6b820", "7a5c0a", "ffe052", "fff49e")
        skin, shirt, pants, boot = (
            white,
            purp,
            yel,
            Ramp.from_hex("d92428", "6e0c10", "ff5c60", "ffa8aa"),
        )
        build_humanoid_head(face, head_y, white, "18161a")
        face.box(-1, 1, head_y + 3, head_y + 4, 6, 8, "ff2424")  # red clown nose
        for s in (-1, 1):
            face.ellipsoid(
                s * 6.5, head_y + 8.0, 0.0, 2.8, 3.2, 3.2, "d92424"
            )  # red afro tufts
        build_torso(tunic, torso_bot, torso_top, purp, belt=yel, buckle="ff2424")
        # Giant smooth striped orange-gold circus ball beneath feet!
        ball = rig.add_part("CircusBall", (0.0, 0.0, 0.0))
        ball.ellipsoid(
            0.0,
            -5.2,
            0.0,
            6.2,
            6.2,
            6.2,
            lambda x, y, z: "ffd428" if abs(y + 5.2) <= 1.2 else "ff7e14",
        )

    arm_r = build_arm_right(
        14,
        24,
        shirt,
        skin,
        x_inner=7 if name == "Werewolf" else 6,
        sleeve_end_y=sleeve_end,
    )
    rig.add_mirrored_pair("Arm", arm_r)
    leg_r = build_leg_right(leg_top, pants, boot)
    rig.add_mirrored_pair("Leg", leg_r)
    return rig


def build_enemy_d8(name: str) -> tuple[CharacterRig, float]:
    if "Antlion" in name:
        vox = (
            0.044
            if name.startswith("Giant")
            else (0.030 if name == "LarvaeAntlion" else 0.036)
        )
        return _build_antlion(name), vox
    if name in HUMANOID_D8:
        return _build_humanoid_d8(name), VOXEL
    if name in (
        "DesertLamiaLight",
        "DesertLamiaDark",
        "DesertScorpionWalk",
        "DesertScorpionWall",
        "DesertBeast",
        "DesertDjinn",
        "SandElemental",
        "SandShark",
        "SandsharkCorrupt",
        "SandsharkCrimson",
        "SandsharkHallow",
        "Tumbleweed",
    ):
        vox = 0.042 if "hark" in name or name == "DesertBeast" else 0.038
        return _build_desert_creature(name), vox
    vox = (
        0.048
        if name in ("BloodNautilus", "GoblinShark")
        else (0.030 if "Bunny" in name or "Goldfish" in name else 0.036)
    )
    return _build_blood_moon_or_misc(name), vox


def main() -> None:
    argv = sys.argv[1:]
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]
    OUT.mkdir(parents=True, exist_ok=True)
    if "--render-only" in argv:
        render_enemy_batch_previews(
            OUT,
            ENEMIES_D8,
            tag="d8",
            title="Batch D8 — 35 Desert, Blood Moon Fishing & Misc Overworld Enemies",
        )
        return
    for name, _, _, _ in ENEMIES_D8:
        rig, vox = build_enemy_d8(name)
        rig.export_blender(OUT, voxel_size=vox, save_blend=True)
        print(
            f"Exported Enemy D8: {name} ({sum(len(p.cells) for p in rig.parts)} voxels)",
            flush=True,
        )
    (OUT / "manifest.json").write_text(json.dumps([e[0] for e in ENEMIES_D8], indent=2))
    print(f"Built {len(ENEMIES_D8)} Batch D8 enemies in {OUT}", flush=True)


if __name__ == "__main__":
    main()
