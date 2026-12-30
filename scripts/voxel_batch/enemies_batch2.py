"""Batch D2 — All 36 Zombie-Family & Night-Undead 3D Enemy Models.

Covers 100% of vanilla Terraria 1.4.5.8 Zombie-family enemies at 0.041m 2x
high-craft voxel resolution (exact 1.886m humanoid parity with Town NPCs v2
and zombie.tscn) with articulated ArmL/ArmR/LegL/LegR pivots, baked corner AO,
and authentic costumes/weapons/gore details — plus the floating multi-eyed
Blood Moon Drippler!

Outputs ONLY to .godot/batch-d2-enemies/ for visual approval before packing.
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
    hex_to_rgb,
)

OUT = ROOT / ".godot/batch-d2-enemies"

STD_LEG_TOP = 13
STD_TORSO_BOT = 12
STD_TORSO_TOP = 25
STD_HEAD_Y = 26

SHORT_LEG_TOP = 10
SHORT_TORSO_BOT = 9
SHORT_TORSO_TOP = 21
SHORT_HEAD_Y = 22

# (InternalName, vanilla_npc_id, vanilla_frame_count) — all 36 Zombie-family enemies
ENEMIES_D2: list[tuple[str, int, int]] = [
    ("Zombie", 3, 3),
    ("DoctorBones", 52, 3),
    ("TheGroom", 53, 3),
    ("BaldZombie", 132, 3),
    ("ZombieEskimo", 161, 3),
    ("PincushionZombie", 186, 3),
    ("SlimedZombie", 187, 3),
    ("SwampZombie", 188, 3),
    ("TwiggyZombie", 189, 3),
    ("FemaleZombie", 200, 3),
    ("ZombieRaincoat", 223, 3),
    ("ZombieMushroom", 254, 3),
    ("ZombieMushroomHat", 255, 3),
    ("ZombieDoctor", 319, 3),
    ("ZombieSuperman", 320, 3),
    ("ZombiePixie", 321, 3),
    ("ZombieXmas", 331, 3),
    ("ZombieSweater", 332, 3),
    ("ZombieElf", 338, 15),
    ("ZombieElfBeard", 339, 15),
    ("ZombieElfGirl", 340, 15),
    ("ArmedZombie", 430, 7),
    ("ArmedZombieEskimo", 431, 7),
    ("ArmedZombiePincussion", 432, 7),
    ("ArmedZombieSlimed", 433, 7),
    ("ArmedZombieSwamp", 434, 7),
    ("ArmedZombieTwiggy", 435, 7),
    ("ArmedZombieCenx", 436, 7),
    ("BloodZombie", 489, 9),
    ("Drippler", 490, 8),
    ("TheBride", 536, 3),
    ("ZombieMerman", 586, 15),
    ("TorchZombie", 590, 3),
    ("ArmedTorchZombie", 591, 7),
    ("MaggotZombie", 632, 16),
    ("MossZombie", 691, 3),
]

# Shared authentic Terraria zombie palettes
ZOMBIE_SKIN = Ramp.from_hex("9cb376", "5c7040", "b8cf90", "d4e8b0")
SWAMP_SKIN = Ramp.from_hex("a8ba72", "5e6e38", "c8d98e", "e4f2b3")
FROST_SKIN = Ramp.from_hex("9eb8cc", "5c7285", "bfd8eb", "e0f0fc")
SPORE_SKIN = Ramp.from_hex("9aa6ba", "545e70", "bdc9de", "e0eaff")
BLOOD_FLESH = Ramp.from_hex("c42228", "680810", "e8464c", "ff8085")
MERMAN_SKIN = Ramp.from_hex("667060", "32382e", "8a9682", "b0bda8")
CLASSIC_SHIRT = Ramp.from_hex("7a6652", "423529", "9e866e", "bda68e")
CLASSIC_PANTS = Ramp.from_hex("594c3f", "2e261f", "786858", "968574")
DARK_BOOTS = Ramp.from_hex("38312b", "1c1815", "524840", "6e6156")
DARK_HAIR = Ramp.from_hex("302c2a", "171514", "4a4442", "665e5b")
BROWN_HAIR = Ramp.from_hex("6e4726", "3b2410", "946438", "b88452")
BLOOD_RED = hex_to_rgb("9e1418")
BLOOD_BRIGHT = hex_to_rgb("cc2428")


def _add_gore_stains(
    tunic: VoxelPart, y_bot: int, y_top: int, *, heavy: bool = False
) -> None:
    """Authentic Terraria crimson blood stains across torn zombie torso."""
    spots = [
        (-2, y_top - 4, 5),
        (-1, y_top - 4, 5),
        (-2, y_top - 5, 5),
        (2, y_bot + 3, 5),
        (3, y_bot + 2, 5),
        (0, y_bot + 4, 5),
    ]
    if heavy:
        spots.extend(
            [
                (-3, y_top - 2, 5),
                (3, y_top - 3, 5),
                (-1, y_bot + 2, 5),
                (1, y_top - 6, 5),
                (0, y_top - 3, -5),
                (-2, y_bot + 3, -5),
            ]
        )
    for x, y, z in spots:
        tunic.put(x, y, z, BLOOD_BRIGHT if (x + y) % 2 == 0 else BLOOD_RED)


def _add_zombie_face_marks(
    face: VoxelPart, head_y: int, *, glowing_eyes: str | None = None
) -> None:
    """Give a humanoid head unmistakable Terraria undead hollow eyes & grimace."""
    # Deep dark sunken eye sockets or glowing monster eyes
    for s in (-1, 1):
        if glowing_eyes:
            face.put(s * 3, head_y + 5, 6, glowing_eyes, bright=True)
            face.put(s * 2, head_y + 5, 6, glowing_eyes, bright=True)
            face.put(s * 3, head_y + 6, 6, "280e0e")
        else:
            face.put(s * 3, head_y + 5, 6, "1c1816")
            face.put(s * 2, head_y + 5, 6, "2e241e")
    # Undead grimace mouth + tiny crimson blood trickle on chin
    for mx in (-2, -1, 0, 1, 2):
        face.put(mx, head_y + 2, 6, "2e1818")
    face.put(1, head_y + 1, 6, BLOOD_RED)


def _attach_arm_club(
    arm_r: VoxelPart,
    arm_x_in: int,
    hand_y: int,
    club_ramp: Ramp,
    *,
    bloody: bool = True,
    flaming: bool = False,
) -> None:
    """Sculpt a zombie-arm club or flaming torch-club raised diagonally upward-forward from right hand!"""
    cx = arm_x_in + 2.0
    # Raised 50-deg club posture: unmistakably a wielded club in rest view AND swings forward-down when ArmR pitches!
    arm_r.tube(
        [
            (cx, hand_y + 1.0, 2.0, 1.3),
            (cx + 0.3, hand_y + 5.0, 5.0, 1.45),
            (cx + 0.6, hand_y + 9.5, 8.2, 1.55),
            (cx + 0.8, hand_y + 13.0, 10.5, 1.3),
        ],
        lambda x, y, z, t: (
            BLOOD_BRIGHT
            if bloody and t > 0.68 and int(y + z) % 2 == 0
            else club_ramp.hi
            if t >= 0.65
            else club_ramp.dark
            if t < 0.25
            else club_ramp.mid
        ),
    )
    if flaming:
        # Blazing torch fire at club tip!
        arm_r.ellipsoid(
            cx + 0.8,
            hand_y + 15.6,
            11.0,
            2.2,
            3.2,
            2.2,
            lambda x, y, z: (
                "fff588"
                if y >= hand_y + 16
                else "ff9418"
                if y >= hand_y + 14
                else "e63210"
            ),
            bright=True,
        )


def _attach_upright_torch(arm_r: VoxelPart, arm_x_in: int, hand_y: int) -> None:
    """TorchZombie's upright lit wooden torch with blazing bright fire."""
    cx = arm_x_in + 2.0
    wood = Ramp.from_hex("7a4c24", "3d240e", "a36b38", "c98e58")
    arm_r.tube(
        [(cx, hand_y - 1.0, 3.0, 1.05), (cx, hand_y + 8.5, 4.0, 1.1)],
        wood.mid,
    )
    arm_r.ellipsoid(
        cx,
        hand_y + 11.5,
        4.0,
        2.1,
        3.2,
        2.1,
        lambda x, y, z: (
            "fff68f" if y >= hand_y + 12 else "ff9c1a" if y >= hand_y + 10 else "e83812"
        ),
        bright=True,
    )


