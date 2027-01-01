extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _fill_box(tool, from: Vector3i, to: Vector3i, value: int) -> void:
	for x in range(from.x, to.x + 1):
		for y in range(from.y, to.y + 1):
			for z in range(from.z, to.z + 1):
				tool.set_voxel(Vector3i(x, y, z), value)

func _half_height(enemy: Node) -> float:
	var collider = enemy.get_node_or_null("HitCollider")
	if collider != null and collider.shape != null:
		var shape = collider.shape
		if shape is BoxShape3D:
			return shape.size.y * 0.5
		if shape is CapsuleShape3D:
			return shape.height * 0.5
		if shape is SphereShape3D:
			return shape.radius
	return 0.75

func _clear_enemies() -> void:
	for group in ["lunar_enemy", "enemy", "dropped_item", "lunar_enemy_dust",
			"boss_projectile"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func _collect_projectiles(sprite: String) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.SpriteName) == sprite:
			out.append(node)
	return out

func _settle_voxels() -> void:
	for _f in range(10):
		await get_tree().process_frame
		await get_tree().physics_frame
	await get_tree().create_timer(0.15).timeout

func test_stargazer_411_ai003_projectile_537_beam_and_knockback() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message(
		"Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.SpawnManager.set_physics_process(false)
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	await _clear_enemies()
	player.Health = 1000000
	player.HealthMax = 1000000
	player.set_physics_process(false)
	player.set_process(false)
	player.velocity = Vector3.ZERO
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	# Noon on the surface: 411 is day-immune outside its 90..180 window.
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)

	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var arena_world: Vector3 = player.global_position + Vector3(0.0, 20.0, 0.0)
	player.global_position = arena_world
	for _f in range(8):
		await get_tree().process_frame
		await get_tree().physics_frame
	var local_anchor: Vector3 = terrain.to_local(arena_world)
	var cx := floori(local_anchor.x)
	var cz := floori(local_anchor.z)
	var fy := floori(local_anchor.y)
	var stone: int = world.GetBlockModel("Stone")
	_fill_box(tool, Vector3i(cx - 14, fy - 1, cz - 14),
		Vector3i(cx + 14, fy, cz + 14), stone)
	_fill_box(tool, Vector3i(cx - 14, fy + 1, cz - 14),
		Vector3i(cx + 14, fy + 20, cz + 14), 0)
	await _settle_voxels()
	var floor_center: Vector3 = terrain.to_global(
		Vector3(cx + 0.5, fy + 1.0, cz + 0.5))
	player.global_position = floor_center + Vector3(3.0, 0.9, 0.0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_bool(ResourceLoader.exists(
		"res://resources/images/Projectile_537.png")).override_failure_message(
		"missing vanilla Projectile_537.png").is_true()

	var stargazer = world.SpawnManager.SpawnLunarEnemy(
		"StardustStargazer", floor_center + Vector3(-2.0, 0.9, 0.0),
		"StardustPillar")
	assert_object(stargazer).override_failure_message(
		"Failed to spawn StardustStargazer 411").is_not_null()
	if stargazer == null:
		await Helper.dispose_world(self, world)
		return
	stargazer.set_physics_process(false)
	stargazer.global_position = Vector3(floor_center.x - 2.0,
		floor_center.y + _half_height(stargazer) + 0.02, floor_center.z)
	stargazer.velocity = Vector3.ZERO
	assert_bool(bool(stargazer.IsLunarAi003Stargazer)).is_true()
	assert_bool(bool(stargazer.IsFlying)).is_false()
	assert_bool(bool(stargazer.LunarAi003StargazerDoorPushAllowed)).is_false()
	assert_float(float(stargazer.LunarAi003StargazerMaxSpeedPx)).is_equal_approx(2.0, 0.001)
	assert_int(int(stargazer.Health.MaxHealth)).is_equal(700)
	assert_int(int(stargazer.Health.Defense)).is_equal(34)
	assert_int(int(stargazer.ContactDamage)).is_equal(80)
	# Classic knockBackResist .4 maps to inverted repo resistance .6.
	assert_float(float(stargazer.Health.KnockbackResistance)).is_equal_approx(0.6, 0.001)
	assert_float(float(stargazer.LunarAi003StargazerAi1)).is_equal_approx(0.0, 0.001)
	assert_float(float(stargazer.LunarAi003StargazerAi2)).is_equal_approx(0.0, 0.001)
	assert_int(int(stargazer.LunarAi003StargazerShotsFired)).is_equal(0)
	var sprite = stargazer.get_node_or_null("Hd2dSprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_411")
		assert_int(int(sprite.TotalFrames)).is_equal(11)

	# Real _PhysicsProcess: noon surface outside 90..180 is day-immune and
	# triggers the 330-tick attack (ai1=330, ai2 direction code).
	stargazer.ResetLunarAi003StargazerStateForTest()
	stargazer.set_physics_process(true)
	for _i in range(30):
		await get_tree().physics_frame
		if float(stargazer.LunarAi003StargazerAi1) > 0.0:
			break
	stargazer.set_physics_process(false)
	assert_bool(bool(stargazer.LunarAi003StargazerDespawnEncouraged)).is_false()
	assert_float(float(stargazer.LunarAi003StargazerAi1)).is_between(327.0, 330.0)
	assert_float(float(stargazer.LunarAi003StargazerAi2)).is_between(1.0, 5.0)
	assert_int(int(stargazer.LunarAi003StargazerShotsFired)).is_equal(0)

	# Day-discouraged window 90<=ai1<180 vs outside window: same runtime
	# tick path; the in-window tick sets DespawnEncouraged and the outside
	# tick chases again.
	stargazer.SetLunarAi003StargazerStateForTest(
		0.0, 100.0, 0.0, 0.0, Vector3.ZERO)
	stargazer.AdvanceLunarAi003StargazerForTest(1)
	assert_float(float(stargazer.LunarAi003StargazerAi1)).is_equal_approx(99.0, 0.001)
	assert_bool(bool(stargazer.LunarAi003StargazerDespawnEncouraged)).override_failure_message(
		"Stargazer 411 should be day-discouraged during 90<=ai1<180").is_true()
	stargazer.SetLunarAi003StargazerStateForTest(
		0.0, 50.0, 0.0, 0.0, Vector3.ZERO)
	stargazer.AdvanceLunarAi003StargazerForTest(1)
	assert_float(float(stargazer.LunarAi003StargazerAi1)).is_equal_approx(49.0, 0.001)
	assert_bool(bool(stargazer.LunarAi003StargazerDespawnEncouraged)).override_failure_message(
		"Stargazer 411 should be day-immune outside 90<=ai1<180").is_false()

	# Fire Projectile 537 at ai1==220 (start tick at 221).
	stargazer.ResetLunarAi003StargazerStateForTest()
	stargazer.SetLunarAi003StargazerStateWithHeadingForTest(
		0.0, 221.0, 3.0, 0.0, Vector3.ZERO, Vector3.RIGHT)
	stargazer.set_physics_process(true)
	for _i in range(4):
		await get_tree().physics_frame
		if int(stargazer.LunarAi003StargazerShotsFired) >= 1:
			break
	stargazer.set_physics_process(false)
	assert_int(int(stargazer.LunarAi003StargazerShotsFired)).override_failure_message(
		"Stargazer should fire Projectile 537 at ai1==220").is_equal(1)
	assert_int(int(stargazer.LunarAi003StargazerProjectilesFired)).is_equal(1)
	assert_float(float(stargazer.LunarAi003StargazerAi1)).is_between(216.0, 220.0)
	var shot_origin: Vector3 = stargazer.LunarAi003StargazerLastShotOriginOffsetPx
	assert_float(shot_origin.x).is_equal_approx(0.0, 0.001)
	assert_float(shot_origin.y).is_equal_approx(0.0, 0.001)
	var shot_vel: Vector3 = stargazer.LunarAi003StargazerLastShotVelocityPx
	assert_float(shot_vel.length()).is_equal_approx(1.0, 0.001)
	assert_float(Vector3(shot_vel.x, 0.0, shot_vel.z).normalized().x).is_equal_approx(1.0, 0.05)

	var hazards := _collect_projectiles("Projectile_537")
	assert_int(hazards.size()).override_failure_message(
		"expected one Projectile_537 hazard").is_equal(1)
	if hazards.is_empty():
		await Helper.dispose_world(self, world)
		return
	var beam = hazards[0]
	assert_int(int(beam.Damage)).is_equal(60)
	assert_float(float(beam.LifeSeconds)).is_equal_approx(4.0, 0.01)
	assert_int(int(beam.SpriteFrames)).is_equal(1)
	assert_bool(bool(beam.VanillaProjectile537)).is_true()
	assert_bool(beam.Vanilla537Owner == stargazer).is_true()
	var hazard_sprite = beam.get_node_or_null("HazardSprite")
	assert_object(hazard_sprite).is_not_null()
	if hazard_sprite != null:
		assert_bool(bool(hazard_sprite.visible)).is_false()
	for visual_name in ["BeamHeadA", "BeamBodyA", "BeamTailA"]:
		assert_object(beam.get_node_or_null(visual_name)).override_failure_message(
			"missing beam visual " + visual_name).is_not_null()

	# Owner-attached beam: on its first AI tick (localAI0=1) the center is
	# owner center + 6 px forward + 4 px up; it never translates along its
	# own direction. Damage waits until localAI0 > 30.
	stargazer.set_physics_process(false)
	await get_tree().physics_frame
	var expected_origin: Vector3 = stargazer.global_position + Vector3(
		6.0 * 0.03125, 4.0 * 0.03125, 0.0)
	assert_int(int(beam.Vanilla537LocalAi0)).is_equal(1)
	assert_float(beam.global_position.x).is_equal_approx(expected_origin.x, 0.06)
	assert_float(beam.global_position.y).is_equal_approx(expected_origin.y, 0.06)
	assert_float(beam.global_position.z).is_equal_approx(expected_origin.z, 0.06)
	var health_before: int = int(player.Health)
	var damage_before_gate := 0
	var saw_tick_30 := false
	for _i in range(45):
		await get_tree().physics_frame
		if not is_instance_valid(beam) or beam.is_queued_for_deletion():
			break
		var ai0 := float(beam.Vanilla537LocalAi0)
		if ai0 <= 30.0:
			if int(beam.Vanilla537DamageEvents) > 0:
				damage_before_gate += 1
			if ai0 >= 30.0:
				saw_tick_30 = true
		elif ai0 > 30.0:
			break
	assert_bool(saw_tick_30).override_failure_message(
		"did not observe Projectile 537 localAI0==30").is_true()
	assert_int(damage_before_gate).override_failure_message(
		"Projectile 537 damaged during localAI0<=30").is_equal(0)
	assert_int(int(beam.Vanilla537DamageEvents)).override_failure_message(
		"Projectile 537 should damage after localAI0>30").is_greater(0)
	assert_int(int(beam.Vanilla537HitTicks)).is_greater(0)
	assert_int(health_before - int(player.Health)).is_between(40, 80)
	assert_float(float(beam.Vanilla537LengthPx)).is_greater(500.0)
	assert_float(float(beam.Vanilla537Scale)).is_between(0.5, 0.8001)
	var beam_head = beam.get_node_or_null("BeamHeadA")
	assert_object(beam_head).is_not_null()
	if beam_head != null:
		assert_bool(bool(beam_head.visible)).is_true()

	# Kills itself at localAI0>=90 (1.5 seconds).
	var expired := false
	for _i in range(80):
		await get_tree().physics_frame
		if not is_instance_valid(beam) or beam.is_queued_for_deletion():
			expired = true
			break
	assert_bool(expired).override_failure_message(
		"Projectile 537 did not expire at localAI0>=90").is_true()
	assert_int(_collect_projectiles("Projectile_537").size()).is_equal(0)

	# OnDamage folds knockback: vanilla knockBackResist .4 -> repo resistance
	# .6 -> kbScale .4 -> +2.0 world/s -> +1.0667 px/tick. Defense 34 reduces
	# 100 damage to 83.
	var hp_before: int = int(stargazer.Health.CurrentHealth)
	var vx_before: float = Vector3(stargazer.LunarAi003StargazerVelocityPx).x
	stargazer.TakeDamage(100, Vector3.RIGHT, 5.0, 0)
	var vx_after: float = Vector3(stargazer.LunarAi003StargazerVelocityPx).x
	assert_int(hp_before - int(stargazer.Health.CurrentHealth)).is_equal(83)
	assert_float(vx_after - vx_before).override_failure_message(
		"Stargazer knockback should fold +1.0667 px/tick").is_equal_approx(
			1.0666667, 0.03)

	# Terrain occlusion: build a wall between 411 and the player; the
	# AI_084 laser scan stops at the wall and lerps 50% on the first tick.
	_fill_box(tool, Vector3i(cx + 1, fy + 1, cz - 1),
		Vector3i(cx + 1, fy + 4, cz + 1), stone)
	await _settle_voxels()

	# Owner death/removal immediately kills an attached Projectile 537.
	stargazer.ResetLunarAi003StargazerStateForTest()
	stargazer.SetLunarAi003StargazerStateWithHeadingForTest(
		0.0, 221.0, 3.0, 0.0, Vector3.ZERO, Vector3.RIGHT)
	stargazer.set_physics_process(true)
	for _i in range(6):
		await get_tree().physics_frame
		if int(stargazer.LunarAi003StargazerShotsFired) >= 1:
			break
	stargazer.set_physics_process(false)
	var second_hazards := _collect_projectiles("Projectile_537")
	assert_int(second_hazards.size()).override_failure_message(
		"expected second Projectile_537 hazard").is_equal(1)
	if second_hazards.size() == 1:
		var second_beam = second_hazards[0]
		stargazer.set_physics_process(false)
		await get_tree().physics_frame
		assert_int(int(second_beam.Vanilla537LocalAi0)).is_greater(0)
		assert_float(float(second_beam.Vanilla537LengthPx)).override_failure_message(
			"laser scan should stop at the wall, got " + str(second_beam.Vanilla537LengthPx)).is_less(500.0)
		stargazer.queue_free()
		await get_tree().process_frame
		await get_tree().physics_frame
		await get_tree().physics_frame
		assert_bool(is_instance_valid(second_beam) and not second_beam.is_queued_for_deletion()) \
			.override_failure_message(
				"Projectile 537 should die when owner 411 is gone").is_false()
	await _clear_enemies()
	await Helper.dispose_world(self, world)
