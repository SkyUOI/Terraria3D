extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const WLD_PATH := "user://Worlds/Test.wld"
const STATE_PATH := "user://Worlds/Test/world_state.json"

# Regression for EVENT-WEATHER-ICEGOLEM-SURFACE-RAIN-GATE:
# Vanilla NPC.SpawnNPC surface branch (NPC.cs:3039) spawns IceGolem (NPC 243) only when
# ZoneSnow && Main.hardMode && raining && !AnyNPCs(243) && RollLuck(20) == 0.
# Ice Golem therefore belongs in the snow surface Hardmode pools, not the cavern pools,
# is gated to Hardmode rain, and is capped at one active instance.

func _write_world() -> void:
	var wld_path := ProjectSettings.globalize_path(WLD_PATH)
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var f := FileAccess.open(wld_path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": "Test",
		"Seed": 2026,
		"WorldSize": "Medium",
		"Difficulty": "Classic",
		"WorldEvil": "Corruption",
		"DrunkWorld": false,
		"GetGoodWorld": false,
		"RemixWorld": false,
		"NotTheBeesWorld": false,
		"CreatedAt": "2026-01-01",
	}))
	f.close()

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path(STATE_PATH)
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	_write_world()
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
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.SetHardmodeForTest(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func test_ice_golem_surface_rain_hardmode_gate_and_pools() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var events = world.WorldEvents
	var spawner = world.SpawnManager

	# Weather and Hardmode gate.
	assert_bool(bool(spawner.IsWeatherAllowedForSpawnForTest("IceGolem"))).override_failure_message(
		"Ice Golem must not spawn in calm weather").is_false()
	events.SetRain(true)
	assert_bool(bool(spawner.IsWeatherAllowedForSpawnForTest("IceGolem"))).override_failure_message(
		"Ice Golem must require Hardmode rain").is_false()
	world.SetHardmodeForTest(true)
	assert_bool(bool(spawner.IsWeatherAllowedForSpawnForTest("IceGolem"))).override_failure_message(
		"Ice Golem should spawn during Hardmode rain").is_true()
	events.SetRain(false)
	assert_bool(bool(spawner.IsWeatherAllowedForSpawnForTest("IceGolem"))).is_false()
	assert_int(int(spawner.EffectiveMaxSpawnCountForTest("IceGolem"))).override_failure_message(
		"Vanilla !AnyNPCs(243) caps Ice Golem at 1").is_equal(1)

	# Pool placement: surface snow Hardmode only, never cavern or normal mode.
	for entry in [
		["Snow", false, 0, true],
		["Snow", true, 0, true],
	]:
		var surface_ids := Array(spawner.GetSpawnPoolEntityIdsForMode(entry[0], entry[1], entry[2], entry[3]))
		assert_bool(surface_ids.has("IceGolem")).override_failure_message(
			"Surface Snow Hardmode pool should contain IceGolem (has %s)" % str(surface_ids)).is_true()
	for entry in [
		["Snow", false, 2, true],
		["Snow", true, 2, true],
		["Snow", false, 0, false],
	]:
		var ids := Array(spawner.GetSpawnPoolEntityIdsForMode(entry[0], entry[1], entry[2], entry[3]))
		assert_bool(ids.has("IceGolem")).override_failure_message(
			"Ice Golem must not be in pool %s (has %s)" % [str(entry), str(ids)]).is_false()

	await Helper.dispose_world(self, world)
	for path in [ProjectSettings.globalize_path(WLD_PATH), ProjectSettings.globalize_path(STATE_PATH)]:
		if FileAccess.file_exists(path):
			DirAccess.remove_absolute(path)
