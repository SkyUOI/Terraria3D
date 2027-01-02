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
	for projectile in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(projectile):
			projectile.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame

func test_ai_despawn_clock_awake_active_and_ghost_integration() -> void:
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
	await get_tree().process_frame
	await get_tree().process_frame
	world.SpawnManager.MaxSpawns = 200

	# AI_009 HomingSphere: awake rectangle resets timeLeft to 750 and clears the flag.
	var arena: Vector3 = player.global_position + Vector3(0.0, 20.0, 0.0)
	world.SpawnManager.SpawnMinion("BurningSphere", arena)
	await get_tree().process_frame
	await get_tree().process_frame
	var sphere: Node = _find_enemy("BurningSphere")
	assert_object(sphere).override_failure_message("Failed to spawn BurningSphere").is_not_null()
	if sphere != null:
		sphere.set_physics_process(false)
		sphere.global_position = arena
		player.global_position = arena + Vector3(1.0, -0.8, 0.0)
		sphere.ResetHomingShotStateForTest()
		sphere.SetAiDespawnClockForTest(10, true)
		sphere.AdvanceHomingShotForTest(1)
		assert_int(int(sphere.AiDespawnTimeLeft)).override_failure_message(
			"Awake reset must set 750 then decrement to 749").is_equal(749)
		assert_bool(bool(sphere.AiDespawnEncouraged)).is_false()
		assert_bool(bool(sphere.AiDespawnRemoved)).is_false()

		# Outside awake (~31.5wu) but inside active 126wu: EncourageDespawn(100)
		# keeps lower timeLeft, awake reset does not clear flag, decrements to 4.
		player.global_position = sphere.global_position + Vector3(50.0, -0.8, 0.0)
		sphere.SetAiDespawnClockForTest(5, false)
		sphere.AdvanceHomingShotForTest(1)
		assert_int(int(sphere.AiDespawnTimeLeft)).override_failure_message(
			"Outside awake inside active should decrement timeLeft").is_equal(4)
		assert_bool(bool(sphere.AiDespawnEncouraged)).override_failure_message(
			"EncourageDespawn(100) should flag despawn when awake reset is inactive").is_true()
		assert_bool(bool(sphere.AiDespawnRemoved)).is_false()

		# timeLeft <= 0 while still inside active range does not remove the enemy.
		player.global_position = sphere.global_position + Vector3(50.0, -0.8, 0.0)
		sphere.SetAiDespawnClockForTest(0, true)
		sphere.AdvanceHomingShotForTest(1)
		assert_bool(bool(sphere.AiDespawnRemoved)).is_false()
		assert_bool(sphere.is_queued_for_deletion()).is_false()

		# Outside 126wu active range with timeLeft <= 0 removes the enemy.
		player.global_position = sphere.global_position + Vector3(140.0, -0.8, 0.0)
		sphere.SetAiDespawnClockForTest(0, true)
		sphere.AdvanceHomingShotForTest(1)
		assert_bool(bool(sphere.AiDespawnRemoved)).override_failure_message(
			"timeLeft<=0 outside active range must despawn").is_true()
		assert_bool(sphere.is_queued_for_deletion()).is_true()

	# AI_022 Ghost far branch calls EncourageDespawn(10) and uses the same clock.
	await _clear_entities()
	world.SpawnManager.SpawnMinion("Ghost", arena)
	await get_tree().process_frame
	await get_tree().process_frame
	var ghost: Node = _find_enemy("Ghost")
	assert_object(ghost).override_failure_message("Failed to spawn Ghost").is_not_null()
	if ghost != null:
		ghost.set_physics_process(false)
		ghost.global_position = arena
		ghost.ResetAi022StateForTest()
		ghost.SetAi022Ai3ForTest(0.0)
		ghost.ResetAiDespawnClockForTest()
		player.global_position = ghost.global_position + Vector3(100.0, -0.8, 0.0)
		ghost.AdvanceAi022ForTest(1)
		assert_bool(bool(ghost.AiDespawnEncouraged)).override_failure_message(
			"Far Ghost should call EncourageDespawn(10)").is_true()
		assert_int(int(ghost.AiDespawnTimeLeft)).override_failure_message(
			"EncourageDespawn(10) then CheckActive decrement should yield 9").is_equal(9)
		assert_bool(bool(ghost.AiDespawnRemoved)).is_false()

		player.global_position = ghost.global_position + Vector3(140.0, -0.8, 0.0)
		ghost.SetAiDespawnClockForTest(0, true)
		ghost.AdvanceAi022ForTest(1)
		assert_bool(bool(ghost.AiDespawnRemoved)).override_failure_message(
			"Ghost outside active range with timeLeft<=0 should be removed").is_true()
		assert_bool(ghost.is_queued_for_deletion()).is_true()

	await get_tree().process_frame
	await Helper.dispose_world(self, world)
