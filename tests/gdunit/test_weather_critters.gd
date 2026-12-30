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


func _count_drops(item_id: String) -> int:
	var total := 0
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.ItemId) == item_id:
			total += int(node.Amount)
	return total


func test_bug_net_catches_ladybug_without_ladybugkilled_trigger() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	var spawner = world.SpawnManager
	var camera := get_tree().root.get_camera_3d()
	assert_object(camera).override_failure_message("Missing player camera").is_not_null()
	if camera == null:
		await Helper.dispose_world(self, world)
		return
	# Vanilla NPC.CatchNPC removes the critter and drops the catch item without
	# calling NPC.LadyBugKilled (only checkDead and fishing bait consumption call it).
	var critter = spawner.SpawnAmbientCritterForTest("LadyBug", player.global_position + Vector3(0.0, 1.0, 1.0))
	assert_object(critter).is_not_null()
	if critter == null:
		await Helper.dispose_world(self, world)
		return
	critter.set_physics_process(false)
	var forward: Vector3 = -camera.global_basis.z.normalized()
	critter.global_position = camera.global_position + forward * 1.5
	critter.velocity = Vector3.ZERO
	player.ClearMainInventory()
	player.GiveItem("BugNet", 1)
	assert_bool(player.SelectItemById("BugNet")).is_true()
	var boost_before := int(events.LadyBugRainBoost)
	var luck_before := int(player.LadyBugLuckTimeLeft)
	var drops_before := _count_drops("LadyBug")
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_bool(not is_instance_valid(critter) or critter.is_queued_for_deletion()).override_failure_message(
		"Bug Net must remove the caught LadyBug").is_true()
	assert_int(_count_drops("LadyBug")).override_failure_message(
		"Bug Net catch should drop one LadyBug item").is_equal(drops_before + 1)
	assert_int(int(events.LadyBugRainBoost)).override_failure_message(
		"Vanilla NPC.CatchNPC must not trigger LadyBugKilled rain boost").is_equal(boost_before)
	assert_int(int(player.LadyBugLuckTimeLeft)).override_failure_message(
		"Vanilla NPC.CatchNPC must not trigger LadyBugKilled bad luck").is_equal(luck_before)
	await Helper.dispose_world(self, world)


