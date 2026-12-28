extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const WLD_PATH := "user://Worlds/Test.wld"
const STATE_PATH := "user://Worlds/Test/world_state.json"

# Regression for EVENT-WEATHER-GATED-TUMBLEWEED-RAINBOWSLIME:
# - Tumbleweed (546 Angry Tumbler) vanilla surface Sandstorm branch -> only during SandstormHappening;
# - RainbowSlime (244) vanilla raining + !AnyNPCs(244) -> only during rain, max count 1;
# - AngryNimbus (250) vanilla CountNPCS(250)<2 -> effective max count 2, still Hardmode+rain gated.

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
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.WorldEvents.SetWindForTest(0.0, 0.0)
	world.WorldEvents.StopSandstorm()
	world.SetHardmodeForTest(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _allowed(world: Node, type_id: String) -> bool:
	return bool(world.SpawnManager.IsWeatherAllowedForSpawnForTest(type_id))

func test_tumbleweed_sandstorm_rainbowslime_rain_and_angrynimbus_cap() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var events = world.WorldEvents

	assert_bool(_allowed(world, "Tumbleweed")).override_failure_message(
		"Tumbleweed must not spawn in calm weather").is_false()
	assert_bool(_allowed(world, "RainbowSlime")).override_failure_message(
		"Rainbow Slime must not spawn without rain").is_false()
	assert_bool(_allowed(world, "AngryNimbus")).is_false()

	# Sandstorm allows Tumbleweed even outside Hardmode; SandElemental still requires Hardmode.
	events.StartSandstorm()
	assert_bool(_allowed(world, "Tumbleweed")).override_failure_message(
		"Tumbleweed should be allowed during Sandstorm").is_true()
	assert_bool(_allowed(world, "SandElemental")).is_false()
	world.SetHardmodeForTest(true)
	assert_bool(_allowed(world, "SandElemental")).is_true()
	events.StopSandstorm()
	assert_bool(_allowed(world, "Tumbleweed")).is_false()

	# Rain allows Rainbow Slime (max1) and gated other rain enemies; Angry Nimbus cap 2.
	events.SetRain(true)
	assert_bool(_allowed(world, "RainbowSlime")).override_failure_message(
		"Rainbow Slime should spawn in rain").is_true()
	assert_bool(_allowed(world, "AngryNimbus")).is_true()
	assert_int(int(world.SpawnManager.EffectiveMaxSpawnCountForTest("AngryNimbus"))).is_equal(2)
	assert_int(int(world.SpawnManager.EffectiveMaxSpawnCountForTest("RainbowSlime"))).is_equal(1)
	assert_int(int(world.SpawnManager.EffectiveMaxSpawnCountForTest("SandElemental"))).is_equal(1)
	events.SetRain(false)
	assert_bool(_allowed(world, "RainbowSlime")).is_false()
	assert_bool(_allowed(world, "AngryNimbus")).is_false()

	await Helper.dispose_world(self, world)
	for path in [ProjectSettings.globalize_path(WLD_PATH), ProjectSettings.globalize_path(STATE_PATH)]:
		if FileAccess.file_exists(path):
			DirAccess.remove_absolute(path)
