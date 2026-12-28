"""Batch D9 — 46 Invasion & Moon Event Enemies (Frost Legion, Pirate, Eclipse, Pumpkin/Frost Moon).

Includes:
- 3 Frost Legion: SnowmanGangsta, MisterStabby, SnowBalla.
- 7 Pirate Invasion: PirateDeckhand, PirateCorsair, PirateDeadeye,
  PirateCrossbower, PirateCaptain, Parrot, PirateGhost.
- 15 Solar Eclipse: Vampire, Frankenstein, SwampThing, Eyezor, Butcher,
  CreatureFromTheDeep, Fritz, Nailhead, Psycho, DeadlySphere, DrManFly,
  ThePossessed, Mothron, MothronEgg, MothronSpawn.
- 13 Pumpkin Moon: Scarecrow1..Scarecrow10, HeadlessHorseman, Splinterling,
  Hellhound.
- 8 Frost Moon: GingerbreadMan, Yeti, ElfCopter, Nutcracker, NutcrackerSpinning,
  ElfArcher, Krampus, Flocko.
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
    build_beard,
    build_hat,
    build_humanoid_head,
    build_leg_right,
    build_torso,
)

OUT = ROOT / ".godot/batch-d9-enemies"

ENEMIES_D9: list[tuple[str, int, int, int]] = [
    # 3 Frost Legion
    ("SnowmanGangsta", 143, 4, 0),
    ("MisterStabby", 144, 5, 0),
    ("SnowBalla", 145, 7, 0),
    # 7 Pirate Invasion
    ("PirateDeckhand", 212, 16, 0),
    ("PirateCorsair", 213, 16, 0),
    ("PirateDeadeye", 214, 20, 0),
    ("PirateCrossbower", 215, 20, 0),
    ("PirateCaptain", 216, 20, 0),
    ("Parrot", 252, 5, 0),
    ("PirateGhost", 662, 4, 0),
    # 15 Solar Eclipse
    ("Vampire", 159, 15, 0),
    ("Frankenstein", 162, 15, 0),
    ("SwampThing", 166, 13, 0),
    ("Eyezor", 251, 3, 0),
    ("Butcher", 460, 16, 0),
    ("CreatureFromTheDeep", 461, 21, 0),
    ("Fritz", 462, 9, 0),
    ("Nailhead", 463, 16, 0),
    ("Psycho", 466, 18, 0),
    ("DeadlySphere", 467, 13, 0),
    ("DrManFly", 468, 20, 0),
    ("ThePossessed", 469, 12, 0),
    ("Mothron", 477, 6, 0),
    ("MothronEgg", 478, 1, 0),
    ("MothronSpawn", 479, 3, 0),
    # 13 Pumpkin Moon
    ("Scarecrow1", 305, 6, 0),
    ("Scarecrow2", 306, 6, 0),
    ("Scarecrow3", 307, 6, 0),
    ("Scarecrow4", 308, 6, 0),
    ("Scarecrow5", 309, 6, 0),
    ("Scarecrow6", 310, 15, 0),
    ("Scarecrow7", 311, 15, 0),
    ("Scarecrow8", 312, 15, 0),
    ("Scarecrow9", 313, 15, 0),
    ("Scarecrow10", 314, 15, 0),
    ("HeadlessHorseman", 315, 11, 0),
    ("Splinterling", 326, 14, 0),
    ("Hellhound", 329, 10, 0),
    # 8 Frost Moon
    ("GingerbreadMan", 342, 3, 0),
    ("Yeti", 343, 10, 0),
    ("ElfCopter", 347, 8, 0),
    ("Nutcracker", 348, 9, 0),
    ("NutcrackerSpinning", 349, 8, 0),
    ("ElfArcher", 350, 20, 0),
    ("Krampus", 351, 10, 0),
    ("Flocko", 352, 6, 0),
]

HUMANOID_D9 = {
    "PirateDeckhand",
    "PirateCorsair",
    "PirateDeadeye",
    "PirateCrossbower",
    "PirateCaptain",
    "Vampire",
    "Frankenstein",
    "SwampThing",
    "Eyezor",
    "Butcher",
    "CreatureFromTheDeep",
    "Fritz",
    "Nailhead",
    "Psycho",
    "DrManFly",
    "Scarecrow1",
    "Scarecrow2",
    "Scarecrow3",
    "Scarecrow4",
    "Scarecrow5",
    "Scarecrow6",
    "Scarecrow7",
    "Scarecrow8",
    "Scarecrow9",
    "Scarecrow10",
    "Splinterling",
    "GingerbreadMan",
    "Yeti",
    "Nutcracker",
    "NutcrackerSpinning",
    "ElfArcher",
    "Krampus",
}
WINGED_D9 = {"Parrot", "Mothron", "MothronSpawn"}

SKIN_HUMAN = Ramp.from_hex("e8b290", "8c5b3e", "ffcfb0", "ffe8d9")
DARK_BOOTS = Ramp.from_hex("2e2824", "14110f", "4d433d", "6e6058")
WOOD = Ramp.from_hex("7a4e24", "3b220c", "a66e3a", "cf9660")
STEEL = Ramp.from_hex("8c96a6", "404754", "b8c2d4", "e4ecf7")
RED_CLOTH = Ramp.from_hex("b82428", "590c10", "e85256", "ff9496")
SNOW = Ramp.from_hex("dce8f2", "7e92a6", "f2f8fc", "ffffff")


def _build_frost_snowman(name: str) -> CharacterRig:
    """Build SnowmanGangsta, MisterStabby & SnowBalla."""
    rig = CharacterRig(name)
    body = rig.add_part("Body", (0.0, 0.0, 0.0))
    hat_c = (
        Ramp.from_hex("484e59", "1e2126", "747c8c", "a3adc2")
        if name == "SnowmanGangsta"
        else (
            Ramp.from_hex("8c481c", "42200a", "bd6c36", "e89860")
            if name == "SnowBalla"
            else None
        )
    )
    # 3 stacked snowballs
    body.ellipsoid(0.0, 6.0, 0.0, 6.8, 6.0, 6.6, SNOW.light)
    body.ellipsoid(0.0, 14.5, 0.0, 5.4, 4.8, 5.2, SNOW.hi)
    body.ellipsoid(0.0, 22.0, 0.0, 4.4, 4.2, 4.4, SNOW.hi)
    # Coal eyes, buttons & orange carrot nose!
    for s in (-1, 1):
        body.put(s * 2, 23, 4, "141418")
    body.tube([(0.0, 21.5, 4.0, 0.9), (0.0, 21.5, 8.2, 0.45)], "ff7a14")
    for py in (12, 15, 17):
        body.put(0, py, 5, "18181c")
    # Red scarf on MisterStabby & SnowBalla
    if name in ("MisterStabby", "SnowBalla"):
        body.box(-5, 5, 17, 19, -5, 5, RED_CLOTH.mid, cut_xz=1)
        body.box(1, 3, 12, 18, 4, 6, RED_CLOTH.light)
    # Twig arms + signature weapon!
    for s in (-1, 1):
        body.tube([(s * 5.0, 15.5, 0.5, 0.85), (s * 8.5, 14.0, 4.5, 0.75)], WOOD.mid)
    if name == "SnowmanGangsta":
        # Mafia fedora + Tommy gun!
        body.box(-6, 6, 25, 26, -6, 6, hat_c.mid, cut_xz=2)
        body.box(-4, 4, 26, 30, -4, 4, hat_c.light, cut_xz=1)
        body.box(-4, 4, 26, 27, -4, 5, "d9d9e0")
        body.box(6, 8, 12, 14, 2, 13, "383c47")  # Tommy gun barrel
        body.box(6, 8, 10, 12, 5, 8, "24262e")  # drum magazine
    elif name == "MisterStabby":
        # Raised gleaming butcher knife!
        body.box(7, 9, 14, 16, 4, 6, WOOD.dark)
        body.box(8, 9, 16, 24, 5, 8, STEEL.hi)
    else:  # SnowBalla
        # Brown bowler hat + raised snowball!
        body.box(-6, 6, 25, 26, -6, 6, hat_c.mid, cut_xz=2)
        body.box(-4, 4, 26, 29, -4, 4, hat_c.light, cut_xz=1)
        body.ellipsoid(8.5, 15.5, 6.0, 2.2, 2.2, 2.2, SNOW.hi)
    return rig


def _build_special_event_creature(name: str) -> CharacterRig:
    """Build Parrot, PirateGhost, DeadlySphere, ThePossessed, Mothron/Egg/Spawn, HeadlessHorseman, Hellhound, ElfCopter & Flocko."""
    rig = CharacterRig(name)
    body = rig.add_part("Body", (0.0, 0.0, 0.0))

    if name == "Parrot":
        blue = Ramp.from_hex("1e5ec4", "0c2a63", "4a94f2", "8cc8ff")
        body.ellipsoid(0.0, 9.0, 0.0, 4.2, 5.2, 5.2, blue.mid)
        body.ellipsoid(0.0, 15.0, 2.5, 3.6, 3.6, 3.8, RED_CLOTH.light)
        body.box(-1, 1, 13, 15, 6, 9, "ffd838")  # curved parrot beak
        for s in (-1, 1):
            body.put(s * 2, 16, 5, "141418")
            body.box(s * 2, s * 2, 1, 4, 0, 2, "e6a828")
        body.tube([(0.0, 6.5, -4.5, 1.8), (0.0, 2.0, -10.5, 1.0)], blue.dark)
        wing_r = VoxelPart("WingR", (4.0, 11.0, 0.0))
        for dx in range(13):
            t = dx / 12.0
            wx = 4 + dx
            top_y = 11.5 + 7.5 * math.sin(t * math.pi * 0.72)
            bot_y = 7.0 + 3.0 * t
            wz = -1 - round(t * 4.0)
            for wy in range(round(bot_y), round(top_y) + 1):
                wing_r.put(
                    wx,
                    wy,
                    wz,
                    "ffd828"
                    if wy >= round(top_y) - 1
                    else ("38a838" if dx < 5 else blue.mid),
                )
        rig.add_mirrored_pair("Wing", wing_r)
    elif name == "PirateGhost":
        # Spectral translucent silver-cyan skeletal ghost pirate wielding a ghostly cutlass!
        ghost = Ramp.from_hex("7ac2db", "2a596e", "b0e4f5", "dcf7ff")
        # Tattered wispy ghostly tail & skeletal ribcage torso!
        for py in range(2, 14):
            u = (py - 2) / 12.0
            r = 1.4 + 3.4 * (u**0.8)
            body.rounded_layer(
                py, r, r, r, ghost.dark if py < 7 else ghost.mid, power=2.2
            )
        body.box(-4, 4, 14, 22, -3, 3, ghost.light)
        for py in (15, 17, 19, 21):
            body.box(-4, 4, py, py, 2, 4, ghost.hi)  # glowing ghost ribs
            body.box(-3, 3, py - 1, py - 1, 3, 4, ghost.dark)
        # Skeletal ghost skull with hollow dark eye sockets & ghostly tricorn hat!
        body.ellipsoid(0.0, 26.5, 0.0, 4.4, 4.6, 4.4, ghost.hi)
        for s in (-1, 1):
            body.box(s * 2, s * 3, 26, 27, 4, 5, "101824")
        body.box(-2, 2, 23, 24, 4, 5, "101824")  # skeletal teeth grin
        body.box(-7, 7, 30, 31, -6, 6, ghost.dark, cut_xz=2)
        body.box(-5, 5, 31, 34, -4, 4, ghost.mid, cut_xz=1)
        body.put(0, 32, 5, "dcf7ff", bright=True)  # skull emblem on ghost hat
        # Spectral arms + curved pirate cutlass!
        body.tube([(-5.0, 21.0, 0.0, 1.3), (-7.0, 16.0, 4.0, 1.0)], ghost.light)
        body.tube([(5.0, 21.0, 0.0, 1.3), (7.5, 18.0, 5.0, 1.1)], ghost.light)
        body.tube(
            [(7.5, 19.0, 5.5, 1.0), (8.5, 31.0, 10.5, 0.85)], ghost.hi, bright=True
        )
    elif name == "DeadlySphere":
        # Gunmetal-steel spiked floating Phantasm sphere!
        gun = Ramp.from_hex("525e70", "242b36", "7e8ea6", "b8c7db")
        cy = 10.0
        body.ellipsoid(0.0, cy, 0.0, 7.2, 7.2, 7.2, gun.mid)
        body.ellipsoid(-2.2, cy + 2.5, 4.5, 2.2, 2.2, 2.2, gun.hi)
        for dx, dy, dz in [
            (1, 0, 0),
            (-1, 0, 0),
            (0, 1, 0),
            (0, -1, 0),
            (0, 0, 1),
            (0, 0, -1),
            (0.7, 0.7, 0),
            (-0.7, 0.7, 0),
            (0.7, -0.7, 0),
            (-0.7, -0.7, 0),
        ]:
            body.tube(
                [
                    (dx * 6.5, cy + dy * 6.5, dz * 6.5, 1.4),
                    (dx * 11.2, cy + dy * 11.2, dz * 11.2, 0.55),
                ],
                gun.light,
            )
    elif name == "ThePossessed":
        # Spider-crawling Exorcist horror in tattered pale gown & wild black hair!
        gown = Ramp.from_hex("b8bfa8", "595e4e", "dce3cc", "f5faeb")
        body.ellipsoid(0.0, 7.5, -1.0, 4.8, 3.8, 7.6, gown.light)
        body.ellipsoid(0.0, 8.5, 7.2, 4.4, 4.2, 4.4, "d9ccb8")
        body.ellipsoid(0.0, 10.0, 6.2, 5.2, 4.4, 5.2, "18161a")  # wild black hair
        for s in (-1, 1):
            body.put(s * 2, 8, 11, "ff2424", bright=True)
            for pz in (4.5, -5.0):
                body.tube(
                    [
                        (s * 4.2, 6.5, pz, 1.4),
                        (s * 7.5, 8.0, pz, 1.1),
                        (s * 8.0, 0.8, pz + 1.5, 0.9),
                    ],
                    "c4b8a6",
                )
    elif name in ("Mothron", "MothronSpawn"):
        is_big = name == "Mothron"
        orange = Ramp.from_hex("c46224", "5c2a0c", "f28e48", "ffc488")
        dark = Ramp.from_hex("3b302b", "1a1412", "63524a", "8f786e")
        body.ellipsoid(0.0, 12.0, 0.0, 5.8, 5.4, 11.5, dark.mid)
        for pz in (-7, -3, 1, 5):
            body.ellipsoid(0.0, 12.5, float(pz), 6.0, 5.6, 1.5, orange.mid)
        for s in (-1, 1):
            body.box(s * 3, s * 4, 13, 15, 9, 11, "48d8ff", bright=True)
            body.tube(
                [(s * 2.5, 16.0, 9.5, 1.0), (s * 6.0, 21.0, 13.0, 0.6)], orange.hi
            )
        w_span = 24 if is_big else 16
        wing_r = VoxelPart("WingR", (5.5, 13.5, 0.0))
        for dx in range(w_span):
            t = dx / max(1, w_span - 1)
            wx = 6 + dx
            top_y = 14.0 + (14.0 if is_big else 9.0) * math.sin(t * math.pi * 0.72)
            bot_y = 6.5 + 4.0 * t
            wz = -round(t * 5.0)
            for wy in range(round(bot_y), round(top_y) + 1):
                is_eye = (
                    abs(dx - w_span * 0.55) < 3.0
                    and abs(wy - (top_y + bot_y) * 0.5) < 2.5
                )
                wing_r.put(
                    wx,
                    wy,
                    wz,
                    "ffee52"
                    if is_eye
                    else (
                        orange.hi
                        if wy >= round(top_y) - 1
                        else (dark.mid if dx % 4 == 0 else orange.mid)
                    ),
                    bright=is_eye,
                )
        rig.add_mirrored_pair("Wing", wing_r)
    elif name == "MothronEgg":
        egg = Ramp.from_hex("b8c4b0", "586352", "dce8d4", "f5faf0")
        body.ellipsoid(
            0.0,
            9.0,
            0.0,
            7.2,
            9.0,
            7.2,
            lambda x, y, z: egg.hi if (x + y + z) % 5 == 0 else egg.mid,
        )
    elif name == "HeadlessHorseman":
        # Dark midnight warhorse + caped headless rider with carved Jack-o'-Lantern head & Horseman's Blade!
        horse = Ramp.from_hex("3a325c", "18122b", "5e508f", "8878bd")
        armor = Ramp.from_hex("282438", "100d1a", "4a4366", "706794")
        pump = Ramp.from_hex("eb6e14", "823204", "ff9938", "ffc475")
        body.ellipsoid(0.0, 13.5, 0.0, 6.2, 5.4, 11.5, horse.mid)
        for sx in (-1, 1):
            for fz, tilt in [(7.5, 2.5), (-7.5, -2.0)]:
                body.tube(
                    [(sx * 3.8, 11.5, fz, 2.0), (sx * 3.8, 1.5, fz + tilt, 1.35)],
                    horse.dark,
                )
                body.box(
                    round(sx * 3.8) - 1,
                    round(sx * 3.8) + 1,
                    0,
                    2,
                    round(fz + tilt) - 1,
                    round(fz + tilt) + 1,
                    "ff7a14",
                    bright=True,
                )  # fiery hooves!
        body.tube([(0.0, 15.5, 8.0, 4.0), (0.0, 23.0, 12.2, 3.2)], horse.mid)
        body.ellipsoid(0.0, 24.0, 15.0, 3.2, 3.2, 4.6, horse.light)
        body.tube(
            [(0.0, 13.5, -10.5, 2.2), (0.0, 8.0, -16.5, 1.4)], horse.light
        )  # horse tail
        for s in (-1, 1):
            body.put(s * 3, 25, 17, "ff7a14", bright=True)
        # Armored rider torso + flowing crimson-lined cape + carved glowing Jack-o'-Lantern head!
        body.box(-5, 5, 18, 28, -4, 3, armor.light)
        body.box(-5, 5, 24, 28, -6, -4, "631828")  # cape mantle
        body.box(-5, 5, 16, 25, -8, -5, armor.dark)  # flowing cape
        body.ellipsoid(0.0, 32.0, -0.5, 4.8, 4.4, 4.8, pump.mid)
        body.box(-1, 1, 36, 38, -1, 0, "2e5c1a")  # pumpkin stem!
        for sx in (-2, 2):
            body.box(sx, sx, 32, 33, 4, 5, "ffee38", bright=True)
        body.box(-2, 2, 30, 30, 4, 5, "ffee38", bright=True)
        body.tube(
            [(6.0, 22.0, 2.0, 1.2), (6.5, 36.0, 9.5, 1.0)], "e87c18", bright=True
        )  # Horseman's Blade!
    elif name == "Hellhound":
        fur = Ramp.from_hex("2e263b", "120d1a", "524469", "7c6a9c")
        body.ellipsoid(0.0, 9.5, 0.0, 5.4, 5.0, 10.5, fur.mid)
        body.ellipsoid(0.0, 11.5, 10.5, 4.4, 4.2, 4.8, fur.light)
        body.box(-4, 4, 9, 13, 6, 8, "b8c2d4")  # spiked collar!
        for s in (-1, 1):
            body.box(s * 2, s * 3, 12, 13, 14, 15, "ff5c14", bright=True)
            for pz in (6.5, -6.5):
                body.tube([(s * 3.8, 7.5, pz, 1.8), (s * 3.8, 1.0, pz, 1.3)], fur.dark)
        body.tube([(0.0, 10.5, -9.5, 2.0), (0.0, 12.5, -16.0, 1.0)], fur.dark)
    elif name == "ElfCopter":
        green = Ramp.from_hex("1e8c34", "0c4216", "48c45e", "8cf29e")
        # Red/green/white festive helicopter + top rotor blades + elf pilot!
        body.ellipsoid(0.0, 10.0, 0.0, 6.2, 5.6, 9.5, green.mid)
        body.box(-6, 6, 7, 10, -8, 8, "f2f5fa")
        body.ellipsoid(
            0.0, 15.5, 1.5, 3.8, 3.8, 3.8, SKIN_HUMAN.light
        )  # elf pilot head
        body.box(-4, 4, 18, 21, -2, 5, RED_CLOTH.mid)  # santa cap
        body.tube(
            [(0.0, 11.0, -8.5, 2.0), (0.0, 12.0, -18.5, 1.2)], RED_CLOTH.mid
        )  # tail boom
        body.box(-1, 1, 21, 24, -1, 1, STEEL.dark)  # rotor mast
        body.box(-15, 15, 24, 24, -1, 1, RED_CLOTH.hi)  # spinning rotor blades!
        body.box(-1, 1, 24, 24, -15, 15, green.hi)
        for s in (-1, 1):
            body.box(s * 5, s * 5, 2, 3, -7, 7, STEEL.mid)  # landing skids
    else:  # Flocko (crystalline 6-pointed snowflake!)
        ice = Ramp.from_hex("6ec8f2", "246894", "b3ebff", "ffffff")
        cy = 13.0
        for ang in range(0, 360, 60):
            a = math.radians(ang)
            body.tube(
                [
                    (0.0, cy, 0.0, 1.8),
                    (math.cos(a) * 11.5, cy + math.sin(a) * 11.5, 0.0, 1.1),
                ],
                ice.hi,
                bright=True,
            )
            # Side crystal branches on each arm!
            for s in (-1, 1):
                branch_a = a + s * 0.65
                bx, by = math.cos(a) * 6.5, cy + math.sin(a) * 6.5
                body.tube(
                    [
                        (bx, by, 0.0, 0.9),
                        (
                            bx + math.cos(branch_a) * 4.0,
                            by + math.sin(branch_a) * 4.0,
                            0.0,
                            0.6,
                        ),
                    ],
                    ice.light,
                    bright=True,
                )
        body.ellipsoid(0.0, cy, 0.0, 4.2, 4.2, 3.4, ice.mid, bright=True)
        for s in (-1, 1):
            body.put(s * 2, round(cy + 1), 3, "18385c")
    return rig


def _build_humanoid_d9(name: str) -> CharacterRig:
    """Build all 32 articulated humanoid enemies in Batch D9 (Pirates, Eclipse, Scarecrows, Frost Moon)."""
    rig = CharacterRig(name)
    head_y, torso_bot, torso_top, leg_top = 26, 12, 25, 13
    is_burly = name in ("Yeti", "Krampus", "Frankenstein", "Butcher")
    arm_x_in = 7 if is_burly else 6
    head_pivot = (0.0, float(head_y), 0.0)
    face = rig.add_part("Head", head_pivot)
    tunic = rig.add_part("Torso", (0.0, float(torso_bot), 0.0))

    skin = SKIN_HUMAN
    shirt = DARK_BOOTS
    pants = DARK_BOOTS
    boot = DARK_BOOTS
    sleeve_end = 18

    # ---- 5 Pirates ----
    if name.startswith("Pirate"):
        blue_p = Ramp.from_hex("2e4e8c", "122242", "5880c9", "92b8f5")
        gold = Ramp.from_hex("d9aa24", "755208", "ffd24c", "fff2a6")
        if name == "PirateDeckhand":
            shirt, pants = RED_CLOTH, blue_p
            build_humanoid_head(face, head_y, skin, "18161a")
            build_torso(
                tunic, torso_bot, torso_top, RED_CLOTH, belt=DARK_BOOTS, buckle="d9aa24"
            )
            for py in range(torso_bot + 2, torso_top, 3):
                tunic.box(-5, 5, py, py, -4, 4, "f2f5fa")  # red/white sailor stripes!
        elif name == "PirateCorsair":
            tan = Ramp.from_hex("c4b89e", "635b4a", "ebe0c7", "faf4e3")
            shirt, pants = tan, blue_p
            build_humanoid_head(face, head_y, skin, "18161a")
            hat = rig.add_part("Hat", head_pivot)
            hat.box(
                -6, 6, head_y + 9, head_y + 13, -6, 6, tan.light, cut_xz=1
            )  # pirate bandana
            build_torso(tunic, torso_bot, torso_top, tan, belt=RED_CLOTH)
        elif name == "PirateDeadeye":
            vest = Ramp.from_hex("363a47", "16181f", "5c6278", "8890ab")
            shirt, pants = vest, blue_p
            build_humanoid_head(face, head_y, skin, "18161a")
            face.box(1, 4, head_y + 4, head_y + 6, 6, 7, "141418")  # pirate eye patch!
            build_torso(tunic, torso_bot, torso_top, skin, coat=vest, belt=DARK_BOOTS)
        elif name == "PirateCrossbower":
            navy = Ramp.from_hex("283459", "101629", "485b94", "788ec7")
            shirt, pants = Ramp.from_hex("d9d4c7", "757066", "f2ede0", "ffffff"), navy
            build_humanoid_head(face, head_y, skin, "18161a")
            hat = rig.add_part("Hat", head_pivot)
            hat.box(-6, 6, head_y + 8, head_y + 13, -6, 6, navy.mid, cut_xz=1)
            build_torso(tunic, torso_bot, torso_top, shirt, coat=navy, belt=gold)
        else:  # PirateCaptain
            coat = Ramp.from_hex("28242e", "100e14", "4a4254", "706680")
            shirt, pants = coat, coat
            build_humanoid_head(face, head_y, skin, "18161a")
            beard = rig.add_part("Beard", head_pivot)
            build_beard(
                beard,
                head_y,
                Ramp.from_hex("6b3018", "331408", "964828", "c46c44"),
                style="pirate",
            )
            hat = rig.add_part("Hat", head_pivot)
            # Bold black pirate Captain tricorn hat with gold trim & white skull emblem!
            hat.box(-9, 9, head_y + 10, head_y + 11, -7, 7, coat.dark, cut_xz=2)
            hat.box(-7, 7, head_y + 11, head_y + 16, -5, 5, coat.mid, cut_xz=1)
            hat.box(
                -7, 7, head_y + 15, head_y + 16, -5, 6, "ffd24c"
            )  # gold hat brim trim
            hat.box(-1, 1, head_y + 12, head_y + 14, 5, 6, "f5f5f5")  # skull emblem!
            build_torso(
                tunic,
                torso_bot,
                torso_top,
                RED_CLOTH,
                coat=coat,
                belt=gold,
                buckle="ffd24c",
            )

    # ---- 10 Humanoid Solar Eclipse ----
    elif name == "Vampire":
        pale = Ramp.from_hex("dce0e8", "828894", "f2f5fa", "ffffff")
        cape = Ramp.from_hex("222028", "0d0c10", "3d3a47", "5e596e")
        skin, shirt, pants = pale, cape, cape
        build_humanoid_head(face, head_y, pale, "ff2424")
        face.box(-6, 6, head_y + 9, head_y + 13, -6, 6, "141418", cut_xz=1)
        build_torso(tunic, torso_bot, torso_top, RED_CLOTH, coat=cape, belt=RED_CLOTH)
        tunic.box(
            -7, 7, torso_bot, torso_top + 4, -7, -4, cape.dark
        )  # high Dracula cape collar!
    elif name == "Frankenstein":
        grn = Ramp.from_hex("7a8c54", "3a4526", "a6bd78", "d4ebaa")
        coat = Ramp.from_hex("3d4047", "1a1c20", "646873", "8e94a3")
        skin, shirt, pants = grn, coat, coat
        build_humanoid_head(face, head_y, grn, "18161a")
        face.box(
            -6, 6, head_y + 10, head_y + 13, -6, 6, "18181c"
        )  # flat-top black hair
        for s in (-1, 1):
            face.box(
                s * 7, s * 9, head_y + 1, head_y + 3, -1, 1, STEEL.hi
            )  # neck bolts!
        build_torso(tunic, torso_bot, torso_top, coat, belt=DARK_BOOTS, burly=True)
    elif name == "SwampThing":
        moss = Ramp.from_hex("3c7834", "183814", "66ab5c", "9ce092")
        skin, shirt, pants, boot = moss, moss, moss, moss
        sleeve_end = 25
        build_humanoid_head(face, head_y, moss, "ffee38")
        for s in (-1, 1):
            face.box(s * 2, s * 3, head_y + 5, head_y + 6, 6, 7, "ffee38", bright=True)
        build_torso(tunic, torso_bot, torso_top, moss, belt=moss)
    elif name == "Eyezor":
        grn = Ramp.from_hex("7a8c54", "3a4526", "a6bd78", "d4ebaa")
        shirt = Ramp.from_hex("6e4a38", "362218", "996c54", "c4967c")
        skin, pants = grn, DARK_BOOTS
        build_humanoid_head(face, head_y, grn, "ff2424")
        # Giant single cyclops laser eyeball replacing face!
        face.ellipsoid(0.0, head_y + 6.0, 4.0, 4.8, 4.8, 3.6, "f5f6fa")
        face.ellipsoid(0.0, head_y + 6.0, 7.0, 2.4, 2.4, 1.4, "ff2424", bright=True)
        build_torso(tunic, torso_bot, torso_top, shirt, belt=DARK_BOOTS)
    elif name == "Butcher":
        pig = Ramp.from_hex("e08ea0", "854252", "ffbac9", "ffe0e8")
        apron = Ramp.from_hex("7a4c34", "3b2214", "a86e4e", "d49876")
        skin, shirt, pants = pig, apron, DARK_BOOTS
        build_humanoid_head(face, head_y, pig, "181414")
        face.box(-2, 2, head_y + 2, head_y + 4, 6, 8, pig.hi)  # pig snout
        for s in (-1, 1):
            face.box(
                s * 4, s * 6, head_y + 10, head_y + 14, -1, 2, pig.light
            )  # pig ears
        build_torso(tunic, torso_bot, torso_top, apron, belt=DARK_BOOTS, burly=True)
    elif name == "CreatureFromTheDeep":
        gil = Ramp.from_hex("4c785c", "203b2a", "78ab8a", "a8dbba")
        skin, shirt, pants, boot = gil, gil, gil, gil
        sleeve_end = 25
        build_humanoid_head(face, head_y, gil, "ff3828")
        for s in (-1, 1):
            face.box(
                s * 6, s * 8, head_y + 3, head_y + 8, -2, 2, RED_CLOTH.mid
            )  # red gills
        build_torso(tunic, torso_bot, torso_top, gil, belt=gil)
    elif name == "Fritz":
        skin = Ramp.from_hex("c4b296", "635642", "ebd8ba", "fff2de")
        rag = Ramp.from_hex("5c4c78", "282038", "8874ab", "b8a3db")
        shirt, pants = rag, DARK_BOOTS
        build_humanoid_head(face, head_y, skin, "18161a")
        face.box(-6, 6, head_y + 9, head_y + 13, -6, 6, "36281c", cut_xz=1)
        build_torso(tunic, torso_bot, torso_top, rag, belt=DARK_BOOTS)
    elif name == "Nailhead":
        pale = Ramp.from_hex("d4d6dc", "737680", "edf0f5", "ffffff")
        blk = Ramp.from_hex("282a30", "111217", "464a54", "6c7282")
        skin, shirt, pants = pale, blk, blk
        build_humanoid_head(face, head_y, pale, "141418")
        # Iconic Pinhead iron nails sticking radially out of head!
        for ang in range(0, 360, 45):
            a = math.radians(ang)
            face.tube(
                [
                    (math.cos(a) * 5.8, head_y + 9.0, math.sin(a) * 5.8, 0.55),
                    (math.cos(a) * 9.5, head_y + 11.5, math.sin(a) * 9.5, 0.4),
                ],
                STEEL.hi,
            )
        build_torso(tunic, torso_bot, torso_top, blk, belt=STEEL)
    elif name == "Psycho":
        grn = Ramp.from_hex("3a5e3c", "182b1a", "608c62", "8ebd90")
        shirt, pants = grn, DARK_BOOTS
        build_humanoid_head(
            face,
            head_y,
            "e8ecf2"
            if False
            else Ramp.from_hex("e0e4eb", "828a96", "f5f8fc", "ffffff"),
            "141418",
        )
        face.put(-2, head_y + 8, 6, "d92424")  # hockey mask red markings!
        face.put(2, head_y + 8, 6, "d92424")
        build_torso(tunic, torso_bot, torso_top, grn, belt=DARK_BOOTS)
    elif name == "DrManFly":
        fly = Ramp.from_hex("5c527a", "262038", "887cb0", "b8add9")
        coat = Ramp.from_hex("dfe4eb", "828b99", "f5f8fc", "ffffff")
        skin, shirt, pants = fly, coat, DARK_BOOTS
        build_humanoid_head(face, head_y, fly, "ffee28")
        for s in (-1, 1):
            face.ellipsoid(
                s * 3.2, head_y + 6.0, 5.5, 2.4, 2.8, 1.8, "e6cc28", bright=True
            )  # giant compound fly eyes!
        build_torso(
            tunic, torso_bot, torso_top, coat, belt=DARK_BOOTS, tie_hex="6b249e"
        )

    # ---- 10 Pumpkin Moon Scarecrows & Splinterling ----
    elif name.startswith("Scarecrow"):
        idx = int(name.replace("Scarecrow", ""))
        burlap = Ramp.from_hex("967a4e", "47381e", "c4a472", "ebd0a0")
        coat = Ramp.from_hex("5e4c38", "2b2116", "8a7256", "b89e7e")
        pump = Ramp.from_hex("e07018", "753408", "ff9e38", "ffd278")
        is_pumpkin = idx in (3, 4, 8, 9)
        has_hat = idx in (1, 4, 5, 6, 9, 10)
        is_pale = idx in (2, 5, 7, 10)
        skin = (
            pump
            if is_pumpkin
            else (
                Ramp.from_hex("c9c2b4", "686258", "ebe4d6", "fcf8ed")
                if is_pale
                else burlap
            )
        )
        shirt, pants, boot = coat, burlap, WOOD
        build_humanoid_head(face, head_y, skin, "ffee28" if is_pumpkin else "181414")
        if is_pumpkin:
            for s in (-1, 1):
                face.box(
                    s * 2, s * 3, head_y + 5, head_y + 6, 6, 7, "ffee38", bright=True
                )
            face.box(-3, 3, head_y + 1, head_y + 2, 6, 7, "ffee38", bright=True)
        if has_hat:
            hat = rig.add_part("Hat", head_pivot)
            hat_col = (
                Ramp.from_hex("36343d", "16151a", "5c5869", "858096")
                if idx in (5, 10)
                else coat
            )
            build_hat(
                hat,
                head_y,
                hat_col,
                kind="tophat" if idx in (5, 10) else "wizard",
                band_hex="e07018",
            )
        build_torso(tunic, torso_bot, torso_top, coat, belt=burlap)
    elif name == "Splinterling":
        bark = Ramp.from_hex("382a54", "160f26", "5c4885", "8872b8")
        skin, shirt, pants, boot = bark, bark, bark, bark
        sleeve_end = 25
        build_humanoid_head(face, head_y, bark, "ff7a14")
        for s in (-1, 1):
            face.tube(
                [
                    (s * 3.5, head_y + 11.0, 0.0, 1.3),
                    (s * 6.5, head_y + 17.5, -1.0, 0.6),
                ],
                bark.hi,
            )  # branch horns
            face.box(s * 2, s * 2, head_y + 5, head_y + 6, 6, 7, "ff881c", bright=True)
        build_torso(tunic, torso_bot, torso_top, bark, belt=bark)

    # ---- 6 Humanoid Frost Moon ----
    elif name == "GingerbreadMan":
        cook = Ramp.from_hex("b86e28", "59300c", "e89b4c", "ffc885")
        skin, shirt, pants, boot = cook, cook, cook, cook
        sleeve_end = 25
        build_humanoid_head(face, head_y, cook, "ff2424")
        for s in (-1, 1):
            face.box(s * 2, s * 2, head_y + 5, head_y + 6, 6, 7, "ff2424", bright=True)
        face.box(-2, 2, head_y + 2, head_y + 2, 6, 7, "ffffff")  # icing smile
        build_torso(tunic, torso_bot, torso_top, cook, belt=cook)
        tunic.box(-2, 2, torso_top - 2, torso_top - 1, 4, 5, "28b838")  # green bow tie!
        tunic.put(0, torso_bot + 6, 5, "ff2424")
        tunic.put(0, torso_bot + 3, 5, "ff2424")
    elif name == "Yeti":
        skin, shirt, pants, boot = SNOW, SNOW, SNOW, SNOW
        sleeve_end = 25
        build_humanoid_head(
            face,
            head_y,
            Ramp.from_hex("a84e3c", "542218", "d47460", "f5a392"),
            "ffee38",
        )
        face.ellipsoid(0.0, head_y + 10.5, -1.0, 7.6, 5.4, 7.2, SNOW.hi)
        build_torso(tunic, torso_bot, torso_top, SNOW, belt=SNOW, burly=True)
    elif name in ("Nutcracker", "NutcrackerSpinning"):
        navy = Ramp.from_hex("243e8c", "0e1c47", "486ec4", "82a8f5")
        shirt = RED_CLOTH
        pants = navy
        build_humanoid_head(face, head_y, skin, "18161a")
        hat = rig.add_part("Hat", head_pivot)
        build_hat(
            hat,
            head_y,
            Ramp.from_hex("24242b", "0e0e12", "444452", "68687d"),
            kind="tophat",
            band_hex="ffd428",
        )
        beard = rig.add_part("Beard", head_pivot)
        build_beard(beard, head_y, SNOW, style="neat")
        build_torso(
            tunic, torso_bot, torso_top, RED_CLOTH, belt=DARK_BOOTS, buckle="ffd428"
        )
        tunic.box(-4, 4, torso_top - 2, torso_top, 4, 5, "ffd428")  # golden braids
    elif name == "ElfArcher":
        grn = Ramp.from_hex("1e8c34", "0c4216", "48c45e", "8cf29e")
        shirt, pants, boot = grn, RED_CLOTH, grn
        build_humanoid_head(face, head_y, skin, "28529e")
        for s in (-1, 1):
            face.tube(
                [
                    (s * 6.0, head_y + 5.0, 0.0, 1.2),
                    (s * 10.0, head_y + 7.5, -1.0, 0.6),
                ],
                skin.light,
            )
        hat = rig.add_part("Hat", head_pivot)
        for py in range(head_y + 9, head_y + 22):
            u = (py - (head_y + 9)) / 13.0
            r = max(1.0, 7.6 * (1.0 - u * 0.88))
            hat.rounded_layer(
                py, r, r, r, "ffffff" if py <= head_y + 10 else RED_CLOTH.mid, power=2.2
            )
        build_torso(tunic, torso_bot, torso_top, grn, belt=DARK_BOOTS, buckle="ffd428")
    else:  # Krampus (massive horned dark-furred demon w/ Santa sack & red tongue!)
        fur = Ramp.from_hex("38323d", "17141a", "5c5266", "857894")
        horn = Ramp.from_hex("b89e6e", "59482e", "e0c898", "fff0cc")
        skin, shirt, pants, boot = fur, fur, fur, fur
        sleeve_end = 25
        build_humanoid_head(face, head_y, fur, "ffee38")
        for s in (-1, 1):
            face.tube(
                [
                    (s * 4.0, head_y + 10.5, 0.0, 1.8),
                    (s * 8.5, head_y + 16.0, -2.5, 1.3),
                    (s * 6.5, head_y + 21.5, -4.5, 0.7),
                ],
                horn.mid,
            )
            face.box(s * 2, s * 3, head_y + 5, head_y + 6, 6, 7, "ffee38", bright=True)
        face.box(
            -1, 1, head_y - 3, head_y + 2, 6, 7, "ff2428"
        )  # long red Krampus tongue!
        build_torso(tunic, torso_bot, torso_top, fur, belt=RED_CLOTH, burly=True)
        tunic.ellipsoid(
            0.0, torso_bot + 7.0, -8.5, 6.2, 7.6, 5.4, RED_CLOTH.mid
        )  # red toy sack on back!

    arm_r = build_arm_right(
        14, 24, shirt, skin, x_inner=arm_x_in, sleeve_end_y=sleeve_end
    )
    rig.add_mirrored_pair("Arm", arm_r)
    leg_r = build_leg_right(leg_top, pants, boot)
    rig.add_mirrored_pair("Leg", leg_r)
    return rig


def build_enemy_d9(name: str) -> tuple[CharacterRig, float]:
    if name in ("SnowmanGangsta", "MisterStabby", "SnowBalla"):
        return _build_frost_snowman(name), 0.038
    if name in HUMANOID_D9:
        vox = (
            VOXEL * 1.24
            if name in ("Yeti", "Krampus")
            else (0.036 if name == "GingerbreadMan" else VOXEL)
        )
        return _build_humanoid_d9(name), vox
    vox = (
        0.048
        if name in ("Mothron", "HeadlessHorseman")
        else (0.032 if name == "Parrot" else 0.038)
    )
    return _build_special_event_creature(name), vox


def main() -> None:
    argv = sys.argv[1:]
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]
    OUT.mkdir(parents=True, exist_ok=True)
    if "--render-only" in argv:
        render_enemy_batch_previews(
            OUT,
            ENEMIES_D9,
            tag="d9",
            title="Batch D9 — 46 Invasion & Moon Event Enemies",
        )
        return
    for name, _, _, _ in ENEMIES_D9:
        rig, vox = build_enemy_d9(name)
        rig.export_blender(OUT, voxel_size=vox, save_blend=True)
        print(
            f"Exported Enemy D9: {name} ({sum(len(p.cells) for p in rig.parts)} voxels)",
            flush=True,
        )
    (OUT / "manifest.json").write_text(json.dumps([e[0] for e in ENEMIES_D9], indent=2))
    print(f"Built {len(ENEMIES_D9)} Batch D9 enemies in {OUT}", flush=True)


if __name__ == "__main__":
    main()
