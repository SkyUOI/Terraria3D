"""blender -b --python-exit-code 1 -P scripts/voxel_batch/town_npcs_v2.py

Next-generation 0.041m high-craft voxel Town NPCs (29 active + 7 bound = 36 total).
Replaces noisy side-row sampling & boxy slab hats with bespoke Terraria 1.4.5.8
character sculpts featuring curved hats, raised clothing relief, signature props,
clean 4-tone color ramps, baked voxel corner AO, and articulated ArmL/R + LegL/R.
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
    build_coattails,
    build_fox_ears_and_tail,
    build_goggles_on_forehead,
    build_hair_cap,
    build_hat,
    build_humanoid_head,
    build_leg_right,
    build_torso,
    hex_to_rgb,
)

OUT = ROOT / ".godot/town-npcs-v2"

# Standard humanoid vertical layout at 0.041m/voxel (total ~46 voxels = 1.886m)
STD_LEG_TOP = 13
STD_TORSO_BOT = 12
STD_TORSO_TOP = 25
STD_HEAD_Y = 27

# Shorter dwarf/kid vertical layout (Demolitionist, Angler: ~42 voxels = 1.72m)
SHORT_LEG_TOP = 10
SHORT_TORSO_BOT = 9
SHORT_TORSO_TOP = 21
SHORT_HEAD_Y = 23


def _add_back_lantern(part: VoxelPart, y_torso_top: int) -> None:
    """Demolitionist's continuous iron hook & warm glowing brass lantern behind his back."""
    iron = Ramp.from_hex("48464c", "242228", "6b6872", "8c8894")
    brass = Ramp.from_hex("d4a022", "73520c", "f5cc4a", "fff29c")
    part.tube(
        [
            (2.5, y_torso_top - 3.0, -4.5, 1.05),
            (4.0, y_torso_top + 1.5, -7.2, 1.0),
            (4.5, y_torso_top + 4.8, -10.5, 0.95),
            (4.5, y_torso_top + 2.2, -13.0, 0.95),
            (4.5, y_torso_top + 0.5, -13.0, 0.9),
        ],
        iron.mid,
    )
    # Lantern housing & warm glowing core cleanly suspended from hook tip
    lx, ly, lz = 4, y_torso_top - 2, -13
    part.box(lx - 2, lx + 2, ly + 2, ly + 3, lz - 2, lz + 2, iron.dark, cut_xz=1)
    part.box(lx - 2, lx + 2, ly - 3, ly - 2, lz - 2, lz + 2, iron.dark, cut_xz=1)
    part.box(lx - 1, lx + 1, ly - 1, ly + 1, lz - 1, lz + 1, brass.hi, bright=True)
    for cx in (lx - 2, lx + 2):
        for cz in (lz - 2, lz + 2):
            for cy in range(ly - 1, ly + 2):
                part.put(cx, cy, cz, iron.mid)


def _add_golf_club(part: VoxelPart, y_torso_top: int) -> None:
    """Golfer's tilted metallic golf club slung diagonally behind his back."""
    shaft = Ramp.from_hex("9ca4a8", "4c5458", "ccd4d8", "eef4f6")
    grip = hex_to_rgb("242628")
    part.tube(
        [
            (-4.5, y_torso_top - 10.0, -5.2, 0.65),
            (-1.0, y_torso_top - 3.0, -5.5, 0.65),
            (3.5, y_torso_top + 4.5, -5.8, 0.65),
            (6.5, y_torso_top + 9.5, -6.0, 0.65),
        ],
        lambda x, y, z, t: grip if t < 0.25 else shaft.light if t < 0.85 else shaft.hi,
    )
    # Club head at upper end
    part.box(6, 9, y_torso_top + 9, y_torso_top + 11, -7, -5, shaft.hi)


def _add_toy_sack(part: VoxelPart, y_bot: int, y_top: int) -> None:
    """Santa's plump festive emerald-green toy sack strapped across his back."""
    sack = Ramp.from_hex("167a48", "083d22", "28a462", "52cc84")
    tie = hex_to_rgb("e5b82e")
    part.ellipsoid(
        -0.5,
        (y_bot + y_top) * 0.5 + 1.0,
        -9.0,
        5.8,
        7.5,
        4.6,
        lambda x, y, z: (
            sack.hi
            if y >= y_top - 2 and z < -10
            else sack.dark
            if y <= y_bot + 2
            else sack.light
            if (x + y) % 5 == 0
            else sack.mid
        ),
        power=2.1,
    )
    # Tied neck & gold drawstring at top of sack
    part.rounded_layer(y_top + 3, 2.5, 2.2, 2.2, tie, cx=-0.5, cz=-8.5, bright=True)
    part.rounded_layer(y_top + 4, 3.2, 2.8, 2.8, sack.light, cx=-0.5, cz=-8.5)
    part.rounded_layer(y_top + 5, 2.6, 2.3, 2.3, sack.hi, cx=-0.5, cz=-8.5)
    # Gift peek (red & gold box corner poking out!)
    part.box(-2, 0, y_top + 5, y_top + 7, -10, -8, "d92b2b")
    part.put(-1, y_top + 6, -8, "ffd944", bright=True)


def _add_adventurer_pack(part: VoxelPart, y_bot: int, y_top: int) -> None:
    """SkeletonMerchant's bulging leather adventurer backpack + rolled bedroll."""
    pack = Ramp.from_hex("6d4732", "3b2416", "8f6045", "b07b5c")
    strap = hex_to_rgb("3a2618")
    brass = hex_to_rgb("dfb545")
    part.ellipsoid(
        0.0,
        (y_bot + y_top) * 0.5 + 0.5,
        -8.2,
        5.8,
        7.0,
        4.0,
        lambda x, y, z: (
            pack.dark
            if abs(x) >= 5 or y <= y_bot + 2
            else pack.light
            if z <= -10
            else pack.mid
        ),
        power=2.4,
    )
    # Top flap & brass buckles
    part.box(-5, 5, y_top - 2, y_top + 1, -12, -5, pack.light, cut_xz=1)
    for sx in (-3, 3):
        part.put(sx, y_top - 2, -12, brass, bright=True)
        for y in range(y_bot + 2, y_top + 1):
            part.put(sx, y, -12, strap if y != y_top - 2 else brass)
    # Rolled cloth bedroll tied across top
    roll = Ramp.from_hex("5c5268", "302838", "7e728c", "a094b0")
    for x in range(-6, 7):
        part.rounded_layer(
            y_top + 2,
            1.8,
            1.8,
            1.8,
            roll.light if abs(x) % 3 else roll.mid,
            cx=float(x),
            cz=-8.2,
        )


def _add_tribal_staff(part: VoxelPart, y_bot: int, y_top: int) -> None:
    """WitchDoctor's carved jungle wood staff with dangling beads & feathers behind his right side."""
    wood = Ramp.from_hex("6e4422", "3d230e", "946036", "b57d4c")
    part.tube(
        [
            (-7.5, y_bot - 4.0, -5.5, 0.8),
            (-7.0, y_top + 4.0, -6.2, 0.85),
            (-6.5, y_top + 13.0, -6.8, 0.9),
            (-8.0, y_top + 16.5, -7.0, 1.1),
        ],
        lambda x, y, z, t: wood.light if t > 0.7 else wood.mid,
    )
    # Dangling colorful beads / feathers at staff head
    for dy, col in [(0, "e63228"), (-2, "ffd22e"), (-4, "3698f0"), (-6, "f5f2e6")]:
        part.put(-9, y_top + 15 + dy, -7, col, bright=(dy == -2))
        part.put(-9, y_top + 14 + dy, -7, col)


def _add_red_scarf(part: VoxelPart, y_top: int) -> None:
    """Clothier's lush crimson scarf wrapped around neck & trailing down back."""
    scarf = Ramp.from_hex("bf1810", "680604", "e03226", "ff5a4a")
    for dy in (-1, 0, 1):
        part.rounded_layer(
            y_top + dy,
            6.8 - abs(dy) * 0.3,
            5.0,
            5.3,
            lambda x, y, z, dy=dy: (
                scarf.hi if dy == 1 and z > 1 else scarf.dark if dy == -1 else scarf.mid
            ),
            power=2.2,
        )
    # Trailing tail draping down the back
    part.tube(
        [
            (2.0, y_top - 0.5, -5.0, 2.0),
            (2.5, y_top - 5.0, -6.0, 2.1),
            (2.8, y_top - 10.0, -6.8, 2.0),
            (3.0, y_top - 14.5, -7.2, 1.6),
        ],
        lambda x, y, z, t: (
            scarf.dark if t > 0.88 else scarf.light if t < 0.35 else scarf.mid
        ),
    )


def _add_cane(part: VoxelPart, y_top: int) -> None:
    """TaxCollector's silver-headed dark wood walking cane slung/held neatly at side."""
    wood = Ramp.from_hex("3d251e", "1f120e", "5e3b30", "7a5042")
    silver = Ramp.from_hex("c6ccd2", "747c84", "e4eaf0", "ffffff")
    part.tube(
        [
            (7.5, 1.0, 4.0, 0.7),
            (7.8, 9.0, 3.6, 0.7),
            (8.0, y_top - 6.0, 3.2, 0.75),
        ],
        wood.mid,
    )
    part.ellipsoid(8.0, y_top - 4.8, 3.2, 1.3, 1.3, 1.3, silver.hi, bright=True)


# ---------------------------------------------------------------------------
# 29 Active Town NPC Definitions
# ---------------------------------------------------------------------------


