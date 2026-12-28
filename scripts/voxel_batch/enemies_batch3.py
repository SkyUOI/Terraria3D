"""Batch D3 — 36 Goblin Army (7) & Classic/Dungeon Skeletons & Casters (29) 3D Models.

Uses the 0.041m 2x high-craft articulated humanoid rig (ArmL/ArmR/LegL/LegR)
with baked corner AO, bespoke helmets/hoods/robes/weapons/skulls, plus the
3 floating Dungeon skulls/spirits (CursedSkull, GiantCursedSkull, DungeonSpirit).

Outputs ONLY to .godot/batch-d3-enemies/ for visual approval before packing.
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
    build_beard,
    build_hair_cap,
    build_hat,
    build_humanoid_head,
    build_leg_right,
    build_torso,
)

OUT = ROOT / ".godot/batch-d3-enemies"

STD_LEG_TOP = 13
STD_TORSO_BOT = 12
STD_TORSO_TOP = 25
STD_HEAD_Y = 26

SHORT_LEG_TOP = 11
SHORT_TORSO_BOT = 10
SHORT_TORSO_TOP = 22
SHORT_HEAD_Y = 23

# (InternalName, vanilla_npc_id, vanilla_frame_count) — all 36 Batch D3 enemies
ENEMIES_D3: list[tuple[str, int, int]] = [
    # 7 Classic Goblin Army
    ("GoblinPeon", 26, 16),
    ("GoblinThief", 27, 16),
    ("GoblinWarrior", 28, 16),
    ("GoblinSorcerer", 29, 3),
    ("GoblinScout", 73, 16),
    ("GoblinArcher", 111, 21),
    ("GoblinSummoner", 471, 20),
    # 19 Classic Underground, Biome & Halloween Skeletons
    ("Skeleton", 21, 15),
    ("UndeadMiner", 44, 15),
    ("ArmoredSkeleton", 77, 15),
    ("SkeletonArcher", 110, 20),
    ("UndeadViking", 167, 15),
    ("ArmoredViking", 197, 15),
    ("HeadacheSkeleton", 201, 15),
    ("MisassembledSkeleton", 202, 15),
    ("PantlessSkeleton", 203, 16),
    ("SkeletonTopHat", 322, 16),
    ("SkeletonAstonaut", 323, 15),
    ("SkeletonAlien", 324, 16),
    ("BoneThrowingSkeleton", 449, 19),
    ("BoneThrowingSkeleton2", 450, 19),
    ("BoneThrowingSkeleton3", 451, 19),
    ("BoneThrowingSkeleton4", 452, 20),
    ("GreekSkeleton", 481, 19),
    ("SporeSkeleton", 635, 16),
    ("LibrarianSkeleton", 693, 3),
    # 10 Pre-Hardmode Dungeon Bones, Casters & Floating Skulls
    ("AngryBones", 31, 15),
    ("AngryBonesBig", 294, 16),
    ("AngryBonesBigMuscle", 295, 15),
    ("AngryBonesBigHelmet", 296, 15),
    ("DarkCaster", 32, 6),
    ("Tim", 45, 3),
    ("RuneWizard", 172, 3),
    ("CursedSkull", 34, 3),
    ("GiantCursedSkull", 289, 6),
    ("DungeonSpirit", 288, 3),
]

# Shared palettes
GOBLIN_OLIVE = Ramp.from_hex("7ca352", "3d5924", "a2cc74", "c8eb9e")
GOBLIN_TEAL = Ramp.from_hex("58a8a8", "24595e", "84d4d4", "b8f2f2")
GOBLIN_SORC = Ramp.from_hex("a6b848", "546118", "cce06c", "e8f59e")
BONE = Ramp.from_hex("ccc4b0", "6e6656", "e8e0cc", "fcf8ec")
BONE_MOSS = Ramp.from_hex("a8b38c", "545c42", "c9d4ab", "e6f0cc")
BONE_SPORE = Ramp.from_hex("b4bcd4", "5c647d", "d6def2", "f2f6ff")
STEEL = Ramp.from_hex("8c96a6", "404754", "b8c2d4", "e4ecf7")
GOLD_ARMOR = Ramp.from_hex("d9aa24", "755208", "ffd24c", "fff2a6")
DARK_BOOTS = Ramp.from_hex("36302a", "1a1714", "524940", "6e6256")
LEATHER = Ramp.from_hex("754e2e", "3b2412", "9c6c44", "bf8e64")


def _add_goblin_ears(face: VoxelPart, head_y: int, skin: Ramp) -> None:
    """Long pointed Terraria goblin ears jutting outward & slightly up!"""
    for s in (-1, 1):
        face.tube(
            [
                (s * 6.0, head_y + 5.0, 0.0, 1.4),
                (s * 9.5, head_y + 6.5, -1.0, 1.1),
                (s * 12.2, head_y + 8.0, -2.0, 0.7),
            ],
            lambda x, y, z, t: skin.hi if t > 0.65 else skin.mid,
        )


def _add_skull_features(
    face: VoxelPart,
    head_y: int,
    *,
    eye_glow: str | None = "ff2e28",
    big_skull: bool = False,
) -> None:
    """Carve Terraria skeleton eye sockets, nasal cavity & grinning bone teeth!"""
    z_f = 7 if big_skull else 6
    for s in (-1, 1):
        for ex in (2, 3):
            for ey in (4, 5):
                face.put(s * ex, head_y + ey, z_f, "141010")
        if eye_glow:
            face.put(s * 3, head_y + 5, z_f, eye_glow, bright=True)
    # Dark nasal triangle & chattering bone teeth
    face.put(0, head_y + 3, z_f, "1c1614")
    for mx in (-3, -2, -1, 0, 1, 2, 3):
        face.put(mx, head_y + 1, z_f, "f2ece0" if mx % 2 == 0 else "221c18")


def _add_bare_skeleton_legs(rig: CharacterRig, leg_top: int, bone: Ramp) -> None:
    """Thin exposed bone femurs/tibias with knee knobs for PantlessSkeleton!"""
    leg_r = VoxelPart("LegR", (3.0, float(leg_top), 0.0))
    # Hip pelvis band + slender femur & tibia bone shaft
    leg_r.box(1, 5, leg_top - 2, leg_top, -2, 2, bone.mid)
    leg_r.tube(
        [(3.0, leg_top - 1.5, 0.0, 1.25), (3.0, 1.5, 0.0, 1.15)],
        lambda x, y, z, t: bone.hi if y in (leg_top // 2, 1) else bone.mid,
    )
    leg_r.box(2, 4, 0, 1, -1, 4, bone.dark)
    rig.add_mirrored_pair("Leg", leg_r)


def _add_bow_in_hand(arm_r: VoxelPart, arm_x_in: int, hand_y: int) -> None:
    """Curved wooden bow + bowstring held forward by GoblinArcher / SkeletonArcher."""
    cx = arm_x_in + 2.0
    wood = Ramp.from_hex("804e20", "42240a", "ab6e34", "d49658")
    arm_r.tube(
        [
            (cx, hand_y - 6.0, 2.5, 0.8),
            (cx, hand_y - 2.0, 6.2, 0.95),
            (cx, hand_y + 2.0, 7.2, 1.05),
            (cx, hand_y + 6.0, 6.2, 0.95),
            (cx, hand_y + 10.0, 2.5, 0.8),
        ],
        wood.mid,
    )
    for y in range(hand_y - 5, hand_y + 10):
        arm_r.put(int(cx), y, 2, "dcd8cc")
    # Ready iron-tipped arrow nocked forward
    arm_r.tube(
        [(cx, hand_y + 2.0, 2.0, 0.55), (cx, hand_y + 2.0, 11.0, 0.55)], "b89258"
    )
    arm_r.put(int(cx), hand_y + 2, 12, "dbe4f0", bright=True)


def _add_dagger_in_hand(arm_r: VoxelPart, arm_x_in: int, hand_y: int) -> None:
    """Sharp iron thief dagger angled diagonally up-forward from hand."""
    cx = arm_x_in + 2.0
    arm_r.tube([(cx, hand_y + 1.0, 2.0, 0.95), (cx, hand_y + 2.5, 4.0, 0.95)], "59361a")
    arm_r.tube(
        [(cx, hand_y + 3.0, 4.5, 1.0), (cx, hand_y + 8.5, 9.5, 0.65)],
        lambda x, y, z, t: STEEL.hi if t > 0.55 else STEEL.mid,
    )


def _add_thrown_bone(arm_r: VoxelPart, arm_x_in: int, hand_y: int) -> None:
    """White dog-bone projectile gripped in right hand for BoneThrowingSkeleton 1–4."""
    cx = arm_x_in + 2.0
    arm_r.tube([(cx, hand_y + 2.0, 2.5, 0.9), (cx, hand_y + 8.0, 7.5, 0.9)], BONE.hi)
    arm_r.ellipsoid(cx, hand_y + 9.0, 8.2, 1.5, 1.3, 1.3, BONE.hi)


def _add_horned_helmet(
    rig: CharacterRig,
    head_y: int,
    helm_ramp: Ramp,
    horn_ramp: Ramp,
    *,
    visored: bool = False,
) -> None:
    """Classic steel/cobalt/crimson horned Viking or Skeleton Knight helmet."""
    helm = rig.add_part("Helmet", (0.0, float(head_y), 0.0))
    for dy in range(7):
        y = head_y + 8 + dy
        u = dy / 6.2
        r = 7.9 * math.sqrt(max(0.0, 1.0 - (u * 0.90) ** 2))
        if r >= 1.5:
            helm.rounded_layer(
                y,
                r,
                r,
                r,
                helm_ramp.hi
                if dy >= 5
                else helm_ramp.mid
                if dy >= 1
                else helm_ramp.dark,
                power=2.2,
            )
    if visored:
        # Cheek guards & nose bridge framing skull eyes
        for y in range(head_y + 2, head_y + 9):
            helm.put(0, y, 7, helm_ramp.dark)
            for s in (-1, 1):
                helm.put(s * 6, y, 4, helm_ramp.mid)
                helm.put(s * 6, y, 2, helm_ramp.dark)
    for s in (-1, 1):
        helm.tube(
            [
                (s * 6.5, head_y + 10.5, 0.0, 1.5),
                (s * 10.0, head_y + 13.5, 1.0, 1.15),
                (s * 10.5, head_y + 17.5, 2.0, 0.7),
            ],
            lambda x, y, z, t: horn_ramp.hi if t > 0.6 else horn_ramp.mid,
        )


def _add_head_sword(rig: CharacterRig, head_y: int) -> None:
    """Steel broadsword cleanly skewered horizontally through HeadacheSkeleton's skull!"""
    sw = rig.add_part("HeadSword", (0.0, float(head_y), 0.0))
    # Hilt on right (-X), crossguard, steel blade sticking out left (+X)
    sw.tube(
        [(-14.0, head_y + 11.0, 0.0, 0.9), (-8.5, head_y + 11.0, 0.0, 0.95)], "5c3a1e"
    )
    sw.box(-9, -8, head_y + 8, head_y + 14, -1, 1, GOLD_ARMOR.mid)
    sw.tube(
        [(7.0, head_y + 11.0, 0.0, 1.1), (15.5, head_y + 11.0, 0.0, 0.7)],
        lambda x, y, z, t: STEEL.hi if t > 0.6 else STEEL.light,
    )