def _add_pincushion_arrows(rig: CharacterRig, head_y: int, torso_top: int) -> None:
    """3 wooden feathered arrows skewering PincushionZombie's head & chest!"""
    arrows = rig.add_part("Arrows", (0.0, float(head_y), 0.0))
    wood = hex_to_rgb("8c5a2b")
    fletch = hex_to_rgb("e8e2d8")
    tip = hex_to_rgb("b8c2cc")
    specs = [
        ((-10.0, head_y + 8.0, 2.0), (9.5, head_y + 6.0, 1.0)),
        ((9.5, head_y + 3.0, 4.5), (-9.0, head_y + 4.5, -2.5)),
        ((-9.0, torso_top - 4.0, 5.5), (9.5, torso_top - 5.5, 4.0)),
    ]
    for p0, p1 in specs:
        arrows.tube(
            [(*p0, 0.7), (*p1, 0.7)],
            lambda x, y, z, t: fletch if t < 0.18 else tip if t > 0.85 else wood,
        )


def _add_blue_slime_head(rig: CharacterRig, head_y: int) -> None:
    """Plump glossy blue Slime completely engulfing SlimedZombie's head!"""
    slime_p = rig.add_part("SlimeHead", (0.0, float(head_y), 0.0))
    blue = Ramp.from_hex("287ce8", "0c388c", "64b4ff", "c2ecff")
    slime_p.ellipsoid(
        0,
        head_y + 7.4,
        0.0,
        9.0,
        9.0,
        8.8,
        lambda x, y, z: (
            blue.hi
            if y >= head_y + 12 and z >= 3 and abs(x) <= 3
            else blue.dark
            if y <= head_y + 1
            else blue.light
            if y >= head_y + 11
            else blue.mid
        ),
        power=2.1,
    )


def _add_head_twig(hair: VoxelPart, head_y: int) -> None:
    """Curved wooden branch & bright green leaves sprouting from TwiggyZombie's skull!"""
    bark = Ramp.from_hex("734926", "3b220e", "99683c", "ba8858")
    leaf = Ramp.from_hex("4ea828", "1e520c", "7cd948", "b4f580")
    hair.tube(
        [
            (1.0, head_y + 11.0, 0.5, 1.2),
            (3.0, head_y + 15.5, 1.5, 1.0),
            (5.5, head_y + 18.5, 2.0, 0.8),
        ],
        bark.mid,
    )
    hair.ellipsoid(
        6.5,
        head_y + 19.0,
        2.5,
        3.2,
        2.2,
        2.5,
        lambda x, y, z: leaf.hi if y >= head_y + 20 else leaf.mid,
    )
    hair.ellipsoid(0.5, head_y + 16.5, 2.0, 2.4, 1.8, 2.0, leaf.light)


