"""Batch D12 — Final 56 NPCs: Worms & Wyvern (33), Boss Minions, Hazards, Crossovers (22) & TorchGod (1 boss).

Completes 696 / 696 (100.0%) Terraria 1.4.8.5 NPC 3D modeling!
Includes:
- 33 Multi-segment Worms & Wyvern: DevourerHead/Body/Tail, GiantWormHead/Body/Tail,
  BoneSerpentHead/Body/Tail, WyvernHead/Legs/Body/Body2/Body3/Tail, DiggerHead/Body/Tail,
  SeekerHead/Body/Tail, LeechHead/Body/Tail, DuneSplicerHead/Body/Tail,
  TombCrawlerHead/Body/Tail, BloodEelHead/Body/Tail.
- 22 Boss Minions, Hazards, Legacy & Crossovers: BurningSphere, ChaosBall, ChaosBallTim,
  WaterSphere, VileSpit, VileSpitEaterOfWorlds, SpikeBall, BlazingWheel, TheHungry,
  TheHungryII, Probe, PlanterasHook, PlanterasTentacle, Spore, DetonatingBubble,
  Sharkron, Sharkron2, ShadowFlameApparition, None2, None3, PalworldCattivaDistressed,
  PalworldFoxsparksDistressed.
- 1 Final Boss: TorchGod (NPC 664 -> packed into src/entities/bosses/models/TorchGod.scn).
"""

from __future__ import annotations

import json
import math
import shutil
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(Path(__file__).resolve().parent))

from enemy_preview_util import render_enemy_batch_previews
from town_npc_rig import CharacterRig, Ramp

OUT = ROOT / ".godot/batch-d12-enemies"
TORCH_OUT = ROOT / ".godot/batch-d12-torchgod"

ENEMIES_D12: list[tuple[str, int, int, int]] = [
    # 33 Worms & Wyvern
    ("DevourerHead", 7, 1, 0),
    ("DevourerBody", 8, 1, 0),
    ("DevourerTail", 9, 1, 0),
    ("GiantWormHead", 10, 1, 0),
    ("GiantWormBody", 11, 1, 0),
    ("GiantWormTail", 12, 1, 0),
    ("BoneSerpentHead", 39, 1, 0),
    ("BoneSerpentBody", 40, 1, 0),
    ("BoneSerpentTail", 41, 1, 0),
    ("WyvernHead", 87, 1, 0),
    ("WyvernLegs", 88, 1, 0),
    ("WyvernBody", 89, 1, 0),
    ("WyvernBody2", 90, 1, 0),
    ("WyvernBody3", 91, 1, 0),
    ("WyvernTail", 92, 1, 0),
    ("DiggerHead", 95, 1, 0),
    ("DiggerBody", 96, 1, 0),
    ("DiggerTail", 97, 1, 0),
    ("SeekerHead", 98, 1, 0),
    ("SeekerBody", 99, 1, 0),
    ("SeekerTail", 100, 1, 0),
    ("LeechHead", 117, 1, 0),
    ("LeechBody", 118, 1, 0),
    ("LeechTail", 119, 1, 0),
    ("DuneSplicerHead", 510, 1, 0),
    ("DuneSplicerBody", 511, 1, 0),
    ("DuneSplicerTail", 512, 1, 0),
    ("TombCrawlerHead", 513, 1, 0),
    ("TombCrawlerBody", 514, 1, 0),
    ("TombCrawlerTail", 515, 1, 0),
    ("BloodEelHead", 621, 1, 0),
    ("BloodEelBody", 622, 1, 0),
    ("BloodEelTail", 623, 1, 0),
    # 22 Boss Minions, Hazards, Legacy & Crossovers
    ("BurningSphere", 25, 1, 0),
    ("ChaosBall", 30, 1, 0),
    ("ChaosBallTim", 665, 1, 0),
    ("WaterSphere", 33, 1, 0),
    ("VileSpit", 112, 1, 0),
    ("VileSpitEaterOfWorlds", 666, 1, 0),
    ("SpikeBall", 70, 1, 0),
    ("BlazingWheel", 72, 4, 0),
    ("TheHungry", 115, 3, 0),
    ("TheHungryII", 116, 6, 0),
    ("Probe", 139, 1, 0),
    ("PlanterasHook", 263, 4, 0),
    ("PlanterasTentacle", 264, 4, 0),
    ("Spore", 265, 1, 0),
    ("DetonatingBubble", 371, 2, 0),
    ("Sharkron", 372, 4, 0),
    ("Sharkron2", 373, 4, 0),
    ("ShadowFlameApparition", 472, 6, 0),
    ("None2", 76, 4, 0),
    ("None3", 146, 3, 0),
    ("PalworldCattivaDistressed", 695, 1, 0),
    ("PalworldFoxsparksDistressed", 696, 12, 0),
    # 1 Final Boss
    ("TorchGod", 664, 6, 0),
]