def _add_spartan_hoplite_helm(rig: CharacterRig, head_y: int) -> None:
    """GreekSkeleton (Hoplite) golden Corinthian helmet with tall crimson horsehair plume!"""
    helm = rig.add_part("Helmet", (0.0, float(head_y), 0.0))
    plume = Ramp.from_hex("c91c24", "6b080e", "f0444c", "ff888e")
    for dy in range(7):
        y = head_y + 8 + dy
        r = 7.9 * math.sqrt(max(0.0, 1.0 - (dy / 6.8) ** 2))
        if r >= 1.5:
            helm.rounded_layer(
                y, r, r, r, GOLD_ARMOR.hi if dy >= 5 else GOLD_ARMOR.mid, power=2.2
            )
    for y in range(head_y + 2, head_y + 9):
        helm.put(0, y, 7, GOLD_ARMOR.light)
        for s in (-1, 1):
            helm.put(s * 6, y, 4, GOLD_ARMOR.mid)
    # Sweeping crimson Spartan crest plume arching from brow over back!
    helm.tube(
        [
            (0.0, head_y + 14.5, 4.5, 1.7),
            (0.0, head_y + 18.0, 0.0, 2.0),
            (0.0, head_y + 17.5, -5.5, 2.0),
            (0.0, head_y + 13.0, -9.2, 1.6),
            (0.0, head_y + 8.5, -10.0, 1.2),
        ],
        lambda x, y, z, t: (
            plume.hi if t < 0.45 else plume.mid if t < 0.8 else plume.dark
        ),
    )


