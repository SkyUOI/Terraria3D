extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func test_pirate_ghost_ai122_chase_fade_separation_and_despawn() -> void:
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
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame

	assert_bool(ResourceLoader.exists("res://resources/sounds/NPC_Hit_6.wav")).override_failure_message(
		"missing vanilla NPC_Hit_6.wav for AI_122 localAI[0] spawn sound").is_true()

	var ghost = world.WorldEvents.SpawnPirateEnemyForTest(662, arena)
	assert_object(ghost).override_failure_message("Failed to spawn Pirate's Curse 662").is_not_null()
	if ghost == null:
		await Helper.dispose_world(self, world)
		return
	ghost.set_physics_process(false)
	assert_bool(bool(ghost.IsFlying)).is_true()
	assert_int(int(ghost.collision_mask)).is_equal(0)
	assert_int(int(ghost.Health.MaxHealth)).is_equal(500)
	assert_int(int(ghost.Health.Defense)).is_equal(22)
	assert_int(int(ghost.ContactDamage)).is_equal(75)
	var sprite = ghost.get_node("Hd2dSprite")
	assert_str(str(sprite.SpriteName)).is_equal("NPC_662")
	assert_int(int(sprite.TotalFrames)).is_equal(4)
	var quad = sprite.get_node("Hd2dQuad")
	var mat = quad.material_override
	assert_object(mat).is_not_null()
	if mat == null:
		await Helper.dispose_world(self, world)
		return
	assert_float(float(mat.albedo_color.a)).is_equal_approx(0.58, 0.01)

	# AI_122 chase: target exactly along +X, 192 px away => desired (4,0,0), accel 2/15.
	player.global_position = arena + Vector3(6.0, -0.85, 0.0)
	ghost.global_position = arena
	ghost.RefreshPirateGhostTargetForTest()
	ghost.ResetPirateGhostStateForTest()
	ghost.SetPirateGhostVelocityForTest(Vector3.ZERO)
	ghost.SetPirateGhostAlphaForTest(0.0)
	var start_pos: Vector3 = ghost.global_position
	ghost.AdvancePirateGhostForTest(1)
	assert_int(int(ghost.GhostSpawnSoundCount)).override_failure_message(
		"AI_122 localAI[0]==0 must play NPC_Hit_6 once on first tick").is_equal(1)
	var v: Vector3 = ghost.PirateGhostVelocityPx
	assert_float(v.x).is_equal_approx(2.0 / 15.0, 0.0005)
	assert_float(absf(v.y)).is_less(0.0005)
	assert_float(absf(v.z)).is_less(0.0005)
	assert_float(ghost.global_position.x - start_pos.x).is_equal_approx(
		(2.0 / 15.0) * 0.03125, 0.001)
	ghost.AdvancePirateGhostForTest(40)
	v = ghost.PirateGhostVelocityPx
	assert_float(v.x).is_equal_approx(4.0, 0.0005)
	assert_float(ghost.global_position.x).is_greater(start_pos.x + 1.0)
	# Still not past the player target at x=arena.x+6.
	assert_float(ghost.global_position.x).is_less(arena.x + 6.0)

	# Alpha fade -5 per valid tick drives translucent material opacity.
	ghost.SetPirateGhostAlphaForTest(100.0)
	assert_float(float(mat.albedo_color.a)).is_equal_approx(0.58 * (1.0 - 100.0 / 255.0), 0.01)
	ghost.AdvancePirateGhostForTest(1)
	assert_float(float(ghost.GhostAlpha)).is_equal_approx(95.0, 0.001)
	assert_float(float(mat.albedo_color.a)).is_equal_approx(0.58 * (1.0 - 95.0 / 255.0), 0.01)

	# Same-type separation within 50 px: X gets push subtracted twice.
	var ghost2 = world.WorldEvents.SpawnPirateEnemyForTest(662, arena + Vector3(0.5, 0.0, 0.0))
	assert_object(ghost2).is_not_null()
	if ghost2 != null:
		ghost2.set_physics_process(false)
		ghost.global_position = arena
		ghost.ResetPirateGhostStateForTest()
		ghost.SetPirateGhostVelocityForTest(Vector3.ZERO)
		ghost2.ResetPirateGhostStateForTest()
		ghost2.SetPirateGhostVelocityForTest(Vector3.ZERO)
		player.global_position = arena + Vector3(0.0, -0.85, 0.0)
		ghost.RefreshPirateGhostTargetForTest()
		ghost2.RefreshPirateGhostTargetForTest()
		ghost.AdvancePirateGhostForTest(1)
		ghost2.AdvancePirateGhostForTest(1)
		var v1: Vector3 = ghost.PirateGhostVelocityPx
		var v2: Vector3 = ghost2.PirateGhostVelocityPx
		assert_float(v1.x).override_failure_message(
			"Ghost should be pushed away (-0.2 px/tick) by neighbor 16 px away, got %f" % v1.x
			).is_equal_approx(-0.2, 0.02)
		assert_float(v2.x).override_failure_message(
			"Neighbor ghost should separate +X (base chase -0.133 + 0.2), got %f" % v2.x
			).is_greater(0.0)
		ghost2.queue_free()
		await get_tree().process_frame

	# Invalid target: velocity *= 0.9, alpha +5 per tick, despawn at alpha 255 silently.
	ghost.ResetPirateGhostStateForTest()
	ghost.SetPirateGhostTargetForTest(null)
	ghost.SetPirateGhostVelocityForTest(Vector3(1.0, 0.0, 0.0))
	ghost.SetPirateGhostAlphaForTest(0.0)
	ghost.AdvancePirateGhostForTest(50)
	assert_float(float(ghost.GhostAlpha)).is_equal_approx(250.0, 0.001)
	assert_float(float(ghost.PirateGhostVelocityPx.x)).is_equal_approx(pow(0.9, 50), 0.0005)
	assert_bool(bool(ghost.GhostDespawned)).is_false()
	ghost.AdvancePirateGhostForTest(1)
	assert_float(float(ghost.GhostAlpha)).is_equal_approx(255.0, 0.001)
	assert_bool(bool(ghost.GhostDespawned)).override_failure_message(
		"Alpha 255 with no target should trigger 9999 no-interaction despawn").is_true()
	assert_int(int(ghost.GhostDespawnHitSoundCount)).override_failure_message(
		"StrikeNPCNoInteraction despawn should play NPC_Hit_1").is_equal(1)
	assert_int(int(ghost.DeathSoundCount)).override_failure_message(
		"StrikeNPCNoInteraction despawn checkDead should play NPC_Killed_6").is_equal(1)
	assert_int(int(ghost.DustBurstsSpawned)).override_failure_message(
		"StrikeNPCNoInteraction death HitEffect should spawn 50x dust 180").is_equal(1)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(not is_instance_valid(ghost) or ghost.is_queued_for_deletion()).override_failure_message(
		"Despawned Pirate's Curse should leave the scene").is_true()

	await Helper.dispose_world(self, world)
