extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _free_enemies() -> void:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node):
			node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func test_ai026_unicorn_wolf_tumbleweed_jumps_wind_flag_and_runtime_chase() -> void:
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
	await _free_enemies()
	var arena: Vector3 = player.global_position + Vector3(0.0, 20.0, 0.0)

	world.SpawnManager.SpawnMinion("Wolf", arena)
	world.SpawnManager.SpawnMinion("Unicorn", arena + Vector3(8.0, 0.0, 0.0))
	world.SpawnManager.SpawnMinion("Tumbleweed", arena + Vector3(-8.0, 0.0, 0.0))
	var wolf: Node = _find_enemy("Wolf")
	var unicorn: Node = _find_enemy("Unicorn")
	var tumbleweed: Node = _find_enemy("Tumbleweed")
	for e in [wolf, unicorn, tumbleweed]:
		if e != null:
			e.set_physics_process(false)
	await get_tree().process_frame
	await get_tree().process_frame
	wolf = wolf if is_instance_valid(wolf) else _find_enemy("Wolf")
	unicorn = unicorn if is_instance_valid(unicorn) else _find_enemy("Unicorn")
	tumbleweed = tumbleweed if is_instance_valid(tumbleweed) else _find_enemy("Tumbleweed")
	assert_object(wolf).override_failure_message("Failed to spawn Wolf").is_not_null()
	assert_object(unicorn).override_failure_message("Failed to spawn Unicorn").is_not_null()
	assert_object(tumbleweed).override_failure_message("Failed to spawn Tumbleweed").is_not_null()
	if wolf == null or unicorn == null or tumbleweed == null:
		await Helper.dispose_world(self, world)
		return
	for e in [wolf, unicorn, tumbleweed]:
		e.set_physics_process(false)
		assert_bool(bool(e.IsAi026)).is_true()
		assert_bool(bool(e.IsFlying)).is_false()
	assert_int(int(wolf.Health.MaxHealth)).is_equal(300)
	assert_int(int(wolf.Health.Defense)).is_equal(30)
	assert_int(int(wolf.ContactDamage)).is_equal(65)
	assert_int(int(unicorn.Health.MaxHealth)).is_equal(400)
	assert_int(int(unicorn.Health.Defense)).is_equal(30)
	assert_int(int(unicorn.ContactDamage)).is_equal(65)
	assert_int(int(tumbleweed.Health.MaxHealth)).is_equal(50)
	assert_int(int(tumbleweed.Health.Defense)).is_equal(6)
	assert_int(int(tumbleweed.ContactDamage)).is_equal(30)

	# Place target center exactly 80 px along +X (player center = enemy + 2.5, -0.85).
	player.global_position = wolf.global_position + Vector3(2.5, -0.85, 0.0)
	wolf.ResetAi026StateForTest(Vector3(1.0, 0.0, 0.0), Vector3(4.0, 0.0, 0.0))
	wolf.AdvanceAi026ForTest(1, true, true)
	var wv: Vector3 = wolf.Ai026VelocityPx
	assert_float(wv.y).override_failure_message(
		"Wolf within 100 px at >3 px/tick should hop +4 px/tick").is_equal_approx(4.0, 0.01)
	assert_float(wv.x).is_greater(4.0)
	assert_int(int(wolf.Ai026JumpSoundCount)).is_equal(0)

	player.global_position = unicorn.global_position + Vector3(2.5, -0.85, 0.0)
	unicorn.ResetAi026StateForTest(Vector3(1.0, 0.0, 0.0), Vector3(4.0, 0.0, 0.0))
	unicorn.AdvanceAi026ForTest(1, true, true)
	var uv: Vector3 = unicorn.Ai026VelocityPx
	assert_float(uv.y).override_failure_message(
		"Unicorn has no 100 px close hop").is_equal_approx(0.0, 0.01)
	assert_float(uv.x).is_equal_approx(4.07, 0.02)

	player.global_position = tumbleweed.global_position + Vector3(2.5, -0.85, 0.0)
	tumbleweed.ResetAi026StateForTest(Vector3(1.0, 0.0, 0.0), Vector3(4.0, 0.0, 0.0))
	tumbleweed.AdvanceAi026ForTest(1, true, true)
	var tv: Vector3 = tumbleweed.Ai026VelocityPx
	assert_float(tv.y).override_failure_message(
		"Tumbleweed within 100 px at >3 px/tick should hop +4 px/tick").is_equal_approx(4.0, 0.01)
	assert_int(int(tumbleweed.Ai026JumpSoundCount)).override_failure_message(
		"Tumbleweed close hop should play NPC_Hit_11 sound").is_equal(1)
	assert_float(float(tumbleweed.Ai026RotationRadians)).is_greater(0.1)
	var weed_model = tumbleweed.get_node_or_null("Enemy3dModel")
	assert_object(weed_model).override_failure_message(
		"Tumbleweed missing 3D model for AI_026 rotation").is_not_null()
	if weed_model != null:
		assert_float(weed_model.rotation.z).override_failure_message(
			"Tumbleweed model roll should mirror -RotationRadians").is_equal_approx(
				-float(tumbleweed.Ai026RotationRadians), 0.01)
	assert_bool(bool(tumbleweed.Ai026DespawnEncouraged)).override_failure_message(
		"Tumbleweed outside Desert biome should set EncourageDespawn flag").is_true()

	# Real physics runtime branch: Wolf chases horizontally toward a nearby player.
	wolf.ResetAi026StateForTest(Vector3(1.0, 0.0, 0.0), Vector3.ZERO)
	player.global_position = wolf.global_position + Vector3(4.0, 0.0, 0.0)
	var x0: float = wolf.global_position.x
	wolf.set_physics_process(true)
	for _i in range(15):
		await get_tree().physics_frame
	wolf.set_physics_process(false)
	assert_float(wolf.global_position.x).override_failure_message(
		"Wolf runtime AI_026 physics should accelerate/chase toward player X").is_greater(x0 + 0.02)

	await _free_enemies()
	await Helper.dispose_world(self, world)
