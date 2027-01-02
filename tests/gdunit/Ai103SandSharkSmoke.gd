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

func test_ai103_sand_sharks_stats_and_outside_sand_fall() -> void:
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
	player.velocity = Vector3.ZERO
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await _free_enemies()
	var arena: Vector3 = player.global_position + Vector3(0.0, 60.0, 0.0)
	var rows := [
		["SandShark", "NPC_542", 4, 360, 20, 50, 0.10],
		["SandsharkCorrupt", "NPC_543", 4, 380, 24, 60, 0.20],
		["SandsharkCrimson", "NPC_544", 4, 400, 22, 64, 0.20],
		["SandsharkHallow", "NPC_545", 4, 450, 26, 54, 0.30],
	]
	for i in range(rows.size()):
		var row: Array = rows[i]
		world.SpawnManager.SpawnMinion(str(row[0]), arena + Vector3(i * 3.0, 0.0, 0.0))
		await get_tree().process_frame
		await get_tree().process_frame
		var enemy: Node = _find_enemy(str(row[0]))
		assert_object(enemy).override_failure_message("Failed to spawn " + str(row[0])).is_not_null()
		if enemy == null:
			continue
		enemy.set_physics_process(false)
		assert_bool(bool(enemy.IsAi103SandShark)).is_true()
		assert_bool(bool(enemy.IsFlying)).is_true()
		assert_int(int(enemy.collision_mask)).override_failure_message(
			str(row[0]) + " resolves voxel collisions manually").is_equal(0)
		assert_int(int(enemy.Health.MaxHealth)).override_failure_message(
			str(row[0]) + " HP").is_equal(int(row[3]))
		assert_int(int(enemy.Health.Defense)).is_equal(int(row[4]))
		assert_int(int(enemy.ContactDamage)).is_equal(int(row[5]))
		assert_float(float(enemy.Health.KnockbackResistance)).is_equal_approx(float(row[6]), 0.001)
		var sprite = enemy.get_node_or_null("Hd2dSprite")
		assert_object(sprite).is_not_null()
		if sprite != null:
			assert_str(str(sprite.SpriteName)).is_equal(str(row[1]))
			assert_int(int(sprite.TotalFrames)).is_equal(int(row[2]))

	var sand_shark: Node = _find_enemy("SandShark")
	assert_object(sand_shark).override_failure_message("SandShark missing").is_not_null()
	if sand_shark == null:
		await Helper.dispose_world(self, world)
		return

	# Outside sand at +60 m: gravity -0.3 px/tick, ground accel +0.1, rotation +0.03.
	player.global_position = sand_shark.global_position + Vector3(3.0, -0.8, 0.0)
	sand_shark.ResetAi103SandSharkStateForTest()
	var start: Vector3 = sand_shark.global_position
	sand_shark.AdvanceAi103SandSharkForTest(1)
	assert_float(float(sand_shark.Ai103VelocityPx.x)).override_failure_message(
		"Outside-sand ground slide starts +0.1 px/tick").is_equal_approx(0.1, 0.002)
	assert_float(float(sand_shark.Ai103VelocityPx.y)).override_failure_message(
		"Outside-sand gravity starts -0.3 px/tick").is_equal_approx(-0.3, 0.002)
	assert_float(float(sand_shark.Ai103Ai0)).is_equal(1.0)
	assert_float(float(sand_shark.Ai103RotationRadians)).is_equal_approx(0.03, 0.002)
	var sand_model = sand_shark.get_node_or_null("Enemy3dModel")
	assert_object(sand_model).override_failure_message(
		"SandShark missing 3D model for AI_103 rotation").is_not_null()
	if sand_model != null:
		assert_float(sand_model.rotation.z).override_failure_message(
			"SandShark model roll should mirror -RotationRadians").is_equal_approx(-0.03, 0.002)
	assert_float(sand_shark.global_position.y).override_failure_message(
		"Runtime should fall under AI_103 gravity").is_less(start.y)
	assert_int(int(sand_shark.Ai103LeapsTriggered)).is_equal(0)
	assert_int(int(sand_shark.Ai103LeapSoundsPlayed)).is_equal(0)

	# Next ticks continue falling faster (gravity -0.6).
	sand_shark.AdvanceAi103SandSharkForTest(1)
	assert_float(float(sand_shark.Ai103VelocityPx.y)).is_equal_approx(-0.6, 0.002)
	assert_float(sand_shark.global_position.y).is_less(start.y)

	# In water (AI_103 treats wet as flag122): soundDelay 0 plays legacy (15,4)
	# once and arms the 10..20 tick delay.
	world.FluidSystem.AddFluidBox("TestSandSharkWater", 1,
		sand_shark.global_position, Vector3(8.0, 8.0, 8.0))
	sand_shark.ResetAi103SandSharkStateForTest()
	sand_shark.AdvanceAi103SandSharkForTest(1)
	assert_int(int(sand_shark.Ai103SandSoundsPlayed)).override_failure_message(
		"In-sand/wet AI_103 should play legacy sound 15 style 4").is_equal(1)
	var delay = int(sand_shark.Ai103SoundDelay)
	assert_int(delay).override_failure_message(
		"soundDelay should clamp to 10..20 from player distance").is_between(10, 20)

	await _free_enemies()
	await Helper.dispose_world(self, world)
