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

func test_ai095_mini_star_cell_stats_damping_and_transform_to_big() -> void:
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
	var arena: Vector3 = player.global_position + Vector3(0.0, 60.0, 0.0)
	var cell = world.SpawnManager.SpawnLunarEnemy("StardustCellSmall", arena, "StardustPillar")
	assert_object(cell).override_failure_message("Failed to spawn StardustCellSmall").is_not_null()
	if cell == null:
		await Helper.dispose_world(self, world)
		return
	cell.set_physics_process(false)
	assert_bool(bool(cell.IsAi095StardustCellSmall)).is_true()
	assert_str(str(cell.TypeId)).is_equal("StardustCellSmall")
	assert_str(str(cell.PillarTypeId)).is_equal("StardustPillar")
	assert_int(int(cell.Health.MaxHealth)).is_equal(300)
	assert_int(int(cell.Health.Defense)).is_equal(0)
	assert_int(int(cell.ContactDamage)).is_equal(70)
	var sprite = cell.get_node_or_null("Hd2dSprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_406")
		assert_int(int(sprite.TotalFrames)).is_equal(2)

	# Runtime AI_095 first tick: speed 5 -> 4.7025, move +X, scale 1.001.
	cell.ResetLunarAi095StateForTest(Vector3(5.0, 0.0, 0.0), 0.0)
	var start: Vector3 = cell.global_position
	cell.AdvanceLunarAi095ForTest(1)
	assert_float(float(cell.Ai095Ai0)).is_equal(1.0)
	assert_float(cell.Ai095VelocityPx.x).override_failure_message(
		"Mini Star Cell speed 5 should damp 0.95 then 0.99 = 4.7025").is_equal_approx(4.7025, 0.002)
	assert_float(float(cell.Ai095Scale)).is_equal_approx(1.001, 0.0002)
	assert_float(float(cell.Ai095RotationRadians)).is_equal_approx(0.47025, 0.002)
	assert_float(cell.global_position.x).is_greater(start.x)
	assert_float(cell.global_position.y).is_equal_approx(start.y, 0.0001)

	# Transform at ai[0] 300 into StardustCellBig and preserve 50% health.
	cell.Health.CurrentHealth = 150
	cell.ResetLunarAi095StateForTest(Vector3.ZERO, 299.0)
	var transform_pos: Vector3 = cell.global_position
	cell.AdvanceLunarAi095ForTest(1)
	assert_bool(cell.is_queued_for_deletion()).override_failure_message(
		"Mini Star Cell should despawn on AI_095 transform").is_true()
	assert_int(int(cell.Ai095TransformCount)).is_equal(1)
	var big: Node = _find_lunar("StardustCellBig")
	assert_object(big).override_failure_message(
		"AI_095 should spawn StardustCellBig at 300 ticks").is_not_null()
	if big != null:
		assert_str(str(big.PillarTypeId)).is_equal("StardustPillar")
		assert_float(big.global_position.distance_to(transform_pos)).is_less(0.001)
		assert_int(int(big.Health.MaxHealth)).is_equal(300)
		assert_int(int(big.Health.CurrentHealth)).override_failure_message(
			"Transform should preserve health ratio (150/300)").is_equal(150)

	await _free_lunar()
	await Helper.dispose_world(self, world)