def _add_mushroom_caps(
    rig: CharacterRig, head_y: int, torso_top: int, *, big_hat: bool
) -> None:
    """Glowing blue Mushroom caps (either big umbrella cap or clusters on head/shoulders)."""
    mush = rig.add_part("Mushroom", (0.0, float(head_y), 0.0))
    cap = Ramp.from_hex("2858eb", "102482", "5c94ff", "a8d8ff")
    spot = hex_to_rgb("eef7ff")
    if big_hat:
        # Huge glowing spotted cobalt mushroom cap perched on skull!
        for dy in range(7):
            y = head_y + 10 + dy
            u = dy / 6.0
            r = 10.6 * math.sqrt(max(0.0, 1.0 - (u * 0.94) ** 2))
            if r < 1.5:
                continue
            mush.rounded_layer(
                y,
                r,
                r,
                r,
                lambda x, yy, z, u=u: (
                    spot
                    if (abs(x) + yy * 2 + abs(z)) % 7 == 0 and u > 0.25
                    else cap.hi
                    if u >= 0.78
                    else cap.dark
                    if u <= 0.16
                    else cap.mid
                ),
                power=2.0,
                bright=(u >= 0.55),
            )
    else:
        # 3 glowing blue mushroom growths bursting from head & shoulders
        for cx, cy, cz, rx, ry in [
            (-4.0, head_y + 12.5, 0.5, 4.2, 2.6),
            (4.2, head_y + 11.5, -0.5, 3.8, 2.4),
            (0.0, head_y + 13.0, -3.5, 3.6, 2.2),
            (-7.5, torso_top + 1.0, 0.0, 3.2, 2.0),
            (7.5, torso_top + 0.5, 0.0, 3.2, 2.0),
        ]:
            mush.ellipsoid(
                cx,
                cy,
                cz,
                rx,
                ry,
                rx,
                lambda x, y, z, cy=cy: (
                    spot
                    if (abs(x) + y + abs(z)) % 6 == 0
                    else cap.hi
                    if y >= cy + 1
                    else cap.mid
                ),
                bright=True,
            )


def _add_superhero_cape(tunic: VoxelPart, y_bot: int, y_top: int) -> None:
    """Flowing golden-yellow superhero cape draping down ZombieSuperman's back."""
    cape = Ramp.from_hex("e8b818", "8c6206", "ffe048", "fff49e")
    for y in range(y_bot - 5, y_top + 1):
        u = (y_top - y) / max(1.0, (y_top - (y_bot - 5)))
        w = int(5.5 + u * 2.5)
        z = -5 - int(u * 3.5)
        for x in range(-w, w + 1):
            tunic.put(
                x, y, z, cape.dark if abs(x) == w else cape.hi if u < 0.25 else cape.mid
            )
            tunic.put(x, y, z - 1, cape.dark)


def _add_pixie_wings(tunic: VoxelPart, y_top: int) -> None:
    """Tiny glowing pale-blue pixie wings sprouting behind ZombiePixie's shoulders."""
    wing = Ramp.from_hex("88dcff", "3894c8", "c4f2ff", "ffffff")
    for s in (-1, 1):
        tunic.tube(
            [
                (s * 4.0, y_top - 2.0, -5.0, 1.3),
                (s * 9.5, y_top + 3.5, -7.5, 1.4),
                (s * 13.0, y_top + 7.0, -9.0, 1.1),
            ],
            wing.hi,
            bright=True,
        )
        tunic.tube(
            [
                (s * 4.0, y_top - 4.0, -5.0, 1.2),
                (s * 8.5, y_top - 6.5, -7.5, 1.1),
            ],
            wing.light,
            bright=True,
        )


def _add_santa_or_elf_hat(
    rig: CharacterRig,
    head_y: int,
    *,
    striped_elf: bool = False,
) -> None:
    """Curved festive Santa hat or long striped Frost Moon Zombie Elf hat with gold bell."""
    hat = rig.add_part("Hat", (0.0, float(head_y), 0.0))
    red = Ramp.from_hex("cc2028", "6e0a10", "f0464e", "ff888e")
    grn = Ramp.from_hex("289e44", "104f20", "4cd46c", "94f2a8")
    fur = Ramp.from_hex("e6e8ec", "9ca4b0", "f5f7fa", "ffffff")
    gold = hex_to_rgb("ffd22e")
    if striped_elf:
        # Wide festive green/red cuff + long floppy striped elf cap drooping to the side/back!
        hat.rounded_layer(head_y + 10, 7.6, 7.2, 7.4, grn.mid, power=2.2)
        hat.rounded_layer(head_y + 11, 7.2, 6.8, 7.0, red.mid, power=2.2)
        hat.tube(
            [
                (0.0, head_y + 12.0, 0.0, 6.4),
                (0.0, head_y + 16.0, -1.5, 5.0),
                (0.0, head_y + 18.0, -5.5, 3.4),
                (0.0, head_y + 15.5, -9.8, 2.0),
                (0.0, head_y + 12.8, -11.5, 1.2),
            ],
            lambda x, y, z, t: grn.light if int(t * 7) % 2 == 0 else red.light,
        )
        hat.ellipsoid(0.0, head_y + 11.8, -12.4, 1.8, 1.8, 1.8, gold, bright=True)
    else:
        hat.rounded_layer(head_y + 10, 7.4, 7.0, 7.2, fur.hi, power=2.2)
        hat.rounded_layer(head_y + 11, 7.4, 7.0, 7.2, fur.light, power=2.2)
        hat.tube(
            [
                (0.0, head_y + 12.5, 0.0, 6.0),
                (0.0, head_y + 16.2, -1.5, 4.4),
                (0.0, head_y + 17.5, -5.0, 2.8),
                (0.0, head_y + 15.0, -7.8, 1.6),
            ],
            red.mid,
        )
        hat.ellipsoid(0.0, head_y + 14.0, -8.8, 2.0, 2.0, 2.0, fur.hi)


def _add_bride_veil_and_gown(
    rig: CharacterRig,
    tunic: VoxelPart,
    head_y: int,
    torso_bot: int,
) -> None:
    """The Bride's domed white bridal veil draping OVER her hair & flowing lace wedding gown."""
    white = Ramp.from_hex("dfe4eb", "8f9aa8", "f2f5fa", "ffffff")
    veil = rig.add_part("Veil", (0.0, float(head_y), 0.0))
    # White bridal headpiece dome over top/back of hair + cascading sheer white veil outside hair!
    for dy in range(6):
        y = head_y + 10 + dy
        u = dy / 5.5
        r = 7.8 * math.sqrt(max(0.0, 1.0 - (u * 0.92) ** 2))
        if r >= 1.5:
            veil.rounded_layer(
                y,
                r,
                r,
                r,
                lambda x, yy, z, dy=dy: white.hi if dy >= 3 else white.light,
                cz=-1.0,
                power=2.2,
            )
    for y in range(head_y - 10, head_y + 11):
        u = (head_y + 10 - y) / 20.0
        w = int(6.8 + u * 2.0)
        z = -7 - int(u * 2.8)
        for x in range(-w, w + 1):
            veil.put(x, y, z, white.hi if abs(x) == w or y % 4 == 0 else white.light)
            veil.put(x, y, z - 1, white.mid)
        for s in (-1, 1):
            if y >= head_y + 2:
                veil.put(s * 7, y, -4, white.light)
                veil.put(s * 7, y, -5, white.hi)
    # Flowing full wedding dress skirt covering down to y=2
    for y in range(2, torso_bot + 2):
        u = (torso_bot + 1 - y) / max(1.0, float(torso_bot))
        rx = 6.2 + u * 3.0
        rz = 4.8 + u * 2.2
        tunic.rounded_layer(
            y,
            rx,
            rz,
            rz,
            lambda x, yy, z, rx=rx: (
                white.hi if yy == 2 or abs(x) >= rx - 1 else white.mid
            ),
            power=2.2,
        )


