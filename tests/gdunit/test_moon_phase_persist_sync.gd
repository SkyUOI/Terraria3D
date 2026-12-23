extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const STATE_PATH := "user://Worlds/Test/world_state.json"

# Regression for WORLD-MOON-PHASE-PERSIST-SYNC-SKELETON-STOCK:
# - DayCycle.MoonPhase persists in world_state.json and reloads with the world.
# - Host ClientWorldSnapshot carries/applies moonPhase (vanilla lunar cycle sync).
# - Missing MoonPhase in legacy saves defaults to phase 0.

func _state_abs_path() -> String:
	return ProjectSettings.globalize_path(STATE_PATH)

func _boot_world(clean_state: bool) -> Array:
	if clean_state:
		var state_path := _state_abs_path()
		if FileAccess.file_exists(state_path):
			DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.velocity = Vector3.ZERO
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func test_moon_phase_persists_in_world_state_and_reloads() -> void:
	var holder: Array = await _boot_world(true)
	var world: Node = holder[0]
	world.DayCycleNode.SetMoonPhase(5)
	assert_int(int(world.DayCycleNode.MoonPhase)).is_equal(5)
	world.SaveAllState()

	var state_path := _state_abs_path()
	assert_bool(FileAccess.file_exists(state_path)).override_failure_message(
		"world_state.json was not written").is_true()
	var parsed = JSON.parse_string(FileAccess.get_file_as_string(state_path))
	assert_object(parsed).is_not_null()
	assert_int(int(parsed.get("MoonPhase", -1))).override_failure_message(
		"world_state.json missing MoonPhase=5").is_equal(5)

	await Helper.dispose_world(self, world)

	# Reboot without cleaning state: Main.Persistence.Load must restore MoonPhase.
	holder = await _boot_world(false)
	world = holder[0]
	assert_int(int(world.DayCycleNode.MoonPhase)).override_failure_message(
		"DayCycle.MoonPhase not restored on world load").is_equal(5)
	await Helper.dispose_world(self, world)

	# Legacy save without MoonPhase field defaults to new moon (0).
	var legacy := FileAccess.open(state_path, FileAccess.WRITE)
	assert_object(legacy).is_not_null()
	if legacy != null:
		legacy.store_string("{\"IsHardmode\":false}")
		legacy.close()
	holder = await _boot_world(false)
	world = holder[0]
	assert_int(int(world.DayCycleNode.MoonPhase)).override_failure_message(
		"Legacy world_state without MoonPhase must default to 0").is_equal(0)
	await Helper.dispose_world(self, world)

	# Clean up isolated test save.
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)

func test_network_world_snapshot_applies_moon_phase() -> void:
	var holder: Array = await _boot_world(true)
	var world: Node = holder[0]
	var net = world.Network
	var cycle = world.DayCycleNode
	assert_bool(bool(net.IsHosting)).is_false()
	var before := int(net.WorldSnapshotPacketsReceived)

	net.ClientWorldSnapshot(
		1200.0, true, false, false, false, 0, "", 0, "", 0, 0, 0,
		0, 0, 0, 0, false, 0.0, false, PackedByteArray(), false, true, 0, 6)
	assert_int(int(cycle.MoonPhase)).override_failure_message(
		"ClientWorldSnapshot did not apply moonPhase 6").is_equal(6)
	assert_bool(absf(float(cycle.Minutes) - 1200.0) < 0.01).is_true()
	assert_bool(bool(world.WorldEvents.IsPartyActive)).is_true()
	assert_int(int(net.WorldSnapshotPacketsReceived)).is_equal(before + 1)

	net.ClientWorldSnapshot(
		600.0, true, false, false, false, 0, "", 0, "", 0, 0, 0,
		0, 0, 0, 0, false, 0.0, false, PackedByteArray(), false, false, 0, 2)
	assert_int(int(cycle.MoonPhase)).override_failure_message(
		"Second ClientWorldSnapshot did not apply moonPhase 2").is_equal(2)
	assert_bool(absf(float(cycle.Minutes) - 600.0) < 0.01).is_true()
	assert_bool(bool(world.WorldEvents.IsPartyActive)).is_false()
	assert_int(int(net.WorldSnapshotPacketsReceived)).is_equal(before + 2)

	await Helper.dispose_world(self, world)
	var state_path := _state_abs_path()
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
