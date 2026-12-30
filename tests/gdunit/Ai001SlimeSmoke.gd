extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _free_combat() -> void:
	for group in ["enemy", "boss_projectile"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().physics_frame

func _collider_half_height(enemy: Node) -> float:
	var collider_node = enemy.get_node_or_null("HitCollider")
	if collider_node != null and collider_node.shape != null:
		var shape = collider_node.shape
		if shape is BoxShape3D:
			return shape.size.y * 0.5
		if shape is CapsuleShape3D:
			return shape.height * 0.5
		if shape is SphereShape3D:
			return shape.radius
	return 0.4

func test_ai001_slime_runtime_hop_bands_and_day_night_chase() -> void:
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
	world.DayCycleNode.SetMinutes(0.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await _free_combat()
	var floor_y: float = ground_pos.y - 0.725

	# Representative roster: config, stats, sprite, and AI controller handoff.
	world.SpawnManager.SpawnMinion("GreenSlime", ground_pos + Vector3(-2.0, 1.0, 0.0))
	world.SpawnManager.SpawnMinion("GoldenSlime", ground_pos + Vector3(-4.0, 1.0, 0.0))
	world.SpawnManager.SpawnMinion("LavaSlime", ground_pos + Vector3(-6.0, 1.0, 2.0))
	world.SpawnManager.SpawnMinion("ToxicSludge", ground_pos + Vector3(-8.0, 1.0, 2.0))
	world.SpawnManager.SpawnMinion("SpikedJungleSlime", ground_pos + Vector3(-10.0, 1.0, 4.0))
	await get_tree().process_frame
	var green = _find_enemy("GreenSlime")
	var golden = _find_enemy("GoldenSlime")
	var lava = _find_enemy("LavaSlime")
	var toxic = _find_enemy("ToxicSludge")
	var spiked = _find_enemy("SpikedJungleSlime")
	for enemy in [green, golden, lava, toxic, spiked]:
		assert_object(enemy).is_not_null()
	if green == null or golden == null or lava == null or toxic == null or spiked == null:
		await _free_combat()
		await Helper.dispose_world(self, world)
		return
	assert_bool(bool(green.IsAi001Slime)).is_true()
	assert_int(int(green.Ai001Kind)).is_equal(1) # Basic
	assert_bool(bool(golden.IsAi001Slime)).is_true()
	assert_int(int(golden.Ai001Kind)).is_equal(16) # Golden
	assert_int(int(lava.Ai001Kind)).is_equal(2) # Lava
	assert_int(int(toxic.Ai001Kind)).is_equal(6) # Toxic
	assert_int(int(spiked.Ai001Kind)).is_equal(9) # SpikedJungle
	for enemy in [green, golden, lava, toxic, spiked]:
		enemy.set_physics_process(false)
		assert_bool(bool(enemy.IsFlying)).is_false()
		var ai_node = enemy.get_node_or_null("Ai")
		if ai_node != null:
			assert_bool(ai_node.is_physics_processing()).is_false()
	assert_int(int(green.Health.MaxHealth)).is_equal(50)
	assert_int(int(green.Health.Defense)).is_equal(2)
	assert_int(int(green.ContactDamage)).is_equal(7)
	assert_int(int(golden.Health.MaxHealth)).is_equal(300)
	assert_int(int(golden.ContactDamage)).is_equal(5)
	var green_sprite = green.get_node_or_null("Hd2dSprite")
	if green_sprite != null:
		assert_str(str(green_sprite.SpriteName)).is_equal("NPC_1")

	# Move the player collider away first so manual MoveAndCollide ticks never overlap it.
	player.global_position = Vector3(ground_pos.x + 22.0, ground_pos.y + 5.0, ground_pos.z)
	await get_tree().physics_frame
	await get_tree().physics_frame

	# Runtime night chase: ticks 1..49 charge to -2, tick 50 launches low band 1.
	var green_half := _collider_half_height(green)
	green.global_position = Vector3(ground_pos.x, floor_y + green_half, ground_pos.z)
	green.AdvanceAi001ForTest(2)
	green.ResetAi001StateForTest(Vector3.RIGHT, -100.0, 1.0)
	var green_start_x: float = green.global_position.x
	green.AdvanceAi001ForTest(49)
	assert_int(int(green.Ai001Jumps)).is_equal(0)
	assert_float(float(green.Ai001Ai0)).is_equal_approx(-2.0, 0.01)
	green.AdvanceAi001ForTest(1)
	assert_int(int(green.Ai001Jumps)).is_equal(1)
	assert_int(int(green.Ai001LastJumpBand)).is_equal(1)
	assert_float(float(green.Ai001VelocityPx.y)).is_greater(4.0)
	green.AdvanceAi001ForTest(20)
	assert_float(green.global_position.x).override_failure_message(
		"Green Slime runtime jumps should move toward the player's +X side").is_greater(green_start_x + 0.3)
	for _i in range(230):
		green.AdvanceAi001ForTest(1)
	assert_int(int(green.Ai001LastJumpBand)).is_equal(3)

	# Golden Slime uses -400 bands and always chases even in full-health daytime.
	world.DayCycleNode.SetMinutes(600.0)
	var golden_half := _collider_half_height(golden)
	golden.global_position = Vector3(ground_pos.x, floor_y + golden_half, ground_pos.z)
	player.global_position = golden.global_position + Vector3(18.0, 5.0, 0.0)
	golden.AdvanceAi001ForTest(2)
	golden.ResetAi001StateForTest(Vector3.RIGHT, -100.0, 1.0)
	var golden_bands: Array = []
	var seen_jumps := 0
	for _i in range(180):
		golden.AdvanceAi001ForTest(1)
		if int(golden.Ai001Jumps) > seen_jumps:
			seen_jumps = int(golden.Ai001Jumps)
			golden_bands.append(int(golden.Ai001LastJumpBand))
	assert_int(int(golden.Ai001Jumps)).override_failure_message(
		"Golden Slime must chase/hop in daytime with -400 charge bands").is_greater_equal(3)
	if golden_bands.size() >= 3:
		assert_int(int(golden_bands[0])).is_equal(1)
		assert_int(int(golden_bands[1])).is_equal(2)
		assert_int(int(golden_bands[2])).is_equal(3)

	# Toxic Sludge jump boost and Lava Slime jump speed also configured on live entities.
	world.DayCycleNode.SetMinutes(0.0)
	var toxic_half := _collider_half_height(toxic)
	toxic.global_position = Vector3(ground_pos.x, floor_y + toxic_half, ground_pos.z)
	player.global_position = toxic.global_position + Vector3(20.0, 5.0, 0.0)
	toxic.AdvanceAi001ForTest(2)
	toxic.ResetAi001StateForTest(Vector3.RIGHT, -2.0, 2.0)
	toxic.AdvanceAi001ForTest(1)
	assert_int(int(toxic.Ai001Jumps)).is_equal(1)
	assert_float(float(toxic.Ai001VelocityPx.x)).is_equal_approx(2.4, 0.05)

	await _free_combat()
	await Helper.dispose_world(self, world)
