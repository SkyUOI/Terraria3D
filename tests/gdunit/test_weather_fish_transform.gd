extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const WLD_PATH := "user://Worlds/Test.wld"
const STATE_PATH := "user://Worlds/Test/world_state.json"

# Regression for NPC-WEATHER-FISH-RAIN-TRANSFORM:
# Vanilla NPC.cs FishTransformationDuringRain:
# - Goldfish 55 out of water in rain -> GoldfishWalker 230; walker wet -> Goldfish 55.
# - GoldGoldfish 592 out of water in rain -> GoldGoldfishWalker 593; walker wet -> 592.
# Both pairs keep their catch item, swap sprite/model/collider metadata, record Bestiary
# sighting for the new form, and goldfish walkers clamp downward velocity on entering water.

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
	for critter in get_tree().get_nodes_in_group("ambient_critters"):
		if is_instance_valid(critter):
			critter.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _assert_form(critter: Node, type_id: String, sheet: int, catch_item: String) -> void:
	assert_str(str(critter.TypeId)).override_failure_message(
		"Expected form %s" % type_id).is_equal(type_id)
	var sprite = critter.get_node_or_null("Hd2dSprite")
	assert_object(sprite).override_failure_message("Missing Hd2dSprite for " + type_id).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).override_failure_message(
			"Wrong sprite for " + type_id).is_equal("NPC_%d" % sheet)
		assert_int(int(sprite.TotalFrames)).is_equal(6)
	assert_str(str(critter.CatchItemId)).override_failure_message(
		"Catch item mismatch for " + type_id).is_equal(catch_item)
	var model_path := "res://src/entities/critters/models/%s.scn" % type_id
	if ResourceLoader.exists(model_path):
		assert_bool(critter.get_node_or_null("Critter3dModel") != null).override_failure_message(
			"Missing 3D model for " + type_id).is_true()
		var models := critter.find_children("Critter3dModel", "Node3D", true, false)
		assert_int(models.size()).override_failure_message(
			"Duplicate 3D models for " + type_id).is_equal(1)

