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
mkdir -p "$temp_dir/godot/app_userdata/Terraria3D/Worlds"
printf '{"WorldName":"Test","Seed":2111255746}\n' > "$temp_dir/godot/app_userdata/Terraria3D/Worlds/Test.wld"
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
run_check mod_content_smoke
run_check i18n_smoke
run_check day_cycle_smoke
run_check voxel_world_smoke
run_check menu_flow_smoke
run_check font_smoke
run_check theme_smoke
run_check item_visual_smoke
run_check multiplayer_ui_smoke
run_check mining_placing_smoke
run_check boss_summon_smoke
run_check com_boss_smoke
run_check moon_lord_smoke
run_check progression_smoke
run_check world_systems_smoke
run_persistence_check() {
    local pdir="$temp_dir/persistence" log1="$temp_dir/persist_save.log" log2="$temp_dir/persist_verify.log"
    mkdir -p "$pdir"
    XDG_DATA_HOME="$pdir" PERSIST_PHASE=1 timeout 45 "$engine" --headless --max-fps 60 --script tests/persistence_smoke.gd >"$log1" 2>&1 || { cat "$log1" >&2; return 1; }
    if grep -Eq '^(ERROR|SCRIPT ERROR|SHADER ERROR):' "$log1" || ! grep -q 'PERSIST_SAVE_OK' "$log1"; then
        cat "$log1" >&2
        return 1
    fi
    XDG_DATA_HOME="$pdir" PERSIST_PHASE=2 timeout 45 "$engine" --headless --max-fps 60 --script tests/persistence_smoke.gd >"$log2" 2>&1 || { cat "$log2" >&2; return 1; }
    if grep -Eq '^(ERROR|SCRIPT ERROR|SHADER ERROR):' "$log2" || ! grep -q 'PERSIST_VERIFY_OK' "$log2"; then
        cat "$log2" >&2
        return 1
    fi
    cat "$log2"
}
run_persistence_check
run_check endgame_and_magic_smoke
run_check hud_layout_smoke
run_check reforge_smoke
run_check npc_town_smoke
run_check wall_smoke
run_check hammer_shapes_smoke
run_check platform_plants_smoke
run_check lighting_smoke
run_check world_plan_smoke
run_check altar_smash_smoke
run_check lunar_armor_smoke
run_check fluid_flow_smoke
run_check weather_event_smoke
run_check frameworks_smoke
run_multiplayer_check() {
    local mp_dir="$temp_dir/multiplayer"
    mkdir -p "$mp_dir/host" "$mp_dir/client"
    local host_log="$mp_dir/host.log" client_log="$mp_dir/client.log"
    XDG_DATA_HOME="$mp_dir/host" timeout 40 "$engine" --headless --max-fps 60 --script tests/multiplayer_host.gd >"$host_log" 2>&1 &
    local host_pid=$!
    for _ in $(seq 1 200); do
        grep -q 'MP_HOST_READY' "$host_log" && break
        kill -0 "$host_pid" 2>/dev/null || break
        sleep 0.1
    done
    if ! grep -q 'MP_HOST_READY' "$host_log"; then
        cat "$host_log" >&2
        kill "$host_pid" 2>/dev/null || true
        wait "$host_pid" 2>/dev/null || true
        return 1
    fi
    XDG_DATA_HOME="$mp_dir/client" timeout 40 "$engine" --headless --max-fps 60 --script tests/multiplayer_client.gd >"$client_log" 2>&1 &
    local client_pid=$!
    local host_rc=0 client_rc=0
    wait "$host_pid" || host_rc=$?
    wait "$client_pid" || client_rc=$?
    if [[ $host_rc -ne 0 || $client_rc -ne 0 ]] ||
        grep -Eq '^(ERROR|SCRIPT ERROR|SHADER ERROR):' "$host_log" "$client_log" ||
        ! grep -q 'MP_HOST_OK' "$host_log" || ! grep -q 'MP_CLIENT_OK' "$client_log"; then
        cat "$host_log" "$client_log" >&2
        return 1
    fi
    grep -E 'Multiplayer|MP_HOST_OK|MP_CLIENT_OK' "$host_log" "$client_log"
}
run_multiplayer_check