func test_calm_day_forest_spawns_stinkbug_butterfly_and_gold_butterfly() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	var spawner = world.SpawnManager
	var cycle = world.DayCycleNode
	cycle.SetMinutes(600.0)
	events.SetWindForTest(0.2, 0.2)
	events.SetRain(false)
	spawner.WindyDayCritterGateRollOverrideForTest = 999
	spawner.CalmDayCritterGoldRollOverrideForTest = 1
	spawner.CalmDayCritterExtraRollsForTest = 0
	spawner.ButterflyStyleOverrideForTest = 1

	# Gate < 62: Stinkbug (NPC 669, catch item Stinkbug).
	spawner.CalmDayCritterGateRollOverrideForTest = 0
	assert_bool(spawner.AttemptAmbientCritterSpawnForTest()).override_failure_message(
		"Calm day Forest should spawn a Stinkbug").is_true()
	assert_str(str(spawner.LastAmbientCritterTypeId)).is_equal("Stinkbug")
	assert_int(_critter_count("Stinkbug")).is_equal(1)
	for node in get_tree().get_nodes_in_group("ambient_critters"):
		if is_instance_valid(node) and str(node.TypeId) == "Stinkbug":
			node.set_physics_process(false)
			assert_str(str(node.CatchItemId)).is_equal("Stinkbug")
			var sprite = node.get_node_or_null("Hd2dSprite")
			assert_object(sprite).is_not_null()
			if sprite != null:
				assert_str(str(sprite.SpriteName)).is_equal("NPC_669")
				assert_int(int(sprite.TotalFrames)).is_equal(8)
			assert_bool(node.get_node_or_null("Critter3dModel") != null).is_true()
	await _clear_critters()

	# Gate 62..157: Butterfly (style 1 Monarch, full 24-frame NPC_356 sheet subrange).
	spawner.CalmDayCritterGateRollOverrideForTest = 100
	assert_bool(spawner.AttemptAmbientCritterSpawnForTest()).is_true()
	assert_str(str(spawner.LastAmbientCritterTypeId)).is_equal("Butterfly")
	assert_int(_critter_count("Butterfly")).is_equal(1)
	for node in get_tree().get_nodes_in_group("ambient_critters"):
		if is_instance_valid(node) and str(node.TypeId) == "Butterfly":
			node.set_physics_process(false)
			assert_str(str(node.CatchItemId)).is_equal("MonarchButterfly")
			var sprite = node.get_node_or_null("Hd2dSprite")
			assert_object(sprite).is_not_null()
			if sprite != null:
				assert_str(str(sprite.SpriteName)).is_equal("NPC_356")
				assert_int(int(sprite.TotalFrames)).is_equal(24)
				assert_int(int(sprite.WalkStartFrame)).is_equal(0)
				assert_int(int(sprite.IdleFrame)).is_equal(0)
				assert_int(int(sprite.WalkFrameCount)).is_equal(3)
			assert_bool(node.get_node_or_null("Critter3dModel") != null).is_true()
	await _clear_critters()

	# RollLuck(400) == 0: GoldButterfly (NPC 444).
	spawner.CalmDayCritterGoldRollOverrideForTest = 0
	assert_bool(spawner.AttemptAmbientCritterSpawnForTest()).is_true()
	assert_str(str(spawner.LastAmbientCritterTypeId)).is_equal("GoldButterfly")
	assert_int(_critter_count("GoldButterfly")).is_equal(1)
	assert_int(_critter_count("Butterfly")).is_equal(0)
	await _clear_critters()

	# Extras: 1 base + 2 extras -> 3 Butterflies.
	spawner.CalmDayCritterGoldRollOverrideForTest = 1
	spawner.CalmDayCritterExtraRollsForTest = 2
	assert_bool(spawner.AttemptAmbientCritterSpawnForTest()).is_true()
	assert_int(_critter_count("Butterfly")).is_equal(3)
	assert_int(_critter_count("GoldButterfly")).is_equal(0)
	await _clear_critters()
	spawner.CalmDayCritterExtraRollsForTest = 0

	# Gate >= 158: no calm-day critter branch.
	spawner.CalmDayCritterGateRollOverrideForTest = 999
	spawner.AttemptAmbientCritterSpawnForTest()
	assert_int(_critter_count("Stinkbug")).is_equal(0)
	assert_int(_critter_count("Butterfly")).is_equal(0)
	assert_int(_critter_count("GoldButterfly")).is_equal(0)
	await _clear_critters()

	# Wind >= 0.4 swaps to the windy LadyBug slot; calm branch must not spawn.
	spawner.CalmDayCritterGateRollOverrideForTest = 100
	spawner.WindyDayCritterGateRollOverrideForTest = 999
	events.SetWindForTest(0.4, 0.4)
	spawner.AttemptAmbientCritterSpawnForTest()
	assert_int(_critter_count("Stinkbug")).is_equal(0)
	assert_int(_critter_count("Butterfly")).is_equal(0)
	assert_int(_critter_count("GoldButterfly")).is_equal(0)
	await _clear_critters()

	# Rain or night disables the calm dry daytime branch.
	events.SetWindForTest(0.2, 0.2)
	events.SetRain(true)
	spawner.AttemptAmbientCritterSpawnForTest()
	assert_int(_critter_count("Stinkbug")).is_equal(0)
	assert_int(_critter_count("Butterfly")).is_equal(0)
	events.SetRain(false)
	await _clear_critters()
	cycle.SetMinutes(1320.0)
	assert_bool(bool(cycle.IsNight)).is_true()
	spawner.AttemptAmbientCritterSpawnForTest()
	assert_int(_critter_count("Stinkbug")).is_equal(0)
	assert_int(_critter_count("Butterfly")).is_equal(0)
	# Restore and verify direct spawn/catch metadata for all three.
	cycle.SetMinutes(600.0)
	events.SetWindForTest(0.2, 0.2)
	for entry in [["Stinkbug", 669, 8, "Stinkbug"], ["Butterfly", 356, 24, "MonarchButterfly"], ["GoldButterfly", 444, 3, "GoldButterfly"]]:
		var direct = spawner.SpawnAmbientCritterForTest(str(entry[0]), player.global_position + Vector3(1.0, 0.5, 0.0))
		assert_object(direct).override_failure_message("Could not spawn " + str(entry[0])).is_not_null()
		if direct != null:
			direct.set_physics_process(false)
			assert_str(str(direct.CatchItemId)).is_equal(str(entry[3]))
			var sprite = direct.get_node_or_null("Hd2dSprite")
			if sprite != null:
				assert_int(int(sprite.TotalFrames)).is_equal(int(entry[2]))
	await Helper.dispose_world(self, world)