def _add_merman_fins(rig: CharacterRig, face: VoxelPart, head_y: int) -> None:
    """ZombieMerman's tall jagged crimson-tipped dorsal crest & spiny side gill fins!"""
    fin = Ramp.from_hex("4e5e4a", "242e22", "72876c", "a0b898")
    crest = rig.add_part("Fins", (0.0, float(head_y), 0.0))
    # Tall jagged fish-fin mohawk crest running from crown down back of neck
    for i, (cy, cz, h) in enumerate(
        [(12, 3, 4), (13, 1, 6), (13, -2, 7), (11, -5, 6), (8, -7, 5), (5, -7, 4)]
    ):
        for dy in range(h):
            crest.put(
                0,
                head_y + cy + dy - 1,
                cz,
                fin.dark if dy == h - 1 else fin.light if i % 2 == 0 else fin.mid,
            )
            crest.put(0, head_y + cy + dy - 1, cz - 1, fin.dark)
    # Spiny sea-monster cheek gill fins on both sides of head
    for s in (-1, 1):
        for fy in (3, 5, 7):
            crest.put(s * 7, head_y + fy, 0, fin.light)
            crest.put(s * 8, head_y + fy, -1, fin.dark)
        face.put(s * 3, head_y + 5, 6, "ff2428", bright=True)
        face.put(s * 2, head_y + 5, 6, "ff6848", bright=True)


def _add_moss_drape(
    rig: CharacterRig, tunic: VoxelPart, head_y: int, torso_bot: int, torso_top: int
) -> None:
    """MossZombie's lush green trailing moss curtains over skull, shoulders & coat."""
    moss = Ramp.from_hex("4ca828", "1e520c", "7cd948", "b8f782")
    drape = rig.add_part("Moss", (0.0, float(head_y), 0.0))
    # Lush uneven moss crown & hanging forehead vines
    for dy in range(4):
        r = 7.4 - dy * 0.8
        drape.rounded_layer(
            head_y + 10 + dy,
            r,
            r,
            r,
            lambda x, y, z, dy=dy: moss.hi if dy >= 2 else moss.mid,
            power=2.1,
        )
    for x in (-6, -4, -1, 2, 5):
        length = 4 + (abs(x) * 3) % 5
        for dy in range(length):
            drape.put(
                x,
                head_y + 10 - dy,
                6 if abs(x) <= 4 else 4,
                moss.light if dy == 0 else moss.mid,
            )
            drape.put(x, head_y + 10 - dy, -6, moss.dark)
    # Hanging moss tendrils along shoulders & chest
    for sx in (-6, -4, -1, 2, 5):
        for y in range(torso_bot + 2, torso_top + 1):
            if (abs(sx) + y) % 3 != 0:
                tunic.put(sx, y, 5, moss.light if y >= torso_top - 2 else moss.mid)


def _build_drippler(rig: CharacterRig) -> None:
    """Vanilla NPC 490: Floating grotesque Blood Moon crimson meat-orb studded with staring eyeballs!"""
    body = rig.add_part("Body", (0.0, 12.0, 0.0))
    meat = Ramp.from_hex("b81c24", "5c060c", "e6424a", "ff8088")
    cy = 15.0
    # Lumpy floating crimson flesh sphere
    body.ellipsoid(
        0,
        cy,
        0.0,
        10.2,
        10.6,
        9.8,
        lambda x, y, z: (
            meat.hi
            if y >= cy + 6 and (abs(x) + abs(z)) % 4 == 0
            else meat.dark
            if y <= cy - 6
            else meat.light
            if (abs(x) * 3 + y * 5 + abs(z) * 7) % 11 == 0
            else meat.mid
        ),
    )
    # 6 grotesque staring eyeballs embedded around the front, top & sides!
    eye_positions = [
        (0.0, cy - 1.0, 9.6, 3.2),
        (-5.2, cy + 4.8, 7.6, 2.3),
        (5.2, cy + 4.8, 7.6, 2.3),
        (-7.8, cy - 1.5, 4.5, 2.1),
        (7.8, cy - 1.5, 4.5, 2.1),
        (0.0, cy + 7.2, 6.2, 2.0),
    ]
    for ex, ey, ez, er in eye_positions:
        body.ellipsoid(ex, ey, ez, er, er, er * 0.75, "f5f7fa")
        body.ellipsoid(ex, ey, ez + er * 0.52, er * 0.55, er * 0.55, 0.8, "2468e0")
        body.put(round(ex), round(ey), round(ez + er * 0.72), "101018")
    # 5 dripping blood tendrils & suspended gore drops hanging below (y=0..6)
    for sx, sz, bot_y in [
        (0.0, 0.0, 1.0),
        (-4.5, 2.5, 2.5),
        (4.5, 2.5, 2.5),
        (-3.5, -4.0, 3.5),
        (3.5, -4.0, 3.5),
    ]:
        body.tube(
            [(sx, cy - 9.0, sz, 1.4), (sx, bot_y + 2.5, sz, 0.9), (sx, bot_y, sz, 0.7)],
            lambda x, y, z, t: meat.hi if t > 0.75 else meat.dark,
        )