def _add_wizard_hat(
    rig: CharacterRig,
    head_y: int,
    hat_ramp: Ramp,
    *,
    band_hex: str,
    runes: bool = False,
) -> None:
    """Wide-brimmed floppy wizard hat for Tim & RuneWizard."""
    hat = rig.add_part("Hat", (0.0, float(head_y), 0.0))
    hat.rounded_layer(head_y + 9, 10.6, 10.6, 10.6, hat_ramp.dark, power=2.0)
    hat.rounded_layer(head_y + 10, 10.2, 10.2, 10.2, hat_ramp.mid, power=2.0)
    hat.rounded_layer(head_y + 11, 7.2, 7.2, 7.2, band_hex, power=2.0, bright=runes)
    rune_cols = ["ff4424", "ffd824", "38f060", "38d4ff"]
    hat.tube(
        [
            (0.0, head_y + 12.5, 0.0, 6.2),
            (0.0, head_y + 17.0, -1.5, 4.5),
            (0.0, head_y + 21.0, -4.5, 2.6),
            (0.0, head_y + 19.5, -8.5, 1.3),
        ],
        lambda x, y, z, t: (
            rune_cols[int(abs(x) + y) % len(rune_cols)]
            if runes and (abs(x) + y + abs(z)) % 7 == 0
            else hat_ramp.hi
            if t > 0.65
            else hat_ramp.mid
        ),
        bright=runes,
    )


def _add_glass_space_helmet(rig: CharacterRig, head_y: int, *, alien: bool) -> None:
    """Rounded translucent-look cyan-glass space helmet for SkeletonAstonaut / SkeletonAlien."""
    helm = rig.add_part("Helmet", (0.0, float(head_y), 0.0))
    rim = Ramp.from_hex("dce2eb", "84909e", "f2f6fa", "ffffff")
    glass = Ramp.from_hex("7cd6f5", "2882b0", "b8eeff", "ebfbff")
    # Metallic neck collar ring
    helm.rounded_layer(head_y, 8.2, 8.2, 8.2, rim.mid, power=2.0)
    helm.rounded_layer(head_y + 1, 8.6, 8.6, 8.6, rim.hi, power=2.0)
    # Hollow translucent-look outer glass dome shell around skull (open front visor window so skull shows clearly!)
    rad = 9.4 if alien else 8.6
    cy = head_y + 6.5
    ir = math.ceil(rad)
    for x in range(-ir, ir + 1):
        for y in range(head_y + 2, int(cy + ir) + 1):
            for z in range(-ir, ir + 1):
                d = math.sqrt(x * x + (y - cy) ** 2 + z * z)
                if rad - 1.3 <= d <= rad:
                    # Leave clear window across front face (+Z) so the skeleton skull shines through!
                    if z >= 5 and abs(x) <= 5 and head_y + 2 <= y <= head_y + 10:
                        continue
                    is_rim = z >= 4 and (
                        abs(x) in (5, 6) or y in (head_y + 2, head_y + 10)
                    )
                    helm.put(
                        x,
                        y,
                        z,
                        rim.hi if is_rim else glass.hi if y >= cy + 5 else glass.mid,
                        bright=(y >= cy + 5 and z > 0),
                    )