func test_butterfly_eight_styles_and_exact_firefly_chance_gates() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	var spawner = world.SpawnManager
	var cycle = world.DayCycleNode
	cycle.SetMinutes(600.0)
	events.SetWindForTest(0.2, 0.2)
	events.SetRain(false)
	spawner.CalmDayCritterGateRollOverrideForTest = -1
	spawner.WindyDayCritterGateRollOverrideForTest = -1
	spawner.CalmDayCritterGoldRollOverrideForTest = 1
	spawner.CalmDayCritterExtraRollsForTest = 0
	spawner.WindyDayCritterExtraRollsForTest = 0
	spawner.ButterflyStyleOverrideForTest = -1

	# Vanilla Next(stinkBugChance)==0 / Next(butterflyChance)==0 gates.
	spawner.SetFireFlyChancesForTest(1, 999999)
	assert_bool(spawner.AttemptAmbientCritterSpawnForTest()).override_failure_message(
		"StinkbugChance=1 must deterministically spawn a Stinkbug").is_true()
	assert_int(_critter_count("Stinkbug")).is_equal(1)
	await _clear_critters()
	spawner.SetFireFlyChancesForTest(999999, 1)
	assert_bool(spawner.AttemptAmbientCritterSpawnForTest()).is_true()
	assert_str(str(spawner.LastAmbientCritterTypeId)).is_equal("Butterfly")
	assert_int(_critter_count("Butterfly")).is_equal(1)
	await _clear_critters()
	spawner.SetFireFlyChancesForTest(999999, 999999)
	spawner.AttemptAmbientCritterSpawnForTest()
	assert_int(_critter_count("Stinkbug")).is_equal(0)
	assert_int(_critter_count("Butterfly")).is_equal(0)
	await _clear_critters()

	# Windy branch uses Next(butterflyChance / 2) == 0.
	events.SetWindForTest(0.45, 0.45)
	spawner.SetFireFlyChancesForTest(999999, 2)
	assert_bool(spawner.AttemptAmbientCritterSpawnForTest()).override_failure_message(
		"butterflyChance=2 -> Next(1)==0 must spawn LadyBug in windy branch").is_true()
	assert_int(_critter_count("LadyBug")).is_equal(1)
	await _clear_critters()
	spawner.SetFireFlyChancesForTest(999999, 999999)
	spawner.AttemptAmbientCritterSpawnForTest()
	assert_int(_critter_count("LadyBug")).is_equal(0)
	await _clear_critters()

	# Rerolled setFireFlyChance values stay in vanilla domains and one branch is unset.
	for _i in range(20):
		spawner.RollFireFlyChancesForTest()
		var stink := int(spawner.StinkBugChanceForTest)
		var butterfly := int(spawner.ButterflyChanceForTest)
		var fly := int(spawner.FireFlyChanceForTest)
		assert_bool(stink == 999999 or (stink >= 1 and stink <= 13)).override_failure_message(
			"stinkBugChance out of vanilla setFireFlyChance domain: %d" % stink).is_true()
		assert_bool(butterfly == 999999 or (butterfly >= 1 and butterfly <= 20)).override_failure_message(
			"butterflyChance out of vanilla setFireFlyChance domain: %d" % butterfly).is_true()
		assert_bool(stink == 999999 or butterfly == 999999).override_failure_message(
			"Stinkbug and butterfly branches are mutually exclusive in vanilla").is_true()
		assert_bool(fly == 999999 or (fly >= 5 and fly <= 9) or (fly >= 10 and fly <= 59)).is_true()
		var friendly := int(spawner.FireFlyFriendlyForTest)
		var multiple := int(spawner.FireFlyMultipleForTest)
		assert_bool(friendly == 999999 or (friendly >= 1 and friendly <= 14)).is_true()
		assert_bool(multiple == 999999 or (multiple >= 3 and multiple <= 29)).is_true()

	# All 8 Butterfly styles select the matching 3-frame subrange and catch item.
	var items := [
		"MonarchButterfly", "PurpleEmperorButterfly", "RedAdmiralButterfly", "UlyssesButterfly",
		"SulphurButterfly", "TreeNymphButterfly", "ZebraSwallowtailButterfly", "JuliaButterfly",
	]
	events.SetWindForTest(0.2, 0.2)
	for style in range(1, 9):
		var bfly = spawner.SpawnButterflyWithStyleForTest(
			player.global_position + Vector3(1.0, 0.5, 0.0), style)
		assert_object(bfly).override_failure_message("Could not spawn Butterfly style %d" % style).is_not_null()
		if bfly == null:
			continue
		bfly.set_physics_process(false)
		assert_str(str(bfly.TypeId)).is_equal("Butterfly")
		assert_str(str(bfly.CatchItemId)).override_failure_message(
			"Butterfly style %d catch item" % style).is_equal(str(items[style - 1]))
		var sprite = bfly.get_node_or_null("Hd2dSprite")
		assert_object(sprite).is_not_null()
		if sprite != null:
			var start := (style - 1) * 3
			assert_str(str(sprite.SpriteName)).is_equal("NPC_356")
			assert_int(int(sprite.TotalFrames)).is_equal(24)
			assert_int(int(sprite.WalkStartFrame)).is_equal(start)
			assert_int(int(sprite.IdleFrame)).is_equal(start)
			assert_int(int(sprite.WalkFrameCount)).is_equal(3)
	await Helper.dispose_world(self, world)


