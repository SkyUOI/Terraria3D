"""Batch D11 — 45 Celestial Lunar Pillar (30) & Cultist / Moon Lord Helper (15) Enemies.

Includes:
- 10 Stardust: StardustWormHead/Body/Tail, StardustCellBig/Small,
  StardustJellyfishBig/Small, StardustSpiderBig/Small, StardustSoldier.
- 11 Solar: SolarCrawltipedeHead/Body/Tail, SolarDrakomire, SolarDrakomireRider,
  SolarSroller, SolarCorite, SolarSolenian, SolarFlare, SolarSpearman, SolarGoop.
- 4 Nebula: NebulaBrain, NebulaHeadcrab, NebulaBeast, NebulaSoldier.
- 5 Vortex: VortexRifleman, VortexHornetQueen, VortexHornet, VortexLarva, VortexSoldier.
- 15 Cultist & Moon Lord Helpers: CultistArcherBlue/White, CultistTablet, CultistDevote,
  CultistDragonHead/Body1..4/Tail, AncientCultistSquidhead, AncientLight, AncientDoom,
  MoonLordFreeEye, MoonLordLeechBlob.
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

OUT = ROOT / ".godot/batch-d11-enemies"

ENEMIES_D11: list[tuple[str, int, int, int]] = [
    # 10 Stardust
    ("StardustWormHead", 402, 1, 0),
    ("StardustWormBody", 403, 1, 0),
    ("StardustWormTail", 404, 1, 0),
    ("StardustCellBig", 405, 4, 0),
    ("StardustCellSmall", 406, 2, 0),
    ("StardustJellyfishBig", 407, 5, 0),
    ("StardustJellyfishSmall", 408, 4, 0),
    ("StardustSpiderBig", 409, 11, 0),
    ("StardustSpiderSmall", 410, 5, 0),
    ("StardustSoldier", 411, 11, 0),
    # 11 Solar
    ("SolarCrawltipedeHead", 412, 1, 0),
    ("SolarCrawltipedeBody", 413, 1, 0),
    ("SolarCrawltipedeTail", 414, 1, 0),
    ("SolarDrakomire", 415, 10, 0),
    ("SolarDrakomireRider", 416, 10, 0),
    ("SolarSroller", 417, 15, 0),
    ("SolarCorite", 418, 8, 0),
    ("SolarSolenian", 419, 17, 0),
    ("SolarFlare", 516, 4, 0),
    ("SolarSpearman", 518, 10, 0),
    ("SolarGoop", 519, 1, 0),
    # 4 Nebula
    ("NebulaBrain", 420, 6, 0),
    ("NebulaHeadcrab", 421, 6, 0),
    ("NebulaBeast", 423, 12, 0),
    ("NebulaSoldier", 424, 12, 0),
    # 5 Vortex
    ("VortexRifleman", 425, 13, 0),
    ("VortexHornetQueen", 426, 15, 0),
    ("VortexHornet", 427, 9, 0),
    ("VortexLarva", 428, 5, 0),
    ("VortexSoldier", 429, 10, 0),
    # 15 Cultist & Moon Lord Helpers
    ("CultistArcherBlue", 379, 12, 0),
    ("CultistArcherWhite", 380, 12, 0),
    ("CultistTablet", 437, 4, 0),
    ("CultistDevote", 438, 4, 0),
    ("CultistDragonHead", 454, 3, 0),
    ("CultistDragonBody1", 455, 1, 0),
    ("CultistDragonBody2", 456, 1, 0),
    ("CultistDragonBody3", 457, 1, 0),
    ("CultistDragonBody4", 458, 1, 0),
    ("CultistDragonTail", 459, 1, 0),
    ("AncientCultistSquidhead", 521, 4, 0),
    ("AncientLight", 522, 1, 0),
    ("AncientDoom", 523, 5, 0),
    ("MoonLordFreeEye", 400, 4, 0),
    ("MoonLordLeechBlob", 401, 1, 0),
]

HUMANOID_D11 = {
    "StardustSoldier",
    "SolarSolenian",
    "SolarSpearman",
    "NebulaSoldier",
    "VortexRifleman",
    "VortexSoldier",
    "CultistArcherBlue",
    "CultistArcherWhite",
    "CultistDevote",
}
WINGED_D11 = {"VortexHornetQueen", "VortexHornet"}

STAR_SHELL = Ramp.from_hex("4e5773", "222638", "7783ab", "a8b6e0")
STAR_GLOW = Ramp.from_hex("1c96f2", "0a458c", "4cc8ff", "b8f0ff")
SOLAR_ARMOR = Ramp.from_hex("59443e", "261c19", "8a6b62", "bd988d")
SOLAR_FIRE = Ramp.from_hex("eb5e14", "8a2204", "ff9924", "ffee52")
NEBULA_SKIN = Ramp.from_hex("5a2e8c", "261042", "8b52c9", "bd88f5")
NEBULA_PINK = Ramp.from_hex("db2896", "6e0c4a", "ff66c4", "ffb8e6")
VORTEX_SHELL = Ramp.from_hex("5c614c", "282b20", "888f72", "b8bf9e")
VORTEX_TEAL = Ramp.from_hex("18b89a", "08594a", "4ce8cc", "a6fff0")
PHANTASM_BLUE = Ramp.from_hex("546cb8", "223061", "859ee6", "bfd4ff")
MOON_MINT = Ramp.from_hex("2ec49c", "12614b", "6cf2cd", "c4ffed")
DARK_BOOTS = Ramp.from_hex("2c2930", "121014", "4f4957", "787085")
GOLD_TRIM = Ramp.from_hex("d9a628", "734e0a", "ffd452", "fff2a8")


def _build_stardust_creature(name: str) -> CharacterRig:
    """Build 9 non-humanoid Stardust Pillar enemies."""
    rig = CharacterRig(name)
    body = rig.add_part("Body", (0.0, 0.0, 0.0))
    cy = 10.0

    if name == "StardustWormHead":
        body.ellipsoid(0.0, cy, 0.0, 5.4, 5.0, 7.6, STAR_SHELL.mid)
        body.ellipsoid(0.0, cy + 1.0, 2.0, 3.2, 3.2, 3.2, STAR_GLOW.light, bright=True)
        for s in (-1, 1):
            body.tube(
                [
                    (s * 3.8, cy, 5.0, 1.8),
                    (s * 6.0, cy + 1.0, 10.5, 1.3),
                    (s * 3.5, cy + 1.5, 13.5, 0.9),
                ],
                STAR_GLOW.mid,
                bright=True,
            )
            body.put(s * 4, round(cy + 3), 4, "b8f0ff", bright=True)
    elif name == "StardustWormBody":
        body.ellipsoid(0.0, cy, 0.0, 5.0, 4.8, 7.4, STAR_SHELL.mid)
        body.ellipsoid(0.0, cy + 1.2, 0.0, 2.4, 2.4, 5.2, STAR_GLOW.mid, bright=True)
        for s in (-1, 1):
            for pz in (-3.0, 3.0):
                body.tube(
                    [(s * 4.5, cy, pz, 1.4), (s * 9.5, cy - 1.5, pz - 2.5, 0.85)],
                    STAR_GLOW.light,
                    bright=True,
                )
    elif name == "StardustWormTail":
        body.tube([(0.0, cy, 7.5, 4.8), (0.0, cy, -5.5, 2.4)], STAR_SHELL.mid)
        for s in (-1, 1):
            body.tube(
                [
                    (s * 1.8, cy, -4.5, 1.5),
                    (s * 5.8, cy, -9.5, 1.2),
                    (s * 3.2, cy, -13.0, 0.8),
                ],
                STAR_GLOW.light,
                bright=True,
            )
    elif name in ("StardustCellBig", "StardustCellSmall"):
        scale = 1.0 if name == "StardustCellBig" else 0.72
        rad = 8.4 * scale
        cy = 10.0
        body.ellipsoid(0.0, cy, 0.0, rad, rad, rad, STAR_SHELL.dark)
        # Outer luminous cyan cell membrane ring + spoke channels + bright nucleus!
        for ang in range(0, 360, 15):
            a = math.radians(ang)
            rx = math.cos(a) * rad
            ry = cy + math.sin(a) * rad
            body.ellipsoid(
                rx,
                ry,
                0.0,
                1.3 * scale,
                1.3 * scale,
                2.2 * scale,
                STAR_GLOW.light,
                bright=True,
            )
            body.ellipsoid(
                0.0,
                ry,
                math.cos(a) * rad,
                2.2 * scale,
                1.3 * scale,
                1.3 * scale,
                STAR_GLOW.mid,
                bright=True,
            )
        for ang in range(0, 360, 45):
            a = math.radians(ang)
            for sz in (-1.0, 1.0):
                body.tube(
                    [
                        (0.0, cy, sz * rad * 0.72, 1.0 * scale),
                        (
                            math.cos(a) * rad * 0.92,
                            cy + math.sin(a) * rad * 0.92,
                            sz * rad * 0.4,
                            0.75 * scale,
                        ),
                    ],
                    STAR_GLOW.mid,
                    bright=True,
                )
        for sz in (-1.0, 1.0):
            body.ellipsoid(
                0.0,
                cy,
                sz * rad * 0.62,
                2.8 * scale,
                2.8 * scale,
                2.2 * scale,
                STAR_GLOW.hi,
                bright=True,
            )
    elif name == "StardustJellyfishBig":
        # Flow Invader: faceted glowing cyan brain dome + steel mantle + coiled glowing tentacles!
        body.ellipsoid(0.0, 19.5, 0.0, 5.4, 5.8, 5.4, STAR_GLOW.light, bright=True)
        body.ellipsoid(0.0, 14.5, 0.0, 6.2, 3.4, 6.2, STAR_SHELL.mid)
        for s in (-1, 1):
            body.put(s * 3, 15, 6, "ffee52", bright=True)
        for ang in range(0, 360, 60):
            a = math.radians(ang)
            body.tube(
                [
                    (math.cos(a) * 4.5, 13.0, math.sin(a) * 4.5, 1.2),
                    (math.cos(a) * 7.2, 7.5, math.sin(a) * 7.2, 1.0),
                    (math.cos(a) * 4.5, 2.0, math.sin(a) * 4.5, 0.8),
                ],
                STAR_GLOW.mid,
                bright=True,
            )
    elif name == "StardustJellyfishSmall":
        # Twinkle Popper: tall dark-slate squid cone + glowing cyan eyes + trailing tentacles!
        body.tube([(0.0, 11.0, 0.0, 5.4), (0.0, 26.0, 0.0, 1.8)], STAR_SHELL.mid)
        for s in (-1, 1):
            body.box(s * 3, s * 4, 13, 15, 4, 6, STAR_GLOW.hi, bright=True)
            body.tube(
                [(s * 4.2, 12.0, 0.0, 1.4), (s * 7.5, 3.0, -2.0, 0.9)], STAR_SHELL.dark
            )
            body.tube(
                [(s * 2.0, 11.0, 2.5, 1.3), (s * 2.5, 2.0, 3.5, 0.8)], STAR_SHELL.light
            )
    elif name == "StardustSpiderBig":
        # Star Weaver: dark slate dome carapace + curved dark pincer-horns + cyan crystal gem + 6 legs!
        body.ellipsoid(0.0, 11.0, 0.0, 7.2, 5.6, 7.8, STAR_SHELL.mid)
        body.ellipsoid(0.0, 15.5, 1.0, 3.4, 3.4, 3.4, STAR_GLOW.light, bright=True)
        for s in (-1, 1):
            body.tube(
                [
                    (s * 5.0, 13.5, 3.0, 1.8),
                    (s * 7.5, 19.5, 5.5, 1.4),
                    (s * 4.2, 23.0, 6.5, 0.9),
                ],
                STAR_SHELL.dark,
            )
            body.box(s * 3, s * 4, 12, 13, 7, 8, STAR_GLOW.hi, bright=True)
            for pz in (4.5, 0.0, -4.5):
                body.tube(
                    [
                        (s * 6.0, 9.5, pz, 1.4),
                        (s * 10.5, 11.0, pz, 1.1),
                        (s * 12.0, 1.2, pz, 0.85),
                    ],
                    STAR_SHELL.dark,
                )
    else:  # StardustSpiderSmall (Twinkle)
        body.ellipsoid(0.0, 8.5, 0.0, 5.4, 4.2, 5.4, STAR_SHELL.mid)
        body.ellipsoid(0.0, 13.2, 0.0, 4.2, 3.8, 4.2, STAR_GLOW.light, bright=True)
        for ang in range(0, 360, 72):
            a = math.radians(ang)
            body.tube(
                [
                    (math.cos(a) * 4.2, 7.5, math.sin(a) * 4.2, 1.1),
                    (math.cos(a) * 7.6, 1.5, math.sin(a) * 7.6, 0.8),
                ],
                STAR_SHELL.dark,
            )
    return rig


def _build_solar_creature(name: str) -> CharacterRig:
    """Build 9 non-humanoid Solar Pillar enemies."""
    rig = CharacterRig(name)
    body = rig.add_part("Body", (0.0, 0.0, 0.0))
    cy = 10.0

    if name == "SolarCrawltipedeHead":
        body.ellipsoid(0.0, cy, 0.0, 6.2, 5.4, 8.2, SOLAR_ARMOR.mid)
        body.ellipsoid(0.0, cy + 2.5, 2.0, 3.2, 2.8, 3.2, SOLAR_FIRE.light, bright=True)
        for s in (-1, 1):
            body.tube(
                [
                    (s * 5.0, cy, 5.0, 2.0),
                    (s * 9.5, cy + 2.0, 10.5, 1.5),
                    (s * 5.5, cy + 4.0, 14.5, 1.0),
                ],
                SOLAR_FIRE.mid,
                bright=True,
            )
            body.tube(
                [(s * 5.5, cy - 1.0, -2.0, 1.6), (s * 10.0, cy - 3.5, -4.5, 0.9)],
                SOLAR_FIRE.light,
                bright=True,
            )
    elif name == "SolarCrawltipedeBody":
        body.ellipsoid(0.0, cy, 0.0, 6.0, 5.2, 7.8, SOLAR_ARMOR.mid)
        body.ellipsoid(0.0, cy + 2.2, 0.0, 3.0, 2.8, 3.6, SOLAR_FIRE.light, bright=True)
        for s in (-1, 1):
            body.tube(
                [
                    (s * 5.2, cy, 0.0, 1.8),
                    (s * 10.5, cy - 1.5, -2.0, 1.3),
                    (s * 9.0, cy - 5.5, -3.5, 0.85),
                ],
                SOLAR_ARMOR.light,
            )
    elif name == "SolarCrawltipedeTail":
        # Armored collar ending in the famous vulnerable blazing fireball sphere!
        body.ellipsoid(0.0, cy, 4.5, 5.6, 5.0, 5.2, SOLAR_ARMOR.mid)
        body.ellipsoid(0.0, cy, -4.5, 6.8, 6.8, 7.2, SOLAR_FIRE.mid, bright=True)
        body.ellipsoid(0.0, cy, -5.5, 4.4, 4.4, 4.8, SOLAR_FIRE.hi, bright=True)
    elif name in ("SolarDrakomire", "SolarDrakomireRider"):
        # Armored quadruped charcoal dragon with blazing orange dorsal spikes!
        body.ellipsoid(0.0, 10.0, 0.0, 5.8, 4.6, 11.0, SOLAR_ARMOR.mid)
        body.ellipsoid(0.0, 13.0, 12.0, 4.2, 3.8, 5.6, SOLAR_ARMOR.light)
        body.box(-3, 3, 10, 11, 14, 18, SOLAR_ARMOR.dark)  # dragon jaw
        for s in (-1, 1):
            body.put(s * 3, 14, 15, "ffee52", bright=True)
            for pz in (6.5, -6.5):
                body.tube(
                    [(s * 4.5, 8.5, pz, 1.9), (s * 5.0, 1.2, pz + 1.0, 1.3)],
                    SOLAR_ARMOR.dark,
                )
        body.tube([(0.0, 9.5, -10.5, 2.8), (0.0, 12.5, -18.5, 1.1)], SOLAR_ARMOR.mid)
        # Blazing dorsal flame spikes along back & tail!
        for pz in (8, 3, -2, -7, -13):
            body.tube(
                [(0.0, 14.0, float(pz), 1.4), (0.0, 18.5, float(pz - 2), 0.7)],
                SOLAR_FIRE.light,
                bright=True,
            )
        if name == "SolarDrakomireRider":
            # Fiery Solar warrior riding atop saddle + huge golden forked Solar spear!
            body.box(-4, 4, 14, 24, -4, 3, SOLAR_ARMOR.dark)
            body.box(-2, 2, 18, 21, 3, 4, SOLAR_FIRE.light, bright=True)
            body.ellipsoid(0.0, 27.5, -0.5, 3.8, 4.0, 3.8, SOLAR_ARMOR.light)
            body.box(
                -3, 3, 30, 35, -3, 3, SOLAR_FIRE.light, bright=True
            )  # flame helm crest
            for s in (-1, 1):
                body.put(s * 2, 28, 3, "ffee52", bright=True)
            # Huge blazing golden Solar spear pointed forward!
            body.tube([(5.5, 20.0, -10.0, 1.0), (5.5, 20.0, 22.0, 1.0)], GOLD_TRIM.mid)
            body.box(4, 7, 18, 22, 20, 26, SOLAR_FIRE.hi, bright=True)
    elif name == "SolarSroller":
        # Curled armored pillbug creature with fiery spine ridge!
        body.ellipsoid(0.0, 11.0, 0.0, 5.4, 8.8, 6.4, SOLAR_ARMOR.mid)
        for py in range(5, 20, 3):
            body.tube(
                [(0.0, float(py), -5.0, 1.6), (0.0, float(py + 1), -9.5, 0.8)],
                SOLAR_FIRE.light,
                bright=True,
            )
        for s in (-1, 1):
            body.box(s * 2, s * 3, 15, 16, 5, 7, "ffee52", bright=True)
            body.tube(
                [(s * 4.5, 6.0, 2.0, 1.5), (s * 4.5, 1.0, 3.5, 1.1)], SOLAR_ARMOR.dark
            )
    elif name == "SolarCorite":
        # Craggy charcoal magma meteor sphere with blazing flame flares!
        cy = 11.0
        body.ellipsoid(
            0.0,
            cy,
            0.0,
            7.4,
            7.4,
            7.4,
            lambda x, y, z: (
                SOLAR_FIRE.mid if (x * x + y + z) % 7 == 0 else SOLAR_ARMOR.mid
            ),
        )
        for s in (-1, 1):
            body.box(
                s * 2, s * 3, round(cy + 1), round(cy + 2), 6, 8, "ffee52", bright=True
            )
        for ang in range(0, 360, 60):
            a = math.radians(ang)
            body.tube(
                [
                    (math.cos(a) * 6.5, cy + math.sin(a) * 6.5, -1.0, 1.6),
                    (math.cos(a) * 10.5, cy + math.sin(a) * 10.5, -5.5, 0.8),
                ],
                SOLAR_FIRE.light,
                bright=True,
            )
    else:  # SolarFlare / SolarGoop
        rad = 6.8 if name == "SolarFlare" else 6.0
        cy = 10.0
        body.ellipsoid(0.0, cy, 0.0, rad, rad, rad, SOLAR_FIRE.mid, bright=True)
        body.ellipsoid(
            0.0, cy, 0.0, rad * 0.72, rad * 0.72, rad * 0.72, SOLAR_FIRE.hi, bright=True
        )
        if name == "SolarFlare":
            for ang in (30, 150, 270):
                a = math.radians(ang)
                body.tube(
                    [
                        (math.cos(a) * 5.0, cy + math.sin(a) * 5.0, 0.0, 2.2),
                        (math.cos(a) * 9.5, cy + math.sin(a) * 9.5, -2.0, 0.9),
                    ],
                    SOLAR_FIRE.light,
                    bright=True,
                )
    return rig


def _build_nebula_or_vortex_creature(name: str) -> CharacterRig:
    """Build NebulaBrain, NebulaHeadcrab, NebulaBeast, VortexHornetQueen, VortexHornet, VortexLarva."""
    rig = CharacterRig(name)
    body = rig.add_part("Body", (0.0, 0.0, 0.0))

    if name == "NebulaBrain":
        # Floating wrinkled magenta-pink cosmic brain + giant single eye + dangling violet tentacles!
        body.ellipsoid(
            0.0,
            15.5,
            0.0,
            6.8,
            6.4,
            6.8,
            lambda x, y, z: NEBULA_PINK.light if (x + y) % 3 == 0 else NEBULA_PINK.mid,
        )
        body.ellipsoid(0.0, 15.5, 5.5, 3.0, 3.0, 2.0, "f5f5fa")
        body.ellipsoid(0.0, 15.5, 7.0, 1.6, 1.6, 1.2, "ff24c8", bright=True)
        for ang in range(0, 360, 60):
            a = math.radians(ang)
            body.tube(
                [
                    (math.cos(a) * 3.5, 10.0, math.sin(a) * 3.5, 1.2),
                    (math.cos(a) * 4.5, 2.5, math.sin(a) * 4.5, 0.8),
                ],
                NEBULA_SKIN.light,
            )
    elif name == "NebulaHeadcrab":
        # Twin-lobed glowing pink brain + 6 writhing purple squid tentacles!
        for s in (-1, 1):
            body.ellipsoid(s * 2.8, 14.5, 0.0, 4.2, 4.4, 4.8, NEBULA_PINK.light)
            body.put(s * 2, 13, 5, "ffeeff", bright=True)
        for ang in range(0, 360, 60):
            a = math.radians(ang)
            body.tube(
                [
                    (math.cos(a) * 4.2, 11.5, math.sin(a) * 4.2, 1.4),
                    (math.cos(a) * 9.5, 8.5, math.sin(a) * 9.5, 1.1),
                    (math.cos(a) * 8.0, 1.5, math.sin(a) * 8.0, 0.8),
                ],
                NEBULA_SKIN.mid,
            )
    elif name == "NebulaBeast":
        # Quadruped violet alien beast with huge glowing pink brain crest!
        body.ellipsoid(0.0, 10.0, 0.0, 6.0, 5.0, 10.2, NEBULA_SKIN.mid)
        body.ellipsoid(
            0.0, 15.8, -1.0, 5.0, 4.2, 7.6, NEBULA_PINK.light
        )  # huge dorsal brain crest!
        body.ellipsoid(0.0, 12.5, 11.0, 4.2, 4.2, 4.8, NEBULA_SKIN.light)
        for s in (-1, 1):
            body.put(s * 3, 14, 14, "ff66e6", bright=True)
            for pz in (6.0, -6.5):
                body.tube(
                    [(s * 4.8, 8.5, pz, 1.9), (s * 5.2, 1.0, pz + 1.5, 1.3)],
                    NEBULA_SKIN.dark,
                )
        body.tube([(0.0, 10.5, -9.5, 2.2), (0.0, 14.0, -17.0, 0.9)], NEBULA_PINK.mid)
    elif name == "VortexHornetQueen":
        # Tall upright Alien Queen with swept horns, teal claws & flapping glowing teal wings!
        body.ellipsoid(0.0, 15.0, 0.0, 5.0, 7.4, 5.2, VORTEX_SHELL.mid)
        body.ellipsoid(
            0.0, 8.0, -4.5, 4.4, 5.2, 6.2, VORTEX_TEAL.mid
        )  # glowing stinger abdomen
        body.ellipsoid(0.0, 24.5, 1.5, 4.4, 4.4, 5.0, VORTEX_SHELL.light)
        for s in (-1, 1):
            body.box(s * 2, s * 3, 25, 26, 6, 7, VORTEX_TEAL.hi, bright=True)
            body.tube(
                [(s * 3.0, 27.5, 0.0, 1.4), (s * 6.5, 33.5, -5.5, 0.8)],
                VORTEX_SHELL.dark,
            )
            body.tube(
                [(s * 4.8, 17.5, 2.0, 1.5), (s * 7.5, 12.5, 8.5, 1.1)],
                VORTEX_TEAL.light,
            )
            body.tube(
                [(s * 3.5, 9.0, 1.0, 1.6), (s * 4.5, 1.0, 3.0, 1.1)], VORTEX_SHELL.dark
            )
        wing_r = VoxelPart("WingR", (4.8, 19.0, -2.0))
        for dx in range(16):
            t = dx / 15.0
            wx = 5 + dx
            top_y = 19.5 + 11.0 * math.sin(t * math.pi * 0.78)
            bot_y = 13.0 + 4.0 * t
            wz = -3 - round(t * 5.0)
            for wy in range(round(bot_y), round(top_y) + 1):
                wing_r.put(
                    wx,
                    wy,
                    wz,
                    VORTEX_TEAL.hi if wy >= round(top_y) - 1 else VORTEX_TEAL.light,
                )
        rig.add_mirrored_pair("Wing", wing_r)
    elif name == "VortexHornet":
        # Horizontal winged Alien Hornet with curved glowing teal abdomen!
        cy = 12.0
        body.ellipsoid(0.0, cy, 3.0, 4.4, 4.0, 6.4, VORTEX_SHELL.mid)
        body.tube(
            [
                (0.0, cy, -2.5, 3.6),
                (0.0, cy + 2.5, -9.5, 2.8),
                (0.0, cy - 2.0, -14.5, 1.4),
            ],
            VORTEX_TEAL.mid,
        )
        for s in (-1, 1):
            body.put(s * 2, round(cy + 1), 9, VORTEX_TEAL.hi, bright=True)
            for pz in (5.0, 1.0, -2.0):
                body.tube(
                    [(s * 3.8, cy - 2.0, pz, 1.1), (s * 6.0, cy - 7.5, pz + 1.0, 0.8)],
                    VORTEX_SHELL.dark,
                )
        wing_r = VoxelPart("WingR", (4.0, cy + 2.5, 2.0))
        for dx in range(14):
            t = dx / 13.0
            wx = 4 + dx
            top_y = cy + 3.0 + 8.5 * math.sin(t * math.pi * 0.8)
            bot_y = cy + 0.5 + 2.5 * t
            wz = 1 - round(t * 5.0)
            for wy in range(round(bot_y), round(top_y) + 1):
                wing_r.put(
                    wx,
                    wy,
                    wz,
                    VORTEX_TEAL.hi if wy >= round(top_y) - 1 else VORTEX_TEAL.light,
                )
        rig.add_mirrored_pair("Wing", wing_r)
    else:  # VortexLarva (plump pale-beige alien grub!)
        grub = Ramp.from_hex("c4b898", "665d48", "e8dec0", "faf4de")
        body.tube(
            [
                (0.0, 4.5, 8.0, 4.0),
                (0.0, 5.2, 2.0, 4.8),
                (0.0, 4.2, -5.0, 3.6),
                (0.0, 3.2, -11.0, 2.0),
            ],
            grub.mid,
        )
        for s in (-1, 1):
            body.put(s * 2, 5, 11, "18161a")
        for pz in (4, 0, -4, -8):
            body.rounded_layer(5, 4.4, 4.4, 1.0, grub.dark)
            body.box(-3, 3, 7, 9, pz, pz, grub.dark)
    return rig


def _build_cultist_or_moon_helper(name: str) -> CharacterRig:
    """Build CultistTablet, CultistDragonHead/Body1..4/Tail, AncientCultistSquidhead, AncientLight, AncientDoom, MoonLordFreeEye, MoonLordLeechBlob."""
    rig = CharacterRig(name)
    body = rig.add_part("Body", (0.0, 0.0, 0.0))

    if name == "CultistTablet":
        # Floating ancient golden-bronze engraved medallion surrounded by arcane golden fire!
        cy = 13.0
        bronze = Ramp.from_hex("8c6838", "422e14", "b88e54", "e3be84")
        body.ellipsoid(0.0, cy, 0.0, 7.6, 7.6, 2.4, bronze.mid)
        for ang in range(0, 360, 15):
            a = math.radians(ang)
            body.ellipsoid(
                math.cos(a) * 8.0,
                cy + math.sin(a) * 8.0,
                0.0,
                1.2,
                1.2,
                1.8,
                GOLD_TRIM.light,
                bright=True,
            )
        # Engraved solar emblem face + rising golden arcane fire!
        body.ellipsoid(0.0, cy, 2.2, 3.2, 3.2, 1.0, GOLD_TRIM.mid)
        for sx in (-4, 0, 4):
            body.tube(
                [
                    (float(sx), cy + 6.5, 0.0, 1.6),
                    (float(sx * 0.7), cy + 12.5, 0.0, 0.7),
                ],
                "ffcf38",
                bright=True,
            )
    elif name == "CultistDragonHead":
        # Phantasm Dragon ghostly periwinkle serpent head with glowing cyan eyes & long swept horns!
        cy = 11.0
        body.ellipsoid(0.0, cy, 0.0, 5.4, 5.2, 8.8, PHANTASM_BLUE.mid)
        body.box(-4, 4, round(cy - 3), round(cy - 1), 5, 11, PHANTASM_BLUE.dark)
        body.box(
            -3, 3, round(cy - 1), round(cy + 1), 6, 10, "c4f4ff", bright=True
        )  # fang glint
        for s in (-1, 1):
            body.box(
                s * 3, s * 4, round(cy + 2), round(cy + 3), 5, 7, "6ceeff", bright=True
            )
            body.tube(
                [(s * 3.5, cy + 4.0, 1.0, 1.8), (s * 6.5, cy + 9.0, -7.5, 0.85)],
                PHANTASM_BLUE.hi,
            )
            body.tube(
                [(s * 4.5, cy - 1.0, 7.0, 0.9), (s * 9.5, cy - 3.5, 3.0, 0.6)],
                PHANTASM_BLUE.light,
            )  # dragon whiskers
    elif name.startswith("CultistDragonBody"):
        idx = int(name[-1])
        cy = 10.5
        rad = 5.4 - (idx - 1) * 0.35
        body.ellipsoid(0.0, cy, 0.0, rad, rad, 8.0, PHANTASM_BLUE.mid)
        # Flowing ghostly dorsal crest spines!
        for pz in (-5, 0, 5):
            body.tube(
                [
                    (0.0, cy + rad - 1.0, float(pz), 1.4),
                    (0.0, cy + rad + 4.5, float(pz - 2), 0.7),
                ],
                PHANTASM_BLUE.hi,
            )
        if idx in (1, 3):
            # Ghostly dragon claws!
            for s in (-1, 1):
                body.tube(
                    [
                        (s * rad * 0.8, cy - 2.0, 1.5, 1.6),
                        (s * (rad + 4.0), cy - 7.0, 4.5, 1.0),
                    ],
                    PHANTASM_BLUE.light,
                )
    elif name == "CultistDragonTail":
        cy = 10.5
        body.tube([(0.0, cy, 8.0, 4.4), (0.0, cy, -10.5, 1.4)], PHANTASM_BLUE.mid)
        for s in (-1, 1):
            body.tube(
                [(0.0, cy, -5.0, 1.8), (s * 5.2, cy + 1.5, -13.5, 0.9)],
                PHANTASM_BLUE.hi,
            )
    elif name == "AncientCultistSquidhead":
        # Golden-amber ghostly Ancient Vision Cthulhu squid apparition!
        body.ellipsoid(0.0, 15.0, 0.0, 6.2, 6.6, 5.8, GOLD_TRIM.mid, bright=True)
        for s in (-1, 1):
            body.box(s * 2, s * 3, 15, 16, 5, 7, "ffffff", bright=True)
        for ang in range(0, 360, 45):
            a = math.radians(ang)
            body.tube(
                [
                    (math.cos(a) * 4.5, 11.0, math.sin(a) * 4.5, 1.4),
                    (math.cos(a) * 7.2, 5.5, math.sin(a) * 7.2, 1.1),
                    (math.cos(a) * 5.5, 1.5, math.sin(a) * 5.5, 0.8),
                ],
                GOLD_TRIM.light,
                bright=True,
            )
    elif name == "AncientLight":
        cy = 10.0
        body.ellipsoid(0.0, cy, 0.0, 7.2, 7.2, 7.2, "1c78f2", bright=True)
        body.ellipsoid(0.0, cy, 0.0, 5.4, 5.4, 5.4, "a6ecff", bright=True)
    elif name == "AncientDoom":
        # Ominous deep-purple spectral skull prophecy sphere!
        cy = 11.0
        doom = Ramp.from_hex("6b28bd", "280a54", "9e5cf2", "d4abff")
        body.ellipsoid(0.0, cy, 0.0, 7.6, 7.8, 7.2, doom.mid)
        for s in (-1, 1):
            body.box(s * 2, s * 4, round(cy + 1), round(cy + 3), 6, 8, "1a0836")
        body.box(-3, 3, round(cy - 4), round(cy - 2), 6, 8, "1a0836")  # skull teeth
        for sx in (-4, 0, 4):
            body.tube(
                [(float(sx), cy - 6.0, 0.0, 1.5), (float(sx), 1.5, 0.0, 0.8)],
                doom.light,
                bright=True,
            )
    elif name == "MoonLordFreeEye":
        # True Eye of Cthulhu: huge luminous pale-mint eyeball + teal iris + trailing optic tentacles!
        cy = 14.5
        body.ellipsoid(0.0, cy, 0.0, 7.4, 7.4, 7.4, "e8fff7")
        body.ellipsoid(0.0, cy, 6.2, 3.8, 3.8, 1.8, MOON_MINT.mid, bright=True)
        body.ellipsoid(0.0, cy, 7.4, 1.6, 1.6, 1.0, "0d382c")
        for ang in range(0, 360, 60):
            a = math.radians(ang)
            body.tube(
                [
                    (math.cos(a) * 3.8, cy - 6.5, math.sin(a) * 3.8, 1.3),
                    (math.cos(a) * 5.2, 2.0, math.sin(a) * 5.2, 0.8),
                ],
                MOON_MINT.mid,
            )
    else:  # MoonLordLeechBlob (glowing seafoam teardrop clot!)
        body.ellipsoid(0.0, 8.0, 0.0, 5.4, 5.4, 5.4, MOON_MINT.light, bright=True)
        body.tube(
            [(0.0, 11.0, 0.0, 4.2), (0.0, 17.5, 0.0, 1.0)], MOON_MINT.hi, bright=True
        )
    return rig


def _build_humanoid_d11(name: str) -> CharacterRig:
    """Build the 9 articulated humanoid enemies in Batch D11."""
    rig = CharacterRig(name)
    head_y, torso_bot, torso_top, leg_top = 26, 12, 25, 13
    arm_x_in = 6
    head_pivot = (0.0, float(head_y), 0.0)
    face = rig.add_part("Head", head_pivot)
    tunic = rig.add_part("Torso", (0.0, float(torso_bot), 0.0))

    skin = STAR_SHELL
    shirt = STAR_SHELL
    pants = STAR_SHELL
    boot = DARK_BOOTS
    sleeve_end = 18

    if name == "StardustSoldier":
        skin, shirt, pants = STAR_SHELL, STAR_SHELL, STAR_SHELL
        build_humanoid_head(face, head_y, STAR_SHELL, "4cc8ff")
        for coord in [k for k in face.cells if abs(k[0]) >= 7]:
            face.cells.pop(coord, None)
        # Iconic glowing electric-cyan star-burst crest crown!
        for ang in range(-60, 241, 45):
            a = math.radians(ang)
            face.tube(
                [
                    (0.0, head_y + 9.0, 0.0, 1.6),
                    (math.cos(a) * 9.0, head_y + 10.0 + math.sin(a) * 8.5, -1.0, 0.9),
                ],
                STAR_GLOW.light,
                bright=True,
            )
        build_torso(tunic, torso_bot, torso_top, STAR_SHELL, belt=DARK_BOOTS)
        tunic.ellipsoid(
            0.0, torso_bot + 7.5, 4.0, 3.0, 3.0, 2.2, STAR_GLOW.hi, bright=True
        )
    elif name in ("SolarSolenian", "SolarSpearman"):
        skin, shirt, pants = SOLAR_ARMOR, SOLAR_ARMOR, SOLAR_ARMOR
        build_humanoid_head(face, head_y, SOLAR_ARMOR, "ffee52")
        for coord in [k for k in face.cells if abs(k[0]) >= 7]:
            face.cells.pop(coord, None)
        # Blazing flame-crown helmet!
        for sx in (-4, 0, 4):
            face.tube(
                [
                    (float(sx), head_y + 10.0, 0.0, 1.8),
                    (float(sx * 1.3), head_y + 17.0, -1.5, 0.9),
                ],
                SOLAR_FIRE.light,
                bright=True,
            )
        build_torso(
            tunic, torso_bot, torso_top, SOLAR_ARMOR, belt=GOLD_TRIM, buckle="ffee52"
        )
        tunic.box(
            -2, 2, torso_bot + 6, torso_bot + 9, 4, 5, SOLAR_FIRE.light, bright=True
        )
    elif name == "NebulaSoldier":
        skin, shirt, pants = NEBULA_SKIN, NEBULA_SKIN, NEBULA_SKIN
        build_humanoid_head(face, head_y, NEBULA_SKIN, "ff66c4")
        for coord in [k for k in face.cells if abs(k[0]) >= 7]:
            face.cells.pop(coord, None)
        # Towering hot-pink cosmic brain crest!
        face.ellipsoid(0.0, head_y + 13.5, -0.5, 5.8, 5.2, 5.4, NEBULA_PINK.light)
        build_torso(tunic, torso_bot, torso_top, NEBULA_SKIN, belt=DARK_BOOTS)
        tunic.box(
            -2, 2, torso_bot + 5, torso_bot + 10, 4, 5, NEBULA_PINK.hi, bright=True
        )
    elif name in ("VortexRifleman", "VortexSoldier"):
        skin, shirt, pants = VORTEX_SHELL, VORTEX_SHELL, VORTEX_SHELL
        build_humanoid_head(face, head_y, VORTEX_SHELL, "4ce8cc")
        for coord in [k for k in face.cells if abs(k[0]) >= 7]:
            face.cells.pop(coord, None)
        # Bulbous glowing turquoise Vortex alien helmet dome!
        face.ellipsoid(0.0, head_y + 11.5, 0.0, 6.2, 5.0, 6.0, VORTEX_TEAL.mid)
        face.box(-4, 4, head_y + 4, head_y + 7, 6, 8, VORTEX_TEAL.hi, bright=True)
        build_torso(
            tunic, torso_bot, torso_top, VORTEX_SHELL, belt=DARK_BOOTS, buckle="4ce8cc"
        )
        if name == "VortexSoldier":
            tunic.box(-4, 4, torso_bot + 3, torso_top + 1, -9, -5, VORTEX_SHELL.dark)
            tunic.box(
                -3,
                3,
                torso_bot + 2,
                torso_bot + 5,
                -10,
                -8,
                VORTEX_TEAL.hi,
                bright=True,
            )
    else:  # CultistArcherBlue, CultistArcherWhite, CultistDevote
        robe = (
            Ramp.from_hex("dcd6c4", "787366", "f2ede0", "ffffff")
            if name == "CultistArcherWhite"
            else Ramp.from_hex("243e8f", "0e1b47", "486cc4", "82a6f2")
        )
        skin = Ramp.from_hex("242228", "0d0c10", "3d3a45", "5c5869")
        shirt, pants, boot = robe, robe, DARK_BOOTS
        sleeve_end = 15
        build_humanoid_head(face, head_y, skin, "ffee52")
        for coord in [k for k in face.cells if abs(k[0]) >= 7]:
            face.cells.pop(coord, None)
        # Iconic pointed Cultist hood + pale plague-doctor bird beak mask!
        hood = rig.add_part("Hat", head_pivot)
        hood.box(-7, 7, head_y + 1, head_y + 12, -7, 5, robe.mid, cut_xz=1)
        hood.box(-5, 5, head_y + 11, head_y + 15, -8, 4, robe.light, cut_xz=1)
        hood.box(-7, 7, head_y + 1, head_y + 12, 4, 5, GOLD_TRIM.light)
        face.box(-3, 3, head_y + 2, head_y + 7, 5, 7, "ede8dc")
        face.box(-1, 1, head_y + 3, head_y + 5, 7, 10, "ede8dc")  # bird beak mask!
        for s in (-1, 1):
            face.put(s * 2, head_y + 6, 7, "141418")
        build_torso(tunic, torso_bot, torso_top, robe, belt=GOLD_TRIM, buckle="ffd452")
        tunic.box(
            -5, 5, torso_bot - 4, torso_bot + 1, -4, 4, robe.mid
        )  # flowing robe skirt

    arm_r = build_arm_right(
        14, 24, shirt, skin, x_inner=arm_x_in, sleeve_end_y=sleeve_end
    )
    rig.add_mirrored_pair("Arm", arm_r)
    arm_r_part = next(p for p in rig.parts if p.name == "ArmR")
    arm_l_part = next(p for p in rig.parts if p.name == "ArmL")
    if name == "SolarSolenian":
        # Dual blazing curved Solar scimitars!
        for ap, sx in ((arm_r_part, 1), (arm_l_part, -1)):
            ap.tube(
                [
                    (sx * (arm_x_in + 2.0), 14.0, 4.0, 1.1),
                    (sx * (arm_x_in + 4.5), 24.0, 10.0, 1.0),
                    (sx * (arm_x_in + 2.5), 31.0, 12.0, 0.7),
                ],
                SOLAR_FIRE.light,
                bright=True,
            )
    elif name == "SolarSpearman":
        arm_r_part.tube(
            [(arm_x_in + 2.0, 8.0, -8.0, 0.9), (arm_x_in + 2.0, 22.0, 16.0, 0.9)],
            GOLD_TRIM.mid,
        )
        arm_r_part.box(
            arm_x_in + 1, arm_x_in + 3, 20, 25, 14, 20, SOLAR_FIRE.hi, bright=True
        )
    elif name == "VortexRifleman":
        arm_r_part.box(arm_x_in + 1, arm_x_in + 3, 13, 16, 4, 14, VORTEX_SHELL.dark)
        arm_r_part.box(
            arm_x_in + 1, arm_x_in + 3, 15, 16, 8, 15, VORTEX_TEAL.hi, bright=True
        )
    elif name in ("CultistArcherBlue", "CultistArcherWhite"):
        # Curved cultist wooden bow!
        arm_r_part.tube(
            [
                (arm_x_in + 2.0, 10.0, 7.0, 0.9),
                (arm_x_in + 2.0, 17.0, 10.5, 0.9),
                (arm_x_in + 2.0, 24.0, 7.0, 0.9),
            ],
            "8a5a2b",
        )
    leg_r = build_leg_right(leg_top, pants, boot)
    rig.add_mirrored_pair("Leg", leg_r)
    return rig


def build_enemy_d11(name: str) -> tuple[CharacterRig, float]:
    if name in HUMANOID_D11:
        return _build_humanoid_d11(name), VOXEL
    if name.startswith("Stardust"):
        vox = 0.030 if "Small" in name else 0.040
        return _build_stardust_creature(name), vox
    if name.startswith("Solar"):
        vox = 0.044 if name in ("SolarDrakomire", "SolarDrakomireRider") else 0.036
        return _build_solar_creature(name), vox
    if name.startswith(("Nebula", "Vortex")):
        vox = 0.042 if name in ("NebulaBeast", "VortexHornetQueen") else 0.036
        return _build_nebula_or_vortex_creature(name), vox
    vox = (
        0.044
        if name.startswith("CultistDragon") or name == "MoonLordFreeEye"
        else 0.036
    )
    return _build_cultist_or_moon_helper(name), vox


def main() -> None:
    argv = sys.argv[1:]
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]
    OUT.mkdir(parents=True, exist_ok=True)
    if "--render-only" in argv:
        render_enemy_batch_previews(
            OUT,
            ENEMIES_D11,
            tag="d11",
            title="Batch D11 — 45 Celestial Lunar Pillar & Cultist / Moon Lord Helpers",
        )
        return
    for name, _, _, _ in ENEMIES_D11:
        rig, vox = build_enemy_d11(name)
        rig.export_blender(OUT, voxel_size=vox, save_blend=True)
        print(
            f"Exported Enemy D11: {name} ({sum(len(p.cells) for p in rig.parts)} voxels)",
            flush=True,
        )
    (OUT / "manifest.json").write_text(
        json.dumps([e[0] for e in ENEMIES_D11], indent=2)
    )
    print(f"Built {len(ENEMIES_D11)} Batch D11 enemies in {OUT}", flush=True)


if __name__ == "__main__":
    main()
