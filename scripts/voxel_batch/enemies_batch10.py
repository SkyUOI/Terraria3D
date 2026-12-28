"""Batch D10 — 37 Martian Madness (13) & Old One's Army DD2 (24) Invasion Enemies.

Includes:
- 13 Martian Madness: BrainScrambler, RayGunner, MartianOfficer, ForceBubble,
  GrayGrunt, MartianEngineer, MartianTurret, MartianDrone, GigaZapper,
  ScutlixRider, Scutlix, MartianProbe, MartianWalker.
- 24 Old One's Army (DD2): DD2AttackerTest, DD2GoblinT1..T3, DD2GoblinBomberT1..T3,
  DD2WyvernT1..T3, DD2JavelinstT1..T3, DD2SkeletonT1/T3, DD2WitherBeastT2/T3,
  DD2DrakinT2/T3, DD2KoboldWalkerT2/T3, DD2KoboldFlyerT2/T3, DD2LightningBugT3.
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

OUT = ROOT / ".godot/batch-d10-enemies"

ENEMIES_D10: list[tuple[str, int, int, int]] = [
    # 13 Martian Madness
    ("BrainScrambler", 381, 9, 0),
    ("RayGunner", 382, 9, 0),
    ("MartianOfficer", 383, 9, 0),
    ("ForceBubble", 384, 1, 0),
    ("GrayGrunt", 385, 9, 0),
    ("MartianEngineer", 386, 11, 0),
    ("MartianTurret", 387, 2, 0),
    ("MartianDrone", 388, 2, 0),
    ("GigaZapper", 389, 9, 0),
    ("ScutlixRider", 390, 5, 0),
    ("Scutlix", 391, 6, 0),
    ("MartianProbe", 399, 8, 0),
    ("MartianWalker", 520, 8, 0),
    # 24 Old One's Army (DD2)
    ("DD2AttackerTest", 547, 1, 0),
    ("DD2GoblinT1", 552, 14, 0),
    ("DD2GoblinT2", 553, 14, 0),
    ("DD2GoblinT3", 554, 14, 0),
    ("DD2GoblinBomberT1", 555, 17, 0),
    ("DD2GoblinBomberT2", 556, 17, 0),
    ("DD2GoblinBomberT3", 557, 17, 0),
    ("DD2WyvernT1", 558, 5, 0),
    ("DD2WyvernT2", 559, 5, 0),
    ("DD2WyvernT3", 560, 5, 0),
    ("DD2JavelinstT1", 561, 14, 0),
    ("DD2JavelinstT2", 562, 14, 0),
    ("DD2JavelinstT3", 563, 14, 0),
    ("DD2SkeletonT1", 566, 9, 0),
    ("DD2SkeletonT3", 567, 9, 0),
    ("DD2WitherBeastT2", 568, 17, 0),
    ("DD2WitherBeastT3", 569, 17, 0),
    ("DD2DrakinT2", 570, 16, 0),
    ("DD2DrakinT3", 571, 16, 0),
    ("DD2KoboldWalkerT2", 572, 18, 0),
    ("DD2KoboldWalkerT3", 573, 18, 0),
    ("DD2KoboldFlyerT2", 574, 10, 0),
    ("DD2KoboldFlyerT3", 575, 10, 0),
    ("DD2LightningBugT3", 578, 4, 0),
]

HUMANOID_D10 = {
    "BrainScrambler",
    "RayGunner",
    "MartianOfficer",
    "GrayGrunt",
    "MartianEngineer",
    "GigaZapper",
    "ScutlixRider",
    "DD2GoblinT1",
    "DD2GoblinT2",
    "DD2GoblinT3",
    "DD2GoblinBomberT1",
    "DD2GoblinBomberT2",
    "DD2GoblinBomberT3",
    "DD2JavelinstT1",
    "DD2JavelinstT2",
    "DD2JavelinstT3",
    "DD2SkeletonT1",
    "DD2SkeletonT3",
    "DD2KoboldWalkerT2",
    "DD2KoboldWalkerT3",
}
WINGED_D10 = {
    "DD2WyvernT1",
    "DD2WyvernT2",
    "DD2WyvernT3",
    "DD2KoboldFlyerT2",
    "DD2KoboldFlyerT3",
    "DD2LightningBugT3",
}

MARTIAN_GREEN = Ramp.from_hex("829e38", "3c4c16", "b2cf5c", "e0f598")
MARTIAN_GRAY = Ramp.from_hex("9ca4b0", "484d57", "cbd4e3", "f2f6fc")
MARTIAN_CYAN = Ramp.from_hex("38b8f0", "125882", "85e0ff", "d9f7ff")
CHROME = Ramp.from_hex("8892a3", "3e4452", "bac4d6", "ebf2fc")
GOBLIN_DD2 = Ramp.from_hex("4e8c34", "204214", "7cc458", "b8f092")
DARK_BOOTS = Ramp.from_hex("2e2c34", "141318", "4d4957", "6e687a")


def _build_martian_machine_or_beast(name: str) -> CharacterRig:
    """Build ForceBubble, MartianTurret, MartianDrone, Scutlix, MartianProbe & MartianWalker."""
    rig = CharacterRig(name)
    body = rig.add_part("Body", (0.0, 0.0, 0.0))

    if name == "ForceBubble":
        # Glowing cyan Martian energy force-shield hollow geodesic shell!
        cy = 14.0
        for x in range(-10, 11):
            for y in range(4, 25):
                for z in range(-10, 11):
                    r = math.sqrt(x * x + (y - cy) ** 2 + z * z)
                    if 8.5 <= r <= 10.0 and (
                        (abs(x) <= 1 or abs(y - round(cy)) <= 1 or abs(z) <= 1)
                        or (x + y + z) % 3 == 0
                    ):
                        body.put(
                            x,
                            y,
                            z,
                            MARTIAN_CYAN.hi if r > 9.4 else MARTIAN_CYAN.mid,
                            bright=True,
                        )
    elif name == "MartianTurret":
        # Tripod Tesla coil turret with glowing electric rings & chrome ball!
        for ang in (0, 120, 240):
            a = math.radians(ang)
            body.tube(
                [
                    (0.0, 6.0, 0.0, 1.5),
                    (math.cos(a) * 6.5, 0.8, math.sin(a) * 6.5, 1.1),
                ],
                CHROME.dark,
            )
        body.tube([(0.0, 5.0, 0.0, 2.2), (0.0, 20.0, 0.0, 1.4)], CHROME.mid)
        for py in (9, 13, 17):
            body.rounded_layer(
                py, 4.6, 4.6, 4.6, MARTIAN_CYAN.hi, bright=True, power=2.0
            )
        body.ellipsoid(0.0, 22.5, 0.0, 3.8, 3.8, 3.8, CHROME.hi)
    elif name == "MartianDrone":
        # Sleek silver-and-cyan Martian attack drone with glowing cyan jet!
        body.ellipsoid(0.0, 10.0, 0.0, 5.6, 3.4, 9.5, CHROME.light)
        body.ellipsoid(0.0, 12.2, 1.5, 3.6, 2.2, 4.5, MARTIAN_CYAN.hi, bright=True)
        for s in (-1, 1):
            body.box(s * 5, s * 11, 9, 10, -4, 3, CHROME.mid)
            body.box(s * 10, s * 12, 9, 12, -5, 1, MARTIAN_CYAN.hi, bright=True)
        body.ellipsoid(0.0, 10.0, -10.0, 2.4, 2.2, 2.4, "48e0ff", bright=True)
    elif name == "Scutlix":
        # Emerald-green 6-legged alien mount with twin tall eyestalks & spiky spine!
        sc = Ramp.from_hex("1e8c58", "0a4228", "48c488", "8ef5c2")
        body.ellipsoid(0.0, 8.5, 0.0, 6.4, 4.8, 10.5, sc.mid)
        body.box(-3, 3, 4, 7, -8, 8, sc.hi)  # bright mint belly
        for s in (-1, 1):
            # Iconic twin waving tall eyestalks!
            body.tube(
                [
                    (s * 2.5, 11.5, 9.5, 1.2),
                    (s * 4.5, 17.0, 13.0, 1.0),
                    (s * 4.5, 19.5, 14.5, 2.0),
                ],
                sc.light,
            )
            body.put(round(s * 4.5), 20, 16, "ffee38", bright=True)
            for pz in (6, 0, -6):
                body.tube(
                    [
                        (s * 5.5, 7.0, float(pz), 1.4),
                        (s * 9.0, 1.0, float(pz + 1), 1.0),
                    ],
                    sc.dark,
                )
        body.tube(
            [(0.0, 8.5, -9.5, 2.2), (0.0, 13.0, -17.5, 0.9)], sc.mid
        )  # scorpion tail
    elif name == "MartianProbe":
        # Floating chrome UFO scanning probe dish with glowing electric-blue canopy & green/red scanner!
        body.tube([(0.0, 2.0, 0.0, 1.0), (0.0, 15.0, 0.0, 1.0)], CHROME.dark)
        body.ellipsoid(0.0, 17.5, 0.0, 7.6, 2.6, 7.6, CHROME.mid)
        body.rounded_layer(18, 7.8, 7.8, 7.8, "1e90eb", bright=False, power=2.0)
        body.ellipsoid(0.0, 20.0, 0.0, 4.4, 2.8, 4.4, "28b4f5", bright=False)
        body.ellipsoid(
            0.0, 15.8, 0.0, 3.2, 2.0, 3.2, "38eb6e", bright=True
        )  # glowing scanner lens
    else:  # MartianWalker (towering 3-legged War-of-the-Worlds saucer tripod!)
        for ang in (30, 150, 270):
            a = math.radians(ang)
            body.tube(
                [
                    (math.cos(a) * 4.0, 24.0, math.sin(a) * 4.0, 1.4),
                    (math.cos(a) * 9.5, 12.0, math.sin(a) * 9.5, 1.2),
                    (math.cos(a) * 8.0, 1.0, math.sin(a) * 8.0, 1.3),
                ],
                CHROME.dark,
            )
        body.ellipsoid(0.0, 26.0, 0.0, 9.6, 4.0, 9.6, CHROME.mid)
        body.ellipsoid(0.0, 29.8, 0.0, 5.8, 3.8, 5.8, "249ef0", bright=False)
        body.ellipsoid(
            0.0, 29.5, 1.0, 2.5, 2.5, 2.5, "84cc4a"
        )  # alien pilot silhouette!
        body.box(-3, 3, 24, 26, 8, 10, "ff6e1c", bright=True)  # front laser cannon eye
    return rig


def _build_dd2_beast_or_flyer(name: str) -> CharacterRig:
    """Build DD2AttackerTest, DD2WyvernT1..T3, DD2WitherBeastT2/T3, DD2DrakinT2/T3, DD2KoboldFlyerT2/T3, DD2LightningBugT3."""
    rig = CharacterRig(name)
    body = rig.add_part("Body", (0.0, 0.0, 0.0))

    if name == "DD2AttackerTest":
        twig = Ramp.from_hex("80643e", "3d2e1a", "ab895a", "d4b282")
        body.ellipsoid(
            0.0,
            9.0,
            0.0,
            7.6,
            7.6,
            7.6,
            lambda x, y, z: twig.mid if (x + y + z) % 2 == 0 else twig.dark,
        )
    elif name.startswith("DD2Wyvern"):
        col = {
            "DD2WyvernT1": Ramp.from_hex("c43888", "5c1440", "f26cb8", "ffb3de"),
            "DD2WyvernT2": Ramp.from_hex("2894bd", "10425c", "5cc8f2", "a8ebff"),
            "DD2WyvernT3": Ramp.from_hex("bd2e28", "59100e", "eb5c4c", "ff998c"),
        }[name]
        cy = 11.0
        body.ellipsoid(0.0, cy, 0.0, 4.8, 4.4, 8.6, col.mid)
        body.ellipsoid(0.0, cy + 3.0, 8.5, 3.8, 3.6, 4.4, col.light)
        for s in (-1, 1):
            body.put(s * 2, round(cy + 4), 11, "ffee38", bright=True)
            body.tube(
                [(s * 2.5, cy + 5.5, 7.0, 1.0), (s * 4.5, cy + 9.0, 4.5, 0.55)], col.hi
            )
        body.tube([(0.0, cy, -8.0, 2.0), (0.0, cy + 2.0, -16.5, 0.8)], col.dark)
        wing_r = VoxelPart("WingR", (4.5, cy + 2.0, 0.0))
        for dx in range(15):
            t = dx / 14.0
            wx = 5 + dx
            top_y = cy + 2.5 + 10.0 * (t**0.85)
            bot_y = cy - 2.5 + 5.0 * t + abs(math.sin(t * math.pi * 2.0)) * 2.0
            wz = -1 - round(t * 5.0)
            for wy in range(round(bot_y), round(top_y) + 1):
                wing_r.put(wx, wy, wz, col.hi if wy >= round(top_y) - 1 else col.mid)
        rig.add_mirrored_pair("Wing", wing_r)
    elif name.startswith("DD2WitherBeast"):
        hide = Ramp.from_hex("6b489e", "2e1c4d", "9a72d4", "cca8ff")
        crys = Ramp.from_hex("d924b8", "6e0c5c", "ff66e6", "ffb8f5")
        # Hulking quadruped Wither Beast with glowing magenta crystal spine!
        body.ellipsoid(0.0, 10.5, 0.0, 7.6, 6.2, 10.5, hide.mid)
        body.ellipsoid(0.0, 11.5, 10.0, 5.0, 4.8, 4.6, hide.light)
        for pz in (-6, -2, 2, 6):
            body.tube(
                [(0.0, 15.0, float(pz), 2.2), (0.0, 22.0, float(pz - 1), 0.9)],
                crys.hi,
                bright=True,
            )
        for s in (-1, 1):
            body.box(s * 2, s * 3, 12, 13, 13, 14, "ff66e6", bright=True)
            for pz in (6, -6):
                body.tube(
                    [(s * 5.8, 8.5, float(pz), 2.2), (s * 6.2, 1.2, float(pz), 1.8)],
                    hide.dark,
                )
    elif name.startswith("DD2Drakin"):
        skin = (
            Ramp.from_hex("c47824", "5c340a", "f2a84c", "ffd88c")
            if name == "DD2DrakinT2"
            else Ramp.from_hex("6338a8", "2b1452", "9466de", "c7a3ff")
        )
        # Upright dinosaur-like Drakin fire-spitter!
        body.ellipsoid(0.0, 10.5, 0.0, 5.4, 5.6, 8.8, skin.mid)
        body.tube([(0.0, 13.5, 6.5, 3.6), (0.0, 18.5, 11.5, 3.4)], skin.light)
        body.box(-3, 3, 16, 20, 13, 18, skin.light)  # dragon snout
        for s in (-1, 1):
            body.put(s * 3, 19, 14, "ffee38", bright=True)
            body.tube([(s * 4.0, 8.5, -1.0, 2.2), (s * 4.5, 1.2, 0.5, 1.6)], skin.dark)
        body.tube([(0.0, 10.0, -8.0, 2.8), (0.0, 8.0, -18.0, 1.0)], skin.mid)
    elif name.startswith("DD2KoboldFlyer"):
        kob = Ramp.from_hex("8c8544", "423e1c", "b8b068", "e3dc96")
        glider = Ramp.from_hex("7a4e24", "3b220c", "ab723c", "d49c66")
        body.ellipsoid(0.0, 9.0, 0.0, 4.4, 4.2, 7.6, kob.mid)
        body.ellipsoid(0.0, 10.0, 8.0, 3.6, 3.4, 4.6, kob.light)
        body.box(-3, 3, 12, 17, -4, 4, "c42424")  # explosive red keg!
        for s in (-1, 1):
            body.put(s * 2, 11, 11, "ffee38", bright=True)
        wing_r = VoxelPart("WingR", (4.5, 16.0, 0.0))
        for dx in range(16):
            t = dx / 15.0
            wx = 5 + dx
            top_y = 16.5 + 3.0 * math.sin(t * math.pi)
            bot_y = 14.5 - 1.0 * t
            for pz in range(-5, 5):
                wing_r.put(
                    wx, round(top_y), pz, glider.hi if pz in (-5, 4) else glider.mid
                )
        rig.add_mirrored_pair("Wing", wing_r)
    else:  # DD2LightningBugT3
        bug = Ramp.from_hex("4e34a8", "201252", "8062e0", "ba9eff")
        cy = 10.0
        body.ellipsoid(0.0, cy, 2.0, 4.8, 4.6, 5.2, bug.mid)
        body.ellipsoid(
            0.0, cy - 1.0, -5.5, 4.2, 4.0, 5.0, "d938ff", bright=True
        )  # glowing lightning tail!
        for s in (-1, 1):
            body.box(
                s * 3, s * 4, round(cy + 1), round(cy + 3), 5, 7, "ff52c4", bright=True
            )
        wing_r = VoxelPart("WingR", (4.5, cy + 3.0, 0.0))
        for dx in range(13):
            t = dx / 12.0
            wx = 5 + dx
            top_y = cy + 3.5 + 7.5 * math.sin(t * math.pi * 0.78)
            bot_y = cy + 1.5 + 2.0 * t
            wz = -round(t * 4.5)
            for wy in range(round(bot_y), round(top_y) + 1):
                wing_r.put(
                    wx,
                    wy,
                    wz,
                    MARTIAN_CYAN.hi if wy >= round(top_y) - 1 else MARTIAN_CYAN.mid,
                    bright=True,
                )
        rig.add_mirrored_pair("Wing", wing_r)
    return rig


def _build_humanoid_d10(name: str) -> CharacterRig:
    """Build all 20 articulated humanoid Martian & DD2 soldiers with ArmL/ArmR/LegL/LegR."""
    rig = CharacterRig(name)
    head_y, torso_bot, torso_top, leg_top = 26, 12, 25, 13
    is_burly = name.startswith("DD2Javelinst")
    arm_x_in = 7 if is_burly else 6
    head_pivot = (0.0, float(head_y), 0.0)
    face = rig.add_part("Head", head_pivot)
    tunic = rig.add_part("Torso", (0.0, float(torso_bot), 0.0))

    skin = MARTIAN_GREEN
    shirt = MARTIAN_GREEN
    pants = MARTIAN_GREEN
    boot = DARK_BOOTS
    sleeve_end = 18

    if name in (
        "BrainScrambler",
        "RayGunner",
        "MartianOfficer",
        "GrayGrunt",
        "MartianEngineer",
        "GigaZapper",
        "ScutlixRider",
    ):
        skin = MARTIAN_GRAY if name == "GrayGrunt" else MARTIAN_GREEN
        if name == "MartianOfficer":
            suit = Ramp.from_hex("9e4238", "4a1c18", "cc665c", "f29990")
        elif name == "GigaZapper":
            suit = Ramp.from_hex("4a5061", "1e2129", "737b94", "a3adc7")
        elif name == "MartianEngineer":
            suit = Ramp.from_hex("647834", "2e3814", "90ab52", "bfdb7c")
        else:
            suit = skin
        shirt, pants, boot = suit, suit, DARK_BOOTS
        build_humanoid_head(face, head_y, skin, "121418")
        for coord in [k for k in face.cells if abs(k[0]) >= 7]:
            face.cells.pop(coord, None)
        # Classic big almond black alien eyes!
        for s in (-1, 1):
            face.box(s * 2, s * 4, head_y + 4, head_y + 6, 6, 7, "101218")
        if name == "BrainScrambler":
            # Huge iconic translucent cyan glass dome bubble helmet!
            helm = rig.add_part("Helmet", head_pivot)
            for py in range(head_y + 1, head_y + 18):
                u = (py - head_y) / 17.0
                r = 9.2 * math.sin(max(0.15, min(1.0, u)) * math.pi * 0.88)
                if r >= 2.2:
                    helm.rounded_layer(
                        py,
                        r,
                        r,
                        r,
                        "42c4f5" if py >= head_y + 14 else "1b82cc",
                        power=2.0,
                    )
            helm.box(-5, 5, head_y + 3, head_y + 10, 7, 9, "2ba8eb")
            helm.box(-3, 3, head_y + 5, head_y + 8, 8, 9, "7ae4ff")
        elif name in (
            "MartianOfficer",
            "MartianEngineer",
            "GigaZapper",
        ):
            helm = rig.add_part("Helmet", head_pivot)
            for py in range(head_y + 1, head_y + 16):
                u = (py - head_y) / 15.0
                r = (
                    8.0
                    if u < 0.7
                    else 8.0 * math.sqrt(max(0.0, 1.0 - ((u - 0.7) / 0.32) ** 2))
                )
                if r >= 1.5:
                    helm.rounded_layer(
                        py,
                        r,
                        r,
                        r,
                        "1f90e0" if py >= head_y + 12 else suit.mid,
                        power=2.2,
                    )
            # Vivid electric-blue space visor (avoids ACES blowout to white!)
            helm.box(-5, 5, head_y + 3, head_y + 8, 6, 8, "1274cc")
            helm.box(-3, 3, head_y + 4, head_y + 7, 7, 9, "3cc4ff")
        build_torso(tunic, torso_bot, torso_top, suit, belt=DARK_BOOTS, buckle="28a8f0")
        if name in ("MartianOfficer", "MartianEngineer"):
            tunic.box(-4, 4, torso_bot + 3, torso_top + 1, -9, -5, CHROME.mid)
            tunic.box(-2, 2, torso_top, torso_top + 3, -8, -6, "28b4f5", bright=True)
    elif name.startswith("DD2Goblin"):
        is_bomber = "Bomber" in name
        tier = int(name[-1])
        armor = [
            Ramp.from_hex("646d7a", "2c3038", "8f9bad", "bfcbe0"),
            Ramp.from_hex("48638c", "1e2c42", "7294c4", "a6c4f0"),
            Ramp.from_hex("967a32", "473812", "c9a852", "fae088"),
        ][tier - 1]
        skin = GOBLIN_DD2
        shirt, pants, boot = armor, armor, DARK_BOOTS
        build_humanoid_head(face, head_y, skin, "ffee38")
        for s in (-1, 1):
            face.tube(
                [
                    (s * 6.0, head_y + 5.0, 0.0, 1.3),
                    (s * 11.0, head_y + 7.5, -1.5, 0.65),
                ],
                skin.light,
            )
        if is_bomber:
            face.box(
                -1, 1, head_y + 11, head_y + 15, -4, 4, "ff6e1c", bright=True
            )  # bomber Mohawk
        build_torso(
            tunic, torso_bot, torso_top, armor, belt=DARK_BOOTS, buckle="d9aa24"
        )
    elif name.startswith("DD2Javelinst"):
        skin = Ramp.from_hex("7a8238", "383d16", "a8b358", "d6e08c")
        vest = Ramp.from_hex("7a4e24", "3b220c", "a66e3a", "cf9660")
        shirt, pants, boot = vest, vest, DARK_BOOTS
        build_humanoid_head(face, head_y, skin, "ffee38")
        for s in (-1, 1):
            face.tube(
                [
                    (s * 6.0, head_y + 5.0, 0.0, 1.4),
                    (s * 10.5, head_y + 7.0, -1.5, 0.7),
                ],
                skin.light,
            )
        build_torso(
            tunic, torso_bot, torso_top, skin, coat=vest, belt=DARK_BOOTS, burly=True
        )
    elif name.startswith("DD2Skeleton"):
        bone = Ramp.from_hex("cca3a3", "6e4c52", "e8c8c8", "f7e4e4")
        skin, shirt, pants, boot = bone, bone, bone, bone
        sleeve_end = 25
        build_humanoid_head(face, head_y, bone, "ff3838")
        for coord in [k for k in face.cells if abs(k[0]) >= 7]:
            face.cells.pop(coord, None)
        for s in (-1, 1):
            face.box(s * 2, s * 3, head_y + 4, head_y + 5, 6, 7, "181014")
        build_torso(tunic, torso_bot, torso_top, bone, belt=DARK_BOOTS)
        for py in (torso_bot + 3, torso_bot + 6, torso_bot + 9):
            tunic.box(-4, 4, py, py, 3, 5, bone.dark)  # sculpted rib gaps!
    else:  # DD2KoboldWalkerT2/T3
        kob = Ramp.from_hex("8c8544", "423e1c", "b8b068", "e3dc96")
        skin, shirt, pants, boot = kob, kob, kob, DARK_BOOTS
        sleeve_end = 25
        build_humanoid_head(face, head_y, kob, "ffee38")
        face.box(-3, 3, head_y + 2, head_y + 5, 6, 10, kob.light)  # kobold snout
        build_torso(tunic, torso_bot, torso_top, kob, belt=DARK_BOOTS)
        # Huge red explosive barrel strapped to back!
        tunic.ellipsoid(0.0, torso_bot + 7.5, -8.5, 5.2, 6.8, 5.2, "c92424")
        tunic.box(-5, 5, torso_bot + 4, torso_bot + 5, -13, -4, "242428")
        tunic.box(-5, 5, torso_bot + 10, torso_bot + 11, -13, -4, "242428")

    arm_r = build_arm_right(
        14, 24, shirt, skin, x_inner=arm_x_in, sleeve_end_y=sleeve_end
    )
    arm_r_part, _arm_l = rig.add_mirrored_pair("Arm", arm_r)
    if name in ("RayGunner", "GigaZapper", "ScutlixRider"):
        arm_r_part.box(arm_x_in + 1, arm_x_in + 3, 13, 16, 2, 13, CHROME.mid)
        arm_r_part.box(
            arm_x_in + 1, arm_x_in + 3, 14, 15, 13, 15, MARTIAN_CYAN.hi, bright=True
        )
    elif name.startswith("DD2Javelinst"):
        arm_r_part.tube(
            [(arm_x_in + 2.0, 6.0, -2.0, 0.75), (arm_x_in + 2.0, 32.0, 8.0, 0.75)],
            "7a4e24",
        )
        arm_r_part.box(arm_x_in + 1, arm_x_in + 3, 31, 36, 7, 10, CHROME.hi)
    elif "Bomber" in name:
        arm_r_part.ellipsoid(
            arm_x_in + 2.0, 15.0, 6.0, 2.8, 2.8, 2.8, "ff7a14", bright=True
        )
    leg_r = build_leg_right(leg_top, pants, boot)
    rig.add_mirrored_pair("Leg", leg_r)
    return rig


def build_enemy_d10(name: str) -> tuple[CharacterRig, float]:
    if name in HUMANOID_D10:
        return _build_humanoid_d10(name), VOXEL
    if name in (
        "ForceBubble",
        "MartianTurret",
        "MartianDrone",
        "Scutlix",
        "MartianProbe",
        "MartianWalker",
    ):
        vox = 0.050 if name == "MartianWalker" else 0.038
        return _build_martian_machine_or_beast(name), vox
    vox = 0.044 if name.startswith(("DD2WitherBeast", "DD2Drakin")) else 0.036
    return _build_dd2_beast_or_flyer(name), vox


def main() -> None:
    argv = sys.argv[1:]
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]
    OUT.mkdir(parents=True, exist_ok=True)
    if "--render-only" in argv:
        render_enemy_batch_previews(
            OUT,
            ENEMIES_D10,
            tag="d10",
            title="Batch D10 — 37 Martian Madness & Old One's Army Enemies",
        )
        return
    for name, _, _, _ in ENEMIES_D10:
        rig, vox = build_enemy_d10(name)
        rig.export_blender(OUT, voxel_size=vox, save_blend=True)
        print(
            f"Exported Enemy D10: {name} ({sum(len(p.cells) for p in rig.parts)} voxels)",
            flush=True,
        )
    (OUT / "manifest.json").write_text(
        json.dumps([e[0] for e in ENEMIES_D10], indent=2)
    )
    print(f"Built {len(ENEMIES_D10)} Batch D10 enemies in {OUT}", flush=True)


if __name__ == "__main__":
    main()