def build_enemy_d2(name: str) -> CharacterRig:
    rig = CharacterRig(name)
    if name == "Drippler":
        _build_drippler(rig)
        return rig

    is_elf = name.startswith("ZombieElf")
    is_slim = name in (
        "FemaleZombie",
        "ArmedZombieCenx",
        "TheBride",
        "ZombieElfGirl",
        "ZombiePixie",
    )
    leg_top = SHORT_LEG_TOP if is_elf else STD_LEG_TOP
    torso_bot = SHORT_TORSO_BOT if is_elf else STD_TORSO_BOT
    torso_top = SHORT_TORSO_TOP if is_elf else STD_TORSO_TOP
    head_y = SHORT_HEAD_Y if is_elf else STD_HEAD_Y
    head_pivot = (0.0, float(head_y), 0.0)
    torso_pivot = (0.0, float(torso_bot + 3), 0.0)
    arm_x_in = 6
    arm_hand_y = torso_bot - (1 if is_elf else 2)
    arm_sh_y = torso_top

    # Map Armed* variants cleanly onto their base zombie costume + held arm club!
    armed_map = {
        "ArmedZombie": ("Zombie", ZOMBIE_SKIN, True, False),
        "ArmedZombieEskimo": ("ZombieEskimo", FROST_SKIN, False, False),
        "ArmedZombiePincussion": ("PincushionZombie", ZOMBIE_SKIN, True, False),
        "ArmedZombieSlimed": ("SlimedZombie", ZOMBIE_SKIN, True, False),
        "ArmedZombieSwamp": ("SwampZombie", SWAMP_SKIN, False, False),
        "ArmedZombieTwiggy": ("TwiggyZombie", ZOMBIE_SKIN, True, False),
        "ArmedZombieCenx": ("FemaleZombie", ZOMBIE_SKIN, True, False),
        "ArmedTorchZombie": ("TorchZombie", ZOMBIE_SKIN, False, True),
    }
    base = armed_map[name][0] if name in armed_map else name
    is_armed = name in armed_map

    face = rig.add_part("Face", head_pivot)
    hair = rig.add_part("Hair", head_pivot)
    tunic = rig.add_part("Tunic", torso_pivot)

    # Defaults (overridden per costume below)
    skin = ZOMBIE_SKIN
    shirt = CLASSIC_SHIRT
    pants = CLASSIC_PANTS
    boot = DARK_BOOTS
    sleeve_end = arm_hand_y + 7
    heavy_gore = False
    glow_eye: str | None = None

    if base == "Zombie":
        build_humanoid_head(face, head_y, skin, "1e1a16", brow_hex="2a2622")
        build_hair_cap(hair, head_y, DARK_HAIR, style="messy", extra_volume=True)
        build_torso(tunic, torso_bot, torso_top, shirt, belt=DARK_BOOTS)
    elif base == "DoctorBones":
        shirt = Ramp.from_hex("a87e4c", "593f20", "cc9e68", "e8be8a")
        pants = Ramp.from_hex("6b5238", "38291a", "8f704e", "b0906c")
        hat_r = Ramp.from_hex("965a24", "4a280a", "bd7838", "db9856")
        build_humanoid_head(face, head_y, skin, "1e1a16")
        build_hair_cap(hair, head_y, BROWN_HAIR, style="short", keep_top_open=True)
        hat = rig.add_part("Hat", head_pivot)
        build_hat(hat, head_y, hat_r, kind="fedora", band_hex="381c08")
        build_torso(
            tunic, torso_bot, torso_top, shirt, belt=DARK_BOOTS, buckle="d9b438"
        )
    elif base == "TheGroom":
        shirt = Ramp.from_hex("282a30", "121318", "444852", "626875")
        pants = shirt
        build_humanoid_head(face, head_y, skin, "1e1a16")
        build_hair_cap(hair, head_y, DARK_HAIR, style="short", keep_top_open=True)
        hat = rig.add_part("Hat", head_pivot)
        build_hat(hat, head_y, shirt, kind="tophat", band_hex="b81820")
        white_shirt = Ramp.from_hex("dfe4eb", "8f9aa8", "f2f6fa", "ffffff")
        build_torso(
            tunic,
            torso_bot,
            torso_top,
            white_shirt,
            coat=shirt,
            tie_hex="c41820",
            buttons="181a20",
        )
    elif base == "BaldZombie":
        heavy_gore = True
        build_humanoid_head(face, head_y, skin, "1e1a16")
        # Prominent exposed crimson skull gouge across top & brow (matches vanilla NPC_132)
        for gx in range(-4, 5):
            for gz in range(-4, 7):
                if abs(gx) + abs(gz) <= 7:
                    face.put(
                        gx,
                        head_y + 11,
                        gz,
                        BLOOD_BRIGHT if (gx + gz) % 2 == 0 else BLOOD_RED,
                    )
                    if gz >= 3 or abs(gx) >= 3:
                        face.put(gx, head_y + 10, gz, BLOOD_RED)
        for gx in (-3, -1, 0, 2):
            face.put(gx, head_y + 9, 6, BLOOD_BRIGHT)
        build_torso(tunic, torso_bot, torso_top, shirt, belt=DARK_BOOTS)
    elif base == "ZombieEskimo":
        skin = FROST_SKIN
        shirt = Ramp.from_hex("2894d4", "104c7a", "5cc2f7", "a6e4ff")
        pants = Ramp.from_hex("245c8c", "102d4a", "3d7eb5", "6ca8db")
        fur = Ramp.from_hex("dce6f0", "8c9eb0", "f2f7fc", "ffffff")
        build_humanoid_head(face, head_y, skin, "182430")
        # Snug blue Eskimo parka hood with fluffy white fur rim framing the face!
        hood = rig.add_part("Hood", head_pivot)
        for y in range(head_y + 1, head_y + 13):
            u = (y - head_y) / 12.0
            r = (
                7.4
                if u < 0.78
                else 7.4 * math.sqrt(max(0.0, 1.0 - ((u - 0.78) / 0.25) ** 2))
            )
            if r < 1.5:
                continue
            hood.rounded_layer(
                y,
                r,
                r,
                r,
                lambda x, yy, z: (
                    fur.hi
                    if z >= 5 and (abs(x) >= 5 or yy >= head_y + 9 or yy <= head_y + 1)
                    else shirt.light
                    if yy >= head_y + 10
                    else shirt.mid
                ),
                power=2.2,
            )
        # Clear front face opening inside hood
        for x in range(-4, 5):
            for y in range(head_y + 2, head_y + 9):
                for z in range(5, 9):
                    hood.cells.pop((x, y, z), None)
        build_torso(tunic, torso_bot, torso_top, shirt, belt=fur, collar_hex="ffffff")
    elif base == "PincushionZombie":
        build_humanoid_head(face, head_y, skin, "1e1a16")
        build_hair_cap(hair, head_y, BROWN_HAIR, style="messy", extra_volume=True)
        build_torso(tunic, torso_bot, torso_top, shirt, belt=DARK_BOOTS)
        _add_pincushion_arrows(rig, head_y, torso_top)
    elif base == "SlimedZombie":
        build_humanoid_head(face, head_y, skin, "1e1a16")
        build_torso(tunic, torso_bot, torso_top, shirt, belt=DARK_BOOTS)
        _add_blue_slime_head(rig, head_y)
    elif base == "SwampZombie":
        skin = SWAMP_SKIN
        shirt = Ramp.from_hex("4e5740", "262b1e", "6e7a5a", "8f9e76")
        pants = Ramp.from_hex("3d4532", "1d2118", "596348", "758260")
        build_humanoid_head(face, head_y, skin, "12170c")
        build_torso(tunic, torso_bot, torso_top, shirt, belt=DARK_BOOTS)
    elif base == "TwiggyZombie":
        build_humanoid_head(face, head_y, skin, "1e1a16")
        build_torso(tunic, torso_bot, torso_top, shirt, belt=DARK_BOOTS)
        _add_head_twig(hair, head_y)
    elif base == "FemaleZombie":
        shirt = Ramp.from_hex("7a3875", "3d183b", "a3529c", "c97ac2")
        pants = Ramp.from_hex("4a2648", "241023", "6b3a68", "8c5488")
        build_humanoid_head(face, head_y, skin, "1e1a16")
        build_hair_cap(hair, head_y, BROWN_HAIR, style="long", extra_volume=True)
        # Cute crisp white flower hairpin on side of head!
        hair.box(5, 7, head_y + 8, head_y + 10, 2, 4, "f5f7fa")
        hair.put(6, head_y + 9, 4, "ffd238", bright=True)
        build_torso(tunic, torso_bot, torso_top, shirt, belt=DARK_BOOTS, slim=is_slim)
    elif base == "ZombieRaincoat":
        coat = Ramp.from_hex("e8be14", "8f6c04", "ffe048", "fff49e")
        shirt = coat
        pants = Ramp.from_hex("8c7418", "4a3c08", "b59824", "d9bc42")
        build_humanoid_head(face, head_y, skin, "1e1a16")
        # Iconic bright yellow Sou'wester rain hat with wide brim & rear rain neck-flap!
        hat = rig.add_part("Hat", head_pivot)
        hat.rounded_layer(head_y + 9, 9.8, 9.8, 9.2, coat.dark, cz=-0.6, power=2.1)
        hat.rounded_layer(head_y + 10, 9.4, 9.4, 8.8, coat.mid, cz=-0.6, power=2.1)
        for dy in range(5):
            r = 6.8 * math.sqrt(max(0.0, 1.0 - (dy / 5.2) ** 2))
            if r >= 1.5:
                hat.rounded_layer(
                    head_y + 11 + dy,
                    r,
                    r,
                    r,
                    coat.hi if dy >= 3 else coat.light if dy >= 1 else coat.mid,
                    power=2.1,
                )
        # Rear rain neck-flap draping cleanly behind neck
        for y in range(head_y + 4, head_y + 9):
            for x in range(-6, 7):
                hat.put(x, y, -7, coat.mid if y >= head_y + 6 else coat.dark)
        build_torso(
            tunic, torso_bot, torso_top, coat, belt=DARK_BOOTS, buttons="6e5208"
        )
    elif base in ("ZombieMushroom", "ZombieMushroomHat"):
        skin = SPORE_SKIN
        shirt = Ramp.from_hex("4c5699", "222854", "7482cc", "a6b4f5")
        pants = Ramp.from_hex("363e70", "181c3b", "545e99", "7c88c4")
        glow_eye = "70d4ff"
        build_humanoid_head(face, head_y, skin, "142038")
        build_torso(tunic, torso_bot, torso_top, shirt, belt=DARK_BOOTS)
        _add_mushroom_caps(
            rig, head_y, torso_top, big_hat=(base == "ZombieMushroomHat")
        )
    elif base == "ZombieDoctor":
        white = Ramp.from_hex("dce2e8", "88929e", "f2f5fa", "ffffff")
        shirt = white
        pants = white
        build_humanoid_head(face, head_y, skin, "1e1a16")
        build_hair_cap(
            hair,
            head_y,
            Ramp.from_hex("3d6e28", "1e3b12", "5c9640", "84bd64"),
            style="short",
            keep_top_open=True,
        )
        cap = rig.add_part("Hat", head_pivot)
        cap.box(-5, 5, head_y + 10, head_y + 14, -4, 5, white.hi, cut_xz=1)
        # Bright red medical cross on cap front!
        for cx, cy in [(0, 12), (-1, 12), (1, 12), (0, 11), (0, 13)]:
            cap.put(cx, head_y + cy, 6, "e01e24", bright=True)
        build_torso(
            tunic, torso_bot, torso_top, white, belt=DARK_BOOTS, buttons="7c8694"
        )
    elif base == "ZombieSuperman":
        shirt = Ramp.from_hex("1e6cd4", "0c3275", "4a9eff", "99ccff")
        pants = shirt
        boot = Ramp.from_hex("cc2028", "6b0a10", "f0464e", "ff858a")
        build_humanoid_head(face, head_y, skin, "1e1a16")
        build_hair_cap(hair, head_y, DARK_HAIR, style="messy", extra_volume=True)
        # Red superhero eye domino mask across face!
        for mx in range(-5, 6):
            if abs(mx) not in (2, 3):
                face.put(mx, head_y + 5, 6, "d41e26")
            face.put(mx, head_y + 6, 6, "d41e26")
        build_torso(
            tunic,
            torso_bot,
            torso_top,
            shirt,
            belt=Ramp.from_hex("f0c418", "8f6c04", "ffe252", "fff5a8"),
            buckle="e02424",
        )
        _add_superhero_cape(tunic, torso_bot, torso_top)
    elif base == "ZombiePixie":
        gold = Ramp.from_hex("f2b818", "966204", "ffe04d", "fff8a8")
        shirt = Ramp.from_hex("e08224", "7c3c08", "ffa648", "ffd288")
        pants = shirt
        build_humanoid_head(face, head_y, skin, "1e1a16")
        # Full glowing golden Pixie costume mask dome framing face (no green crown poking out!)
        hood = rig.add_part("PixieMask", head_pivot)
        hood.ellipsoid(
            0,
            head_y + 7.2,
            0.0,
            8.6,
            8.8,
            8.0,
            lambda x, y, z: gold.hi if y >= head_y + 11 else gold.mid,
            bright=True,
        )
        for x in range(-4, 5):
            for y in range(head_y + 2, head_y + 8):
                for z in range(5, 10):
                    hood.cells.pop((x, y, z), None)
        build_torso(tunic, torso_bot, torso_top, shirt, belt=gold, slim=True)
        _add_pixie_wings(tunic, torso_top)
    elif base == "ZombieXmas":
        red = Ramp.from_hex("c91e24", "6b0a10", "eb4248", "ff858a")
        fur = Ramp.from_hex("e6e8ec", "9ca4b0", "f5f7fa", "ffffff")
        shirt = red
        pants = red
        build_humanoid_head(face, head_y, skin, "1e1a16")
        build_hair_cap(hair, head_y, DARK_HAIR, style="short", keep_top_open=True)
        _add_santa_or_elf_hat(rig, head_y, striped_elf=False)
        build_torso(
            tunic,
            torso_bot,
            torso_top,
            fur,
            coat=red,
            belt=DARK_BOOTS,
            buckle="ffd22e",
            collar_hex="ffffff",
        )
    elif base == "ZombieSweater":
        grn = Ramp.from_hex("289440", "104c1e", "4cc466", "8ef0a2")
        red = Ramp.from_hex("c9242c", "6e0a12", "f04c54", "ff8e94")
        shirt = grn
        build_humanoid_head(face, head_y, skin, "1e1a16")
        # Striped festive knit beanie
        hat = rig.add_part("Hat", head_pivot)
        for dy in range(6):
            r = 7.2 * math.sqrt(max(0.0, 1.0 - (dy / 6.2) ** 2))
            if r >= 1.5:
                hat.rounded_layer(
                    head_y + 9 + dy,
                    r,
                    r,
                    r,
                    red.mid if dy % 2 == 0 else grn.light,
                    power=2.1,
                )
        hat.ellipsoid(0, head_y + 15.5, 0.0, 1.8, 1.8, 1.8, "ffffff")
        build_torso(tunic, torso_bot, torso_top, grn, belt=red)
        # Festive red holiday stripes across sweater chest
        for y in (torso_bot + 4, torso_bot + 8, torso_top - 2):
            for x in range(-5, 6):
                tunic.put(x, y, 5, red.light if x % 2 == 0 else "fff2b8")
    elif is_elf:
        red = Ramp.from_hex("cc2028", "6e0a10", "f0464e", "ff888e")
        grn = Ramp.from_hex("249940", "0e4a1c", "48cc68", "8ef5a6")
        shirt = red
        pants = grn
        boot = red
        glow_eye = "ffdf38"
        build_humanoid_head(face, head_y, skin, "1e1a16")
        _add_santa_or_elf_hat(rig, head_y, striped_elf=True)
        if base == "ZombieElfBeard":
            beard = rig.add_part("Beard", head_pivot)
            build_beard(
                beard,
                head_y,
                Ramp.from_hex("d96c18", "7a3204", "ff9638", "ffc478"),
                style="dwarf",
            )
        elif base == "ZombieElfGirl":
            ginger = Ramp.from_hex("e06c14", "7c3204", "ff9836", "ffc678")
            build_hair_cap(hair, head_y, ginger, style="long", keep_top_open=True)
            for s in (-1, 1):
                hair.tube(
                    [
                        (s * 6.5, head_y + 7.0, -1.0, 1.8),
                        (s * 8.2, head_y + 1.0, -2.5, 1.6),
                    ],
                    ginger.light,
                )
        build_torso(
            tunic,
            torso_bot,
            torso_top,
            red,
            belt=DARK_BOOTS,
            buckle="ffd22e",
            collar_hex="38b854",
            slim=is_slim,
        )
    elif base == "BloodZombie":
        skin = BLOOD_FLESH
        shirt = BLOOD_FLESH
        pants = Ramp.from_hex("8c1016", "470408", "b8222a", "e0464e")
        boot = pants
        glow_eye = "ffe838"
        heavy_gore = True
        build_humanoid_head(face, head_y, skin, "380408")
        # Jagged fleshy blood-clot ridges on skull & chest
        for s in (-1, 1):
            face.box(s * 3, s * 5, head_y + 10, head_y + 12, -2, 2, BLOOD_FLESH.dark)
        build_torso(tunic, torso_bot, torso_top, shirt, belt=pants)
    elif base == "TheBride":
        white = Ramp.from_hex("dfe4eb", "8f9aa8", "f2f5fa", "ffffff")
        shirt = white
        pants = white
        boot = white
        build_humanoid_head(face, head_y, skin, "1e1a16")
        build_hair_cap(
            hair,
            head_y,
            Ramp.from_hex("995c24", "4d2a0c", "bf7c3c", "e0a262"),
            style="short",
            keep_top_open=True,
        )
        build_torso(tunic, torso_bot, torso_top, white, slim=True)
        _add_bride_veil_and_gown(rig, tunic, head_y, torso_bot)
    elif base == "ZombieMerman":
        skin = MERMAN_SKIN
        shirt = Ramp.from_hex("525c4c", "242a22", "75826c", "9ca892")
        pants = Ramp.from_hex("3f473a", "1c201a", "5c6954", "7c8c72")
        glow_eye = "ff2428"
        build_humanoid_head(face, head_y, skin, "241010")
        build_torso(tunic, torso_bot, torso_top, shirt, belt=DARK_BOOTS)
        _add_merman_fins(rig, face, head_y)
    elif base == "TorchZombie":
        cap_r = Ramp.from_hex("6e4724", "38200c", "966438", "bd8a5c")
        build_humanoid_head(face, head_y, skin, "1e1a16")
        hat = rig.add_part("Hat", head_pivot)
        build_hat(hat, head_y, cap_r, kind="cap")
        build_torso(tunic, torso_bot, torso_top, shirt, belt=DARK_BOOTS)
    elif base == "MaggotZombie":
        bone = Ramp.from_hex("dcd4c2", "857b68", "f2ece0", "ffffff")
        shirt = Ramp.from_hex("664a46", "33201e", "8a6662", "ad8884")
        heavy_gore = True
        build_humanoid_head(face, head_y, bone, "181010")
        # Exposed bone ribs on chest + wriggling cream maggots peeking from skull/shoulder!
        build_torso(tunic, torso_bot, torso_top, shirt, belt=DARK_BOOTS)
        for ry in (torso_bot + 4, torso_bot + 7, torso_bot + 10):
            for rx in (-3, -2, -1, 1, 2, 3):
                tunic.put(rx, ry, 5, bone.hi)
        # Cream wriggling maggots on skull & left shoulder
        for mx, my, mz in [
            (-5, head_y + 9, 4),
            (4, head_y + 11, 3),
            (-6, torso_top, 3),
        ]:
            face.tube(
                [(mx, my, mz, 1.0), (mx + 1.5, my + 1.5, mz + 1.0, 0.9)], "f2e6c4"
            )
    elif base == "MossZombie":
        build_humanoid_head(face, head_y, skin, "1e1a16")
        build_torso(tunic, torso_bot, torso_top, shirt, belt=DARK_BOOTS)
        _add_moss_drape(rig, tunic, head_y, torso_bot, torso_top)
    else:
        raise ValueError(f"Unknown Batch D2 enemy: {name}")

    if base != "SlimedZombie":
        _add_zombie_face_marks(face, head_y, glowing_eyes=glow_eye)
    if (
        base
        not in (
            "ZombieDoctor",
            "TheBride",
            "ZombieSuperman",
            "ZombiePixie",
            "ZombieRaincoat",
            "ZombieXmas",
            "ZombieSweater",
        )
        and not is_elf
    ):
        _add_gore_stains(tunic, torso_bot, torso_top, heavy=heavy_gore)

    arm_r = build_arm_right(
        arm_hand_y,
        arm_sh_y,
        shirt,
        skin,
        x_inner=arm_x_in,
        sleeve_end_y=sleeve_end,
    )
    leg_r = build_leg_right(leg_top, pants, boot)

    arm_r_part, _arm_l_part = rig.add_mirrored_pair("Arm", arm_r)
    if is_armed:
        _, club_ramp, bloody, flaming = armed_map[name]
        _attach_arm_club(
            arm_r_part, arm_x_in, arm_hand_y, club_ramp, bloody=bloody, flaming=flaming
        )
    elif base == "TorchZombie":
        _attach_upright_torch(arm_r_part, arm_x_in, arm_hand_y)

    rig.add_mirrored_pair("Leg", leg_r)
    return rig


