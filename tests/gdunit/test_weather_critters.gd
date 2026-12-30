extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for WEATHER-VANILLA-PARITY-ROUND3:
# - Vanilla NPC 604/605 LadyBug/GoldLadyBug catalog metadata, sprites and 3D models.
# - NPC.checkDead -> NPC.LadyBugKilled: +1800 rain boost ticks (cap 18000) and
#   distance-scaled negative ladyBugLuckTimeLeft (-10800, gold -21600 within 100 px).
# - Vanilla NPC.SpawnAnNPC windy-day Grass branch: daytime, dry, windy
#   (abs(windSpeedTarget) >= 0.4), Forest/Hallow surface spawns 1 LadyBug/GoldLadyBug
#   plus 0..4 extra LadyBugs; calm, night, rain or gate failure does not.

const WEATHER_PATH := "user://Worlds/Test/world_weather.json"


func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	var weather_path := ProjectSettings.globalize_path(WEATHER_PATH)
	for p in [state_path, weather_path]:
		if FileAccess.file_exists(p):
			DirAccess.remove_absolute(p)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.set_physics_process(false)
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	await _clear_critters()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.set_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	var events = world.WorldEvents
	events.AutoWeatherEnabled = false
	events.set_process(false)
	events.SetRain(false)
	events.StopSandstorm()
	events.SetCloudBackgroundForTest(0.0, 0.0)
	events.SetNumCloudsForTest(0, 0)
	events.SetWindForTest(0.0, 0.0)
	events.RainNaturalStartRollForTest = 1.0
	events.RainChangeRollForTest = 1.0
	events.CoinRainLuckRollOverrideForTest = 1
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]


func _clear_critters() -> void:
	for node in get_tree().get_nodes_in_group("ambient_critters"):
		if is_instance_valid(node):
			if node.has_method("set_physics_process"):
				node.set_physics_process(false)
			node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame


