"""Batch D5 — 36 Underworld, Corruption, Crimson, Hallow & Classic Spirit/Mummy Enemies.

Includes:
- 6 Underworld & Meteor classics: MeteorHead, FireImp, Demon, VoodooDemon (with
  dangling Guide Voodoo Doll), RedDevil (with Unholy Trident), DemonTaxCollector.
- 7 Corruption biome classics: EaterofSouls, Corruptor, Clinger, CursedHammer,
  CorruptBunny, CorruptGoldfish, CorruptPenguin.
- 10 Crimson biome classics: Crimera, FaceMonster, BloodCrawler, BloodCrawlerWall,
  Herpling, FloatyGross, IchorSticker, CrimsonAxe, BloodFeeder, BloodJelly.
- 4 Hallow biome classics: Pixie, Unicorn, ChaosElemental, EnchantedSword.
- 9 Classic Spirits, Wraiths & Mummies: Wraith, Reaper, Ghost, PossessedArmor,
  Poltergeist, Mummy, DarkMummy, LightMummy, BloodMummy.

Outputs ONLY to .godot/batch-d5-enemies/ for visual approval before packing.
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

from town_npc_rig import (
    VOXEL,
    CharacterRig,
    Ramp,
    VoxelPart,
    build_arm_right,
    build_hat,
    build_humanoid_head,
    build_leg_right,
    build_torso,
)

OUT = ROOT / ".godot/batch-d5-enemies"

STD_LEG_TOP = 13
STD_TORSO_BOT = 12
STD_TORSO_TOP = 25
STD_HEAD_Y = 26

# (InternalName, vanilla_npc_id, vanilla_frame_count) — all 36 Batch D5 enemies
ENEMIES_D5: list[tuple[str, int, int]] = [
    # 6 Underworld & Meteor
    ("MeteorHead", 23, 2),
    ("FireImp", 24, 10),
    ("Demon", 62, 5),
    ("VoodooDemon", 66, 5),
    ("RedDevil", 156, 5),
    ("DemonTaxCollector", 534, 8),
    # 7 Corruption
    ("EaterofSouls", 6, 2),
    ("Corruptor", 94, 3),
    ("Clinger", 101, 5),
    ("CursedHammer", 83, 6),
    ("CorruptBunny", 47, 7),
    ("CorruptGoldfish", 57, 6),
    ("CorruptPenguin", 168, 12),
    # 10 Crimson
    ("Crimera", 173, 2),
    ("FaceMonster", 181, 16),
    ("BloodCrawler", 239, 5),
    ("BloodCrawlerWall", 240, 4),
    ("Herpling", 174, 5),
    ("FloatyGross", 182, 5),
    ("IchorSticker", 268, 4),
    ("CrimsonAxe", 179, 5),
    ("BloodFeeder", 241, 6),
    ("BloodJelly", 242, 7),
    # 4 Hallow
    ("Pixie", 75, 4),
    ("Unicorn", 86, 16),
    ("ChaosElemental", 120, 15),
    ("EnchantedSword", 84, 6),
    # 9 Spirits, Wraiths & Mummies
    ("Wraith", 82, 4),
    ("Reaper", 253, 3),
    ("Ghost", 316, 4),
    ("PossessedArmor", 140, 15),
    ("Poltergeist", 330, 8),
    ("Mummy", 78, 16),
    ("DarkMummy", 79, 16),
    ("LightMummy", 80, 16),
    ("BloodMummy", 630, 16),
]

HUMANOID_D5 = {
    "DemonTaxCollector",
    "FaceMonster",
    "ChaosElemental",
    "PossessedArmor",
    "Mummy",
    "DarkMummy",
    "LightMummy",
    "BloodMummy",
}
WINGED_D5 = {"Demon", "VoodooDemon", "RedDevil", "Pixie"}

# Shared palettes
DEMON_SKIN = Ramp.from_hex("c94e4e", "631e24", "eb7878", "ffa8a8")
DEVIL_SKIN = Ramp.from_hex("c41c18", "5c0808", "f23828", "ff785c")
DEMON_WING = Ramp.from_hex("545661", "26272e", "7e8291", "adb2c2")
BONE_WHITE = Ramp.from_hex("d9d4c5", "736e62", "f2ede0", "ffffff")
CORRUPT_PURP = Ramp.from_hex("6b567d", "30243d", "967dad", "c4a8db")
CORRUPT_GREEN = Ramp.from_hex("6e8c32", "334212", "9ec44b", "d4f27c")
CORRUPT_BRIGHT = Ramp.from_hex("7e34c4", "3b1463", "ad5cf2", "d99eff")
CRIMSON_FLESH = Ramp.from_hex("a63632", "4f1414", "d45952", "f58c82")
CRIMSON_DARK = Ramp.from_hex("732020", "360b0d", "9e3636", "cc5c5c")
ICHOR_GOLD = Ramp.from_hex("d9b224", "75580a", "ffe052", "fff69e")
SHADOW_BLK = Ramp.from_hex("22202b", "0d0c12", "3c384d", "5c5673")
DARK_BOOTS = Ramp.from_hex("2c282e", "141217", "48424d", "686070")


# ============================================================================
# 1. Underworld & Meteor (6)
# ============================================================================


def _build_meteor_head() -> CharacterRig:
    """NPC 23 Meteor Head: Craggy burning maroon-brown meteorite boulder with fiery eye crack!"""
    rig = CharacterRig("MeteorHead")
    body = rig.add_part("Body", (0.0, 10.0, 0.0))
    rock = Ramp.from_hex("594148", "24181c", "7a5c64", "9c7c85")
    cy = 10.0
    for x in range(-9, 10):
        for y in range(1, 20):
            for z in range(-9, 10):
                dx, dy, dz = x, y - cy, z
                n = (
                    math.sin(x * 0.65 + y * 0.4) * 0.5
                    + math.cos(z * 0.7 - y * 0.5) * 0.4
                )
                r = math.sqrt(dx * dx + dy * dy + dz * dz) + n * 0.55
                if r <= 8.3:
                    col = (
                        rock.light
                        if (dy > 3 and r > 6.6)
                        else (rock.dark if r < 6.8 or dy < -3 else rock.mid)
                    )
                    if (x * 3 + y * 5 + z * 7) % 11 == 0 and r > 6.5:
                        col = "3b222a"
                    body.put(x, y, z, col)
    # Jagged blazing molten lava crack & fierce glowing yellow-orange eyes across front!
    for gx in range(-6, 7):
        gy = round(cy - 0.5 + math.sin(gx * 0.55) * 1.2)
        for dy in (-1, 0, 1):
            is_core = dy == 0 and abs(gx) <= 4
            body.put(gx, gy + dy, 7, "fff25c" if is_core else "ff5c14", bright=True)
            if abs(gx) <= 5:
                body.put(gx, gy + dy, 8, "ffaa1c" if is_core else "e63810", bright=True)
    for sx in (-3, 2):
        body.box(sx, sx + 1, round(cy + 2), round(cy + 3), 7, 8, "ffdc38", bright=True)
    for ex, ey, ez in [(-4, 15, -7), (3, 14, -8), (0, 7, -8), (-7, 11, 2), (7, 9, -2)]:
        body.put(ex, ey, ez, "ff7a18", bright=True)
    return rig


def _build_fire_imp() -> CharacterRig:
    """NPC 24 Fire Imp: Salmon-crimson horned underworld imp with bone collar & curled tail!"""
    rig = CharacterRig("FireImp")
    body = rig.add_part("Body", (0.0, 0.0, 0.0))
    skin = DEMON_SKIN
    # Compact imp legs & clawed feet
    for s in (-1, 1):
        body.tube([(s * 3.0, 8.0, 0.0, 1.8), (s * 3.2, 2.0, 1.0, 1.5)], skin.mid)
        body.box(s * 3 - 1, s * 3 + 1, 0, 1, 0, 4, skin.dark)
    # Imp torso + iconic white bone-bead collar around neck!
    body.ellipsoid(0.0, 12.5, 0.0, 5.2, 5.6, 4.4, skin.mid)
    body.ellipsoid(0.0, 12.2, 2.2, 3.4, 4.2, 2.8, skin.light)
    for ang in range(0, 360, 40):
        r = math.radians(ang)
        body.box(
            round(math.cos(r) * 5.2) - 1,
            round(math.cos(r) * 5.2),
            16,
            17,
            round(math.sin(r) * 4.5),
            round(math.sin(r) * 4.5) + 1,
            BONE_WHITE.hi,
        )
    # Imp arms held forward ready to cast Fireball
    for s in (-1, 1):
        body.tube(
            [
                (s * 5.2, 15.0, 0.5, 1.5),
                (s * 6.8, 12.5, 4.2, 1.3),
                (s * 5.5, 13.0, 6.8, 1.1),
            ],
            skin.light,
        )
    # Large imp head with fierce yellow eyes & tall bat-like pointed devil ears!
    body.ellipsoid(0.0, 22.0, 0.5, 5.8, 5.5, 5.4, skin.mid)
    for s in (-1, 1):
        body.tube(
            [
                (s * 4.2, 25.0, 0.0, 2.0),
                (s * 7.2, 29.5, -1.5, 1.4),
                (s * 8.5, 33.5, -2.5, 0.75),
            ],
            lambda x, y, z, t: skin.hi if t > 0.5 else skin.mid,
        )
        body.box(s * 2, s * 3, 22, 23, 5, 6, "ffee38", bright=True)
    # Mischievous toothy grin
    body.box(-2, 2, 19, 19, 5, 6, "2b0a0c")
    for sx in (-2, 2):
        body.put(sx, 19, 6, "ffffff")
    # Curled demon tail with flame tip behind!
    body.tube(
        [
            (0.0, 8.0, -4.0, 1.4),
            (0.0, 5.0, -9.0, 1.2),
            (0.0, 7.0, -13.5, 1.0),
            (0.0, 11.5, -14.5, 0.8),
        ],
        skin.dark,
    )
    body.ellipsoid(0.0, 12.8, -14.5, 1.8, 2.0, 1.8, "ff8c1c", bright=True)
    return rig


def _build_winged_demon(name: str) -> CharacterRig:
    """NPC 62 Demon, NPC 66 VoodooDemon (with Guide Voodoo Doll), NPC 156 RedDevil (with Trident)."""
    rig = CharacterRig(name)
    body = rig.add_part("Body", (0.0, 0.0, 0.0))
    is_devil = name == "RedDevil"
    skin = DEVIL_SKIN if is_devil else DEMON_SKIN
    wing_r_pal = (
        Ramp.from_hex("424854", "1c1f26", "687182", "929db2")
        if is_devil
        else DEMON_WING
    )

    cy = 18.0
    # Lean muscular demon torso & crouched airborne legs
    body.ellipsoid(0.0, cy, 0.0, 5.0, 6.2, 4.2, skin.mid)
    body.ellipsoid(0.0, cy + 0.5, 2.0, 3.2, 4.4, 2.6, skin.light)
    for s in (-1, 1):
        body.tube(
            [
                (s * 2.8, cy - 5.0, 0.0, 1.8),
                (s * 3.8, cy - 10.0, 3.2, 1.5),
                (s * 2.6, cy - 14.5, 1.0, 1.3),
            ],
            skin.mid,
        )
        # Clawed feet
        body.box(s * 3 - 1, s * 3 + 1, round(cy - 16), round(cy - 14), 0, 4, skin.dark)
        # Muscular outstretched arms
        body.tube(
            [
                (s * 5.0, cy + 4.0, 0.5, 1.6),
                (s * 7.2, cy + 1.0, 4.2, 1.4),
                (s * 5.8, cy - 0.5, 7.5, 1.2),
            ],
            skin.light,
        )

    # Horned fierce demon head
    hy = cy + 9.2
    body.ellipsoid(0.0, hy, 1.0, 5.2, 5.0, 5.0, skin.mid)
    for s in (-1, 1):
        # Curved white demon horns!
        body.tube(
            [
                (s * 3.6, hy + 3.5, 1.0, 1.5),
                (s * 6.5, hy + 6.5, 2.5, 1.2),
                (s * 5.5, hy + 10.2, 3.8, 0.75),
            ],
            lambda x, y, z, t: BONE_WHITE.hi if t > 0.5 else BONE_WHITE.mid,
        )
        body.box(
            s * 2, s * 3, round(hy + 0.5), round(hy + 1.5), 5, 6, "ffee38", bright=True
        )
    # Snarling jaw
    body.box(-2, 2, round(hy - 2.5), round(hy - 1.5), 5, 6, "24080a")
    for sx in (-2, 2):
        body.put(sx, round(hy - 1.5), 6, "ffffff")

    # Pointed barbed demon tail
    body.tube(
        [
            (0.0, cy - 4.5, -3.5, 1.3),
            (0.0, cy - 8.5, -9.5, 1.1),
            (0.0, cy - 6.0, -14.5, 0.9),
        ],
        skin.dark,
    )
    body.box(-2, 2, round(cy - 7), round(cy - 5), -17, -14, skin.hi)

    # VoodooDemon iconic dangling Guide Voodoo Doll held beneath claws!
    if name == "VoodooDemon":
        doll_y = cy - 22.0
        # String/grip from demon feet to doll's ankles
        body.tube(
            [(0.0, cy - 14.0, 2.0, 0.55), (0.0, doll_y + 8.0, 2.0, 0.55)], "5c422c"
        )
        # Upside-down Guide Voodoo Doll (brown hair at bottom, cream shirt, blue jeans at top!)
        body.box(-2, 2, round(doll_y + 4), round(doll_y + 8), 0, 4, "3b64ad")  # jeans
        body.box(-3, 3, round(doll_y), round(doll_y + 4), 0, 4, "d9cfc0")  # shirt
        body.box(
            -5, 5, round(doll_y + 1), round(doll_y + 3), 1, 3, "e6b38a"
        )  # tiny doll arms
        body.box(-2, 2, round(doll_y - 4), round(doll_y), 0, 4, "e6b38a")  # head
        body.box(
            -3, 3, round(doll_y - 5), round(doll_y - 3), 0, 4, "6e3d1e"
        )  # brown hair
        body.put(-1, round(doll_y - 2), 4, "141010")
        body.put(1, round(doll_y - 2), 4, "141010")

    # RedDevil iconic black 3-pronged Unholy Trident held forward!
    if is_devil:
        trid = Ramp.from_hex("2e3240", "12141a", "5c647d", "a3b0cc")
        body.tube([(6.0, cy - 6.0, -4.0, 0.85), (6.0, cy + 2.0, 17.0, 0.9)], trid.mid)
        body.box(3, 9, round(cy + 1), round(cy + 3), 16, 17, trid.light)
        for px in (3, 6, 9):
            plen = 6 if px == 6 else 4
            body.box(px, px, round(cy + 1), round(cy + 2), 17, 17 + plen, trid.hi)

    # Dramatic articulated WingR + mirrored WingL leathery demon bat wings!
    wing_r = VoxelPart("WingR", (4.5, cy + 3.0, -2.5))
    w_span = 22 if is_devil else 19
    for dx in range(w_span):
        t = dx / max(1, w_span - 1)
        wx = 4 + dx
        top_y = cy + 3.0 + 13.0 * (t**0.82)
        scallop = abs(math.sin(t * math.pi * 2.5)) * 2.6
        bot_y = cy - 6.5 + 8.0 * t + scallop
        wz = -3 - round(t * 7.0)
        for wy in range(round(bot_y), round(top_y) + 1):
            is_bone = wy >= round(top_y) - 1 or dx in (w_span // 3, (2 * w_span) // 3)
            col = (
                wing_r_pal.hi
                if is_bone
                else (wing_r_pal.dark if wy <= round(bot_y) else wing_r_pal.mid)
            )
            wing_r.put(wx, wy, wz, col)
            if is_bone or t < 0.5:
                wing_r.put(wx, wy, wz - 1, wing_r_pal.dark)
    rig.add_mirrored_pair("Wing", wing_r)
    return rig


# ============================================================================
# 2. Corruption Biome Classics (7)
# ============================================================================


def _build_eater_or_corruptor(name: str) -> CharacterRig:
    """NPC 6 EaterofSouls & NPC 94 Corruptor: Floating chitinous Corruption horrors!"""
    rig = CharacterRig(name)
    body = rig.add_part("Body", (0.0, 12.0, 0.0))
    is_big = name == "Corruptor"
    shell = CORRUPT_PURP
    slime = CORRUPT_GREEN
    cy = 12.0
    rx = 7.2 if is_big else 5.8
    ry = 6.4 if is_big else 5.4
    rz = 9.5 if is_big else 7.8

    # Oval armored Corruption carapace pointing forward (+Z)
    body.ellipsoid(
        0.0,
        cy,
        0.0,
        rx,
        ry,
        rz,
        lambda x, y, z: (
            shell.hi
            if y >= cy + ry * 0.45
            else (shell.dark if y <= cy - ry * 0.45 else shell.mid)
        ),
    )
    # Ribbed armor plates + glowing lime Corruption pustules across back/sides!
    for pz in range(-round(rz) + 2, round(rz) - 2, 3):
        body.ellipsoid(0.0, cy + ry * 0.55, float(pz), rx * 0.88, 1.4, 1.1, shell.light)
    pustules = [(-4, 4, 2), (4, 4, 2), (0, 5, -2), (-5, 2, -3), (5, 2, -3)]
    if is_big:
        pustules += [(0, 6, 3), (-6, 1, 1), (6, 1, 1)]
    for px, py_off, pz in pustules:
        body.ellipsoid(
            float(px), cy + py_off, float(pz), 1.6, 1.4, 1.6, slime.hi, bright=True
        )

    # 3 iconic piercing yellow-green eyes on front brow!
    ez = round(rz)
    for ex, ey in [(-3, 2), (0, 3), (3, 2)]:
        body.box(
            ex - 1,
            ex,
            round(cy + ey),
            round(cy + ey + 1),
            ez - 1,
            ez,
            "d9ff48",
            bright=True,
        )
        body.put(ex, round(cy + ey), ez + 1, "1c260a")

    # Twin curved bone pincer mandibles jutting forward!
    for s in (-1, 1):
        body.tube(
            [
                (s * (rx * 0.65), cy - 1.5, rz * 0.6, 1.8),
                (s * (rx * 0.92), cy - 2.0, rz + 3.5, 1.5),
                (s * (rx * 0.45), cy - 2.2, rz + 7.2, 0.9),
            ],
            lambda x, y, z, t: BONE_WHITE.hi if t > 0.55 else BONE_WHITE.mid,
        )
        # Outer chitinous side spikes/feelers
        body.tube(
            [
                (s * rx, cy, -1.0, 1.2),
                (s * (rx + 4.5), cy - 1.0, -5.5, 0.8),
            ],
            slime.mid,
        )
    # Trailing spiky green tail fins behind (-Z)
    for sx, scale in [(-3.0, 0.85), (0.0, 1.15), (3.0, 0.85)]:
        tlen = (11.0 if is_big else 8.5) * scale
        body.tube(
            [
                (sx, cy, -rz * 0.8, 1.5 if sx == 0 else 1.1),
                (sx * 1.1, cy + (1.0 if sx == 0 else -1.5), -rz - tlen, 0.55),
            ],
            slime.light if sx == 0 else slime.mid,
        )
    return rig


def _build_clinger() -> CharacterRig:
    """NPC 101 Clinger: Snapping Cursed-Flame Corruption plant head with giant bone jaws!"""
    rig = CharacterRig("Clinger")
    body = rig.add_part("Body", (0.0, 11.0, 0.0))
    cy = 11.0
    # Purplish-brown bulbous head base + trailing vine stem
    body.ellipsoid(0.0, cy, -2.0, 7.2, 6.8, 6.8, CORRUPT_PURP.mid)
    body.tube([(0.0, cy, -8.0, 2.2), (0.0, cy - 1.0, -15.0, 1.8)], CORRUPT_GREEN.dark)
    # Glowing Cursed Flame interior eye/core inside open maw!
    body.ellipsoid(0.0, cy, 4.0, 3.6, 3.6, 3.0, "9eff2e", bright=True)
    body.box(-1, 1, round(cy - 1), round(cy + 1), 6, 7, "1a240a")
    # Enormous upper & lower curved bone-horned snapping jaws!
    for sy in (-1, 1):
        for sx in (-1, 1):
            body.tube(
                [
                    (sx * 4.2, cy + sy * 4.5, 2.0, 2.4),
                    (sx * 3.8, cy + sy * 6.8, 8.0, 2.0),
                    (sx * 2.2, cy + sy * 4.2, 13.0, 1.3),
                ],
                BONE_WHITE.mid,
            )
            # Razor bone teeth lining inside of jaws
            body.put(round(sx * 3.2), round(cy + sy * 4.8), 8, BONE_WHITE.hi)
            body.put(round(sx * 2.6), round(cy + sy * 3.8), 11, BONE_WHITE.hi)
    return rig


def _build_floating_weapon(name: str) -> CharacterRig:
    """NPC 83 CursedHammer, NPC 179 CrimsonAxe, NPC 84 EnchantedSword: Haunted glowing weapons!"""
    rig = CharacterRig(name)
    body = rig.add_part("Body", (0.0, 16.0, 0.0))
    steel = Ramp.from_hex("7a8296", "343845", "aeb8cc", "e8f0ff")

    if name == "CursedHammer":
        aura = CORRUPT_BRIGHT
        iron = Ramp.from_hex("4e5466", "222530", "7a829c", "b0b8d1")
        # Ornate dark-iron flanged Cursed War Hammer wrapped in electric violet cursed aura!
        body.box(-2, 2, 2, 24, -2, 2, iron.dark)
        body.box(-1, 1, 3, 23, -2, 2, iron.mid)
        body.box(-5, 5, 22, 28, -3, 3, iron.mid)
        for s in (-1, 1):
            body.box(s * 6, s * 10, 20, 30, -4, 4, iron.light, cut_xz=1)
            body.box(s * 10, s * 11, 21, 29, -3, 3, iron.hi)
        body.box(-2, 2, 29, 32, -2, 2, iron.light)
        for py in range(1, 33):
            w = 12 if 20 <= py <= 30 else 3
            body.put(-w, py, 0, aura.hi, bright=True)
            body.put(w, py, 0, aura.hi, bright=True)
        for px in range(-11, 12):
            if abs(px) >= 6:
                body.put(px, 31, 0, aura.hi, bright=True)
                body.put(px, 19, 0, aura.hi, bright=True)
            elif abs(px) >= 3:
                body.put(px, 29, 0, aura.mid, bright=True)
                body.put(px, 21, 0, aura.mid, bright=True)
        body.box(-1, 1, 9, 13, 2, 3, "ff2858", bright=True)
        body.box(-2, 2, 24, 26, 3, 4, aura.hi, bright=True)
    elif name == "CrimsonAxe":
        aura = Ramp.from_hex("c91820", "63060a", "ff3838", "ff8078")
        dark_iron = Ramp.from_hex("3d3840", "1a171c", "635b69", "918799")
        body.box(-2, 2, 2, 27, -2, 2, dark_iron.mid)
        for s in (-1, 1):
            for dx in range(3, 12):
                h_half = 4 + (dx - 3) // 2
                for py in range(22 - h_half, 23 + h_half):
                    if dx >= 9 and py in (21, 22):
                        continue
                    is_edge = (
                        dx >= 10
                        or py in (22 - h_half, 22 + h_half)
                        or (dx == 8 and py in (21, 22))
                    )
                    body.put(
                        s * dx,
                        py,
                        0,
                        aura.hi if is_edge else dark_iron.light,
                        bright=is_edge,
                    )
                    if not is_edge:
                        body.put(s * dx, py, 1, dark_iron.mid)
                        body.put(s * dx, py, -1, dark_iron.dark)
        for py in range(2, 29):
            body.put(-3, py, 0, aura.mid, bright=True)
            body.put(3, py, 0, aura.mid, bright=True)
        body.box(-1, 1, 28, 31, -1, 1, aura.hi, bright=True)
    else:  # EnchantedSword
        aura = Ramp.from_hex("2894e0", "104c8a", "5cc8ff", "a8e8ff")
        gold = Ramp.from_hex("d9a820", "755208", "ffd84d", "fff5a6")
        body.box(-2, 2, 2, 5, -2, 2, gold.mid)
        body.box(-1, 1, 5, 9, -1, 1, "5c361c")
        body.box(-7, 7, 9, 11, -2, 2, gold.hi)
        body.box(-1, 1, 9, 11, 2, 3, "ff2838", bright=True)
        for py in range(12, 33):
            hw = 3 if py < 26 else max(1, 3 - (py - 25) // 2)
            for px in range(-hw, hw + 1):
                is_gold_mid = (px == 0 and py % 3 != 0 and py < 28) or (
                    abs(px) == 1 and py in (14, 17, 20, 23)
                )
                body.put(px, py, 0, gold.hi if is_gold_mid else steel.hi)
                body.put(px, py, 1, gold.mid if is_gold_mid else steel.light)
                body.put(px, py, -1, gold.mid if is_gold_mid else steel.mid)
            for az in (-1, 0, 1):
                body.put(-(hw + 1), py, az, aura.hi, bright=True)
                body.put(hw + 1, py, az, aura.hi, bright=True)
        body.box(-1, 1, 33, 35, -1, 1, aura.hi, bright=True)
        for px in range(-8, 9):
            body.put(px, 8, 0, aura.mid, bright=True)
            body.put(px, 12, 0, aura.mid, bright=True)
    return rig


def _build_corrupt_critter_enemy(name: str) -> CharacterRig:
    """NPC 47 CorruptBunny, NPC 57 CorruptGoldfish, NPC 168 CorruptPenguin."""
    rig = CharacterRig(name)
    body = rig.add_part("Body", (0.0, 0.0, 0.0))
    purp = CORRUPT_BRIGHT

    if name == "CorruptBunny":
        # Spiky angry purple bunny with glowing red eyes & jagged white fangs!
        body.ellipsoid(0.0, 5.5, -1.0, 5.2, 4.5, 6.2, purp.mid)
        body.ellipsoid(0.0, 8.8, 4.5, 4.2, 4.0, 4.2, purp.light)
        # Tall pointed rabbit ears + spiky back fur
        for s in (-1, 1):
            body.tube([(s * 2.2, 12.0, 3.8, 1.4), (s * 2.6, 18.0, 2.2, 1.0)], purp.hi)
            body.box(s * 2, s * 3, 9, 10, 8, 9, "ff2424", bright=True)
            body.box(s * 3 - 1, s * 3 + 1, 0, 2, -4, 3, purp.dark)
        for pz in (-5, -2, 1):
            body.put(0, 10, pz, purp.hi)
        body.box(-2, 2, 6, 7, 8, 9, "1c0a24")
        for sx in (-2, 0, 2):
            body.put(sx, 7, 9, "ffffff")
        body.ellipsoid(0.0, 5.5, -7.5, 2.2, 2.2, 2.2, purp.hi)  # puff tail
    elif name == "CorruptGoldfish":
        # Spiky angry purple piranha-goldfish!
        body.ellipsoid(0.0, 7.0, 0.0, 4.2, 5.0, 7.2, purp.mid)
        # Spiky dorsal & belly fins + forked tail fin
        for pz in (-4, -1, 2):
            body.box(0, 0, 11, 14, pz, pz + 1, purp.hi)
        body.box(0, 0, 3, 11, -11, -7, purp.light)
        for s in (-1, 1):
            body.box(s * 4, s * 6, 5, 7, -1, 2, purp.light)
            body.box(s * 3, s * 4, 8, 9, 4, 5, "ff2424", bright=True)
        body.box(-2, 2, 4, 6, 7, 8, "1c0a24")
        for sx in (-2, 0, 2):
            body.put(sx, 6, 8, "ffffff")
    else:  # CorruptPenguin
        dark_ind = Ramp.from_hex("282047", "100c21", "46387a", "6e5ab5")
        belly = Ramp.from_hex("dcd8e8", "8f8aa3", "f2f0fa", "ffffff")
        # Upright snarling corrupted penguin!
        body.ellipsoid(0.0, 10.0, 0.0, 5.2, 9.2, 4.8, dark_ind.mid)
        body.ellipsoid(0.0, 9.2, 2.6, 3.6, 7.6, 2.8, belly.light)
        body.ellipsoid(0.0, 20.5, 0.5, 4.6, 4.4, 4.4, dark_ind.mid)
        # Flippers & webbed feet
        for s in (-1, 1):
            body.box(s * 5, s * 6, 6, 15, -2, 2, dark_ind.dark)
            body.box(s * 2 - 1, s * 2 + 1, 0, 1, 0, 4, "732424")
            body.box(s * 2, s * 3, 21, 22, 4, 5, "ff2424", bright=True)
        # Jagged crimson corrupted beak with white teeth
        body.box(-2, 2, 18, 20, 4, 8, "a81c24")
        for sx in (-1, 1):
            body.put(sx, 19, 8, "ffffff")
    return rig


# ============================================================================
# 3. Crimson Biome Classics (10)
# ============================================================================


def _build_crimera() -> CharacterRig:
    """NPC 173 Crimera: Floating segmented Crimson flesh-flyer with twin pincers & spiky tail!"""
    rig = CharacterRig("Crimera")
    body = rig.add_part("Body", (0.0, 12.0, 0.0))
    cy = 12.0
    # Segmented crimson oval body tapering back into barbed fleshy tail
    body.ellipsoid(0.0, cy, 1.5, 6.2, 5.0, 7.6, CRIMSON_FLESH.mid)
    body.ellipsoid(0.0, cy + 0.5, -5.5, 4.4, 3.8, 5.0, CRIMSON_DARK.mid)
    body.tube(
        [(0.0, cy + 0.5, -9.5, 2.4), (0.0, cy + 1.5, -18.5, 0.7)], CRIMSON_FLESH.dark
    )
    # Ribbed fleshy lateral fins/legs along body
    for pz in (-5, -1, 3):
        for s in (-1, 1):
            body.tube(
                [
                    (s * 5.0, cy, float(pz), 1.2),
                    (s * 9.0, cy - 1.5, float(pz - 2), 0.7),
                ],
                CRIMSON_FLESH.light,
            )
    # Twin curved dark-crimson pincer mandibles in front
    for s in (-1, 1):
        body.tube(
            [
                (s * 3.8, cy - 1.0, 7.0, 1.7),
                (s * 5.4, cy - 1.5, 11.5, 1.3),
                (s * 2.5, cy - 1.5, 14.5, 0.8),
            ],
            CRIMSON_DARK.dark,
        )
        # Multiple eerie yellow-white eyes
        body.box(
            s * 2, s * 3, round(cy + 1.5), round(cy + 2.5), 8, 9, "fff49e", bright=True
        )
    body.put(0, round(cy + 3.0), 8, "fff49e", bright=True)
    return rig


def _build_blood_crawler(wall: bool) -> CharacterRig:
    """NPC 239 BloodCrawler (ground) & NPC 240 BloodCrawlerWall (splayed 8-leg wall pose)."""
    rig = CharacterRig("BloodCrawlerWall" if wall else "BloodCrawler")
    body = rig.add_part("Body", (0.0, 0.0, 0.0))
    spot = Ramp.from_hex("e6c8b8", "967262", "fae8dc", "ffffff")
    if wall:
        # Top-down splayed Crimson spider standing vertically/proud for wall-climbing silhouette!
        cy = 13.0
        body.ellipsoid(
            0.0, cy + 4.5, 0.0, 5.2, 6.2, 4.6, spot.light
        )  # plump pale-veined abdomen
        for sx, sy in [(-2, 6), (2, 4), (0, 8)]:
            body.ellipsoid(float(sx), cy + sy, 3.8, 1.8, 1.6, 1.4, CRIMSON_FLESH.mid)
        body.ellipsoid(
            0.0, cy - 3.5, 0.5, 4.0, 3.8, 3.6, CRIMSON_DARK.mid
        )  # cephalothorax
        for sx in (-2, 0, 2):
            body.put(sx, round(cy - 6.5), 3, "ff2828", bright=True)
        # 8 splayed jointed spider legs!
        for s in (-1, 1):
            for idx_l, (ly, ty) in enumerate(
                [
                    (cy - 5, cy - 12),
                    (cy - 3, cy - 6),
                    (cy - 1, cy + 2),
                    (cy + 1, cy + 10),
                ]
            ):
                body.tube(
                    [
                        (s * 3.5, ly, 0.5, 1.15),
                        (s * 10.5, (ly + ty) * 0.5, 2.5, 0.95),
                        (s * 14.5, ty, -0.5, 0.7),
                    ],
                    CRIMSON_FLESH.mid if idx_l % 2 == 0 else CRIMSON_DARK.mid,
                )
    else:
        # Ground-crawling hunched Blood Crawler with raised fleshy pale-spotted abdomen!
        body.ellipsoid(0.0, 8.5, -5.5, 6.2, 5.4, 6.8, spot.light)
        body.ellipsoid(0.0, 11.2, -5.5, 4.6, 3.2, 5.2, CRIMSON_FLESH.mid)
        body.ellipsoid(0.0, 6.8, 3.5, 4.4, 3.8, 4.4, CRIMSON_DARK.mid)
        for sx in (-2, 0, 2):
            body.put(sx, 7, 8, "ff2828", bright=True)
        # Fangs
        for s in (-1, 1):
            body.tube(
                [(s * 1.8, 5.5, 7.5, 0.9), (s * 1.4, 3.2, 9.8, 0.65)], BONE_WHITE.hi
            )
        # 8 arched crawling spider legs
        for s in (-1, 1):
            for pz, tz in [(4.5, 8.5), (2.0, 3.5), (-0.5, -2.0), (-3.0, -7.5)]:
                body.tube(
                    [
                        (s * 4.0, 6.5, pz, 1.15),
                        (s * 10.0, 10.5, (pz + tz) * 0.5, 0.95),
                        (s * 13.0, 0.8, tz, 0.75),
                    ],
                    CRIMSON_DARK.mid,
                )
    return rig


def _build_herpling() -> CharacterRig:
    """NPC 174 Herpling: Low-slung bloody Crimson hopping horror with protruding eye-dome & spines!"""
    rig = CharacterRig("Herpling")
    body = rig.add_part("Body", (0.0, 0.0, 0.0))
    # Elongated crouched fleshy crimson slug/frog body
    body.ellipsoid(0.0, 5.5, 0.0, 6.4, 4.6, 10.5, CRIMSON_FLESH.mid)
    body.ellipsoid(0.0, 3.8, 0.5, 5.4, 2.8, 9.5, CRIMSON_FLESH.hi)
    # Iconic bulbous raised crimson eye-stalk dome near front!
    body.ellipsoid(0.0, 11.5, 3.8, 3.8, 3.8, 3.8, CRIMSON_FLESH.light)
    body.ellipsoid(0.0, 11.5, 6.4, 2.2, 2.2, 1.6, "f5d2c8")
    body.put(0, 11, 8, "24080a")
    # Spiny fleshy dorsal fins along back
    for pz in (-2, -6, -9):
        body.tube(
            [(0.0, 9.0, float(pz), 1.6), (0.0, 13.0, float(pz - 2), 0.7)],
            CRIMSON_DARK.mid,
        )
    # Wide toothy crimson jaws at front
    body.box(-4, 4, 3, 5, 9, 11, "26080a")
    for sx in (-3, -1, 1, 3):
        body.put(sx, 5, 11, BONE_WHITE.hi)
    # Muscular crouched haunches
    for s in (-1, 1):
        body.box(s * 5 - 1, s * 5 + 2, 0, 4, -8, -3, CRIMSON_DARK.mid)
        body.box(s * 4 - 1, s * 4 + 1, 0, 3, 4, 8, CRIMSON_DARK.mid)
    return rig


def _build_floaty_gross() -> CharacterRig:
    """NPC 182 FloatyGross: Floating ghostly pinkish-flesh torso with glowing orange wisp tail!"""
    rig = CharacterRig("FloatyGross")
    body = rig.add_part("Body", (0.0, 12.0, 0.0))
    flesh = Ramp.from_hex("d97e74", "783230", "f5aba0", "ffdbd4")
    # Glowing wispy ghostly orange-pink lower tail
    for py in range(1, 13):
        u = py / 12.0
        r = 1.5 + 5.0 * (u**0.75)
        body.rounded_layer(
            py,
            r,
            r,
            r * 0.85,
            "ff9e52" if py <= 5 else flesh.light,
            bright=py <= 6,
            power=2.0,
        )
    # Spectral muscular torso & outstretched haunting arms
    body.ellipsoid(0.0, 16.5, 0.0, 5.4, 5.8, 4.0, flesh.mid)
    for s in (-1, 1):
        body.tube(
            [
                (s * 5.0, 19.0, 0.5, 1.6),
                (s * 7.5, 16.5, 4.5, 1.4),
                (s * 5.2, 16.0, 7.5, 1.1),
            ],
            flesh.light,
        )
    # Hollow-eyed spectral skull-flesh head
    body.ellipsoid(0.0, 25.0, 0.5, 4.8, 5.0, 4.6, flesh.mid)
    for s in (-1, 1):
        body.box(s * 2, s * 3, 25, 26, 4, 5, "381214")
    body.box(-1, 1, 22, 23, 4, 5, "381214")
    return rig


def _build_ichor_sticker() -> CharacterRig:
    """NPC 268 IchorSticker: Crimson floating squid with golden ichor sac & 6 wriggling tentacles!"""
    rig = CharacterRig("IchorSticker")
    body = rig.add_part("Body", (0.0, 14.0, 0.0))
    # Pointed translucent fleshy bell filled with glowing golden Ichor!
    for py in range(13, 30):
        u = (py - 13) / 16.0
        r = 7.4 * math.sin(u * math.pi * 0.85 + 0.25)
        if r >= 1.5:
            is_sac = 16 <= py <= 26
            body.rounded_layer(
                py,
                r,
                r,
                r,
                lambda x, y, z, sac=is_sac: (
                    ICHOR_GOLD.hi
                    if sac and (abs(x) <= 4 and z >= 2)
                    else (CRIMSON_FLESH.hi if y >= 26 else CRIMSON_FLESH.mid)
                ),
                bright=is_sac and py >= 19,
                power=2.2,
            )
    # Grotesque fleshy central mouth & glowing yellow eyes below sac
    body.ellipsoid(0.0, 13.0, 3.8, 3.8, 3.2, 3.2, CRIMSON_FLESH.light)
    body.box(-2, 2, 11, 13, 6, 7, "2b080a")
    for s in (-1, 1):
        body.put(s * 2, 14, 7, ICHOR_GOLD.hi, bright=True)
    # 6 curved crimson squid tentacles hanging beneath!
    for ang_deg in range(0, 360, 60):
        a = math.radians(ang_deg)
        cx, cz = math.cos(a) * 4.5, math.sin(a) * 4.5
        body.tube(
            [
                (cx, 12.0, cz, 1.3),
                (cx * 1.45, 7.0, cz * 1.45, 1.05),
                (cx * 1.25, 2.0, cz * 1.25, 0.7),
            ],
            CRIMSON_DARK.mid if ang_deg % 120 == 0 else CRIMSON_FLESH.mid,
        )
    return rig


def _build_blood_feeder_or_jelly(name: str) -> CharacterRig:
    """NPC 241 BloodFeeder (Crimson piranha) & NPC 242 BloodJelly (Crimson veined jellyfish)."""
    rig = CharacterRig(name)
    body = rig.add_part("Body", (0.0, 10.0, 0.0))
    if name == "BloodFeeder":
        body.ellipsoid(0.0, 8.0, 0.0, 4.6, 5.4, 8.0, CRIMSON_FLESH.mid)
        body.box(0, 0, 12, 15, -3, 2, CRIMSON_DARK.mid)  # jagged dorsal
        body.box(0, 0, 3, 12, -12, -7, CRIMSON_FLESH.light)  # tail
        for s in (-1, 1):
            body.box(s * 4, s * 6, 5, 8, -1, 2, CRIMSON_FLESH.light)
            body.box(s * 3, s * 4, 9, 10, 4, 5, "ffeb5c", bright=True)
        # Huge underbite jaw with jagged teeth
        body.box(-3, 3, 4, 7, 7, 10, "26080a")
        for sx in (-2, 0, 2):
            body.put(sx, 7, 10, BONE_WHITE.hi)
            body.put(sx, 4, 10, BONE_WHITE.hi)
    else:  # BloodJelly
        vein = Ramp.from_hex("e0a69c", "8c4a44", "f5c9c2", "ffebe8")
        # Domed crimson-veined jellyfish bell with delicate radial veins
        for py in range(11, 22):
            u = (py - 11) / 10.5
            r = 7.4 * math.sqrt(max(0.0, 1.0 - (u * 0.92) ** 2))
            if r >= 1.5:
                body.rounded_layer(
                    py,
                    r,
                    r,
                    r,
                    lambda x, y, z: (
                        vein.light
                        if (
                            (x == 0 or z == 0 or abs(x) == abs(z))
                            and y >= 14
                            and y % 2 == 0
                        )
                        else (CRIMSON_FLESH.light if y >= 18 else CRIMSON_FLESH.mid)
                    ),
                    power=2.2,
                )
        # 6 glowing crimson-orange dangling jellyfish tentacles
        for ang_deg in range(0, 360, 60):
            a = math.radians(ang_deg)
            cx, cz = math.cos(a) * 4.2, math.sin(a) * 4.2
            body.tube(
                [
                    (cx, 11.0, cz, 1.15),
                    (cx * 0.85, 6.0, cz * 0.85, 0.9),
                    (cx * 1.05, 1.5, cz * 1.05, 0.65),
                ],
                "ff7e42" if ang_deg % 120 == 0 else CRIMSON_FLESH.light,
                bright=ang_deg % 120 == 0,
            )
    return rig


# ============================================================================
# 4. Hallow Classics (Pixie & Unicorn; ChaosElemental in humanoid, EnchantedSword above)
# ============================================================================


def _build_pixie() -> CharacterRig:
    """NPC 75 Pixie: Radiant warm golden-amber sun-orb with shimmering sky-blue fairy WingL/WingR!"""
    rig = CharacterRig("Pixie")
    body = rig.add_part("Body", (0.0, 10.0, 0.0))
    gold = Ramp.from_hex("eb9b14", "a65208", "ffd22e", "fff08a")
    wing_c = Ramp.from_hex("6eb8e8", "346fa3", "a8dfff", "e3f7ff")

    # Warm rich amber-gold orb outer shell + bright sun-yellow heart (never washed-out white!)
    body.ellipsoid(
        0.0,
        10.0,
        0.0,
        5.8,
        5.8,
        5.8,
        lambda x, y, z: (
            gold.mid
            if (x * x + (y - 10) ** 2 + z * z) > 20
            else (gold.light if (x * x + (y - 10) ** 2 + z * z) > 10 else gold.hi)
        ),
    )
    body.box(-2, 2, 9, 11, 5, 6, "fff59e", bright=True)
    body.box(-1, 1, 8, 12, 5, 6, "ffffff", bright=True)
    # Shimmering translucent fairy WingR + mirrored WingL!
    wing_r = VoxelPart("WingR", (4.5, 11.0, -1.0))
    for dx in range(13):
        t = dx / 12.0
        wx = 5 + dx
        top_y = 11.5 + 7.5 * math.sin(t * math.pi * 0.78)
        bot_y = 8.5 + 3.0 * t
        wz = -1 - round(t * 4.0)
        for wy in range(round(bot_y), round(top_y) + 1):
            col = wing_c.hi if wy >= round(top_y) - 1 else wing_c.mid
            wing_r.put(wx, wy, wz, col)
    for dx in range(8):
        t = dx / 7.0
        wing_r.box(
            5 + dx,
            5 + dx,
            round(6.0 - t * 1.5),
            round(8.5 - t * 1.0),
            -2 - round(t * 2),
            -2 - round(t * 2),
            wing_c.light,
        )
    rig.add_mirrored_pair("Wing", wing_r)
    return rig


def _build_unicorn() -> CharacterRig:
    """NPC 86 Unicorn: Majestic white Hallow steed with neon-pink/cyan mane & golden spiral horn!"""
    rig = CharacterRig("Unicorn")
    body = rig.add_part("Body", (0.0, 0.0, 0.0))
    coat = Ramp.from_hex("e3e6f2", "8b92ad", "f7f9ff", "ffffff")
    mane = Ramp.from_hex("f24ca8", "9e1b64", "ff8ad0", "ffcce8")
    hoof = Ramp.from_hex("5c688a", "2a3147", "8696bd", "b8c7eb")
    horn = Ramp.from_hex("ffd038", "a6780c", "fff080", "ffffff")

    # Muscular equine barrel torso
    body.ellipsoid(0.0, 14.5, 0.0, 6.2, 5.4, 11.5, coat.light)
    body.ellipsoid(0.0, 15.8, 0.0, 5.2, 4.2, 10.5, coat.hi)
    # 4 noble galloping horse legs + hooves!
    for sx in (-1, 1):
        for fz, tilt in [(7.5, 2.5), (-7.5, -2.0)]:
            body.tube(
                [
                    (sx * 3.8, 12.5, fz, 2.0),
                    (sx * 3.8, 6.5, fz + tilt * 0.6, 1.55),
                    (sx * 3.8, 1.5, fz + tilt, 1.35),
                ],
                coat.mid,
            )
            body.box(
                sx * 4 - 1,
                sx * 4 + 1,
                0,
                2,
                round(fz + tilt) - 1,
                round(fz + tilt) + 2,
                hoof.mid,
            )
    # Arched equine neck + sculpted horse head & snout!
    body.tube([(0.0, 16.5, 8.0, 4.2), (0.0, 24.0, 12.2, 3.4)], coat.light)
    body.ellipsoid(0.0, 25.5, 13.8, 3.6, 3.5, 4.5, coat.hi)
    body.tube([(0.0, 24.5, 16.0, 2.7), (0.0, 22.8, 20.5, 2.0)], coat.light)
    # Ears & bright azure eyes
    for s in (-1, 1):
        body.tube([(s * 2.4, 28.0, 13.2, 1.2), (s * 2.8, 31.2, 12.5, 0.65)], coat.hi)
        body.put(s * 3, 26, 16, "2896ff", bright=True)
    # Gleaming golden spiral unicorn horn jutting up-forward!
    body.tube(
        [(0.0, 27.5, 16.5, 1.4), (0.0, 31.5, 20.0, 1.0), (0.0, 35.2, 23.0, 0.55)],
        lambda x, y, z, t: horn.hi if t > 0.45 else horn.mid,
        bright=True,
    )
    # Lush flowing neon-pink & cyan-accented Hallow mane + sweeping tail!
    for i in range(9):
        t = i / 8.0
        my = 18.0 + t * 10.5
        mz = 6.5 + t * 5.2
        col = "6ee0ff" if i in (2, 6) else (mane.hi if i % 2 == 0 else mane.mid)
        body.box(-2, 2, round(my), round(my + 2), round(mz - 2), round(mz + 1), col)
    body.tube(
        [
            (0.0, 16.5, -10.5, 2.4),
            (0.0, 12.5, -15.5, 2.8),
            (0.0, 6.5, -17.5, 2.2),
            (0.0, 3.0, -19.0, 1.3),
        ],
        lambda x, y, z, t: (
            "6ee0ff" if 0.35 < t < 0.55 else (mane.hi if t > 0.6 else mane.mid)
        ),
    )
    return rig


# ============================================================================
# 5. Classic Spirits, Wraiths, Reaper, Poltergeist & 8 Articulated Humanoids
# ============================================================================


def _build_floating_spirit(name: str) -> CharacterRig:
    """NPC 82 Wraith, NPC 253 Reaper (with Scythe), NPC 316 Ghost, NPC 330 Poltergeist."""
    rig = CharacterRig(name)
    body = rig.add_part("Body", (0.0, 0.0, 0.0))

    if name in ("Wraith", "Reaper"):
        robe = SHADOW_BLK
        is_reaper = name == "Reaper"
        # Billowing tattered shadowy shroud tapering to wispy tendrils at bottom
        for py in range(4, 24):
            u = (py - 4) / 20.0
            r = 3.2 + 3.8 * math.sin(u * math.pi * 0.65 + 0.35)
            body.rounded_layer(
                py, r, r, r * 0.9, robe.mid if py > 8 else robe.dark, power=2.2
            )
        for sx, sz in [(-4, 0), (4, 0), (0, -4), (-2, 3), (2, 3)]:
            body.box(sx, sx, 1, 5, sz, sz, robe.dark)
        # Shadowy hood + hollow dark void + piercing glowing eyes!
        for py in range(23, 35):
            u = (py - 23) / 11.5
            r = 6.2 * math.sqrt(max(0.0, 1.0 - (u * 0.88) ** 2))
            if r >= 1.5:
                body.rounded_layer(
                    py, r, r, r, robe.light if py >= 32 else robe.mid, power=2.2
                )
        body.box(-3, 3, 25, 30, 4, 6, "08070c")
        eye_col = "c838ff" if is_reaper else "ff2424"
        for s in (-1, 1):
            body.box(s * 2, s * 2, 27, 28, 6, 6, eye_col, bright=True)
            # Spectral outstretched sleeves
            body.tube([(s * 5.0, 21.0, 0.5, 1.7), (s * 7.0, 18.0, 5.5, 1.3)], robe.mid)
        if is_reaper:
            # Huge iconic curved Grim Reaper Scythe!
            blade = Ramp.from_hex("6b7868", "2b332a", "9eb39a", "d9edcf")
            body.tube([(7.5, 6.0, 4.0, 0.85), (7.5, 36.0, 6.0, 0.9)], "2a2830")
            # Long sweeping curved scythe blade arching across top!
            body.tube(
                [
                    (7.5, 35.0, 6.0, 1.6),
                    (2.5, 37.5, 7.5, 1.5),
                    (-5.5, 36.5, 9.0, 1.3),
                    (-11.5, 32.5, 10.0, 0.85),
                ],
                lambda x, y, z, t: blade.hi if t > 0.45 else blade.mid,
            )
    elif name == "Ghost":
        sheet = Ramp.from_hex("d9dfe8", "7a8496", "f0f4fa", "ffffff")
        # Classic billowing white Halloween sheet-ghost!
        for py in range(4, 30):
            u = (py - 4) / 26.0
            r = 6.8 * math.sqrt(max(0.0, 1.0 - ((max(0.0, u - 0.65)) / 0.38) ** 2))
            r *= 0.92 + 0.14 * math.sin(py * 0.4)
            if r >= 1.5:
                body.rounded_layer(
                    py, r, r, r, sheet.hi if py >= 24 else sheet.light, power=2.2
                )
        for sx, sz in [(-5, 2), (5, 2), (-3, -4), (3, -4), (0, 5)]:
            body.box(sx - 1, sx, 1, 5, sz, sz + 1, sheet.mid)
        # Waving ghostly sheet arms
        for s in (-1, 1):
            body.tube([(s * 5.5, 19.0, 1.0, 2.0), (s * 9.5, 22.0, 4.0, 1.6)], sheet.hi)
        # Iconic gaping black wailing eyes & "O" mouth!
        for s in (-1, 1):
            body.box(s * 2, s * 3, 21, 24, 6, 7, "14161c")
        body.box(-2, 2, 15, 19, 6, 7, "14161c")
    else:  # Poltergeist
        wisp = Ramp.from_hex("c7d0de", "636d7d", "e8eef7", "ffffff")
        wood = Ramp.from_hex("80522b", "402612", "ab7240", "d49862")
        # Floating howling spectral skull-wisp
        body.ellipsoid(0.0, 18.0, 0.0, 6.2, 7.2, 5.8, wisp.light)
        for sx in (-4, -2, 0, 2, 4):
            body.tube(
                [
                    (float(sx), 24.0, -1.0, 1.2),
                    (float(sx) * 1.1, 29.0 + (2 if sx == 0 else 0), -2.5, 0.7),
                ],
                wisp.hi,
            )
        for s in (-1, 1):
            body.box(s * 2, s * 3, 19, 21, 5, 6, "14161c")
        body.box(-2, 2, 13, 16, 5, 6, "14161c")
        # Haunted orbiting furniture debris (4-legged wooden chair + blue ceramic vase + flying plank!)
        body.box(8, 13, 11, 12, -3, 2, wood.mid)  # chair seat
        for cx_l in (8, 13):
            for cz_l in (-3, 2):
                body.box(cx_l, cx_l, 5, 11, cz_l, cz_l, wood.dark)  # 4 legs
        for cz_b in (-3, 2):
            body.box(13, 13, 12, 21, cz_b, cz_b, wood.light)  # backrest posts
        body.box(13, 13, 16, 17, -2, 1, wood.light)  # mid slat
        body.box(13, 13, 20, 21, -2, 1, wood.light)  # top rail
        body.ellipsoid(-9.5, 23.0, 2.0, 2.8, 3.4, 2.8, "3c6ec4")  # haunted blue vase
        body.box(-11, -8, 26, 27, 1, 3, "a8c8ff")
        body.tube(
            [(-9.0, 7.0, -2.0, 1.2), (-5.0, 12.0, 5.0, 1.0)], wood.dark
        )  # flying plank
    return rig


def _build_humanoid_d5(name: str) -> CharacterRig:
    """Build the 8 articulated humanoid Batch D5 enemies (ArmL/ArmR/LegL/LegR)."""
    rig = CharacterRig(name)
    head_y = STD_HEAD_Y
    torso_bot = STD_TORSO_BOT
    torso_top = STD_TORSO_TOP
    leg_top = STD_LEG_TOP
    arm_hand_y = 14
    arm_sh_y = 24
    arm_x_in = 6
    head_pivot = (0.0, float(head_y), 0.0)

    face = rig.add_part("Head", head_pivot)
    tunic = rig.add_part("Torso", (0.0, float(torso_bot), 0.0))

    skin = BONE_WHITE
    shirt = DARK_BOOTS
    pants = DARK_BOOTS
    boot = DARK_BOOTS
    sleeve_end = 17

    if name == "DemonTaxCollector":
        # Tortured Soul: Black top hat, bloody pale skin, wild gray hair, torn burgundy coat!
        skin = Ramp.from_hex("c78b88", "6b3838", "e6b2ae", "ffd6d4")
        coat = Ramp.from_hex("6b222a", "300c12", "963842", "bf5c66")
        hat_r = Ramp.from_hex("28262e", "111014", "45424f", "666175")
        shirt = coat
        pants = hat_r
        boot = hat_r
        build_humanoid_head(face, head_y, skin, "ff2424")
        # Wild white hair tufts & dark beard
        for s in (-1, 1):
            face.box(s * 6, s * 7, head_y + 2, head_y + 7, -4, 3, "c7ccd4")
        hat = rig.add_part("Hat", head_pivot)
        build_hat(hat, head_y, hat_r, kind="tophat", band_hex="9e242c")
        build_torso(
            tunic,
            torso_bot,
            torso_top,
            Ramp.from_hex("47424a", "201d24", "6b6470", "8e8794"),
            coat=coat,
            belt=hat_r,
            buckle="d9b438",
        )

    elif name == "FaceMonster":
        # Iconic horrifying Crimson Face Monster: bulbous raw brain top + HUGE gaping vertical toothy mouth!
        skin = Ramp.from_hex("b87354", "5e3220", "db9676", "f5ba9c")
        brain = CRIMSON_FLESH
        shirt = skin
        pants = skin
        boot = CRIMSON_DARK
        sleeve_end = 25
        build_humanoid_head(face, head_y, skin, "1a0808")
        # Remove ears for grotesque monster skull + add oversized raw bloody brain-dome!
        for coord in [k for k in face.cells if abs(k[0]) >= 7]:
            face.cells.pop(coord, None)
        face.ellipsoid(
            0.0,
            head_y + 11.5,
            0.0,
            7.6,
            5.2,
            7.2,
            lambda x, y, z: brain.hi if (x + z) % 3 == 0 else brain.mid,
        )
        # Terrifying giant vertical toothy gaping mouth covering face!
        face.box(-4, 4, head_y - 1, head_y + 7, 5, 7, "2b0608")
        for mx in (-3, -1, 1, 3):
            face.put(mx, head_y + 7, 7, BONE_WHITE.hi)
            face.put(mx, head_y - 1, 7, BONE_WHITE.hi)
        for s in (-1, 1):
            face.put(s * 4, head_y + 8, 6, "ffee42", bright=True)
        build_torso(tunic, torso_bot, torso_top, skin, belt=CRIMSON_DARK)
        # Blood-stained fleshy ribs/scars across chest
        tunic.box(-3, 3, torso_bot + 4, torso_top - 2, 4, 5, CRIMSON_FLESH.mid)

    elif name == "ChaosElemental":
        # Radiant neon-magenta energy humanoid with electric cyan-blue crystal chest & greaves!
        skin = Ramp.from_hex("d92ce8", "6b0e78", "ff66ff", "ffb8ff")
        cyan = Ramp.from_hex("2888f2", "103e85", "62baff", "b5e6ff")
        shirt = skin
        pants = cyan
        boot = cyan
        sleeve_end = 24
        build_humanoid_head(face, head_y, skin, "ffffff")
        for coord in [k for k in face.cells if abs(k[0]) >= 7]:
            face.cells.pop(coord, None)
        for s in (-1, 1):
            face.box(s * 2, s * 3, head_y + 4, head_y + 6, 6, 7, "ffffff", bright=True)
        build_torso(tunic, torso_bot, torso_top, cyan, belt=skin, buckle="b5e6ff")
        tunic.box(-3, 3, torso_bot + 5, torso_top - 2, 4, 6, "78d4ff", bright=True)

    elif name == "PossessedArmor":
        # Haunted empty dark-violet Shadow-scale knight armor with pitch-black void inside helmet!
        armor = Ramp.from_hex("3d2c66", "18102e", "6348a3", "9678db")
        shirt = armor
        pants = armor
        boot = armor
        # Pure pitch-black hollow interior void (zero eyes/sclera!)
        face.ellipsoid(0.0, head_y + 5.5, 0.0, 5.5, 5.5, 5.5, "050408")
        helm = rig.add_part("Helmet", head_pivot)
        for y in range(head_y + 1, head_y + 16):
            u = (y - head_y) / 15.0
            r = (
                7.8
                if u < 0.72
                else 7.8 * math.sqrt(max(0.0, 1.0 - ((u - 0.72) / 0.30) ** 2))
            )
            if r >= 1.5:
                helm.rounded_layer(
                    y, r, r, r, armor.hi if y >= head_y + 13 else armor.mid, power=2.2
                )
        # Hollow dark face opening so it visibly reads as EMPTY possessed armor!
        for x in range(-4, 5):
            for y in range(head_y + 2, head_y + 9):
                for z in range(5, 9):
                    helm.cells.pop((x, y, z), None)
        build_torso(
            tunic, torso_bot, torso_top, armor, belt=SHADOW_BLK, buckle="9678db"
        )
        for s in (-1, 1):
            tunic.ellipsoid(s * 7.2, torso_top, 0.0, 2.3, 2.0, 2.5, armor.light)

    elif name in ("Mummy", "DarkMummy", "LightMummy", "BloodMummy"):
        # All 4 Terraria Mummies with layered linen bandage wraps & fluttering back trails!
        if name == "Mummy":
            wrap = Ramp.from_hex("cfc2a3", "6e6248", "ebe0c5", "fcf7e8")
            eye_col = "261e16"
            accent = "8c7b5c"
        elif name == "DarkMummy":
            wrap = Ramp.from_hex("5c5273", "282236", "8579a3", "b3a7d1")
            eye_col = "ff2e42"
            accent = "38264f"
        elif name == "LightMummy":
            wrap = Ramp.from_hex("e0d4e6", "8c7b96", "f5edfa", "ffffff")
            eye_col = "4cd4ff"
            accent = "f58cc8"
        else:  # BloodMummy
            wrap = Ramp.from_hex("b83c42", "591418", "e0666c", "ffa1a6")
            eye_col = "fff05c"
            accent = "73161b"
        skin = wrap
        shirt = wrap
        pants = wrap
        boot = wrap
        build_humanoid_head(face, head_y, wrap, eye_col)
        for coord in [k for k in face.cells if abs(k[0]) >= 7]:
            face.cells.pop(coord, None)
        # Bandage horizontal wrap seams & dark eye-slit band
        face.box(-5, 5, head_y + 4, head_y + 6, 5, 6, "1a1414")
        for s in (-1, 1):
            face.box(
                s * 2,
                s * 3,
                head_y + 5,
                head_y + 5,
                6,
                6,
                eye_col,
                bright=name != "Mummy",
            )
        for by in (head_y + 2, head_y + 8, head_y + 11):
            face.box(-6, 6, by, by, -6, 6, accent)
        # Fluttering trailing linen bandage tails streaming behind head!
        for s, dy in [(-1, 2), (1, -1)]:
            face.tube(
                [
                    (s * 2.5, head_y + 8.0, -6.5, 1.2),
                    (s * 4.2, head_y + 7.0 + dy, -11.5, 0.9),
                ],
                wrap.hi if s > 0 else accent,
            )
        build_torso(
            tunic,
            torso_bot,
            torso_top,
            wrap,
            belt=Ramp.from_hex(accent),
        )
        # Crossed bandage stripes across chest
        for by in range(torso_bot + 2, torso_top, 3):
            tunic.box(-5, 5, by, by, -4, 4, accent)
    else:
        raise ValueError(f"Unknown humanoid D5: {name}")

    arm_r = build_arm_right(
        arm_hand_y, arm_sh_y, shirt, skin, x_inner=arm_x_in, sleeve_end_y=sleeve_end
    )
    rig.add_mirrored_pair("Arm", arm_r)
    leg_r = build_leg_right(leg_top, pants, boot)
    rig.add_mirrored_pair("Leg", leg_r)
    return rig


def build_enemy_d5(name: str) -> tuple[CharacterRig, float]:
    """Build any of the 36 Batch D5 enemies and return (rig, voxel_size)."""
    if name == "MeteorHead":
        return _build_meteor_head(), 0.036
    if name == "FireImp":
        return _build_fire_imp(), 0.036
    if name in ("Demon", "VoodooDemon", "RedDevil"):
        return _build_winged_demon(name), (0.042 if name == "RedDevil" else 0.038)
    if name in ("EaterofSouls", "Corruptor"):
        return _build_eater_or_corruptor(name), (
            0.042 if name == "Corruptor" else 0.036
        )
    if name == "Clinger":
        return _build_clinger(), 0.038
    if name in ("CursedHammer", "CrimsonAxe", "EnchantedSword"):
        return _build_floating_weapon(name), 0.040
    if name in ("CorruptBunny", "CorruptGoldfish", "CorruptPenguin"):
        return _build_corrupt_critter_enemy(name), (
            0.034 if name == "CorruptPenguin" else 0.030
        )
    if name == "Crimera":
        return _build_crimera(), 0.036
    if name in ("BloodCrawler", "BloodCrawlerWall"):
        return _build_blood_crawler(name == "BloodCrawlerWall"), 0.036
    if name == "Herpling":
        return _build_herpling(), 0.038
    if name == "FloatyGross":
        return _build_floaty_gross(), 0.038
    if name == "IchorSticker":
        return _build_ichor_sticker(), 0.038
    if name in ("BloodFeeder", "BloodJelly"):
        return _build_blood_feeder_or_jelly(name), (
            0.032 if name == "BloodFeeder" else 0.036
        )
    if name == "Pixie":
        return _build_pixie(), 0.032
    if name == "Unicorn":
        return _build_unicorn(), 0.044
    if name in ("Wraith", "Reaper", "Ghost", "Poltergeist"):
        return _build_floating_spirit(name), (0.042 if name == "Reaper" else 0.038)
    if name in HUMANOID_D5:
        return _build_humanoid_d5(name), VOXEL
    raise ValueError(f"Unknown Batch D5 enemy: {name}")


def render_previews(out_dir: Path) -> None:
    from PIL import Image, ImageDraw

    names = [e[0] for e in ENEMIES_D5]
    gd = """extends SceneTree
