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
for item in 2 3 8 9 11 12 13 14 19 20 21 22 23 24 25 28 29 32 33 34 35 36 40 48 49 53 54 75 94 110 169 176 364 365 366 381 382 391 524 593 664 727 728 729 776 777 778 1104 1105 1106 1184 1188 1191 1195 1198 1202 1221 2757 2758 2759 2760 2761 2762 3271 3381 3382 3383 3506 3507 3509; do
    copy_asset "Images/Item_$item.png" "images/Item_$item.png"
done
for sprite in NPC_1 NPC_2 NPC_82 NPC_396 NPC_397 NPC_398 NPC_400 Sun Moon_0; do
    copy_asset "Images/$sprite.png" "images/$sprite.png"
done
for sound in Dig_{0,1,2} Tink_{0,1,2} Grass Grab Menu_Open Menu_Close Menu_Tick Item_1 Player_Hit_0 NPC_Hit_1; do
    copy_asset "Sounds/$sound.wav" "sounds/$sound.wav"
done