CORRUPT_WORM = Ramp.from_hex("5c4863", "261c2e", "856b8f", "b59bc2")
EARTH_WORM = Ramp.from_hex("8f4e45", "451f1c", "bd746a", "e8a399")
BONE_SERP = Ramp.from_hex("b8b594", "595742", "e0ddc0", "faf8e6")
WYVERN_WHITE = Ramp.from_hex("d4e2eb", "7a90a3", "f0f7fc", "ffffff")
WYVERN_TEAL = Ramp.from_hex("289c8a", "0e473e", "5cccb9", "a6f5e8")
WYVERN_PINK = Ramp.from_hex("d6828a", "6e363c", "f5b0b6", "ffd9dc")
SAND_WORM = Ramp.from_hex("c49e66", "5e4726", "e8c58e", "fae4ba")
BLOOD_EEL = Ramp.from_hex("b82c38", "540e14", "e85c68", "ff9ca6")
IRON = Ramp.from_hex("58606e", "242830", "8892a3", "c2ccd9")
FIRE = Ramp.from_hex("eb5814", "8a1c04", "ff9924", "ffee52")


def _build_worm_or_wyvern(name: str) -> CharacterRig:
    """Build all 33 multi-segment worm and Wyvern parts."""
    rig = CharacterRig(name)
    body = rig.add_part("Body", (0.0, 0.0, 0.0))
    cy = 10.0

    # ---- Wyvern (6-part Eastern Sky Dragon: white scales, teal mane, soft pink underbelly) ----
    if name.startswith("Wyvern"):
        if name == "WyvernHead":
            body.ellipsoid(0.0, cy, 1.0, 5.2, 5.0, 9.2, WYVERN_WHITE.light)
            body.box(-4, 4, round(cy - 4), round(cy - 2), -4, 9, WYVERN_PINK.mid)
            body.box(
                -4, 4, round(cy - 1), round(cy + 1), 6, 12, WYVERN_WHITE.hi
            )  # dragon snout
            body.box(-3, 3, round(cy - 3), round(cy - 2), 6, 11, WYVERN_PINK.light)
            for s in (-1, 1):
                body.box(s * 3, s * 4, round(cy + 2), round(cy + 3), 5, 7, "1c2838")
                body.tube(
                    [(s * 3.0, cy + 4.0, 0.0, 1.5), (s * 5.5, cy + 9.5, -7.0, 0.75)],
                    WYVERN_TEAL.light,
                )
                body.tube(
                    [(s * 4.0, cy - 1.0, 9.0, 0.8), (s * 8.5, cy - 3.5, 5.5, 0.55)],
                    WYVERN_TEAL.hi,
                )
            for pz in (-5, -1, 3):
                body.tube(
                    [
                        (0.0, cy + 4.5, float(pz), 1.5),
                        (0.0, cy + 8.5, float(pz - 2), 0.75),
                    ],
                    WYVERN_TEAL.mid,
                )
        elif name == "WyvernLegs":
            body.ellipsoid(0.0, cy, 0.0, 5.2, 5.0, 8.2, WYVERN_WHITE.light)
            body.box(-4, 4, round(cy - 5), round(cy - 3), -7, 7, WYVERN_PINK.mid)
            body.box(-2, 2, round(cy + 4), round(cy + 6), -7, 7, WYVERN_TEAL.mid)
            for s in (-1, 1):
                body.tube(
                    [
                        (s * 4.5, cy - 2.0, 0.0, 1.8),
                        (s * 7.5, cy - 7.5, 3.0, 1.3),
                        (s * 7.5, cy - 9.0, 6.5, 1.0),
                    ],
                    WYVERN_WHITE.hi,
                )
        elif name == "WyvernTail":
            body.tube([(0.0, cy, 8.0, 4.4), (0.0, cy, -10.0, 1.2)], WYVERN_WHITE.light)
            body.tube(
                [(0.0, cy + 1.5, -5.0, 2.0), (0.0, cy + 3.0, -14.5, 1.0)],
                WYVERN_TEAL.light,
            )
        else:  # WyvernBody / Body2 / Body3
            crest_h = 6 if name == "WyvernBody" else (7 if name == "WyvernBody2" else 5)
            body.ellipsoid(0.0, cy, 0.0, 5.2, 5.0, 8.4, WYVERN_WHITE.light)
            body.box(-4, 4, round(cy - 5), round(cy - 3), -7, 7, WYVERN_PINK.mid)
            body.box(-2, 2, round(cy + 4), round(cy + crest_h), -7, 7, WYVERN_TEAL.mid)
        return rig

    # ---- BoneSerpent (Skeletal Underworld Dragon) ----
    if name.startswith("BoneSerpent"):
        if name == "BoneSerpentHead":
            body.ellipsoid(0.0, cy, 0.0, 5.0, 4.8, 8.6, BONE_SERP.light)
            for s in (-1, 1):
                body.box(s * 2, s * 4, round(cy + 1), round(cy + 3), 5, 7, "1c1414")
                body.put(s * 3, round(cy + 2), 7, "ff5e14", bright=True)
                body.tube(
                    [(s * 3.5, cy - 2.0, 6.5, 1.1), (s * 2.5, cy - 5.5, 8.5, 0.7)],
                    BONE_SERP.hi,
                )
        elif name == "BoneSerpentBody":
            body.ellipsoid(0.0, cy, 0.0, 4.6, 4.6, 7.6, BONE_SERP.mid)
            for s in (-1, 1):
                body.tube(
                    [
                        (s * 4.2, cy + 1.0, 0.0, 1.6),
                        (s * 9.0, cy - 1.0, -2.5, 1.1),
                        (s * 7.5, cy - 5.0, -3.0, 0.8),
                    ],
                    BONE_SERP.hi,
                )
        else:
            body.tube([(0.0, cy, 7.5, 4.4), (0.0, cy, -9.0, 1.0)], BONE_SERP.mid)
        return rig

    # ---- Generic + specialized worms: Devourer, GiantWorm, Digger, Seeker, Leech, DuneSplicer, TombCrawler, BloodEel ----
    pal = {
        "Devourer": CORRUPT_WORM,
        "GiantWorm": EARTH_WORM,
        "Digger": Ramp.from_hex("7a3c35", "381614", "a85c52", "d98b80"),
        "Seeker": CORRUPT_WORM,
        "Leech": Ramp.from_hex("a31f24", "4a0a0d", "d9484f", "ff858c"),
        "DuneSplicer": SAND_WORM,
        "TombCrawler": Ramp.from_hex("b89448", "59441a", "e0ba68", "fae096"),
        "BloodEel": BLOOD_EEL,
    }
    family = next(k for k in pal if name.startswith(k))
    col = pal[family]
    wide = 6.2 if family in ("DuneSplicer", "Seeker", "Digger") else 5.3

    if name.endswith("Head"):
        body.ellipsoid(0.0, cy, 0.0, wide, wide * 0.92, wide * 1.45, col.mid)
        if family in ("Devourer", "Seeker"):
            # Iconic Corruption giant green cyclops eye + curved tan tusks!
            body.ellipsoid(
                0.0, cy + 1.5, wide * 0.9, 3.2, 3.0, 2.2, "a6eb38", bright=True
            )
            body.put(0, round(cy + 2), round(wide * 1.25), "121412")
            body.box(
                -3,
                3,
                round(cy - 3),
                round(cy - 1),
                round(wide),
                round(wide + 2),
                "f5f0e0",
            )
            for s in (-1, 1):
                body.tube(
                    [
                        (s * wide * 0.75, cy, wide * 0.8, 1.5),
                        (s * (wide + 2.5), cy + 1.5, wide * 1.8, 0.85),
                    ],
                    "d9c48c",
                )
        elif family in ("DuneSplicer", "TombCrawler"):
            for s in (-1, 1):
                body.tube(
                    [
                        (s * 3.5, cy, wide * 0.9, 1.5),
                        (s * 4.5, cy + 2.0, wide * 1.9, 0.8),
                    ],
                    "f5ebd4",
                )
                body.put(s * 3, round(cy + 3), round(wide * 1.1), "141210")
            body.tube(
                [(0.0, cy + 1.0, wide * 1.0, 1.4), (0.0, cy + 3.0, wide * 1.8, 0.7)],
                "f5ebd4",
            )
        elif family == "BloodEel":
            for s in (-1, 1):
                body.box(
                    s * 2,
                    s * 3,
                    round(cy + 2),
                    round(cy + 3),
                    round(wide * 0.9),
                    round(wide * 1.15),
                    "388cff",
                    bright=True,
                )
            body.box(
                -3,
                3,
                round(cy - 2),
                round(cy),
                round(wide * 1.1),
                round(wide * 1.5),
                "f5f5fa",
            )  # fang jaw
        elif family == "Leech":
            body.ellipsoid(0.0, cy, wide * 1.1, 3.6, 3.6, 2.4, col.dark)
            body.ellipsoid(0.0, cy, wide * 1.35, 2.0, 2.0, 1.2, "2e080a")
        else:  # GiantWorm / Digger
            for s in (-1, 1):
                body.tube(
                    [
                        (s * wide * 0.65, cy, wide * 0.85, 1.5),
                        (s * (wide + 1.5), cy + 1.0, wide * 1.75, 0.85),
                    ],
                    "c9a86b",
                )
    elif name.endswith("Body"):
        body.ellipsoid(0.0, cy, 0.0, wide, wide * 0.92, wide * 1.35, col.mid)
        for pz in (-3, 3):
            body.box(
                -round(wide),
                round(wide),
                round(cy - 1),
                round(cy + 1),
                pz,
                pz,
                col.dark,
            )
        if family == "Seeker":
            body.ellipsoid(
                0.0, cy + wide * 0.65, 0.0, 2.8, 2.2, 2.8, "a6eb38", bright=True
            )
        elif family in ("DuneSplicer", "TombCrawler"):
            for s in (-1, 1):
                for pz in (-3.0, 3.0):
                    body.tube(
                        [
                            (s * wide * 0.85, cy - 1.0, pz, 1.2),
                            (s * (wide + 3.0), cy - 4.0, pz - 1.5, 0.7),
                        ],
                        col.dark,
                    )
        elif family == "BloodEel":
            body.box(
                -1, 1, round(cy + wide * 0.8), round(cy + wide * 1.35), -5, 5, col.light
            )
    else:  # Tail
        body.tube(
            [(0.0, cy, wide * 1.3, wide * 0.92), (0.0, cy, -wide * 1.7, 1.2)], col.mid
        )
        if family in ("DuneSplicer", "TombCrawler"):
            for s in (-1, 1):
                body.tube(
                    [(s * 3.0, cy, 0.0, 1.1), (s * 6.5, cy - 2.5, -2.5, 0.65)], col.dark
                )
        elif family == "BloodEel":
            body.box(
                -1,
                1,
                round(cy - 3),
                round(cy + 4),
                -round(wide * 1.9),
                -round(wide * 0.8),
                col.light,
            )
    return rig


