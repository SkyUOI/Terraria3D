extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _clear_groups(groups: Array) -> void:
	for group in groups:
		for node in get_tree().get_nodes_in_group(str(group)):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().process_frame

func _has_projectile(sprite: String) -> bool:
	for node in get_tree().get_nodes_in_group("blood_moon_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.get("SpriteName")) == sprite:
			return true
	return false

func test_ai005_blood_squid_alpha_fade_recoil_shot_and_day_despawn() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.SpawnManager.set_physics_process(false)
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
	world.DayCycleNode.SetMinutes(1300.0)
	world.WorldEvents.set_process(false)
	world.WorldEvents.StartBloodMoon()
	await _clear_groups(["blood_moon_enemy", "blood_moon_projectile", "blood_moon_enemy_dust", "dropped_item"])

	var events = world.WorldEvents
	var spawn_pos: Vector3 = player.global_position + Vector3(0.0, 2.5, 0.0)
	var squid = events.SpawnBloodMoonFishingEnemyForTest(619, spawn_pos)
	assert_object(squid).override_failure_message("Blood Squid 619 should spawn").is_not_null()
	if squid == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(bool(squid.IsAi005Squid)).is_true()
	assert_float(float(squid.Ai005SquidAlpha)).is_equal(255.0)
	assert_int(abs(int(squid.Ai005SquidDirection))).is_equal(1)
	assert_int(int(squid.Health.MaxHealth)).is_equal(750)
	assert_int(int(squid.Health.Defense)).is_equal(16)
	assert_int(int(squid.ContactDamage)).is_equal(60)

	# First fixed tick: alpha 255 -> 240, upward spawn impulse, 35-dust burst
	# + trail dust while alpha != 0.
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_bool(int(squid.Ai005SquidTicksProcessed) >= 1).is_true()
	assert_float(float(squid.Ai005SquidAlpha)).is_less(255.0)
	assert_int(int(squid.DustBurstsSpawned)).is_greater_equal(1)
	var px_v := Vector3(float(squid.Ai005SquidVelocityXPx),
		float(squid.Ai005SquidVelocityYScreenPx), 0.0)
	assert_bool(is_finite(px_v.x) and is_finite(px_v.y)).is_true()
	assert_bool(absf(float(squid.Ai005SquidRotationRadians)) > 0.0 or
		absf(float(squid.Ai005SquidVelocityXPx)) > 0.0).is_true()

	# Shot timer 119 -> 120: Projectile_811 spawned at 15 px/tick, recoil -5 px/tick.
	squid.set_physics_process(false)
	var cx := float(squid.Ai005SquidCenterXPx)
	var cy := float(squid.Ai005SquidCenterYPx)
	squid.SetAi005SquidStateForTest(cx, cy, 0.0, 0.0, 0.0)
	squid.SetAi005SquidLocalTimerForTest(119.0)
	squid.AdvanceAi005SquidForTest(1)
	assert_int(int(squid.BloodShotsFiredCount)).override_failure_message(
		"AI_005 timer 120 should fire Projectile_811").is_equal(1)
	assert_str(str(squid.LastAttackName)).is_equal("BloodShot")
	assert_bool(_has_projectile("Projectile_811")).is_true()
	assert_float(float(squid.Ai005SquidLocalAi0)).override_failure_message(
		"Shot should reset localAI0 to 0").is_equal(0.0)
	var recoil_len := sqrt(float(squid.Ai005SquidVelocityXPx) * float(squid.Ai005SquidVelocityXPx) +
		float(squid.Ai005SquidVelocityYScreenPx) * float(squid.Ai005SquidVelocityYScreenPx))
	assert_float(recoil_len).override_failure_message(
		"Shot recoil should be -DirectionTo*5 = 5 px/tick").is_equal_approx(5.0, 0.05)
	await _clear_groups(["blood_moon_enemy", "blood_moon_projectile", "blood_moon_enemy_dust"])

	# Daytime: velocity.Y -= 0.3 and EncourageDespawn(60) request set.
	world.DayCycleNode.SetMinutes(600.0)
	var day_squid = events.SpawnBloodMoonFishingEnemyForTest(619,
		player.global_position + Vector3(0.0, 2.5, 0.0))
	assert_object(day_squid).override_failure_message(
		"Day Blood Squid should spawn").is_not_null()
	if day_squid != null:
		await get_tree().physics_frame
		await get_tree().physics_frame
		assert_bool(bool(day_squid.Ai005SquidDayDespawnRequested)).override_failure_message(
			"AI_005 daytime branch should request EncourageDespawn(60)").is_true()
		assert_float(float(day_squid.Ai005SquidVelocityYScreenPx)).is_less(0.0)

	await _clear_groups(["blood_moon_enemy", "blood_moon_projectile",
		"blood_moon_enemy_dust", "dropped_item"])
	await Helper.dispose_world(self, world)
