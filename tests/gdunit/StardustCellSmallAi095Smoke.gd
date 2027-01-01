extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_lunar(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("lunar_enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _free_lunar() -> void:
	for node in get_tree().get_nodes_in_group("lunar_enemy"):
		if is_instance_valid(node):
			node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func test_ai095_cell_collision_dust_ring_scale_and_rotation() -> void:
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
	player.Health = 1000000
	player.HealthMax = 1000000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await _free_lunar()

	var arena: Vector3 = player.global_position + Vector3(0.0, 40.0, 0.0)
	var cell = world.SpawnManager.SpawnLunarEnemy("StardustCellSmall", arena, "StardustPillar")
	assert_object(cell).override_failure_message("Failed to spawn StardustCellSmall").is_not_null()
	if cell == null:
		await Helper.dispose_world(self, world)
		return
	cell.set_physics_process(false)
	assert_int(int(cell.collision_mask)).override_failure_message(
		"AI_095 noTileCollide=false should enable terrain collision").is_equal(1)

	# Scale 1.001 and rotation 0.47025 applied to node transform after tick 1.
	cell.ResetLunarAi095StateForTest(Vector3(5.0, 0.0, 0.0), 0.0)
	cell.AdvanceLunarAi095ForTest(1)
	assert_float(float(cell.Ai095Scale)).is_equal_approx(1.001, 0.0002)
	assert_float(float(cell.scale.x)).override_failure_message(
		"Vanilla scale growth should apply to visual transform").is_equal_approx(1.001, 0.0002)
	assert_float(float(cell.rotation.z)).override_failure_message(
		"AI_095 rotation += velocity.X*0.1 should apply to node transform").is_equal_approx(0.47025, 0.002)

	# ai0 > 20 emits dust ring rolls; total grows deterministically over attempts.
	cell.ResetLunarAi095StateForTest(Vector3.ZERO, 20.0)
	for _i in range(160):
		if int(cell.Ai095DustSpawnedTotal) > 0:
			break
		cell.AdvanceLunarAi095ForTest(1)
	assert_int(int(cell.Ai095DustSpawnedTotal)).override_failure_message(
		"Dust ring for ai0>20 should emit dust 226 events").is_greater(0)
	assert_bool(int(cell.Ai095DustBurstTicks) > 0).is_true()

	# Terrain collision: spawn near the player floor, fall down; MoveAndCollide
	# must stop/reflect instead of passing through the voxel floor.
	await _free_lunar()
	cell = world.SpawnManager.SpawnLunarEnemy("StardustCellSmall",
		player.global_position + Vector3(0.0, 2.5, 0.0), "StardustPillar")
	assert_object(cell).is_not_null()
	if cell != null:
		cell.ResetLunarAi095StateForTest(Vector3(0.0, -10.0, 0.0), 0.0)
		for _i in range(45):
			await get_tree().physics_frame
			if not is_instance_valid(cell):
				break
		if is_instance_valid(cell):
			assert_float(cell.global_position.y).override_failure_message(
				"Falling Mini Star Cell should collide with the floor, not tunnel through").is_greater(
				player.global_position.y - 0.6)

	await _free_lunar()
	await Helper.dispose_world(self, world)