func test_goldfish_rain_walker_and_water_round_trip() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	var spawner = world.SpawnManager
	var base: Vector3 = player.global_position + Vector3(3.0, 1.0, 0.0)

	# Dry, calm weather: Goldfish stays Goldfish.
	var gold = spawner.SpawnAmbientCritterForTest("Goldfish", base)
	assert_object(gold).override_failure_message("Could not spawn Goldfish").is_not_null()
	if gold == null:
		await Helper.dispose_world(self, world)
		return
	gold.set_physics_process(false)
	_assert_form(gold, "Goldfish", 55, "Goldfish")
	assert_bool(gold.IsWetForTest()).is_false()
	assert_bool(gold.TryTransformForWeatherAndWater()).override_failure_message(
		"Goldfish must not transform outside rain").is_false()
	_assert_form(gold, "Goldfish", 55, "Goldfish")

	# Dry in rain: 55 Goldfish -> 230 GoldfishWalker.
	events.SetRain(true)
	assert_bool(gold.TryTransformForWeatherAndWater()).override_failure_message(
		"Goldfish should become GoldfishWalker in rain").is_true()
	_assert_form(gold, "GoldfishWalker", 230, "Goldfish")
	assert_int(int(gold.FormTransformCount)).is_equal(1)
	assert_str(str(gold.LastTransformFrom)).is_equal("Goldfish")
	assert_str(str(gold.LastTransformTo)).is_equal("GoldfishWalker")
	assert_bool(world.WorldEvents.HasBestiarySighted("GoldfishWalker")).override_failure_message(
		"Transforming should record GoldfishWalker Bestiary sighting").is_true()
	# Walker remains walker while dry in rain.
	assert_bool(gold.TryTransformForWeatherAndWater()).is_false()
	_assert_form(gold, "GoldfishWalker", 230, "Goldfish")

	# Wet: 230 GoldfishWalker -> 55 Goldfish and clamp downward velocity.
	world.FluidSystem.AddFluidBox("TestGoldfishWater", 1, gold.global_position, Vector3(4.0, 4.0, 4.0))
	assert_bool(gold.IsWetForTest()).override_failure_message(
		"Critter inside water volume must be wet").is_true()
	gold.velocity = Vector3(0.0, -5.0, 0.0)
	assert_bool(gold.TryTransformForWeatherAndWater()).override_failure_message(
		"Wet GoldfishWalker should become Goldfish").is_true()
	_assert_form(gold, "Goldfish", 55, "Goldfish")
	assert_int(int(gold.FormTransformCount)).is_equal(2)
	assert_str(str(gold.LastTransformFrom)).is_equal("GoldfishWalker")
	assert_str(str(gold.LastTransformTo)).is_equal("Goldfish")
	assert_float(gold.velocity.y).override_failure_message(
		"Entering water resets negative vertical velocity").is_equal_approx(0.0, 0.001)

	# Gold Goldfish pair: 593 walker stays dry, 593 wet -> 592, 592 dry in rain -> 593.
	events.SetRain(true)
	var golden = spawner.SpawnAmbientCritterForTest("GoldGoldfishWalker", base + Vector3(12.0, 0.0, 0.0))
	assert_object(golden).override_failure_message("Could not spawn GoldGoldfishWalker").is_not_null()
	if golden != null:
		golden.set_physics_process(false)
		_assert_form(golden, "GoldGoldfishWalker", 593, "GoldGoldfish")
		assert_bool(golden.IsWetForTest()).is_false()
		assert_bool(golden.TryTransformForWeatherAndWater()).override_failure_message(
			"Dry GoldGoldfishWalker should remain walker").is_false()
		world.FluidSystem.AddFluidBox("TestGoldGoldfishWater", 1, golden.global_position, Vector3(4.0, 4.0, 4.0))
		golden.velocity = Vector3(0.0, -3.0, 0.0)
		assert_bool(golden.TryTransformForWeatherAndWater()).override_failure_message(
			"Wet GoldGoldfishWalker should become GoldGoldfish").is_true()
		_assert_form(golden, "GoldGoldfish", 592, "GoldGoldfish")
		assert_int(int(golden.FormTransformCount)).is_equal(1)
		assert_bool(world.WorldEvents.HasBestiarySighted("GoldGoldfish")).is_true()
		assert_float(golden.velocity.y).is_equal_approx(0.0, 0.001)
		# Staying in water keeps the aquatic GoldGoldfish form.
		assert_bool(golden.TryTransformForWeatherAndWater()).is_false()
		# Move out of water while it still rains: 592 -> 593.
		golden.global_position += Vector3(20.0, 0.0, 0.0)
		assert_bool(golden.IsWetForTest()).is_false()
		assert_bool(golden.TryTransformForWeatherAndWater()).override_failure_message(
			"Dry GoldGoldfish in rain should become GoldGoldfishWalker").is_true()
		_assert_form(golden, "GoldGoldfishWalker", 593, "GoldGoldfish")
		assert_int(int(golden.FormTransformCount)).is_equal(2)
		assert_str(str(golden.LastTransformFrom)).is_equal("GoldGoldfish")
		assert_str(str(golden.LastTransformTo)).is_equal("GoldGoldfishWalker")

	# Physics integration: a naturally spawned Goldfish transforms during rain without manual call.
	var automatic = spawner.SpawnAmbientCritterForTest("Goldfish", base + Vector3(-4.0, 0.5, 0.0))
	assert_object(automatic).override_failure_message("Could not spawn automatic Goldfish").is_not_null()
	if automatic != null:
		for _i in range(3):
			await get_tree().physics_frame
		assert_str(str(automatic.TypeId)).override_failure_message(
			"AmbientCritter._PhysicsProcess should apply rain transform").is_equal("GoldfishWalker")
		assert_int(int(automatic.FormTransformCount)).is_greater_equal(1)

	await Helper.dispose_world(self, world)
	for path in [ProjectSettings.globalize_path(WLD_PATH), ProjectSettings.globalize_path(STATE_PATH)]:
		if FileAccess.file_exists(path):
			DirAccess.remove_absolute(path)
