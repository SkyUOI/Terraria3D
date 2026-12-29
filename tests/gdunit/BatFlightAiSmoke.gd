extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for NPC-AI014-BATS-SLIMER-BATCH:
# remaining standard AI_014 enemies configure custom flight; Hellbat applies its
# extra acceleration branch; Slimer opts out of the water behavior list.

func _find_enemy(world: Node, type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and str(node.TypeId) == type_id:
			return node
	return null

func _clear_enemies() -> void:
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame

func test_ai014_bats_and_slimer_flight_dispatch() -> void:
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
	await _clear_enemies()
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
	world.SpawnManager.SpawnMinion("JungleBat", player.global_position + Vector3(6.0, 2.0, 0.0))
	for _i in range(8):
		await get_tree().physics_frame
	var bat: Node = _find_enemy(world, "JungleBat")
	assert_object(bat).is_not_null()
	if bat != null:
		bat.set_physics_process(false)
		assert_bool(bool(bat.IsDemon)).is_true()
		assert_bool(bool(bat.Ai014UsesWater)).is_true()
		assert_int(int(bat.Health.MaxHealth)).is_equal(34)
		assert_int(int(bat.ContactDamage)).is_equal(20)
		player.global_position = bat.global_position + Vector3(8.0, -0.2, 0.0)
		bat.ResetDemonStateForTest()
		bat.AdvanceDemonForTest(1)
		assert_float(float(bat.DemonVelocityPxPerTick.x)).is_equal_approx(0.1, 0.0001)

	await _clear_enemies()
	world.SpawnManager.SpawnMinion("Hellbat", player.global_position + Vector3(6.0, 2.0, 0.0))
	for _i in range(8):
		await get_tree().physics_frame
	var hellbat: Node = _find_enemy(world, "Hellbat")
	assert_object(hellbat).is_not_null()
	if hellbat != null:
		hellbat.set_physics_process(false)
		assert_bool(bool(hellbat.IsDemon)).is_true()
		assert_int(int(hellbat.Health.MaxHealth)).is_equal(46)
		assert_int(int(hellbat.ContactDamage)).is_equal(35)
		player.global_position = hellbat.global_position + Vector3(8.0, -0.2, 0.0)
		hellbat.ResetDemonStateForTest()
		hellbat.AdvanceDemonForTest(1)
		assert_float(float(hellbat.DemonVelocityPxPerTick.x)).override_failure_message(
			"Hellbat should apply standard + extra AI_014 acceleration (0.2)").is_equal_approx(0.2, 0.0001)

	await _clear_enemies()
	world.SpawnManager.SpawnMinion("Slimer", player.global_position + Vector3(6.0, 2.0, 0.0))
	for _i in range(8):
		await get_tree().physics_frame
	var slimer: Node = _find_enemy(world, "Slimer")
	assert_object(slimer).is_not_null()
	if slimer != null:
		slimer.set_physics_process(false)
		assert_bool(bool(slimer.IsDemon)).is_true()
		assert_bool(bool(slimer.Ai014UsesWater)).override_failure_message(
			"Slimer is not in vanilla AI_014 wet handling list").is_false()
		assert_int(int(slimer.Health.MaxHealth)).is_equal(60)
		assert_int(int(slimer.ContactDamage)).is_equal(45)
		player.global_position = slimer.global_position + Vector3(8.0, -0.2, 0.0)
		slimer.ResetDemonStateForTest()
		slimer.AdvanceDemonForTest(1)
		assert_float(float(slimer.DemonVelocityPxPerTick.x)).is_equal_approx(0.1, 0.0001)

	await Helper.dispose_world(self, world)
