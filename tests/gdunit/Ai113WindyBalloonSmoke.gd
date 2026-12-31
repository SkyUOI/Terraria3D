extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _spawn_balloon(world: Node, pos: Vector3) -> Node:
	world.SpawnManager.SpawnMinion("WindyBalloon", pos)
	# Freeze the 1-HP balloon synchronously before the next physics tick so a
	# terrain/ceiling collision or ambient tick cannot pop it before assertions.
	var spawned = _find_enemy("WindyBalloon")
	if spawned != null:
		spawned.set_physics_process(false)
	return spawned

func _free_combat() -> void:
	for group in ["enemy", "boss_projectile"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().physics_frame

func test_ai113_windy_balloon_runtime_slave_variants_movement_and_release() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	var ground_pos: Vector3 = player.global_position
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
	await _free_combat()

	var start_pos: Vector3 = ground_pos + Vector3(3.0, 6.0, 0.0)
	var balloon = _spawn_balloon(world, start_pos)
	await get_tree().process_frame
	if balloon == null or not is_instance_valid(balloon):
		balloon = _find_enemy("WindyBalloon")
	assert_object(balloon).override_failure_message("Failed to spawn WindyBalloon").is_not_null()
	if balloon == null:
		await _free_combat()
		await Helper.dispose_world(self, world)
		return
	balloon.set_physics_process(false)
	balloon.global_position = start_pos
	balloon.velocity = Vector3.ZERO
	assert_bool(bool(balloon.IsFlying)).is_true()
	assert_bool(bool(balloon.IsAi113WindyBalloon)).is_true()
	assert_int(int(balloon.Health.MaxHealth)).is_equal(1)
	assert_int(int(balloon.Health.Defense)).is_equal(0)
	assert_int(int(balloon.ContactDamage)).is_equal(0)
	var sprite = balloon.get_node_or_null("Hd2dSprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_594")
		assert_int(int(sprite.SheetColumns)).is_equal(8)

	# Force Pinky (-4) and color frame 2; first tick spawns the tethered slave.
	player.global_position = ground_pos
	balloon.Ai113ForcedVariantForTest = -4
	balloon.Ai113ForcedColorForTest = 2
	balloon.ResetAi113WindyBalloonForTest()
	balloon.AdvanceAi113WindyBalloonForTest(1)
	assert_float(float(balloon.Ai113LocalAi0)).is_equal(1.0)
	assert_float(float(balloon.Ai113Ai1)).is_equal_approx(0.6, 0.001)
	assert_float(float(balloon.Ai113Ai2)).is_equal(2.0)
	assert_int(int(balloon.Ai113SlavesSpawned)).is_equal(1)
	assert_int(int(balloon.Ai113SlaveVariant)).is_equal(-4)
	assert_int(int(balloon.Ai113Direction)).is_equal(-1)
	var slave = balloon.Ai113SlaveNode
	assert_object(slave).override_failure_message("Windy Balloon should spawn a tethered slime").is_not_null()
	if slave != null:
		assert_bool(bool(slave.IsAi113BalloonSlave)).is_true()
		assert_int(int(slave.Ai113BalloonSlaveVariant)).is_equal(-4)
		assert_int(int(slave.Health.MaxHealth)).is_equal(150)
		assert_int(int(slave.Health.Defense)).is_equal(5)
		assert_int(int(slave.ContactDamage)).is_equal(5)
		var slime_model = slave.get_node_or_null("SlimeModel")
		if slime_model != null:
			assert_float(slime_model.scale.x).is_equal_approx(0.6, 0.01)
		var expected_offset := (8.0 - 66.0 * 0.6) * 0.03125
		var actual_offset: float = slave.global_position.y - balloon.global_position.y
		assert_float(actual_offset).override_failure_message(
			"Tethered slave should hang below balloon").is_equal_approx(expected_offset, 0.05)

		# Balloon drifts toward the player and drags the slave with it.
		balloon.global_position = ground_pos + Vector3(3.0, 16.0, 0.0)
		balloon.SetAi113WindyBalloonStateForTest(1.0, 0.6, 2.0, Vector3.ZERO, -1)
		player.global_position = ground_pos
		var start_x: float = balloon.global_position.x
		balloon.AdvanceAi113WindyBalloonForTest(5)
		assert_float(float(balloon.Ai113VelocityPx.x)).override_failure_message(
			"Balloon should accelerate left toward player").is_less(0.0)
		assert_float(balloon.global_position.x).is_less(start_x)
		var offset_after: float = slave.global_position.y - balloon.global_position.y
		assert_float(offset_after).is_equal_approx(expected_offset, 0.05)
		assert_float(absf(slave.global_position.x - balloon.global_position.x)).is_less(0.05)

		# If the slave disappears, the balloon falls back to wind drift.
		slave.queue_free()
		await get_tree().process_frame
		assert_bool(bool(balloon.Ai113SlaveActive)).is_false()
		balloon.SetAi113WindyBalloonStateForTest(1.0, 0.6, 2.0, Vector3.ZERO, 1)
		balloon.AdvanceAi113WindyBalloonForTest(1)
		assert_float(float(balloon.Ai113VelocityPx.y)).is_equal_approx(0.2, 0.001)

	# A second balloon releases its slave when killed by damage.
	balloon.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	var balloon2 = _spawn_balloon(world, ground_pos + Vector3(4.0, 7.0, 0.0))
	await get_tree().process_frame
	if balloon2 == null or not is_instance_valid(balloon2):
		balloon2 = _find_enemy("WindyBalloon")
	assert_object(balloon2).is_not_null()
	if balloon2 != null:
		balloon2.set_physics_process(false)
		balloon2.global_position = ground_pos + Vector3(4.0, 7.0, 0.0)
		balloon2.Ai113ForcedVariantForTest = 0
		balloon2.Ai113ForcedColorForTest = 6
		balloon2.ResetAi113WindyBalloonForTest()
		balloon2.AdvanceAi113WindyBalloonForTest(1)
		var slave2 = balloon2.Ai113SlaveNode
		assert_object(slave2).is_not_null()
		if slave2 != null:
			assert_bool(bool(slave2.IsAi113BalloonSlave)).is_true()
			assert_int(int(slave2.Health.MaxHealth)).is_equal(25)
			assert_int(int(slave2.Health.Defense)).is_equal(2)
			assert_int(int(slave2.ContactDamage)).is_equal(7)
			balloon2.TakeDamage(1, Vector3.RIGHT, 0.0, 0)
			assert_bool(bool(slave2.IsAi113BalloonSlave)).override_failure_message(
				"Killing balloon should release tethered slime").is_false()
			var slave_ai = slave2.get_node_or_null("Ai")
			if slave_ai != null:
				assert_bool(slave_ai.is_physics_processing()).is_true()

	await _free_combat()
	await Helper.dispose_world(self, world)
