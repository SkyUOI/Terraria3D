"""Batch D4 — 36 Post-Plantera Hardmode Dungeon (23) & Bats/Classic Flyers (13) 3D Models.

Includes:
- 23 Post-Plantera Hardmode Dungeon warriors, casters & elites (Rusty/Blue/Hell
  Armored Bones, Ragged Caster, Necromancer, Diabolist, Bone Lee, Paladin,
  Skeleton Sniper, Tactical Skeleton, Skeleton Commando) using the 0.041m 2x
  articulated humanoid rig (ArmL/ArmR/LegL/LegR; Paladin scaled 1.18x heroic).
- 10 complete Bat family enemies (CaveBat, JungleBat, Hellbat, GiantBat,
  IlluminantBat, IceBat, Lavabat, GiantFlyingFox, VampireBat, SporeBat) with
  articulated WingL/WingR sub-parts.
- 3 classic winged flyers (Harpy, Vulture, Raven) with articulated WingL/WingR.

Outputs ONLY to .godot/batch-d4-enemies/ for visual approval before packing.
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
    build_humanoid_head,
    build_leg_right,
    build_torso,
)

OUT = ROOT / ".godot/batch-d4-enemies"

STD_LEG_TOP = 13
STD_TORSO_BOT = 12
STD_TORSO_TOP = 25
STD_HEAD_Y = 26

# (InternalName, vanilla_npc_id, vanilla_frame_count, preview_frame_idx)
ENEMIES_D4: list[tuple[str, int, int, int]] = [
    # 12 Post-Plantera Armored Bones (Rusty 4, Blue 4, Hell 4)
    ("RustyArmoredBonesAxe", 269, 15, 0),
    ("RustyArmoredBonesFlail", 270, 15, 0),
    ("RustyArmoredBonesSword", 271, 15, 0),
    ("RustyArmoredBonesSwordNoArmor", 272, 15, 0),
    ("BlueArmoredBones", 273, 15, 0),
    ("BlueArmoredBonesMace", 274, 15, 0),
    ("BlueArmoredBonesNoPants", 275, 16, 0),
    ("BlueArmoredBonesSword", 276, 15, 0),
    ("HellArmoredBones", 277, 15, 0),
    ("HellArmoredBonesSpikeShield", 278, 15, 0),
    ("HellArmoredBonesMace", 279, 15, 0),
    ("HellArmoredBonesSword", 280, 15, 0),
    # 6 Post-Plantera Dungeon Casters
    ("RaggedCaster", 281, 3, 0),
    ("RaggedCasterOpenCoat", 282, 3, 0),
    ("Necromancer", 283, 3, 0),
    ("NecromancerArmored", 284, 3, 0),
    ("DiabolistRed", 285, 3, 0),
    ("DiabolistWhite", 286, 3, 0),
    # 5 Post-Plantera Dungeon Elites
    ("BoneLee", 287, 16, 0),
    ("Paladin", 290, 12, 0),
    ("SkeletonSniper", 291, 21, 0),
    ("TacticalSkeleton", 292, 21, 0),
    ("SkeletonCommando", 293, 20, 0),
    # 10 Complete Bat Family
    ("CaveBat", 49, 5, 0),
    ("JungleBat", 51, 5, 0),
    ("Hellbat", 60, 5, 0),
    ("GiantBat", 93, 4, 0),
    ("IlluminantBat", 137, 4, 0),
    ("IceBat", 150, 4, 0),
    ("Lavabat", 151, 4, 0),
    ("GiantFlyingFox", 152, 4, 0),
    ("VampireBat", 158, 4, 0),
    ("SporeBat", 634, 5, 0),
    # 3 Classic Winged Flyers
    ("Harpy", 48, 6, 0),
    ("Vulture", 61, 6, 1),
    ("Raven", 301, 5, 1),
]

# Shared palettes
BONE_AGED = Ramp.from_hex("c7c7a0", "64664a", "e2e3be", "f7f8de")
BONE_PALE = Ramp.from_hex("d4d1bc", "6e6c5c", "edeada", "fcfbf2")
BONE_HELL = Ramp.from_hex("a8321e", "4f1008", "db522a", "ff8a38")
RUST_IRON = Ramp.from_hex("5c4239", "2b1c17", "825d50", "ab7c68")
RUST_TRIM = Ramp.from_hex("9e542e", "4f2510", "cc7440", "f09c60")
BLUE_STEEL = Ramp.from_hex("2f5299", "13244a", "5684db", "94bdff")
SILVER = Ramp.from_hex("aeb9cc", "525b6b", "d4deed", "f5f9ff")
HELL_PLATE = Ramp.from_hex("8f2014", "420a05", "c73b1a", "ff771c")
MOLTEN_GOLD = Ramp.from_hex("ff7e14", "b3360a", "ffbe24", "fff480")
PALADIN_GOLD = Ramp.from_hex("d9af2b", "73550c", "ffd95c", "fff5a8")
DARK_BOOTS = Ramp.from_hex("302c2a", "161413", "4d4642", "6b615c")
WOOD = Ramp.from_hex("7a4c24", "3d220c", "a66c38", "cf9258")
GUNMETAL = Ramp.from_hex("3d4452", "1b1f26", "5e687a", "8a96ab")


def _add_skull_features(
    face: VoxelPart,
    head_y: int,
    *,
    eye_glow: str | None = "ff2c24",
    jaw_bone: Ramp = BONE_AGED,
) -> None:
    """Carve Terraria dungeon skeleton eye sockets, nasal cavity, and bone teeth."""
    # Remove fleshy humanoid ear bumps from skeleton skulls so skulls & helmets read cleanly
    for coord in [k for k in face.cells if abs(k[0]) >= 7]:
        face.cells.pop(coord, None)
    z_f = 6
    for s in (-1, 1):
        for ex in (2, 3):
            for ey in (4, 5):
                face.put(s * ex, head_y + ey, z_f, "141010")
        if eye_glow:
            face.put(s * 3, head_y + 5, z_f, eye_glow, bright=True)
    face.put(0, head_y + 3, z_f, "1c1614")
    for mx in (-3, -2, -1, 0, 1, 2, 3):
        face.put(mx, head_y + 1, z_f, jaw_bone.hi if mx % 2 == 0 else "221c18")


def _add_bare_skeleton_legs(rig: CharacterRig, leg_top: int, bone: Ramp) -> None:
    """Slender exposed femur/tibia skeleton legs for BlueArmoredBonesNoPants & BoneLee."""
    leg_r = VoxelPart("LegR", (3.0, float(leg_top), 0.0))
    leg_r.box(1, 5, leg_top - 2, leg_top, -2, 2, bone.mid)
    leg_r.tube(
        [(3.0, leg_top - 1.5, 0.0, 1.25), (3.0, 1.5, 0.0, 1.15)],
        lambda x, y, z, t: bone.hi if y in (leg_top // 2, 1) else bone.mid,
    )
    leg_r.box(2, 4, 0, 1, -1, 4, bone.dark)
    rig.add_mirrored_pair("Leg", leg_r)


def _add_ribcage_torso(
    part: VoxelPart,
    y_bot: int,
    y_top: int,
    bone: Ramp,
    *,
    waist_ramp: Ramp = DARK_BOOTS,
    buckle: str | None = None,
) -> None:
    """Sculpt 3D exposed skeleton ribcage with spine, curved rib bars & dark interior."""
    # Inner dark ribcage shadow core + solid back spine
    part.box(-3, 3, y_bot + 3, y_top - 1, -2, 2, "201c1a")
    part.box(-1, 1, y_bot, y_top, -3, 0, bone.dark)
    # Pelvis & waist belt
    part.box(-5, 5, y_bot, y_bot + 3, -3, 3, waist_ramp.mid, cut_xz=1)
    if buckle:
        part.box(-1, 1, y_bot + 1, y_bot + 2, 3, 4, buckle)
    # Collarbone & 3 sculpted rib rings wrapping front & sides
    for ry in (y_top - 1, y_top - 4, y_top - 7, y_top - 10):
        if ry < y_bot + 3:
            continue
        part.box(-5, 5, ry, ry + 1, -3, 4, bone.mid, cut_xz=1)
        part.box(-4, 4, ry + 1, ry + 1, 3, 4, bone.hi)
        # Central sternum bone
        part.box(-1, 1, ry - 1, ry + 1, 3, 4, bone.light)
    # Shoulder sockets
    for s in (-1, 1):
        part.box(s * 5, s * 6, y_top - 2, y_top, -2, 2, bone.light)


def _add_domed_helm(
    rig: CharacterRig,
    head_y: int,
    metal: Ramp,
    *,
    trim: str | None = None,
    visored: bool = False,
    visor_slit: str = "ff2c24",
    horns: Ramp | None = None,
    horn_style: str = "curved",
    plume: Ramp | None = None,
    spike_top: bool = False,
    sun_crown: bool = False,
) -> None:
    """Versatile Dungeon knight helmet builder with raised dome clearance."""
    helm = rig.add_part("Helmet", (0.0, float(head_y), 0.0))
    for y in range(head_y + 1, head_y + 16):
        u = (y - head_y) / 15.0
        r = (
            7.9
            if u < 0.72
            else 7.9 * math.sqrt(max(0.0, 1.0 - ((u - 0.72) / 0.30) ** 2))
        )
        if r >= 1.5:
            helm.rounded_layer(
                y,
                r,
                r,
                r,
                lambda x, yy, z: (
                    trim
                    if trim and yy in (head_y + 7, head_y + 8) and z >= 5
                    else (metal.hi if yy >= head_y + 13 else metal.mid)
                ),
                power=2.2,
            )
    if visored:
        # Closed visor face plate with horizontal eye slit & breather slots
        helm.box(-4, 4, head_y + 1, head_y + 7, 6, 7, metal.light)
        helm.box(-4, 4, head_y + 5, head_y + 5, 6, 7, "121014")
        for sx in (-2, 2):
            helm.put(sx, head_y + 5, 7, visor_slit, bright=True)
        for bx in (-2, 0, 2):
            helm.put(bx, head_y + 2, 7, "18161a")
            helm.put(bx, head_y + 3, 7, "18161a")
    else:
        # Open face cutout so skeleton eyes & teeth read clearly
        for x in range(-5, 6):
            for y in range(head_y + 1, head_y + 8):
                for z in range(5, 9):
                    helm.cells.pop((x, y, z), None)
        # Nasal bridge guard
        helm.box(0, 0, head_y + 5, head_y + 8, 6, 7, metal.hi)
    if horns is not None:
        for s in (-1, 1):
            if horn_style == "samurai":
                # Sweeping molten oni/samurai crescent horns!
                helm.tube(
                    [
                        (s * 5.0, head_y + 10.5, 4.0, 1.3),
                        (s * 8.5, head_y + 13.0, 3.0, 1.2),
                        (s * 9.5, head_y + 17.5, 2.0, 0.9),
                        (s * 6.5, head_y + 19.5, 1.5, 0.65),
                    ],
                    lambda x, y, z, t: horns.hi if t > 0.45 else horns.mid,
                    bright=horns is MOLTEN_GOLD,
                )
            else:
                helm.tube(
                    [
                        (s * 6.5, head_y + 10.5, 0.5, 1.4),
                        (s * 9.5, head_y + 13.5, 1.5, 1.1),
                        (s * 9.0, head_y + 17.5, 2.5, 0.75),
                    ],
                    lambda x, y, z, t: horns.hi if t > 0.6 else horns.mid,
                )
    if spike_top:
        # Pointed blue knight helmet crest spike
        helm.tube(
            [
                (0.0, head_y + 13.0, 0.0, 2.4),
                (0.0, head_y + 16.5, 0.0, 1.4),
                (0.0, head_y + 19.5, 0.0, 0.6),
            ],
            lambda x, y, z, t: metal.hi if t > 0.5 else metal.light,
        )
    if plume is not None:
        # Tall knight crest plume sweeping from forehead back
        for pz in range(-7, 6):
            arch = round(3.5 - abs(pz - 1) * 0.25)
            for py in range(head_y + 13, head_y + 14 + arch):
                for px in (-1, 0, 1):
                    helm.put(
                        px,
                        py,
                        pz,
                        plume.hi if py >= head_y + 15 else plume.mid,
                        bright=plume is MOLTEN_GOLD,
                    )
        helm.box(
            -1,
            1,
            head_y + 8,
            head_y + 13,
            -8,
            -6,
            plume.mid,
            bright=plume is MOLTEN_GOLD,
        )
    if sun_crown:
        # Radial blazing sun-spikes fanning across HellArmoredBonesMace crown!
        for ang_deg in (-65, -38, -14, 14, 38, 65):
            a = math.radians(ang_deg)
            dx, dy = math.sin(a), math.cos(a)
            helm.tube(
                [
                    (dx * 5.0, head_y + 11.5 + dy * 2.0, 3.0, 1.15),
                    (dx * 9.5, head_y + 13.5 + dy * 6.0, 2.5, 0.75),
                ],
                MOLTEN_GOLD.hi,
                bright=True,
            )


def _add_weapon(
    arm_r: VoxelPart,
    arm_x_in: int,
    hand_y: int,
    kind: str,
    blade: Ramp,
    *,
    glow: bool = False,
) -> None:
    """Attach distinctive Terraria Dungeon melee or ranged weapon to right hand."""
    cx = float(arm_x_in + 2)
    hy = float(hand_y)
    if kind == "axe":
        # Long wooden/iron haft + double-bitted battle axe head angled forward
        arm_r.tube(
            [(cx, hy - 3.0, 1.0, 0.85), (cx, hy + 13.5, 7.5, 0.9)],
            WOOD.mid,
        )
        # Double crescent axe blades
        for dz in (-1, 1):
            arm_r.box(
                int(cx) - 1,
                int(cx) + 1,
                int(hy) + 8,
                int(hy) + 15,
                int(6 + dz * 3),
                int(7 + dz * 5) if dz > 0 else int(6 + dz * 1),
                blade.mid,
                bright=glow,
            )
            edge_z = 12 if dz > 0 else 2
            arm_r.box(
                int(cx),
                int(cx),
                int(hy) + 7,
                int(hy) + 16,
                edge_z,
                edge_z,
                blade.hi,
                bright=glow,
            )
    elif kind == "sword":
        # Hilt + crossguard + broad curved scimitar/greatsword angled forward-up!
        arm_r.box(int(cx) - 1, int(cx) + 1, int(hy) - 2, int(hy) + 1, 1, 3, WOOD.dark)
        arm_r.box(int(cx) - 2, int(cx) + 2, int(hy) + 1, int(hy) + 2, 0, 5, blade.dark)
        for step in range(16):
            by = int(hy) + 2 + step
            bz = 3 + int(step * 0.48) + (1 if step >= 11 else 0)
            w_z = 2 if step < 12 else 1
            arm_r.box(
                int(cx) - 1, int(cx), by, by, bz, bz + w_z, blade.mid, bright=glow
            )
            arm_r.put(int(cx), by, bz + w_z + 1, blade.hi, bright=glow)
    elif kind == "mace":
        # Iron shaft + heavy spiked morningstar head
        arm_r.tube(
            [(cx, hy - 2.0, 1.0, 0.85), (cx, hy + 11.5, 7.0, 0.9)],
            blade.dark,
        )
        arm_r.ellipsoid(cx, hy + 12.5, 7.5, 2.7, 2.7, 2.7, blade.mid, bright=glow)
        for sx, sy, sz in [
            (0, 3.2, 0),
            (0, 0, 3.2),
            (0, 0, -3.2),
            (3.2, 0, 0),
            (-3.2, 0, 0),
            (0, 2.4, 2.4),
        ]:
            arm_r.put(
                round(cx + sx),
                round(hy + 12.5 + sy),
                round(7.5 + sz),
                blade.hi,
                bright=glow,
            )
    elif kind == "flail":
        # Wooden handle + curving iron chain + hanging spiked iron wrecking ball!
        arm_r.tube([(cx, hy - 1.0, 1.0, 0.85), (cx, hy + 5.5, 4.5, 0.85)], WOOD.mid)
        arm_r.tube(
            [
                (cx, hy + 5.5, 4.5, 0.55),
                (cx + 1.0, hy + 6.0, 8.5, 0.55),
                (cx + 1.5, hy + 1.5, 11.0, 0.55),
                (cx + 1.5, hy - 3.5, 11.5, 0.55),
            ],
            SILVER.dark,
        )
        bx, by, bz = cx + 1.5, hy - 5.0, 11.5
        arm_r.ellipsoid(bx, by, bz, 2.6, 2.6, 2.6, blade.mid)
        for dx, dy, dz in [(0, -3, 0), (0, 0, 3), (3, 0, 0), (-3, 0, 0), (0, -2, 2)]:
            arm_r.put(round(bx + dx), round(by + dy), round(bz + dz), SILVER.hi)
    elif kind == "hammer":
        # Massive Paladin's Golden Warhammer!
        arm_r.tube([(cx, hy - 5.0, 1.0, 1.05), (cx, hy + 12.0, 6.0, 1.1)], WOOD.dark)
        arm_r.box(
            int(cx) - 3, int(cx) + 3, int(hy) + 9, int(hy) + 15, 2, 11, PALADIN_GOLD.mid
        )
        arm_r.box(
            int(cx) - 3, int(cx) + 3, int(hy) + 14, int(hy) + 15, 2, 11, PALADIN_GOLD.hi
        )
        arm_r.box(
            int(cx) - 2, int(cx) + 2, int(hy) + 10, int(hy) + 14, 11, 12, SILVER.hi
        )
        arm_r.box(int(cx) - 2, int(cx) + 2, int(hy) + 10, int(hy) + 14, 1, 2, SILVER.hi)
    elif kind == "sniper":
        # Long dark-steel Scoped Sniper Rifle aimed forward!
        arm_r.box(
            int(cx) - 1, int(cx) + 1, int(hy) - 1, int(hy) + 2, -2, 6, GUNMETAL.mid
        )
        arm_r.box(int(cx), int(cx), int(hy) + 1, int(hy) + 2, 6, 20, GUNMETAL.dark)
        arm_r.box(
            int(cx), int(cx), int(hy) + 3, int(hy) + 4, 2, 8, GUNMETAL.light
        )  # scope
        arm_r.put(int(cx), int(hy) + 3, 9, "ff3828", bright=True)
        arm_r.box(
            int(cx), int(cx), int(hy) - 3, int(hy) - 1, 2, 3, GUNMETAL.dark
        )  # grip
    elif kind == "shotgun":
        # Chunky SWAT Tactical Shotgun!
        arm_r.box(
            int(cx) - 1, int(cx) + 1, int(hy) - 1, int(hy) + 2, -1, 13, GUNMETAL.mid
        )
        arm_r.box(
            int(cx) - 1, int(cx) + 1, int(hy) - 1, int(hy), 6, 11, GUNMETAL.dark
        )  # pump
        arm_r.box(int(cx), int(cx), int(hy) + 1, int(hy) + 2, 13, 16, GUNMETAL.light)
    elif kind == "rocket":
        # Heavy Commando Rocket Launcher with red warning stripes!
        arm_r.box(
            int(cx) - 2,
            int(cx) + 2,
            int(hy) - 1,
            int(hy) + 3,
            -5,
            13,
            GUNMETAL.mid,
            cut_xz=1,
        )
        arm_r.box(int(cx) - 2, int(cx) + 2, int(hy) - 1, int(hy) + 3, 9, 11, "d92824")
        arm_r.box(int(cx) - 2, int(cx) + 2, int(hy) - 1, int(hy) + 3, -5, -3, "d92824")
        arm_r.box(int(cx) - 1, int(cx) + 1, int(hy), int(hy) + 2, 13, 14, "16161a")


def _add_shield(
    arm_l: VoxelPart,
    arm_x_in: int,
    hand_y: int,
    main: Ramp,
    rim: Ramp,
    *,
    spiked_fire: bool = False,
    paladin: bool = False,
) -> None:
    """Attach kite shield or blazing spiked fire shield onto left forearm (ArmL)."""
    sx = -arm_x_in - 4
    cy = hand_y + 4
    if spiked_fire:
        # Blazing curved HellArmoredBonesSpikeShield!
        for dy in range(-6, 7):
            hw = 5.2 * math.sqrt(max(0.0, 1.0 - (dy / 6.8) ** 2))
            for dz in range(-int(hw), int(hw) + 1):
                is_edge = abs(dy) >= 5 or abs(dz) >= int(hw) - 1
                arm_l.put(
                    sx - (1 if is_edge else 0),
                    cy + dy,
                    3 + dz,
                    rim.hi if is_edge else main.mid,
                    bright=is_edge,
                )
        # Blazing spikes around rim
        for ang in range(0, 360, 45):
            r = math.radians(ang)
            arm_l.put(
                sx - 2,
                round(cy + math.sin(r) * 7.2),
                round(3 + math.cos(r) * 6.2),
                MOLTEN_GOLD.hi,
                bright=True,
            )
    elif paladin:
        # Tall ornate gold-trimmed Paladin kite shield
        for dy in range(-7, 7):
            w_z = 5 if dy >= -1 else max(1, 5 + (dy + 1) // 2)
            for dz in range(-w_z, w_z + 1):
                is_rim = abs(dz) == w_z or dy in (-7, 6) or dz == 0 or dy == 1
                arm_l.put(
                    sx - (1 if dz == 0 else 0),
                    cy + dy,
                    3 + dz,
                    rim.hi if is_rim else main.light,
                )


def _build_dungeon_humanoid(name: str) -> CharacterRig:
    """Build any of the 23 Post-Plantera Hardmode Dungeon skeletons/casters/elites."""
    rig = CharacterRig(name)
    head_y = STD_HEAD_Y
    torso_bot = STD_TORSO_BOT
    torso_top = STD_TORSO_TOP
    leg_top = STD_LEG_TOP
    arm_hand_y = 14
    arm_sh_y = 24
    is_burly = name == "Paladin"
    arm_x_in = 7 if is_burly else 6
    head_pivot = (0.0, float(head_y), 0.0)

    face = rig.add_part("Head", head_pivot)
    tunic = rig.add_part("Torso", (0.0, float(torso_bot), 0.0))

    skin = BONE_AGED
    shirt = RUST_IRON
    pants = RUST_IRON
    boot = DARK_BOOTS
    eye_glow: str | None = "ff2c24"
    sleeve_end = 18
    bare_legs = False
    weapon_spec: tuple[str, Ramp, bool] | None = None
    shield_spec: str | None = None

    # ---- 12 Armored Bones (Rusty 4, Blue 4, Hell 4) ----
    if name.startswith("RustyArmoredBones"):
        skin = BONE_AGED
        shirt = RUST_IRON
        pants = RUST_IRON
        boot = RUST_TRIM
        build_humanoid_head(face, head_y, skin, "141010")
        if name == "RustyArmoredBonesAxe":
            build_torso(
                tunic, torso_bot, torso_top, RUST_IRON, belt=RUST_TRIM, buckle="cc7440"
            )
            for s in (-1, 1):
                tunic.ellipsoid(s * 7.2, torso_top, 0.0, 2.2, 1.9, 2.5, RUST_TRIM.mid)
            weapon_spec = ("axe", RUST_IRON, False)
        elif name == "RustyArmoredBonesFlail":
            _add_domed_helm(rig, head_y, RUST_IRON, trim=RUST_TRIM.mid)
            build_torso(tunic, torso_bot, torso_top, RUST_IRON, belt=RUST_TRIM)
            weapon_spec = ("flail", RUST_IRON, False)
        elif name == "RustyArmoredBonesSword":
            _add_domed_helm(rig, head_y, RUST_IRON, trim=RUST_TRIM.light)
            build_torso(
                tunic, torso_bot, torso_top, RUST_IRON, belt=RUST_TRIM, buckle="ab7c68"
            )
            weapon_spec = ("sword", RUST_TRIM, False)
        else:  # RustyArmoredBonesSwordNoArmor
            # Bare bone torso + small horned bronze skullcap!
            helm = rig.add_part("Helmet", head_pivot)
            for y in range(head_y + 9, head_y + 14):
                u = (y - head_y - 9) / 4.5
                r = 7.4 * math.sqrt(max(0.0, 1.0 - (u * 0.72) ** 2))
                helm.rounded_layer(y, r, r, r, RUST_TRIM.mid, power=2.2)
            for s in (-1, 1):
                helm.tube(
                    [
                        (s * 5.8, head_y + 11.0, 1.0, 1.2),
                        (s * 8.2, head_y + 13.5, 2.0, 0.7),
                    ],
                    RUST_TRIM.hi,
                )
            _add_ribcage_torso(
                tunic, torso_bot, torso_top, skin, waist_ramp=RUST_IRON, buckle="cc7440"
            )
            shirt = skin
            sleeve_end = 25
            pants = RUST_IRON
            weapon_spec = ("sword", RUST_TRIM, False)

    elif name.startswith("BlueArmoredBones"):
        skin = BONE_AGED
        shirt = BLUE_STEEL
        pants = BLUE_STEEL
        boot = BLUE_STEEL
        build_humanoid_head(face, head_y, skin, "141010")
        if name == "BlueArmoredBones":
            _add_domed_helm(rig, head_y, BLUE_STEEL, trim=SILVER.light, horns=SILVER)
            build_torso(
                tunic, torso_bot, torso_top, BLUE_STEEL, belt=SILVER, buckle="94bdff"
            )
            for s in (-1, 1):
                tunic.ellipsoid(
                    s * 7.2, torso_top, 0.0, 2.3, 2.0, 2.6, BLUE_STEEL.light
                )
        elif name == "BlueArmoredBonesMace":
            _add_domed_helm(rig, head_y, BLUE_STEEL, trim=SILVER.light, spike_top=True)
            _add_ribcage_torso(
                tunic,
                torso_bot,
                torso_top,
                skin,
                waist_ramp=BLUE_STEEL,
                buckle="d4deed",
            )
            shirt = skin
            sleeve_end = 25
            weapon_spec = ("mace", SILVER, False)
        elif name == "BlueArmoredBonesNoPants":
            _add_domed_helm(
                rig, head_y, BLUE_STEEL, visored=True, visor_slit="94bdff", plume=SILVER
            )
            build_torso(
                tunic, torso_bot, torso_top, BLUE_STEEL, belt=SILVER, buckle="d4deed"
            )
            for s in (-1, 1):
                tunic.ellipsoid(s * 7.4, torso_top, 0.0, 2.4, 2.1, 2.6, SILVER.mid)
            bare_legs = True
        else:  # BlueArmoredBonesSword
            _add_domed_helm(
                rig, head_y, BLUE_STEEL, visored=True, visor_slit="ffffff", horns=SILVER
            )
            build_torso(
                tunic, torso_bot, torso_top, BLUE_STEEL, belt=SILVER, buckle="94bdff"
            )
            for s in (-1, 1):
                tunic.ellipsoid(
                    s * 7.3, torso_top, 0.0, 2.3, 2.0, 2.6, BLUE_STEEL.light
                )
            weapon_spec = ("sword", SILVER, False)

    elif name.startswith("HellArmoredBones"):
        skin = BONE_HELL
        shirt = HELL_PLATE
        pants = HELL_PLATE
        boot = HELL_PLATE
        eye_glow = "ffe038"
        build_humanoid_head(face, head_y, skin, "240804")
        build_torso(
            tunic, torso_bot, torso_top, HELL_PLATE, belt=MOLTEN_GOLD, buckle="fff480"
        )
        for s in (-1, 1):
            tunic.ellipsoid(
                s * 7.4, torso_top, 0.0, 2.4, 2.1, 2.7, MOLTEN_GOLD.mid, bright=True
            )
        if name == "HellArmoredBones":
            _add_domed_helm(
                rig,
                head_y,
                HELL_PLATE,
                trim=MOLTEN_GOLD.hi,
                horns=MOLTEN_GOLD,
                horn_style="samurai",
            )
            weapon_spec = ("axe", MOLTEN_GOLD, True)
        elif name == "HellArmoredBonesSpikeShield":
            _add_domed_helm(rig, head_y, HELL_PLATE, trim=MOLTEN_GOLD.mid)
            shield_spec = "fire"
        elif name == "HellArmoredBonesMace":
            _add_domed_helm(rig, head_y, HELL_PLATE, sun_crown=True)
            weapon_spec = ("mace", MOLTEN_GOLD, True)
        else:  # HellArmoredBonesSword
            _add_domed_helm(
                rig, head_y, HELL_PLATE, trim=MOLTEN_GOLD.mid, plume=MOLTEN_GOLD
            )
            weapon_spec = ("sword", MOLTEN_GOLD, True)

    # ---- 6 Post-Plantera Dungeon Casters ----
    elif name in ("RaggedCaster", "RaggedCasterOpenCoat"):
        skin = BONE_PALE
        robe = Ramp.from_hex("8c2b34", "421016", "bd464f", "e67880")
        shirt = robe
        pants = robe
        build_humanoid_head(face, head_y, skin, "141010")
        if name == "RaggedCaster":
            build_torso(
                tunic,
                torso_bot,
                torso_top,
                robe,
                skirt=robe,
                y_skirt_bot=2,
                skirt_trim="421016",
                tie_hex="381014",
            )
        else:
            # Open crimson coat revealing skeleton ribcage down center!
            build_torso(
                tunic, torso_bot, torso_top, skin, coat=robe, skirt=robe, y_skirt_bot=2
            )
            for ry in (torso_top - 2, torso_top - 5, torso_top - 8):
                tunic.box(-2, 2, ry, ry, 4, 5, skin.hi)
                tunic.box(-2, 2, ry - 1, ry - 1, 4, 5, "221818")
        # Tattered high robe collar around neck
        tunic.box(-6, 6, torso_top, torso_top + 2, -5, 2, robe.dark, cut_xz=1)

    elif name in ("Necromancer", "NecromancerArmored"):
        skin = BONE_PALE
        robe = Ramp.from_hex("2e2a8c", "131147", "504cc7", "8684f2")
        cowl = Ramp.from_hex("6b2ca8", "341259", "9a4ce0", "cc88ff")
        shirt = robe
        pants = robe
        build_humanoid_head(face, head_y, skin, "141010")
        build_torso(
            tunic,
            torso_bot,
            torso_top,
            robe,
            skirt=robe,
            y_skirt_bot=2,
            skirt_trim=cowl.light,
            buckle="d938ff" if name == "NecromancerArmored" else None,
        )
        # Draped violet shoulder cowl
        tunic.box(-7, 7, torso_top - 2, torso_top + 1, -5, 5, cowl.mid, cut_xz=2)
        if name == "NecromancerArmored":
            # Glowing magenta chest ring + twin fanned white bone/feather shoulder wings!
            tunic.box(-2, 2, torso_top - 5, torso_top - 2, 5, 6, "e848ff", bright=True)
            tunic.put(0, torso_top - 4, 6, "1a1236")
            for s in (-1, 1):
                for fi, (dx_tip, dy_tip) in enumerate(
                    [(6.5, 8.0), (8.5, 6.2), (10.0, 3.8)]
                ):
                    tunic.tube(
                        [
                            (s * 5.8, torso_top + 0.5 - fi * 0.4, -2.5, 1.35),
                            (s * (5.8 + dx_tip), torso_top + dy_tip, -4.8, 0.95),
                        ],
                        SILVER.hi if fi == 0 else SILVER.light,
                    )

    elif name in ("DiabolistRed", "DiabolistWhite"):
        skin = BONE_PALE
        crimson = Ramp.from_hex("9e1d24", "4f0b10", "d4383e", "ff6e73")
        ivory = Ramp.from_hex("dbd4c5", "7a7366", "f2ece0", "ffffff")
        if name == "DiabolistRed":
            main_r, trim_r = crimson, ivory
        else:
            main_r, trim_r = ivory, crimson
        shirt = main_r
        pants = main_r
        build_humanoid_head(face, head_y, skin, "141010")
        build_torso(
            tunic,
            torso_bot,
            torso_top,
            main_r,
            skirt=main_r,
            y_skirt_bot=2,
            skirt_trim=trim_r.hi,
            tie_hex=trim_r.mid,
        )
        # Wide cultist mantle collar
        tunic.box(-7, 7, torso_top - 2, torso_top + 1, -5, 5, trim_r.light, cut_xz=2)
        tunic.box(-2, 2, 3, torso_top - 1, 5, 6, trim_r.mid)

    # ---- 5 Post-Plantera Dungeon Elites ----
    elif name == "BoneLee":
        skin = BONE_AGED
        ninja_blk = Ramp.from_hex("282a30", "111217", "444752", "646878")
        shirt = skin
        sleeve_end = 25
        bare_legs = True
        build_humanoid_head(face, head_y, skin, "141010")
        # Black ninja cloth hood + half-mask leaving brow/eyes intense + white headband w/ red dot!
        mask = rig.add_part("Mask", head_pivot)
        for y in range(head_y, head_y + 16):
            u = (y - head_y) / 15.0
            r = (
                7.8
                if u < 0.72
                else 7.8 * math.sqrt(max(0.0, 1.0 - ((u - 0.72) / 0.30) ** 2))
            )
            if r >= 1.5:
                mask.rounded_layer(
                    y,
                    r,
                    r,
                    r,
                    lambda x, yy, z: (
                        "f2f5fa" if yy in (head_y + 7, head_y + 8) else ninja_blk.mid
                    ),
                    power=2.2,
                )
        # Eye slit cutout
        for x in range(-4, 5):
            for y in range(head_y + 4, head_y + 7):
                for z in range(5, 9):
                    mask.cells.pop((x, y, z), None)
        # Iconic crimson dot on white headband + fluttering headband tails at back
        mask.box(-1, 1, head_y + 7, head_y + 8, 7, 7, "e62222")
        for s in (-1, 1):
            mask.tube(
                [
                    (s * 2.0, head_y + 7.5, -7.0, 0.9),
                    (s * 4.5, head_y + 4.5, -10.5, 0.7),
                ],
                "f2f5fa",
            )
        _add_ribcage_torso(
            tunic, torso_bot, torso_top, skin, waist_ramp=ninja_blk, buckle="d92828"
        )

    elif name == "Paladin":
        # Massive heroic golden juggernaut knight!
        skin = PALADIN_GOLD
        shirt = PALADIN_GOLD
        pants = PALADIN_GOLD
        boot = PALADIN_GOLD
        build_humanoid_head(face, head_y, SILVER, "141010")
        _add_domed_helm(
            rig,
            head_y,
            PALADIN_GOLD,
            trim=SILVER.hi,
            visored=True,
            visor_slit="fff288",
            plume=SILVER,
        )
        build_torso(
            tunic,
            torso_bot,
            torso_top,
            PALADIN_GOLD,
            belt=SILVER,
            buckle="fff5a8",
            burly=True,
        )
        # Huge ornate gilded pauldrons + chest cross-plate
        tunic.box(-2, 2, torso_bot + 4, torso_top - 1, 5, 6, SILVER.hi)
        tunic.box(-4, 4, torso_top - 4, torso_top - 3, 5, 6, SILVER.hi)
        for s in (-1, 1):
            tunic.ellipsoid(
                s * 8.5, torso_top + 0.5, 0.0, 3.0, 2.7, 3.2, PALADIN_GOLD.hi
            )
        weapon_spec = ("hammer", PALADIN_GOLD, False)
        shield_spec = "paladin"

    elif name == "SkeletonSniper":
        skin = BONE_AGED
        camo = Ramp.from_hex("646b4c", "303624", "8b946c", "b2bd8e")
        navy = Ramp.from_hex("283e6e", "121e38", "4464a8", "7092d9")
        shirt = camo
        pants = camo
        boot = navy
        build_humanoid_head(face, head_y, skin, "141010")
        # Navy tactical beret/hood + red sniper targeting monocle
        _add_domed_helm(rig, head_y, navy, trim=camo.mid)
        face.box(2, 4, head_y + 4, head_y + 6, 6, 7, "ff2828", bright=True)
        build_torso(tunic, torso_bot, torso_top, camo, belt=DARK_BOOTS, buckle="d9b438")
        # Diagonal tactical bandolier
        for i in range(8):
            tunic.put(-4 + i, torso_bot + 3 + i, 5, DARK_BOOTS.mid)
        weapon_spec = ("sniper", GUNMETAL, False)

    elif name == "TacticalSkeleton":
        skin = BONE_AGED
        swat = Ramp.from_hex("2b3c5e", "141c2e", "48608f", "708cc2")
        shirt = swat
        pants = swat
        boot = DARK_BOOTS
        build_humanoid_head(face, head_y, skin, "141010")
        # Heavy SWAT riot helmet + pale cyan ballistic face visor
        _add_domed_helm(rig, head_y, swat, trim="8fd4f5")
        helm = rig.parts[-1]
        for x in range(-5, 6):
            for y in range(head_y + 3, head_y + 8):
                helm.put(x, y, 7, "a8e2ff" if y == head_y + 7 else "6faad4")
        build_torso(tunic, torso_bot, torso_top, swat, belt=DARK_BOOTS, buckle="8a96ab")
        # Kevlar chest plate ridges
        tunic.box(-4, 4, torso_bot + 4, torso_top - 2, 4, 6, GUNMETAL.mid)
        weapon_spec = ("shotgun", GUNMETAL, False)

    elif name == "SkeletonCommando":
        skin = BONE_AGED
        rig_col = Ramp.from_hex("474b54", "202226", "6b717d", "9299a8")
        shirt = skin
        sleeve_end = 25
        pants = rig_col
        boot = Ramp.from_hex("7a2c24", "3b120e", "ab4236", "d96458")
        build_humanoid_head(face, head_y, skin, "141010")
        # Red tactical headband & cyber-goggles
        face.box(-6, 6, head_y + 5, head_y + 7, -6, 6, "b82420")
        for s in (-1, 1):
            face.box(s * 2, s * 4, head_y + 4, head_y + 6, 6, 7, "ff3828", bright=True)
        _add_ribcage_torso(
            tunic, torso_bot, torso_top, skin, waist_ramp=rig_col, buckle="d92824"
        )
        # Heavy red-and-steel twin rocket backpack on back!
        tunic.box(-5, 5, torso_bot + 2, torso_top + 2, -10, -5, GUNMETAL.mid, cut_xz=1)
        for s in (-1, 1):
            tunic.box(s * 2, s * 4, torso_bot + 3, torso_top + 3, -11, -7, "c72420")
            tunic.put(s * 3, torso_top + 4, -9, "ffaa24", bright=True)
        weapon_spec = ("rocket", GUNMETAL, False)
    else:
        raise ValueError(f"Unknown Dungeon humanoid: {name}")

    if name != "Paladin":
        _add_skull_features(face, head_y, eye_glow=eye_glow, jaw_bone=skin)
    else:
        for coord in [k for k in face.cells if abs(k[0]) >= 7]:
            face.cells.pop(coord, None)

    arm_r = build_arm_right(
        arm_hand_y,
        arm_sh_y,
        shirt,
        skin,
        x_inner=arm_x_in,
        sleeve_end_y=sleeve_end,
    )
    arm_r_part, arm_l_part = rig.add_mirrored_pair("Arm", arm_r)
    if weapon_spec is not None:
        _add_weapon(
            arm_r_part,
            arm_x_in,
            arm_hand_y,
            weapon_spec[0],
            weapon_spec[1],
            glow=weapon_spec[2],
        )
    if shield_spec == "fire":
        _add_shield(
            arm_l_part, arm_x_in, arm_hand_y, HELL_PLATE, MOLTEN_GOLD, spiked_fire=True
        )
    elif shield_spec == "paladin":
        _add_shield(
            arm_l_part, arm_x_in, arm_hand_y, SILVER, PALADIN_GOLD, paladin=True
        )

    if bare_legs:
        _add_bare_skeleton_legs(rig, leg_top, skin)
    else:
        leg_r = build_leg_right(leg_top, pants, boot)
        rig.add_mirrored_pair("Leg", leg_r)
    return rig


def _build_bat(name: str) -> CharacterRig:
    """Build any of the 10 Terraria Bats with sculpted head, ears, fangs & WingL/WingR."""
    rig = CharacterRig(name)
    body = rig.add_part("Body", (0.0, 0.0, 0.0))

    # Tier & palette setup sourced directly from vanilla NPC sprites
    style = "small"
    body_ramp = Ramp.from_hex("1e508a", "0c2240", "387ac4", "72b2f5")
    wing_ramp = Ramp.from_hex("184275", "0a1d36", "2e69ad", "5e9ce0")
    eye_hex = "e8fbff"
    face_ramp: Ramp | None = None
    glow_wings = False
    glow_body = False
    has_fangs = False
    has_spore_cap = False

    if name == "CaveBat":
        pass
    elif name == "JungleBat":
        body_ramp = Ramp.from_hex("7d4c1e", "3b200a", "ad6d30", "d99654")
        wing_ramp = Ramp.from_hex("633a14", "2e1806", "8f5722", "ba7c3e")
        eye_hex = "fff4d4"
    elif name == "Hellbat":
        body_ramp = Ramp.from_hex("a81a10", "4d0804", "e0361e", "ff7a38")
        wing_ramp = Ramp.from_hex("8c120a", "400602", "c42616", "f55628")
        eye_hex = "fff46e"
        glow_wings = True
    elif name == "SporeBat":
        body_ramp = Ramp.from_hex("7b8ca8", "343d52", "a8bad9", "dce8ff")
        wing_ramp = Ramp.from_hex("2c48c4", "121e63", "4e74f2", "8cb4ff")
        eye_hex = "5cf5ff"
        has_spore_cap = True
    elif name == "GiantBat":
        style = "giant"
        body_ramp = Ramp.from_hex("1f68b0", "0c2f59", "3c90e0", "7cc2ff")
        wing_ramp = Ramp.from_hex("185491", "092445", "2e78bf", "62abed")
        eye_hex = "ffffff"
        has_fangs = True
    elif name == "IlluminantBat":
        style = "giant"
        body_ramp = Ramp.from_hex("b51ec4", "590a63", "e34af2", "ff99ff")
        wing_ramp = Ramp.from_hex("8f129c", "42064a", "c430d4", "f575ff")
        eye_hex = "ffffff"
        has_fangs = True
        glow_body = True
        glow_wings = True
    elif name == "IceBat":
        style = "elemental"
        body_ramp = Ramp.from_hex("74c4d9", "2d687d", "a8e8f7", "e8fcff")
        wing_ramp = Ramp.from_hex("58a8c2", "204f63", "8ed8ed", "d4f7ff")
        eye_hex = "ffffff"
        glow_body = True
    elif name == "Lavabat":
        style = "elemental"
        body_ramp = Ramp.from_hex("d92c0e", "660c04", "ff6e14", "ffdb38")
        wing_ramp = Ramp.from_hex("c4220a", "590903", "ff5a10", "ffcc28")
        eye_hex = "fff780"
        glow_body = True
        glow_wings = True
    elif name == "VampireBat":
        style = "elemental"
        body_ramp = Ramp.from_hex("222026", "0c0b0e", "3e3a45", "5e5869")
        face_ramp = Ramp.from_hex("e6e4e8", "8f8c96", "f7f6fa", "ffffff")
        wing_ramp = Ramp.from_hex("9e1218", "4a0608", "d6242c", "ff5258")
        eye_hex = "ff2424"
        has_fangs = True
    elif name == "GiantFlyingFox":
        style = "fox"
        body_ramp = Ramp.from_hex("6b8c20", "2e400a", "96bf36", "c4eb62")
        wing_ramp = Ramp.from_hex("526e16", "243308", "7ca328", "abd448")
        eye_hex = "fff038"
        has_fangs = True
    else:
        raise ValueError(f"Unknown bat: {name}")

    # Body dimensions by tier
    if style == "small":
        rx, ry, rz = 4.6, 4.4, 4.4
        cy = 8.0
        wing_span, wing_h = 13, 9
    elif style == "giant":
        rx, ry, rz = 6.0, 5.8, 5.5
        cy = 10.0
        wing_span, wing_h = 17, 11
    elif style == "elemental":
        rx, ry, rz = 5.4, 5.4, 5.0
        cy = 10.5
        wing_span, wing_h = 18, 12
    else:  # GiantFlyingFox
        rx, ry, rz = 7.2, 6.8, 6.8
        cy = 12.0
        wing_span, wing_h = 22, 14

    # Plump furry bat torso/head
    body.ellipsoid(
        0.0,
        cy,
        0.0,
        rx,
        ry,
        rz,
        lambda x, y, z: (
            body_ramp.hi
            if y >= cy + ry * 0.45
            else (body_ramp.dark if y <= cy - ry * 0.55 else body_ramp.mid)
        ),
        bright=glow_body,
    )
    # Pale Dracula face mask on VampireBat
    if face_ramp is not None:
        body.ellipsoid(
            0.0, cy + 0.5, rz * 0.42, rx * 0.82, ry * 0.78, rz * 0.65, face_ramp.light
        )

    # Pointed bat ears
    ear_h = 4.5 if style == "small" else (6.5 if style == "fox" else 5.5)
    ear_col = face_ramp if face_ramp is not None else body_ramp
    for s in (-1, 1):
        body.tube(
            [
                (s * (rx * 0.52), cy + ry * 0.62, 0.5, 1.6),
                (s * (rx * 0.72), cy + ry * 0.62 + ear_h, 0.5, 0.75),
            ],
            ear_col.light,
            bright=glow_body,
        )
        # Inner pink/dark ear notch
        body.put(
            round(s * rx * 0.58), round(cy + ry * 0.85), round(rz * 0.35), ear_col.dark
        )

    # Glowing mushroom cap on SporeBat
    if has_spore_cap:
        body.ellipsoid(0.0, cy + ry + 1.5, 0.0, 4.4, 2.5, 4.2, "48c8ff", bright=True)
        for sx, sz in [(-2, 2), (2, 2), (0, -2), (-2, -1)]:
            body.put(sx, int(cy + ry + 3), sz, "b8f8ff", bright=True)

    # Bright expressive eyes on front face
    ez = round(rz)
    ex = max(2, round(rx * 0.42))
    ey = round(cy + 1.0)
    for s in (-1, 1):
        body.box(
            s * ex,
            s * (ex + (1 if style == "fox" else 0)),
            ey,
            ey + 1,
            ez - 1,
            ez,
            eye_hex,
            bright=True,
        )

    # Fierce open red mouth & white fangs on GiantBat / IlluminantBat / VampireBat / FlyingFox
    if has_fangs:
        mw = 3 if style == "fox" else 2
        my = round(cy - 2.0)
        body.box(-mw, mw, my - 1, my, ez - 1, ez, "8f1218")
        for s in (-1, 1):
            body.put(s * (mw - 1), my, ez, "ffffff")
            if style == "fox":
                body.put(s * (mw - 1), my - 1, ez, "ffffff")
    # Small bat hind claws hanging at bottom
    for s in (-1, 1):
        body.box(s * 2, s * 2, int(cy - ry - 2), int(cy - ry), -1, 1, body_ramp.dark)

    # Articulated WingR + mirrored WingL (iconic swept-up V-bat silhouette!)
    wing_r = VoxelPart("WingR", (rx * 0.8, cy + 0.5, 0.0))
    x_start = round(rx * 0.65)
    for dx in range(wing_span):
        t = dx / max(1, wing_span - 1)
        wx = x_start + dx
        # Leading wing-bone sweeps upward in a dynamic V arch
        top_y = cy + 1.0 + (wing_h + 2.0) * (t**0.88)
        # Fuller scalloped bat membrane with zero thin pinch gaps
        scallop = abs(math.sin(t * math.pi * 2.0)) * (
            2.2 if style in ("elemental", "fox") else 1.5
        )
        bot_y = (
            cy - 3.6 + (wing_h + 1.5) * 0.36 * t + scallop - (1.8 if t > 0.85 else 0.0)
        )
        wz = -round(t * 2.5)
        for wy in range(round(bot_y), round(top_y) + 1):
            is_bone = wy >= round(top_y) - 1 or (
                dx in (wing_span // 3, (2 * wing_span) // 3)
            )
            col = (
                wing_ramp.hi
                if is_bone
                else (wing_ramp.dark if wy <= round(bot_y) else wing_ramp.mid)
            )
            if has_spore_cap and (dx + wy) % 5 == 0 and not is_bone:
                col = "64f2ff"
            wing_r.put(
                wx,
                wy,
                wz,
                col,
                bright=glow_wings or (has_spore_cap and col == "64f2ff"),
            )
            if is_bone or t < 0.55:
                wing_r.put(wx, wy, wz - 1, wing_ramp.dark, bright=glow_wings)
    rig.add_mirrored_pair("Wing", wing_r)
    return rig


def _build_harpy() -> CharacterRig:
    """NPC 48 Harpy: Cobalt-haired sky bird-woman with massive cobalt & crimson feathered wings!"""
    rig = CharacterRig("Harpy")
    skin = Ramp.from_hex("f2b896", "9e6346", "ffd4b8", "ffeae0")
    hair = Ramp.from_hex("1c5ec4", "0c2a66", "4896f2", "8accff")
    wing_blue = Ramp.from_hex("1a54b5", "0b2459", "3e88eb", "82c4ff")
    wing_red = Ramp.from_hex("b81b28", "5c0a12", "de2a38", "f24b56")
    talon = Ramp.from_hex("e0a424", "75500a", "ffd052", "fff09e")

    head_y = 20
    face = rig.add_part("Head", (0.0, float(head_y), 0.0))
    build_humanoid_head(face, head_y, skin, "1b356b")
    # Lush cobalt-blue flowing harpy hair & bangs fully covering crown (zero scalp clip!)
    hair_p = rig.add_part("Hair", (0.0, float(head_y), 0.0))
    for y in range(head_y + 2, head_y + 16):
        u = (y - head_y) / 15.0
        r = (
            7.8
            if u < 0.72
            else 7.8 * math.sqrt(max(0.0, 1.0 - ((u - 0.72) / 0.30) ** 2))
        )
        if r >= 1.5:
            hair_p.rounded_layer(
                y, r, r, r, hair.hi if y >= head_y + 12 else hair.mid, power=2.2
            )
    for x in range(-4, 5):
        for y in range(head_y + 1, head_y + 8):
            for z in range(5, 9):
                hair_p.cells.pop((x, y, z), None)
    # Iconic cobalt bangs sweeping across forehead
    hair_p.box(-5, 5, head_y + 8, head_y + 10, 5, 7, hair.light)
    hair_p.box(-3, 2, head_y + 7, head_y + 8, 6, 7, hair.hi)
    # Flowing side hair locks & back feathers
    for s in (-1, 1):
        hair_p.box(s * 5, s * 7, head_y - 2, head_y + 7, 0, 5, hair.mid)
    hair_p.box(-6, 6, head_y - 4, head_y + 5, -8, -5, hair.dark)

    # Peachy upper torso + cobalt feathered tunic & crimson-trimmed avian skirt + golden talons
    body = rig.add_part("Torso", (0.0, 10.0, 0.0))
    build_torso(
        body, 10, 19, skin, skirt=wing_blue, y_skirt_bot=6, skirt_trim=wing_red.mid
    )
    body.box(-5, 5, 10, 14, -4, 4, wing_blue.mid, cut_xz=1)
    body.box(-4, 4, 14, 15, 3, 4, wing_red.mid)
    # Avian legs & golden talons
    for s in (-1, 1):
        body.tube([(s * 2.5, 7.0, 0.0, 1.3), (s * 2.5, 2.0, 0.5, 1.0)], wing_blue.mid)
        body.box(s * 2 - 1, s * 2 + 1, 0, 1, -1, 3, talon.mid)
        body.put(s * 2, 0, 4, talon.hi)

    # Huge sweeping feathered cobalt-blue & deep crimson-rimmed WingR + WingL!
    wing_r = VoxelPart("WingR", (5.5, 18.0, -1.0))
    for dx in range(21):
        t = dx / 20.0
        wx = 5 + dx
        top_y = 18.0 + 13.5 * math.sin(t * math.pi * 0.62) + t * 3.0
        bot_y = 10.5 + 8.5 * (t**1.1) - (2.5 if dx % 4 == 0 else 0.0)
        wz = -2 - round(t * 4.5)
        for wy in range(round(bot_y), round(top_y) + 1):
            frac = (wy - bot_y) / max(1.0, top_y - bot_y)
            if frac > 0.80:
                col = wing_red.light if t > 0.35 else wing_red.mid
            elif frac < 0.25:
                col = wing_blue.dark
            else:
                col = wing_blue.hi if dx % 3 == 0 else wing_blue.mid
            wing_r.put(wx, wy, wz, col)
            wing_r.put(wx, wy, wz - 1, wing_blue.dark if frac < 0.78 else wing_red.dark)
    rig.add_mirrored_pair("Wing", wing_r)
    return rig


def _build_bird_flyer(name: str) -> CharacterRig:
    """NPC 61 Vulture & NPC 301 Raven with sculpted avian head, beak, talons & feathered WingL/WingR."""
    rig = CharacterRig(name)
    body = rig.add_part("Body", (0.0, 0.0, 0.0))

    if name == "Vulture":
        plumage = Ramp.from_hex("806848", "3d301f", "ab8f68", "e8dbb8")
        neck = Ramp.from_hex("dcd6c8", "8f8778", "f2ede0", "ffffff")
        head_r = Ramp.from_hex("a63c78", "54193b", "d466a4", "f299cc")
        beak = Ramp.from_hex("e0cfa8", "827354", "f5ebd0", "ffffff")
        talon = Ramp.from_hex("c44c92", "632048", "e87ab8", "ffb3de")
        rx, ry, rz = 6.2, 5.4, 7.6
        cy = 10.0
        wing_span = 20
        eye_hex = "ffe848"
    else:  # Raven
        plumage = Ramp.from_hex("2c2047", "120c21", "483673", "735ca8")
        neck = plumage
        head_r = plumage
        beak = Ramp.from_hex("3d3847", "1a1721", "605970", "88809e")
        talon = Ramp.from_hex("282430", "110f17", "423c4f", "625a73")
        rx, ry, rz = 4.6, 4.2, 6.2
        cy = 9.0
        wing_span = 16
        eye_hex = "ff9624"

    # Plump sloped avian torso
    body.ellipsoid(
        0.0,
        cy,
        0.0,
        rx,
        ry,
        rz,
        lambda x, y, z: (
            plumage.hi
            if y >= cy + ry * 0.45
            else (plumage.dark if y <= cy - ry * 0.45 else plumage.mid)
        ),
    )
    # Fluffy white ruff collar on Vulture
    if name == "Vulture":
        body.ellipsoid(0.0, cy + 2.8, rz * 0.55, 5.2, 3.0, 3.6, neck.light)

    # Avian head jutting forward + curved hooked beak
    hy = cy + ry * 0.55 + (1.5 if name == "Vulture" else 0.8)
    hz = rz * 0.85
    hr = 3.8 if name == "Vulture" else 3.2
    body.ellipsoid(0.0, hy, hz, hr, hr * 0.92, hr * 1.05, head_r.mid)
    # Curved beak
    body.tube(
        [
            (0.0, hy - 0.2, hz + hr * 0.7, 1.6),
            (0.0, hy - 0.8, hz + hr + 2.8, 1.1),
            (0.0, hy - 2.6, hz + hr + 4.0, 0.65),
        ],
        beak.light,
    )
    # Expressive side eyes
    for s in (-1, 1):
        body.put(
            round(s * (hr - 0.5)),
            round(hy + 0.8),
            round(hz + hr * 0.45),
            eye_hex,
            bright=True,
        )

    # Fanned tail feathers extending backward
    for dx in range(-3, 4):
        for dz in range(6):
            ty = round(cy - 1.0 + dz * 0.2)
            tz = round(-rz - dz)
            body.put(dx, ty, tz, plumage.dark if dz % 2 == 0 else plumage.mid)

    # Talons tucked beneath body
    for s in (-1, 1):
        body.tube(
            [(s * 2.5, cy - ry + 1.0, 0.5, 1.0), (s * 2.5, cy - ry - 3.5, 1.5, 0.8)],
            talon.mid,
        )
        for tz in (-1, 1, 3):
            body.put(round(s * 2.5), round(cy - ry - 4.0), tz + 1, talon.light)

    # Broad layered feathered WingR + mirrored WingL!
    wing_r = VoxelPart("WingR", (rx * 0.85, cy + 1.5, 0.0))
    x0 = round(rx * 0.75)
    for dx in range(wing_span):
        t = dx / max(1, wing_span - 1)
        wx = x0 + dx
        arch = math.sin(t * math.pi * 0.72)
        top_y = cy + 1.5 + arch * (9.5 if name == "Vulture" else 7.5)
        bot_y = cy - 1.5 + arch * 3.0 - (2.0 if dx % 3 == 0 else 0.0)
        for dz in range(-3, 2):
            wz = dz - round(t * 2.5)
            if dz == 1 and t > 0.65:
                continue
            for wy in range(round(bot_y), round(top_y) + 1):
                is_tip = wy <= round(bot_y) + 1 or t > 0.85
                col = (
                    plumage.hi
                    if (name == "Vulture" and is_tip)
                    else (plumage.light if wy >= round(top_y) - 1 else plumage.mid)
                )
                if dz <= -2:
                    col = plumage.dark
                wing_r.put(wx, wy, wz, col)
    rig.add_mirrored_pair("Wing", wing_r)
    return rig


def build_enemy_d4(name: str) -> tuple[CharacterRig, float]:
    """Build any of the 36 Batch D4 enemies and return (rig, voxel_size)."""
    bats = {
        "CaveBat",
        "JungleBat",
        "Hellbat",
        "GiantBat",
        "IlluminantBat",
        "IceBat",
        "Lavabat",
        "GiantFlyingFox",
        "VampireBat",
        "SporeBat",
    }
    if name in bats:
        vox = (
            0.030
            if name in ("CaveBat", "JungleBat", "Hellbat", "SporeBat")
            else (0.036 if name == "GiantFlyingFox" else 0.033)
        )
        return _build_bat(name), vox
    if name == "Harpy":
        return _build_harpy(), 0.038
    if name in ("Vulture", "Raven"):
        return _build_bird_flyer(name), (0.036 if name == "Vulture" else 0.032)
    vox = VOXEL * 1.18 if name == "Paladin" else VOXEL
    return _build_dungeon_humanoid(name), vox


def render_previews(out_dir: Path) -> None:
    from PIL import Image, ImageDraw

    names = [e[0] for e in ENEMIES_D4]
    gd = """extends SceneTree
