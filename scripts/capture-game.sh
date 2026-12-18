#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
base="$PWD/.godot/continuation"
mkdir -p "$base"
output="${1:?pass output name}"
test="${2:-tests/menu_flow_smoke.gd}"
resolution="${3:-1536x900}"
userroot=$(mktemp -d -p "$base" godot-test-XXXXXX)
trap 'rm -rf -- "$userroot"' EXIT
export SCREENSHOT_DIR="$base/$output" XDG_DATA_HOME="$userroot" DOTNET_PROCESSOR_COUNT=4
data="$userroot/godot/app_userdata/Terraria3D"
mkdir -p "$SCREENSHOT_DIR" "$data/Worlds"
printf '[video]\nresolution_x=%d\nresolution_y=%d\n[general]\nlanguage="%s"\n' "${resolution%x*}" "${resolution#*x}" "${T3_LANG:-zh-Hans}" > "$data/settings.cfg"
if [[ $test != *menu_flow* ]]; then
printf '{"WorldName":"Test","Seed":2111255746}\n' > "$data/Worlds/Test.wld"
fi
python scripts/godot_offscreen.py --timeout 70 --data-home "$userroot" "$PWD/specified_godot/bin/godot.linuxbsd.editor.x86_64.mono" --resolution "$resolution" --max-fps 60 --disable-vsync --language "${T3_LANG:-zh-Hans}" --script "$test" >"$SCREENSHOT_DIR/capture.log" 2>&1 || { tail -22 "$SCREENSHOT_DIR/capture.log"; exit 1; }
grep -E '^(Godot isolated display|WARNING|ERROR|SHADER ERROR|SCRIPT ERROR)|passed' "$SCREENSHOT_DIR/capture.log" |head -11 || :
ls "$SCREENSHOT_DIR" |head -12
