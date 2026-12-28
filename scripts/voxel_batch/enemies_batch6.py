"""Batch D6 — 43 Mimics, Glowing Mushroom, Spiders & Underground Cavern Enemies.

Includes:
- 9 Mimics: Mimic, PresentMimic, IceMimic, BigMimicCorruption, BigMimicCrimson,
  BigMimicHallow, BigMimicJungle, StatueMimic, WaterBoltMimic.
- 6 Glowing Mushroom enemies: FungoFish, AnomuraFungus, MushiLadybug,
  FungiBulb, GiantFungiBulb, FungiSpore.
- 6 Spiders: BlackRecluse, BlackRecluseWall, WallCreeper, WallCreeperWall,
  JungleCreeper, JungleCreeperWall.
- 22 Cavern classics: CochinealBeetle, CyanBeetle, LacBeetle, LostGirl, Nymph,
  Medusa, GraniteGolem, GraniteFlyer, RockGolem, Crawdad, Crawdad2,
  GiantShelly, GiantShelly2, Salamander..Salamander9.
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
    build_arm_right,
    build_humanoid_head,
    build_leg_right,
    build_torso,
)

OUT = ROOT / ".godot/batch-d6-enemies"

ENEMIES_D6: list[tuple[str, int, int, int]] = [
    # 9 Mimics
    ("Mimic", 85, 18, 2),
    ("PresentMimic", 341, 6, 2),
    ("IceMimic", 629, 6, 2),
    ("BigMimicCorruption", 473, 14, 2),
    ("BigMimicCrimson", 474, 14, 2),
    ("BigMimicHallow", 475, 14, 2),
    ("BigMimicJungle", 476, 14, 2),
    ("StatueMimic", 690, 1, 0),
    ("WaterBoltMimic", 694, 30, 0),
    # 6 Glowing Mushroom
    ("FungoFish", 256, 4, 0),
    ("AnomuraFungus", 257, 5, 0),
    ("MushiLadybug", 258, 6, 0),
    ("FungiBulb", 259, 4, 0),
    ("GiantFungiBulb", 260, 2, 0),
    ("FungiSpore", 261, 1, 0),
    # 6 Spiders
    ("BlackRecluse", 163, 8, 0),
    ("BlackRecluseWall", 238, 4, 0),
    ("WallCreeper", 164, 5, 0),
    ("WallCreeperWall", 165, 4, 0),
    ("JungleCreeper", 236, 5, 0),
    ("JungleCreeperWall", 237, 4, 0),
    # 22 Cavern Classics
    ("CochinealBeetle", 217, 2, 0),
    ("CyanBeetle", 218, 2, 0),
    ("LacBeetle", 219, 2, 0),
    ("LostGirl", 195, 7, 0),
    ("Nymph", 196, 14, 0),
    ("Medusa", 480, 25, 0),
    ("GraniteGolem", 482, 20, 0),
    ("GraniteFlyer", 483, 22, 0),
    ("RockGolem", 631, 21, 0),
    ("Crawdad", 494, 8, 0),
    ("Crawdad2", 495, 8, 0),
    ("GiantShelly", 496, 12, 0),
    ("GiantShelly2", 497, 12, 0),
    ("Salamander", 498, 11, 0),
    ("Salamander2", 499, 11, 0),
    ("Salamander3", 500, 11, 0),
    ("Salamander4", 501, 11, 0),
    ("Salamander5", 502, 11, 0),
    ("Salamander6", 503, 11, 0),
    ("Salamander7", 504, 11, 0),
    ("Salamander8", 505, 11, 0),
    ("Salamander9", 506, 11, 0),
]

HUMANOID_D6 = {"LostGirl", "Nymph", "Medusa", "GraniteGolem", "RockGolem"}

MUSH_BLUE = Ramp.from_hex("3a5ee0", "172675", "6994ff", "b8d4ff")
MUSH_CREAM = Ramp.from_hex("bfb496", "5c5544", "e0d6b8", "faf4e0")
STONE = Ramp.from_hex("888d96", "3d4047", "b8bec9", "e6ebf5")
GRANITE = Ramp.from_hex("323966", "141730", "5560a3", "8a96db")


def _build_mimic(name: str) -> CharacterRig:
    """Build all 9 Mimics: Classic/Present/Ice, 4 Giant Biome Mimics, Statue & WaterBolt."""
    rig = CharacterRig(name)
    body = rig.add_part("Body", (0.0, 0.0, 0.0))

    if name == "StatueMimic":
        # Gray stone winged gargoyle statue on stepped stone pedestal
        body.box(-7, 7, 0, 2, -5, 5, STONE.dark)
        body.box(-5, 5, 2, 4, -4, 4, STONE.mid)
        body.box(-3, 3, 4, 15, -3, 3, STONE.mid)
        body.ellipsoid(0.0, 18.0, 0.5, 4.0, 4.0, 3.8, STONE.light)
        for s in (-1, 1):
            body.tube(
                [(s * 3.5, 13.0, -2.0, 1.4), (s * 9.5, 19.0, -4.0, 1.1)], STONE.hi
            )
            body.tube([(s * 3.0, 20.5, 0.5, 1.1), (s * 4.5, 23.5, 1.0, 0.6)], STONE.hi)
            body.put(s * 2, 18, 4, "1c1e24")
        return rig

    if name == "WaterBoltMimic":
        # Floating dark-violet Dungeon spellbook with front royal-purple cover, gold corners & glowing Water Bolt sigil!
        cover = Ramp.from_hex("523a78", "24173b", "7d5cb0", "b08ee6")
        body.box(-6, 6, 1, 20, -3, 3, cover.mid)
        body.box(-6, -4, 1, 20, -3, 3, cover.dark)  # book spine on left
        body.box(5, 6, 2, 19, -2, 2, "e6dfc8")  # parchment page edge on right
        body.box(-4, 4, 3, 18, 3, 3, cover.light)  # front cover panel
        body.box(
            -2, 2, 8, 13, 3, 4, "38b8ff", bright=True
        )  # glowing Water Bolt sigil on front cover!
        body.box(-6, 6, 1, 2, -3, 3, "d9a828")
        body.box(-6, 6, 19, 20, -3, 3, "d9a828")
        return rig

    is_big = name.startswith("BigMimic")
    w = 10 if is_big else 7
    d = 7 if is_big else 5
    h_bot = 8 if is_big else 6
    h_top = 19 if is_big else 14

    if name == "Mimic":
        main = Ramp.from_hex("8c5d38", "472c18", "b88254", "e0ad80")
        trim = Ramp.from_hex("7a808c", "363940", "aeb6c7", "e0e6f2")
        clasp = "e6c238"
    elif name == "PresentMimic":
        main = Ramp.from_hex("1c9e38", "0a4f18", "3cd45c", "8cf5a0")
        trim = Ramp.from_hex("e0b424", "78590a", "ffe052", "fff4a3")
        clasp = "ff2e2e"
    elif name == "IceMimic":
        main = Ramp.from_hex("289ee0", "104b75", "66ccff", "c4f0ff")
        trim = Ramp.from_hex("96c4db", "476b80", "cae8f7", "ffffff")
        clasp = "ffffff"
    elif name == "BigMimicCorruption":
        main = Ramp.from_hex("5c506b", "262030", "857599", "b5a3cc")
        trim = Ramp.from_hex("73589e", "33244d", "a382d6", "d2b5ff")
        clasp = "a6ff2e"
    elif name == "BigMimicCrimson":
        main = Ramp.from_hex("9e242c", "4a0c12", "cf464e", "ff8088")
        trim = Ramp.from_hex("5c3238", "261216", "8a5058", "b87880")
        clasp = "ffee48"
    elif name == "BigMimicHallow":
        main = Ramp.from_hex("7b64b8", "382963", "ad94eb", "dfcfff")
        trim = Ramp.from_hex("48c2eb", "1c6687", "8ce2ff", "d6f5ff")
        clasp = "ff48b0"
    else:  # BigMimicJungle
        main = Ramp.from_hex("786234", "3b2e14", "a68a4e", "d4b878")
        trim = Ramp.from_hex("3d8226", "1a400e", "68b848", "a2eb7f")
        clasp = "48f55a"

    # Lower chest box
    body.box(-w, w, 0, h_bot, -d, d, main.mid, cut_xz=1)
    # Trim bands & corner straps
    for sx in (-w + 1, w - 1):
        body.box(sx, sx, 0, h_bot, -d, d, trim.mid)
    body.box(-w, w, 0, 1, -d, d, trim.dark)
    # Open dark toothy jaws in the middle!
    body.box(-w + 1, w - 1, h_bot + 1, h_bot + 3, -d + 1, d, "1a0c10")
    for tx in range(-w + 2, w - 1, 2):
        body.put(tx, h_bot + 1, d, "f5f2e6")
        body.put(tx, h_bot + 3, d, "f5f2e6")
    # Hinged curved chest lid slightly tilted open at front!
    for py in range(h_bot + 4, h_top + 1):
        u = (py - (h_bot + 4)) / max(1.0, h_top - (h_bot + 4))
        dz_lid = max(2, round(d * math.sqrt(max(0.15, 1.0 - (u * 0.72) ** 2))))
        body.box(
            -w, w, py, py, -dz_lid, dz_lid, main.hi if py >= h_top - 1 else main.light
        )
        body.box(-w + 1, -w + 1, py, py, -dz_lid, dz_lid, trim.light)
        body.box(w - 1, w - 1, py, py, -dz_lid, dz_lid, trim.light)
    # Center clasp / glowing biome eye
    body.box(-2, 2, h_bot + 3, h_bot + 5, d, d + 1, clasp, bright=is_big)
    if name == "PresentMimic":
        # Big red Christmas ribbon bow on top!
        body.box(-1, 1, 0, h_top, -d - 1, d + 1, trim.hi)
        for s in (-1, 1):
            body.ellipsoid(s * 3.2, h_top + 1.8, 0.0, 2.8, 2.0, 2.0, "e62228")
        body.box(-1, 1, h_top, h_top + 2, -1, 1, "ff4a4a")
    elif is_big:
        # Horns / biomechanical spines on the 4 Giant Biome Mimics!
        for s in (-1, 1):
            body.tube(
                [
                    (s * (w - 2), h_top - 1, 0.0, 1.4),
                    (s * (w + 2), h_top + 3, 1.0, 0.7),
                ],
                trim.hi,
            )
        if name == "BigMimicCrimson":
            body.ellipsoid(0.0, h_top + 1.0, 2.0, 3.0, 2.6, 2.6, "f5f5fa")
            body.put(0, h_top + 1, 5, "ff2428", bright=True)
    return rig


def _build_mushroom_enemy(name: str) -> CharacterRig:
    """Build all 6 Glowing Mushroom enemies."""
    rig = CharacterRig(name)
    body = rig.add_part("Body", (0.0, 0.0, 0.0))

    if name == "FungoFish":
        # Glowing spotted mushroom-cap jellyfish!
        for py in range(10, 19):
            u = (py - 10) / 8.5
            r = 7.4 * math.sqrt(max(0.0, 1.0 - (u * 0.92) ** 2))
            if r >= 1.5:
                body.rounded_layer(
                    py,
                    r,
                    r,
                    r,
                    lambda x, y, z: (
                        MUSH_BLUE.hi if (x + z) % 4 == 0 and y >= 13 else MUSH_BLUE.mid
                    ),
                    bright=py >= 14,
                    power=2.2,
                )
        for ang in range(0, 360, 72):
            a = math.radians(ang)
            cx, cz = math.cos(a) * 3.8, math.sin(a) * 3.8
            body.tube(
                [(cx, 10.0, cz, 1.2), (cx * 0.9, 2.0, cz * 0.9, 0.75)], MUSH_CREAM.light
            )
    elif name == "AnomuraFungus":
        # Hermit crab under a glowing blue mushroom cap shell!
        body.ellipsoid(0.0, 11.5, -1.0, 7.8, 5.2, 8.2, MUSH_BLUE.mid, bright=True)
        for sx, sz in [(-3, 2), (3, 1), (0, -3), (-4, -3), (4, -2)]:
            body.ellipsoid(
                float(sx), 15.5, float(sz), 1.6, 1.0, 1.6, MUSH_BLUE.hi, bright=True
            )
        body.ellipsoid(0.0, 5.8, 5.5, 4.2, 3.6, 4.2, MUSH_CREAM.light)
        for s in (-1, 1):
            body.box(s * 2, s * 3, 6, 7, 9, 10, "5cf2ff", bright=True)
            for pz in (4, 0, -4):
                body.tube(
                    [(s * 5.0, 6.0, float(pz), 1.1), (s * 9.0, 1.0, float(pz), 0.8)],
                    MUSH_CREAM.mid,
                )
    elif name == "MushiLadybug":
        # Glowing spotted blue mushroom ladybug with cream snout!
        body.ellipsoid(0.0, 7.5, -1.5, 6.8, 5.5, 7.6, MUSH_BLUE.mid, bright=True)
        for sx, sz in [(-3, 1), (3, 1), (0, -4), (-3, -4), (3, -4)]:
            body.ellipsoid(
                float(sx), 12.0, float(sz), 1.5, 1.0, 1.5, MUSH_BLUE.hi, bright=True
            )
        body.ellipsoid(0.0, 7.0, 6.5, 3.6, 3.4, 3.8, MUSH_CREAM.light)
        body.tube(
            [(0.0, 9.5, 7.5, 1.4), (0.0, 13.5, 10.5, 0.9)], MUSH_CREAM.hi
        )  # horn/snout
        for s in (-1, 1):
            body.put(s * 2, 7, 10, "5cf2ff", bright=True)
            for pz in (3, -1, -5):
                body.box(s * 5, s * 6, 0, 4, pz, pz + 1, "243054")
    elif name in ("FungiBulb", "GiantFungiBulb"):
        sc = 1.32 if name == "GiantFungiBulb" else 1.0
        r_b = 6.2 * sc
        body.ellipsoid(
            0.0, r_b + 1.0, 0.0, r_b, r_b * 1.05, r_b, MUSH_BLUE.mid, bright=True
        )
        # Pitcher neck & glowing spout rim at top!
        body.ellipsoid(
            0.0,
            r_b * 2.1,
            0.0,
            r_b * 0.62,
            r_b * 0.42,
            r_b * 0.62,
            MUSH_BLUE.hi,
            bright=True,
        )
        body.ellipsoid(0.0, r_b * 2.3, 0.0, r_b * 0.35, 1.2, r_b * 0.35, "18224d")
        for ang in range(0, 360, 60):
            a = math.radians(ang)
            body.ellipsoid(
                math.cos(a) * r_b * 0.78,
                r_b + 1.5,
                math.sin(a) * r_b * 0.78,
                1.5,
                1.5,
                1.5,
                MUSH_BLUE.hi,
                bright=True,
            )
    else:  # FungiSpore
        body.tube([(0.0, 1.0, 0.0, 1.8), (0.0, 7.0, 0.0, 1.6)], MUSH_CREAM.light)
        body.ellipsoid(0.0, 9.5, 0.0, 4.8, 3.2, 4.8, MUSH_BLUE.hi, bright=True)
    return rig


def _build_spider(name: str) -> CharacterRig:
    """Build BlackRecluse, WallCreeper, JungleCreeper (ground & splayed wall variants)."""
    rig = CharacterRig(name)
    body = rig.add_part("Body", (0.0, 0.0, 0.0))
    wall = name.endswith("Wall")

    if name.startswith("BlackRecluse"):
        leg_r = Ramp.from_hex("242024", "0d0b0e", "423b42", "635963")
        abdomen_r = leg_r
        mark = "ff4418"
        eye = "ff2424"
    elif name.startswith("WallCreeper"):
        leg_r = Ramp.from_hex("6b4c24", "33220c", "966e38", "c29658")
        abdomen_r = Ramp.from_hex("b8a888", "5c523e", "dbccb0", "f5ebd6")
        mark = "6b4c24"
        eye = "ffee42"
    else:  # JungleCreeper
        leg_r = Ramp.from_hex("7a1e18", "3b0a08", "ab3228", "db564a")
        abdomen_r = Ramp.from_hex("388c24", "18450e", "66c448", "a6f27c")
        mark = "ffd028"
        eye = "48f5ff"

    if wall:
        cy = 13.0
        body.ellipsoid(0.0, cy + 4.8, 0.0, 5.4, 6.2, 4.4, abdomen_r.mid)
        body.box(
            -2,
            2,
            round(cy + 3),
            round(cy + 8),
            3,
            5,
            mark,
            bright=name.startswith("BlackRecluse"),
        )
        body.ellipsoid(0.0, cy - 3.5, 0.5, 4.0, 3.8, 3.6, leg_r.mid)
        for sx in (-2, 0, 2):
            body.put(sx, round(cy - 6.5), 3, eye, bright=True)
        for s in (-1, 1):
            for ly, ty in [
                (cy - 5, cy - 12),
                (cy - 3, cy - 6),
                (cy - 1, cy + 2),
                (cy + 1, cy + 10),
            ]:
                body.tube(
                    [
                        (s * 3.5, ly, 0.5, 1.15),
                        (s * 10.5, (ly + ty) * 0.5, 2.5, 0.95),
                        (s * 14.5, ty, -0.5, 0.7),
                    ],
                    leg_r.mid,
                )
    else:
        body.ellipsoid(0.0, 8.2, -5.5, 6.0, 5.2, 6.6, abdomen_r.mid)
        body.box(-2, 2, 11, 13, -8, -3, mark, bright=name.startswith("BlackRecluse"))
        body.ellipsoid(0.0, 6.5, 3.2, 4.4, 3.8, 4.4, leg_r.mid)
        for sx in (-2, 0, 2):
            body.put(sx, 7, 8, eye, bright=True)
        for s in (-1, 1):
            for pz, tz in [(4.5, 8.5), (2.0, 3.5), (-0.5, -2.0), (-3.0, -7.5)]:
                body.tube(
                    [
                        (s * 3.8, 6.5, pz, 1.15),
                        (s * 10.0, 10.8, (pz + tz) * 0.5, 0.95),
                        (s * 13.0, 0.8, tz, 0.75),
                    ],
                    leg_r.mid,
                )
    return rig


def _build_beetle_crawdad_shelly(name: str) -> CharacterRig:
    """Build 3 Dye Beetles, 2 Crawdads, 2 Giant Shellies & GraniteFlyer."""
    rig = CharacterRig(name)
    body = rig.add_part("Body", (0.0, 0.0, 0.0))

    if name in ("CochinealBeetle", "CyanBeetle", "LacBeetle"):
        if name == "CochinealBeetle":
            shell = Ramp.from_hex("ad1c2c", "520810", "e0384c", "ff7888")
        elif name == "CyanBeetle":
            shell = Ramp.from_hex("1ca8c9", "0a4b63", "4ce0ff", "a8f5ff")
        else:
            shell = Ramp.from_hex("a81cb8", "4d0a59", "db48eb", "ff99ff")
        dark = Ramp.from_hex("2b2430", "110e14", "4a3e52", "6c5c78")
        body.ellipsoid(
            0.0, 5.5, -1.0, 6.4, 4.6, 8.2, shell.mid, bright=name != "CochinealBeetle"
        )
        body.ellipsoid(0.0, 4.8, 6.5, 3.6, 3.2, 3.4, dark.mid)
        for s in (-1, 1):
            body.tube([(s * 2.0, 6.5, 9.0, 0.7), (s * 3.5, 9.0, 12.5, 0.5)], shell.hi)
            for pz in (3, -1, -5):
                body.box(s * 5, s * 7, 0, 3, pz, pz + 1, dark.dark)
    elif name == "GraniteFlyer":
        # Blazing cyan energy orb orbited by 6 faceted granite armor stones!
        body.ellipsoid(0.0, 12.0, 0.0, 4.6, 4.6, 4.6, "4ce0ff", bright=True)
        body.ellipsoid(0.0, 12.0, 0.0, 2.8, 2.8, 2.8, "e6fcff", bright=True)
        for dx, dy, dz in [
            (8, 4, 2),
            (-8, 4, 2),
            (8, -4, -2),
            (-8, -4, -2),
            (0, 9, 0),
            (0, -9, 0),
        ]:
            body.box(
                dx - 2,
                dx + 2,
                12 + dy - 2,
                12 + dy + 2,
                dz - 2,
                dz + 2,
                GRANITE.mid,
                cut_xz=1,
            )
            body.put(dx, 12 + dy, dz + 2, "52d8ff", bright=True)
    elif name in ("Crawdad", "Crawdad2"):
        slate = Ramp.from_hex("646d7d", "2c313b", "929db0", "c2cde0")
        claw = (
            Ramp.from_hex("c42228", "5c0a0e", "f24c4e", "ff8a8a")
            if name == "Crawdad"
            else Ramp.from_hex("289ea8", "104b54", "5ce0eb", "a8f5ff")
        )
        body.ellipsoid(0.0, 6.5, -2.5, 6.0, 4.8, 9.2, slate.mid)
        body.ellipsoid(0.0, 5.0, -11.0, 4.8, 2.6, 4.0, slate.light)  # lobster tail fan
        for s in (-1, 1):
            # Giant raised snapping pincers!
            body.tube([(s * 4.5, 6.5, 5.0, 1.8), (s * 7.5, 9.5, 10.5, 2.5)], claw.mid)
            body.box(s * 6, s * 9, 8, 12, 10, 14, claw.light)
            body.put(s * 2, 9, 7, claw.hi, bright=True)
            for pz in (3, -1, -5):
                body.tube(
                    [(s * 5.0, 5.0, float(pz), 1.1), (s * 9.0, 0.8, float(pz), 0.75)],
                    slate.dark,
                )
    else:  # GiantShelly / GiantShelly2
        is_orange = name == "GiantShelly2"
        shell = (
            Ramp.from_hex("cc5c10", "5c2204", "ff9624", "ffe066")
            if is_orange
            else Ramp.from_hex("8c1cb8", "3d0a59", "c44cf2", "f099ff")
        )
        slug = (
            Ramp.from_hex("c99a80", "6b4838", "e8bfa8", "ffe0cf")
            if is_orange
            else Ramp.from_hex("7cb8c9", "385c6b", "a8dff0", "d9f5ff")
        )
        body.ellipsoid(0.0, 3.5, 2.0, 4.8, 3.2, 10.5, slug.light)
        body.ellipsoid(0.0, 10.5, -2.5, 7.6, 7.6, 7.6, shell.mid, bright=True)
        # Spiky spiral shell ridges!
        for ang in range(0, 360, 45):
            a = math.radians(ang)
            body.tube(
                [
                    (0.0, 10.5 + math.sin(a) * 6.0, -2.5 + math.cos(a) * 6.0, 1.6),
                    (0.0, 10.5 + math.sin(a) * 10.0, -2.5 + math.cos(a) * 10.0, 0.7),
                ],
                shell.hi,
                bright=True,
            )
        for s in (-1, 1):
            body.tube([(s * 2.2, 5.5, 11.0, 0.8), (s * 3.0, 10.0, 13.5, 0.7)], slug.hi)
            body.put(s * 3, 10, 14, "141010")
    return rig


def _build_salamander(name: str) -> CharacterRig:
    """Build all 9 Underground Cavern Salamanders (498–506) with exact vanilla palettes!"""
    rig = CharacterRig(name)
    body = rig.add_part("Body", (0.0, 0.0, 0.0))
    palettes = {
        "Salamander": (
            Ramp.from_hex("2e52b8", "122259", "5c88eb", "9cc2ff"),
            "88e0ff",
            "ffeb48",
        ),
        "Salamander2": (
            Ramp.from_hex("2e9e54", "124f26", "5cd482", "9ef5b8"),
            "ff6e24",
            "ffee38",
        ),
        "Salamander3": (
            Ramp.from_hex("8c929e", "3e424a", "bcc2cf", "ebeff7"),
            "e03428",
            "ff3828",
        ),
        "Salamander4": (
            Ramp.from_hex("c46224", "5c2a0c", "f28e48", "ffc488"),
            "e02820",
            "ffee38",
        ),
        "Salamander5": (
            Ramp.from_hex("d94c8c", "6e1c42", "ff82ba", "ffc2de"),
            "4cf0ff",
            "ffee38",
        ),
        "Salamander6": (
            Ramp.from_hex("6b2ec4", "301263", "9a5cf2", "cf9eff"),
            "ffd828",
            "ffee38",
        ),
        "Salamander7": (
            Ramp.from_hex("4a4844", "1e1d1b", "78746e", "b0aba4"),
            "ede8dc",
            "ff5828",
        ),
        "Salamander8": (
            Ramp.from_hex("c9d6e0", "647380", "edf5fc", "ffffff"),
            "38d4ff",
            "38d4ff",
        ),
        "Salamander9": (
            Ramp.from_hex("c99e24", "5e470c", "f2cc4c", "fff094"),
            "6b3c14",
            "ff3828",
        ),
    }
    skin, stripe, eye = palettes[name]
    # Upright rearing salamander torso, curved lizard tail & bipedal stance!
    body.ellipsoid(0.0, 10.5, 0.0, 4.4, 7.6, 4.2, skin.mid)
    body.ellipsoid(0.0, 10.0, 2.4, 2.8, 6.2, 2.2, skin.hi)
    # Lizard head jutting forward + glowing eye + dorsal crest stripe
    body.ellipsoid(0.0, 19.5, 2.5, 4.2, 3.6, 5.4, skin.light)
    body.box(-1, 1, 10, 23, -5, 4, stripe)
    for s in (-1, 1):
        body.box(s * 3, s * 4, 20, 21, 5, 6, eye, bright=True)
        body.tube([(s * 4.2, 13.5, 1.0, 1.3), (s * 5.2, 11.5, 5.0, 1.0)], skin.light)
        body.tube([(s * 3.0, 5.0, 0.0, 1.6), (s * 3.5, 1.2, 2.0, 1.3)], skin.mid)
    # Curving lizard tail behind
    body.tube(
        [(0.0, 4.5, -3.5, 2.4), (0.0, 2.5, -9.5, 1.6), (0.0, 4.0, -14.5, 0.8)],
        skin.dark,
    )
    return rig


def _build_humanoid_d6(name: str) -> CharacterRig:
    """Build LostGirl, Nymph, Medusa, GraniteGolem, RockGolem with ArmL/ArmR/LegL/LegR."""
    rig = CharacterRig(name)
    head_y, torso_bot, torso_top, leg_top = 26, 12, 25, 13
    is_burly = name in ("GraniteGolem", "RockGolem")
    arm_x_in = 7 if is_burly else 6
    head_pivot = (0.0, float(head_y), 0.0)
    face = rig.add_part("Head", head_pivot)
    tunic = rig.add_part("Torso", (0.0, float(torso_bot), 0.0))

    sleeve_end = 18
    if name in ("LostGirl", "Nymph"):
        is_nymph = name == "Nymph"
        skin = (
            Ramp.from_hex("9ca694", "4a5244", "c2ccb8", "e6f0dc")
            if is_nymph
            else Ramp.from_hex("ebb496", "945d42", "ffd0b5", "ffe8db")
        )
        hair = Ramp.from_hex("c9d1db", "68717d", "e8eef7", "ffffff")
        rag = (
            Ramp.from_hex("7a3030", "3b1414", "ab4c4c", "d97878")
            if is_nymph
            else Ramp.from_hex("3b649e", "1a3054", "6494d4", "9cc4ff")
        )
        shirt, pants, boot = skin, rag, skin
        sleeve_end = 25
        build_humanoid_head(face, head_y, skin, "ff2424" if is_nymph else "28529e")
        h_p = rig.add_part("Hair", head_pivot)
        for y in range(head_y + 3, head_y + 15):
            u = (y - head_y) / 14.5
            r = (
                7.6
                if u < 0.72
                else 7.6 * math.sqrt(max(0.0, 1.0 - ((u - 0.72) / 0.30) ** 2))
            )
            if r >= 1.5:
                h_p.rounded_layer(
                    y, r, r, r, hair.hi if y >= head_y + 12 else hair.mid, power=2.2
                )
        for x in range(-4, 5):
            for y in range(head_y + 1, head_y + 8):
                for z in range(5, 9):
                    h_p.cells.pop((x, y, z), None)
        h_p.box(-6, 6, head_y - 3, head_y + 5, -7, -5, hair.dark)
        build_torso(tunic, torso_bot, torso_top, skin, belt=rag)
        tunic.box(-5, 5, torso_bot, torso_bot + 4, -4, 4, rag.mid, cut_xz=1)
    elif name == "Medusa":
        skin = Ramp.from_hex("b8c2ba", "58615a", "dce6de", "f5faf6")
        toga = Ramp.from_hex("cfd6de", "6e7680", "edf2f7", "ffffff")
        shirt, pants, boot = toga, toga, toga
        build_humanoid_head(face, head_y, skin, "ffd828")
        # Iconic writhing crown of indigo-and-gold Gorgon snakes!
        snakes = rig.add_part("Snakes", head_pivot)
        for ang_deg in range(-140, 160, 42):
            a = math.radians(ang_deg)
            sx, sz = math.sin(a), -math.cos(a)
            snakes.tube(
                [
                    (sx * 5.0, head_y + 11.0, sz * 5.0, 1.4),
                    (sx * 10.5, head_y + 14.5, sz * 8.5, 1.0),
                    (sx * 12.0, head_y + 12.5, sz * 10.5, 1.1),
                ],
                "4652a8",
            )
            snakes.put(
                round(sx * 12.0), head_y + 13, round(sz * 10.5), "ffd828", bright=True
            )
        build_torso(
            tunic,
            torso_bot,
            torso_top,
            toga,
            skirt=toga,
            y_skirt_bot=2,
            skirt_trim="d9b438",
            tie_hex="4652a8",
        )
    elif name == "GraniteGolem":
        skin, shirt, pants, boot = GRANITE, GRANITE, GRANITE, GRANITE
        build_humanoid_head(face, head_y, GRANITE, "4ce0ff")
        for coord in [k for k in face.cells if abs(k[0]) >= 7]:
            face.cells.pop(coord, None)
        face.box(-4, 4, head_y + 4, head_y + 6, 5, 7, "4ce0ff", bright=True)
        # Crown granite spikes
        for sx in (-3, 0, 3):
            face.box(sx, sx, head_y + 12, head_y + 15, -2, 2, GRANITE.hi)
        build_torso(
            tunic,
            torso_bot,
            torso_top,
            GRANITE,
            belt=GRANITE,
            buckle="4ce0ff",
            burly=True,
        )
        tunic.box(-2, 2, torso_bot + 4, torso_top - 2, 5, 6, "4ce0ff", bright=True)
        for s in (-1, 1):
            tunic.ellipsoid(s * 8.4, torso_top + 0.5, 0.0, 3.0, 2.8, 3.0, GRANITE.light)
    else:  # RockGolem
        skin, shirt, pants, boot = STONE, STONE, STONE, STONE
        build_humanoid_head(face, head_y, STONE, "ffaa24")
        for coord in [k for k in face.cells if abs(k[0]) >= 7]:
            face.cells.pop(coord, None)
        for s in (-1, 1):
            face.box(s * 2, s * 3, head_y + 5, head_y + 6, 6, 7, "ffaa24", bright=True)
        # Iconic green stem & bright yellow flower sprouting from Rock Golem's rocky crown!
        flw = rig.add_part("Flower", head_pivot)
        flw.box(0, 0, head_y + 12, head_y + 17, 0, 0, "34a838")
        flw.box(-2, 2, head_y + 17, head_y + 19, -2, 2, "ffe028", bright=True)
        flw.put(0, head_y + 18, 0, "e67814")
        build_torso(tunic, torso_bot, torso_top, STONE, belt=STONE, burly=True)
        # Mossy patches across stone chest & shoulders
        for s in (-1, 1):
            tunic.ellipsoid(s * 8.4, torso_top + 0.5, 0.0, 3.1, 2.9, 3.1, STONE.light)
            tunic.box(s * 6, s * 9, torso_top + 2, torso_top + 3, -1, 2, "34a838")

    arm_r = build_arm_right(
        14, 24, shirt, skin, x_inner=arm_x_in, sleeve_end_y=sleeve_end
    )
    rig.add_mirrored_pair("Arm", arm_r)
    leg_r = build_leg_right(leg_top, pants, boot)
    rig.add_mirrored_pair("Leg", leg_r)
    return rig


def build_enemy_d6(name: str) -> tuple[CharacterRig, float]:
    if "Mimic" in name:
        vox = 0.044 if name.startswith("BigMimic") else 0.036
        return _build_mimic(name), vox
    if name in (
        "FungoFish",
        "AnomuraFungus",
        "MushiLadybug",
        "FungiBulb",
        "GiantFungiBulb",
        "FungiSpore",
    ):
        return _build_mushroom_enemy(name), (0.030 if name == "FungiSpore" else 0.036)
    if any(k in name for k in ("Recluse", "Creeper")):
        return _build_spider(name), 0.036
    if name in (
        "CochinealBeetle",
        "CyanBeetle",
        "LacBeetle",
        "GraniteFlyer",
        "Crawdad",
        "Crawdad2",
        "GiantShelly",
        "GiantShelly2",
    ):
        return _build_beetle_crawdad_shelly(name), (
            0.032 if "Beetle" in name else 0.036
        )
    if name.startswith("Salamander"):
        return _build_salamander(name), 0.038
    if name in HUMANOID_D6:
        vox = VOXEL * 1.15 if name in ("GraniteGolem", "RockGolem") else VOXEL
        return _build_humanoid_d6(name), vox
    raise ValueError(f"Unknown Batch D6 enemy: {name}")


def main() -> None:
    argv = sys.argv[1:]
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]
    OUT.mkdir(parents=True, exist_ok=True)
    if "--render-only" in argv:
        render_enemy_batch_previews(
            OUT,
            ENEMIES_D6,
            tag="d6",
            title="Batch D6 — 43 Mimics, Mushroom, Spiders & Cavern Enemies",
        )
        return
    for name, _, _, _ in ENEMIES_D6:
        rig, vox = build_enemy_d6(name)
        rig.export_blender(OUT, voxel_size=vox, save_blend=True)
        print(
            f"Exported Enemy D6: {name} ({sum(len(p.cells) for p in rig.parts)} voxels)",
            flush=True,
        )
    (OUT / "manifest.json").write_text(json.dumps([e[0] for e in ENEMIES_D6], indent=2))
    print(f"Built {len(ENEMIES_D6)} Batch D6 enemies in {OUT}", flush=True)


if __name__ == "__main__":
    main()