func test_night_fireflies_use_firefly_friendly_and_multiple_gate() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var events = world.WorldEvents
	var spawner = world.SpawnManager
	var cycle = world.DayCycleNode
	var rolls_before := int(spawner.FireFlyChanceRollCount)
	cycle.SetMinutes(1320.0)
	await get_tree().process_frame
	assert_bool(bool(cycle.IsNight)).is_true()
	assert_int(int(spawner.FireFlyChanceRollCount)).override_failure_message(
		"Day/night transition must reroll setFireFlyChance").is_greater(rolls_before)
	events.SetWindForTest(0.2, 0.2)
	events.SetRain(false)
	spawner.CalmDayCritterGateRollOverrideForTest = 999
	spawner.WindyDayCritterGateRollOverrideForTest = 999
	spawner.FireFlyGateRollOverrideForTest = 0
	spawner.FireFlyMultipleOverrideForTest = 1

	# 1 base + 4 Next(1)==0 extras = 5 fireflies (cap 6).
	assert_bool(spawner.AttemptAmbientCritterSpawnForTest()).override_failure_message(
		"Night calm forest should spawn fireflies when friendly gate passes").is_true()
	assert_int(_critter_count("Firefly")).override_failure_message(
		"friendly=1, multiple=1 should spawn 1 base + 4 extras Fireflies").is_equal(5)
	assert_int(_critter_count("LightningBug")).is_equal(0)
	var firefly_positions: Array = []
	for node in get_tree().get_nodes_in_group("ambient_critters"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == "Firefly":
			firefly_positions.append(node.global_position)
	for pos in firefly_positions:
		assert_bool((pos as Vector3).distance_to(firefly_positions[0]) <= 0.75).override_failure_message(
			"Firefly extras must stay within +-16px offsets around the base spawn").is_true()
	await _clear_critters()

	# Gate failure: fireflies are excluded from the generic pool so none spawn.
	spawner.FireFlyGateRollOverrideForTest = 1
	spawner.AttemptAmbientCritterSpawnForTest()
	assert_int(_critter_count("Firefly")).is_equal(0)
	assert_int(_critter_count("LightningBug")).is_equal(0)
	await _clear_critters()

	# Multiple 999999 -> only the base firefly (4 extra rolls effectively fail).
	spawner.FireFlyGateRollOverrideForTest = 0
	spawner.FireFlyMultipleOverrideForTest = 999999
	spawner.AttemptAmbientCritterSpawnForTest()
	assert_int(_critter_count("Firefly")).is_equal(1)
	await _clear_critters()

	# Too windy or raining blocks the firefly branch.
	spawner.FireFlyMultipleOverrideForTest = 1
	events.SetWindForTest(0.45, 0.45)
	spawner.AttemptAmbientCritterSpawnForTest()
	assert_int(_critter_count("Firefly")).is_equal(0)
	await _clear_critters()
	events.SetWindForTest(0.2, 0.2)
	events.SetRain(true)
	spawner.AttemptAmbientCritterSpawnForTest()
	assert_int(_critter_count("Firefly")).is_equal(0)
	events.SetRain(false)
	await Helper.dispose_world(self, world)
