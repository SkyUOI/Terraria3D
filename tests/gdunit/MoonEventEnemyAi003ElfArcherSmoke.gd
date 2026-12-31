extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func test_elf_archer_350_ai003_ranged_runtime_fires_projectile82() -> void:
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
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	await get_tree().process_frame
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
	var events = world.WorldEvents
	events.StartFrostMoon()
	events.set_process(false)
	var base: Vector3 = player.global_position

	var archer = events.SpawnMoonEventEnemyForTest(350, base + Vector3(3.5, 0.2, 0.0))
	assert_object(archer).override_failure_message("Failed to spawn Elf Archer 350").is_not_null()
	if archer != null:
		var fired := false
		for _i in range(240):
			await get_tree().physics_frame
			if int(archer.AttackCount) >= 1:
				fired = true
				break
		assert_bool(fired).override_failure_message(
			"Elf Archer did not fire via AI_003 110-tick ranged cycle").is_true()
		assert_bool(bool(archer.IsMoonElfArcher)).is_true()
		assert_str(str(archer.LastAttackName)).is_equal("Arrow")
		assert_int(int(archer.MoonElfArcherShotsFired)).is_greater_equal(1)
		assert_int(int(archer.MoonElfArcherLastShotDamage)).is_equal(45)
		assert_float(Vector3(archer.MoonElfArcherLastShotVelocityPx).length()).is_equal_approx(11.0, 0.05)
		assert_int(int(archer.MoonElfArcherAi2)).is_between(1, 5)
		assert_int(int(archer.AttackSoundCount)).is_greater_equal(1)
		assert_int(int(archer.DustBurstsSpawned)).is_greater_equal(1)
		var arrow: Node = null
		for proj in get_tree().get_nodes_in_group("moon_projectile"):
			if is_instance_valid(proj) and not proj.is_queued_for_deletion() and str(proj.SpriteName) == "Projectile_82":
				arrow = proj
				break
		assert_object(arrow).override_failure_message(
			"Elf Archer should spawn Projectile_82 FlamingArrow").is_not_null()
		if arrow != null:
			assert_int(int(arrow.Damage)).is_equal(45)
			assert_int(int(arrow.SpriteFrames)).is_equal(4)
			assert_str(str(arrow.HitBuffId)).is_equal("OnFire")
			assert_float(float(arrow.HitBuffDurationSeconds)).is_equal_approx(7.0, 0.001)
			assert_float(float(arrow.HitBuffChance)).is_equal_approx(1.0 / 3.0, 0.001)
			assert_float(Vector3(arrow.Velocity).length()).is_greater(15.0)
		archer.queue_free()
		await get_tree().process_frame

	await Helper.dispose_world(self, world)
