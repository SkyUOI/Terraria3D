extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _clear_entities() -> void:
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func test_dune_splicer_steering_uses_vanilla_sandstorm_table() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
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
	await _clear_entities()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.set_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.WorldEvents.StopSandstorm()
	world.WorldEvents.SetSandstormZoneForTest(false)
	await get_tree().process_frame
	await get_tree().process_frame

	world.SpawnManager.MaxSpawns = 200
	world.SpawnManager.SpawnMinion("DuneSplicerHead", player.global_position + Vector3(2.0, 6.0, 0.0))
	for _i in range(4):
		await get_tree().physics_frame
	var dune: Node = _find_enemy("DuneSplicerHead")
	assert_object(dune).override_failure_message("Failed to spawn DuneSplicerHead").is_not_null()
	if dune != null:
		assert_bool(bool(dune.IsWormHead)).is_true()
		assert_int(int(dune.WormChainTrailingSegments)).is_between(13, 21)
		# Default Dune Splicer steering: 10 px/tick, 0.25 accel.
		assert_float(float(dune.WormHeadSpeedPxPerTick)).override_failure_message(
			"Default Dune Splicer speed must be 10 px/tick").is_equal_approx(10.0, 0.001)
		assert_float(float(dune.WormHeadAccelPxPerTickSq)).override_failure_message(
			"Default Dune Splicer accel must be 0.25").is_equal_approx(0.25, 0.001)
		# Sandstorm zone active: 16 px/tick, 0.35 accel.
		world.WorldEvents.StartSandstorm()
		world.WorldEvents.SetSandstormZoneForTest(true)
		for _i in range(3):
			await get_tree().physics_frame
		assert_float(float(dune.WormHeadSpeedPxPerTick)).override_failure_message(
			"Sandstorm Dune Splicer speed must be 16 px/tick").is_equal_approx(16.0, 0.001)
		assert_float(float(dune.WormHeadAccelPxPerTickSq)).override_failure_message(
			"Sandstorm Dune Splicer accel must be 0.35").is_equal_approx(0.35, 0.001)
		world.WorldEvents.StopSandstorm()
		world.WorldEvents.SetSandstormZoneForTest(false)
		for _i in range(3):
			await get_tree().physics_frame
		assert_float(float(dune.WormHeadSpeedPxPerTick)).is_equal_approx(10.0, 0.001)
		dune.queue_free()

	await _clear_entities()
	world.SpawnManager.SpawnMinion("TombCrawlerHead", player.global_position + Vector3(-2.0, 6.0, 0.0))
	for _i in range(4):
		await get_tree().physics_frame
	var tomb: Node = _find_enemy("TombCrawlerHead")
	assert_object(tomb).override_failure_message("Failed to spawn TombCrawlerHead").is_not_null()
	if tomb != null:
		assert_float(float(tomb.WormHeadSpeedPxPerTick)).override_failure_message(
			"Tomb Crawler speed must be 7 px/tick").is_equal_approx(7.0, 0.001)
		assert_float(float(tomb.WormHeadAccelPxPerTickSq)).override_failure_message(
			"Tomb Crawler accel must be 0.10").is_equal_approx(0.10, 0.001)
		tomb.queue_free()

	await _clear_entities()
	await Helper.dispose_world(self, world)