def render_previews(out_dir: Path) -> None:
    from PIL import Image, ImageDraw

    names = [e[0] for e in ENEMIES_D2]
    gd = """extends SceneTree
func _initialize():
\t_run.call_deferred()
func _run():
\tvar out_dir = OS.get_environment("ENEMY_D2_OUT")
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
    (out_dir / "render_d2.gd").write_text(gd)
    (out_dir / "project.godot").write_text(
        'config_version=5\n[application]\nconfig/name="EnemyD2Preview"\n'
    )
    env = os.environ.copy()
    env["ENEMY_D2_OUT"] = str(out_dir)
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
            "render_d2.gd",
        ],
        env=env,
        check=True,
    )

    shots = out_dir / "shots"
    img_root = ROOT / "vanilla-resource/Images"
    sprite_map = {n: (nid, fr) for n, nid, fr in ENEMIES_D2}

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

    # 1. Hero 6x6 Grid (36 enemies)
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
    party.save(out_dir / "party_enemies_d2.png")

    # 2. 6 comparison sheets (6 enemies per sheet)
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
        f"""<!doctype html><html><head><meta charset="utf-8"><title>Batch D2: 36 Zombie-Family Enemies Review</title>
<style>body{{background:#182232;color:#e6eef8;font-family:sans-serif;padding:20px}}img{{display:block;margin:12px 0}}</style>
</head><body>
<h1>Batch D2 — All 36 Zombie-Family &amp; Blood Moon Undead Enemies (0.041m Articulated Rig)</h1>
<h2>Hero Lineup (36 Enemies)</h2>
<img src="party_enemies_d2.png" style="max-width:100%;border:1px solid #456;">
{imgs_html}
</body></html>"""
    )
    print(
        f"Rendered Batch D2 party + {len(sheet_files)} sheets in {out_dir}", flush=True
    )


def main() -> None:
    argv = sys.argv[1:]
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]
    OUT.mkdir(parents=True, exist_ok=True)
    if "--render-only" in argv:
        render_previews(OUT)
        return
    for name, _, _ in ENEMIES_D2:
        rig = build_enemy_d2(name)
        rig.export_blender(OUT, voxel_size=VOXEL, save_blend=True)
        print(
            f"Exported Enemy D2: {name} ({sum(len(p.cells) for p in rig.parts)} voxels)",
            flush=True,
        )
    (OUT / "manifest.json").write_text(json.dumps([e[0] for e in ENEMIES_D2], indent=2))
    print(f"Built {len(ENEMIES_D2)} Batch D2 enemies in {OUT}", flush=True)


if __name__ == "__main__":
    main()
