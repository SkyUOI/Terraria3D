extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_projectile(sprite_name: String) -> Node:
	for p in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(p) and not p.is_queued_for_deletion() and str(p.SpriteName) == sprite_name:
			return p
	return null

func _clear_groups() -> void:
	for group in ["enemy", "boss_projectile"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func _enemies_of_type(type_id: String) -> Array:
	var result: Array = []
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			result.append(node)
	result.sort_custom(func(a, b): return a.global_position.y < b.global_position.y)
	return result

func test_duke_sharknado_and_cthulhunado_spawn_ai071_sharkrons() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.SpawnManager.MaxSpawns = 200
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	player.Health = 1000000
	player.HealthMax = 1000000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await _clear_groups()
	var arena: Vector3 = player.global_position + Vector3(0.0, 12.0, 0.0)
	var boss: Node = world.SpawnManager.SpawnBossAt("DukeFishron", arena + Vector3(0.0, 0.0, -10.0))
	assert_object(boss).override_failure_message("Failed to spawn Duke Fishron").is_not_null()
	if boss == null:
		await Helper.dispose_world(self, world)
		return
	await get_tree().physics_frame

	# Sharknado (our Projectile_385 hazard): AI_64 kind 1 spawns 3 Sharkron 372.
	boss.ForceDukeFishronAttack("Sharknado")
	var hazard: Node = null
	for _i in range(180):
		await get_tree().physics_frame
		hazard = _find_projectile("Projectile_385")
		if hazard != null:
			break
	assert_object(hazard).override_failure_message(
		"Sharknado attack did not spawn Projectile_385 hazard").is_not_null()
	if hazard == null:
		await Helper.dispose_world(self, world)
		return
	for p in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(p):
			p.set_physics_process(false)
	assert_int(int(hazard.DukeTornadoKind)).override_failure_message(
		"Sharknado hazard must be configured as Duke tornado kind 1").is_equal(1)
	assert_bool(int(hazard.DukeTornadoAi1) >= 10 and int(hazard.DukeTornadoAi1) <= 15).is_true()
	hazard.ConfigureDukeTornado(1, 16, 15)
	# Projectile.cs 25290: child Sharkron velocity = parent projectile velocity.
	hazard.Velocity = Vector3(2.0, 1.0, 0.0)
	await _clear_groups_except_hazard(hazard)
	hazard.AdvanceDukeTornadoForTest(200)
	assert_int(int(hazard.DukeTornadoMinionsSpawned)).override_failure_message(
		"Sharknado AI_64 chain must spawn exactly 3 Sharkrons").is_equal(3)
	var sharks: Array = _enemies_of_type("Sharkron")
	assert_int(sharks.size()).override_failure_message(
		"Expected 3 Sharkron enemies in world, got %d" % sharks.size()).is_equal(3)
	for e in sharks:
		e.set_physics_process(false)
	if sharks.size() == 3:
		var hz: Vector3 = hazard.global_position
		var expected_offsets := [20.68, 27.4, 34.12]
		for i in range(3):
			var e: Node = sharks[i]
			assert_bool(bool(e.IsSharkron)).is_true()
			assert_int(int(e.Health.MaxHealth)).is_equal(100)
			assert_int(int(e.ContactDamage)).is_equal(100)
			assert_float(float(e.SharkronAi0)).is_equal(0.0)
			assert_float(float(e.SharkronAi3)).is_equal(0.0)
			assert_float(float(e.SharkronAlpha)).is_equal(255.0)
			assert_float(e.global_position.y - hz.y).is_equal_approx(
				float(expected_offsets[i]) * 0.03125, 0.02)
			var inherited: Vector3 = e.SharkronVelocityPx
			assert_float(inherited.x).override_failure_message(
				"Sharkron should inherit parent projectile velocity.X px/tick").is_equal_approx(
				2.0 / (0.03125 * 60.0), 0.01)
			assert_float(inherited.y).is_equal_approx(1.0 / (0.03125 * 60.0), 0.01)
		# The spawned Sharkron drives the existing AI_071 90-tick rise/launch state machine.
		var first: Node = sharks[0]
		first.AdvanceSharkronForTest(90)
		assert_bool(bool(first.SharkronLaunched)).override_failure_message(
			"Sharkron spawned by Sharknado must launch via AI_071 after 90 ticks").is_true()
		assert_int(int(first.SharkronLaunchSoundCount)).is_equal(1)
		assert_float(first.SharkronVelocityPx.length()).is_equal_approx(16.0, 0.05)

	# Cthulhunado (Projectile_386): AI_64 kind 2 spawns 12 Sharkron2 373 with ai[2]/ai[3].
	await _clear_groups()
	boss.ForceDukeFishronAttack("Cthulhunado")
	var cthulhu: Node = null
	for _i in range(200):
		await get_tree().physics_frame
		cthulhu = _find_projectile("Projectile_386")
		if cthulhu != null:
			break
	assert_object(cthulhu).override_failure_message(
		"Cthulhunado attack did not spawn Projectile_386 hazard").is_not_null()
	if cthulhu != null:
		for p in get_tree().get_nodes_in_group("boss_projectile"):
			if is_instance_valid(p):
				p.set_physics_process(false)
		assert_int(int(cthulhu.DukeTornadoKind)).override_failure_message(
			"Cthulhunado hazard must be configured as Duke tornado kind 2").is_equal(2)
		assert_bool(int(cthulhu.DukeTornadoAi1) >= 20 and int(cthulhu.DukeTornadoAi1) <= 24).is_true()
		cthulhu.ConfigureDukeTornado(2, 16, 24)
		cthulhu.Velocity = Vector3(0.5, 0.35, 0.0)
		await _clear_groups_except_hazard(cthulhu)
		cthulhu.AdvanceDukeTornadoForTest(300)
		assert_int(int(cthulhu.DukeTornadoMinionsSpawned)).override_failure_message(
			"Cthulhunado AI_64 chain must spawn exactly 12 Sharkron2").is_equal(12)
		var sharks2: Array = _enemies_of_type("Sharkron2")
		assert_int(sharks2.size()).override_failure_message(
			"Expected 12 Sharkron2 enemies in world, got %d" % sharks2.size()).is_equal(12)
		for e in sharks2:
			e.set_physics_process(false)
		if sharks2.size() == 12:
			var first2: Node = sharks2[0]
			assert_bool(bool(first2.IsSharkron)).is_true()
			assert_int(int(first2.Health.MaxHealth)).is_equal(100)
			assert_int(int(first2.ContactDamage)).is_equal(120)
			assert_float(float(first2.SharkronAi2WidthPx)).override_failure_message(
				"First Sharkron2 should inherit ai[2]=56.25 px from 386 parent width").is_equal_approx(
					56.25, 0.02)
			assert_float(float(first2.SharkronAi3)).is_equal_approx(-1.5, 0.001)
			assert_float(float(sharks2[1].SharkronAi2WidthPx)).is_equal_approx(70.3125, 0.02)
			assert_float(float(sharks2[11].SharkronAi2WidthPx)).is_equal_approx(
				150.0 * 30.0 * 1.5 / 32.0, 0.05)
			assert_float(first2.global_position.y - cthulhu.global_position.y).is_equal_approx(
				14.734375 * 0.03125, 0.02)
			assert_float(first2.SharkronVelocityPx.x).override_failure_message(
				"Sharkron2 should inherit parent projectile velocity.X px/tick").is_equal_approx(
				0.5 / (0.03125 * 60.0), 0.01)
			var y_before: float = first2.global_position.y
			first2.AdvanceSharkronForTest(1)
			assert_float(float(first2.SharkronVelocityPx.y)).override_failure_message(
				"Sharkron2 spawned by Cthulhunado must rise at +1.5 px/tick").is_equal_approx(1.5, 0.001)
			assert_float(first2.global_position.y).is_greater(y_before)
			assert_float(float(first2.SharkronAlpha)).is_equal_approx(249.0, 0.01)

	await _clear_groups()
	await Helper.dispose_world(self, world)

func _clear_groups_except_hazard(hazard: Node) -> void:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node):
			node.queue_free()
	for node in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(node) and node != hazard:
			node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