def _build_floating_skull(
    rig: CharacterRig,
    *,
    giant: bool = False,
    spirit: bool = False,
) -> None:
    """Floating CursedSkull (34), GiantCursedSkull (289), or ectoplasmic DungeonSpirit (288)."""
    body = rig.add_part("Body", (0.0, 12.0, 0.0))
    if spirit:
        flame = Ramp.from_hex("28a4ff", "0e48b8", "72e0ff", "e0faff")
        cy = 14.0
        # Glowing ectoplasmic skull-wisp core
        body.ellipsoid(
            0,
            cy,
            0.0,
            7.8,
            8.4,
            7.2,
            lambda x, y, z: (
                flame.hi if y >= cy + 3 else flame.light if z >= 3 else flame.mid
            ),
            bright=True,
        )
        # Blazing spectral blue flame tongues rising from crown!
        for fx, fz, fh in [
            (0.0, 0.0, 11.0),
            (-4.2, -1.0, 8.5),
            (4.2, -1.0, 8.5),
            (0.0, -3.5, 9.5),
        ]:
            body.tube(
                [(fx, cy + 6.0, fz, 2.4), (fx * 1.1, cy + 6.0 + fh, fz - 1.5, 0.7)],
                lambda x, y, z, t: flame.hi if t > 0.5 else flame.light,
                bright=True,
            )
        # Deep cobalt hollow ghost eyes & wailing mouth on +Z
        for s in (-1, 1):
            body.box(s * 2, s * 4, int(cy), int(cy + 3), 6, 8, "0a2466")
        body.box(-2, 2, int(cy - 5), int(cy - 2), 6, 8, "0a2466")
        return

    skull = (
        Ramp.from_hex("baa888", "5c4e38", "decba8", "f7ebd4")
        if giant
        else Ramp.from_hex("ccc4b0", "665e4e", "e8e0cc", "fcf8ec")
    )
    sc = 1.38 if giant else 1.0
    cy = 15.0 * sc
    # Rounded cranium dome
    body.ellipsoid(
        0,
        cy + 2.0 * sc,
        -0.5,
        8.6 * sc,
        8.2 * sc,
        8.4 * sc,
        lambda x, y, z: (
            skull.hi
            if y >= cy + 7.5 * sc
            else skull.dark
            if y <= cy - 3.5 * sc
            else skull.mid
        ),
    )
    # Cheekbones & protruding toothed lower jaw!
    body.box(
        round(-5.5 * sc),
        round(5.5 * sc),
        round(cy - 8.0 * sc),
        round(cy - 1.5 * sc),
        round(-2.0 * sc),
        round(7.8 * sc),
        lambda x, y, z: (
            skull.dark
            if y <= cy - 6.5 * sc
            else skull.light
            if z >= 6.5 * sc
            else skull.mid
        ),
        cut_xz=1,
    )
    # Deep hollow eye sockets, dark nose cavity & chattering teeth on +Z
    zf = round(8.2 * sc)
    for s in (-1, 1):
        body.box(
            round(s * 2.0 * sc),
            round(s * 5.0 * sc),
            round(cy - 0.5 * sc),
            round(cy + 3.2 * sc),
            zf - 2,
            zf,
            "120e0c",
        )
        if giant:
            # Eerie glowing ember pinpoints inside Giant Cursed Skull eye sockets!
            body.put(
                round(s * 3.5 * sc), round(cy + 1.5 * sc), zf - 1, "ff4a24", bright=True
            )
    body.box(-1, 1, round(cy - 3.0 * sc), round(cy - 1.2 * sc), zf - 2, zf, "14100e")
    for tx in range(round(-4.2 * sc), round(4.2 * sc) + 1, 2):
        body.box(
            tx, tx, round(cy - 7.0 * sc), round(cy - 4.2 * sc), zf - 1, zf, "181410"
        )


