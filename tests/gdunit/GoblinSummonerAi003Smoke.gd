extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _fill_box(tool, from: Vector3i, to: Vector3i, value: int) -> void:
	for x in range(from.x, to.x + 1):
		for y in range(from.y, to.y + 1):
			for z in range(from.z, to.z + 1):
				tool.set_voxel(Vector3i(x, y, z), value)

func _wait_for_ray_hit(world: Node, from: Vector3, to: Vector3, want_hit: bool,
		max_ms: int = 20000) -> bool:
	var deadline := Time.get_ticks_msec() + max_ms
	while Time.get_ticks_msec() < deadline:
		await get_tree().process_frame
		var space: PhysicsDirectSpaceState3D = (world as Node3D).get_world_3d().direct_space_state
		var hit: Dictionary = space.intersect_ray(PhysicsRayQueryParameters3D.create(from, to))
		if (hit.size() > 0) == want_hit:
			return true
		await get_tree().create_timer(0.05).timeout
	return false

func test_ai003_goblin_summoner_runtime_movement_air_flight_and_difficulty_stats() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.SpawnManager.MaxSpawns = 200
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 1000000
	player.HealthMax = 1000000
	player.set_physics_process(false)
	player.set_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(0.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame

	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var arena_world: Vector3 = player.global_position + Vector3(0.0, 20.0, 0.0)
	player.global_position = arena_world
	for _f in range(4):
		await get_tree().process_frame
		await get_tree().physics_frame
	var local_anchor: Vector3 = terrain.to_local(arena_world)
	var cx := floori(local_anchor.x)
	var cz := floori(local_anchor.z)
	var fy := floori(local_anchor.y)
	var stone: int = world.GetBlockModel("Stone")
	_fill_box(tool, Vector3i(cx - 10, fy - 1, cz - 7), Vector3i(cx + 10, fy, cz + 7), stone)
	_fill_box(tool, Vector3i(cx - 10, fy + 1, cz - 7), Vector3i(cx + 10, fy + 8, cz + 7), 0)
	for _f in range(4):
		await get_tree().process_frame
		await get_tree().physics_frame
	var top_center: Vector3 = terrain.to_global(Vector3(cx + 0.5, fy + 1.0, cz + 0.5))
	player.global_position = top_center + Vector3(0.0, 1.0, 1.0)
	var floor_probe: Vector3 = top_center + Vector3(0.0, 1.0, 0.0)
	assert_bool(await _wait_for_ray_hit(world, floor_probe,
		floor_probe - Vector3(0.0, 1.4, 0.0), true)).override_failure_message(
		"Arena floor collision mesh did not appear").is_true()
	await get_tree().process_frame
	await get_tree().physics_frame

	world.SpawnManager.SpawnMinion("GoblinSummoner",
		top_center + Vector3(0.0, 1.0, 0.0))
	var summoner: Node = null
	for _i in range(60):
		await get_tree().physics_frame
		summoner = _find_enemy("GoblinSummoner")
		if summoner != null and is_instance_valid(summoner) and bool(summoner.Ai003Grounded):
			break
	assert_object(summoner).is_not_null()
	if summoner == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(bool(summoner.Ai003Grounded)).override_failure_message(
		"Goblin Summoner did not land").is_true()
	assert_bool(bool(summoner.IsAi003Fighter)).is_true()
	assert_bool(bool(summoner.Ai003HasGoblinSummoner)).is_true()
	assert_float(float(summoner.Ai003BaseMaxSpeedPx)).is_equal_approx(1.0, 0.001)

	# Real physics ground chase moves toward the player with 1 px/tick max speed.
	summoner.set_physics_process(false)
	player.global_position = summoner.global_position + Vector3(3.0, 0.0, 0.0)
	summoner.SetGoblinSummonerStateForTest(0, 0)
	var start_pos: Vector3 = summoner.global_position
	summoner.set_physics_process(true)
	for _f in range(30):
		await get_tree().physics_frame
	summoner.set_physics_process(false)
	assert_int(int(summoner.GoblinSummonerState)).is_equal(0)
	assert_float(summoner.global_position.x).override_failure_message(
		"Ground chase should move toward target").is_greater(start_pos.x + 0.05)
	assert_bool(bool(summoner.Ai003Grounded)).is_true()

	# Difficulty-scaled ground KB resistance and defense transitions.
	world.SetWorldDifficulty("Classic")
	summoner.SetGoblinSummonerStateForTest(0, 0)
	assert_int(int(summoner.Health.Defense)).is_equal(26)
	assert_float(float(summoner.Health.KnockbackResistance)).is_equal_approx(0.65, 0.001)
	world.SetWorldDifficulty("Expert")
	summoner.SetGoblinSummonerStateForTest(0, 0)
	assert_float(float(summoner.Health.KnockbackResistance)).is_equal_approx(0.685, 0.001)
	world.SetWorldDifficulty("Master")
	summoner.SetGoblinSummonerStateForTest(0, 0)
	assert_float(float(summoner.Health.KnockbackResistance)).is_equal_approx(0.72, 0.001)
	summoner.SetGoblinSummonerStateForTest(1, 0)
	assert_int(int(summoner.Health.Defense)).is_equal(36)
	assert_float(float(summoner.Health.KnockbackResistance)).is_equal(1.0)
	summoner.SetGoblinSummonerStateForTest(-1, 0)
	assert_int(int(summoner.Health.Defense)).is_equal(28)

	# Air ascend uses noGravity/noTileCollide free translation upward.
	world.SetWorldDifficulty("Classic")
	summoner.SetGoblinSummonerStateForTest(-2, 0)
	player.global_position = summoner.global_position + Vector3(0.0, 0.0, 0.0)
	var ascend_start: Vector3 = summoner.global_position
	summoner.set_physics_process(true)
	for _f in range(25):
		await get_tree().physics_frame
	summoner.set_physics_process(false)
	assert_int(int(summoner.GoblinSummonerState)).is_equal(-2)
	assert_float(summoner.global_position.y).override_failure_message(
		"Ascend state should rise with noGravity/noTileCollide").is_greater(ascend_start.y + 0.2)

	await Helper.dispose_world(self, world)
