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
	world.SpawnManager.MaxSpawns = 200
	return [world, player]

func test_ai026_hellhound_and_headless_horseman_vanilla_runtime() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	events.StartPumpkinMoon()
	events.set_process(false)
	var base: Vector3 = player.global_position

	# Hellhound (329): AI_026 ground acceleration, 100px close leap, telemetry.
	var hound = events.SpawnMoonEventEnemyForTest(329, base + Vector3(2.2, 0.2, 0.0))
	assert_object(hound).override_failure_message("Failed to spawn Hellhound").is_not_null()
	if hound != null:
		var leaped := false
		for _i in range(180):
			await get_tree().physics_frame
			if int(hound.AttackCount) >= 1:
				leaped = true
				break
		assert_bool(leaped).override_failure_message(
			"Hellhound did not execute its AI_026 close leap").is_true()
		assert_str(str(hound.LastAttackName)).is_equal("HellhoundLeap")
		assert_int(int(hound.AttackSoundCount)).override_failure_message(
			"Hellhound leap has no vanilla sound cue").is_equal(0)
		assert_int(int(hound.DustBurstsSpawned)).is_greater_equal(1)
		assert_bool(bool(hound.Ai026DespawnEncouraged)).is_false()
		assert_bool(float(hound.Ai026VelocityPx.y) > 0.0).override_failure_message(
			"AI_026 leap should add +4 px/tick Godot Y velocity").is_true()
		hound.queue_free()
		await get_tree().process_frame

	# Headless Horseman (315): AI_026 chase and 480-tick Projectile 1001 spawn.
	var horseman = events.SpawnMoonEventEnemyForTest(315, base + Vector3(4.0, 0.2, -2.0))
	assert_object(horseman).override_failure_message("Failed to spawn Headless Horseman").is_not_null()
	if horseman != null:
		var fired := false
		for _i in range(560):
			await get_tree().physics_frame
			if int(horseman.AttackCount) >= 1:
				fired = true
				break
		assert_bool(fired).override_failure_message(
			"Headless Horseman did not fire after 480 localAI ticks").is_true()
		assert_str(str(horseman.LastAttackName)).is_equal("HorsemanPumpkin")
		assert_int(int(horseman.HorsemanPumpkinsSpawned)).is_equal(1)
		assert_int(int(horseman.LastHorsemanPumpkinDamage)).is_equal(40)
		assert_bool(float(horseman.LastHorsemanPumpkinSpeed) > 0.0).is_true()
		assert_int(int(horseman.AttackSoundCount)).override_failure_message(
			"Headless Horseman pumpkin has no vanilla sound cue").is_equal(0)
		assert_int(int(horseman.DustBurstsSpawned)).is_greater_equal(1)
		assert_bool(bool(horseman.Ai026DespawnEncouraged)).is_false()
		var pumpkin: Node = null
		for proj in get_tree().get_nodes_in_group("moon_projectile"):
			if is_instance_valid(proj) and not proj.is_queued_for_deletion() and str(proj.SpriteName) == "Projectile_1001":
				pumpkin = proj
				break
		assert_object(pumpkin).override_failure_message(
			"Headless Horseman should spawn Projectile_1001").is_not_null()
		if pumpkin != null:
			assert_bool(bool(pumpkin.VanillaProjectile1001)).is_true()
			assert_int(int(pumpkin.Damage)).is_equal(40)
			assert_int(int(pumpkin.Vanilla1001TimeLeftTicks)).is_less_equal(360)
			assert_int(int(pumpkin.Vanilla1001TimeLeftTicks)).is_greater(300)
			assert_bool(load("res://resources/images/Projectile_1001.png") != null).is_true()
		horseman.queue_free()
		await get_tree().process_frame

	await Helper.dispose_world(self, world)
