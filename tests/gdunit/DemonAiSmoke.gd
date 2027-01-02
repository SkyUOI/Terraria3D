extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for NPC-DEMON-AI014-SICKLE (NPC 62/66):
# AI_014 standard flight steering plus Demon Sickle volleys at ai[0] 20/40/60/80
# using authentic Projectile_44 sprite and speed-growth projectile support.

func _find_enemy(world: Node, type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and str(node.TypeId) == type_id:
			return node
	return null

func test_demon_ai014_flight_and_sickle_volleys() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	var ground_pos: Vector3 = player.global_position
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
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.set_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame

	world.SpawnManager.MaxSpawns = 200
	# Spawn high above world trees so the vanilla line-of-sight check is unobstructed.
	world.SpawnManager.SpawnMinion("Demon", player.global_position + Vector3(6.0, 14.0, 0.0))
	for _i in range(8):
		await get_tree().physics_frame
	var demon: Node = _find_enemy(world, "Demon")
	assert_object(demon).is_not_null()
	if demon == null:
		await Helper.dispose_world(self, world)
		return
	demon.set_physics_process(false)
	assert_bool(bool(demon.IsDemon)).is_true()
	assert_bool(bool(demon.IsFlying)).is_true()
	assert_int(int(demon.Health.MaxHealth)).is_equal(120)
	assert_int(int(demon.Health.Defense)).is_equal(8)
	assert_int(int(demon.ContactDamage)).is_equal(32)

	# Align centers and verify first horizontal acceleration 0.1 px/tick toward player.
	player.global_position = demon.global_position + Vector3(8.0, -0.2, 0.0)
	demon.ResetDemonStateForTest()
	demon.AdvanceDemonForTest(1)
	var velocity: Vector3 = demon.DemonVelocityPxPerTick
	assert_float(float(velocity.x)).is_equal_approx(0.1, 0.0001)
	assert_int(int(demon.DemonAttackTimer)).is_equal(1)

	# Attack at ai[0] == 20 fires one Projectile 44 Demon Sickle.
	demon.SetDemonStateForTest(19, Vector3.ZERO)
	demon.AdvanceDemonForTest(1)
	assert_int(int(demon.DemonSicklesSpawned)).override_failure_message(
		"Demon should fire Demon Sickle at ai[0] == 20").is_equal(1)
	var projectiles := get_tree().get_nodes_in_group("boss_projectile")
	assert_int(projectiles.size()).is_equal(1)
	if projectiles.size() > 0:
		var sickle: Node = projectiles[0]
		assert_str(str(sickle.SpriteName)).is_equal("Projectile_44")
		assert_float(float(sickle.SpeedGrowthFactorPerTick)).is_equal_approx(1.06, 0.0001)

	# Continue through ai[0] 40, 60 and 80: three more volleys for four total.
	demon.SetDemonStateForTest(20, Vector3.ZERO)
	demon.AdvanceDemonForTest(60)
	assert_int(int(demon.DemonSicklesSpawned)).is_equal(4)

	# Voodoo Demon shares AI_014 and has its own vanilla stats.
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	for projectile in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(projectile):
			projectile.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame
	world.SpawnManager.SpawnMinion("VoodooDemon", player.global_position + Vector3(6.0, 2.0, 0.0))
	for _i in range(8):
		await get_tree().physics_frame
	var voodoo: Node = _find_enemy(world, "VoodooDemon")
	assert_object(voodoo).is_not_null()
	if voodoo != null:
		voodoo.set_physics_process(false)
		assert_bool(bool(voodoo.IsDemon)).is_true()
		assert_int(int(voodoo.Health.MaxHealth)).is_equal(140)
		assert_int(int(voodoo.Health.Defense)).is_equal(8)
		assert_int(int(voodoo.ContactDamage)).is_equal(32)

	# Vanilla AI_014 drift reset uses player.wet (line 19812), not NPC self wet.
	# Clear entities, spawn a dry Demon high above a wet player: ai[1] must not reset.
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	for projectile in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(projectile):
			projectile.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame
	player.global_position = ground_pos
	world.SpawnManager.SpawnMinion("Demon", ground_pos + Vector3(8.0, 14.0, 0.0))
	for _i in range(8):
		await get_tree().physics_frame
	var wet_test_demon: Node = _find_enemy(world, "Demon")
	assert_object(wet_test_demon).is_not_null()
	if wet_test_demon != null:
		wet_test_demon.set_physics_process(false)
		wet_test_demon.global_position = ground_pos + Vector3(8.0, 14.0, 0.0)
		player.global_position = ground_pos
		wet_test_demon.SetDemonStateForTest(0, Vector3.ZERO, 200.0, 0.0)
		wet_test_demon.AdvanceDemonForTest(1)
		assert_float(float(wet_test_demon.DemonHoverTimer)).override_failure_message(
			"Dry player + clear LOS should reset ai[1] to 0").is_equal(0.0)

		# Add water only around the player: Demon stays dry, player wet -> no reset.
		world.FluidSystem.AddFluidBox("Ai014WetPlayer", 1,
			ground_pos + Vector3(0.0, 0.4, 0.0), Vector3(4.0, 4.0, 4.0))
		wet_test_demon.SetDemonStateForTest(0, Vector3.ZERO, 200.0, 0.0)
		wet_test_demon.AdvanceDemonForTest(1)
		assert_float(float(wet_test_demon.DemonHoverTimer)).override_failure_message(
			"Wet player should keep ai[1] at 201 even with dry Demon").is_equal(201.0)
		assert_float(float(wet_test_demon.DemonErraticTimer)).is_equal(1.0)
		var drift_velocity: Vector3 = wet_test_demon.DemonVelocityPxPerTick
		# Steering (+0.1 X toward player, -0.04 Y downward) then drift body (-0.12/-0.07).
		assert_float(float(drift_velocity.x)).is_equal_approx(-0.22, 0.0001)
		assert_float(float(drift_velocity.y)).is_equal_approx(-0.11, 0.0001)

	await Helper.dispose_world(self, world)
