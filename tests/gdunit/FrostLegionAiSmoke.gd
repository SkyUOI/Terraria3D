extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _clear_groups(groups: Array) -> void:
	for group in groups:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func _find_snowball() -> Node:
	for node in get_tree().get_nodes_in_group("frost_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			return node
	return null

func test_ai038_frost_legion_hops_pauses_and_projectile109_parity() -> void:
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
	await get_tree().process_frame
	await get_tree().process_frame
	await _clear_groups(["frost_enemy", "frost_projectile", "boss_projectile", "magic_projectile"])

	# Spawn a snowman gangsta, stabby and snow balla using the same real
	# SpawnFrostEnemyForTest path as the Frost Legion invasion.
	var base: Vector3 = player.global_position + Vector3(3.0, 0.4, 6.0)
	var gangsta = world.WorldEvents.SpawnFrostEnemyForTest(143, base)
	assert_object(gangsta).is_not_null()
	if gangsta != null:
		gangsta.set_physics_process(false)
		# First tick is the small hop branch: vy=6 then runtime gravity -> 5.7.
		gangsta.SetAiStateForTest(0, 0, 0)
		gangsta.AdvanceForTest(1.0 / 60.0)
		assert_int(int(gangsta.Ai0)).is_equal(1)
		assert_float(float(gangsta.VelocityYPx)).is_equal_approx(5.7, 0.01)
		assert_float(float(gangsta.VelocityXPx)).is_equal_approx(0.7 * 0.9 + 0.7 * 0.01, 0.01)

		# 119 ticks do not fire; 120th tick fires horizontal Projectile 109.
		gangsta.SetAiStateForTest(0, 0, 0)
		gangsta.AdvanceForTest(119.0 / 60.0)
		assert_int(int(gangsta.AttackCount)).is_equal(0)
		gangsta.AdvanceForTest(1.0 / 60.0)
		assert_int(int(gangsta.AttackCount)).is_equal(1)
		assert_str(str(gangsta.LastProjectileSprite)).is_equal("Projectile_109")
		var snowball = _find_snowball()
		assert_object(snowball).override_failure_message(
			"Snowman Gangsta should spawn Projectile 109 at ai[2] 120").is_not_null()
		if snowball != null:
			snowball.set_physics_process(false)
			assert_str(str(snowball.SpriteName)).is_equal("Projectile_109")
			assert_str(str(snowball.get_node("SnowballSprite").SpriteName)).is_equal("Projectile_109")
			assert_int(int(snowball.Damage)).is_equal(25)
			assert_int(int(snowball.Ai0)).is_equal(2)
			assert_int(int(snowball.TimeLeftTicks)).is_equal(300)
			assert_float(float(snowball.LifeSeconds)).is_equal_approx(5.0, 0.001)
			assert_float(float(snowball.VelocityPxPerTick.length())).is_equal_approx(12.0, 0.01)
			assert_float(float(snowball.Velocity.y)).is_equal_approx(0.0, 0.001)
			assert_float(float(snowball.Velocity.length())).is_equal_approx(12.0 * 0.03125 * 60.0, 0.05)
			var before: Vector3 = snowball.global_position
			snowball.AdvanceForTest(10)
			assert_int(int(snowball.TimeLeftTicks)).is_equal(290)
			assert_float(float(snowball.VelocityPxPerTick.y)).is_equal_approx(0.0, 0.001)
			assert_float(float(snowball.global_position.y)).is_equal_approx(before.y, 0.001)
			assert_float(snowball.global_position.distance_to(before)).is_greater(0.1)
			snowball.queue_free()
		await get_tree().process_frame
		gangsta.queue_free()
	await _clear_groups(["frost_enemy", "frost_projectile", "boss_projectile"])

	# Out-of-range target: at 120 ticks the timer resets but no shot fires.
	var far_gangsta = world.WorldEvents.SpawnFrostEnemyForTest(143, base)
	assert_object(far_gangsta).is_not_null()
	if far_gangsta != null:
		far_gangsta.set_physics_process(false)
		player.global_position = base + Vector3(40.0, 0.0, 0.0)
		far_gangsta.SetAiStateForTest(0, 0, 119)
		far_gangsta.AdvanceForTest(1.0 / 60.0)
		assert_int(int(far_gangsta.Ai2)).is_equal(0)
		assert_int(int(far_gangsta.AttackCount)).is_equal(0)
		far_gangsta.queue_free()
	player.global_position = base - Vector3(3.0, 0.4, 6.0)
	await get_tree().process_frame
	await _clear_groups(["frost_enemy", "frost_projectile", "boss_projectile"])

	# Snow Balla: ai[1]=3 pause fires aimed Projectile 109 at ai[2]==8 with
	# 35 damage, speed 10 px/tick, then pause ends at ai[2]==16.
	var balla = world.WorldEvents.SpawnFrostEnemyForTest(145, base)
	assert_object(balla).is_not_null()
	if balla != null:
		balla.set_physics_process(false)
		balla.SetAiStateForTest(0, 3, 7)
		balla.AdvanceForTest(1.0 / 60.0)
		assert_int(int(balla.Ai2)).is_equal(8)
		assert_int(int(balla.AttackCount)).is_equal(1)
		var aimed = _find_snowball()
		assert_object(aimed).is_not_null()
		if aimed != null:
			aimed.set_physics_process(false)
			assert_int(int(aimed.Damage)).is_equal(35)
			assert_float(float(aimed.VelocityPxPerTick.length())).is_equal_approx(10.0, 0.01)
			assert_float(float(aimed.Velocity.length())).is_equal_approx(10.0 * 0.03125 * 60.0, 0.05)
			var to_target: Vector3 = player.global_position + Vector3.UP * player.FeetOffsetY - aimed.global_position
			assert_bool(aimed.Velocity.normalized().dot(to_target.normalized()) > 0.9).override_failure_message(
				"Snow Balla snowball should aim at the player's top").is_true()
			aimed.queue_free()
		balla.SetAiStateForTest(0, 3, 7)
		balla.AdvanceForTest(9.0 / 60.0)
		assert_bool(bool(balla.IsInPauseState)).is_false()
		assert_int(int(balla.Ai2)).is_equal(0)
		balla.queue_free()
	await _clear_groups(["frost_enemy", "frost_projectile", "boss_projectile"])

	# Mister Stabby: 200 grounded pause ticks; airborne pause ticks don't count.
	var stabby = world.WorldEvents.SpawnFrostEnemyForTest(144, base)
	assert_object(stabby).is_not_null()
	if stabby != null:
		stabby.set_physics_process(false)
		stabby.SetAiStateForTest(0, 3, 0)
		stabby.AdvanceForTest(0.5)
		assert_bool(bool(stabby.IsInPauseState)).is_true()
		assert_int(int(stabby.Ai2)).is_equal(30)
		stabby.AdvanceForTest(170.0 / 60.0)
		assert_int(int(stabby.Ai2)).is_equal(0)
		assert_bool(bool(stabby.IsInPauseState)).is_false()
		stabby.queue_free()
	await _clear_groups(["frost_enemy", "frost_projectile", "boss_projectile"])

	# Snowman Gangsta 120-tick shot under Expert doubles projectile damage
	# from 25 to 50 (hostile projectile difficulty scaling).
	world.SetWorldDifficulty("Expert")
	var expert = world.WorldEvents.SpawnFrostEnemyForTest(143, base)
	assert_object(expert).is_not_null()
	if expert != null:
		expert.set_physics_process(false)
		assert_int(int(expert.Shot25Damage)).is_equal(50)
		expert.ForceAttackNowForTest()
		var shot = _find_snowball()
		assert_object(shot).is_not_null()
		if shot != null:
			assert_int(int(shot.Damage)).is_equal(50)
			shot.queue_free()
		expert.queue_free()
	world.SetWorldDifficulty("Classic")
	await _clear_groups(["frost_enemy", "frost_projectile", "boss_projectile"])

	# Real engine physics: a spawned Mister Stabby lands, hops with AI_038
	# gravity 0.3 px/tick² and moves closer to the player.
	world.WorldEvents.StartFrostLegion()
	var phys_start: Vector3 = player.global_position + Vector3(3.0, 0.6, 0.0)
	var phys = world.WorldEvents.SpawnFrostEnemyForTest(144, phys_start)
	assert_object(phys).is_not_null()
	if phys != null:
		phys.set_physics_process(true)
		var start_dist: float = phys.global_position.distance_to(player.global_position)
		for _i in range(90):
			await get_tree().physics_frame
		assert_bool(phys.global_position.y > player.global_position.y - 1.5).override_failure_message(
			"Frost Legion enemy fell through terrain at y=%.2f" % phys.global_position.y).is_true()
		var end_dist: float = phys.global_position.distance_to(player.global_position)
		assert_float(end_dist).override_failure_message(
			"AI_038 Stabby should hop toward player start=%.2f end=%.2f" % [
				start_dist, end_dist]).is_less(start_dist)
	await _clear_groups(["frost_enemy", "frost_projectile", "boss_projectile"])
	await Helper.dispose_world(self, world)