func _initialize():
\t_run.call_deferred()
func _run():
\tvar out_dir = OS.get_environment("ENEMY_D4_OUT")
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
    (out_dir / "render_d4.gd").write_text(gd)
    (out_dir / "project.godot").write_text(
        'config_version=5\n[application]\nconfig/name="EnemyD4Preview"\n'
    )
    env = os.environ.copy()
    env["ENEMY_D4_OUT"] = str(out_dir)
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
            "render_d4.gd",
        ],
        env=env,
        check=True,
    )

    shots = out_dir / "shots"
    img_root = ROOT / "vanilla-resource/Images"
    sprite_map = {n: (nid, fr, pf) for n, nid, fr, pf in ENEMIES_D4}

    def load_vanilla(n: str, size: int = 200) -> Image.Image:
        card = Image.new("RGBA", (size, size), (36, 50, 72, 255))
        nid, frames, pf = sprite_map[n]
        p = img_root / f"NPC_{nid}.png"
        if p.exists():
            im = Image.open(p).convert("RGBA")
            fh = im.height // frames
            f0 = im.crop((0, pf * fh, im.width, (pf + 1) * fh))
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
    party.save(out_dir / "party_enemies_d4.png")

    headers = ["Vanilla 2D", "3D Front", "3D 3/4", "3D Side", "3D Back"]
    cell, label_w, header_h = 200, 230, 34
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
            sd.text((10, y0 + cell // 2 - 8), n[:28], fill=(240, 245, 255, 255))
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
        f"""<!doctype html><html><head><meta charset="utf-8"><title>Batch D4: 36 Hardmode Dungeon &amp; Bat/Flyer Enemies Review</title>
<style>body{{background:#182232;color:#e6eef8;font-family:sans-serif;padding:20px}}img{{display:block;margin:12px 0}}</style>
</head><body>
<h1>Batch D4 — 36 Post-Plantera Hardmode Dungeon (23) &amp; Bats/Classic Flyers (13)</h1>
<h2>Hero Lineup (36 Enemies)</h2>
<img src="party_enemies_d4.png" style="max-width:100%;border:1px solid #456;">
{imgs_html}
</body></html>"""
    )
    print(
        f"Rendered Batch D4 party + {len(sheet_files)} sheets in {out_dir}", flush=True
    )


def main() -> None:
    argv = sys.argv[1:]
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]
    OUT.mkdir(parents=True, exist_ok=True)
    if "--render-only" in argv:
        render_previews(OUT)
        return
    for name, _, _, _ in ENEMIES_D4:
        rig, vox = build_enemy_d4(name)
        rig.export_blender(OUT, voxel_size=vox, save_blend=True)
        print(
            f"Exported Enemy D4: {name} ({sum(len(p.cells) for p in rig.parts)} voxels, vox={vox:.4f})",
            flush=True,
        )
    (OUT / "manifest.json").write_text(json.dumps([e[0] for e in ENEMIES_D4], indent=2))
    print(f"Built {len(ENEMIES_D4)} Batch D4 enemies in {OUT}", flush=True)


if __name__ == "__main__":
    main()
