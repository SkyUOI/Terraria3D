#!/usr/bin/env bash
# Copy only the local artwork and sounds used by the game. No network access.
set -euo pipefail
source_dir=${1:?Provide the unpacked directory containing Images and Sounds}
target="$(dirname "$0")/../resources"
mkdir -p "$target/images" "$target/sounds"
copy_asset() {
    local src="$1"
    local dst="$2"
    if [[ -f "$source_dir/$src" ]]; then
        mkdir -p "$(dirname "$target/$dst")"
        cp -u -- "$source_dir/$src" "$target/$dst"
    else
        printf 'Missing optional asset: %s\n' "$src" >&2
    fi
}
for tile in 0 1 2 3 4 5 6 7 8 9 16 17 18 30 53 59 107 108 111 147 161 191 192 221 222 223 396; do
    copy_asset "Images/Tiles_$tile.png" "images/Tiles_$tile.png"
done
for item in 2 3 8 9 11 12 13 14 19 20 21 22 23 24 25 28 29 32 33 34 35 36 40 48 49 53 54 75 94 97 110 169 176 364 365 366 381 382 391 524 593 664 727 728 729 776 777 778 1104 1105 1106 1184 1188 1191 1195 1198 1202 1221 2757 2758 2759 2760 2761 2762 3271 3381 3382 3383 3453 3454 3455 3506 3507 3509 3930 2673 3367 2609 2588 2589 3330 4936 4808 2624 2622 2621 2623 5478 3291 5526 666 667 668 665 3287 1554 1555 1556 1586 1587 1588 1557 1558 1559 1585 1560 1561 1562 1584 1563 1564 1565 3582 1566 1567 1568 1580 1581 1582 1583 3226 3227 3228 3288 3583 3578 3579 3580 3581 3585 3586 3587 3588 3024 3589 3590 3591 3592 3599 3368 3921 3922 3923 3924 3925 3926 3927 3928 3929 4732 4733 4734 4730 4747 4748 4749 4746 4751 4752 4753 4750 4755 4756 4757 4754 5583 5584 5585 5586 5587 5683 5684 5685 5686 6137 6138 6139 6140 6141 4715 4778 4782 4783 4784 4811 4823 4914 4923 4949 4952 4953 4961 4989 5005 5075 4758 4950 4957 4958 4959 4960 4980 4981 4982 4983 4984 4986 4987 4988 3817 3827 3828 3858 3859 3860 3863 3866 3870 3883 4817 4948 5090 5095 5098 5100 5101 5108 5109 5110 5111 5113 5117 5118 5119 5120 5385; do
    copy_asset "Images/Item_$item.png" "images/Item_$item.png"
done
for sprite in NPC_1 NPC_2 NPC_82 NPC_401 NPC_396 NPC_397 NPC_398 NPC_400 NPC_402 NPC_403 NPC_404 NPC_406 NPC_407 NPC_408 NPC_409 NPC_410 NPC_411 NPC_412 NPC_413 NPC_414 NPC_415 NPC_416 NPC_417 NPC_418 NPC_421 NPC_423 NPC_424 NPC_426 NPC_427 NPC_428 NPC_429 NPC_518 Projectile_452 Projectile_454 Projectile_456 Projectile_462 Projectile_623 Projectile_601 Projectile_602 Projectile_603 Projectile_641 Projectile_643 Projectile_644 Projectile_645 Projectile_714 Extra_59 Sun Moon_0 NPC_370 NPC_Head_Boss_4 NPC_371 Projectile_385 Projectile_386 Projectile_407 Projectile_409 Projectile_410 Projectile_554 Projectile_1058 Projectile_455 Extra_21 Extra_22 NPC_636 NPC_661 NPC_Head_Boss_37 Projectile_856 Projectile_872 Projectile_873 Projectile_874 Projectile_919 Projectile_923 Projectile_927 Projectile_931 Projectile_932 Projectile_946 NPC_657 NPC_658 NPC_659 NPC_660 NPC_Head_Boss_38 Extra_185 Extra_186 Projectile_864 Projectile_920 Projectile_921 Projectile_926 Projectile_936 Projectile_937 NPC_668 NPC_Head_Boss_39 Extra_245 Projectile_961 Projectile_962 Projectile_964 Projectile_965 Projectile_966 Projectile_967 Projectile_968 Projectile_969 NPC_551 NPC_560 NPC_Head_Boss_34 Extra_81 Extra_82 Projectile_684 Projectile_686 Projectile_687 Projectile_710 Projectile_711; do
    copy_asset "Images/$sprite.png" "images/$sprite.png"
done
# Approximate Terraria's runtime QueenSlime gel shader palette in the copied sheet.
python3 "$(dirname "$0")/bake_queen_slime.py" "$target/images/NPC_657.png"
for buff in 32 47 145 173 174 175 176 177 178 179 180 181 187; do
    copy_asset "Images/Buff_$buff.png" "images/Buff_$buff.png"
done
for sound in Dig_{0,1,2} Tink_{0,1,2} Grass Grab Menu_Open Menu_Close Menu_Tick Item_1 Player_Hit_0 NPC_Hit_1; do
    copy_asset "Sounds/$sound.wav" "sounds/$sound.wav"
done
for id in 666 667 668 665 3287 1554 1555 1556 1586 1587 1588 1557 1558 1559 1585 1560 1561 1562 1584 1563 1564 1565 3582 1566 1567 1568 1580 1581 1582 1583 3226 3227 3228 3288 3583 3578 3579 3580 3581 3585 3586 3587 3588 3024 3589 3590 3591 3592 3599 3368 3921 3922 3923 3924 3925 3926 3927 3928 3929 4732 4733 4734 4730 4747 4748 4749 4746 4751 4752 4753 4750 4755 4756 4757 4754 5583 5584 5585 5586 5587 5683 5684 5685 5686 6137 6138 6139 6140 6141; do
    copy_asset "Images/Item_$id.png" "images/Item_$id.png"
done
for slot in 45 106 107 108 109 110 111 181 191 192 193 214 215 235 238 239 240 261 275 280 284 291 292; do
    copy_asset "Images/Armor_Head_$slot.png" "images/Armor_Head_$slot.png"
done
for slot in 26 68 69 70 71 72 73 74 183 192 193 194 208 209 222 225 226 227 230 250 259 261; do
    copy_asset "Images/Armor/Armor_$slot.png" "images/Armor/Armor_$slot.png"
done
for slot in 25 57 58 59 60 61 62 63 132 133 134 158 159 203 208 209 210 213 237 251 253; do
    copy_asset "Images/Armor_Legs_$slot.png" "images/Armor_Legs_$slot.png"
done
