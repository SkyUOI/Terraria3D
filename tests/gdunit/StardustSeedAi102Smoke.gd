extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_lunar(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("lunar_enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _find_orbs() -> Array:
	var result: Array = []
	for node in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.SpriteName) == "Projectile_539":
			result.append(node)
	return result

func _clear_projectiles() -> void:
	for node in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(node):
			node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func test_ai102_stardust_seed_parent_follow_shift_launch_and_no_homing() -> void:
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
	player.set_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await _clear_projectiles()

	var arena: Vector3 = player.global_position + Vector3(0.0, 30.0, 0.0)
	var invader = world.SpawnManager.SpawnLunarEnemy("StardustFlowInvader", arena, "StardustPillar")
	assert_object(invader).override_failure_message("Failed to spawn StardustFlowInvader").is_not_null()
	if invader == null:
		await Helper.dispose_world(self, world)
		return
	invader.set_physics_process(false)
	invader.SetLunarAi096StateForTest(69.0, Vector3.ZERO)
	invader.AdvanceLunarAi096ForTest(1)
	var orbs := _find_orbs()
	assert_int(orbs.size()).override_failure_message(
		"Flow Invader should spawn Projectile_539 at ai0=70").is_equal(1)
	if orbs.size() > 0:
		var orb = orbs[0]
		assert_bool(bool(orb.VanillaProjectile539)).is_true()
		assert_object(orb.ParentEntity).is_same(invader)
		assert_float(float(orb.HomingDelaySeconds)).is_equal_approx(0.0, 0.001)
		assert_float(float(orb.HomingTargetSpeed)).is_equal_approx(0.0, 0.001)
		assert_float(float(orb.HomingTurnRatePerSecond)).is_equal_approx(0.0, 0.001)
		# Before tick 210 velocity follows parent 407 + projectile starts immediately
		# steering by .15/.075 px/tick; no homing one-shot speed yet.
		await get_tree().physics_frame
		await get_tree().physics_frame
		assert_bool(int(orb.Vanilla539Ai0) >= 1).override_failure_message(
			"AI_102 ai0 should advance each physics tick").is_true()
		assert_bool(bool(orb.Vanilla539Launched)).is_false()
	await _clear_projectiles()

	# Direct AI_102 follow: projectile placed left of a moving parent, zero initial
	# velocity. Parent follow shift moves projectile with the parent, and sign
	# acceleration adds positive X velocity toward the parent.
	var px := 0.03125
	var parent_pos: Vector3 = arena + Vector3(0.0, 0.0, -2.0)
	invader.global_position = parent_pos
	var origin: Vector3 = parent_pos + Vector3(-1.0, 0.0, 0.0)
	var seed = world.SpawnManager.SpawnHostileProjectile(
		origin, Vector3.ZERO, Color(0.55, 0.9, 0.75), 60, 0.35, 10.0,
		player, "Projectile_539", 4, px, 15.0, false, "StardustFlowInvader", invader)
	assert_object(seed).is_not_null()
	if seed != null:
		seed.VanillaProjectile539 = true
		seed.ParentEntity = invader
		var vel_deadline: int = Engine.get_physics_frames() + 8
		while Engine.get_physics_frames() < vel_deadline and float(seed.Vanilla539VelocityXPx) <= 0.0:
			await get_tree().physics_frame
		assert_float(float(seed.Vanilla539VelocityXPx)).override_failure_message(
			"Seed should accelerate +X toward parent 407").is_greater(0.0)
		var before_move: Vector3 = seed.global_position
		invader.global_position += Vector3(0.5, 0.0, 0.0)
		var shift_deadline: int = Engine.get_physics_frames() + 6
		while Engine.get_physics_frames() < shift_deadline and (seed.global_position as Vector3).x - before_move.x < 0.35:
			await get_tree().physics_frame
		assert_float((seed.global_position as Vector3).x - before_move.x).override_failure_message(
			"Seed should inherit parent 407 per-tick position shift (0.5 world X)").is_greater(0.35)

		# Reach launch tick 210: velocity snaps to 16px/tick (30 world/s in 3D).
		var launch_deadline: int = Engine.get_physics_frames() + 240
		while Engine.get_physics_frames() < launch_deadline and is_instance_valid(seed) and not bool(seed.Vanilla539Launched):
			await get_tree().physics_frame
		if is_instance_valid(seed):
			assert_bool(bool(seed.Vanilla539Launched)).override_failure_message(
				"Projectile 539 must launch at ai0==210").is_true()
			assert_int(int(seed.Vanilla539Ai0)).is_equal(210)
			assert_float(seed.Velocity.length()).override_failure_message(
				"Launch speed should be 16px/tick = 30 world/s").is_equal_approx(30.0, 1.5)

	await _clear_projectiles()
	await Helper.dispose_world(self, world)