def _build_minion_hazard_or_crossover(name: str) -> CharacterRig:
    """Build all 22 boss minions, hazards, legacy & crossover NPCs plus TorchGod."""
    rig = CharacterRig(name)
    body = rig.add_part("Body", (0.0, 0.0, 0.0))
    cy = 10.0

    if name == "BurningSphere":
        body.ellipsoid(0.0, cy, 0.0, 6.2, 6.2, 6.2, FIRE.mid, bright=True)
        body.ellipsoid(0.0, cy, 0.0, 4.2, 4.2, 4.2, FIRE.hi, bright=True)
    elif name in ("ChaosBall", "ChaosBallTim"):
        core_r = 4.4 if name == "ChaosBallTim" else 3.8
        body.ellipsoid(0.0, cy, 0.0, 6.2, 6.2, 6.2, "6b1ce8", bright=True)
        body.ellipsoid(
            0.0,
            cy,
            0.0,
            core_r,
            core_r,
            core_r,
            "d966ff" if name == "ChaosBallTim" else "b55cff",
            bright=True,
        )
    elif name == "WaterSphere":
        body.ellipsoid(0.0, cy, 0.0, 6.2, 6.2, 6.2, "1c68f2", bright=True)
        body.ellipsoid(0.0, cy, 0.0, 3.6, 3.6, 3.6, "0c2266")
    elif name in ("VileSpit", "VileSpitEaterOfWorlds"):
        spit = Ramp.from_hex("88ab24", "3b4d0a", "c2e848", "e8ff8c")
        body.ellipsoid(0.0, cy, 0.0, 5.8, 5.8, 5.8, spit.mid, bright=True)
        body.ellipsoid(0.0, cy, 0.0, 3.6, 3.6, 3.6, spit.hi, bright=True)
        if name == "VileSpitEaterOfWorlds":
            for sx, sy in ((-4, 3), (4, -3), (3, 4), (-3, -4)):
                body.put(sx, round(cy + sy), 3, "6e3096")
    elif name == "SpikeBall":
        body.ellipsoid(0.0, cy, 0.0, 6.4, 6.4, 6.4, IRON.mid)
        for dx, dy, dz in [
            (1, 0, 0),
            (-1, 0, 0),
            (0, 1, 0),
            (0, -1, 0),
            (0, 0, 1),
            (0, 0, -1),
            (0.7, 0.7, 0.7),
            (-0.7, 0.7, 0.7),
            (0.7, -0.7, 0.7),
            (-0.7, -0.7, 0.7),
            (0.7, 0.7, -0.7),
            (-0.7, 0.7, -0.7),
            (0.7, -0.7, -0.7),
            (-0.7, -0.7, -0.7),
        ]:
            body.tube(
                [
                    (dx * 5.8, cy + dy * 5.8, dz * 5.8, 1.4),
                    (dx * 10.2, cy + dy * 10.2, dz * 10.2, 0.55),
                ],
                IRON.hi,
            )
    elif name == "BlazingWheel":
        # Hollow flaming dungeon ring wheel!
        for ang in range(0, 360, 12):
            a = math.radians(ang)
            cx = math.cos(a) * 7.6
            ry = cy + math.sin(a) * 7.6
            body.ellipsoid(cx, ry, 0.0, 2.4, 2.4, 2.6, FIRE.mid, bright=True)
            body.ellipsoid(
                math.cos(a) * 6.4,
                cy + math.sin(a) * 6.4,
                0.0,
                1.4,
                1.4,
                1.8,
                FIRE.hi,
                bright=True,
            )
    elif name in ("TheHungry", "TheHungryII"):
        flesh = Ramp.from_hex("8c2c44", "400e1c", "bd526d", "eb88a2")
        scale = 1.0 if name == "TheHungry" else 0.84
        body.ellipsoid(0.0, cy, 0.0, 6.0 * scale, 6.2 * scale, 7.6 * scale, flesh.mid)
        # Wide gaping vertical maw with white fang teeth!
        body.box(
            -3,
            3,
            round(cy - 4 * scale),
            round(cy + 4 * scale),
            round(5 * scale),
            round(8 * scale),
            "240810",
        )
        for py in range(round(cy - 3 * scale), round(cy + 4 * scale), 2):
            body.put(-2, py, round(8 * scale), "f5f0e6")
            body.put(2, py, round(8 * scale), "f5f0e6")
        if name == "TheHungry":
            for s in (-1, 1):
                body.tube(
                    [(s * 3.5, cy, -6.5, 1.5), (s * 4.5, cy, -12.5, 1.1)], flesh.dark
                )
        else:
            body.tube([(0.0, cy, -6.0, 2.2), (0.0, cy, -11.5, 0.9)], flesh.light)
    elif name == "Probe":
        # Metallic Destroyer mechanical sphere with glowing red vertical cyclops eye!
        body.ellipsoid(0.0, cy, 0.0, 7.2, 7.2, 7.2, IRON.light)
        body.box(-2, 2, round(cy - 4), round(cy + 4), 6, 8, "ff2424", bright=True)
        body.box(
            -4, 4, round(cy - 2), round(cy + 2), -8, -6, IRON.dark
        )  # rear thruster grille
    elif name == "PlanterasHook":
        hook = Ramp.from_hex("b87a5e", "593424", "e0a388", "fad2be")
        body.ellipsoid(0.0, cy, 0.0, 5.8, 6.6, 6.6, hook.mid)
        body.ellipsoid(0.0, cy, 5.5, 2.2, 2.2, 1.6, "141012")
        for ang in range(0, 360, 60):
            a = math.radians(ang)
            body.tube(
                [
                    (math.cos(a) * 5.0, cy + math.sin(a) * 5.0, 2.0, 1.3),
                    (math.cos(a) * 8.5, cy + math.sin(a) * 8.5, 5.5, 0.65),
                ],
                "5e8c2e",
            )
    elif name == "PlanterasTentacle":
        leaf = Ramp.from_hex("64bd28", "2b5c0c", "99eb52", "ccff8c")
        body.ellipsoid(0.0, cy, 0.0, 5.6, 5.6, 6.8, leaf.mid)
        body.box(-4, 4, round(cy - 1), round(cy + 1), 5, 8, "1c2b0a")
        for sx in (-3, -1, 1, 3):
            body.put(sx, round(cy + 1), 8, "f2fae0")
            body.put(sx, round(cy - 1), 8, "f2fae0")
        body.tube([(0.0, cy, -6.5, 2.4), (0.0, cy, -11.5, 1.4)], "d94899")
    elif name == "Spore":
        pink = Ramp.from_hex("d9288c", "6e0c42", "ff66bd", "ffb8e2")
        body.ellipsoid(0.0, cy + 2.0, 0.0, 5.4, 5.8, 5.4, pink.light, bright=True)
        for ang in range(0, 360, 72):
            a = math.radians(ang)
            body.tube(
                [
                    (math.cos(a) * 2.5, cy - 3.5, math.sin(a) * 2.5, 1.4),
                    (math.cos(a) * 6.5, cy - 6.0, math.sin(a) * 6.5, 0.85),
                ],
                "48b832",
            )
    elif name == "DetonatingBubble":
        # Iridescent cyan/purple translucent-look Duke Fishron soap bubble!
        for x in range(-7, 8):
            for y in range(round(cy) - 7, round(cy) + 8):
                for z in range(-7, 8):
                    r = math.sqrt(x * x + (y - cy) ** 2 + z * z)
                    if 5.6 <= r <= 7.0:
                        if x < -1 and y > cy + 2 and z > 2:
                            col = "ffffff"
                        elif (x + y) % 3 == 0:
                            col = "4ce8ff"
                        elif (y - z) % 3 == 0:
                            col = "a666ff"
                        else:
                            col = "1e90d9"
                        body.put(x, y, z, col, bright=(col == "ffffff"))
    elif name in ("Sharkron", "Sharkron2"):
        teal = (
            Ramp.from_hex("1c9ca3", "0a474d", "4cd6de", "9ef7fc")
            if name == "Sharkron"
            else Ramp.from_hex("2478bd", "0c345c", "58a8eb", "a3d8ff")
        )
        body.ellipsoid(0.0, cy, 0.0, 4.4, 4.2, 11.5, teal.mid)
        body.box(
            -3, 3, round(cy - 4), round(cy - 2), -8, 9, "a6f266"
        )  # lime-green Sharkron belly!
        body.tube(
            [(0.0, cy + 3.5, 1.0, 1.6), (0.0, cy + 8.5, -3.0, 0.8)], teal.light
        )  # dorsal fin
        body.tube([(0.0, cy, -10.5, 2.2), (0.0, cy + 4.5, -16.0, 0.9)], teal.light)
        body.tube([(0.0, cy, -10.5, 2.0), (0.0, cy - 3.5, -15.0, 0.9)], teal.dark)
        for s in (-1, 1):
            body.tube(
                [(s * 3.8, cy - 1.0, 3.0, 1.3), (s * 8.5, cy - 2.5, -1.5, 0.7)],
                teal.light,
            )
            body.put(s * 3, round(cy + 2), 9, "ffee38", bright=True)
    elif name == "ShadowFlameApparition":
        # Menacing horned purple-violet ghostly goblin skull with trailing violet ectoplasm!
        gh = Ramp.from_hex("7a42db", "33146e", "ad78ff", "dec4ff")
        body.ellipsoid(0.0, cy + 2.0, 4.0, 5.2, 5.4, 5.6, "c9c2d9")
        for s in (-1, 1):
            body.box(
                s * 2, s * 3, round(cy + 3), round(cy + 4), 9, 10, "ff42e8", bright=True
            )
            body.tube(
                [(s * 3.5, cy + 6.0, 4.0, 1.6), (s * 6.5, cy + 12.5, 0.5, 0.75)],
                gh.dark,
            )
        body.tube(
            [
                (0.0, cy + 1.5, 0.0, 4.8),
                (0.0, cy, -7.5, 3.6),
                (0.0, cy - 2.0, -14.5, 1.4),
            ],
            gh.light,
            bright=True,
        )
    elif name == "None2":
        # Classic bloodshot Wandering Eye with bright blue iris & red optic tendrils!
        body.ellipsoid(0.0, cy, 0.0, 7.2, 7.2, 7.2, "f2f0f5")
        body.ellipsoid(0.0, cy, 6.2, 3.6, 3.6, 1.8, "2878eb")
        body.ellipsoid(0.0, cy, 7.4, 1.6, 1.6, 1.0, "101218")
        for sx, sy in ((-2, 3), (3, -2), (-3, -3), (2, 3)):
            body.tube(
                [
                    (float(sx), cy + float(sy), -6.5, 1.1),
                    (float(sx * 1.4), cy + float(sy * 1.3), -13.0, 0.65),
                ],
                "d92828",
            )
    elif name == "None3":
        # Classic cute white Snowman with black top hat, carrot nose, red scarf & coal buttons!
        snow = Ramp.from_hex("dce8f2", "859cb0", "f2f8fc", "ffffff")
        body.ellipsoid(0.0, 5.5, 0.0, 6.0, 5.4, 6.0, snow.light)
        body.ellipsoid(0.0, 13.0, 0.0, 4.8, 4.4, 4.8, snow.light)
        body.ellipsoid(0.0, 20.0, 0.0, 3.8, 3.8, 3.8, snow.hi)
        body.box(-4, 4, 16, 17, -4, 4, "d92828")  # red scarf
        body.box(-1, 1, 19, 20, 4, 7, "ff7a14")  # carrot nose
        for s in (-1, 1):
            body.put(s * 2, 21, 4, "141418")
        for py in (11, 14):
            body.put(0, py, 5, "141418")
        body.box(-5, 5, 23, 24, -5, 5, "22242c", cut_xz=1)  # top hat brim
        body.box(-3, 3, 24, 29, -3, 3, "22242c")  # top hat crown
        body.box(-3, 3, 24, 25, -3, 4, "d92828")  # red hat ribbon
    elif name == "PalworldCattivaDistressed":
        # Cute pink curled-up Palworld Cattiva cat with cream tummy, pink ears & big blue eyes!
        pink = Ramp.from_hex("f288a8", "9e425e", "ffb3c9", "ffe0eb")
        body.ellipsoid(0.0, 6.5, 0.0, 6.2, 5.2, 7.6, pink.mid)
        body.ellipsoid(0.0, 6.0, 3.5, 4.4, 3.8, 3.6, "fff5e8")  # cream belly
        body.ellipsoid(0.0, 13.0, 4.5, 5.4, 5.0, 5.2, pink.light)
        for s in (-1, 1):
            body.tube(
                [(s * 3.8, 17.0, 4.0, 1.8), (s * 5.2, 21.5, 4.5, 0.7)], pink.mid
            )  # cat ears!
            body.box(s * 2, s * 3, 13, 15, 9, 10, "388cff")  # big blue anime eyes!
            body.put(s * 2, 15, 10, "ffffff", bright=True)
        body.tube(
            [(0.0, 6.0, -7.0, 1.8), (4.5, 9.0, -11.0, 1.5), (6.5, 12.5, -8.5, 1.2)],
            pink.mid,
        )  # curled cat tail
    elif name == "PalworldFoxsparksDistressed":
        # Cute orange fiery Palworld Foxsparks fox kit with glowing yellow flame mane & blazing tail!
        fox = Ramp.from_hex("eb681c", "8a2e08", "ff9442", "ffc88c")
        body.ellipsoid(0.0, 6.5, 0.0, 5.2, 4.6, 7.8, fox.mid)
        body.ellipsoid(0.0, 5.8, 2.5, 3.8, 3.4, 4.5, "fff2d4")  # cream chest
        # Glowing golden-yellow flame ruff mane!
        body.ellipsoid(0.0, 9.5, 5.0, 5.4, 4.4, 3.6, FIRE.hi, bright=True)
        body.ellipsoid(0.0, 13.5, 6.0, 4.6, 4.2, 4.8, fox.light)
        body.box(-2, 2, 11, 13, 10, 13, fox.hi)  # cute fox snout
        body.put(0, 13, 13, "18161a")  # nose tip
        for s in (-1, 1):
            body.tube(
                [(s * 3.2, 16.5, 5.0, 1.6), (s * 4.8, 21.5, 4.0, 0.65)], fox.dark
            )  # big fox ears!
            body.box(s * 2, s * 3, 14, 15, 10, 11, "18161a")
            for pz in (4.5, -4.5):
                body.tube(
                    [(s * 3.6, 5.0, pz, 1.5), (s * 3.6, 1.0, pz + 1.0, 1.1)], fox.dark
                )
        # Huge blazing fiery fox tail!
        body.tube(
            [(0.0, 7.0, -7.0, 2.8), (0.0, 13.5, -13.5, 3.6), (0.0, 19.0, -15.5, 1.4)],
            FIRE.light,
            bright=True,
        )
    else:  # TorchGod (NPC 664 — final boss! Iconic sacred glowing wooden Torch with blazing crown flame!)
        wood = Ramp.from_hex("7a4a24", "381e0c", "a6693a", "d49562")
        body.box(-2, 2, 0, 14, -2, 2, wood.mid)
        body.box(-3, 3, 13, 15, -3, 3, "4a4452")  # iron torch sconce collar
        # Blazing multi-layered sacred Torch God fire crown!
        body.ellipsoid(0.0, 19.0, 0.0, 5.2, 5.8, 5.2, FIRE.mid, bright=True)
        body.ellipsoid(0.0, 20.5, 0.0, 3.6, 4.8, 3.6, FIRE.light, bright=True)
        body.tube([(0.0, 22.0, 0.0, 3.0), (0.0, 29.5, 0.0, 1.0)], FIRE.hi, bright=True)
        for ang in (0, 90, 180, 270):
            a = math.radians(ang)
            body.tube(
                [
                    (math.cos(a) * 3.5, 19.0, math.sin(a) * 3.5, 1.5),
                    (math.cos(a) * 5.2, 25.0, math.sin(a) * 5.2, 0.7),
                ],
                FIRE.light,
                bright=True,
            )
    return rig