func _critter_count(type_id: String) -> int:
	var count := 0
	for node in get_tree().get_nodes_in_group("ambient_critters"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			count += 1
	return count


func _assert_ladybug_metadata(critter: Node, type_id: String, sheet: int, catch_item: String) -> void:
	assert_str(str(critter.TypeId)).is_equal(type_id)
	assert_str(str(critter.CatchItemId)).is_equal(catch_item)
	assert_bool(bool(critter.Catchable)).is_true()
	assert_int(int(critter.Health.MaxHealth)).is_equal(5)
	var sprite = critter.get_node_or_null("Hd2dSprite")
	assert_object(sprite).override_failure_message("Missing Hd2dSprite for " + type_id).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_%d" % sheet)
		assert_int(int(sprite.TotalFrames)).is_equal(8)
	assert_bool(critter.get_node_or_null("Critter3dModel") != null).override_failure_message(
		"Missing 3D model for %s" % type_id).is_true()


func test_ladybug_and_goldladybug_death_apply_vanilla_rain_boost_and_luck() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	var spawner = world.SpawnManager
	assert_int(int(events.LadyBugRainBoost)).is_equal(0)
	assert_int(int(player.LadyBugLuckTimeLeft)).is_equal(0)

	var base: Vector3 = player.global_position
	var lady = spawner.SpawnAmbientCritterForTest("LadyBug", base + Vector3(0.8, 0.5, 0.0))
	var gold = spawner.SpawnAmbientCritterForTest("GoldLadyBug", base + Vector3(-0.8, 0.5, 0.0))
	assert_object(lady).is_not_null()
	assert_object(gold).is_not_null()
	if lady == null or gold == null:
		await Helper.dispose_world(self, world)
		return
	lady.set_physics_process(false)
	gold.set_physics_process(false)
	_assert_ladybug_metadata(lady, "LadyBug", 604, "LadyBug")
	_assert_ladybug_metadata(gold, "GoldLadyBug", 605, "GoldLadyBug")
	assert_bool(world.WorldEvents.HasBestiarySighted("LadyBug")).is_true()
	assert_bool(world.WorldEvents.HasBestiarySighted("GoldLadyBug")).is_true()
	assert_bool(ResourceLoader.exists("res://resources/images/NPC_604.png")).is_true()
	assert_bool(ResourceLoader.exists("res://resources/images/NPC_605.png")).is_true()

	player.LuckOverrideForTest = NAN
	var luck_before: float = float(player.RecalculateLuck())

	# Killing a LadyBug within 100 px: +1800 rain ticks and full -10800 bad luck.
	lady.TakeDamage(5, Vector3.ZERO, 0.0, 0)
	await get_tree().process_frame
	assert_bool(not is_instance_valid(lady) or lady.is_queued_for_deletion()).is_true()
	assert_int(int(events.LadyBugRainBoost)).override_failure_message(
		"LadyBug kill must add 1800 ticks of ladyBugRainBoost").is_equal(1800)
	assert_int(int(player.LadyBugLuckTimeLeft)).override_failure_message(
		"Nearby LadyBug kill must set -10800 bad luck ticks").is_equal(-10800)
	assert_float(float(player.LadyBugLuck)).is_equal_approx(-1.0, 0.001)
	var expected_luck := clampf(luck_before - 0.2, -0.7, 1.0)
	assert_float(float(player.RecalculateLuck())).override_failure_message(
		"LadyBug bad luck must contribute luck*0.2 to RecalculateLuck").is_equal_approx(expected_luck, 0.001)

	# Killing another LadyBug far away (>= 400 px = 12.5 world units) adds rain boost
	# but does not worsen luck.
	var far_lady = spawner.SpawnAmbientCritterForTest("LadyBug", base + Vector3(20.0, 0.5, 0.0))
	assert_object(far_lady).is_not_null()
	if far_lady != null:
		far_lady.set_physics_process(false)
		far_lady.TakeDamage(5, Vector3.ZERO, 0.0, 0)
		await get_tree().process_frame
	assert_int(int(events.LadyBugRainBoost)).is_equal(3600)
	assert_int(int(player.LadyBugLuckTimeLeft)).is_equal(-10800)

	# GoldLadyBug doubles bad luck: -21600 ticks and luck -2.0; +1800 rain boost.
	gold.TakeDamage(5, Vector3.ZERO, 0.0, 0)
	await get_tree().process_frame
	assert_int(int(events.LadyBugRainBoost)).is_equal(5400)
	assert_int(int(player.LadyBugLuckTimeLeft)).is_equal(-21600)
	assert_float(float(player.LadyBugLuck)).is_equal_approx(-2.0, 0.001)

	# Cap is 10 * 1800 = 18000 ticks inherited from NPC.maximumAmountOfTimesLadyBugRainCanStack.
	for _i in range(10):
		events.NotifyLadyBugKilled(base + Vector3(100.0, 0.0, 0.0), false)
	assert_int(int(events.LadyBugRainBoost)).is_equal(18000)
	# UpdateTime decays rain boost 1/tick (60 ticks in 1 s).
	events.AdvanceWeatherClock(1.0)
	assert_int(int(events.LadyBugRainBoost)).is_equal(17940)

	# Vanilla UpdateLadyBugLuckTime decays toward 0 by dayRate ticks.
	player.UpdateLadyBugLuckTime(1800)
	assert_int(int(player.LadyBugLuckTimeLeft)).is_equal(-19800)
	assert_float(float(player.LadyBugLuck)).is_equal_approx(-1.8333, 0.001)
	player.UpdateLadyBugLuckTime(50000)
	assert_int(int(player.LadyBugLuckTimeLeft)).is_equal(0)
	assert_float(float(player.LadyBugLuck)).is_equal_approx(0.0, 0.001)
	await Helper.dispose_world(self, world)


func test_windy_day_forest_ladybug_spawn_gate_gold_and_extras() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var events = world.WorldEvents
	var spawner = world.SpawnManager
	var cycle = world.DayCycleNode
	spawner.WindyDayCritterGateRollOverrideForTest = 0
	spawner.WindyDayCritterGoldRollOverrideForTest = 1
	spawner.WindyDayCritterExtraRollsForTest = 0

	# Calm daytime Forest: windy branch does not run; LadyBug never spawns.
	cycle.SetMinutes(600.0)
	events.SetWindForTest(0.0, 0.0)
	spawner.AttemptAmbientCritterSpawnForTest()
	assert_int(_critter_count("LadyBug")).is_equal(0)
	assert_int(_critter_count("GoldLadyBug")).is_equal(0)
	await _clear_critters()

	# Wind target 0.39 is still below TooWindyForButterflies (>= 0.4).
	events.SetWindForTest(0.39, 0.39)
	spawner.AttemptAmbientCritterSpawnForTest()
	assert_int(_critter_count("LadyBug")).is_equal(0)
	await _clear_critters()

	# Windy (>= 0.4) daytime dry Forest: one LadyBug (extras forced to 0).
	events.SetWindForTest(0.45, 0.45)
	assert_bool(spawner.AttemptAmbientCritterSpawnForTest()).override_failure_message(
		"Windy day Forest should spawn a LadyBug").is_true()
	assert_str(str(spawner.LastAmbientCritterTypeId)).is_equal("LadyBug")
	assert_int(_critter_count("LadyBug")).is_equal(1)
	assert_int(_critter_count("GoldLadyBug")).is_equal(0)
	await _clear_critters()

	# GoldLadyBug base via RollLuck(400) == 0.
	spawner.WindyDayCritterGoldRollOverrideForTest = 0
	assert_bool(spawner.AttemptAmbientCritterSpawnForTest()).is_true()
	assert_str(str(spawner.LastAmbientCritterTypeId)).is_equal("GoldLadyBug")
	assert_int(_critter_count("GoldLadyBug")).is_equal(1)
	assert_int(_critter_count("LadyBug")).is_equal(0)
	await _clear_critters()

	# Vanilla extra spawn rolls: 1 base + 2 extras -> 3 LadyBugs (extras are never gold).
	spawner.WindyDayCritterGoldRollOverrideForTest = 1
	spawner.WindyDayCritterExtraRollsForTest = 2
	assert_bool(spawner.AttemptAmbientCritterSpawnForTest()).is_true()
	assert_int(_critter_count("LadyBug")).is_equal(3)
	assert_int(_critter_count("GoldLadyBug")).is_equal(0)
	await _clear_critters()

	# Gate roll failure (butterflyChance chose another friendly critter) -> no LadyBug.
	spawner.WindyDayCritterGateRollOverrideForTest = 999
	spawner.WindyDayCritterExtraRollsForTest = 0
	spawner.AttemptAmbientCritterSpawnForTest()
	assert_int(_critter_count("LadyBug")).is_equal(0)
	assert_int(_critter_count("GoldLadyBug")).is_equal(0)
	await _clear_critters()
	spawner.WindyDayCritterGateRollOverrideForTest = 0

	# Nighttime windy Forest: !Main.dayTime -> no LadyBug.
	cycle.SetMinutes(1320.0)
	assert_bool(bool(cycle.IsNight)).is_true()
	spawner.AttemptAmbientCritterSpawnForTest()
	assert_int(_critter_count("LadyBug")).is_equal(0)
	assert_int(_critter_count("GoldLadyBug")).is_equal(0)
	await _clear_critters()

	# Raining daytime Forest: !raining gate -> no LadyBug.
	cycle.SetMinutes(600.0)
	events.SetRain(true)
	assert_bool(bool(events.IsRaining)).is_true()
	spawner.AttemptAmbientCritterSpawnForTest()
	assert_int(_critter_count("LadyBug")).is_equal(0)
	assert_int(_critter_count("GoldLadyBug")).is_equal(0)
	events.SetRain(false)
	await _clear_critters()

	# Restore deterministic state and verify Hallow surface also spawns LadyBugs.
	events.SetWindForTest(0.5, 0.5)
	events.SetRain(false)
	# Direct manual spawn covers the Hallow-capable windy catalog entry metadata.
	var critter = spawner.SpawnAmbientCritterForTest("LadyBug", world.get_node("Player").global_position + Vector3(1.0, 0.5, 0.0))
	assert_object(critter).is_not_null()
	if critter != null:
		critter.set_physics_process(false)
		_assert_ladybug_metadata(critter, "LadyBug", 604, "LadyBug")
	await Helper.dispose_world(self, world)
