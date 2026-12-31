extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _clear_combat() -> void:
	for group in ["ambient_critters", "enemy"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

func test_ai064_fireflies_lightning_bug_lavafly_shimmerfly_glow_avoidance_and_flight() -> void:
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
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.SpawnManager.MaxSpawns = 200
	await _clear_combat()

	var ground_player: Vector3 = player.global_position
	var sky: Vector3 = player.global_position + Vector3(0.0, 20.0, 0.0)
	player.global_position = sky
	await get_tree().physics_frame

	# Firefly 355: real spawn, NPC_355 sprite, first tick rolls scale and timers,
	# then deterministic steering moves it along +X without gravity.
	var firefly = world.SpawnManager.SpawnAmbientCritterForTest(
		"Firefly", sky + Vector3(0.0, 1.0, 0.0))
	assert_object(firefly).is_not_null()
	if firefly != null:
		firefly.set_physics_process(false)
		assert_str(str(firefly.TypeId)).is_equal("Firefly")
		assert_bool(bool(firefly.IsAi064ForTest)).is_true()
		assert_int(int(firefly.Health.MaxHealth)).is_equal(5)
		var sprite = firefly.get_node_or_null("Hd2dSprite")
		assert_object(sprite).is_not_null()
		if sprite != null:
			assert_str(str(sprite.SpriteName)).is_equal("NPC_355")
			assert_int(int(sprite.TotalFrames)).is_equal(4)
		firefly.AdvanceAi064ForTest(1)
		assert_float(float(firefly.Ai064Scale)).is_greater_equal(0.75)
		assert_float(float(firefly.Ai064Scale)).is_less_equal(1.10)
		assert_int(int(firefly.Ai064LocalAi0)).is_greater_equal(60)
		assert_int(int(firefly.Ai064LocalAi0)).is_less_equal(179)
		assert_int(int(firefly.Ai064LocalAi1)).is_greater_equal(30)
		assert_int(int(firefly.Ai064LocalAi1)).is_less_equal(179)
		assert_int(int(firefly.Ai064LocalAi2)).is_equal(0)
		# Deterministic steering: 10 ticks toward desired (1,0).
		firefly.SetAi064StateForTest(60, 60, 2, 1, 1.0, 0.0, 1.0, 1, 0.0, 0.0)
		var x0: float = firefly.global_position.x
		firefly.AdvanceAi064ForTest(10)
		assert_float(float(firefly.Ai064VelocityXPx)).is_equal_approx(0.118, 0.01)
		assert_float(float(firefly.Ai064VelocityYPx)).is_equal_approx(0.0, 0.0001)
		assert_float(firefly.global_position.x).is_greater(x0 + 0.01)
		assert_int(int(firefly.Ai064LocalAi0)).is_equal(50)
		assert_int(int(firefly.Ai064LocalAi2)).is_equal(0)
		assert_bool(bool(firefly.Ai064LightEmitting)).is_false()
		firefly.queue_free()
		await get_tree().process_frame

	# LightningBug 358 emits its exact vanilla light color when localAI[2] > 3,
	# decrements the timer, and hides the light at <= 3. Night idle initializes
	# the glow timer 10..29 on day/night-appropriate ticks.
	world.DayCycleNode.SetMinutes(1320.0)
	var bug = world.SpawnManager.SpawnAmbientCritterForTest(
		"LightningBug", sky + Vector3(0.0, 1.0, 0.0))
	assert_object(bug).is_not_null()
	if bug != null:
		bug.set_physics_process(false)
		var bsprite = bug.get_node_or_null("Hd2dSprite")
		assert_object(bsprite).is_not_null()
		if bsprite != null:
			assert_str(str(bsprite.SpriteName)).is_equal("NPC_358")
			assert_int(int(bsprite.TotalFrames)).is_equal(4)
		bug.SetAi064StateForTest(10, 10, 10, 0, 0.0, 0.0, 1.0, 1, 0.0, 0.0)
		bug.AdvanceAi064ForTest(1)
		assert_bool(bool(bug.Ai064LightEmitting)).is_true()
		assert_float(float(bug.Ai064LightR)).is_equal_approx(0.10125, 0.00001)
		assert_float(float(bug.Ai064LightG)).is_equal_approx(0.21375, 0.00001)
		assert_float(float(bug.Ai064LightB)).is_equal_approx(0.225, 0.00001)
		assert_int(int(bug.Ai064LocalAi2)).is_equal(9)
		assert_bool(bool(bug.Ai064LightNodeVisible)).is_true()
		bug.SetAi064StateForTest(10, 10, 3, 0, 0.0, 0.0, 1.0, 1, 0.0, 0.0)
		bug.AdvanceAi064ForTest(1)
		assert_bool(bool(bug.Ai064LightEmitting)).is_false()
		assert_int(int(bug.Ai064LocalAi2)).is_equal(2)
		assert_bool(bool(bug.Ai064LightNodeVisible)).is_false()
		# Night rest timer initializes glow timer 10..29, then glow begins.
		bug.SetAi064StateForTest(50, 0, 0, 0, 0.0, 0.0, 0.8, 1, 0.0, 0.0)
		bug.AdvanceAi064ForTest(1)
		assert_int(int(bug.Ai064LocalAi1)).is_greater_equal(30)
		assert_int(int(bug.Ai064LocalAi1)).is_less_equal(179)
		assert_int(int(bug.Ai064LocalAi2)).is_greater_equal(10)
		assert_int(int(bug.Ai064LocalAi2)).is_less_equal(29)
		assert_bool(bool(bug.Ai064LightEmitting)).is_false()
		bug.AdvanceAi064ForTest(1)
		assert_bool(bool(bug.Ai064LightEmitting)).is_true()
		bug.queue_free()
		await get_tree().process_frame

	# Lavafly 654 exact light color multiplied by ai[3] scale.
	var lava = world.SpawnManager.SpawnAmbientCritterForTest(
		"Lavafly", sky + Vector3(0.0, 1.0, 0.0))
	assert_object(lava).is_not_null()
	if lava != null:
		lava.set_physics_process(false)
		var lsprite = lava.get_node_or_null("Hd2dSprite")
		assert_object(lsprite).is_not_null()
		if lsprite != null:
			assert_str(str(lsprite.SpriteName)).is_equal("NPC_654")
			assert_int(int(lsprite.TotalFrames)).is_equal(4)
		lava.SetAi064StateForTest(10, 10, 5, 0, 0.0, 0.0, 0.5, 1, 0.0, 0.0)
		lava.AdvanceAi064ForTest(1)
		assert_bool(bool(lava.Ai064LightEmitting)).is_true()
		assert_float(float(lava.Ai064LightR)).is_equal_approx(0.1125, 0.00001)
		assert_float(float(lava.Ai064LightG)).is_equal_approx(0.0525, 0.00001)
		assert_float(float(lava.Ai064LightB)).is_equal_approx(0.03, 0.00001)
		assert_int(int(lava.Ai064LocalAi2)).is_equal(4)
		lava.queue_free()
		await get_tree().process_frame

	# Shimmerfly 677 now spawns through the ambient catalog, skips glow/rest
	# timer chain, applies rotation = velocity.X * 0.3, and avoids nearby
	# hostile enemies (within 100 px) by accelerating away.
	world.DayCycleNode.SetMinutes(600.0)
	var shimmer = world.SpawnManager.SpawnAmbientCritterForTest(
		"Shimmerfly", sky + Vector3(0.0, 14.0, 0.0))
	assert_object(shimmer).override_failure_message(
		"Shimmerfly 677 should spawn through CritterCatalog alternate").is_not_null()
	if shimmer != null:
		shimmer.set_physics_process(false)
		assert_bool(bool(shimmer.IsAi064ForTest)).is_true()
		var ssprite = shimmer.get_node_or_null("Hd2dSprite")
		assert_object(ssprite).is_not_null()
		if ssprite != null:
			assert_str(str(ssprite.SpriteName)).is_equal("NPC_677")
			assert_int(int(ssprite.TotalFrames)).is_equal(4)
		shimmer.SetAi064StateForTest(50, 5, 10, 0, 2.0, 0.0, 1.0, 1, 1.0, 0.0)
		shimmer.AdvanceAi064ForTest(1)
		assert_int(int(shimmer.Ai064LocalAi1)).is_equal(4)
		assert_int(int(shimmer.Ai064LocalAi2)).is_equal(10)
		assert_bool(bool(shimmer.Ai064LightEmitting)).is_false()
		assert_float(float(shimmer.Ai064VelocityXPx)).is_equal_approx(1.0125, 0.0001)
		assert_float(float(shimmer.Ai064RotationRadians)).is_equal_approx(1.0125 * 0.3, 0.0001)
		# Enemy 1m (32px) to the right; player 14m (448px) above > 150px.
		var enemy_pos: Vector3 = shimmer.global_position + Vector3(1.0, 0.0, 0.0)
		world.SpawnManager.SpawnMinion("DemonEyeOwl", enemy_pos)
		var enemy = _find_enemy("DemonEyeOwl")
		assert_object(enemy).override_failure_message(
			"Spawned DemonEyeOwl should exist for Shimmerfly avoidance").is_not_null()
		if enemy != null:
			enemy.set_physics_process(false)
			shimmer.global_position = enemy.global_position - Vector3(1.0, 0.0, 0.0)
			shimmer.SetAi064StateForTest(50, 0, 10, 0, 0.0, 0.0, 1.0, 1, 0.0, 0.0)
			shimmer.AdvanceAi064ForTest(1)
			assert_int(int(shimmer.Ai064LastAvoidCount)).is_equal(1)
			assert_int(int(shimmer.Ai064LocalAi1)).is_equal(15)
			assert_int(int(shimmer.Ai064LocalAi0)).is_equal(10)
			assert_float(float(shimmer.Ai064VelocityXPx)).is_equal_approx(-1.975, 0.001)
			assert_float(float(shimmer.Ai064RotationRadians)).is_equal_approx(-0.5925, 0.001)
			enemy.queue_free()
		shimmer.queue_free()
		await get_tree().process_frame
		await get_tree().process_frame

	# Real terrain collision/scan: Firefly above the surface cannot fall
	# through the floor while steering downward for 90 ticks.
	var ground_bug = world.SpawnManager.SpawnAmbientCritterForTest(
		"Firefly", ground_player + Vector3(2.0, 1.5, 0.0))
	assert_object(ground_bug).is_not_null()
	if ground_bug != null:
		ground_bug.set_physics_process(false)
		ground_bug.SetAi064StateForTest(100, 100, 1, 0, 0.0, 1.0, 1.0, 1, 0.0, 1.0)
		ground_bug.AdvanceAi064ForTest(90)
		var floor_y: float = ground_player.y - float(player.FeetOffsetY)
		assert_float(ground_bug.global_position.y).override_failure_message(
			"Firefly fell through the terrain floor y=%.2f floor=%.2f" % [
				ground_bug.global_position.y, floor_y]).is_greater(floor_y - 0.1)
		ground_bug.queue_free()
		await get_tree().process_frame

	# Real runtime physics loop: auto-simulated Firefly advances AI_064 ticks
	# and moves along +X from deterministic manual state.
	player.global_position = sky
	var auto_bug = world.SpawnManager.SpawnAmbientCritterForTest(
		"Firefly", sky + Vector3(0.0, 1.0, 0.0))
	assert_object(auto_bug).is_not_null()
	if auto_bug != null:
		auto_bug.SetAi064StateForTest(500, 500, 1, 1, 1.0, 0.0, 1.0, 1, 0.0, 0.0)
		var auto_x0: float = auto_bug.global_position.x
		for _i in range(10):
			await get_tree().physics_frame
		assert_int(int(auto_bug.Ai064TicksProcessed)).is_greater(0)
		assert_float(float(auto_bug.Ai064VelocityXPx)).is_greater(0.0)
		assert_float(auto_bug.global_position.x).is_greater(auto_x0 + 0.005)
	await _clear_combat()
	await Helper.dispose_world(self, world)