def build_enemy_d12(name: str) -> tuple[CharacterRig, float]:
    worm_prefixes = (
        "Devourer",
        "GiantWorm",
        "BoneSerpent",
        "Wyvern",
        "Digger",
        "Seeker",
        "Leech",
        "DuneSplicer",
        "TombCrawler",
        "BloodEel",
    )
    if name.startswith(worm_prefixes):
        vox = (
            0.044
            if name.startswith(("Wyvern", "DuneSplicer", "Seeker", "Digger"))
            else 0.036
        )
        return _build_worm_or_wyvern(name), vox
    vox = (
        0.030
        if name
        in (
            "BurningSphere",
            "ChaosBall",
            "ChaosBallTim",
            "WaterSphere",
            "VileSpit",
            "VileSpitEaterOfWorlds",
            "Spore",
        )
        else 0.038
    )
    return _build_minion_hazard_or_crossover(name), vox


def main() -> None:
    argv = sys.argv[1:]
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]
    OUT.mkdir(parents=True, exist_ok=True)
    TORCH_OUT.mkdir(parents=True, exist_ok=True)
    if "--render-only" in argv:
        render_enemy_batch_previews(
            OUT,
            [e for e in ENEMIES_D12 if e[0] != "TorchGod"],
            tag="d12",
            title="Batch D12 — Final 55 Worms, Wyvern, Minions & Crossovers",
        )
        render_enemy_batch_previews(
            TORCH_OUT,
            [e for e in ENEMIES_D12 if e[0] == "TorchGod"],
            tag="torchgod",
            title="Final Boss — TorchGod (NPC 664)",
        )
        return
    for name, _, _, _ in ENEMIES_D12:
        rig, vox = build_enemy_d12(name)
        rig.export_blender(OUT, voxel_size=vox, save_blend=True)
        print(
            f"Exported Enemy D12: {name} ({sum(len(p.cells) for p in rig.parts)} voxels)",
            flush=True,
        )
    # 55 enemies for pack_enemies.gd
    enemy_names = [e[0] for e in ENEMIES_D12 if e[0] != "TorchGod"]
    (OUT / "manifest.json").write_text(json.dumps(enemy_names, indent=2))
    # 1 boss (TorchGod) for pack_bosses.gd -> src/entities/bosses/models/TorchGod.scn
    shutil.copy2(OUT / "TorchGod.glb", TORCH_OUT / "TorchGod.glb")
    (TORCH_OUT / "manifest.json").write_text(json.dumps(["TorchGod"], indent=2))
    print(
        f"Built {len(ENEMIES_D12)} Batch D12 NPCs ({len(enemy_names)} enemies + TorchGod boss) in {OUT}",
        flush=True,
    )


if __name__ == "__main__":
    main()
