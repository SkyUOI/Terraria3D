extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _spawn_world() -> Array:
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
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 1000000
	player.HealthMax = 1000000
	player.set_physics_process(false)
	player.set_process(false)
	player.velocity = Vector3.ZERO
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.SpawnManager.MaxSpawns = 200
	return [world, player]

func _clear_moon_enemies() -> void:
	for group in ["moon_event_enemy", "moon_enemy_dust"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func test_moon_event_ground_ai003_scarecrow_zombie_elf_and_nutcracker_runtime() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	events.StartPumpkinMoon()
	events.set_process(false)
	var base: Vector3 = player.global_position

	# Scarecrow 305: friction/short-hop AI_003 branch hops immediately from rest.
	var scarecrow = events.SpawnMoonEventEnemyForTest(305, base + Vector3(2.0, 0.2, 0.0))
	assert_object(scarecrow).override_failure_message("Failed to spawn Scarecrow 305").is_not_null()
	if scarecrow != null:
		for _i in range(30):
			await get_tree().physics_frame
			if int(scarecrow.MoonAi003JumpCount) >= 1:
				break
		assert_bool(bool(scarecrow.IsMoonAi003)).override_failure_message(
			"Scarecrow 305 should use AI_003 runtime").is_true()
		assert_str(str(scarecrow.MoonAi003ProfileType)).is_equal("MoonEnemy_305")
		assert_float(float(scarecrow.MoonAi003MaxSpeedPx)).is_equal_approx(2.0, 0.001)
		assert_int(int(scarecrow.MoonAi003JumpCount)).override_failure_message(
			"Scarecrow 305 should hop under AI_003").is_greater_equal(1)
		assert_bool(float(Vector3(scarecrow.MoonAi003VelocityPx).y) > 0.0).is_true()
		# Shared CheckActive despawn clock is wired into Moon AI_003 runtime.
		assert_int(int(scarecrow.AiDespawnTimeLeft)).is_equal(749)
		player.global_position = scarecrow.global_position + Vector3(140.0, 0.0, 0.0)
		scarecrow.SetAiDespawnClockForTest(0, true)
		await get_tree().physics_frame
		await get_tree().physics_frame
		assert_bool(not is_instance_valid(scarecrow) or scarecrow.is_queued_for_deletion()).override_failure_message(
			"Scarecrow outside active range with timeLeft<=0 must despawn").is_true()
		player.global_position = base
		await get_tree().process_frame
	await _clear_moon_enemies()

	# Zombie Elf 338: standard AI_003 max 1.75, chases -X toward player.
	var elf = events.SpawnMoonEventEnemyForTest(338, base + Vector3(2.0, 0.2, 0.0))
	assert_object(elf).override_failure_message("Failed to spawn Zombie Elf 338").is_not_null()
	if elf != null:
		for _i in range(40):
			await get_tree().physics_frame
			if absf(float(Vector3(elf.MoonAi003VelocityPx).x)) > 0.1:
				break
		assert_bool(bool(elf.IsMoonAi003)).is_true()
		assert_str(str(elf.MoonAi003ProfileType)).is_equal("MoonEnemy_338")
		assert_float(float(elf.MoonAi003MaxSpeedPx)).is_equal_approx(1.75, 0.001)
		assert_int(int(elf.MoonAi003FacingSign)).is_equal(-1)
		assert_bool(float(Vector3(elf.MoonAi003VelocityPx).x) < 0.0).override_failure_message(
			"Zombie Elf should walk -X toward the player").is_true()
		elf.queue_free()
		await get_tree().process_frame
	await _clear_moon_enemies()

	# Nutcracker 348 -> 349 at <=55% life switches AI_003 profile from speed 2 to 6.
	var nut = events.SpawnMoonEventEnemyForTest(348, base + Vector3(2.0, 0.2, 0.0))
	assert_object(nut).override_failure_message("Failed to spawn Nutcracker 348").is_not_null()
	if nut != null:
		await get_tree().physics_frame
		await get_tree().physics_frame
		assert_bool(bool(nut.IsMoonAi003)).is_true()
		assert_str(str(nut.MoonAi003ProfileType)).is_equal("MoonEnemy_348")
		assert_float(float(nut.MoonAi003MaxSpeedPx)).is_equal_approx(2.0, 0.001)
		nut.Health.CurrentHealth = int(nut.Health.MaxHealth * 0.54)
		await get_tree().physics_frame
		await get_tree().physics_frame
		await get_tree().physics_frame
		assert_int(int(nut.NpcId)).is_equal(349)
		assert_bool(bool(nut.IsNutcrackerTransformed)).is_true()
		assert_str(str(nut.MoonAi003ProfileType)).is_equal("MoonEnemy_349")
		assert_float(float(nut.MoonAi003MaxSpeedPx)).is_equal_approx(6.0, 0.001)
		for _i in range(20):
			await get_tree().physics_frame
			if Vector3(nut.MoonAi003VelocityPx).length() > 0.2:
				break
		assert_bool(Vector3(nut.MoonAi003VelocityPx).length() > 0.2).override_failure_message(
			"Transformed Spinning Nutcracker should accelerate under AI_003").is_true()
		nut.queue_free()
		await get_tree().process_frame

	await Helper.dispose_world(self, world)
