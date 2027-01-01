extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_orbs() -> Array:
	var result: Array = []
	for node in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.SpriteName) == "Projectile_574":
			result.append(node)
	return result

func _find_576() -> Array:
	var result: Array = []
	for node in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and bool(node.get("Vanilla576Marker")):
			result.append(node)
	return result

func _clear_projectiles() -> void:
	for node in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(node):
			node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func test_ai102_nebula_orb_parent_follow_kill_and_576_cycle() -> void:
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
	player.velocity = Vector3.ZERO
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await _clear_projectiles()

	var arena: Vector3 = player.global_position + Vector3(0.0, 12.0, 0.0)
	var brain = world.SpawnManager.SpawnLunarEnemy("NebulaBrain", arena, "NebulaPillar")
	assert_object(brain).override_failure_message("Failed to spawn NebulaBrain").is_not_null()
	if brain == null:
		await Helper.dispose_world(self, world)
		return
	brain.set_physics_process(false)

	# Spawn real Projectile 574 through AI_097 localAI2=60 and verify vanilla mode.
	brain.SetLunarAi097StateForTest(0.0, 0.0, 59.0, Vector3.ZERO, 1)
	brain.AdvanceLunarAi097ForTest(1)
	var orbs := _find_orbs()
	assert_int(orbs.size()).is_equal(1)
	if orbs.size() > 0:
		var orb = orbs[0]
		assert_bool(bool(orb.VanillaProjectile574)).is_true()
		assert_object(orb.ParentEntity).is_same(brain)
		assert_float(float(orb.HomingDelaySeconds)).is_equal_approx(0.0, 0.001)
		assert_float(float(orb.HomingTargetSpeed)).is_equal_approx(0.0, 0.001)
		assert_float(float(orb.HomingTurnRatePerSecond)).is_equal_approx(0.0, 0.001)
		await get_tree().physics_frame
		await get_tree().physics_frame
		assert_bool(int(orb.Vanilla574Ai0) >= 1).override_failure_message(
			"AI_102 ai0 should advance each tick").is_true()
	await _clear_projectiles()

	# Direct 574 follows parent movement shift and accelerates toward parent.
	var px := 0.03
	var parent_pos: Vector3 = arena
	brain.global_position = parent_pos
	var origin: Vector3 = parent_pos + Vector3(-1.0, 0.0, 0.0)
	var seed = world.SpawnManager.SpawnHostileProjectile(
		origin, Vector3.ZERO, Color(0.7, 0.3, 0.9), 65, 0.35, 10.0,
		player, "Projectile_574", 2, px, 8.0, true, "NebulaBrain", brain)
	assert_object(seed).is_not_null()
	if seed != null:
		seed.VanillaProjectile574 = true
		seed.ParentEntity = brain
		var vel_deadline: int = Engine.get_physics_frames() + 8
		while Engine.get_physics_frames() < vel_deadline and float(seed.Vanilla574VelocityXPx) <= 0.0:
			await get_tree().physics_frame
		assert_float(float(seed.Vanilla574VelocityXPx)).override_failure_message(
			"Orb should accelerate +X toward parent Nebula Brain").is_greater(0.0)
		var before_move: Vector3 = seed.global_position
		brain.global_position += Vector3(0.5, 0.0, 0.0)
		var shift_deadline: int = Engine.get_physics_frames() + 6
		while Engine.get_physics_frames() < shift_deadline and (seed.global_position as Vector3).x - before_move.x < 0.35:
			await get_tree().physics_frame
		assert_float((seed.global_position as Vector3).x - before_move.x).override_failure_message(
			"Orb should inherit Nebula Brain per-tick position shift").is_greater(0.35)

		# At ai0 180 the orb fires a 576 hazard toward the player and resets ai0.
		var fire_deadline: int = Engine.get_physics_frames() + 210
		while Engine.get_physics_frames() < fire_deadline and is_instance_valid(seed) and int(seed.Vanilla574ShotsFired) == 0:
			await get_tree().physics_frame
		if is_instance_valid(seed):
			assert_int(int(seed.Vanilla574ShotsFired)).override_failure_message(
				"Projectile 574 should fire Projectile 576 at ai0==180").is_equal(1)
			assert_int(int(seed.Vanilla574Ai0)).is_less_equal(8)
		var fired := _find_576()
		assert_int(fired.size()).is_greater_equal(1)
		if fired.size() > 0:
			var shot = fired[0]
			assert_int(int(shot.Damage)).is_equal(65)
			assert_float(float(shot.LifeSeconds)).is_equal_approx(10.0, 0.01)
			# 8px/tick * (extraUpdates2 + 1) = 24px/tick at 0.03 world/px.
			assert_float(shot.Velocity.length()).is_equal_approx(
				8.0 * 3.0 * px * 60.0, 3.0)

	# Parent loss kills the orb immediately.
	await _clear_projectiles()
	brain.global_position = parent_pos
	var doomed = world.SpawnManager.SpawnHostileProjectile(
		origin, Vector3.ZERO, Color(0.7, 0.3, 0.9), 65, 0.35, 10.0,
		player, "Projectile_574", 2, px, 8.0, true, "NebulaBrain", brain)
	if doomed != null:
		doomed.VanillaProjectile574 = true
		doomed.ParentEntity = brain
		brain.Health.Kill()
		await get_tree().process_frame
		await get_tree().physics_frame
		await get_tree().process_frame
		if is_instance_valid(doomed):
			assert_bool(bool(doomed.Vanilla574ParentKilled)).override_failure_message(
				"Orb should be killed when parent 420 disappears").is_true()
			assert_bool(doomed.is_queued_for_deletion() or not is_instance_valid(doomed)).is_true()

	await _clear_projectiles()
	await Helper.dispose_world(self, world)
