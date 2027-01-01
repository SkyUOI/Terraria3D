extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_wraith() -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == "Wraith":
			return node
	return null

func test_wraith_ai022_real_scene() -> void:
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
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame
	var ground_pos: Vector3 = player.global_position
	var arena: Vector3 = ground_pos + Vector3(0.0, 30.0, 0.0)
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
	world.WorldEvents.HardmodeOverrideForTest = 1
	await get_tree().process_frame
	await get_tree().process_frame
	world.SpawnManager.MaxSpawns = 200

	world.SpawnManager.SpawnWraith(arena)
	await get_tree().process_frame
	await get_tree().process_frame
	var wraith: Node = _find_wraith()
	assert_object(wraith).override_failure_message("Failed to spawn Wraith").is_not_null()
	if wraith == null:
		await Helper.dispose_world(self, world)
		return
	wraith.set_physics_process(false)
	assert_bool(bool(wraith.IsWraithAi022)).is_true()
	assert_int(int(wraith.Health.MaxHealth)).is_equal(160)
	assert_int(int(wraith.Health.Defense)).is_equal(16)
	assert_int(int(wraith.ContactDamage)).is_equal(65)
	assert_bool(bool(wraith.IsFlying)).is_true()
	assert_int(int(wraith.collision_mask)).is_equal(0)
	assert_float(float(wraith.Health.KnockbackResistance)).is_equal_approx(0.3, 0.001)
	var sprite = wraith.get_node_or_null("Hd2dSprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_82")
		assert_int(int(sprite.TotalFrames)).is_equal(4)

	wraith.global_position = arena
	player.global_position = arena + Vector3(4.0, 0.0, 0.0)
	wraith.ResetWraithAi022StateForTest()
	wraith.SetWraithAi022CycleForTest(0.0)
	wraith.SetWraithAi022AnchorForTest(arena)
	wraith.SetWraithAi022VelocityForTest(Vector3.ZERO)
	wraith.SetWraithAi022HeadingForTest(1.0, 0.0)
	wraith.SetWraithAi022DirectionYForTest(-1)
	wraith.AdvanceWraithAi022ForTest(1)
	assert_float(float(wraith.WraithAi022Cycle)).is_equal(1.0)
	assert_bool(bool(wraith.WraithAi022Idle)).is_false()
	assert_bool(bool(wraith.WraithAi022NoSolidAhead)).override_failure_message(
		"Open air scan should report no solid ahead").is_true()
	assert_float(float(wraith.WraithAi022VelocityPx.x)).is_equal_approx(0.1, 0.001)
	assert_float(float(wraith.WraithAi022VelocityPx.y)).override_failure_message(
		"Wraith target-above open-air fall+steer should be -0.09, got %f" % float(wraith.WraithAi022VelocityPx.y)).is_equal_approx(-0.09, 0.001)
	var moved_to: Vector3 = wraith.global_position
	assert_float(moved_to.x).is_greater(arena.x)

	# Cycle 60 flip reaches -200 and reverses horizontal momentum.
	wraith.global_position = arena
	player.global_position = arena + Vector3(4.0, 0.0, 0.0)
	wraith.ResetWraithAi022StateForTest()
	wraith.SetWraithAi022AnchorForTest(arena)
	wraith.SetWraithAi022CycleForTest(59.0)
	wraith.SetWraithAi022VelocityForTest(Vector3(1.0, 0.0, 0.0))
	wraith.SetWraithAi022HeadingForTest(1.0, 0.0)
	wraith.SetWraithAi022DirectionYForTest(-1)
	wraith.AdvanceWraithAi022ForTest(1)
	assert_float(float(wraith.WraithAi022Cycle)).is_equal(-200.0)
	assert_float(float(wraith.WraithAi022VelocityPx.x)).is_equal_approx(-0.95, 0.001)

	# Negative cycle retreats facing away from the player.
	wraith.global_position = arena
	wraith.ResetWraithAi022StateForTest()
	wraith.SetWraithAi022AnchorForTest(arena)
	wraith.SetWraithAi022CycleForTest(-1.0)
	wraith.SetWraithAi022VelocityForTest(Vector3.ZERO)
	wraith.SetWraithAi022HeadingForTest(1.0, 0.0)
	wraith.SetWraithAi022DirectionYForTest(-1)
	wraith.AdvanceWraithAi022ForTest(1)
	assert_float(float(wraith.WraithAi022Cycle)).is_equal(0.0)
	assert_int(int(wraith.WraithAi022FacingSign)).is_equal(-1)
	assert_float(float(wraith.WraithAi022Heading.x)).is_equal(-1.0)
	assert_float(float(wraith.WraithAi022VelocityPx.x)).is_equal_approx(-0.1, 0.001)

	# Knockback folds into AI_022 velocity and resets the anchor cycle.
	wraith.ResetWraithAi022StateForTest()
	wraith.SetWraithAi022CycleForTest(40.0)
	wraith.SetWraithAi022VelocityForTest(Vector3.ZERO)
	wraith.TakeDamage(1, Vector3(1.0, 0.0, 0.0), 4.0, 0)
	assert_float(float(wraith.WraithAi022Cycle)).is_equal(0.0)
	assert_float(float(wraith.WraithAi022VelocityPx.length())).is_greater(0.01)

	await Helper.dispose_world(self, world)
