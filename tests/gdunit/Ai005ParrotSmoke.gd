extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_parrot() -> Node:
	for node in get_tree().get_nodes_in_group("pirate_enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and int(node.NpcId) == 252:
			return node
	return null

func test_parrot_ai005_real_scene() -> void:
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
	for projectile in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(projectile):
			projectile.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame
	var ground_pos: Vector3 = player.global_position
	var arena: Vector3 = ground_pos + Vector3(0.0, 20.0, 0.0)
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.set_process(false)
	player.velocity = Vector3.ZERO
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame

	var events = world.WorldEvents
	var parrot = events.SpawnPirateEnemyForTest(252, arena)
	assert_object(parrot).override_failure_message("Failed to spawn Parrot 252").is_not_null()
	if parrot == null:
		await Helper.dispose_world(self, world)
		return
	parrot.set_physics_process(false)
	assert_bool(bool(parrot.IsFlying)).is_true()
	assert_bool(bool(parrot.IsParrotAi005)).is_true()
	assert_int(int(parrot.collision_mask)).is_equal(1)
	assert_int(int(parrot.Health.MaxHealth)).is_equal(100)
	assert_int(int(parrot.Health.Defense)).is_equal(12)
	assert_int(int(parrot.ContactDamage)).is_equal(80)
	assert_float(float(parrot.Health.KnockbackResistance)).is_equal_approx(0.3, 0.001)
	var sprite = parrot.get_node_or_null("Hd2dSprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_252")
		assert_int(int(sprite.TotalFrames)).is_equal(5)

	# Open-air target right at same center height: fast 6/.1 steering.
	player.global_position = arena + Vector3(6.0, -0.85, 0.0)
	parrot.global_position = arena
	parrot.RefreshParrotAi005TargetForTest()
	parrot.ResetParrotAi005StateForTest()
	parrot.AdvanceParrotAi005ForTest(1)
	var v: Vector3 = parrot.ParrotAi005VelocityPx
	assert_float(v.x).override_failure_message(
		"Parrot LOS target should accelerate +0.1 px/tick, got %f" % v.x).is_equal_approx(0.1, 0.001)
	assert_float(absf(v.y)).is_less(0.001)
	assert_float(absf(v.z)).is_less(0.001)
	assert_float(float(parrot.ParrotAi005RotationRadians)).is_equal_approx(-PI * 0.5, 0.001)
	assert_float(parrot.global_position.x - arena.x).is_equal_approx(0.1 * 0.03125, 0.002)

	# Steering repeats to max speed 6 px/tick while approaching a far target.
	player.global_position = arena + Vector3(30.0, -0.85, 0.0)
	parrot.RefreshParrotAi005TargetForTest()
	parrot.AdvanceParrotAi005ForTest(70)
	v = parrot.ParrotAi005VelocityPx
	assert_float(v.x).is_between(5.8, 6.2)
	assert_float(parrot.global_position.x).is_greater(arena.x + 1.0)
	assert_int(int(parrot.ParrotAi005Ticks)).is_greater(70)

	# Missing target uses slow 2/.01 steering and never despawns during day.
	parrot.global_position = arena
	parrot.ResetParrotAi005StateForTest()
	parrot.SetParrotAi005TargetForTest(null)
	parrot.AdvanceParrotAi005ForTest(1)
	v = parrot.ParrotAi005VelocityPx
	assert_float(v.x).is_equal_approx(0.01, 0.0005)
	assert_float(v.y).is_equal_approx(0.01, 0.0005)
	assert_bool(is_instance_valid(parrot) and not parrot.is_queued_for_deletion()).is_true()

	# Knockback folds into AI_005 velocity and does not duplicate display velocity.
	parrot.ResetParrotAi005StateForTest()
	parrot.SetParrotAi005VelocityForTest(Vector3.ZERO)
	parrot.TakeDamage(1, Vector3(1.0, 0.0, 0.0), 4.0, 0)
	var kb: Vector3 = parrot.ParrotAi005VelocityPx
	assert_float(kb.x).override_failure_message(
		"Knockback should fold into AI_005 velocity, got %f" % kb.x).is_greater(0.1)
	assert_float(kb.y).is_equal_approx(0.0, 0.001)
	assert_float(kb.z).is_equal_approx(0.0, 0.001)

	var alive = _find_parrot()
	assert_object(alive).is_not_null()
	await Helper.dispose_world(self, world)
