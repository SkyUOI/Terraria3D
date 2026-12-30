extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _free_combat() -> void:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node):
			node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().physics_frame

func test_corruptor_and_vile_spit_runtime_ai() -> void:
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
	await _free_combat()
	var arena: Vector3 = ground_pos + Vector3(0.0, 60.0, -12.0)

	world.SpawnManager.SpawnMinion("Corruptor", arena)
	world.SpawnManager.SpawnMinion("VileSpit", arena + Vector3(0.0, 0.0, 3.0))
	world.SpawnManager.SpawnMinion("VileSpitEaterOfWorlds", arena + Vector3(0.0, 0.0, 6.0))
	await get_tree().process_frame
	var corruptor = _find_enemy("Corruptor")
	var spit = _find_enemy("VileSpit")
	var eater_spit = _find_enemy("VileSpitEaterOfWorlds")
	assert_object(corruptor).override_failure_message("Failed to spawn Corruptor").is_not_null()
	assert_object(spit).override_failure_message("Failed to spawn VileSpit").is_not_null()
	assert_object(eater_spit).override_failure_message(
		"Failed to spawn VileSpitEaterOfWorlds").is_not_null()
	if corruptor == null or spit == null or eater_spit == null:
		await _free_combat()
		await Helper.dispose_world(self, world)
		return
	for enemy in [corruptor, spit, eater_spit]:
		enemy.set_physics_process(false)
		assert_bool(bool(enemy.IsFlying)).is_true()
	assert_bool(bool(corruptor.IsAi005BeesActive)).is_true()
	assert_bool(bool(corruptor.IsAi005Corruptor)).is_true()
	assert_int(int(corruptor.Health.MaxHealth)).is_equal(230)
	assert_int(int(corruptor.Health.Defense)).is_equal(32)
	assert_int(int(corruptor.ContactDamage)).is_equal(60)
	var corruptor_sprite = corruptor.get_node_or_null("Hd2dSprite")
	assert_object(corruptor_sprite).is_not_null()
	if corruptor_sprite != null:
		assert_str(str(corruptor_sprite.SpriteName)).is_equal("NPC_94")
		assert_int(int(corruptor_sprite.TotalFrames)).is_equal(3)
	for pair in [[spit, "NPC_112"], [eater_spit, "NPC_666"]]:
		var enemy = pair[0]
		assert_bool(bool(enemy.IsVileSpitAi009)).is_true()
		assert_int(int(enemy.Health.MaxHealth)).is_equal(1)
		assert_int(int(enemy.Health.Defense)).is_equal(0)
		assert_int(int(enemy.ContactDamage)).is_equal(65)
		var sp = enemy.get_node_or_null("Hd2dSprite")
		assert_object(sp).is_not_null()
		if sp != null:
			assert_str(str(sp.SpriteName)).is_equal(pair[1])
			assert_int(int(sp.TotalFrames)).is_equal(1)

	# Corruptor timer 179 -> 180 spawns one VileSpit at center + velocity px
	# and resets the timer to 0. Start from a clean arena with no pre-existing spit.
	await _free_combat()
	world.SpawnManager.SpawnMinion("Corruptor", arena)
	await get_tree().process_frame
	corruptor = _find_enemy("Corruptor")
	assert_object(corruptor).is_not_null()
	if corruptor == null:
		await _free_combat()
		await Helper.dispose_world(self, world)
		return
	corruptor.set_physics_process(false)
	corruptor.global_position = arena
	player.global_position = corruptor.global_position + Vector3(3.0, -0.8, 0.0)
	corruptor.ResetAi005BeeStateForTest()
	corruptor.SetAi005BeeStateForTest(0.0, 179.0, Vector3(2.0, 0.0, 0.0), 1)
	var before_spawn: Vector3 = corruptor.global_position
	corruptor.AdvanceAi005BeesForTest(1)
	assert_int(int(corruptor.Ai005VileSpitsSpawned)).override_failure_message(
		"Corruptor should spawn VileSpit at timer 180").is_equal(1)
	assert_float(float(corruptor.Ai005BeeTimer)).is_equal(0.0)
	var spawned = _find_enemy("VileSpit")
	assert_object(spawned).override_failure_message("Spawned VileSpit entity missing").is_not_null()
	if spawned != null:
		assert_bool(bool(spawned.IsVileSpitAi009)).is_true()
		# Spawn offset uses the post-AI velocity (about 2+ px/tick toward +X).
		assert_float(spawned.global_position.x).is_greater(before_spawn.x + 0.05)
		assert_float(spawned.global_position.y).is_equal_approx(before_spawn.y, 0.02)

	# TakeDamage sets justHit, which clears Corruptor's 100-tick timer before
	# incrementing to 1 on the next tick.
	corruptor.SetAi005BeeStateForTest(0.0, 100.0, Vector3.ZERO, 1)
	corruptor.TakeDamage(1, Vector3.ZERO, 0.0, 0)
	corruptor.AdvanceAi005BeesForTest(1)
	assert_float(float(corruptor.Ai005BeeTimer)).override_failure_message(
		"Corruptor justHit should reset localAI[0]").is_equal(1.0)
	await _free_combat()

	# VileSpit AI_009: first tick aims once at 7 px/tick toward player center,
	# tick 2 does the extra ai[0]==2 position += velocity step, then ai[0] caps 3.
	world.SpawnManager.SpawnMinion("VileSpit", arena)
	await get_tree().process_frame
	spit = _find_enemy("VileSpit")
	assert_object(spit).is_not_null()
	if spit != null:
		spit.set_physics_process(false)
		spit.global_position = arena
		player.global_position = arena + Vector3(3.0, -0.8, 0.0)
		spit.ResetVileSpitStateForTest()
		var x0: float = spit.global_position.x
		spit.AdvanceVileSpitForTest(1)
		assert_bool(bool(spit.VileSpitAimed)).is_true()
		assert_float(spit.VileSpitVelocityPxPerTick.x).is_equal_approx(7.0, 0.05)
		assert_float(spit.VileSpitVelocityPxPerTick.y).is_equal_approx(0.0, 0.05)
		assert_float(float(spit.VileSpitAi0)).is_equal(1.0)
		assert_float(spit.VileSpitRotationRadians).is_equal_approx(0.4, 0.01)
		assert_float(spit.global_position.x).is_equal_approx(x0 + 7.0 * 0.03125, 0.01)
		var x1: float = spit.global_position.x
		spit.AdvanceVileSpitForTest(1)
		assert_float(float(spit.VileSpitAi0)).is_equal(2.0)
		assert_int(int(spit.VileSpitExtraSteps)).is_equal(1)
		assert_float(spit.global_position.x).is_equal_approx(
			x1 + 2.0 * 7.0 * 0.03125, 0.01)
		var x2: float = spit.global_position.x
		spit.AdvanceVileSpitForTest(1)
		assert_float(float(spit.VileSpitAi0)).is_equal(3.0)
		assert_int(int(spit.VileSpitExtraSteps)).is_equal(1)
		assert_float(spit.global_position.x).is_equal_approx(
			x2 + 7.0 * 0.03125, 0.01)
	await _free_combat()

	# VileSpitEaterOfWorlds shares AI_009: preset aimed state at ai[0]=1 gets the
	# ai[0]==2 extra step on its next advance.
	world.SpawnManager.SpawnMinion("VileSpitEaterOfWorlds", arena)
	await get_tree().process_frame
	eater_spit = _find_enemy("VileSpitEaterOfWorlds")
	assert_object(eater_spit).is_not_null()
	if eater_spit != null:
		eater_spit.set_physics_process(false)
		eater_spit.global_position = arena
		eater_spit.ResetVileSpitStateForTest()
		eater_spit.SetVileSpitStateForTest(1.0, Vector3(7.0, 0.0, 0.0), 1, true)
		var ex0: float = eater_spit.global_position.x
		eater_spit.AdvanceVileSpitForTest(1)
		assert_float(float(eater_spit.VileSpitAi0)).is_equal(2.0)
		assert_int(int(eater_spit.VileSpitExtraSteps)).is_equal(1)
		assert_float(eater_spit.global_position.x).is_equal_approx(
			ex0 + 2.0 * 7.0 * 0.03125, 0.01)
	await _free_combat()

	# Placing VileSpit inside the ground voxels destroys it on the solid check.
	# Disable physics before any physics tick can run the solid check automatically.
	world.SpawnManager.SpawnMinion("VileSpit", ground_pos + Vector3(0.0, -1.5, 0.0))
	spit = _find_enemy("VileSpit")
	assert_object(spit).is_not_null()
	if spit != null:
		spit.set_physics_process(false)
		spit.ResetVileSpitStateForTest()
		spit.SetVileSpitStateForTest(0.0, Vector3.ZERO, 1, true)
		spit.AdvanceVileSpitForTest(1)
		assert_int(int(spit.VileSpitSolidKills)).override_failure_message(
			"VileSpit should die when overlapping solid voxels").is_equal(1)
		assert_bool(spit.is_queued_for_deletion()).is_true()
	await _free_combat()

	# Real physics branch: Corruptor accelerates horizontally toward player +X.
	world.SpawnManager.SpawnMinion("Corruptor", arena)
	await get_tree().process_frame
	corruptor = _find_enemy("Corruptor")
	assert_object(corruptor).is_not_null()
	if corruptor != null:
		corruptor.set_physics_process(false)
		corruptor.global_position = arena
		player.global_position = corruptor.global_position + Vector3(3.0, -0.8, 0.0)
		corruptor.ResetAi005BeeStateForTest()
		var cx0: float = corruptor.global_position.x
		corruptor.set_physics_process(true)
		for _i in range(10):
			await get_tree().physics_frame
		corruptor.set_physics_process(false)
		assert_float(corruptor.global_position.x).override_failure_message(
			"Corruptor runtime physics should accelerate toward player +X").is_greater(cx0 + 0.005)
		assert_bool(bool(corruptor.IsAi005Corruptor)).is_true()

	await _free_combat()
	await Helper.dispose_world(self, world)