func _initialize():
\t_run.call_deferred()
func _run():
\tvar out_dir = OS.get_environment("ENEMY_D5_OUT")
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
\tawait process_frame
\tawait process_frame
\tvar angles = {
\t\t"front": Vector3(0.0, 0.22, 1.0),
\t\t"iso": Vector3(0.66, 0.32, 0.76),
\t\t"side": Vector3(1.0, 0.18, 0.0),
\t\t"back": Vector3(0.0, 0.22, -1.0),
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
\t\tvar radius = max(0.35, aabb.size.length() * 0.52)
\t\tvar dist = radius / sin(deg_to_rad(cam.fov * 0.5)) * 1.08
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
\treturn box if has else AABB(Vector3.ZERO, Vector3(0.4, 0.4, 0.4))
"""
    (out_dir / "render_d5.gd").write_text(gd)
    (out_dir / "project.godot").write_text(
        'config_version=5\n[application]\nconfig/name="EnemyD5Preview"\n'
    )
    env = os.environ.copy()
    env["ENEMY_D5_OUT"] = str(out_dir)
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
            "render_d5.gd",
        ],
        env=env,
        check=True,
    )

    shots = out_dir / "shots"
    img_root = ROOT / "vanilla-resource/Images"
    sprite_map = {n: (nid, fr) for n, nid, fr in ENEMIES_D5}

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
                    (size - 24) // max(1, f0.width), (size - 24) // max(1, f0.height), 4
                ),
            )
            s = f0.resize((f0.width * sc, f0.height * sc), Image.NEAREST)
            card.alpha_composite(s, ((size - s.width) // 2, (size - s.height) // 2))
        return card

    cols, rows, tile = 6, 6, 210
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
    party.save(out_dir / "party_enemies_d5.png")

    headers = ["Vanilla 2D", "3D Front", "3D 3/4", "3D Side", "3D Back"]
    cell, label_w, header_h = 200, 210, 34
    sheet_files: list[str] = []
    for si in range(0, len(names), 6):
        chunk = names[si : si + 6]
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
        fname = f"compare_part{si // 6 + 1}.png"
        sheet.save(out_dir / fname)
        sheet_files.append(fname)

    imgs_html = "\n".join(
        f'<h2>Sheet {i + 1}</h2><img src="{fn}" style="max-width:100%;border:1px solid #456;">'
        for i, fn in enumerate(sheet_files)
    )
    (out_dir / "review.html").write_text(
        f"""<!doctype html><html><head><meta charset="utf-8"><title>Batch D5: 36 Underworld, Evil, Hallow &amp; Spirit Enemies Review</title>
<style>body{{background:#182232;color:#e6eef8;font-family:sans-serif;padding:20px}}img{{display:block;margin:12px 0}}</style>
</head><body>
<h1>Batch D5 — 36 Underworld, Corruption, Crimson, Hallow &amp; Spirit/Mummy Enemies</h1>
<h2>Hero Lineup (36 Enemies)</h2>
<img src="party_enemies_d5.png" style="max-width:100%;border:1px solid #456;">
{imgs_html}
</body></html>"""
    )
    print(
        f"Rendered Batch D5 party + {len(sheet_files)} sheets in {out_dir}", flush=True
    )


def main() -> None:
    argv = sys.argv[1:]
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]
    OUT.mkdir(parents=True, exist_ok=True)
    if "--render-only" in argv:
        render_previews(OUT)
        return
    for name, _, _ in ENEMIES_D5:
        rig, vox = build_enemy_d5(name)
        rig.export_blender(OUT, voxel_size=vox, save_blend=True)
        print(
            f"Exported Enemy D5: {name} ({sum(len(p.cells) for p in rig.parts)} voxels, vox={vox:.4f})",
            flush=True,
        )
    (OUT / "manifest.json").write_text(json.dumps([e[0] for e in ENEMIES_D5], indent=2))
    print(f"Built {len(ENEMIES_D5)} Batch D5 enemies in {OUT}", flush=True)


if __name__ == "__main__":
    main()