def build_enemy_d3(name: str) -> CharacterRig:
    rig = CharacterRig(name)
    if name in ("CursedSkull", "GiantCursedSkull", "DungeonSpirit"):
        _build_floating_skull(
            rig,
            giant=(name == "GiantCursedSkull"),
            spirit=(name == "DungeonSpirit"),
        )
        return rig

    is_goblin = name.startswith("Goblin")
    is_burly = name in ("AngryBonesBig", "AngryBonesBigMuscle", "ArmoredViking")
    leg_top = SHORT_LEG_TOP if is_goblin else STD_LEG_TOP
    torso_bot = SHORT_TORSO_BOT if is_goblin else STD_TORSO_BOT
    torso_top = SHORT_TORSO_TOP if is_goblin else STD_TORSO_TOP
    head_y = SHORT_HEAD_Y if is_goblin else STD_HEAD_Y
    head_pivot = (0.0, float(head_y), 0.0)
    torso_pivot = (0.0, float(torso_bot + 3), 0.0)
    arm_x_in = 7 if is_burly else 6
    arm_hand_y = torso_bot - (1 if is_goblin else 2)
    arm_sh_y = torso_top

    face = rig.add_part("Face", head_pivot)
    tunic = rig.add_part("Tunic", torso_pivot)

    # Defaults
    skin = GOBLIN_OLIVE if is_goblin else BONE
    shirt = Ramp.from_hex("4e6fa8", "243659", "7498d4", "a6c4f5")
    pants = Ramp.from_hex("4a443e", "24201d", "6b635a", "8c8276")
    boot = DARK_BOOTS
    sleeve_end = arm_hand_y + 7
    bare_legs = False
    is_skeleton = not is_goblin
    eye_glow: str | None = "ff2e28" if is_skeleton else None
    big_skull = False
    weapon: str | None = None

    # ---- 7 Classic Goblin Army ----
    if name == "GoblinPeon":
        shirt = LEATHER
        pants = Ramp.from_hex("4e5660", "24282e", "727c8a", "96a2b3")
        build_humanoid_head(face, head_y, skin, "241c10", brow_hex="3d5220")
        _add_goblin_ears(face, head_y, skin)
        hat = rig.add_part("Hat", head_pivot)
        build_hat(hat, head_y, LEATHER, kind="cap")
        build_torso(
            tunic, torso_bot, torso_top, shirt, belt=DARK_BOOTS, buckle="c4a248"
        )
    elif name == "GoblinThief":
        shirt = Ramp.from_hex("383c42", "181a1e", "585e68", "7a828f")
        pants = shirt
        build_humanoid_head(face, head_y, skin, "241c10")
        _add_goblin_ears(face, head_y, skin)
        hood = rig.add_part("Hood", head_pivot)
        build_hair_cap(hood, head_y, shirt, style="short", extra_volume=True)
        build_torso(tunic, torso_bot, torso_top, shirt, belt=LEATHER, buckle="b8bec9")
        weapon = "dagger"
    elif name == "GoblinWarrior":
        shirt = STEEL
        pants = STEEL
        boot = STEEL
        build_humanoid_head(face, head_y, skin, "241c10")
        _add_goblin_ears(face, head_y, skin)
        _add_horned_helmet(rig, head_y, STEEL, STEEL, visored=True)
        build_torso(
            tunic, torso_bot, torso_top, STEEL, belt=DARK_BOOTS, buckle="d9b438"
        )
    elif name == "GoblinSorcerer":
        skin = GOBLIN_SORC
        robe = Ramp.from_hex("7a368c", "3b1447", "a658ba", "d48ce6")
        shirt = robe
        pants = robe
        build_humanoid_head(face, head_y, skin, "ff4238")
        _add_goblin_ears(face, head_y, skin)
        build_torso(
            tunic,
            torso_bot,
            torso_top,
            robe,
            belt=GOLD_ARMOR,
            skirt=robe,
            y_skirt_bot=2,
            skirt_trim="e6bd38",
        )
    elif name == "GoblinScout":
        skin = GOBLIN_TEAL
        shirt = LEATHER
        pants = Ramp.from_hex("4e4438", "241e18", "706252", "948470")
        build_humanoid_head(face, head_y, skin, "182428")
        _add_goblin_ears(face, head_y, skin)
        # Brown aviator goggles on forehead + canvas scout backpack on back!
        gog = rig.add_part("Goggles", head_pivot)
        gog.box(-5, 5, head_y + 8, head_y + 10, 5, 7, LEATHER.dark)
        for s in (-1, 1):
            gog.box(s * 2, s * 4, head_y + 8, head_y + 10, 7, 7, "82d8f5", bright=True)
        pack = Ramp.from_hex("c2bab0", "6e6860", "e0dad2", "f5f2eb")
        tunic.box(-5, 5, torso_bot + 1, torso_top + 1, -10, -5, pack.mid, cut_xz=1)
        tunic.box(-5, 5, torso_top - 1, torso_top + 1, -10, -5, LEATHER.mid)
        build_torso(tunic, torso_bot, torso_top, shirt, belt=DARK_BOOTS)
    elif name == "GoblinArcher":
        skin = GOBLIN_TEAL
        shirt = Ramp.from_hex("4c6b5a", "22362b", "6e947f", "96bd9f")
        pants = Ramp.from_hex("3b4a42", "1a241e", "586e62", "7c9487")
        build_humanoid_head(face, head_y, skin, "182428")
        _add_goblin_ears(face, head_y, skin)
        build_torso(tunic, torso_bot, torso_top, shirt, belt=LEATHER)
        weapon = "bow"
    elif name == "GoblinSummoner":
        skin = GOBLIN_TEAL
        robe = Ramp.from_hex("582499", "280e4d", "8444cc", "ba7ef7")
        shirt = robe
        pants = robe
        build_humanoid_head(face, head_y, skin, "ff38e8")
        _add_goblin_ears(face, head_y, skin)
        hair = rig.add_part("Hair", head_pivot)
        build_hair_cap(hair, head_y, robe, style="ponytail", extra_volume=True)
        build_torso(
            tunic,
            torso_bot,
            torso_top,
            robe,
            belt=GOLD_ARMOR,
            skirt=robe,
            y_skirt_bot=2,
            skirt_trim="ff4ce8",
        )
    # ---- 19 Classic Underground, Biome & Halloween Skeletons ----
    elif name in ("Skeleton", "BoneThrowingSkeleton"):
        build_humanoid_head(face, head_y, skin, "141010")
        build_torso(tunic, torso_bot, torso_top, shirt, belt=DARK_BOOTS)
        if name == "BoneThrowingSkeleton":
            weapon = "bone"
    elif name == "UndeadMiner":
        gold_hat = Ramp.from_hex("ebb81c", "8a6204", "ffe054", "fff7ad")
        build_humanoid_head(face, head_y, skin, "141010")
        hat = rig.add_part("Hat", head_pivot)
        for dy in range(5):
            r = 7.4 * math.sqrt(max(0.0, 1.0 - (dy / 5.2) ** 2))
            if r >= 1.5:
                hat.rounded_layer(
                    head_y + 9 + dy,
                    r,
                    r,
                    r,
                    gold_hat.hi if dy >= 3 else gold_hat.mid,
                    power=2.1,
                )
        hat.rounded_layer(head_y + 9, 8.2, 8.2, 8.8, gold_hat.dark, cz=0.8, power=2.1)
        hat.box(-2, 2, head_y + 10, head_y + 12, 7, 8, "fff799", bright=True)
        build_torso(
            tunic,
            torso_bot,
            torso_top,
            shirt,
            overalls=Ramp.from_hex("2e528c", "14284a", "4a76bd", "749ee0"),
        )
    elif name == "ArmoredSkeleton":
        cobalt = Ramp.from_hex("365ea8", "162b59", "5c8ae0", "9cc0ff")
        shirt = cobalt
        pants = cobalt
        boot = STEEL
        build_humanoid_head(face, head_y, skin, "141010")
        _add_horned_helmet(rig, head_y, cobalt, STEEL, visored=True)
        build_torso(tunic, torso_bot, torso_top, cobalt, belt=STEEL)
    elif name == "SkeletonArcher":
        ranger = Ramp.from_hex("2c7a38", "123d18", "4ca65a", "80d48c")
        shirt = ranger
        pants = Ramp.from_hex("4e3e2c", "261d14", "705a42", "947b5c")
        build_humanoid_head(face, head_y, skin, "141010")
        hood = rig.add_part("Hood", head_pivot)
        build_hair_cap(hood, head_y, ranger, style="short", extra_volume=True)
        hood.tube(
            [(0.0, head_y + 12.0, 0.0, 5.2), (0.0, head_y + 15.5, -3.5, 2.8)],
            ranger.light,
        )
        build_torso(tunic, torso_bot, torso_top, ranger, belt=LEATHER, buckle="ffd22e")
        weapon = "bow"
    elif name == "UndeadViking":
        fur_tunic = Ramp.from_hex("7a766e", "3b3834", "a09b92", "c7c2b8")
        shirt = fur_tunic
        pants = fur_tunic
        build_humanoid_head(face, head_y, skin, "141010")
        _add_horned_helmet(rig, head_y, STEEL, BONE)
        build_torso(tunic, torso_bot, torso_top, fur_tunic, belt=LEATHER)
    elif name == "ArmoredViking":
        nord = Ramp.from_hex("2e5a75", "142b3b", "4e82a3", "7cb0d1")
        shirt = nord
        pants = Ramp.from_hex("47382c", "221a14", "6b5646", "8f7764")
        build_humanoid_head(face, head_y, skin, "141010")
        _add_horned_helmet(rig, head_y, STEEL, GOLD_ARMOR, visored=True)
        beard = rig.add_part("Beard", head_pivot)
        build_beard(
            beard,
            head_y,
            Ramp.from_hex("cc6618", "6e3004", "f08c38", "ffba72"),
            style="dwarf",
        )
        build_torso(tunic, torso_bot, torso_top, nord, belt=GOLD_ARMOR, burly=True)
    elif name in ("HeadacheSkeleton", "BoneThrowingSkeleton2"):
        skin = BONE_MOSS
        shirt = Ramp.from_hex("588c34", "284514", "80ba54", "b0e684")
        pants = Ramp.from_hex("4a5c38", "222b18", "6c8254", "92ab76")
        build_humanoid_head(face, head_y, skin, "141010")
        _add_head_sword(rig, head_y)
        build_torso(tunic, torso_bot, torso_top, shirt, belt=DARK_BOOTS)
        if name == "BoneThrowingSkeleton2":
            weapon = "bone"
    elif name in ("MisassembledSkeleton", "BoneThrowingSkeleton3"):
        shirt = Ramp.from_hex("6b627d", "342e40", "9288a8", "bab0d1")
        pants = Ramp.from_hex("4f4859", "24202b", "726980", "968ca6")
        big_skull = name == "MisassembledSkeleton"
        build_humanoid_head(face, head_y, skin, "141010")
        if big_skull:
            # Oversized chunky misassembled cranium
            face.ellipsoid(
                0,
                head_y + 7.2,
                0.0,
                7.6,
                6.8,
                7.4,
                lambda x, y, z: skin.hi if y >= head_y + 11 else skin.mid,
            )
        build_torso(tunic, torso_bot, torso_top, shirt, belt=DARK_BOOTS)
        if name == "BoneThrowingSkeleton3":
            weapon = "bone"
    elif name in ("PantlessSkeleton", "BoneThrowingSkeleton4"):
        shirt = Ramp.from_hex("a68052", "543d22", "cca270", "ebc698")
        bare_legs = True
        build_humanoid_head(face, head_y, skin, "141010")
        build_torso(tunic, torso_bot, torso_top, shirt, belt=DARK_BOOTS)
        if name == "BoneThrowingSkeleton4":
            weapon = "bone"
    elif name == "SkeletonTopHat":
        tux = Ramp.from_hex("282a32", "121318", "464a56", "686e7d")
        white_s = Ramp.from_hex("dfe4eb", "8f9aa8", "f2f6fa", "ffffff")
        shirt = tux
        pants = tux
        build_humanoid_head(face, head_y, skin, "141010")
        hat = rig.add_part("Hat", head_pivot)
        build_hat(hat, head_y, tux, kind="tophat", band_hex="5c6270")
        build_torso(tunic, torso_bot, torso_top, white_s, coat=tux, tie_hex="282a32")
    elif name == "SkeletonAstonaut":
        suit = Ramp.from_hex("dce0e6", "828894", "f2f5fa", "ffffff")
        shirt = suit
        pants = suit
        boot = Ramp.from_hex("585e6b", "2a2e36", "7e8696", "a6b0c2")
        build_humanoid_head(face, head_y, skin, "141010")
        _add_glass_space_helmet(rig, head_y, alien=False)
        build_torso(tunic, torso_bot, torso_top, suit, belt=boot, buckle="e03428")
        # White NASA oxygen life-support backpack
        tunic.box(-5, 5, torso_bot + 2, torso_top + 1, -10, -5, suit.light, cut_xz=1)
        tunic.box(-3, 3, torso_top - 2, torso_top, -11, -10, "e03428")
    elif name == "SkeletonAlien":
        suit = Ramp.from_hex("189e64", "084f30", "3cd490", "88f7c4")
        shirt = suit
        pants = suit
        boot = Ramp.from_hex("106642", "063320", "249966", "52cc96")
        build_humanoid_head(face, head_y, skin, "141010")
        _add_glass_space_helmet(rig, head_y, alien=True)
        build_torso(tunic, torso_bot, torso_top, suit, belt=GOLD_ARMOR, buckle="ff3838")
    elif name == "GreekSkeleton":
        shirt = GOLD_ARMOR
        pants = Ramp.from_hex("8c2424", "470e0e", "b83c3c", "e06868")
        boot = GOLD_ARMOR
        build_humanoid_head(face, head_y, skin, "141010")
        _add_spartan_hoplite_helm(rig, head_y)
        build_torso(tunic, torso_bot, torso_top, GOLD_ARMOR, belt=LEATHER)
    elif name == "SporeSkeleton":
        skin = BONE_SPORE
        shirt = Ramp.from_hex("3c62c4", "182b66", "6896f2", "a8ccff")
        pants = Ramp.from_hex("2c448c", "121e47", "4c6ec4", "7ea2f0")
        eye_glow = "72e0ff"
        build_humanoid_head(face, head_y, skin, "141c30")
        mush = rig.add_part("Mushroom", head_pivot)
        for mx, my, mz, mr in [
            (0, head_y + 12, 0, 4.5),
            (-5, torso_top + 1, 0, 2.8),
            (5, torso_top + 1, 0, 2.8),
        ]:
            mush.ellipsoid(mx, my, mz, mr, mr * 0.6, mr, "4c88ff", bright=True)
        build_torso(tunic, torso_bot, torso_top, shirt, belt=DARK_BOOTS)
    elif name == "LibrarianSkeleton":
        robe = Ramp.from_hex("2c3c6e", "121a36", "4a62a6", "7892d9")
        shirt = robe
        pants = robe
        eye_glow = "ff8828"
        build_humanoid_head(face, head_y, skin, "141010")
        hood = rig.add_part("Hood", head_pivot)
        for y in range(head_y + 2, head_y + 13):
            u = (y - head_y) / 12.0
            r = (
                7.6
                if u < 0.78
                else 7.6 * math.sqrt(max(0.0, 1.0 - ((u - 0.78) / 0.25) ** 2))
            )
            if r >= 1.5:
                hood.rounded_layer(
                    y,
                    r,
                    r,
                    r,
                    lambda x, yy, z: (
                        "eb6820"
                        if z >= 5 and (abs(x) >= 5 or yy >= head_y + 10)
                        else robe.mid
                    ),
                    power=2.2,
                )
        for x in range(-4, 5):
            for y in range(head_y + 2, head_y + 10):
                for z in range(5, 9):
                    hood.cells.pop((x, y, z), None)
        build_torso(
            tunic,
            torso_bot,
            torso_top,
            robe,
            skirt=robe,
            y_skirt_bot=2,
            skirt_trim="eb6820",
            tie_hex="eb6820",
        )
    # ---- Dungeon Angry Bones & Casters ----
    elif name in (
        "AngryBones",
        "AngryBonesBig",
        "AngryBonesBigMuscle",
        "AngryBonesBigHelmet",
    ):
        crimson = Ramp.from_hex("9e3434", "4d1414", "c75252", "eb8080")
        shirt = crimson
        pants = Ramp.from_hex("7a2c2c", "3b1212", "a34444", "cc6c6c")
        build_humanoid_head(face, head_y, skin, "141010")
        if name == "AngryBonesBigHelmet":
            _add_horned_helmet(rig, head_y, crimson, BONE, visored=True)
        build_torso(
            tunic,
            torso_bot,
            torso_top,
            crimson,
            belt=DARK_BOOTS,
            buckle="d9b438",
            burly=is_burly,
        )
        if name == "AngryBonesBig":
            # Spiked bone pauldrons on both shoulders!
            for s in (-1, 1):
                tunic.ellipsoid(s * 7.8, torso_top, 0.0, 2.4, 2.2, 2.8, crimson.light)
                tunic.tube(
                    [
                        (s * 8.2, torso_top + 1.5, 0.0, 0.9),
                        (s * 11.2, torso_top + 4.5, 0.0, 0.5),
                    ],
                    BONE.hi,
                )
    elif name == "DarkCaster":
        robe = Ramp.from_hex("2848a8", "102059", "4c74db", "8ab0ff")
        shirt = robe
        pants = robe
        eye_glow = "ff3228"
        build_humanoid_head(face, head_y, skin, "141010")
        build_torso(
            tunic,
            torso_bot,
            torso_top,
            robe,
            skirt=robe,
            y_skirt_bot=2,
            skirt_trim="8ab0ff",
            buckle="ff2428",
        )
        tunic.box(-1, 1, torso_top - 4, torso_top - 2, 5, 6, "ff2428", bright=True)
    elif name == "Tim":
        # Vanilla NPC 45 Tim: Royal-blue Dark Caster robe w/ ruby clasp + classic plum-maroon Wizard Hat!
        robe = Ramp.from_hex("2848a8", "102059", "4c74db", "8ab0ff")
        hat_r = Ramp.from_hex("6b384c", "331624", "96546e", "c27c98")
        shirt = robe
        pants = robe
        build_humanoid_head(face, head_y, skin, "141010")
        _add_wizard_hat(rig, head_y, hat_r, band_hex="a8748a")
        build_torso(
            tunic,
            torso_bot,
            torso_top,
            robe,
            skirt=robe,
            y_skirt_bot=2,
            skirt_trim="8ab0ff",
        )
        tunic.box(-1, 1, torso_top - 4, torso_top - 2, 5, 6, "ff2428", bright=True)
    elif name == "RuneWizard":
        # Vanilla NPC 172 Rune Wizard: Cream-gold rune robe + fiery orange-brimmed luminous wizard hat!
        robe = Ramp.from_hex("bfb496", "5c5442", "e0d6b8", "faf4e0")
        hat_r = Ramp.from_hex("d9cfa8", "eb4a14", "f5edd0", "ffffff")
        shirt = robe
        pants = robe
        eye_glow = "38f570"
        build_humanoid_head(face, head_y, skin, "141010")
        _add_wizard_hat(rig, head_y, hat_r, band_hex="ff5214", runes=True)
        build_torso(
            tunic,
            torso_bot,
            torso_top,
            robe,
            skirt=robe,
            y_skirt_bot=2,
            skirt_trim="ff6c14",
        )
        # Glowing emerald/gold/crimson rune gems down chest!
        for idx_r, ry in enumerate(range(4, torso_top - 1, 3)):
            col_r = ("ff3824", "ffd824", "38f060", "38d4ff")[idx_r % 4]
            tunic.put(0, ry, 5, col_r, bright=True)
            tunic.put(0, ry + 1, 5, col_r, bright=True)
    else:
        raise ValueError(f"Unknown Batch D3 enemy: {name}")

    if is_skeleton:
        _add_skull_features(face, head_y, eye_glow=eye_glow, big_skull=big_skull)

    arm_r = build_arm_right(
        arm_hand_y,
        arm_sh_y,
        shirt,
        skin,
        x_inner=arm_x_in,
        sleeve_end_y=sleeve_end,
    )
    arm_r_part, _arm_l_part = rig.add_mirrored_pair("Arm", arm_r)
    if weapon == "bow":
        _add_bow_in_hand(arm_r_part, arm_x_in, arm_hand_y)
    elif weapon == "dagger":
        _add_dagger_in_hand(arm_r_part, arm_x_in, arm_hand_y)
    elif weapon == "bone":
        _add_thrown_bone(arm_r_part, arm_x_in, arm_hand_y)

    if bare_legs:
        _add_bare_skeleton_legs(rig, leg_top, skin)
    else:
        leg_r = build_leg_right(leg_top, pants, boot)
        rig.add_mirrored_pair("Leg", leg_r)
    return rig