def build_active_npc(name: str) -> CharacterRig:
    rig = CharacterRig(name)
    is_short = name in ("Demolitionist", "Angler")
    is_slim = name in (
        "Truffle",
        "Dryad",
        "Princess",
        "Stylist",
        "PartyGirl",
        "Nurse",
        "Mechanic",
        "Steampunker",
        "BestiaryGirl",
    )
    is_burly = name in ("Tavernkeep", "Demolitionist", "SantaClaus", "Pirate")

    leg_top = SHORT_LEG_TOP if is_short else STD_LEG_TOP
    torso_bot = SHORT_TORSO_BOT if is_short else STD_TORSO_BOT
    torso_top = SHORT_TORSO_TOP if is_short else STD_TORSO_TOP
    head_y = (SHORT_HEAD_Y - 1) if is_short else (STD_HEAD_Y - 1)

    head_pivot = (0.0, float(head_y), 0.0)
    torso_pivot = (0.0, float(torso_bot + 3), 0.0)

    face = rig.add_part("Face", head_pivot)
    hair = rig.add_part("Hair", head_pivot)
    tunic = rig.add_part("Tunic", torso_pivot)

    # Zero armpit gap: match arm inner edge snug against torso outer radius!
    arm_x_in = 5 if name == "Truffle" else (6 if is_slim else (7 if is_burly else 6))
    arm_hand_y = torso_bot - (1 if is_short else 2)
    arm_sh_y = torso_top

    # Default arm/leg helpers (each character customizes every single Ramp & accessory!)
    if name == "Guide":
        skin = Ramp.from_hex("ef845a", "c95d37", "ff9f78", "ffba99")
        hair_r = Ramp.from_hex("9e5b10", "592f08", "c87b1e", "e69b3a")
        shirt = Ramp.from_hex("a7a67d", "6e6e52", "c6c4aa", "dcdbc4")
        belt = Ramp.from_hex("423b2c", "242018", "5c5440", "756b54")
        pants = Ramp.from_hex("5f7597", "3a4a63", "7d94b8", "9bb2d4")
        boot = Ramp.from_hex("3d3832", "201d19", "575148", "70685d")

        build_humanoid_head(face, head_y, skin, "2b4d8c", brow_hex="6e3e0e")
        build_hair_cap(hair, head_y, hair_r, style="messy", extra_volume=True)
        build_torso(
            tunic,
            torso_bot,
            torso_top,
            shirt,
            belt=belt,
            buckle="c4a95a",
            collar_hex="595944",
            buttons="595944",
        )
        arm_r = build_arm_right(
            arm_hand_y,
            arm_sh_y,
            shirt,
            skin,
            x_inner=arm_x_in,
            sleeve_end_y=arm_hand_y + 7,
        )
        leg_r = build_leg_right(leg_top, pants, boot)

    elif name == "Merchant":
        skin = Ramp.from_hex("e8845c", "bf5d38", "ffa07c", "ffbb9e")
        hair_r = Ramp.from_hex("dcdce2", "8e8e9c", "f2f2f7", "ffffff")
        hat_r = Ramp.from_hex("ae650e", "593106", "d98b2f", "f0ab4c")
        coat = Ramp.from_hex("a66010", "573007", "ce7d1e", "e69b3c")
        shirt = Ramp.from_hex("d9c49e", "8f7c5c", "eee0c4", "faf2e0")
        belt = Ramp.from_hex("472b14", "261508", "664020", "85552d")
        pants = Ramp.from_hex("6b7c94", "3f4b5e", "899bb5", "a6b8d1")
        boot = Ramp.from_hex("3b332c", "1f1a16", "544940", "6e6054")

        build_humanoid_head(face, head_y, skin, "3c3028", brow_hex="c8c8d4")
        build_hair_cap(
            hair, head_y, hair_r, style="short", bangs=False, keep_top_open=True
        )
        hat = rig.add_part("Hat", head_pivot)
        build_hat(
            hat, head_y, hat_r, kind="fedora", band_hex="4a2605", plume_hex="f5f5fa"
        )
        beard = rig.add_part("Beard", head_pivot)
        build_beard(beard, head_y, hair_r, style="long")
        build_torso(
            tunic,
            torso_bot,
            torso_top,
            shirt,
            coat=coat,
            belt=belt,
            buckle="e6b835",
            collar_hex="6e3e0e",
            buttons="e6b835",
        )
        tails = rig.add_part("Coattails", torso_pivot)
        build_coattails(tails, torso_bot + 6, 3, coat, trim="4a2605")
        arm_r = build_arm_right(
            arm_hand_y,
            arm_sh_y,
            coat,
            skin,
            cuff_hex="573007",
            sleeve_end_y=arm_hand_y + 6,
        )
        leg_r = build_leg_right(leg_top, pants, boot)

    elif name == "Nurse":
        skin = Ramp.from_hex("f29a74", "cc6e4b", "ffb696", "ffd0b8")
        hair_r = Ramp.from_hex("e6cd24", "8c740c", "ffe75a", "fff59c")
        dress = Ramp.from_hex("e8eef5", "8898b0", "f7f9fc", "ffffff")
        belt = Ramp.from_hex("778dad", "44546e", "9bb0cc", "bdcee3")
        shoe = Ramp.from_hex("cc246e", "6e0a36", "f04692", "ff7ab5")

        build_humanoid_head(face, head_y, skin, "327d32", brow_hex="9e8210")
        build_hair_cap(hair, head_y, hair_r, style="ponytail", extra_volume=True)
        cap = rig.add_part("Hat", head_pivot)
        build_hat(cap, head_y + 1, dress, kind="nurse_cap", accent_hex="e61e2a")
        build_torso(
            tunic,
            torso_bot,
            torso_top,
            dress,
            belt=belt,
            collar_hex="a3b2c8",
            buttons="8898b0",
            skirt=dress,
            y_skirt_bot=8,
            skirt_trim="a3b2c8",
            slim=True,
        )
        arm_r = build_arm_right(
            arm_hand_y,
            arm_sh_y,
            dress,
            skin,
            cuff_hex="e61e2a",
            x_inner=arm_x_in,
            sleeve_end_y=arm_hand_y + 7,
            slim=True,
        )
        leg_r = build_leg_right(
            leg_top, dress, shoe, boot_h=3, slim=True, bare_skin=skin
        )

    elif name == "ArmsDealer":
        skin = Ramp.from_hex("8d6b59", "5e4235", "a88470", "c29f8b")
        hair_r = Ramp.from_hex("3d4044", "1e2024", "5c6066", "787d85")
        coat = Ramp.from_hex("6c6f63", "3d3f36", "8a8e7f", "a8ad9c")
        shirt = Ramp.from_hex("7d2d36", "4a151c", "a33f4a", "c45662")
        belt = Ramp.from_hex("36342e", "1c1b18", "524f46", "706c60")
        pants = Ramp.from_hex("526582", "2e3b4f", "7086a8", "8ea4c7")
        boot = Ramp.from_hex("2e2c28", "181715", "47443e", "615d55")

        build_humanoid_head(face, head_y, skin, "284237", brow_hex="1e2024")
        build_hair_cap(hair, head_y, hair_r, style="afro", bangs=False)
        build_torso(
            tunic,
            torso_bot,
            torso_top,
            shirt,
            coat=coat,
            belt=belt,
            buckle="d9b84c",
            collar_hex="3d3f36",
            buttons="b8a056",
        )
        tails = rig.add_part("Coattails", torso_pivot)
        build_coattails(tails, torso_bot + 5, 5, coat)
        arm_r = build_arm_right(
            arm_hand_y,
            arm_sh_y,
            coat,
            skin,
            cuff_hex="3d3f36",
            sleeve_end_y=arm_hand_y + 6,
        )
        leg_r = build_leg_right(leg_top, pants, boot)

    elif name == "Dryad":
        skin = Ramp.from_hex("ef845a", "c95d37", "ffa07a", "ffbc9e")
        hair_r = Ramp.from_hex("58a612", "285404", "88d61c", "ccf042")
        vine = Ramp.from_hex("248c32", "0d4716", "48b848", "7ee05a")
        sandal = Ramp.from_hex("4f311c", "2b180c", "734a2d", "966440")

        build_humanoid_head(face, head_y, skin, "6218a8", brow_hex="396300")
        build_hair_cap(
            hair, head_y, hair_r, style="long", flower_hex="d92228", extra_volume=True
        )
        # Vine bikini top + bare shoulders + bare midriff + leafy vine skirt wrap (100% vanilla!)
        build_torso(
            tunic,
            torso_bot,
            torso_top,
            vine,
            bare_midriff=skin,
            bare_shoulders=skin,
            skirt=vine,
            y_skirt_bot=8,
            skirt_trim="66ac0a",
            slim=True,
        )
        # Bare arms with leafy wrist bands
        arm_r = build_arm_right(
            arm_hand_y,
            arm_sh_y,
            skin,
            skin,
            cuff_hex="369e32",
            x_inner=arm_x_in,
            sleeve_end_y=arm_hand_y + 5,
            slim=True,
        )
        leg_r = build_leg_right(
            leg_top, vine, sandal, boot_h=2, slim=True, bare_skin=skin, shorts_y=11
        )

    elif name == "Demolitionist":
        skin = Ramp.from_hex("ef845a", "c45732", "ffa07a", "ffbd9e")
        beard_r = Ramp.from_hex("d95516", "8c2c06", "f57c28", "ffa648")
        helm = Ramp.from_hex("d4a20e", "7d5804", "f5cb2e", "ffea70")
        tunic_r = Ramp.from_hex("7a4a24", "45260e", "9e6436", "bf814d")
        apron = Ramp.from_hex("593418", "331b0a", "7a4a26", "996034")
        pants = Ramp.from_hex("544334", "2e231a", "755f4b", "947b64")
        boot = Ramp.from_hex("3d2f22", "211810", "5c4835", "7a6148")

        build_humanoid_head(face, head_y, skin, "14529e", brow_hex="a63e0d")
        build_hair_cap(
            hair, head_y, beard_r, style="short", bangs=False, keep_top_open=True
        )
        hat = rig.add_part("Hat", head_pivot)
        build_hat(hat, head_y, helm, kind="miner", accent_hex="ffea54")
        beard = rig.add_part("Beard", head_pivot)
        build_beard(beard, head_y, beard_r, style="dwarf")
        build_torso(
            tunic,
            torso_bot,
            torso_top,
            tunic_r,
            apron=apron,
            belt=apron,
            buckle="e6b830",
            burly=True,
        )
        prop = rig.add_part("Lantern", torso_pivot)
        _add_back_lantern(prop, torso_top)
        arm_r = build_arm_right(
            arm_hand_y,
            arm_sh_y,
            tunic_r,
            skin,
            x_inner=arm_x_in,
            sleeve_end_y=arm_hand_y + 5,
        )
        leg_r = build_leg_right(leg_top, pants, boot, boot_h=3)

    elif name == "GoblinTinkerer":
        skin = Ramp.from_hex("5a9aa5", "34636e", "7cb8c2", "a2d4dc")
        labcoat = Ramp.from_hex("d4ced6", "7e7482", "eae6ec", "faf8fc")
        shirt = Ramp.from_hex("524a59", "2e2833", "72687a", "92889c")
        belt = Ramp.from_hex("47362e", "261c18", "664f44", "85695c")
        pants = Ramp.from_hex("48404a", "262128", "685e6b", "877d8a")
        boot = Ramp.from_hex("5e4438", "33231c", "805e4f", "a17a68")

        build_humanoid_head(
            face,
            head_y,
            skin,
            "524131",
            white_hex="f5eb84",
            brow_hex="34636e",
            ears="goblin",
        )
        # Bald goblin head with sculpted forehead goggles!
        build_goggles_on_forehead(hair, head_y, frame_hex="334049", lens_hex="f5eb78")
        build_torso(
            tunic,
            torso_bot,
            torso_top,
            shirt,
            coat=labcoat,
            tie_hex="d92626",
            belt=belt,
            buckle="c4a046",
            collar_hex="eae6ec",
        )
        arm_r = build_arm_right(
            arm_hand_y,
            arm_sh_y,
            labcoat,
            skin,
            cuff_hex="8c798c",
            sleeve_end_y=arm_hand_y + 5,
        )
        leg_r = build_leg_right(leg_top, pants, boot)

    elif name == "Clothier":
        skin = Ramp.from_hex("e0ac97", "b57e69", "f5c5b2", "ffdbcc")
        hair_r = Ramp.from_hex("b8b8cc", "78788c", "dadae8", "f2f2fa")
        hat_r = Ramp.from_hex("bf1810", "680604", "e03226", "ff5a4a")
        coat = Ramp.from_hex("47444c", "26242a", "68646e", "8a8591")
        shirt = Ramp.from_hex("b8b2be", "746e7a", "dad5e0", "f2eff7")
        pants = Ramp.from_hex("6074ab", "38466e", "8096cf", "a3b7eb")
        boot = Ramp.from_hex("2e3038", "18191f", "484b57", "656978")

        build_humanoid_head(face, head_y, skin, "1d3db3", brow_hex="9f9fb4")
        build_hair_cap(
            hair, head_y, hair_r, style="short", bangs=False, keep_top_open=True
        )
        hat = rig.add_part("Hat", head_pivot)
        build_hat(hat, head_y, hat_r, kind="fedora", band_hex="4a0404")
        beard = rig.add_part("Beard", head_pivot)
        build_beard(beard, head_y, hair_r, style="goatee")
        build_torso(tunic, torso_bot, torso_top, shirt, coat=coat, buttons="c9a646")
        scarf = rig.add_part("Scarf", torso_pivot)
        _add_red_scarf(scarf, torso_top)
        arm_r = build_arm_right(
            arm_hand_y,
            arm_sh_y,
            coat,
            skin,
            cuff_hex="bf1810",
            sleeve_end_y=arm_hand_y + 5,
        )
        leg_r = build_leg_right(leg_top, pants, boot)

    elif name == "DyeTrader":
        skin = Ramp.from_hex("c16949", "914328", "dc8565", "f2a488")
        hair_r = Ramp.from_hex("2a1410", "140806", "47251f", "663a32")
        turban = Ramp.from_hex("653887", "361854", "8c54b8", "be80eb")
        robe = Ramp.from_hex("2a4ec4", "132770", "4a76eb", "75a4ff")
        sash = Ramp.from_hex("7a3ba8", "441b62", "a65cd9", "cf8aff")
        boot = Ramp.from_hex("1c224a", "0b0e24", "343d78", "525fa3")

        build_humanoid_head(face, head_y, skin, "1b766e", brow_hex="2a1410")
        build_hair_cap(
            hair, head_y, hair_r, style="short", bangs=False, keep_top_open=True
        )
        hat = rig.add_part("Hat", head_pivot)
        build_hat(
            hat, head_y, turban, kind="turban", band_hex="f5b82e", accent_hex="38e8ff"
        )
        beard = rig.add_part("Beard", head_pivot)
        build_beard(beard, head_y, hair_r, style="neat")
        build_torso(
            tunic,
            torso_bot,
            torso_top,
            robe,
            belt=sash,
            buckle="ffba26",
            collar_hex="ffba26",
            skirt=robe,
            y_skirt_bot=4,
            skirt_trim="ffba26",
            stripe_fn=lambda x, y, z: (
                "ffba26"
                if z >= 4 and abs(x) == 2 and y >= torso_bot + 4
                else "7a3ba8"
                if z >= 4 and abs(x) <= 1 and y >= torso_bot + 4
                else None
            ),
        )
        arm_r = build_arm_right(
            arm_hand_y,
            arm_sh_y,
            robe,
            skin,
            cuff_hex="ffba26",
            sleeve_end_y=arm_hand_y + 6,
        )
        leg_r = build_leg_right(leg_top, robe, boot, boot_h=3)

    elif name == "Wizard":
        skin = Ramp.from_hex("ef845a", "c45732", "ffa07a", "ffbc9e")
        hair_r = Ramp.from_hex("e2e2ee", "9696ad", "f5f5fc", "ffffff")
        purple = Ramp.from_hex("8224c2", "441068", "a848e8", "cf82ff")
        belt = Ramp.from_hex("6b4020", "3b200e", "915b32", "b57848")
        boot = Ramp.from_hex("3d1459", "1e082e", "5e2485", "803ab0")

        build_humanoid_head(face, head_y, skin, "4d3826", brow_hex="d2d2e0")
        build_hair_cap(
            hair, head_y, hair_r, style="short", bangs=False, keep_top_open=True
        )
        hat = rig.add_part("Hat", head_pivot)
        build_hat(
            hat, head_y, purple, kind="wizard", band_hex="441068", accent_hex="ffe042"
        )
        beard = rig.add_part("Beard", head_pivot)
        build_beard(beard, head_y, hair_r, style="long")
        build_torso(
            tunic,
            torso_bot,
            torso_top,
            purple,
            belt=belt,
            buckle="ffe042",
            collar_hex="b86af0",
            skirt=purple,
            y_skirt_bot=3,
            skirt_trim="ffe042",
        )
        arm_r = build_arm_right(
            arm_hand_y,
            arm_sh_y,
            purple,
            skin,
            cuff_hex="ffe042",
            sleeve_end_y=arm_hand_y + 5,
        )
        leg_r = build_leg_right(leg_top, purple, boot, boot_h=3)

    elif name == "Mechanic":
        skin = Ramp.from_hex("ef845a", "c45732", "ffa07a", "ffbc9e")
        hair_r = Ramp.from_hex("e04a0c", "8a1c06", "ff7c18", "ffb238")
        shirt = Ramp.from_hex("d92232", "850e1c", "f54852", "ff7878")
        overalls = Ramp.from_hex("e0ab1c", "8c610a", "ffd142", "ffea80")
        pants = Ramp.from_hex("d7a219", "855c08", "f5c638", "ffe378")
        boot = Ramp.from_hex("1e54c4", "0b2266", "3e82f5", "78b4ff")

        build_humanoid_head(face, head_y, skin, "0684d4", brow_hex="a82a08")
        build_hair_cap(hair, head_y, hair_r, style="ponytail", extra_volume=True)
        build_torso(
            tunic,
            torso_bot,
            torso_top,
            shirt,
            overalls=overalls,
            belt=Ramp.from_hex("6b4220"),
            buckle="d8dce0",
            slim=True,
        )
        arm_r = build_arm_right(
            arm_hand_y,
            arm_sh_y,
            shirt,
            skin,
            x_inner=arm_x_in,
            sleeve_end_y=arm_hand_y + 7,
            slim=True,
        )
        leg_r = build_leg_right(leg_top, pants, boot, boot_h=4, slim=True)

    elif name == "Steampunker":
        skin = Ramp.from_hex("ed9676", "c26b4e", "ffb294", "ffcdb8")
        hair_r = Ramp.from_hex("592c14", "301406", "7d4324", "9e5c38")
        hat_r = Ramp.from_hex("304845", "162624", "4a6965", "6b8a85")
        corset = Ramp.from_hex("683a23", "3b1e10", "8c5438", "ad7050")
        skirt = Ramp.from_hex("e0ded8", "9a968e", "f2f0ec", "ffffff")
        boot = Ramp.from_hex("522020", "2b0e0e", "753333", "964b4b")

        build_humanoid_head(face, head_y, skin, "3e7d7d", brow_hex="4a220e")
        build_hair_cap(
            hair, head_y, hair_r, style="long", keep_top_open=True, extra_volume=True
        )
        hat = rig.add_part("Hat", head_pivot)
        build_hat(hat, head_y, hat_r, kind="tophat", band_hex="8a6424", goggles=True)
        build_torso(
            tunic,
            torso_bot,
            torso_top,
            corset,
            belt=Ramp.from_hex("4a2a18"),
            buckle="e3b63c",
            collar_hex="6c8c5c",
            buttons="e3b63c",
            skirt=skirt,
            y_skirt_bot=7,
            skirt_trim="683a23",
            slim=True,
        )
        arm_r = build_arm_right(
            arm_hand_y,
            arm_sh_y,
            corset,
            skin,
            cuff_hex="d9a838",
            x_inner=arm_x_in,
            sleeve_end_y=arm_hand_y + 6,
            slim=True,
        )
        leg_r = build_leg_right(
            leg_top, skirt, boot, boot_h=6, slim=True, bare_skin=skin
        )

    elif name == "BestiaryGirl":
        skin = Ramp.from_hex("7a4e42", "4d2b24", "99685b", "b58476")
        hair_r = Ramp.from_hex("a81c14", "590806", "d93822", "f2683d")
        crop = Ramp.from_hex("26826b", "11473b", "3ead8f", "62d4b4")
        shorts = Ramp.from_hex("384c9c", "1b265c", "556ec4", "7a94e6")
        boot = Ramp.from_hex("732114", "400e08", "993424", "bd4e3c")

        build_humanoid_head(
            face, head_y, skin, "2b1815", brow_hex="590806", ears="none"
        )
        build_hair_cap(hair, head_y, hair_r, style="wavy_long", extra_volume=True)
        fox_tail = rig.add_part("Tail", torso_pivot)
        build_fox_ears_and_tail(
            hair, fox_tail, head_y + 1, torso_bot, hair_r, inner_hex="f5cfa8"
        )
        build_torso(
            tunic,
            torso_bot,
            torso_top,
            crop,
            bare_midriff=skin,
            bare_shoulders=skin,
            slim=True,
        )
        arm_r = build_arm_right(
            arm_hand_y,
            arm_sh_y,
            skin,
            skin,
            x_inner=arm_x_in,
            sleeve_end_y=arm_sh_y,
            slim=True,
        )
        leg_r = build_leg_right(
            leg_top, shorts, boot, boot_h=5, slim=True, bare_skin=skin, shorts_y=9
        )

    elif name == "Golfer":
        skin = Ramp.from_hex("7a4e42", "4d2b24", "99685b", "b58476")
        hair_r = Ramp.from_hex("281a14", "140c08", "422e24", "5c4236")
        cap_r = Ramp.from_hex("d4d6d8", "84888c", "eceef0", "ffffff")
        vest = Ramp.from_hex("669c38", "345718", "89c452", "aee378")
        pants = Ramp.from_hex("323438", "1a1c1f", "4e5157", "6b6f78")
        shoe = Ramp.from_hex("d4d6d8", "242424", "eceef0", "ffffff")

        build_humanoid_head(face, head_y, skin, "321e14", brow_hex="20120c")
        build_hair_cap(
            hair, head_y, hair_r, style="short", bangs=False, keep_top_open=True
        )
        hat = rig.add_part("Hat", head_pivot)
        build_hat(hat, head_y, cap_r, kind="cap", band_hex="2a2c30")
        # Clean green-and-white argyle/checkered golf vest!
        build_torso(
            tunic,
            torso_bot,
            torso_top,
            vest,
            collar_hex="e8eaec",
            belt=Ramp.from_hex("2c2c2c"),
            buckle="d8dce0",
            stripe_fn=lambda x, y, z: (
                "e8eaec"
                if y >= torso_bot + 3 and ((x // 2 + y // 2) % 2 == 0)
                else vest.mid
                if y >= torso_bot + 3
                else None
            ),
        )
        club = rig.add_part("GolfClub", torso_pivot)
        _add_golf_club(club, torso_top)
        arm_r = build_arm_right(
            arm_hand_y,
            arm_sh_y,
            Ramp.from_hex("4e565c"),
            skin,
            cuff_hex="e8eaec",
            sleeve_end_y=arm_hand_y + 7,
        )
        leg_r = build_leg_right(leg_top, pants, shoe, boot_h=3)

    elif name == "Cyborg":
        metal = Ramp.from_hex("5c8c94", "2a444a", "82b4bc", "aad6de")
        armor = Ramp.from_hex("2b4e54", "112529", "467880", "68a2ab")
        cyan = hex_to_rgb("00ffff")
        dark_metal = Ramp.from_hex("2e383c", "151c1f", "48565c", "64767d")

        build_humanoid_head(
            face, head_y, metal, "00ffff", face_mode="cyborg", ears="none"
        )
        hat = rig.add_part("Hat", head_pivot)
        build_hat(hat, head_y, metal, kind="cyborg_crest", accent_hex="00ffff")
        build_torso(
            tunic,
            torso_bot,
            torso_top,
            armor,
            belt=dark_metal,
            buckle="00ffff",
            collar_hex="78b0b8",
            stripe_fn=lambda x, y, z: (
                cyan
                if z >= 4 and abs(x) <= 1 and torso_top - 6 <= y <= torso_top - 4
                else None
            ),
        )
        # Glowing cyan reactor core raised 1 voxel proud on chest!
        for x in (-1, 0, 1):
            for y in range(torso_top - 6, torso_top - 3):
                tunic.put(
                    x,
                    y,
                    5,
                    cyan if (x == 0 or y == torso_top - 5) else "00a8b8",
                    bright=True,
                )
        arm_r = build_arm_right(
            arm_hand_y,
            arm_sh_y,
            armor,
            metal,
            cuff_hex="00ffff",
            gloved=dark_metal,
            sleeve_end_y=arm_hand_y + 5,
        )
        leg_r = build_leg_right(leg_top, armor, dark_metal, boot_h=4)
        # Cyan boot thruster strips
        leg_r.put(3, 2, 4, cyan, bright=True)

    elif name == "PartyGirl":
        skin = Ramp.from_hex("ef8c7c", "c76355", "ffab9e", "ffccc2")
        hair_r = Ramp.from_hex("c4227d", "6e0d44", "eb48a3", "ff80c8")
        dress = Ramp.from_hex("d9388e", "7d174e", "f764b2", "ff99cf")
        boot = Ramp.from_hex("8c1657", "4a082d", "b82b78", "e04d9c")

        build_humanoid_head(face, head_y, skin, "7a134f", brow_hex="8f1458")
        build_hair_cap(hair, head_y, hair_r, style="wavy_long", extra_volume=True)
        build_torso(
            tunic,
            torso_bot,
            torso_top,
            dress,
            collar_hex="ff99cf",
            belt=Ramp.from_hex("35d8f5"),
            buckle="fff070",
            skirt=dress,
            y_skirt_bot=8,
            skirt_trim="35d8f5",
            slim=True,
        )
        arm_r = build_arm_right(
            arm_hand_y,
            arm_sh_y,
            dress,
            skin,
            x_inner=arm_x_in,
            sleeve_end_y=arm_hand_y + 8,
            slim=True,
        )
        leg_r = build_leg_right(
            leg_top,
            dress,
            boot,
            boot_h=3,
            slim=True,
            sock_stripes=["35e7ff", "f5ff78", "ff5eb4"],
        )

    elif name == "WitchDoctor":
        skin = Ramp.from_hex(
            "6b9c24", "34540c", "92c73c", "baeb62"
        )  # Lihzahrd/jungle green warrior!
        armor = Ramp.from_hex("4f8018", "244208", "74ab2c", "9ed44e")
        bone = Ramp.from_hex("e0dfd1", "8a8870", "f2f1e6", "ffffff")
        belt = Ramp.from_hex("7a421e", "42200c", "a35c2e", "c97b44")
        boot = Ramp.from_hex("593218", "2e180a", "7d4a28", "9e633b")

        build_humanoid_head(
            face, head_y, skin, "ff5c26", face_mode="mask_tiki", ears="none"
        )
        hat = rig.add_part("Hat", head_pivot)
        build_hat(hat, head_y, bone, kind="tiki_plumes")
        build_torso(
            tunic,
            torso_bot,
            torso_top,
            armor,
            belt=belt,
            buckle="e0dfd1",
            collar_hex="e0dfd1",
            skirt=armor,
            y_skirt_bot=6,
            skirt_trim="e0dfd1",
        )
        # Carved bone necklace beads across chest
        for bx in (-3, -1, 1, 3):
            tunic.put(bx, torso_top - 2, 5, bone.hi)
        staff = rig.add_part("Staff", torso_pivot)
        _add_tribal_staff(staff, torso_bot, torso_top)
        arm_r = build_arm_right(
            arm_hand_y,
            arm_sh_y,
            skin,
            skin,
            cuff_hex="e0dfd1",
            sleeve_end_y=arm_hand_y + 5,
        )
        leg_r = build_leg_right(leg_top, armor, boot, boot_h=4)

    elif name == "Pirate":
        skin = Ramp.from_hex("b87a38", "82501c", "d49650", "ebb370")
        beard_r = Ramp.from_hex(
            "962c1c", "52120a", "bf422e", "e05e46"
        )  # Vanilla auburn-red beard!
        hat_r = Ramp.from_hex("383640", "1a191f", "565363", "747085")
        coat = Ramp.from_hex("423f4a", "1e1c24", "605c6b", "807b8c")
        shirt = Ramp.from_hex("a82c2c", "5c1212", "cf4444", "eb6868")
        belt = Ramp.from_hex("362214", "1a1008", "543722", "754f34")
        pants = Ramp.from_hex("36343e", "1a191f", "524f5e", "6e6a7d")
        boot = Ramp.from_hex("282428", "121012", "423b42", "5c535c")

        build_humanoid_head(
            face, head_y, skin, "4d1818", brow_hex="6e1e14", face_mode="eyepatch"
        )
        build_hair_cap(
            hair, head_y, beard_r, style="short", bangs=False, keep_top_open=True
        )
        hat = rig.add_part("Hat", head_pivot)
        build_hat(hat, head_y, hat_r, kind="tricorn", accent_hex="f2f0e6")
        beard = rig.add_part("Beard", head_pivot)
        build_beard(beard, head_y, beard_r, style="pirate")
        build_torso(
            tunic,
            torso_bot,
            torso_top,
            shirt,
            coat=coat,
            belt=belt,
            buckle="f2c438",
            collar_hex="d9a82e",
            buttons="f2c438",
            burly=True,
        )
        tails = rig.add_part("Coattails", torso_pivot)
        build_coattails(tails, torso_bot + 5, 4, coat, trim="d9a82e")
        arm_r = build_arm_right(
            arm_hand_y,
            arm_sh_y,
            coat,
            skin,
            cuff_hex="d9a82e",
            x_inner=arm_x_in,
            sleeve_end_y=arm_hand_y + 5,
        )
        leg_r = build_leg_right(leg_top, pants, boot, boot_h=5)

    elif name == "Stylist":
        skin = Ramp.from_hex("f4a06f", "c97448", "ffb88e", "ffd0b2")
        hair_r = Ramp.from_hex("d92266", "780a36", "f54c8a", "ff80b0")
        bow = Ramp.from_hex("2882d4", "0e4075", "52aef7", "94d4ff")
        smock = Ramp.from_hex("2d1a52", "150a2b", "4b2e80", "6c49a8")
        apron = Ramp.from_hex("1e3a6e", "0d1c3b", "345c9e", "5482c9")
        boot = Ramp.from_hex("282630", "141218", "444052", "605b73")

        build_humanoid_head(face, head_y, skin, "0a705b", brow_hex="8c1444")
        build_hair_cap(
            hair, head_y, hair_r, style="wavy_long", bow_ramp=bow, extra_volume=True
        )
        build_torso(
            tunic,
            torso_bot,
            torso_top,
            smock,
            apron=apron,
            belt=Ramp.from_hex("b8c0cc"),
            buckle="eef2f7",
            skirt=smock,
            y_skirt_bot=7,
            skirt_trim="3864ad",
            slim=True,
        )
        arm_r = build_arm_right(
            arm_hand_y,
            arm_sh_y,
            smock,
            skin,
            x_inner=arm_x_in,
            sleeve_end_y=arm_hand_y + 7,
            slim=True,
        )
        leg_r = build_leg_right(leg_top, smock, boot, boot_h=5, slim=True)

    elif name == "Truffle":
        stalk = Ramp.from_hex("d2c7aa", "8c8466", "e8dfc8", "f7f2e4")
        cap_r = Ramp.from_hex("4e52d4", "1f2278", "787cf0", "a8acff")
        spot = hex_to_rgb("c2c8ff")
        boot = Ramp.from_hex("9e9678", "5e5842", "bdb495", "d9d1b4")

        build_humanoid_head(
            face,
            head_y,
            stalk,
            "5f62ff",
            white_hex="dcecf3",
            stalk_slim=True,
            ears="none",
        )
        hat = rig.add_part("Hat", head_pivot)
        build_hat(hat, head_y - 1, cap_r, kind="mushroom", accent_hex=spot)
        build_torso(tunic, torso_bot, torso_top, stalk, slim=True)
        arm_r = build_arm_right(
            arm_hand_y, arm_sh_y, stalk, stalk, x_inner=arm_x_in, slim=True
        )
        leg_r = build_leg_right(leg_top, stalk, boot, boot_h=3, x_center=2.6, slim=True)

    elif name == "Painter":
        skin = Ramp.from_hex("f5a485", "c9775a", "ffbe9e", "ffd6bf")
        hair_r = Ramp.from_hex("5c321c", "30180a", "80492b", "a16240")
        cap_r = Ramp.from_hex("d92929", "7d1010", "f54c4c", "ff8080")
        shirt = Ramp.from_hex("e2e4e8", "9a9ea8", "f2f4f7", "ffffff")
        overalls = Ramp.from_hex("c7251f", "73100d", "e84640", "ff736e")
        pants = Ramp.from_hex("d2d6dc", "888d96", "e8ecf0", "ffffff")
        boot = Ramp.from_hex("36383d", "1c1d21", "54575e", "70747d")

        build_humanoid_head(face, head_y, skin, "524030", brow_hex="5c321c")
        build_hair_cap(
            hair, head_y, hair_r, style="short", bangs=False, keep_top_open=True
        )
        hat = rig.add_part("Hat", head_pivot)
        build_hat(hat, head_y, cap_r, kind="cap", band_hex="7d1010")
        build_torso(
            tunic, torso_bot, torso_top, shirt, overalls=overalls, collar_hex="d92929"
        )
        for sx, sy, sc in [
            (-2, torso_bot + 4, "24b8ff"),
            (2, torso_bot + 5, "ffe033"),
            (0, torso_bot + 2, "44d944"),
            (-3, torso_bot + 7, "ff54b0"),
        ]:
            tunic.put(sx, sy, 6, sc, bright=True)
        arm_r = build_arm_right(
            arm_hand_y,
            arm_sh_y,
            shirt,
            skin,
            x_inner=arm_x_in,
            sleeve_end_y=arm_hand_y + 7,
        )
        leg_r = build_leg_right(leg_top, pants, boot, boot_h=4)
        leg_r.put(3, 6, 3, "24b8ff", bright=True)
        leg_r.put(4, 8, 3, "ffe033", bright=True)

    elif name == "Princess":
        skin = Ramp.from_hex("ffd7ac", "d4a174", "ffe6c8", "fff2e0")
        hair_r = Ramp.from_hex("eb9eb2", "9e4664", "ffbfd0", "ffe0ea")
        tiara = Ramp.from_hex("d9dee6", "858c99", "f0f4fa", "ffffff")
        gown = Ramp.from_hex("b83c88", "66164c", "db62ab", "f792cf")
        bodice = Ramp.from_hex("d4669c", "7d2b59", "f28ec0", "ffb8dc")
        shoe = Ramp.from_hex("8c2464", "4a0e34", "b83c88", "de66b0")

        build_humanoid_head(face, head_y, skin, "2b6e4e", brow_hex="b14f6d")
        build_hair_cap(hair, head_y, hair_r, style="wavy_long", extra_volume=True)
        crown = rig.add_part("Hat", head_pivot)
        build_hat(crown, head_y + 1, tiara, kind="tiara", accent_hex="ff4da6")
        build_torso(
            tunic,
            torso_bot,
            torso_top,
            bodice,
            belt=Ramp.from_hex("f2c844"),
            buckle="ffe87a",
            collar_hex="f7f2e8",
            skirt=gown,
            y_skirt_bot=2,
            skirt_trim="f2c844",
            slim=True,
        )
        arm_r = build_arm_right(
            arm_hand_y,
            arm_sh_y,
            bodice,
            skin,
            cuff_hex="f2c844",
            x_inner=arm_x_in,
            sleeve_end_y=arm_hand_y + 6,
            slim=True,
            puffed_shoulder=True,
        )
        leg_r = build_leg_right(leg_top, gown, shoe, boot_h=3, slim=True)

    elif name == "SantaClaus":
        skin = Ramp.from_hex("f2b8a2", "c9846d", "ffcebc", "ffe2d6")
        white = Ramp.from_hex("e8e6e2", "aba7a0", "f7f6f2", "ffffff")
        red = Ramp.from_hex("c41c1c", "6e0a0a", "e63232", "ff5959")
        belt = Ramp.from_hex("282626", "121111", "444040", "605c5c")
        boot = Ramp.from_hex("262220", "12100f", "423b38", "5e5450")

        build_humanoid_head(
            face, head_y, skin, "1468d9", brow_hex="e8e6e2", blush_hex="f5827a"
        )
        build_hair_cap(
            hair, head_y, white, style="short", bangs=False, keep_top_open=True
        )
        hat = rig.add_part("Hat", head_pivot)
        build_hat(hat, head_y, red, kind="santa")
        beard = rig.add_part("Beard", head_pivot)
        build_beard(beard, head_y, white, style="santa")
        build_torso(
            tunic,
            torso_bot,
            torso_top,
            red,
            belt=belt,
            buckle="ffd230",
            collar_hex="f7f6f2",
            skirt=red,
            y_skirt_bot=9,
            skirt_trim="f7f6f2",
            burly=True,
            stripe_fn=lambda x, y, z: (
                "f7f6f2" if z >= 4 and abs(x) <= 1 and y >= torso_bot + 3 else None
            ),
        )
        sack = rig.add_part("ToySack", torso_pivot)
        _add_toy_sack(sack, torso_bot, torso_top)
        arm_r = build_arm_right(
            arm_hand_y,
            arm_sh_y,
            red,
            skin,
            cuff_hex="f7f6f2",
            gloved=belt,
            x_inner=arm_x_in,
            sleeve_end_y=arm_hand_y + 4,
        )
        leg_r = build_leg_right(leg_top, red, boot, boot_h=5)

    elif name == "SkeletonMerchant":
        bone = Ramp.from_hex("d2d2ad", "858562", "e8e8c8", "f7f7e0")
        hat_r = Ramp.from_hex("48414e", "211d26", "695f73", "8a7e96")
        vest = Ramp.from_hex("5c3d2e", "301d15", "7d5642", "9e7058")
        pants = Ramp.from_hex("3d3845", "1e1b24", "5c5566", "7a7287")
        boot = Ramp.from_hex("30251c", "18120d", "4d3c2e", "6b5542")

        build_humanoid_head(
            face, head_y, bone, "ff2028", face_mode="skull", ears="none"
        )
        hat = rig.add_part("Hat", head_pivot)
        build_hat(hat, head_y, hat_r, kind="fedora", band_hex="2a1c30")
        build_torso(
            tunic,
            torso_bot,
            torso_top,
            bone,
            coat=vest,
            belt=Ramp.from_hex("3a2618"),
            buckle="c9a444",
            stripe_fn=lambda x, y, z: (
                "262018"
                if z >= 4 and abs(x) <= 2 and y % 2 == 0 and y >= torso_bot + 4
                else None
            ),
        )
        pack = rig.add_part("Backpack", torso_pivot)
        _add_adventurer_pack(pack, torso_bot, torso_top)
        arm_r = build_arm_right(
            arm_hand_y, arm_sh_y, vest, bone, sleeve_end_y=arm_hand_y + 7, slim=True
        )
        leg_r = build_leg_right(leg_top, pants, boot, boot_h=4)

    elif name == "Angler":
        skin = Ramp.from_hex("eca182", "bf7356", "ffbc9e", "ffd4bf")
        hair_r = Ramp.from_hex("5c3c28", "301e12", "80573d", "a17355")
        hat_r = Ramp.from_hex("ab9c95", "5e524c", "c9bbb4", "e3d8d2")
        vest = Ramp.from_hex("4c5e48", "283325", "698064", "88a182")
        shirt = Ramp.from_hex("d9c4b0", "8f7b69", "ede0d4", "faf2eb")
        shorts = Ramp.from_hex("525e7d", "2c344a", "7080a6", "90a1c7")
        sandal = Ramp.from_hex("54321e", "2c180c", "75492e", "966242")

        build_humanoid_head(face, head_y, skin, "342d2a", brow_hex="5c3c28")
        build_hair_cap(hair, head_y, hair_r, style="messy", keep_top_open=True)
        hat = rig.add_part("Hat", head_pivot)
        build_hat(hat, head_y, hat_r, kind="straw", band_hex="4a3a30")
        build_torso(tunic, torso_bot, torso_top, shirt, coat=vest, buttons="b8a484")
        arm_r = build_arm_right(
            arm_hand_y, arm_sh_y, shirt, skin, sleeve_end_y=arm_hand_y + 6
        )
        leg_r = build_leg_right(
            leg_top, shorts, sandal, boot_h=2, bare_skin=skin, shorts_y=5
        )

    elif name == "TaxCollector":
        skin = Ramp.from_hex("e2aba0", "b57a70", "f5c3b8", "ffdad2")
        hair_r = Ramp.from_hex("9f9fb4", "5e5e70", "c4c4d9", "e2e2f2")
        hat_r = Ramp.from_hex("3d3d42", "1c1c20", "5c5c63", "7c7c85")
        coat = Ramp.from_hex("592938", "2e121b", "7a3b4e", "9c5268")
        shirt = Ramp.from_hex("c8c4cc", "7e7a85", "e3dfe8", "f5f2fa")
        pants = Ramp.from_hex("3a3840", "1c1b20", "575461", "757182")
        boot = Ramp.from_hex("262428", "121114", "403c42", "5a555e")

        build_humanoid_head(face, head_y, skin, "662c24", brow_hex="88889c")
        build_hair_cap(
            hair, head_y, hair_r, style="short", bangs=False, keep_top_open=True
        )
        hat = rig.add_part("Hat", head_pivot)
        build_hat(hat, head_y, hat_r, kind="tophat", band_hex="212124")
        beard = rig.add_part("Beard", head_pivot)
        build_beard(beard, head_y, hair_r, style="goatee")
        build_torso(
            tunic,
            torso_bot,
            torso_top,
            shirt,
            coat=coat,
            buttons="d4b048",
            collar_hex="e3dfe8",
        )
        tails = rig.add_part("Coattails", torso_pivot)
        build_coattails(tails, torso_bot + 6, 3, coat)
        cane = rig.add_part("Cane", torso_pivot)
        _add_cane(cane, torso_top)
        arm_r = build_arm_right(
            arm_hand_y,
            arm_sh_y,
            coat,
            skin,
            cuff_hex="c8c4cc",
            sleeve_end_y=arm_hand_y + 5,
        )
        leg_r = build_leg_right(leg_top, pants, boot)

    elif name == "TravellingMerchant":
        skin = Ramp.from_hex("de9e7b", "b07150", "f2b796", "ffd0b5")
        hair_r = Ramp.from_hex("8c8ea0", "4e5061", "b2b4c7", "d4d6e6")
        hat_r = Ramp.from_hex("2d417f", "142047", "4a63ad", "6e88d4")
        coat = Ramp.from_hex("2a3e78", "121d40", "455ea3", "6682cc")
        cravat = Ramp.from_hex("e0e4f0", "9298ad", "f2f4fa", "ffffff")
        crimson = Ramp.from_hex("8c243a", "4a0e1b", "b53852", "d95772")
        boot = Ramp.from_hex("182238", "0a0f1c", "2d3c5e", "475b87")

        build_humanoid_head(face, head_y, skin, "2e3b8f", brow_hex="5a5c6e")
        build_hair_cap(
            hair, head_y, hair_r, style="short", bangs=False, keep_top_open=True
        )
        hat = rig.add_part("Hat", head_pivot)
        build_hat(
            hat, head_y, hat_r, kind="tophat", band_hex="9e2438", plume_hex="f5f2fa"
        )
        build_torso(
            tunic,
            torso_bot,
            torso_top,
            cravat,
            coat=coat,
            belt=crimson,
            buckle="f0c442",
            collar_hex="f2f4fa",
            buttons="f0c442",
        )
        tails = rig.add_part("Coattails", torso_pivot)
        build_coattails(tails, torso_bot + 6, 4, coat, trim="9e2438")
        arm_r = build_arm_right(
            arm_hand_y,
            arm_sh_y,
            coat,
            skin,
            cuff_hex="f0c442",
            sleeve_end_y=arm_hand_y + 5,
        )
        leg_r = build_leg_right(leg_top, crimson, boot, boot_h=5)

    elif name == "OldMan":
        skin = Ramp.from_hex("cda9ac", "967276", "e0c0c4", "f2d8db")
        hair_r = Ramp.from_hex("b8b8d0", "686878", "d6d6eb", "f0f0ff")
        robe = Ramp.from_hex("6b6673", "35323b", "8c8696", "ada7b8")
        strap = Ramp.from_hex("52272d", "2b1216", "753b43", "96525c")
        boot = Ramp.from_hex("2e2a33", "16141a", "494352", "665f70")

        build_humanoid_head(
            face, head_y, skin, "e61e26", white_hex="f0d2d4", brow_hex="78788a"
        )
        build_hair_cap(hair, head_y, hair_r, style="wild")
        beard = rig.add_part("Beard", head_pivot)
        build_beard(beard, head_y, hair_r, style="long")
        build_torso(
            tunic,
            torso_bot,
            torso_top,
            robe,
            belt=strap,
            collar_hex="4a2228",
            skirt=robe,
            y_skirt_bot=4,
            skirt_trim="35323b",
        )
        arm_r = build_arm_right(
            arm_hand_y,
            arm_sh_y,
            robe,
            skin,
            cuff_hex="4a2228",
            sleeve_end_y=arm_hand_y + 5,
        )
        leg_r = build_leg_right(leg_top, robe, boot, boot_h=3)

    elif name == "Tavernkeep":
        skin = Ramp.from_hex("f4c097", "c48b62", "ffd4b2", "ffe6d2")
        beard_r = Ramp.from_hex("7d5a3c", "472e1c", "a37955", "c49872")
        vest = Ramp.from_hex("32469e", "1a255c", "4f68c7", "748ee6")
        apron = Ramp.from_hex("dce4eb", "8f9ea8", "eef3f7", "ffffff")
        pants = Ramp.from_hex("3e3630", "211c19", "5c5148", "7a6c60")
        boot = Ramp.from_hex("4f3626", "291b12", "704f3a", "916a50")

        # Smooth bald dome with thick expressive eyebrows (NO HAT!)
        build_humanoid_head(face, head_y, skin, "481e10", brow_hex="6e4628")
        # Subtle warm specular highlight on bald pate
        for x in (-2, -1, 0, 1):
            face.put(x, head_y + 13, 3, skin.hi)
        beard = rig.add_part("Beard", head_pivot)
        build_beard(beard, head_y, beard_r, style="mustache_full")
        build_torso(
            tunic,
            torso_bot,
            torso_top,
            vest,
            apron=apron,
            collar_hex="eef3f7",
            burly=True,
        )
        # Rolled sleeves showing burly forearms
        arm_r = build_arm_right(
            arm_hand_y,
            arm_sh_y,
            vest,
            skin,
            cuff_hex="eef3f7",
            x_inner=arm_x_in,
            sleeve_end_y=arm_hand_y + 8,
        )
        leg_r = build_leg_right(leg_top, pants, boot, boot_h=4)

    else:
        raise ValueError(f"Unknown active Town NPC: {name}")

    arm_l, arm_r_done = rig.add_mirrored_pair("Arm", arm_r)
    if name == "Painter":
        # Asymmetric props matching vanilla Painter: cyan-dipped paintbrush in Right hand, paint bucket in Left hand!
        arm_r_done.tube(
            [
                (arm_x_in + 1.5, arm_hand_y + 1.5, 2.5, 0.55),
                (arm_x_in + 1.5, arm_hand_y + 3.0, 6.5, 0.55),
            ],
            "754c28",
        )
        arm_r_done.box(
            arm_x_in + 1,
            arm_x_in + 2,
            arm_hand_y + 2,
            arm_hand_y + 4,
            7,
            8,
            "24d8ff",
            bright=True,
        )
        bx = -(arm_x_in + 2)
        arm_l.box(
            bx - 2, bx + 1, arm_hand_y - 5, arm_hand_y - 1, -2, 2, "dce2e8", cut_xz=1
        )
        arm_l.box(
            bx - 1, bx, arm_hand_y - 1, arm_hand_y - 1, -1, 1, "24d8ff", bright=True
        )
        arm_l.put(bx - 2, arm_hand_y - 2, 0, "24d8ff", bright=True)
        arm_l.put(bx - 2, arm_hand_y - 3, 1, "24d8ff", bright=True)
    rig.add_mirrored_pair("Leg", leg_r)
    return rig


# ---------------------------------------------------------------------------
# 7 Bound / Rescue Town NPCs at Matching 0.041m High-Craft Standard!
# ---------------------------------------------------------------------------


def _wrap_rope_coils(
    part: VoxelPart,
    y_lo: int,
    y_hi: int,
    rx: float,
    rz_b: float,
    rz_f: float,
    *,
    cx: float = 0.0,
    cz: float = 0.0,
) -> None:
    """Wrap taut, smooth braided 3D hemp rope coils proudly around a bound body (zero dotty speckle)."""
    rope = Ramp.from_hex("a66732", "593212", "cc8546", "e8a664")
    # 3 taut continuous thick braided rope bands hugging body & knees
    for bi, by_center in enumerate([y_lo + 1.5, (y_lo + y_hi) * 0.5, y_hi - 1.5]):
        pts = []
        steps = 32
        for s in range(steps + 1):
            ang = (s / steps) * math.tau
            px = cx + math.cos(ang) * (rx + 0.65)
            pz = cz + math.sin(ang) * ((rz_f if math.sin(ang) >= 0 else rz_b) + 0.65)
            py = by_center + math.sin(ang + bi * 0.9) * 0.65
            pts.append((px, py, pz, 1.05))
        part.tube(
            pts,
            lambda x, y, z, t, by=by_center: (
                rope.light if y > by + 0.4 else rope.dark if y < by - 0.4 else rope.mid
            ),
        )
    # Clean tied bowline knot on front-right hip with two short hanging rope tails
    kx, ky, kz = (
        round(cx + rx * 0.55),
        round((y_lo + y_hi) * 0.5),
        round(cz + rz_f + 1.1),
    )
    part.ellipsoid(
        kx,
        ky,
        kz,
        1.7,
        1.5,
        1.4,
        lambda x, y, z: rope.hi if y > ky else rope.dark if z < kz else rope.light,
    )
    part.tube([(kx, ky, kz, 0.7), (kx + 1.2, ky - 2.6, kz + 0.9, 0.55)], rope.mid)
    part.tube([(kx, ky, kz, 0.7), (kx - 1.0, ky - 3.0, kz + 0.8, 0.55)], rope.dark)


def _build_seated_bound_base(
    rig: CharacterRig,
    torso_ramp: Ramp,
    pants_ramp: Ramp,
    boot_ramp: Ramp,
    skin_ramp: Ramp,
    *,
    coat: Ramp | None = None,
    overalls: Ramp | None = None,
    tie_hex: str | None = None,
    with_ropes: bool = True,
) -> tuple[VoxelPart, int]:
    """Build seated knees-up bound body sitting cleanly on y=0. Returns (body_part, head_y)."""
    body = rig.add_part("Body", (0.0, 8.0, 0.0))

    # Seated hips & torso resting on ground (y = 0..16)
    build_torso(
        body,
        y_bot=1,
        y_top=16,
        shirt=torso_ramp,
        coat=coat,
        overalls=overalls,
        tie_hex=tie_hex,
    )
    # Ground-contact seat base (y = 0)
    body.rounded_layer(0, 6.2, 5.0, 5.2, pants_ramp.dark, power=2.3)

    # Tucked bent knees + shins sticking forward (z = +4 .. +10, y = 1..10)
    for s in (-1, 1):
        # Thigh/knee dome
        body.ellipsoid(
            s * 3.6,
            5.2,
            5.6,
            2.7,
            3.8,
            3.2,
            lambda x, y, z: (
                pants_ramp.light
                if y >= 7
                else pants_ramp.dark
                if y <= 2
                else pants_ramp.mid
            ),
        )
        # Boots resting flat on ground in front of knees (y = 0..4, z = 7..12)
        for y in range(5):
            body.rounded_layer(
                y,
                2.4,
                2.0,
                3.2 if y <= 2 else 2.2,
                boot_ramp.dark if y == 0 else boot_ramp.hi if y == 4 else boot_ramp.mid,
                cx=s * 3.8,
                cz=9.2,
                power=2.2,
            )

    # Arms pinned tight against ribs/sides (y = 4..15, x = ±7..±9)
    for s in (-1, 1):
        sleeve = coat if coat is not None else torso_ramp
        body.tube(
            [
                (s * 7.2, 14.5, 0.0, 2.1),
                (s * 7.5, 9.5, 1.5, 2.0),
                (s * 6.2, 6.5, 4.5, 1.8),
            ],
            lambda x, y, z, t, sleeve=sleeve: (
                skin_ramp.mid if t > 0.78 else sleeve.light if z > 1 else sleeve.mid
            ),
        )

    if with_ropes:
        ropes = rig.add_part("Ropes", (0.0, 8.0, 0.0))
        _wrap_rope_coils(ropes, y_lo=3, y_hi=15, rx=8.0, rz_b=4.8, rz_f=7.8)

    head_y = 18
    return body, head_y


def build_bound_npc(name: str) -> CharacterRig:
    rig = CharacterRig(name)

    if name == "BoundGoblin":
        skin = Ramp.from_hex("5a9aa5", "34636e", "7cb8c2", "a2d4dc")
        labcoat = Ramp.from_hex("d4ced6", "7e7482", "eae6ec", "faf8fc")
        shirt = Ramp.from_hex("524a59", "2e2833", "72687a", "92889c")
        pants = Ramp.from_hex("48404a", "262128", "685e6b", "877d8a")
        boot = Ramp.from_hex("5e4438", "33231c", "805e4f", "a17a68")

        _, head_y = _build_seated_bound_base(
            rig,
            shirt,
            pants,
            boot,
            skin,
            coat=labcoat,
            tie_hex="d92626",
            with_ropes=True,
        )
        face = rig.add_part("Face", (0.0, float(head_y), 0.0))
        build_humanoid_head(
            face,
            head_y,
            skin,
            "524131",
            white_hex="f5eb84",
            brow_hex="34636e",
            ears="goblin",
        )
        goggles = rig.add_part("Hair", (0.0, float(head_y), 0.0))
        build_goggles_on_forehead(
            goggles, head_y, frame_hex="334049", lens_hex="f5eb78"
        )

    elif name == "BoundWizard":
        skin = Ramp.from_hex("ef845a", "c45732", "ffa07a", "ffbc9e")
        hair_r = Ramp.from_hex("e2e2ee", "9696ad", "f5f5fc", "ffffff")
        purple = Ramp.from_hex("8224c2", "441068", "a848e8", "cf82ff")
        boot = Ramp.from_hex("3d1459", "1e082e", "5e2485", "803ab0")

        _, head_y = _build_seated_bound_base(
            rig, purple, purple, boot, skin, with_ropes=True
        )
        face = rig.add_part("Face", (0.0, float(head_y), 0.0))
        build_humanoid_head(face, head_y, skin, "4d3826", brow_hex="d2d2e0")
        hair = rig.add_part("Hair", (0.0, float(head_y), 0.0))
        build_hair_cap(
            hair, head_y, hair_r, style="short", bangs=False, keep_top_open=True
        )
        hat = rig.add_part("Hat", (0.0, float(head_y), 0.0))
        build_hat(
            hat, head_y, purple, kind="wizard", band_hex="441068", accent_hex="ffe042"
        )
        beard = rig.add_part("Beard", (0.0, float(head_y), 0.0))
        build_beard(beard, head_y, hair_r, style="long")

    elif name == "BoundMechanic":
        skin = Ramp.from_hex("ef845a", "c45732", "ffa07a", "ffbc9e")
        hair_r = Ramp.from_hex("e04a0c", "8a1c06", "ff7c18", "ffb238")
        shirt = Ramp.from_hex("d92232", "850e1c", "f54852", "ff7878")
        overalls = Ramp.from_hex("e0ab1c", "8c610a", "ffd142", "ffea80")
        boot = Ramp.from_hex("1e54c4", "0b2266", "3e82f5", "78b4ff")

        body, head_y = _build_seated_bound_base(
            rig, shirt, overalls, boot, skin, overalls=overalls, with_ropes=True
        )
        # Mechanic's signature silver wrench tucked behind her ropes (matching NPC_123.png!)
        steel = Ramp.from_hex("b4bcc4", "5a626b", "d4dce3", "f0f5fa")
        wrench = rig.add_part("Wrench", (0.0, 10.0, -5.0))
        wrench.tube(
            [
                (-4.0, 4.0, -6.5, 1.0),
                (1.5, 11.0, -7.2, 1.0),
                (6.5, 17.5, -7.8, 1.1),
            ],
            lambda x, y, z, t: steel.hi if t > 0.7 else steel.mid,
        )
        # Open C-jaw of the wrench head!
        wrench.ellipsoid(7.5, 19.2, -8.0, 2.5, 2.4, 1.2, steel.light)
        wrench.box(7, 10, 19, 21, -9, -7, steel.hi)
        wrench.delete(8, 20, -8)
        wrench.delete(9, 20, -8)

        face = rig.add_part("Face", (0.0, float(head_y), 0.0))
        build_humanoid_head(face, head_y, skin, "0684d4", brow_hex="a82a08")
        hair = rig.add_part("Hair", (0.0, float(head_y), 0.0))
        build_hair_cap(hair, head_y, hair_r, style="ponytail")

    elif name == "WebbedStylist":
        skin = Ramp.from_hex("f4a06f", "c97448", "ffb88e", "ffd0b2")
        hair_r = Ramp.from_hex("d92266", "780a36", "f54c8a", "ff80b0")
        bow = Ramp.from_hex("2882d4", "0e4075", "52aef7", "94d4ff")
        smock = Ramp.from_hex("2d1a52", "150a2b", "4b2e80", "6c49a8")
        web = Ramp.from_hex("d4dce6", "8c98a8", "eef2f7", "ffffff")

        # Sculpted plump pearlescent cobweb cocoon mound (y = 0..17) with organic layered silk folds
        cocoon = rig.add_part("Cocoon", (0.0, 8.0, 0.0))
        for y in range(18):
            u = y / 17.0
            rx = 10.6 - u * 4.2 + math.sin(u * math.pi) * 1.3
            rz_f = 9.8 - u * 3.8 + math.sin(u * math.pi) * 1.1
            rz_b = 8.6 - u * 3.2 + math.sin(u * math.pi) * 0.9
            cocoon.rounded_layer(
                y,
                rx,
                rz_b,
                rz_f,
                lambda x, yy, z, rx=rx: (
                    smock.mid
                    if (abs(x) <= 2 and yy >= 15 and z >= 4)
                    else web.dark
                    if yy == 0 or (abs(x) >= rx - 1.0 and yy <= 3)
                    else web.hi
                    if yy >= 11 and z >= 2
                    else web.light
                    if (yy // 2) % 2 == 0 and z >= 0
                    else web.mid
                ),
                power=2.0,
            )
        # Raised criss-crossing silk web bands draped gracefully across cocoon!
        for k in range(4):
            ang0 = -0.8 + k * 0.55
            cocoon.tube(
                [
                    (math.sin(ang0) * 10.2, 1.5, math.cos(ang0) * 9.5, 0.85),
                    (
                        math.sin(ang0 + 0.45) * 9.2,
                        8.5,
                        math.cos(ang0 + 0.45) * 8.8,
                        0.9,
                    ),
                    (
                        math.sin(ang0 + 0.9) * 6.8,
                        15.5,
                        math.cos(ang0 + 0.9) * 6.4,
                        0.75,
                    ),
                ],
                web.hi,
            )

        head_y = 17
        face = rig.add_part("Face", (0.0, float(head_y), 0.0))
        build_humanoid_head(face, head_y, skin, "0a705b", brow_hex="8c1444")
        hair = rig.add_part("Hair", (0.0, float(head_y), 0.0))
        build_hair_cap(
            hair, head_y, hair_r, style="wavy_long", bow_ramp=bow, extra_volume=True
        )

    elif name == "SleepingAngler":
        # Lying peacefully on his back along X-axis (feet at +X, head + wide straw hat at -X),
        # matching vanilla NPC_376.png with a shimmering translucent-blue sleep bubble!
        skin = Ramp.from_hex("eca182", "bf7356", "ffbc9e", "ffd4bf")
        hair_r = Ramp.from_hex("5c3c28", "301e12", "80573d", "a17355")
        hat_r = Ramp.from_hex("ab9c95", "5e524c", "c9bbb4", "e3d8d2")
        vest = Ramp.from_hex("4c5e48", "283325", "698064", "88a182")
        shirt = Ramp.from_hex("d9c4b0", "8f7b69", "ede0d4", "faf2eb")
        shorts = Ramp.from_hex("525e7d", "2c344a", "7080a6", "90a1c7")

        body = rig.add_part("Body", (0.0, 5.0, 0.0))
        # Wide floppy straw hat resting flat on ground under his head (x = -19..-4)
        for dy in (0, 1):
            body.rounded_layer(
                dy,
                8.2 - dy * 0.4,
                8.2 - dy * 0.4,
                8.2 - dy * 0.4,
                hat_r.dark if dy == 0 else hat_r.mid,
                cx=-13.0,
                cz=0.0,
                power=2.0,
            )
        # Sleeping head facing UP (+Y) at x = -14..-4, y = 2..11
        body.ellipsoid(
            -9.5,
            6.5,
            0.0,
            5.5,
            4.8,
            5.6,
            lambda x, y, z: (
                skin.light if y >= 10 else skin.dark if y <= 3 else skin.mid
            ),
            power=2.4,
        )
        # Hair framing crown of head (-X side) + tousled bangs peeking out
        body.ellipsoid(
            -14.2,
            6.8,
            0.0,
            3.0,
            4.8,
            5.6,
            lambda x, y, z: hair_r.light if y >= 9 else hair_r.mid,
            power=2.2,
        )
        for bz in (-3, -1, 1, 3):
            body.put(-12, 11, bz, hair_r.light)
        # Hat crown rim tucked neatly behind head
        body.ellipsoid(-17.5, 4.0, 0.0, 3.2, 3.5, 5.2, hat_r.mid, power=2.0)
        # Closed sleeping eyes & rosy cheeks on upward-facing face (y = 11)
        for s in (-1, 1):
            for ex in (-11, -10, -9):
                body.put(ex, 11, s * 2, "401f18")
            body.put(-8, 11, s * 3, "e87b64")
        # Cute little upward-pointing nose
        body.put(-9, 12, 0, skin.light)

        # Torso lying supine (x = -3 .. +10, y = 1..8)
        for x in range(-3, 11):
            for y in range(1, 9):
                for z in range(-5, 6):
                    if abs(z) == 5 and y in (1, 8):
                        continue
                    is_shirt = abs(z) <= 1 and y >= 7
                    c = (
                        shirt.light
                        if is_shirt
                        else vest.light
                        if y >= 7
                        else vest.dark
                        if y <= 2
                        else vest.mid
                    )
                    body.put(x, y, z, c)
        # Folded arms resting across his belly!
        for s in (-1, 1):
            body.tube(
                [
                    (-1.0, 5.0, s * 6.0, 1.8),
                    (3.0, 7.5, s * 4.5, 1.7),
                    (5.0, 9.2, s * 1.2, 1.5),
                ],
                lambda x, y, z, t: skin.light if t > 0.55 else shirt.mid,
            )
        # Legs in rolled blue-grey shorts + bare ankles & toes pointing UP at x = 11..21
        for s in (-1, 1):
            body.tube(
                [(10.5, 4.2, s * 2.8, 2.5), (16.0, 4.0, s * 2.8, 2.2)], shorts.mid
            )
            body.tube([(16.5, 3.8, s * 2.8, 1.8), (20.0, 3.8, s * 2.8, 1.6)], skin.mid)
            # Upright bare feet at x = 20..21, y = 2..7
            body.box(19, 21, 2, 7, int(s * 2.8) - 1, int(s * 2.8) + 1, skin.light)

        # Shimmering cartoon sleep bubble floating above his nose/mouth!
        bubble = rig.add_part("Bubble", (-7.0, 16.0, 0.0))
        bub = Ramp.from_hex("a8d8f8", "6ba4d4", "d6efff", "ffffff")
        bubble.ellipsoid(
            -7.0,
            15.8,
            0.0,
            2.9,
            2.9,
            2.9,
            lambda x, y, z: (
                bub.hi if x <= -8 and y >= 17 else bub.light if y >= 16 else bub.mid
            ),
            bright=True,
        )
        # Tiny bubble tether to mouth
        bubble.put(-8, 12, 0, bub.light, bright=True)

    elif name == "BartenderUnconscious":
        # Burly Tavernkeep lying face-down / cheek-on-arm unconscious (matching NPC_579.png!)
        skin = Ramp.from_hex("f4c097", "c48b62", "ffd4b2", "ffe6d2")
        beard_r = Ramp.from_hex("7d5a3c", "472e1c", "a37955", "c49872")
        vest = Ramp.from_hex("32469e", "1a255c", "4f68c7", "748ee6")
        apron = Ramp.from_hex("dce4eb", "8f9ea8", "eef3f7", "ffffff")
        pants = Ramp.from_hex("3e3630", "211c19", "5c5148", "7a6c60")
        boot = Ramp.from_hex("4f3626", "291b12", "704f3a", "916a50")

        body = rig.add_part("Body", (0.0, 5.0, 0.0))
        # Smooth bald head resting sideways on folded forearm (x = -14..-5, y = 2..10)
        body.ellipsoid(
            -10.5,
            5.8,
            0.0,
            5.2,
            4.8,
            5.2,
            lambda x, y, z: (
                skin.hi if y >= 9 and x <= -11 else skin.dark if y <= 2 else skin.mid
            ),
            power=2.3,
        )
        # Sideways closed eye, bushy eyebrow, nose & chestnut beard on +Z cheek side
        body.put(-9, 6, 5, "481e10")
        body.put(-10, 6, 5, "481e10")
        body.put(-11, 7, 5, beard_r.dark)
        body.ellipsoid(
            -7.5,
            4.2,
            3.4,
            3.1,
            2.9,
            3.0,
            lambda x, y, z: beard_r.light if y >= 5 else beard_r.mid,
        )
        # Bent pillow arm tucked under head with blue rolled sleeve cuff
        body.tube(
            [(-3.5, 4.2, 5.5, 2.2), (-10.8, 2.4, 5.0, 1.9), (-14.8, 2.0, 1.0, 1.8)],
            lambda x, y, z, t: (
                vest.mid if t < 0.28 else apron.hi if t < 0.36 else skin.mid
            ),
        )
        body.tube(
            [(-2.8, 4.5, -5.8, 2.2), (-8.2, 2.5, -7.5, 1.9), (-12.6, 1.8, -6.2, 1.7)],
            lambda x, y, z, t: (
                vest.mid if t < 0.28 else apron.hi if t < 0.36 else skin.mid
            ),
        )
        # Rounded burly torso lying prone (x = -4 .. +10, y = 1..9) in blue vest + white apron wrapped underneath
        body.ellipsoid(
            3.2,
            5.2,
            0.0,
            7.4,
            4.6,
            6.2,
            lambda x, y, z: (
                apron.light
                if y <= 3 or (x in (2, 3) and abs(z) >= 4)
                else vest.hi
                if y >= 9 and abs(z) <= 2
                else vest.light
                if y >= 7
                else vest.mid
            ),
            power=2.5,
        )
        # Sprawled legs & sturdy boots behind (x = 10..22)
        for s in (-1, 1):
            body.tube(
                [(10.0, 4.0, s * 2.9, 2.7), (17.2, 3.2, s * (3.1 + 0.5 * s), 2.3)],
                pants.mid,
            )
            body.box(
                18,
                22,
                0,
                5,
                int(s * 3.3) - 2,
                int(s * 3.3) + 2,
                lambda x, y, z: (
                    boot.dark if y == 0 else boot.light if y >= 4 else boot.mid
                ),
                cut_xz=1,
            )

    elif name == "GolferRescue":
        # Full high-craft Golfer standing alert, BOTH hands angled forward gripping golf club next to white golf ball!
        rig = build_active_npc("Golfer")
        rig.parts = [p for p in rig.parts if p.name not in ("GolfClub", "ArmL", "ArmR")]
        skin = Ramp.from_hex("7a4e42", "4d2b24", "99685b", "b58476")
        sleeve = Ramp.from_hex("4e565c", "282c30", "6e7780", "8c96a1")
        # Both arms angled forward cleanly gripping the top of the club shaft!
        for side, tag in [(-1, "L"), (1, "R")]:
            arm = rig.add_part(f"Arm{tag}", (side * 7.5, 23.5, 0.0))
            arm.tube(
                [
                    (side * 7.2, 23.5, 0.0, 2.1),
                    (side * 6.8, 19.0, 2.5, 1.9),
                    (side * 3.2, 15.0, 6.2, 1.7),
                ],
                lambda x, y, z, t: (
                    skin.light if t > 0.55 else "e8eaec" if t > 0.45 else sleeve.mid
                ),
            )
        club = rig.add_part("GolfClub", (0.0, 8.0, 6.0))
        shaft = Ramp.from_hex("9ca4a8", "4c5458", "ccd4d8", "eef4f6")
        grip = hex_to_rgb("242628")
        club.tube(
            [
                (1.5, 16.5, 6.8, 0.7),
                (-0.5, 11.5, 9.2, 0.65),
                (-3.0, 6.0, 11.5, 0.65),
                (-5.5, 1.5, 13.5, 0.7),
            ],
            lambda x, y, z, t: (
                grip if t < 0.28 else shaft.light if t < 0.88 else shaft.hi
            ),
        )
        # Clubhead resting cleanly on turf (y = 0..2)
        club.box(-8, -4, 0, 2, 13, 15, shaft.hi)
        # Crisp white golf ball sitting on the turf right in front of the clubhead!
        club.ellipsoid(-1.5, 1.4, 14.2, 1.4, 1.4, 1.4, "ffffff", bright=True)
        rig.name = "GolferRescue"
        return rig

    else:
        raise ValueError(f"Unknown bound Town NPC: {name}")

    return rig


ACTIVE_NPCS = [
    "Guide",
    "Merchant",
    "Nurse",
    "ArmsDealer",
    "Dryad",
    "Demolitionist",
    "GoblinTinkerer",
    "Clothier",
    "DyeTrader",
    "Wizard",
    "Mechanic",
    "Steampunker",
    "BestiaryGirl",
    "Golfer",
    "Cyborg",
    "PartyGirl",
    "WitchDoctor",
    "Pirate",
    "Stylist",
    "Truffle",
    "Painter",
    "Princess",
    "SantaClaus",
    "SkeletonMerchant",
    "Angler",
    "TaxCollector",
    "TravellingMerchant",
    "OldMan",
    "Tavernkeep",
]

BOUND_NPCS = [
    "BoundGoblin",
    "BoundWizard",
    "BoundMechanic",
    "WebbedStylist",
    "SleepingAngler",
    "BartenderUnconscious",
    "GolferRescue",
]

ALL_NPCS = ACTIVE_NPCS + BOUND_NPCS

VANILLA_SPRITES = {
    "Guide": ("TownNPCs/Guide_Default.png", 26),
    "Merchant": ("TownNPCs/Merchant_Default.png", 25),
    "Nurse": ("TownNPCs/Nurse_Default.png", 23),
    "ArmsDealer": ("TownNPCs/ArmsDealer_Default.png", 25),
    "Dryad": ("TownNPCs/Dryad_Default.png", 21),
    "Demolitionist": ("TownNPCs/Demolitionist_Default.png", 25),
    "GoblinTinkerer": ("TownNPCs/GoblinTinkerer_Default.png", 25),
    "Clothier": ("TownNPCs/Clothier_Default.png", 23),
    "DyeTrader": ("TownNPCs/DyeTrader_Default.png", 25),
    "Wizard": ("TownNPCs/Wizard_Default.png", 23),
    "Mechanic": ("TownNPCs/Mechanic_Default.png", 23),
    "Steampunker": ("TownNPCs/Steampunker_Default.png", 23),
    "BestiaryGirl": ("TownNPCs/BestiaryGirl_Default.png", 23),
    "Golfer": ("TownNPCs/Golfer_Default.png", 25),
    "Cyborg": ("TownNPCs/Cyborg_Default.png", 26),
    "PartyGirl": ("TownNPCs/PartyGirl_Default.png", 23),
    "WitchDoctor": ("TownNPCs/WitchDoctor_Default.png", 26),
    "Pirate": ("TownNPCs/Pirate_Default.png", 26),
    "Stylist": ("TownNPCs/Stylist_Default.png", 23),
    "Truffle": ("TownNPCs/Truffle_Default.png", 23),
    "Painter": ("TownNPCs/Painter_Default.png", 25),
    "Princess": ("TownNPCs/Princess_Default.png", 23),
    "SantaClaus": ("TownNPCs/Santa_Default.png", 25),
    "SkeletonMerchant": ("TownNPCs/SkeletonMerchant_Default.png", 26),
    "Angler": ("TownNPCs/Angler_Default.png", 23),
    "TaxCollector": ("TownNPCs/TaxCollector_Default.png", 25),
    "TravellingMerchant": ("TownNPCs/TravelingMerchant_Default.png", 26),
    "OldMan": ("TownNPCs/OldMan_Default.png", 21),
    "Tavernkeep": ("TownNPCs/Tavernkeep_Default.png", 25),
    "BoundGoblin": ("NPC_105.png", 1),
    "BoundWizard": ("NPC_106.png", 1),
    "BoundMechanic": ("NPC_123.png", 1),
    "WebbedStylist": ("NPC_354.png", 1),
    "SleepingAngler": ("NPC_376.png", 2),
    "BartenderUnconscious": ("NPC_579.png", 1),
    "GolferRescue": ("NPC_589.png", 12),
}


def build_one(name: str, out_dir: Path, *, save_blend: bool = True) -> None:
    rig = build_bound_npc(name) if name in BOUND_NPCS else build_active_npc(name)
    rig.export_blender(out_dir, voxel_size=VOXEL, save_blend=save_blend)
    print(
        f"Exported Town NPC v2: {name} ({sum(len(p.cells) for p in rig.parts)} voxels)",
        flush=True,
    )


def render_previews(names: list[str], out_dir: Path) -> None:
    """Render high-res 4-angle turntable cards + hero lineup + Old-vs-New comparison sheets in Godot offscreen."""
    from PIL import Image, ImageDraw

    out_dir.mkdir(parents=True, exist_ok=True)
    (out_dir / "project.godot").write_text(
        'config_version=5\n[application]\nconfig/name="town-npcs-v2"\n'
    )
    (out_dir / "manifest.json").write_text(json.dumps(names, indent=2))

    # Map existing old GLBs for direct Old-vs-New comparison!
    old_dirs = [
        ROOT / ".godot/town-study",
        ROOT / ".godot/town-npcs-study",
        ROOT / ".godot/town-npcs-batch2",
        ROOT / ".godot/town-npcs-batch3",
        ROOT / ".godot/batch-a-study",
    ]
    old_map: dict[str, str] = {}
    for n in names:
        for d in old_dirs:
            cand = d / f"{n}.glb"
            if cand.exists():
                old_map[n] = str(cand)
                break
    (out_dir / "old_map.json").write_text(json.dumps(old_map, indent=2))

    (out_dir / "render_v2.gd").write_text("""extends SceneTree

func _initialize():
\tdraw.call_deferred()

func _meshes(n):
\tvar out := []
\tif n is MeshInstance3D:
\t\tout.append(n)
\tfor c in n.get_children():
\t\tout.append_array(_meshes(c))
\treturn out

func _prep_mats(root_node: Node):
\tfor node in _meshes(root_node):
\t\tfor s in node.mesh.get_surface_count():
\t\t\tvar mat = node.mesh.surface_get_material(s)
\t\t\tif mat is BaseMaterial3D:
\t\t\t\tmat.specular_mode = BaseMaterial3D.SPECULAR_DISABLED

func _load_glb(path: String) -> Node3D:
\tvar doc := GLTFDocument.new()
\tvar state := GLTFState.new()
\tif doc.append_from_file(path, state) != OK:
\t\treturn null
\tvar m := doc.generate_scene(state)
\tif m != null:
\t\t_prep_mats(m)
\treturn m

func draw():
\troot.borderless = true
\troot.size = Vector2i(360, 360)
\tawait process_frame
\tawait process_frame

\tvar names: Array = JSON.parse_string(FileAccess.get_file_as_string("res://manifest.json"))
\tvar old_map: Dictionary = JSON.parse_string(FileAccess.get_file_as_string("res://old_map.json"))

\tvar cam := Camera3D.new()
\tcam.projection = Camera3D.PROJECTION_ORTHOGONAL
\tcam.size = 2.85
\troot.add_child(cam)
\tcam.look_at_from_position(Vector3(0.0, 1.15, 8.0), Vector3(0.0, 1.02, 0.0), Vector3.UP)

\tvar env := Environment.new()
\tenv.background_mode = Environment.BG_COLOR
\tenv.background_color = Color("243248")
\tenv.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
\tenv.ambient_light_color = Color.WHITE
\tenv.ambient_light_energy = 0.56
\tcam.environment = env

\tvar key := DirectionalLight3D.new()
\tkey.light_energy = 0.78
\tkey.rotation_degrees = Vector3(-34, -32, 0)
\troot.add_child(key)

\tvar rim := DirectionalLight3D.new()
\trim.light_energy = 0.28
\trim.light_color = Color("b8d4ff")
\trim.rotation_degrees = Vector3(-18, 145, 0)
\troot.add_child(rim)

\tvar stage := Node3D.new()
\troot.add_child(stage)

\tDirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path("res://shots"))

\tfor n in names:
\t\tvar is_prone: bool = (n == "SleepingAngler" or n == "BartenderUnconscious")
\t\tvar is_seated: bool = (n == "BoundGoblin" or n == "BoundWizard" or n == "BoundMechanic" or n == "WebbedStylist")
\t\tif is_prone:
\t\t\tcam.size = 2.35
\t\t\tcam.position = Vector3(0.0, 1.25, 7.5)
\t\t\tcam.look_at(Vector3(0.0, 0.35, 0.0), Vector3.UP)
\t\telif is_seated:
\t\t\tcam.size = 2.45
\t\t\tcam.position = Vector3(0.0, 1.05, 8.0)
\t\t\tcam.look_at(Vector3(0.0, 0.72, 0.0), Vector3.UP)
\t\telse:
\t\t\tcam.size = 2.85
\t\t\tcam.position = Vector3(0.0, 1.25, 8.0)
\t\t\tcam.look_at(Vector3(0.0, 1.05, 0.0), Vector3.UP)

\t\tvar m := _load_glb(ProjectSettings.globalize_path("res://%s.glb" % n))
\t\tif m == null:
\t\t\tpush_error("Missing " + n)
\t\t\tquit(1)
\t\t\treturn
\t\tstage.add_child(m)
\t\tfor shot in [["front", 0.0], ["iso", 32.0], ["side", 90.0], ["back", 180.0]]:
\t\t\tstage.rotation_degrees = Vector3(0.0, shot[1], 0.0)
\t\t\tawait process_frame
\t\t\tawait RenderingServer.frame_post_draw
\t\t\troot.get_texture().get_image().save_png("res://shots/%s_%s.png" % [n, shot[0]])
\t\tm.queue_free()
\t\tawait process_frame

\t\tif old_map.has(n):
\t\t\tvar om := _load_glb(old_map[n])
\t\t\tif om != null:
\t\t\t\tstage.add_child(om)
\t\t\t\tstage.rotation_degrees = Vector3(0.0, 32.0, 0.0)
\t\t\t\tawait process_frame
\t\t\t\tawait RenderingServer.frame_post_draw
\t\t\t\troot.get_texture().get_image().save_png("res://shots/%s_old.png" % n)
\t\t\t\tom.queue_free()
\t\t\t\tawait process_frame

\tquit(0)
""")

    env = dict(os.environ, T3_CAPTURE_SIZE="360x360")
    subprocess.run(
        [
            "python3",
            str(ROOT / "scripts/godot_offscreen.py"),
            "--timeout",
            "120",
            str(ROOT / "specified_godot/bin/godot.linuxbsd.editor.x86_64.mono"),
            "--path",
            str(out_dir),
            "--script",
            "render_v2.gd",
        ],
        env=env,
        check=True,
    )

    # Assemble crisp hero lineup (all 36 in 4 rows of 9) + Old-vs-New multi-angle comparison sheets!
    shots = out_dir / "shots"
    img_root = ROOT / "vanilla-resource/Images"

    def load_vanilla_thumb(n: str, size: int = 240) -> Image.Image:
        card = Image.new("RGBA", (size, size), (36, 50, 72, 255))
        rel, frames = VANILLA_SPRITES[n]
        p = img_root / rel
        if p.exists():
            im = Image.open(p).convert("RGBA")
            f0 = im.crop((0, 0, im.width, im.height // frames))
            bbox = f0.getbbox()
            if bbox:
                f0 = f0.crop(bbox)
            sc = max(
                1,
                min(
                    (size - 32) // max(1, f0.width), (size - 32) // max(1, f0.height), 5
                ),
            )
            s = f0.resize((f0.width * sc, f0.height * sc), Image.NEAREST)
            card.alpha_composite(s, ((size - s.width) // 2, (size - s.height) // 2))
        return card

    # 1. Hero 36-NPC Party Grid (9 cols x 4 rows)
    cols = 9
    rows = math.ceil(len(names) / cols)
    tile = 240
    party = Image.new("RGBA", (cols * tile, rows * (tile + 28)), (28, 38, 56, 255))
    draw = ImageDraw.Draw(party)
    for idx, n in enumerate(names):
        r, c = divmod(idx, cols)
        x0, y0 = c * tile, r * (tile + 28)
        im = Image.open(shots / f"{n}_iso.png").resize(
            (tile - 6, tile - 6), Image.LANCZOS
        )
        party.paste(im, (x0 + 3, y0 + 3))
        draw.rectangle(
            (x0 + 3, y0 + 3, x0 + tile - 4, y0 + tile - 4), outline=(72, 92, 126, 255)
        )
        draw.text((x0 + 8, y0 + tile + 4), n, fill=(235, 242, 252, 255))
    party.save(out_dir / "party_all_36.png")

    # 2. Multi-angle Old-vs-New comparison sheets (6 NPCs per sheet, columns: Vanilla | Old 3D | New Front | New 3/4 | New Side | New Back)
    headers = [
        "Vanilla 2D",
        "Old 3D (3/4)",
        "New 3D Front",
        "New 3D 3/4",
        "New 3D Side",
        "New 3D Back",
    ]
    cell = 220
    label_w = 170
    header_h = 34
    per_sheet = 6
    sheet_files: list[str] = []
    for si in range(0, len(names), per_sheet):
        chunk = names[si : si + per_sheet]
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
            van = load_vanilla_thumb(n, cell - 6)
            sheet.paste(van, (label_w + 3, y0 + 3))
            old_p = shots / f"{n}_old.png"
            if old_p.exists():
                sheet.paste(
                    Image.open(old_p).resize((cell - 6, cell - 6), Image.LANCZOS),
                    (label_w + cell + 3, y0 + 3),
                )
            for ki, key in enumerate(["front", "iso", "side", "back"]):
                im = Image.open(shots / f"{n}_{key}.png").resize(
                    (cell - 6, cell - 6), Image.LANCZOS
                )
                sheet.paste(im, (label_w + (2 + ki) * cell + 3, y0 + 3))
        fname = f"compare_part{si // per_sheet + 1}.png"
        sheet.save(out_dir / fname)
        sheet_files.append(fname)

    # 3. Interactive review.html
    imgs_html = "\n".join(
        f'<h2>Sheet {i + 1}</h2><img src="{fn}" style="max-width:100%;border:1px solid #456;">'
        for i, fn in enumerate(sheet_files)
    )
    (out_dir / "review.html").write_text(
        f"""<!doctype html><html><head><meta charset="utf-8"><title>Town NPCs v2 Visual Review (36 NPCs)</title>
<style>body{{background:#182232;color:#e6eef8;font-family:sans-serif;padding:20px}}img{{display:block;margin:12px 0}}</style>
</head><body>
<h1>Town NPCs v2 — All 36 Upgraded Models (0.041m High-Craft Voxel Rig)</h1>
<h2>Hero Lineup (All 36 NPCs)</h2>
<img src="party_all_36.png" style="max-width:100%;border:1px solid #456;">
{imgs_html}
</body></html>"""
    )
    print(
        f"Rendered party_all_36.png + {len(sheet_files)} comparison sheets + review.html in {out_dir}",
        flush=True,
    )


def main() -> None:
    argv = sys.argv[1:]
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]

    names = list(ALL_NPCS)
    if "--only" in argv:
        idx = argv.index("--only")
        names = [x.strip() for x in argv[idx + 1].split(",") if x.strip()]

    out_dir = OUT
    if "--out" in argv:
        out_dir = Path(argv[argv.index("--out") + 1])

    out_dir.mkdir(parents=True, exist_ok=True)
    if "--render-only" in argv:
        render_previews(names, out_dir)
        return

    save_blend = "--no-blend" not in argv
    for n in names:
        build_one(n, out_dir, save_blend=save_blend)
    (out_dir / "manifest.json").write_text(json.dumps(names, indent=2))
    print(f"Built {len(names)} Town NPC v2 models into {out_dir}", flush=True)


if __name__ == "__main__":
    main()
