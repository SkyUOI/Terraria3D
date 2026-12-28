extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const WLD_PATH := "user://Worlds/Test.wld"
const STATE_PATH := "user://Worlds/Test/world_state.json"

# Regression for EVENT-WEATHER-GATED-NATURAL-SPAWNS:
# Vanilla NPC.SpawnNPC gates weather enemies:
# - Dandelion (628 Angry Dandelion) and WindyBalloon (594) only on IsWindyDay;
# - UmbrellaSlime (225), FlyingFish (224), ZombieRaincoat only during rain;
# - AngryNimbus (250) only Hardmode + rain;
# - SandElemental (541) only Hardmode + active Sandstorm.
# SpawnManager.AttemptSpawn uses IsWeatherAllowedForSpawn to skip ineligible picks.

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

func test_weather_gate_requires_matching_weather_and_hardmode() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var events = world.WorldEvents

	# Calm weather: all weather-only enemies are gated off; normal enemies allowed.
	for id in ["Dandelion", "WindyBalloon", "UmbrellaSlime", "FlyingFish", "ZombieRaincoat", "AngryNimbus", "SandElemental"]:
		assert_bool(_allowed(world, id)).override_failure_message(
			id + " must not be allowed in calm weather").is_false()
	assert_bool(_allowed(world, "GreenSlime")).is_true()
	assert_bool(_allowed(world, "Zombie")).is_true()

	# Windy Day (daytime, target >= 0.4, no rain).
	world.SetHardmodeForTest(true)
	events.SetWindForTest(0.6, 0.6)
	assert_bool(bool(events.IsWindyDay)).override_failure_message(
		"0.6 wind at 10:00 must be Windy Day").is_true()
	assert_bool(_allowed(world, "Dandelion")).is_true()
	assert_bool(_allowed(world, "WindyBalloon")).is_true()
	assert_bool(_allowed(world, "UmbrellaSlime")).is_false()
	events.SetWindForTest(0.0, 0.0)
	assert_bool(_allowed(world, "Dandelion")).is_false()

	# Rain: FlyingFish/UmbrellaSlime/ZombieRaincoat allowed; AngryNimbus requires Hardmode.
	world.SetHardmodeForTest(false)
	events.SetRain(true)
	assert_bool(_allowed(world, "UmbrellaSlime")).override_failure_message(
		"Umbrella Slime should spawn in rain").is_true()
	assert_bool(_allowed(world, "FlyingFish")).is_true()
	assert_bool(_allowed(world, "ZombieRaincoat")).is_true()
	assert_bool(_allowed(world, "AngryNimbus")).override_failure_message(
		"Angry Nimbus must require Hardmode rain").is_false()
	assert_bool(_allowed(world, "SandElemental")).is_false()
	world.SetHardmodeForTest(true)
	assert_bool(_allowed(world, "AngryNimbus")).override_failure_message(
		"Angry Nimbus should spawn in Hardmode rain").is_true()

	# Hardmode Sandstorm permits Sand Elemental; rain off does not matter.
	events.SetRain(false)
	events.StartSandstorm()
	assert_bool(_allowed(world, "SandElemental")).override_failure_message(
		"Sand Elemental should spawn in Hardmode Sandstorm").is_true()
	assert_bool(_allowed(world, "UmbrellaSlime")).is_false()
	world.SetHardmodeForTest(false)
	assert_bool(_allowed(world, "SandElemental")).override_failure_message(
		"Sand Elemental must require Hardmode").is_false()
	events.StopSandstorm()
	assert_bool(_allowed(world, "SandElemental")).is_false()

	await Helper.dispose_world(self, world)
	for path in [ProjectSettings.globalize_path(WLD_PATH), ProjectSettings.globalize_path(STATE_PATH)]:
		if FileAccess.file_exists(path):
			DirAccess.remove_absolute(path)
