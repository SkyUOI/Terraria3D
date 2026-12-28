"""Batch D7 — 43 Jungle, Temple, Snow, Ocean & Surface Classic Enemies.

Includes:
- 18 Jungle & Lihzahrd Temple enemies: Hornet (6 variants), MossHornet, Bee,
  BeeSmall, ManEater, Snatcher, AngryTrapper, GiantTortoise, Derpling, Moth,
  Lihzahrd, LihzahrdCrawler, FlyingSnake.
- 9 Snow & Ice Biome enemies: IceTortoise, Wolf, IceElemental, SnowFlinx,
  IcyMerman, IceGolem, PigronCorruption, PigronHallow, PigronCrimson.
- 16 Ocean, Aquatic & Surface enemies: Piranha, AnglerFish, Arapaima,
  Blue/Pink/GreenJellyfish, Shark, Orca, Crab, SeaSnail, Squid, FlyingFish,
  AngryNimbus, Gnome, Dandelion, WindyBalloon.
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
    build_humanoid_head,
    build_leg_right,
    build_torso,
)

OUT = ROOT / ".godot/batch-d7-enemies"

ENEMIES_D7: list[tuple[str, int, int, int]] = [
    # 18 Jungle & Temple
    ("Hornet", 42, 3, 0),
    ("HornetFatty", 231, 3, 0),
    ("HornetHoney", 232, 3, 0),
    ("HornetLeafy", 233, 3, 0),
    ("HornetSpikey", 234, 3, 0),
    ("HornetStingy", 235, 3, 0),
    ("MossHornet", 176, 2, 0),
    ("Bee", 210, 4, 0),
    ("BeeSmall", 211, 4, 0),
    ("ManEater", 43, 3, 0),
    ("Snatcher", 56, 3, 0),
    ("AngryTrapper", 175, 3, 0),
    ("GiantTortoise", 153, 8, 0),
    ("Derpling", 177, 3, 0),
    ("Moth", 205, 3, 0),
    ("Lihzahrd", 198, 16, 0),
    ("LihzahrdCrawler", 199, 8, 0),
    ("FlyingSnake", 226, 4, 0),
    # 9 Snow & Ice
    ("IceTortoise", 154, 8, 0),
    ("Wolf", 155, 13, 0),
    ("IceElemental", 169, 4, 0),
    ("SnowFlinx", 185, 12, 0),
    ("IcyMerman", 206, 20, 0),
    ("IceGolem", 243, 15, 0),
    ("PigronCorruption", 170, 14, 0),
    ("PigronHallow", 171, 14, 0),
    ("PigronCrimson", 180, 14, 0),
    # 16 Ocean, Aquatic & Surface
    ("Piranha", 58, 6, 0),
    ("AnglerFish", 102, 6, 0),
    ("Arapaima", 157, 6, 0),
    ("BlueJellyfish", 63, 7, 0),
    ("PinkJellyfish", 64, 7, 0),
    ("GreenJellyfish", 103, 7, 0),
    ("Shark", 65, 4, 0),
    ("Crab", 67, 8, 0),
    ("SeaSnail", 220, 2, 0),
    ("Squid", 221, 8, 0),
    ("FlyingFish", 224, 4, 0),
    ("AngryNimbus", 250, 4, 0),
    ("Orca", 692, 16, 0),
    ("Gnome", 624, 11, 0),
    ("Dandelion", 628, 17, 0),
    ("WindyBalloon", 594, 1, 0),
]

HUMANOID_D7 = {"Lihzahrd", "IcyMerman", "IceGolem", "Gnome"}
WINGED_D7 = {
    "Hornet",
    "HornetFatty",
    "HornetHoney",
    "HornetLeafy",
    "HornetSpikey",
    "HornetStingy",
    "MossHornet",
    "Bee",
    "BeeSmall",
    "Moth",
    "FlyingSnake",
    "PigronCorruption",
    "PigronHallow",
    "PigronCrimson",
    "FlyingFish",
}


def _build_hornet_or_bee(name: str) -> CharacterRig:
    """Build all 7 Hornets + Bee & BeeSmall with articulated WingL/WingR."""
    rig = CharacterRig(name)
    body = rig.add_part("Body", (0.0, 10.0, 0.0))
    is_bee = name in ("Bee", "BeeSmall")
    is_moss = name == "MossHornet"

    if is_moss:
        head_r = Ramp.from_hex("489c28", "1e4a0e", "7ce04c", "c4ff8c")
        abdomen_a = head_r
        abdomen_b = Ramp.from_hex("d99e24", "754e0a", "ffd452", "fff29e")
    elif is_bee or name == "HornetHoney":
        head_r = Ramp.from_hex("d99a1e", "6e4708", "ffd24c", "fff29c")
        abdomen_a = head_r
        abdomen_b = Ramp.from_hex("362414", "170f08", "593e24", "805c38")
    elif name == "HornetSpikey":
        head_r = Ramp.from_hex("8c6648", "422e1e", "b88c68", "e0b894")
        abdomen_a = head_r
        abdomen_b = Ramp.from_hex("4a3220", "20140c", "735238", "9e7858")
    else:
        head_r = Ramp.from_hex("c45a78", "632638", "eb88a4", "ffc2d4")
        abdomen_a = Ramp.from_hex("db9a24", "734a0a", "ffd252", "fff29e")
        abdomen_b = Ramp.from_hex("8c3824", "42160c", "bd563c", "e88268")

    cy = 10.0
    fat = 1.25 if name == "HornetFatty" else (0.72 if is_bee else 1.0)
    # Thorax & striped curved abdomen
    body.ellipsoid(0.0, cy + 1.5, 2.0, 4.2 * fat, 4.0 * fat, 4.4 * fat, head_r.mid)
    body.ellipsoid(
        0.0, cy + 2.5, 6.2 * fat, 3.6 * fat, 3.6 * fat, 3.6 * fat, head_r.light
    )
    # Striped abdomen curving down-back + sharp stinger!
    for i in range(6):
        t = i / 5.0
        az = -1.5 - t * (8.5 * fat)
        ay = cy - t * 3.5
        ar = (4.6 - t * 2.4) * fat
        body.ellipsoid(
            0.0,
            ay,
            az,
            ar,
            ar * 0.92,
            2.0,
            abdomen_a.mid if i % 2 == 0 else abdomen_b.mid,
        )
    st_len = 7.0 if name == "HornetStingy" else 4.0
    body.tube(
        [
            (0.0, cy - 3.5, -10.0 * fat, 1.1),
            (0.0, cy - 5.5, -10.0 * fat - st_len, 0.45),
        ],
        "241c18",
    )
    # Eyes & antennae
    for s in (-1, 1):
        body.box(
            s * 2,
            s * 3,
            round(cy + 2.5),
            round(cy + 3.5),
            round(6.2 * fat + 2),
            round(6.2 * fat + 3),
            "181414",
        )
        body.put(s * 2, round(cy + 3.5), round(6.2 * fat + 3), "ffee52", bright=True)
        body.tube(
            [(s * 1.5, cy + 5.0, 7.0 * fat, 0.7), (s * 3.0, cy + 8.5, 9.5 * fat, 0.45)],
            head_r.dark,
        )
    if name == "HornetLeafy":
        for pz in (-5, -2, 1):
            body.box(-5, 5, round(cy - 3), round(cy + 4), pz, pz + 1, "38a828")
    elif name == "HornetSpikey":
        for pz in (-7, -4, -1, 2):
            body.put(0, round(cy + 5), pz, "e8e0cc")
            body.put(0, round(cy - 4), pz, "e8e0cc")

    # Translucent sky-white insect WingR + mirrored WingL!
    wing_c = Ramp.from_hex("9ecce6", "4d7894", "d2f0ff", "ffffff")
    w_span = 14 if is_moss else (8 if is_bee else 11)
    wing_r = VoxelPart("WingR", (3.2 * fat, cy + 4.0, 0.0))
    for dx in range(w_span):
        t = dx / max(1, w_span - 1)
        wx = round(3.0 * fat) + dx
        top_y = cy + 4.5 + (6.5 if is_moss else 5.0) * math.sin(t * math.pi * 0.78)
        bot_y = cy + 3.0 + 1.5 * t
        wz = -round(t * 4.5)
        for wy in range(round(bot_y), round(top_y) + 1):
            wing_r.put(wx, wy, wz, wing_c.hi if wy >= round(top_y) - 1 else wing_c.mid)
    rig.add_mirrored_pair("Wing", wing_r)
    return rig


def _build_plant_jaw(name: str) -> CharacterRig:
    """NPC 43 ManEater, NPC 56 Snatcher, NPC 175 AngryTrapper: Snapping jungle plant jaws!"""
    rig = CharacterRig(name)
    body = rig.add_part("Body", (0.0, 10.0, 0.0))
    cy = 10.0
    if name == "ManEater":
        petal = Ramp.from_hex("b8343c", "591418", "eb5c64", "ff999e")
        leaf = Ramp.from_hex("388c24", "18420e", "66c448", "a6f27c")
    elif name == "Snatcher":
        petal = Ramp.from_hex("7a588c", "382442", "a882bd", "d6b5eb")
        leaf = Ramp.from_hex("4ca82e", "205412", "80db5c", "bef79e")
    else:  # AngryTrapper
        petal = Ramp.from_hex("c9a820", "634f0a", "f5d84c", "fff499")
        leaf = Ramp.from_hex("d92c1c", "6e0e08", "ff6638", "ffa666")
    # Bulbous spiked plant head + open toothed jaw + glowing core eye
    body.ellipsoid(0.0, cy, -1.5, 7.0, 6.8, 6.5, petal.mid)
    body.ellipsoid(0.0, cy, 3.8, 3.8, 3.8, 3.0, "241220")
    body.box(-1, 1, round(cy - 1), round(cy + 1), 6, 7, "d4ff38", bright=True)
    # Leafy frill petals around rim
    for ang in range(0, 360, 45):
        a = math.radians(ang)
        body.tube(
            [
                (math.cos(a) * 5.8, cy + math.sin(a) * 5.8, -1.0, 1.8),
                (math.cos(a) * 9.5, cy + math.sin(a) * 9.5, -4.5, 0.9),
            ],
            leaf.mid,
        )
    # Upper & lower curved snapping teeth jaws
    for sy in (-1, 1):
        body.box(-5, 5, round(cy + sy * 4.5), round(cy + sy * 6.0), 3, 10, petal.light)
        for tx in (-4, -2, 0, 2, 4):
            body.put(tx, round(cy + sy * 3.8), 9, "f5f2e6")
    body.tube([(0.0, cy, -7.5, 2.0), (0.0, cy, -13.0, 1.5)], "2e6e1c")
    return rig


def _build_tortoise_or_beast(name: str) -> CharacterRig:
    """Build GiantTortoise, IceTortoise, Derpling, Moth, LihzahrdCrawler, FlyingSnake, Wolf, SnowFlinx, Pigron*."""
    rig = CharacterRig(name)
    body = rig.add_part("Body", (0.0, 0.0, 0.0))

    if name in ("GiantTortoise", "IceTortoise"):
        is_ice = name == "IceTortoise"
        shell = (
            Ramp.from_hex("66b8d4", "245870", "a3e8ff", "e6fbff")
            if is_ice
            else Ramp.from_hex("8c6638", "422e14", "bd8f56", "e6be8a")
        )
        skin = (
            Ramp.from_hex("78a6bd", "345263", "aad8ed", "dcf4ff")
            if is_ice
            else Ramp.from_hex("4c782e", "223812", "78ab4e", "a8db7c")
        )
        # Huge domed spiked tortoise carapace
        for py in range(4, 15):
            u = (py - 4) / 10.5
            rx = 9.2 * math.sqrt(max(0.0, 1.0 - (u * 0.92) ** 2))
            rz = 11.2 * math.sqrt(max(0.0, 1.0 - (u * 0.92) ** 2))
            if rx >= 2.0:
                body.rounded_layer(
                    py,
                    rx,
                    rx,
                    rz,
                    shell.hi if py >= 12 else (shell.dark if py <= 5 else shell.mid),
                    power=2.2,
                )
        # Head & 4 armored scaly legs
        body.ellipsoid(0.0, 6.5, 11.5, 3.8, 3.4, 4.4, skin.light)
        for s in (-1, 1):
            body.put(s * 3, 8, 14, "ffee38" if not is_ice else "5ce8ff", bright=True)
            for pz in (6, -6):
                body.box(s * 7 - 2, s * 7 + 2, 0, 5, pz - 2, pz + 2, skin.mid)
    elif name == "Derpling":
        blue = Ramp.from_hex("2864bd", "102a59", "5698eb", "9ed0ff")
        body.ellipsoid(0.0, 14.0, 0.0, 6.2, 5.0, 8.2, blue.mid)
        body.ellipsoid(0.0, 14.5, 7.5, 3.8, 3.6, 3.6, blue.light)
        body.ellipsoid(
            0.0, 14.5, 10.2, 2.2, 2.2, 1.4, "80f5ff", bright=True
        )  # giant compound eye
        # 4 tall spindly stilt-hopper insect legs!
        for s in (-1, 1):
            for pz, tz in [(4.0, 6.0), (-4.0, -7.0)]:
                body.tube(
                    [
                        (s * 5.0, 13.0, pz, 1.3),
                        (s * 9.5, 16.5, (pz + tz) * 0.5, 1.0),
                        (s * 10.5, 0.8, tz, 0.85),
                    ],
                    blue.dark,
                )
    elif name == "Moth":
        fur = Ramp.from_hex("96825c", "473c28", "c4ae82", "ebdbb8")
        wing_g = Ramp.from_hex("5c7a2e", "283812", "8cb34c", "c4e67c")
        body.ellipsoid(0.0, 10.0, 0.0, 4.2, 4.4, 8.5, fur.light)
        for s in (-1, 1):
            body.put(s * 2, 11, 8, "1c1410")
            body.tube([(s * 2.0, 13.0, 7.5, 0.8), (s * 4.5, 17.0, 10.5, 0.6)], fur.hi)
        wing_r = VoxelPart("WingR", (4.0, 11.0, 0.0))
        for dx in range(18):
            t = dx / 17.0
            wx = 4 + dx
            top_y = 11.5 + 10.0 * math.sin(t * math.pi * 0.72)
            bot_y = 5.5 + 3.0 * t
            wz = -round(t * 4.0)
            for wy in range(round(bot_y), round(top_y) + 1):
                is_spot = 7 <= dx <= 11 and 12 <= wy <= 15
                wing_r.put(
                    wx,
                    wy,
                    wz,
                    fur.hi
                    if is_spot
                    else (wing_g.hi if wy >= round(top_y) - 1 else wing_g.mid),
                )
        rig.add_mirrored_pair("Wing", wing_r)
    elif name == "LihzahrdCrawler":
        liz = Ramp.from_hex("648c28", "2c420e", "92bf46", "c4eb78")
        body.ellipsoid(0.0, 6.0, 0.0, 5.2, 4.2, 9.5, liz.mid)
        body.ellipsoid(0.0, 8.5, 9.5, 4.2, 3.8, 4.6, liz.light)
        body.box(-1, 1, 11, 14, 7, 11, liz.hi)  # lizard crest
        for s in (-1, 1):
            body.put(s * 3, 9, 12, "ffee38", bright=True)
            for pz in (5, -5):
                body.tube(
                    [
                        (s * 4.5, 5.5, float(pz), 1.6),
                        (s * 6.5, 1.0, float(pz + 1), 1.2),
                    ],
                    liz.dark,
                )
        body.tube([(0.0, 5.5, -8.5, 2.2), (0.0, 4.5, -17.5, 0.8)], liz.mid)
    elif name == "FlyingSnake":
        snk = Ramp.from_hex("4c9424", "1e420c", "80c944", "c2f57c")
        gold = Ramp.from_hex("e0aa20", "78560a", "ffdc52", "fff49e")
        red = Ramp.from_hex("b82420", "5c0c0a", "eb4c3c", "ff8878")
        # S-coiled vertical jungle serpent with golden belly & crimson feathered WingL/WingR!
        pts = [
            (0.0, 2.0, -4.0, 1.2),
            (0.0, 8.0, -1.5, 2.0),
            (0.0, 14.0, 2.5, 2.4),
            (0.0, 20.0, 0.5, 2.5),
            (0.0, 24.0, 4.5, 3.0),
        ]
        body.tube(pts, lambda x, y, z, t: gold.hi if z > 1.5 else snk.mid)
        for s in (-1, 1):
            body.put(s * 2, 25, 7, "ffee38", bright=True)
        wing_r = VoxelPart("WingR", (2.5, 18.0, 0.0))
        for dx in range(15):
            t = dx / 14.0
            wx = 3 + dx
            top_y = 18.0 + 9.0 * math.sin(t * math.pi * 0.72)
            bot_y = 13.0 + 4.5 * t - (2.0 if dx % 3 == 0 else 0.0)
            wz = -1 - round(t * 4.0)
            for wy in range(round(bot_y), round(top_y) + 1):
                wing_r.put(wx, wy, wz, gold.hi if wy >= round(top_y) - 1 else red.mid)
        rig.add_mirrored_pair("Wing", wing_r)
    elif name == "Wolf":
        fur = Ramp.from_hex("8c98a8", "3e4552", "bcc8d9", "ebf2fa")
        body.ellipsoid(0.0, 10.5, 0.0, 4.8, 4.6, 10.5, fur.mid)
        body.ellipsoid(0.0, 13.5, 10.5, 4.0, 3.8, 4.6, fur.light)
        body.box(-2, 2, 11, 14, 14, 18, fur.hi)  # snout
        body.put(0, 13, 18, "18181c")
        for s in (-1, 1):
            body.tube([(s * 2.5, 16.5, 10.0, 1.3), (s * 3.0, 20.0, 9.5, 0.6)], fur.dark)
            body.put(s * 3, 14, 14, "ffaa24", bright=True)
            for pz in (6.5, -6.5):
                body.tube([(s * 3.2, 8.5, pz, 1.6), (s * 3.2, 1.0, pz, 1.2)], fur.dark)
        body.tube(
            [(0.0, 11.5, -9.5, 2.2), (0.0, 9.0, -16.5, 1.4)], fur.hi
        )  # bushy tail
    elif name == "SnowFlinx":
        fluff = Ramp.from_hex("dbe3eb", "7e8a96", "f2f7fc", "ffffff")
        snout = Ramp.from_hex("d99e84", "784c3c", "f5bfa8", "ffe0d4")
        # Adorable super-fluffy snowball Yeti cub!
        body.ellipsoid(0.0, 9.5, 0.0, 7.6, 7.2, 7.2, fluff.hi)
        body.ellipsoid(0.0, 9.5, 6.8, 3.2, 2.8, 2.6, snout.light)
        for s in (-1, 1):
            body.put(s * 2, 11, 8, "18161a")
            body.box(s * 3 - 1, s * 3 + 1, 0, 3, -1, 3, snout.mid)
    elif name.startswith("Pigron"):
        if name == "PigronCorruption":
            skin = Ramp.from_hex("7a2ec4", "361063", "a85cf2", "d69eff")
        elif name == "PigronHallow":
            skin = Ramp.from_hex("d93898", "6b1448", "ff72c4", "ffb8e2")
        else:
            skin = Ramp.from_hex("c42424", "5c0c0c", "f2524c", "ff948f")
        # Winged pig-dragon!
        body.ellipsoid(0.0, 11.5, 0.0, 6.2, 5.4, 9.5, skin.mid)
        body.ellipsoid(0.0, 13.5, 9.5, 5.0, 4.6, 5.0, skin.light)
        body.box(-3, 3, 11, 14, 14, 16, skin.hi)  # pig snout
        for s in (-1, 1):
            body.put(s * 1, 12, 16, "280e18")
            body.tube(
                [(s * 3.0, 11.0, 13.5, 0.8), (s * 3.5, 13.5, 16.0, 0.5)], "f5f2e6"
            )  # tusks
            body.put(s * 3, 15, 13, "ffee38", bright=True)
            body.tube(
                [(s * 3.2, 17.0, 8.5, 1.3), (s * 4.5, 20.5, 7.0, 0.7)], skin.hi
            )  # pig ears/horns
            for pz in (5, -5):
                body.box(s * 4 - 1, s * 4 + 1, 3, 8, pz - 1, pz + 2, skin.dark)
        body.tube([(0.0, 12.0, -8.5, 2.0), (0.0, 14.0, -15.5, 1.0)], skin.dark)
        wing_r = VoxelPart("WingR", (5.5, 14.0, 0.0))
        for dx in range(16):
            t = dx / 15.0
            wx = 6 + dx
            top_y = 14.5 + 10.5 * (t**0.85)
            bot_y = 9.0 + 5.0 * t + abs(math.sin(t * math.pi * 2.0)) * 2.2
            wz = -2 - round(t * 5.0)
            for wy in range(round(bot_y), round(top_y) + 1):
                wing_r.put(wx, wy, wz, skin.hi if wy >= round(top_y) - 1 else skin.dark)
        rig.add_mirrored_pair("Wing", wing_r)
    return rig


def _build_aquatic_or_surface(name: str) -> CharacterRig:
    """Build all 16 Ocean, Aquatic & Surface enemies (except Gnome in humanoid) + IceElemental."""
    rig = CharacterRig(name)
    body = rig.add_part("Body", (0.0, 0.0, 0.0))

    if name == "IceElemental":
        ice = Ramp.from_hex("48a8eb", "184c87", "94dcff", "e6faff")
        # Floating glowing crystal shard cluster!
        body.tube(
            [(0.0, 2.0, 0.0, 1.5), (0.0, 12.0, 0.0, 4.6), (0.0, 23.0, 0.0, 1.4)],
            ice.light,
            bright=True,
        )
        for dx, dy, dz in [(5, 14, 1), (-5, 12, -1), (4, 6, -2), (-4, 17, 2)]:
            body.tube(
                [
                    (dx * 0.6, dy - 3, dz, 1.2),
                    (float(dx), float(dy + 3), float(dz), 0.7),
                ],
                ice.hi,
                bright=True,
            )
        for s in (-1, 1):
            body.box(s * 2, s * 2, 13, 14, 4, 5, "ffffff", bright=True)
    elif name in ("Piranha", "AnglerFish", "Arapaima", "Shark", "Orca", "FlyingFish"):
        if name == "Piranha":
            c = Ramp.from_hex("289468", "104730", "52cc96", "9cf5cc")
            fin = "c42424"
            rx, ry, rz = 4.2, 5.2, 7.6
        elif name == "AnglerFish":
            c = Ramp.from_hex("a82c38", "4d1016", "db525e", "ff8c96")
            fin = "d96852"
            rx, ry, rz = 5.6, 5.4, 8.2
        elif name == "Arapaima":
            c = Ramp.from_hex("6b7480", "2e333b", "9aa4b2", "cfd8e6")
            fin = "d93828"
            rx, ry, rz = 4.0, 4.4, 14.0
        elif name == "Shark":
            c = Ramp.from_hex("6b7c8a", "2e3842", "9bb0c2", "d9e6f0")
            fin = "546675"
            rx, ry, rz = 5.4, 5.2, 15.5
        elif name == "Orca":
            c = Ramp.from_hex("222630", "0c0e14", "404657", "687085")
            fin = "1a1d26"
            rx, ry, rz = 6.2, 5.8, 16.5
        else:  # FlyingFish
            c = Ramp.from_hex("28488c", "101e42", "547ed4", "99baff")
            fin = "e6b8d4"
            rx, ry, rz = 4.0, 4.2, 7.8
        cy = 9.0
        body.ellipsoid(
            0.0,
            cy,
            0.0,
            rx,
            ry,
            rz,
            lambda x, y, z: (
                "f0f4fa"
                if (name in ("Shark", "Orca", "FlyingFish") and y < cy - 1.2)
                else c.mid
            ),
        )
        # Dorsal fin & tail fin
        body.tube(
            [
                (0.0, cy + ry - 1, 0.0, 1.4),
                (0.0, cy + ry + (5.5 if name in ("Shark", "Orca") else 3.0), -3.5, 0.7),
            ],
            fin,
        )
        body.box(0, 0, round(cy - ry), round(cy + ry), round(-rz - 5), round(-rz), fin)
        for s in (-1, 1):
            body.put(
                round(s * (rx - 0.5)),
                round(cy + 1.5),
                round(rz * 0.55),
                "ffee38" if name != "Orca" else "ffffff",
                bright=True,
            )
            if name == "Orca":
                body.box(
                    round(s * (rx - 0.5)),
                    round(s * rx),
                    round(cy + 1),
                    round(cy + 3),
                    round(rz * 0.3),
                    round(rz * 0.65),
                    "ffffff",
                )
        if name == "AnglerFish":
            # Iconic glowing yellow angler lantern stalk!
            body.tube(
                [
                    (0.0, cy + 4.5, 5.0, 0.8),
                    (0.0, cy + 9.0, 9.5, 0.65),
                    (0.0, cy + 7.5, 13.0, 0.6),
                ],
                "5c2428",
            )
            body.ellipsoid(0.0, cy + 6.5, 13.5, 1.8, 1.8, 1.8, "ffee38", bright=True)
        if name in ("Piranha", "AnglerFish", "Shark"):
            body.box(
                -2, 2, round(cy - 2), round(cy), round(rz - 1), round(rz + 1), "240c10"
            )
            for sx in (-2, 0, 2):
                body.put(sx, round(cy), round(rz + 1), "ffffff")
        if name == "FlyingFish":
            wing_r = VoxelPart("WingR", (rx, cy, 1.0))
            for dx in range(13):
                t = dx / 12.0
                wx = round(rx) + dx
                top_y = cy + 1.0 + 7.5 * (t**0.85)
                bot_y = cy - 1.5 + 3.0 * t
                wz = 1 - round(t * 5.0)
                for wy in range(round(bot_y), round(top_y) + 1):
                    wing_r.put(
                        wx, wy, wz, "f7d6eb" if wy >= round(top_y) - 1 else "c48eb0"
                    )
            rig.add_mirrored_pair("Wing", wing_r)
    elif name in ("BlueJellyfish", "PinkJellyfish", "GreenJellyfish"):
        j_col = {
            "BlueJellyfish": Ramp.from_hex("3a6ee0", "163078", "78a8ff", "cce0ff"),
            "PinkJellyfish": Ramp.from_hex("e04cc4", "751866", "ff8ee8", "ffd4f7"),
            "GreenJellyfish": Ramp.from_hex("38cc5c", "146328", "7cf796", "ccffd6"),
        }[name]
        for py in range(11, 21):
            u = (py - 11) / 9.5
            r = 7.4 * math.sqrt(max(0.0, 1.0 - (u * 0.92) ** 2))
            if r >= 1.5:
                body.rounded_layer(
                    py,
                    r,
                    r,
                    r,
                    j_col.hi if py >= 18 else j_col.mid,
                    bright=True,
                    power=2.2,
                )
        for ang in range(0, 360, 72):
            a = math.radians(ang)
            cx, cz = math.cos(a) * 3.8, math.sin(a) * 3.8
            body.tube(
                [(cx, 11.0, cz, 1.2), (cx * 0.9, 2.0, cz * 0.9, 0.7)],
                j_col.light,
                bright=True,
            )
    elif name == "Crab":
        crab = Ramp.from_hex("cf6818", "632c08", "fa9838", "ffd278")
        body.ellipsoid(0.0, 6.0, 0.0, 7.6, 4.4, 5.8, crab.mid)
        for s in (-1, 1):
            body.tube(
                [(s * 6.5, 7.0, 3.0, 1.6), (s * 9.5, 11.5, 6.0, 2.4)], crab.light
            )  # raised pincers
            body.box(s * 8, s * 11, 11, 14, 5, 8, crab.hi)
            body.box(s * 2, s * 3, 10, 11, 4, 5, "141010")
            for pz in (2, 0, -2):
                body.tube(
                    [(s * 6.5, 5.0, float(pz), 1.1), (s * 10.5, 0.8, float(pz), 0.75)],
                    crab.dark,
                )
    elif name == "SeaSnail":
        shell = Ramp.from_hex("c48a42", "5e3d18", "ebb66e", "ffe0ad")
        slug = Ramp.from_hex("d9d2c5", "7a7368", "f2ece0", "ffffff")
        body.ellipsoid(0.0, 3.0, 1.5, 4.2, 2.8, 9.5, slug.light)
        body.ellipsoid(0.0, 8.8, -2.5, 5.8, 5.8, 7.2, shell.mid)
        body.tube([(0.0, 10.0, -7.0, 3.5), (0.0, 12.5, -13.5, 1.2)], shell.hi)
        for s in (-1, 1):
            body.tube([(s * 1.8, 5.0, 9.5, 0.65), (s * 2.5, 8.5, 11.5, 0.5)], slug.hi)
            body.put(s * 2, 9, 12, "141010")
    elif name == "Squid":
        sq = Ramp.from_hex("c9b8c7", "635461", "ebdce8", "ffffff")
        body.tube(
            [(0.0, 11.0, 0.0, 4.6), (0.0, 19.0, 0.0, 5.0), (0.0, 26.0, 0.0, 1.8)],
            sq.light,
        )
        for s in (-1, 1):
            body.box(s * 4, s * 7, 20, 24, -1, 1, sq.mid)
            body.box(s * 2, s * 3, 12, 13, 4, 5, "18141c")
        for ang in range(0, 360, 60):
            a = math.radians(ang)
            body.tube(
                [
                    (math.cos(a) * 3.0, 11.0, math.sin(a) * 3.0, 1.0),
                    (math.cos(a) * 3.8, 1.5, math.sin(a) * 3.8, 0.6),
                ],
                sq.mid,
            )
    elif name == "AngryNimbus":
        cld = Ramp.from_hex("6b7685", "2c323b", "9ba8ba", "cfd9e8")
        # Scowling stormy raincloud!
        for ox, oy, oz, r in [
            (0, 13, 0, 7.5),
            (-6, 11, 0, 5.4),
            (6, 11, 0, 5.4),
            (0, 17, -1, 5.2),
            (-4, 15, 2, 4.4),
            (4, 15, 2, 4.4),
        ]:
            body.ellipsoid(
                float(ox), float(oy), float(oz), r, r * 0.82, r * 0.85, cld.mid
            )
        for s in (-1, 1):
            body.box(s * 2, s * 4, 13, 15, 6, 7, "48d8ff", bright=True)
        body.box(-3, 3, 9, 11, 6, 7, "1c2028")
        for rx in (-4, 0, 4):
            body.box(rx, rx, 2, 7, 0, 0, "48a8eb", bright=True)
    elif name == "Dandelion":
        stem = Ramp.from_hex("3a9424", "18470e", "68cc48", "a8f582")
        puff = Ramp.from_hex("dfe4eb", "8b94a3", "f5f8fc", "ffffff")
        body.tube([(0.0, 0.0, 0.0, 1.6), (0.0, 14.0, 0.0, 1.4)], stem.mid)
        for s in (-1, 1):
            body.box(s * 2, s * 7, 5, 9, -2, 2, "ffd424")  # bright yellow side petals
            body.box(s * 2, s * 6, 1, 4, -2, 2, stem.light)
        body.ellipsoid(
            0.0, 19.0, 0.0, 5.6, 5.6, 5.6, puff.hi
        )  # angry dandelion seed puffball!
        for s in (-1, 1):
            body.box(s * 2, s * 3, 19, 20, 5, 6, "ff2824", bright=True)
    else:  # WindyBalloon
        bal = Ramp.from_hex("d92838", "6e0e18", "ff5c6a", "ffb3ba")
        body.ellipsoid(0.0, 19.0, 0.0, 6.2, 7.6, 6.2, bal.mid)
        body.ellipsoid(-2.2, 22.0, 3.8, 1.8, 2.2, 1.6, "ffffff")
        body.box(-1, 1, 10, 12, -1, 1, bal.dark)
        body.tube(
            [(0.0, 10.0, 0.0, 0.55), (1.0, 5.0, 0.0, 0.5), (-0.5, 0.0, 0.0, 0.5)],
            "e8ecf2",
        )
    return rig


def _build_humanoid_d7(name: str) -> CharacterRig:
    """Build Lihzahrd, IcyMerman, IceGolem & Gnome with ArmL/ArmR/LegL/LegR."""
    rig = CharacterRig(name)
    head_y, torso_bot, torso_top, leg_top = 26, 12, 25, 13
    is_burly = name == "IceGolem"
    arm_x_in = 7 if is_burly else 6
    head_pivot = (0.0, float(head_y), 0.0)
    face = rig.add_part("Head", head_pivot)
    tunic = rig.add_part("Torso", (0.0, float(torso_bot), 0.0))
    sleeve_end = 18

    if name == "Lihzahrd":
        skin = Ramp.from_hex("648c28", "2c420e", "92bf46", "c4eb78")
        loin = Ramp.from_hex("6e4726", "36200e", "99683c", "c49262")
        shirt, pants, boot = skin, loin, skin
        sleeve_end = 25
        build_humanoid_head(face, head_y, skin, "ffee38")
        for coord in [k for k in face.cells if abs(k[0]) >= 7]:
            face.cells.pop(coord, None)
        face.box(-1, 1, head_y + 11, head_y + 15, -4, 4, skin.hi)  # lizard fin crest
        build_torso(tunic, torso_bot, torso_top, skin, belt=loin, buckle="ffd428")
        tunic.tube(
            [(0.0, torso_bot + 1, -4.0, 2.0), (0.0, torso_bot - 3, -12.0, 0.9)],
            skin.dark,
        )  # lizard tail
    elif name == "IcyMerman":
        skin = Ramp.from_hex("2882c9", "103c66", "5cb6f5", "a8e2ff")
        fin = Ramp.from_hex("66d4eb", "246e87", "aef2ff", "ebfcff")
        shirt, pants, boot = skin, skin, fin
        sleeve_end = 25
        build_humanoid_head(face, head_y, skin, "e6fbff")
        for coord in [k for k in face.cells if abs(k[0]) >= 7]:
            face.cells.pop(coord, None)
        face.box(-1, 1, head_y + 10, head_y + 16, -6, 3, fin.hi)  # dorsal fin crest
        build_torso(tunic, torso_bot, torso_top, skin, belt=fin)
        tunic.box(-1, 1, torso_bot + 3, torso_top, -6, -4, fin.light)
    elif name == "IceGolem":
        ice = Ramp.from_hex("5cc2e8", "205b78", "a3e8ff", "ebfcff")
        skin, shirt, pants, boot = ice, ice, ice, ice
        build_humanoid_head(face, head_y, ice, "ffffff")
        for coord in [k for k in face.cells if abs(k[0]) >= 7]:
            face.cells.pop(coord, None)
        face.box(-4, 4, head_y + 4, head_y + 6, 5, 7, "ffffff", bright=True)
        for sx in (-4, 0, 4):
            face.box(sx, sx, head_y + 12, head_y + 16, -2, 2, ice.hi, bright=True)
        build_torso(
            tunic, torso_bot, torso_top, ice, belt=ice, buckle="ffffff", burly=True
        )
        for s in (-1, 1):
            tunic.ellipsoid(
                s * 8.6, torso_top + 1.0, 0.0, 3.2, 3.0, 3.2, ice.hi, bright=True
            )
    else:  # Gnome
        skin = Ramp.from_hex("ebb496", "945d42", "ffd0b5", "ffe8db")
        red = Ramp.from_hex("c42428", "5c0c10", "f25252", "ff9494")
        blue = Ramp.from_hex("4c82bd", "203e66", "7cb0eb", "b8d9ff")
        green = Ramp.from_hex("3a7a34", "183b14", "62ab58", "96d98c")
        shirt, pants, boot = (
            blue,
            green,
            Ramp.from_hex("4a3220", "20140c", "735238", "9e7858"),
        )
        build_humanoid_head(face, head_y, skin, "18161a")
        hat = rig.add_part("Hat", head_pivot)
        for py in range(head_y + 9, head_y + 24):
            u = (py - (head_y + 9)) / 14.5
            r = max(1.0, 7.6 * (1.0 - u * 0.88))
            hat.rounded_layer(
                py, r, r, r, red.hi if py >= head_y + 20 else red.mid, power=2.2
            )
        beard = rig.add_part("Beard", head_pivot)
        build_beard(
            beard,
            head_y,
            Ramp.from_hex("dfe4eb", "8b94a3", "f5f8fc", "ffffff"),
            style="dwarf",
        )
        build_torso(tunic, torso_bot, torso_top, blue, belt=boot, buckle="ffd428")

    arm_r = build_arm_right(
        14, 24, shirt, skin, x_inner=arm_x_in, sleeve_end_y=sleeve_end
    )
    rig.add_mirrored_pair("Arm", arm_r)
    leg_r = build_leg_right(leg_top, pants, boot)
    rig.add_mirrored_pair("Leg", leg_r)
    return rig


def build_enemy_d7(name: str) -> tuple[CharacterRig, float]:
    if "Hornet" in name or name in ("Bee", "BeeSmall"):
        vox = (
            0.022
            if name == "BeeSmall"
            else (
                0.028 if name == "Bee" else (0.040 if name == "MossHornet" else 0.034)
            )
        )
        return _build_hornet_or_bee(name), vox
    if name in ("ManEater", "Snatcher", "AngryTrapper"):
        return _build_plant_jaw(name), 0.036
    if name in (
        "GiantTortoise",
        "IceTortoise",
        "Derpling",
        "Moth",
        "LihzahrdCrawler",
        "FlyingSnake",
        "Wolf",
        "SnowFlinx",
    ) or name.startswith("Pigron"):
        return _build_tortoise_or_beast(name), (
            0.042 if name.startswith("Pigron") or "Tortoise" in name else 0.038
        )
    if name in HUMANOID_D7:
        vox = (
            0.030
            if name == "Gnome"
            else (VOXEL * 1.22 if name == "IceGolem" else VOXEL)
        )
        return _build_humanoid_d7(name), vox
    return _build_aquatic_or_surface(name), (
        0.044 if name in ("Shark", "Orca") else 0.036
    )


def main() -> None:
    argv = sys.argv[1:]
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]
    OUT.mkdir(parents=True, exist_ok=True)
    if "--render-only" in argv:
        render_enemy_batch_previews(
            OUT,
            ENEMIES_D7,
            tag="d7",
            title="Batch D7 — 43 Jungle, Temple, Snow, Ocean & Surface Enemies",
        )
        return
    for name, _, _, _ in ENEMIES_D7:
        rig, vox = build_enemy_d7(name)
        rig.export_blender(OUT, voxel_size=vox, save_blend=True)
        print(
            f"Exported Enemy D7: {name} ({sum(len(p.cells) for p in rig.parts)} voxels)",
            flush=True,
        )
    (OUT / "manifest.json").write_text(json.dumps([e[0] for e in ENEMIES_D7], indent=2))
    print(f"Built {len(ENEMIES_D7)} Batch D7 enemies in {OUT}", flush=True)


if __name__ == "__main__":
    main()