def render_previews(out_dir: Path) -> None:
    from PIL import Image, ImageDraw

    names = [e[0] for e in ENEMIES_D3]
    gd = """extends SceneTree
func _initialize():
\t_run.call_deferred()
func _run():
\tvar out_dir = OS.get_environment("ENEMY_D3_OUT")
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
    (out_dir / "render_d3.gd").write_text(gd)
    (out_dir / "project.godot").write_text(
        'config_version=5\n[application]\nconfig/name="EnemyD3Preview"\n'
    )
    env = os.environ.copy()
    env["ENEMY_D3_OUT"] = str(out_dir)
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
            "render_d3.gd",
        ],
        env=env,
        check=True,
    )

    shots = out_dir / "shots"
    img_root = ROOT / "vanilla-resource/Images"
    sprite_map = {n: (nid, fr) for n, nid, fr in ENEMIES_D3}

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
    party.save(out_dir / "party_enemies_d3.png")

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
        f"""<!doctype html><html><head><meta charset="utf-8"><title>Batch D3: 36 Goblin &amp; Skeleton Enemies Review</title>
<style>body{{background:#182232;color:#e6eef8;font-family:sans-serif;padding:20px}}img{{display:block;margin:12px 0}}</style>
</head><body>
<h1>Batch D3 — 36 Goblin Army (7) &amp; Classic/Dungeon Skeletons &amp; Casters (29)</h1>
<h2>Hero Lineup (36 Enemies)</h2>
<img src="party_enemies_d3.png" style="max-width:100%;border:1px solid #456;">
{imgs_html}
</body></html>"""
    )
    print(
        f"Rendered Batch D3 party + {len(sheet_files)} sheets in {out_dir}", flush=True
    )


def main() -> None:
    argv = sys.argv[1:]
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]
    OUT.mkdir(parents=True, exist_ok=True)
    if "--render-only" in argv:
        render_previews(OUT)
        return
    for name, _, _ in ENEMIES_D3:
        rig = build_enemy_d3(name)
        rig.export_blender(OUT, voxel_size=VOXEL, save_blend=True)
        print(
            f"Exported Enemy D3: {name} ({sum(len(p.cells) for p in rig.parts)} voxels)",
            flush=True,
        )
    (OUT / "manifest.json").write_text(json.dumps([e[0] for e in ENEMIES_D3], indent=2))
    print(f"Built {len(ENEMIES_D3)} Batch D3 enemies in {OUT}", flush=True)


if __name__ == "__main__":
    main()
