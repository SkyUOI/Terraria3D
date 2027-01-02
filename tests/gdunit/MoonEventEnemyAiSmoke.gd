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

func _clear_moon_enemies() -> void:
	for group in ["moon_event_enemy", "moon_projectile", "moon_enemy_dust"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func _hazard_with_sprite(sprite: String) -> Node:
	for proj in get_tree().get_nodes_in_group("moon_projectile"):
		if is_instance_valid(proj) and not proj.is_queued_for_deletion() and str(proj.SpriteName) == sprite:
			return proj
	return null

func test_present_mimic_elf_copter_flocko_and_poltergeist_vanilla_ai() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	events.StartFrostMoon()
	events.set_process(false)
	var base: Vector3 = player.global_position

	# Present Mimic AI_025: wakes on ground contact / proximity, waits 12 ticks,
	# then performs the vanilla low jump (3.5 / 4 px per tick) toward the player.
	var mimic = events.SpawnMoonEventEnemyForTest(341, base + Vector3(1.8, 0.2, 0.0))
	assert_object(mimic).override_failure_message("Failed to spawn PresentMimic").is_not_null()
	if mimic != null:
		var mimic_start_x: float = mimic.global_position.x
		await get_tree().physics_frame
		await get_tree().physics_frame
		assert_float(mimic.global_position.x).override_failure_message(
			"Present Mimic AI_025 initial setup must shift X by +8px (0.25 wu)").is_equal_approx(
				mimic_start_x + 0.25, 0.05)
		var saw_jump := false
		for _i in range(180):
			await get_tree().physics_frame
			if int(mimic.JumpCount) >= 1:
				saw_jump = true
				break
		assert_bool(saw_jump).override_failure_message(
			"Present Mimic did not perform its first jump").is_true()
		assert_int(int(mimic.PresentMimicJumpCycleValue)).override_failure_message(
			"First Present Mimic jump should advance ai[1] to 1").is_equal(1)
		assert_float(float(mimic.PresentMimicAwakeValue)).is_equal(1.0)
		assert_bool(bool(mimic.IsDormant)).is_false()
		assert_str(str(mimic.LastAttackName)).is_equal("PresentMimicJump")
		assert_float(float(mimic.PresentMimicVelocityPx.x)).is_less(0.0)
		assert_int(int(mimic.AttackSoundCount)).override_failure_message(
			"Present Mimic jump has no vanilla sound cue").is_equal(0)
		assert_bool(int(mimic.DustBurstsSpawned) >= 1).is_true()
		mimic.queue_free()
		await get_tree().process_frame

	# Elf Copter AI_062: hovers within 600 px/LoS, counts localAI[0] to 15,
	# and fires a jittered Projectile_180 from center + direction*20, y+6.
	var copter = events.SpawnMoonEventEnemyForTest(347, base + Vector3(4.5, 3.0, -3.0))
	assert_object(copter).override_failure_message("Failed to spawn ElfCopter").is_not_null()
	if copter != null:
		var saw_arrow := false
		for _i in range(240):
			await get_tree().physics_frame
			if int(copter.AttackCount) >= 1:
				saw_arrow = true
				break
		assert_bool(saw_arrow).override_failure_message(
			"Elf Copter did not fire via AI_062 hover timer").is_true()
		assert_str(str(copter.LastAttackName)).is_equal("Arrow")
		assert_int(int(copter.AttackSoundCount)).is_greater_equal(1)
		var arrow := _hazard_with_sprite("Projectile_180")
		assert_object(arrow).override_failure_message(
			"Elf Copter should spawn Projectile_180").is_not_null()
		if arrow != null:
			assert_int(int(arrow.Damage)).override_failure_message(
				"Elf Copter Projectile_180 Classic damage should be vanilla 32").is_equal(32)
			assert_float(Vector3(arrow.Velocity).length()).is_greater(10.0)
		copter.queue_free()
		await _clear_moon_enemies()

	# Flocko AI_063: close range (<200 px) starts the 20-tick spin state with
	# rotation += direction*0.3 while velocity is preserved.
	var flocko = events.SpawnMoonEventEnemyForTest(352, base + Vector3(1.3, 1.2, 0.0))
	assert_object(flocko).override_failure_message("Failed to spawn Flocko").is_not_null()
	if flocko != null:
		var saw_spin := false
		for _i in range(90):
			await get_tree().physics_frame
			if int(flocko.AttackCount) >= 1:
				saw_spin = true
				break
		assert_bool(saw_spin).override_failure_message(
			"Flocko did not enter its close-range AI_063 spin").is_true()
		assert_bool(bool(flocko.FlockoInSpin)).is_true()
		assert_bool(float(flocko.FlockoAi0) > 0.0).is_true()
		assert_int(int(flocko.AIStateCode)).is_greater_equal(1)
		assert_str(str(flocko.LastAttackName)).is_equal("FlockoSpin")
		assert_int(int(flocko.AttackSoundCount)).override_failure_message(
			"Flocko spin has no vanilla sound cue").is_equal(0)
		flocko.queue_free()
		await get_tree().process_frame
	await _clear_moon_enemies()

	# Poltergeist AI_022: during Pumpkin Moon it advances ai[2] to 60, wraps
	# to -200 and reverses horizontal flight (spectral phase shift cue).
	events.StartPumpkinMoon()
	events.set_process(false)
	var ghost = events.SpawnMoonEventEnemyForTest(330, base + Vector3(2.8, 2.0, -1.0))
	assert_object(ghost).override_failure_message("Failed to spawn Poltergeist").is_not_null()
	if ghost != null:
		var saw_shift := false
		for _i in range(240):
			await get_tree().physics_frame
			if int(ghost.AttackCount) >= 1:
				saw_shift = true
				break
		assert_bool(saw_shift).override_failure_message(
			"Poltergeist did not wrap its AI_022 anchor cycle").is_true()
		assert_bool(bool(ghost.PoltergeistIdleFlag)).override_failure_message(
			"Poltergeist should not be idle during Pumpkin Moon").is_false()
		assert_float(float(ghost.PoltergeistCycle)).is_less(-100.0)
		assert_str(str(ghost.LastAttackName)).is_equal("SpectralShift")
		assert_int(int(ghost.AttackSoundCount)).override_failure_message(
			"Poltergeist spectral shift has no vanilla sound cue").is_equal(0)
		assert_bool(int(ghost.DustBurstsSpawned) >= 1).is_true()
		assert_bool(absf(Vector3(ghost.PoltergeistVelocityPx).length()) > 0.0).is_true()
		ghost.queue_free()
		await get_tree().process_frame

	await Helper.dispose_world(self, world)
