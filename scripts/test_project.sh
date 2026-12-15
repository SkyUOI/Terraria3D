#!/usr/bin/env bash
# Run integration tests on Linux using a disposable Godot data directory.
set -euo pipefail
cd "$(dirname "$0")/.."
engine=${GODOT_BIN:-"$PWD/specified_godot/bin/godot.linuxbsd.editor.x86_64.mono"}
if [[ ! -x "$engine" ]]; then
    echo "Build the project editor with python specified_godot.py setup first." >&2
    exit 1
fi
temp_dir=$(mktemp -d)
trap 'rm -rf -- "$temp_dir"' EXIT
export XDG_DATA_HOME="$temp_dir"
python -m unittest discover -s tests -p 'test_engine_manager.py'
dotnet build --nologo
run_check() {
    local test=$1 log="$temp_dir/$1.log"
    local -a args=(--headless --max-fps 60 --script "tests/$test.gd")
    if ! timeout 60 "$engine" "${args[@]}" >"$log" 2>&1 ||
        grep -Eq '^(ERROR|SCRIPT ERROR|SHADER ERROR):' "$log"; then
        cat "$log" >&2
        return 1
    fi
    cat "$log"
}
run_check engine_smoke
run_check day_cycle_smoke
run_check voxel_world_smoke
run_check menu_flow_smoke
run_check mining_placing_smoke
run_check boss_summon_smoke
run_check progression_smoke
run_check world_systems_smoke
run_check endgame_and_magic_smoke
run_check hud_layout_smoke
run_check frameworks_smoke
