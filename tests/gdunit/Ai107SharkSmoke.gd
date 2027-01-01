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

func test_ai107_shark_runtime_spawn_fade_and_projectile_811() -> void:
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
	world.WorldEvents.set_process(false)
	await _clear_groups(["blood_moon_enemy", "blood_moon_projectile", "blood_moon_enemy_dust", "dropped_item"])

	var spawn_pos: Vector3 = player.global_position + Vector3(2.0, 0.35, -3.0)
	var shark = world.WorldEvents.SpawnBloodMoonFishingEnemyForTest(620, spawn_pos)
	assert_object(shark).override_failure_message("Hemogoblin Shark 620 should spawn").is_not_null()
	if shark == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(bool(shark.IsAi107Shark)).is_true()
	assert_float(float(shark.Ai107SharkAlpha)).is_equal(255.0)
	assert_int(int(shark.Ai107SharkTicksProcessed)).is_equal(0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_int(int(shark.Ai107SharkTicksProcessed)).is_greater_equal(1)
	assert_float(float(shark.Ai107SharkAlpha)).override_failure_message(
		"AI_107 case620 spawn alpha should fade 15/tick").is_less(255.0)
	assert_int(int(shark.DustBurstsSpawned)).override_failure_message(
		"AI_107 case620 alpha==255 spawn should burst dust").is_greater_equal(1)
	# Fixed-Z side plane keeps spawn Z.
	assert_float(absf(shark.global_position.z - spawn_pos.z)).is_less(0.001)

	var deadline: int = Engine.get_physics_frames() + 240
	while Engine.get_physics_frames() < deadline and int(shark.BloodShotsFiredCount) < 1:
		await get_tree().physics_frame
	assert_int(int(shark.BloodShotsFiredCount)).override_failure_message(
		"Shark AI_107 flag12 should fire Projectile 811").is_greater_equal(1)
	assert_str(str(shark.LastAttackName)).is_equal("HemogoblinShot")
	assert_int(int(shark.AttackSoundCount)).override_failure_message(
		"Shark expects breath-in + shot Drakin cues by fire tick").is_greater_equal(2)
	assert_int(int(shark.Ai107SharkBreathSoundCount)).is_greater_equal(1)
	assert_int(int(shark.Ai107SharkShotSoundCount)).is_greater_equal(1)
	assert_int(int(shark.Ai107SharkProjectilesSpawned)).is_greater_equal(1)
	var found := false
	for proj in get_tree().get_nodes_in_group("blood_moon_projectile"):
		if is_instance_valid(proj) and str(proj.get("SpriteName")) == "Projectile_811":
			found = true
			assert_int(int(proj.get("Damage"))).is_equal(40)
			assert_float(absf(proj.global_position.z - spawn_pos.z)).is_less(0.001)
	assert_bool(found).override_failure_message(
		"Shark should spawn Projectile_811 on fixed-Z plane").is_true()
	assert_float(absf(shark.global_position.z - spawn_pos.z)).is_less(0.001)
	assert_bool(is_finite(float(shark.Ai107SharkVelocityXPx)) and
		is_finite(float(shark.Ai107SharkVelocityYPx))).is_true()
	shark.TakeDamage(1, Vector3.ZERO, 0.0, 0)
	assert_int(int(shark.HurtSoundCount)).is_greater_equal(1)
	await _clear_groups(["blood_moon_enemy", "blood_moon_projectile", "blood_moon_enemy_dust", "dropped_item"])
	await Helper.dispose_world(self, world)
